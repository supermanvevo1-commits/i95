# The tools build_traffic.py makes traffic bodies with: a smooth car body drawn from side and plan curves, and everything
# on it (glass, lamps, grille, seams) drawn flat, as on a blueprint, and laid onto the body's curves.
#
# Coordinates are the game's: x to the right, y up, and d = metres back from the front bumper (z = L/2 - d). The driver is
# on the left (x < 0). Needs bpy, numpy, scipy and shapely (pip install bpy scipy shapely); no Blender window.

import bpy, math, mathutils
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.geometry import delaunay_2d_cdt, barycentric_transform
from shapely.geometry import Polygon, LineString, MultiPolygon, box as rect
from shapely.ops import unary_union

# name: (linear colour, metal, roughness). Paint and Glass are the game's own materials; the rest share one palette there.
COLORS = {
    'Paint': ((.55, .57, .6), .2, .28), 'Glass': ((.02, .028, .034), 0, .05),
    'Black': ((.012, .012, .013), 0, .55), 'Gloss': ((.008, .008, .009), 0, .12), 'Tire': ((.018, .018, .019), 0, .88),
    'Under': ((.006, .006, .006), 0, .95), 'Alloy': ((.52, .53, .55), .85, .3), 'AlloyDark': ((.07, .07, .075), .7, .35),
    'Steel': ((.32, .33, .34), .5, .5), 'Chrome': ((.75, .76, .78), 1, .12), 'Lens': ((.62, .65, .68), .3, .08),
    'Bulb': ((.95, .96, 1.), 0, .1), 'Red': ((.33, .006, .008), 0, .14), 'RedDeep': ((.11, .003, .004), 0, .12),
    'Amber': ((.75, .22, .01), 0, .2), 'Seat': ((.045, .042, .04), 0, .85), 'SeatTan': ((.27, .2, .13), 0, .7),
    'Dash': ((.022, .022, .024), 0, .7), 'Skin': ((.42, .24, .15), 0, .55), 'Hair': ((.03, .018, .01), 0, .7),
    'Shirt': ((.1, .16, .28), 0, .85), 'Plate': ((.78, .8, .78), 0, .4), 'PlateInk': ((.02, .14, .06), 0, .5),
    'White': ((.8, .81, .82), 0, .35), 'Grey': ((.2, .2, .21), 0, .5), 'Wood': ((.23, .13, .06), 0, .8),
    'BusYellow': ((.8, .36, .008), 0, .4), 'Blue': ((.03, .1, .32), 0, .4), 'Green': ((.03, .16, .06), 0, .5),
    'Orange': ((.75, .18, .01), 0, .45), 'Canvas': ((.35, .33, .28), 0, .9),
}


def V(p):
    """Game (x, y, z) to Blender; the glTF exporter and Unity's importer turn it back."""
    return (-p[0], -p[2], p[1])


def fillet(pts, n=7):
    """A line through corner points (x, y, r) with each corner rounded off over r metres either side."""
    P = [np.array(p[:2], float) for p in pts]; R = [p[2] if len(p) > 2 else 0 for p in pts]
    out = [P[0]]
    for i in range(1, len(P) - 1):
        a, b, c = P[i - 1], P[i], P[i + 1]; la, lc = np.linalg.norm(a - b), np.linalg.norm(c - b)
        r = min(R[i], la * .49, lc * .49)
        if r < 1e-4: out.append(b); continue
        p, q = b + (a - b) / la * r, b + (c - b) / lc * r
        for t in np.linspace(0, 1, n): out.append((1 - t) ** 2 * p + 2 * t * (1 - t) * b + t * t * q)
    out.append(P[-1])
    return np.array(out)


class Curve:
    """y as a function of d, from corner points with roundings."""
    def __init__(self, pts): self.p = fillet(pts, 9); self.p[:, 0] = np.maximum.accumulate(self.p[:, 0])
    def __call__(self, d): return np.interp(d, self.p[:, 0], self.p[:, 1])


def poly(pts, r=0.0):
    """A closed outline; corners rounded by r (or by each point's own third number)."""
    n = len(pts); out = []
    P = [np.array(p[:2], float) for p in pts]
    for i in range(n):
        a, b, c = P[i - 1], P[i], P[(i + 1) % n]; rr = pts[i][2] if len(pts[i]) > 2 else r
        la, lc = np.linalg.norm(a - b), np.linalg.norm(c - b); rr = min(rr, la * .48, lc * .48)
        if rr < 1e-4: out.append(b); continue
        p, q = b + (a - b) / la * rr, b + (c - b) / lc * rr
        for t in np.linspace(0, 1, 6): out.append((1 - t) ** 2 * p + 2 * t * (1 - t) * b + t * t * q)
    g = Polygon(out)
    return g if g.is_valid else g.buffer(0)


def line(pts, w=.008, r=0.0):
    p = fillet([(*q[:2], q[2] if len(q) > 2 else r) for q in pts]) if len(pts) > 2 else pts
    return LineString([tuple(q[:2]) for q in p]).buffer(w / 2, cap_style=2, join_style=1, quad_segs=2)


def mirror(g):
    from shapely.affinity import scale
    return scale(g, -1, 1, origin=(0, 0))


def polys(g):
    if g.is_empty: return []
    if isinstance(g, Polygon): return [g]
    return [p for p in g.geoms if isinstance(p, Polygon) and p.area > 1e-6]


class Mesh:
    """Faces gathered by material, in game coordinates, with their own normals."""
    def __init__(self): self.v, self.f, self.m, self.n = [], [], [], []
    def add(self, verts, faces, mat, normals=None):
        """normals: one per vertex (smooth), or None for flat faces."""
        at = len(self.v); self.v += [tuple(map(float, p)) for p in verts]
        for f in faces:
            self.f.append(tuple(at + i for i in f)); self.m.append(mat)
            self.n.append(None if normals is None else tuple(tuple(map(float, normals[i])) for i in f))
    def merge(self, o, move=(0, 0, 0)):
        at = len(self.v); self.v += [(p[0] + move[0], p[1] + move[1], p[2] + move[2]) for p in o.v]
        self.f += [tuple(at + i for i in f) for f in o.f]; self.m += o.m; self.n += o.n
    @property
    def tris(self): return sum(len(f) - 2 for f in self.f)

    # ---- plain shapes
    def box(self, c, s, mat, r=0.0, taper=(1, 1), yaw=0, pitch=0, k=2):
        """A box about c, sized s; r rounds its long edges; taper narrows its top (x, z)."""
        hx, hy, hz = s[0] / 2, s[1] / 2, s[2] / 2
        if r <= 0:
            q = [(-hx, -hy, -hz), (hx, -hy, -hz), (hx, -hy, hz), (-hx, -hy, hz)] + [(x * taper[0], hy, z * taper[1]) for x, z in ((-hx, -hz), (hx, -hz), (hx, hz), (-hx, hz))]
            f = [(0, 1, 2, 3), (7, 6, 5, 4), (0, 4, 5, 1), (1, 5, 6, 2), (2, 6, 7, 3), (3, 7, 4, 0)]
            self._put(q, f, None, c, mat, yaw, pitch); return
        r = min(r, hx * .95, hy * .95, hz * .95); q, nn, f = [], [], []
        # A rounded box: a sphere's directions pushed out to the box's inner corners.
        dirs = []
        for face in range(6):
            grid = []
            ax = face // 2; sg = 1 if face % 2 else -1
            for a in (-1, 1):
                for i in range(k):
                    for b in (-1, 1):
                        for j in range(k):
                            u = math.radians(45 * i / (k - 1)) if a > 0 else math.radians(-45 + 45 * i / (k - 1))
                            w = math.radians(45 * j / (k - 1)) if b > 0 else math.radians(-45 + 45 * j / (k - 1))
                            d = np.zeros(3); d[ax] = sg; d[(ax + 1) % 3] = math.tan(u); d[(ax + 2) % 3] = math.tan(w); d /= np.linalg.norm(d)
                            core = np.zeros(3); core[ax] = sg; core[(ax + 1) % 3] = a; core[(ax + 2) % 3] = b
                            grid.append((core * (np.array([hx, hy, hz]) - r) + d * r, d))
            at = len(q); m = 2 * k
            for p, d in grid:
                p = p.copy(); t = (p[1] + hy) / (2 * hy); p[0] *= 1 + (taper[0] - 1) * t; p[2] *= 1 + (taper[1] - 1) * t
                q.append(p); nn.append(d)
            for i in range(m - 1):
                for j in range(m - 1):
                    g = (at + i * m + j, at + (i + 1) * m + j, at + (i + 1) * m + j + 1, at + i * m + j + 1)
                    f.append(g if sg > 0 else g[::-1])
        self._put(q, f, nn, c, mat, yaw, pitch)

    def _put(self, q, f, nn, c, mat, yaw, pitch):
        R = np.array(mathutils.Matrix.Rotation(math.radians(yaw), 3, 'Y') @ mathutils.Matrix.Rotation(math.radians(pitch), 3, 'X'))
        q = [R @ np.array(p, float) + np.array(c) for p in q]; nn = None if nn is None else [R @ np.array(x) for x in nn]
        self.add(q, f, mat, nn)

    def lathe(self, prof, c, axis, mat, n=32, flip=False):
        """Turns a profile [(along, radius)] about an axis ('x', 'y', 'z') through c."""
        prof = np.array(prof, float); m = len(prof)
        t = np.gradient(prof, axis=0); nr = np.stack([-t[:, 1], t[:, 0]], 1); nr /= np.maximum(1e-9, np.linalg.norm(nr, axis=1))[:, None]
        q, nn, f = [], [], []
        e = {'x': (0, 1, 2), 'y': (1, 2, 0), 'z': (2, 0, 1)}[axis]
        for i in range(n):
            a = 2 * math.pi * i / n; ca, sa = math.cos(a), math.sin(a)
            for (al, rr), (na, nrr) in zip(prof, nr):
                p = [0, 0, 0]; p[e[0]] = al; p[e[1]] = rr * ca; p[e[2]] = rr * sa
                w = [0, 0, 0]; w[e[0]] = na; w[e[1]] = nrr * ca; w[e[2]] = nrr * sa
                q.append(np.array(p) + np.array(c)); nn.append(np.array(w) * (-1 if flip else 1))
        for i in range(n):
            j = (i + 1) % n
            for k in range(m - 1):
                g = (i * m + k, i * m + k + 1, j * m + k + 1, j * m + k); f.append(g[::-1] if flip else g)
        self.add(q, f, mat, nn)

    def cyl(self, c, r, length, axis, mat, n=16, r2=None):
        h = length / 2; r2 = r if r2 is None else r2
        self.lathe([(-h, r), (h, r2)], c, axis, mat, n)
        self.lathe([(-h, 1e-4), (-h, r)], c, axis, mat, n); self.lathe([(h, r2), (h, 1e-4)], c, axis, mat, n)

    def ball(self, c, s, mat, n=12):
        prof = [(-math.cos(a), max(1e-4, math.sin(a))) for a in np.linspace(0, math.pi, n // 2 + 2)]
        o = Mesh(); o.lathe(prof, (0, 0, 0), 'y', mat, n)
        q = [np.array(p) * np.array(s) + np.array(c) for p in o.v]
        at = len(self.v); self.v += [tuple(p) for p in q]
        for f, nn in zip(o.f, o.n):
            self.f.append(tuple(at + i for i in f)); self.m.append(mat)
            k = [np.array(x) / np.array(s) for x in nn]; self.n.append(tuple(tuple(x / np.linalg.norm(x)) for x in k))

    def tube(self, pts, r, mat, n=8):
        pts = [np.array(p, float) for p in pts]; rings = []
        for i, p in enumerate(pts):
            t = pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]; t /= np.linalg.norm(t)
            u = np.cross(t, [0, 1, 0] if abs(t[1]) < .9 else [1, 0, 0]); u /= np.linalg.norm(u); w = np.cross(t, u)
            rings.append([(p + (u * math.cos(a) + w * math.sin(a)) * r, u * math.cos(a) + w * math.sin(a)) for a in np.linspace(0, 2 * math.pi, n, endpoint=False)])
        q = [x[0] for g in rings for x in g]; nn = [x[1] for g in rings for x in g]
        f = [(i * n + k, i * n + (k + 1) % n, (i + 1) * n + (k + 1) % n, (i + 1) * n + k) for i in range(len(pts) - 1) for k in range(n)]
        self.add(q, f, mat, nn)

    # ---- to Blender
    def object(self, name):
        me = bpy.data.meshes.new(name); names = sorted(set(self.m), key=lambda m: (m != 'Paint', m != 'Glass', m))
        nn = []; faces = []
        for f, n in zip(self.f, self.n):  # each face turned to agree with its normals
            a, b, c = (np.array(self.v[f[i]]) for i in (0, 1, 2)); g = np.cross(b - a, c - a)
            if len(f) > 3: g = g + np.cross(c - a, np.array(self.v[f[3]]) - a)
            L = np.linalg.norm(g); g = g / L if L > 1e-14 else np.array([0, 1., 0])
            if n is None: n = (tuple(g),) * len(f); faces.append(f); nn += n; continue
            if np.dot(g, np.sum(n, axis=0)) < 0: f = f[::-1]; n = n[::-1]
            faces.append(f); nn += n
        # Points in the same place become one, so the file holds each corner once.
        seen, where, pts = {}, [], []
        for p in self.v:
            k = (round(p[0], 5), round(p[1], 5), round(p[2], 5))
            if k not in seen: seen[k] = len(pts); pts.append(p)
            where.append(seen[k])
        keep = [len({where[i] for i in f}) == len(f) for f in faces]; mats = [m for m, k in zip(self.m, keep) if k]
        # Blender's x is the game's -x and its y the game's -z: a mirror image, so the winding flips.
        me.from_pydata([V(p) for p in pts], [], [tuple(where[i] for i in f)[::-1] for f, k in zip(faces, keep) if k])
        rev, at = [], 0
        for f, k in zip(faces, keep):
            if k: rev += [V(x) for x in nn[at:at + len(f)][::-1]]
            at += len(f)
        for m in names: me.materials.append(material(m))
        me.polygons.foreach_set('material_index', [names.index(m) for m in mats]); me.polygons.foreach_set('use_smooth', [True] * len(mats))
        me.normals_split_custom_set(rev)
        o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o)
        return o


def material(name):
    if name in bpy.data.materials: return bpy.data.materials[name]
    c, metal, rough = COLORS[name]; m = bpy.data.materials.new(name); m.use_nodes = True
    b = m.node_tree.nodes['Principled BSDF']; b.inputs['Base Color'].default_value = (*c, 1); b.inputs['Metallic'].default_value = metal; b.inputs['Roughness'].default_value = rough
    if name == 'Glass': b.inputs['Alpha'].default_value = .5
    return m


# ------------------------------------------------------------------------------------------------ the body's skin
class Skin:
    """
    A smooth closed body: at each station along the car a cross-section through named lines (floor, sill, crease, belt, the
    glass's foot, the roof rail, the middle), each line a curve in side view and plan view, so hood, windshield, roof and
    trunk are one surface, as a pressed body's are.
    """
    def __init__(self, L, W, top, rail, foot, belt, crease, sill, floor, plan, railx, tumble=.30, inset=.055, res=1.0, crown=2.2, sillin=.05, beltin=.02, soft=1.0):
        self.L, self.W = L, W
        self.top, self.rail, self.foot, self.belt, self.crease, self.sill, self.floor, self.plan, self.railx = (Curve(c) for c in (top, rail, foot, belt, crease, sill, floor, plan, railx))
        self.tumble, self.inset, self.res, self.crown, self.sillin, self.beltin, self.soft = tumble, inset, res, crown, sillin, beltin, soft
        d = np.linspace(0, L, 4000); s = np.zeros_like(d)
        for c, k in ((self.top, 1), (self.rail, .8), (lambda x: self.plan(x) * W / 2, 1)): s += k * np.abs(np.gradient(c(d), d))
        w = np.minimum(np.sqrt(1 + s ** 2), 60); w = w + 2.2 * np.abs(np.gradient(np.convolve(s, np.ones(40) / 40, 'same'), d)) ** .5; a = np.concatenate([[0], np.cumsum((w[1:] + w[:-1]) / 2)]); a /= a[-1]
        n = int(62 * res); self.st = np.interp(np.linspace(0, 1, n), a, d)
        self.grid = np.array([self.section(x) for x in self.st])  # stations x points x (x, y)
        self._mesh()

    def keys(self, d):
        w = self.W / 2 * self.plan(d); yt, yr = self.top(d), self.rail(d); yr = min(yr, yt - .004)
        yf = self.floor(d); yg = min(self.foot(d), yr - .006); yb = min(self.belt(d), yg - .012); yc = min(self.crease(d), yb - .05); ys = min(self.sill(d), yc - .05); yf = min(yf, ys - .03)
        xg = w - self.beltin - self.inset; xr = min(self.railx(d) * w, xg - max(.015, (yr - yg) * self.tumble))
        return [(0, yf), (w * .86, yf), (w - self.sillin, ys), (w, yc), (w - self.beltin, yb), (xg, yg), (xr, yr), (0, yt)]

    def section(self, d):
        K = [np.array(k, float) for k in self.keys(d)]; q = [K[0]]
        c = 5 if self.res >= .8 else 3 if self.res >= .45 else 1
        R = [0, .05, .05, .16, .045, .035, .085, 0]
        def corner(i):
            a, b, e = K[i - 1], K[i], K[i + 1]; la, le = np.linalg.norm(a - b), np.linalg.norm(e - b)
            ra, re = min(R[i] * self.soft, la * .45), min(R[i] * self.soft, le * .45); p, r = b + (a - b) / max(la, 1e-6) * ra, b + (e - b) / max(le, 1e-6) * re
            if c == 1: return [b]
            return [(1 - t) ** 2 * p + 2 * t * (1 - t) * b + t * t * r for t in np.linspace(0, 1, c)]
        for i in range(1, 7):
            k = corner(i)
            if i in (3, 4, 6) and c > 1:  # panels between corners bow outward a touch
                a, b = q[-1], k[0]; n = np.array([b[1] - a[1], -(b[0] - a[0])]); bow = {3: .012, 4: .006, 6: .035}[i]
                m = 2 if c == 3 else 3
                for t in np.linspace(0, 1, m + 2)[1:-1]: q.append(a + (b - a) * t + n * bow * 4 * t * (1 - t))
            q += k
        xr, yr = q[-1]; yt = K[7][1]; m = 7 if c == 5 else 3 if c == 3 else 2
        for t in np.linspace(0, 1, m + 1)[1:]: x = xr * (1 - t); q.append(np.array([x, yr + (yt - yr) * (1 - (x / xr) ** self.crown)]))
        return np.array(q)

    def _mesh(self):
        g = self.grid; n, m = g.shape[:2]; z = self.L / 2 - self.st
        R = np.concatenate([np.stack([g[:, :, 0], g[:, :, 1], np.repeat(z[:, None], m, 1)], 2), np.stack([-g[:, ::-1, 0], g[:, ::-1, 1], np.repeat(z[:, None], m, 1)], 2)[:, 1:-1]], 1)
        m2 = R.shape[1]; v = R.reshape(-1, 3); f = []
        for i in range(n - 1):
            for k in range(m2): j = (k + 1) % m2; f.append((i * m2 + k, i * m2 + j, (i + 1) * m2 + j, (i + 1) * m2 + k))
        # The ends: strips across from side to side, not one big fan.
        for i, turn in ((0, False), (n - 1, True)):
            for k in range(m - 1):
                a, b = i * m2 + k, i * m2 + k + 1; e, h = i * m2 + (m2 - k) % m2, i * m2 + (m2 - k - 1) % m2
                q = tuple(dict.fromkeys((a, b, h, e)))
                if len(q) > 2: f.append(q if turn else q[::-1])
        nn = np.zeros_like(v); 
        for q in f:
            a, b, c = v[q[0]], v[q[1]], v[q[2]]; x = np.cross(b - a, c - a)
            if len(q) == 4: x = x + np.cross(c - a, v[q[3]] - a)
            for i in q: nn[i] += x
        ln = np.linalg.norm(nn, axis=1); nn /= np.maximum(ln, 1e-12)[:, None]
        mid = v.mean(0)
        if np.sum((v - mid) * nn) < 0: f = [q[::-1] for q in f]; nn = -nn
        self.v, self.f, self.n = v, f, nn
        self.tree = BVHTree.FromPolygons([Vector(p) for p in v], f); self.trisplit = f

    def hit(self, o, d, reach=9):
        """The surface along a ray: the point and its smooth normal."""
        p, n, i, _ = self.tree.ray_cast(Vector(o), Vector(d), reach)
        return None if p is None else (np.array(p), self.normal(p, i))

    def normal(self, p, i):
        q = self.f[i]; w = np.array([1 / max(1e-5, np.linalg.norm(np.array(p) - self.v[k])) ** 1.5 for k in q]); n = (self.n[list(q)] * w[:, None]).sum(0)
        # Weighted by area across the quad (smooth from corner to corner).
        a, b = [], []
        if len(q) == 4:
            P = [self.v[k] for k in q]; e1, e2 = (P[1] - P[0]), (P[3] - P[0]); r = np.array(p) - P[0]
            l1, l2 = np.dot(e1, e1), np.dot(e2, e2)
            if l1 > 1e-10 and l2 > 1e-10:
                c = np.dot(e1, e2); D = l1 * l2 - c * c
                if D > 1e-14:
                    u = np.clip((np.dot(r, e1) * l2 - np.dot(r, e2) * c) / D, 0, 1); t = np.clip((np.dot(r, e2) * l1 - np.dot(r, e1) * c) / D, 0, 1)
                    N = self.n[list(q)]; n = (1 - u) * (1 - t) * N[0] + u * (1 - t) * N[1] + u * t * N[2] + (1 - u) * t * N[3]
        L = np.linalg.norm(n); return n / L if L > 1e-9 else np.array([0, 1., 0])

    # ---- flat drawings laid onto the body
    def side(self, s):
        """Seen from the side (s = -1 the driver's): points are (d, y)."""
        return lambda u, w: ((s * 3, w, self.L / 2 - u), (-s, 0, 0))

    def above(self):
        """Seen from above: points are (x, d)."""
        return lambda u, w: ((u, 6, self.L / 2 - w), (0, -1, 0))

    def around(self, end, h=None):
        """Round an end of the car, following its corners: points are (metres round from the middle, y). end 'front' or 'rear'."""
        dd = np.linspace(0, min(1.6, self.L * .35), 400); d = dd if end == 'front' else self.L - dd
        w = np.array([self.keys(x)[3][0] for x in d]) * .985; p = np.stack([w, dd], 1); p = np.concatenate([[[0, 0]], p])
        s = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(p, axis=0), axis=1))]); ss = np.linspace(0, s[-1], 300)
        x, e = np.interp(ss, s, p[:, 0]), np.interp(ss, s, p[:, 1]); k = np.hanning(41); k /= k.sum()
        ang = np.unwrap(np.arctan2(np.gradient(e), np.gradient(x))); ang = np.convolve(np.pad(ang, 20, 'edge'), k, 'valid')
        def f(u, y):
            a = abs(u); X, E, A = (np.interp(a, ss, q) for q in (x, e, ang)); nx, ne = math.sin(A), -math.cos(A)  # outward, in (x, metres in from the end)
            sg = 1 if u >= 0 else -1; z = (self.L / 2 - E) if end == 'front' else (-self.L / 2 + E); nz = -ne if end == 'front' else ne
            return ((sg * (X + nx * .7), y, z + nz * .7), (-sg * nx, 0, -nz))
        f.reach = s[-1]; f.corner = float(np.interp(math.radians(45), ang, ss)); return f

    def plane(self, d0, y0, d1, y1):
        """Square on to a sloping pane from (d0, y0) at its foot to (d1, y1) at its top: points are (x, metres up the slope)."""
        a, b = np.array([0, y0, self.L / 2 - d0]), np.array([0, y1, self.L / 2 - d1]); t = (b - a) / np.linalg.norm(b - a); n = np.cross(t, [1, 0, 0]); n = n if n[1] > 0 else -n
        if abs(n[1]) < 1e-3: n = np.array([0, 0, 1 if d0 < d1 else -1.])
        f = lambda u, w: (tuple(a + t * w + np.array([u, 0, 0]) + n * 1.2), tuple(-n)); f.length = float(np.linalg.norm(b - a)); f.axes = (a, t, n); return f

    def lay(self, out, frame, shape, mat, off=.003, step=.07, grow=0, hold=False):
        """Lays a flat shape (shapely) onto the body, off metres proud of it."""
        for g in polys(shape if grow == 0 else shape.buffer(grow)):
            q, w = cdt(g, step / max(.35, min(1, self.res)))
            if not w: continue
            P, N, ok = [], [], []
            for u, t in q:
                o, d = frame(u, t); h = self.hit(o, d)
                if h is None or np.dot(h[1], d) > -.02: ok.append(False); P.append((0, 0, 0)); N.append((0, 1, 0)); continue
                ok.append(True); P.append(h[0] + h[1] * off); N.append(h[1])
            w = [f for f in w if all(ok[i] for i in f) and max(np.linalg.norm(np.array(P[f[i]]) - np.array(P[f[i - 1]])) for i in range(3)) < step * 7 + .12]
            use = sorted({i for f in w for i in f}); at = {i: k for k, i in enumerate(use)}
            out.add([P[i] for i in use], [tuple(at[i] for i in f) for f in w], mat, [N[i] for i in use])


def cdt(g, step):
    """Triangles for a shape (holes too), with points inside about every step metres so it can bend."""
    from shapely import segmentize, points, contains
    from shapely.prepared import prep
    g = segmentize(g.simplify(.0008), step); pts, edges = [], []
    for ring in [g.exterior, *g.interiors]:
        c = list(ring.coords)[:-1]; a = len(pts); pts += c; edges += [(a + i, a + (i + 1) % len(c)) for i in range(len(c))]
    x0, y0, x1, y1 = g.bounds; inner = g.buffer(-step * .45)
    if not inner.is_empty:
        X, Y = np.meshgrid(np.arange(x0 + step * .5, x1, step), np.arange(y0 + step * .5, y1, step)); q = np.stack([X.ravel(), Y.ravel()], 1)
        if len(q): pts += [tuple(p) for p in q[contains(inner, points(q))]]
    v, _, f, *_ = delaunay_2d_cdt([Vector(p[:2]) for p in pts], edges, [], 0, 1e-6)
    ok = prep(g.buffer(1e-6)); from shapely.geometry import Point
    f = [t for t in f if len(t) == 3 and ok.contains(Point((v[t[0]][0] + v[t[1]][0] + v[t[2]][0]) / 3, (v[t[0]][1] + v[t[1]][1] + v[t[2]][1]) / 3))]
    return [tuple(p) for p in v], f


# ------------------------------------------------------------------------------------------------ cutting openings
def solid(v, f, mat):
    me = bpy.data.meshes.new('solid'); me.from_pydata([tuple(p) for p in v], [], f); me.materials.append(material(mat)); me.update()
    o = bpy.data.objects.new('solid', me); bpy.context.scene.collection.objects.link(o); return o


def prism(shape, frame_points, mat='Under'):
    """A solid from a flat outline: frame_points(u, w, 0 or 1) gives its two ends."""
    c = list(shape.simplify(.002).exterior.coords)[:-1]; n = len(c); v = [frame_points(u, w, 0) for u, w in c] + [frame_points(u, w, 1) for u, w in c]
    f = [tuple(range(n)), tuple(range(2 * n - 1, n - 1, -1))] + [(i, n + i, n + (i + 1) % n, (i + 1) % n) for i in range(n)]
    o = solid(v, f, mat); outward(o); return o


def outward(o):
    import bmesh
    b = bmesh.new(); b.from_mesh(o.data); bmesh.ops.recalc_face_normals(b, faces=b.faces); b.to_mesh(o.data); b.free()


def carve(skin, cutters, out, mat='Paint'):
    """The skin with the cutters taken out of it, its curves shaded as they were before the cuts."""
    body = solid(skin.v, skin.f, mat); outward(body)
    for c in cutters:
        for m in c.data.materials:
            if m.name not in [x.name for x in body.data.materials]: body.data.materials.append(m)
        md = body.modifiers.new('cut', 'BOOLEAN'); md.operation = 'DIFFERENCE'; md.object = c; md.solver = 'MANIFOLD'; md.material_mode = 'TRANSFER'
    dg = bpy.context.evaluated_depsgraph_get(); e = body.evaluated_get(dg); me = e.to_mesh(); me.calc_loop_triangles()
    names = [m.name for m in me.materials]; V3 = [np.array(p.co) for p in me.vertices]; made = {}
    for p in me.polygons:
        q = list(p.vertices); m = names[p.material_index]; c = np.array(p.center); near = skin.tree.find_nearest(Vector(c))
        if m == mat and near[0] is not None and near[3] < .004:
            made.setdefault(m, []).append((q, True))
        else: made.setdefault(m, []).append((q, False))
    tri = {}
    for t in me.loop_triangles: tri.setdefault(t.polygon_index, []).append(tuple(t.vertices))
    for p in me.polygons:
        m = names[p.material_index]; c = np.array(p.center); near = skin.tree.find_nearest(Vector(c)); smooth = m == mat and near[3] is not None and near[3] < .004
        for t in tri.get(p.index, []):
            if smooth:
                nn = []
                for i in t:
                    h = skin.tree.find_nearest(Vector(V3[i])); nn.append(skin.normal(h[0], h[2]))
                out.add([V3[i] for i in t], [(0, 1, 2)], m, nn)
            else:
                k = np.array(p.normal); out.add([V3[i] for i in t], [(0, 1, 2)], m if m != mat else 'Black', [k] * 3)
    e.to_mesh_clear(); bpy.data.objects.remove(body)
    for c in cutters: bpy.data.objects.remove(c)
