# Ready-made garments (Style3D, CLO3D; each named in ASSET_CREDITS.md) refitted to our people: the sleeves are raised from hanging to the way her arms are built,
# shoulders, waist and hem come to hers, the cloth is let out only where she needs the room, and its own folds, seams and pictures stay.
import bpy, bmesh, math, os, heapq
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree
import people_look as look
STORE = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'Downloads', 'clothes'); step = look.step

def tree_of(co): k = KDTree(len(co)); [k.insert(c, i) for i, c in enumerate(co)]; k.balance(); return k
def ring_smooth(a, n=1):
    for _ in range(n): a = (np.roll(a, 1, 1) + 2 * a + np.roll(a, -1, 1)) / 4; b = a.copy(); b[1:-1] = (a[:-2] + 2 * a[1:-1] + a[2:]) / 4; a = b
    return a

class Body:
    """Who it is fitted to: her points, triangles, weights and joints in the pose she is built in."""
    def __init__(s, co, tri, W, names, J):
        s.co, s.J, s.tri = np.asarray(co), J, np.asarray(tri); s.tree = BVHTree.FromPolygons([Vector(c) for c in co], [tuple(int(i) for i in t) for t in tri]); arms = [i for i, n in enumerate(names) if any(n.startswith(k) for k in ('upperarm', 'lowerarm', 'hand', 'thumb', 'index', 'middle', 'ring', 'pinky'))]; s.trunk = s.co[(W[:, arms].sum(1) < .35) & ~((np.abs(s.co[:, 0]) > np.interp(s.co[:, 2], [1.20, 1.26], [.30, .150])) & (s.co[:, 2] > 1.20))] # her arms are built raised: what of them starts at the shoulder is not her width
        s.sh, s.wr = np.array(J['upperarm_l'][0]), np.array(J['hand_l'][0]); s.neck = J['neck_01'][0][2]; s.mid = np.array([0., .012])
    def reach(s, Z, A, cling):
        """How far she comes out at each height and angle: the skin itself, or what cloth spanning her hollows would lie on."""
        R = np.zeros((len(Z), len(A)))
        for i, z in enumerate(Z):
            q = s.trunk[np.abs(s.trunk[:, 2] - z) < .010][:, :2] - s.mid
            if len(q) < 6: R[i] = R[i - 1] if i else .05; continue
            a = np.arctan2(q[:, 0], -q[:, 1]); r = np.hypot(*q.T); skin = np.array([r[np.abs((a - b + np.pi) % (2 * np.pi) - np.pi) < .07].max(initial=0) for b in A]); d = np.stack([np.sin(A), -np.cos(A)], 1); span = np.min([(q @ d.T).max(0)[j] / np.maximum(1e-3, np.cos((A - A[j] + np.pi) % (2 * np.pi) - np.pi)) + 9 * (np.cos(A - A[j]) < .15) for j in range(len(A))], 0); skin = np.where(skin > 0, skin, span); R[i] = skin * cling + span * (1 - cling)
        return R

def cloth_of(m):
    """What makes two materials the same cloth: the same picture, or the same plain color."""
    b = next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED').inputs['Base Color']; return ('Button' in m.name, b.links[0].from_node.image.name if b.links and getattr(b.links[0].from_node, 'image', None) else tuple(round(v, 2) for v in b.default_value[:3]))
def load(name, unit, drop=(), least=40, seam=.0009):
    """One mesh of all its parts, welded, right side out, without the parts named in drop."""
    was = set(bpy.data.objects); bpy.ops.import_scene.gltf(filepath=os.path.join(STORE, name, 'model.glb')); got = [o for o in bpy.data.objects if o not in was]; bpy.context.view_layer.update(); bm = bmesh.new(); mats = []
    for o in got:
        if o.type != 'MESH' or not o.data.materials or any(o.data.materials[0].name.startswith(d) for d in drop): continue
        me = o.data.copy(); me.transform(o.matrix_world); me.uv_layers[0].name = 'UVMap'
        while len(me.uv_layers) > 1: me.uv_layers.remove(me.uv_layers[1])
        m = o.data.materials[0]; same = [q for q in mats if cloth_of(q) == cloth_of(m)]; m = same[0] if same else m; mats.append(m) if m not in mats else None; k = len(bm.faces); bm.from_mesh(me); bm.faces.ensure_lookup_table()
        for f in bm.faces[k:]: f.material_index = mats.index(m)
    for o in got: bpy.data.objects.remove(o)
    bmesh.ops.scale(bm, vec=(unit,) * 3, verts=bm.verts[:]); bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=2e-5); tag = bm.verts.layers.int.new('part'); seen, parts = set(), []
    for v0 in bm.verts:
        if v0 in seen: continue
        st, L = [v0], []; seen.add(v0)
        while st:
            v = st.pop(); L.append(v)
            for e in v.link_edges:
                w = e.other_vert(v)
                if w not in seen: seen.add(w); st.append(w)
        parts.append(L)
    gone = [v for L in parts if len(L) < least for v in L]; parts = [L for L in parts if len(L) >= least]
    for i, L in enumerate(parts):
        for v in L: v[tag] = i
    bmesh.ops.delete(bm, geom=gone, context='VERTS'); bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:]); panels(bm); unline(bm, seam); return bm, mats

PANELS = {}
def panels(bm):
    """The pattern pieces it was sewn from: faces whose pictures join. Kept as points with the reach of their piece, to tell a sleeve from a bodice."""
    lab = bm.faces.layers.int.new('panel'); bm.faces.ensure_lookup_table(); bm.faces.index_update(); uv = bm.loops.layers.uv[0]; up = list(range(len(bm.faces)))
    def root(i):
        while up[i] != i: up[i] = up[up[i]]; i = up[i]
        return i
    for e in bm.edges:
        l = e.link_loops
        if len(l) != 2: continue
        a, b = l; same = lambda p, q: (p[uv].uv - q[uv].uv).length < 1e-4
        if a.vert == b.link_loop_next.vert and same(a, b.link_loop_next) and same(a.link_loop_next, b): up[root(a.face.index)] = root(b.face.index)
    by = {}
    for f in bm.faces: by.setdefault(root(f.index), []).append(f)
    P, I, info = [], [], []
    for fs in by.values(): c = np.array([f.calc_center_median()[:] for f in fs]); P.append(c); I += [len(info)] * len(c); [f.__setitem__(lab, len(info)) for f in fs]; info.append((len(fs), c.min(0), c.max(0), c.mean(0)))
    PANELS.update(at=np.concatenate(P), of=np.array(I), info=info, faces=[f for fs in by.values() for f in fs])
def unline(bm, seam):
    """These garments are a face and a lining a hair apart: the lining goes (the cloth is drawn from both sides), and the pieces are sewn to each other where they meet."""
    bm.faces.ensure_lookup_table(); info, of = PANELS['info'], PANELS['of']; cen = (bm.verts and np.mean([v.co[:] for v in bm.verts], 0)); fs = {}
    for f, i in zip(PANELS['faces'], of): fs.setdefault(i, []).append(f)
    out = {}
    for i, L in fs.items():
        n, lo, hi, m = info[i]; ax = cen if abs(m[0]) < .13 else m; out[i] = float(np.mean([(lambda c, q: (c.x - ax[0]) * q.x + (c.y - ax[1]) * q.y)(f.calc_center_median(), f.normal) for f in L]))
    gone, big = set(), [i for i in range(len(info)) if info[i][0] > 120]
    for x, i in enumerate(big):
        for j in big[x + 1:]:
            if i not in gone and j not in gone and np.abs(info[i][1] - info[j][1]).max() < .009 and np.abs(info[i][2] - info[j][2]).max() < .009 and np.abs(info[i][3] - info[j][3]).max() < .022: gone.add(i if out[i] < out[j] else j)
    for i, L in fs.items(): # every piece that stays shows its right side outward
        if gone and i not in gone and out[i] < 0 and len(L) > 120: bmesh.ops.reverse_faces(bm, faces=L)
    keep = np.array([i not in gone for i in of]); dead = [f for f, k in zip(PANELS['faces'], keep) if not k]; bmesh.ops.delete(bm, geom=dead, context='FACES'); bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS'); edge = [v for v in bm.verts if v.is_boundary]; n = len(bm.verts); bmesh.ops.remove_doubles(bm, verts=edge, dist=seam); bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS')
    PANELS.update(at=PANELS['at'][keep], of=of[keep], faces=None); print('[garments] linings taken out', len(gone), '| sewn', n - len(bm.verts), 'points | open edges left', sum(e.is_boundary for e in bm.edges))
def without(bm, rule):
    """Takes pattern pieces off (the sleeves of what is worn under a coat)."""
    lab = bm.faces.layers.int['panel']; bad = {i for i, q in enumerate(PANELS['info']) if rule(*q)}; bmesh.ops.delete(bm, geom=[f for f in bm.faces if f[lab] in bad], context='FACES'); bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS')
def unpale(bm, mats, over=.55):
    """Takes out the pieces whose own picture is pale: a white lining under a dark or bright cloth."""
    lab = bm.faces.layers.int['panel']; uv = bm.loops.layers.uv[0]; pics = {}
    for i, m in enumerate(mats):
        b = next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED').inputs['Base Color']
        if b.links and getattr(b.links[0].from_node, 'image', None): im = b.links[0].from_node.image; w, h = im.size; a = np.empty(w * h * 4, np.float32); im.pixels.foreach_get(a); pics[i] = a.reshape(h, w, 4)[..., :3].min(-1)
    by = {}
    for f in bm.faces:
        if f.material_index in pics and len(by.setdefault(f[lab], [])) < 400: a = pics[f.material_index]; q = f.loops[0][uv].uv; by[f[lab]].append(a[int(q.y * a.shape[0]) % a.shape[0], int(q.x * a.shape[1]) % a.shape[1]])
    bad = {i for i, v in by.items() if v and np.median(v) > over}; bmesh.ops.delete(bm, geom=[f for f in bm.faces if f[lab] in bad], context='FACES'); bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS'); print('[garments] pale linings out:', len(bad))
def is_sleeve(rule):
    ok = {i for i, q in enumerate(PANELS['info']) if rule(*q)}; print('[garments] sleeve pieces', [(PANELS['info'][i][0], PANELS['info'][i][1].round(2).tolist(), PANELS['info'][i][2].round(2).tolist()) for i in ok if PANELS['info'][i][0] > 150]); return np.array([i in ok for i in PANELS['of']])

def slots(bm, mats, rule):
    """Splits it into what is worn where: rule(material name, low corner, high corner) -> slot or None."""
    tag = bm.verts.layers.int['part']; by = {}
    for v in bm.verts: by.setdefault(v[tag], []).append(v)
    to = {}
    for i, L in by.items(): c = np.array([v.co[:] for v in L]); to[i] = rule(mats[L[0].link_faces[0].material_index].name, c.min(0), c.max(0))
    out = {}
    for sl in sorted({x for x in to.values() if x}): b = bm.copy(); t = b.verts.layers.int['part']; bmesh.ops.delete(b, geom=[v for v in b.verts if to[v[t]] != sl], context='VERTS'); out[sl] = b
    return out

SLEEVES = {}
def thin(bm, name, mats, faces, sleeve=None):
    if sleeve: # sleeves keep their own mark through the thinning, as if they were another cloth
        on = {i for i, q in enumerate(PANELS['info']) if sleeve(*q)}; lab = bm.faces.layers.int['panel']; k = len(mats)
        for f in bm.faces: f.material_index += k * (f[lab] in on)
        mats = mats + [m.copy() for m in mats]
    o = thin_(bm, name, mats, faces); b_ = bmesh.new(); b_.from_mesh(o.data)
    for _ in range(3): # flat cloth is left with great triangles, which would cut across a curve: none longer than two fingers
        long = [e for e in b_.edges if e.calc_length() > .026]
        if not long: break
        bmesh.ops.subdivide_edges(b_, edges=long, cuts=1); bmesh.ops.triangulate(b_, faces=[f for f in b_.faces if len(f.verts) > 3])
    b_.to_mesh(o.data); b_.free(); print('[garments]', name, len(o.data.polygons), 'faces')
    if sleeve:
        a, b = np.zeros(len(o.data.vertices), bool), np.zeros(len(o.data.vertices), bool)
        for p in o.data.polygons: (a if p.material_index >= k else b)[list(p.vertices)] = True; p.material_index %= k
        for i in range(k): o.data.materials.pop()
        SLEEVES[name] = (a & ~(a & b), a & b)
    return o
def thin_(bm, name, mats, faces):
    me = bpy.data.meshes.new(name); bm.to_mesh(me); [me.materials.append(m) for m in mats]; o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o); small = np.bincount([p.material_index for p in me.polygons], minlength=len(mats)); btn = [i for i, m in enumerate(mats) if 'Button' in m.name]; n = len(me.polygons); b = sum(small[i] for i in btn)
    for keep_btn in (True, False): # the buttons are as fine as the whole blouse: they are thinned hard and by themselves
        if keep_btn and not b: continue
        g = o.vertex_groups.new(name='g'); vs = {v for p in o.data.polygons if (p.material_index in btn) == keep_btn for v in p.vertices}; g.add(list(map(int, vs)), 1., 'REPLACE'); now = len(o.data.polygons); mine = sum((p.material_index in btn) == keep_btn for p in o.data.polygons); want = min(mine, 60 * max(1, round(mine / 2600)) if keep_btn else faces); m = o.modifiers.new('D', 'DECIMATE'); m.ratio = max(.001, (now - mine + want) / now); m.vertex_group = 'g'; m.vertex_group_factor = 1000.; bpy.context.view_layer.objects.active = o; bpy.ops.object.modifier_apply(modifier='D'); o.vertex_groups.clear()
    return o

def sleeve(co, edges, cuff):
    """How much each point belongs to a sleeve: 1 along it, falling to 0 across the shoulder. Measured along the cloth from the cuff."""
    adj = [[] for _ in co]
    for a, b in edges: w = float(np.linalg.norm(co[a] - co[b])); adj[a].append((b, w)); adj[b].append((a, w))
    d = np.full(len(co), 9.); h = [(0., int(i)) for i in np.nonzero(cuff)[0]]; d[cuff] = 0.
    while h:
        q, i = heapq.heappop(h)
        if q > d[i]: continue
        for j, w in adj[i]:
            if q + w < d[j]: d[j] = q + w; heapq.heappush(h, (q + w, j))
    return d

def fit(o, her, zmap, y=0., arm=None, ease=.006, cling=.5, hug=(), gap=.004, over=None, let=1., even=False, together=0., layers=0., lined=False, legs=None, hang=None, core=.055):
    """zmap: heights on the garment -> heights on her. arm: dict(at=shoulder point on the garment, cuff=height the cuffs are under, long=sleeve length kept). hug: heights (hers) where it is drawn in to her."""
    me = o.data; co = np.empty(len(me.vertices) * 3); me.vertices.foreach_get('co', co); co = co.reshape(-1, 3); E = np.empty(len(me.edges) * 2, int); me.edges.foreach_get('vertices', E); E = E.reshape(-1, 2); zs, zt = np.array(sorted(zmap)).T; a = np.zeros(len(co)); new = co.copy(); new[:, 1] += y; new[:, 2] = np.interp(co[:, 2], zs, zt) + np.where(co[:, 2] < zs[0], co[:, 2] - zs[0], 0) + np.where(co[:, 2] > zs[-1], co[:, 2] - zs[-1], 0)
    if arm: # each sleeve is raised whole; the bodice stays; and the seam between them is set around her shoulder, both easing into it
        slv, rim = SLEEVES[o.name]; slv = slv | rim; hand = np.abs(co[:, 0]) < arm['at'][0] + .10; rim = rim & hand & (co[:, 2] > arm.get('low', 1.2)); k_ = [tree_of(co[q]) for q in (slv, ~slv)] # the armhole: where the two are sewn, or lie edge to edge
        for i in np.nonzero(hand & (co[:, 2] > arm.get('low', 1.2)) & (np.abs(co[:, 0]) > arm['at'][0] - .06))[0]: rim[i] |= k_[1 if slv[i] else 0].find(co[i])[2] < arm.get('touch', .004)
        turned = new.copy()
        for sg in (1, -1):
            S, H = her.sh * [sg, 1, 1], her.wr * [sg, 1, 1]; m = slv & (co[:, 0] * sg > 0); q = co[m]; cuff = arm['cuff'](q, sg); C = (q[cuff].min(0) + q[cuff].max(0)) / 2; G = np.array([arm['at'][0] * sg, C[1], arm['at'][2]]); L = np.linalg.norm(C - G); u = (C - G) / L; v = (H - S) / np.linalg.norm(H - S); long = np.linalg.norm(H - S) * arm.get('long', 1.); al = (q - G) @ u; perp = q - G - al[:, None] * u
            T_ = np.linspace(arm.get('straight', .22), L, 9); mid = np.array([(lambda w_: (perp[w_].min(0) + perp[w_].max(0)) / 2)(np.abs(al - t_) < .04) for t_ in T_]); perp = perp - np.stack([np.interp(al, T_, mid[:, i]) for i in range(3)], 1) # its bend at the elbow taken out
            if os.environ.get('SEE'): print('[garments] SEE side', sg, 'G', G.round(3), 'C', C.round(3), 'L', round(L, 3), 'n', m.sum(), 'cuff', cuff.sum()); [print('[garments] SEE  t %.2f n %d mid' % (t_, (np.abs(al - t_) < .04).sum()), q_.round(3), 'x', q[np.abs(al - t_) < .04][:, 0].min().round(3), q[np.abs(al - t_) < .04][:, 0].max().round(3), 'y', q[np.abs(al - t_) < .04][:, 1].min().round(3), q[np.abs(al - t_) < .04][:, 1].max().round(3)) for t_, q_ in zip(T_, mid)]
            fat = arm.get('fat', .062); r_ = np.linalg.norm(perp, axis=1); perp = perp * (np.where(r_ > fat, fat + (r_ - fat) * arm.get('full', .5), r_) / np.maximum(r_, 1e-6))[:, None]; th = math.atan2(v[2], v[0] * sg) - math.atan2(u[2], u[0] * sg); p = perp + (al * long / L)[:, None] * u; X = p[:, 0] * sg; c, s_ = math.cos(th), math.sin(th); turned[m] = S + np.stack([(X * c - p[:, 2] * s_) * sg, p[:, 1], X * s_ + p[:, 2] * c], 1)
        ds = sleeve(co, E, rim); near = arm.get('soft', .11)
        for sg in (1, -1):
            R_ = np.nonzero(rim & (co[:, 0] * sg > 0))[0]; q = co[R_]; print('[garments] SEE rim', sg, len(q), q.min(0).round(3), q.max(0).round(3), 'z spread', np.histogram(q[:, 2], 8)[0]) if os.environ.get('SEE') else None; o_ = (q.min(0) + q.max(0)) / 2; half_ = np.ptp(q, 0) / 2; phi = np.arctan2((q[:, 1] - o_[1]) / half_[1], (q[:, 2] - o_[2]) / half_[2]); ry, rz, dx, up_ = arm.get('hole', (.066, .068, .012, .0)); S = her.sh * [sg, 1, 1]
            goal = np.stack([S[0] + sg * (dx - .010 * np.cos(phi)), S[1] + ry * np.sin(phi), S[2] + up_ + rz * np.cos(phi)], 1); kr = tree_of(q)
            for part, maps in ((slv, turned), (~slv, new)):
                own = np.nonzero(slv[R_])[0] if maps is turned else np.arange(len(R_)); kr = tree_of(q[own]); D = (goal - maps[R_])[own]; mine = np.nonzero(part & (co[:, 0] * sg > 0) & (ds < near))[0]
                for i in mine: n_ = kr.find_n(co[i], 6); w = np.array([1 / (d + .004) for _, _, d in n_]); maps[i] = maps[i] + (D[[j for _, j, _ in n_]] * w[:, None]).sum(0) / w.sum() * float(step(near, 0, ds[i]))
        new = np.where(slv[:, None], turned, new); a = np.where(slv, 1., 0.)
        for _ in range(arm.get('iron', 6)): # the seam's surroundings laid smooth
            t = np.zeros_like(new); n_ = np.zeros(len(new)); np.add.at(t, E[:, 0], new[E[:, 1]]); np.add.at(t, E[:, 1], new[E[:, 0]]); np.add.at(n_, E.ravel(), 1); new = new + (t / np.maximum(n_, 1)[:, None] - new) * (.5 * step(near * .7, 0, ds))[:, None]
    # let out where she needs the room: the bodice around her trunk, each sleeve around her arm
    def ease_out(at, ang, r, Z, Rb, hugs, let, add=False, core=0.):
        """at, ang, r: along, around and out from the middle, for each point. Gives how much further out each should be."""
        dz = Z[1] - Z[0]; Rg = np.full(Rb.shape, np.nan); iz = np.clip(((at - Z[0]) / dz + .5).astype(int), 0, len(Z) - 1); ia = ((ang + np.pi) / (2 * np.pi) * 72 + .5).astype(int) % 72; order = np.lexsort((r, ia, iz)); key = iz[order] * 72 + ia[order]; first = np.r_[True, key[1:] != key[:-1]]; Rg.reshape(-1)[key[first]] = r[order][first]
        if core: Rg[Rg < core] = np.nan # what lies near the middle (a crotch seam, an underlap) says nothing about the room outside
        for i in range(len(Z)):
            ok = np.nonzero(~np.isnan(Rg[i]))[0]; Rg[i] = np.interp(np.arange(72), np.r_[ok - 72, ok, ok + 72], np.tile(Rg[i][ok], 3)) if len(ok) > 6 else Rb[i]
        f = 1 + np.maximum(0, Rb - np.maximum(Rg, Rb * .25)) if add else Rb / np.maximum(Rg, .012); f = np.where(f > 1, 1 + (f - 1) * let, 1 + (f - 1) * hugs[:, None]); g = np.pad(f, 1, 'wrap'); g[0], g[-1] = g[1], g[-2]; f = np.maximum(f, np.max([np.roll(np.roll(g, i, 0), j, 1)[1:-1, 1:-1] for i in (-1, 0, 1) for j in (-1, 0, 1)], 0) * (f > 1) + f * (f <= 1)); f = ring_smooth(f, 5)
        q = (ang + np.pi) / (2 * np.pi) * 72; fz = np.clip((at - Z[0]) / dz, 0, len(Z) - 1.001); i0, j0 = fz.astype(int), q.astype(int) % 72; u_, v_ = fz - i0, q - q.astype(int); j1 = (j0 + 1) % 72; return (f[i0, j0] * (1 - u_) + f[i0 + 1, j0] * u_) * (1 - v_) + (f[i0, j1] * (1 - u_) + f[i0 + 1, j1] * u_) * v_
    A = np.linspace(-np.pi, np.pi, 73)[:-1]; T = (a < .5) & (new[:, 2] > (legs - .03 if legs else -9)); q = new[T][:, :2] - her.mid; Z = np.arange(new[T][:, 2].min() - .01, new[T][:, 2].max() + .02, .012); hugs = np.zeros(len(Z))
    for lo, hi in hug: hugs = np.maximum(hugs, step(lo - .04, lo, Z) * step(hi + .04, hi, Z))
    room = her.reach(Z, A, cling) + ease; F = np.ones(1)
    if hang: # cloth falls from the fullest place instead of diving in under it
        for i in range(len(Z) - 2, -1, -1):
            if Z[i] > .99: room[i] = np.maximum(room[i], room[i + 1] - hang * (Z[i + 1] - Z[i]))
        room = ring_smooth(room, 3)
    for _ in range(3 if even else 1): # even: the same room added all through, for cloth with deep gathers; otherwise in proportion
        q = new[T][:, :2] - her.mid; r_ = np.hypot(*q.T); F = ease_out(new[T][:, 2], np.arctan2(q[:, 0], -q[:, 1]), r_, Z, room, hugs * 0 if even else hugs, let, even, core); F = 1 + (F - 1) / np.maximum(r_, .03) if even else F; F = 1 + (F - 1) * step(core * .5, core * 1.2, r_); new[T, :2] = her.mid + q * F[:, None]
    if legs: # trousers: each leg around her own, set on its middle and let out evenly
        Zl = np.arange(max(.02, new[:, 2].min() - .01), legs + .03, .012); soft_ = lambda a_: np.convolve(np.pad(a_, 3, 'edge'), np.ones(7) / 7, 'valid')
        for sg in (1, -1):
            hc = her.co[(her.co[:, 0] * sg > .002) & (np.abs(her.co[:, 0]) < .26) & (her.co[:, 2] < legs + .06)]; cen = lambda pts, wide: np.array([(lambda q: (q.min(0) + q.max(0)) / 2 if len(q) > 4 else [np.nan] * 2)(pts[np.abs(pts[:, 2] - z) < wide][:, :2]) for z in Zl]); fill = lambda c: np.stack([soft_(np.interp(Zl, Zl[~np.isnan(c[:, i])], c[:, i][~np.isnan(c[:, i])])) for i in (0, 1)], 1)
            hers = fill(cen(hc[hc[:, 2] > .09], .012)); m = (co[:, 0] * sg > 0) & (new[:, 2] < legs + .02); its = fill(cen(new[m], .02)); at_ = lambda c, z: np.stack([np.interp(z, Zl, c[:, i]) for i in (0, 1)], 1); w = step(legs + .02, legs - .10, new[m][:, 2])[:, None]; z = new[m][:, 2]; p = new[m][:, :2] - at_(its, z) * w - at_(hers, z) * (1 - w)
            hp = hc[:, :2] - at_(hers, hc[:, 2]); ha, hr = np.arctan2(hp[:, 0], -hp[:, 1]), np.hypot(*hp.T); Rl = np.array([[hr[(np.abs(hc[:, 2] - z0) < .012) & (np.abs((ha - b + np.pi) % (2 * np.pi) - np.pi) < .2)].max(initial=0) for b in A] for z0 in Zl]); Rl = np.where(Rl > 0, Rl, np.maximum(Rl.max(1, keepdims=True) * .85, .03)) + ease
            for _ in range(2): r_ = np.hypot(*p.T); f_ = ease_out(z, np.arctan2(p[:, 0], -p[:, 1]), r_, Zl, Rl, np.zeros(len(Zl)), 1., True, .02); p = p * (1 + (f_ - 1) * step(legs + .02, legs - .04, z) / np.maximum(r_, .015))[:, None]
            new[m, :2] = p + at_(hers, z)
    if arm:
        for sg in (1, -1):
            m = slv & (co[:, 0] * sg > 0); S, H = her.sh * [sg, 1, 1], her.wr * [sg, 1, 1]; L = np.linalg.norm(H - S); v = (H - S) / L; e1 = np.array([0, -1., 0]); e2 = np.cross(v, e1); e2 /= np.linalg.norm(e2); e1 = np.cross(e2, v); flat = lambda c: (lambda q: (q @ v, np.arctan2(q @ e2, q @ e1), np.hypot(q @ e2, q @ e1)))(c - S)
            al, an, ra = flat(her.co[(her.co[:, 0] * sg > S[0] * sg - .02) & (np.abs(her.co[:, 2] - S[2]) < .10)]); Zs = np.arange(-.03, L + .05, .012); Ra = np.array([[ra[(np.abs(al - z) < .012) & (np.abs((an - b + np.pi) % (2 * np.pi) - np.pi) < .22)].max(initial=0) for b in A] for z in Zs]); Ra = np.where(Ra > 0, Ra, np.maximum(Ra.max(1, keepdims=True) * .8, .02)); Ra = np.where(Zs[:, None] < .03, np.minimum(Ra, .075), Ra); 
            for _ in range(2): t, n_, r_ = flat(new[m]); Fs = ease_out(t, n_, r_, Zs, Ra + .008, np.zeros(len(Zs)), 1., True); p = new[m] - S; ax = (p @ v)[:, None] * v; new[m] = S + ax + (p - ax) * (1 + (Fs - 1) * step(-.01, .04, t) / np.maximum(r_, .012))[:, None]
        t = np.zeros_like(new)
        for _ in range(8): t[:] = 0; n_ = np.zeros(len(new)); np.add.at(t, E[:, 0], new[E[:, 1]]); np.add.at(t, E[:, 1], new[E[:, 0]]); np.add.at(n_, E.ravel(), 1); new = new + (t / np.maximum(n_, 1)[:, None] - new) * (.5 * step(near * .6, 0, ds))[:, None]
    # cloth that lay together moves together: pieces that only touch at a seam would drift apart otherwise
    for part in ((a < .5), (a >= .5)):
        ix = np.nonzero(part)[0]
        if len(ix) < 9 or not together: continue
        k = tree_of(co[ix]); mv = (new - co)[ix]
        near_ = [k.find_n(co[i], 14) for i in ix]; J_ = np.array([[j for _, j, _ in q] for q in near_]); W_ = np.array([[max(0., 1 - d / together) for _, _, d in q] for q in near_]) + 1e-6; W_ /= W_.sum(1, keepdims=True)
        for _ in range(3): mv = (mv[J_] * W_[..., None]).sum(1)
        new[ix] = co[ix] + mv
    # and nothing of her, or of what is under it, comes through: pushed out as a sheet, so front and lining stay together
    trees = [(her.tree, gap)] + ([(over, .005)] if over is not None else [])
    for _ in range(5):
        push = np.zeros_like(new); need = np.zeros(len(new))
        for tr, gp in trees:
            for i, c in enumerate(new):
                h, n, _, d = tr.find_nearest(c, .06)
                if h is None: continue
                away = (Vector(c) - h).dot(n)
                if away < gp and away > -.06 and gp - away > need[i]: need[i] = gp - away; push[i] = np.array(n) * need[i]
        if need.max() < .0006: break
        k = tree_of(new); hit = np.nonzero(need > 0)[0]; field = np.zeros_like(new); total = np.full(len(new), 1e-9)
        for i in hit:
            for _, j, d in k.find_range(new[i], .016): w = (1 - d / .017); field[j] += push[i] * w; total[j] += w
        soft = field / np.maximum(total, .8)[:, None]; big = np.linalg.norm(soft, axis=1) < need; soft[big] = push[big]; new = new + soft
    print('[garments]', o.name, 'let out up to x%.2f, taken in to x%.2f; still nearer than %.0f mm: %d of %d points' % (F.max(), F.min(), gap * 1000, (need > .001).sum(), len(new))); 
    if arm: # the seam's surroundings pressed once more, then clear of her again
        nf = np.zeros(len(E), int); ek = {tuple(sorted(e)): i for i, e in enumerate(E.tolist())}
        for p_ in me.polygons:
            for k_ in p_.edge_keys: nf[ek[tuple(sorted(k_))]] += 1
        rest_ = np.ones(len(new)); rest_[np.unique(E[nf == 1])] = 0. # an open edge would only shrink away from its other half
        for _ in range(arm.get('press', 14)): t = np.zeros_like(new); n_ = np.zeros(len(new)); np.add.at(t, E[:, 0], new[E[:, 1]]); np.add.at(t, E[:, 1], new[E[:, 0]]); np.add.at(n_, E.ravel(), 1); new = new + (t / np.maximum(n_, 1)[:, None] - new) * (.5 * rest_ * step(.075, .01, ds))[:, None]
        for i in np.nonzero(ds < .08)[0]:
            for tr, gp in trees:
                h, n, _, d = tr.find_nearest(new[i], .06)
                if h is not None and -.045 < (Vector(new[i]) - h).dot(n) < gp: new[i] += np.array(n) * (gp - (Vector(new[i]) - h).dot(n))
    if arm: # edge to edge at the armhole, and layers that lie over each other (a lapel, a pocket, a placket) kept in their order
        S_, B_ = np.nonzero(rim & slv)[0], np.nonzero(rim & ~slv)[0]
        if len(S_) and len(B_):
            ks, kb = tree_of(co[S_]), tree_of(co[B_]); goal_ = {}
            for i in S_: _, j, d = kb.find(co[i]); goal_[i] = (new[i] + new[B_[j]]) / 2 if d < .012 else new[i]
            for i in B_: _, j, d = ks.find(co[i]); goal_[i] = goal_[S_[j]] if d < .012 else new[i]
            for i, q in goal_.items(): new[i] = q
    ek_ = {}
    for p_ in me.polygons:
        for k_ in p_.edge_keys: ek_[tuple(sorted(k_))] = ek_.get(tuple(sorted(k_)), 0) + 1
    B2 = np.array(sorted({v for k_, c_ in ek_.items() if c_ == 1 for v in k_}), int)
    if len(B2) > 4:
        kb2 = tree_of(co[B2]); goal2 = {}
        for i in B2:
            mates = [B2[j] for _, j, d in kb2.find_range(co[i], .0035)]; goal2[i] = np.mean([new[j] for j in mates], 0)
        for i, q in goal2.items():
            if np.linalg.norm(q - new[i]) < .03: new[i] = q
    if layers:
        me.vertices.foreach_set('co', co.ravel()); me.update(); n0 = np.array([v.normal[:] for v in me.vertices]); k = tree_of(co); up = np.zeros(len(co)); mid_ = np.append(her.mid, 0)
        out_ = co * [1, 1, 0] - [0, co[:, 1].mean(), 0]; out_ /= np.maximum(np.linalg.norm(out_, axis=1, keepdims=True), 1e-6)
        for i in np.nonzero(a < .5)[0]:
            near_ = [j for _, j, d in k.find_range(co[i], .010) if a[j] < .5]; h_ = ((co[near_] - co[i]) @ out_[i]); under_ = h_[(h_ < -.0012)]
            if len(under_) > 2: up[i] = layers
        for _ in range(4): up = np.array([up[[j for _, j, _ in k.find_n(c, 7)]].mean() for c in co])
        q = new[:, :2] - her.mid; q = q / np.maximum(np.hypot(*q.T), 1e-6)[:, None]; new[:, :2] += q * up[:, None]
    me.vertices.foreach_set('co', new.ravel()); me.update()
    was = np.linalg.norm(co[E[:, 0]] - co[E[:, 1]], axis=1); now = np.linalg.norm(new[E[:, 0]] - new[E[:, 1]], axis=1); torn = (now > .10) & (now > was * 3.5) & (was < .022) # where a sleeve had only been touching the side it hung against
    if torn.any() and (arm or legs): bm = bmesh.new(); bm.from_mesh(me); bm.edges.ensure_lookup_table(); bmesh.ops.delete(bm, geom=list({f for i in np.nonzero(torn)[0] for f in bm.edges[int(i)].link_faces}), context='FACES'); bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS'); bm.to_mesh(me); bm.free(); print('[garments] threads cut', int(torn.sum()))
    bm = bmesh.new(); bm.from_mesh(me)
    if arm: bmesh.ops.remove_doubles(bm, verts=[v for v in bm.verts if v.is_boundary], dist=.0012); bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=2e-5) # the armhole is sewn where its edges met
    me['right_side'] = len(bm.faces)
    if not lined: # a turned lapel or an open collar shows the cloth's other side: it gets one of its own, facing the other way
        twin = bmesh.ops.duplicate(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:])['geom']; bmesh.ops.reverse_faces(bm, faces=[f for f in twin if isinstance(f, bmesh.types.BMFace)])
    bm.to_mesh(me); bm.free(); return a

def slip(name, her, top, hem, ease, flare, like):
    """A plain underskirt in the gown's own cloth, so a slit never opens onto nothing."""
    Z = np.append(np.arange(hem, top, .02), top); A = np.linspace(-np.pi, np.pi, 73)[:-1]; R = her.reach(Z, A, 0.) + ease
    for i in range(len(Z) - 2, -1, -1): R[i] = np.maximum(R[i], R[i + 1] * (1. if Z[i] < .72 else 0.) - .10 * (Z[i + 1] - Z[i]))
    R = ring_smooth(R, 6) + (np.clip((.70 - Z) / .6, 0, 1) * flare)[:, None]; n = len(A); vs = [(her.mid[0] + math.sin(a) * R[i, j], her.mid[1] - math.cos(a) * R[i, j], z) for i, z in enumerate(Z) for j, a in enumerate(A)]; fs = [(i * n + j, i * n + (j + 1) % n, (i + 1) * n + (j + 1) % n, (i + 1) * n + j) for i in range(len(Z) - 1) for j in range(n)]
    me = bpy.data.meshes.new(name); me.from_pydata(vs, [], fs); [me.materials.append(m) for m in like.data.materials]; big = max(like.data.polygons, key=lambda p: p.area * (p.center.z < .7)); uv = np.mean([like.data.uv_layers[0].data[l].uv[:] for l in big.loop_indices], 0); u = me.uv_layers.new(name='UVMap'); [setattr(q, 'uv', tuple(uv)) for q in u.data]; o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o)
    for p in me.polygons: p.material_index = big.material_index; p.use_smooth = True
    bm = bmesh.new(); bm.from_mesh(me); bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:]); bm.normal_update()
    if np.mean([f.normal.x * f.calc_center_median().x + f.normal.y * (f.calc_center_median().y - her.mid[1]) for f in bm.faces]) < 0: bmesh.ops.reverse_faces(bm, faces=bm.faces[:])
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if not (f.calc_center_median().x > .0 and f.calc_center_median().y < .06)], context='FACES'); bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS') # only behind the slit
    bm.to_mesh(me); bm.free(); return o
def liner(name, her, where, like, by=.0020):
    """A lining cut to her very shape, in the garment's own cloth: where a seam opens in a pose, it is cloth that shows. where: a function of (x, y, z) arrays."""
    c = her.co[her.tri].mean(1); T_ = her.tri[where(*c.T)]; ix = np.unique(T_); to = np.full(len(her.co), -1); to[ix] = np.arange(len(ix)); full = bpy.data.meshes.new('n'); full.from_pydata(her.co.tolist(), [], her.tri.tolist()); nn = np.empty(len(her.co) * 3); full.vertices.foreach_get('normal', nn); nn = nn.reshape(-1, 3); bpy.data.meshes.remove(full)
    me = bpy.data.meshes.new(name); me.from_pydata((her.co[ix] + nn[ix] * by).tolist(), [], to[T_].tolist()); [me.materials.append(m) for m in like.data.materials]; big = max(like.data.polygons, key=lambda p: p.area * (1.02 < p.center.z < 1.3) * (p.normal.y > .5)); uv = np.mean([like.data.uv_layers[0].data[l].uv[:] for l in big.loop_indices], 0); u = me.uv_layers.new(name='UVMap'); [setattr(q, 'uv', tuple(uv)) for q in u.data]
    for p in me.polygons: p.material_index = big.material_index; p.use_smooth = True
    o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o); return o
def join(into, other): bpy.ops.object.select_all(action='DESELECT'); into.select_set(True); other.select_set(True); bpy.context.view_layer.objects.active = into; bpy.ops.object.join(); return into

def pictures(o, stem, folder, tint=None, rough=.86, keep=None):
    """Its materials under our names, with their pictures saved for the game. tint: a function on the color picture."""
    names = {}
    for i, m in enumerate(list(o.data.materials)):
        if not any(p.material_index == i for p in o.data.polygons): continue
        b = next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'); src = lambda k: (lambda i_: i_.links[0].from_node if i_.links else None)(b.inputs[k]); c = src('Base Color'); n = src('Normal'); n = n.inputs['Color'].links[0].from_node if n is not None and n.type == 'NORMAL_MAP' and n.inputs['Color'].links else None
        if c is not None and c.type == 'TEX_IMAGE' and c.image: im = c.image; w, h = im.size; a = np.empty(w * h * 4, np.float32); im.pixels.foreach_get(a); a = a.reshape(h, w, 4)[..., :3]
        else: v = np.array(b.inputs['Base Color'].default_value[:3]); a = np.ones((8, 8, 3), np.float32) * np.where(v < .0031, v * 12.9, 1.055 * np.maximum(v, 1e-6) ** (1 / 2.4) - .055)
        if tint: a = tint(m.name, a)
        nm = '%s_%s' % (stem, 'Button' if 'Button' in m.name else 'Cloth%d' % i); rel = None
        if n is not None and n.image: q = n.image; e = np.empty(q.size[0] * q.size[1] * 4, np.float32); q.pixels.foreach_get(e); rel = look.picture(nm + '_n', e.reshape(q.size[1], q.size[0], 4)[..., :3], True)
        names[i] = look.material(nm, look.picture(nm + '_c', a.astype(np.float32), False), rel, .4 if 'Button' in nm else rough, both=True)
    used = sorted(names); at = {i: j for j, i in enumerate(used)}
    ix = [at[p.material_index] for p in o.data.polygons]; o.data.materials.clear(); [o.data.materials.append(names[i]) for i in used]
    for p, i in zip(o.data.polygons, ix): p.material_index = i; p.use_smooth = True
    return list(o.data.materials)
