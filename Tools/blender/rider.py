# The motorcycle rider (7.5): our own figure, built from body segments so the game can throw it as a ragdoll when the bike
# goes down. Imported by the bike builders; build_rider() poses it on a bike from where its seat, bars and pegs are.
#
# Sizes are a US man of middle build (about 1.76 m; anthropometric survey figures): hip joint to knee 0.43 m, knee to
# ankle 0.43, shoulder to elbow 0.33, elbow to wrist 0.27, hip joints 0.18 apart, shoulders 0.40, hip joint to shoulder
# line about 0.50, a full-face helmet about 0.29 wide, 0.30 tall and 0.34 long.
#
# Each segment is its own object with its origin at the joint it hangs from (Rider_Pelvis at the hips' middle;
# Rider_Torso at the lower back; Rider_Head at the neck; Rider_UpperArm_L at the shoulder; Rider_Forearm_L at the elbow;
# Rider_Thigh_L at the hip joint; Rider_Shin_L at the knee), all children of an empty "Rider". RiderEye marks the eyes.
# Coordinates are the game's (x right, y up, z forward), turned into Blender's by V() as in build_semi.py.

import bpy, bmesh, math
from mathutils import Vector, Matrix

THIGH, SHIN, UPPER, FORE, TORSO, NECK = .43, .43, .33, .27, .50, .10
HIP_W, SHOULDER_W = .18, .40


def V(p):
    return Vector((-p[0], -p[2], p[1]))


def G(x, y, z):
    return Vector((x, y, z))


def attach(o, parent):
    """Parents o to parent where it stands (Blender reads a child's location in its parent's space otherwise)."""
    if parent is None: return
    bpy.context.view_layer.update()
    o.parent = parent
    o.matrix_parent_inverse = parent.matrix_world.inverted()


def two_bone(a, t, l1, l2, pole):
    """The middle joint of a two-segment limb from a to t (game coords), bending toward pole."""
    d = t - a
    dist = min(d.length, (l1 + l2) * .999)
    dn = d.normalized()
    t = a + dn * dist
    along = (l1 * l1 - l2 * l2 + dist * dist) / (2 * dist)
    up = max(0.0, l1 * l1 - along * along) ** .5
    p = pole - dn * pole.dot(dn)
    p = p.normalized() if p.length > 1e-6 else Vector((0, 1, 0))
    return a + dn * along + p * up, t


def capsule(name, p1, p2, r1, r2, mat, parent, seg=14):
    """A tapered capsule from p1 to p2 (game coords), its origin at p1."""
    bm = bmesh.new()
    a, b = V(p1), V(p2)
    axis = (b - a)
    length = axis.length
    rot = axis.normalized().to_track_quat('Z', 'Y').to_matrix().to_4x4()
    rings = []
    # Half-spheres at each end and the tapered side between them.
    steps = []
    for i in range(5):
        ang = math.pi / 2 * (1 - i / 4)
        steps.append((-r1 * math.sin(ang), r1 * math.cos(ang)))
    for i in range(5):
        ang = math.pi / 2 * (i / 4)
        steps.append((length + r2 * math.sin(ang), r2 * math.cos(ang)))
    for z, r in steps:
        ring = []
        for k in range(seg):
            t = 2 * math.pi * k / seg
            ring.append(bm.verts.new(rot @ Vector((r * math.cos(t), r * math.sin(t), z))))
        rings.append(ring)
    for i in range(len(rings) - 1):
        for k in range(seg):
            bm.faces.new((rings[i][k], rings[i][(k + 1) % seg], rings[i + 1][(k + 1) % seg], rings[i + 1][k]))
    bm.faces.new(list(reversed(rings[0])))
    bm.faces.new(rings[-1])
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh); bm.free()
    for f in mesh.polygons: f.use_smooth = True
    o = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(o)
    o.location = a
    o.data.materials.append(mat)
    attach(o, parent)
    return o


def blob(name, c, size, mat, parent, origin=None, seg=20):
    """An ellipsoid at c (game coords) with half-sizes (x, y, z) in game axes; its origin at origin (game) or c."""
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=seg, v_segments=seg // 2, radius=1.0)
    o_at = V(origin if origin is not None else c)
    centre = V(c)
    for v in bm.verts:
        g = Vector((-v.co.x, v.co.z, -v.co.y))  # Blender unit sphere to game axes
        g = Vector((g.x * size[0], g.y * size[1], g.z * size[2]))
        v.co = Vector((-g.x, -g.z, g.y)) + centre - o_at
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh); bm.free()
    for f in mesh.polygons: f.use_smooth = True
    o = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(o)
    o.location = o_at
    o.data.materials.append(mat)
    attach(o, parent)
    return o


def join_into(target, others):
    """Joins others into target, keeping target's origin."""
    bpy.ops.object.select_all(action='DESELECT')
    for o in others: o.select_set(True)
    target.select_set(True)
    bpy.context.view_layer.objects.active = target
    bpy.ops.object.join()
    return target


def trunk(name, base, up, mat, parent, k=20):
    """The torso from the lower back to the base of the neck: hips, a narrower waist, the chest, the shoulders."""
    bm = bmesh.new()
    X = G(1, 0, 0); D = X.cross(up).normalized()  # across, and forward through the chest
    secs = [(0.0, .15, .1), (.12, .155, .105), (.35, .145, .1), (.62, .18, .12), (.84, .2, .11), (.95, .17, .085), (1.0, .07, .06)]
    rings = []
    for t, hw, hd in secs:
        c = base + up * (TORSO * t)
        ring = []
        for j in range(k):
            a = 2 * math.pi * j / k
            ca, sa = math.cos(a), math.sin(a)
            x = hw * math.copysign(abs(ca) ** .8, ca); d = hd * math.copysign(abs(sa) ** .8, sa)
            ring.append(bm.verts.new(V(c + X * x + D * d) - V(base)))
        rings.append(ring)
    for a, b in zip(rings, rings[1:]):
        for j in range(k): bm.faces.new((a[j], a[(j + 1) % k], b[(j + 1) % k], b[j]))
    bm.faces.new(list(reversed(rings[0]))); bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name); bm.to_mesh(mesh); bm.free()
    for f in mesh.polygons: f.use_smooth = True
    o = bpy.data.objects.new(name, mesh); bpy.context.collection.objects.link(o)
    o.location = V(base); o.data.materials.append(mat); attach(o, parent)
    return o


def material(name, rgb, rough=.6, metal=0.0, alpha=1.0):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes.get('Principled BSDF')
    b.inputs['Base Color'].default_value = (rgb[0], rgb[1], rgb[2], 1.0)
    b.inputs['Roughness'].default_value = rough
    b.inputs['Metallic'].default_value = metal
    m.diffuse_color = (rgb[0], rgb[1], rgb[2], alpha)
    if alpha < 1.0:
        b.inputs['Alpha'].default_value = alpha
        if hasattr(m, 'surface_render_method'): m.surface_render_method = 'BLENDED'
    return m


def build_rider(hip, grips, pegs, lean_deg, style, stop_foot=None):
    """Poses the rider: hip is the hips' middle on the seat, grips the two hand points (left, right), pegs the two foot
    points, lean_deg the torso's lean forward from upright. style 'sport' (a one-piece leather suit, full-face helmet,
    tucked) or 'cruiser' (a jacket and jeans, upright). stop_foot is where the left ankle goes when the bike stands still, foot on
    the road: a second left leg, Stop_Thigh_L and Stop_Shin_L, that the game shows in place of the riding one at a stop.
    Returns the Rider empty."""
    sport = style == 'sport'
    suit = material('RiderSuit_' + style, (.05, .07, .16) if sport else (.10, .055, .03), rough=.45 if sport else .6)
    trim = material('RiderTrim_' + style, (.75, .75, .78) if sport else (.03, .03, .03), rough=.5)
    pants = material('RiderPants_' + style, (.05, .07, .16) if sport else (.05, .07, .12), rough=.5 if sport else .85)
    boot = material('RiderBoot', (.02, .02, .02), rough=.5)
    glove = material('RiderGlove', (.02, .02, .02), rough=.55)
    shell = material('Helmet_' + style, (.8, .8, .82) if sport else (.02, .02, .02), rough=.25, metal=.1)
    visor = material('Visor', (.02, .02, .03), rough=.05, metal=.6)

    root = bpy.data.objects.new('Rider', None)
    bpy.context.collection.objects.link(root)
    root.location = V(hip)

    lean = math.radians(lean_deg)
    up = G(0, math.cos(lean), math.sin(lean))  # the spine leans forward
    back = hip + G(0, .06, -.04)              # the lower back, a little above and behind the hip joints
    neck = back + up * TORSO
    shoulders = [neck + G(-SHOULDER_W / 2, -.05, 0), neck + G(SHOULDER_W / 2, -.05, 0)]
    head_c = neck + up * NECK + G(0, .12, .03)

    pelvis = blob('Rider_Pelvis', hip + G(0, .04, -.02), (.18, .12, .13), pants, root, origin=hip)
    torso = trunk('Rider_Torso', back, up, suit, root)
    if sport:
        hump = blob('Rider_Hump', neck - up * .05 + G(0, .02, -.12), (.09, .08, .12), suit, root)  # the aero hump on the back
        join_into(torso, [hump])
    head = blob('Rider_Head', head_c, (.145, .15, .17), shell, root, origin=neck)
    vis = blob('Rider_Visor', head_c + G(0, .015, .03), (.137, .062, .147), visor, root)  # shows only at the front of the shell
    join_into(head, [vis])
    eye = bpy.data.objects.new('RiderEye', None)
    bpy.context.collection.objects.link(eye)
    eye.location = V(head_c + G(0, .015, .07)); attach(eye, root)

    for i, s in enumerate(('L', 'R')):
        side = -1 if s == 'L' else 1
        # Arms: elbows bend down and out.
        elbow, wrist = two_bone(shoulders[i], grips[i], UPPER, FORE, G(side * .7, -1, -.3))
        capsule('Rider_UpperArm_' + s, shoulders[i], elbow, .065, .05, suit, root)
        fore = capsule('Rider_Forearm_' + s, elbow, wrist, .048, .04, suit, root)
        hand = blob('Rider_Hand_' + s, wrist + (wrist - elbow).normalized() * .05, (.045, .04, .07), glove, root)
        cuff = capsule('Rider_Cuff_' + s, wrist - (wrist - elbow).normalized() * .07, wrist, .05, .045, glove, root)
        join_into(fore, [hand, cuff])
        # Legs: from the hip joint to the ankle, just behind and above the peg; knees forward (and out on a sport bike).
        hipj = hip + G(side * HIP_W / 2, 0, 0)
        ankle = pegs[i] + G(0, .07, -.09 if sport else -.05)
        knee, ankle = two_bone(hipj, ankle, THIGH, SHIN, G(side * (.7 if sport else .15), .5, 1))
        capsule('Rider_Thigh_' + s, hipj, knee, .085, .065, pants, root)
        shin = capsule('Rider_Shin_' + s, knee, ankle, .06, .05, pants if not sport else boot, root)
        foot = capsule('Rider_Foot_' + s, ankle, ankle + G(0, -.05, .2), .05, .04, boot, root)
        join_into(shin, [foot])
        if sport:  # a knee slider on the outside of each knee
            slider = blob('Rider_Slider_' + s, knee + G(side * .06, 0, .02), (.02, .05, .06), trim, root)
            join_into(bpy.data.objects['Rider_Thigh_' + s], [slider])
    if stop_foot is not None:
        hipj = hip + G(-HIP_W / 2, 0, 0)
        knee, ankle = two_bone(hipj, stop_foot, THIGH, SHIN, G(-.25, 0, 1))
        capsule('Stop_Thigh_L', hipj, knee, .085, .065, pants, root)
        shin = capsule('Stop_Shin_L', knee, ankle, .06, .05, boot if sport else pants, root)
        foot = capsule('Stop_Foot_L', ankle, ankle + G(-.03, -.05, .2), .05, .04, boot, root)
        join_into(shin, [foot])
    return root
