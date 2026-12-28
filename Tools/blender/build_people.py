# The people of the game (7c.1): the seven drivers as 3D bodies with fingers, moving eyes and faces that blink and talk.
# The bare body comes from MPFB (MakeHuman's plugin for Blender; its assets are CC0 and it claims nothing on what it makes);
# the skin painting, clothes, hair and everything else are made here.
#
#   blender --background --python Tools/blender/build_people.py -- <id|all> [preview folder]     -> Assets/Resources/People/<id>.glb
#
# Bodies are always built dressed, and the skin under the clothes is thrown away. Bones are Unreal's names (pelvis, spine_01-03, neck_01,
# head, clavicle/upperarm/lowerarm/hand, five fingers of three bones, thigh/calf/foot/ball, _l and _r) plus eye_l and eye_r.
import bpy, bmesh, math, os, sys
import numpy as np
from mathutils import Vector, Matrix, noise
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree
from bl_ext.user_default.mpfb.services.humanservice import HumanService
from bl_ext.user_default.mpfb.services.targetservice import TargetService
from bl_ext.user_default.mpfb.services.locationservice import LocationService

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE); sys.dont_write_bytecode = True
import people_look as look
OUT = os.path.join(HERE, '..', '..', 'Assets', 'Resources', 'People')
FACE = {'blink_l': ['eye-left-closure'], 'blink_r': ['eye-right-closure'], 'open': ['mouth-open'], 'smile': ['mouth-corner-puller'], 'pucker': ['mouth-pursing'],
        'frown': ['eyebrows-left-down', 'eyebrows-right-down'], 'brows': ['eyebrows-left-up', 'eyebrows-right-up'], 'wide': ['eye-left-opened-up', 'eye-right-opened-up']}

def rgb(h): h = h.lstrip('#'); return tuple(((int(h[i:i+2], 16) / 255 + .055) / 1.055) ** 2.4 if int(h[i:i+2], 16) > 10 else int(h[i:i+2], 16) / 255 / 12.92 for i in (0, 2, 4))
def srgb(h): h = h.lstrip('#'); return np.array([int(h[i:i+2], 16) / 255 for i in (0, 2, 4)])

PEOPLE = {
 # t: MakeHuman's own face shapes (a pair: 'x-eye-..' sets both eyes, a tuple sets left and right apart). face: age, brows, lids and skin (people_look).
 'ray':   dict(m=dict(gender=1, age=.80, muscle=.58, weight=.70, height=.58, proportions=.42, race=(.08, .70, .22)), skin='#9c6540', lips='#7d4638', iris='#33231a', brow='#4b443f', gray=.45,
               t={'head-square': .55, 'chin-width-incr': .45, 'nose-width2-incr': .45, 'nose-width3-incr': .5, 'nose-volume-incr': .35, 'nose-hump-incr': .25, 'x-eye-bag-incr': (.85, .7), 'x-eye-eyefold-down': .55, 'x-eye-corner2-down': .35, 'x-eye-scale-decr': .15, 'mouth-laugh-lines-in': .6, 'mouth-angles-down': .25, 'mouth-scale-horiz-incr': .25, 'neck-double-incr': .35, 'x-cheek-volume-incr': (.3, .4), 'x-cheek-trans-down': .4, 'x-ear-scale-incr': .35, 'forehead-temple-decr': .3},
               face=dict(photo='old_african_male', age=.95, lid=.17, tired=.6, brow=dict(h=.0165, arch=.0035, peak=.5, slope=-.002, thick=.0056, len=.041, gap=.0105, dens=1.15, wild=.5)), cut='short01', hair='short', length=.030, sides=.45, hc='#5b554f', beard='#5d5650',
               top=dict(c='#5f6b45', c2='#23301f', c3='#c9b27a', kind='flannel', cloth='plaid', sleeve=.97, th=.009, neck=.010), over=dict(c='#2f3f34', kind='vest', sleeve=None, th=.019, open=.060, close=.62, neck=-.006, tape='#20261f'), legs=dict(c='#3b4d6b', kind='jeans', th=.010), shoe=dict(c='#5a3a22', sole='#2a211a', lace='#a58a5c'), photo_head='rocketbox_ray', photo_tone=.78, photo_fit=dict(iris='#6b452a', grey=('#c9c6c0', .92)), cap='#c2571f'),
 'tee':   dict(photo_head='rocketbox_tee', photo_hair=1, photo_drop=.026, photo_fit=dict(iris='#553019', iris_size=1.16, white=.93, grow=1.03, rest=dict(blink_l=.13, blink_r=.13, smile=.30, brows=.10)), m=dict(gender=0, age=.47, muscle=.42, weight=.54, height=.5, proportions=.55, cupsize=.45, race=(.02, .10, .88)), skin='#6b4029', lips='#6e3a34', iris='#2a1a12', brow='#1d1412',
               t={'head-round': .45, 'x-cheek-volume-incr': (.35, .28), 'nose-width3-incr': .35, 'nose-volume-incr': .2, 'mouth-upperlip-volume-decr': .25, 'mouth-lowerlip-volume-decr': .3, 'mouth-scale-vert-decr': .15, 'mouth-angles-up': .3, 'x-eye-height2-decr': .15, 'x-eye-corner2-up': .2, 'chin-height-decr': .2, 'x-cheek-bones-incr': .25},
               face=dict(photo='young_african_female', deep=.85, age=.10, lid=.10, tired=.35, flush=.5, smile=.22, brow=dict(h=.0190, arch=.0050, peak=.55, thick=.0043, len=.038, gap=.0125, dens=1.05, wild=.05)), hair='braids', hc='#20161a', lash=1, hoops='#e2a93a',
               top=dict(c='#2f8f8a', kind='scrubs', sleeve=.55, th=.011, neck=-.008, v=.11), under=dict(c='#dceee9', kind='tee', sleeve=.3, th=.004, neck=-.022), legs=dict(c='#2f8f8a', th=.013), shoe=dict(c='#e9e9ea', sole='#f4f4f2'), badge=1),
 'nico':  dict(photo_head='rocketbox_nico', photo_tone=.90, photo_fit=dict(iris='#4a3a26', stubble=('#1d1613', .62), scar=1), m=dict(gender=1, age=.49, muscle=.62, weight=.44, height=.6, proportions=.6, race=(.05, .85, .1)), skin='#b98259', lips='#8d5748', iris='#4a4a30', brow='#1b1517',
               t={'head-rectangular': .3, 'chin-prominent-incr': .35, 'chin-width-incr': .3, 'chin-cleft-incr': .3, 'x-cheek-bones-incr': .45, 'x-cheek-inner-decr': .4, 'nose-hump-incr': .55, 'nose-scale-vert-incr': .2, 'nose-trans-in': .12, 'nose-width2-decr': .1, 'x-eye-height2-decr': (.35, .45), 'x-eye-corner2-down': .15, 'mouth-scale-horiz-incr': .2, 'mouth-upperlip-volume-decr': .2, 'eyebrows-trans-down': .4, 'neck-scale-horiz-incr': .2},
               face=dict(photo='middleage_caucasian_male', age=.22, lid=.09, tired=.3, brow=dict(h=.0155, arch=.0050, peak=.70, slope=.0025, thick=.0055, len=.043, gap=.0100, dens=1.25, wild=.12)), cut='short01', hair='swept', length=.062, sides=.16, hc='#17120f', stubble=.62, scar=1,
               top=dict(c='#1b1b20', kind='tee', sleeve=.5, th=.006, neck=-.010), over=dict(c='#9c1f2a', kind='hoodie', sleeve=.98, th=.013, open=.052, close=.70, neck=.000, tape='#241013'), hood='#9c1f2a', legs=dict(c='#232936', kind='jeans', th=.009, thread='#59627a'), shoe=dict(c='#eeede9', sole='#ffffff', lace='#dcdcd8'), chain='#d9ab45'),
 'walt':  dict(m=dict(gender=1, age=.93, muscle=.36, weight=.46, height=.5, proportions=.4, race=(.02, .96, .02)), skin='#d8a486', lips='#a8695c', iris='#4f7ea6', brow='#ece8e0', browk=1.35,
               t={'l-ear-scale-incr': .5, 'r-ear-scale-incr': .5, 'nose-scale-vert-incr': .3, 'l-eye-bag-incr': .5, 'r-eye-bag-incr': .5}, hair='fringe', hc='#efebe4', mustache='#efebe4', glasses='#6e5a2e', lines=1.0,
               face_kept=1, face=dict(hands=1.),
               top=dict(c='#9db4c8', kind='shirt', sleeve=.97, th=.010, neck=.012), legs=dict(c='#8d7c5e', kind='crease', th=.012), shoe=dict(c='#3a2619', sole='#1d130d', lace='#2a1b12'), tie='#7d2d34'),
 'carla': dict(photo_head='rocketbox_carla', photo_tone=.86, photo_fit=dict(iris='#4a3422', hair=('#33211b', .60, .45), lips=('#9a4a48', .25, 365)), m=dict(gender=0, age=.68, muscle=.42, weight=.47, height=.57, proportions=.5, cupsize=.45, race=(.04, .9, .06)), skin='#bb8763', lips='#96323a', iris='#3f2a1c', brow='#3a2018', gray=.0,
               t={'head-oval': .4, 'x-cheek-bones-incr': .55, 'x-cheek-inner-decr': .3, 'chin-triangle': .3, 'nose-greek-incr': .35, 'nose-hump-incr': .2, 'nose-scale-horiz-decr': .15, 'x-eye-eyefold-down': .4, 'x-eye-bag-incr': .3, 'mouth-laugh-lines-in': .4, 'mouth-upperlip-volume-decr': .4, 'mouth-lowerlip-volume-decr': .35, 'mouth-scale-horiz-incr': .2, 'x-eye-scale-decr': .1, 'neck-double-incr': .1},
               face=dict(photo='middleage_caucasian_female', age=.48, lid=.13, tired=.4, lipstick=1, brow=dict(h=.0190, arch=.0095, peak=.68, slope=-.001, thick=.0036, len=.042, gap=.0120, dens=1.05, wild=.0)), cut='long01', trim=.012, clear=.060, hair='bob', part=.026, hang=.022, hc='#3a1f17', tips='#5a3324', sheen=.6, lash=1, studs='#ece9e2', shadow='#7a4a3c',
               top=dict(c='#ece6da', sleeve=.95, th=.006, neck=-.010, v=.05), over=dict(c='#25273f', kind='blazer', sleeve=.95, th=.013, open=.072, close=.40, neck=.0, tape='#25273f'), legs=dict(c='#22243a', kind='crease', th=.011), shoe=dict(c='#1a1518', sole='#120f10', laces=False)),
 'eddie': dict(photo_head='rocketbox_eddie', photo_tone=.84, photo_fit=dict(iris='#46606f', hair=('#8a5a38', .62, .70)), m=dict(gender=1, age=.60, muscle=.36, weight=.30, height=.57, proportions=.42, race=(.01, .98, .01)), skin='#d6a184', lips='#a06a5c', iris='#66798a', brow='#80552f',
               t={'head-rectangular': .55, 'head-fat-decr': .55, 'x-cheek-volume-decr': (.7, .85), 'x-cheek-bones-incr': .3, 'chin-height-incr': .3, 'chin-width-decr': .25, 'nose-scale-vert-incr': .35, 'nose-point-down': .35, 'nose-scale-depth-incr': .3, 'nose-trans-out': .15, 'x-ear-wing-incr': .7, 'x-ear-scale-incr': .25, 'x-eye-bag-incr': (.75, .6), 'x-eye-corner2-down': .5, 'x-eye-scale-decr': .2, 'neck-scale-horiz-decr': .35, 'mouth-scale-horiz-decr': .1, 'mouth-angles-down': .2, 'forehead-scale-vert-incr': .2, 'measure-shoulder-dist-decr': .25, 'x-hand-fingers-diameter-decr': .25, 'x-hand-fingers-length-incr': .15},
               face=dict(photo='young_caucasian_male2', age=.50, lid=.14, tired=.85, hands=.6, brow=dict(h=.0180, arch=.0030, peak=.45, slope=-.003, thick=.0036, len=.036, gap=.0140, dens=.75, wild=.3)), freckles=.8, cut='short02', hair='short', length=.040, sides=.55, messy=.55, hc='#6b4426', sheen=.8, stubble=.42,
               top=dict(c='#7d828a', kind='hoodie', sleeve=.97, th=.009, neck=.004, tape='#7d828a', pull=1), legs=dict(c='#46597a', kind='jeans', th=.009), shoe=dict(c='#2b2d31', sole='#d8d4ca'), hood='#7d828a'),
 'roxy':  dict(photo_head='rocketbox_roxy', photo_tone=.88, photo_hair=1, photo_fit=dict(iris='#4a6f78', hair=('#a9803f', .9, .55), lips=('#c0466e', .55, 365)), m=dict(gender=0, age=.58, muscle=.48, weight=.46, height=.60, proportions=.6, cupsize=.5, race=(.03, .94, .03)), skin='#d09c79', lips='#b03a58', iris='#4c8a86', brow='#7a5632',
               t={'head-invertedtriangular': .4, 'x-cheek-bones-incr': .6, 'nose-curve-concave': .45, 'nose-point-up': .35, 'nose-scale-horiz-decr': .35, 'nose-point-width-decr': .3, 'x-eye-corner2-up': .55, 'x-eye-scale-incr': .12, 'mouth-lowerlip-volume-decr': .3, 'mouth-upperlip-volume-decr': .2, 'mouth-cupidsbow-incr': .35, 'mouth-dimples-in': .4, 'mouth-angles-up': .25, 'mouth-scale-horiz-incr': .12, 'chin-prominent-incr': .2, 'chin-width-decr': .2, 'mouth-laugh-lines-in': .2},
               face=dict(photo='young_caucasian_female', age=.24, lid=.16, tired=.2, lipstick=1, flush=1.2, brow=dict(h=.0205, arch=.0105, peak=.70, thick=.0032, len=.041, gap=.0130, dens=.95, wild=.0)), cut='long01', clear=.060, hair='long', part=-.012, hc='#8a6233', tips='#c49a58', sheen=.6, lash=1.4, hoops='#f2c94c', shadow='#8f5f74', nails='#b03a58',
               top=dict(c='#1b191f', kind='tee', sleeve=.3, th=.005, neck=-.016), over=dict(c='#b5326e', kind='moto', cloth='leather', sleeve=.96, th=.011, open=.074, close=.30, neck=.0, rough=.48, tape='#2a1420'), legs=dict(c='#22232b', kind='jeans', th=.007, thread='#4b4d5a'), shoe=dict(c='#17151b', sole='#0e0d10', laces=False)),
}

PEOPLE['sam'] = dict(m=dict(gender=.12, age=.47, muscle=.45, weight=.5, height=.52, proportions=.55, cupsize=.4, race=(.12, .5, .38)), skin='#b07a55', lips='#9a5a50', iris='#4a3420', brow='#211612', browk=1.1,
               t={'head-round': .3, 'l-eye-scale-incr': .2, 'r-eye-scale-incr': .2}, cut='afro01', sheen=.9, hair='curls', hc='#2c1c16', lash=1, studs='#e3b94c', freckles=.5, face=dict(photo='callharvey3d_midtoned_female', age=.08, lid=.08, brow=dict(h=.0185, arch=.0055, thick=.0046, len=.039, dens=1.1)),
               top=dict(c='#d9a02e', kind='tee', sleeve=.5, th=.007, neck=-.008), over=dict(c='#4f6f96', kind='shirt', cloth='denim', sleeve=.95, th=.012, open=.06, close=.35, neck=.004), legs=dict(c='#3a3d45', kind='jeans', th=.010), shoe=dict(c='#c9483a', sole='#f1efe8'))

# The second new driver (the creator, 2026-12-24): a grown woman in her mid-twenties with a face of her own (Rocketbox's Female_Party_02), in a fitted knit top and narrow jeans (wardrobe.py).
PEOPLE['newdriver2'] = dict(wardrobe='casual', photo_head='rocketbox_newdriver2', photo_fit=dict(iris='#4a3019', grow=1.22), m=dict(gender=0, age=.53, muscle=.44, weight=.50, height=.56, proportions=.62, cupsize=.66, race=(.08, .62, .30)), skin='#b27c56', lips='#96534a', iris='#4a3019', brow='#231711',
               t={}, face=dict(photo='callharvey3d_midtoned_female', age=.15, lid=.10, brow=dict(h=.0185, arch=.0055, thick=.0042, len=.039)), hair='own', hc='#2a1b14',
               top=dict(c='#e9e6df', kind='tee', sleeve=.30, th=.004, neck=.030), legs=dict(c='#e6e6e2', kind='jeans', th=.006), shoe=dict(c='#eeede9', sole='#ffffff', lace='#dcdcd8'))

# The highway trooper (8.2): a made-up patrol's tan uniform and dark tie. The hat, belt and badge are put on in the game (Game/Officer.cs).
PEOPLE['trooper'] = dict(m=dict(gender=1, age=.62, muscle=.60, weight=.58, height=.60, proportions=.5, race=(.10, .06, .84)), skin='#6d4632', lips='#6b4038', iris='#2b1d14', brow='#17110f', browk=1.05,
               t={'head-square': .5, 'chin-width-incr': .4, 'nose-width3-incr': .4, 'x-cheek-bones-incr': .25}, cut='short01', hair='short', length=.012, sides=.4, hc='#17120f',
               face=dict(photo='middleage_african_male', age=.45, lid=.13, tired=.25, brow=dict(h=.0165, arch=.0035, peak=.6, slope=-.001, thick=.0052, len=.041, gap=.0110, dens=1.2, wild=.1)), mustache='#17120f',
               top=dict(c='#a8936b', kind='shirt', sleeve=.97, th=.010, neck=.012), legs=dict(c='#a08a62', kind='crease', th=.012), shoe=dict(c='#17140f', sole='#0f0d0b', lace='#17140f'), tie='#1c1a18')

# The cashier at Gator Gas (10.8): fifty or so, the station's green shirt, a name badge.
PEOPLE['clerk'] = dict(m=dict(gender=0, age=.68, muscle=.42, weight=.56, height=.57, proportions=.45, cupsize=.45, race=(.86, .10, .04)), skin='#c79a74', lips='#a3645a', iris='#2c1d14', brow='#1d1614',
               t={'head-round': .4, 'x-cheek-volume-incr': .35, 'mouth-angles-up': .3, 'mouth-laugh-lines-in': .4, 'x-eye-bag-incr': .25}, cut='long01', trim=.012, clear=.060, hair='bob', part=.02, hang=.020, hc='#1f1917', tips='#2b221d', gray=.03, sheen=.7, studs='#e3b94c',
               face=dict(photo='middleage_asian_female', age=.45, lid=.10, tired=.3, smile=.2, brow=dict(h=.0180, arch=.0055, peak=.6, thick=.0036, len=.039, gap=.0125, dens=.95, wild=.05)),
               top=dict(c='#1f7a4d', kind='shirt', sleeve=.42, th=.010, neck=.006), legs=dict(c='#2b2d33', kind='crease', th=.012), shoe=dict(c='#1b1b1d', sole='#101011', laces=False), badge=1)

# The motorcycle riders (7c.6): plain colors only, because traffic's bikes are drawn from a palette (BikeKit), under the material names it looks for.
# build_bikes.py seats them on their bikes and cuts them into the pieces a fall needs (rider.py); the player's own rider is this body itself.
PEOPLE['rider_sport'] = dict(gear='sport', m=dict(gender=1, age=.5, muscle=.62, weight=.45, height=.55, proportions=.6, race=(.1, .8, .1)), skin='#c08a60', lips='#94564a', iris='#3a2618', brow='#1d1719', browk=1., hair='short', hc='#1d1719',
               top=dict(c='#3f4a72', kind='race', cloth='leather', sleeve=.99, th=.009, neck=.035, flat='RiderSuit_sport', rough=.45, soft=.55), legs=dict(c='#3f4a72', th=.008, flat='RiderPants_sport', rough=.5, bottom=.22, slim=1, soft=.55), shoe=dict(c='#262626', sole='#151515', laces=False), high=.27)
PEOPLE['rider_cruiser'] = dict(gear='cruiser', m=dict(gender=1, age=.68, muscle=.68, weight=.58, height=.57, proportions=.55, race=(.02, .96, .02)), skin='#c08a6c', lips='#94564a', iris='#3a2618', brow='#5a4a3c', browk=1.3, hair='fringe', hc='#5a4a3c', beard='#6d6052',
               face=dict(photo='old_caucasian_male', age=.7, lid=.1, brow=dict(h=.0165, arch=.004, thick=.0055, wild=.4)),
               top=dict(c='#5a4330', kind='moto', cloth='leather', sleeve=.985, th=.013, neck=.010, flat='RiderSuit_cruiser', rough=.55, tape='#2b1f16'), legs=dict(c='#3f4a61', kind='jeans', th=.012, flat='RiderPants_cruiser', rough=.85), shoe=dict(c='#262626', sole='#141414', laces=False), high=.14)

# Six people nobody knows (7.6), for whoever comes out through a windshield in traffic: the same skin, hair and shirt as the six drivers seen
# through the glass (TrafficBody.Looks), in that order. All grown up, thirty to seventy.
def _plain(sex, age, weight, race, skin, hc, top, legs, photo, cut, **more):
    f = dict(gender=1 - sex, age=age, muscle=.5, weight=weight, height=.55, proportions=.5, race=race)
    if sex: f['cupsize'] = .45
    d = dict(m=f, skin=skin, lips='#8f574a' if race[2] < .5 else '#6b4038', iris='#3a2619', brow=hc, t={}, face=dict(photo=photo, age=max(0., age * 1.6 - .8), lid=.1, brow=dict(h=.018, arch=.004, thick=.0044, len=.040)), cut=cut, hc=hc,
             top=top, legs=legs, shoe=dict(c='#2b2a2c', sole='#d8d4ca')); d.update(more); return d
PEOPLE['traffic_0'] = _plain(0, .60, .55, (.05, .85, .10), '#bb9379', '#2a2019', dict(c='#54698c', kind='shirt', sleeve=.5, th=.010, neck=.010), dict(c='#5a5346', kind='crease', th=.011), 'middleage_caucasian_male', 'short02', hair='short', length=.035, sides=.5)
PEOPLE['traffic_1'] = _plain(0, .56, .52, (.02, .06, .92), '#73533f', '#15110f', dict(c='#c4c4c2', kind='tee', sleeve=.5, th=.008, neck=-.006), dict(c='#33405a', kind='jeans', th=.010), 'middleage_african_male', 'short01', hair='short', length=.010, sides=.5)
PEOPLE['traffic_2'] = _plain(1, .58, .50, (.03, .94, .03), '#c8a28c', '#7d6242', dict(c='#9c3430', kind='tee', sleeve=.45, th=.007, neck=-.008), dict(c='#3b4a68', kind='jeans', th=.009), 'middleage_caucasian_female', 'long01', hair='bob', part=.02, hang=.02, trim=.012, clear=.060)
PEOPLE['traffic_3'] = _plain(0, .55, .60, (.30, .50, .20), '#997459', '#1a1613', dict(c='#353538', kind='tee', sleeve=.5, th=.008, neck=-.006), dict(c='#6a6152', kind='jeans', th=.011), 'middleage_caucasian_male', 'short01', hair='short', length=.022, sides=.5, stubble=.4)
PEOPLE['traffic_4'] = _plain(0, .85, .58, (.03, .94, .03), '#c5a089', '#a6a4a2', dict(c='#708673', kind='shirt', sleeve=.5, th=.011, neck=.010), dict(c='#8d7c5e', kind='crease', th=.012), 'old_caucasian_male', 'short02', hair='short', length=.028, sides=.4)
PEOPLE['traffic_5'] = _plain(1, .57, .56, (.02, .04, .94), '#533a2d', '#120f0e', dict(c='#cc9c3f', kind='tee', sleeve=.45, th=.008, neck=-.006), dict(c='#2b2d38', kind='jeans', th=.010), 'middleage_african_female', 'afro01', hair='curls')

# ---------------------------------------------------------------------------------------------- small tools
def mat(name, color, rough=.8, metal=0., tex=None, both=False):
    m = bpy.data.materials.new(name); m.use_nodes = True; m.use_backface_culling = not both
    b = next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
    b.inputs['Base Color'].default_value = (*color, 1); b.inputs['Roughness'].default_value = rough; b.inputs['Metallic'].default_value = metal
    if tex is not None:
        t = m.node_tree.nodes.new('ShaderNodeTexImage'); t.image = tex; m.node_tree.links.new(t.outputs['Color'], b.inputs['Base Color'])
    return m

def image(name, a):
    """A picture from an array of sRGB rows, bottom row first."""
    h, w = a.shape[:2]; im = bpy.data.images.new(name, w, h, alpha=False); px = np.ones((h, w, 4), np.float32); px[..., :3] = np.clip(a, 0, 1); im.pixels.foreach_set(px.ravel()); im.pack(); return im

def verts(me): a = np.empty(len(me.vertices) * 3); me.vertices.foreach_get('co', a); return a.reshape(-1, 3)
def group_mask(o, name):
    a = np.zeros(len(o.data.vertices), bool); g = o.vertex_groups.get(name)
    if g: 
        for v in o.data.vertices:
            for k in v.groups:
                if k.group == g.index and k.weight > .01: a[v.index] = True
    return a

def keep(o, faces_or_verts, by='verts'):
    """Cuts an object down to the faces whose corners are all in the mask."""
    bm = bmesh.new(); bm.from_mesh(o.data); bm.verts.ensure_lookup_table(); m = faces_or_verts
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if not all(m[v.index] for v in f.verts)], context='FACES'); bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS')
    bm.to_mesh(o.data); bm.free()

def copy(o, name):
    c = o.copy(); c.data = o.data.copy(); c.name = name; bpy.context.collection.objects.link(c)
    if c.data.shape_keys: c.shape_key_clear()
    return c

def new(name, vs, fs, material, uv=None):
    me = bpy.data.meshes.new(name); me.from_pydata([tuple(v) for v in vs], [], fs); me.materials.append(material); o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o)
    for p in me.polygons: p.use_smooth = True
    if uv is not None:
        l = me.uv_layers.new(name='UVMap')
        for p in me.polygons:
            for i in p.loop_indices: l.data[i].uv = uv[me.loops[i].vertex_index]
    return o

def tube(name, pts, r, material, sides=8, closed=False):
    pts = [Vector(p) for p in pts]; vs, fs = [], []; n = len(pts)
    s = None
    for i, p in enumerate(pts):
        a = pts[(i - 1) % n] if closed or i else pts[0]; b = pts[(i + 1) % n] if closed or i < n - 1 else pts[-1]; d = (b - a).normalized(); s = d.orthogonal() if s is None else s - d * s.dot(d); s.normalize(); q = s.cross(d); # carried along, so a ring doesn't twist
        rr = r[i] if hasattr(r, '__len__') else r
        vs += [p + (s * math.cos(k * 2 * math.pi / sides) + q * math.sin(k * 2 * math.pi / sides)) * rr for k in range(sides)]
    for i in range(n if closed else n - 1):
        for k in range(sides): fs.append((i * sides + k, i * sides + (k + 1) % sides, ((i + 1) % n) * sides + (k + 1) % sides, ((i + 1) % n) * sides + k))
    o = new(name, vs, fs, material); fix_normals(o); return o

def weigh(o, rig, f):
    """Weights from a function of position: f(p) -> {bone: share}."""
    o.vertex_groups.clear()
    for v in o.data.vertices:
        for b, w in f(v.co).items():
            if w > .001: (o.vertex_groups.get(b) or o.vertex_groups.new(name=b)).add([v.index], w, 'REPLACE')
    bind(o, rig)
def bind(o, rig):
    for m in list(o.modifiers): o.modifiers.remove(m)
    o.parent = rig; o.matrix_parent_inverse = Matrix(); m = o.modifiers.new('Armature', 'ARMATURE'); m.object = rig
def on_head(p): return {'head': 1.}

def smooth(o, times, factor=.5, mask=None):
    bm = bmesh.new(); bm.from_mesh(o.data); vs = [v for v in bm.verts if not v.is_boundary and (mask is None or mask(v.co))]
    for _ in range(times): bmesh.ops.smooth_vert(bm, verts=vs, factor=factor, use_axis_x=True, use_axis_y=True, use_axis_z=True)
    bm.to_mesh(o.data); bm.free()

# ---------------------------------------------------------------------------------------------- the build
class Person:
    def __init__(s, pid, spec):
        s.id, s.p = pid, spec; bpy.ops.wm.read_homefile(use_empty=True, use_factory_startup=False)
        d = TargetService.get_default_macro_info_dict(); m = dict(spec['m']); r = m.pop('race'); d.update(m); d['race'] = dict(asian=r[0], caucasian=r[1], african=r[2])
        s.base = b = HumanService.create_human(macro_detail_dict=d)
        for n, w in spec.get('t', {}).items():
            for n, w in ([(n, w)] if not n.startswith('x-') else [('l' + n[1:], w[0] if isinstance(w, tuple) else w), ('r' + n[1:], w[1] if isinstance(w, tuple) else w)]):
                path = TargetService.target_full_path(n)
                if path is None: print('[people] no target', n); continue
                TargetService.load_target(b, path, weight=w)
        s.lid = spec.get('face', {}).get('lid', 0.) # how far the lids rest over the eyes: nobody stares
        if s.lid:
            for q in ('left', 'right'): TargetService.load_target(b, os.path.join(LocationService.get_mpfb_data('targets'), 'expression', 'units', 'african' if spec['m']['race'][2] > .5 else 'caucasian', 'eye-%s-closure.target.gz' % q), weight=s.lid)
        TargetService.bake_targets(b)
        for mod in list(b.modifiers): b.modifiers.remove(mod)
        low = verts(b.data)[group_mask(b, 'body')][:, 2].min(); b.data.transform(Matrix.Translation((0, 0, -low)))
        s.rig = HumanService.add_builtin_rig(b, 'game_engine'); s.rig.name = 'Rig'; s.rig.location = (0, 0, 0); b.parent = None
        s.groups = {n: group_mask(b, n) for n in ('body', 'lips', 'fingernails', 'ears', 'scalp', 'helper-tights', 'helper-l-eye', 'helper-r-eye', 'helper-l-eyelashes-1', 'helper-r-eyelashes-1', 'helper-l-eyelashes-2', 'helper-r-eyelashes-2', 'helper-upper-teeth', 'helper-lower-teeth', 'helper-tongue')}
        s.co = verts(b.data); s.J = {k.name: (k.head_local.copy(), k.tail_local.copy()) for k in s.rig.data.bones}
        # The face's landmarks.
        s.eye = [Vector(s.co[s.groups['helper-%s-eye' % q]].mean(0)) for q in 'lr']; e = s.co[s.groups['helper-l-eye']]; s.eye_r = (e.max(0) - e.min(0)).max() / 2
        lp = s.co[s.groups['lips']]; s.lip = (lp.min(0), lp.max(0)); s.k = (s.eye[0].x - s.eye[1].x) / .057
        bd = s.co[s.groups['body']]; hd = bd[bd[:, 2] > s.J['head'][0].z]; s.top = hd[:, 2].max(); s.mid = Vector((0, (hd[:, 1].min() + hd[:, 1].max()) / 2 + .006, s.eye[0].z + .02))
        s.R = s.mid.y - (s.eye[0].y - s.eye_r) # the face's roundness: from its axis to its surface at the eyes
        face = bd[(np.abs(bd[:, 0]) < .006 * s.k) & (bd[:, 1] < s.lip[0][1] + .035) & (bd[:, 2] < s.lip[0][2] - .012 * s.k) & (bd[:, 2] > s.lip[0][2] - .06 * s.k)]; s.chin = s.lip[0][2] - .040 * s.k
        s.tree = s.bvh(['body']); s.dressed = s.bvh(['body', 'helper-tights']); s.out = []; s.keys(); s.eye_bones()
        s.neck_z = s.J['neck_01'][0].z

    def bvh(s, names):
        m = np.zeros(len(s.co), bool)
        for n in names: m |= s.groups[n]
        return BVHTree.FromPolygons([Vector(c) for c in s.co], [p.vertices[:] for p in s.base.data.polygons if all(m[v] for v in p.vertices)])

    def keys(s):
        """The moving face: shapes kept in the model for blinking, talking, smiling and scowling."""
        b = s.base; race = 'african' if s.p['m']['race'][2] > .5 else 'caucasian'; d = os.path.join(LocationService.get_mpfb_data('targets'), 'expression', 'units', race); base = s.co.reshape(-1)
        b.shape_key_add(name='Basis', from_mix=False)
        for name, files in FACE.items():
            total = base.copy()
            for f in files:
                k = TargetService.load_target(b, os.path.join(d, f + '.target.gz'), weight=0, name='tmp'); a = np.empty(len(base)); k.data.foreach_get('co', a); total += (a - base) * (1 - s.lid if 'blink' in name else 1); b.shape_key_remove(b.data.shape_keys.key_blocks['tmp'])
            k = b.shape_key_add(name=name, from_mix=False); k.data.foreach_set('co', total); k.value = 0

    def eye_bones(s):
        bpy.context.view_layer.objects.active = s.rig; bpy.ops.object.mode_set(mode='EDIT')
        for q, e in zip('lr', s.eye):
            b = s.rig.data.edit_bones.new('eye_' + q); b.head = e; b.tail = e + Vector((0, -.03, 0)); b.parent = s.rig.data.edit_bones['head']
        bpy.ops.object.mode_set(mode='OBJECT')

    def add(s, o): s.out.append(o); return o

    def on_face(s, u, z):
        """The point on the skin u metres around from the middle of the face, at a height, and the way it faces."""
        a = u / s.R; d = Vector((math.sin(a), -math.cos(a), 0)); hit = s.tree.ray_cast(Vector((0, s.mid.y, z)) + d * .3, -d); return hit[0], hit[1]

    def face_keys(s, o):
        """Gives hairs that grow on the face its moving shapes: each point goes with the skin nearest to it."""
        me = s.base.data; kd = KDTree(len(s.co)); [kd.insert(c, i) for i, c in enumerate(s.co) if s.groups['body'][i]]; kd.balance(); at = verts(o.data); near = [kd.find_n(Vector(c), 3) for c in at]; ix = np.array([[q[1] for q in n] for n in near]); w = 1 / (np.array([[q[2] for q in n] for n in near]) + 1e-4); w /= w.sum(1, keepdims=True); o.shape_key_add(name='Basis', from_mix=False)
        for name in FACE:
            a = np.empty(len(s.co) * 3); me.shape_keys.key_blocks[name].data.foreach_get('co', a); d = a.reshape(-1, 3) - s.co; k = o.shape_key_add(name=name, from_mix=False); k.data.foreach_set('co', (at + (d[ix] * w[..., None]).sum(1)).ravel()); k.value = 0

    # ------------------------------------------------------------------------------------------ skin
    def head_line(s): return s.neck_z + .02

    def covered(s):
        """Which skin is under the clothes: everything but the head, what the neckline shows, the hands and bare forearms."""
        J, co = s.J, s.co; hide = np.zeros(len(co), bool); sl = max([s.p[k]['sleeve'] or 0 for k in ('top', 'over', 'under') if k in s.p]); neck = max(s.p[k]['neck'] for k in ('top', 'under') if k in s.p); sl = .93 if 'wardrobe' in s.p else sl; v = s.p['top'].get('v', 0) if 'under' not in s.p else 0
        arm = np.zeros(len(co), bool)
        for q, sign in (('l', 1), ('r', -1)):
            sh, el, wr = J['upperarm_' + q][0], J['lowerarm_' + q][0], J['hand_' + q][0]; side = co[:, 0] * sign > sh.x * sign * 1.06 if sign > 0 else co[:, 0] < sh.x * 1.06; side &= co[:, 2] > J['pelvis'][0].z * .62 # not the shins of someone standing wide
            t = s.along(co, q); arm |= side; hide |= side & (t < sl - .045)
        z = s.neck_z + neck - .02; front = np.where(co[:, 1] < J['neck_01'][0].y, 1., 0.); nz = z - front * (.03 + v * 1.25 * np.clip(1 - np.abs(co[:, 0]) / .09, 0, 1)); hide |= ~arm & (co[:, 2] < nz - .012); return hide

    def along(s, co, q):
        """How far down the arm, 0 the shoulder to 1 the wrist, by length."""
        sh, el, wr = [np.array(s.J[k + q][0]) for k in ('upperarm_', 'lowerarm_', 'hand_')]; a, b = el - sh, wr - el; la, lb = np.linalg.norm(a), np.linalg.norm(b); ta = ((co - sh) @ a) / la; tb = ((co - el) @ b) / lb
        return np.where(tb > 0, la + tb, np.minimum(ta, la)) / (la + lb)

    def skin(s):
        o = copy_keys(s.base, 'Body'); mask = s.groups['body'] & ~s.covered(); tex, relief = look.skin(s, mask, s.paint(mask) if 'face_kept' in s.p else None); keep(o, mask); made = lambda n: look.material(n, tex, relief, .56)
        for p in o.data.polygons: p.use_smooth = True
        o.data.materials.clear(); o.data.materials.append(made('Skin_Head')); o.data.materials.append(made('Skin_Body')); z = s.head_line()
        for p in o.data.polygons: p.material_index = 0 if p.center.z > z and abs(p.center.x) < .15 else 1
        tidy(o, s.rig); bind(o, s.rig); return s.add(o)

    def paint(s, mask, N=1536):
        """The skin's picture, painted by where each point sits on this face: brows, lips, cheeks, stubble, lines, freckles, nails."""
        me = s.base.data; uv = np.empty(len(me.loops) * 2); me.uv_layers[0].data.foreach_get('uv', uv); uv = uv.reshape(-1, 2) * N; li = np.empty(len(me.loops), int); me.loops.foreach_get('vertex_index', li)
        att = np.concatenate([s.co, s.groups['lips'][:, None], s.groups['fingernails'][:, None], s.groups['ears'][:, None], s.groups['scalp'][:, None]], 1).astype(np.float32); A = np.zeros((N, N, 7), np.float32); done = np.zeros((N, N), bool)
        for p in me.polygons:
            vs = p.vertices
            if not all(mask[v] for v in vs): continue
            st = p.loop_start
            for tri in ((0, 1, 2), (0, 2, 3))[:len(vs) - 2]:
                q = uv[[st + i for i in tri]]; a = att[li[[st + i for i in tri]]]; x0, y0 = np.maximum(np.floor(q.min(0) - 1.5).astype(int), 0); x1, y1 = np.minimum(np.ceil(q.max(0) + 1.5).astype(int), N - 1)
                if x1 < x0 or y1 < y0: continue
                X, Y = np.meshgrid(np.arange(x0, x1 + 1) + .5, np.arange(y0, y1 + 1) + .5); d = (q[1, 1] - q[2, 1]) * (q[0, 0] - q[2, 0]) + (q[2, 0] - q[1, 0]) * (q[0, 1] - q[2, 1])
                if abs(d) < 1e-9: continue
                w0 = ((q[1, 1] - q[2, 1]) * (X - q[2, 0]) + (q[2, 0] - q[1, 0]) * (Y - q[2, 1])) / d; w1 = ((q[2, 1] - q[0, 1]) * (X - q[2, 0]) + (q[0, 0] - q[2, 0]) * (Y - q[2, 1])) / d; w2 = 1 - w0 - w1; lo = np.minimum(np.minimum(w0, w1), w2)
                inside = lo > -.001; near = (lo > -.6) & ~done[y0:y1+1, x0:x1+1]; use = inside | near; v = w0[..., None] * a[0] + w1[..., None] * a[1] + w2[..., None] * a[2]
                A[y0:y1+1, x0:x1+1][use] = v[use]; done[y0:y1+1, x0:x1+1] |= inside
        p = s.p; x, y, z = A[..., 0], A[..., 1], A[..., 2]; k = s.k; rng = np.random.default_rng(7); base = srgb(p['skin']); c = np.ones((N, N, 3)) * base; e = s.eye[0]; ax = np.abs(x); front = np.clip((s.mid.y - .01 - y) / .03, 0, 1); head = np.clip((z - s.head_line()) / .01, 0, 1)
        def bump(cx, cz, rx, rz): return np.exp(-(((ax - cx) / rx) ** 2 + ((z - cz) / rz) ** 2)) * front
        def mix(c, col, a): return c * (1 - a[..., None]) + np.asarray(col) * a[..., None]
        n1 = blur_noise(rng, N, 48); n2 = blur_noise(rng, N, 9); fine = rng.random((N, N)); c *= (1 + .016 * n1 + .012 * n2)[..., None]
        red = base * np.array([1.06, .74, .68]); lipz = (s.lip[0][2] + s.lip[1][2]) / 2
        c = mix(c, red, .38 * bump(.034 * k, e.z - .036 * k, .018 * k, .015 * k)); c = mix(c, red, .30 * bump(0, e.z - .036 * k, .012 * k, .012 * k)); c = mix(c, red, .35 * np.clip(A[..., 5], 0, 1)); c = mix(c, base * .78, .5 * bump(e.x, e.z - .013 * k, .017 * k, .007 * k)) # cheeks, nose, ears, under the eyes
        c = mix(c, base * .72, .5 * np.clip((s.chin + .004 - z) / .03, 0, 1) * front * (z > s.neck_z - .02)) # under the jaw
        if 'shadow' in p: c = mix(c, srgb(p['shadow']), .55 * bump(e.x, e.z + .011 * k, .018 * k, .007 * k))
        c = mix(c, base * .45, .8 * np.where(z > e.z, 1., .45) * np.exp(-((np.hypot((ax - e.x) / 1.55, z - e.z) - .0098 * k) / .0016) ** 2) * front * (.75 if 'lash' in p else .45)) # the lid's edge
        for zz, a in ((.052, .5), (.061, .45), (.070, .35)): c = mix(c, base * .68, p.get('lines', 0) * a * np.exp(-((z - e.z - zz * k - .0022 * np.cos(x * 60)) / .0011) ** 2) * (ax < .04 * k) * front)
        c = mix(c, base * .66, p.get('lines', 0) * .5 * np.exp(-((ax - .024 * k - (lipz + .024 * k - z) * .55) / .0016) ** 2) * (z < lipz + .028 * k) * (z > lipz - .004) * front) # beside the mouth
        lips = np.clip(A[..., 3] * 1.6 - .5, 0, 1); c = mix(c, srgb(p['lips']), lips * .88); c = mix(c, srgb(p['lips']) * .45, lips * np.exp(-((z - lipz) / .0012) ** 2) * .8)
        jaw = np.clip((lipz + .030 * k - z) / .012, 0, 1) * np.clip((z - s.chin + .008 * k) / .022, 0, 1) * np.clip((s.mid.y + .012 - y) / .02, 0, 1) * (1 - lips) * np.clip((ax + (lipz + .012 * k - z) * 1.2 - .010 * k) / .008 + (z > lipz + .006) * 1.0, 0, 1)
        if 'stubble' in p: c = mix(c, srgb(p['hc']) * .8 + base * .1, jaw * p['stubble'] * (.35 + .65 * (fine > .55)))
        if 'beard' in p: c = mix(c, srgb(p['beard']) * .8, np.clip(jaw * 1.5, 0, 1) * .95)
        if 'freckles' in p: c = mix(c, base * np.array([.72, .55, .42]), np.clip((blur_noise(rng, N, 3) - 1.1) * 1.5, 0, .7) * np.clip(1.6 * bump(.022 * k, e.z - .028 * k, .036 * k, .024 * k), 0, 1))
        if 'scar' in p: c = mix(c, base * 1.18, .9 * np.exp(-((x - .046 * k + (z - e.z - .02) * .5) / .0013) ** 2) * (np.abs(z - e.z - .021 * k) < .012) * front)
        # Brows: an arch of short strokes that thins toward the temple.
        t = (ax - .0125 * k) / (.041 * k); arch = e.z + (.0185 + .0085 * np.sin(np.clip(t, 0, 1) * 2.1) - .0045 * np.clip(t - .7, 0, 1) * 3) * k; half = (.0046 - .0030 * np.clip(t, 0, 1)) * k * p['browk']; body = np.clip(1.25 - np.abs(z - arch) / half, 0, 1) * np.clip(t * 9 + .3, 0, 1) * np.clip((1.02 - t) * 8, 0, 1) * front
        stroke = .5 + .5 * np.sin((ax * 1.0 - z * .55) * 5200 / k + 3 * n2); c = mix(c, srgb(p['brow']), np.clip(body * (.55 + .55 * stroke), 0, .97))
        sc = np.clip(A[..., 6] * 2 - .4, 0, 1) * (0 if p['hair'] == 'fringe' else 1); c = mix(c, srgb(p['hc']) * .75, sc * .9)
        for q, sg in (('l', 1), ('r', -1)):
            side = (x * sg > s.J['hand_l'][0].x - .03)
            for fg in ('index', 'middle', 'ring', 'pinky', 'thumb'):
                for j in (2, 3):
                    a, b = (np.array(v) for v in s.J['%s_0%d_%s' % (fg, j, q)]); d = b - a; d = d / np.linalg.norm(d); r = A[..., :3] - a; al = r @ d; off = np.linalg.norm(r - al[..., None] * d, axis=-1); near = side * np.clip((.015 - off) / .004, 0, 1)
                    c = mix(c, red * .92, near * .30 * np.exp(-(al / .006) ** 2))
                    for o2 in (-.0024, 0, .0024): c = mix(c, base * .55, near * .42 * np.exp(-((al - o2) / .00055) ** 2))
            a, b = np.array(s.J['hand_' + q][0]), np.array(s.J['middle_01_' + q][0]); r = A[..., :3] - b; d = (b - a) / np.linalg.norm(b - a); al = r @ d; c = mix(c, red * .95, side * .22 * np.exp(-(al / .010) ** 2))
        if 'nails' in p: c = mix(c, srgb(p['nails']), np.clip(A[..., 4] * 2 - .6, 0, 1))
        else: c = mix(c, base * np.array([1.12, 1.02, 1.0]), .6 * np.clip(A[..., 4] * 2 - .6, 0, 1))
        return np.clip(c, 0, 1)

    # ------------------------------------------------------------------------------------------ eyes and mouth
    def eyes(s):
        N = 192 if 'face_kept' in s.p else 512; yy, xx = np.mgrid[0:N, 0:N]; r = np.hypot(xx - N / 2 + .5, yy - N / 2 + .5) / (N / 2); a = np.arctan2(yy - N / 2, xx - N / 2); ir = .40; c = np.ones((N, N, 3)) * np.array([.84, .81, .78]) * (1 - .22 * np.clip((r - .55) / .45, 0, 1))[..., None]
        iris = srgb(s.p['iris']); f = (.8 + .35 * np.sin(a * 23) * np.sin(a * 41 + 1) + .5 * (r / ir) * (r < ir * .8))[..., None] * iris; c = np.where((r < ir)[..., None], f, c); c = np.where(((r > ir * .88) & (r < ir * 1.04))[..., None], iris * .35, c); c = np.where((r < ir * .42)[..., None], .015, c); c = np.where((np.hypot(xx - N * .56, yy - N * .60) < N * .028)[..., None], .98, c)
        if N > 192: # fibres that fork and tangle, a paler collar around the pupil, a dark soft rim, a pink inner corner, fine veins
            rg = np.random.default_rng(sum(map(ord, s.id))); ang = (a / (2 * np.pi) + .5); q = np.clip(r / ir, 0, 1); f = np.zeros((N, N))
            for n_, w_ in ((64, .5), (128, .35), (256, .22)):
                t_ = rg.random((6, n_)); u_ = (ang * n_ + 1.2 * np.sin(q * 5 + ang * 40)) % n_; i_ = u_.astype(int) % n_; j_ = np.clip((q * 5).astype(int), 0, 4); fr = u_ - np.floor(u_); g_ = lambda k_: t_[k_, i_] * (1 - fr) + t_[k_, (i_ + 1) % n_] * fr; ff = q * 5 - j_; f += w_ * (g_(j_) * (1 - ff) + g_(j_ + 1) * ff)
            tone = (.45 + 1.05 * f)[..., None] * iris; tone = tone * (1 + .55 * np.exp(-((q - .52) / .10) ** 2))[..., None] + np.array([.10, .06, .02]) * np.exp(-((q - .50) / .13) ** 2)[..., None]; tone = tone * (1 - .72 * np.clip((q - .80) / .20, 0, 1) ** 1.5)[..., None]
            white = np.array([.85, .82, .79]) * (1 - .26 * np.clip((r - .5) / .5, 0, 1))[..., None]; vein = np.clip(1 - np.abs(np.sin(ang * 60 + 5 * np.sin(r * 9 + ang * 14))) * 9, 0, 1) * np.clip((r - .62) / .3, 0, 1); white = white * (1 - .20 * vein[..., None] * np.array([.2, 1, 1])); e_ = np.clip((r - ir * .97) / (ir * .07), 0, 1)[..., None]; c = tone * (1 - e_) + white * e_; p_ = np.clip((r - ir * .36) / (ir * .05), 0, 1)[..., None]; c = np.array([.012, .010, .010]) * (1 - p_) + c * p_
            c = c * (1 - .38 * np.clip((yy / N - .60) / .22, 0, 1))[..., None]; c = np.where((np.hypot(xx - N * .565, yy - N * .605) < N * .022)[..., None], .97, c); c = np.where((np.hypot(xx - N * .44, yy - N * .42) < N * .010)[..., None], .55, c) # the lid's shade, and two lights
        m = mat('Eye', (1, 1, 1), .12, tex=image('eye_' + s.id, c))
        for q, e in zip('lr', s.eye):
            vs, fs, uv, R, S = [], [], [], s.eye_r * .985, 20
            for i in range(13):
                t = math.pi * i / 12
                for j in range(S): u = 2 * math.pi * j / S; d = Vector((math.sin(t) * math.cos(u), -math.cos(t), math.sin(t) * math.sin(u))); vs.append(e + d * R); k = min(1, t / (math.pi / 2)) if t < math.pi / 2 else 1.; k = math.sin(min(t, math.pi / 2)); uv.append((.5 + .5 * k * math.cos(u), .5 + .5 * k * math.sin(u)))
            for i in range(12):
                for j in range(S): fs.append((i * S + j, i * S + (j + 1) % S, (i + 1) * S + (j + 1) % S, (i + 1) * S + j))
            o = new('Eye_' + q, vs, fs, m, uv); fix_normals(o); weigh(o, s.rig, lambda p, b='eye_' + q: {b: 1.}); s.add(o)
        teeth = copy_keys(s.base, 'Teeth'); keep(teeth, s.groups['helper-upper-teeth'] | s.groups['helper-lower-teeth']); dress(teeth, mat('Teeth', rgb('#d9d2c4'), .4)); tidy(teeth, s.rig); bind(teeth, s.rig); s.add(teeth)
        if 'lash' in s.p:
            l = copy_keys(s.base, 'Lashes'); keep(l, (s.groups['helper-l-eyelashes-1'] | s.groups['helper-r-eyelashes-1'] | s.groups['helper-l-eyelashes-2'] | s.groups['helper-r-eyelashes-2']) & (s.co[:, 2] > s.eye[0].z + .001)); dress(l, mat('Lashes', (.012, .009, .009), .9, both=True)); tidy(l, s.rig); bind(l, s.rig); s.add(l)

    def photo_head(s):
        """A photographed head (people_faces.Photo) in place of the sculpted one."""
        import people_faces as faces
        J = s.J; ax = lambda z: Vector((0, float(np.interp(z, [s.neck_z, J['head'][0].z], [J['neck_01'][0].y, J['head'][0].y + .004])), z)); seam = min(s.neck_z + .034, s.eye[0].z - s.p.get('photo_drop', 0.) - .168); h = s.photo = faces.Photo(s.p['photo_head'], [e - Vector((0, 0, s.p.get('photo_drop', 0.))) for e in s.eye], s.top - s.p.get('photo_drop', 0.), seam, s.tree, ax, srgb(s.p['skin']) * s.p.get('photo_tone', 1.), body_tone=srgb(s.p['skin']), **s.p.get('photo_fit', {})); h.materials()
        body = s.out[0]; keep(body, np.array([v.co.z < seam + .004 or abs(v.co.x) > .16 for v in body.data.vertices])); m = body.data.materials[1]; dress(body, m)
        bpy.context.view_layer.objects.active = s.rig; bpy.ops.object.mode_set(mode='EDIT')
        for q, e in zip('lr', h.eye): b = s.rig.data.edit_bones['eye_' + q]; b.head = e; b.tail = e + Vector((0, -.03, 0))
        bpy.ops.object.mode_set(mode='OBJECT'); s.eye = h.eye; nz = s.neck_z; s.mid = s.mid - Vector((0, 0, s.p.get('photo_drop', 0.)))
        kn = KDTree(len(body.data.vertices)); [kn.insert(v.co, v.index) for v in body.data.vertices]; kn.balance(); nb = [v.normal.copy() for v in s.base.data.vertices]; kb_ = KDTree(len(s.co)); [kb_.insert(c, i) for i, c in enumerate(s.co) if s.groups['body'][i]]; kb_.balance(); nn = [] # at the seam it is lit as the body is
        for v in h.skin.data.vertices: t = float(look.step(seam + .006, seam + .050, np.array(v.co.z))); nn.append(tuple((v.normal * t + sum((nb[j] for _, j, _ in kb_.find_n(v.co, 4)), Vector()).normalized() * (1 - t)).normalized()) if t < 1 else tuple(v.normal))
        h.skin.data.normals_split_custom_set_from_vertices(nn)
        weigh(h.skin, s.rig, lambda q: (lambda t: {'head': t, 'neck_01': 1 - t})(max(float(look.step(seam + .01, seam + .06, np.array(q.z))), float(look.step(.0, -.045, np.array(q.y - J['head'][0].y)))))); s.add(h.skin)
        for b, q in zip(h.balls, 'lr'): weigh(b, s.rig, lambda p, k='eye_' + q: {k: 1.}); s.add(b)
        if h.teeth: weigh(h.teeth, s.rig, on_head); s.add(h.teeth)
        g = s.groups['body']; vs = [Vector(c) for c in s.co]; fs = [p.vertices[:] for p in s.base.data.polygons if all(g[v] for v in p.vertices) and (p.center.z < seam or abs(p.center.x) > .16)]; n = len(vs); vs += [v.co.copy() for v in h.skin.data.vertices]; fs += [[n + i for i in p.vertices] for p in h.skin.data.polygons]
        s.tree = BVHTree.FromPolygons(vs, fs)

    def photo_hair(s):
        h = s.photo
        if 'photo_hair' in s.p and h.soft: bm = bmesh.new(); bm.from_mesh(h.soft.data); bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.co.y > s.eye[0].y + .045 or v.co.z > s.eye[0].z + .035], context='VERTS'); bm.to_mesh(h.soft.data); bm.free() # only the lashes and brows of its own
        if 'photo_hair' in s.p: # and its own tied-back hair, under the new, is tucked in
            keys = h.skin.data.shape_keys.key_blocks; 
            for v in h.skin.data.vertices:
                back = s.eye[0].y + float(np.interp(v.co.z - s.eye[0].z, [-.115, -.055, 0], [.106, .132, .150])) * s.k ** .5
                if v.co.y > back and v.co.z > s.eye[0].z - .115:
                    d = Vector((0, back + (v.co.y - back) * .15 - v.co.y, 0))
                    for q in keys: q.data[v.index].co += d
                    v.co += d
        if 'cap' in s.p:
            z0 = s.eye[0].z + .042 * s.k - .002
            if h.soft: bm = bmesh.new(); bm.from_mesh(h.soft.data); bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.co.z > z0], context='VERTS'); bm.to_mesh(h.soft.data); bm.free()
        if h.soft and len(h.soft.data.polygons): weigh(h.soft, s.rig, on_head); s.add(h.soft)
        # the earrings hang from these ears
        c = verts(h.skin.data); z_ = c[:, 2] - s.eye[0].z; ear = c[(z_ < .02) & (z_ > -.075) & (c[:, 1] > s.eye[0].y + .058) & (c[:, 1] < s.eye[0].y + .098) & (c[:, 0] > 0)]; ear = ear[ear[:, 0] > ear[:, 0].max() - .013]; low = ear[ear[:, 2] < ear[:, 2].min() + .006]; s.lobe = Vector((low[:, 0].mean(), low[:, 1].mean(), ear[:, 2].min() + .004))
        if 'photo_hair' in s.p: # a haircut made strand by strand, on this head
            wear = [BVHTree.FromObject(o, bpy.context.evaluated_depsgraph_get()) for o in s.out if o.name in ('Over', 'Top') or o.data.materials and o.data.materials[0].name.split('.')[0] in ('Hood', 'Lapel', 'Collar')]; nz = s.neck_z
            on = lambda o: weigh(o, s.rig, on_head); hang = lambda o: weigh(o, s.rig, lambda q: (lambda t: {'head': 1 - t, 'spine_03': t})(min(.85, max(0, (nz + .05 - q.z) / .13)) if q.z < nz + .05 else 0.))
            for o in (look.braids(s, tube, hang, wear) if s.p['hair'] == 'braids' else look.hair(s, wear, on, hang)): s.add(o)
        if s.p['hair'] == 'own': s.own_hair()
        s.ears()
        if 'cap' in s.p: s.cap(None)

    def own_hair(s):
        """The hair the photographed head came with, made fuller: the scalp's picture gets a dull cloth of its own instead of the skin's, and its loose curls are laid around the head a few times more."""
        h = s.photo; e = s.eye[0]; col = h.col; n = col.shape[0]; uv = h.skin.data.uv_layers[0].data; dark = np.zeros(len(h.skin.data.polygons), bool)
        for p in h.skin.data.polygons:
            c = p.center; u, v = np.mean([uv[i].uv[:] for i in p.loop_indices], 0); dark[p.index] = col[min(n - 1, int(v * n)), min(n - 1, int(u * n))].mean() < .30 and (c.z > e.z + .035 or c.y > e.y + .075) and c.z > s.neck_z + .02
        def only(o, mask): bm = bmesh.new(); bm.from_mesh(o.data); bm.faces.ensure_lookup_table(); bmesh.ops.delete(bm, geom=[f for f in bm.faces if not mask[f.index]], context='FACES'); bm.to_mesh(o.data); bm.free()
        crown = copy_keys(h.skin, 'HairCrown'); only(crown, dark); only(h.skin, ~dark); dress(crown, look.material('HairCrown', look.picture('photo_crown', (col * .8).astype(np.float32), False), None, .97)); bind(crown, s.rig); s.add(crown)
        def closer(o): # its volume is brought in, so the hair frames the face instead of swallowing it
            for keys in ([k.data for k in o.data.shape_keys.key_blocks] if o.data.shape_keys else []) + [o.data.vertices]:
                for v in keys:
                    d = v.co - Vector((0, e.y + .085, e.z + .012)); r = d.length
                    if r > .100 and (v.co.y > e.y + .012 or abs(v.co.x) > .070 or v.co.z > e.z + .060): v.co -= d / r * (r - .100) * .38
        closer(crown); closer(h.soft); soft = h.soft; next(q for q in soft.data.materials[0].node_tree.nodes if q.type == 'BSDF_PRINCIPLED').inputs['Roughness'].default_value = .95; mid = Vector((0, s.mid.y, 0))
        for turn, size, lift in ((.16, 1.0, .000), (-.16, 1.0, .000), (.34, .97, .002), (-.34, .97, .002)):
            o = copy(soft, 'HairMore'); at = Matrix.Translation(mid) @ Matrix.Rotation(turn, 4, 'Z') @ Matrix.Scale(size, 4, Vector((1, 0, 0))) @ Matrix.Translation(-mid); bm = bmesh.new(); bm.from_mesh(o.data)
            bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.co.y < e.y + .035 and v.co.z < e.z + .045 or abs(v.co.x) > .05 and v.co.z < e.z - .03 and v.co.y < e.y + .06], context='VERTS')
            for v in bm.verts: v.co = at @ v.co; v.co.z += lift
            bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.co.y < e.y + .040 and abs(v.co.x) < .075 and v.co.z < e.z + .062], context='VERTS'); bm.to_mesh(o.data); bm.free(); weigh(o, s.rig, on_head); s.add(o)

    # ------------------------------------------------------------------------------------------ clothes
    def cloth(s, name, spec, part):
        """A garment cut from the body's own clothing shell with clean hems, held off the skin and loosened."""
        o = copy(s.base, name); keep(o, s.groups['helper-tights']); J = s.J; bm = bmesh.new(); bm.from_mesh(o.data)
        def cut(at, n, where, drop):
            """Slices along a plane inside a region, then drops what's on the plane's far side there."""
            g = [f for f in bm.faces if where(f.calc_center_median())]; es = {e for f in g for e in f.edges}; vs = {v for f in g for v in f.verts}
            bmesh.ops.bisect_plane(bm, geom=list(g) + list(es) + list(vs), plane_co=at, plane_no=n, dist=1e-5); bmesh.ops.delete(bm, geom=[f for f in bm.faces if where(f.calc_center_median()) and (f.calc_center_median() - at).dot(n) > 0], context='FACES')
        shx = J['upperarm_l'][0].x; hip = J['pelvis'][0].z; everywhere = lambda c: True
        def near_arm(p, r=.11):
            for q in 'lr':
                a, b, c = J['upperarm_' + q][0], J['lowerarm_' + q][0], J['hand_' + q][1]
                for m, n in ((a, b), (b, c)):
                    d = n - m; t = max(0, min(1, (p - m).dot(d) / d.length_squared))
                    if (p - m - d * t).length < r: return True
            return False
        if part == 'top':
            inner = 'over' in s.p and spec is not s.p['over']; sl = spec['sleeve'] if not inner or s.p['over']['sleeve'] is None or spec['sleeve'] > .7 else .10 # nothing of it to poke through the sleeve over it
            for q, sg in (('l', 1), ('r', -1)):
                a, b, c = J['upperarm_' + q][0], J['lowerarm_' + q][0], J['hand_' + q][0]; la, lb = (b - a).length, (c - b).length; arm = lambda p, sg=sg: p.x * sg > shx * (1.02 if sl is None else 1.05)
                if sl is None: cut(a + Vector((sg * .012, 0, 0)), Vector((sg, 0, -.25)).normalized(), lambda p, sg=sg: p.x * sg > shx * .8 and near_arm(p), 1); continue
                d = sl * (la + lb); at, n = (a + (b - a).normalized() * d, (b - a).normalized()) if d < la else (b + (c - b).normalized() * (d - la), (c - b).normalized()); cut(at, n, arm, 1)
            hem = hip - (.055 if spec is s.p.get('over') else -.045 if inner else .035 if spec is s.p['top'] else -.02); cut(Vector((0, 0, hem)), Vector((0, 0, -1)), lambda p: p.z < J['spine_02'][0].z and not near_arm(p), 1)
            nk = Vector((0, J['neck_01'][0].y, s.neck_z + spec['neck'])); cut(nk, Vector((0, -.42, 1)).normalized(), lambda p: abs(p.x) < shx * .92 and p.z > s.neck_z - .16, 1)
            v = spec.get('v')
            if v:
                for sg in (1, -1): cut_v(bm, sg, s.neck_z + spec['neck'] - .02 - v, v, nk.y)
            op = spec.get('open')
            if op:
                zt = s.neck_z + spec['neck']; zb = hem + (zt - hem) * spec.get('close', 0.); ahead = lambda f: f.calc_center_median().y < J['spine_02'][0].y - .02 # closed up to zb, then opening to op each side at the neck
                for sg in (1, -1): g = [f for f in bm.faces if ahead(f) and abs(f.calc_center_median().x) < shx]; bmesh.ops.bisect_plane(bm, geom=g + list({e for f in g for e in f.edges}) + list({q for f in g for q in f.verts}), plane_co=Vector((0, 0, zb)), plane_no=Vector((sg * (zt - zb), 0, -op)).normalized(), dist=1e-5)
                bmesh.ops.delete(bm, geom=[f for f in bm.faces if ahead(f) and (lambda c: c.z > zb and abs(c.x) < op * (c.z - zb) / (zt - zb))(f.calc_center_median())], context='FACES')
        elif part == 'legs':
            cut(Vector((0, 0, hip + .035)), Vector((0, 0, 1)), everywhere, 1); cut(Vector((0, 0, spec.get('bottom', .055))), Vector((0, 0, -1)), everywhere, 1)
        elif part == 'shoe':
            cut(Vector((0, 0, s.p.get('high', .095))), Vector((0, 0, 1)), everywhere, 1)
        bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS'); bm.normal_update(); th = spec['th']
        ank = J['foot_l'][0].z
        for v in bm.verts:
            t = th
            if part == 'legs' and v.co.z > hip - .14: t *= .35
            elif part == 'legs' and 'slim' not in spec: t *= 1 + .9 * max(0, 1 - v.co.z / .42) # trousers hang wider at the shin
            if part == 'top' and v.co.z < hip + .16 and abs(v.co.x) < shx * 1.2: t += .007
            v.co += v.normal * t
        bm.to_mesh(o.data); bm.free(); smooth(o, (9 if spec is s.p.get('over') or 'gear' in s.p else 6) if part == 'top' else 3, .45)
        # Clothes hang and fold a little; nothing may sink back into the body.
        tight = s.dressed; hem_z = .06
        for v in o.data.vertices:
            n = v.normal.copy(); f = noise.noise(Vector((v.co.x * 9, v.co.y * 9, v.co.z * 26))) * .5 + noise.noise(v.co * 34) * .25; v.co += n * f * min(.006, th * .35)
            hit, nn, _, dist = tight.find_nearest(v.co)
            if hit is not None:
                gap = (v.co - hit).dot(nn)
                if gap < th * .55: v.co += nn * (th * .55 - gap)
        if part == 'top' and spec['sleeve']:
            co = verts(o.data); arm = np.abs(co[:, 0]) > shx * 1.12
            for q, sg in (('l', 1), ('r', -1)):
                t = s.along(co, q); el = J['lowerarm_' + q][0]; end = spec['sleeve']
                for i in np.nonzero(arm & (co[:, 0] * sg > 0))[0]:
                    v = o.data.vertices[int(i)]; hit, nn, _, dist = s.tree.find_nearest(v.co)
                    if hit is None: continue
                    cap = th * .45 + (.013 if t[i] < .4 else .013 - .007 * min(1, (t[i] - .4) / .5)); cuff = .0022 if spec['sleeve'] > .7 and end - .055 < t[i] else 0; d = (v.co - hit); gap = d.length
                    crease = .0035 * math.sin((t[i] - .5) * 95 + 2.5 * math.atan2(v.co.y - el.y, v.co.z - el.z)) * math.exp(-((t[i] - .53) / .10) ** 2) + .002 * math.sin(t[i] * 70 + 3 * noise.noise(v.co * 12)) * (t[i] > .72)
                    v.co = hit + d.normalized() * (min(gap, cap) + cuff + (0 if cuff else crease))
        if part == 'shoe':
            for v in o.data.vertices: v.co.z = max(v.co.z, 0.004)
            smooth(o, 6, .5, lambda c: c.z > .02); 
            for v in o.data.vertices: v.co.z = max(v.co.z - .002, .0)
        for q in o.data.polygons: q.use_smooth = True
        look.garment(s, o, spec, part, spec.get('flat', name)); so = o.modifiers.new('S', 'SOLIDIFY'); so.thickness = min(.004, th * .5); so.offset = -1; so.use_rim = True; apply(o, so); tidy(o, s.rig); bind(o, s.rig); return s.add(o)

    def tuck(s, o, over, rings=2):
        """Takes away what lies hidden under a garment, all but its edge, so nothing can poke through."""
        t = BVHTree.FromObject(over, bpy.context.evaluated_depsgraph_get()); bm = bmesh.new(); bm.from_mesh(o.data); hid = set()
        for f in bm.faces:
            c = f.calc_center_median(); q, n, _, dist = t.find_nearest(c)
            if dist < .04 and abs((c - q).normalized().dot(n)) > .94: hid.add(f)
        for _ in range(rings): hid -= {f for f in hid if any(g not in hid for e in f.edges for g in e.link_faces)}
        bmesh.ops.delete(bm, geom=list(hid), context='FACES'); bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS'); bm.to_mesh(o.data); bm.free()

    def bought(s):
        """Ready-made clothes (wardrobe.py) fitted to this body as it stands, over a plain tee, with shoes of our own."""
        import garments, wardrobe
        g = s.groups['body']; ix = np.nonzero(g)[0]; to = np.full(len(g), -1); to[ix] = np.arange(len(ix)); names = [b.name for b in s.rig.data.bones]; at = {n: i for i, n in enumerate(names)}; gn = {q.index: at[q.name] for q in s.base.vertex_groups if q.name in at}; W = np.zeros((len(ix), len(names)))
        for i, v in enumerate(ix):
            for q in s.base.data.vertices[int(v)].groups:
                if q.group in gn: W[i, gn[q.group]] = q.weight
        W /= np.maximum(W.sum(1, keepdims=True), 1e-9); tri = [[to[p.vertices[0]], to[p.vertices[i]], to[p.vertices[i + 1]]] for p in s.base.data.polygons if all(g[v] for v in p.vertices) for i in range(1, len(p.vertices) - 1)]; J = {n: (tuple(a), tuple(b)) for n, (a, b) in s.J.items()}
        # she stands as the clothes were cut to hang, is dressed, and goes back to the way she is built
        hung, J2, M = garments.arms_as(s.co[ix], W, names, J, *wardrobe.HANG[s.p['wardrobe']]); her = garments.Body(hung, tri, W, names, J2); q = her.trunk[np.abs(her.trunk[:, 2] - J['spine_02'][0][2]) < .012]; her.mid = np.array([0., (q[:, 1].min() + q[:, 1].max()) / 2]); her.waist = J['spine_02'][0][2] + .02
        q = s.co[ix]; q = q[(np.abs(q[:, 0]) < .012) & (q[:, 2] > .5) & (q[:, 2] < J['pelvis'][0][2])]; her.crotch = q[:, 2].min(); print('[people] crotch %.3f waist %.3f shoulder %s wrist %s middle %.3f' % (her.crotch, her.waist, np.round(her.sh, 3), np.round(her.wr, 3), her.mid[1]))
        s.cloth('Top', s.p['top'], 'top')
        for o in getattr(wardrobe, s.p['wardrobe'])(her):
            stem = 'Wear_' + o.name.split('.')[0]; garments.pictures(o, stem, None, wardrobe.TINT.get(s.p['wardrobe']), .86); o.name = stem; w = garments.carry(o, hung, W, names, 22, J['upperarm_l'][0][2] - .15, next((k for k in ('Jacket', 'LongTop') if o.name.startswith('Wear_' + k)), None)); garments.back(o, w, M); bind(o, s.rig); s.add(o)
        tee = next(o for o in s.out if o.name.startswith('Top')); z = J['upperarm_l'][0][2]; keep(tee, np.array([abs(v.co.x) < .085 and v.co.z > z - .06 and v.co.y < J['neck_01'][0][1] for v in tee.data.vertices])) # only what the collar shows of it
        if s.p['wardrobe'] == 'casual': s.out.remove(tee); bpy.data.objects.remove(tee)
        s.cloth('Shoes', dict(s.p['shoe'], th=.011, rough=.55), 'shoe')

    def clothes(s):
        p = s.p
        if 'wardrobe' in p: return s.bought()
        if 'under' in p: s.cloth('Under', p['under'], 'top')
        s.cloth('Top', p['top'], 'top')
        if 'under' in p: s.tuck(s.out[-2], s.out[-1])
        if 'over' in p:
            top = s.out[-1]; s.cloth('Over', p['over'], 'top'); s.tuck(top, s.out[-1], 7 if p['over']['sleeve'] is None else 4)
        outer = s.out[-1]; s.cloth('Legs', p['legs'], 'legs'); s.tuck(s.out[-1], outer, 3)
        s.cloth('Shoes', dict(p['shoe'], th=.011, rough=.55, **({'flat': 'RiderBoot'} if 'gear' in p else {})), 'shoe')
        J = s.J; belly = lambda q: {'spine_03': 1.}
        def chest(x, z, off):
            h = [t.ray_cast(Vector((x, -1, z)), Vector((0, 1, 0)))[0] for t in (BVHTree.FromObject(o, bpy.context.evaluated_depsgraph_get()) for o in s.out if o.name in ('Top', 'Under', 'Body'))]; ys = [q.y for q in h if q is not None]; return Vector((x, (min(ys) if ys else -.1) - off, z))
        if 'tie' in p:
            z0 = s.neck_z - .035; rows = []
            for i in range(12): t = i / 11; z = z0 - t * .36; w = .019 if i == 0 else .013 + .022 * t if i < 11 else .004; c = chest(0, z, .006); rows += [c + Vector((-w, .003, 0)), c + Vector((0, -.004, 0)), c + Vector((w, .003, 0))]
            o = new('Tie', rows, [(3*i+j, 3*i+j+1, 3*i+j+4, 3*i+j+3) for i in range(11) for j in range(2)], mat('Tie', rgb(p['tie']), .5, both=True)); wts(o, s, ['Top']); s.add(o)
        tree = lambda *names: [BVHTree.FromObject(o, bpy.context.evaluated_depsgraph_get()) for o in s.out if o.name in names]; outer = 'Over' if 'over' in p else 'Top'; wear = p.get('over', p['top']); near = lambda o: weigh(o, s.rig, lambda q: {'spine_03': .7, 'neck_01': .3})
        def sewn(o, on): smooth(o, 4, .5); so = o.modifiers.new('S', 'SOLIDIFY'); so.thickness = .0022; so.offset = 0; apply(o, so); smooth(o, 1, .3); wts(o, s, [on]) if on else near(o); s.add(o)
        plain = lambda n, spec, k=1.: mat(n, tuple(min(1, q * k) for q in rgb(spec['c'])), spec.get('rough', .86), both=True); hem = lambda spec: J['pelvis'][0].z - (.055 if spec is p.get('over') else .035)
        if 'chain' in p: o = look.chain(s, new, mat('Gold', rgb(p['chain']), .25, 1.), [s.tree] + tree('Top')); wts(o, s, ['Body']); s.add(o) # it goes with the neck it lies on
        if 'hood' in p:
            parts = look.hood(s, new, plain('Hood', wear, .92), [s.tree] + tree('Top', 'Over'), tube, mat('Cord', rgb('#d9d6cf'), .8)); sewn(parts[0], None)
            for o in parts[1:]: wts(o, s, [outer]); s.add(o)
        if p['top'].get('kind') in ('shirt', 'flannel'):
            sewn(look.collar(s, new, plain('Collar', p['top'], 1.06), [s.tree] + tree('Top')), None)
            if 'tie' not in p or True:
                top = s.neck_z + p['top']['neck'] - .035
                for i in range(6):
                    if 'over' in p and i > 2: break
                    c = chest(0, top - i * .078, .0012); o = ball('Button', Vector((0, 0, 0)), .0052, mat('Button', rgb('#e8e2d4'), .4)); o.data.transform(Matrix.Translation(c) @ Matrix.Diagonal((1, .38, 1, 1))); 
                    if 'tie' in p: bpy.data.objects.remove(o); continue
                    wts(o, s, ['Top']); s.add(o)
        if wear.get('kind') in ('blazer', 'moto') and 'open' in wear:
            for o in look.lapels(s, new, plain('Lapel', wear, 1.05), tree(outer)[0], wear, hem(wear), .066 if wear['kind'] == 'blazer' else .058, wear['kind'] == 'blazer'): sewn(o, outer)
            if wear['kind'] == 'blazer':
                z = hem(wear) + (s.neck_z + wear['neck'] - hem(wear)) * wear['close'] - .012; hit = tree('Over')[0].ray_cast(Vector((.004, -1, z)), Vector((0, 1, 0)))[0]; o = ball('Button', Vector((0, 0, 0)), .0088, mat('Button', rgb('#15151f'), .35)); o.data.transform(Matrix.Translation(hit + Vector((0, -.002, 0))) @ Matrix.Diagonal((1, .35, 1, 1))); wts(o, s, ['Over']); s.add(o)
        elif wear.get('kind') == 'moto': sewn(look.collar(s, new, plain('Collar', wear, 1.1), [s.tree] + tree('Top'), .034, .012, .0, .10), None)
        if 'badge' in p: # a hospital badge on a clip at the chest
            c = chest(-.088, s.neck_z - .185, .006); q = [c + Vector((x * .027, -.001, z * .041)) for x, z in ((-1, -1), (1, -1), (1, 1), (-1, 1))]; o = new('Badge', q, [(0, 1, 2, 3)], mat('Badge', rgb('#f2f2ee'), .3, both=True)); wts(o, s, ['Top']); s.add(o); q = [c + Vector((x * .022, -.0018, .010 + z * .017)) for x, z in ((-1, -1), (0, -1), (0, 1), (-1, 1))]; o = new('Badge2', q, [(0, 1, 2, 3)], mat('BadgeInk', rgb('#35506e'), .3, both=True)); wts(o, s, ['Top']); s.add(o)

    # ------------------------------------------------------------------------------------------ hair
    def shell(s, u, el):
        """The head's surface in a direction: u around (0 the face, + the left), el up from level."""
        d = Vector((math.sin(u) * math.cos(el), -math.cos(u) * math.cos(el), math.sin(el))); hit = s.tree.ray_cast(s.mid + d * .35, -d)
        return (hit[0] if hit[0] is not None else s.mid + d * .09), d

    def past_ear(s, u, z):
        """How far out hair must hang at this height to cover the ear instead of cutting through it."""
        e = s.co[s.groups['ears']]; lo, hi = e[:, 2].min(), e[:, 2].max(); a = abs(u); side = max(0, 1 - abs(a - 1.75) / .75); up = max(0, min(1, (z - lo + .035) / .03)) * max(0, min(1, (hi + .03 - z) / .03)); return (np.abs(e[:, 0]).max() + .005) * min(1, side * 1.8) * up

    def hair(s):
        """Strand by strand (people_look); Walt's fringe keeps the shell he was made with."""
        p, k = s.p, s.k; nz = s.neck_z; wear = [BVHTree.FromObject(o, bpy.context.evaluated_depsgraph_get()) for o in s.out if o.name in ('Over', 'Top') or o.data.materials and o.data.materials[0].name.split('.')[0] in ('Hood', 'Lapel', 'Collar')]
        on = lambda o: weigh(o, s.rig, on_head); hang = lambda o: weigh(o, s.rig, lambda q: (lambda t: {'head': 1 - t, 'spine_03': t})(min(.85, max(0, (nz + .05 - q.z) / .13)) if q.z < nz + .05 else 0.))
        if p['hair'] == 'fringe': return s.fringe()
        look.brows(s, lambda o: s.add(o) and on(o), s.face_keys); made = [s.add(o) for o in (look.braids(s, tube, hang, wear) if p['hair'] == 'braids' else look.hair(s, wear, on, hang))]
        if 'beard' in p: look.beard(s, p['beard'], lambda o: s.add(o) and on(o), s.face_keys)
        s.ears(); s.cap(made[0]) if 'cap' in p else None

    def ears(s):
        p = s.p; gold = lambda c: mat('Metal', rgb(c), .22, 1.); ears = s.co[s.groups['ears']]; el = ears[ears[:, 0] > 0]; low = el[el[:, 2] < el[:, 2].min() + .006]; lobe = Vector((low[:, 0].mean(), low[:, 1].mean(), el[:, 2].min() + .004)); lobe = getattr(s, 'lobe', lobe)
        for sg in (1, -1):
            at = Vector((lobe.x * sg, lobe.y, lobe.z))
            if 'hoops' in p: o = tube('Hoop', [at + Vector((sg * .002, math.sin(a) * .015, -.015 + math.cos(a) * .015)) for a in np.linspace(0, 2 * math.pi, 28, endpoint=False)], .0011, gold(p['hoops']), 6, True); weigh(o, s.rig, on_head); s.add(o)
            if 'studs' in p: o = ball('Stud', at + Vector((sg * .003, -.002, .001)), .0032, gold(p['studs'])); weigh(o, s.rig, on_head); s.add(o)

    def fringe(s):
        style, p, k = s.p['hair'], s.p, s.k; rng = np.random.default_rng(3); N = 256; st = np.repeat(rng.random((1, N)) * .5 + rng.random((1, N // 8)).repeat(8, 1) * .5, N, 0); st = (st + np.roll(st, 1, 1)) / 2; grad = np.linspace(1.08, .72, N)[::-1, None]; tex = image('hair_' + s.id, (srgb(p['hc']) * ((.78 + .42 * st) * grad)[..., None]))
        m = mat('Hair', (1, 1, 1), .55, tex=tex, both=True); U, V = 96, 26; long = style in ('long', 'bob', 'braids')
        def line(u):
            """The hairline: high on the forehead, down in front of the ears, low at the nape (elevation in radians)."""
            a = abs(u); f = np.interp(a, [0, .45, .85, 1.12, 1.45, 1.75, 2.2, math.pi], [.62, .60, .42, .02, -.10, -.18, -.50, -.62])
            return f + (.03 * math.sin(u * 19) + .02 * math.sin(u * 37 + 1)) * (0 if long else 1)
        def thick(u, v):
            a = abs(u); t = {'short': .011, 'swept': .0125, 'fringe': .012, 'long': .021, 'bob': .023, 'braids': .013, 'curls': .030}[style] * k; lock = 1 + .20 * math.sin(u * 14 + 2.2 * v) + .13 * math.sin(u * 31 + 1.3 - 3 * v)
            if style == 'swept': t *= 1 + 1.25 * max(0, math.cos(u)) * (1 - abs(v - .55)); lock = 1 + .28 * math.sin(u * 16 + 5 * v)
            if style == 'curls': q = Vector((math.sin(u) * 9, math.cos(u) * 9, v * 11)); lock = 1 + .55 * noise.noise(q) + .30 * noise.noise(q * 2.3)
            if style == 'short': lock = 1 + .30 * noise.noise(Vector((math.sin(u) * 6, math.cos(u) * 6, v * 9)))
            crown = min(1, v / .3); lock = 1 + (lock - 1) * crown; base = {'swept': .0165}.get(style, t / k) * k; t = base + (t - base) * crown # one height where every lock meets
            edge = min(1, (1 - v) / (.34 if a > 1.2 else .2)) ** .7 if not long or a < 1.0 else 1
            if style == 'fringe': edge *= min(1, max(0, (a - 1.15) / .35)) * min(1, max(0, (.30 - (math.pi / 2 + (line(u) - math.pi / 2) * v)) / .22))
            return max(.0015, t * lock * edge)
        vs, fs, uv = [], [], []
        for i in range(U + 1):
            u = -math.pi + 2 * math.pi * i / U; lo = line(u); vm = 1.
            for j in range(V):
                v = j / (V - 1); el = math.pi / 2 + (lo - math.pi / 2) * v; q, d = s.shell(u, el); w = q + d * thick(u, v)
                if style == 'fringe' and (abs(u) < 1.17 or el > .29): w = q - d * .006
                vs.append(w); uv.append((i / U * 5, 1 - v * .6))
        for i in range(U):
            for j in range(V - 1): fs.append((i * V + j, i * V + j + 1, (i + 1) * V + j + 1, (i + 1) * V + j))
        cap = new('Hair', vs, fs, m, uv); fix_normals(cap); weigh(cap, s.rig, on_head); s.add(cap)
        if style in ('long', 'bob'): s.curtain(m, style)
        if style == 'braids': s.braids(m)
        gold = lambda c: mat('Metal', rgb(c), .22, 1.)
        ears = s.co[s.groups['ears']]; el = ears[ears[:, 0] > 0]; lobe = Vector((el[:, 0].mean() + .004, el[:, 1].mean() - .006, el[:, 2].min() + .004))
        for sg in (1, -1):
            at = Vector((lobe.x * sg, lobe.y, lobe.z))
            if 'hoops' in p: o = tube('Hoop', [at + Vector((sg * .003, math.sin(a) * .017, -.017 - math.cos(a) * -.017)) for a in np.linspace(0, 2 * math.pi, 28, endpoint=False)], .0016, gold(p['hoops']), 6, True); weigh(o, s.rig, on_head); s.add(o)
            if 'studs' in p: o = ball('Stud', at + Vector((sg * .004, -.002, 0)), .0048, gold(p['studs'])); weigh(o, s.rig, on_head); s.add(o)
        if 'beard' in p: s.whiskers(p['beard'], True)
        if 'mustache' in p: s.whiskers(p['mustache'], False)
        if 'glasses' in p: s.glasses(gold(p['glasses']))
        if 'cap' in p: s.cap(cap)

    def curtain(s, m, style):
        """Hair that hangs: from the sides and back of the head, past the ears, over the shoulders."""
        k = s.k; rng = np.random.default_rng(5); U, V = 74, 34; hem = s.chin - .012 * k if style == 'bob' else s.neck_z - .165; start = s.mid.z + .045 * k; body = s.dressed; vs, fs, uv = [], [], []; layers = 2
        over = BVHTree.FromObject(next(o for o in s.out if o.name == ('Over' if 'over' in s.p else 'Top')), bpy.context.evaluated_depsgraph_get())
        for L in range(layers):
            off = len(vs); lim = 1.02 if L == 0 else 1.2
            for i in range(U + 1):
                f = i / U; u = lim + (2 * math.pi - 2 * lim) * f; uu = u if u <= math.pi else u - 2 * math.pi; tip = hem + .018 * math.sin(u * 9 + L * 2) + .012 * rng.random() + (.035 if L else 0) - (.02 * (1 - abs(math.cos(u))) if style == 'long' else 0); prev = None; wave = .0
                for j in range(V):
                    v = j / (V - 1); z = start + (tip - start) * v; el = math.atan2(z - s.mid.z, .095); q, d = s.shell(uu, max(el, -.12)); flat = Vector((d.x, d.y, 0)).normalized(); r = Vector((q.x - s.mid.x, q.y - s.mid.y, 0)).length + (.021 - .009 * L) * k * min(1, .35 + v * 4.5) * (1 + .16 * math.sin(u * 14) + .1 * math.sin(u * 29 + 2))
                    if style == 'bob': r += .012 * math.sin(min(1, v * 1.15) * math.pi) - .014 * max(0, v - .8) * 5
                    else: r += .010 * math.sin(v * 9 + u * 2) * v + .012 * v
                    r = max(r, s.past_ear(uu, z) + .004 * (1 - L)); w = Vector((s.mid.x + flat.x * r, s.mid.y + flat.y * r, z))
                    if prev is not None and z < s.mid.z - .06: w.x = prev.x + (w.x - prev.x) * .8; w.y = prev.y + (w.y - prev.y) * .8
                    for tree in ((body, over) if z < s.neck_z + .06 else ()):
                        h, n, _, dist = tree.find_nearest(w)
                        if h is not None and (w - h).dot(n) < .010: w = h + n * (.010 + .004 * (1 - L))
                    prev = w; vs.append(w); uv.append((f * 5, 1 - v))
            for i in range(U):
                for j in range(V - 1): a = off + i * V + j; fs.append((a, a + 1, a + V + 1, a + V))
        o = new('HairLong', vs, fs, m, uv); fix_normals(o); nz = s.neck_z
        weigh(o, s.rig, lambda q: (lambda t: {'head': 1 - t, 'spine_03': t})(min(.85, max(0, (nz + .05 - q.z) / .13)))); s.add(o)

    def braids(s, m):
        k = s.k; rng = np.random.default_rng(9); ob = BVHTree.FromObject(next(o for o in s.out if o.name == 'Top'), bpy.context.evaluated_depsgraph_get()); nz = s.neck_z
        for i in range(34):
            u = 1.0 + (2 * math.pi - 2.0) * i / 33; u += rng.uniform(-.03, .03); uu = u if u <= math.pi else u - 2 * math.pi; q, d = s.shell(uu, .30 + rng.uniform(-.06, .1)); pts, r = [], []; end = nz - .13 + rng.uniform(-.03, .05); zs = np.linspace(q.z + .012, end, 40); prev = None
            for j, z in enumerate(zs):
                el = max(-.12, math.atan2(z - s.mid.z, .095)); h0, dd = s.shell(uu, el); fl = Vector((dd.x, dd.y, 0)).normalized(); rad = max(Vector((h0.x - s.mid.x, h0.y - s.mid.y, 0)).length + (.013 * min(1, .1 + j / 6)) * k + (i % 3) * .003, s.past_ear(uu, z)); w = Vector((s.mid.x + fl.x * rad, s.mid.y + fl.y * rad, z))
                pts.append(w); r.append((.0052 + .0014 * math.sin(j * 1.9)) * (1 if j < 37 else .7))
            for _ in range(8): # they drape: smoothed, then lifted off the shoulders, a few times over
                pts = [pts[0], pts[1]] + [(pts[j - 1] + pts[j] * 2 + pts[min(j + 1, 39)]) / 4 for j in range(2, 40)]
                for j in range(6, 40):
                    h, n, _, _ = ob.find_nearest(pts[j])
                    if h is not None and (pts[j] - h).dot(n) < .010: pts[j] = pts[j] + n * (.010 - (pts[j] - h).dot(n))
            o = tube('Braid', pts, r, m, 6); weigh(o, s.rig, lambda q: (lambda t: {'head': 1 - t, 'spine_03': t})(min(.85, max(0, (nz + .05 - q.z) / .13)))); s.add(o)

    def whiskers(s, color, full):
        """A beard or a mustache: the face's own surface there, raised and roughened."""
        o = copy_keys(s.base, 'Beard'); k = s.k; lipz = (s.lip[0][2] + s.lip[1][2]) / 2; ly = s.lip[0][1]; top = s.lip[1][2]; co = s.co; ax = np.abs(co[:, 0]); lipw = s.lip[1][0]; notlip = ~s.groups['lips'] & ~s.groups['ears'] & s.groups['body']
        must = (co[:, 2] > lipz) & (co[:, 2] < top + .015 * k) & (ax < lipw * 1.15) & (co[:, 1] < ly + .022)
        m = must
        if full: m = must | ((co[:, 2] < lipz + .018 * k + .9 * np.clip(ax - lipw, 0, .03)) & (co[:, 2] > s.chin - .022 * k) & (co[:, 1] < s.mid.y + .004) & ((ax > lipw * 1.02) | (co[:, 2] < s.lip[0][2] - .003)))
        m &= notlip; bm = bmesh.new(); bm.from_mesh(o.data); bm.free(); keep(o, m); up = .0085 * k if full else .0075 * k
        bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.subdivide_edges(bm, edges=bm.edges[:], cuts=1, use_grid_fill=True); bm.normal_update(); lay = bm.verts.layers.shape; mv = {}
        for v in bm.verts:
            if v.is_boundary: mv[v] = v.normal * .0008
            else: mv[v] = v.normal * up * (.8 + .7 * noise.noise(v.co * 260)) + Vector((0, 0, -.002 * k))
        for v, q in mv.items():
            for l in lay.values(): v[l] = v[l] + q
            v.co += q
        bm.to_mesh(o.data); bm.free(); dress(o, mat('Whiskers', rgb(color), .95, both=True)); tidy(o, s.rig); bind(o, s.rig); s.add(o)

    def glasses(s, m):
        k = s.k; w, h = .024 * k, .018 * k; fy = min(s.eye[0].y, s.eye[1].y) - s.eye_r - .012; z = s.eye[0].z - .002; ears = s.co[s.groups['ears']]; ex = s.shell(1.35, .0)[0].x + .002
        for sg, e in ((1, s.eye[0]), (-1, s.eye[1])):
            c = Vector((e.x * 1.06, fy, z)); pts = [c + Vector((math.copysign(abs(math.cos(a)) ** .6, math.cos(a)) * w, 0, math.copysign(abs(math.sin(a)) ** .6, math.sin(a)) * h)) for a in np.linspace(0, 2 * math.pi, 36, endpoint=False)]
            for o in (tube('Glasses', pts, .0014, m, 6, True), tube('Glasses', [c + Vector((sg * w, 0, .006)), Vector((sg * (c.x * sg + w + .006), fy + .008, z + .006)), Vector((sg * (ex + .003), s.mid.y - .035, z + .005)), Vector((sg * (ex + .006), s.mid.y + .010, z + .004)), Vector((sg * (ex + .004), s.mid.y + .030, z - .012))], .0014, m, 6)): weigh(o, s.rig, on_head); s.add(o)
        o = tube('Glasses', [(s.eye[1].x * 1.06 + w, fy, z + .004), (0, fy - .003, z + .008), (s.eye[0].x * 1.06 - w, fy, z + .004)], .0014, m, 6); weigh(o, s.rig, on_head); s.add(o)

    def cap(s, hair):
        k = s.k; vs, fs = [], []; U, V = 48, 12; m = mat('Cap', rgb(s.p['cap']), .85, both=True); brim = mat('CapBrim', tuple(q * .55 for q in rgb(s.p['cap'])), .85, both=True); z0 = s.eye[0].z + .042 * k
        for v in hair.data.vertices if hair else (): # the hair under it lies flat
            if v.co.z > z0 - .004: q = (v.co - s.mid); v.co = s.mid + q * .955
        for i in range(U):
            u = 2 * math.pi * i / U - math.pi
            for j in range(V):
                t = j / (V - 1); el = math.pi / 2 * (1 - t) + t * math.atan2(z0 - s.mid.z + (.0 if abs(u) < 1.4 else -.006), .1); q, d = s.shell(u, el); up = .019 - .006 * t ** 3 + .010 * math.sin(min(1, t * 1.25) * math.pi) * max(0, math.cos(u)) ** 2; vs.append(q + d * up * k)
        for _ in range(10 if 'photo_head' in s.p else 0): # drawn even over whatever is under it
            W = np.array(vs, float).reshape(U, V, 3); W2 = W.copy(); W2[:, 1:-1] = W[:, 1:-1] * .4 + (np.roll(W, 1, 0) + np.roll(W, -1, 0))[:, 1:-1] * .15 + (W[:, :-2] + W[:, 2:]) * .15; W2[:, -1] = W[:, -1] * .5 + (np.roll(W, 1, 0) + np.roll(W, -1, 0))[:, -1] * .25; vs = [Vector(q_) for q_ in W2.reshape(-1, 3)]
        for i in range(U):
            for j in range(V - 1): fs.append((i * V + j, i * V + j + 1, ((i + 1) % U) * V + j + 1, ((i + 1) % U) * V + j))
        o = new('Cap', vs, fs, m); fix_normals(o); weigh(o, s.rig, on_head); s.add(o); rim = lambda u: vs[int(round((u + math.pi) / (2 * math.pi) * U)) % U * V + V - 1]; b, f = [], []; A = np.linspace(-1.15, 1.15, 23)
        for a in A:
            r = Vector(rim(a)); n = Vector((math.sin(a) * .42, -math.cos(a), 0)); ext = .070 * k * max(0, math.cos(a / 1.17 * math.pi / 2)) ** .55
            for t in (0, .5, 1): c = r + n * ext * t; c.z += .004 - .012 * t * (ext / .07) - 1.9 * c.x ** 2 * t; b.append(c)
        for i in range(22):
            for j in range(2): f.append((3*i+j, 3*i+j+1, 3*i+j+4, 3*i+j+3))
        o = new('CapBrim', b, f, brim); so = o.modifiers.new('S', 'SOLIDIFY'); so.thickness = .003; apply(o, so); weigh(o, s.rig, on_head); s.add(o)
        for u in np.linspace(-math.pi, math.pi, 7)[:-1] + math.pi / 6: # the panels' seams, and the button they meet at
            pts = [Vector(vs[int(round((u + math.pi) / (2 * math.pi) * U)) % U * V + j]) for j in range(0, V, 1)]; pts = [q + (q - s.mid).normalized() * .0004 for q in pts]; o = tube('CapSeam', pts, .0009, brim, 5); weigh(o, s.rig, on_head); s.add(o)
        o = ball('CapButton', Vector(vs[0]), .0065, brim); weigh(o, s.rig, on_head); s.add(o)

    # ------------------------------------------------------------------------------------------ riding gear
    def gear(s):
        kind = s.p['gear']; k = s.k; trim = mat('RiderTrim_' + kind, (.75, .75, .78) if kind == 'sport' else (.03, .03, .03), .5); shellm = mat('Helmet_' + kind, (.8, .8, .82) if kind == 'sport' else (.02, .02, .02), .22, .1, both=True); dark = mat('Visor', (.02, .02, .03), .05, .6, both=True)
        g = copy(s.base, 'Gloves'); t = np.maximum(s.along(s.co, 'l') * (s.co[:, 0] > 0), s.along(s.co, 'r') * (s.co[:, 0] < 0)); keep(g, s.groups['body'] & (np.abs(s.co[:, 0]) > s.J['lowerarm_l'][0].x) & (t > .86)); bm = bmesh.new(); bm.from_mesh(g.data); bm.normal_update()
        for v in bm.verts: v.co += v.normal * (.0035 + (s.p['top']['th'] + .004 if s.along(np.array([v.co]), 'l' if v.co.x > 0 else 'r')[0] < .955 else 0))
        bm.to_mesh(g.data); bm.free(); dress(g, mat('RiderGlove', (.02, .02, .02), .55)); tidy(g, s.rig); bind(g, s.rig); s.add(g)
        def patch(name, at, size, bone, m, turn=0.):
            bm = bmesh.new(); bmesh.ops.create_uvsphere(bm, u_segments=14, v_segments=8, radius=1); me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); me.transform(Matrix.Translation(at) @ Matrix.Rotation(turn, 4, 'X') @ Matrix.Diagonal((*size, 1))); o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o); dress(o, m); weigh(o, s.rig, lambda q: {bone: 1.}); s.add(o)
        if kind == 'sport':
            sp = s.J['spine_03']; patch('Hump', Vector((0, sp[0].y + .070, s.neck_z - .12)), (.058, .046, .085), 'spine_03', next(o for o in s.out if o.name == 'Top').data.materials[0], .25)
            for q, sg in (('l', 1), ('r', -1)): kn = s.J['calf_' + q][0]; patch('Slider', kn + Vector((sg * .058, -.022, -.01)), (.016, .042, .055), 'calf_' + q, trim); sh = s.J['upperarm_' + q][0]; patch('Pad', sh + Vector((sg * .022, 0, .030)), (.052, .050, .030), 'upperarm_' + q, trim)
        # The helmet, a surface around the head: full-face with a chin bar and visor, or a half shell with shades.
        U, V = 48, 24; vs, fs = [], []; full = kind == 'sport'; low = -1.12 if full else .10
        def shell_at(u, el, out=1.):
            d = Vector((math.sin(u) * math.cos(el), -math.cos(u) * math.cos(el), math.sin(el))); r = 1 / math.sqrt((d.x / .124) ** 2 + (d.y / .150) ** 2 + (d.z / .142) ** 2)
            r *= 1 + .17 * math.exp(-((u / .7) ** 2 + ((el + .62) / .30) ** 2)) + .06 * math.exp(-(((abs(u) - math.pi) / .7) ** 2 + ((el - .25) / .3) ** 2)); return s.mid + Vector((0, -.002, -.008)) + d * r * out * k ** .5
        for i in range(U):
            u = 2 * math.pi * i / U - math.pi
            for j in range(V):
                el = math.pi / 2 + (low + (.0 if full else .22 * max(0, math.cos(u)) - .22 * max(0, -math.cos(u))) - math.pi / 2) * j / (V - 1)
                if full: vs.append(shell_at(u, el))
                else: q, d = s.shell(u, el); vs.append(q + d * (.029 + .005 * (j == V - 1)))
        for i in range(U):
            for j in range(V - 1): fs.append((i * V + j, i * V + j + 1, ((i + 1) % U) * V + j + 1, ((i + 1) % U) * V + j))
        o = new('Helmet', vs, fs, shellm); fix_normals(o)
        if full: # the visor: its own piece over the opening, with a rubber lip around it
            def pane(name, grow, out, m):
                b, f = [], []; A = np.linspace(-1, 1, 27)
                for a in A:
                    u = a * (1.22 + grow); c = max(0., 1 - abs(a) ** 5) ** .5; mid_el = .07 + .03 * abs(a)
                    for j in range(9): b.append(shell_at(u, mid_el + (j / 4 - 1) * (.335 + grow) * c, out))
                for i in range(26):
                    for j in range(8): f.append((9*i+j, 9*i+j+1, 9*i+j+10, 9*i+j+9))
                q = new(name, b, f, m); fix_normals(q); weigh(q, s.rig, on_head); s.add(q)
            pane('Lip', .06, 1.008, mat('HelmetLip', (.02, .02, .02), .55, both=True)); pane('VisorPart', 0., 1.018, dark)
        else: # wraparound shades
            b, f = [], []; A = np.linspace(-1.15, 1.15, 25); nose = s.eye[0].y - s.eye_r - .016
            for a in A:
                x = math.sin(a) * .073 * k; y = nose + (1 - math.cos(a)) * .072 * k; h = (.019 - .007 * abs(a)) * k * (1 - .35 * math.exp(-(a / .12) ** 2)); b += [Vector((x, y, s.eye[0].z + h)), Vector((x, y - .003, s.eye[0].z)), Vector((x, y, s.eye[0].z - h * 1.05))]
            for i in range(24):
                for j in range(2): f.append((3*i+j, 3*i+j+1, 3*i+j+4, 3*i+j+3))
            v2 = new('Shades', b, f, dark); weigh(v2, s.rig, on_head); s.add(v2); look.beard(s, s.p['beard'], lambda q: s.add(q) and weigh(q, s.rig, on_head), s.face_keys, .017)
        weigh(o, s.rig, on_head); s.add(o)

    # ------------------------------------------------------------------------------------------ out
    def finish(s):
        bpy.data.objects.remove(s.base); by = {}
        for o in s.out: by.setdefault(o.data.materials[0].name.split('.')[0] if len(o.data.materials) == 1 else o.name, []).append(o)
        for name, os_ in by.items(): # one object per material, so a person is a handful of draws
            if len(os_) > 1:
                bpy.ops.object.select_all(action='DESELECT')
                for o in os_: o.select_set(True)
                bpy.context.view_layer.objects.active = os_[0]; bpy.ops.object.join()
                for i in range(len(os_[0].data.materials) - 1): os_[0].data.materials.pop()
                for p in os_[0].data.polygons: p.material_index = 0
            os_[0].name = name
        s.meshes = [o for o in bpy.data.objects if o.type == 'MESH']; os.makedirs(OUT, exist_ok=True); path = os.path.join(OUT, s.id + '.glb')
        bpy.ops.export_scene.gltf(filepath=path, export_format='GLB', export_yup=True, export_apply=False, export_skins=True, export_morph=True, export_morph_normal=False, export_animations=False, export_image_format='JPEG', export_jpeg_quality=86)
        tri = sum(len(p.vertices) - 2 for o in s.meshes for p in o.data.polygons); print('[people] wrote', s.id, round(s.top, 2), 'm tall,', tri, 'triangles,', len(s.meshes), 'parts,', os.path.getsize(path) // 1024, 'KB')

def copy_keys(o, name): c = o.copy(); c.data = o.data.copy(); c.name = name; bpy.context.collection.objects.link(c); return c
def dress(o, m):
    o.data.materials.clear(); o.data.materials.append(m)
    for p in o.data.polygons: p.use_smooth = True; p.material_index = 0
def apply(o, mod):
    bpy.context.view_layer.objects.active = o; o.modifiers.active = mod
    for m in [m for m in o.modifiers if m is not mod]: o.modifiers.remove(m)
    bpy.ops.object.modifier_apply(modifier=mod.name)
def fix_normals(o):
    bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=1e-6) if False else None; bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:]); bm.to_mesh(o.data); bm.free()
def tidy(o, rig):
    """Only the bones' weights, four to a point."""
    bones = {b.name for b in rig.data.bones}
    for g in [g for g in o.vertex_groups if g.name not in bones]: o.vertex_groups.remove(g)
    bpy.context.view_layer.objects.active = o; o.select_set(True)
    if len(o.vertex_groups): bpy.ops.object.vertex_group_limit_total(group_select_mode='ALL', limit=4); bpy.ops.object.vertex_group_normalize_all(group_select_mode='ALL', lock_active=False)
    o.select_set(False)
def wts(o, s, names):
    """Weights borrowed from the garment underneath."""
    src = [q for q in s.out if q.name in names][0]; kd = KDTree(len(src.data.vertices)); [kd.insert(v.co, v.index) for v in src.data.vertices]; kd.balance(); gn = {g.index: g.name for g in src.vertex_groups}
    weigh(o, s.rig, lambda q: {gn[g.group]: g.weight for g in src.data.vertices[kd.find(q)[1]].groups if g.group in gn})
def ball(name, c, r, m):
    bm = bmesh.new(); bmesh.ops.create_uvsphere(bm, u_segments=12, v_segments=8, radius=r); me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); me.transform(Matrix.Translation(c)); me.materials.append(m); o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o); [setattr(p, 'use_smooth', True) for p in me.polygons]; return o
def cut_v(bm, sg, z, v, ny):
    n = Vector((sg * v, 0, -.075)).normalized(); front = lambda f: (lambda c: c.y < ny and c.z > z - .01 and abs(c.x) < .12)(f.calc_center_median()); g = [f for f in bm.faces if front(f)]
    bmesh.ops.bisect_plane(bm, geom=list(g) + list({e for f in g for e in f.edges}) + list({q for f in g for q in f.verts}), plane_co=Vector((0, 0, z)), plane_no=n, dist=1e-5)
    if sg < 0: bmesh.ops.delete(bm, geom=[f for f in bm.faces if front(f) and f.calc_center_median().z > z + abs(f.calc_center_median().x) * v / .075], context='FACES')
def blur_noise(rng, N, size):
    g = rng.standard_normal((N // size + 3, N // size + 3)); y = np.arange(N) / size; i = y.astype(int); f = y - i; f = f * f * (3 - 2 * f); a = g[i][:, i] * (1 - f)[None] + g[i][:, i + 1] * f[None]; b = g[i + 1][:, i] * (1 - f)[None] + g[i + 1][:, i + 1] * f[None]; return a * (1 - f)[:, None] + b * f[:, None]

def preview(s, folder):
    close = [('close', (.9, -1.5, 1.25), (0, 0, 1.12), 60, 620), ('back', (-.9, 1.5, 1.35), (0, 0, 1.12), 60, 620)] if 'wardrobe' in s.p else []
    sc = bpy.context.scene; w = bpy.data.worlds.new('w'); w.use_nodes = True; next(n for n in w.node_tree.nodes if n.type == 'BACKGROUND').inputs[0].default_value = (.20, .22, .26, 1); sc.world = w; sc.view_settings.view_transform = 'Standard'
    for x, y, z, e, size in ((-1.6, -2.2, 2.6, 95, 1.2), (2.2, -1.6, 1.6, 34, 1.6), (.8, 2.0, 2.4, 80, 1)): L = bpy.data.lights.new('l', 'AREA'); L.energy = e; L.size = size; k = bpy.data.objects.new('l', L); k.location = (x, y, z); k.rotation_euler = (Vector((0, 0, 1.3)) - k.location).to_track_quat('-Z', 'Y').to_euler(); sc.collection.objects.link(k)
    c = bpy.data.cameras.new('c'); k = bpy.data.objects.new('c', c); sc.collection.objects.link(k); sc.camera = k; sc.render.resolution_y = 720
    try: sc.eevee.taa_render_samples = 24
    except Exception: pass
    f = s.eye[0].z - .02
    for n, at, to, lens, rx in (('body', (.9, -4.4, 1.25), (0, 0, s.top * .5), 72, 420), ('face', (.22, -1.0, f + .03), (0, -.02, f - .015), 78, 620), ('side', (1.0, .12, f + .02), (0, .0, f - .02), 70, 620), *close): k.location = at; k.rotation_euler = (Vector(to) - Vector(at)).to_track_quat('-Z', 'Y').to_euler(); c.lens = lens; sc.render.resolution_x = rx; sc.render.filepath = os.path.join(folder, f'{s.id}_{n}.png'); bpy.ops.render.render(write_still=True)

args = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else ['all']
for pid, spec in PEOPLE.items():
    if args[0] in ('all', pid):
        s = Person(pid, spec)
        if 'gear' in spec:
            if spec['gear'] == 'cruiser': s.skin()
            s.clothes(); s.gear()
        elif 'photo_head' in spec: s.skin(); s.photo_head(); s.clothes(); s.photo_hair()
        else: s.skin(); s.eyes(); s.clothes(); s.hair()
        s.finish()
        if len(args) > 1: preview(s, args[1])
