# Builds the bodies traffic wears (7.8): our own designs, no makes or logos, so nothing here needs a licence.
#   python Tools/blender/build_traffic.py [ids...] [--preview folder]      (pip install bpy scipy shapely)
#   or Blender itself: blender --background --factory-startup --python Tools/blender/build_traffic.py -- [ids...]
# Writes Assets/Resources/Traffic/<id>_<letter>.glb. Each holds, in the game's coordinates about the vehicle's middle:
#   Near          the whole body up close: openings with see-through glass, a cabin with a driver, lamps, seams
#   Mid, Far      the same shape with fewer triangles, solid dark glass and the wheels on
#   Wheels_0..n   one axle's pair of wheels each, origin at the axle, so they can turn
#   Brake, High, SignalL, SignalR   the lit lenses, a few millimetres proud of the lens they cover
# Sizes come from Data/vehicles.json (length and width are what the crash and lane rules use, so every body fills them).

import sys, os, math, json
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
import numpy as np
from traffic_kit import *

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
OUT = os.path.join(ROOT, 'Assets', 'Resources', 'Traffic')
NEW = {'school_bus': (10.8, 2.45), 'coach_bus': (13.7, 2.6)}
SIZE = {v['id']: (v['lengthM'], v['widthM']) for v in json.load(open(os.path.join(ROOT, 'Assets', 'Resources', 'Data', 'vehicles.json')))['vehicles']}
SIZE = {**NEW, **SIZE}


# ------------------------------------------------------------------------------------------------ wheels
def wheel(m, side, x, r, w, style, res):
    """One wheel about the axle; x is the middle of the tire, side -1 left."""
    n = 40 if res >= .8 else 14 if res >= .45 else 10; h = w / 2; rim = r * {'truck': .6, 'steel': .62, 'offroad': .52}.get(style, .72)
    if res < .45:
        m.lathe([(-h, rim * .5), (-h, r * .96), (0, r), (h, r * .96), (h, rim)], (x, 0, 0), 'x', 'Tire', n)
        m.lathe([(h * .8, 1e-3), (h * .8, rim)] if side > 0 else [(-h * .8, rim), (-h * .8, 1e-3)], (x, 0, 0), 'x', 'Steel', n); return
    k = min(.03, h * .35)
    tire = [(-h * .82, rim), (-h, rim + (r - rim) * .35), (-h, r - k), (-h + k * .5, r - k * .25), (-h + k * 1.4, r), (h - k * 1.4, r), (h - k * .5, r - k * .25), (h, r - k), (h, rim + (r - rim) * .35), (h * .82, rim)]
    m.lathe(tire, (x, 0, 0), 'x', 'Tire', n)
    X = lambda a: x + side * a  # outward
    metal = {'dark': 'AlloyDark', 'multidark': 'AlloyDark', 'offroad': 'AlloyDark', 'steel': 'Black', 'truck': 'Steel'}.get(style, 'Alloy')
    def turn(prof, mat): m.lathe([(side * a, b) for a, b in (prof if side > 0 else prof[::-1])], (x, 0, 0), 'x', mat, n)
    turn([(h * .1, rim * .95), (h * .86, rim * .955), (h * .9, rim * 1.0), (h * .82, rim * 1.02)][::-1], metal)     # the lip
    turn([(-h * .1, 1e-3), (-h * .1, rim * .97)][::-1], 'Under')
    if style in ('truck', 'steel'):
        # A dished steel wheel: a flat ring with hand holes, the hub standing out of it.
        d = h * (.15 if style == 'steel' else .35)
        turn([(d, rim * .96), (d + h * .12, rim * .8), (d, rim * .45), (h * .62, rim * .36), (h * .66, 1e-3)][::-1], 'Steel' if style == 'truck' else 'Grey')
        for i in range(8 if res >= .8 else 0): a = i * math.pi / 4; m.cyl((X(d + h * .1), math.cos(a) * rim * .72, math.sin(a) * rim * .72), rim * .09, .012, 'x', 'Under', 8)
        return
    m.cyl((X(h * .05), 0, 0), rim * .55, .02, 'x', 'AlloyDark', n)  # the brake disc behind the spokes
    count, wide, twin = {'five': (5, .34, False), 'dark': (5, .3, True), 'ten': (10, .15, False), 'multi': (14, .11, False), 'multidark': (12, .13, False), 'twin': (5, .17, True), 'offroad': (8, .26, False)}[style]
    for i in range(count):
        a0 = 2 * math.pi * i / count
        for off in ((-.17, .17) if twin else (0,)):
            q, f = [], []
            for rr, ww, out in ((.16, wide * .72, .62), (.55, wide * .82, .72), (.985, wide, .84)):
                b = a0 + off * (1.15 if rr > .5 else .8); c, s = math.cos(b), math.sin(b); hw = ww * rim * .5
                for sg, dep in ((-1, out - .3), (-.62, out), (.62, out), (1, out - .3)): q.append((X(h * dep), c * rr * rim - s * hw * sg, s * rr * rim + c * hw * sg))
            for g in range(2):
                for e in range(3): f.append((g * 4 + e, g * 4 + e + 1, g * 4 + e + 5, g * 4 + e + 4))
            q = np.array(q); fs = []
            for t in f:
                nrm = np.cross(q[t[1]] - q[t[0]], q[t[2]] - q[t[0]]); fs.append(t if nrm[0] * side > 0 else t[::-1])
            for t in fs: m.add([q[i] for i in t], [(0, 1, 2, 3)], metal)
    turn([(h * .3, rim * .24), (h * .64, rim * .2), (h * .68, 1e-3)][::-1], metal)


def axle(L, d, track, r, w, style, res, dual=False):
    m = Mesh()
    for s in (-1, 1):
        if dual:
            wheel(m, s, s * (track - w * 1.08), r, w, 'steel' if res >= .45 else style, .46 if res >= .8 else .3); wheel(m, s, s * track, r, w, style, res)
        else: wheel(m, s, s * track, r, w, style, res)
    return m, (0, r, L / 2 - d)


# ------------------------------------------------------------------------------------------------ people and seats
def driver(m, x, y, z, shirt='Shirt', reach=.42):
    """Somebody at the wheel, seen through glass from a car or two away: the seat's cushion is at (x, y, z)."""
    m.ball((x, y + .34, z - .02), (.2, .3, .13), shirt, 10); m.ball((x, y + .74, z + .03), (.078, .115, .098), 'Skin', 12); m.ball((x, y + .785, z + .005), (.086, .1, .1), 'Hair', 10)
    m.cyl((x, y + .6, z + .01), .05, .12, 'y', 'Skin', 8)
    for s in (-1, 1): m.tube([(x + s * .19, y + .5, z), (x + s * .24, y + .3, z + .16), (x + s * .13, y + .36, z + reach)], .042, shirt, 6); m.ball((x + s * .13, y + .37, z + reach + .03), (.04, .045, .05), 'Skin', 6)


def seat(m, x, y, z, mat='Seat', w=.5, high=.62):
    m.box((x, y - .06, z + .06), (w, .16, .52), mat, .05); m.box((x, y + high / 2, z - .2), (w * .94, high, .13), mat, .05, pitch=-12)
    m.box((x, y + high + .1, z - .28), (w * .5, .17, .09), mat, .035, pitch=-8)


# ------------------------------------------------------------------------------------------------ cars
class Car:
    """A car, SUV, van or pickup from a dozen measurements. Everything in metres; d back from the front bumper."""
    base = dict(H=1.46, nose=.78, cowl=(1.42, 1.0), top=(2.12, 1.4), peak=2.7, back=(3.55, 1.38), deck=(4.2, 1.07), tail=.98, belt=(.90, 1.0), crease=(.60, .70), sill=.34, floor=.2,
                r=.335, tw=.225, axles=(.93, 3.76), wheels='five', lead=.24, trail=.2, tumble=.33, doors=(1.62, 2.62, 3.5), glass=(1.72, 3.95), rear='sedan', lamps='slim', grille='wide', clad=False,
                plan=.62, tailplan=.66, crest=.62, seats='Seat', rows=2, trim='Gloss', arch=.055, quarter=True, hoodbow=.03, soft=1.0, lift=0, open=False, exhaust=2, rails=False, flare=0, cab=False)

    def __init__(self, kind, **o):
        self.p = p = type('P', (), {**self.base, **o}); self.kind = kind; self.L, self.W = SIZE[kind] if 'size' not in o else o['size']

    def skin(self, res):
        p, L, W = self.p, self.L, self.W; H = p.H; n = p.nose; (cd, cy), (td, ty), (bd, by), (dd, dy) = p.cowl, p.top, p.back, p.deck; bf, br = p.belt; f = p.floor
        top = [(0, n - .13), (.04, n - .02, .04), (.32, n + (cy - n) * .42 + p.hoodbow, .3), (cd, cy, .16), (td, ty, .34), (p.peak, H, .8), (bd, by, .4 if p.rear in ('sedan', 'coupe') else .18), (dd, dy, .14), (L - .1, p.tail, .08), (L - .03, p.tail - .1, .06), (L, p.tail - .3)]
        ld, tr = p.lead, p.trail
        rail = [(0, n - .17), (.055, n - .05, .05), (.34, n + (cy - n) * .42 - .012, .3), (cd + ld - .06, cy - .012, .14), (td + ld * .7, ty - .055, .3), (p.peak, H - .062, .7), (bd - tr * .6, by - .06, .35 if p.rear in ('sedan', 'coupe') else .14), (dd - tr, dy - .012, .12), (L - .13, p.tail - .03, .08), (L - .04, p.tail - .13, .05), (L, p.tail - .33)]
        foot = [(0, n - .21), (.1, n - .08, .1), (cd, bf + .02, .6), (L * .75, br + .02, .6), (L - .16, p.tail - .055, .1), (L - .05, p.tail - .16, .05), (L, p.tail - .36)]
        belt = [(0, n - .25), (.1, n - .11, .1), (cd, bf - .015, .6), (L * .75, br - .015, .6), (L - .17, p.tail - .085, .1), (L - .05, p.tail - .2, .05), (L, p.tail - .39)]
        cf, cr = p.crease; crease = [(0, cf - .08), (.4, cf, .3), (L - .5, cr, .5), (L, cr - .08)]
        sill = [(0, p.sill + .06), (.35, p.sill, .2), (L - .4, p.sill, .2), (L, p.sill + .08)]; fl = [(0, f + .09), (.5, f, .3), (L - .6, f, .3), (L, f + .12)]
        plan = [(0, p.plan), (.035, p.plan + .1, .03), (.22, .885, .16), (.75, .982, .5), (L * .45, 1, .8), (L - .75, .985, .5), (L - .17, .915, .16), (L - .03, p.tailplan + .14, .035), (L, p.tailplan)]
        railx = [(0, .5), (.4, p.crest, .2), (cd - .1, p.crest + .05, .1), (cd + ld + .1, .96, .1), (dd - tr - .1, .96, .1), (min(dd + .12, L - .02), .78 if p.rear in ('sedan', 'coupe', 'bed') else .9, .1), (L, .76)]
        if p.rear in ('hatch', 'wagon', 'van'): railx = railx[:-2] + [(L, .94)]
        if p.rear == 'bed': railx = railx[:-2] + [(dd + .05, .97), (L, .95)]
        if p.open: railx = [(0, .5), (.4, p.crest, .2), (cd - .1, p.crest + .08, .1), (cd + .3, .95, .2), (L - .8, .95, .2), (L, .76)]
        return Skin(L, W - 2 * p.flare, top, rail, foot, belt, crease, sill, fl, plan, railx, tumble=p.tumble, res=res, soft=p.soft)

    # ---- the glass, as flat outlines
    def panes(self, sk):
        p = self.p
        if p.open: return dict(side=[], dlo=Polygon())
        a, b = p.glass; dd = np.linspace(a, b, 60); lo = np.array([sk.keys(d)[5][1] for d in dd]) + .028; hi = np.array([sk.keys(d)[6][1] for d in dd]) - .055
        ok = hi > lo + .015; dd, lo, hi = dd[ok], lo[ok], hi[ok]
        g = Polygon([*zip(dd, lo), *zip(dd[::-1], hi[::-1])]).buffer(0).simplify(.002); g = g.buffer(-.03).buffer(.03)
        splits = [d for d in p.doors[1:] if dd[0] + .1 < d < dd[-1] - .1]; cut = [LineString([(d, 0), (d + .05, 3)]).buffer(.032 if i == 0 else .026) for i, d in enumerate(splits)]
        side = [q for q in polys(g.difference(unary_union(cut)) if cut else g) if q.area > .015]
        (cd, cy), (td, ty) = p.cowl, p.top; front = sk.plane(cd, cy, td, ty); F = front.length
        x0, x1 = sk.railx(cd + p.lead) * 0 + (sk.keys(cd + p.lead)[6][0]) - .05, sk.keys(td + p.lead * .6)[6][0] - .075
        wind = poly([(-x0, .04), (0, .015, .8), (x0, .04), (x1, F - .03), (0, F - .015, .8), (-x1, F - .03)], .07)
        out = dict(side=side, dlo=g, front=(front, wind)); (bd, by), (dd2, dy) = p.back, p.deck
        if p.rear != 'none':
            fr = sk.plane(dd2, dy, bd, by); G = fr.length; b0, b1 = sk.keys(dd2 - p.trail * .8)[6][0] - .055, sk.keys(bd - p.trail * .4)[6][0] - .06
            out['rear'] = (fr, poly([(-b0, .05), (b0, .05), (b1, G - .05), (-b1, G - .05)], .07 if p.rear != 'bed' else .04))
            if hasattr(p, 'twin'): out['rear'] = (fr, unary_union([poly([(s * .09, G * .42), (s * b1 * .82, G * .42), (s * b1 * .82, G - .2), (s * .09, G - .2)], .06) for s in (-1, 1)]))
        return out

    def build(self, res):
        """The body at a level of detail: 1 up close, .5 in the middle distance, .3 far off."""
        p, L, W = self.p, self.L, self.W; sk = self.skin(res); m = Mesh(); near = res >= .8; mid = res >= .45; self.sk = sk; ps = self.panes(sk)
        side = [sk.side(-1), sk.side(1)]; fr, rr, up = sk.around('front'), sk.around('rear'), sk.above(); z = lambda d: L / 2 - d
        def both(frame, g, mat, off=.003, **k):
            for q in (g, mirror(g)): sk.lay(m, frame, q, mat, off, **k)
        from shapely.geometry import Point
        arches = unary_union([Point(a, p.r + .012).buffer(p.r + p.arch - .003, quad_segs=16) for a in p.axles]) if p.axles else Polygon()
        def sides(g, mat, off=.003, **k):
            g = g.difference(arches)
            for f in side: sk.lay(m, f, g, mat, off, **k)
        cut = []; half = W / 2
        for a in p.axles:
            for s in (-1, 1):
                if not mid: continue
                R = p.r + p.arch; k = 48 if near else 20; q = [(s * (half - w), p.r + .012 + R * math.cos(t), z(a) + R * math.sin(t)) for w in (.31, -.29) for t in np.linspace(0, 2 * math.pi, k, endpoint=False)]
                c = solid(q, [tuple(range(k)), tuple(range(2 * k - 1, k - 1, -1))] + [(i, k + i, k + (i + 1) % k, (i + 1) % k) for i in range(k)], 'Under'); outward(c); cut.append(c)
        if near and not p.open: cut += self.openings(sk, ps)
        if mid and p.rear == 'bed':  # the bed, open to the sky
            d0, d1 = p.deck[0] + .09, L - .1; o = Mesh(); o.box((0, 1.6 + p.lift, (z(d0) + z(d1)) / 2), (W * .76, 1.6, d1 - d0), 'Black'); c = solid(o.v, o.f, 'Black'); outward(c); cut.append(c)
        if mid and p.open: cut.append(prism(poly([(-W * .36, p.cowl[0] + .34), (W * .36, p.cowl[0] + .34), (W * .37, p.back[0]), (-W * .37, p.back[0])], .16), lambda u, w, e: (u, p.floor + .16 if e == 0 else 2, z(w)), 'Dash'))
        if cut: carve(sk, cut, m)
        else: m.add(sk.v, sk.f, 'Paint', sk.n)
        if hasattr(p, 'body'): m.m = [p.body if x == 'Paint' else x for x in m.m]
        if near: self.cabin(m, sk, ps)
        elif not p.open: self.sink(m, ps)
        if p.open: self.screen(m, sk, mid)
        # Glass and the black round it.
        g = 'Glass'; off = -.004 if near else .004
        if not p.open:
            for f in side:
                for q in ps['side']: sk.lay(m, f, q, g, off, step=.1)
                if mid: sk.lay(m, f, ps['dlo'].buffer(.014).difference(unary_union([q.buffer(-.004) for q in ps['side']])), p.trim, .0035, step=.1)
            for k in ('front', 'rear'):
                if k in ps:
                    f, q = ps[k]; sk.lay(m, f, q, g, off, step=.11)
                    if mid: sk.lay(m, f, q.buffer(.012).difference(q.buffer(-.03)), 'Gloss', .003, step=.09)
        self.ends(m, sk, fr, rr, both, res)
        if mid: self.trimming(m, sk, side, up, both, sides, ps, res)
        self.extras(m, sk, res, side, up, fr, rr)
        return m

    def screen(self, m, sk, mid):
        """A convertible's windshield standing by itself, and the folded roof behind the seats."""
        p, L = self.p, self.L; (cd, cy), H = p.cowl, p.screen; x0, x1 = self.W * .375, self.W * .30; n = 9; bot, top = [], []
        for t in np.linspace(-1, 1, n): bend = .2 * (1 - t * t); bot.append((t * x0, cy - .01 + .02 * (1 - t * t), L / 2 - (cd + .26 - bend))); top.append((t * x1, H - .02 + .02 * (1 - t * t), L / 2 - (cd + .86 - bend * .6)))
        q = bot + top; f = [(i, i + 1, n + i + 1, n + i) for i in range(n - 1)]; m.add(q, f, 'Glass'); m.add([(a, b, c - .004) for a, b, c in q], [g[::-1] for g in f], 'Glass')
        if mid: m.tube([bot[0], *top, bot[-1]], .022, 'Gloss', 6)
        m.box((0, p.back[1] + .03, L / 2 - p.back[0] - .17), (self.W * .7, .13, .42), 'Canvas', .06)

    def sink(self, m, ps):
        """The simpler bodies have no window openings: the body's corners under the glass go in a little, so none pokes through it."""
        from shapely.geometry import Point
        side = ps['dlo'].buffer(-.004); flat = [(ps[k][0].axes, ps[k][1].buffer(-.004)) for k in ('front', 'rear') if k in ps]
        for i, v in enumerate(m.v):
            v = np.array(v, float)
            if abs(v[0]) > .4 and side.contains(Point(self.L / 2 - v[2], v[1])): v[0] -= math.copysign(.035, v[0])
            for (a, t, nn), q in flat:
                w = v - a
                if abs(np.dot(w, nn)) < .3 and q.contains(Point(v[0], np.dot(w, t))): v = v - np.array(nn) * .045
            m.v[i] = tuple(v)

    def openings(self, sk, ps):
        p, L = self.p, self.L; cut = []
        # The cabin: the body's own shape a little smaller, from the cowl to the rear glass.
        d0, d1 = p.cowl[0] + p.lead * .55, (p.deck[0] - p.trail * .5 if p.rear != 'none' else p.back[0] - .05); d1 = min(d1, L - .14); rings = []
        for d in np.linspace(d0, d1, 22):
            K = sk.keys(d); lo = p.floor + .14 + p.lift; xb, xg, xr = K[4][0] - .09, K[5][0] - .05, K[6][0] - .06; yb, yg, yr, yt = K[4][1], K[5][1], K[6][1] - .05, K[7][1] - .045
            yr = max(yr, yg + .002); yt = max(yt, yr + .002); xn = min(xb, self.W / 2 - .37); rings.append([(0, lo), (xn, lo), (xn, yb - .13), (xb, yb), (xg, yg), (xr, yr), (xr * .5, yr + (yt - yr) * .78), (0, yt)])
        n = len(rings[0]); v, f = [], []
        for d, r in zip(np.linspace(d0, d1, 22), rings): z = L / 2 - d; v += [(x, y, z) for x, y in r] + [(-x, y, z) for x, y in r[-2:0:-1]]
        k = 2 * n - 2
        for i in range(21): f += [(i * k + a, i * k + (a + 1) % k, (i + 1) * k + (a + 1) % k, (i + 1) * k + a) for a in range(k)]
        f += [tuple(range(k)), tuple(range(22 * k - 1, 21 * k - 1, -1))]; o = solid(v, f, 'Dash'); outward(o); cut.append(o)
        for s in (-1, 1):
            for q in ps['side']: cut.append(prism(q, lambda u, w, e, s=s: (s * (.45 if e == 0 else 1.6), w, L / 2 - u), 'Gloss'))
        for k in ('front', 'rear'):
            if k not in ps: continue
            fr, g = ps[k]; a, t, nn = fr.axes
            for q in polys(g): cut.append(prism(q, lambda u, w, e: tuple(a + t * w + np.array([u, 0, 0]) + nn * (-.09 if e == 0 else .3)), 'Gloss'))
        return cut

    def cabin(self, m, sk, ps):
        p, L = self.p, self.L; z = lambda d: L / 2 - d; y = p.floor + .33 + p.lift + (p.H - 1.46) * .42; cd, cy = p.cowl; x = self.W * .205
        wd = cd + p.lead + .52; sd = wd + .62  # the steering wheel, then the seat
        if not p.open: sd = min(sd, max(p.peak, p.top[0] + .4)); y = min(y, sk.top(sd) - .95)
        m.box((0, cy - .14, z(cd + p.lead + .2)), (self.W * .74, .22, .5), 'Dash', .06)
        m.lathe([(0, .165), (.012, .178), (0, .19), (-.012, .178), (0, .165)], (0, 0, 0), 'z', 'Black', 20); k = 20 * 5
        for i in range(len(m.v) - k, len(m.v)): q = m.v[i]; a = math.radians(24); m.v[i] = (q[0] - x, q[1] * math.cos(a) - q[2] * math.sin(a) + y + .42, q[1] * math.sin(a) + q[2] * math.cos(a) + z(wd))
        for s in (-1, 1): seat(m, s * x, y, z(sd), p.seats)
        driver(m, -x, y, z(sd))
        if hasattr(p, 'bench'):  # rows of high seat backs, seen through the windows
            for d in np.arange(sd + 1.0, L - .8, .95):
                for s in (-1, 1): m.box((s * self.W * .26, float(sk.foot(d)) - .05, z(d)), (self.W * .36, 1.0, .12), p.seats, .04)
        for r in range(1, p.rows):
            d = sd + .8 * r
            if d > p.deck[0] - .1: break
            m.box((0, y - .04, z(d)), (self.W * .62, .16, .5), p.seats, .05); h = .56 if p.open else min(.56, sk.top(d + .3) - .1 - y)
            if h < .25: break
            m.box((0, y - .01 + h / 2, z(d + .25)), (self.W * .62, h, .13), p.seats, .05, pitch=-14)
            for s in ((-1, 1) if p.open or sk.top(d + .34) > y + .73 else ()): m.box((s * x, y + .56, z(d + .3)), (.24, .12, .08), p.seats, .03)

    # ---- the face and the tail
    def ends(self, m, sk, fr, rr, both, res):
        p = self.p; near = res >= .8; mid = res >= .45; lay = lambda f, g, mat, off=.003, **k: sk.lay(m, f, g, mat, off + (0 if near else .012), step=k.pop('step', .05), **k); n, t = p.nose, p.tail; self.lit = {}
        cf, cr = fr.corner, rr.corner; full = lambda f, a, b, e: rect(-e, a, e, b)
        # Headlamps: a dark housing with bright units in it, wrapping onto the fender.
        kind = p.lamps; y = n - .115
        H = {'slim': [(cf - .36, y - .035), (cf + .22, y + .02), (cf + .3, y + .075), (cf - .36, y + .035)], 'tall': [(cf - .27, y - .13), (cf + .04, y - .13), (cf + .13, y + .06), (cf - .27, y + .06)],
             'round': None, 'box': [(cf - .33, y - .1), (cf + .05, y - .1), (cf + .07, y + .06), (cf - .33, y + .06)], 'sharp': [(cf - .42, y - .055), (cf - .05, y - .085), (cf + .3, y + .05), (cf - .05, y + .045), (cf - .42, y - .005)],
             'split': [(cf - .3, y + .0), (cf + .2, y + .03), (cf + .24, y + .065), (cf - .3, y + .05)]}[kind]
        from shapely.geometry import Point
        house = poly(H, .022) if H else Point(cf - .14, y - .03).buffer(.115); self.house = house; both(fr, house, 'Gloss' if near or mid else 'Lens', .003, step=.045); lens = house.buffer(-.012); lit = lens
        x0, y0, x1, y1 = lens.bounds
        if kind == 'round': lit = Point(cf - .14, y - .03).buffer(.08); both(fr, Point(cf - .14, y - .03).buffer(.1), 'Lens', .005, step=.05); both(fr, lit, 'Bulb', .007, step=.05) if near else None
        elif near:
            w = (x1 - x0); unit = [rect(x0 + w * a, y0, x0 + w * b, y1).intersection(lens.buffer(-.008)) for a, b in ((.03, .3), (.34, .6))]
            for q in unit: both(fr, q, 'Lens', .005, step=.04)
            both(fr, unary_union(unit).buffer(-.02), 'Bulb', .007, step=.04); edge = lens.difference(lens.buffer(-.009)); both(fr, edge.intersection(rect(x0, (y0 + y1) / 2 if kind not in ('box', 'tall') else y0, x1, y1)), 'Bulb', .006, step=.045); lit = lens.intersection(rect(x0, y0, x0 + w * .64, y1))
            both(fr, lens.intersection(rect(x0 + w * .8, y0, x1, y1)).buffer(-.004), 'Amber', .005, step=.04)
        elif mid: both(fr, lens, 'Lens', .005, step=.06)
        if kind == 'split': low = poly([(cf - .27, y - .19), (cf - .03, y - .19), (cf - .01, y - .07), (cf - .27, y - .07)], .03); both(fr, low, 'Gloss', .003); both(fr, low.buffer(-.02), 'Lens', .005); both(fr, low.buffer(-.045), 'Bulb', .007) if near else None; lit = low.buffer(-.018)
        self.lit['High'] = (fr, lit); self.lit['SigF'] = (fr, lens.intersection(rect(x0 + (x1 - x0) * .72, y0, x1 + 1, y1)) if kind != 'round' else rect(cf + .02, y - .1, cf + .1, y - .06))
        # The grille and the lower air intake.
        g = p.grille; i = house.bounds[0] - .02
        G = {'wide': poly([(-i, y - .06), (i, y - .06), (i, y + .045), (-i, y + .045)], .03), 'big': poly([(-i * .72, y - .3), (i * .72, y - .3), (i * .98, y + .03), (i * .8, y + .07), (-i * .8, y + .07), (-i * .98, y + .03)], .05),
             'kidney': unary_union([poly([(s * .03, y - .17), (s * .27, y - .15), (s * .31, y + .05), (s * .03, y + .06)], .04) for s in (-1, 1)]), 'box': poly([(-i, y - .15), (i, y - .15), (i, y + .06), (-i, y + .06)], .03),
             'none': rect(-.2, y + .02, .2, y + .03), 'rig': poly([(-i * .78, p.floor + .42), (i * .78, p.floor + .42), (i * .84, y + .02), (i * .7, y + .08), (-i * .7, y + .08), (-i * .84, y + .02)], .07), 'slim': poly([(-i, y - .02), (i, y - .02), (i, y + .035), (-i, y + .035)], .015)}[g]
        lay(fr, G, 'Black', .003)
        if g == 'rig' and mid: lay(fr, rect(-cf - .25, p.floor + .08, cf + .25, p.floor + .34), 'Chrome' if p.trim == 'Chrome' else 'Grey', .012, step=.07)
        lo = p.floor + .13; hi = min(y - .19, lo + .2) if g not in ('big', 'rig') else min(y - .33, lo + .12); air = poly([(-cf + .22, lo + .02), (cf - .22, lo + .02), (cf - .3, hi), (-cf + .3, hi)], .04)
        if hi > lo + .05 and g != 'rig': lay(fr, air, 'Black', .003)
        if near:
            b = G.bounds; bars = unary_union([rect(b[0], yy, b[2], yy + .007) for yy in np.arange(b[1] + .02, b[3] - .01, .03)]) if g != 'none' else Polygon()
            lay(fr, bars.intersection(G.buffer(-.01)), 'AlloyDark', .007); lay(fr, G.difference(G.buffer(-.011)), 'Chrome' if p.trim == 'Chrome' else 'Gloss', .008)
            for q in (1, -1) if g != 'rig' else (): f2 = poly([(q * (cf - .13), lo + .03), (q * (cf + .06), lo + .05), (q * (cf + .06), lo + .15), (q * (cf - .13), lo + .13)], .03); lay(fr, f2, 'Black', .003); lay(fr, f2.buffer(-.03), 'Lens', .006)
            lay(fr, line([(-cf - .5, lo - .02), (cf + .5, lo - .02)], .05), 'Black', .004)
        if p.cab: return
        # Tail lamps.
        k = p.taillamp if hasattr(p, 'taillamp') else 'wide'; y = t - .16
        T = {'wide': [(cr - .30, y - .035), (cr + .22, y - .03), (cr + .30, y + .06), (cr - .30, y + .06)], 'bar': [(0, y + .005), (cr + .22, y - .03), (cr + .28, y + .05), (0, y + .05)], 'tall': [(cr - .1, y - .2), (cr + .1, y - .2), (cr + .1, y + .09), (cr - .1, y + .09)],
             'block': [(cr - .24, y - .1), (cr + .08, y - .1), (cr + .11, y + .06), (cr - .24, y + .06)], 'ell': [(cr - .3, y - .02), (cr - .1, y - .1), (cr + .2, y - .06), (cr + .3, y + .05), (cr - .3, y + .055)], 'pillar': [(cr - .06, y - .36), (cr + .1, y - .36), (cr + .08, y + .1), (cr - .05, y + .1)],
             'three': None}[k]
        if p.rear == 'bed': T = [(cr - .13, y - .24), (cr + .07, y - .24), (cr + .07, y + .1), (cr - .13, y + .1)]
        tl = poly(T, .022) if T else unary_union([poly([(cr - .42 + j * .15, y - .06), (cr - .31 + j * .15, y - .06), (cr - .29 + j * .15, y + .055), (cr - .4 + j * .15, y + .055)], .015) for j in range(3)])
        both(rr, tl, 'RedDeep' if near else 'Red', .003, step=.045); x0, y0, x1, y1 = tl.bounds; inner = tl.buffer(-.011)
        if near:
            both(rr, inner.difference(inner.buffer(-.022)) if k != 'three' else inner, 'Red', .006, step=.04)
            if (x1 - x0) > (y1 - y0) and k != 'three': both(rr, inner.buffer(-.027).intersection(rect(x0, y0, x0 + (x1 - x0) * .3, y1)), 'Lens', .006, step=.04); both(rr, inner.buffer(-.027).intersection(rect(x0 + (x1 - x0) * .36, y0, x1, y1)), 'Red', .006, step=.04)
            elif k != 'three': both(rr, inner.buffer(-.024).intersection(rect(x0, y0 + (y1 - y0) * .12, x1, y0 + (y1 - y0) * .32)), 'Lens', .006, step=.04)
        w = x1 - x0; tallish = (y1 - y0) > w
        if k == 'three': self.lit['Brake'] = (rr, inner); self.lit['SigR'] = (rr, inner.intersection(rect(x1 - .14, y0, x1, y1)))
        else: self.lit['Brake'] = (rr, inner.intersection(rect(x0, y0 + (y1 - y0) * .35, x1, y1)) if tallish else inner.intersection(rect(x0 + (w * .3 if k != 'bar' else 0), y0, x1, y1))); self.lit['SigR'] = (rr, inner.intersection(rect(x0, y0, x1, y0 + (y1 - y0) * .34)) if tallish else inner.intersection(rect(x1 - w * .4, y0, x1, y1)))
        # The bumper: a dark lower part, reflectors, the plate in its recess, the seams of the lid.
        lo = p.floor + .11; val = poly([(-cr - .02, lo + .02), (cr + .02, lo + .02), (cr - .06, lo + .14), (-cr + .06, lo + .14)], .03)
        if mid: lay(rr, val, 'Black', .004, step=.05)
        if mid: self.back(m, sk, rr, both, lay, near, lo, y0, y1, cr)

    def back(self, m, sk, rr, both, lay, near, lo, y0, y1, cr):
        p, L = self.p, self.L; t = p.tail; hatch = p.rear in ('hatch', 'wagon', 'van'); py = (y0 + y1) / 2 - (.02 if hatch else .015)
        if hasattr(p, 'plate'): py = p.plate
        bed = p.rear == 'bed'
        if bed: py = p.floor + .33
        else: lay(rr, poly([(-.24, py - .1), (.24, py - .1), (.21, py + .085), (-.21, py + .085)], .02), 'Black', .003)
        h = sk.hit(*rr(0, py))
        if h is not None and near:
            zz = -L / 2 - .056 if bed else h[0][2] - .012; m.box((0, py - .01, zz), (.305, .152, .012), 'Plate', .004)
            for i in range(7):
                if i != 3: m.box((-.108 + i * .036, py - .015, zz - .007), (.021, .062, .004), 'PlateInk')
            m.box((0, py + .048, zz - .007), (.12, .014, .004), 'PlateInk'); m.box((0, py + .078, zz - .01), (.3, .012, .03), 'Chrome' if p.trim == 'Chrome' else 'Gloss', .004)
        if not near: return
        both(rr, rect(cr - .2, lo + .16, cr - .04, lo + .185), 'Red', .004)
        seam = .008; w = cr - .02
        if p.rear in ('sedan', 'coupe'): lay(rr, line([(-w + .06, t - .02), (-w + .1, y0 - .06, .05), (w - .1, y0 - .06, .05), (w - .06, t - .02)], seam), 'Under', .0045)
        elif p.rear == 'bed':
            q = LineString([(-w + .1, t), (-w + .1, .62 + p.lift), (w - .1, .62 + p.lift), (w - .1, t)]).buffer(.006, cap_style=2, join_style=2); lay(rr, q, 'Under', .0045); lay(rr, rect(-.13, t - .15, .13, t - .11), 'Black', .005)
            m.box((0, p.floor + .32, -L / 2 + .03), (self.W * .86, .17, .16), 'Chrome', .035); lay(rr, rect(-w + .14, t - .36, w - .14, t - .345), 'Under', .004)
        elif not hasattr(p, 'twin'): lay(rr, line([(-w - .02, t + .25), (-w - .0, y0 - .1, .06), (w + .0, y0 - .1, .06), (w + .02, t + .25)], seam), 'Under', .0045)
        lay(rr, line([(-cr - .4, lo + .3), (-w, lo + .3), (w, lo + .3), (cr + .4, lo + .3)], .006), 'Under', .004) if p.rear != 'bed' else None
        if p.exhaust:
            for s in ((-1, 1) if p.exhaust == 2 else (1,)): m.lathe([(-.09, .034), (.0, .034), (0, .04), (-.09, .04)], (s * (cr - .22), lo + .045, -L / 2 + .055), 'z', 'Chrome', 14); m.cyl((s * (cr - .22), lo + .045, -L / 2 + .04), .033, .01, 'z', 'Under', 12)

    # ---- seams, handles, mirrors
    def trimming(self, m, sk, side, up, both, sides, ps, res):
        p, L, W = self.p, self.L, self.W; near = res >= .8; z = lambda d: L / 2 - d; f0 = p.sill + .02
        yb = lambda d: float(sk.keys(d)[4][1])
        # The sills, and dark cladding round the arches on the rugged ones.
        a0, a1 = (*p.axles, L + 9)[:2]; R = p.r + p.arch
        from shapely.geometry import Point
        sides(rect(a0 + R + .02, p.floor, min(a1 - R, L) - .02, p.sill + (.1 if p.clad else .0)), 'Black', .003, step=.12)
        if p.clad:
            for a in p.axles: sides(Point(a, p.r + .012).buffer(R + .055, quad_segs=12).difference(Point(a, p.r + .012).buffer(R - .004, quad_segs=16)).intersection(rect(0, p.floor + .1, L, 2)), 'Black', .005, step=.07)
        elif near:
            for a in p.axles: sides(Point(a, p.r + .012).buffer(R + .014, quad_segs=16).difference(Point(a, p.r + .012).buffer(R - .002, quad_segs=16)).intersection(rect(0, p.floor + .1, L, 2)), 'Paint', .006, step=.08)
        if near:
            for i, d in enumerate(p.doors[:-1] if not hasattr(p, 'small') else ()):
                e = p.doors[i + 1]; back = (e, yb(e) - .02)
                pts = [(d + .02, yb(d)), (d, yb(d) - .18, .1), (d + .03, f0, .06), (min(e, a1 - R - .02) - .02, f0, .08)]
                if e > a1 - R - .05: pts += [(a1 - R * .92, f0 + .22, .1), (e - .02, p.r + R + .05, .12)]
                pts += [(e, yb(e))]; sides(line(pts, .009), 'Under', .0045, step=.09)
                hy = yb(e) - .115
                if not (p.rear == 'van' and i > 0):
                    sides(poly([(e - .24, hy - .03), (e - .07, hy - .03), (e - .07, hy + .03), (e - .24, hy + .03)], .028), 'Under', .0035, step=.05)
                    for s in (-1, 1):
                        h = sk.hit(*side[0 if s < 0 else 1](e - .155, hy))
                        if h is not None: m.box((h[0][0] + s * .012, hy + .004, z(e - .155)), (.022, .026, .19), 'Chrome' if p.trim == 'Chrome' else 'Paint', .009)
            # The hood's seams, seen from above, and the fuel door.
            cd = p.cowl[0]; x = sk.keys(cd)[6][0]; x1 = sk.keys(.42)[6][0]; both(up, line([(x1 + .05, .22), (x + .02, cd - .02)], .008), 'Under', .004, step=.08)
            if a1 < L: sk.lay(m, side[1], line([(a1 - .09 + .25, yb(a1) - .23), (a1 + .32, yb(a1) - .23), (a1 + .32, yb(a1) - .08), (a1 + .16, yb(a1) - .08), (a1 + .16, yb(a1) - .24)], .006, .03), 'Under', .004)
            for s in (() if p.open else (-1, 1)):  # wipers at the foot of the windshield
                fr, _ = ps['front']; a, t, n = fr.axes
                q = [a + t * .05 + np.array([s * .1 - .32, 0, 0]) + n * .02, a + t * .1 + np.array([s * .1 + .1, 0, 0]) + n * .03]
                m.tube(q, .007, 'Black', 5)
        # Mirrors.
        d = p.glass[0] + .05; y = float(sk.foot(d)); h = sk.hit(*side[1](d, y + .02)); x = h[0][0] if h else sk.keys(d)[5][0]
        for s in (-1, 1):
            m.box((s * (x + .06), y + .02, z(d)), (.12, .035, .07), 'Black', .012); c = (s * (x + .185), y + .065, z(d + .0)); w = 1.0 if self.kind not in ('pickup', 'lifted_pickup') else 1.35
            if p.cab: self.big_mirror(m, s, x, y, z(d)); continue
            m.box(c, (.2, .135 * w, .13), 'Paint', .045, taper=(.92, .8)); m.box((c[0], c[1], c[2] - .064), (.165, .1 * w, .012), 'Chrome', .004)
        if near and not p.open and p.rear not in ('bed', 'none'): m.box((0, sk.top(p.back[0] - .12) + .025, z(p.back[0] - .12)), (.035, .06, .17), 'Paint', .014, taper=(.5, .45))
        if p.rails and mid_ok(res):
            for s in (-1, 1):
                pts = []
                for d, up_ in ((p.top[0] + .3, -.01), (p.top[0] + .42, .045), (p.peak, .05), ((p.peak + p.back[0]) / 2, .05), (p.back[0] - .5, .045), (p.back[0] - .36, -.01)): x = sk.keys(d)[6][0] - .035; h = sk.hit((s * x, 5, z(d)), (0, -1, 0)); pts.append((s * x, h[0][1] + up_, z(d)))
                m.tube(pts, .016, 'Black', 6)

    def big_mirror(self, m, s, x, y, z):
        """A truck's tall mirror on its arms."""
        for yy in (y + .18, y + .72): m.tube([(s * (x - .1), yy, z), (s * (x + .2), yy, z + .06)], .014, 'Black', 6)
        m.box((s * (x + .2), y + .45, z + .06), (.2, .66, .09), 'Black', .03); m.box((s * (x + .2), y + .45, z + .012), (.17, .6, .01), 'Chrome')

    def extras(self, m, sk, res, side, up, fr, rr):
        if 'more' in vars(self.p): self.p.more(self, m, sk, res)

    def axles(self, res):
        p = self.p; return [axle(self.L, a, self.W / 2 - p.tw / 2 - .012, p.r, p.tw, p.wheels, res) for a in p.axles]

    def lamps(self):
        """The lit lenses."""
        out = {}
        for name, keys, one in (('Brake', ('Brake',), 0), ('High', ('High',), 0), ('SignalL', ('SigF', 'SigR'), -1), ('SignalR', ('SigF', 'SigR'), 1)):
            m = Mesh()
            for k in keys:
                if k not in self.lit: continue
                f, g = self.lit[k]
                for s in ((-1, 1) if one == 0 else (one,)): self.sk.lay(m, f, g if s > 0 else mirror(g), 'Bulb', .011, step=.05)
            out[name] = m
        return out


def mid_ok(res): return res >= .45


BODIES = {}
def body(key, kind=None, **o):
    BODIES[key] = lambda: Car(kind or key.rsplit('_', 1)[0], **o)


# ---- sedans: a mid-size family one, a fastback, an upright older one, a small one
body('sedan_a')
body('sedan_b', H=1.44, nose=.74, cowl=(1.36, .98), top=(2.1, 1.38), peak=2.6, back=(3.4, 1.37), deck=(4.45, 1.06), tail=1.02, belt=(.88, 1.0), glass=(1.68, 4.1), doors=(1.56, 2.6, 3.46), wheels='multidark', lamps='sharp', grille='big', taillamp='bar', exhaust=0, axles=(.9, 3.8))
body('sedan_c', H=1.44, nose=.76, hoodbow=.015, cowl=(1.5, .96), top=(2.12, 1.38), peak=2.7, back=(3.35, 1.38), deck=(3.82, 1.02), tail=.97, belt=(.88, .93), crease=(.58, .62), tumble=.27, glass=(1.8, 3.72), doors=(1.68, 2.64, 3.42), wheels='multi', lamps='box', grille='slim', taillamp='block', trim='Chrome', r=.318, tw=.205, axles=(.95, 3.7), crest=.72, exhaust=1, seats='SeatTan', soft=.7)
body('sedan_d', H=1.48, nose=.80, cowl=(1.22, 1.02), top=(1.98, 1.42), peak=2.55, back=(3.5, 1.4), deck=(4.28, 1.12), tail=1.05, belt=(.94, 1.04), glass=(1.55, 4.0), doors=(1.45, 2.5, 3.4), wheels='steel', lamps='slim', grille='wide', taillamp='ell', r=.32, tw=.2, axles=(.9, 3.65), exhaust=1)
# ---- coupes: a long-hood one with three-bar tail lamps, a low wedge
body('coupe_a', H=1.36, nose=.80, hoodbow=.05, cowl=(1.62, .98), top=(2.24, 1.29), peak=2.65, back=(3.0, 1.31), deck=(3.95, 1.04), tail=1.02, belt=(.90, .99), crease=(.6, .72), glass=(1.92, 3.6), doors=(1.72, 2.95), wheels='dark', lamps='sharp', grille='box', taillamp='three', r=.35, tw=.265, axles=(.92, 3.66), rear='coupe', rows=2, tumble=.4, sill=.32)
body('coupe_b', H=1.28, nose=.66, hoodbow=.03, cowl=(1.4, .9), top=(2.1, 1.22), peak=2.45, back=(2.85, 1.24), deck=(4.05, .99), tail=.95, belt=(.80, .96), crease=(.55, .7), glass=(1.75, 3.45), doors=(1.6, 2.8), wheels='twin', lamps='slim', grille='slim', taillamp='bar', r=.345, tw=.27, axles=(.88, 3.42), rear='coupe', rows=1, tumble=.42, floor=.16, sill=.29)
# ---- hatchbacks
body('hatchback_a', H=1.5, nose=.80, cowl=(1.14, 1.0), top=(1.86, 1.42), peak=2.4, back=(3.62, 1.4), deck=(4.0, 1.08), tail=1.03, belt=(.92, 1.03), glass=(1.46, 3.72), doors=(1.38, 2.36, 3.2), rear='hatch', trail=.12, wheels='ten', lamps='tall', grille='slim', taillamp='ell', r=.318, tw=.205, axles=(.82, 3.44), exhaust=1)
body('hatchback_b', H=1.53, nose=.84, cowl=(1.0, 1.02), top=(1.66, 1.44), peak=2.3, back=(3.78, 1.44), deck=(4.03, 1.08), tail=1.04, belt=(.94, 1.0), glass=(1.32, 3.86), doors=(1.26, 2.28, 3.14), rear='hatch', trail=.1, wheels='steel', lamps='round', grille='none', taillamp='tall', r=.305, tw=.19, axles=(.74, 3.36), exhaust=1, tumble=.24)
# ---- the convertible, roof down
body('convertible_a', H=1.0, nose=.78, cowl=(1.5, .97), top=(1.95, .985), peak=2.5, back=(3.32, 1.0), deck=(3.95, 1.03), tail=1.0, belt=(.89, .97), glass=(1.7, 3.2), doors=(1.7, 2.95), open=True, screen=1.36, rear='none', rows=2, wheels='five', lamps='sharp', grille='wide', taillamp='three', r=.34, tw=.25, axles=(.92, 3.62), seats='SeatTan', )
# ---- a wagon
body('station_wagon_a', H=1.5, nose=.78, cowl=(1.38, 1.0), top=(2.06, 1.42), peak=2.7, back=(4.5, 1.42), deck=(4.74, 1.08), tail=1.03, belt=(.91, 1.0), glass=(1.7, 4.55), doors=(1.6, 2.6, 3.5), rear='wagon', trail=.1, wheels='multi', lamps='slim', grille='wide', taillamp='ell', axles=(.95, 3.72), clad=True, rails=True, exhaust=1)
# ---- luxury: a big upright one and a sleek one
body('luxury_a', H=1.5, nose=.86, hoodbow=.03, cowl=(1.62, 1.05), top=(2.36, 1.44), peak=3.0, back=(3.95, 1.42), deck=(4.6, 1.12), tail=1.06, belt=(.96, 1.05), glass=(1.94, 4.4), doors=(1.8, 2.92, 3.95), wheels='multi', lamps='slim', grille='kidney', taillamp='ell', trim='Chrome', r=.36, tw=.255, axles=(.9, 4.02), seats='SeatTan')
body('luxury_b', H=1.44, nose=.76, cowl=(1.5, 1.0), top=(2.32, 1.37), peak=2.95, back=(3.75, 1.36), deck=(4.86, 1.08), tail=1.04, belt=(.90, 1.02), glass=(1.85, 4.5), doors=(1.74, 2.88, 3.86), wheels='dark', lamps='split', grille='none', taillamp='bar', r=.365, tw=.26, axles=(.92, 4.05), exhaust=0)
# ---- SUVs: a family three-row, a sleek crossover, a square body-on-frame one, a big one
U = dict(rear='hatch', clad=True, floor=.27, sill=.42, r=.385, tw=.245, arch=.06, trail=.1)
body('suv_a', H=1.80, nose=1.02, cowl=(1.3, 1.2), top=(2.04, 1.72), peak=2.8, back=(4.55, 1.7), deck=(4.84, 1.24), tail=1.18, belt=(1.1, 1.2), crease=(.76, .86), glass=(1.62, 4.62), doors=(1.52, 2.56, 3.5), lamps='slim', grille='big', taillamp='wide', wheels='five', axles=(.94, 3.88), rows=3, rails=True, **U)
body('suv_b', H=1.70, nose=.94, cowl=(1.24, 1.14), top=(2.04, 1.62), peak=2.7, back=(4.25, 1.58), deck=(4.78, 1.2), tail=1.14, belt=(1.03, 1.18), crease=(.72, .84), glass=(1.6, 4.4), doors=(1.5, 2.54, 3.46), lamps='split', grille='slim', taillamp='bar', wheels='multidark', axles=(.92, 3.84), rows=2, exhaust=0, **U)
body('suv_c', H=1.86, nose=1.1, hoodbow=.01, cowl=(1.42, 1.2), top=(1.86, 1.76), peak=2.7, back=(4.72, 1.8), deck=(4.86, 1.24), tail=1.2, belt=(1.12, 1.16), crease=(.78, .82), glass=(1.66, 4.72), doors=(1.58, 2.56, 3.5), lamps='round', grille='box', taillamp='tall', wheels='offroad', axles=(.9, 3.82), rows=2, tumble=.13, crest=.8, soft=.55, plan=.74, tailplan=.8, exhaust=1, lead=.12, **{**U, 'r': .41, 'trail': .05})
body('suv_d', H=1.88, nose=1.08, hoodbow=.02, cowl=(1.4, 1.24), top=(2.02, 1.8), peak=2.9, back=(4.68, 1.8), deck=(4.86, 1.26), tail=1.2, belt=(1.13, 1.2), crease=(.78, .84), glass=(1.7, 4.68), doors=(1.6, 2.64, 3.62), lamps='box', grille='box', taillamp='pillar', wheels='ten', axles=(.93, 3.9), rows=3, tumble=.2, crest=.74, soft=.7, plan=.7, tailplan=.76, trim='Chrome', rails=True, seats='SeatTan', **{**U, 'r': .4, 'trail': .07, 'clad': False})
# ---- minivans
body('minivan_a', H=1.76, nose=.92, cowl=(.98, 1.12), top=(1.86, 1.66), peak=2.9, back=(4.82, 1.66), deck=(5.05, 1.16), tail=1.1, belt=(1.02, 1.1), crease=(.72, .8), glass=(1.4, 4.86), doors=(1.44, 2.5, 3.6), rear='van', trail=.08, lamps='slim', grille='wide', taillamp='pillar', wheels='ten', r=.35, tw=.235, axles=(.98, 4.06), rows=3, tumble=.24, floor=.22, lead=.3, exhaust=1)
body('minivan_b', H=1.78, nose=.98, cowl=(1.12, 1.14), top=(1.86, 1.7), peak=2.9, back=(4.92, 1.7), deck=(5.07, 1.16), tail=1.12, belt=(1.04, 1.07), crease=(.72, .76), glass=(1.5, 4.92), doors=(1.5, 2.54, 3.62), rear='van', trail=.06, lamps='box', grille='slim', taillamp='tall', wheels='steel', r=.335, tw=.215, axles=(.96, 4.04), rows=3, tumble=.2, floor=.22, soft=.75, lead=.26, exhaust=1, trim='Black')
# ---- the taxi: a hybrid sedan with its sign on the roof
def taxi(c, m, sk, res):
    L = c.L; y = c.p.H + .1; m.box((0, y, L / 2 - 2.75), (.72, .17, .26), 'White', .03, taper=(.92, .7)); m.box((0, y - .09, L / 2 - 2.75), (.8, .03, .3), 'Black')
    if res >= .8:
        for i, w in enumerate((.09, .09, .09, .09)):
            for s in (-1, 1): m.box((-.2 + i * .13, y, L / 2 - 2.75 + s * .118), (w, .08, .012), 'Black', pitch=-s * 12)
    if res >= .45:
        for i in range(24):
            for j in range(2):
                if (i + j) % 2 == 0: sk.lay(m, sk.side(-1), rect(1.68 + i * .075, .70 + j * .06, 1.755 + i * .075, .76 + j * .06), 'Black', .004, step=.1); sk.lay(m, sk.side(1), rect(1.68 + i * .075, .70 + j * .06, 1.755 + i * .075, .76 + j * .06), 'Black', .004, step=.1)
body('taxi_a', H=1.47, nose=.76, cowl=(1.4, .99), top=(2.14, 1.41), peak=2.7, back=(3.55, 1.39), deck=(4.4, 1.1), tail=1.03, belt=(.90, 1.02), glass=(1.72, 4.1), doors=(1.6, 2.64, 3.56), wheels='steel', lamps='sharp', grille='slim', taillamp='ell', axles=(.93, 3.82), exhaust=1, more=taxi)
# ---- pickups: a big modern one, an older plain one; and the lifted ones
P = dict(rear='bed', trail=.04, floor=.36, sill=.48, r=.40, tw=.265, arch=.075, tumble=.24, soft=.75, plan=.72, tailplan=.84, crest=.78, hoodbow=.015, exhaust=1, )
body('pickup_a', H=1.9, nose=1.18, cowl=(1.5, 1.26), top=(2.16, 1.82), peak=2.8, back=(3.72, 1.83), deck=(3.84, 1.24), tail=1.22, belt=(1.14, 1.18), crease=(.8, .84), glass=(1.82, 3.7), doors=(1.7, 2.72, 3.68), lamps='tall', grille='box', wheels='ten', axles=(.96, 4.64), rows=2, trim='Chrome', **P)
body('pickup_b', H=1.8, nose=1.04, cowl=(1.44, 1.14), top=(2.02, 1.72), peak=2.5, back=(3.02, 1.73), deck=(3.14, 1.12), tail=1.1, belt=(1.03, 1.06), crease=(.72, .74), glass=(1.74, 3.0), doors=(1.64, 2.86), lamps='box', grille='box', wheels='steel', axles=(.9, 4.5), rows=1, **{**P, 'floor': .32, 'sill': .44, 'r': .37})
def lift(c, m, sk, res):
    L, p = c.L, c.p; z = lambda d: L / 2 - d
    for a in p.axles: m.cyl((0, p.r, z(a)), .07, c.W - .5, 'x', 'Black', 10); m.ball((.12 if a < 2 else 0, p.r, z(a)), (.17, .17, .17), 'Black', 10)
    for s in (-1, 1):
        m.box((s * .45, .78, z(L / 2)), (.1, .16, L - 1), 'Under')
        for a in p.axles: m.tube([(s * .62, p.r + .02, z(a) - .1), (s * .52, 1.05, z(a) - .02)], .045, 'Red', 8)
    if res >= .45:
        m.box((0, sk.top(2.25) + .075, z(2.2)), (1.25, .09, .08), 'Black', .02)
        for i in range(9): m.box((-.52 + i * .13, sk.top(2.25) + .075, z(2.2) + .042), (.1, .06, .008), 'Bulb')
        for s in (-1, 1): m.tube([(s * (c.W / 2 - .2), .74, z(1.9)), (s * (c.W / 2 - .14), .7, z(2.0)), (s * (c.W / 2 - .14), .7, z(3.5)), (s * (c.W / 2 - .2), .74, z(3.6))], .04, 'Black', 8)
Q = {**P, 'floor': .74, 'sill': .86, 'r': .50, 'tw': .36, 'arch': .1, 'flare': .10, 'clad': True, 'more': lift, 'wheels': 'offroad', 'lift': .0}
body('lifted_pickup_a', H=2.3, nose=1.56, cowl=(1.5, 1.64), top=(2.16, 2.22), peak=2.8, back=(3.72, 2.22), deck=(3.84, 1.62), tail=1.6, belt=(1.52, 1.56), crease=(1.18, 1.22), glass=(1.82, 3.7), doors=(1.7, 2.72, 3.68), lamps='tall', grille='box', axles=(1.0, 4.72), rows=2, **Q)
# ---- delivery vans: a high-roof one and a long low one
def van(c, m, sk, res):
    if res < .8: return
    L = c.L
    for f in (sk.side(-1), sk.side(1)):  # the pressed panels where windows would be
        for a, b in ((2.55, 3.75), (3.85, 5.0), (5.1, 6.15)): g = poly([(a, 1.34), (b, 1.34), (b, c.p.H - .42), (a, c.p.H - .42)], .07); sk.lay(m, f, g.difference(g.buffer(-.014)), 'Under', .004, step=.14)
    sk.lay(m, sk.side(1), rect(2.4, 1.2, 5.0, 1.215), 'Under', .005, step=.14)
    rr = sk.around('rear'); sk.lay(m, rr, rect(-.005, .55, .005, c.p.H - .16), 'Under', .0045, step=.1)
N = dict(rear='van', trail=.05, lead=.3, tumble=.1, floor=.3, sill=.42, r=.36, tw=.235, plan=.68, tailplan=.86, crest=.7, soft=.8, trim='Black', lamps='tall', taillamp='tall', wheels='steel', rows=1, exhaust=0, clad=False, more=van, twin=True)
body('delivery_van_a', H=2.62, nose=1.06, cowl=(.98, 1.3), top=(1.86, 2.42), peak=2.9, back=(6.3, 2.54), deck=(6.4, 1.3), tail=1.2, belt=(1.16, 1.2), crease=(.8, .84), glass=(1.4, 2.3), doors=(1.34, 2.34), grille='wide', axles=(1.02, 5.05), **N)
body('delivery_van_b', H=2.2, nose=1.0, cowl=(1.12, 1.24), top=(1.84, 2.06), peak=2.8, back=(6.32, 2.12), deck=(6.41, 1.24), tail=1.16, belt=(1.1, 1.13), crease=(.76, .8), glass=(1.46, 2.36), doors=(1.4, 2.4), grille='box', axles=(1.04, 4.95), **{**N, 'lamps': 'box'})


# ------------------------------------------------------------------------------------------------ trucks and trailers
class Rig:
    """Anything longer than its cab: a cab (a Car) with work behind it, and perhaps a trailer on a hitch."""
    def __init__(self, kind, cab, load=None, axles=(), tail=(), trailer=None, taxles=(), ttail=(), hitch=None):
        self.L, self.W = SIZE[kind]; self.cab, self.load, self.ax, self.tail, self.tr, self.tax, self.ttail, self.hitch = cab, load, axles, tail, trailer, taxles, ttail, hitch
        self.dz = self.L / 2 - cab.L / 2

    def build(self, res):
        m = Mesh(); m.merge(self.cab.build(res), (0, 0, self.dz))
        if self.load: self.load(m, res, lambda d: self.L / 2 - d)
        red(m, self.tail, res); return m

    def axles(self, res): return [(w, (at[0], at[1], at[2] + self.dz)) for w, at in self.cab.axles(res)] + [axle(self.L, *a[:5], res, a[5] if len(a) > 5 else False) for a in self.ax]

    def lamps(self):
        out = self.cab.lamps(); r = {}
        for k, v in out.items(): r[k] = Mesh(); r[k].merge(v, (0, 0, self.dz))
        lit(r, self.tail); return r

    def trailer(self, res): m = Mesh(); self.tr(m, res, lambda b: -b); red(m, self.ttail, res); return m
    def trailer_axles(self, res): return [axle(0, *a[:5], res, a[5] if len(a) > 5 else False) for a in self.tax]
    def trailer_lamps(self): r = {k: Mesh() for k in ('Brake', 'SignalL', 'SignalR')}; lit(r, self.ttail); return r


def red(m, tail, res):
    """Tail lamps as (x, y, z, width, height), on both sides."""
    for x, y, z, w, h in tail:
        for s in (-1, 1):
            m.box((s * x, y, z + .01), (w + .03, h + .03, .03), 'Black'); m.box((s * x, y, z - .012), (w, h, .02), 'Red')


def lit(r, tail):
    for i, (x, y, z, w, h) in enumerate(tail):
        for s in (-1, 1):
            q = [(s * x - w / 2, y - h / 2, z - .03), (s * x + w / 2, y - h / 2, z - .03), (s * x + w / 2, y + h / 2, z - .03), (s * x - w / 2, y + h / 2, z - .03)]
            r['Brake'].add(q, [(0, 3, 2, 1)], 'Bulb', [(0, 0, -1)] * 4)
            if i == 0: r['SignalL' if s < 0 else 'SignalR'].add([(a, b, c - .006) for a, b, c in q], [(0, 3, 2, 1)], 'Bulb', [(0, 0, -1)] * 4)


def van_box(m, res, W, y0, y1, za, zb, skin='White', stripe=None, doors='swing', posts=True):
    """A cargo box from za (front) back to zb: rounded edges, rails, posts, its rear doors."""
    c = (za + zb) / 2; D = za - zb; h = y1 - y0
    m.box((0, (y0 + y1) / 2, c), (W, h, D), skin, .05 if res >= .45 else 0)
    if stripe: m.box((0, y0 + h * .46, c), (W + .034, h * .2, D - .2), stripe)
    if res < .45: return
    for s in (-1, 1):
        m.box((s * (W / 2 + .004), y0 + .06, c), (.03, .13, D), 'Steel'); m.box((s * (W / 2 + .002), y1 - .05, c), (.02, .1, D), 'Steel')
        if posts and res >= .8:
            for z in np.arange(zb + .6, za - .3, .62): m.box((s * (W / 2 + .003), (y0 + y1) / 2, z), (.012, h - .26, .035), 'Steel' if skin != 'White' else 'White')
        for i, z in enumerate(np.arange(zb + .5, za - .3, .62 if res >= .8 else 1.24)): m.box((s * (W / 2 + .022), y0 + .06, z), (.006, .05, .3), 'Red' if i % 2 else 'White')
    f = zb - .004
    for s in (-1, 1): m.box((s * (W / 2 - .05), (y0 + y1) / 2, f), (.1, h, .03), 'Steel')
    m.box((0, y1 - .06, f), (W, .12, .03), 'Steel'); m.box((0, y0 + .05, f), (W, .1, .04), 'Steel')
    if doors == 'swing':
        m.box((0, (y0 + y1) / 2, f - .004), (.02, h - .2, .02), 'Under')
        if res >= .8:
            for x in (-.78, -.3, .3, .78):
                m.cyl((x, (y0 + y1) / 2, f - .03), .016, h - .16, 'y', 'Steel', 8); m.box((x + .06, y0 + h * .3, f - .04), (.2, .035, .02), 'Steel')
            for s in (-1, 1):
                for y in np.linspace(y0 + .35, y1 - .35, 4): m.box((s * (W / 2 - .1), y, f - .02), (.12, .06, .03), 'Steel')
    else:
        for y in np.arange(y0 + .3, y1 - .2, .32 if res >= .8 else .64): m.box((0, y, f - .002), (W - .24, .014, .02), 'Under')
        if res >= .8: m.box((0, y0 + .2, f - .02), (.3, .06, .03), 'Steel')
    if res >= .8:
        for x in (-.18, 0, .18): m.box((x, y1 - .05, f - .02), (.1, .035, .02), 'Red')


def chassis(m, res, z, d0, d1, y=.78, w=.42):
    for s in (-1, 1): m.box((s * w, y, (z(d0) + z(d1)) / 2), (.09, .26, abs(z(d0) - z(d1))), 'Under')
    m.box((0, y, (z(d0) + z(d1)) / 2), (w * 2, .08, abs(z(d0) - z(d1)) - .1), 'Under')


def under_guard(m, W, z, y=.55):
    m.box((0, y, z + .06), (W * .9, .11, .1), 'Steel')
    for s in (-1, 1): m.box((s * .7, y + .3, z + .08), (.08, .55, .08), 'Under')


def flaps(m, W, z, x=.9, y=.55):
    for s in (-1, 1): m.box((s * x, y, z), (.6, .72, .015), 'Black')


def cab(L, W, **o):
    d = dict(size=(L, W), cab=True, rear='none', floor=.55, sill=.7, r=.5, tw=.28, wheels='truck', soft=.8, tumble=.08, lead=.22, trail=.04, plan=.74, tailplan=.96, crest=.6, rows=1, trim='Black', exhaust=0, lamps='box', grille='box', arch=.1, tail=1.7)
    return Car('semi', **{**d, **o})


MEDIUM = dict(H=2.62, nose=1.5, hoodbow=.03, cowl=(1.08, 1.78), top=(1.62, 2.5), peak=2.1, back=(2.78, 2.6), deck=(2.86, 1.9), belt=(1.56, 1.6), crease=(1.0, 1.05), glass=(1.36, 2.6), doors=(1.3, 2.62), axles=(1.18,), r=.47, floor=.5, sill=.62, grille='rig')

def box_load(m, res, z):
    chassis(m, res, z, 1.4, 8.9); van_box(m, res, 2.5, 1.0, 3.58, z(3.1), z(9.0), doors='roll'); m.box((0, 3.1, z(2.95)), (2.0, .5, .3), 'White', .1)
    if res >= .45: under_guard(m, 2.4, z(9.0), .5); flaps(m, 2.4, z(7.95), .86, .45); m.box((1.0, .62, z(4.3)), (.42, .42, .9), 'Steel', .06); m.box((-1.02, .62, z(4.2)), (.36, .4, .7), 'Black', .04)
BODIES['box_truck_a'] = lambda: Rig('box_truck', cab(3.0, 2.3, **MEDIUM), box_load, [(7.25, 1.06, .47, .25, 'truck', True)], [(1.02, .86, -4.5, .2, .11), (.76, .86, -4.5, .16, .11)])
def box_load_b(m, res, z):
    chassis(m, res, z, 1.4, 8.9); van_box(m, res, 2.5, 1.0, 3.5, z(3.0), z(9.0), doors='roll', stripe='Paint')
    if res >= .45: under_guard(m, 2.4, z(9.0), .5); flaps(m, 2.4, z(7.95), .86, .45); m.box((1.0, .62, z(4.3)), (.42, .42, .9), 'Steel', .06)
# The cab-over kind city deliveries use: a flat face over the engine.
FLAT = dict(H=2.45, nose=1.42, hoodbow=0, cowl=(.24, 1.52), top=(.62, 2.32), peak=1.2, back=(1.9, 2.42), deck=(1.97, 1.6), belt=(1.42, 1.44), crease=(.95, .98), glass=(.6, 1.62), doors=(.52, 1.66), axles=(1.28,), r=.42, floor=.46, sill=.6, tail=1.5, lamps='slim', grille='slim', lead=.12)
BODIES['box_truck_b'] = lambda: Rig('box_truck', cab(2.1, 2.2, **FLAT), lambda m, r, z: (box_load_b(m, r, z), m.box((0, 2.2, z(2.5)), (2.3, 2.3, .95), 'White', .05), m.box((0, .8, z(2.4)), (1.9, .4, .8), 'Black'))[0], [(7.0, 1.06, .42, .23, 'truck', True)], [(1.02, .86, -4.5, .2, .11), (.76, .86, -4.5, .16, .11)])

# ---- tractors: a smooth long-haul sleeper, an older square one with stacks, a day cab
SLEEP = dict(H=3.86, nose=1.62, hoodbow=.1, cowl=(1.95, 2.0), top=(2.6, 2.95), peak=4.3, back=(4.98, 3.84), deck=(5.06, 2.6), belt=(1.62, 1.75), crease=(1.05, 1.1), glass=(2.2, 3.36), doors=(2.14, 3.42), axles=(1.2,), r=.52, tw=.3, tumble=.05, lamps='sharp', grille='rig', plan=.62)
SQUARE = dict(H=3.1, nose=1.72, hoodbow=.03, cowl=(2.05, 1.98), top=(2.36, 2.86), peak=3.0, back=(4.9, 3.08), deck=(5.0, 2.4), belt=(1.7, 1.72), crease=(1.1, 1.12), glass=(2.3, 3.4), doors=(2.26, 3.46), axles=(1.1,), r=.52, tw=.3, tumble=.04, lamps='round', grille='rig', plan=.8, trim='Chrome', soft=.45, lead=.1, crest=.72)
DAY = dict(H=2.95, nose=1.66, hoodbow=.08, cowl=(1.85, 1.95), top=(2.42, 2.8), peak=2.9, back=(3.5, 2.92), deck=(3.6, 2.3), belt=(1.62, 1.7), crease=(1.05, 1.1), glass=(2.12, 3.26), doors=(2.06, 3.3), axles=(1.15,), r=.52, tw=.3, tumble=.05, lamps='box', grille='rig', plan=.68)

def tractor(back, stacks=False, tanks='Chrome'):
    def f(m, res, z):
        chassis(m, res, z, 1.2, 7.6, .82); m.box((0, 1.12, z(6.5)), (.95, .1, 1.0), 'Under', .04 if res >= .8 else 0)
        for s in (-1, 1):
            m.cyl((s * .98, .74, z(back - .9)), .31, 1.5, 'z', tanks, 18 if res >= .8 else 8)
            if res >= .45: m.box((s * 1.06, 1.14, z(6.8)), (.34, .03, 2.3), 'Black'); m.box((s * .98, 1.06, z(back + .05)), (.5, .04, .4), 'Steel')
            if stacks: m.cyl((s * 1.12, 2.5, z(back + .14)), .085, 2.6, 'y', 'Chrome', 12 if res >= .8 else 6)
        if res >= .45: flaps(m, 2.4, z(8.05), .92, .56)
        if res >= .8:
            for s, c in ((-.12, 'Red'), (0, 'Black'), (.12, 'Blue')): m.tube([(s, 1.7, z(back + .1)), (s, 1.25, z(back + .5)), (s, 1.5, z(back + .95))], .016, c, 6)
    return f
DRIVE = [(6.0, 1.03, .52, .26, 'truck', True), (7.3, 1.03, .52, .26, 'truck', True)]

def dry_van(skin='White', stripe=None, reefer=False):
    def f(m, res, z):
        van_box(m, res, 2.6, 1.2, 4.05, z(-.9), z(15.25), skin, stripe)
        if reefer: m.box((0, 3.05, z(-1.14)), (1.9, 1.5, .46), 'White', .12); m.box((0, 3.0, z(-1.38)), (1.5, .8, .02), 'Black')
        m.box((0, 1.06, z(7.2)), (1.1, .2, 14.5), 'Under')
        if res >= .45:
            under_guard(m, 2.6, z(15.25)); flaps(m, 2.6, z(13.6)); m.box((0, .82, z(12.3)), (1.0, .3, 2.9), 'Under')
            for s in (-1, 1): m.box((s * .6, .72, z(1.7)), (.1, .95, .1), 'Under'); m.box((s * .6, .25, z(1.7)), (.24, .04, .28), 'Under'); m.box((s * 1.24, .76, z(6.7)), (.02, .78, 7.2), skin)
    return f
def container(m, res, z):
    m.box((0, 2.7, z(7.2)), (2.44, 2.6, 15.6), 'Blue')
    if res >= .45:
        for s in (-1, 1):
            for q in np.arange(-.3, 14.8, .29 if res >= .8 else .58): m.box((s * 1.225, 2.7, z(q)), (.03, 2.3, .13 if res >= .8 else .26), 'Blue')
            for q in (-.55, 14.95): m.box((s * 1.19, 2.7, z(q)), (.12, 2.64, .14), 'Blue')
            m.box((s * .6, .72, z(1.7)), (.1, .9, .1), 'Under')
        for x in (-.78, -.3, .3, .78): m.cyl((x, 2.7, z(15.06)), .018, 2.4, 'y', 'Steel', 8)
        m.box((0, 2.7, z(15.01)), (.03, 2.4, .02), 'Under'); under_guard(m, 2.5, z(15.2)); flaps(m, 2.5, z(13.6))
    for s in (-1, 1): m.box((s * .5, 1.16, z(7.2)), (.14, .3, 15.8), 'Black')
    m.box((0, 1.2, z(15.1)), (2.44, .18, .2), 'Black'); m.box((0, 1.0, z(12.3)), (1.0, .4, 2.9), 'Under')
TAND = [(11.7, 1.03, .52, .26, 'truck', True), (12.95, 1.03, .52, .26, 'truck', True)]; TT = [(1.08, 1.0, -15.25, .2, .11), (.8, 1.0, -15.25, .16, .11)]
BODIES['semi_a'] = lambda: Rig('semi', cab(5.2, 2.5, **SLEEP), tractor(5.1), DRIVE, (), dry_van(), TAND, TT, 6.5)
BODIES['semi_b'] = lambda: Rig('semi', cab(5.1, 2.4, **SQUARE), tractor(5.0, True), DRIVE, (), dry_van(reefer=True, stripe='Paint'), TAND, TT, 6.5)
BODIES['semi_c'] = lambda: Rig('semi', cab(3.7, 2.45, **DAY), tractor(3.65), DRIVE, (), container, TAND, TT, 6.5)
def tank(mat):
    def f(m, res, z):
        n = 28 if res >= .8 else 16 if res >= .45 else 10; prof = [(-13.1, .02), (-13.08, .6), (-12.9, 1.02), (-12.6, 1.12), (.5, 1.12), (.8, 1.02), (.98, .6), (1.0, .02)]; at = len(m.v)
        m.lathe(prof, (0, 0, 0), 'z', mat, n); m.v[at:] = [(x * 1.06, y * .9 + 2.16, zz) for x, y, zz in m.v[at:]]
        m.box((0, 3.2, z(6)), (.5, .07, 11.6), 'Black'); m.box((0, 1.12, z(6.2)), (.9, .24, 13.4), 'Under')
        if res >= .45:
            for d in (.6, 3.4, 6.2, 9.0, 11.8): at = len(m.v); m.lathe([(-.03, 1.125), (-.03, 1.145), (.03, 1.145), (.03, 1.125)], (0, 0, 0), 'z', 'Steel', n); m.v[at:] = [(x * 1.06, y * .9 + 2.16, zz - d) for x, y, zz in m.v[at:]]
            for d in (1.8, 4.8, 7.6, 10.4): m.cyl((0, 3.26, z(d)), .26, .1, 'y', 'Steel', 14)
            for s in (-1, 1): m.box((s * 1.12, .98, z(4.6)), (.3, .34, 4.6), mat, .05); m.box((s * .6, .7, z(2.2)), (.1, .9, .1), 'Under'); m.box((s * 1.19, 2.1, z(6)), (.012, .1, 11), 'Red')
            under_guard(m, 2.4, z(13.25)); flaps(m, 2.4, z(12.2)); m.box((0, 1.15, z(13.2)), (2.3, .22, .1), 'Steel')
            for zz in (-13.2, 0): pass
            m.box((0, 1.95, z(13.12)), (.27, .27, .01), 'Red', pitch=0); m.box((0, 1.95, z(13.128)), (.19, .05, .01), 'White')  # the flammable placard's place
        if res >= .8:
            for s in (-.22, .22): m.tube([(s, 1.3, z(13.16)), (s, 3.2, z(13.02))], .018, 'Steel', 6)
            for y in np.arange(1.45, 3.1, .3): m.tube([(-.22, y, z(13.16 - (y - 1.3) * .07)), (.22, y, z(13.16 - (y - 1.3) * .07))], .013, 'Steel', 5)
    return f
TAND2 = [(10.2, 1.0, .52, .26, 'truck', True), (11.45, 1.0, .52, .26, 'truck', True)]; TT2 = [(.98, 1.15, -13.3, .18, .11), (.7, 1.15, -13.3, .16, .11)]
BODIES['tanker_gasoline_a'] = lambda: Rig('tanker_gasoline', cab(3.7, 2.45, **DAY), tractor(3.65), DRIVE, (), tank('Chrome'), TAND2, TT2, 6.5)
BODIES['tanker_diesel_a'] = lambda: Rig('tanker_diesel', cab(3.7, 2.45, **{**DAY, 'lamps': 'round'}), tractor(3.65, True), DRIVE, (), tank('White'), TAND2, TT2, 6.5)

# ---- the rollback, its bed tilted to the road: heights from Sim/VehicleShape, so the ramp you see is the one you drive up
def rollback(m, res, z):
    L = 9.6; chassis(m, res, z, 1.4, 6.5, .8); a = (0.15, L); b = (2.9, 3.0); half = 1.2; t = .1
    q = [(-half, a[0] - t, z(a[1])), (half, a[0] - t, z(a[1])), (half, a[0], z(a[1])), (-half, a[0], z(a[1])), (-half, b[0] - t, z(b[1])), (half, b[0] - t, z(b[1])), (half, b[0], z(b[1])), (-half, b[0], z(b[1]))]
    m.add(q, [(0, 1, 2, 3), (7, 6, 5, 4), (0, 4, 5, 1), (1, 5, 6, 2), (2, 6, 7, 3), (3, 7, 4, 0)], 'Steel'); slope = math.degrees(math.atan2(b[0] - a[0], a[1] - b[1]))
    c = ((a[0] + b[0]) / 2, (z(a[1]) + z(b[1])) / 2); D = math.hypot(b[0] - a[0], a[1] - b[1])
    for s in (-1, 1): m.box((s * half, c[0] + .03, c[1]), (.07, .16, D), 'Paint', pitch=-slope); m.box((s * .45, c[0] - .16, c[1]), (.1, .2, D * .96), 'Under', pitch=-slope)
    m.box((0, 2.95, z(3.05)), (2.3, .7, .08), 'Steel'); m.cyl((0, 1.4, z(4.6)), .1, 1.3, 'y', 'Chrome', 10)
    if res >= .45:
        m.box((0, 2.68, z(2.2)), (1.4, .12, .3), 'Amber', .04); flaps(m, 2.4, z(7.72), .86, .42)
        for s in (-1, 1): m.box((s * 1.0, .7, z(4.2)), (.4, .5, 1.2), 'Paint', .04)
BODIES['rollback_a'] = lambda: Rig('rollback', cab(3.0, 2.28, **{**MEDIUM, 'H': 2.58, 'back': (2.78, 2.56), 'peak': 2.1}), rollback, [(5.9, .98, .47, .25, 'truck', True), (7.1, .98, .47, .25, 'truck', True)], [(1.0, .42, -4.76, .2, .1)])

# ---- the motorhome: one big shell with the driver up front
def coach_trim(c, m, sk, res):
    L = c.L; z = lambda d: L / 2 - d
    if res >= .45:
        for f in (sk.side(-1), sk.side(1)):
            for i, mat in enumerate(('Paint', 'Grey')): sk.lay(m, f, poly([(.9, 1.0 + i * .32), (3.6, 1.02 + i * .32), (5.6, 1.5 + i * .26), (L - .2, 1.55 + i * .26), (L - .2, 1.72 + i * .26), (5.5, 1.68 + i * .26), (3.5, 1.24 + i * .3), (.9, 1.2 + i * .3)], .1), mat, .004, step=.2)
        for d, w in ((4.0, .95), (7.6, .95)): m.box((0, c.p.H + .1, z(d)), (.8, .24, w), 'White', .07)
        m.box((c.W / 2 + .05, c.p.H - .16, z(5.4)), (.16, .16, 4.6), 'Canvas', .05)
    if res >= .8:
        for s in (-1, 1): sk.lay(m, sk.side(s), unary_union([line([(a, .55), (a, .98)], .012) for a in np.arange(3.2, 7.6, 1.1)]), 'Under', .005)
        for y in np.arange(.9, 3.1, .28): m.tube([(.62, y, -L / 2 - .05), (1.0, y, -L / 2 - .05)], .013, 'Steel', 5)
        for x in (.62, 1.0): m.tube([(x, .85, -L / 2 - .05), (x, 3.3, -L / 2 - .05)], .013, 'Steel', 5)
BODIES['motorhome_a'] = lambda: Car('motorhome', H=3.3, nose=1.36, hoodbow=0, cowl=(.22, 1.52), top=(.62, 2.95), peak=3, back=(10.8, 3.27), deck=(10.88, 1.7), tail=1.4, belt=(1.42, 1.5), crease=(.9, .95), floor=.45, sill=.6, glass=(.75, 8.8), doors=(.7, 1.9, 2.9, 4.7, 6.9, 8.9), rear='wagon', trail=.03, tumble=.03, lead=.1, plan=.82, tailplan=.93, crest=.8, soft=.8, lamps='box', grille='slim', taillamp='tall', trim='Gloss', r=.5, tw=.3, wheels='truck', arch=.08, axles=(1.95, 8.0), rows=1, exhaust=1, seats='SeatTan', body='White', small=True, more=coach_trim)

# ---- things on a hitch behind a pickup or an SUV
def camper(m, res, z):
    W = 2.5; r = .16 if res >= .45 else 0
    m.box((0, 2.85, z(-1.05)), (W * .97, 1.6, 2.9), 'White', r); m.box((0, 2.2, z(5.45)), (W, 3.0, 10.0), 'White', r)
    if res >= .45:
        for s in (-1, 1):
            m.box((s * (W / 2 + .004), 1.45, z(5.5)), (.012, .34, 9.6), 'Paint'); m.box((s * (W / 2 + .004), 1.8, z(5.5)), (.012, .1, 9.6), 'Grey')
            for d, w in ((-1.2, .9), (1.6, 1.1), (4.4, 1.5), (8.6, 1.0)): m.box((s * (W / 2 + .006), 2.75, z(d)), (.016, .66, w), 'Gloss')
            m.box((s * .55, .8, z(.75)), (.1, 1.2, .1), 'Under')
        m.box((W / 2 + .006, 1.9, z(3.0)), (.02, 1.95, .72), 'White', .01); m.box((W / 2 + .018, 1.9, z(3.0)), (.01, 1.99, .76), 'Grey'); m.box((W / 2 + .03, 1.9, z(3.0)), (.012, 1.93, .7), 'White')
        m.box((W / 2 + .09, 3.45, z(5.4)), (.17, .16, 4.4), 'Canvas', .05); m.box((0, 2.8, z(10.46)), (1.3, .6, .014), 'Gloss')
        for d in (2.0, 6.0): m.box((0, 3.78, z(d)), (.8, .2, .9), 'White', .06)
    m.box((0, .78, z(5.6)), (1.4, .24, 9.6), 'Under'); m.cyl((0, 1.5, z(0)), .08, 1.1, 'y', 'Under', 8); m.box((0, .62, z(10.42)), (2.3, .16, .12), 'Black')
def boat(m, res, z):
    # A runabout, bow forward: sections of a V hull, each (back from the hitch, half width at the rail, rail, chine half width, chine, keel).
    S = [(1.15, .03, 1.93, .02, 1.6, 1.45), (1.6, .42, 1.92, .2, 1.28, 1.02), (2.3, .82, 1.9, .55, 1.08, .8), (3.3, 1.1, 1.87, .86, .98, .7), (4.8, 1.2, 1.84, 1.0, .95, .68), (6.4, 1.2, 1.82, 1.02, .95, .68), (7.7, 1.14, 1.82, 1.0, .95, .68)]
    if res < .45: S = S[::2]
    def strip(a, b, mat, flip):
        v, f = [], []
        for i in range(len(a)): v += [a[i], b[i]]
        for i in range(len(a) - 1): f.append((2 * i, 2 * i + 1, 2 * i + 3, 2 * i + 2))
        n = np.zeros((len(v), 3))
        for q in f:
            x = np.cross(np.array(v[q[1]]) - v[q[0]], np.array(v[q[3]]) - v[q[0]])
            for i in q: n[i] += x
        n /= np.maximum(1e-9, np.linalg.norm(n, axis=1))[:, None]
        if flip: n = -n; f = [q[::-1] for q in f]
        m.add(v, f, mat, n)
    for s in (-1, 1):
        rail = [(s * a, y, z(d)) for d, a, y, *_ in S]; mid = [(s * (a * .55 + c * .45), y * .55 + e * .45, z(d)) for d, a, y, c, e, k in S]; ch = [(s * c, e, z(d)) for d, a, y, c, e, k in S]; ke = [(0, k, z(d)) for *_, k in [(q[0], q[-1]) for q in S] for d in [0]] if False else [(0, q[5], z(q[0])) for q in S]
        strip(rail, mid, 'White', s > 0); strip(mid, ch, 'Paint', s > 0); strip(ch, ke, 'White', s > 0)
        deck = [(s * max(.0, a - .16), y + .05, z(d)) for d, a, y, *_ in S]; strip(deck, rail, 'White', s > 0)
    dd = [q for q in S if q[0] <= 4.9]; strip([(-max(0, q[1] - .16), q[2] + .05, z(q[0])) for q in dd], [(max(0, q[1] - .16), q[2] + .05, z(q[0])) for q in dd], 'White', False)
    m.box((0, 1.4, z(7.7)), (2.1, .84, .05), 'White'); m.box((0, 1.5, z(6.2)), (2.0, .04, 2.9), 'Grey')
    if res >= .45:
        m.box((0, 1.78, z(4.95)), (1.9, .4, .3), 'White', .06); m.box((0, 2.12, z(4.75)), (1.8, .36, .03), 'Gloss', pitch=-35)
        for s in (-1, 1): seat(m, s * .5, 1.65, z(5.7), 'White', .5, .45)
        m.box((0, 1.7, z(7.2)), (1.8, .3, .5), 'White', .07)
        m.box((0, 1.85, z(7.98)), (.42, .6, .5), 'Black', .1); m.box((0, 1.1, z(7.98)), (.12, 1.0, .26), 'Black', .04)  # the outboard
        for s in (-1, 1): m.tube([(s * .16, 2.02, z(1.4)), (s * .6, 2.2, z(2.0)), (s * .92, 2.18, z(3.0)), (s * 1.0, 1.9, z(4.2))], .014, 'Chrome', 6); m.box((s * .75, .74, z(5.4)), (.1, .1, 4.6), 'Steel'); m.box((s * 1.1, .74, z(6.2)), (.26, .03, .9), 'Black')
    m.box((0, .55, z(1.7)), (.1, .1, 3.4), 'Steel'); m.box((0, .55, z(6.2)), (2.0, .1, .1), 'Steel')
    for s in (-1, 1): m.box((s * .62, .55, z(5.2)), (.08, .1, 5.4), 'Steel')
    m.box((0, .62, z(7.95)), (2.2, .09, .08), 'Steel')
TOW = dict(H=1.9, nose=1.18, cowl=(1.5, 1.26), top=(2.16, 1.82), peak=2.8, back=(3.72, 1.83), deck=(3.84, 1.24), tail=1.22, belt=(1.14, 1.18), crease=(.8, .84), glass=(1.82, 3.7), doors=(1.7, 2.72, 3.68), lamps='tall', grille='box', wheels='ten', rows=2, trim='Chrome', size=(5.8, 2.05), **P)
BODIES['fifth_wheel_a'] = lambda: Rig('fifth_wheel', Car('pickup', axles=(.96, 4.9), **TOW), lambda m, r, z: m.box((0, 1.1, z(4.9)), (1.0, .3, .5), 'Under'), (), (), camper, [(7.7, 1.02, .4, .24, 'steel'), (8.65, 1.02, .4, .24, 'steel')], [(1.05, 1.02, -10.48, .22, .14)], 4.9)
BODIES['suv_boat_a'] = lambda: Rig('suv_boat', Car('suv', size=(5.0, 2.0), **{k: v for k, v in vars(BODIES['suv_d']().p).items()}), lambda m, r, z: m.box((0, .5, z(5.08)), (.09, .08, .3), 'Under'), (), (), boat, [(6.2, 1.1, .36, .22, 'ten')], [(.95, .66, -8.0, .2, .1)], 5.18)

# ---- the landscaper: gate down, mower strapped on, heights from Sim/VehicleShape
def mower(m, res, z):
    L = 12.2; b = lambda x: x - L / 2; W = 2.1; g0, bed = .12, .6; ang = math.degrees(math.atan2(bed - g0, 1.5)); D = math.hypot(bed - g0, 1.5)
    for s in (-1, 1): m.box((s * .93, (g0 + bed) / 2 - .03, b(.75)), (.06, .06, D), 'Black', pitch=-ang)
    for x in np.arange(.1, 1.5, .14 if res >= .8 else .35): m.box((0, g0 + (bed - g0) * x / 1.5 - .02, b(x)), (1.86, .025, .03), 'Steel')
    m.box((0, bed - .05, b(3.35)), (W - .1, .1, 3.7), 'Wood')
    for s in (-1, 1):
        m.box((s * 1.0, bed - .06, b(3.35)), (.08, .16, 3.8), 'Black'); m.box((s * 1.0, bed + .42, b(3.35)), (.05, .05, 3.75), 'Black')
        for x in (1.6, 2.8, 4.0, 5.15): m.box((s * 1.0, bed + .2, b(x)), (.05, .45, .05), 'Black')
        m.box((s * .98, .74, b(3.0)), (.24, .03, .85), 'Black', .01); m.tube([(s * .75, .5, b(5.2)), (0, .48, b(6.45))], .045, 'Black', 6)
    if res < .45: m.box((0, .88, b(4.6)), (1.1, .5, 1.0), 'Orange'); return
    # The mower: deck, seat, engine, bars, tires.
    m.box((0, .74, b(4.55)), (1.3, .14, .8), 'Orange', .04); m.box((0, .95, b(4.35)), (.62, .22, .7), 'Black', .05); m.box((0, 1.08, b(4.4)), (.46, .1, .4), 'Seat', .03); m.box((0, 1.1, b(4.2)), (.44, .1, .1), 'Seat', .03); m.box((0, .95, b(4.12)), (.5, .28, .22), 'Grey', .04)
    for s in (-1, 1): m.cyl((s * .5, .84, b(4.2)), .24, .2, 'x', 'Tire', 16); m.cyl((s * .5, .84, b(4.2)), .12, .21, 'x', 'Orange', 10); m.cyl((s * .46, .72, b(5.05)), .12, .1, 'x', 'Tire', 12)
    m.box((-.7, .95, b(2.1)), (.3, .66, .4), 'Green', .04)
BODIES['landscape_trailer_a'] = lambda: Rig('landscape_trailer', Car('pickup', axles=(.9, 4.5), **{**{k: v for k, v in vars(BODIES['pickup_b']().p).items() if not k.startswith('_') and k not in ('axles', 'size')}, 'size': (5.8, 2.0)}), mower, [(9.2, .98, .33, .2, 'steel')], [(.9, .52, -4.62, .16, .09)])

# ---- buses: a school bus and a long-distance coach
def school(c, m, sk, res):
    L = c.L; z = lambda d: L / 2 - d
    for f in (sk.side(-1), sk.side(1)):
        for y in (1.02, 1.42, 2.62): sk.lay(m, f, rect(2.2, y, L - .15, y + .06), 'Black', .006, step=.3)
        if res >= .45: sk.lay(m, f, rect(4.4, 1.16, 8.2, 1.34), 'Black', .005, step=.3)  # where the district's name goes
    if res >= .45:
        for s in (-1, 1):
            for e, zz in ((1, z(2.05)), (-1, -L / 2 + .02)): m.box((s * .78, 2.92 if e > 0 else 2.9, zz), (.2, .16, .08), 'Black', .02); m.box((s * .78, 2.92 if e > 0 else 2.9, zz + e * .045), (.13, .1, .01), 'Red'); m.box((s * .52, 2.92 if e > 0 else 2.9, zz + e * .03), (.13, .1, .04), 'Amber')
        o = [(-c.W / 2 - .04, 1.55 + .23 * math.sin(a), z(2.7) + .23 * math.cos(a)) for a in np.linspace(math.pi / 8, 2 * math.pi + math.pi / 8, 9)[:-1]]; m.add(o, [tuple(range(8))], 'Red', [(-1, 0, 0)] * 8)  # the stop arm, folded
        m.box((0, .62, -L / 2 - .03), (2.3, .26, .1), 'Black', .03)
    if res >= .8: m.box((0, 2.94, z(2.02)), (.8, .14, .02), 'Black')
BODIES['school_bus_a'] = lambda: Car('school_bus', H=3.1, nose=1.42, hoodbow=.05, cowl=(1.5, 1.7), top=(1.8, 2.72), peak=3.2, back=(10.6, 3.04), deck=(10.68, 1.68), tail=1.6, belt=(1.5, 1.62), crease=(.95, 1.0), floor=.5, sill=.64, glass=(1.98, 10.35), doors=(1.95, 2.8, 3.55, 4.3, 5.05, 5.8, 6.55, 7.3, 8.05, 8.8, 9.55), rear='wagon', trail=.03, tumble=.05, lead=.08, plan=.7, tailplan=.9, crest=.62, soft=.8, lamps='round', grille='box', taillamp='block', trim='Black', r=.5, tw=.28, wheels='truck', arch=.08, axles=(.95, 7.6), rows=1, exhaust=1, cabmirror=True, small=True, bench=True, more=school)
def coach(c, m, sk, res):
    if res < .45: return
    L = c.L
    for f in (sk.side(-1), sk.side(1)):
        sk.lay(m, f, poly([(1.0, .72), (4.5, .72), (7.5, 1.3), (L - .2, 1.36), (L - .2, 1.6), (7.2, 1.56), (4.0, .98), (1.0, .98)], .2), 'Paint', .004, step=.2)
        if res >= .8: sk.lay(m, f, unary_union([line([(a, .52), (a, 1.2)], .012) for a in np.arange(3.0, 8.4, 1.3)]), 'Under', .005)
    m.box((0, c.p.H + .06, L / 2 - 6), (1.7, .16, 2.6), 'White', .06)
BODIES['coach_bus_a'] = lambda: Car('coach_bus', H=3.5, nose=1.2, hoodbow=0, cowl=(.18, 1.36), top=(.7, 3.2), peak=3, back=(13.48, 3.46), deck=(13.57, 1.95), tail=1.8, belt=(1.62, 1.72), crease=(.95, 1.0), floor=.38, sill=.55, glass=(.8, 12.9), doors=(.8, 2.2, 3.7, 5.2, 6.7, 8.2, 9.7, 11.2), rear='wagon', trail=.04, tumble=.04, lead=.16, plan=.78, tailplan=.9, crest=.8, soft=.9, lamps='sharp', grille='slim', taillamp='tall', trim='Gloss', r=.52, tw=.3, wheels='truck', arch=.08, axles=(2.5, 9.4, 10.7), rows=1, exhaust=0, body='White', small=True, bench=True, more=coach)


def export(key, preview=None):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    c = BODIES[key](); near = c.build(1.0); lamps = c.lamps(); objs = [near.object('Near')]; info = [near.tris]
    wheels = c.axles(1.0)
    for i, (w, at) in enumerate(wheels): o = w.object('Wheels_%d' % i); o.location = V(at); objs.append(o); info.append(w.tris)
    for n, m in lamps.items(): objs.append(m.object(n))
    towed = getattr(c, 'tr', None); hz = c.L / 2 - c.hitch if towed else 0
    if towed:
        t = c.trailer(1.0); objs.append(t.object('Trailer')); info.append(t.tris)
        for i, (w, at) in enumerate(c.trailer_axles(1.0)): o = w.object('TWheels_%d' % i); o.location = V(at); objs.append(o)
        for n, m in c.trailer_lamps().items(): objs.append(m.object('T' + n))
        b = c.trailer(.46)
        for w, at in c.trailer_axles(.46): b.merge(w, at)
        objs.append(b.object('TrailerMid'))
        e = bpy.data.objects.new('Hitch', None); e.location = V((0, 0, hz)); bpy.context.scene.collection.objects.link(e); objs.append(e)
    for n, r in (('Mid', .46), ('Far', .3)):
        b = c.build(r)
        if towed and n == 'Far':
            b.merge(c.trailer(r), (0, 0, hz))
            for w, at in c.trailer_axles(r): b.merge(w, (at[0], at[1], at[2] + hz))
        for w, at in c.axles(r): b.merge(w, at)
        o = b.object(n); objs.append(o); info.append(b.tris)
    os.makedirs(OUT, exist_ok=True); path = os.path.join(OUT, key + '.glb'); bpy.ops.object.select_all(action='SELECT')
    bpy.ops.export_scene.gltf(filepath=path, export_format='GLB', export_yup=True, export_texcoords=False, export_apply=True)
    from collections import Counter; print(Counter({a: 0 for a in ()}) or Counter([m_ for f_, m_ in zip(near.f, near.m) for _ in range(len(f_) - 2)]).most_common(7)) if '-v' in sys.argv else None
    print('[traffic]', key, 'triangles near/axles/mid/far', info, round(os.path.getsize(path) / 1024), 'KB', flush=True)
    return objs


if __name__ == '__main__':
    args = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else sys.argv[1:]
    for k in ([a for a in args if a in BODIES] or list(BODIES)): export(k)
