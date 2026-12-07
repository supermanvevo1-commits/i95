# Builds the player's semi (7.4b): a conventional sleeper tractor with a full cab interior, and a 53 ft dry-van trailer.
# Our own model, made for this game (no free model with a real truck interior has a license we can trust). Generic shapes,
# no makes or logos. Run headless:
#   "C:\Program Files\Blender Foundation\Blender 5.3\blender.exe" --background --factory-startup --python Tools/blender/build_semi.py
# Writes Assets/Resources/Rigs/semi_tractor.glb and semi_trailer.glb (and .blend copies in Tools/blender/).
#
# Coordinates below are the game's (Unity): x right, y up, z forward, meters. The tractor's origin is on the ground under
# the kingpin (the hitch); the trailer's origin is its kingpin, the trailer reaching back along -z. Real sizes: a sleeper
# tractor about 8 m long with its front bumper 6.5 m ahead of the hitch, the steer axle 5.5 m ahead, the drive tandem
# 0.35 and 0.95 m around it; a 53 ft (16.15 m) van, 2.6 m wide and 4.1 m tall, its kingpin 0.9 m back from its front.
# Parts the game moves or reads are their own objects: SteeringWheel (turns about its column), Gauge_* (needles are added
# in the game), Mirror_L/R (glances), Wheel_* (spin), DriverEye (where the driver's eyes are).

import bpy, bmesh, math, os

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
OUT = os.path.join(ROOT, 'Assets', 'Resources', 'Rigs')
os.makedirs(OUT, exist_ok=True)


MATS = {}


def V(x, y, z):
    # Game (x right, y up, z forward) to Blender (the glTF exporter and the importer turn it back).
    return (-x, -z, y)


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    MATS.clear()


def mat(name, rgb, metal=0.0, rough=0.5, alpha=1.0, emit=None):
    if name in MATS: return MATS[name]
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes.get('Principled BSDF')
    b.inputs['Base Color'].default_value = (rgb[0], rgb[1], rgb[2], 1.0)
    b.inputs['Metallic'].default_value = metal
    b.inputs['Roughness'].default_value = rough
    m.diffuse_color = (rgb[0], rgb[1], rgb[2], alpha)  # the color previews show
    if alpha < 1.0:
        b.inputs['Alpha'].default_value = alpha
        if hasattr(m, 'surface_render_method'): m.surface_render_method = 'BLENDED'
        elif hasattr(m, 'blend_method'): m.blend_method = 'BLEND'
    if emit is not None:
        b.inputs['Emission Color'].default_value = (emit[0], emit[1], emit[2], 1.0)
        b.inputs['Emission Strength'].default_value = 1.0
    MATS[name] = m
    return m


def setup_mats():
    mat('Paint', (0.42, 0.035, 0.03), metal=0.3, rough=0.35)
    mat('Chrome', (0.8, 0.8, 0.82), metal=1.0, rough=0.12)
    mat('Black', (0.025, 0.025, 0.028), rough=0.6)
    mat('Tire', (0.03, 0.03, 0.032), rough=0.9)
    mat('Rim', (0.75, 0.76, 0.78), metal=0.9, rough=0.25)
    mat('Glass', (0.08, 0.1, 0.12), rough=0.05, alpha=0.25)
    mat('Dash', (0.06, 0.062, 0.068), rough=0.7)
    mat('DashTrim', (0.22, 0.22, 0.23), metal=0.3, rough=0.45)
    mat('Seat', (0.17, 0.15, 0.13), rough=0.95)
    mat('Lining', (0.42, 0.41, 0.39), rough=0.9)
    mat('Floor', (0.09, 0.09, 0.09), rough=0.95)
    mat('GaugeFace', (0.015, 0.015, 0.02), rough=0.4)
    mat('Tick', (0.9, 0.9, 0.86), rough=0.5, emit=(0.5, 0.5, 0.48))
    mat('Amber', (1.0, 0.55, 0.05), rough=0.3, emit=(0.6, 0.3, 0.0))
    mat('Head', (0.9, 0.9, 0.85), rough=0.1)
    mat('Red', (0.45, 0.02, 0.02), rough=0.3)
    mat('Yellow', (0.95, 0.75, 0.05), rough=0.5)
    mat('Van', (0.86, 0.87, 0.88), metal=0.2, rough=0.45)
    mat('VanRail', (0.7, 0.71, 0.72), metal=0.6, rough=0.3)
    mat('Reflect', (0.85, 0.08, 0.06), rough=0.4)
    mat('ReflectW', (0.92, 0.92, 0.92), rough=0.4)
    mat('Mirror', (0.75, 0.8, 0.85), metal=1.0, rough=0.02)


def assign(obj, m):
    obj.data.materials.clear()
    obj.data.materials.append(MATS[m] if isinstance(m, str) else m)


def box(name, c, s, m, bevel=0.0, rot=None):
    """A box centered at c (game coords) with size s (game x, y, z), optionally rotated (Blender euler, degrees)."""
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=V(*c))
    o = bpy.context.active_object; o.name = name
    o.scale = (s[0], s[2], s[1])
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    if rot: o.rotation_euler = tuple(math.radians(a) for a in rot)
    if bevel > 0:
        md = o.modifiers.new('bevel', 'BEVEL'); md.width = bevel; md.segments = 2; md.limit_method = 'ANGLE'
    assign(o, m)
    return o


def cyl(name, c, r, depth, axis, m, verts=24, rot=None):
    """A cylinder at c; axis 'x' (across, wheels), 'y' (up) or 'z' (along the vehicle)."""
    bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=r, depth=depth, location=V(*c))
    o = bpy.context.active_object; o.name = name
    if axis == 'x': o.rotation_euler = (0, math.radians(90), 0)
    elif axis == 'z': o.rotation_euler = (math.radians(90), 0, 0)
    if rot: o.rotation_euler = tuple(math.radians(a) for a in rot)
    bpy.ops.object.transform_apply(location=False, rotation=(rot is None), scale=False)
    assign(o, m)
    return o


def torus(name, c, R, r, m, rot):
    bpy.ops.mesh.primitive_torus_add(major_radius=R, minor_radius=r, major_segments=40, minor_segments=10, location=V(*c))
    o = bpy.context.active_object; o.name = name
    o.rotation_euler = tuple(math.radians(a) for a in rot)
    assign(o, m)
    return o


def taper(o, sx, drop):
    """Narrows a box toward its front (game +z) and lowers its front edge: a hood falling away to the grille."""
    half = max(-v.co.y for v in o.data.vertices)
    for v in o.data.vertices:
        f = max(0.0, -v.co.y / half)
        v.co.x *= 1.0 - (1.0 - sx) * f
        if v.co.z > 0: v.co.z -= drop * f
    return o


def join(name, objs):
    objs = [o for o in objs if o is not None]
    if not objs: return None
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs:
        o.select_set(True)
        for md in list(o.modifiers):
            bpy.context.view_layer.objects.active = o
            bpy.ops.object.modifier_apply(modifier=md.name)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.join()
    o = bpy.context.active_object; o.name = name
    return o


def wheel(name, x, y, z, r, w, dual):
    """A wheel (or a dual pair) as one object with its origin at the hub, so the game can spin it."""
    parts = []
    xs = [x - math.copysign(w * .52, x), x + math.copysign(w * .52, x)] if dual else [x]
    for i, xx in enumerate(xs):
        parts.append(cyl(name + '_t%d' % i, (xx, y, z), r, w, 'x', 'Tire', verts=28))
        parts.append(cyl(name + '_r%d' % i, (xx + math.copysign(w * .51, x), y, z), r * .62, .02, 'x', 'Rim', verts=20))
        parts.append(cyl(name + '_h%d' % i, (xx + math.copysign(w * .53, x), y, z), r * .18, .05, 'x', 'Chrome', verts=12))
    o = join(name, parts)
    bpy.context.view_layer.objects.active = o
    bpy.context.scene.cursor.location = V(x, y, z)
    bpy.ops.object.origin_set(type='ORIGIN_CURSOR')
    return o


def gauge(name, c, r, tilt):
    """A round gauge: a black face with white ticks round 270 degrees, facing the driver (tilt: degrees back from upright)."""
    face = cyl(name, c, r, .012, 'y', 'GaugeFace', verts=32)
    # Ticks on the face's top surface, then the whole gauge tilted to face the driver.
    bm = bmesh.new(); bm.from_mesh(face.data)
    ticks = []
    for i in range(13):
        a = math.radians(-135 + 270 * i / 12)
        big = i % 3 == 0
        tx, tz = math.sin(a) * r * .8, math.cos(a) * r * .8
        t = box(name + '_tick%d' % i, (c[0] + tx, c[1] + .008, c[2] + tz), (.004 if not big else .007, .002, r * (.18 if big else .1)), 'Tick',
                rot=(0, 0, math.degrees(a)))
        ticks.append(t)
    bm.free()
    g = join(name, [face] + ticks)
    bpy.context.view_layer.objects.active = g
    bpy.context.scene.cursor.location = V(*c)
    bpy.ops.object.origin_set(type='ORIGIN_CURSOR')
    # Upright face (normal along game -z, toward the driver) then back by tilt: its local up (Blender Z) is the normal.
    g.rotation_euler = (math.radians(-90 + tilt), 0, 0)
    return g


def empty(name, c):
    o = bpy.data.objects.new(name, None); o.location = V(*c)
    bpy.context.scene.collection.objects.link(o)
    return o


# ------------------------------------------------------------------------------------------------ the tractor
def tractor():
    reset(); setup_mats()
    body, interior = [], []
    W = 2.5
    # Frame rails, bumper, grille, hood, fenders, steps, fuel tanks, stacks, fifth wheel, mud flaps.
    body += [box('rail_l', (-.45, .7, 2.4), (.12, .3, 7.8), 'Black'), box('rail_r', (.45, .7, 2.4), (.12, .3, 7.8), 'Black')]
    body.append(box('bumper', (0, .6, 6.42), (W, .42, .28), 'Chrome', bevel=.04))
    body.append(box('grille', (0, 1.2, 6.32), (1.1, .95, .1), 'Chrome', bevel=.02))
    for i in range(9): body.append(box('grille_bar%d' % i, (-.48 + i * .12, 1.2, 6.37), (.03, .85, .03), 'Black'))
    body.append(taper(box('hood', (0, 1.45, 5.35), (1.55, .55, 2.05), 'Paint', bevel=.12), .86, .12))
    body.append(taper(box('hood_top', (0, 1.78, 5.1), (1.4, .18, 1.5), 'Paint', bevel=.08), .85, .1))
    for s in (-1, 1):
        body.append(box('fender_%d' % s, (s * .98, 1.08, 5.45), (.56, .48, 1.75), 'Paint', bevel=.15))
        body.append(box('head_%d' % s, (s * .98, 1.12, 6.33), (.42, .2, .06), 'Head', bevel=.02))
        body.append(box('turn_%d' % s, (s * 1.2, 1.12, 6.31), (.1, .12, .06), 'Amber'))
        body.append(cyl('tank_%d' % s, (s * 1.0, .72, 3.0), .34, 1.7, 'z', 'Chrome'))
        body.append(box('step_%d' % s, (s * 1.12, .55, 3.95), (.3, .06, .5), 'Chrome'))
        body.append(cyl('stack_%d' % s, (s * 1.12, 2.85, .75), .1, 2.6, 'y', 'Chrome'))
        body.append(box('flap_%d' % s, (s * .88, .55, -1.45), (.6, .7, .03), 'Black'))
        body.append(box('drivefender_%d' % s, (s * .9, 1.2, -.3), (.65, .08, 2.2), 'Black'))
        body.append(box('tail_%d' % s, (s * .9, .8, -1.48), (.18, .1, .04), 'Red'))
    body.append(box('fifthwheel', (0, 1.13, 0), (1.5, .12, 1.3), 'Black'))

    # The cab as panels around real openings, so it has an inside: floor, roof, back, doors under the windows, pillars.
    zf, zb, zs = 4.3, 2.35, .65            # cab front (windshield base), cab back, sleeper back
    yf, yr, ys = 1.25, 3.05, 3.55          # floor, cab roof, sleeper roof
    t = .05
    body.append(box('cab_floor', (0, yf, (zf + zs) / 2), (W, t, zf - zs), 'Floor'))
    body.append(box('cab_roof', (0, yr, (zf - .55 + zb) / 2), (W, t, zf - .55 - zb), 'Paint', bevel=.03))
    body.append(box('sleeper_roof', (0, ys, (zb + zs) / 2), (W, t, zb - zs), 'Paint', bevel=.03))
    body.append(box('fairing', (0, 3.85, 1.45), (W * .94, .6, 1.4), 'Paint', bevel=.2))
    body.append(box('sleeper_step', (0, (yr + ys) / 2, zb), (W, ys - yr, t), 'Paint'))
    body.append(box('sleeper_back', (0, (yf + ys) / 2, zs), (W, ys - yf, t), 'Paint'))
    for s in (-1, 1):
        x = s * (W / 2 - t / 2)
        body.append(box('door_low_%d' % s, (x, (yf + 2.0) / 2, (zf + 3.05) / 2), (t, 2.0 - yf, zf - 3.05), 'Paint'))      # the door below its window
        body.append(box('cab_side_%d' % s, (x, (yf + yr) / 2, (3.05 + zb) / 2), (t, yr - yf, 3.05 - zb), 'Paint'))        # behind the door
        body.append(box('sleeper_side_%d' % s, (x, (yf + ys) / 2, (zb + zs) / 2), (t, ys - yf, zb - zs), 'Paint'))
        body.append(box('a_pillar_%d' % s, (s * 1.18, 2.45, 4.05), (.08, 1.15, .08), 'Paint', rot=None))
        body.append(box('door_top_%d' % s, (x, yr - .1, (zf - .4 + 3.05) / 2), (t, .2, zf - .4 - 3.05), 'Paint'))
        body.append(box('window_%d' % s, (x, 2.5, (zf - .25 + 3.05) / 2), (.02, .9, zf - .25 - 3.05), 'Glass'))
        body.append(box('handle_%d' % s, (s * (W / 2 + .03), 1.5, 3.35), (.03, .6, .04), 'Chrome'))
    # Windshield (split, raked back) and the cowl below it.
    for s in (-1, 1): body.append(box('windshield_%d' % s, (s * .56, 2.62, 4.02), (1.1, 1.1, .02), 'Glass', rot=(-22, 0, 0)))
    body.append(box('cowl', (0, 2.03, 4.38), (W, .1, .26), 'Paint'))
    body.append(box('visor', (0, 3.1, 4.25), (W * .96, .06, .35), 'Paint'))
    for i in range(5): body.append(box('marker%d' % i, (-.8 + i * .4, 3.16, 4.38), (.1, .05, .05), 'Amber'))

    # Mirrors: tall west-coast mirrors on arms by the doors, small convex ones on the fenders.
    mirrors = []
    for s, nm in ((-1, 'Mirror_L'), (1, 'Mirror_R')):
        # The glass is its own object (the game puts the mirror's picture on it); the arm, housing and spot mirror are body.
        body.append(box(nm + '_arm', (s * 1.38, 2.3, 4.1), (.3, .03, .03), 'Chrome'))
        body.append(box(nm + '_housing', (s * 1.55, 2.3, 4.08), (.24, .6, .07), 'Black', bevel=.02))
        body.append(cyl(nm + '_spot', (s * 1.55, 1.85, 4.04), .1, .05, 'z', 'Mirror'))
        mirrors.append(box(nm, (s * 1.55, 2.3, 4.04), (.2, .54, .01), 'Mirror'))
        body.append(cyl('hoodmirror_%d' % s, (s * 1.05, 1.62, 6.05), .07, .04, 'z', 'Mirror'))

    # The inside: the dash wrapping toward the driver, the cluster, the switch wing, the column and wheel, seats, bunk.
    interior.append(box('dash', (0, 1.85, 4.16), (W - .1, .5, .36), 'Dash', bevel=.05))
    interior.append(box('dash_top', (0, 2.1, 4.22), (W - .15, .06, .3), 'Dash', bevel=.02))
    interior.append(box('cluster_brow', (-.55, 2.3, 4.0), (.82, .05, .2), 'Dash', bevel=.02))
    interior.append(box('cluster_panel', (-.55, 2.12, 4.0), (.84, .36, .04), 'DashTrim', rot=(20, 0, 0)))
    interior.append(box('wing', (-.02, 1.82, 3.9), (.42, .42, .06), 'DashTrim', rot=(0, 0, 18)))
    for i in range(8): interior.append(box('switch%d' % i, (-.15 + (i % 4) * .09, 1.92 - (i // 4) * .09, 3.86), (.04, .06, .02), 'Black'))
    # The parking brakes: the yellow diamond (tractor and trailer) and the red octagon (the trailer's air).
    interior.append(box('knob_yellow', (.05, 1.72, 3.85), (.06, .06, .06), 'Yellow', rot=(0, 0, 45)))
    interior.append(cyl('knob_red', (.17, 1.72, 3.85), .035, .05, 'z', 'Red', verts=8))
    interior.append(box('jake_switch', (-.12, 1.66, 3.86), (.05, .03, .02), 'Amber'))
    interior.append(cyl('column', (-.55, 1.8, 3.85), .05, .42, 'y', 'Black', rot=(-40, 0, 0)))
    interior.append(box('floor_mat', (0, yf + .03, 3.6), (W - .2, .02, 1.3), 'Black'))
    interior.append(box('shifter_base', (-.12, 1.38, 3.55), (.18, .22, .3), 'Dash'))
    interior.append(cyl('shifter', (-.12, 1.68, 3.55), .015, .45, 'y', 'Black'))
    interior.append(cyl('shifter_knob', (-.12, 1.92, 3.55), .045, .07, 'y', 'Black'))
    for s, x in (('d', -.55), ('p', .55)):
        interior.append(box('seat_base_' + s, (x, 1.6, 3.25), (.55, .2, .55), 'Seat', bevel=.05))
        interior.append(box('seat_back_' + s, (x, 2.08, 2.98), (.55, .85, .14), 'Seat', bevel=.05))
        interior.append(box('headrest_' + s, (x, 2.62, 2.96), (.3, .2, .1), 'Seat', bevel=.04))
        interior.append(box('seat_post_' + s, (x, 1.4, 3.25), (.25, .25, .25), 'Black'))
    interior.append(box('bunk', (0, 1.75, 1.5), (W - .2, .3, 1.5), 'Seat', bevel=.04))
    interior.append(box('curtain_top', (0, 2.9, zb - .05), (W - .1, .06, .06), 'DashTrim'))
    interior.append(box('roof_liner', (0, yr - .04, 3.3), (W - .1, .02, 1.7), 'Lining'))
    interior.append(box('back_liner', (0, 2.3, .72), (W - .1, 2.0, .02), 'Lining'))
    for s in (-1, 1): interior.append(box('side_liner_%d' % s, (s * (W / 2 - .07), 1.62, 3.7), (.02, .7, 1.1), 'Lining'))
    interior.append(box('dash_screen', (.35, 2.05, 3.97), (.22, .14, .02), 'GaugeFace'))

    # The steering wheel, big and laid back as a truck's is: its origin at the hub, its column along its local up.
    rim = torus('wheel_rim', (0, 0, 0), .25, .022, 'Black', (0, 0, 0))
    spokes = [box('spoke%d' % i, (0, 0, 0), (.42, .02, .035), 'Black', rot=(0, 0, a)) for i, a in enumerate((0, 90 + 30, 270 - 30))]
    for o in spokes:
        o.location = (0, 0, 0)
    hub = cyl('hub', (0, 0, 0), .06, .05, 'y', 'DashTrim')
    sw = join('SteeringWheel', [rim, hub] + spokes)
    sw.location = V(-.55, 1.95, 3.72)
    sw.rotation_euler = (math.radians(-40), 0, 0)   # the wheel's face tilted back toward the driver
    # Gauges in the cluster: speed and tach, the two air-pressure gauges, fuel and temperature.
    tilt = 20
    def on_panel(y):  # the cluster panel's face (it leans back 20 degrees), a hair in front of it
        return 3.98 + (y - 2.12) * math.tan(math.radians(tilt)) - .014
    gauges = [gauge('Gauge_Speed', (-.71, 2.14, on_panel(2.14)), .085, tilt), gauge('Gauge_Tach', (-.39, 2.14, on_panel(2.14)), .085, tilt),
              gauge('Gauge_Air1', (-.88, 2.2, on_panel(2.2)), .042, tilt), gauge('Gauge_Air2', (-.22, 2.2, on_panel(2.2)), .042, tilt),
              gauge('Gauge_Fuel', (-.6, 2.02, on_panel(2.02)), .033, tilt), gauge('Gauge_Temp', (-.5, 2.02, on_panel(2.02)), .033, tilt)]
    empty('DriverEye', (-.55, 2.5, 3.18))

    # Wheels: the steer axle, then the dual tires on the two drive axles.
    wheels = [wheel('Wheel_FL', -1.0, .52, 5.5, .52, .3, False), wheel('Wheel_FR', 1.0, .52, 5.5, .52, .3, False)]
    for i, z in enumerate((.35, -.95)):
        wheels += [wheel('Wheel_D%dL' % i, -.92, .52, z, .52, .26, True), wheel('Wheel_D%dR' % i, .92, .52, z, .52, .26, True)]

    join('Body', body); join('Interior', interior)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(ROOT, 'Tools', 'blender', 'semi_tractor.blend'))
    bpy.ops.export_scene.gltf(filepath=os.path.join(OUT, 'semi_tractor.glb'), export_format='GLB', export_apply=True, export_yup=True)


# ------------------------------------------------------------------------------------------------ the trailer
def trailer():
    reset(); setup_mats()
    parts = []
    W, front, back, yf, yt = 2.6, .9, -15.25, 1.25, 4.1
    L = front - back; zc = (front + back) / 2
    # The van: side walls with their posts, front wall, roof, rails top and bottom, the rear frame and its two doors.
    for s in (-1, 1):
        x = s * (W / 2 - .02)
        parts.append(box('wall_%d' % s, (x, (yf + yt) / 2, zc), (.03, yt - yf, L), 'Van'))
        for i in range(26):
            z = front - .3 - i * (L - .6) / 25
            parts.append(box('post_%d_%d' % (s, i), (s * (W / 2 + .005), (yf + yt) / 2, z), (.02, yt - yf - .2, .05), 'VanRail'))
        parts.append(box('toprail_%d' % s, (s * (W / 2 + .01), yt - .06, zc), (.04, .12, L), 'VanRail'))
        parts.append(box('botrail_%d' % s, (s * (W / 2 + .01), yf + .06, zc), (.04, .14, L), 'VanRail'))
        # Conspicuity tape along the bottom rail, red and white, and down the back corners.
        for i in range(30):
            z = front - .4 - i * (L - .8) / 29
            parts.append(box('tape_%d_%d' % (s, i), (s * (W / 2 + .035), yf + .06, z), (.01, .05, .3), 'Reflect' if i % 2 else 'ReflectW'))
        # Side skirts for the air, landing gear, the slider rails.
        parts.append(box('skirt_%d' % s, (s * (W / 2 - .1), .78, -5.5), (.02, .75, 7.0), 'Van'))
        parts.append(box('leg_%d' % s, (s * .55, .7, -1.6), (.1, 1.0, .1), 'Black'))
        parts.append(box('shoe_%d' % s, (s * .55, .2, -1.6), (.22, .05, .28), 'Black'))
        parts.append(box('slider_%d' % s, (s * .55, .9, -12.3), (.12, .25, 3.2), 'Black'))
        parts.append(box('flap_%d' % s, (s * .85, .55, -13.55), (.6, .7, .03), 'Black'))
        parts.append(box('rearlight_%d' % s, (s * .95, 1.15, back - .02), (.18, .1, .04), 'Red'))
        parts.append(box('rearcorner_%d' % s, (s * (W / 2 - .05), (yf + yt) / 2, back), (.1, yt - yf, .06), 'VanRail'))
        parts.append(box('hinge_%d' % s, (s * (W / 2 - .12), 2.0, back - .04), (.06, 2.2, .03), 'VanRail'))
    parts.append(box('front_wall', (0, (yf + yt) / 2, front), (W, yt - yf, .04), 'Van'))
    parts.append(box('roof', (0, yt, zc), (W, .04, L), 'Van'))
    parts.append(box('floor', (0, yf, zc), (W, .08, L), 'Black'))
    parts.append(box('door_l', (-W / 4, (yf + yt) / 2 - .05, back), (W / 2 - .06, yt - yf - .2, .04), 'Van'))
    parts.append(box('door_r', (W / 4, (yf + yt) / 2 - .05, back), (W / 2 - .06, yt - yf - .2, .04), 'Van'))
    for x in (-.95, -.35, .35, .95): parts.append(cyl('lockrod_%.2f' % x, (x, (yf + yt) / 2 - .05, back - .04), .015, yt - yf - .3, 'y', 'VanRail', verts=8))
    parts.append(box('icc_bumper', (0, .55, back + .05), (W - .2, .12, .12), 'Black'))
    for x in (-.8, .8): parts.append(box('icc_leg_%.1f' % x, (x, .85, back + .1), (.1, .6, .1), 'Black'))
    parts.append(box('kingpin_plate', (0, 1.17, 0), (1.4, .04, 1.4), 'Black'))
    parts.append(box('crossmembers', (0, 1.08, -6.5), (W * .7, .12, 13.0), 'Black'))
    for i in range(5): parts.append(box('roofmarker%d' % i, (-.8 + i * .4, yt + .04, back + .05), (.1, .04, .04), 'Red'))
    wheels = []
    for i, z in enumerate((-11.7, -12.9)):
        wheels += [wheel('Wheel_T%dL' % i, -.92, .52, z, .52, .26, True), wheel('Wheel_T%dR' % i, .92, .52, z, .52, .26, True)]
    join('Trailer', parts)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(ROOT, 'Tools', 'blender', 'semi_trailer.blend'))
    bpy.ops.export_scene.gltf(filepath=os.path.join(OUT, 'semi_trailer.glb'), export_format='GLB', export_apply=True, export_yup=True)


tractor()
trailer()
print('semi built:', OUT)
