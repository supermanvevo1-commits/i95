# The surface of the game's people (7c.1b): skin with age, relief and stubble; hair, brows and beards of strand cards; clothes with
# seams, folds, pockets, collars, zips and hoods. build_people.py makes the bodies and calls this. Everything is painted by where
# a point lies on that person, into a color picture and a relief (normal) picture made from heights in metres.
import bpy, bmesh, math, os, glob
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

# MakeHuman's own free pictures (CC0): photographed skin and hair, laid out for this body. Unpacked by hand from the packs named in ASSET_CREDITS.md;
# without them the people are still built, with painted skin and our own strands.
PACK = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'Downloads', 'makehuman', 'x')
def pixels(path, N):
    im = bpy.data.images.load(path); im.scale(N, N) if tuple(im.size) != (N, N) else None; a = np.empty(N * N * 4, np.float32); im.pixels.foreach_get(a); bpy.data.images.remove(im); return a.reshape(N, N, 4)
def photo(name, N):
    f = [q for q in glob.glob(os.path.join(PACK, 'skins', name, '*.png')) if not any(b in q for b in ('NRM', 'SPEC'))]; return pixels(max(f, key=os.path.getsize), N) if f else None

def srgb(h): h = h.lstrip('#'); return np.array([int(h[i:i+2], 16) / 255 for i in (0, 2, 4)])
_table = np.random.default_rng(11).random((64, 64, 64)).astype(np.float32) * 2 - 1
def noise3(p, f):
    """Smooth noise (-1 to 1) at many points; f is how many bumps to the metre, one number or one for each axis."""
    q = p[:, :3] * np.asarray(f, np.float32) + 100.; i = np.floor(q).astype(int); t = q - i; t = t * t * (3 - 2 * t); i &= 63; j = (i + 1) & 63; r = 0.
    for a in (0, 1):
        for b in (0, 1):
            for c in (0, 1): r = r + _table[(j if a else i)[:, 0], (j if b else i)[:, 1], (j if c else i)[:, 2]] * (t[:, 0] if a else 1 - t[:, 0]) * (t[:, 1] if b else 1 - t[:, 1]) * (t[:, 2] if c else 1 - t[:, 2])
    return r
def step(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
def bell(d, w): return np.exp(-(d / w) ** 2)

class Atlas:
    """A mesh's picture as a list of points: each covered pixel knows where on the body it is."""
    def __init__(s, me, att, faces, N):
        s.N = N; uv = np.empty(len(me.loops) * 2, np.float32); me.uv_layers.active.data.foreach_get('uv', uv); uv = uv.reshape(-1, 2) * N; li = np.empty(len(me.loops), int); me.loops.foreach_get('vertex_index', li)
        A = np.zeros((N, N, att.shape[1]), np.float32); done = np.zeros((N, N), bool); some = np.zeros((N, N), bool); me.calc_loop_triangles()
        for tri in me.loop_triangles:
            if not faces[tri.polygon_index]: continue
            l = list(tri.loops); q = uv[l]; a = att[li[l]]; x0, y0 = np.maximum(np.floor(q.min(0) - 2.5).astype(int), 0); x1, y1 = np.minimum(np.ceil(q.max(0) + 2.5).astype(int), N - 1)
            if x1 < x0 or y1 < y0: continue
            d = (q[1, 1] - q[2, 1]) * (q[0, 0] - q[2, 0]) + (q[2, 0] - q[1, 0]) * (q[0, 1] - q[2, 1])
            if abs(d) < 1e-9: continue
            X, Y = np.meshgrid(np.arange(x0, x1 + 1) + .5, np.arange(y0, y1 + 1) + .5)
            w0 = ((q[1, 1] - q[2, 1]) * (X - q[2, 0]) + (q[2, 0] - q[1, 0]) * (Y - q[2, 1])) / d; w1 = ((q[2, 1] - q[0, 1]) * (X - q[2, 0]) + (q[0, 0] - q[2, 0]) * (Y - q[2, 1])) / d; w = np.stack([w0, w1, 1 - w0 - w1], -1); lo = w.min(-1)
            inside = lo > -.001; size = max(1., math.sqrt(abs(d))); near = (lo > -5. / size) & ~some[y0:y1+1, x0:x1+1]; use = inside | near; A[y0:y1+1, x0:x1+1][use] = (w @ a)[use]; some[y0:y1+1, x0:x1+1] |= use; done[y0:y1+1, x0:x1+1] |= inside
        s.at = np.nonzero(some.ravel())[0]; s.v = A.reshape(N * N, -1)[s.at]; s.some = some
        P = A[..., :3]; s.mx = np.linalg.norm(np.gradient(P, axis=1), axis=-1); s.my = np.linalg.norm(np.gradient(P, axis=0), axis=-1); good = s.mx[done]; s.mid = float(np.median(good)) if len(good) else 1e-3
    def color(s, name, c, under):
        a = np.ones((s.N * s.N, 3), np.float32) * np.asarray(under, np.float32); a[s.at] = c; return picture(name, a.reshape(s.N, s.N, 3))
    def relief(s, name, h, most=1.6):
        """Heights (m) to a normal map: the slope per metre, whatever size each patch has in the picture."""
        H = np.zeros(s.N * s.N, np.float32); H[s.at] = h; H = H.reshape(s.N, s.N); dy, dx = np.gradient(H); ok = s.some & np.roll(s.some, 1, 0) & np.roll(s.some, -1, 0) & np.roll(s.some, 1, 1) & np.roll(s.some, -1, 1)
        gx = np.where(ok, dx / np.clip(s.mx, s.mid * .3, s.mid * 4), 0); gy = np.where(ok, dy / np.clip(s.my, s.mid * .3, s.mid * 4), 0); gx = np.clip(gx, -most, most); gy = np.clip(gy, -most, most)
        n = np.stack([-gx, -gy, np.ones_like(gx)], -1); n /= np.linalg.norm(n, axis=-1, keepdims=True); return picture(name, n * .5 + .5, True)

def picture(name, a, data=False, alpha=None):
    h, w = a.shape[:2]; im = bpy.data.images.new(name, w, h, alpha=alpha is not None); 
    if data: im.colorspace_settings.name = 'Non-Color'
    px = np.ones((h, w, 4), np.float32); px[..., :3] = np.clip(a, 0, 1)
    if alpha is not None: px[..., 3] = alpha
    im.pixels.foreach_set(px.ravel()); im.pack(); return im

def material(name, tex, relief=None, rough=.7, metal=0., both=False, cut=False):
    m = bpy.data.materials.new(name); m.use_nodes = True; m.use_backface_culling = not both; t = m.node_tree; b = next(n for n in t.nodes if n.type == 'BSDF_PRINCIPLED'); b.inputs['Roughness'].default_value = rough; b.inputs['Metallic'].default_value = metal
    i = t.nodes.new('ShaderNodeTexImage'); i.image = tex; t.links.new(i.outputs['Color'], b.inputs['Base Color'])
    if cut: g = t.nodes.new('ShaderNodeMath'); g.operation = 'GREATER_THAN'; g.inputs[1].default_value = .4; t.links.new(i.outputs['Alpha'], g.inputs[0]); t.links.new(g.outputs[0], b.inputs['Alpha'])
    if relief is not None: r = t.nodes.new('ShaderNodeTexImage'); r.image = relief; n = t.nodes.new('ShaderNodeNormalMap'); t.links.new(r.outputs['Color'], n.inputs['Color']); t.links.new(n.outputs['Normal'], b.inputs['Normal'])
    return m

# ================================================================================================ skin
def polyline(px, pz, pts):
    """Distance to a line through points, and how far along it (0-1)."""
    best = np.full(len(px), 9., np.float32); along = np.zeros(len(px), np.float32); pts = [np.array(q, float) for q in pts]; n = len(pts) - 1
    for i in range(n):
        a, b = pts[i], pts[i + 1]; d = b - a; t = np.clip(((px - a[0]) * d[0] + (pz - a[1]) * d[1]) / max(1e-12, d @ d), 0, 1); r = np.hypot(px - a[0] - d[0] * t, pz - a[1] - d[1] * t); m = r < best; best[m] = r[m]; along[m] = (i + t[m]) / n
    return best, along

def skin(s, mask, old=None):
    """The skin's color and relief. With old (a painted picture, NxNx3) the face stays as it was painted and only the hands and the grain are added."""
    me = s.base.data; me.calc_loop_triangles(); N = old.shape[0] if old is not None else 2048; nr = np.empty(len(me.vertices) * 3); me.vertices.foreach_get('normal', nr); nr = nr.reshape(-1, 3)
    att = np.concatenate([s.co, nr] + [s.groups[g][:, None] for g in ('lips', 'fingernails', 'ears', 'scalp')], 1).astype(np.float32); at = Atlas(me, att, [all(mask[v] for v in p.vertices) for p in me.polygons], N)
    p, V, k, e = s.p, at.v, s.k, s.eye[0]; x, y, z = V[:, 0], V[:, 1], V[:, 2]; nrm = V[:, 3:6]; base = srgb(p['skin']); f = p.get('face', {}); age = f.get('age', p.get('lines', 0)); h = np.zeros(len(V), np.float32); R = s.R
    mix = lambda c, col, a: c * (1 - np.clip(a, 0, 1)[:, None]) + np.asarray(col, np.float32) * np.clip(a, 0, 1)[:, None]
    n1, n2, n3 = noise3(V, 28), noise3(V, 85), noise3(V, 260); pores = noise3(V, 900) + .6 * noise3(V, 1700)
    red = base * np.array([1.08, .72, .66]); head = step(s.head_line() - .004, s.head_line() + .004, z)
    if old is not None: c = old.reshape(-1, 3)[at.at].astype(np.float32); c = c * (1 + .02 * n2 + .014 * pores)[:, None]
    else:
        c = np.ones((len(V), 3), np.float32) * base * (1 + .035 * n1 + .03 * n2 + .03 * n3)[:, None]; c = mix(c, base * np.array([1.05, .86, .80]), .5 * step(-.1, .7, n1 + .5 * n2)); c *= (1 + .025 * pores)[:, None]
        shot = photo(f['photo'], N) if 'photo' in f else None; paint_k = 1.
        if shot is not None: # the photographed skin, in this person's own tone
            if hasattr(s, 'uvbox'): # the head has the picture to itself: read the photograph where that part of it was
                px_, py_ = (at.at % N + .5) / N, (at.at // N + .5) / N; fx, fy = np.zeros(len(px_)), np.zeros(len(px_))
                for y0_, y1_, lo_, size_ in s.uvbox: on_ = (py_ > y0_ - .005) & (py_ < y1_ + .005); fx[on_] = (lo_[0] + px_[on_] * size_[0]) * N - .5; fy[on_] = (lo_[1] + (py_[on_] - y0_) / (y1_ - y0_) * size_[1]) * N - .5
                fx, fy = np.clip(fx, 0, N - 1.001), np.clip(fy, 0, N - 1.001); ix_, iy_ = fx.astype(int), fy.astype(int); tx, ty = (fx - ix_)[:, None], (fy - iy_)[:, None]; g_ = shot[..., :3]; c0 = (g_[iy_, ix_] * (1 - tx) + g_[iy_, ix_ + 1] * tx) * (1 - ty) + (g_[iy_ + 1, ix_] * (1 - tx) + g_[iy_ + 1, ix_ + 1] * tx) * ty
            else: c0 = shot.reshape(-1, 4)[at.at, :3]
            cheek = (np.abs(np.abs(x) - .036 * k) < .016 * k) & (np.abs(z - e.z + .035 * k) < .016 * k) & (y < s.mid.y - .03); tone = np.median(c0[cheek], 0); rest = z < s.neck_z - .02; own = np.where(rest[:, None], np.median(c0[rest], 0) if rest.any() else tone, tone)
            q_ = np.clip(c0 / own, .3, 1.55) ** f.get('deep', 1.); c = base * q_ * (1 + .012 * n2 + .012 * pores)[:, None]; paint_k = .45
        U = np.arctan2(x, -(y - s.mid.y)) * R; front = step(.15, -.35, nrm[:, 1]) * head; face = step(1.75 * R, 1.35 * R, np.abs(U)) * head; Us = lambda q: math.atan2(q[0], -(q[1] - s.mid.y)) * R
        # What sits where on this face.
        co = s.co; lipz = (s.lip[0][2] + s.lip[1][2]) / 2; lp = co[s.groups['lips']]; corner = Us(lp[lp[:, 0].argmax()]); mid = co[(np.abs(co[:, 0]) < .008 * k) & (co[:, 2] > lipz + .01 * k) & (co[:, 2] < e.z) & s.groups['body']]; tip = mid[mid[:, 1].argmin()]; wing = .0165 * k; eu = Us(e + Vector((0, -s.eye_r, 0))); a_ = np.abs(U)
        spot = lambda cx, cz, rx, rz: bell((a_ - cx) / rx, 1) * bell((z - cz) / rz, 1) * face
        # Blood near the surface: cheeks, nose, ears, chin; paler and yellower on the brow; men's jaws a little blue.
        c = mix(c, red, .34 * paint_k * f.get('flush', 1) * spot(.036 * k, tip[2] + .006 * k, .017 * k, .014 * k)); c = mix(c, red, .42 * paint_k * spot(0, tip[2], .013 * k, .011 * k)); c = mix(c, red, .4 * paint_k * V[:, 8]); c = mix(c, red, .2 * spot(0, s.chin + .008 * k, .014 * k, .009 * k)); c = mix(c, base * np.array([1.05, 1.02, .93]), .4 * spot(0, e.z + .055 * k, .05 * k, .022 * k))
        c = mix(c, base * np.array([.70, .60, .62]), f.get('tired', .3) * spot(eu - .002 * k, e.z - .0125 * k, .0145 * k, .0055 * k)); c = mix(c, base * .62, .5 * spot(eu * .62, e.z + .004 * k, .006 * k, .009 * k))  # under the eyes, the inner corners
        c = mix(c, base * .66, .5 * step(s.chin + .012, s.chin - .03, z) * front * step(s.neck_z - .05, s.neck_z, z))
        c = mix(c, base * .5, .55 * bell(np.hypot((a_ - .0085 * k) / 1.5, z - tip[2] + .006 * k), .0034 * k) * face) # nostrils' shade
        if 'shadow' in p: c = mix(c, srgb(p['shadow']), .42 * spot(eu, e.z + .0105 * k, .016 * k, .0055 * k))
        ring = np.hypot((a_ - eu) / 1.5, (z - e.z) * 1.08); c = mix(c, base * .30 if 'lash' in p else base * .48, (.85 if 'lash' in p else .5) * bell(ring - .0098 * k, .0013 * k) * np.where(z > e.z, 1., .4) * face)
        # Lines: (points, width, depth) on each half, with one side never quite the other's mirror.
        rng = np.random.default_rng(sum(map(ord, s.id))); lines = []
        def line(pts, w, d, both=True):
            if len(pts) > 2: # a curve through its points
                q_ = [pts[0]] + list(pts) + [pts[-1]]; pts = [tuple(.5 * (2 * b[i] + (c[i] - a[i]) * t + (2 * a[i] - 5 * b[i] + 4 * c[i] - d_[i]) * t * t + (3 * b[i] - a[i] - 3 * c[i] + d_[i]) * t ** 3) for i in (0, 1)) for a, b, c, d_ in zip(q_, q_[1:], q_[2:], q_[3:]) for t in (0, .33, .67)] + [pts[-1]]
            for sd in ((1, -1) if both else (1,)): j = rng.normal(0, .0007 * k, (1, 2)).repeat(len(pts), 0) + rng.normal(0, .00018 * k, (len(pts), 2)); lines.append((sd, [(q[0] * k + a, q[1] * k + b) for q, (a, b) in zip(pts, j)], w * k, d * rng.uniform(.75, 1.15)))
        q = lambda u_, z_: (u_ / k, z_ / k); E, T, Lz = e.z, tip[2], lipz; ou = eu + .0165 * k
        fold = f.get('smile', .35 + .65 * age); line([q(wing + .001 * k, T + .005 * k), q(wing + .008 * k, T - .006 * k), q(corner + .0080 * k, Lz + .008 * k), q(corner + .0090 * k, Lz - .004 * k)], .0016, .75 * fold)
        if age > .05:
            for zz, w in ((.045, .7), (.054, 1.), (.063, .85), (.071, .5)): pts = [q(u_ * k, E + (zz + .0022 * math.sin(u_ * 90 + zz * 900)) * k) for u_ in np.linspace(-.042, .042, 9)]; line(pts, .0012, .62 * age * w, False)
            for u0, w in ((.0062, 1.), (.0105, .5)): line([q(u0 * k, E + .008 * k), q((u0 + .001) * k, E + .017 * k), q((u0 - .0008) * k, E + .027 * k)], .0012, .55 * age * w)
            for ang, ln in ((38, .013), (16, .018), (-6, .019), (-28, .017), (-48, .012)): a = math.radians(ang); line([q(ou + .002 * k, E + .002 * k * math.sin(a)), q(ou + (.002 + ln * .5) * k, E + math.sin(a) * ln * .45 * k), q(ou + (.002 + ln) * k, E + math.sin(a) * ln * k - .002 * k)], .0009, .55 * age)
            for r_, w in ((.0150, 1.), (.0200, .8), (.0255, .45)): line([q(eu + math.cos(t) * r_ * 1.15 * k, E + math.sin(t) * r_ * .92 * k) for t in np.linspace(-2.75, -.55, 8)], .0010, .5 * age * w)
            line([q(corner + .003 * k, Lz - .003 * k), q(corner + .0065 * k, Lz - .013 * k), q(corner + .006 * k, Lz - .024 * k)], .0014, .6 * age)
            for i in range(5): line([q((.004 + i * .0055) * k, Lz + .0105 * k), q((.0045 + i * .0058) * k, Lz + .0065 * k)], .0006, .22 * age)
            for zz in (-.012, -.030, -.049): line([q(u_ * k, s.chin + zz * k - .035 * k + abs(u_) * .25 * k) for u_ in np.linspace(-.06, .06, 9)], .0016, .6 * age, False)
        fine = f.get('fine', 0)
        if fine: # what gives a face its drawing: the lid's fold, the wing of the nose, the groove under it, the lower lid
            line([q(eu + math.cos(t) * .0150 * k, E + .0008 * k + math.sin(t) * .0116 * k) for t in np.linspace(.42, 2.72, 9)], .0008, .42 * fine); line([q(eu + math.cos(t) * .0150 * k, E + math.sin(t) * .0112 * k) for t in np.linspace(-2.6, -.6, 8)], .0008, .34 * fine)
            wg = .0121 * k; line([q(wg - .0020 * k, T + .0085 * k), q(wg + .0008 * k, T + .0050 * k), q(wg + .0010 * k, T - .0005 * k), q(wg - .0014 * k, T - .0045 * k)], .0009, .55 * fine)
            ph = bell(a_ - .0042 * k, .0016 * k) * step(s.lip[1][2] - .001 * k, s.lip[1][2] + .003 * k, z) * step(T - .006 * k, T - .010 * k, z) * face; h += .0006 * fine * ph; c *= (1 + .07 * fine * ph)[:, None]
        for sd, pts, w, d in lines:
            dist, al = polyline(U * sd, z, pts); fade = np.sin(np.clip(al, 0.02, .98) * math.pi) ** .5 * (.65 + .35 * n2) * (face if pts[0][1] > s.chin else step(.2, -.2, nrm[:, 1])); g = bell(dist, w) * fade; h -= .0011 * d * g; h += .0005 * d * bell(dist - 2.1 * w, 1.3 * w) * fade; c = c * (1 - (.30 * d * g)[:, None] * np.array([.8, 1., 1.05]))
        # Loose skin: soft bags and hollows, spots.
        h += .0010 * age * spot(eu - .001 * k, E - .0165 * k, .0125 * k, .0045 * k) + age * .0005 * noise3(V, (140, 140, 60)) * face
        if age > .5: c = mix(c, base * np.array([.66, .52, .44]), .5 * step(.62, .8, noise3(V, 130)) * step(.0, .5, n1) * (age - .4))
        # Lips: their own fine creases, a softer edge, and only a tint unless they wear lipstick.
        lips = step(.2, .75, V[:, 6]); shine = f.get('lipstick', 0.); lc = srgb(p['lips']); lc = lc if shine else base * .35 + lc * .65; c = mix(c, lc * (1 + .05 * n3 + .05 * n2)[:, None], lips * (.80 if shine else .62 * paint_k)); c = mix(c, lc * .38, lips * bell(z - lipz, .0011 * k) * .85 * paint_k); h += lips * .00005 * np.sin(U * 2 * math.pi / (.0019 * k) + 5 * n2 + 3 * n3) * (1 + n2)
        if fine: # lips: broken vertical creases, a lit edge, fuller color at the middle
            cr = np.abs(noise3(np.stack([U * 1., z * .16, y * .0], 1), 620)) ** .6; h -= lips * .00016 * (1 - cr) * fine; c *= (1 - .16 * fine * lips * (1 - cr) ** 2)[:, None]; edge_ = step(.05, .35, V[:, 6]) * step(.75, .35, V[:, 6]); c = mix(c, base * 1.10, .35 * fine * edge_ * step(lipz, lipz + .003 * k, z)); c = mix(c, lc * 1.14, .30 * fine * lips * bell(U, .012 * k) * step(lipz, lipz - .003 * k, z)); h += .0010 * fine * noise3(V, 1400) * .05 * face
        # Jaw: stubble or the ground a beard grows from.
        up = np.interp(a_, [0, corner, corner + .02 * k, 1.12 * R, 1.32 * R], [T - .008 * k, T - .008 * k, Lz + .012 * k, E - .020 * k, E - .006 * k]); jaw = step(up + .004 * k, up - .005 * k, z) * step(s.chin - .036 * k, s.chin - .010 * k, z) * step(1.42 * R, 1.26 * R, a_) * (1 - lips) * head; bald = bell(np.hypot((a_ - .011 * k) / 1.2, z - (s.lip[0][2] - .006 * k)), .0042 * k); jaw *= 1 - .7 * bald
        s.jaw = lambda q, no: 0
        if 'stubble' in p: grain = step(.05, .75, noise3(V, 1500) + .35 * noise3(V, 620)); c = mix(c, base * np.array([.72, .74, .80]), jaw * .42 * p['stubble'] * 1.6); c = mix(c, srgb(p['hc']) * .75, jaw * p['stubble'] * 1.35 * grain * (.75 + .25 * n2)); h += .00012 * jaw * grain
        if 'beard' in p: c = mix(c, srgb(p['beard']) * .55 + base * .12, jaw * .85)
        if 'freckles' in p: fr = step(.42, .72, noise3(V, 330) + .25 * noise3(V, 700)); c = mix(c, base * np.array([.76, .58, .45]), fr * .62 * p['freckles'] * np.clip(1.5 * spot(.024 * k, T + .012 * k, .030 * k, .018 * k) + .35 * spot(0, E + .05 * k, .05 * k, .02 * k), 0, 1))
        if 'scar' in p: d_, al = polyline(U, z, [(.040 * k, E + .036 * k), (.044 * k, E + .022 * k), (.0455 * k, E + .010 * k)]); g = bell(d_, .0011 * k) * face * (np.abs(al - .5) < .49); c = mix(c, base * np.array([1.14, 1.02, 1.0]), .7 * g); h -= .0005 * g
        # Brows: the skin under the hairs.
        B = brow(s); t = (a_ - B['gap'] * k) / (B['len'] * k); arch = e.z + brow_line(B, np.clip(t, 0, 1)) * k; half = B['thick'] * k * np.interp(np.clip(t, 0, 1), [0, .15, .6, 1], [.7, 1, .8, .25]); c = mix(c, srgb(p['brow']), np.clip(1.2 - np.abs(z - arch) / half, 0, 1) * step(-.06, .06, t) * step(1.04, .9, t) * face * (.62 * B['dens'] if not f.get('fine') else .56))
        style_ = p['hair']; el_ = np.arcsin(np.clip((V[:, :3] - np.array(s.mid)) / np.linalg.norm(V[:, :3] - np.array(s.mid), axis=1, keepdims=True), -1, 1)[:, 2]); s_hair = step(-.01, .10, el_ - np.interp(np.abs(np.arctan2(x, -(y - s.mid.y))), np.linspace(0, math.pi, 60), [hairline(p['hair'], q_) for q_ in np.linspace(0, math.pi, 60)]) + .05 * n2 + .04 * n3) * (1 - step(.3, .8, V[:, 8]))
        if p['hair'] != 'fringe': c = mix(c, srgb(p['hc']) * .62, s_hair * (.45 if style_ == 'braids' else .85))
    # ---- hands: knuckles, tendons, veins, nails; more of all of it with age
    # Their pads and palms are pinker, their backs carry the sun.
    hand_age = max(age, f.get('hands', .25)); 
    for qn, sg in (('l', 1), ('r', -1)):
        J = {b: np.array(s.J[b + '_' + qn][0]) for b in ('hand', 'index_01', 'middle_01', 'ring_01', 'pinky_01', 'thumb_01', 'lowerarm')}; side = x * sg > J['lowerarm'][0] * sg
        if not side.any(): continue
        P = V[:, :3]; w = J['hand']; along = J['middle_01'] - w; L = np.linalg.norm(along); along = along / L; across = J['index_01'] - J['pinky_01']; across -= along * (across @ along); across /= np.linalg.norm(across); back = np.cross(across, along) * sg; back = -back if back[2] < 0 else back; dorsal = side * step(.05, .55, nrm @ back)
        c = mix(c, red * 1.02, side * .22 * step(.1, -.5, nrm @ back) * step(-.02, .02, (P - w) @ along)); near = side * step(-.055, .0, (P - w) @ along)
        for fg in ('index', 'middle', 'ring', 'pinky'):
            a, b = w + along * L * .12 + across * (.3 * ((J[fg + '_01'] - w) @ across)), J[fg + '_01']; d = b - a; t = np.clip(((P - a) @ d) / (d @ d), 0, 1); off = np.linalg.norm(np.cross(P - a, d / np.linalg.norm(d)), axis=1) if False else np.abs((P - a - t[:, None] * d) @ across); g = bell(off, .0021) * dorsal * np.sin(np.clip(t, .02, .98) * math.pi) ** .6 * (np.linalg.norm(P - a - t[:, None] * d, axis=1) < .03); h += .0009 * (.25 + hand_age) * g; c = c * (1 + .05 * g * hand_age)[:, None]
            kn = np.linalg.norm(P - b - back * .008, axis=1); c = mix(c, red * .95, .32 * bell(kn, .009) * dorsal); h += .0004 * bell(kn, .008) * dorsal
        for fg in ('index', 'middle', 'ring', 'pinky', 'thumb'):
            for j in (2, 3):
                a, b = (np.array(v) for v in s.J['%s_0%d_%s' % (fg, j, qn)]); d = b - a; d /= np.linalg.norm(d); r = P - a; al = r @ d; off = np.linalg.norm(r - al[:, None] * d, axis=1); n_ = side * step(.017, .012, off); c = mix(c, red * .92, n_ * .26 * bell(al, .006))
                for o2, w2 in ((-.0052, .5), (-.0026, .9), (0, 1), (.0026, .9), (.0052, .5)): g = n_ * w2 * bell(al - o2 + .0006 * n3, .0006); c = c * (1 - (.20 + .22 * hand_age) * g)[:, None]; h -= .00028 * (.5 + hand_age) * g
        # Veins wander over the back of the hand and up the wrist.
        if hand_age > .3 or p['m'].get('gender', 0) > .5 and p['m']['weight'] < .5:
            u_, v_ = (P - w) @ across, (P - w) @ along
            for u0, u1, u2 in ((-.018, -.010, -.002), (.004, .010, .016), (.020, .012, .022)): d_, al = polyline(u_ + .002 * n1, v_, [(u0, -.075), (u0 * .6, -.02), (u1, .02), (u2, .05), (u2 + .004, .078)]); g = bell(d_, .0017) * dorsal * np.sin(np.clip(al, .02, .98) * math.pi) ** .5; h += .0007 * max(.35, hand_age) * g; c = mix(c, base * np.array([.78, .84, .92]), .26 * g)
        if hand_age > .5: c = mix(c, base * np.array([.68, .55, .46]), .45 * dorsal * step(.55, .75, noise3(V, 150)) * hand_age); h += .00035 * hand_age * dorsal * noise3(V, 420)
        nail = step(.35, .8, V[:, 7]) * side; c = mix(c, srgb(p['nails']) if 'nails' in p else base * .5 + np.array([.47, .36, .33]), nail * (.92 if 'nails' in p else .6))
        if 'nails' not in p: c = mix(c, base * .62, .5 * side * bell(V[:, 7] - .3, .12))
    if hand_age > .4: h += .00010 * hand_age * noise3(V, 520)
    if 'fade' in f: a_f = step(f['fade'][1], f['fade'][0], z); c = mix(c, base * (1 + .04 * noise3(V, 26) + .025 * pores)[:, None], a_f); h *= 1 - a_f # plain toward a seam with another skin
    h += .000035 * pores * (1 + age); return at.color('skin_' + s.id, c, base), at.relief('skinrelief_' + s.id, h)

# ================================================================================================ strands
BROW = dict(h=.0185, arch=.0075, peak=.62, slope=0., thick=.0042, len=.040, gap=.0125, dens=1., wild=.15)
def brow(s): return {**BROW, **s.p.get('face', {}).get('brow', {})}
def brow_line(B, t):
    """The brow's height over the eye from its inner end (0) to its tail (1)."""
    pk = B['peak']; rise = np.where(t < pk, np.sin(np.clip(t / pk, 0, 1) * math.pi / 2), 1 - 1.15 * np.clip((t - pk) / (1 - pk), 0, 1) ** 1.5); return B['h'] + B['arch'] * rise + B['slope'] * t

def strands(name, color, seed=1, thin=1., tip=None, N=512, lanes=4, gray=0.):
    """A picture of four locks side by side, root at the bottom, thinning to nothing at the tip."""
    rng = np.random.default_rng(seed); a = np.zeros((N, N), np.float32); v = np.zeros((N, N), np.float32); Y = np.arange(N) / N; W = N // lanes; g = np.zeros((N, N), np.float32)
    for L in range(lanes):
        for i in range(int(64 / thin)):
            x0 = rng.normal(.5, .19); x1 = .5 + (x0 - .5) * rng.uniform(.35, 1.1) + rng.normal(0, .06); bend = rng.normal(0, .05); end = rng.uniform(.62, 1.); w = rng.uniform(.9, 1.7) * N / 512; tone = rng.uniform(.80, 1.16); grey = rng.random() < gray
            xs = (x0 + (x1 - x0) * Y + bend * np.sin(Y * math.pi)) * W; 
            for yy in range(int(N * end)):
                ww = w * min(1., (end - Y[yy]) / .22 + .15); lo, hi = int(max(0, math.floor(xs[yy] - ww))), int(min(W - 1, math.ceil(xs[yy] + ww)))
                if hi < lo: continue
                r = np.arange(lo, hi + 1); cov = np.clip(ww + .5 - np.abs(r - xs[yy]), 0, 1); row = a[yy, L * W + lo:L * W + hi + 1]; put = cov >= row * .8; v[yy, L * W + lo:L * W + hi + 1][put] = tone; g[yy, L * W + lo:L * W + hi + 1][put] = grey; np.maximum(row, cov, out=row)
    c = srgb(color); t = c if tip is None else srgb(tip); G = Y[:, None, None]; col = (c * (1 - G) + t * G) * (.72 + .36 * np.clip(G * 3, 0, 1)); v = np.where(v > 0, v, .8); col = col * v[..., None]; col = np.where(g[..., None] > 0, np.array([.80, .79, .77]) * v[..., None] * .95, col); return picture(name, col, alpha=a)

class Cards:
    """Many flat locks as one mesh. Their light comes from the way the head's surface faces, so a mass of hair shades as one."""
    def __init__(s): s.v, s.f, s.uv, s.n = [], [], [], []
    def add(s, pts, width, nrm, lane, taper=.45, v0=0., v1=1., flat=True, root=1.):
        o = len(s.v); m = len(pts); u0, u1 = lane / 4 + .01, (lane + 1) / 4 - .01
        for i, p in enumerate(pts):
            d = (pts[min(i + 1, m - 1)] - pts[max(i - 1, 0)]); n = nrm[i]; side = d.cross(n); side = side.normalized() if side.length > 1e-9 else Vector((1, 0, 0)); t = i / (m - 1); w = width * (1 - taper * t ** 2) / 2 * min(1., root + i * .3); bow = n * width * .10
            if flat: s.v += [p - side * w, p + side * w]; s.uv += [(u0, v0 + (v1 - v0) * t), (u1, v0 + (v1 - v0) * t)]; s.n += [n - side * .3, n + side * .3]; continue
            s.v += [p - side * w - bow, p + n * width * .06, p + side * w - bow]; s.uv += [(u0, v0 + (v1 - v0) * t), ((u0 + u1) / 2, v0 + (v1 - v0) * t), (u1, v0 + (v1 - v0) * t)]; s.n += [n - side * .35, n, n + side * .35]
        for i in range(m - 1):
            if flat: a = o + i * 2; s.f.append((a, a + 1, a + 3, a + 2)); continue
            for j in (0, 1): a = o + i * 3 + j; s.f.append((a, a + 1, a + 4, a + 3))
    def mesh(s, name, mat):
        # Each lock has a back of its own, lit like its front: a renderer turns the light around on the back of a two-sided one, and it goes black.
        m0 = len(s.v); s.f += [tuple(i + m0 for i in reversed(f)) for f in s.f]; s.v = s.v + s.v; s.uv = s.uv + s.uv; s.n = s.n + s.n
        me = bpy.data.meshes.new(name); me.from_pydata([tuple(v) for v in s.v], [], s.f); me.materials.append(mat); l = me.uv_layers.new(name='UVMap'); vi = np.empty(len(me.loops), int); me.loops.foreach_get('vertex_index', vi); l.data.foreach_set('uv', np.array(s.uv, np.float32)[vi].ravel())
        for p in me.polygons: p.use_smooth = True
        me.normals_split_custom_set_from_vertices([tuple(n.normalized()) for n in s.n]); o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o); return o

def hair_mat(s, name, color, **kw): return material(name, strands(name.lower() + '_' + s.id, color, **kw), None, .74, both=False, cut=True)

def brows(s, weigh_head, copy_shape):
    """Each brow of small hairs: up at the inner end, lying outward along the rest. They ride on the face's own moving shapes."""
    B = brow(s); k = s.k; rng = np.random.default_rng(sum(map(ord, s.id)) + 3); C = Cards(); e = s.eye[0]
    for sg in (1, -1):
        n = int(190 * B['dens'])
        for i in range(n):
            t = rng.uniform(0, 1) ** .9; half = B['thick'] * np.interp(t, [0, .15, .6, 1], [.7, 1, .8, .22]); u = (B['gap'] + t * B['len']) * k; z = e.z + (float(brow_line(B, np.array(t))) + rng.uniform(-1, 1) * half) * k; q, d = s.on_face(u * sg, z)
            if q is None: continue
            lean = np.interp(t, [0, .25, .6, 1], [1.25, .7, .18, -.45]) + rng.normal(0, .12 + B['wild']); out = Vector((d.y * -sg, d.x * sg, 0)).normalized(); out = out if out.x * sg > 0 else -out; dr = (out * math.cos(lean) + Vector((0, 0, 1)) * math.sin(lean)); dr = (dr - d * dr.dot(d)).normalized(); ln = rng.uniform(.0050, .0078) * k * (1 + .6 * B['wild'] * rng.random()) * B.get('long', 1.)
            C.add([q + d * .0003, q + dr * ln * .5 + d * .0009, q + dr * ln + d * .0006], B.get('hair', .0015) * k, [d] * 3, int(rng.integers(4)), .3)
    o = C.mesh('Brows', hair_mat(s, 'Brows', s.p['brow'], seed=5, thin=5., N=128, gray=s.p.get('gray', 0))); copy_shape(o); weigh_head(o); return o

def beard(s, color, weigh_head, copy_shape, length=.012, dense=3300):
    """A short beard and mustache of real hairs, growing down and out from the jaw."""
    k = s.k; rng = np.random.default_rng(8); C = Cards(); lipz = (s.lip[0][2] + s.lip[1][2]) / 2; cor = s.lip[1][0]; e = s.eye[0]; n = 0; tries = 0; R = s.R; T = s.lip[1][2] + .014 * k
    while n < dense and tries < dense * 12:
        tries += 1; u = rng.uniform(-1.30, 1.30) * R; z = rng.uniform(s.chin - .024 * k, e.z - .012 * k); a = abs(u); top = np.interp(a, [0, cor, cor + .018 * k, 1.1 * R, 1.30 * R], [T, T - .002 * k, lipz + .010 * k, e.z - .030 * k, e.z - .012 * k])
        q, d = s.on_face(u, z)
        if q is None or z > top - rng.random() * .005 * k: continue
        if abs(q.x) < cor * 1.04 and s.lip[0][2] - .0025 * k < z < s.lip[1][2] + .0025 * k: continue
        if abs(q.x) < .004 * k and z > lipz: continue
        if .006 * k < abs(q.x) < .014 * k and s.lip[0][2] - .010 * k < z < s.lip[0][2] and rng.random() < .75: continue
        sg = 1 if u > 0 else -1; must = z > lipz and abs(q.x) < cor * 1.2; down = Vector((0, 0, -1)); out = Vector((-d.y * sg, d.x * sg, 0)); out = out if out.x * sg > 0 else -out
        dr = (out * 1.1 + down * .7) if must else (down + out * (.10 if a < .02 * k else -.05) + Vector((0, -.25, 0))); dr = dr - d * dr.dot(d); dr = (dr.normalized() + Vector(rng.normal(0, .16, 3))).normalized(); ln = length * k * rng.uniform(.7, 1.25) * (.8 if must else .55 + .45 * step(1.4 * R, .7 * R, np.array(a))); ln = float(ln); lift = .38 if z < lipz else .22
        C.add([q - d * .0004, q + dr * ln * .5 + d * ln * lift, q + dr * ln + d * ln * lift * 1.15], .0042 * k, [(d + Vector((0, 0, .2))).normalized()] * 3, int(rng.integers(4)), .5); n += 1
    o = C.mesh('Beard', hair_mat(s, 'Whiskers', color, seed=9, thin=1.15, N=256, gray=.45)); copy_shape(o); weigh_head(o); return o

def grow(s, root, d0, lift, length, field, trees, hug, segs, wave=None, n0=None):
    """One lock: from the scalp along a direction field, never through the head, the ears or the clothes."""
    p = root + d0 * .001; pts, nr = [p.copy()], [d0]; h = length / segs; v = (field(p, 0.) + d0 * lift).normalized()
    for i in range(1, segs + 1):
        t = i / segs; g = field(p, t); v = (v * .45 + g * .55 + d0 * lift * max(0, 1 - t * 2.2) * .5).normalized(); p = p + v * h
        if wave: p = p + wave(t, i, v)
        if hug: # lies on the head until it is past the jaw
            q, n, _, dist = trees[0][0].find_nearest(p); most = trees[0][1] + hug * t; loose = max(0., min(1., (p.z - s.chin) / (.05 * s.k)))
            if dist > most: p = p + (q - p).normalized() * (dist - most) * .8 * loose
        for tree, gap in trees:
            q, n, _, dist = tree.find_nearest(p, .08)
            if q is not None:
                away = (p - q).dot(n)
                if away < gap: p = p + n * (gap - away)
        out = p - s.mid; out.z *= .35; pts.append(p.copy()); nr.append((nr[-1] * .5 + out.normalized() * .5).normalized())
    return pts, nr

def scalp(s, u, el): q, d = s.shell(u, el); return q, d

def hairline(style, a):
    """How low hair grows on the head at each turn from the face (radians up from level)."""
    lines = dict(short=[.58, .63, .46, .10, -.04, -.16, -.46, -.58], swept=[.60, .65, .46, .10, -.04, -.16, -.46, -.58], long=[.60, .58, .46, .08, -.06, -.16, -.45, -.55], bob=[.60, .58, .46, .08, -.06, -.16, -.45, -.55], braids=[.60, .58, .46, .10, -.04, -.14, -.40, -.50], curls=[.64, .62, .46, .08, -.04, -.16, -.45, -.55], fade=[.68, .70, .50, .10, -.04, -.16, -.46, -.58])
    return float(np.interp(a, [0, .45, .85, 1.12, 1.45, 1.75, 2.2, math.pi], lines.get(style, lines['short'])))

def cut_hair(s, name, trees, weigh, length=None, clear=0.):
    """One of MakeHuman's hairstyles, fitted to this head and dyed this person's color; None without the pack."""
    from bl_ext.user_default.mpfb.services.humanservice import HumanService
    f = os.path.join(PACK, 'hair', name, name + '.mhclo'); 
    if not os.path.exists(f): return None
    o = HumanService.add_mhclo_asset(f, s.base, asset_type='Hair', subdiv_levels=0, material_type='MAKESKIN'); o.name = 'HairCut'; k = s.k; bpy.context.view_layer.update(); o.data.transform(o.matrix_world); o.parent = None; o.matrix_world.identity(); [o.modifiers.remove(m) for m in list(o.modifiers)]; o.shape_key_clear() if o.data.shape_keys else None
    N = 1024; a = pixels(max((q for q in glob.glob(os.path.join(PACK, 'hair', name, '*.png')) if 'normal' not in q), key=os.path.getsize), N); lum = a[..., :3].mean(-1); on = a[..., 3] > .5; soft_ = lambda q, w: (lambda c: (c[w:, w:] - c[:-w, w:] - c[w:, :-w] + c[:-w, :-w]) / w ** 2)(np.pad(np.pad(q, ((w // 2, w - w // 2 - 1),) * 2, 'edge').cumsum(0).cumsum(1), ((1, 0), (1, 0)))); wide = soft_(lum * on, 41) / np.maximum(soft_(on.astype(np.float32), 41), .05); r = np.clip((lum + .02) / (wide + .02), .5, 1.6) ** 1.0 * np.clip(wide / max(.02, float(np.median(lum[on]))), .6, 1.4) ** .35; hc, tip = srgb(s.p['hc']), srgb(s.p.get('tips', s.p['hc'])); t = np.clip((r - .75) * 1.1, 0, 1)[..., None]; col = (hc * (1 - t) + tip * t) * np.clip(r, .45, 1.3)[..., None]
    if s.p.get('gray'): g = (np.random.default_rng(3).random((1, N)).repeat(N, 0) < s.p['gray'])[..., None] * .7; col = col * (1 - g) + np.array([.74, .73, .71]) * np.minimum(r, 1.2)[..., None] * g
    m = material('HairCut', picture('haircut_' + s.id, col, alpha=a[..., 3]), None, .80, both=False, cut=True); o.data.materials.clear(); o.data.materials.append(m)
    bm = bmesh.new(); bm.from_mesh(o.data); part = s.p.get('part', 0.) * k
    if s.p['hair'] in ('long', 'bob'): bmesh.ops.subdivide_edges(bm, edges=[e for e in bm.edges if e.calc_length() > .03 * k], cuts=2, use_grid_fill=True)
    if length: bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=Vector((0, 0, length)), plane_no=Vector((0, 0, -1)), clear_outer=True)
    for v in bm.verts:
        c = v.co; sd = 1 if c.x > part else -1
        if clear and (c.x * sd > 0) and c.y < s.mid.y - .02 * k and c.z < s.eye[0].z + .075 * k: # swept clear of the eyes
            w = float(step(s.eye[0].z + .075 * k, s.eye[0].z + .015 * k, np.array(c.z))); need = clear * k - c.x * sd
            if need > 0: c.x += sd * need * w * .94; c.y += min(.05 * k, need * .55) * w
        if s.p['hair'] == 'long' and c.z < s.chin + .03 * k: w = min(1, (s.chin + .03 * k - c.z) / (.10 * k)); c.x += math.sin(c.z * 62 / k + 2 * sd) * .0065 * k * w; c.y += math.cos(c.z * 55 / k + sd) * .005 * k * w # a loose wave
    # Over the shoulders: carried out from the neck's axis until it clears the cloth, so locks lie on it and never fold under.
    axis = s.J['neck_01'][0]
    for v in bm.verts:
        c = v.co
        if c.z > s.neck_z + .05: continue
        d = Vector((c.x, c.y - axis.y, 0)); r = d.length; d = d.normalized() if r > 1e-6 else Vector((0, 1, 0)); far = 0.
        for tree in trees:
            q = tree.ray_cast(Vector((0, axis.y, c.z)) + d * .4, -d, .4)[0]
            if q is not None and (abs(q.x) < s.J['upperarm_l'][0].x * .95): far = max(far, Vector((q.x, q.y - axis.y, 0)).length)
        if far and r < far + .009: v.co = Vector((0, axis.y, c.z)) + d * (far + .009)
    bm.normal_update(); inward = [f for f in bm.faces if f.normal.dot(f.calc_center_median() - s.mid) < 0]; bmesh.ops.reverse_faces(bm, faces=inward); two = bmesh.ops.duplicate(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:]); bmesh.ops.reverse_faces(bm, faces=[g for g in two['geom'] if isinstance(g, bmesh.types.BMFace)]); bm.to_mesh(o.data); bm.free() # a back of its own, as the cards have
    for q in o.data.polygons: q.use_smooth = True; q.material_index = 0
    nn = [] # lit as one mass, not panel by panel
    for v in o.data.vertices: d = v.co - s.mid; d.z = d.z if d.z > 0 else d.z * .12; nn.append(tuple(d.normalized()))
    o.data.normals_split_custom_set_from_vertices(nn); weigh(o); return o

def loose(s, under, weigh, count=600, wide=.0095):
    """Fine locks laid over a cut, following it, so its panels don't show. They start at the parting and the crown."""
    k = s.k; rng = np.random.default_rng(sum(map(ord, s.id)) + 9); t_ = BVHTree.FromObject(under, bpy.context.evaluated_depsgraph_get()); C = Cards(); part = s.p.get('part', 0.) * k; low = min(v.co.z for v in under.data.vertices); made = tries = 0
    def lay(p, up):
        c = s.mid if p.z > s.mid.z else Vector((0, s.mid.y, p.z)); d = (p - c).normalized(); q = t_.ray_cast(c + d * .30, -d, .30)[0]; return (q + d * up, d) if q is not None else (None, d)
    while made < count and tries < count * 6:
        tries += 1; u = rng.uniform(-math.pi, math.pi); el = math.asin(rng.uniform(.10, 1.)); d0 = Vector((math.sin(u) * math.cos(el), -math.cos(u) * math.cos(el), math.sin(el))); up = rng.uniform(.0008, .0036) * k; root = rng.random() < .82
        if root: # from the parting, from the forehead back over the crown, and fanning out from its end
            a_ = rng.uniform(.62, 2.35) if rng.random() < .7 else rng.uniform(.50, .85); # more of them along the forehead
            d0 = Vector((part / .10 + rng.choice([-1, 1]) * rng.uniform(.01, .07) + (rng.normal(0, .35) if a_ > 2.0 else 0), -math.cos(a_), math.sin(a_))).normalized()
        p, d = lay(s.mid + d0 * .1, up)
        if p is None: continue
        sd = 1 if p.x > part else -1; pts, nr = [p], [d]; ln = rng.uniform(.20, .46) * k if root else rng.uniform(.12, .26) * k; n = max(6, int(ln / (.014 * k))); ph = rng.uniform(0, 6.28); v = None
        for i in range(n):
            r = p - s.mid; over = max(0., min(1., (r.z - .02 * k) / (.06 * k))); m = r.normalized() if r.z > 0 else Vector((r.x, r.y, 0)).normalized(); g = Vector((sd, .25 + .45 * (p.y > s.mid.y - .02), -.25)) * over + Vector((0, .05, -1)) * (1.03 - over); g += Vector((math.sin(ph + i * .5), math.cos(ph + i * .4), 0)) * .07; g = (g - m * g.dot(m)).normalized(); v = g if v is None else (v * .5 + g * .5).normalized(); q, d = lay(p + v * ln / n, up)
            if q is None or q.z < low + .004 or (q - p).length > 2.6 * ln / n: break
            p = q; pts.append(p); nr.append(Vector((d.x, d.y, d.z if d.z > 0 else d.z * .12)).normalized())
        if len(pts) > 4: C.add(pts, wide * k * rng.uniform(.6, 1.2), nr, int(rng.integers(4)), .5, v0=.12, flat=True, root=.25); made += 1
    o = C.mesh('HairStrands', hair_mat(s, 'HairStrands', s.p['hc'], seed=6, thin=2.0, tip=s.p.get('tips'))); weigh(o); return o

def hair(s, trees, weigh_head, weigh_long):
    """The hair by style, returned as objects."""
    p, k = s.p, s.k; style = p['hair']; long_ = style in ('long', 'bob')
    if 'cut' in p:
        o = cut_hair(s, p['cut'], trees, weigh_long if long_ else weigh_head, s.neck_z - .15 * k if style == 'long' else s.neck_z + p['trim'] * k if 'trim' in p else None, p.get('clear', 0.))
        if o is not None: return [o, loose(s, o, weigh_long)] if long_ else [o]
    rng = np.random.default_rng(sum(map(ord, s.id))); head = s.tree; C = Cards(); out = []; longer = style in ('long', 'bob'); part = p.get('part', .0) * k; zc = s.mid.z
    M = hair_mat(s, 'HairStrands', p['hc'], seed=2, thin=.72, tip=p.get('tips'), gray=p.get('gray', 0)); ears = s.co[s.groups['ears']]; earx = np.abs(ears[:, 0]).max(); hang = s.chin - p.get('hang', .0) * k; neck = s.neck_z
    def seeds(n, lo=0., hi=9.):
        """Even over the scalp, a little closer together at the hairline."""
        got = 0
        while got < n:
            u = rng.uniform(-math.pi, math.pi); el = math.asin(rng.uniform(-.62, 1.)); line = hairline(style, abs(u))
            if el < line - .02 + rng.random() * .07 or not lo <= el - line <= hi: continue
            got += 1; q, d = scalp(s, u, el); yield u, el, el - line, q, d
    if longer:
        top = s.top
        def field(u0, sd):
            def f(q, t):
                r = q - s.mid; above = max(0., min(1., (r.z - .035 * k) / (.05 * k))); a = Vector((sd, .22 + .3 * abs(u0) / math.pi, -.12)); n = r.normalized(); a = a - n * a.dot(n); a = a.normalized() if a.length > 1e-6 else Vector((sd, 0, 0)); down = Vector((0, 0, -1)); g = a * above + down * (1.02 - above)
                if style == 'bob' and q.z < hang + .035 * k: g += Vector((-r.x, -r.y, 0)).normalized() * .55
                elif style == 'bob' and abs(u0) < 1.2 and q.z < zc: g += Vector((0, .10, 0))
                if abs(u0) < 1.35 and r.z < .085 * k and q.y < s.mid.y: g += Vector((sd * max(0., .080 * k - q.x * sd) / k * 26, .28, 0)) # clear of the face
                return g.normalized()
            return f
        clumps = [(rng.uniform(0, 6.28), rng.uniform(.85, 1.15)) for _ in range(40)]
        for layer, count, gap, wid in ((0, 420, .004, .020), (1, 480, .009, .018), (2, 420, .013, .012)):
            for u, el, over, q, d in seeds(count):
                sd = 1 if q.x > part else -1
                if style == 'bob': end = hang + rng.uniform(-.006, .012) * k + (.018 * k if abs(u) > 2.2 else 0) + layer * .003
                else: end = neck - (.115 + .045 * rng.random()) * k - .03 * (abs(u) > 1.6) + layer * .02
                arc = (q.z - end) + max(0, q.z - zc) * .62 + max(0, .07 * k - abs(q.x)) * .35; c = clumps[int((u + math.pi) / 6.29 * 20) * 2 + (sd > 0)]; ph, fr = c; amp = (.0032 if style == 'long' else .0004) * k
                wave = lambda t, i, v, ph=ph, fr=fr, amp=amp: (Vector((math.cos(ph), math.sin(ph), 0)) * math.sin(t * 15 * fr + ph) + Vector((v.y, -v.x, 0)) * math.cos(t * 15 * fr + ph)) * amp * min(1, t * 2.2)
                segs = 18 if style == 'long' else 13; pts, nr = grow(s, q, d, .16 + .08 * layer, max(.05, arc), field(u, sd), [(head, gap * k)] + [(t_, .005 + gap * .55) for t_ in trees], .010 * k, segs, wave); C.add(pts, wid * k * rng.uniform(.8, 1.15), nr, int(rng.integers(4)), .35)
    elif style in ('short', 'swept'):
        swept = style == 'swept'; messy = p.get('messy', .15); L0 = p.get('length', .045)
        def field(u0, el0):
            tw = rng.normal(0, messy)
            def f(q, t):
                n = (q - s.mid).normalized()
                if swept: g = Vector((q.x * 1.2 + tw * .4 + .25, 1., .55 - 1.5 * t)) if el0 > .42 else Vector((0, .75, -.65))
                else: g = Vector((q.x * 3 + tw + .22, -1. + .7 * t, .15)) if el0 > .55 else Vector((tw * .3, .25 if abs(u0) > .9 else -.3, -1.))
                g = g - n * g.dot(n) * .8; return g.normalized()
            return f
        for count, wid, gl in ((900, .011, .8), (900, .008, 1.)):
            for u, el, over, q, d in seeds(count):
                high = float(step(.30, .85, np.array(el))); ln = L0 * k * (high + (1 - high) * p.get('sides', .35)) * rng.uniform(.75, 1.2) * gl * min(1., .55 + over * 2.); lift = (.85 if swept else .55) * high + .10
                pts, nr = grow(s, q, d, lift, ln, field(u, el), [(head, .0022 * k)], None, 6 if high > .3 else 4); C.add(pts, wid * k * (.6 + .4 * high), nr, int(rng.integers(4)), .4)
    elif style == 'curls':
        for u, el, over, q, d in seeds(620):
            ln = .15 * k * rng.uniform(.8, 1.2); ph = rng.uniform(0, 6.28); r = .0065 * k * rng.uniform(.8, 1.3); hand = rng.choice([-1, 1]); f = lambda q_, t, d=d: (Vector((d.x * (1.0 - t), d.y * (1. - t) + .1, .35 - 1.7 * t))).normalized()
            wave = lambda t, i, v, ph=ph, r=r, hand=hand: Vector((math.cos(ph + hand * i * 1.25), math.sin(ph + hand * i * 1.25), .3 * math.sin(i * 1.25))) * r
            pts, nr = grow(s, q, d, .9, ln, f, [(head, .004 * k)] + [(t_, .008) for t_ in trees], None, 15, wave); C.add(pts, .0135 * k, nr, int(rng.integers(4)), .2)
    if C.v: o = C.mesh('HairStrands', M); (weigh_long if longer or style == 'curls' else weigh_head)(o); out.append(o)
    return out

def braids(s, tube, weigh_long, trees):
    """Box braids drawn back over the head to a tie, then down the back: each a plait with its own over-and-under."""
    k = s.k; rng = np.random.default_rng(4); N = 128; Y, X = np.mgrid[0:N, 0:N] / N; w = np.abs(((X * 2) % 1) - .5) * 2; ph = (Y * 2 + w * .55) % 1; ridge = np.sin(ph * math.pi) ** .6; hairs = .85 + .15 * np.sin((X * 40 + Y * 14) * 2 * math.pi); col = srgb(s.p['hc']) * ((.42 + .75 * ridge) * hairs)[..., None]; H = ridge * .0012
    dy, dx = np.gradient(H); n = np.stack([-dx / .00018, -dy / .00018, np.ones_like(H)], -1); n /= np.linalg.norm(n, axis=-1, keepdims=True); m = material('Hair', picture('braid_' + s.id, col), picture('braidrelief_' + s.id, n * .5 + .5, True), .82)
    tie = s.mid + Vector((0, .098 * k, .012 * k)); out = []; rows = [(u, hairline('braids', abs(u)) + .035) for u in np.linspace(-2.35, 2.35, 27)] + [(u, el) for el, c in ((1.0, 11), (1.32, 6)) for u in np.linspace(-1.9, 1.9, c)]
    for i, (u, el) in enumerate(rows):
        q, d = s.shell(u, el); pts = []; n1 = 16; end = tie + Vector((rng.normal(0, .010), rng.normal(0, .004), rng.normal(0, .009))) * k
        for j in range(n1 + 1):
            t = j / n1; w_ = q.lerp(end, t); r = (w_ - s.mid).normalized(); hit = s.tree.ray_cast(s.mid + r * .35, -r)[0]; surf = hit + r * .0042 * k if hit is not None else w_; pts.append(surf.lerp(end, step(.72, 1., np.array(t)).item()))
        drop = neck_drop = (.20 + .05 * rng.random()) * k; a = rng.uniform(-1, 1)
        for j in range(1, 19):
            t = j / 18; w_ = end + Vector((a * .034 * k * min(1, t * 2.2), (.026 * math.sin(min(1, t * 2.4) * math.pi / 1.4) + rng.normal(0, .0006)) * k, -drop * t + .006 * k * math.sin(t * 3)))
            for tree in trees:
                h, nn, _, _ = tree.find_nearest(w_)
                if h is not None and (w_ - h).dot(nn) < .010: w_ = w_ + nn * (.010 - (w_ - h).dot(nn))
            pts.append(w_)
        r = [.0046 * k * (1 + .13 * math.sin(j * 2.1)) * (1 if j < len(pts) - 3 else .7) for j in range(len(pts))]; o = tube('Braid', pts, r, m, 7); tube_uv(o, pts, 7, .011 * k); weigh_long(o); out.append(o)
    ring = tube('Tie', [tie + Vector((math.cos(a) * .017 * k, .010 * k, math.sin(a) * .017 * k)) for a in np.linspace(0, 6.283, 18, endpoint=False)], .0055 * k, m, 8, True); weigh_long(ring); out.append(ring); return out

def tube_uv(o, pts, sides, turn):
    me = o.data; l = me.uv_layers.new(name='UVMap'); run = [0.]
    for a, b in zip(pts, pts[1:]): run.append(run[-1] + (b - a).length)
    for p in me.polygons:
        ks = [me.loops[i].vertex_index % sides for i in p.loop_indices]; wrap = max(ks) - min(ks) > 1
        for i in p.loop_indices: v = me.loops[i].vertex_index; k = v % sides; l.data[i].uv = ((sides if wrap and k == 0 else k) / sides, run[v // sides] / turn / 2)

# ================================================================================================ clothes
def garment(s, o, spec, part, name):
    """Colors and relief for a garment lying as sewn: its cloth, seams, folds, ribs, pockets, zip or buttons. Call before it is given thickness."""
    me = o.data; bpy.ops.object.select_all(action='DESELECT'); bpy.context.view_layer.objects.active = o; o.select_set(True); bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.smart_project(angle_limit=1.25, island_margin=.012); bpy.ops.object.mode_set(mode='OBJECT'); o.select_set(False)
    n = len(me.vertices); co = np.empty(n * 3); me.vertices.foreach_get('co', co); nr = np.empty(n * 3); me.vertices.foreach_get('normal', nr); at = Atlas(me, np.concatenate([co.reshape(-1, 3), nr.reshape(-1, 3)], 1).astype(np.float32), np.ones(len(me.polygons), bool), 512 if part == 'shoe' else 1024)
    V = at.v; P = V[:, :3]; x, y, z = P.T; nx, ny, nz = V[:, 3:6].T; J = s.J; base = srgb(spec['c']); kind = spec.get('kind', ''); fabric = spec.get('cloth', 'denim' if part == 'legs' and 'jeans' in kind else 'plain'); h = np.zeros(len(V), np.float32); shx = J['upperarm_l'][0].x; hip = J['pelvis'][0].z; front = step(.15, -.25, ny); ax = np.abs(x); r1, r2, r3 = noise3(P, 9), noise3(P, 30), noise3(P, 420)
    arm = np.zeros(len(V), np.float32); t = np.zeros(len(V), np.float32); turn = np.zeros(len(V), np.float32); belly = J['pelvis'][0].y
    if part == 'top':
        for q, sg in (('l', 1), ('r', -1)):
            m = (x * sg > shx * 1.04) & (z > hip - .02 if spec['sleeve'] is None else True); a, b = np.array(J['upperarm_' + q][0]), np.array(J['hand_' + q][0]); d = (b - a) / np.linalg.norm(b - a); u1 = np.cross(d, (0, 0, 1.)); u1 /= np.linalg.norm(u1); u2 = np.cross(d, u1); r = P - a; r = r - (r @ d)[:, None] * d; t[m] = s.along(P[m].astype(float), q); arm[m] = 1; turn[m] = np.arctan2(r[m] @ u2, r[m] @ u1)
    body = 1 - arm; c = np.ones((len(V), 3), np.float32) * base; mul = 1 + .05 * r1 + .03 * r2 + .05 * r3
    def groove(d, w=.0011, deep=.0008):
        nonlocal h, mul
        g = bell(d, w); h = h - deep * g; mul = mul * (1 - .30 * g)
    def stitch(d, along, col=None, w=.0007):
        nonlocal c, h
        g = bell(d, w) * step(-.35, .1, np.sin(along * 2 * math.pi / .0052)); c = c * (1 - .5 * g[:, None]) + (np.minimum(1, base * 1.45 + .06) if col is None else srgb(col)) * (.5 * g[:, None]); h = h + .0002 * g
    def pocket(cx, cz, w, hh, both=True, flap=0., on=front, slant=0.):
        nonlocal h, mul
        for sg in ((1, -1) if both else (1,)):
            u, v = x * sg - cx - slant * (z - cz), z - cz; dd = np.maximum(np.abs(u) - w, np.abs(v) - hh); in_ = step(.0015, -.0015, dd) * (on > .3) * body; h = h + .0014 * in_; groove(np.where(on > .3, dd, 9), .0014, .0009); stitch(np.where(on > .3, dd + .0042, 9), x + z)
            if flap: groove(np.where((on > .3) & (np.abs(u) < w), v - hh + flap, 9), .0014, .0012)
    if part == 'top':
        neck = s.neck_z + spec['neck']; hem = hip - (.055 if spec is s.p.get('over') else .035); end = spec['sleeve'] or 0; close = spec.get('close', 1.)
        # Folds: hanging from the chest and shoulders, bunched over the hem, stacked at the elbow and the wrist, pulled at the armpit.
        soft = spec.get('soft', 1.); h += soft * body * (.0030 * noise3(P, (17, 17, 5)) * step(neck - .02, neck - .16, z) + .0022 * noise3(P, (8, 8, 34)) * step(hem + .17, hem + .02, z) + .0014 * noise3(P, (30, 30, 13)))
        pull = np.hypot(ax - shx * .92, z - J['upperarm_l'][0].z + .10); h += soft * .0030 * np.sin(np.arctan2(z - J['upperarm_l'][0].z + .02, ax - shx * .55) * 17 + 2 * r1) * bell(pull, .075)
        h += soft * arm * (.0034 * np.sin(t * 74 + 2.2 * np.cos(turn) + 3.2 * r1) * bell(t - .54, .105) + .0026 * np.sin(t * 96 + 1.8 * np.sin(turn) + 3 * r1) * step(.70, .95, t) * (end > .7) + .0020 * noise3(P, 22))
        mul = mul * (1 + 22 * np.clip(h, -.006, .004)) # the hollows are darker
        # Seams: shoulder, sides, under the sleeve, hems.
        if end: groove(np.where(np.abs(z - J['upperarm_l'][0].z) < .13, ax - shx * .97, 9), .0013, .0012)
        groove(np.where(body > 0, np.where(np.abs(nx) > .6, y - belly - .006, 9), 9)); groove(np.where(arm > 0, turn - 1.57, 9) * .045)
        if kind in ('hoodie', 'bomber', 'sweat'): # ribbed cuffs and hem
            R_ = arm * step(end - .075, end - .070, t) + body * step(hem + .050, hem + .047, z); h += .0007 * R_ * np.sin(np.where(arm > 0, turn * .032, np.arctan2(x, -(y - belly)) * .145) * 2 * math.pi / .0055); groove(np.where(arm > 0, (t - end + .073) * .5, z - hem - .0485), .0018, .0018); mul = mul * (1 - .10 * R_)
        else:
            for off in (0, .003): stitch(np.where(arm > 0, (t - end + .045) * .5 + off if end else 9, z - hem - .020 + off), x + y)
        fr = np.where(front > .5, x, 9) # the closing line down the middle
        zc = hem + (neck - hem) * close
        if kind in ('hoodie', 'bomber', 'vest', 'moto'):
            zip_ = step(.0050, .0042, np.abs(fr)) * (z < zc + .01); teeth = step(.0024, .0018, np.abs(fr)) * step(-.2, .2, np.sin(z * 2 * math.pi / .0042)); metal = np.array([.74, .74, .76]); c = c * (1 - zip_[:, None]) + srgb(spec.get('tape', '#1a1a1d')) * zip_[:, None]; c = c * (1 - (zip_ * teeth)[:, None]) + metal * (zip_ * teeth)[:, None]; h += .0010 * zip_ * teeth
            for q_ in (.0095, .0125): stitch(np.where(z < zc + .01, np.abs(fr) - q_, 9), z)
        if kind == 'hoodie': pocket(.082, hem + .125, .064, .072, slant=-.22)
        if kind == 'moto': pocket(.092, hem + .135, .052, .0045, slant=.35); pocket(.085, neck - .175, .040, .0045, slant=-.25); groove(np.where(body > 0, z - neck + .115 + .1 * ax, 9), .0013, .0012)
        if kind == 'vest':
            for zq in np.arange(hem + .075, neck - .02, .072): groove(np.where(body > 0, z - zq - .004 * r1, 9), .0040, .0034) # quilted
            h += body * .0045 * np.abs(np.sin((z - hem - .075) * math.pi / .072)) ** .5; pocket(.095, hem + .110, .058, .060)
        if kind == 'blazer': pocket(.092, hem + .125, .062, .0065, flap=0); pocket(.085, neck - .185, .042, .0060, False); groove(np.where((z < zc) & (np.abs(fr) < .5), fr - .018, 9), .0014, .0014); groove(np.where((ny < 0) & (z > hem + .13) & (z < neck - .20), ax - .078, 9), .0011, .0008) # welts, the overlap, the darts
        if kind in ('shirt', 'flannel'):
            if fabric == 'plaid':
                u = np.where(arm > 0, turn * .052, np.where(front > .5, x, x + .021)); v = np.where(arm > 0, t * .56, z); per = .064
                def bars(q_): f_ = (q_ / per) % 1; return .55 * ((f_ > .05) & (f_ < .42)) + .0, 1. * ((f_ > .66) & (f_ < .70)) + 1. * ((f_ > .79) & (f_ < .83))
                (a1, l1), (a2, l2) = bars(u), bars(v); dark, pale = srgb(spec.get('c2', '#1f2a22')), srgb(spec.get('c3', '#c9b27a')); d_ = (a1 + a2)[:, None] * .72; c = c * (1 - d_) + dark * d_; l_ = np.clip(l1 + l2, 0, 1)[:, None] * .38; c = c * (1 - l_) + pale * l_
            groove(np.where(front > .5, np.abs(fr) - .0165, 9)); stitch(np.where(front > .5, np.abs(fr) - .0130, 9), z); pocket(.088, neck - .165, .046, .054, kind == 'flannel', .024 if kind == 'flannel' else .012); groove(np.where(arm > 0, (t - end + .10) * .5, 9), .0012, .0012); groove(np.where((ny > .2) & (body > 0), z - neck + .085, 9))
        if kind == 'scrubs': pocket(.080, neck - .205, .046, .052, False); pocket(.088, hem + .120, .066, .074); groove(np.where((front > .5), (z - neck + .02 + .11) - ax * 1.35 + .012, 9), .0014, .0012)
        if kind in ('tee', 'sweat'): groove(np.where(body > 0, z - neck + .024 + .30 * (y - J['neck_01'][0].y), 9), .0014, .0009)
    elif part == 'legs':
        kz = J['calf_l'][0].z; ank = J['foot_l'][0].z; lx = np.interp(z, [ank, kz, hip - .05], [J['foot_l'][0].x, J['calf_l'][0].x, J['thigh_l'][0].x]); ly = np.interp(z, [ank, kz, hip - .05], [J['foot_l'][0].y, J['calf_l'][0].y, J['thigh_l'][0].y]); a = np.arctan2((ax - lx), -(y - ly)); soft = spec.get('soft', 1.)
        h += soft * (.0030 * np.sin((z - kz) * 105 + 2.4 * np.cos(a) + 3 * r1) * bell(z - kz, .075) + .0034 * np.sin(z * 88 + 2 * np.sin(a) + 3.2 * r1) * step(ank + .20, ank + .02, z) + .0030 * np.sin((z + ax * .9) * 95 + 2 * r1) * bell(z - hip + .10, .055) * step(.2, -.2, ny) + .0020 * noise3(P, (22, 22, 8)))
        mul = mul * (1 + 20 * np.clip(h, -.006, .004)); groove(np.where(ax > lx, y - ly - .004, 9), .0014, .0014); groove(np.where(ax < lx, y - ly - .004, 9)); bot = spec.get('bottom', .055)
        for off in (0, .0035): stitch(z - bot - .022 + off, a * .06, spec.get('thread'))
        if fabric == 'denim':
            fade = bell(z - kz - .20, .15) * step(.1, -.7, ny) + .55 * bell(z - kz, .05) * step(.0, -.7, ny); c = c * (1 + .30 * (fade * (1 + .3 * r2))[:, None]); c *= (1 + .10 * np.sin((x + z) * 2 * math.pi / .0035))[:, None]; mul *= 1 + .06 * r3; stitch(np.where(ax > lx, y - ly - .009, 9), z, spec.get('thread', '#b98a4a'))
        if 'crease' in kind: h += .0012 * bell(np.where(ny < 0, a, 9), .05)
        for sg in (1, -1): groove(np.where(front > .4, (z - hip + .045) - (x * sg - .085) * 1.7, 9) * (1 + 40 * (np.abs(x * sg - .10) > .05)), .0014, .0014)
    else: # shoes: a sole, a toe seam, laces
        sole = step(.026, .023, z); c = c * (1 - sole[:, None]) + srgb(spec.get('sole', '#d8d4ca')) * sole[:, None]; groove(z - .0245, .0016, .0016); fy = J['ball_l'][0].y; groove(np.where(z > .03, y - fy - .012 + .6 * (np.abs(ax - J['ball_l'][0].x)) ** 1.2, 9), .0016, .0013); lace = (np.abs(ax - np.interp(y, [J['ball_l'][0].y, J['foot_l'][0].y], [J['ball_l'][0].x, J['foot_l'][0].x])) < .021) & (y > fy + .012) & (y < J['foot_l'][0].y - .012) & (nz > .3)
        if spec.get('laces', True): g = lace * step(-.1, .3, np.sin(y * 2 * math.pi / .0125)); c = c * (1 - g[:, None]) + srgb(spec.get('lace', '#efeee9')) * g[:, None]; h += .0016 * g
        mul *= 1 - .10 * step(.05, .0, z) * (1 + r2)
    if fabric == 'leather' or kind == 'moto' or spec.get('rough', 1) < .6: h += .00035 * noise3(P, 260) + .0006 * noise3(P, (90, 90, 40)); mul = 1 + (mul - 1) * .8
    elif fabric == 'plain' or fabric == 'plaid': h += .00010 * r3 + .00012 * noise3(P, 800)
    me.materials.clear(); m = material(name, at.color(name.lower() + '_' + s.id, c * mul[:, None], base * .8), at.relief(name.lower() + 'relief_' + s.id, h, 1.1), spec.get('rough', .86)); me.materials.append(m)
    for pl in me.polygons: pl.material_index = 0
    return m

def girth(s, a, z, trees, r0=.35):
    """How far the neck (or what's worn there) reaches at an angle around it, at a height."""
    c = Vector((0, s.J['neck_01'][0].y + .004, z)); d = Vector((math.sin(a), math.cos(a), 0)); best = 0.
    for t in trees:
        q = t.ray_cast(c + d * r0, -d)[0]
        if q is not None: best = max(best, (q - c).length)
    return c, d, best

def loft(new, rows, mat, thick=.0022, closed=False):
    w = len(rows[0]); vs = [q for r in rows for q in r]; n = len(rows); fs = [(i * w + j, i * w + j + 1, ((i + 1) % n) * w + j + 1, ((i + 1) % n) * w + j) for i in range(n if closed else n - 1) for j in range(w - 1)]; return new('Loft', vs, fs, mat)

def collar(s, new, mat, trees, stand=.030, leaf=.040, point=.020, gap=.0, tie=False):
    """A shirt collar: a band standing on the neck and a leaf folded down over it to two points in front."""
    z0 = s.neck_z + s.p['top']['neck'] - .012; rows = []; A = np.linspace(-math.pi + .10 + gap, math.pi - .10 - gap, 41)
    for a in A:
        back = .5 + .5 * math.cos(a); base = z0 + .020 * back - .016 * (1 - back); f = float(step(2.1, 3.0, np.array(abs(a)))); rad = [min(.076 * s.k, girth(s, a, base + q, [s.tree], .16)[2] + .0045) for q in (0, stand)]; c, d, _ = girth(s, a, base, [s.tree]); lean = max(rad); row = [c + d * rad[0], c + d * lean + Vector((0, 0, stand)), c + d * (lean + .0035) + Vector((0, 0, stand + .0025)), c + d * (lean + .0075) + Vector((0, 0, stand - .002))]
        for q in (.45, 1.): drop = stand - (leaf + point * f) * q; e = c + d * (lean + .009 + .010 * q) + Vector((math.copysign(1, a) * .016 * f * q, 0, drop)); h, n, _, _ = trees[-1].find_nearest(e); e = e + n * max(0, .005 - (e - h).dot(n)) if h is not None else e; row.append(e)
        rows.append(row)
    return loft(new, rows, mat)

def hood(s, new, mat, trees, tube, cord):
    """A hood lying on the back: thick at the nape, narrowing to the throat, with its opening's edge and two cords."""
    rows = []; A = np.linspace(-math.pi + .10, math.pi - .10, 49); z0 = s.neck_z - .006
    for a in A:
        back = (.5 + .5 * math.cos(a)); b = back ** 1.6; base = z0 + .010 * back - .050 * (1 - back) ** 1.5; c, d, r = girth(s, a, base + .010, trees); r += .004; row = []; tall = .014 + .040 * b; deep = .016 + .064 * b; drop = .012 + .105 * b
        for q in np.linspace(0, 1, 9): # up the inside, over the rolled edge, down the outside to where it is sewn
            th = q * math.pi * 1.28; rr = r + deep * .5 * (1 - math.cos(th)) * (1 if q < .8 else 1 - (q - .8) * 1.1); zz = base + tall * math.sin(min(th, math.pi / 2)) if th < math.pi / 2 else base + tall - (tall + drop) * (1 - math.cos((th - math.pi / 2) * 1.0)) / 1.6; e = c + d * rr; e.z = zz + .0035 * math.sin(a * 7 + q * 5) * b
            if q > .25:
                for t in trees[-1:]:
                    h, n, _, _ = t.find_nearest(e)
                    if h is not None and (e - h).dot(n) < .006: e = e + n * (.006 - (e - h).dot(n))
            row.append(e)
        rows.append(row)
    out = [loft(new, rows, mat)]
    for sg in (1, -1):
        top = rows[-2 if sg > 0 else 1][3]; pts = []
        for i in range(12): t = i / 11; e = Vector((top.x + sg * .010 * t, top.y, top.z - .135 * t)); hit = trees[-1].ray_cast(Vector((e.x, -1, e.z)), Vector((0, 1, 0)))[0]; pts.append(Vector((e.x, (hit.y if hit is not None else e.y) - .0045, e.z)))
        out.append(tube('Cord', pts, .0022, cord, 6)); out.append(tube('Cord', [pts[-1], pts[-1] + Vector((0, 0, -.012))], .0030, cord, 6))
    return out

def lapels(s, new, mat, over, spec, hem, wide=.066, notch=True):
    """The turned edge of a jacket: from where it closes, widening up the chest, then a collar around the neck."""
    zt = s.neck_z + spec['neck'] - .004; zc = hem + (s.neck_z + spec['neck'] - hem) * spec['close']; w1 = spec['open']; out = []; J = s.J['neck_01'][0]
    def lay(x, z, lift):
        q = over.ray_cast(Vector((x, -1, z)), Vector((0, 1, 0)))[0]; 
        if q is None or q.y > J.y: q = over.find_nearest(Vector((x, -.08, z)))[0]
        return Vector((x, q.y - lift, z))
    for sg in (1, -1):
        rows = []; n = 22
        for i in range(n):
            t = i / (n - 1); z = zc + (zt - .028 - zc) * t; edge = w1 * (z - zc) / (zt - zc); w = wide * (min(1, t * 1.25) ** .8) * (1 if not notch or t < .84 else 1 - (t - .84) * 1.2); row = []
            for q in np.linspace(0, 1, 6): row.append(lay(sg * (edge - .002 + w * q), z + .030 * q * t - (0 if t < .97 else .006), .0055 + .0035 * math.sin(q * math.pi)))
            rows.append(row)
        out.append(loft(new, rows, mat))
    rows = [] # the collar behind the neck, down to meet the lapels
    for a in np.linspace(-2.30, 2.30, 37):
        ends = 1 - .55 * float(step(1.5, 2.3, np.array(abs(a))))
        back = .5 + .5 * math.cos(a); base = zt - .012 + .022 * back - .030 * (1 - back) ** 1.3; c, d, r = girth(s, a, base, [s.tree]); r = max(r, w1 * .80 if abs(a) > 2.2 else 0) + .008; up = .030 * (.55 + .45 * back); row = [c + d * r, c + d * (r + .001) + Vector((0, 0, up)), c + d * (r + .006) + Vector((0, 0, up + .002))]
        for q in (.4, .75, 1.): e = c + d * (r + .010 + .030 * q * ends) + Vector((0, 0, up - (up + .036 * ends) * q)); h, nn, _, _ = over.find_nearest(e); e = e + nn * max(0, .0065 - (e - h).dot(nn)) if h is not None else e; row.append(e)
        rows.append(row)
    out.append(loft(new, rows, mat)); return out

def chain(s, new, mat, trees, back=.014, front=-.040, links=76):
    """A chain lying on the bare skin all the way around: where a slanting plane, high at the nape and low at the throat, cuts the neck. Link by link."""
    n = 160; k = s.k; c = Vector((0, s.J['neck_01'][0].y, 0)); gap = .0018; pts = []; y0, y1 = [s.tree.ray_cast(Vector((0, c.y, s.neck_z)), Vector((0, d, 0)))[0].y for d in (1, -1)]
    for a in np.linspace(-math.pi, math.pi, n, endpoint=False):
        d = Vector((math.sin(a), math.cos(a), 0)); r = .06 * k
        for _ in range(12): # the skin's own reach in this direction, at the plane's height there
            z = s.neck_z + k * (front + (back - front) * max(0., min(1.1, (c.y + d.y * r - y1) / (y0 - y1)))); hit = s.tree.ray_cast(Vector((0, c.y, z)), d, .2)[0]; r = r * .5 + .5 * (Vector((hit.x, hit.y - c.y, 0)).length if hit is not None else r)
        pts.append(Vector((d.x * r, c.y + d.y * r, z)))
    def out(q): # on the skin, and over the shirt's edge where they meet
        h, m, _, _ = s.tree.find_nearest(q); q = h + m * gap
        for t in trees[1:]:
            h, m, _, dist = t.find_nearest(q, .02)
            if h is not None and (q - h).dot(m) < gap: q = q + m * (gap - (q - h).dot(m))
        return q
    for _ in range(14): pts = [out((pts[i - 1] + pts[i] * 2 + pts[(i + 1) % n]) / 4) for i in range(n)]
    print('[people] chain: %.0f mm around, back %.0f mm over the front, never more than %.1f mm off the skin' % (sum((pts[i] - pts[i - 1]).length for i in range(n)) * 1000, (max(p.z for p in pts) - min(p.z for p in pts)) * 1000, max((q - s.tree.find_nearest(q)[0]).length for q in pts) * 1000))
    run = [0.]; 
    for i in range(len(pts)): run.append(run[-1] + (pts[(i + 1) % len(pts)] - pts[i]).length)
    vs, fs = [], []; L = run[-1] / links; c0 = Vector((0, s.J['neck_01'][0].y, 0))
    def at(d): d %= run[-1]; i = min(len(pts) - 1, int(np.searchsorted(run, d, 'right')) - 1); return pts[i].lerp(pts[(i + 1) % len(pts)], (d - run[i]) / max(1e-9, run[i + 1] - run[i]))
    for i in range(links):
        c = at(i * L); d = (at(i * L + L * .5) - at(i * L - L * .5)).normalized(); n = (c - c0); n.z = 0; n = (n - d * n.dot(d)).normalized(); sd = d.cross(n); tw = .9 if i % 2 else -.25; u = sd * math.cos(tw) + n * math.sin(tw); w = d.cross(u); o = len(vs)
        for j in range(8):
            a = 2 * math.pi * j / 8; cc = c + d * math.cos(a) * L * .66 + u * math.sin(a) * L * .36; rd = (d * math.cos(a) + u * math.sin(a)).normalized()
            for m_ in range(4): b = 2 * math.pi * m_ / 4; vs.append(cc + (rd * math.cos(b) + w * math.sin(b)) * L * .15)
        for j in range(8):
            for m_ in range(4): fs.append((o + j * 4 + m_, o + j * 4 + (m_ + 1) % 4, o + ((j + 1) % 8) * 4 + (m_ + 1) % 4, o + ((j + 1) % 8) * 4 + m_))
    return new('Chain', vs, fs, mat)
