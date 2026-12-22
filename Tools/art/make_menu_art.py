"""Draws the menu's art (7b): the six drivers' portraits, the title's shield, and a halftone. Ours, made of shapes, so there
is nothing to license. Run: python Tools/art/make_menu_art.py   (needs Pillow) -> Assets/Resources/Menu/*.png"""
import os, math
from PIL import Image, ImageDraw, ImageFilter, ImageChops
OUT = os.path.join(os.path.dirname(__file__), '..', '..', 'Assets', 'Resources', 'Menu'); os.makedirs(OUT, exist_ok=True)
W, H, K = 640, 800, 3   # drawn at 3x and shrunk, for smooth edges

def hexc(h, a=255): h = h.lstrip('#'); return tuple(int(h[i:i+2], 16) for i in (0, 2, 4)) + (a,)
def dark(c, k): return tuple(int(v * k) for v in c[:3]) + (255,)
def curve(pts, n=14):
    """A closed smooth curve through the points."""
    out = []; m = len(pts)
    for i in range(m):
        p0, p1, p2, p3 = pts[i-1], pts[i], pts[(i+1) % m], pts[(i+2) % m]
        for j in range(n):
            t = j / n
            out.append(tuple(.5 * ((2*p1[a]) + (-p0[a]+p2[a])*t + (2*p0[a]-5*p1[a]+4*p2[a]-p3[a])*t*t + (-p0[a]+3*p1[a]-3*p2[a]+p3[a])*t**3) for a in (0, 1)))
    return out

class Art:
    def __init__(s): s.im = Image.new('RGBA', (W*K, H*K), (0, 0, 0, 0)); s.d = ImageDraw.Draw(s.im)
    def sc(s, pts): return [(x*K, y*K) for x, y in pts]
    def blob(s, pts, c): s.d.polygon(s.sc(curve(pts)), fill=c)
    def poly(s, pts, c): s.d.polygon(s.sc(pts), fill=c)
    def oval(s, x0, y0, x1, y1, c): s.d.ellipse([x0*K, y0*K, x1*K, y1*K], fill=c)
    def line(s, pts, c, w): s.d.line(s.sc(pts), fill=c, width=int(w*K), joint='curve'); [s.oval(x-w/2, y-w/2, x+w/2, y+w/2, c) for x, y in (pts[0], pts[-1])]
    def arc(s, x0, y0, x1, y1, a, b, c, w): s.d.arc([x0*K, y0*K, x1*K, y1*K], a, b, fill=c, width=int(w*K))
    def shade(s, pts, base, c):
        """c only where `base` is already painted: a shadow that stays inside the face."""
        m = Image.new('L', s.im.size, 0); ImageDraw.Draw(m).polygon(s.sc(curve(pts)), fill=255)
        b = Image.new('L', s.im.size, 0); ImageDraw.Draw(b).polygon(s.sc(curve(base)), fill=255)
        s.im.paste(Image.new('RGBA', s.im.size, c), (0, 0), ImageChops.multiply(m, b))
    def save(s, name): s.im.resize((W, H), Image.LANCZOS).save(os.path.join(OUT, name + '.png'))

INK = hexc('17131a')

def bust(a, skin, shirt, jaw=1.0, neck=1.0, collar=None, wide=1.0):
    sh = dark(skin, .72)
    body = [(320-250*wide, 830), (320-235*wide, 700), (320-170*wide, 632), (250, 600), (320, 612), (390, 600), (320+170*wide, 632), (320+235*wide, 700), (320+250*wide, 830)]
    a.blob(body, shirt); a.shade([(330, 560), (700, 600), (700, 900), (420, 900), (390, 700)], body, dark(shirt, .7))
    a.poly([(320-58*neck, 470), (320+58*neck, 470), (320+66*neck, 622), (320, 672), (320-66*neck, 622)], sh)
    face = [(320, 168), (408, 196), (446, 290), (438, 392), (320+92*jaw, 474), (320+42*jaw, 528), (320, 538), (320-42*jaw, 528), (320-92*jaw, 474), (202, 392), (194, 290), (232, 196)]
    a.oval(174, 330, 222, 420, sh); a.oval(418, 330, 466, 420, sh)      # ears
    a.blob(face, skin)
    a.shade([(352, 150), (480, 180), (480, 560), (330, 560), (366, 470), (384, 380), (372, 280)], face, dark(skin, .82))
    return face, sh

def eyes(a, c='3a2618', y=352, dx=62, lid=0, brow=INK, tilt=0, browy=-34, wide=0, bags=None, brow_w=11):
    for s in (-1, 1):
        x = 320 + s*dx
        if bags: a.arc(x-30, y-14, x+30, y+26, 25, 155, bags, 5)
        a.blob([(x-31, y+2), (x-8, y-15-wide), (x+16, y-14-wide), (x+31, y+2), (x+8, y+15), (x-14, y+14)], (250, 246, 238, 255))
        a.oval(x-13, y-14, x+13, y+13, hexc(c)); a.oval(x-6, y-7, x+6, y+6, INK); a.oval(x+1, y-9, x+7, y-3, (255, 255, 255, 255))
        if lid: a.poly([(x-34, y-20), (x+34, y-20), (x+34, y-16+lid), (x-34, y-16+lid)], a.skinlid)
        a.line([(x-32, y-3-0), (x-8, y-16-wide+lid), (x+16, y-15-wide+lid), (x+32, y-1)], INK, 5)
        a.line([(x - s*32, y+browy+tilt), (x, y+browy-7), (x + s*36, y+browy+2-tilt*.4)], brow, brow_w)

def nose(a, sh, y=420, w=22): a.line([(326, 368), (336, y-8), (318+w*.6, y+4), (318-w*.4, y+5)], sh, 7)

def ray(n='ray'):
    a = Art(); skin = hexc('b9794f'); a.skinlid = dark(skin, .8)
    f, sh = bust(a, skin, hexc('3d5a45'), jaw=1.14, neck=1.25, wide=1.1)
    a.poly([(262, 610), (320, 700), (290, 830), (180, 830), (196, 640)], hexc('27392d')); a.poly([(378, 610), (320, 700), (350, 830), (470, 830), (446, 640)], hexc('1f2e24'))
    beard = [(200, 380), (226, 420), (262, 440), (320, 432), (378, 440), (414, 420), (440, 380), (436, 470), (396, 540), (320, 566), (244, 540), (204, 470)]
    a.blob(beard, hexc('6b625c')); a.shade([(350, 380), (470, 370), (470, 600), (320, 600), (370, 500)], beard, hexc('4e4743'))
    a.blob([(270, 462), (320, 452), (370, 462), (320, 480)], hexc('7c3f35')); a.blob([(248, 452), (286, 432), (320, 440), (354, 432), (392, 452), (356, 456), (320, 450), (284, 456)], hexc('57504b'))
    eyes(a, lid=11, brow=hexc('4a4340'), tilt=3, bags=dark(skin, .62), brow_w=14); nose(a, sh, w=30)
    cap = [(188, 262), (196, 168), (256, 108), (330, 96), (404, 116), (446, 176), (452, 262), (320, 238)]
    a.blob(cap, hexc('c2571f')); a.shade([(340, 60), (480, 90), (480, 280), (380, 280)], cap, hexc('94401a'))
    a.poly([(252, 142), (388, 142), (396, 230), (244, 230)], hexc('f0e6d2')); a.poly([(282, 164), (358, 164), (350, 210), (320, 222), (290, 210)], hexc('1e3f6e'))
    a.blob([(176, 268), (250, 232), (390, 232), (464, 268), (452, 292), (320, 262), (188, 292)], hexc('7d3414')); a.save(n)

def tee(n='tee'):
    a = Art(); skin = hexc('7a4a30'); a.skinlid = dark(skin, .8)
    a.blob([(320, 84), (440, 110), (500, 220), (512, 380), (498, 560), (430, 640), (210, 640), (142, 560), (128, 380), (140, 220), (200, 110)], hexc('1c1216'))
    f, sh = bust(a, skin, hexc('2f8f8a'), jaw=.92, neck=.9, wide=.88)
    a.poly([(250, 612), (320, 716), (390, 612), (376, 602), (320, 678), (264, 602)], hexc('d9f0ea'))
    for i in range(9):   # braids
        for s in (-1, 1):
            x = 320 + s*(146 + (i % 3)*20); y = 210 + i*46
            a.oval(x-17, y-26, x+17, y+26, hexc('2b1b21') if i % 2 else hexc('3a242c'))
    a.oval(156, 560, 190, 594, hexc('f2b632')); a.oval(450, 560, 484, 594, hexc('f2b632'))
    a.blob([(192, 300), (204, 190), (268, 124), (330, 116), (402, 134), (440, 200), (450, 300), (408, 226), (330, 190), (246, 222)], hexc('1c1216'))
    for x in (250, 290, 332, 372): a.line([(x, 206), (320+(x-320)*.6, 128)], hexc('4a3038'), 3)
    eyes(a, wide=4, brow=hexc('1c1216'), browy=-42, tilt=-3, brow_w=9); nose(a, sh, w=26)
    a.blob([(270, 468), (302, 456), (320, 462), (338, 456), (374, 464), (346, 492), (318, 498), (290, 490)], hexc('9e3b46')); a.line([(274, 469), (320, 474), (370, 465)], hexc('5c1f29'), 4)
    a.oval(176, 416, 198, 438, hexc('f2b632')); a.oval(442, 416, 464, 438, hexc('f2b632'))
    # The phone's light from below.
    g = Image.new('RGBA', a.im.size, (0, 0, 0, 0)); ImageDraw.Draw(g).ellipse([190*K, 440*K, 450*K, 760*K], fill=(120, 200, 255, 95)); g = g.filter(ImageFilter.GaussianBlur(46*K))
    al = a.im.getchannel('A'); a.im = Image.alpha_composite(a.im, g); a.im.putalpha(al); a.d = ImageDraw.Draw(a.im); a.save(n)

def nico(n='nico'):
    a = Art(); skin = hexc('d9a273'); a.skinlid = dark(skin, .8)
    f, sh = bust(a, skin, hexc('19191f'), jaw=1.02, neck=1.05)
    a.poly([(250, 604), (300, 690), (262, 830), (150, 830), (186, 640)], hexc('b8202c')); a.poly([(390, 604), (340, 690), (378, 830), (490, 830), (454, 640)], hexc('8c1722'))
    a.line([(274, 612), (320, 680), (366, 612)], hexc('e3b94c'), 6)
    a.shade([(200, 420), (262, 470), (320, 452), (378, 470), (440, 420), (420, 560), (220, 560)], f, hexc('b58763'))   # stubble
    a.blob([(186, 310), (182, 200), (230, 120), (320, 84), (420, 104), (462, 190), (454, 310), (432, 240), (400, 206), (320, 192), (240, 212), (212, 244)], hexc('201a1c'))
    a.blob([(224, 190), (250, 96), (340, 62), (430, 96), (444, 170), (380, 150), (300, 160)], hexc('2f2629'))
    a.line([(400, 324), (418, 300)], skin, 6)
    eyes(a, c='4a5a34', lid=5, tilt=7, brow=hexc('201a1c'), browy=-32, brow_w=13); a.line([(404, 330), (412, 308)], skin, 7); nose(a, sh)
    a.line([(276, 476), (316, 480), (352, 470), (376, 456)], hexc('8a4436'), 8); a.line([(376, 446), (388, 458)], dark(skin, .7), 5); a.save(n)

def walt(n='walt'):
    a = Art(); skin = hexc('e8bd9c'); a.skinlid = dark(skin, .86)
    f, sh = bust(a, skin, hexc('9db4c8'), jaw=.98, neck=.86, wide=.92)
    a.poly([(262, 604), (320, 668), (268, 712), (214, 632)], hexc('c7d6e2')); a.poly([(378, 604), (320, 668), (372, 712), (426, 632)], hexc('aabfd0'))
    a.poly([(306, 668), (334, 668), (344, 830), (296, 830)], hexc('7d2d34'))
    for s in (-1, 1): a.blob([(320+s*98, 262), (320+s*128, 218), (320+s*146, 290), (320+s*138, 366), (320+s*116, 352)], hexc('f2efe9'))
    a.blob([(212, 236), (238, 178), (320, 158), (402, 178), (428, 236), (320, 196)], hexc('f0c8a8'))
    for y in (232, 250): a.line([(256, y), (320, y-5), (384, y)], dark(skin, .84), 4)
    eyes(a, c='4f7ea6', lid=4, brow=hexc('f2efe9'), tilt=-4, browy=-40, bags=dark(skin, .8), brow_w=15); nose(a, sh, w=30)
    a.blob([(246, 452), (286, 430), (320, 440), (354, 430), (394, 452), (356, 464), (320, 456), (284, 464)], hexc('f2efe9'))
    a.line([(280, 476), (320, 488), (362, 474)], hexc('a05a4c'), 6)
    for s in (-1, 1): a.d.rounded_rectangle([(320+s*62-46)*K, 316*K, (320+s*62+46)*K, 392*K], radius=22*K, outline=hexc('6e5a2e'), width=6*K)
    a.line([(304, 346), (336, 346)], hexc('6e5a2e'), 6); a.save(n)

def carla(n='carla'):
    a = Art(); skin = hexc('c98d68'); a.skinlid = dark(skin, .8)
    a.blob([(320, 96), (446, 124), (494, 240), (486, 400), (470, 520), (420, 556), (220, 556), (170, 520), (154, 400), (146, 240), (194, 124)], hexc('5a2a1c'))
    f, sh = bust(a, skin, hexc('24243a'), jaw=.94, neck=.9, wide=.96)
    a.poly([(256, 606), (320, 740), (384, 606), (360, 600), (320, 650), (280, 600)], hexc('f3efe6')); a.poly([(250, 604), (316, 760), (250, 830), (176, 660)], hexc('32324f')); a.poly([(390, 604), (324, 760), (390, 830), (464, 660)], hexc('1a1a2b'))
    a.blob([(176, 420), (184, 220), (250, 122), (340, 108), (430, 140), (468, 240), (464, 420), (440, 300), (404, 214), (300, 176), (232, 250), (206, 330)], hexc('6e3524'))
    a.blob([(300, 128), (420, 140), (462, 250), (440, 290), (396, 210)], hexc('84442f'))
    eyes(a, c='3f2a1c', tilt=12, browy=-30, brow=hexc('45190f'), lid=4, brow_w=9); nose(a, sh, w=20)
    a.blob([(276, 470), (306, 460), (320, 465), (334, 460), (366, 470), (336, 486), (304, 486)], hexc('b3202f')); a.line([(278, 472), (320, 472), (364, 473)], hexc('6b0f1a'), 4)
    a.oval(180, 418, 200, 446, hexc('ece9e2')); a.oval(440, 418, 460, 446, hexc('ece9e2')); a.line([(322, 300), (326, 324)], dark(skin, .74), 4); a.save(n)

def eddie(n='eddie'):
    a = Art(); skin = hexc('e0ae8c'); a.skinlid = dark(skin, .82)
    f, sh = bust(a, skin, hexc('8b8f96'), jaw=.88, neck=.84, wide=.86)
    a.blob([(226, 640), (262, 596), (320, 650), (378, 596), (414, 640), (320, 712)], hexc('6e7279'))
    a.line([(286, 668), (282, 760)], hexc('e6e3dc'), 5); a.line([(354, 668), (360, 744)], hexc('e6e3dc'), 5)
    a.blob([(196, 300), (194, 212), (236, 148), (320, 126), (404, 148), (446, 212), (444, 300), (424, 238), (380, 208), (320, 200), (260, 208), (216, 238)], hexc('8f5a2c'))
    for x, y in ((250, 156), (300, 134), (352, 136), (396, 160)): a.line([(x, y+16), (x+10, y-14)], hexc('a86e3a'), 8)
    a.shade([(216, 430), (320, 462), (424, 430), (400, 560), (240, 560)], f, hexc('c79a7a'))
    eyes(a, c='5d7f72', wide=5, tilt=-10, browy=-38, brow=hexc('7a4a24'), bags=dark(skin, .74), brow_w=10); nose(a, sh, w=24)
    a.line([(282, 482), (306, 474), (334, 480), (360, 474)], hexc('9a5a4a'), 7); a.line([(352, 476), (424, 492)], hexc('f6f2ea'), 11); a.line([(414, 490), (426, 493)], hexc('ff7a2a'), 11)
    a.save(n)

def roxy(n='roxy'):
    a = Art(); skin = hexc('e6b08c'); a.skinlid = hexc('b5648a')
    a.blob([(320, 74), (456, 104), (520, 230), (516, 400), (548, 560), (500, 690), (140, 690), (92, 560), (124, 400), (120, 230), (184, 104)], hexc('d9ac52'))
    a.blob([(130, 420), (160, 300), (196, 420), (186, 600), (150, 690), (112, 600)], hexc('c08f3b')); a.blob([(510, 420), (480, 300), (444, 420), (454, 600), (490, 690), (528, 600)], hexc('b28232'))
    f, sh = bust(a, skin, hexc('d42a78'), jaw=.9, neck=.84, wide=.88)
    a.poly([(262, 602), (318, 700), (300, 830), (150, 830), (192, 640)], hexc('e23d8a')); a.poly([(378, 602), (322, 700), (340, 830), (490, 830), (448, 640)], hexc('a81d5c')); a.poly([(300, 676), (340, 676), (344, 830), (296, 830)], hexc('1d1a22'))
    a.blob([(180, 390), (178, 220), (240, 120), (330, 104), (430, 128), (468, 230), (462, 390), (436, 286), (392, 208), (290, 180), (228, 262), (206, 330)], hexc('eac56e'))
    a.blob([(250, 150), (330, 122), (400, 146), (430, 210), (350, 166)], hexc('f6dc96'))
    eyes(a, c='3f8f8a', lid=6, tilt=8, browy=-40, brow=hexc('8a5a2a'), wide=5, brow_w=9)
    for s in (-1, 1): [a.line([(320+s*(82+i*5), 344-i*3), (320+s*(94+i*7), 334-i*7)], INK, 4) for i in range(3)]
    nose(a, sh, w=17)
    a.blob([(270, 468), (302, 450), (320, 458), (338, 450), (372, 468), (344, 498), (320, 502), (296, 498)], hexc('d21f5b')); a.line([(274, 470), (320, 474), (368, 470)], hexc('7f0f35'), 4); a.line([(304, 488), (330, 489)], hexc('f38bb0'), 4)
    a.oval(374, 440, 383, 449, INK)
    for s in (-1, 1): a.d.ellipse([(320+s*134-24)*K, 420*K, (320+s*134+24)*K, 478*K], outline=hexc('f2c94c'), width=6*K)
    a.save(n)

def shield():
    """An interstate-shaped shield with our own proportions: red crown, blue field, white rim. The number is type, drawn in the game."""
    w, h, k = 900, 900, 3; im = Image.new('RGBA', (w*k, h*k), (0, 0, 0, 0)); d = ImageDraw.Draw(im)
    def half(grow):
        c = 450; p = [(c, 70), (c+120, 96), (c+230, 70), (c+300, 40), (c+372, 150), (c+404, 300), (c+396, 450), (c+330, 620), (c+200, 750), (c, 850)]
        pts = p + [(2*c-x, y) for x, y in reversed(p[1:-1])]
        cx, cy = 450, 440; return [((cx+(x-cx)*grow)*k, (cy+(y-cy)*grow)*k) for x, y in pts]
    d.polygon(half(1.0), fill=(12, 12, 16, 255)); d.polygon(half(.965), fill=(246, 246, 242, 255))
    m = Image.new('L', im.size, 0); ImageDraw.Draw(m).polygon(half(.895), fill=255)
    fld = Image.new('RGBA', im.size, (18, 58, 140, 255)); fd = ImageDraw.Draw(fld)
    for y in range(h*k): fd.line([(0, y), (w*k, y)], fill=(int(26-14*y/(h*k)), int(76-40*y/(h*k)), int(170-70*y/(h*k)), 255))
    fd.rectangle([0, 0, w*k, 252*k], fill=(206, 24, 40, 255)); fd.rectangle([0, 252*k, w*k, 276*k], fill=(246, 246, 242, 255))
    im.paste(fld, (0, 0), m); im.resize((w, h), Image.LANCZOS).save(os.path.join(OUT, 'shield.png'))

def halftone():
    n = 512; im = Image.new('L', (n*2, n*2), 0); d = ImageDraw.Draw(im); step = 32
    for j in range(-1, 2*n//step+2):
        for i in range(-1, 2*n//step+2):
            x = i*step + (j % 2)*step/2; y = j*step; r = step*.62*max(0, y/(2*n))**.8
            d.ellipse([x-r, y-r, x+r, y+r], fill=255)
    im = im.resize((n, n), Image.LANCZOS); o = Image.new('RGBA', (n, n), (255, 255, 255, 0)); o.putalpha(im); o.save(os.path.join(OUT, 'halftone.png'))

if __name__ == '__main__':
    for f in (ray, tee, nico, walt, carla, eddie, roxy, shield, halftone): f()
    names = ['ray', 'tee', 'nico', 'walt', 'carla', 'eddie', 'roxy']; sheet = Image.new('RGB', (7*320, 400), (40, 44, 52))
    for i, n in enumerate(names): p = Image.open(os.path.join(OUT, n+'.png')).resize((320, 400)); sheet.paste(p, (i*320, 0), p)
    import sys
    if len(sys.argv) > 1: sheet.save(sys.argv[1])
