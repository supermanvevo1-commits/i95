# Turns the player's downloaded cars (7.4b) into game-ready models with their interiors, one GLB per car:
#   "C:\Program Files\Blender Foundation\Blender 5.3\blender.exe" --background --factory-startup --python Tools/blender/prep_cars.py -- build all
# Reads Tools/Downloads/playercars/<id>/scene.gltf (node Tools/fetch_assets.js playercars), writes
# Assets/ThirdParty/Resources/Cars/<id>.glb (git-ignored, like every third-party model) and preview pictures in
# Tools/Downloads/playercars/<id>_*.png.
#
# Each car is put on the ground at its true size, centred, nose toward Blender -Y (the game's +z), the driver on the left.
# Badges, plates and anything that isn't the car come off. The parts the game moves or reads become their own objects,
# named as the semi's are (Tools/blender/build_semi.py):
#   Body            everything that rides on the springs (Paint_body_* panels crumple in a crash)
#   Wheel_FL/FR/RL/RR  origin at the hub: Spin_* turns with the wheel, Fixed_* (calipers) only steers
#   SteeringWheel   origin at the hub, its local Z the column (pointing at the driver)
#   Gauge_Speed, Gauge_Tach  dials over the cluster (the game adds needles), local Z toward the driver
#   Mirror_L, Mirror_R, Mirror_Rear  the glass, mapped 0-1 across so a camera's picture fills it
#   Lamp_Tail, Lamp_Head, Lamp_Signal  the lenses that light (CarLamps splits them left and right)
#   DriverEye       where the driver's eyes are
# Other modes, for finding parts: "norm <id>" saves the normalized car as a .blend; "find <id> x0 x1 y0 y1 z0 z1" lists
# the mesh islands inside a box (Blender coordinates after normalizing); "slice <id> <side|top> <c1> <c2> <span> [depth]"
# renders an orthographic cut with a 10 cm grid.

import bpy, bmesh, sys, os, math, mathutils
from mathutils import Vector, Matrix

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
SRC = os.path.join(ROOT, 'Tools', 'Downloads', 'playercars')
OUT = os.path.join(ROOT, 'Assets', 'ThirdParty', 'Resources', 'Cars')

CARS = {}  # filled in below each car's section


def log(*a):
    print('[prep]', *a, flush=True)


def matnames(o):
    return [m.name if m else '' for m in o.data.materials]


def label(o):
    return (o.name + ' ' + ' '.join(matnames(o))).lower()


# ------------------------------------------------------------------------------------------------ normalizing
def load(cfg):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=cfg.get('src') or os.path.join(SRC, cfg['id'], 'scene.gltf'))
    ctx = bpy.context
    # A rigged model: bake the bones' pose into the meshes first.
    for o in list(ctx.scene.objects):
        if o.type == 'MESH':
            for md in list(o.modifiers):
                if md.type == 'ARMATURE':
                    ctx.view_layer.objects.active = o
                    bpy.ops.object.modifier_apply(modifier=md.name)
    bpy.ops.object.select_all(action='DESELECT')
    meshes = [o for o in ctx.scene.objects if o.type == 'MESH']
    for o in meshes: o.select_set(True)
    ctx.view_layer.objects.active = meshes[0]
    bpy.ops.object.parent_clear(type='CLEAR_KEEP_TRANSFORM')
    # Shared mesh data would be transformed once per user; give each object its own copy.
    for o in meshes:
        if o.data.users > 1: o.data = o.data.copy()
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    for o in list(ctx.scene.objects):
        if o.type != 'MESH' or obj_has(o, cfg.get('drop', [])):
            bpy.data.objects.remove(o, do_unlink=True)
    meshes = [o for o in ctx.scene.objects if o.type == 'MESH']
    tires = [o for o in meshes if obj_has(o, cfg['tire'])]
    if not tires: raise RuntimeError('no tires match ' + str(cfg['tire']))
    lo, hi = bounds(meshes)
    tlo, _ = bounds(tires)
    k = cfg['length'] / (hi.y - lo.y) if cfg.get('length') else 1.0
    shift = Vector((-(lo.x + hi.x) / 2, -(lo.y + hi.y) / 2, -tlo.z))
    for o in meshes:
        for v in o.data.vertices: v.co = (v.co + shift) * k
        o.data.update()
    lo, hi = bounds(meshes)
    log(cfg['id'], 'scaled', round(k, 4), 'size', tuple(round(x, 3) for x in hi - lo), 'objects', len(meshes))
    return meshes


def bounds(objs):
    lo = Vector((1e9,) * 3); hi = -lo
    for o in objs:
        for v in o.data.vertices:
            c = v.co
            if c.x < lo.x: lo.x = c.x
            if c.y < lo.y: lo.y = c.y
            if c.z < lo.z: lo.z = c.z
            if c.x > hi.x: hi.x = c.x
            if c.y > hi.y: hi.y = c.y
            if c.z > hi.z: hi.z = c.z
    return lo, hi


# ------------------------------------------------------------------------------------------------ islands
def islands(o):
    """Connected pieces of a mesh: (face indices, lo, hi, material indices)."""
    me = o.data
    parent = list(range(len(me.vertices)))
    def find(x):
        while parent[x] != x:
            parent[x] = parent[parent[x]]; x = parent[x]
        return x
    for e in me.edges:
        a, b = find(e.vertices[0]), find(e.vertices[1])
        if a != b: parent[a] = b
    groups = {}
    for p in me.polygons:
        groups.setdefault(find(p.vertices[0]), []).append(p.index)
    out = []
    co = [v.co for v in me.vertices]
    for faces in groups.values():
        vs = {vi for f in faces for vi in me.polygons[f].vertices}
        xs = [co[i] for i in vs]
        lo = Vector((min(c.x for c in xs), min(c.y for c in xs), min(c.z for c in xs)))
        hi = Vector((max(c.x for c in xs), max(c.y for c in xs), max(c.z for c in xs)))
        out.append((faces, lo, hi, {me.polygons[f].material_index for f in faces}))
    return out


def inside(lo, hi, box):
    x0, x1, y0, y1, z0, z1 = box
    return lo.x >= x0 and hi.x <= x1 and lo.y >= y0 and hi.y <= y1 and lo.z >= z0 and hi.z <= z1


def take(objs, pick, name):
    """Moves the faces of the islands pick(obj, island) accepts into one new object called name. Returns it (or None)."""
    parts = []
    for o in list(objs):
        faces = []
        for isl in islands(o):
            if pick(o, isl): faces += isl[0]
        if not faces: continue
        if len(faces) == len(o.data.polygons):
            parts.append(o); continue
        # Split without edit mode (its selection carries over from the import): a copy keeps the picked faces, the
        # original keeps the rest.
        new = o.copy(); new.data = o.data.copy(); bpy.context.scene.collection.objects.link(new)
        keep = set(faces)
        for ob, drop in ((new, lambda i: i not in keep), (o, lambda i: i in keep)):
            bm = bmesh.new(); bm.from_mesh(ob.data); bm.faces.ensure_lookup_table()
            bmesh.ops.delete(bm, geom=[f for f in bm.faces if drop(f.index)], context='FACES')
            bm.to_mesh(ob.data); bm.free(); ob.data.update()
        parts.append(new)
    if not parts: return None
    return join(parts, name)


def join(parts, name):
    bpy.ops.object.select_all(action='DESELECT')
    for p in parts: p.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    if len(parts) > 1: bpy.ops.object.join()
    o = bpy.context.view_layer.objects.active; o.name = name; o.data.name = name
    return o


def meshes_now():
    return [o for o in bpy.context.scene.objects if o.type == 'MESH']


def find(cfg, box, min_faces=1):
    for o in meshes_now():
        for faces, lo, hi, mi in islands(o):
            if len(faces) >= min_faces and inside(lo, hi, box):
                c = (lo + hi) / 2; s = hi - lo
                ms = ','.join(o.data.materials[i].name for i in mi if i < len(o.data.materials) and o.data.materials[i])
                print(f'  {o.name[:34]:34} | {ms[:30]:30} | f{len(faces):6} | c({c.x:+.3f},{c.y:+.3f},{c.z:.3f}) s({s.x:.3f},{s.y:.3f},{s.z:.3f})')


# ------------------------------------------------------------------------------------------------ main
def main():
    a = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    mode, which = a[0], a[1]
    ids = list(CARS) if which == 'all' else [which]
    for cid in ids:
        cfg = CARS.get(cid) or FIND_ONLY[cid]
        if mode == 'norm':
            load(cfg); bpy.ops.wm.save_as_mainfile(filepath=os.path.join(SRC, cid + '_norm.blend'))
        elif mode == 'junk':
            ms = load(cfg)
            for o in ms:
                lo, hi = bounds([o]); s = hi - lo
                if lo.z < -0.05 or hi.z > 2.3 or max(s) > 6:
                    log('outlier', o.name, matnames(o)[:4], 'lo', tuple(round(x, 2) for x in lo), 'hi', tuple(round(x, 2) for x in hi))
        elif mode == 'parts':
            for o in sorted(load(cfg), key=lambda o: o.name):
                lo, hi = bounds([o]); c = (lo + hi) / 2; s = hi - lo
                print(f'  {o.name[:40]:40} | {",".join(matnames(o))[:44]:44} | f{len(o.data.polygons):7} | c({c.x:+.2f},{c.y:+.2f},{c.z:.2f}) s({s.x:.2f},{s.y:.2f},{s.z:.2f})')
        elif mode == 'find':
            load(cfg); find(cfg, [float(x) for x in a[2:8]], int(a[8]) if len(a) > 8 else 1)
        elif mode == 'build':
            build(cfg)


def obj_has(o, keys):
    """has() for a whole object (all its materials)."""
    return has(o, (None, None, None, set(range(len(o.data.materials)))), keys) if o.type == 'MESH' else False


def mats_of(o, isl):
    return {o.data.materials[i].name.lower() for i in isl[3] if i < len(o.data.materials) and o.data.materials[i]}


def has(o, isl, keys):
    """True if the island matches one of keys: "=name" an exact material, "@text" in the object's name, plain text in
    the object's name or any of the island's materials."""
    ms = mats_of(o, isl); on = o.name.lower()
    for k in keys:
        if k.startswith('='):
            if k[1:] in ms or any(m.split('.')[0] == k[1:] for m in ms): return True
        elif k.startswith('@'):
            if k[1:] in on: return True
        elif k in on or any(k in m for m in ms): return True
    return False


def remove(pick):
    """Deletes the islands pick(obj, island) accepts. Returns the number of faces removed."""
    n = 0
    for o in meshes_now():
        faces = [f for isl in islands(o) if pick(o, isl) for f in isl[0]]
        if not faces: continue
        n += len(faces)
        if len(faces) == len(o.data.polygons): bpy.data.objects.remove(o, do_unlink=True); continue
        bm = bmesh.new(); bm.from_mesh(o.data); bm.faces.ensure_lookup_table()
        bmesh.ops.delete(bm, geom=[bm.faces[i] for i in set(faces)], context='FACES')
        bm.to_mesh(o.data); bm.free(); o.data.update()
    return n


def clear_shadow(box, margin=.05):
    """A removed badge leaves its shadow baked into the vertex colours around it: repaint the colours inside box with
    the median of those just outside it."""
    x0, x1, y0, y1, z0, z1 = box
    def within(c, m=0): return x0 - m <= c.x <= x1 + m and y0 - m <= c.y <= y1 + m and z0 - m <= c.z <= z1 + m
    n = 0
    for o in meshes_now():
        me = o.data
        for ca in me.color_attributes:
            if ca.domain == 'POINT':
                cos = [me.vertices[i].co for i in range(len(ca.data))]
            elif ca.domain == 'CORNER':
                cos = [me.vertices[l.vertex_index].co for l in me.loops]
            else: continue
            ring = [tuple(ca.data[i].color) for i, c in enumerate(cos) if within(c, margin) and not within(c)]
            idx = [i for i, c in enumerate(cos) if within(c)]
            if not ring or not idx: continue
            med = tuple(sorted(r[k] for r in ring)[len(ring) // 2] for k in range(4))
            for i in idx: ca.data[i].color = med
            n += len(idx)
    log('baked shadow repainted on', n, 'points')


def flat_colour(name, rgb):
    """A material whose texture has a removed badge's shadow painted in: a plain colour instead of the picture."""
    for m in bpy.data.materials:
        if m.name.lower().split('.')[0] != name or not m.use_nodes: continue
        b = next((n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'), None)
        if b is None: continue
        # Every picture goes (the shadow can sit in the occlusion map too), and the colour is plain.
        for n in [n for n in m.node_tree.nodes if n.type == 'TEX_IMAGE']: m.node_tree.nodes.remove(n)
        b.inputs['Base Color'].default_value = (rgb[0], rgb[1], rgb[2], 1)
        m.diffuse_color = (rgb[0], rgb[1], rgb[2], 1)
        log('plain colour for', m.name)


def plain_pbr():
    """Only the standard metal-and-roughness look: the game's glTF importer draws a clear-coated paint with the wrong
    picture (the sport sedan's red came out the pale blue of its roughness map), so clear coat, sheen and transmission
    are switched off. The paint keeps its own shine and roughness."""
    n = 0
    for m in bpy.data.materials:
        if not m.use_nodes: continue
        for b in (x for x in m.node_tree.nodes if x.type == 'BSDF_PRINCIPLED'):
            for key in ('Coat Weight', 'Sheen Weight', 'Transmission Weight'):
                if key in b.inputs and (b.inputs[key].default_value > 0 or b.inputs[key].links):
                    for l in list(b.inputs[key].links): m.node_tree.links.remove(l)
                    b.inputs[key].default_value = 0.0; n += 1
    log('special finishes switched off:', n)


def set_origin(o, m):
    """Gives o the world matrix m without moving its mesh."""
    o.data.transform(m.inverted() @ o.matrix_world)
    o.matrix_world = m


def empty(name, loc, parent=None):
    e = bpy.data.objects.new(name, None); e.location = loc
    bpy.context.scene.collection.objects.link(e)
    if parent: e.parent = parent
    return e


def ring_normal(o, faces):
    """The steering wheel rim's centre and the axis through it (numpy PCA of its vertices: the least-spread direction)."""
    import numpy as np
    vs = {vi for f in faces for vi in o.data.polygons[f].vertices}
    pts = np.array([tuple(o.data.vertices[i].co) for i in vs])
    c = pts.mean(axis=0)
    w, v = np.linalg.eigh(np.cov((pts - c).T))
    n = Vector(v[:, 0]).normalized()
    if n.y < 0: n = -n  # toward the driver (behind the wheel is +Y)
    return Vector(c), n


def flatten_hub(w, r):
    """Replaces the face of the wheel's centre pad (a maker's emblem moulded on it) with a plain flat disc, level with
    the ring around it. Works in the wheel's own frame: its local Z is the column, toward the driver."""
    me = w.data
    def rad(v): return math.hypot(v.co.x, v.co.y)
    ring = sorted(v.co.z for v in me.vertices if r <= rad(v) <= r + .006)
    if not ring: log('hub: no ring at', r); return
    level = ring[len(ring) // 2]
    bm = bmesh.new(); bm.from_mesh(me)
    faces = [f for f in bm.faces if all(math.hypot(v.co.x, v.co.y) < r and v.co.z > level - .004 for v in f.verts)]
    if not faces: bm.free(); log('hub: nothing to flatten'); return
    mi = max(set(f.material_index for f in faces), key=[f.material_index for f in faces].count)
    bmesh.ops.delete(bm, geom=faces, context='FACES')
    ret = bmesh.ops.create_circle(bm, cap_ends=True, segments=40, radius=r + .001)
    for v in ret['verts']: v.co.z = level + .0005
    for f in {f for v in ret['verts'] for f in v.link_faces}:
        f.material_index = mi
        if f.normal.z < 0: f.normal_flip()
    bm.to_mesh(me); bm.free(); me.update()
    log('hub flattened:', len(faces), 'faces replaced by a plain disc at', round(level, 4))


def steering(cfg):
    s = cfg['steer']; g = Vector(s['guess'])
    if s.get('mats'):
        # The model has a part of its own for the wheel: all of it near the guess, its axis from all its points.
        def pick(o, isl): return has(o, isl, s['mats']) and ((isl[1] + isl[2]) / 2 - g).length < s.get('r', .3)
        w = take(meshes_now(), pick, 'SteeringWheel')
        if w is None: raise RuntimeError('no steering wheel part near ' + str(g))
        import numpy as np
        pts = np.array([tuple(v.co) for v in w.data.vertices])
        _, v = np.linalg.eigh(np.cov((pts - pts.mean(axis=0)).T))
        n = Vector(v[:, 0]).normalized()
        if n.y < 0: n = -n
        lo, hi = bounds([w]); c = (lo + hi) / 2
        # The hub: the centre pad (a piece 6-13 cm across near the middle). Paddles and spokes make the whole wheel's
        # box lopsided, and the wheel must turn about its hub.
        pads = [isl for isl in islands(w) if .06 < max(isl[2] - isl[1]) < .13 and ((isl[1] + isl[2]) / 2 - c).length < .07]
        if pads:
            pad = max(pads, key=lambda isl: len(isl[0])); pc = (pad[1] + pad[2]) / 2
            c = pc - n * (pc - c).dot(n)  # on the axis through the pad, in the rim's plane
            log('hub from the centre pad, moved', round((pc - (lo + hi) / 2).length, 3), 'm')
        set_origin(w, Matrix.Translation(c) @ n.to_track_quat('Z', 'Y').to_matrix().to_4x4())
        if s.get('hub_r'): flatten_hub(w, s['hub_r'])
        log('steering wheel (its own part) at', tuple(round(x, 3) for x in c), 'column', tuple(round(x, 3) for x in n), 'faces', len(w.data.polygons))
        return c, n
    if s.get('axis'):
        # Measured from the rim's pieces (a rim in sections has no single ring to find): centre, column, radius.
        c = g; n = Vector(s['axis']).normalized(); R = s['radius'] + .02
        def pick(o, isl):
            for f in isl[0]:
                for vi in o.data.polygons[f].vertices:
                    d = o.data.vertices[vi].co - c; a = d.dot(n)
                    if a < -s.get('back', .12) or a > s.get('front', .08) or (d - a * n).length > R: return False
            return True
        w = take(meshes_now(), pick, 'SteeringWheel')
        set_origin(w, Matrix.Translation(c) @ n.to_track_quat('Z', 'Y').to_matrix().to_4x4())
        log('steering wheel (measured) at', tuple(round(x, 3) for x in c), 'column', tuple(round(x, 3) for x in n), 'faces', len(w.data.polygons))
        return c, n
    best = None
    for o in meshes_now():
        for isl in islands(o):
            faces, lo, hi, mi = isl
            size = max(hi - lo)
            d = ((lo + hi) / 2 - g).length
            if d > s.get('r', .12) or not .3 < size < .47: continue
            if best is None or d < best[3]: best = (o, faces, size, d)
    if best is None: raise RuntimeError('no steering wheel rim near ' + str(g))
    c, n = ring_normal(best[0], best[1])
    R = best[2] / 2 + .02
    def pick(o, isl):
        if s.get('mats') and not has(o, isl, s['mats']): return False
        for f in isl[0]:
            for vi in o.data.polygons[f].vertices:
                d = o.data.vertices[vi].co - c; a = d.dot(n)
                if a < -s.get('back', .12) or a > s.get('front', .08) or (d - a * n).length > R: return False
        return True
    w = take(meshes_now(), pick, 'SteeringWheel')
    set_origin(w, Matrix.Translation(c) @ n.to_track_quat('Z', 'Y').to_matrix().to_4x4())
    log('steering wheel at', tuple(round(x, 3) for x in c), 'column', tuple(round(x, 3) for x in n), 'rim', round(best[2], 3), 'faces', len(w.data.polygons))
    return c, n


QUADS = {'FL': (1, -1), 'FR': (-1, -1), 'RL': (1, 1), 'RR': (-1, 1)}  # Blender +x is the driver's side, -y the front


def wheels(cfg, root):
    w = cfg['wheels']
    hubs = {}
    for q, (sx, sy) in QUADS.items():
        def here(o, isl):
            c = (isl[1] + isl[2]) / 2
            return c.x * sx > .25 and c.y * sy > .4 and c.z < 1.1
        tl = th = None
        for o in meshes_now():
            for isl in islands(o):
                if here(o, isl) and has(o, isl, w['tire']):
                    tl = isl[1] if tl is None else Vector(map(min, tl, isl[1])); th = isl[2] if th is None else Vector(map(max, th, isl[2]))
        hub = (tl + th) / 2
        hubs[q] = hub
        node = empty('Wheel_' + q, hub, root)
        for part, keys in (('Spin_', w['spin']), ('Fixed_', w.get('fixed', ()))):
            if not keys: continue
            o = take(meshes_now(), lambda o, isl, keys=keys, part=part: here(o, isl) and has(o, isl, keys) and not (part == 'Spin_' and has(o, isl, w.get('not', ('§',)))), part + q)
            if o is None: continue
            set_origin(o, Matrix.Translation(hub)); o.parent = node; o.matrix_parent_inverse = node.matrix_world.inverted()
        log('wheel', q, 'hub', tuple(round(x, 3) for x in hub), 'tire', round((th - tl).z, 3))
    return hubs


def planar_uv(o):
    """Maps the glass 0-1 across: u along the game's x (Blender -x), v up. The game flips the camera picture."""
    me = o.data
    for uv in list(me.uv_layers): me.uv_layers.remove(uv)
    uv = me.uv_layers.new(name='UVMap')
    xs = [v.co.x for v in me.vertices]; zs = [v.co.z for v in me.vertices]
    x0, x1, z0, z1 = min(xs), max(xs), min(zs), max(zs)
    for loop in me.loops:
        co = me.vertices[loop.vertex_index].co
        uv.data[loop.index].uv = ((x1 - co.x) / max(1e-4, x1 - x0), (co.z - z0) / max(1e-4, z1 - z0))


def quad(name, centre, width, height, facing, stem_top=None):
    """A flat mirror glass of our own, facing back toward the driver (facing: the glass's normal). With stem_top, it
    also gets a black housing behind it and a stem up to the headliner at that height (a car with no mirror inside)."""
    n = Vector(facing).normalized(); up = (Vector((0, 0, 1)) - n * n.z).normalized(); side = up.cross(n)
    c = Vector(centre)
    pts = [c + side * sx * width / 2 + up * sz * height / 2 for sx, sz in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    me = bpy.data.meshes.new(name); me.from_pydata(pts, [], [(0, 1, 2, 3)]); me.update()
    o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o)
    if Vector(me.polygons[0].normal).dot(n) < 0: me.flip_normals()
    if stem_top is not None:
        black = mat('MirrorHousing', (.02, .02, .022), rough=.6)
        bpy.ops.mesh.primitive_cube_add(size=1, location=c - n * .018)
        h = bpy.context.active_object; h.name = 'MirrorHousing'
        h.scale = (width + .02, .03, height + .02); h.rotation_euler = n.to_track_quat('Y', 'Z').to_euler()
        h.data.materials.append(black)
        bpy.ops.mesh.primitive_cylinder_add(radius=.008, depth=stem_top - c.z, location=(c.x, c.y - n.y * .03, (c.z + stem_top) / 2))
        st = bpy.context.active_object; st.name = 'MirrorStem'; st.data.materials.append(black)
        for x in (h, st):
            bpy.context.view_layer.objects.active = x; x.select_set(True)
            bpy.ops.object.transform_apply(location=False, rotation=True, scale=True); x.select_set(False)
    return o


def mirrors(cfg, root):
    out = {}
    for name, m in cfg['mirrors'].items():
        if 'quad' in m:
            o = quad('Mirror_' + name, *m['quad'])
        else:
            o = take(meshes_now(), lambda ob, isl: has(ob, isl, m['mats']) and inside(isl[1], isl[2], m['box']) and len(isl[0]) >= m.get('min_faces', 1), 'Mirror_' + name)
            if o is None: raise RuntimeError('no mirror glass for ' + name)
        planar_uv(o); o.parent = root
        lo, hi = bounds([o]); out[name] = (lo + hi) / 2
        log('mirror', name, 'at', tuple(round(x, 3) for x in (lo + hi) / 2), 'size', tuple(round(x, 3) for x in hi - lo))
    return out


def gauge(name, centre, r, normal, root):
    """A round dial facing the driver: a black face, white ticks round 270 degrees. Local Z is the face's normal and
    local -Y points to 12 o'clock, so the game's needle (it turns about the face's normal from 12) lines up."""
    n = Vector(normal).normalized(); upf = (Vector((0, 0, 1)) - n * Vector((0, 0, 1)).dot(n)).normalized()
    Y = -upf; X = Y.cross(n)
    M = Matrix((X, Y, n)).transposed().to_4x4(); M.translation = Vector(centre)
    bm = bmesh.new()
    bmesh.ops.create_circle(bm, cap_ends=True, segments=36, radius=r)
    face_mat = mat('GaugeFace', (0.012, 0.012, 0.016), rough=.4); tick_mat = mat('GaugeTick', (.92, .92, .9), emit=(.6, .6, .58))
    for f in bm.faces: f.material_index = 0
    for i in range(13):
        a = math.radians(-135 + 270 * i / 12); big = i % 3 == 0
        d = Vector((-math.sin(a), -math.cos(a), 0))  # clockwise from 12 o'clock as the driver sees it
        p = Vector((-d.y, d.x, 0))
        w = .004 if big else .0025; r0, r1 = r * (.68 if big else .76), r * .9
        vs = [bm.verts.new(d * rr + p * ww + Vector((0, 0, .0015))) for rr, ww in ((r0, -w), (r1, -w), (r1, w), (r0, w))]
        f = bm.faces.new(vs); f.material_index = 1
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    me.materials.append(face_mat); me.materials.append(tick_mat)
    for p in me.polygons:
        if p.normal.z < 0: p.flip()
    o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o)
    o.matrix_world = M; o.parent = root
    return o


MATS = {}


def mat(name, rgb, metal=0.0, rough=0.5, alpha=1.0, emit=None):
    if name in MATS: return MATS[name]
    m = bpy.data.materials.new(name); m.use_nodes = True
    b = m.node_tree.nodes.get('Principled BSDF')
    b.inputs['Base Color'].default_value = (rgb[0], rgb[1], rgb[2], 1.0)
    b.inputs['Metallic'].default_value = metal; b.inputs['Roughness'].default_value = rough
    if emit is not None:
        b.inputs['Emission Color'].default_value = (emit[0], emit[1], emit[2], 1.0); b.inputs['Emission Strength'].default_value = 1.0
    MATS[name] = m
    return m


def windows(keys):
    """The window glass the driver looks through: its own see-through, lightly tinted material (shared materials such
    as a tinted glass also used on headlight covers stay as they were)."""
    m = mat('Window', (.05, .06, .07), rough=.04)
    m.diffuse_color = (.05, .06, .07, .3)
    b = m.node_tree.nodes.get('Principled BSDF'); b.inputs['Alpha'].default_value = .3
    if hasattr(m, 'surface_render_method'): m.surface_render_method = 'BLENDED'
    n = 0
    for o in meshes_now():
        if o.parent is not None or not any(has(o, (range(len(o.data.polygons)), None, None, set(range(len(o.data.materials)))), [k]) for k in keys): continue
        o.data.materials.clear(); o.data.materials.append(m)
        for p in o.data.polygons: p.material_index = 0
        n += 1
    log('window glass:', n, 'objects')


def clear_glass(keys, alpha=.28):
    """Window glass the driver looks through: see-through, lightly tinted."""
    done = set()
    for o in meshes_now():
        for m in o.data.materials:
            if not m or m.name in done or not any(k in m.name.lower() for k in keys): continue
            done.add(m.name); m.use_nodes = True
            b = next((n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'), None)
            if b is None: continue
            for l in list(b.inputs['Alpha'].links): m.node_tree.links.remove(l)
            b.inputs['Alpha'].default_value = alpha
            for l in list(b.inputs['Base Color'].links): m.node_tree.links.remove(l)
            b.inputs['Base Color'].default_value = (.06, .07, .08, 1)
            b.inputs['Roughness'].default_value = .05
            if hasattr(m, 'surface_render_method'): m.surface_render_method = 'BLENDED'
            if hasattr(m, 'blend_method'): m.blend_method = 'BLEND'
    log('glass made clear:', sorted(done))


def ray_hit(origin, direction, skip=()):
    dg = bpy.context.evaluated_depsgraph_get()
    o = Vector(origin); d = Vector(direction).normalized()
    for _ in range(8):
        hit, loc, nrm, idx, ob, mtx = bpy.context.scene.ray_cast(dg, o, d)
        if not hit: return None
        if ob.name not in skip: return loc
        o = loc + d * .002
    return None


def build(cfg):
    MATS.clear()
    load(cfg)
    cid = cfg['id']
    n = remove(lambda o, isl: any(inside(isl[1], isl[2], b) for b in cfg.get('badges', [])) and
               has(o, isl, cfg.get('badge_mats', ('',))))
    log('badge faces removed', n)
    for box in cfg.get('shadows', []): clear_shadow(box)
    for name, rgb in cfg.get('flat', {}).items(): flat_colour(name, rgb)
    root = empty('Car', (0, 0, 0))
    c, col = steering(cfg)
    hubs = wheels(cfg, root)
    mirrors(cfg, root)
    blo, bhi = bounds(meshes_now())
    for kind, keys in cfg['lamps'].items():
        # Tail lamps at the back 0.7 m (not a third brake light up by the rear window), the rest at the front 0.7 m.
        o = take(meshes_now(), lambda ob, isl, k=keys, kind=kind: has(ob, isl, k) and
                 ((isl[1].y + isl[2].y) / 2 > bhi.y - .7 if kind == 'Tail' else (isl[1].y + isl[2].y) / 2 < blo.y + .7), 'Lamp_' + kind)
        if o: o.parent = root; log('lamp', kind, len(o.data.polygons), 'faces')
    paint = take(meshes_now(), lambda ob, isl: has(ob, isl, cfg['paint']), 'Paint_body_0')
    if paint: paint.parent = root
    windows(cfg['windows'])
    plain_pbr()
    # Where the driver's eyes are: as in the family sedan, 0.56 m back from the wheel's hub and 0.28 m up.
    eye = c + Vector(cfg.get('eye', (0, .56, .28)))
    empty('DriverEye', eye, root)
    # Dials over the cluster: aim from the eyes through the top half of the wheel and put each dial where the line
    # meets the dashboard, a few millimetres in front of it, facing the eyes.
    sw = bpy.data.objects['SteeringWheel']
    upf = (Vector((0, 0, 1)) - col * col.z).normalized(); side = upf.cross(col)
    for name, (dx, dz, r) in cfg['gauges'].items():
        target = c + upf * dz + side * dx
        hit = ray_hit(eye, target - eye, skip={'SteeringWheel', 'DriverEye'})
        if hit is None: raise RuntimeError('no cluster behind ' + name)
        back = (eye - hit).normalized()
        gauge(name, hit + back * .006, r, back, root)
        log('gauge', name, 'at', tuple(round(x, 3) for x in hit), 'from eye', round((hit - eye).length, 3))
    sw.parent = root
    rest = [o for o in meshes_now() if o.parent is None]
    body = join(rest, 'Body'); body.parent = root
    lo, hi = bounds([o for o in meshes_now()])
    log('final size', tuple(round(x, 3) for x in hi - lo), 'faces', sum(len(o.data.polygons) for o in meshes_now()))
    os.makedirs(OUT, exist_ok=True)
    path = os.path.join(OUT, cid + '.glb')
    bpy.ops.object.select_all(action='SELECT')
    bpy.ops.export_scene.gltf(filepath=path, export_format='GLB', export_apply=True, export_yup=True)
    log('wrote', path, round(os.path.getsize(path) / 1e6, 1), 'MB')
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(SRC, cid + '_built.blend'))
    preview(cfg, eye, c)


def preview(cfg, eye, wheel):
    sc = bpy.context.scene
    sc.render.engine = 'BLENDER_WORKBENCH'; sc.display.shading.light = 'STUDIO'; sc.display.shading.color_type = 'TEXTURE'
    sc.render.resolution_x, sc.render.resolution_y = 1280, 720
    def shot(tag, loc, look, lens):
        cam = bpy.data.cameras.new(tag); cam.lens = lens; cam.clip_start = .02
        o = bpy.data.objects.new(tag, cam); sc.collection.objects.link(o); o.location = loc
        o.rotation_euler = (Vector(look) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler(); sc.camera = o
        sc.render.filepath = os.path.join(SRC, cfg['id'] + '_' + tag + '.png'); bpy.ops.render.render(write_still=True)
    shot('front34', (4.5, -6, 2.2), (0, 0, .7), 45)
    shot('rear34', (-4.5, 6, 2.2), (0, 0, .7), 45)
    shot('cockpit', eye, eye + Vector((0, -5, -.9)), 16)
    def ortho(tag, loc, look, scale, h=.62):
        cam = bpy.data.cameras.new(tag); cam.type = 'ORTHO'; cam.ortho_scale = scale; cam.clip_end = 100
        o = bpy.data.objects.new(tag, cam); sc.collection.objects.link(o); o.location = loc
        o.rotation_euler = (Vector(look) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler(); sc.camera = o
        sc.render.filepath = os.path.join(SRC, cfg['id'] + '_' + tag + '.png'); bpy.ops.render.render(write_still=True)
    ortho('front', (0, -10, .55), (0, 0, .55), 2.3)
    ortho('rear', (0, 10, .85), (0, 0, .85), 2.3)
    shot('hub', eye, wheel, 90)


# ------------------------------------------------------------------------------------------------ the cars
# Coordinates are Blender's after normalizing (metres; +x the driver's side, -y the front, z up from the ground), read
# off slice renders and island listings ("find").

# The sport sedan: a rear-drive sport sedan. Its maker's crests (grille, trunk, steering wheel, coloured inlays), the
# model and series scripts on the trunk, a vanity plate and two flagpoles come off.
CARS['sport_sedan'] = dict(
    id='sport_sedan', length=4.924, tire=('tyres',),
    drop=['ppla', 'polysurface100', 'polysurface101', 'polysurface102', 'fakeshadow', 'licence_plate',
          'car__17_p_blue', 'car__18_p_yellow', 'car__19_p_red', 'car__20_black_3',
          'interior_1_p_red', 'interior_2_p_yellow', 'interior_3_p_blue', 'interior_4_black_1',
          'wheels_636', 'wheels_8_silver'],
    badges=[(-.115, .115, -2.45, -2.37, .585, .70),                                  # the crest in the grille
            (-.06, .06, 2.30, 2.35, .95, 1.005),                                    # the crest on the trunk lid
            (.38, .60, 2.19, 2.30, .895, .955), (-.60, -.38, 2.19, 2.30, .895, .955),   # the scripts either side
            (.33, .44, -.415, -.385, .89, .93)],                                     # the crest on the steering wheel
    badge_mats=('=chrome', '=silver', '=black_car_ao'),
    shadows=[(-.13, .13, -2.46, -2.33, .57, .72)],  # the crest's shadow baked into the grille's vertex colours
    flat={'black_shiny_grill': (.018, .018, .02)},   # and into its texture: plain glossy black instead
    steer=dict(guess=(.386, -.42, .92), axis=(0, .946, .325), radius=.18),
    wheels=dict(tire=('tyres',), spin=('@wheels_',), **{'not': ('calipers', '@wheels_7_')}, fixed=('calipers', '@wheels_7_')),
    # The mirror glass is the model's chrome (not the small chrome trim strips beside it).
    mirrors=dict(L=dict(mats=('=chrome',), box=(.75, 1.1, -.65, -.40, .95, 1.15), min_faces=30),
                 R=dict(mats=('=chrome',), box=(-1.1, -.75, -.65, -.40, .95, 1.15), min_faces=30),
                 Rear=dict(mats=('=chrome',), box=(-.15, .15, -.45, -.35, 1.2, 1.31), min_faces=10)),
    lamps=dict(Tail=('=glass_red', '=glass_reflectors_red', '=p_red'), Head=('=headlights', '=glass_tinted_60'),
               Signal=('=glass_orange_clear', '=glass_reflectors_orange')),
    paint=('=paint_color',),
    windows=('@car__9_glass_tinted', '@glass___glass', '@glass__14_glass', '@glass__9_glass_0', '@glass__13_glass_tinted_60'),
    gauges={'Gauge_Tach': (-.08, .1, .042), 'Gauge_Speed': (.08, .1, .042)})

# The muscle car: a modern V8 coupe. The snakes (grille, fenders, trunk), the model badge and the lettering moulded
# into the front splitter come off.
CARS['muscle'] = dict(
    id='muscle', length=0, tire=('=tire',),
    drop=['icosphere', '@badge.', '@bumper.ft_white_gloss'],
    badges=[(-.06, .06, -2.29, -2.25, .555, .71),       # the snake in the grille
            (-.31, .31, -2.40, -2.33, .165, .205)],     # the letters on the splitter
    badge_mats=('=glossblack', '=carpaint'),
    steer=dict(guess=(.37, -.26, .88), mats=('@steer_',), hub_r=.044),
    wheels=dict(tire=('=tire',), spin=('@wheel.',), fixed=('@wheelbrake',)),
    mirrors=dict(L=dict(mats=('@mirror.l_mirror',), box=(.7, 1.2, -.6, 0, .8, 1.2)), R=dict(mats=('@mirror.r_mirror',), box=(-1.2, -.7, -.6, 0, .8, 1.2)),
                 Rear=dict(quad=((.01, -.148, 1.21), .22, .055, (.25, 1, -.05)))),
    lamps=dict(Tail=('=rearlight',), Head=('=light',), Signal=('=orange',)),
    paint=('=carpaint',),
    windows=('@windshield_tinted', '@doorglass', '@sideglass', '@backlight'),
    gauges={'Gauge_Tach': (-.075, .095, .04), 'Gauge_Speed': (.075, .095, .04)})

# The pickup: a brandless full-size truck (the "TRUCK" and "4X4" on it are words, not a make). It has no mirror inside,
# so it gets one.
CARS['pickup'] = dict(
    id='pickup', length=0, tire=('tyre_mat',),
    drop=['icosphere'],
    steer=dict(guess=(.446, -.68, 1.43), mats=('staring',)),
    wheels=dict(tire=('tyre_mat',), spin=('tyre_mat', 'tyre_metal')),
    mirrors=dict(L=dict(mats=('side_mirror_glass',), box=(.8, 1.4, -1.2, -.4, 1.3, 1.9)), R=dict(mats=('side_mirror_glass',), box=(-1.4, -.8, -1.2, -.4, 1.3, 1.9)),
                 Rear=dict(quad=((0, -.66, 1.88), .24, .06, (.3, 1, -.15), 1.98))),
    lamps=dict(Tail=('=back_headlights_mat', '=backheadlight_glass_mat'), Head=('=front_headlights_mat',)),
    paint=('carpaint_body',),
    windows=('=glass_mat', '=glass_mat_door_l', '=glass_mat_door_r'),
    # Its wheel lies back steeply, truck-style: the eyes sit higher over it and a little farther back than a car's, about
    # 0.2 m under the headliner, as in a real full-size pickup.
    eye=(0, .61, .36),
    gauges={'Gauge_Tach': (-.085, .11, .045), 'Gauge_Speed': (.085, .11, .045)})

# The family sedan is not built here: the scene builder makes it from its download (FloridaSliceBuilder.BuildCar),
# sized like this, and removes its badges there. This entry is only for finding them ("find sedan ...").
FIND_ONLY = {'sedan': dict(id='sedan', src=os.path.join(ROOT, 'Assets', 'ThirdParty', 'Sketchfab', 'corolla', 'scene.gltf'),
                           length=4.63, tire=('tyre',))}

if __name__ == '__main__':
    main()
