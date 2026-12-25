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
    ('VOLT\nMULE', (12, 12, 14), (12, 12, 14), (120, 255, 40), 'c'), ('RED\nPELICAN', (190, 196, 204), (190, 196, 204), (214, 24, 40), 'c'), ('HEAT\nINDEX', (240, 90, 20), (200, 30, 20), (255, 240, 90), 'c'), ('CAFÉ\nCON HIELO', (120, 78, 48), (236, 220, 196), (90, 40, 20), 'c'), ('GINGER\nBITE', (30, 100, 60), (30, 100, 60), (250, 214, 90), 'c'), ('SQUALL\nLINE', (30, 60, 200), (30, 60, 200), (255, 255, 255), 'c'), ('PINK\nGUAVA', (250, 120, 150), (250, 120, 150), (255, 250, 240), 'c'), ('PIÑA\nFIZZ', (250, 214, 60), (250, 214, 60), (30, 110, 70), 'c')]

def drinks():
    W, H = 256, 512; im = Image.new('RGB', (2048, 1024)); rough = np.full((1024, 2048), .14); metal = np.zeros((1024, 2048))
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
    col = np.asarray(im, float) / 255; T.save('drinks', col, np.zeros((1024, 2048)), 1, rough=rough, metal=metal)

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

SETS = dict(goods=goods, drinks=drinks, posters=posters, signs=signs, neon=neon)
