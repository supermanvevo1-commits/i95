# The creator's own base body (FemaleBase_Hourglass.fbx, one bare mesh) made into a driver: skeleton, weights, a skin, and three sets of bought clothes (wardrobe.py).
#
#   blender --background --python Tools/blender/build_newdriver.py -- <FemaleBase_Hourglass.fbx> [preview folder]
#       -> Assets/Resources/People/newdriver.fbx and its pictures in Assets/Resources/People/newdriver/
#
# Her proportions are the file's own but for two places the creator asked to take down (2026-12-22): the chest and the hips, each by its REDUCE of volume (the chest twice, 17.5% and 17.5% of what was left),
# measured. Otherwise the mesh is scaled evenly to 1.70 m and nothing is moved but the feet, which stood on tiptoe and are turned flat
# at the ankle. Her sculpted head had shut eyes and no mouth to speak of, so she has a head of her own (people_faces.py: Alexander Antipov's, CC BY 4.0,
# with CliffUnderside's low bun, CC BY 4.0), with eyes, lids and a face that moves, joined at the middle of the neck. The script checks that (it prints the biggest change above the ankles, which must be 0). Bones have the names build_people.py uses, so the
# game's Person.cs drives her too. Pieces: Body_* (the skin in zones, so clothes can hide what they cover) and Set1_* to Set3_* (clothes).
import bpy, bmesh, math, os, sys
import numpy as np
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE); sys.dont_write_bytecode = True
import people_look as look
OUT = os.path.join(HERE, '..', '..', 'Assets', 'Resources', 'People'); PIC = os.path.join(OUT, 'newdriver'); H = 1.70
args = sys.argv[sys.argv.index('--') + 1:]

# ------------------------------------------------------------------------------------------------ her head, made first and kept aside
import people_faces as faces, tempfile
CUT = .020 # how far under the chin the two necks meet
bpy.ops.wm.read_homefile(use_empty=True); TONE = look.srgb('#b98261'); h0 = faces.Head(TONE); hair0 = faces.low_bun(h0, '#2e1c14', '#5a3a28'); lash0 = h0.lashes(); all0 = [o for o in h0.dress(hair0, '#2e1c14', (.108, .130)) if o not in h0.wet] + [lash0, hair0]; HEAD = dict(chin=h0.chin, top=h0.top, mid=h0.mid.copy(), eye=[Vector(c) for c in h0.centre]); SHINE = h0.shine
aside = os.path.join(tempfile.mkdtemp(), 'head.blend'); bpy.data.libraries.write(aside, set(all0), fake_user=True); bpy.ops.wm.read_homefile(use_empty=True)

def points(o): a = np.empty(len(o.data.vertices) * 3); o.data.vertices.foreach_get('co', a); return a.reshape(-1, 3)
def put(o, a): o.data.vertices.foreach_set('co', a.ravel()); o.data.update()
def copy(o, name): c = o.copy(); c.data = o.data.copy(); c.name = c.data.name = name; bpy.context.collection.objects.link(c); return c
def new(name, vs, fs, mat): me = bpy.data.meshes.new(name); me.from_pydata([tuple(v) for v in vs], [], fs); me.materials.append(mat) if mat else None; o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o); return o
def shade(o):
    for p in o.data.polygons: p.use_smooth = True
def edit(o): bm = bmesh.new(); bm.from_mesh(o.data); return bm
def done(o, bm): bm.normal_update(); bm.to_mesh(o.data); bm.free(); o.data.update()
def active(o): bpy.ops.object.select_all(action='DESELECT'); bpy.context.view_layer.objects.active = o; o.select_set(True)
def modify(o, kind, **kw):
    m = o.modifiers.new('m', kind); [setattr(m, k, v) for k, v in kw.items()]; active(o)
    while o.modifiers.find(m.name) > 0: bpy.ops.object.modifier_move_up(modifier=m.name)
    bpy.ops.object.modifier_apply(modifier=m.name)
def tree(o): return BVHTree.FromObject(o, bpy.context.evaluated_depsgraph_get())

# ------------------------------------------------------------------------------------------------ the body, evenly scaled
bpy.ops.import_scene.fbx(filepath=args[0], use_anim=False); body = next(o for o in bpy.data.objects if o.type == 'MESH'); co = np.array([(body.matrix_world @ v.co)[:] for v in body.data.vertices]); lo, hi = co.min(0), co.max(0)
co = (co - [(lo[0] + hi[0]) / 2, 0, lo[2]]) * (H / (hi[2] - lo[2])); co[:, 1] -= np.median(co[np.abs(co[:, 2] - 1.5) < .05][:, 1]); body.matrix_world.identity(); body.name = body.data.name = 'Body'; body.data.materials.clear(); put(body, co); shade(body)
# ------------------------------------------------------------------------------------------------ chest and hips, a measured part smaller
REDUCE = dict(chest=1 - .825 ** 2, hips=.175)
def volume(pts, planes):
    """Litres of her on the kept side of some planes (point, normal pointing at what is cut off)."""
    bm = bmesh.new(); bm.from_mesh(body.data); bm.verts.ensure_lookup_table()
    for v, q in zip(bm.verts, pts): v.co = q
    for at_, n_ in planes: bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=Vector(at_), plane_no=Vector(n_), clear_outer=True); bmesh.ops.holes_fill(bm, edges=[e for e in bm.edges if e.is_boundary], sides=0)
    v_ = abs(bm.calc_volume(signed=True)) * 1000; bm.free(); return v_
CHEST = [((0, -.062, 0), (0, 1, 0)), ((0, 0, 1.36), (0, 0, 1)), ((0, 0, 1.09), (0, 0, -1))]; HIPS = [((0, 0, 1.02), (0, 0, 1)), ((0, 0, .78), (0, 0, -1))]
def smaller_chest(k):
    """Each side draws in toward its root on the ribs, whole, so its shape stays."""
    q = co.copy(); r = np.stack([np.sign(co[:, 0]) * .088, np.full(len(co), -.045), np.full(len(co), 1.245)], 1); w = look.step(-.035, -.095, co[:, 1]) * look.step(1.08, 1.12, co[:, 2]) * look.step(1.40, 1.33, co[:, 2]) * look.step(.27, .23, np.abs(co[:, 0])); w = w * look.step(0, .02, np.abs(co[:, 0])) + w * .0; return q + (r - q) * (k * w)[:, None]
def smaller_hips(k):
    q = co.copy(); w = look.step(.58, .80, co[:, 2]) * look.step(1.10, .99, co[:, 2]) * (np.abs(co[:, 0]) < .30); q[:, 0] -= co[:, 0] * k * w; q[:, 1] -= (co[:, 1] - .015) * k * w; return q
first = co.copy()
for part_, shape_, planes_ in (('chest', smaller_chest, CHEST), ('hips', smaller_hips, HIPS)):
    v0 = volume(co, planes_); a_, b_ = 0., .4
    for _ in range(12): m_ = (a_ + b_) / 2; a_, b_ = (m_, b_) if volume(shape_(m_), planes_) > v0 * (1 - REDUCE[part_]) else (a_, m_)
    new_ = shape_((a_ + b_) / 2); v1 = volume(new_, planes_); print('[newdriver] %s: %.2f to %.2f litres, %.1f%% less' % (part_, v0, v1, 100 * (1 - v1 / v0))); co = new_
bm = bmesh.new(); bm.from_mesh(body.data); bm.verts.ensure_lookup_table()
for v, q in zip(bm.verts, co): v.co = q
soft = [v for v in bm.verts if (np.abs(co[v.index] - first[v.index]).max() > 1e-5)]
for _ in range(2): bmesh.ops.smooth_vert(bm, verts=soft, factor=.25, use_axis_x=True, use_axis_y=True, use_axis_z=True)
bm.to_mesh(body.data); bm.free(); co = points(body); moved_ = np.abs(co - first).max(1); there = ((first[:, 2] > 1.07) & (first[:, 2] < 1.41) & (first[:, 1] < -.03)) | ((first[:, 2] > .57) & (first[:, 2] < 1.11)); print('[newdriver] biggest change anywhere else: %.6f m' % moved_[~there].max())
for n_, z_ in (('bust', 1.22), ('waist', 1.10), ('hips', .84)): print('[newdriver] %s width %.3f to %.3f, depth %.3f to %.3f' % (n_, *[np.ptp(c_[(np.abs(c_[:, 2] - z_) < .012) & (np.abs(c_[:, 0]) < .30)][:, i_]) for i_ in (0, 1) for c_ in (first, co)]))

# ------------------------------------------------------------------------------------------------ one body: the waist and back flow into ribs and hips
SOFTEN = True # the creator's wish (2026-12-23): the same bust and hips, but believable from every side. False gives the shape before.
if SOFTEN:
    before = co.copy(); vb, vh = volume(co, CHEST), volume(co, HIPS); Z_ = np.arange(.90, 1.34, .01); wide_, back_ = [], []
    for z0 in Z_: q = co[(np.abs(co[:, 2] - z0) < .009) & (np.abs(co[:, 0]) < .215) & (co[:, 1] > -.045)]; wide_.append(np.abs(q[:, 0]).max()); back_.append(q[np.abs(q[:, 0]) < .09][:, 1].max())
    fair = lambda a: np.convolve(np.pad(a, 2, 'edge'), np.ones(5) / 5, 'valid'); wide_, back_ = fair(np.array(wide_)), fair(np.array(back_))
    want_w = np.interp(Z_, [.97, 1.00, 1.03, 1.06, 1.09, 1.12, 1.15, 1.18, 1.21, 1.24, 1.27], [.182, .1705, .1575, .1430, .1280, .1160, .1105, .1135, .1245, .1365, .1430]); want_b = np.interp(Z_, [.94, .97, 1.00, 1.03, 1.06, 1.09, 1.12, 1.15, 1.18, 1.21, 1.24, 1.27], [.152, .1495, .1420, .1290, .1110, .0890, .0690, .0560, .0520, .0545, .0600, .0670]); want_w, want_b = fair(want_w), fair(want_b)
    x, y, z = co.T; band = look.step(.955, .985, z) * look.step(1.285, 1.255, z) * (np.abs(x) < .215); breast = look.step(-.050, -.090, y) * look.step(1.10, 1.135, z); fx = np.maximum(1., np.interp(z, Z_, want_w) / np.interp(z, Z_, wide_)); side = band * (1 - breast * .85); front_ = -.120; fb = np.maximum(1., (np.interp(z, Z_, want_b) - front_) / np.maximum(.02, np.interp(z, Z_, back_) - front_))
    co = co.copy(); co[:, 0] = x * (1 + (fx - 1) * side); co[:, 1] = np.where(y > front_, front_ + (y - front_) * (1 + (fb - 1) * side), y)
    # The bust hangs from the chest rather than standing off it: a little lower at its fullest, its upper slope longer, its edges running into the ribs.
    hang = look.step(-.060, -.130, first[:, 1]) * look.step(1.08, 1.14, first[:, 2]) * look.step(1.40, 1.30, first[:, 2]) * (np.abs(first[:, 0]) < .25); co[:, 2] -= .011 * hang; rim_ = look.step(.0, .25, hang) * look.step(1., .55, hang) + look.step(1.27, 1.31, z) * look.step(1.40, 1.36, z) * look.step(-.02, -.05, y) * (np.abs(x) < .20) + band * .5; bm = bmesh.new(); bm.from_mesh(body.data); bm.verts.ensure_lookup_table()
    for v, q in zip(bm.verts, co): v.co = q
    ring_ = [[e.other_vert(v).index for e in v.link_edges] for v in bm.verts]; bm.free(); act = np.nonzero(rim_ > .02)[0]
    for _ in range(26):
        to = np.array([co[ring_[i]].mean(0) for i in act]); co[act] += (to - co[act]) * (.5 * np.clip(rim_[act], 0, 1))[:, None]
    a_, b_ = -.25, .25 # and the same bust to the last tenth of a litre
    for _ in range(14): m_ = (a_ + b_) / 2; a_, b_ = (m_, b_) if volume(smaller_chest(m_), CHEST) > vb else (a_, m_)
    co = smaller_chest((a_ + b_) / 2); put(body, co); at_ = lambda c_, z0: c_[(np.abs(c_[:, 2] - z0) < .010) & (np.abs(c_[:, 0]) < .215) & (c_[:, 1] > -.045)]
    print('[newdriver] softened: bust %.2f to %.2f litres, hips %.2f to %.2f; waist width %.3f to %.3f; hollow of the back %.3f to %.3f deep; biggest move below the hips %.6f, above the collarbones %.6f' % (vb, volume(co, CHEST), vh, volume(co, HIPS), min(2 * np.abs(at_(before, q)[:, 0]).max() for q in np.arange(1.06, 1.2, .01)), min(2 * np.abs(at_(co, q)[:, 0]).max() for q in np.arange(1.06, 1.2, .01)), np.ptp([at_(before, q)[:, 1].max() for q in np.arange(.92, 1.2, .02)]), np.ptp([at_(co, q)[:, 1].max() for q in np.arange(.92, 1.2, .02)]), np.abs(co - before)[before[:, 2] < .95].max(), np.abs(co - before)[before[:, 2] > 1.41].max()))

# ------------------------------------------------------------------------------------------------ legs without the show of muscle
LEGS = True # (2026-12-23) the calves stood as wide as the lower thigh and 5 cm behind the knee: now they taper, under the hips as before. False gives the old ones.
if LEGS:
    before = co.copy(); zt = np.array([.18, .22, .26, .30, .34, .38, .42, .46, .50, .54, .58, .62, .66, .70]); W_ = np.array([.063, .070, .078, .087, .096, .103, .107, .110, .115, .125, .138, .153, .172, .190]); D_ = np.array([.070, .076, .084, .093, .103, .111, .115, .119, .126, .137, .150, .165, .184, .203]); X_ = np.array([.121, .1195, .118, .1165, .115, .1135, .112, .1105, .109, .108, .1075, .1075, .1085, .110]); Y_ = np.array([.021, .023, .025, .026, .026, .025, .023, .019, .014, .008, .003, -.001, -.003, -.003])
    zz = np.arange(.14, .76, .01); prof = []
    for z0 in zz: q = co[(np.abs(co[:, 2] - z0) < .008) & (co[:, 0] > 0) & (co[:, 0] < .26)]; prof.append(((q[:, 0].min() + q[:, 0].max()) / 2, np.ptp(q[:, 0]), (q[:, 1].min() + q[:, 1].max()) / 2, np.ptp(q[:, 1])))
    prof = np.array(prof); prof = np.stack([np.convolve(np.pad(a, 2, 'edge'), np.ones(5) / 5, 'valid') for a in prof.T], 1); x, y, z = co.T; sg = np.sign(x); now = [np.interp(z, zz, prof[:, i]) for i in range(4)]; m = look.step(.16, .22, z) * look.step(.735, .64, z) * (np.abs(x) < .26); nx = np.interp(z, zt, X_) + (np.abs(x) - now[0]) * np.interp(z, zt, W_) / now[1]; ny = np.interp(z, zt, Y_) + (y - now[2]) * np.interp(z, zt, D_) / now[3]
    co = co.copy(); co[:, 0] = np.where(m > 0, sg * (np.abs(x) * (1 - m) + nx * m), x); co[:, 1] = y * (1 - m) + ny * m; bm = bmesh.new(); bm.from_mesh(body.data); bm.verts.ensure_lookup_table(); act = np.nonzero(m > .02)[0]; ring_ = {i: [e.other_vert(bm.verts[i]).index for e in bm.verts[i].link_edges] for i in act}; bm.free()
    for _ in range(40): to = np.array([co[ring_[i]].mean(0) for i in act]); co[act] += (to - co[act]) * (.5 * m[act])[:, None] # and the cut of the muscles is smoothed out of the skin
    put(body, co); calf = lambda c_, z0: np.ptp(c_[(np.abs(c_[:, 2] - z0) < .008) & (c_[:, 0] > 0) & (c_[:, 0] < .26)][:, 0]); print('[newdriver] legs: calf %.3f to %.3f wide, knee %.3f to %.3f; hips %.2f litres; biggest move above the thigh %.6f' % (calf(before, .42), calf(co, .42), calf(before, .50), calf(co, .50), volume(co, HIPS), np.abs(co - before)[before[:, 2] > .74].max()))

# ------------------------------------------------------------------------------------------------ a soft, full figure
FULL = True # the creator's wish (2026-12-24): narrower, sloping shoulders, no muscle in the hips and legs, weight carried naturally. False gives the one before.
LESS = .62 # her bust: 30% off, then again (the creator, twice on 2026-12-24)
LIFT = .030 # held up and a little together, as by a good bra, at the same size (the creator, 2026-12-25). 0 gives the shape before.
LONG = .15 # measured against real women at the wheel, her arms were a sixth too short
IN, FALL = (.007, .012) if FULL else (0., 0.) # how far each shoulder comes in and down
if FULL:
    before = co.copy(); bm = bmesh.new(); bm.from_mesh(body.data); bm.verts.ensure_lookup_table(); ring_ = [[e.other_vert(v).index for e in v.link_edges] for v in bm.verts]; bm.free(); x, y, z = co.T; ax = np.abs(x)
    soft_ = look.step(.42, .54, z) * look.step(1.12, 1.04, z) * (ax < .30) + look.step(1.30, 1.36, z) * look.step(.05, .10, ax) * look.step(.42, .34, ax) * .7; act = np.nonzero(soft_ > .02)[0]; co = co.copy() # first the cut of the muscles goes out of thighs, hips and shoulders
    for _ in range(60): to = np.array([co[ring_[i]].mean(0) for i in act]); co[act] += (to - co[act]) * (.5 * np.clip(soft_[act], 0, 1))[:, None]
    fair = lambda a: np.convolve(np.pad(a, 2, 'edge'), np.ones(5) / 5, 'valid'); Zf = np.arange(.46, 1.36, .01); hw, fr, bk = [], [], []
    for z0 in Zf: q = co[(np.abs(co[:, 2] - z0) < .009) & (np.abs(co[:, 0]) < .225) & ((co[:, 1] > -.045) | (z0 < 1.09))]; hw.append(np.abs(q[:, 0]).max()); fr.append(q[:, 1].min()); bk.append(q[:, 1].max())
    hw, fr, bk = fair(np.array(hw)), fair(np.array(fr)), fair(np.array(bk)); at_ = lambda t, v: fair(np.interp(Zf, t, v))
    want_w = at_([.50, .54, .58, .62, .66, .70, .74, .78, .82, .86, .90, .94, .98, 1.02, 1.06, 1.10, 1.14, 1.18, 1.22, 1.26, 1.30], [.158, .160, .164, .169, .175, .181, .187, .192, .196, .198, .197, .192, .184, .173, .160, .149, .142, .140, .142, .146, .148])
    want_f = at_([.50, .54, .58, .62, .66, .70, .74, .78, .82, .86, .90, .94, .98, 1.02, 1.06, 1.09], [-.040, -.053, -.064, -.073, -.081, -.088, -.094, -.098, -.100, -.101, -.103, -.107, -.112, -.116, -.117, -.116]); want_b = at_([.50, .54, .58, .62, .66, .70, .74, .78, .82, .86, .90, .94, .98, 1.02, 1.06, 1.10, 1.14, 1.18, 1.22, 1.26], [.071, .069, .071, .076, .082, .088, .093, .100, .113, .128, .137, .138, .130, .116, .099, .083, .071, .064, .062, .066])
    x, y, z = co.T; ax = np.abs(x); trunk_ = look.step(.48, .54, z) * look.step(1.33, 1.27, z) * look.step(.245, .215, ax * (z > 1.2) + .1 * (z <= 1.2)); breast = look.step(-.050, -.090, y) * look.step(1.085, 1.12, z); m_ = trunk_ * (1 - breast * .9)
    co[:, 0] = x * (1 + (np.interp(z, Zf, want_w / hw) - 1) * m_); mid_f = look.step(1.10, 1.05, z); gy = np.where(y < 0, 1 + (np.interp(z, Zf, want_f / fr) - 1) * mid_f, np.interp(z, Zf, want_b / bk)); co[:, 1] = y * (1 + (gy - 1) * m_)
    # shoulders: in, and sloping down from the neck; the upper arm a little rounder
    x, y, z = co.T; ax = np.abs(x); high = look.step(1.20, 1.30, z) * (1 - look.step(-.06, -.10, y)); arm_ = look.step(.075, .165, ax) * np.where(ax > .215, 1., high); r_ = look.step(.17, .22, ax) * look.step(.40, .31, ax) * (z > 1.3); c_z, c_y = 1.390, .012; r_ = np.interp(ax, [.165, .215, .30, .36, .42, .50, .545, .585], [0., .27, .27, .17, .12, .09, .06, 0.]) * (z > 1.3); co[:, 2] = np.where(r_ > 0, c_z + (z - c_z) * (1 + r_), z); co[:, 1] = np.where(r_ > 0, c_y + (y - c_y) * (1 + r_), y); # arms that belong to the rest of her
    co[:, 0] = np.sign(x) * (ax + np.clip(ax - .175, 0, .391) * LONG) - np.sign(x) * IN * arm_; co[:, 2] -= FALL * arm_
    seam_ = look.step(1.04, 1.10, co[:, 2]) * look.step(1.40, 1.33, co[:, 2]) * look.step(.10, .13, np.abs(co[:, 0])) * look.step(.235, .20, np.abs(co[:, 0])) + .6 * look.step(.80, .86, co[:, 2]) * look.step(1.16, 1.10, co[:, 2]) * (np.abs(co[:, 0]) < .3); act = np.nonzero(seam_ > .02)[0]
    for _ in range(16): to = np.array([co[ring_[i]].mean(0) for i in act]); co[act] += (to - co[act]) * (.5 * np.clip(seam_[act], 0, 1))[:, None]
    put(body, co); vb = volume(co, CHEST); a_, b_ = 0., .6 # and her bust smaller again (LESS)
    for _ in range(14): m_ = (a_ + b_) / 2; a_, b_ = (m_, b_) if volume(smaller_chest(m_), CHEST) > vb * (1 - LESS) else (a_, m_)
    co = smaller_chest((a_ + b_) / 2); near_ = look.step(1.06, 1.10, co[:, 2]) * look.step(1.40, 1.34, co[:, 2]) * look.step(-.03, -.06, co[:, 1]) * (np.abs(co[:, 0]) < .21) * .35; act = np.nonzero(near_ > .02)[0]
    for _ in range(10): to = np.array([co[ring_[i]].mean(0) for i in act]); co[act] += (to - co[act]) * (.5 * near_[act])[:, None]
    print('[newdriver] bust %.2f to %.2f litres' % (vb, volume(co, CHEST)))
    if LIFT:
        size_ = volume(co, CHEST); x, y, z = co.T.copy(); ax = np.abs(x); fore = look.step(-.055, -.125, y) * look.step(1.07, 1.13, z) * look.step(1.40, 1.31, z) * look.step(.225, .165, ax); co = co.copy(); co[:, 2] += LIFT * fore; co[:, 0] -= np.sign(x) * .010 * fore * look.step(.03, .09, ax); co[:, 1] -= .006 * look.step(1.20, 1.28, z) * look.step(1.38, 1.32, z) * look.step(-.04, -.08, y) * look.step(.18, .13, ax)
        near_ = look.step(1.05, 1.09, co[:, 2]) * look.step(1.41, 1.36, co[:, 2]) * look.step(-.03, -.06, co[:, 1]) * (np.abs(co[:, 0]) < .22) * .5; act = np.nonzero(near_ > .02)[0]
        for _ in range(14): to = np.array([co[ring_[i]].mean(0) for i in act]); co[act] += (to - co[act]) * (.5 * near_[act])[:, None]
        a_, b_ = -.3, .3
        for _ in range(14): m_ = (a_ + b_) / 2; a_, b_ = (m_, b_) if volume(smaller_chest(m_), CHEST) > size_ else (a_, m_)
        co = smaller_chest((a_ + b_) / 2)
        for _ in range(3): # and the two sides meet in a soft fold, as they do when they are held up (the creator, 2026-12-25)
            x, y, z = co.T.copy(); ax = np.abs(x); up_ = look.step(1.13, 1.17, z) * look.step(1.345, 1.280, z) * look.step(-.045, -.075, y); co = co.copy(); co[:, 0] -= np.sign(x) * .0028 * up_ * look.step(.004, .016, ax) * look.step(.075, .040, ax); co[:, 1] += .0050 * up_ * np.exp(-(ax / .0085) ** 2); co[:, 1] -= .0016 * up_ * np.exp(-((ax - .034) / .020) ** 2)
        top_ = lambda c_: (lambda q: q[q[:, 1].argmin(), 2])(c_[(np.abs(c_[:, 0]) < .16) & (c_[:, 2] > 1.1) & (c_[:, 2] < 1.35)]); print('[newdriver] lifted: fullest at %.3f to %.3f m, %.2f to %.2f litres' % (z[np.where((ax < .16) & (z > 1.1) & (z < 1.35), y, 9).argmin()], top_(co), size_, volume(co, CHEST)))
    put(body, co); wd = lambda c_, z0: 2 * np.abs(c_[(np.abs(c_[:, 2] - z0) < .010) & (np.abs(c_[:, 0]) < .225) & ((c_[:, 1] > -.045) | (z0 < 1.09))][:, 0]).max(); print('[newdriver] fuller: waist %.3f to %.3f wide, hips %.3f to %.3f, mid thighs %.3f to %.3f, bust %.2f to %.2f litres, shoulders %.0f mm narrower' % (min(wd(before, q) for q in np.arange(1.06, 1.2, .01)), min(wd(co, q) for q in np.arange(1.06, 1.2, .01)), max(wd(before, q) for q in np.arange(.74, .96, .02)), max(wd(co, q) for q in np.arange(.74, .96, .02)), wd(before, .62), wd(co, .62), volume(before, CHEST), volume(co, CHEST), IN * 2000))

# Her head goes where the sculpted one was: the same crown, the same height of face.
fit = (H - 1.478) / (HEAD['top'] - HEAD['chin']); seat = lambda q: Vector((q[0] * fit, (q[1] - HEAD['mid'].y) * fit + .008, (q[2] - HEAD['top']) * fit + H)); print('[newdriver] head scaled by %.3f' % fit)
def middle(x, y, r=.008): m = np.hypot(np.abs(co[:, 0]) - x, co[:, 1] - y) < r; m &= co[:, 2] > 1.2; q = co[m][:, 2]; return (q.min() + q.max()) / 2
J = dict(pelvis=(0, .020, .960), spine_01=(0, .018, 1.045), spine_02=(0, .010, 1.140), spine_03=(0, .012, 1.250), neck_01=(0, .024, 1.425), head=(0, .016, 1.500), top=(0, .010, 1.690))
S = dict(clavicle=(.022, .010, 1.405), upperarm=(.165, .014, 1.393), lowerarm=(.362, .014, 1.387), hand=(.566, .010, 1.390), thigh=(.104, .022, .945), calf=(.109, .016, .515), foot=(.126, .028, .135), ball=(.132, -.066, .024), toe=(.136, -.115, .014), eye=tuple(seat(HEAD['eye'][0])))
reach_out = lambda q: q + min(max(q - .175, 0.), .391) * (LONG if FULL else 0.)
for k_ in ('lowerarm', 'hand'): S[k_] = (reach_out(S[k_][0]), *S[k_][1:])
for f, a, b in (('index', (.628, -.014), (.712, -.0225)), ('middle', (.632, .004), (.7234, .0016)), ('ring', (.632, .023), (.721, .022)), ('pinky', (.630, .040), (.696, .040)), ('thumb', (.585, -.0195), (.641, -.0567))):
    for i, t in enumerate((0, .45, .74, .985) if f != 'thumb' else (0, .40, .70, .985)): q = [a[k] + (b[k] - a[k]) * t for k in (0, 1)]; q[0] = reach_out(q[0]); S['%s_%s' % (f, i + 1 if i < 3 else 'tip')] = (*q, middle(q[0] - IN, q[1], .008 if i else .012))

if FULL:
    for k_ in [k for k in S if k not in ('clavicle', 'thigh', 'calf', 'foot', 'ball', 'toe', 'eye')]: S[k_] = (S[k_][0] - IN, S[k_][1], S[k_][2] - (FALL if k_ in ('upperarm', 'lowerarm', 'hand') else 0.))
# ------------------------------------------------------------------------------------------------ skeleton and weights
arm = bpy.data.armatures.new('Rig'); rig = bpy.data.objects.new('Rig', arm); bpy.context.collection.objects.link(rig); active(rig); bpy.ops.object.mode_set(mode='EDIT'); E = arm.edit_bones
def bone(n, a, b, up=None, deform=True): e = E.new(n); e.head, e.tail = Vector(a), Vector(b); e.parent = E[up] if up else None; e.use_deform = deform
chain = ['pelvis', 'spine_01', 'spine_02', 'spine_03', 'neck_01', 'head', 'top']
for a, b, up in zip(chain, chain[1:], [None] + chain): bone(a, J[a], J[b], up)
for q, s in (('_l', 1), ('_r', -1)):
    P = lambda n: (S[n][0] * s, S[n][1], S[n][2])
    for a, b, up in (('clavicle', 'upperarm', 'spine_03'), ('upperarm', 'lowerarm', 'clavicle_'), ('lowerarm', 'hand', 'upperarm_'), ('hand', 'middle_1', 'lowerarm_'), ('thigh', 'calf', 'pelvis'), ('calf', 'foot', 'thigh_'), ('foot', 'ball', 'calf_'), ('ball', 'toe', 'foot_')): bone(a + q, P(a), P(b), up[:-1] + q if up[-1] == '_' else up)
    for f in ('thumb', 'index', 'middle', 'ring', 'pinky'):
        for i in (1, 2, 3): bone('%s_0%d%s' % (f, i, q), P('%s_%d' % (f, i)), P('%s_%s' % (f, i + 1 if i < 3 else 'tip')), 'hand' + q if i == 1 else '%s_0%d%s' % (f, i - 1, q))
    e = P('eye'); bone('eye' + q, e, (e[0], e[1] - .03, e[2]), 'head')
bpy.ops.object.mode_set(mode='OBJECT'); active(body); rig.select_set(True); bpy.context.view_layer.objects.active = rig; bpy.ops.object.parent_set(type='ARMATURE_AUTO')
names = [b.name for b in arm.bones]; old = {g.index: g.name for g in body.vertex_groups}; W = np.zeros((len(co), len(names)))
for v in body.data.vertices:
    for g in v.groups:
        if not old[g.group].startswith('eye_'): W[v.index, names.index(old[g.group])] = g.weight
ix = {n: i for i, n in enumerate(names)}; bare = int((W.sum(1) < .01).sum())
# The chest is carried by the ribs, not by the arms; the head is one piece.
x, y, z = co.T; chest = look.step(-.02, -.07, y) * look.step(1.08, 1.13, z) * look.step(1.40, 1.36, z) * look.step(.235, .195, np.abs(x)); W *= (1 - chest)[:, None]; W[:, ix['spine_03']] += chest * .85; W[:, ix['spine_02']] += chest * .15
hd = look.step(1.475, 1.505, z) * look.step(.16, .13, np.abs(x)); W *= (1 - hd)[:, None]; W[:, ix['head']] += hd
W /= np.maximum(W.sum(1, keepdims=True), 1e-9); k4 = np.sort(W, 1)[:, -4][:, None]; W = np.where(W >= k4, W, 0); W /= W.sum(1, keepdims=True)
def weights(o, w):
    o.vertex_groups.clear(); G = [o.vertex_groups.new(name=n) for n in names]
    for i, j in zip(*np.nonzero(w > .004)): G[j].add([int(i)], float(w[i, j]), 'REPLACE')
    for m in list(o.modifiers): o.modifiers.remove(m)
    o.parent = rig; o.matrix_parent_inverse = Matrix(); o.modifiers.new('Armature', 'ARMATURE').object = rig

# ------------------------------------------------------------------------------------------------ feet flat, as a pose made permanent
tilt = math.radians(39); flat = co.copy(); joints = {b.name: [np.array(b.head_local), np.array(b.tail_local)] for b in arm.bones}
for q, s in (('_l', 1), ('_r', -1)):
    a, b = joints['foot' + q][0], joints['ball' + q][0]; Rf = np.array(Matrix.Rotation(-tilt, 3, 'X')); turn = lambda p: (p - a) @ Rf.T + a
    wf, wb = W[:, ix['foot' + q]][:, None], W[:, ix['ball' + q]][:, None]; b2 = turn(b); flat += wf * (turn(co) - co) + wb * (co - b + b2 - co); joints['foot' + q][1] = joints['ball' + q][0] = b2; joints['ball' + q][1] = joints['ball' + q][1] - b + b2
down = flat[:, 2].min(); above = co[:, 2] > .30; print('[newdriver] biggest change above the ankles: %.6f m' % np.abs(flat - co)[above].max(), '| unweighted points:', bare, '| height', round(H - down, 3)); flat[:, 2] -= down; co = flat; put(body, co); x, y, z = co.T
active(rig); bpy.ops.object.mode_set(mode='EDIT')
for n, (a, b) in joints.items(): E = arm.edit_bones[n]; E.head, E.tail = Vector(a) - Vector((0, 0, down)), Vector(b) - Vector((0, 0, down))
bpy.ops.object.mode_set(mode='OBJECT'); weights(body, W)

class Her:
    """What people_look.py needs to know about a person."""
    id = 'newdriver'; k = 1.05; J = {b.name: (b.head_local.copy(), b.tail_local.copy()) for b in arm.bones}; neck_z = float(arm.bones['neck_01'].head_local.z); p = {}
    def along(s, c, q):
        sh, el, wr = [np.array(s.J[n + q][0]) for n in ('upperarm_', 'lowerarm_', 'hand_')]; a, b = el - sh, wr - el; la, lb = np.linalg.norm(a), np.linalg.norm(b); ta = ((c - sh) @ a) / la; tb = ((c - el) @ b) / lb; return np.where(tb > 0, la + tb, np.minimum(ta, la)) / (la + lb)
s = Her(); skin_tree = tree(body); kd = KDTree(len(co)); [kd.insert(c, i) for i, c in enumerate(co)]; kd.balance()
def follow(o, near=6, even=0):
    w = np.zeros((len(o.data.vertices), len(names)))
    for i, v in enumerate(o.data.vertices):
        for _, j, d in kd.find_n(v.co, near): w[i] += W[j] / (d + .004)
    w /= w.sum(1, keepdims=True)
    if even: # pieces that only lie against each other at a seam must follow the same bones, or it opens when she moves
        at_ = points(o); k_ = KDTree(len(at_)); [k_.insert(c, i) for i, c in enumerate(at_)]; k_.balance(); J_ = np.array([[j for _, j, _ in k_.find_n(c, 16)] for c in at_])
        for _ in range(4): w = w[J_].mean(1)
        round_ = np.nonzero((np.abs(at_[:, 0]) > .085) & (np.abs(at_[:, 0]) < .25) & (at_[:, 2] > 1.10))[0] # around the shoulder the bend is spread over a hand's breadth, so the cloth rolls with the arm instead of creasing at a line
        if len(round_): far_ = [[j for _, j, _ in k_.find_range(at_[i], .034)][::max(1, len(k_.find_range(at_[i], .034)) // 40)] for i in round_]; fade_ = look.step(.085, .115, np.abs(at_[round_][:, 0])) * look.step(.25, .215, np.abs(at_[round_][:, 0])) * look.step(1.10, 1.14, at_[round_][:, 2])
        for _ in range(3 if len(round_) else 0): m_ = np.array([w[q].mean(0) for q in far_]); w[round_] += (m_ - w[round_]) * fade_[:, None]
    E_ = np.array([e.vertices[:] for e in o.data.edges]); n_ = np.bincount(E_.ravel(), minlength=len(w))[:, None]
    for _ in range(even): # cloth moves as one sheet: each point leans on its neighbours' weights
        t = np.zeros_like(w); np.add.at(t, E_[:, 0], w[E_[:, 1]]); np.add.at(t, E_[:, 1], w[E_[:, 0]]); w = w * .4 + t / np.maximum(n_, 1) * .6
    weights(o, w / w.sum(1, keepdims=True))

# ------------------------------------------------------------------------------------------------ skin
def uvs(o): active(o); bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.smart_project(angle_limit=1.2, island_margin=.004); bpy.ops.object.mode_set(mode='OBJECT')
uvs(body); nr = np.empty(len(co) * 3); body.data.vertices.foreach_get('normal', nr); at = look.Atlas(body.data, np.concatenate([co, nr.reshape(-1, 3)], 1).astype(np.float32), np.ones(len(body.data.polygons), bool), 2048); V = at.v; X, Y, Z = V[:, :3].T; tone = look.srgb('#b98261'); n1, n2, n3, fine = look.noise3(V, 26), look.noise3(V, 80), look.noise3(V, 260), look.noise3(V, 900)
c = tone * (1 + .04 * n1 + .03 * n2 + .025 * n3 + .02 * fine)[:, None]; red = tone * np.array([1.06, .74, .68]); mix = lambda c, q, a: c * (1 - np.clip(a, 0, 1)[:, None]) + q * np.clip(a, 0, 1)[:, None]; hz = 1.567 - down; face = look.step(-.02, -.05, Y)
c = mix(c, red, .30 * look.step(.60, .66, np.abs(X)) * look.step(1.2, 1.3, Z))
low = (Z < .97) | (np.abs(X) < .24) & (Z < 1.385 - down); fold = look.step(1.13, 1.18, Z + down) * look.step(1.352, 1.268, Z + down) * look.step(-.03, -.06, Y); c = c * (1 - fold * (.40 * np.exp(-(X / .0026) ** 2) + .20 * np.exp(-(X / .0095) ** 2) + .07 * np.exp(-(X / .030) ** 2)))[:, None] * np.array([1., 1., 1.]) + fold[:, None] * np.exp(-(X / .012) ** 2)[:, None] * np.array([.020, .0, .0]) # its shade, a little warm
cloth = look.step(.0, .01, np.minimum(Z - (.70), np.where(np.abs(X) < .215, 1.272 - down - Z, -1.))) # a plain sports layer is part of the skin's own picture, so no set of clothes can leave her undressed
c = mix(c, look.srgb('#a57a5d') * (1 + .06 * fine)[:, None], cloth); relief = .00004 * fine + .00003 * n3; os.makedirs(PIC, exist_ok=True)
pictures = {}
def keepsake(m, name):
    """Saves a material's pictures as files for Unity."""
    for nd in m.node_tree.nodes:
        if nd.type == 'TEX_IMAGE': im = nd.image; kind = 'n' if im.colorspace_settings.name == 'Non-Color' else 'c'; path = os.path.join(PIC, name + '_' + kind + '.png'); im.filepath_raw = path; im.file_format = 'PNG'; im.save()
os.makedirs(PIC, exist_ok=True); im_ = look.picture('nd_shine', np.zeros((*SHINE.shape, 3)), True, alpha=SHINE); im_.filepath_raw = os.path.join(PIC, 'ND_Head_s.png'); im_.file_format = 'PNG'; im_.save()
skinmat = look.material('ND_Skin', at.color('nd_skin', c, tone), at.relief('nd_skinrelief', relief), .55); body.data.materials.append(skinmat); keepsake(skinmat, 'ND_Skin')

if os.environ.get('ND_STAGE'): np.savez(os.environ['ND_STAGE'], co=co, tri=np.array([[q.vertices[0], q.vertices[i], q.vertices[i + 1]] for q in body.data.polygons for i in range(1, len(q.vertices) - 1)]), W=W, names=np.array(names), J=np.array([[*s.J[n][0], *s.J[n][1]] for n in names]), down=down); print('[newdriver] stage kept'); sys.exit() # her bare measures, for trying garments on without the whole build
# ------------------------------------------------------------------------------------------------ clothes
def hull(p):
    p = sorted(map(tuple, p)); cr = lambda o, a, b: (a[0] - o[0]) * (b[1] - o[1]) - (a[1] - o[1]) * (b[0] - o[0]); lo, up = [], []
    for q in p:
        while len(lo) > 1 and cr(lo[-2], lo[-1], q) <= 0: lo.pop()
        lo.append(q)
    for q in reversed(p):
        while len(up) > 1 and cr(up[-2], up[-1], q) <= 0: up.pop()
        up.append(q)
    return lo[:-1] + up[:-1]
def reach(poly, a):
    dx, dy = math.sin(a), -math.cos(a); best = 0
    for (x0, y0), (x1, y1) in zip(poly, poly[1:] + poly[:1]):
        ex, ey = x1 - x0, y1 - y0; det = dx * -ey + ex * dy
        if abs(det) < 1e-9: continue
        r = (x0 * -ey + ex * y0) / det; t = (dx * y0 - dy * x0) / det
        if -1e-6 <= t <= 1 + 1e-6: best = max(best, r)
    return best
def cutoff(bm, at, n):
    """Cuts a closed shape with a plane and closes it again."""
    bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=Vector(at), plane_no=Vector(n), clear_outer=True); bmesh.ops.holes_fill(bm, edges=[e for e in bm.edges if e.is_boundary], sides=0)
def grown(name, by): o = copy(body, name); o.vertex_groups.clear(); [o.modifiers.remove(m) for m in list(o.modifiers)]; o.parent = None; o.data.materials.clear(); n = nr.reshape(-1, 3); put(o, co + n * by); return o
def smooth(o, times, f=.5, mask=None):
    bm = edit(o); vs = [v for v in bm.verts if not v.is_boundary and (mask is None or mask(v.co))]
    for _ in range(times): bmesh.ops.smooth_vert(bm, verts=vs, factor=f, use_axis_x=True, use_axis_y=True, use_axis_z=True)
    done(o, bm)
def clear(o, gap):
    """Nothing of her comes through."""
    for v in o.data.vertices:
        h, n, _, _ = skin_tree.find_nearest(v.co)
        if h is not None and (v.co - h).dot(n) < gap: v.co += n * (gap - (v.co - h).dot(n))
def finish(o, name, spec, part, faces):
    if len(o.data.polygons) > faces: # fewer faces, but every edge of the cloth keeps its line
        g = o.vertex_groups.new(name='edge'); bm = edit(o); keep = [v.index for v in bm.verts if v.is_boundary or any(e.other_vert(v).is_boundary for e in v.link_edges)]; bm.free(); g.add([i for i in range(len(o.data.vertices)) if i not in set(keep)], 1., 'REPLACE'); modify(o, 'DECIMATE', ratio=faces / len(o.data.polygons), vertex_group='edge'); o.vertex_groups.clear()
    clear(o, .0026)
    shade(o); s.p = {'top': spec}; m = look.garment(s, o, spec, part, name); keepsake(m, name); so = o.modifiers.new('S', 'SOLIDIFY'); so.thickness = .0025; so.offset = -1; active(o); bpy.ops.object.modifier_apply(modifier='S'); shade(o); o.name = o.data.name = name; follow(o, 6, 22 if part == 'top' else 6); return o

VLOW = 1.298 - down # how far down the bare chest is part of the head's piece
def shoes(name, spec):
    parts = []
    for sg in (1, -1):
        o = grown('Shoe', .0075); bm = edit(o); cutoff(bm, (0, 0, .098), (0, 0, 1)); cutoff(bm, (sg * .012, 0, 0), (-sg, 0, 0)); bmesh.ops.triangulate(bm, faces=bm.faces[:]); done(o, bm); modify(o, 'REMESH', mode='VOXEL', voxel_size=.0045, use_smooth_shade=True); bm = edit(o); bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.calc_center_median().z > .094], context='FACES'); bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS'); done(o, bm); smooth(o, 40); parts.append(o)
    active(parts[0]); parts[1].select_set(True); bpy.ops.object.join(); o = parts[0]; clear(o, .004)
    for v in o.data.vertices: # a thin sole, and a clean edge at the ankle
        if v.co.z > .086: v.co.z = .0935
        if v.co.z < .010: v.co.z = min(v.co.z, .004) - .005
    return finish(o, name, spec, 'shoe', 5000)

# Her wardrobe is bought (the creator, 2026-12-23: clothes grown from the body looked cheap). Set 1: ivory blouse and black wrap skirt. 2: emerald satin dress. 3: pinstripe suit. 4: champagne gown. 5: red leather coat. 6: varsity jacket and white jeans. 7: red sundress.
import garments, wardrobe
her = garments.Body(co, [[q.vertices[0], q.vertices[i], q.vertices[i + 1]] for q in body.data.polygons for i in range(1, len(q.vertices) - 1)], W, names, s.J)
for n_, made_, rough_ in wardrobe.ALL:
    tint_ = wardrobe.TINT.get(made_.__name__)
    for o in made_(her):
        own_ = garments.WORN.pop(o.name, None); slot = 'HighTop' if n_ == 5 and o.name.startswith('Top') else 'Top' if n_ == 3 and o.name.startswith('LongTop') else o.name.split('.')[0]; name = 'Set%d_%s' % (n_, slot)
        for m in garments.pictures(o, name, None, tint_, .86 if slot == 'Legs' else rough_): keepsake(m, m.name)
        o.name = o.data.name = name; shade(o); weights(o, own_) if own_ is not None else follow(o, 6, 60 if slot in ('Skirt', 'Dress', 'Gown') else 22)
    shoes('Set%d_Shoes' % n_, dict(c='#1f1b1b', sole='#171514', laces=False, th=.01, rough=.5))

# ------------------------------------------------------------------------------------------------ the head joined on
seam = seat((0, 0, HEAD['chin']))[2] - down - CUT # where her own neck stops
with bpy.data.libraries.load(aside) as (src, dst): dst.objects = src.objects
NECK_Z = seam - .035 # plain neck, under any chin
axis = lambda z_: Vector((0, np.interp(z_, [s.neck_z, s.J['head'][0].z], [s.J['neck_01'][0].y, s.J['head'][0].y + .004]), z_)); heads = []
for o in dst.objects:
    bpy.context.collection.objects.link(o); kind = o.data.materials[0].name.split('.')[0]; onskin = kind in ('Skin_Head', 'Skin_Body'); layers = o.data.shape_keys.key_blocks if o.data.shape_keys else [o.data]; moved = []
    base_ = None
    for L_ in layers: # the skin and every moving shape of it alike
        pts = L_.data if o.data.shape_keys else L_.vertices; a = np.empty(len(pts) * 3); pts.foreach_get('co', a); a = a.reshape(-1, 3); a = np.stack([a[:, 0] * fit, (a[:, 1] - HEAD['mid'].y) * fit + .008, (a[:, 2] - HEAD['top']) * fit + H - down], 1)
        if onskin: # below the jaw the new neck narrows onto hers, and lies just over it at the seam
            if base_ is None:
                base_ = a.copy(); shift = np.zeros_like(a); low_ = max(a[:, 2].min(), NECK_Z - .02); print('[newdriver] her neck ends at %.4f, the seam is at %.4f' % (a[:, 2].min(), seam)) # its very hem dips under her skin, so no edge catches the light
                for i, q in enumerate(a):
                    turn_ = abs(math.atan2(q[0], -(q[1] - axis(q[2]).y))); hi_ = float(np.interp(turn_, [1.2, 2.3], [.015, .050])); w_ = float(look.step(seam + hi_, seam + .004, np.array(q[2]))) # in front only up to the jaw, which stays her new one
                    if w_ <= 0: continue
                    c0 = axis(q[2]); d = Vector((q[0], q[1] - c0.y, 0)); r_ = d.length; d.normalize(); hit = skin_tree.ray_cast(c0, d, .15)[0]; c1 = axis(NECK_Z); below = skin_tree.ray_cast(c1, d, .15)[0]
                    if hit is not None and r_ > 1e-4: reach_ = (hit - c0).length; reach_ = min(reach_, (below - c1).length + .10 * max(0., q[2] - NECK_Z)) if below is not None and turn_ < 1.5 else reach_; shift[i] = np.array(d * ((reach_ + .0006 - .0030 * float(look.step(low_ + .009, low_ + .002, np.array(q[2]))) - r_) * w_)) # in front it goes to her neck, not to the chin the old head had there
            a = a + shift
        pts.foreach_set('co', a.ravel())
        if o.data.shape_keys and L_ == layers[0]: o.data.vertices.foreach_set('co', a.ravel())
    o.data.update(); shade(o); w = np.zeros((len(o.data.vertices), len(names)))
    for i, v in enumerate(o.data.vertices):
        if kind in ('Eye', 'Cornea'): w[i, ix['eye_l' if v.co.x > 0 else 'eye_r']] = 1
        else:
            t = float(look.step(seam + .010, seam + .050, np.array(v.co.z))) if onskin else 1.
            if t < 1: w[i] += (1 - t) * W[kd.find(v.co)[1]]
            w[i, ix['head']] += t
    for j, m in enumerate(o.data.materials):
        m.name = 'ND_' + m.name.split('.')[0]; keepsake(m, 'ND_Head' if onskin else m.name) if any(nd.type == 'TEX_IMAGE' for nd in m.node_tree.nodes) else None
    if onskin: # one material, and at the seam it is lit as her own neck is
        for q in o.data.polygons: q.material_index = 0
        while len(o.data.materials) > 1: o.data.materials.pop()
        o.data.materials[0].name = 'ND_Head'; o.data.update(); nn = []
        for v in o.data.vertices: h_, n_, _, _ = skin_tree.find_nearest(v.co); c_ = axis(v.co.z); n_ = Vector((v.co.x, v.co.y - c_.y, 0)).normalized() if v.co.y < c_.y + .02 and v.co.z > NECK_Z else n_; t = float(look.step(seam + .006, seam + .040, np.array(v.co.z))); nn.append(tuple((v.normal * t + n_ * (1 - t)).normalized()))
        o.data.normals_split_custom_set_from_vertices(nn)
    o.name = o.data.name = 'Head_' + kind if not onskin else 'Head_Skin'; weights(o, w); heads.append(o)

# ------------------------------------------------------------------------------------------------ the skin in zones
zone = np.empty(len(body.data.polygons), object); C = np.array([p.center[:] for p in body.data.polygons]); el = s.J['lowerarm_l'][0].x
zone[:] = 'Torso'; gone = C[:, 2] > seam + .004; zone[C[:, 2] < .97 - down] = 'Legs'; zone[C[:, 2] < .47] = 'Calves'; zone[C[:, 2] < .085] = 'Feet'; zone[(np.abs(C[:, 0]) > .215) & (C[:, 2] > 1.2)] = 'UpperArms'; zone[(np.abs(C[:, 0]) > .32) & (C[:, 2] > 1.2)] = 'Forearms'; zone[(np.abs(C[:, 0]) > s.J['hand_l'][0].x - .035) & (C[:, 2] > 1.2)] = 'Hands'; zone[(np.abs(C[:, 0]) < .13) & (C[:, 2] - .34 * C[:, 1] > s.neck_z - .040)] = 'Head'
zone[(zone == 'Head') & (np.hypot(C[:, 0] / .088, (C[:, 1] + .004) / .074) > 1.16)] = 'Torso'; zone[(C[:, 1] < 0) & (C[:, 2] > VLOW - .020) & (C[:, 2] < s.neck_z + .02) & (np.abs(C[:, 0]) < .014 + .060 * np.clip((C[:, 2] - VLOW) / (s.neck_z + .010 - VLOW), 0, 1) ** .72)] = 'Head'; zone[(C[:, 1] < .045) & (C[:, 2] > 1.10) & (np.abs(C[:, 0]) < .155) & (zone == 'Torso')] = 'Chest'; zone[(C[:, 1] < -.015) & (C[:, 2] > 1.10) & (C[:, 2] < s.neck_z - .015) & (np.abs(C[:, 0]) < .135)] = 'Chest'; zone[(zone == 'Torso') & (C[:, 2] < 1.015)] = 'Hips'; zone[gone & (np.abs(C[:, 0]) < .13)] = 'Gone'; nrm = [tuple(v.normal) for v in body.data.vertices]; body.data.normals_split_custom_set_from_vertices(nrm); pieces = []
for zn in sorted(set(zone) - {'Gone'}):
    o = copy(body, 'Body_' + zn); bm = edit(o); bm.faces.ensure_lookup_table(); bmesh.ops.delete(bm, geom=[f for f in bm.faces if zone[f.index] != zn], context='FACES'); bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS')
    if zn == 'Head': # what of it lies under the cloth at the collar is tucked in a little, so it can't show through when she moves
        bm.normal_update()
        for v in bm.verts:
            x_, y_, z_ = v.co; open_ = abs(x_) / max(.060 * max(0., (z_ - VLOW) / (s.neck_z + .010 - VLOW)) ** .72, 1e-4) if y_ < -.030 else math.hypot(x_ / .068, (y_ - .012) / .064)
            if z_ < s.neck_z + .012: v.co -= v.normal * .0 * float(look.step(.97, 1.12, np.array(open_)))
    bm.to_mesh(o.data); bm.free(); pieces.append(o)
print('[newdriver] zones', {z_: int((zone == z_).sum()) for z_ in set(zone)}); bpy.data.objects.remove(body)
meshes = [o for o in bpy.data.objects if o.type == 'MESH']; print('[newdriver] pieces', [(o.name, len(o.data.polygons)) for o in meshes])
active(rig); [o.select_set(True) for o in meshes]
bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, 'newdriver.fbx'), use_selection=True, object_types={'ARMATURE', 'MESH'}, apply_scale_options='FBX_SCALE_UNITS', axis_forward='-Z', axis_up='Y', bake_space_transform=True, use_mesh_modifiers=False, add_leaf_bones=False, bake_anim=False, path_mode='STRIP', mesh_smooth_type='OFF', use_armature_deform_only=False)
print('[newdriver] wrote', os.path.getsize(os.path.join(OUT, 'newdriver.fbx')) // 1024, 'KB')

if len(args) > 1:
    sc = bpy.context.scene; w = bpy.data.worlds.new('w'); w.use_nodes = True; next(n for n in w.node_tree.nodes if n.type == 'BACKGROUND').inputs[0].default_value = (.20, .22, .26, 1); sc.world = w; sc.view_settings.view_transform = 'Standard'
    for x_, y_, z_, e, size_ in ((-1.6, -2.2, 2.6, 95, 1.2), (2.2, -1.6, 1.6, 34, 1.6), (.8, 2.0, 2.4, 80, 1)): L = bpy.data.lights.new('l', 'AREA'); L.energy = e; L.size = size_; k = bpy.data.objects.new('l', L); k.location = (x_, y_, z_); k.rotation_euler = (Vector((0, 0, 1.3)) - k.location).to_track_quat('-Z', 'Y').to_euler(); sc.collection.objects.link(k)
    cam = bpy.data.cameras.new('c'); k = bpy.data.objects.new('c', cam); sc.collection.objects.link(k); sc.camera = k; sc.render.resolution_y = 720
    for q, sg in (('l', 1), ('r', -1)): b = rig.pose.bones['upperarm_' + q]; b.rotation_mode = 'QUATERNION'; rest = b.bone.matrix_local.to_3x3(); b.rotation_quaternion = (rest.inverted() @ Matrix.Rotation(sg * math.radians(62), 3, 'Y') @ rest).to_quaternion()
    for setno in (int(q) for q in os.environ.get('ND_SETS', '1234567')):
        cover = ('Hips', 'Legs', 'Calves', 'Feet') if setno in (4, 7) else ('Torso', 'Hips', 'Legs', 'Feet', 'UpperArms', 'Forearms') + (('Calves',) if setno in (5, 6) else ())
        for o in meshes: o.hide_render = o.name.startswith('Body_') and o.name[5:] in cover or o.name.startswith('Set') and not o.name.startswith('Set%d_' % setno)
        for n, at_, to, lens, rx in (('back', (-1.6, 4.0, 1.2), (0, 0, .85), 72, 420), ('body', (1.5, -4.1, 1.2), (0, 0, .85), 72, 420), ('side', (4.3, -.6, 1.1), (0, 0, .85), 72, 420), ('face', (.25, -1.05, 1.56), (0, -.02, 1.48), 72, 620), ('close', (.16, -.72, 1.50), (0, -.03, 1.485), 85, 620)): k.location = at_; k.rotation_euler = (Vector(to) - Vector(at_)).to_track_quat('-Z', 'Y').to_euler(); cam.lens = lens; sc.render.resolution_x = rx; sc.render.filepath = os.path.join(args[1], f'nd{setno}_{n}.png'); bpy.ops.render.render(write_still=True)
