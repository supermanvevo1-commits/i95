# Builds the player's motorcycles (7.5): a sport bike and a V-twin cruiser, each with its rider. Our own designs, made for
# this game: generic shapes of each kind, no makes or logos. Run headless:
#   "C:\Program Files\Blender Foundation\Blender 5.3\blender.exe" --background --factory-startup --python Tools/blender/build_bikes.py
# Writes Assets/Resources/Bikes/<id>.glb and previews (<id>_side.png, <id>_three.png) in Tools/blender/previews/.
#
# Coordinates are the game's (x right, y up, z forward, meters); the origin is on the road under the bike's centre of
# gravity (the point the game drives it by), between the axles at the sheet's weight split. Real sizes:
#   sport bike: 1.40 m wheelbase, 24 degrees of rake and 0.10 m of trail, a 120/70-17 front tire (0.60 m across) and a
#     180/55-17 rear (0.63 m), seat 0.83 m up, 2.08 m long, about 0.72 m across the bars and mirrors;
#   cruiser: 1.70 m wheelbase, 30 degrees of rake and 0.14 m of trail, 16-inch wheels on tall tires (0.66 m across), seat
#     0.66 m up, 2.45 m long, about 0.95 m across the bars.
# Parts the game moves or reads: Front (the forks, bars and front wheel, turning about SteerAxis, whose up is the steering
# axis), Wheel_F and Wheel_R (spin about their own x), Mirror_L/R (the glass), Gauge_* (needles added in the game),
# Lamp_Head/Tail/Signal, Rider (the figure, see rider.py) and RiderEye.

import bpy, bmesh, math, os, sys
from mathutils import Vector, Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import rider

ROOT = os.path.abspath(os.path.join(HERE, '..', '..'))
OUT = os.path.join(ROOT, 'Assets', 'Resources', 'Bikes')
PREVIEWS = os.path.join(HERE, 'previews')
os.makedirs(OUT, exist_ok=True); os.makedirs(PREVIEWS, exist_ok=True)


def G(x, y, z): return Vector((x, y, z))
def V(p): return Vector((-p[0], -p[2], p[1]))


# ------------------------------------------------------------------ materials
MATS = {}


def mat(name, rgb, metal=0.0, rough=0.5, alpha=1.0, emit=None):
    if name in MATS: return MATS[name]
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes.get('Principled BSDF')
    b.inputs['Base Color'].default_value = (rgb[0], rgb[1], rgb[2], 1.0)
    b.inputs['Metallic'].default_value = metal
    b.inputs['Roughness'].default_value = rough
    m.diffuse_color = (rgb[0], rgb[1], rgb[2], alpha)
    if alpha < 1.0:
        b.inputs['Alpha'].default_value = alpha
        if hasattr(m, 'surface_render_method'): m.surface_render_method = 'BLENDED'
    if emit is not None:
        b.inputs['Emission Color'].default_value = (emit[0], emit[1], emit[2], 1.0)
        b.inputs['Emission Strength'].default_value = 1.0
    MATS[name] = m
    return m


# ------------------------------------------------------------------ building in game space
class Part:
    """One object built in game coordinates from shapes, each shape with its own material."""

    def __init__(self, name, origin=(0, 0, 0)):
        self.name, self.origin, self.bm, self.mats = name, Vector(origin), bmesh.new(), []

    def _mark(self, before, m):
        if m not in self.mats: self.mats.append(m)
        i = self.mats.index(m)
        self.bm.faces.ensure_lookup_table()
        for f in self.bm.faces[before:]: f.material_index = i

    def ring(self, c, X, Y, hw, hh, n, k, taper=0.0):
        """A rounded-rectangle ring (squareness n: 2 round, 4 nearly square); taper narrows the top and widens the bottom."""
        pts = []
        for j in range(k):
            t = 2 * math.pi * j / k
            ct, st = math.cos(t), math.sin(t)
            yn = math.copysign(abs(st) ** (2 / n), st)
            x = hw * math.copysign(abs(ct) ** (2 / n), ct) * (1 - taper * yn)
            y = hh * yn
            pts.append(self.bm.verts.new(c + X * x + Y * y))
        return pts

    def loft(self, m, secs, k=24, caps=True):
        """Sections (centre, up, half-width, half-height, squareness); X is across the bike."""
        before = len(self.bm.faces)
        rings = []
        for sec in secs:
            c, up, hw, hh, n = sec[:5]
            up = Vector(up).normalized(); X = G(1, 0, 0)
            rings.append(self.ring(Vector(c), X, up, hw, hh, n, k, sec[5] if len(sec) > 5 else 0.0))
        for a, b in zip(rings, rings[1:]):
            for j in range(k):
                self.bm.faces.new((a[j], a[(j + 1) % k], b[(j + 1) % k], b[j]))
        if caps:
            self.bm.faces.new(list(reversed(rings[0])))
            self.bm.faces.new(rings[-1])
        self._mark(before, m)

    def body(self, m, secs, k=24, n=2.6):
        """A straight loft along z: sections (z, bottom y, top y, half-width[, squareness[, taper]])."""
        self.loft(m, [(G(0, (s[1] + s[2]) / 2, s[0]), (0, 1, 0), s[3], (s[2] - s[1]) / 2, s[4] if len(s) > 4 else n, s[5] if len(s) > 5 else 0.0) for s in secs], k)

    def cyl(self, m, p1, p2, r1, r2=None, k=16):
        """A cylinder (or cone) from p1 to p2, closed."""
        r2 = r1 if r2 is None else r2
        before = len(self.bm.faces)
        p1, p2 = Vector(p1), Vector(p2)
        d = (p2 - p1).normalized()
        X = d.orthogonal().normalized(); Y = d.cross(X)
        a = self.ring(p1, X, Y, r1, r1, 2, k); b = self.ring(p2, X, Y, r2, r2, 2, k)
        # rings are built in the X-Y plane of the section; ring() puts them across X and Y
        for j in range(k): self.bm.faces.new((a[j], a[(j + 1) % k], b[(j + 1) % k], b[j]))
        self.bm.faces.new(list(reversed(a))); self.bm.faces.new(b)
        self._mark(before, m)

    def tube(self, m, pts, r, k=10):
        """A bent tube through points: cylinders with a ball at each bend."""
        pts = [Vector(p) for p in pts]
        for a, b in zip(pts, pts[1:]): self.cyl(m, a, b, r, r, k)
        for p in pts[1:-1]: self.ball(m, p, (r, r, r), k)

    def ball(self, m, c, size, k=16):
        before = len(self.bm.faces)
        ret = bmesh.ops.create_uvsphere(self.bm, u_segments=k, v_segments=max(6, k // 2), radius=1.0)
        for v in ret['verts']: v.co = Vector((v.co.x * size[0], v.co.z * size[1], v.co.y * size[2])) + Vector(c)
        self._mark(before, m)

    def box(self, m, c, size, rot=(0, 0, 0)):
        """A box at c, size (x, y, z), turned by rot degrees about x (pitch), then y, then z."""
        before = len(self.bm.faces)
        ret = bmesh.ops.create_cube(self.bm, size=1.0)
        R = (Matrix.Rotation(math.radians(rot[2]), 3, 'Z') @ Matrix.Rotation(math.radians(rot[1]), 3, 'Y') @ Matrix.Rotation(math.radians(rot[0]), 3, 'X'))
        for v in ret['verts']: v.co = R @ Vector((v.co.x * size[0], v.co.y * size[1], v.co.z * size[2])) + Vector(c)
        self._mark(before, m)

    def torus(self, m, c, axis, R, r, k1=40, k2=12):
        """A ring about axis through c."""
        before = len(self.bm.faces)
        axis = Vector(axis).normalized(); X = axis.orthogonal().normalized(); Y = axis.cross(X)
        rings = []
        for i in range(k1):
            t = 2 * math.pi * i / k1
            radial = X * math.cos(t) + Y * math.sin(t)
            rings.append(self.ring(Vector(c) + radial * R, radial, axis, r, r, 2, k2))
        for i in range(k1):
            a, b = rings[i], rings[(i + 1) % k1]
            for j in range(k2): self.bm.faces.new((a[j], b[j], b[(j + 1) % k2], a[(j + 1) % k2]))
        self._mark(before, m)

    def done(self, parent=None, subsurf=0, smooth=True):
        bm = self.bm
        for v in bm.verts: v.co = V(v.co) - V(self.origin)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        mesh = bpy.data.meshes.new(self.name)
        bm.to_mesh(mesh); bm.free()
        for f in mesh.polygons: f.use_smooth = smooth
        o = bpy.data.objects.new(self.name, mesh)
        bpy.context.collection.objects.link(o)
        o.location = V(self.origin)
        for m in self.mats: o.data.materials.append(m)
        if subsurf:
            mod = o.modifiers.new('Smooth', 'SUBSURF'); mod.levels = subsurf; mod.render_levels = subsurf
        if parent is not None: rider.attach(o, parent)
        return o


def empty(name, c, parent=None, up=None):
    o = bpy.data.objects.new(name, None)
    bpy.context.collection.objects.link(o)
    o.location = V(c)
    if up is not None:
        # The empty's own up (Blender Z, the game's y once exported) along the given game direction.
        o.rotation_euler = V(up).to_track_quat('Z', 'Y').to_euler()
    if parent is not None: rider.attach(o, parent)
    return o


def gauge(name, c, r, tilt, parent):
    """A round dial facing the rider: black face, white ticks round 270 degrees; its local up is the face's normal."""
    p = Part(name, c)
    p.cyl(MATS['GaugeFace'], c + G(0, -.006, 0), c + G(0, .006, 0), r, r, 28)
    for i in range(13):
        a = math.radians(-135 + 270 * i / 12); big = i % 3 == 0
        p.box(MATS['Tick'], c + G(math.sin(a) * r * .78, .007, math.cos(a) * r * .78), (.003 if not big else .005, .002, r * (.2 if big else .12)), (0, math.degrees(a), 0))
    o = p.done(parent, smooth=False)
    # Upright face toward the rider (normal along game -z), then back by tilt.
    o.rotation_euler = (math.radians(-90 + tilt), 0, 0)
    return o


def wheel(name, c, r, w, rim_style, parent, disc_x=(), disc_r=.15):
    """A wheel with its origin at the axle: a round-profiled tire, the rim and spokes, the hub and brake discs."""
    p = Part(name, c)
    ax = G(1, 0, 0)
    p.torus(MATS['Tire'], c, ax, r - w * .5, w * .5, 48, 14)
    rim_r = r - w * .78
    p.torus(MATS['Rim'], c, ax, rim_r, .014, 40, 8)
    p.cyl(MATS['Hub'], c + G(-w * .38, 0, 0), c + G(w * .38, 0, 0), .045, .045, 14)
    if rim_style == 'cast':
        for i in range(5):  # five split spokes
            a = 2 * math.pi * i / 5
            for off in (-.12, .12):
                d = G(0, math.sin(a + off), math.cos(a + off))
                p.cyl(MATS['Rim'], c + d * .045, c + d * (rim_r - .005), .011, .008, 6)
    else:
        for i in range(36):  # laced wire spokes, crossing
            a = 2 * math.pi * i / 36; side = .03 if i % 2 else -.03
            d = G(0, math.sin(a), math.cos(a)); d2 = G(0, math.sin(a + .35), math.cos(a + .35))
            p.cyl(MATS['Chrome'], c + G(side, 0, 0) + d * .045, c + d2 * (rim_r - .004), .0025, .0025, 4)
    for dx in disc_x:
        p.cyl(MATS['Disc'], c + G(dx - .0025, 0, 0), c + G(dx + .0025, 0, 0), disc_r, disc_r, 36)
    return p.done(parent)


def tail_lamp(name, c, size, m, parent):
    p = Part(name, c); p.ball(m, c, size, 12); return p.done(parent)


def setup_mats(paint, accent):
    MATS.clear()
    mat('Paint', paint, metal=.4, rough=.25)
    mat('Accent', accent, metal=.2, rough=.3)
    mat('Black', (.02, .02, .022), rough=.55)
    mat('Satin', (.05, .05, .055), metal=.4, rough=.4)
    mat('Alloy', (.55, .56, .58), metal=.9, rough=.3)
    mat('Chrome', (.85, .86, .88), metal=1.0, rough=.08)
    mat('Tire', (.03, .03, .032), rough=.9)
    mat('Rim', (.08, .08, .09), metal=.6, rough=.35)
    mat('Hub', (.3, .3, .32), metal=.8, rough=.3)
    mat('Disc', (.6, .6, .62), metal=.9, rough=.35)
    mat('Seat', (.03, .03, .03), rough=.9)
    mat('Glass', (.05, .06, .08), rough=.05, alpha=.5)
    mat('Mirror', (.75, .8, .85), metal=1.0, rough=.02)
    mat('GaugeFace', (.015, .015, .02), rough=.4)
    mat('Tick', (.9, .9, .86), rough=.5, emit=(.5, .5, .48))
    mat('Head', (.95, .95, .9), rough=.1)
    mat('Red', (.5, .02, .02), rough=.3)
    mat('Amber', (1.0, .55, .05), rough=.3)
    mat('Plate', (.85, .85, .82), rough=.6)


# ------------------------------------------------------------------ the sport bike
def sport():
    L, fw = 1.40, .5
    zf, zr = L * (1 - fw), -L * fw            # front and rear axles (0.70, -0.70)
    rf, rr = .30, .315
    rake, trail = math.radians(24), .10
    axis = G(0, math.cos(rake), -math.sin(rake))      # up the steering axis
    ground = G(0, 0, zf + trail)                        # where it meets the road
    head = ground + axis * (.86 / math.cos(rake))       # the steering head, 0.86 m up
    axle_f = G(0, rf, zf)
    # The fork: from the axle up parallel to the axis (0.03 m offset ahead of it).
    setup_mats((.04, .12, .5), (.9, .9, .92))
    M = MATS

    front = empty('Front', head, up=axis)
    empty('SteerAxis', head, front, up=axis)
    fork = Part('Fork', head)
    top = axle_f + axis * .66; bottom = axle_f + axis * .48
    for x in (-.1, .1):
        fork.cyl(M['Alloy'], top + G(x, 0, 0), bottom + G(x, 0, 0), .026)          # stanchions
        fork.cyl(M['Black'], bottom + G(x, 0, 0), axle_f + G(x, -.02, .01), .034)   # sliders
        fork.box(M['Black'], axle_f + G(x * 1.0, .06, -.07), (.035, .09, .05), (24, 0, 0))  # calipers behind the discs
    fork.box(M['Satin'], top + axis * .02, (.27, .035, .09), (-24, 0, 0))            # top clamp
    fork.box(M['Satin'], bottom + axis * .12, (.26, .04, .09), (-24, 0, 0))          # bottom clamp
    # Clip-on bars and grips, the levers ahead of them.
    for s in (-1, 1):
        clamp = top + G(s * .1, -.04, .02)
        grip = G(s * .33, .835, .41)
        fork.tube(M['Satin'], [clamp, G(s * .2, .845, .43), grip - G(s * .06, 0, 0)], .013)
        fork.cyl(M['Black'], grip - G(s * .07, 0, 0), grip + G(s * .05, 0, 0), .017)
        fork.cyl(M['Alloy'], grip - G(s * .06, .0, -.06), grip + G(s * .06, -.02, .05), .005)
    # The front fender hugging the tire.
    fork.loft(M['Paint'], [(axle_f + G(0, .2, .28), (0, .6, .8), .06, .01, 3), (axle_f + G(0, .32, .1), (0, 1, .2), .065, .012, 3),
                           (axle_f + G(0, .33, -.08), (0, 1, -.3), .065, .012, 3), (axle_f + G(0, .24, -.24), (0, .6, -.8), .055, .01, 3)], 12)
    fork.done(front)
    wheel('Wheel_F', axle_f, rf, .125, 'cast', front, disc_x=(-.07, .07), disc_r=.155)

    # Bodywork: the nose and upper fairing, the side panels, the tank, the seat and the tail.
    body = Part('Body')
    # The upper fairing: a sharp nose with the headlights, widening and flat-sided back to the bars.
    body.body(M['Paint'], [(1.06, .745, .79, .035, 2.5, .1), (1.01, .695, .85, .09, 3, .25), (.92, .65, .91, .15, 3.4, .32), (.80, .61, .96, .2, 3.8, .3),
                           (.66, .56, .985, .23, 4, .25), (.54, .50, .96, .235, 4, .22), (.47, .50, .93, .22, 3.6, .2)], 32)
    # The side panels over the engine (white), and a small belly pan under it.
    body.body(M['Accent'], [(.60, .29, .58, .2, 3.4), (.40, .25, .62, .225, 3.4), (.15, .25, .60, .215, 3.4), (-.06, .31, .53, .19, 3), (-.14, .38, .48, .13, 2.6)], 24)
    body.body(M['Satin'], [(.50, .21, .31, .16, 3), (.22, .18, .29, .18, 3), (-.08, .22, .31, .15, 3)], 20)
    body.body(M['Paint'], [(.44, .78, .95, .14), (.32, .74, 1.0, .2), (.12, .72, .99, .21), (-.02, .76, .92, .17), (-.07, .82, .88, .12)], 24)  # tank
    body.body(M['Paint'], [(-.28, .76, .87, .15, 3), (-.50, .80, .92, .12, 3), (-.72, .85, .965, .085, 3), (-.90, .90, .975, .045, 2.6), (-.96, .925, .96, .02, 2.2)], 24)  # tail
    body.body(M['Satin'], [(-.36, .64, .76, .11), (-.62, .70, .82, .07), (-.82, .78, .86, .04)], 16)  # undertail
    body.done(subsurf=1)
    seat = Part('Seat'); seat.body(M['Seat'], [(-.02, .80, .85, .14), (-.20, .80, .865, .15), (-.37, .81, .875, .13)], 20); seat.done(subsurf=1)
    screen = Part('Screen'); screen.loft(M['Glass'], [(G(0, .975, .80), (0, .55, .83), .19, .008, 3), (G(0, 1.05, .69), (0, .7, .7), .18, .008, 3), (G(0, 1.10, .57), (0, .9, .4), .14, .008, 3)], 20); screen.done()

    # The frame, swingarm, engine, exhaust and the rest.
    mech = Part('Chassis')
    pivot = G(0, .47, -.17); axle_r = G(0, rr, zr)
    for s in (-1, 1):
        mech.tube(M['Alloy'], [head + G(s * .07, -.05, -.02), G(s * .15, .70, .12), G(s * .14, .60, -.08), pivot + G(s * .12, .04, 0)], .03, 8)  # twin spars
        mech.tube(M['Alloy'], [pivot + G(s * .12, 0, 0), axle_r + G(s * .12, 0, .03)], .028, 8)  # swingarm
        mech.cyl(M['Alloy'], G(s * .17, .39, -.21), G(s * .24, .39, -.21), .012, .012, 8)  # pegs
        mech.box(M['Alloy'], G(s * .16, .45, -.24), (.012, .14, .1))  # heel plates
    mech.cyl(M['Satin'], pivot + G(-.16, 0, 0), pivot + G(.16, 0, 0), .025)
    mech.box(M['Satin'], G(0, .40, .12), (.40, .26, .38))  # crankcase
    mech.box(M['Satin'], G(0, .58, .30), (.38, .2, .17), (-32, 0, 0))  # cylinders, inclined forward
    for x in (-.12, -.04, .04, .12):  # header pipes down to the collector
        mech.tube(M['Alloy'], [G(x, .60, .40), G(x * .8, .30, .40), G(x * .4, .20, .15), G(.05, .22, -.05)], .018, 8)
    mech.tube(M['Satin'], [G(.05, .22, -.05), G(.12, .30, -.22)], .03, 10)
    mech.cyl(M['Satin'], G(.13, .32, -.24), G(.19, .47, -.58), .065, .055, 6)  # the silencer, hexagonal
    mech.box(M['Black'], G(0, .62, -.98), (.18, .10, .01), (-10, 0, 0))  # plate
    mech.box(M['Plate'], G(0, .62, -.987), (.17, .09, .005), (-10, 0, 0))
    mech.tube(M['Black'], [G(0, .78, -.80), G(0, .70, -.95)], .012)  # plate hanger
    mech.box(M['Black'], G(0, .58, .53), (.22, .30, .02), (-24, 0, 0))  # radiator
    mech.done()
    wheel('Wheel_R', axle_r, rr, .19, 'cast', None, disc_x=(-.07,), disc_r=.11)

    # Lamps, mirrors and the instruments.
    tail_lamp('Lamp_Head', G(-.09, .79, .985), (.06, .03, .05), M['Head'], None)
    tail_lamp('Lamp_Head_R', G(.09, .79, .985), (.06, .03, .05), M['Head'], None)
    tail_lamp('Lamp_Tail', G(0, .915, -.955), (.06, .025, .02), M['Red'], None)
    for s, n in ((-1, 'L'), (1, 'R')):
        tail_lamp('Lamp_Signal_F' + n, G(s * .2, .80, .80), (.025, .015, .03), M['Amber'], None)
        tail_lamp('Lamp_Signal_R' + n, G(s * .1, .70, -.97), (.02, .02, .02), M['Amber'], None)
        stem = Part('MirrorStem_' + n); stem.tube(M['Black'], [G(s * .27, .95, .70), G(s * .34, .99, .69)], .008)
        stem.box(M['Paint'], G(s * .36, 1.0, .69), (.13, .065, .04)); stem.done()
        glass = Part('Mirror_' + n, G(s * .36, 1.0, .668)); glass.box(M['Mirror'], G(s * .36, 1.0, .668), (.115, .052, .004)); glass.done(smooth=False)
    dash = Part('Dash'); dash.box(M['Black'], G(0, 1.01, .575), (.24, .12, .03), (52, 0, 0)); dash.done()
    gauge('Gauge_Tach', G(-.045, 1.025, .56), .045, 52, None)
    gauge('Gauge_Speed', G(.055, 1.015, .565), .035, 52, None)

    rider.build_rider(G(0, .86, -.16), (G(-.33, .835, .41), G(.33, .835, .41)), (G(-.2, .39, -.21), G(.2, .39, -.21)), 40, 'sport',
                      stop_foot=G(-.36, .115, -.06))  # the ground is a little higher on that side: the bike leans on the foot
    return 'motorcycle_sport'


# ------------------------------------------------------------------ the cruiser
def cruiser():
    L, fw = 1.70, .48
    zf, zr = L * (1 - fw), -L * fw            # 0.884 and -0.816
    rf, rr = .33, .33
    rake, trail = math.radians(30), .14
    axis = G(0, math.cos(rake), -math.sin(rake))
    ground = G(0, 0, zf + trail)
    head = ground + axis * (.95 / math.cos(rake))
    axle_f = G(0, rf, zf)
    setup_mats((.02, .02, .025), (.35, .02, .02))
    M = MATS

    front = empty('Front', head, up=axis)
    empty('SteerAxis', head, front, up=axis)
    fork = Part('Fork', head)
    top = axle_f + axis * .74; bottom = axle_f + axis * .58
    for x in (-.11, .11):
        fork.cyl(M['Chrome'], top + G(x, 0, 0), axle_f + axis * .2 + G(x, 0, 0), .024)
        fork.cyl(M['Chrome'], axle_f + axis * .22 + G(x, 0, 0), axle_f + G(x, 0, .01), .034)
    fork.box(M['Chrome'], top + axis * .02, (.3, .04, .1), (-30, 0, 0))
    fork.box(M['Chrome'], bottom, (.3, .04, .1), (-30, 0, 0))
    # A round chrome headlight between the fork legs, and wide pulled-back bars on risers.
    fork.cyl(M['Chrome'], head + G(0, -.06, .18), head + G(0, -.06, .26), .1, .105, 24)
    riser = top + axis * .07
    fork.cyl(M['Chrome'], riser, riser + G(0, .06, 0), .02)
    bar = [G(-.43, 1.04, .24), G(-.34, 1.06, .34), G(-.12, 1.07, .44), G(.12, 1.07, .44), G(.34, 1.06, .34), G(.43, 1.04, .24)]
    bar = [b + G(0, riser.y + .06 - 1.07, riser.z - .44) for b in bar]
    fork.tube(M['Chrome'], bar, .0125)
    grips = tuple(end + (nxt - end).normalized() * .055 for end, nxt in ((bar[0], bar[1]), (bar[-1], bar[-2])))  # the middle of each grip, not the bar's end
    for g, d in ((bar[0], bar[1] - bar[0]), (bar[-1], bar[-2] - bar[-1])):
        fork.cyl(M['Black'], g, g + d.normalized() * .13, .018)
    # The deep front fender over the tire.
    fork.loft(M['Paint'], [(axle_f + G(0, .26, .25), (0, .7, .7), .085, .035, 4), (axle_f + G(0, .37, .06), (0, 1, .15), .09, .04, 4),
                           (axle_f + G(0, .36, -.13), (0, 1, -.35), .09, .04, 4), (axle_f + G(0, .22, -.31), (0, .55, -.85), .085, .035, 4)], 16)
    # Mirrors on the bars: round glass on tall stems.
    for s, n in ((-1, 'L'), (1, 'R')):
        base = bar[1] if s < 0 else bar[-2]
        fork.tube(M['Chrome'], [base, base + G(s * .05, .17, -.02)], .006)
        fork.cyl(M['Chrome'], base + G(s * .05, .17, -.005), base + G(s * .05, .17, .02), .06, .06, 20)
    fork.done(front)
    for s, n in ((-1, 'L'), (1, 'R')):
        base = bar[1] if s < 0 else bar[-2]
        glass = Part('Mirror_' + n, base + G(s * .05, .17, -.008)); glass.cyl(M['Mirror'], base + G(s * .05, .17, -.009), base + G(s * .05, .17, -.006), .055, .055, 20)
        glass.done(front, smooth=False)
    head_lamp = Part('Lamp_Head', head + G(0, -.06, .262)); head_lamp.cyl(M['Head'], head + G(0, -.06, .26), head + G(0, -.06, .266), .092, .092, 24); head_lamp.done(front, smooth=False)
    wheel('Wheel_F', axle_f, rf, .13, 'wire', front, disc_x=(.075,), disc_r=.15)

    # The teardrop tank, the scooped seat and the big rear fender.
    body = Part('Body')
    body.body(M['Paint'], [(.50, .84, .93, .07), (.40, .80, 1.01, .16), (.18, .80, 1.02, .19), (-.02, .81, .97, .155), (-.12, .85, .92, .08)], 24, n=2.2)
    R = .38; axle_r = G(0, rr, zr)
    secs = []
    for i in range(9):
        a = math.radians(25 + 125 * i / 8)            # from ahead of the axle, over the top, down behind
        d = G(0, math.sin(a), math.cos(a))
        secs.append((axle_r + d * (R + .02), d, .13, .045, 4))
    body.loft(M['Paint'], secs, 16)
    body.done(subsurf=1)
    seat = Part('Seat'); seat.body(M['Seat'], [(-.06, .63, .72, .12), (-.24, .60, .69, .19), (-.42, .62, .72, .18), (-.52, .67, .76, .11)], 20); seat.done(subsurf=1)

    # The frame, the V-twin, the pipes, floorboards and the rest.
    mech = Part('Chassis')
    pivot = G(0, .38, -.30)
    mech.tube(M['Black'], [head + G(0, -.02, -.03), G(0, .80, -.05), G(0, .62, -.42), G(0, .58, -.75)], .025, 8)  # backbone
    for s in (-1, 1):
        mech.tube(M['Black'], [head + G(s * .04, -.12, .02), G(s * .08, .25, .32), G(s * .08, .20, -.15), pivot + G(s * .1, 0, 0)], .022, 8)  # downtubes and cradle
        mech.tube(M['Black'], [pivot + G(s * .1, 0, 0), axle_r + G(s * .11, 0, .03)], .025, 8)  # swingarm
        mech.tube(M['Chrome'], [head + G(s * .05, -.2, -.02), G(s * .26, .55, .46), G(s * .24, .33, .40), G(s * .08, .27, .32)], .016, 8)  # engine guard
        mech.box(M['Black'], G(s * .29, .30, .42), (.12, .02, .27))  # floorboards
    mech.cyl(M['Satin'], pivot + G(-.14, 0, 0), pivot + G(.14, 0, 0), .025)
    mech.box(M['Satin'], G(0, .38, .06), (.26, .24, .44))  # crankcase and gearbox
    crank = G(0, .44, .08)
    for lean in (22.5, -22.5):  # the V: one cylinder forward, one back
        d = G(0, math.cos(math.radians(lean)), math.sin(math.radians(lean)))
        base = crank + d * .1
        mech.cyl(M['Satin'], base, base + d * .22, .062)
        for i in range(7): mech.cyl(M['Alloy'], base + d * (.03 + i * .027), base + d * (.04 + i * .027), .088, .088, 20)  # fins
        mech.box(M['Chrome'], base + d * .27, (.14, .07, .15), (-lean, 0, 0))  # rocker cover
    mech.cyl(M['Chrome'], G(-.15, .36, .02), G(-.12, .36, .02), .16, .16, 28)  # primary cover (left)
    mech.cyl(M['Chrome'], G(.14, .66, .08), G(.19, .66, .08), .12, .12, 28)   # air cleaner (right)
    for y0, dz in ((.30, 0), (.40, .04)):  # staggered pipes down the right side
        mech.tube(M['Chrome'], [G(.09, .64, .30 - dz), G(.16, .40, .30 - dz), G(.17, y0, .0), G(.18, y0 + .02, -.55)], .022, 10)
        mech.cyl(M['Chrome'], G(.18, y0 + .02, -.55), G(.19, y0 + .05, -.98), .04, .042, 16)
    mech.box(M['Black'], G(.20, .50, -.58), (.03, .07, .12))  # plate bracket on the side
    mech.box(M['Plate'], G(.215, .50, -.58), (.005, .1, .17))
    mech.done()
    wheel('Wheel_R', axle_r, rr, .18, 'wire', None, disc_x=(-.075,), disc_r=.14)

    tail_lamp('Lamp_Tail', axle_r + G(0, .325, -.325), (.055, .034, .03), M['Red'], None)  # on the fender's skin (it was inside it, and never showed)
    for s, n in ((-1, 'L'), (1, 'R')):
        tail_lamp('Lamp_Signal_F' + n, head + G(s * .16, -.12, .12), (.03, .03, .035), M['Amber'], None)
        tail_lamp('Lamp_Signal_R' + n, axle_r + G(s * .15, .24, -.3), (.03, .03, .035), M['Amber'], None)
    gauge('Gauge_Speed', G(0, 1.035, .23), .055, 70, None)  # on the tank console

    hip = G(0, .70, -.23)
    pegs = (G(-.29, .32, .45), G(.29, .32, .45))
    rider.build_rider(hip, grips, pegs, 4, 'cruiser', stop_foot=G(-.42, .118, .05))
    return 'motorcycle_cruiser'


def preview(bike_id):
    scene = bpy.context.scene
    target = bpy.data.objects.new('T', None); scene.collection.objects.link(target); target.location = V(G(0, .7, 0))
    scene.render.engine = 'BLENDER_WORKBENCH'; scene.display.shading.light = 'STUDIO'; scene.display.shading.color_type = 'MATERIAL'
    scene.render.resolution_x, scene.render.resolution_y = 1100, 640
    for name, pos in (('side', G(4.6, .9, 0)), ('three', G(3.0, 1.5, 3.2)), ('rear', G(-.9, 1.4, -4.2))):
        cam = bpy.data.objects.new('Cam' + name, bpy.data.cameras.new('Cam' + name)); scene.collection.objects.link(cam)
        cam.location = V(pos); c = cam.constraints.new('TRACK_TO'); c.target = target; c.track_axis = 'TRACK_NEGATIVE_Z'; c.up_axis = 'UP_Y'
        scene.camera = cam; scene.render.filepath = os.path.join(PREVIEWS, bike_id + '_' + name + '.png')
        bpy.ops.render.render(write_still=True)
    for o in [o for o in bpy.data.objects if o.name.startswith('Cam') or o.name == 'T']: bpy.data.objects.remove(o)


def build(fn):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    MATS.clear()
    bike_id = fn()
    bpy.ops.export_scene.gltf(filepath=os.path.join(OUT, bike_id + '.glb'), export_format='GLB', export_apply=True, export_yup=True)
    print('[bikes] wrote', bike_id, len(bpy.data.objects), 'objects')
    if '--preview' in sys.argv: preview(bike_id)


which = sys.argv[sys.argv.index('--') + 1] if '--' in sys.argv and len(sys.argv) > sys.argv.index('--') + 1 else 'all'
for name, fn in (('motorcycle_sport', sport), ('motorcycle_cruiser', cruiser)):
    if which in ('all', name, '--preview'): build(fn)
