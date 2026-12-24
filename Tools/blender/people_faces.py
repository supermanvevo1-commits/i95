# Ready-made heads and hair (each with a license that lets the game ship them, named in ASSET_CREDITS.md), made fit to live on our bodies: a face that
# blinks, talks and scowls, lashes, wet eyes, a skin whose shine varies, and hair settled on that very skull with its roots shaded.
# The files are fetched by hand into Tools/Downloads/faces (git-ignored).
import bpy, bmesh, math, os
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree
import people_look as look
STORE = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'Downloads', 'faces')
step, bell = look.step, look.bell

def points(o): a = np.empty(len(o.data.vertices) * 3); o.data.vertices.foreach_get('co', a); return a.reshape(-1, 3)
def bvh(o): bpy.context.view_layer.update(); return BVHTree.FromPolygons([v.co.copy() for v in o.data.vertices], [p.vertices[:] for p in o.data.polygons])
def load(path):
    was = set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=path, use_anim=False); new = [o for o in bpy.data.objects if o not in was]; bpy.context.view_layer.update(); out = {}
    for o in new:
        if o.type == 'MESH': m = o.matrix_world.copy(); o.parent = None; o.data.transform(m); o.matrix_world.identity(); [o.modifiers.remove(q) for q in list(o.modifiers)]; o.vertex_groups.clear(); out[o.name] = o
    for o in new:
        if o.type != 'MESH': bpy.data.objects.remove(o)
    return out
def pixels(path, N=None):
    im = bpy.data.images.load(path)
    if N and tuple(im.size) != (N, N): im.scale(N, N)
    n = im.size[0]; a = np.empty(n * n * 4, np.float32); im.pixels.foreach_get(a); bpy.data.images.remove(im); return a.reshape(n, n, 4)

class Head:
    """Alexander Antipov's textured female head (CC BY 4.0). Its own measures: metres, face toward -y, chin at z .135, crown at .417."""
    chin, top, eye, R = .135, .417, (.0365, -.1085, .2745), .0255
    def __init__(s, tone, iris=(1.02, .64, .38), cut=.050):
        d = os.path.join(STORE, 'head_antipov', 'x', 'rar'); part = load(os.path.join(d, 'FemaleHead.fbx')); s.dir = d; s.skin = part['HeadMesh']; s.tree = bvh(s.skin); s.tone = np.array(tone); s.mid = Vector((0, -.030, .295))
        s.balls = [part['LeftEyeball'], part['RightEyeball']]; s.wet = [part[n] for n in ('LeftSclera', 'RightSclera', 'LeftDripMesh', 'RightDripMesh')]; s.teeth, s.gums = part['TeethMesh1'], part['GumsMesh']
        s.centre = []; 
        for b in s.balls: c = points(b); s.centre.append((c.min(0) + c.max(0)) / 2)
        s.lids(); s.mouth(); s.moving(s.skin); s.moving(s.teeth, True); s.moving(s.gums, True)
        bm = bmesh.new(); bm.from_mesh(s.skin.data); bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.co.z < s.chin - cut], context='VERTS'); bm.to_mesh(s.skin.data); bm.free(); s.low = s.chin - cut
        s.iris = iris

    # -------------------------------------------------------------------- where the lids and lips are
    def lids(s):
        """The upper and lower edge of each eye's opening, by angle across it, found by looking at the eyeball from outside."""
        s.edge = []
        for c in s.centre:
            A = np.radians(np.linspace(-64, 64, 65)); up, lo = np.full(65, np.nan), np.full(65, np.nan); C = Vector(c)
            for i, a in enumerate(A):
                open_ = []
                for f in np.radians(np.arange(-45, 46, 1.)):
                    d = Vector((math.sin(a) * math.cos(f), -math.cos(a) * math.cos(f), math.sin(f))); h = s.tree.ray_cast(C + d * .075, -d, .075 - s.R * 1.0)[0]
                    if h is None: open_.append(f)
                if open_: up[i], lo[i] = max(open_), min(open_)
            good = ~np.isnan(up) & (np.nan_to_num(up, nan=9.) < math.radians(17)) & (np.nan_to_num(lo, nan=-9.) > math.radians(-21)); i0 = i1 = 32 # only the opening itself, outward from its middle: past the corners one looks between the ball and the socket
            while i0 > 0 and good[i0 - 1]: i0 -= 1
            while i1 < 64 and good[i1 + 1]: i1 += 1
            ok = np.zeros(65, bool); ok[i0:i1 + 1] = good[i0:i1 + 1]; s.edge.append((A, np.interp(A, A[ok], up[ok]), np.interp(A, A[ok], lo[ok]), A[ok].min(), A[ok].max()))
    def mouth(s):
        """The line where the lips meet, from corner to corner."""
        X = np.linspace(-.034, .034, 35); Z = np.zeros(35); deep = lambda x, z: (lambda h: h.y if h is not None and h.y < -.06 else -.2)(s.tree.ray_cast(Vector((x, -.4, z)), Vector((0, 1, 0)))[0]); zs = np.arange(.176, .192, .0003); Z[17] = zs[int(np.argmax([deep(0, z) for z in zs]))]
        for way in (1, -1): # followed from the middle out, a little at a time, so it can't jump to the crease under the lip
            for n in range(1, 18): q = 17 + way * n; near = Z[q - way] + np.arange(-.0018, .00181, .0003); y = np.array([deep(X[q], z) for z in near]); Z[q] = near[int(np.argmax(y - np.abs(near - Z[q - way]) * .08))]
        Z = np.array(Z); Z = np.convolve(np.pad(Z, 2, 'edge'), np.ones(5) / 5, 'valid'); s.line = lambda x: np.interp(x, X, Z)

    # -------------------------------------------------------------------- the moving face
    def lower_lip(s, o, c, line, plain):
        """How much each point goes with the jaw. Around the mouth it is measured along the skin itself, from the lip above and the lip below, so the lining goes with the lip it belongs to."""
        import heapq
        x, y, z = c.T; near = (np.abs(x) < .046) & (y < -.050) & (z > .150) & (z < .218); front = np.array([(lambda h: h is not None and (h - Vector(q)).length < .0012)(s.tree.ray_cast(Vector((q[0], -.4, q[2])), Vector((0, 1, 0)))[0]) if n else False for q, n in zip(c, near)]); adj = [[] for _ in c]
        for e in o.data.edges:
            a, b = e.vertices
            if near[a] and near[b]: w = float(np.linalg.norm(c[a] - c[b])); adj[a].append((b, w)); adj[b].append((a, w))
        def far(seeds):
            d = np.full(len(c), 9.); h = [(0., int(i)) for i in seeds]; d[seeds] = 0.
            while h:
                q, i = heapq.heappop(h)
                if q > d[i]: continue
                for j, w in adj[i]:
                    if q + w < d[j]: d[j] = q + w; heapq.heappush(h, (q + w, j))
            return d
        inmouth = np.abs(x) < .0285; up, lo = far(np.nonzero(near & front & inmouth & (z > line + .0030) & (z < line + .0075))[0]), far(np.nonzero(near & front & inmouth & (z < line - .0030) & (z > line - .0085))[0]); part = np.clip(.5 + (up - lo) / .0024 * .5, 0, 1); lips = near & (np.abs(x) < .031) & (np.minimum(up, lo) < .035) & ((np.abs(z - line) < .009) | ~front); corner = step(.024, .031, np.abs(x)); return np.where(lips, part * (1 - corner) + plain * corner, plain)

    def moving(s, o, inside=False):
        c = points(o); x, y, z = c.T; keys = {}
        line = s.line(x); soft = np.interp(np.abs(x), [.022, .036], [.0007, .020]); lower = s.lower_lip(o, c, line, step(line + soft * .5, line - soft * .5, z)) if not inside else (z < .1885).astype(float)
        jaw = lower * (step(.005, -.055, y) * step(.092, .128, z) if not inside else 1.); a = -math.radians(13); h = np.array([0, -.022, .232]); r = c - h; ca, sa = math.cos(a), math.sin(a); turned = np.stack([r[:, 0], r[:, 1] * ca - r[:, 2] * sa, r[:, 1] * sa + r[:, 2] * ca], 1) + h
        if turned[z < .15][:, 2].mean() > c[z < .15][:, 2].mean() if (z < .15).any() else (turned - c)[z < .1885][:, 2].mean() > 0: a = -a; ca, sa = math.cos(a), math.sin(a); turned = np.stack([r[:, 0], r[:, 1] * ca - r[:, 2] * sa, r[:, 1] * sa + r[:, 2] * ca], 1) + h
        keys['open'] = (turned - c) * jaw[:, None]
        if not inside:
            ax, sg = np.abs(x), np.sign(x); front = step(-.02, -.07, y); at = lambda px, pz, rx, rz: bell((ax - px) / rx, 1) * bell((z - pz) / rz, 1) * front; V = lambda dx, dy, dz: np.stack([dx, dy, dz], 1); O = np.zeros(len(c))
            q, k = at(.030, .184, .016, .014), at(.046, .214, .020, .016); keys['smile'] = V(sg * (.0050 * q + .0010 * k), .0030 * q - .0008 * k, .0050 * q + .0026 * k)
            lips = bell(ax / .034, 1) * bell((z - .183) / .015, 1) * front; keys['pucker'] = V(-x * .26 * lips, -.0045 * lips, O)
            inner = at(.014, .297, .014, .012); keys['frown'] = V(-sg * .0024 * inner, -.0008 * inner, -.0040 * inner - .0016 * at(.032, .299, .014, .010)); brow = at(.030, .300, .026, .017); keys['brows'] = V(O, O, .0060 * brow)
            for n, (C, (A, up, lo, a0, a1)) in zip(('blink_l', 'blink_r'), zip(s.centre, s.edge)): # the upper lid comes down around the ball to meet the lower
                r = c - C; R_ = np.linalg.norm(r, axis=1); th = np.arctan2(r[:, 0], -r[:, 1]); ph = np.arcsin(np.clip(r[:, 2] / np.maximum(R_, 1e-9), -1, 1)); U, L = np.interp(th, A, up), np.interp(th, A, lo); near = step(.050, .034, R_) * (r[:, 1] < .004); side = step(a0 - .30, a0 + .02, th) * step(a1 + .30, a1 - .02, th)
                mid = (U + L) / 2; fall = np.where(ph > mid, step(U + .40, U + .05, ph), 0.) * near * side; rise = np.where(ph <= mid, step(L - .45, L - .04, ph), 0.) * near * side; down = (U - L) * .90; 
                def roll(dphi, w): p2 = ph + dphi * w; q2 = np.maximum(R_, s.R + .0011 * (w > .2)); return C + np.stack([np.sin(th) * np.cos(p2) * q2, -np.cos(th) * np.cos(p2) * q2, np.sin(p2) * q2], 1)
                shut = np.where((fall > 0)[:, None], roll(-down, fall) - c, 0) + np.where((rise > 0)[:, None], roll((U - L) * .10, rise) - c, 0); keys[n] = shut; keys['wide'] = keys.get('wide', 0) + np.where((fall > 0)[:, None], roll(math.radians(5.5), fall) - c, 0)
        if not inside: c = c + (keys['blink_l'] + keys['blink_r']) * .09; o.data.vertices.foreach_set('co', c.ravel()) # at rest the lids sit a little over the iris
        o.shape_key_add(name='Basis', from_mix=False)
        for n in ('blink_l', 'blink_r', 'open', 'smile', 'pucker', 'frown', 'brows', 'wide'):
            if n in keys: k_ = o.shape_key_add(name=n, from_mix=False); k_.data.foreach_set('co', (c + keys[n] * (.91 if 'blink' in n else 1)).ravel()); k_.value = 0
    def ride(s, o):
        """Hairs that grow on the face take its movements from the skin beside them."""
        c0 = points(s.skin); kd = KDTree(len(c0)); [kd.insert(q, i) for i, q in enumerate(c0)]; kd.balance(); at = points(o); near = [kd.find_n(Vector(q), 3) for q in at]; ix = np.array([[q[1] for q in n] for n in near]); w = 1 / (np.array([[q[2] for q in n] for n in near]) + 1e-4); w /= w.sum(1, keepdims=True); o.shape_key_add(name='Basis', from_mix=False)
        for kb in s.skin.data.shape_keys.key_blocks[1:]: a = np.empty(len(c0) * 3); kb.data.foreach_get('co', a); d = a.reshape(-1, 3) - c0; k = o.shape_key_add(name=kb.name, from_mix=False); k.data.foreach_set('co', (at + (d[ix] * w[..., None]).sum(1)).ravel()); k.value = 0

    # -------------------------------------------------------------------- lashes
    def lashes(s, long=.0092, seed=4):
        rng = np.random.default_rng(seed); C = look.Cards()
        for c, (A, up, lo, a0, a1), sg in zip(s.centre, s.edge, (1, -1)):
            C0 = Vector(c); outward = lambda a: (a - a0) / (a1 - a0) if sg > 0 else (a1 - a) / (a1 - a0)
            for upper, n in ((True, 190), (False, 95)):
                for i in range(n):
                    far_ = .20 if upper else .10; a = rng.uniform(a0 + .06, a1 + far_) if sg > 0 else rng.uniform(a0 - far_, a1 - .06); t = min(1.18, outward(a)) # on past the last open angle, to where the lids meet
                    f = np.interp(a, A, up if upper else lo) + (.030 if upper else -.035); d = Vector((math.sin(a) * math.cos(f), -math.cos(a) * math.cos(f), math.sin(f))); h = s.tree.ray_cast(C0 + d * .075, -d, .075)[0]; root = h if h is not None and (h - C0).length < .034 else C0 + d * (s.R + .0012)
                    L = long * (.42 + .58 * math.sin(min(1., t * .80 + .10) * math.pi * .66)) * rng.uniform(.70, 1.08) * (1 - .45 * max(0., (t - 1.) / .18)) * (1 if upper else .34); fan = Vector((sg * (t - .38) * .95 + rng.normal(0, .12), 0, 0)); g = (d * 1.0 + fan + Vector((0, 0, -.10 if upper else -.55))).normalized(); lift = Vector((0, 0, 1 if upper else -.25)); pts = [root, root + g * L * .40 + lift * L * .05, root + g * L * .75 + lift * L * .24, root + g * L * .95 + lift * L * .52]
                    C.add(pts, .00050 if upper else .00030, [Vector((0, -.3, 1)).normalized()] * 4, int(rng.integers(4)), .8, root=1.)
        m = bpy.data.materials.new('Lashes'); m.use_nodes = True; b = next(q for q in m.node_tree.nodes if q.type == 'BSDF_PRINCIPLED'); b.inputs['Base Color'].default_value = (.010, .007, .006, 1); b.inputs['Roughness'].default_value = .7; o = C.mesh('Lashes', m); s.ride(o); return o

    # -------------------------------------------------------------------- pictures
    def dress(s, hair=None, hc=None, fade=(0., 1e-3), N=4096):
        """Materials: the skin toned to its body and plain at the neck's seam, relief from the head's own bump, shine from its own maps, roots under the hair."""
        d = s.dir; c = pixels(os.path.join(d, 'HeadDiffuseColor.png'), N)[..., :3]; at = look.Atlas(s.skin.data, points(s.skin).astype(np.float32), np.ones(len(s.skin.data.polygons), bool), 2048); V = at.v; big = lambda a: a.reshape(2048, 2048).repeat(N // 2048, 0).repeat(N // 2048, 1)
        def field(f, empty=0.): a = np.full(2048 * 2048, empty, np.float32); a[at.at] = f; return big(a)
        cheek = field(bell((np.abs(V[:, 0]) - .046) / .012, 1) * bell((V[:, 2] - .218) / .014, 1) * (V[:, 1] < -.06)) > .4; own = np.median(c[cheek], 0); back = field((V[:, 2] < s.chin - .01).astype(np.float32)) > .5; neck = np.median(c[back], 0); low = field(step(s.chin + .055, s.chin - .005, V[:, 2]) * step(-.13, -.05, V[:, 1]))[..., None]
        c = np.clip(c / (own * (1 - low) + neck * low), .12, 1.9) * s.tone; plain = field(step(fade[1], fade[0], V[:, 2]))[..., None]; c = c * (1 - plain) + s.tone * (1 + .035 * field(look.noise3(V, 40)))[..., None] * plain
        if hair is not None: # roots: shade under the hair, thinning out at its edge
            t = bvh(hair); ix = np.arange(0, len(V), 7); far = np.array([(lambda q: q[3] if q[3] is not None else .05)(t.find_nearest(Vector(V[i, :3]), .05)) for i in ix]); near = np.interp(np.arange(len(V)), ix, far); up = step(.338, .356, V[:, 2] + .006 * look.noise3(V, 90)) + step(-.052, -.012, V[:, 1] + .010 * look.noise3(V, 110)) * step(.215, .250, V[:, 2]); g = step(.013, .004, near + .003 * look.noise3(V, 300) + .002 * look.noise3(V, 900)) * np.clip(up, 0, 1); g = field(g)[..., None]; c = c * (1 - .72 * g) + look.srgb(hc) * .55 * .72 * g
        corner = field(.62 * bell((np.abs(V[:, 0]) - .066) / .011, 1) * bell((V[:, 2] - .271) / .013, 1) * (V[:, 1] < -.03) + .30 * bell((np.abs(V[:, 0]) - .044) / .020, 1) * bell((V[:, 2] - .257) / .008, 1) * (V[:, 1] < -.05))[..., None]; lum_ = c.mean(-1, keepdims=True) / s.tone.mean(); c = c * (1 - corner) + (c / np.maximum(lum_, .05) * (.55 + .45 * lum_) * .5 + s.tone * .5 * (.72 + .28 * lum_)) * corner
        h = pixels(os.path.join(d, 'HeadBump.png'), 2048)[..., 0].reshape(-1)[at.at]; relief = at.relief('nd_facerelief', (h - .5) * .0016 * (1 - step(fade[1], fade[0], V[:, 2])), 1.2); sp = pixels(os.path.join(d, 'HeadSpecularColor.png'), 2048)[..., :3].mean(-1); sp = np.clip((sp - np.percentile(sp, 5)) / max(1e-3, np.percentile(sp, 97) - np.percentile(sp, 5)), 0, 1); oil = np.zeros(2048 * 2048, np.float32); lip = bell(V[:, 0] / .027, 1) * bell((V[:, 2] - .182) / .0085, 1) * (V[:, 1] < -.12); oil[at.at] = np.clip(lip * .30 + .06 * bell(V[:, 0] / .012, 1) * bell((V[:, 2] - .235) / .03, 1), 0, .4); s.shine = np.clip(.22 + .24 * sp + oil.reshape(2048, 2048), 0, .75)
        m = look.material('Skin_Head', look.picture('nd_face', c), relief, .55)
        for n, o in (('Skin_Head', s.skin),): o.data.materials.clear(); o.data.materials.append(m)
        e = pixels(os.path.join(d, 'EyesColor.png'), 2048)[..., :3]; sat = np.clip((e.max(-1) - e.min(-1) - .06) / .08, 0, 1)[..., None] * (e[..., 0:1] > e[..., 2:3] + .05) * (e[..., 0:1] < e[..., 1:2] * 1.6); e = e * (1 - sat) * np.array([.86, .83, .81]) + e.mean(-1, keepdims=True) * np.array(s.iris) * sat; em = look.material('Eye', look.picture('nd_eye', e), None, .1); tm = look.material('Teeth', look.picture('nd_teeth', pixels(os.path.join(d, 'TeethColor.png'), 1024)[..., :3] * np.array([.90, .88, .84])), None, .35)
        wet = bpy.data.materials.new('Cornea'); wet.use_nodes = True; b = next(q for q in wet.node_tree.nodes if q.type == 'BSDF_PRINCIPLED'); b.inputs['Base Color'].default_value = (1, 1, 1, 1); b.inputs['Roughness'].default_value = .03; b.inputs['Alpha'].default_value = .06
        for objs, mm in ((s.balls, em), (s.wet, wet), ((s.teeth, s.gums), tm)):
            for o in objs: o.data.materials.clear(); o.data.materials.append(mm)
        for o in [s.skin, *s.balls, *s.wet, s.teeth, s.gums]:
            for p in o.data.polygons: p.use_smooth = True; p.material_index = 0
        return [s.skin, *s.balls, *s.wet, s.teeth, s.gums]

def low_bun(head, color, tip, gap=.0022):
    """CliffUnderside's Messy Low Bun (CC BY 4.0), moved from the skull it was made on to this one."""
    d = os.path.join(STORE, 'hair_lowbun_cliffunderside', 'x'); part = load(os.path.join(d, 'source', 'HeadandHair.fbx')); hair, was = part['geo_Hair'], part['geo_Head']; a, b = points(was), points(head.skin); eye0 = 1.6615
    def skull(c, e): q = c[(c[:, 2] > e + .012) & (np.abs(c[:, 0]) < .14)]; return np.array([np.abs(q[q[:, 2] > e + .045][:, 0]).max(), np.ptp(q[:, 1]) / 2, c[:, 2].max() - e]), np.array([0, (q[:, 1].max() + q[:, 1].min()) / 2, e])
    eyes = [p for p in was.data.polygons if was.data.materials[p.material_index].name.startswith('M_Eyes')]; eye0 = float(np.mean([p.center.z for p in eyes])) if eyes else eye0; (r0, m0), (r1, m1) = skull(a, eye0), skull(b, head.eye[2]); fit = r1 / r0; h = (points(hair) - m0) * fit + m1 + np.array([0, .004, .007]); hair.data.vertices.foreach_set('co', h.ravel()); print('[faces] hair refitted by', fit.round(3))
    bm = bmesh.new(); bm.from_mesh(hair.data); bm.verts.ensure_lookup_table(); seen, gone, kept = set(), [], 0
    for v0 in bm.verts: # lock by lock
        if v0 in seen: continue
        lock, st = [], [v0]; seen.add(v0)
        while st:
            v = st.pop(); lock.append(v)
            for e in v.link_edges:
                w = e.other_vert(v)
                if w not in seen: seen.add(w); st.append(w)
        over = sum(1 for v in lock if .030 < abs(v.co.x) < .086 and .246 < v.co.z < .300 and v.co.y < -.050)
        if over: gone += lock
        else: kept += 1
    print('[faces] locks kept', kept, 'taken from the eyes and temples', len(gone), 'points'); bmesh.ops.delete(bm, geom=gone, context='VERTS')
    for v in bm.verts:
        q, n, _, dist = head.tree.find_nearest(v.co, .06)
        if q is not None and (v.co - q).dot(n) < gap: v.co += n * (gap - (v.co - q).dot(n))
    bm.normal_update(); bmesh.ops.reverse_faces(bm, faces=[f for f in bm.faces if f.normal.dot(f.calc_center_median() - head.mid) < 0]); two = bmesh.ops.duplicate(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:]); bmesh.ops.reverse_faces(bm, faces=[g for g in two['geom'] if isinstance(g, bmesh.types.BMFace)]); bm.to_mesh(hair.data); bm.free()
    N = 2048; c = pixels(os.path.join(d, 'textures', 'T_Hair_BaseColor.png'), N)[..., :3].mean(-1); al = pixels(os.path.join(d, 'textures', 'T_Hair_Opacity.png'), N)[..., 0]; on = al > .5; r = np.clip(c / max(.02, float(np.median(c[on]))), .4, 1.9) ** .8; t = np.clip((r - .85) * 1.1, 0, 1)[..., None]; col = (look.srgb(color) * (1 - t) + look.srgb(tip) * t) * np.clip(r, .5, 1.35)[..., None]
    m = look.material('HairCut', look.picture('nd_haircut', col, alpha=al), None, .78, cut=True); hair.data.materials.clear(); hair.data.materials.append(m); nn = []
    for p in hair.data.polygons: p.use_smooth = True; p.material_index = 0
    for v in hair.data.vertices: q = v.co - head.mid; q.z = q.z if q.z > 0 else q.z * .3; nn.append(tuple((q.normalized() * .75 + (v.normal if v.normal.dot(q) > 0 else -v.normal) * .25).normalized()))
    hair.data.normals_split_custom_set_from_vertices(nn); bpy.data.objects.remove(was); return hair

# ================================================================================================ photographed heads for everyone else
def srgb_(h): return look.srgb(h) if isinstance(h, str) else np.array(h)
class Photo:
    """A head from Microsoft's Rocketbox avatars (MIT): a photographed face with its own moving shapes. Fitted to one of our people: eyes on their eyes, the neck
    drawn in to theirs, four times the points, and the picture brought to their skin's tone."""
    SHAPES = dict(blink_l=['AK_09'], blink_r=['AK_10'], open=['AK_25'], smile=['AK_44', 'AK_45'], pucker=['AK_38'], frown=['AK_01', 'AK_02'], brows=['AK_03', 'AK_04', 'AK_05'], wide=['AK_21', 'AK_22'])
    HOW = dict(open=.55, smile=.8, pucker=.8, frown=.9, brows=.8)
    def __init__(s, folder, eyes, crown, neck, body_tree, axis, tone, grow=1., keep_tone=.0, iris=None, grey=None, body_tone=None, hair=None, lips=None, stubble=None, scar=None, rest=None, iris_size=1., white=1.):
        d = os.path.join(STORE, folder); fbx = next(f for f in os.listdir(d) if f.endswith('.fbx')); pic = lambda k: next((os.path.join(d, f) for f in os.listdir(d) if k in f), None); was = set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=os.path.join(d, fbx), use_anim=False); got = [o for o in bpy.data.objects if o not in was]; bpy.context.view_layer.update()
        rig = next(o for o in got if o.type == 'ARMATURE'); src = max((o for o in got if o.type == 'MESH'), key=lambda o: len(o.data.vertices)); M = np.array(src.matrix_world); eye = [np.array(rig.matrix_world @ rig.data.bones['Bip01 %sEye' % q].head_local) for q in 'LR']
        kb = src.data.shape_keys.key_blocks; read = lambda k: (lambda a: (k.data.foreach_get('co', a), a.reshape(-1, 3) @ M[:3, :3].T + M[:3, 3])[1])(np.empty(len(src.data.vertices) * 3)); base = read(kb[0]); find = lambda n: next(k for k in kb if k.name.startswith(n)); move = {n: sum(read(find(q)) - base for q in qs) * s.HOW.get(n, 1.) for n, qs in s.SHAPES.items()}
        base = base + (read(find('AA_VI_01')) - base) * .75 # the lips meet at rest
        for n_, w_ in (rest or {}).items(): base = base + sum(read(find(q)) - read(kb[0]) for q in s.SHAPES[n_]) * w_ # and the face they wear when nothing's going on
        mats = [m.name for m in src.data.materials]; head_m, soft_m = next(i for i, m in enumerate(mats) if 'head' in m), next((i for i, m in enumerate(mats) if 'opacity' in m), None)
        mid = (eye[0] + eye[1]) / 2; top = base[np.unique([v for p in src.data.polygons if p.material_index == head_m for v in p.vertices])][:, 2].max(); want = np.array((eyes[0] + eyes[1]) / 2); f = s.f = (crown - want[2]) / (top - mid[2]) * grow; to = lambda a: (a - mid) * f + want
        base = to(base); s.eye = [Vector(to(e)) for e in eye]; uv = src.data.uv_layers[0].data
        # its pieces: the skin, the two eyeballs, the inside of the mouth
        P = [p for p in src.data.polygons if p.material_index == head_m]; up = list(range(len(base)))
        def root(i):
            while up[i] != i: up[i] = up[up[i]]; i = up[i]
            return i
        for p in P:
            for v in p.vertices[1:]: up[root(v)] = root(p.vertices[0])
        sets = {}
        for p in P: sets.setdefault(root(p.vertices[0]), []).append(p)
        kind = {}
        for r, ps in sets.items():
            c = base[np.unique([v for p in ps for v in p.vertices])]; m = (c.min(0) + c.max(0)) / 2; size = np.ptp(c, 0).max(); near = [np.linalg.norm(m - np.array(e)) for e in s.eye]; kind[r] = 'Eye_l' if size < .05 and near[0] < .018 else 'Eye_r' if size < .05 and near[1] < .018 else 'Teeth' if size < .09 and abs(m[0]) < .01 else 'Skin'
        print('[faces]', folder, 'scale %.3f' % f, 'pieces', [(kind[r], len(ps)) for r, ps in sets.items()])
        def piece(name, ps, fine):
            ix = np.unique([v for p in ps for v in p.vertices]); new = {v: i for i, v in enumerate(ix)}; me = bpy.data.meshes.new(name); me.from_pydata(base[ix].tolist(), [], [[new[v] for v in p.vertices] for p in ps]); l = me.uv_layers.new(name='UVMap'); l.data.foreach_set('uv', np.array([uv[i].uv[:] for p in ps for i in p.loop_indices]).ravel()); o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o)
            if not fine: return o, ix
            o.shape_key_add(name='Basis', from_mix=False)
            for n, dv in move.items(): k = o.shape_key_add(name=n, from_mix=False); k.data.foreach_set('co', (base[ix] + dv[ix] * f).ravel()); k.value = 0
            sub = o.modifiers.new('S', 'SUBSURF'); sub.levels = sub.render_levels = 1; sub.uv_smooth = 'PRESERVE_BOUNDARIES'; out = {}
            def look_(): bpy.context.view_layer.update(); e = o.evaluated_get(bpy.context.evaluated_depsgraph_get()); return e
            fin = bpy.data.meshes.new_from_object(look_()); rest = np.empty(len(fin.vertices) * 3); fin.vertices.foreach_get('co', rest)
            for n in move: o.data.shape_keys.key_blocks[n].value = 1.; e = look_(); a = np.empty(len(rest)); e.data.vertices.foreach_get('co', a); out[n] = a - rest; o.data.shape_keys.key_blocks[n].value = 0.
            bpy.data.objects.remove(o); fin.name = name; o = bpy.data.objects.new(name, fin); bpy.context.collection.objects.link(o); return o, (rest.reshape(-1, 3), {n: a.reshape(-1, 3) for n, a in out.items()})
        def keyed(o, rest, mv):
            o.data.vertices.foreach_set('co', rest.ravel()); o.shape_key_add(name='Basis', from_mix=False)
            for n, a in mv.items():
                if np.abs(a).max() > 1e-5: k = o.shape_key_add(name=n, from_mix=False); k.data.foreach_set('co', (rest + a).ravel()); k.value = 0
        by = lambda k: [p for r, ps in sets.items() if kind[r] == k for p in ps]
        s.skin, (rest, mv) = piece('Skin', by('Skin'), True)
        for i, q in enumerate(rest): # the neck becomes theirs toward the seam
            turn_ = abs(math.atan2(q[0], -(q[1] - axis(q[2]).y))); hi = float(np.interp(turn_, [1.3, 2.3], [.012, .055])); w = float(step(neck + hi, neck + .002, np.array(q[2]))) # in front only below the jaw
            if w <= 0: continue
            c0 = axis(q[2]); way = Vector((q[0], q[1] - c0.y, 0)); r_ = way.length; way.normalize(); h = body_tree.ray_cast(c0, way, .25)[0]
            if h is not None and r_ > 1e-4: rest[i] += np.array(way * (((h - c0).length + .0008 - r_) * w))
        keyed(s.skin, rest, mv); bm = bmesh.new(); bm.from_mesh(s.skin.data); bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.co.z < neck - .012], context='VERTS')
        # where the new neck stops short, it is carried down onto theirs
        ring = [e for e in bm.edges if e.is_boundary and max(v.co.z for v in e.verts) < want[2] - .115 * f and max(math.hypot(v.co.x, v.co.y - axis(v.co.z).y) for v in e.verts) > .030]; bm.normal_update()
        for goal in (.45, 1.):
            got_ = bmesh.ops.extrude_edge_only(bm, edges=ring)['geom']; vs = [v for v in got_ if isinstance(v, bmesh.types.BMVert)]; ring = [e for e in got_ if isinstance(e, bmesh.types.BMEdge)]
            for v in vs:
                z_ = v.co.z + (min(v.co.z, neck - .014) - v.co.z) * goal; c0 = axis(z_); way = Vector((v.co.x, v.co.y - axis(v.co.z).y, 0)); r_ = way.length; way.normalize(); h = body_tree.ray_cast(c0, way, .25)[0]; mv_ = (c0 + way * ((h - c0).length + (.0008 if goal < 1 else -.0022) if h is not None else r_)) - v.co # its very end dips under their skin
                for l in bm.verts.layers.shape.values(): v[l] = v[l] + mv_
                v.co += mv_
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:]); bm.to_mesh(s.skin.data); bm.free()
        s.balls = [piece(k, by(k), False)[0] for k in ('Eye_l', 'Eye_r') if by(k)]; s.teeth = None
        if by('Teeth'): s.teeth, (rest, mv) = piece('Teeth', by('Teeth'), True); keyed(s.teeth, rest, mv)
        s.soft = None
        if soft_m is not None:
            s.soft, (rest, mv) = piece('Soft', [p for p in src.data.polygons if p.material_index == soft_m], True); keyed(s.soft, rest, mv)
        for o in got: bpy.data.objects.remove(o)
        # the picture, brought to their tone by the cheeks and forehead
        a = pixels(pic('head_color'), 2048)[..., :3]; n = 2048; at = points(s.skin); l = s.skin.data.uv_layers[0].data; cheek = [l[i].uv[:] for p in s.skin.data.polygons for i in p.loop_indices if abs(at[s.skin.data.loops[i].vertex_index][0]) < .055 and .020 < want[2] + .055 - at[s.skin.data.loops[i].vertex_index][2] < .085 and at[s.skin.data.loops[i].vertex_index][1] < want[1] + .012]
        px = np.array([a[min(n - 1, int(v * n)), min(n - 1, int(u * n))] for u, v in cheek]); mean = np.median(px, 0); s.ratio = (np.array(tone) / mean) ** (1 - keep_tone); print('[faces] cheek', mean.round(3), 'to', np.array(tone).round(3)); chroma = a.max(-1) - a.min(-1); flesh = np.clip((chroma - .07) / .12, 0, 1)[..., None]
        spot = look.Atlas(s.skin.data, points(s.skin).astype(np.float32), np.ones(len(s.skin.data.polygons), bool), 1024); s.dye = None
        s.iris_size = iris_size
        yy, xx = np.mgrid[0:n, 0:n]; px_, py_ = (xx + .5) / n * 900, (1 - (yy + .5) / n) * 900 # the pictures are laid out alike: 900 across, from the top left
        if grey: # a beard gone grey: (its color, how much), inside its own outline
            top_ = np.interp(px_, [225, 262, 300, 345, 385, 400, 500, 515, 555, 600, 640, 675], [300, 270, 322, 372, 345, 326, 326, 345, 372, 322, 270, 300]); low_ = np.interp(px_, [225, 262, 320, 450, 580, 640, 675], [380, 440, 482, 522, 482, 440, 380]); k_ = step(top_ - 9, top_ + 9, py_) * step(low_ + 14, low_ - 16, py_) * step(225, 250, px_) * step(675, 650, px_) * (1 - bell((px_ - 460) / 62, 1) ** .5 * step(338, 348, py_) * step(386, 376, py_)); lum = a.mean(-1, keepdims=True); k_ = k_[..., None] * grey[1]; a_ = a * (1 - k_) + lum * srgb_(grey[0]) * 1.25 * k_; flesh = flesh * (1 - k_)
        else: a_ = a
        full = lambda q, over=0.: (lambda b: (b.__setitem__(spot.at, q), b.reshape(1024, 1024).repeat(2, 0).repeat(2, 1))[1])(np.full(1024 * 1024, over, np.float32)); rel = spot.v - want.astype(np.float32); R3 = [full(rel[:, i], 9.) for i in range(3)] # each texel's place on the face, from between the eyes
        if stubble: # (its color, how much): short hairs over the jaw, chin and lip, thin on the cheeks and gone around the mouth
            X_, Y_, Z_ = R3; ax_ = np.abs(X_); g_ = np.random.default_rng(6); fine_ = g_.random((n, n)); fine_ = (fine_ + np.roll(fine_, 1, 0) + np.roll(fine_, 2, 0)) / 3; edge_ = np.interp(ax_, [0, .012, .026, .045, .062, .075], [-.046, -.047, -.056, -.060, -.046, -.018]); jaw_ = step(edge_ + .005, edge_ - .007, Z_) * step(-.150, -.128, Z_) * step(.085, .060, Y_) * (Z_ < 1); mouth_ = step(2.5, -2.5, np.abs(py_ - 365) - 21 * np.clip(1 - ((px_ - 450) / 50) ** 2, -1, 1)); jaw_ = jaw_ * (1 - mouth_); hairs_ = step(.50, .66, fine_); k_ = (jaw_ * stubble[1] * (.30 + .60 * hairs_))[..., None]; a_ = a_ * (1 - k_) + srgb_(stubble[0]) * (.55 + .5 * a_.mean(-1, keepdims=True)) * k_; flesh = flesh * (1 - .5 * k_)
        if scar: # a thin pale line down through the brow, on their left
            X_, Y_, Z_ = R3; line_ = np.interp(Z_, [.004, .014, .028], [.0440, .0425, .0385]); k_ = (bell((X_ - line_) / .00125, 1) * step(.003, .006, Z_) * step(.030, .026, Z_) * (Y_ < .05))[..., None]; a_ = a_ * (1 - k_ * .85) + np.clip(mean * np.array([1.22, 1.20, 1.20]), 0, 1) * k_ * .85
        if lips: k_ = step(2.5, -2.5, np.abs(py_ - lips[2]) - 18 * np.clip(1 - ((px_ - 450) / 45) ** 2, -1, 1))[..., None] * lips[1]; lum = a_.mean(-1, keepdims=True); a_ = a_ * (1 - k_) + np.clip(srgb_(lips[0]) * lum / .48, 0, 1) * k_ # lipstick
        if hair: # (its color, how much, the lowest height it grows at from the eyes): dyed where the picture shows hair
            hz_ = np.zeros((1024 * 1024,), np.float32); q_ = spot.v; ay = q_[:, 1] - want[1]; hz_[spot.at] = np.maximum(step(.050, .068, q_[:, 2] - want[2]), step(.030, .050, ay) * step(-.075, -.045, q_[:, 2] - want[2])); hz_ = hz_.reshape(1024, 1024).repeat(2, 0).repeat(2, 1); lum = a_.mean(-1); hk = (hz_ * step(hair[2], hair[2] - .10, lum))[..., None] * hair[1]; a_ = a_ * (1 - hk) + np.clip(srgb_(hair[0]) * (lum / max(.03, float(np.median(lum[hz_ > .9]))))[..., None] ** .9, 0, 1) * hk; flesh = flesh * (1 - hk); s.dye = (srgb_(hair[0]), hair[1])
        a = a.copy()
        if iris is not None: ring = step(17.6, 15.2, np.hypot(px_ - 236.5, py_ - 838.5))[..., None]; l_ = a.mean(-1, keepdims=True); a = a * (1 - ring) + np.clip(l_ * srgb_(iris) * 1.7, 0, 1) * ring
        down_ = step(neck + .060, neck + .012, spot.v[:, 2]); pic_ = np.zeros((1024 * 1024,), np.float32); pic_[spot.at] = down_; pic_ = pic_.reshape(1024, 1024).repeat(2, 0).repeat(2, 1)[..., None] # toward the seam it takes the body's own tone
        if white != 1.: r_ = np.hypot(px_ - 236.5, py_ - 838.5); w_ = (step(60, 52, r_) * step(15, 18, r_))[..., None]; a = a * (1 - w_) + a * np.array([1., .965, .92]) * white * w_ # softer whites
        col = np.clip(a_ * (1 + (s.ratio - 1) * (.15 + .85 * flesh)), 0, 1); m_ = np.array([a_[min(n - 1, int(v * n)), min(n - 1, int(u * n))] for u, v in [l[i].uv[:] for p in s.skin.data.polygons for i in p.loop_indices if neck < at[s.skin.data.loops[i].vertex_index][2] < neck + .05][::3]]); lum_ = a_.mean(-1, keepdims=True) / max(.05, float(np.median(m_.mean(-1)))); col = col * (1 - pic_) + np.clip(np.array(body_tone if body_tone is not None else tone) * lum_ ** .8, 0, 1) * pic_; s.a = a; s.col = col; nrm = pixels(pic('head_normal'), 2048)[..., :3]; s.nrm = nrm; s.dir = d; s.soft_pic = pic('opacity_color')
    def materials(s, rough=.56):
        im = look.picture('photo_head', s.col.astype(np.float32), False); nr = look.picture('photo_relief', s.nrm.astype(np.float32), True); eye = look.picture('photo_eye', s.a[:1024, :1024].astype(np.float32), False)
        m = look.material('Skin_Head', im, nr, rough); e = look.material('Eye', eye, None, .14); t = look.material('Teeth', eye, None, .4)
        for o in s.balls + ([s.teeth] if s.teeth else []): # they keep to the lower left of the picture
            for q in o.data.uv_layers[0].data:
                u_, v_ = q.uv
                if o in s.balls: u_, v_ = 236.5 / 900 + (u_ - 236.5 / 900) / s.iris_size, 61.5 / 900 + (v_ - 61.5 / 900) / s.iris_size # a larger iris shows less white
                q.uv = (u_ * 2, v_ * 2)
        for o, mm in [(s.skin, m)] + [(b, e) for b in s.balls] + ([(s.teeth, t)] if s.teeth else []):
            o.data.materials.clear(); o.data.materials.append(mm)
            for p in o.data.polygons: p.use_smooth = True; p.material_index = 0
        if s.soft and s.soft_pic:
            a = pixels(s.soft_pic, 1024)
            if s.dye: l_ = a[..., :3].mean(-1, keepdims=True); a[..., :3] = a[..., :3] * (1 - s.dye[1]) + np.clip(s.dye[0] * (l_ / max(.03, float(np.median(l_[a[..., 3] > .5])))) ** .9, 0, 1) * s.dye[1]
            h = look.material('HairSoft', look.picture('photo_hair', a[..., :3], False, alpha=a[..., 3]), None, .7, both=True, cut=True); s.soft.data.materials.clear(); s.soft.data.materials.append(h)
            for p in s.soft.data.polygons: p.use_smooth = True; p.material_index = 0
