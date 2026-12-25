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
    for l in [l for l in m.node_tree.links if l.to_node == b]: m.node_tree.links.remove(l)  # a plain color, whatever picture it had
    b.inputs['Base Color'].default_value = (rgb[0], rgb[1], rgb[2], 1.0)
    b.inputs['Roughness'].default_value = rough
    b.inputs['Metallic'].default_value = metal
    m.diffuse_color = (rgb[0], rgb[1], rgb[2], alpha)
    if alpha < 1.0:
        b.inputs['Alpha'].default_value = alpha
        if hasattr(m, 'surface_render_method'): m.surface_render_method = 'BLENDED'
    return m


# ------------------------------------------------------------------ the rider (7c.6): a real body from Tools/blender/build_people.py
SEGMENTS = {'Rider_Pelvis': ('pelvis',), 'Rider_Torso': ('spine_01', 'spine_02', 'spine_03', 'clavicle_l', 'clavicle_r'), 'Rider_Head': ('neck_01', 'head', 'eye_l', 'eye_r')}
for _q, _s in (('l', 'L'), ('r', 'R')):
    SEGMENTS['Rider_UpperArm_' + _s] = ('upperarm_' + _q,); SEGMENTS['Rider_Thigh_' + _s] = ('thigh_' + _q,); SEGMENTS['Rider_Shin_' + _s] = ('calf_' + _q, 'foot_' + _q, 'ball_' + _q)
    SEGMENTS['Rider_Forearm_' + _s] = ('lowerarm_' + _q, 'hand_' + _q) + tuple('%s_0%d_%s' % (f, i, _q) for f in ('thumb', 'index', 'middle', 'ring', 'pinky') for i in (1, 2, 3))
MOST_TRIANGLES = 9000
BALLS = {'Rider_Pelvis': [('pelvis', (.115, .070, .09), 'RiderPants')], 'Rider_Torso': [('spine_01', (.110, .070, .09), 'RiderSuit')]}
for _q, _s in (('l', 'L'), ('r', 'R')):
    BALLS['Rider_Thigh_' + _s] = [('thigh_' + _q, (.074, .074, .074), 'RiderPants')]; BALLS['Rider_Shin_' + _s] = [('calf_' + _q, (.050, .050, .050), 'RiderPants')]
    BALLS['Rider_UpperArm_' + _s] = [('upperarm_' + _q, (.052, .052, .052), 'RiderSuit')]; BALLS['Rider_Forearm_' + _s] = [('lowerarm_' + _q, (.040, .040, .040), 'RiderSuit')]


class Body:
    """The same joint-by-calculation as the game's Person.cs, here in Blender: absolute turns from the built pose, then the skin follows."""
    def __init__(s, path):
        before = set(bpy.data.objects); bpy.ops.import_scene.gltf(filepath=path); s.new = [o for o in bpy.data.objects if o not in before]
        s.rig = next(o for o in s.new if o.type == 'ARMATURE'); s.rest = {b.name: s.rig.matrix_world @ b.head_local for b in s.rig.data.bones}; s.up = {b.name: b.parent.name if b.parent else None for b in s.rig.data.bones}
        s.meshes = [o for o in s.new if o.type == 'MESH' and any(m.type == 'ARMATURE' for m in o.modifiers)]; s.turn, s.at = {}, {}

    def joint(s, n):
        """Where a joint is now: carried by its parent."""
        if n in s.at: return s.at[n]
        p = s.up[n]; return s.rest[n].copy() if p is None or p not in s.rest else s.joint(p) + s.rot(p) @ (s.rest[n] - s.rest[p])
    def rot(s, n):
        while n is not None and n not in s.turn: n = s.up[n]
        return s.turn[n] if n is not None else Matrix.Identity(3)

    @staticmethod
    def frame(d, u): z = d.normalized(); x = u.cross(z).normalized(); return Matrix((x, z.cross(x), z)).transposed()
    def aim(s, n, d0, u0, d1, u1): s.turn[n] = s.frame(d1, u1) @ s.frame(d0, u0).transposed()

    def limb(s, a, b, c, target, pole, back):
        """Reaches with bones a and b so that joint c is at the target, the middle bending toward pole."""
        p0 = s.joint(a); l1, l2 = (s.rest[b] - s.rest[a]).length, (s.rest[c] - s.rest[b]).length; mid, end = two_bone(p0, target, l1, l2, pole); bend = mid - (p0 + end) / 2
        if bend.length < 1e-4: bend = pole
        s.aim(a, s.rest[b] - s.rest[a], back, mid - p0, bend); s.aim(b, s.rest[c] - s.rest[b], back, end - mid, bend); return (target - end).length

    def hand(s, q, grab, fingers, palm, curl, pole):
        """A hand closed around a grip: palm the way it faces, fingers the way they'd point if open."""
        S = 'hand_' + q; f0 = (s.rest['middle_01_' + q] - s.rest[S]); size = f0.length; f0 = f0.normalized(); t0 = s.rest['index_01_' + q] - s.rest['pinky_01_' + q]; t0 = (t0 - f0 * t0.dot(f0)).normalized()
        n0 = f0.cross(t0) if q == 'l' else t0.cross(f0)  # Blender's axes are the other hand from the game's
        fingers = fingers.normalized(); palm = (palm - fingers * palm.dot(fingers)).normalized(); miss = s.limb('upperarm_' + q, 'lowerarm_' + q, S, grab - fingers * size * .88 - palm * .034, pole, V(G(0, 0, -1))); s.aim(S, f0, n0, fingers, palm)
        axis = fingers.cross(palm)
        for f in ('index', 'middle', 'ring', 'pinky'):
            r = s.turn[S]
            for i, k in ((1, .85), (2, 1.2), (3, .9)): r = Matrix.Rotation(math.radians(curl * k), 3, axis) @ r; s.turn['%s_0%d_%s' % (f, i, q)] = r
        r = Matrix.Rotation(math.radians(30), 3, axis) @ s.turn[S]; s.turn['thumb_02_' + q] = r; s.turn['thumb_03_' + q] = Matrix.Rotation(math.radians(20), 3, axis) @ r; return miss

    def skinned(s):
        """Every garment and the skin in this pose: points and which bones hold them."""
        import numpy as np
        out = []; bones = list(s.rest); D = {n: (np.array(s.rot(n)), np.array(s.joint(n)), np.array(s.rest[n])) for n in bones}
        for o in s.meshes:
            me = o.data; co = np.array([o.matrix_world @ v.co for v in me.vertices]); names = [g.name for g in o.vertex_groups]; W = np.zeros((len(co), len(bones))); ix = {n: i for i, n in enumerate(bones)}
            for v in me.vertices:
                for g in v.groups:
                    if names[g.group] in ix: W[v.index, ix[names[g.group]]] = g.weight
            W /= np.maximum(W.sum(1, keepdims=True), 1e-9); p = np.zeros_like(co)
            for n, i in ix.items():
                m = W[:, i] > 0
                if m.any(): R, a, r = D[n]; p[m] += W[m, i:i+1] * ((co[m] - r) @ R.T + a)
            out.append((o, p, W, bones))
        return out


def build_rider(hip, grips, pegs, lean_deg, style, stop_foot=None):
    """Seats the rider: hip is the hips' middle on the seat, grips the two hand points (left, right), pegs the two foot points,
    lean_deg the torso's lean forward from upright. style 'sport' (leathers, full-face helmet, tucked) or 'cruiser' (jacket,
    jeans, half helmet, upright). stop_foot is where the left ankle goes when the bike stands still: a second left leg,
    Stop_Thigh_L and Stop_Shin_L, that the game shows in place of the riding one. Cut into the pieces listed at the top, with a
    little shared at each joint so nothing gapes. Returns the Rider empty."""
    import os
    sport = style == 'sport'; b = Body(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'Assets', 'Resources', 'People', 'rider_' + style + '.glb'))
    total = sum(len(p.vertices) - 2 for o in b.meshes for p in o.data.polygons)
    for o in b.meshes:  # few enough triangles for a road full of them; the player's own rider keeps them all
        if total <= MOST_TRIANGLES: break
        o.shape_key_clear() if o.data.shape_keys else None; bpy.context.view_layer.objects.active = o; m = o.modifiers.new('D', 'DECIMATE'); m.ratio = MOST_TRIANGLES / total; o.modifiers.move(len(o.modifiers) - 1, 0); bpy.ops.object.modifier_apply(modifier='D')
    root = bpy.data.objects.new('Rider', None); bpy.context.collection.objects.link(root); root.location = V(hip)
    tilt = lambda d, turn=0.: Matrix.Rotation(math.radians(d), 3, 'X') @ Matrix.Rotation(math.radians(turn), 3, 'Z')  # forward is -Y here, so a lean forward turns about +X
    for n, share in (('pelvis', .55), ('spine_01', .75), ('spine_02', 1.0), ('spine_03', 1.12)): b.turn[n] = tilt(lean_deg * share)
    b.turn['neck_01'] = tilt(lean_deg * .55); b.turn['head'] = tilt(lean_deg * .12)
    b.at['pelvis'] = b.rest['pelvis'].copy(); mid = (b.joint('thigh_l') + b.joint('thigh_r')) / 2; b.at['pelvis'] += V(hip) - mid
    misses = []
    for i, q in enumerate('lr'):
        s = -1 if q == 'l' else 1
        misses.append(b.hand(q, V(grips[i]), V(G(-s * .06, .30, .95)), V(G(0, -.93, .37)), 62, V(G(s * .8, -1, -.2))))
        misses.append(b.limb('thigh_' + q, 'calf_' + q, 'foot_' + q, V(pegs[i] + (G(0, .10, -.12) if sport else G(0, .05, -.11))), V(G(s * (.75 if sport else .25), .6, 1)), V(G(0, 0, 1)))); b.aim('foot_' + q, V(G(0, 0, 1)), V(G(0, 1, 0)), V(G(s * .12, -.28 if sport else .30, 1)), V(G(0, 1, .28 if sport else -.30)))
    print('[rider]', style, 'short of the marks by cm:', [round(m * 100, 1) for m in misses])
    eye = bpy.data.objects.new('RiderEye', None); bpy.context.collection.objects.link(eye); eye.location = (b.joint('eye_l') + b.joint('eye_r')) / 2; attach(eye, root)

    FLAT = {'Skin_Head': ('RiderSkin', (.52, .27, .16)), 'Skin_Body': ('RiderSkin', (.52, .27, .16))}
    def cut(name, own, joint_at):
        """One piece: every face mostly or partly held by its bones, about its joint."""
        vs, fs, mi, mats = [], [], [], []
        for o, p, W, bones in posed:
            hold = W[:, [bones.index(n) for n in own if n in bones]].sum(1); ix = {}; rest = [W[:, [bones.index(n) for n in q if n in bones]].sum(1) for q in SEGMENTS.values() if q != own]
            for f in o.data.polygons:
                h = [hold[v] for v in f.vertices]; q = [Vector(p[v]) for v in f.vertices]  # its own faces, and the small ones shared at a joint (a long one would stick out like a spike in a fall)
                if sum(h) <= max(sum(r[v] for v in f.vertices) for r in rest) and (max(h) < .42 or max((q[i] - q[i - 1]).length for i in range(len(q))) > .07): continue
                m = o.data.materials[f.material_index]; flat = FLAT.get(m.name.split('.')[0]); m = material(*flat) if flat else m
                if m not in mats: mats.append(m)
                row = []
                for v in f.vertices:
                    if v not in ix: ix[v] = len(vs); vs.append(Vector(p[v]) - joint_at)
                    row.append(ix[v])
                fs.append(row); mi.append(mats.index(m))
        if not fs: return
        for joint, size, cloth in BALLS.get(name, ()):  # a rounded joint inside the body, so that a hard fold in a fall shows cloth and not a gap
            m = next(m for o in b.meshes for m in o.data.materials if m.name.startswith(cloth)); flat = FLAT.get(m.name.split('.')[0]); m = material(*flat) if flat else m; R = b.rot(own[0]); at = b.joint(joint) - joint_at + R @ Vector((0, -.035 if size[0] > .1 else 0, 0)); first = len(vs)
            if m not in mats: mats.append(m)
            for i in range(7):
                for j in range(12):
                    e, u = math.pi * (i / 6 - .5), 2 * math.pi * j / 12; vs.append(at + R @ Vector((math.cos(e) * math.cos(u) * size[0], math.cos(e) * math.sin(u) * size[1], math.sin(e) * size[2])))
            for i in range(6):
                for j in range(12): fs.append([first + i * 12 + j, first + i * 12 + (j + 1) % 12, first + (i + 1) * 12 + (j + 1) % 12, first + (i + 1) * 12 + j]); mi.append(mats.index(m))
        me = bpy.data.meshes.new(name); me.from_pydata(vs, [], fs); [me.materials.append(m) for m in mats]; o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o); o.location = joint_at
        for f, i in zip(me.polygons, mi): f.material_index = i; f.use_smooth = True
        attach(o, root)
    # Traffic's bikes use one color per material: the skin's picture becomes a skin color.
    lin = lambda h: tuple(((int(h[i:i+2], 16) / 255 + .055) / 1.055) ** 2.4 for i in (0, 2, 4)); FLAT.update({'RiderSuit_sport': ('RiderSuit_sport', lin('3f4a72'), .45), 'RiderPants_sport': ('RiderPants_sport', lin('3f4a72'), .5), 'RiderSuit_cruiser': ('RiderSuit_cruiser', lin('5a4330'), .6), 'RiderPants_cruiser': ('RiderPants_cruiser', lin('3f4a61'), .85), 'RiderBoot': ('RiderBoot', lin('262626'), .55), 'Whiskers': ('RiderBeard', lin('75685a'), .95), 'Collar': ('RiderSuit_cruiser', lin('5a4330'), .6)})
    posed = b.skinned(); joints = {'Rider_Pelvis': 'pelvis', 'Rider_Torso': 'spine_01', 'Rider_Head': 'neck_01'}
    for name, own in SEGMENTS.items(): cut(name, own, V(hip) if name == 'Rider_Pelvis' else b.joint(joints.get(name, own[0])))
    if stop_foot is not None:
        b.limb('thigh_l', 'calf_l', 'foot_l', V(stop_foot), V(G(-.25, 0, 1)), V(G(0, 0, 1))); b.aim('foot_l', V(G(0, 0, 1)), V(G(0, 1, 0)), V(G(-.12, 0, 1)), V(G(0, 1, 0))); posed = b.skinned()
        for name, own in (('Stop_Thigh_L', SEGMENTS['Rider_Thigh_L']), ('Stop_Shin_L', SEGMENTS['Rider_Shin_L'])): cut(name, own, b.joint(own[0]))
    for i, n in enumerate('LR'):  # where the living rider's hands and feet go (BikeBody)
        for kind, at in (('Grip_', grips[i]), ('Peg_', pegs[i])): e = bpy.data.objects.new(kind + n, None); bpy.context.collection.objects.link(e); e.location = V(at); attach(e, bpy.data.objects.get('Front') if kind == 'Grip_' else None)
    if stop_foot is not None: e = bpy.data.objects.new('StopFoot', None); bpy.context.collection.objects.link(e); e.location = V(stop_foot)
    for o in b.new: bpy.data.objects.remove(o)
    return root
