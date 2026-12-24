# The new driver's bought wardrobe: how each garment is split, thinned and brought to her (see garments.py).
import numpy as np
import garments as G

def blouse(her):
    """Style3D's ivory blouse and black wrap skirt."""
    bm, mats = G.load('blouse_style3d', .001); part = G.slots(bm, mats, lambda m, lo, hi: 'LongTop' if 'Button' in m or hi[2] > 1.13 else 'Skirt'); sh, nk = her.sh[2], her.neck
    waist = 1.044; top = G.thin(part['LongTop'], 'LongTop', mats, 17000, lambda n, lo, hi, m: abs(m[0]) > .16 and m[2] < 1.42 and hi[2] > .93); G.fit(top, her, [(1.09, waist - .012), (1.44, sh + .040), (1.535, nk + .075)], y=.025, arm=dict(low=1.255, at=(.150, 0, 1.405), cuff=lambda c, sg: c[:, 2] < .862, long=.985), ease=.006, cling=.15)
    skirt = G.thin(part['Skirt'], 'Skirt', mats, 12000); G.fit(skirt, her, [(.25, .27), (.80, .74), (1.10, waist + .004)], y=.01, ease=.006, cling=.4, hug=[(waist - .02, waist + .02)]); return [top, skirt]

def tree_of_many(*objects):
    vs, fs = [], []
    for o in objects: n = len(vs); vs += [v.co.copy() for v in o.data.vertices]; fs += [[n + i for i in p.vertices] for p in o.data.polygons[:o.data['right_side']]]
    return G.BVHTree.FromPolygons(vs, fs)

def satin(her):
    """Shift4cube's satin bodice, gathered into a V, with full sleeves; below it Style3D's wrap skirt in the same emerald satin (its own ruffled skirt is left off)."""
    bm, mats = G.load('satin_shift4cube', .01); sh, nk = her.sh[2], her.neck; waist = 1.052; G.bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.co.z < 1.245 and abs(v.co.x) < .27], context='VERTS')
    o = G.thin(G.slots(bm, mats, lambda m, lo, hi: 'Dress')['Dress'], 'Dress', mats, 24000, lambda n, lo, hi, m: abs(m[0]) > .25 and n > 2000 and lo[2] > 1.05)
    G.fit(o, her, [(1.268, waist), (1.53, sh + .045), (1.60, nk + .070)], y=-.045, arm=dict(low=1.22, touch=.008, at=(.165, 0, 1.475), cuff=lambda c, sg: c[:, 0] * sg > .488, long=.99, straight=.16, fat=.085, full=.70, soft=.09), ease=.005, cling=.30, even=True, together=.022, lined=True)
    bm, mats = G.load('blouse_style3d', .001); part = G.slots(bm, mats, lambda m, lo, hi: None if 'Button' in m or hi[2] > 1.13 else 'Skirt'); skirt = G.thin(part['Skirt'], 'Skirt2', mats, 12000); G.fit(skirt, her, [(.25, .27), (.80, .74), (1.10, waist + .010)], y=.01, ease=.006, cling=.4, hug=[(waist - .02, waist + .02)]); back = lambda x, y, z: (z > 1.02) & (z < 1.345) & (np.abs(x) < .20) & ((y > -.01) | (np.abs(x) > .018 + .075 * np.clip((z - 1.13) / .20, 0, 1))); o = G.join(o, G.liner('Liner', her, back, o)); return [G.join(o, skirt)]

def suit(her):
    """Style3D's pinstripe jacket and skirt over a white top, without the bag."""
    bm, mats = G.load('suit_style3d', .001, drop=('material_8', 'material_9', 'uniform_1004', '2_default', 'material', 'Invisible'), seam=.0018); part = G.slots(bm, mats, lambda m, lo, hi: 'Skirt' if '1002' in m or '2_' in m else 'LongTop' if '1003' in m else 'Jacket'); sh, nk = her.sh[2], her.neck; waist = 1.052
    top = G.thin(part['LongTop'], 'LongTop', mats, 7000); G.fit(top, her, [(1.11, waist - .03), (1.47, sh + .030), (1.51, sh + .055)], y=.010, ease=.004, cling=.45, gap=.003)
    bm_ = G.bmesh.new(); bm_.from_mesh(top.data); G.bmesh.ops.delete(bm_, geom=[f for f in bm_.faces if f.calc_center_median().z > 1.16 and abs(f.calc_center_median().x) > .088], context='FACES'); bm_.to_mesh(top.data); bm_.free(); top.data['right_side'] = len(top.data.polygons) // 2 # its straps are under the jacket
    skirt = G.thin(part['Skirt'], 'Skirt', mats, 9000); G.fit(skirt, her, [(.57, .42), (1.15, waist + .012)], y=.012, ease=.006, cling=.4, hug=[(waist - .02, waist + .02)], over=tree_of_many(top))
    coat = G.thin(part['Jacket'], 'Jacket', mats, 19000, lambda n, lo, hi, m: abs(m[0]) > .16 and lo[2] > .82 and hi[2] > 1.2)
    G.fit(coat, her, [(.75, .745), (1.10, waist), (1.49, sh + .040), (1.555, nk + .066)], y=.012, arm=dict(low=1.30, at=(.185, 0, 1.44), cuff=lambda c, sg: c[:, 2] < .872, long=1.0, fat=.050, full=.30, hole=(.062, .062, .008, -.002), iron=24, press=22), ease=.009, cling=.40, hang=2.6, hug=[(waist - .03, waist + .03)], layers=.003, over=tree_of_many(top, skirt)); coat = G.join(coat, G.liner('Liner', her, lambda x, y, z: (z > 1.04) & (z < 1.325) & (np.abs(x) < .20) & ((y > .012) | (np.abs(x) > .118) & (z > 1.20)), coat)); return [top, skirt, coat]

def gown(her):
    """Style3D's halter evening gown, without its loose stones; a slip of its own cloth closes the slit."""
    bm, mats = G.load('gown_style3d', .001, drop=('1-Diamonds',)); nk = her.neck
    o = G.thin(G.slots(bm, mats, lambda m, lo, hi: 'Gown')['Gown'], 'Gown', mats, 22000); G.fit(o, her, [(.032, .075), (.80, .76), (1.178, 1.052), (1.40, 1.272), (1.537, nk + .078)], y=.004, ease=.010, cling=.70, hang=2.2, gap=.009); return [G.join(o, G.slip('Slip', her, 1.0, .10, .0050, .018, o))]

def redcoat(her):
    """Style3D's belted red leather coat over black trousers, without the bag."""
    bm, mats = G.load('redcoat_style3d', .001, drop=('slider', 'topStopper')); G.unpale(bm, mats); sh, nk = her.sh[2], her.neck
    part = G.slots(bm, mats, lambda m, lo, hi: None if lo[0] > .19 and hi[2] < .66 else 'Legs' if lo[2] < .30 and hi[2] < 1.2 else 'Top' if .94 < lo[2] < .99 and hi[2] < 1.505 and lo[0] < -.24 else 'Jacket')
    G.without(part['Top'], lambda n, lo, hi, m: abs(m[0]) > .17 and hi[2] > .9); top = G.thin(part['Top'], 'Top', mats, 6000); G.fit(top, her, [(.97, .97), (1.44, sh + .025), (1.50, sh + .055)], y=.015, ease=.004, cling=.45, gap=.003)
    legs = G.thin(part['Legs'], 'Legs', mats, 9000); G.fit(legs, her, [(.25, .10), (.80, .70), (1.10, 1.055)], y=.005, ease=.006, cling=.4, legs=.70, hug=[(1.02, 1.06)])
    coat = G.thin(part['Jacket'], 'Jacket', mats, 22000, lambda n, lo, hi, m: abs(m[0]) > .17 and lo[2] > .80 and hi[2] > .90 and lo[2] < 1.2)
    G.fit(coat, her, [(.385, .36), (1.135, 1.050), (1.47, sh + .045), (1.572, nk + .078)], y=.022, arm=dict(low=1.28, at=(.165, 0, 1.43), cuff=lambda c, sg: c[:, 2] < .885, long=.97, fat=.060, full=.35, hole=(.066, .066, .010, -.002), iron=30, press=30), ease=.011, cling=.35, hang=2.2, hug=[(1.03, 1.07)], over=tree_of_many(top, legs)); return [top, legs, coat]

def varsity(her):
    """Style3D's navy varsity jacket and white jeans."""
    bm, mats = G.load('varsity_style3d', .001); sh, nk = her.sh[2], her.neck
    part = G.slots(bm, mats, lambda m, lo, hi: 'Legs' if lo[2] < .5 or lo[2] > 1.05 and hi[2] < 1.13 or 'Jeans' in m else 'Jacket')
    legs = G.thin(part['Legs'], 'Legs', mats, 14000); G.fit(legs, her, [(.0, .035), (.80, .72), (1.10, 1.045)], y=-.012, ease=.008, cling=.35, legs=.72, hug=[(1.01, 1.05)])
    coat = G.thin(part['Jacket'], 'Jacket', mats, 20000, lambda n, lo, hi, m: abs(m[0]) > .19 and lo[2] < 1.0 and hi[2] < 1.42)
    G.fit(coat, her, [(.96, .955), (1.45, sh + .045), (1.552, nk + .078)], y=-.012, arm=dict(low=1.22, touch=.007, at=(.165, 0, 1.42), cuff=lambda c, sg: (c[:, 0] * sg > .27) & (c[:, 2] < .96), long=.97, fat=.070, full=.7, hole=(.070, .069, .013, .0), iron=14), ease=.012, cling=.10, hang=.55, over=tree_of_many(legs)); return [legs, coat]

def sundress(her):
    """Style3D's red sundress, off the figure it came on."""
    bm, mats = G.load('sundress_style3d', 1., drop=('falema', 'gaishou', 'lambert')); nk, sh = her.neck, her.sh[2]
    part = G.slots(bm, mats, lambda m, lo, hi: None if m.startswith('toufa') or hi[2] > 1.49 else 'Gown'); v = np.array([q.co[:] for q in part['Gown'].verts]); print('[garments] SEE sundress', v.min(0).round(3), v.max(0).round(3)); top = v[:, 2].max()
    o = G.thin(part['Gown'], 'Gown', mats, 22000); G.fit(o, her, [(v[:, 2].min(), .10), (1.05, 1.0), (1.18, 1.075), (1.32, 1.245), (top, sh + .050)], y=.0, ease=.007, cling=.45, hang=1.2, gap=.006, even=True, together=.010); return [o]

def _champagne(name, a):
    """The gown's bare white parts get its own champagne, with a fine glitter over everything."""
    a = a.copy(); white = (a.min(-1) > .80)[..., None]; a = np.where(white, np.array([.80, .66, .52]) * a, a)
    if a.shape[0] > 64: g = np.random.default_rng(7).random(a.shape[:2]); a = a * np.array([1.06, .98, .86]) * (1 + .75 * (g > .965) - .10 * (g < .30))[..., None]
    return np.clip(a, 0, 1)
def _emerald(name, a):
    l = a.mean(-1, keepdims=True); dark = name.startswith('uniform'); m = float(np.median(l[(l > .03) & (l < .35)])) if dark else float(np.median(l)); k = np.clip(l / max(.03, m), .55 if dark else .97, 1.35); return np.clip(np.array([12, 85, 64]) / 255 * k ** (.8 if dark else 1.2), 0, 1) # printed flowers go, the cloth stays
def _red(name, a):
    """The coat's white lining is dyed to match, so nothing pale can flash at a seam."""
    pale = (a.min(-1) > .55)[..., None]; return np.where(pale, np.array([.42, .03, .04]) * a, a)
TINT = dict(satin=_emerald, gown=_champagne, redcoat=_red)
ALL = [(1, blouse, .82), (2, satin, .60), (3, suit, .88), (4, gown, .50), (5, redcoat, .48), (6, sundress, .80)] # set number, garment, how rough its cloth is
