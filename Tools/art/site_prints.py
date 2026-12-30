"""Everything printed at the gas stations: candy and chip packets, drink labels, posters and the four brands' signs. All of it made up.
Run through site_textures.py. Sheets are grids of cells; Game/SitePrints in SiteGeo.Store.cs knows which cell is what."""
import math, os, random
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
import site_textures as T

def lerp(a, b, t): return tuple(int(a[i] + (b[i] - a[i]) * t) for i in range(3))
def shade(size, top, bottom):
    w, h = size; a = np.linspace(0, 1, h)[:, None, None]; c = np.array(top) * (1 - a) + np.array(bottom) * a; return Image.fromarray(np.broadcast_to(c, (h, w, 3)).astype(np.uint8).copy())
def fit(text, wide, high, most=400):
    s = most
    while s > 8:
        f = T.font(s); b = f.getbbox(text)
        if b[2] - b[0] <= wide and b[3] - b[1] <= high: return f
        s -= 3
    return T.font(8)
def word(im, text, cx, cy, wide, high, fill, edge=None, thick=0, turn=0, skew=0):
    lines = text.split('\n'); n = len(lines); lay = Image.new('RGBA', im.size, (0, 0, 0, 0)); d = ImageDraw.Draw(lay); f = min((fit(l, wide, high / n * .82) for l in lines), key=lambda q: q.size)
    for i, l in enumerate(lines): d.text((cx, cy + (i - (n - 1) / 2) * high / n), l, font=f, fill=fill, anchor='mm', stroke_width=thick, stroke_fill=edge)
    if skew: lay = lay.transform(lay.size, Image.AFFINE, (1, skew, -skew * cy, 0, 1, 0), Image.BICUBIC)
    if turn: lay = lay.rotate(turn, Image.BICUBIC, center=(cx, cy))
    im.paste(lay, (0, 0), lay)
def burst(d, cx, cy, r0, r1, n, fill): d.polygon([(cx + math.cos(i * math.pi / n) * (r1 if i % 2 else r0), cy + math.sin(i * math.pi / n) * (r1 if i % 2 else r0)) for i in range(2 * n)], fill=fill)

# ---------------------------------------------------------------- packets: 8 by 8 cells of 256

PACKS = [('GATOR\nGUMS', (24, 130, 52), (190, 240, 60), 'gum'), ('MANGO\nMANIA', (240, 120, 10), (255, 225, 60), 'gum'), ('SOUR\nSWAMP', (120, 200, 20), (30, 60, 20), 'worm'), ('KEY LIME\nKICKS', (20, 160, 120), (240, 255, 190), 'gum'), ('NUT JOB', (190, 30, 30), (255, 210, 60), 'nut'), ('PALM\nPOPS', (235, 60, 130), (255, 230, 240), 'gum'), ('FUEGO\nCURLS', (200, 20, 20), (255, 170, 20), 'chip'), ('PELICAN\nPUFFS', (30, 90, 190), (255, 240, 200), 'chip'),
    ('TURNPIKE\nTAFFY', (150, 40, 150), (255, 190, 230), 'gum'), ('BIG BEND', (90, 45, 25), (250, 190, 70), 'bar'), ('HONEY\nHORN', (240, 180, 20), (120, 60, 10), 'nut'), ('SALTY\nDOG', (230, 230, 225), (20, 60, 140), 'nut'), ('COCO BOLT', (60, 30, 20), (240, 230, 215), 'bar'), ('ROCKET\nROPES', (20, 40, 120), (240, 60, 60), 'worm'), ('PEACH\nFUZZ', (255, 160, 110), (255, 250, 220), 'gum'), ('CRUNCH\nLINE', (15, 90, 160), (255, 255, 255), 'bar'),
    ('CAMPFIRE', (110, 25, 20), (255, 200, 90), 'chip'), ('SEA SALT\n& LIME', (110, 190, 210), (255, 255, 255), 'chip'), ('BBQ\nBAYOU', (120, 40, 20), (255, 160, 40), 'chip'), ('SOUR CREAM\n& CHIVE', (60, 140, 70), (250, 250, 235), 'chip'), ('ONION\nORBITS', (235, 200, 60), (120, 30, 30), 'chip'), ('JERKY\nROAD', (50, 25, 20), (220, 60, 30), 'bar'), ('TROPIC\nMIX', (250, 100, 60), (255, 240, 120), 'nut'), ('SWEETIE\nBEADS', (110, 60, 190), (255, 180, 240), 'gum')]

def packet(i, S=256):
    rng = random.Random(i * 7 + 1); name, a, b, kind = PACKS[i % len(PACKS)]; v = i // len(PACKS)
    if v == 1: a, b = lerp(a, (255, 255, 255), .15), lerp(b, (20, 20, 20), .1)
    if v == 2: a, b = (a[2], a[0], a[1]), b
    im = shade((S, S), lerp(a, (255, 255, 255), .16), lerp(a, (0, 0, 0), .32)); d = ImageDraw.Draw(im); up = S * (.40 if kind != 'bar' else .5)
    for k in range(18): t = k / 18 * 2 * math.pi + rng.random() * .1; d.polygon([(S / 2, up), (S / 2 + math.cos(t) * 400, up + math.sin(t) * 400), (S / 2 + math.cos(t + .16) * 400, up + math.sin(t + .16) * 400)], fill=lerp(a, (255, 255, 255), .10))
    if kind == 'bar': d.rectangle([0, S * .27, S, S * .73], fill=lerp(a, (0, 0, 0), .45)); d.rectangle([0, S * .27, S, S * .29], fill=b); d.rectangle([0, S * .71, S, S * .73], fill=b)
    else: burst(d, S / 2, up, S * .43, S * .36, 11, lerp(a, (0, 0, 0), .5)); burst(d, S / 2, up, S * .40, S * .335, 11, lerp(a, (0, 0, 0), .28))
    y = S * .79
    for k in range(9 if kind != 'bar' else 0):
        x = S * (.10 + .80 * rng.random()); q = y + (rng.random() - .5) * S * .14; r = S * (.045 + .03 * rng.random())
        if kind == 'gum': c = rng.choice([(230, 40, 60), (250, 200, 30), (60, 180, 70), (60, 110, 220), (240, 130, 30)]); d.ellipse([x - r, q - r, x + r, q + r], fill=c); d.ellipse([x - r * .5, q - r * .65, x - r * .05, q - r * .2], fill=(255, 255, 255))
        elif kind == 'worm': c = rng.choice([(240, 60, 70), (90, 200, 60), (250, 210, 40)]); d.line([(x - r * 2 + t * r * .5, q + math.sin(t * 1.1 + k) * r * .8) for t in range(9)], fill=c, width=int(r * .8), joint='curve')
        elif kind == 'nut': d.ellipse([x - r * 1.2, q - r * .7, x + r * .2, q + r * .7], fill=(196, 140, 78)); d.ellipse([x - r * .3, q - r * .8, x + r * 1.2, q + r * .7], fill=(212, 158, 92))
        else: d.polygon([(x - r * 1.5, q + r * .5), (x - r * .4, q - r), (x + r * 1.5, q - r * .2), (x + r * .6, q + r)], fill=rng.choice([(244, 190, 80), (232, 150, 50), (250, 212, 120)]))
    word(im, name, S / 2, up, S * (.70 if kind != 'bar' else .88), S * (.42 if kind != 'bar' else .34), b, (10, 10, 12) if sum(b) > 330 else (255, 248, 230), 5, turn=rng.choice([5, 7, -5, 4]) if kind != 'bar' else 0, skew=.12)
    word(im, rng.choice(['NET WT 4.2 OZ', 'KING SIZE', 'NEW LOOK!', 'SHARE BAG', '2X FLAVOR', 'MADE IN FLORIDA']), S / 2, S * .955, S * .5, S * .055, (250, 250, 245))
    e = np.asarray(im, float) / 255; g = np.zeros((S, S)); x = np.arange(S) / S; g += (np.exp(-((x - .13) / .028) ** 2) * .20 + np.exp(-((x - .86) / .04) ** 2) * .10)[None, :]
    return np.clip(e + g[..., None], 0, 1), kind

def goods():
    """2048: 8 by 8 packets. Crinkled foil bumps on the bags."""
    S = 256; col = np.zeros((2048, 2048, 3)); high = np.zeros((2048, 2048)); rough = np.full((2048, 2048), .42)
    f = T.fbm(10, 3, 5, S); f2 = T.fbm((22, 9), 8, 4, S)
    for i in range(64):
        y, x = (i // 8) * S, (i % 8) * S; c, kind = packet(i, S); col[y:y + S, x:x + S] = c; q = np.arange(S) / S
        if kind != 'bar': e = np.minimum(q, 1 - q); puff = np.minimum(e[None, :], e[:, None]); h = np.sqrt(np.clip(puff * 3, 0, 1)) * .012 + (np.roll(f, i * 13, 1) - .5) * .008 + np.abs(np.roll(f2, i * 7, 0) - .5) * .006; seal = (q[:, None] < .055) | (q[:, None] > .945); h = np.where(seal, (np.arange(S)[None, :] % 6 < 3) * .0016, h); high[y:y + S, x:x + S] = h; rough[y:y + S, x:x + S] = .24 + np.roll(f, i * 5, 0) * .22
        else: high[y:y + S, x:x + S] = (np.roll(f, i * 13, 1) - .5) * .004
    T.save('goods', col, high, 1.6, rough=rough, strength=1.0)

# ---------------------------------------------------------------- drinks: 8 by 2 cells, 256 wide and 512 tall: one bottle or can each, unrolled

DRINKS = [('GLADE\nCOLA', (58, 16, 10), (200, 24, 30), (255, 255, 255), 'b'), ('GLADE\nZERO', (40, 14, 10), (22, 22, 26), (220, 30, 40), 'b'), ('LIMÓN\nSPRINGS', (110, 200, 60), (20, 130, 60), (250, 250, 120), 'b'), ('ORANGE\nGROVE', (250, 130, 20), (240, 100, 10), (255, 250, 230), 'b'), ('KEYS\nWATER', (190, 226, 240), (30, 110, 190), (255, 255, 255), 'b'), ('RAZZ\nTEA', (170, 60, 40), (250, 210, 170), (150, 20, 60), 'b'), ('BLUE\nHOLE', (30, 130, 230), (14, 40, 120), (190, 240, 255), 'b'), ('GRAPE\nCAPE', (90, 30, 130), (120, 50, 170), (255, 220, 255), 'b'),
    ('VOLT\nMULE', (12, 12, 14), (12, 12, 14), (120, 255, 40), 'c'), ('RED\nPELICAN', (190, 196, 204), (190, 196, 204), (214, 24, 40), 'c'), ('HEAT\nINDEX', (240, 90, 20), (200, 30, 20), (255, 240, 90), 'c'), ('CAFÉ\nCON HIELO', (120, 78, 48), (236, 220, 196), (90, 40, 20), 'c'), ('GINGER\nBITE', (30, 100, 60), (30, 100, 60), (250, 214, 90), 'c'), ('SQUALL\nLINE', (30, 60, 200), (30, 60, 200), (255, 255, 255), 'c'), ('PINK\nGUAVA', (250, 120, 150), (250, 120, 150), (255, 250, 240), 'c'), ('PIÑA\nFIZZ', (250, 214, 60), (250, 214, 60), (30, 110, 70), 'c'),
    ('DAISY\nMILK', (246, 246, 242), (30, 100, 190), (255, 255, 255), 'b'), ('CHOCO\nCOW', (110, 66, 40), (250, 214, 90), (90, 40, 20), 'b'), ('INDIAN\nRIVER OJ', (250, 170, 30), (20, 120, 50), (255, 240, 200), 'b'), ('NIGHT\nBREW', (40, 24, 16), (226, 206, 170), (40, 24, 16), 'b'), ('SPRING\nGALLON', (200, 230, 244), (240, 250, 255), (20, 90, 170), 'b'), ('COCO\nLOCO', (236, 240, 232), (40, 150, 80), (255, 255, 255), 'b'), ('BULK\nSHAKE', (200, 160, 120), (20, 20, 26), (250, 90, 40), 'b'), ('ELECTRO\nLIME', (170, 230, 60), (16, 60, 30), (210, 255, 90), 'b'),
    ('CAUSEWAY\nLAGER', (236, 226, 196), (20, 60, 120), (255, 255, 255), 'c'), ('SWAMP\nTHING', (40, 70, 40), (40, 70, 40), (190, 230, 90), 'c'), ('MALECÓN', (250, 210, 70), (250, 210, 70), (150, 20, 30), 'c'), ('MILE\nZERO', (220, 226, 232), (220, 226, 232), (20, 70, 150), 'c'), ('FLAMINGO\nSELTZER', (255, 236, 240), (255, 236, 240), (230, 60, 120), 'c'), ('RUSTY\nANCHOR', (150, 60, 30), (150, 60, 30), (255, 226, 170), 'c'), ('GATOR\nTALL BOY', (20, 90, 50), (20, 90, 50), (255, 214, 60), 'c'), ('NIGHT\nSHIFT', (20, 18, 22), (20, 18, 22), (214, 180, 110), 'c')]

def drinks():
    W, H = 256, 512; im = Image.new('RGB', (2048, 2048)); rough = np.full((2048, 2048), .14); metal = np.zeros((2048, 2048)) # 8 across, 4 down: bottles, cans, bottles, cans
    for i, (name, liquid, label, ink, kind) in enumerate(DRINKS):
        c = shade((W, H), lerp(liquid, (255, 255, 255), .12), lerp(liquid, (0, 0, 0), .18)); d = ImageDraw.Draw(c); x, y = (i % 8) * W, (i // 8) * H
        if kind == 'b':
            d.rectangle([0, 0, W, 34], fill=label if sum(label) < 600 else (240, 240, 240)); d.rectangle([0, 34, W, 44], fill=lerp(liquid, (255, 255, 255), .5)); d.rectangle([0, 170, W, 350], fill=label); d.rectangle([0, 170, W, 178], fill=ink); d.rectangle([0, 342, W, 350], fill=ink)
            for q in (64, 192): word(c, name, q, 260, 112, 130, ink, None, 0, turn=0, skew=.15)
            rough[y + 170:y + 350, x:x + W] = .4
            for k in range(150): q = random.Random(i * 999 + k); px, py, r = q.random() * W, 50 + q.random() * 110 if k % 2 else 355 + q.random() * 150, 1 + q.random() * 2; d.ellipse([px - r, py - r, px + r, py + r], fill=lerp(liquid, (255, 255, 255), .45))
        else:
            d.rectangle([0, 0, W, 26], fill=(196, 200, 206)); d.rectangle([0, H - 22, W, H], fill=(180, 184, 190)); metal[y:y + H, x:x + W] = .55; rough[y:y + H, x:x + W] = .26
            for q in (64, 192): burst(d, q, 250, 62, 48, 9, lerp(label, (0, 0, 0), .35) if sum(label) > 200 else (40, 44, 48)); word(c, name, q, 250, 116, 170, ink, (0, 0, 0) if sum(label) > 160 else None, 2 if sum(label) > 160 else 0, turn=90 if i % 3 == 0 else 8)
        im.paste(c, (x, y))
    col = np.asarray(im, float) / 255; T.save('drinks', col, np.zeros((2048, 2048)), 1, rough=rough, metal=metal)

# ---------------------------------------------------------------- everything that isn't a snack or a drink: 8 by 8 cells of 256 (goods_list.py says what)

def picture(d, what, x, y, r, a, b, rng):
    """A simple printed picture about r in radius. a is the ground it stands on, b the ink."""
    W, K = (255, 255, 255), (24, 22, 24); C = lambda cx, cy, q, f, **k: d.ellipse([x + (cx - q) * r, y + (cy - q) * r, x + (cx + q) * r, y + (cy + q) * r], fill=f, **k); O = lambda x0, y0, x1, y1, f, **k: d.ellipse([x + x0 * r, y + y0 * r, x + x1 * r, y + y1 * r], fill=f, **k)
    R = lambda x0, y0, x1, y1, q, f, **k: d.rounded_rectangle([x + x0 * r, y + y0 * r, x + x1 * r, y + y1 * r], q * r, fill=f, **k); G = lambda pts, f: d.polygon([(x + u * r, y + v * r) for u, v in pts], fill=f); L = lambda pts, f, w: d.line([(x + u * r, y + v * r) for u, v in pts], fill=f, width=max(1, int(w * r)), joint='curve')
    if what == 'cat': fur = (240, 160, 70); G([(-.7, -.2), (-.62, -.95), (-.15, -.6)], fur); G([(.7, -.2), (.62, -.95), (.15, -.6)], fur); O(-.75, -.7, .75, .75, fur); [O(e - .15, -.22, e + .15, .12, (90, 200, 90)) or O(e - .05, -.2, e + .05, .1, K) for e in (-.32, .32)]; G([(-.1, .2), (.1, .2), (0, .32)], (230, 90, 110)); [L([(s * .2, .3 + k * .1), (s * .95, .2 + k * .16)], W, .03) for s in (-1, 1) for k in range(3)]; [L([(u, -.65), (u * .8, -.4)], (190, 100, 30), .07) for u in (-.18, 0, .18)]
    elif what == 'dog': fur = (196, 132, 74); O(-.95, -.55, -.35, .55, (120, 72, 40)); O(.35, -.55, .95, .55, (120, 72, 40)); O(-.65, -.75, .65, .65, fur); O(-.38, 0, .38, .7, (246, 226, 200)); [C(e, -.18, .1, K) for e in (-.27, .27)]; O(-.15, .02, .15, .24, K); R(-.12, .45, .12, .85, .1, (236, 100, 110))
    elif what in ('gator',): g = (60, 140, 50); O(-1, -.2, .35, .45, g); R(.1, -.02, 1.1, .22, .1, g); R(.1, .16, 1.05, .34, .08, (190, 210, 120)); [G([(.25 + k * .15, .2), (.32 + k * .15, .34), (.4 + k * .15, .2)], W) for k in range(5)]; C(.2, -.18, .17, g); C(.22, -.2, .09, W); C(.24, -.2, .045, K); [G([(-.9 + k * .2, -.1), (-.8 + k * .2, -.4), (-.7 + k * .2, -.1)], (40, 100, 36)) for k in range(5)]
    elif what == 'steak': O(-.9, -.6, .8, .7, (120, 40, 26)); O(-.76, -.46, .66, .56, (170, 64, 40)); [L([(-.6 + k * .3, -.35), (-.35 + k * .3, .4)], (90, 26, 16), .07) for k in range(4)]; C(.35, -.1, .13, (240, 214, 180))
    elif what == 'flame': G([(0, -1), (.35, -.4), (.55, -.6), (.7, .2), (.4, .8), (-.4, .8), (-.7, .2), (-.45, -.35), (-.25, -.1)], (255, 150, 20)); G([(0, -.35), (.3, .25), (.2, .72), (-.22, .72), (-.3, .25)], (255, 236, 120))
    elif what == 'pig': p = (244, 160, 170); G([(-.65, -.3), (-.6, -.8), (-.2, -.55)], p); G([(.65, -.3), (.6, -.8), (.2, -.55)], p); O(-.75, -.65, .75, .7, p); O(-.32, .02, .32, .42, (226, 120, 136)); [C(e, .22, .06, (120, 40, 60)) for e in (-.12, .12)]; [C(e, -.15, .08, K) for e in (-.3, .3)]
    elif what == 'plantain': [O(-.8 + k * .33, -.4 + (k % 2) * .25, -.25 + k * .33, .15 + (k % 2) * .25, (246, 206, 80), outline=(200, 150, 40), width=3) for k in range(4)]; [C(-.52 + k * .33, -.12 + (k % 2) * .25, .06, (190, 140, 50)) for k in range(4)]
    elif what in ('pop', 'cloud'): c = (255, 246, 214) if what == 'pop' else W; [C(math.cos(k * 1.1) * .5 * (k % 3) / 2, math.sin(k * 1.7) * .4, .34, c) for k in range(10)]
    elif what == 'pastry': G([(-.8, .4), (0, -.6), (.8, .4)], (222, 160, 84)); G([(-.4, .28), (0, -.22), (.4, .28)], (190, 30, 60)); L([(-.8, .4), (.8, .4)], (180, 116, 50), .08)
    elif what == 'leaf': [G([(0, .7), (s * .75, .1), (s * .6, -.6), (0, -.2)], (60, 200, 130)) for s in (-1, 1)]; L([(0, .8), (0, -.3)], W, .06)
    elif what == 'bone': R(-.55, -.16, .55, .16, .1, W); [C(sx * .62, sy * .18, .24, W) for sx in (-1, 1) for sy in (-1, 1)]
    elif what == 'baby': O(-.65, -.6, .65, .7, (250, 212, 184)); [O(e - .09, -.12, e + .09, .1, K) for e in (-.26, .26)]; d.arc([x - .25 * r, y + .05 * r, x + .25 * r, y + .45 * r], 10, 170, fill=(200, 60, 70), width=max(2, int(.07 * r))); L([(0, -.6), (.12, -.85), (-.06, -.8)], (130, 80, 40), .07)
    elif what == 'drop': G([(0, -.9), (.55, .15), (-.55, .15)], b); O(-.58, -.3, .58, .8, b); O(-.34, .1, -.08, .5, lerp(b, W, .6))
    elif what == 'roll': O(-.7, -.55, .7, .1, W); d.rectangle([x - .7 * r, y - .22 * r, x + .7 * r, y + .5 * r], fill=W); O(-.7, .2, .7, .8, W); O(-.25, -.36, .25, -.1, (150, 120, 90)); L([(.7, -.1), (.7, .8)], (200, 206, 214), .05)
    elif what == 'ring': [d.ellipse([x + (k * .28 - .62) * r, y - .42 * r, x + (k * .28 + .22) * r, y + .42 * r], outline=b, width=max(3, int(.10 * r))) for k in range(3)]
    elif what == 'pill': [R(-.75, -.5 + k * .6, .15 + k * .5, -.1 + k * .6, .2, W) or R(-.3 + k * .1, -.5 + k * .6, .15 + k * .5, -.1 + k * .6, .2, b if sum(b) < 700 else (240, 190, 40)) for k in range(2)]
    elif what == 'wave': [L([(-1 + t * .1, -.3 + k * .35 + math.sin(t * .63 + k) * .14) for t in range(21)], lerp(b, a, k * .2), .13) for k in range(3)]
    elif what == 'tooth': O(-.6, -.7, .1, .2, (236, 244, 250), outline=b, width=3); O(-.1, -.7, .6, .2, (236, 244, 250), outline=b, width=3); G([(-.55, -.2), (.55, -.2), (.35, .8), (.1, .2), (-.1, .2), (-.35, .8)], (236, 244, 250))
    elif what == 'sun': burst(d, x, y, r * .95, r * .62, 12, (255, 220, 60)); C(0, 0, .52, (255, 180, 30))
    elif what == 'cross': R(-.8, -.3, .8, .3, .28, (226, 178, 130)); R(-.28, -.24, .28, .24, .05, (246, 220, 190)); [C(e + f * .1, g * .1, .03, (180, 130, 90)) for e in (-.55, .55) for f in (-1, 1) for g in (-1, 1)]
    elif what == 'bug': O(-.35, -.35, .35, .8, K); C(0, -.5, .24, K); [O(s * .35 - .4, -.35, s * .35 + .4, .15, (200, 220, 230)) for s in (-1, 1)]; [L([(s * .2, .1 + k * .22), (s * .75, -.05 + k * .35)], K, .06) for s in (-1, 1) for k in range(3)]; d.ellipse([x - r, y - r, x + r, y + r], outline=(220, 30, 30), width=max(3, int(.12 * r))); L([(-.7, -.7), (.7, .7)], (220, 30, 30), .12)
    elif what == 'eye': O(-.95, -.5, .95, .5, W, outline=b, width=4); C(0, 0, .42, (70, 150, 220)); C(0, 0, .2, K); C(-.12, -.14, .08, W)
    elif what == 'moon': C(0, 0, .75, (255, 240, 170)); C(.32, -.18, .62, a); [burst(d, x + u * r, y + v * r, r * .13, r * .05, 5, W) for u, v in ((.5, -.3), (.2, .1), (.75, .3))]
    elif what in ('noodle', 'bowl'): [L([(-.55 + k * .22, -.1), (-.45 + k * .2 + .1 * math.sin(k), -.75)], (250, 220, 130), .08) for k in range(6)]; G([(-.85, -.1), (.85, -.1), (.5, .7), (-.5, .7)], W); L([(-.85, -.05), (.85, -.05)], b, .10)
    elif what == 'loaf': R(-.85, -.3, .85, .6, .1, (226, 160, 84)); [O(-.9 + k * .42, -.62, -.35 + k * .42, .1, (206, 130, 60)) for k in range(4)]
    elif what == 'egg': [O(-.95 + k * .48, -.45, -.48 + k * .48, .35, (250, 240, 226), outline=(190, 150, 110), width=3) for k in range(4)]
    elif what in ('nuts', 'beans', 'grain'): f = dict(nuts=(222, 164, 90), beans=(70, 40, 60), grain=(240, 234, 214))[what]; [d.ellipse([x + (u - .2) * r, y + (v - .13) * r, x + (u + .2) * r, y + (v + .13) * r], fill=f, outline=lerp(f, K, .4), width=2) for u, v in [(rng.random() * 1.6 - .8, rng.random() * 1.2 - .5) for _ in range(16)]]
    elif what == 'rings': [d.ellipse([x + (u - .22) * r, y + (v - .22) * r, x + (u + .22) * r, y + (v + .22) * r], outline=c, width=max(4, int(.12 * r))) for u, v, c in [(rng.random() * 1.5 - .75, rng.random() * 1.2 - .6, rng.choice([(240, 60, 60), (250, 200, 40), (60, 110, 230), (250, 130, 30)])) for _ in range(13)]]
    elif what == 'cup': R(-.6, -.4, .4, .6, .18, W); d.arc([x + .2 * r, y - .2 * r, x + .8 * r, y + .4 * r], 270, 90, fill=W, width=max(4, int(.13 * r))); O(-.52, -.45, .32, -.2, (80, 40, 20)); R(-.85, .6, .65, .72, .05, W)
    elif what == 'battery': [R(-.7 + k * .52, -.6, -.3 + k * .52, .75, .06, b) or R(-.6 + k * .52, -.75, -.4 + k * .52, -.58, .03, (200, 204, 210)) or R(-.7 + k * .52, -.1, -.3 + k * .52, .75, .06, (40, 40, 46)) for k in range(3)]
    elif what == 'snow': [L([(-math.cos(q) * .85, -math.sin(q) * .85), (math.cos(q) * .85, math.sin(q) * .85)], W, .12) for q in (0, math.pi / 3, 2 * math.pi / 3)]
    elif what == 'tire': C(0, 0, .85, (24, 24, 26)); C(0, 0, .48, (190, 194, 200)); [C(math.cos(k * 1.257) * .28, math.sin(k * 1.257) * .28, .07, K) for k in range(5)]
    elif what == 'bolt': G([(.15, -.95), (-.55, .15), (-.05, .15), (-.2, .95), (.55, -.2), (.05, -.2)], b)
    elif what == 'palm': L([(0, .9), (.05, .2), (-.05, -.3)], (130, 90, 50), .16); [L([(-.05, -.3), (math.cos(q) * .5, -.3 - math.sin(q) * .5 - .1), (math.cos(q) * .95, -.3 - math.sin(q) * .4 + .25)], (70, 210, 110), .16) for q in (0, .7, 1.57, 2.4, 3.14)]
    elif what == 'plug': R(-.4, -.3, .4, .5, .12, b); R(-.25, -.7, -.12, -.3, .03, (120, 124, 130)); R(.12, -.7, .25, -.3, .03, (120, 124, 130)); L([(0, .5), (0, .95)], b, .12)
    elif what == 'note': L([(-.3, .5), (-.3, -.6), (.5, -.75), (.5, .35)], b, .12); C(-.45, .52, .2, b); C(.35, .38, .2, b)
    elif what == 'spade': G([(0, -.9), (.75, .2), (-.75, .2)], K if sum(a) > 380 else W); [C(s * .36, .25, .38, K if sum(a) > 380 else W) for s in (-1, 1)]; G([(0, .2), (.25, .95), (-.25, .95)], K if sum(a) > 380 else W)
    elif what == 'bulb': G([(-.2, -.1), (-.95, -.8), (.95, -.8), (.2, -.1)], (255, 250, 210)); R(-.24, -.1, .24, .95, .08, K); R(-.32, -.2, .32, .02, .05, (120, 124, 130))
    elif what == 'heart': [C(s * .36, -.25, .42, (220, 30, 60)) for s in (-1, 1)]; G([(-.76, -.08), (.76, -.08), (0, .85)], (220, 30, 60))
    elif what == 'star': burst(d, x, y, r * .9, r * .4, 5, (255, 236, 90))

def ware(i, S=256):
    words, a, b, what = __import__('goods_list').WARES[i]; rng = random.Random(i * 13 + 5); im = shade((S, S), lerp(a, (255, 255, 255), .10), lerp(a, (0, 0, 0), .22)); d = ImageDraw.Draw(im); dark = sum(a) < 380; soft = lerp(a, (255, 255, 255) if dark else (0, 0, 0), .16)
    if what == 'band': # a cigarette pack: the lid's line, a crest, a stripe, the warning
        d.rectangle([0, S * .30, S, S * .31], fill=lerp(a, (0, 0, 0), .5)); d.polygon([(0, S * .44), (S * .5, S * .36), (S, S * .44), (S, S * .70), (S * .5, S * .62), (0, S * .70)], fill=b); word(im, words, S / 2, S * .535, S * .78, S * .19, a if sum(a) < 640 else (255, 255, 255)); burst(d, S / 2, S * .16, S * .10, S * .07, 8, b); d.rectangle([0, S * .80, S, S], fill=(244, 244, 240)); word(im, 'SURGEON GENERAL\nWARNING: YOU KNOW', S / 2, S * .90, S * .9, S * .15, (16, 16, 18)); return np.asarray(im, float) / 255
    k = i % 4
    if k == 0: d.polygon([(0, S * .50), (S, S * .36), (S, S), (0, S)], fill=soft)
    elif k == 1: d.ellipse([S * .06, S * .34, S * .94, S * 1.10], fill=soft)
    elif k == 2: [d.polygon([(q * S * .2 - S * .3, S), (q * S * .2 - S * .2, S), (q * S * .2 + S * .3, 0), (q * S * .2 + S * .2, 0)], fill=lerp(a, soft, .55)) for q in range(8)]
    else: d.rectangle([0, S * .40, S, S * .86], fill=soft)
    picture(d, what, S * .5, S * .635, S * .215, a, b, rng); word(im, words, S / 2, S * .215, S * .86, S * .33, b, (12, 12, 14) if sum(b) > 420 else None, 4 if sum(b) > 420 and dark or sum(b) > 600 else 0)
    d.rectangle([0, S * .915, S, S], fill=lerp(a, (0, 0, 0), .55)); word(im, rng.choice(['NEW LOOK, SAME STUFF', 'MADE IN HIALEAH', 'AS SEEN ON A BILLBOARD', 'VALUE SIZE', 'QUALITY SINCE 1995', 'ASK YOUR COUSIN']), S / 2, S * .957, S * .8, S * .05, (240, 240, 236))
    for q in range(16): d.rectangle([S * (.80 + q * .0085), S * .845, S * (.80 + q * .0085) + (1 if q % 3 else 2), S * .895], fill=(16, 16, 18)) if q == 0 or rng.random() > .25 else None
    return np.asarray(im, float) / 255

def wares():
    """2048: 8 by 8 boxes, bags, jugs and tins."""
    S = 256; col = np.zeros((2048, 2048, 3)); rough = np.full((2048, 2048), .38); f = T.fbm(6, 9, 4, S)
    for i in range(64): y, x = (i // 8) * S, (i % 8) * S; col[y:y + S, x:x + S] = np.clip(ware(i, S) * (.97 + .06 * f[..., None]), 0, 1)
    T.save('wares', col, np.zeros((2048, 2048)), 1, rough=rough)

def tickets():
    """1536 by 1024: scratch-offs, 4 across and 2 down. The six spots' places are Game/ScratchView.Spot; the silver is put on in the game."""
    W, H = 384, 512; sheet = Image.new('RGB', (W * 4, H * 2), (30, 30, 34)); looks = [('LUCKY\nGATOR', '$1', (24, 120, 50), (230, 250, 90), 'gator', '$1,000'), ('CAFECITO\nCASH', '$2', (110, 50, 20), (255, 220, 150), 'cup', '$2,000'), ('SUNSHINE\n7s', '$5', (250, 150, 20), (255, 255, 255), 'sun', '$5,000'), ('I-95\nJACKPOT', '$10', (20, 50, 150), (255, 255, 255), 'bolt', '$10,000'), ('FULL\nTANK', '$20', (150, 12, 26), (255, 214, 80), 'drop', '$20,000')]
    for i, (name, price, a, b, what, top) in enumerate(looks):
        im = shade((W, H), lerp(a, (255, 255, 255), .25), lerp(a, (0, 0, 0), .35)); d = ImageDraw.Draw(im); rng = random.Random(i)
        for k in range(24): t = k / 24 * 2 * math.pi; d.polygon([(W / 2, H * .22), (W / 2 + math.cos(t) * 700, H * .22 + math.sin(t) * 700), (W / 2 + math.cos(t + .13) * 700, H * .22 + math.sin(t + .13) * 700)], fill=lerp(a, (255, 255, 255), .16))
        picture(d, what, W * .82, H * .115, W * .115, a, b, rng); word(im, name, W * .40, H * .135, W * .66, H * .20, b, (16, 14, 18), 6, turn=4); d.rounded_rectangle([W * .06, H * .255, W * .94, H * .345], 12, fill=(16, 14, 18)); word(im, 'WIN UP TO ' + top, W / 2, H * .30, W * .82, H * .06, (255, 214, 60))
        d.rounded_rectangle([W * .05, H * .395, W * .95, H * .84], 16, fill=lerp(a, (0, 0, 0), .55), outline=b, width=5); word(im, 'MATCH 3 LIKE AMOUNTS', W / 2, H * .413, W * .6, H * .026, b)
        d.rectangle([0, H * .875, W, H], fill=(245, 242, 232)); word(im, price, W * .13, H * .935, W * .2, H * .09, (170, 16, 30)); word(im, 'MUST BE 18. OVERALL ODDS: ABOUT 1 IN 4.\nMOSTLY YOUR OWN MONEY BACK.', W * .47, H * .935, W * .44, H * .05, (40, 40, 44)); [d.rectangle([W * (.73 + q * .0095), H * .90, W * (.73 + q * .0095) + (2 if q % 3 else 3), H * .975], fill=(16, 16, 18)) for q in range(25) if rng.random() > .3]
        for r in range(2):
            for c in range(3): x, y = (.085 + c * .285) * W, (.43 + r * .20) * H; d.rounded_rectangle([x, y, x + .26 * W, y + .175 * H], 14, fill=(182, 184, 190)); word(im, '$', x + .13 * W, y + .0875 * H, 60, 56, (150, 152, 160))
        sheet.paste(im, ((i % 4) * W, (i // 4) * H))
    col = np.asarray(sheet, float) / 255; T.save('tickets', col, np.zeros((H * 2, W * 4)), 1, rough=.3)

# ---------------------------------------------------------------- posters: 4 by 4 cells of 512

def posters():
    S = 512; sheet = Image.new('RGB', (2048, 2048), (30, 30, 34))
    def cell(i, im): sheet.paste(im.resize((S, S), Image.LANCZOS), ((i % 4) * S, (i // 4) * S))
    def drink(d, x, y, h, body, label): w = h * .28; d.rounded_rectangle([x - w / 2, y - h * .62, x + w / 2, y], w * .2, fill=body); d.polygon([(x - w / 2, y - h * .6), (x - w * .18, y - h * .85), (x + w * .18, y - h * .85), (x + w / 2, y - h * .6)], fill=body); d.rectangle([x - w * .2, y - h, x + w * .2, y - h * .85], fill=label); d.rectangle([x - w / 2, y - h * .45, x + w / 2, y - h * .2], fill=label)
    def card(top, bottom): im = shade((S, S), top, bottom); return im, ImageDraw.Draw(im)
    im, d = card((24, 44, 96), (10, 20, 52)); d.rectangle([0, 0, S, 86], fill=(206, 28, 34)); word(im, 'COOLER DEAL', S / 2, 44, 440, 62, (255, 255, 255)); word(im, 'BUY 2\nGET 1', S / 2, 180, 420, 190, (255, 255, 255)); word(im, 'FREE!', S / 2, 330, 460, 130, (255, 214, 40), (120, 10, 10), 8, 5); [drink(d, 120 + k * 135, 500, 96, c, l) for k, (c, l) in enumerate([((200, 30, 30), (250, 250, 250)), ((60, 170, 60), (250, 240, 80)), ((250, 140, 20), (255, 250, 220))])]; cell(0, im)
    # The tall beach panel by the coolers (stretched to its shape on the wall).
    im, d = card((40, 150, 220), (170, 225, 240)); d.ellipse([330, 40, 440, 150], fill=(255, 246, 200)); d.rectangle([0, 400, S, S], fill=(236, 214, 160)); d.rectangle([0, 350, S, 402], fill=(30, 150, 180))
    for k in range(9): a = math.radians(20 + k * 17); d.line([(-10 + math.cos(a) * t * 62, 10 + math.sin(a) * t * 38 + t * t * 3.2) for t in range(8)], fill=(18, 84, 48), width=22 - k, joint='curve')
    d.rounded_rectangle([190, 210, 330, 480], 30, fill=(214, 240, 236)); d.rounded_rectangle([222, 130, 298, 230], 18, fill=(214, 240, 236)); d.rectangle([190, 300, 330, 420], fill=(20, 130, 80)); word(im, 'LIMÓN\nSPRINGS', 260, 360, 130, 100, (250, 250, 130)); d.pieslice([236, 60, 350, 174], 150, 330, fill=(120, 200, 50)); d.pieslice([248, 72, 338, 162], 150, 330, fill=(226, 246, 160))
    rng = random.Random(3); [d.ellipse([x - r, y - r, x + r, y + r], fill=(245, 255, 255)) for x, y, r in [(195 + rng.random() * 130, 215 + rng.random() * 260, 1 + rng.random() * 4) for _ in range(90)]]; cell(1, im)
    im, d = card((250, 176, 30), (214, 90, 14)); word(im, 'HOT DOG\n+ POP', S / 2, 130, 450, 200, (255, 255, 255), (110, 30, 10), 8, 4); d.rounded_rectangle([90, 285, 420, 365], 40, fill=(222, 160, 84)); d.rounded_rectangle([70, 268, 440, 322], 27, fill=(176, 52, 30)); d.line([(90 + t * 13, 292 + (8 if t % 2 else -8)) for t in range(26)], fill=(255, 214, 40), width=9, joint='curve'); burst(d, 400, 430, 86, 70, 12, (206, 24, 30)); word(im, '$4', 400, 430, 110, 90, (255, 255, 255)); cell(2, im)
    im, d = card((14, 14, 16), (34, 60, 14)); word(im, 'VOLT\nMULE', S / 2, 170, 460, 280, (130, 255, 50), (10, 40, 0), 8, 6, .2); word(im, '2 FOR $6', S / 2, 420, 380, 90, (255, 255, 255)); cell(3, im)
    im, d = card((28, 110, 54), (10, 60, 26)); word(im, 'SUBS', S / 2, 110, 440, 170, (255, 255, 255)); d.rounded_rectangle([60, 215, 452, 300], 40, fill=(226, 176, 100)); d.rectangle([70, 285, 442, 312], fill=(120, 200, 60)); d.rectangle([70, 310, 442, 330], fill=(220, 60, 50)); d.rounded_rectangle([60, 325, 452, 380], 24, fill=(206, 150, 80)); word(im, 'MADE FRESH  $5.99', S / 2, 440, 440, 70, (255, 230, 90)); cell(4, im)
    im, d = card((250, 206, 30), (240, 160, 10)); word(im, 'SUNSHINE\nLOTTO', S / 2, 110, 460, 180, (150, 16, 40)); d.rounded_rectangle([40, 230, 472, 370], 20, fill=(16, 16, 20)); word(im, '$310 MILLION', S / 2, 300, 400, 100, (255, 70, 40)); word(im, 'TONIGHT', S / 2, 435, 400, 90, (30, 30, 34)); cell(5, im)
    im, d = card((70, 40, 26), (30, 16, 10)); d.rounded_rectangle([150, 190, 340, 400], 30, fill=(244, 238, 226)); d.arc([310, 220, 420, 350], 270, 90, fill=(244, 238, 226), width=26); [d.line([(200 + k * 46 + math.sin(t * .8 + k) * 9, 175 - t * 11) for t in range(9)], fill=(150, 130, 116), width=8, joint='curve') for k in range(3)]; word(im, 'CAFECITO', 245, 295, 170, 50, (90, 40, 20)); word(im, 'ANY SIZE  $1.75', S / 2, 455, 450, 70, (255, 214, 130)); cell(6, im)
    im, d = card((20, 86, 140), (8, 40, 80)); word(im, 'LIVE\nBAIT', S / 2, 160, 440, 260, (255, 255, 255), (4, 24, 50), 8); d.ellipse([110, 330, 350, 440], fill=(250, 170, 60)); d.polygon([(330, 385), (430, 325), (430, 445)], fill=(250, 170, 60)); d.ellipse([150, 365, 172, 387], fill=(10, 10, 10)); cell(7, im)
    im, d = card((220, 240, 250), (120, 190, 230)); word(im, 'ICE', S / 2, 190, 430, 280, (20, 80, 170), (255, 255, 255), 12); d.polygon([(0, 330)] + [(k * 40, 330 + (34 if k % 2 else 0) + (k * 37 % 23)) for k in range(14)] + [(S, 330), (S, 300), (0, 300)], fill=(255, 255, 255)); word(im, '10 LB BAG  $2.99', S / 2, 430, 440, 70, (16, 50, 110)); cell(8, im)
    im, d = card((240, 240, 236), (220, 220, 214)); d.rectangle([14, 14, 498, 498], outline=(190, 20, 30), width=16); word(im, 'WE\nCARD', S / 2, 170, 400, 260, (190, 20, 30)); word(im, 'UNDER 30?\nSHOW ID', S / 2, 400, 380, 130, (20, 20, 24)); cell(9, im)
    im, d = card((18, 18, 20), (10, 10, 12)); word(im, 'HOT FOOD', S / 2, 50, 440, 66, (255, 190, 60)); [(word(im, a, 170, 130 + k * 62, 270, 40, (245, 245, 240)), word(im, b, 440, 130 + k * 62, 110, 40, (255, 190, 60))) for k, (a, b) in enumerate([('ROLLER DOG', '1.99'), ('CUBAN PRESS', '6.49'), ('EMPANADA', '2.79'), ('CROQUETAS (3)', '3.25'), ('WINGS (6)', '5.99'), ('PASTELITO', '1.89')])]; cell(10, im)
    im, d = card((206, 220, 200), (180, 196, 172)); d.rectangle([20, 20, 492, 492], outline=(60, 70, 60), width=8); word(im, 'PAY INSIDE\nOR INSERT CARD', S / 2, 400, 420, 120, (30, 40, 30)); cell(11, im)
    im, d = card((238, 234, 222), (226, 220, 204)); word(im, 'THE CAUSEWAY', S / 2, 56, 470, 70, (16, 16, 18)); d.rectangle([20, 100, 492, 106], fill=(16, 16, 18)); word(im, 'I-95 STILL\nBACKED UP', S / 2, 180, 460, 130, (16, 16, 18)); d.rectangle([30, 260, 260, 420], fill=(120, 120, 118)); [d.rectangle([280, 262 + k * 17, 480 - (k * 53 % 60), 270 + k * 17], fill=(120, 118, 112)) for k in range(14)]; cell(12, im)
    im, d = card((250, 220, 40), (240, 200, 20)); word(im, "SMILE!\nYOU'RE ON\nCAMERA", S / 2, 190, 440, 320, (16, 16, 18)); d.ellipse([200, 380, 312, 492], outline=(16, 16, 18), width=12); d.arc([226, 400, 286, 466], 20, 160, fill=(16, 16, 18), width=8); cell(13, im)
    im, d = card((200, 24, 30), (110, 8, 14)); word(im, 'FUEGO\nCURLS', S / 2, 170, 460, 270, (255, 190, 30), (60, 0, 0), 10, 6, .15); word(im, '2 / $4', S / 2, 410, 360, 120, (255, 255, 255)); cell(14, im)
    im, d = card((30, 130, 210), (10, 60, 130)); [d.ellipse([x - r, y - r, x + r, y + r], outline=(200, 235, 250), width=4) for x, y, r in [(rng.random() * S, 260 + rng.random() * 240, 8 + rng.random() * 34) for _ in range(40)]]; word(im, 'CAR\nWASH', S / 2, 150, 440, 250, (255, 255, 255), (6, 40, 90), 10); word(im, 'WITH FILL-UP $6', S / 2, 440, 440, 70, (255, 230, 70)); cell(15, im)
    col = np.asarray(sheet, float) / 255; T.save('posters', col, np.zeros((2048, 2048)), 1, rough=.38)

# ---------------------------------------------------------------- the brands: 2048 square, see-through. Row by row: a round badge (512) and a name (1536 by 512)

def signs():
    K = 2; sheet = Image.new('RGBA', (2048, 2048), (0, 0, 0, 0))
    def disc(paint):
        im = Image.new('RGBA', (512 * K, 512 * K), (0, 0, 0, 0)); d = ImageDraw.Draw(im); paint(im, d, 512 * K); m = Image.new('L', im.size, 0); ImageDraw.Draw(m).ellipse([10 * K, 10 * K, 502 * K, 502 * K], fill=255); out = Image.new('RGBA', im.size, (0, 0, 0, 0)); out.paste(im, (0, 0), m); return out.resize((512, 512), Image.LANCZOS)
    def curve(p, n=60):
        o = []
        for i in range(len(p) - 1):
            a, b, c, e = p[max(0, i - 1)], p[i], p[i + 1], p[min(len(p) - 1, i + 2)]
            for k in range(n // len(p) + 2): t = k / (n // len(p) + 2); o.append(tuple(.5 * (2 * b[j] + (c[j] - a[j]) * t + (2 * a[j] - 5 * b[j] + 4 * c[j] - e[j]) * t * t + (3 * b[j] - a[j] - 3 * c[j] + e[j]) * t ** 3) for j in (0, 1)))
        o.append(p[-1]); return o
    def thick(d, pts, w0, w1, fill):
        for i, (x, y) in enumerate(pts): r = w0 + (w1 - w0) * i / len(pts); d.ellipse([x - r, y - r, x + r, y + r], fill=fill)
    def name(text, fill, y, edge=None, w=1480, h=360, skew=0.): im = Image.new('RGBA', (1536, 512), (0, 0, 0, 0)); word(im, text, 768, 256, w, h, fill, edge, 10 if edge else 0, 0, skew); sheet.alpha_composite(im, (512, y))
    def sunny(im, d, S):
        d.rectangle([0, 0, S, S], fill=(255, 196, 0)); d.ellipse([S * .17, S * .17, S * .83, S * .83], fill=(255, 120, 0)); d.ellipse([S * .21, S * .21, S * .79, S * .79], fill=(255, 236, 190))
        for k in range(8): a0 = k * 45 + 5; d.pieslice([S * .24, S * .24, S * .76, S * .76], a0, a0 + 35, fill=(255, 140, 10))
        d.rectangle([0, S * .66, S, S], fill=(24, 22, 26)); [d.polygon([(S * (.5 - .015 - k * .02), S * (.70 + k * .09)), (S * (.5 + .015 + k * .02), S * (.70 + k * .09)), (S * (.5 + .025 + k * .02), S * (.75 + k * .09)), (S * (.5 - .025 - k * .02), S * (.75 + k * .09))], fill=(255, 214, 40)) for k in range(4)]
    def gator(im, d, S):
        d.rectangle([0, 0, S, S], fill=(250, 226, 150)); d.ellipse([S * .06, S * .06, S * .94, S * .94], fill=(20, 104, 60)); d.ellipse([S * .09, S * .09, S * .91, S * .91], fill=(250, 226, 150)); g, dk = (52, 150, 62), (24, 92, 40); u = S / 512
        head = curve([(60, 300), (70, 262), (130, 250), (210, 246), (262, 226), (290, 176), (338, 168), (372, 200), (420, 230), (452, 300), (440, 400)], 90); d.polygon([(x * u, y * u) for x, y in head + [(300, 420), (250, 372), (150, 356), (80, 346)]], fill=g); d.polygon([(x * u, y * u) for x, y in curve([(74, 322), (160, 332), (260, 344), (330, 330)], 40) + [(330, 352), (250, 372), (150, 356), (80, 346)]], fill=(238, 232, 190))
        for k in range(9): x = 92 + k * 25; d.polygon([(x * u, (318 + k * 2) * u), ((x + 16) * u, (320 + k * 2) * u), ((x + 8) * u, (340 + k * 2) * u)], fill=(255, 255, 255))
        d.line([(x * u, y * u) for x, y in curve([(70, 316), (160, 326), (260, 338), (336, 322)], 40)], fill=(12, 50, 26), width=int(7 * u)); d.ellipse([76 * u, 262 * u, 100 * u, 280 * u], fill=dk); [d.polygon([((360 + k * 22) * u, (196 + k * 24) * u), ((388 + k * 20) * u, (180 + k * 26) * u), ((384 + k * 22) * u, (224 + k * 24) * u)], fill=dk) for k in range(4)]
        d.rounded_rectangle([252 * u, 190 * u, 360 * u, 238 * u], 14 * u, fill=(14, 14, 18)); d.line([(356 * u, 206 * u), (424 * u, 238 * u)], fill=(14, 14, 18), width=int(9 * u)); d.polygon([(266 * u, 198 * u), (300 * u, 198 * u), (280 * u, 226 * u), (262 * u, 226 * u)], fill=(120, 190, 220))
    def flamingo(im, d, S):
        u = S / 512; d.rectangle([0, 0, S, S], fill=(16, 26, 66)); d.pieslice([0, 0, S, S], 120, 300, fill=(214, 20, 40)); d.ellipse([S * .10, S * .10, S * .90, S * .90], fill=(250, 250, 250)); pk = (240, 70, 110)
        d.ellipse([200 * u, 252 * u, 386 * u, 362 * u], fill=pk); d.polygon([(330 * u, 276 * u), (432 * u, 330 * u), (340 * u, 352 * u)], fill=(214, 40, 84)); thick(d, [(x * u, y * u) for x, y in curve([(232, 300), (180, 262), (170, 208), (214, 176), (240, 140), (212, 104), (176, 110)], 160)], 24 * u, 15 * u, pk); d.ellipse([156 * u, 88 * u, 204 * u, 130 * u], fill=pk); d.polygon([(164 * u, 98 * u), (122 * u, 126 * u), (128 * u, 158 * u), (146 * u, 138 * u), (172 * u, 124 * u)], fill=(250, 240, 230)); d.polygon([(133 * u, 122 * u), (120 * u, 130 * u), (128 * u, 158 * u), (142 * u, 138 * u)], fill=(16, 16, 20)); d.ellipse([174 * u, 100 * u, 184 * u, 110 * u], fill=(16, 16, 20)); d.line([(290 * u, 350 * u), (286 * u, 452 * u)], fill=(214, 40, 84), width=int(10 * u)); d.line([(306 * u, 350 * u), (350 * u, 396 * u), (296 * u, 418 * u)], fill=(214, 40, 84), width=int(10 * u), joint='curve')
    def pelican(im, d, S):
        u = S / 512; d.rectangle([0, 0, S, S], fill=(18, 110, 170)); [d.polygon([(S / 2, S * .66), (S / 2 + math.cos(math.radians(180 + k * 15)) * S, S * .66 + math.sin(math.radians(180 + k * 15)) * S), (S / 2 + math.cos(math.radians(187.5 + k * 15)) * S, S * .66 + math.sin(math.radians(187.5 + k * 15)) * S)], fill=(80, 190, 214)) for k in range(12)]
        d.rectangle([0, S * .66, S, S], fill=(250, 236, 206)); w = (252, 252, 248); d.polygon([(x * u, y * u) for x, y in curve([(196, 372), (180, 300), (232, 262), (320, 266), (420, 300), (440, 330), (360, 372)], 70)], fill=w); thick(d, [(x * u, y * u) for x, y in curve([(226, 300), (204, 244), (232, 196), (226, 150), (196, 138)], 120)], 26 * u, 20 * u, w); d.ellipse([172 * u, 112 * u, 230 * u, 166 * u], fill=w); d.polygon([(184 * u, 128 * u), (60 * u, 232 * u), (66 * u, 240 * u), (190 * u, 150 * u)], fill=(250, 170, 30)); d.polygon([(x * u, y * u) for x, y in curve([(188, 150), (176, 210), (120, 236), (66, 240)], 40)], fill=(240, 120, 30)); d.ellipse([190 * u, 126 * u, 202 * u, 138 * u], fill=(16, 16, 20)); [d.line([((250 + k * 30) * u, 372 * u), ((250 + k * 30) * u, 420 * u)], fill=(240, 120, 30), width=int(9 * u)) for k in (0, 1)]
        d.polygon([(300 * u, 286 * u), (430 * u, 316 * u), (330 * u, 350 * u)], fill=(150, 170, 180))
    for k, p in enumerate((sunny, gator, flamingo, pelican)): sheet.alpha_composite(disc(p), (0, k * 512))
    name('SUNNY SIDE', (255, 214, 0, 255), 0); name('GATOR GAS', (250, 240, 214, 255), 512, (12, 70, 38, 255)); name('CYPRESS STOP', (255, 255, 255, 255), 1024, skew=.12); name('PELICAN PETRO', (255, 255, 255, 255), 1536, w=1500)
    a = np.asarray(sheet, float).copy(); rgbp = a[..., :3]; al = a[..., 3:]; # spread the ink outward so its edges don't go dark
    f = Image.fromarray((rgbp * (al > 0)).astype(np.uint8)); w = Image.fromarray(((al[..., 0] > 0) * 255).astype(np.uint8)); fb = np.asarray(f.filter(ImageFilter.GaussianBlur(6)), float); wb = np.asarray(w.filter(ImageFilter.GaussianBlur(6)), float)[..., None] / 255; a[..., :3] = np.where(al > 0, rgbp, np.clip(fb / np.maximum(wb, .02), 0, 255)); Image.fromarray(a.astype(np.uint8)).save(os.path.join(T.OUT, 'signs_c.png'), optimize=True); print('signs')

def neon():
    """The red tube sign on Sunny Side's brick wall: a rounded frame and one word in thin letters, 1024 by 384, see-through."""
    im = Image.new('RGBA', (2048, 768), (0, 0, 0, 0)); d = ImageDraw.Draw(im); d.rounded_rectangle([30, 30, 2018, 738], 120, outline=(255, 60, 60, 255), width=30); f = fit("SUNNY'S", 1660, 430, 760); d.text((1024, 384), "SUNNY'S", font=f, anchor='mm', fill=(0, 0, 0, 0), stroke_width=13, stroke_fill=(255, 60, 60, 255)); m = Image.new('L', im.size, 0); ImageDraw.Draw(m).text((1024, 384), "SUNNY'S", font=f, anchor='mm', fill=255); a = np.asarray(im).copy(); a[..., 3] = np.where(np.asarray(m.filter(ImageFilter.MinFilter(15))) > 128, 0, a[..., 3]); a[..., :3] = (255, 60, 60); Image.fromarray(a).resize((1024, 384), Image.LANCZOS).save(os.path.join(T.OUT, 'neon_c.png'), optimize=True); print('neon')

SETS = dict(goods=goods, wares=wares, tickets=tickets, drinks=drinks, posters=posters, signs=signs, neon=neon)
