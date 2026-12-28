"""Paints the radio stations' round pictures (Assets/Resources/RadioArt/<station id>.png), all our own drawings.

    python Tools/art/radio_art.py [id ...] [--sheet out.png]

Drawn at 1536 and shrunk to 512. To use a picture of your own instead, save it over the file as a square PNG: --round <file> <id>
cuts any picture to the circle. Needs Pillow and numpy; the letters are the HUD's own (Barlow and Overpass, open licenses)."""
import math, random, sys
from pathlib import Path
import numpy as np
from PIL import Image, ImageChops, ImageDraw, ImageFilter, ImageFont

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / 'Assets/Resources/RadioArt'
N = 1536
C = N / 2


def font(size, name='BarlowSemiCondensed-Bold'):
    path = ROOT / f'Assets/ThirdParty/Fonts/{name}.ttf'
    return ImageFont.truetype(str(path) if path.exists() else name, size)


def rgb(h):
    return tuple(int(h[i:i + 2], 16) for i in (1, 3, 5))


def gradient(*stops):
    """Top to bottom through colors: (place 0-1, '#color')."""
    y = np.linspace(0, 1, N)
    col = np.stack([np.interp(y, [s[0] for s in stops], [rgb(s[1])[k] for s in stops]) for k in range(3)], 1)
    return Image.fromarray(np.repeat(col[:, None], N, 1).astype(np.uint8))


def layer():
    im = Image.new('RGBA', (N, N), (0, 0, 0, 0))
    return im, ImageDraw.Draw(im)


def over(im, top, blur=0):
    if blur:
        top = top.filter(ImageFilter.GaussianBlur(blur))
    return Image.alpha_composite(im.convert('RGBA'), top).convert('RGB')


def light(im, top, blur, k=1.0):
    """Adds a blurred copy, the way light does."""
    g = Image.new('RGB', (N, N))
    g.paste(top, (0, 0), top)
    g = g.filter(ImageFilter.GaussianBlur(blur))
    if k != 1:
        g = g.point(lambda v: min(255, int(v * k)))
    return ImageChops.add(im, g)


def title(im, text, y, size, color, glow=None, spread=0, name='BarlowSemiCondensed-Bold'):
    """Letters centered at y, with extra space between them if asked, made small enough for the circle there."""
    top, d = layer()
    while True:
        f = font(size, name)
        w = sum(d.textlength(c, font=f) for c in text) + spread * (len(text) - 1)
        if w < 2 * math.sqrt(max(1, (C - 78) ** 2 - (y + size * .36 - C) ** 2)):
            break
        size -= 4
    shade = Image.new('RGBA', (N, N), (0, 0, 0, 0))
    ImageDraw.Draw(shade).rounded_rectangle([C - w / 2 - 30, y - size * .42, C + w / 2 + 30, y + size * .42], 40, fill=(6, 4, 10, 165))
    im = over(im, shade, 34)
    x = C - w / 2
    for c in text:
        d.text((x, y), c, font=f, fill=color, anchor='lm')
        x += d.textlength(c, font=f) + spread
    if glow:
        im = light(im, top, 26, glow)
    dark = Image.new('RGBA', (N, N), (0, 0, 0, 0))
    dark.paste((0, 0, 0, 150), (0, 0), top)
    return over(over(im, dark, 14), top)


def palm(d, x, y, h, lean, color, rnd):
    pts = [(x + lean * (t ** 1.7), y - h * t) for t in np.linspace(0, 1, 24)]
    for i in range(23):
        d.line([pts[i], pts[i + 1]], fill=color, width=int(h * .045 * (1 - .5 * i / 23)) + 2)
    tx, ty = pts[-1]
    for k in range(11):
        a = math.radians(-200 + k * 22 + rnd.uniform(-6, 6))
        L = h * rnd.uniform(.36, .46)
        prev = None
        for t in np.linspace(0, 1, 22):
            px, py = tx + math.cos(a) * L * t, ty + math.sin(a) * L * t * .8 + L * .75 * t * t
            if prev:
                d.line([prev, (px, py)], fill=color, width=max(2, int(h * .014)))
                leaf = h * .10 * math.sin(math.pi * min(1, t * 1.02)) + 2
                d.polygon([(prev[0], prev[1]), (px, py), (px + rnd.uniform(-4, 4), py + leaf)], fill=color)
            prev = (px, py)


def road(d, top, half, color, edge, dash, x0=C):
    d.polygon([(x0 - 5, top), (x0 + 5, top), (x0 + half, N), (x0 - half, N)], fill=color)
    for s in (-1, 1):
        d.polygon([(x0 + s * 4.4, top), (x0 + s * 4.9, top), (x0 + s * half * .93, N), (x0 + s * half * .89, N)], fill=edge)
    z = 1.0
    while z < 60:
        a, b = top + (N - top) / z, top + (N - top) / (z * 1.28)
        wa, wb = half * .035 * (a - top) / (N - top), half * .035 * (b - top) / (N - top)
        d.polygon([(x0 - wa, a), (x0 + wa, a), (x0 + wb, b), (x0 - wb, b)], fill=dash)
        z *= 1.7


def afterglow():
    im = gradient((0, '#1b0b3a'), (.28, '#6a1b6b'), (.48, '#ff4f6d'), (.64, '#ffb14a'), (1, '#ffb14a'))
    top, d = layer()
    r, cy = 400, 740
    d.ellipse([C - r, cy - r, C + r, cy + r], fill=(255, 236, 170, 255))
    for i in range(7):
        y = cy + 30 + i * 52
        d.rectangle([0, y, N, y + 9 + i * 5], fill=(0, 0, 0, 0))
    im = light(im, top, 90, .6)
    im = over(im, top)
    top, d = layer()
    d.rectangle([0, 985, N, N], fill=rgb('#1a0a2b') + (255,))
    rnd = random.Random(4)
    for x in range(0, N, 46):
        h = rnd.randint(20, 120) * (1 if abs(x - C) > 160 else .4)
        d.rectangle([x, 985 - h, x + 44, 990], fill=rgb('#3b1145') + (255,))
    road(d, 985, 760, rgb('#24103a') + (255,), rgb('#ff8a5a') + (255,), rgb('#ffd27a') + (255,))
    ink = rgb('#12061f') + (255,)
    palm(d, 330, 1130, 700, -60, ink, rnd)
    palm(d, 1230, 1150, 800, 50, ink, rnd)
    im = over(im, top)
    return title(im, 'AFTERGLOW', 1225, 226, (255, 240, 214, 255), .7, 4)


def seance():
    im = gradient((0, '#0a0612'), (.5, '#251040'), (1, '#07040c'))
    top, d = layer()
    d.ellipse([C - 470, 170, C + 470, 1110], fill=(120, 62, 200, 255))
    im = light(im, top, 170, .75)
    top, d = layer()
    bone = (232, 222, 255, 255)
    # A planchette, point down, with an eye for its window.
    pts = []
    for t in np.linspace(0, 2 * math.pi, 240):
        s = math.sin(t / 2)
        pts.append((C + 395 * math.sin(t) * s ** 1.2, 300 + 730 * (1 - s ** 2.1) if False else 1040 - 760 * s ** 1.6))
    d.polygon(pts, fill=(16, 9, 28, 255))
    d.line(pts + pts[:2], fill=bone, width=13, joint='curve')
    ex, ey, ew, eh = C, 590, 235, 128
    lid = [(ex - ew + 2 * ew * t, ey - eh * math.sin(math.pi * t)) for t in np.linspace(0, 1, 60)] + [(ex + ew - 2 * ew * t, ey + eh * math.sin(math.pi * t)) for t in np.linspace(0, 1, 60)]
    d.polygon(lid, fill=bone)
    d.ellipse([ex - 112, ey - 112, ex + 112, ey + 112], fill=(133, 60, 225, 255))
    d.ellipse([ex - 58, ey - 58, ex + 58, ey + 58], fill=(8, 4, 14, 255))
    d.ellipse([ex + 18, ey - 60, ex + 52, ey - 26], fill=(255, 255, 255, 255))
    for i in range(9):
        a = math.radians(-160 + i * 17.5)
        r0, r1 = 262, 318 + 26 * (i % 2)
        d.line([(ex + r0 * math.cos(a), ey + 40 + r0 * .85 * math.sin(a)), (ex + r1 * math.cos(a), ey + 40 + r1 * .85 * math.sin(a))], fill=bone, width=10)
    d.arc([C - 58, 800, C + 58, 916], 40, 320, fill=bone, width=16)
    im = over(light(im, top, 22, .5), top)
    # Candles either side.
    for x, h in ((255, 330), (385, 210), (1281, 330), (1151, 210)):
        flame, f = layer()
        y = 1130 - h
        f.polygon([(x, y - 122), (x + 28, y - 40), (x + 14, y - 8), (x - 14, y - 8), (x - 28, y - 40)], fill=(255, 196, 110, 255))
        top, d = layer()
        d.rounded_rectangle([x - 36, y, x + 36, 1150], 12, fill=(196, 178, 220, 255))
        d.rectangle([x + 8, y + 8, x + 36, 1150], fill=(120, 96, 156, 255))
        d.line([(x, y), (x, y - 22)], fill=(20, 10, 20, 255), width=7)
        im = over(im, top)
        im = over(light(light(im, flame, 70, 1.5), flame, 18, .8), flame, 3)
    return title(im, 'SÉANCE', 1255, 250, (240, 230, 255, 255), .8, 26)


def feral():
    im = gradient((0, '#2a0008'), (.5, '#d0102c'), (1, '#1c0005'))
    ink, bone = (12, 2, 4, 255), (250, 238, 222, 255)
    top, d = layer()
    rnd = random.Random(8)
    for i in range(46):  # hackles
        a = 2 * math.pi * i / 46
        r0, r1 = 520, rnd.uniform(690, 790)
        d.polygon([(C + r0 * math.cos(a - .1), C - 90 + r0 * math.sin(a - .1)), (C + r1 * math.cos(a), C - 90 + r1 * math.sin(a)), (C + r0 * math.cos(a + .1), C - 90 + r0 * math.sin(a + .1))], fill=ink)
    d.ellipse([C - 560, C - 650, C + 560, C + 470], fill=ink)
    for s in (-1, 1):
        d.polygon([(C + s * 130, 400), (C + s * 420, 270), (C + s * 380, 420), (C + s * 200, 470)], fill=(255, 46, 77, 255))
        d.ellipse([C + s * 292 - 19, 352, C + s * 292 + 19, 446], fill=ink)
        for k in range(3):
            d.line([(C + s * 50, 470 + k * 42), (C + s * (190 + 30 * k), 520 + k * 44)], fill=(110, 8, 24, 255), width=13)
    d.polygon([(C - 90, 505), (C + 90, 505), (C + 30, 590), (C - 30, 590)], fill=(120, 10, 28, 255))
    mouth = [(C - 455, 640), (C - 230, 690), (C, 660), (C + 230, 690), (C + 455, 640), (C + 330, 960), (C, 1050), (C - 330, 960)]
    d.polygon(mouth, fill=(120, 4, 20, 255))
    for i, x in enumerate(np.linspace(-390, 390, 11)):
        long = 215 if abs(abs(x) - 234) < 20 else 105
        y = 648 + 38 * (1 - abs(abs(x) - 230) / 230)
        d.polygon([(C + x - 38, y - 8), (C + x + 38, y - 8), (C + x + 4, y + long)], fill=bone)
    for i, x in enumerate(np.linspace(-290, 290, 9)):
        long = 185 if abs(abs(x) - 217) < 20 else 88
        y = 1046 - 92 * abs(x) / 330
        d.polygon([(C + x - 34, y + 4), (C + x + 34, y + 4), (C + x - 3, y - long)], fill=bone)
    im = over(im, top)
    top, d = layer()
    for k in range(4):  # claws through it
        x = 300 + k * 120
        d.polygon([(x + 610, 90), (x + 640, 96), (x + 60, 1180), (x + 40, 1170)], fill=(255, 60, 84, 70))
    im = over(im, top)
    return title(im, 'FERAL', 1245, 300, bone, .35, 18)


def polnoch():
    im = gradient((0, '#050a1c'), (.45, '#12306e'), (.75, '#3b6fc4'), (1, '#0a1636'))
    top, d = layer()
    d.ellipse([850, 200, 1150, 500], fill=(226, 238, 255, 255))
    im = over(light(im, top, 110, .8), top)
    top, d = layer()
    d.ellipse([895, 270, 965, 340], fill=(190, 208, 238, 255))
    d.ellipse([1010, 350, 1070, 410], fill=(196, 214, 242, 255))
    im = over(im, top, 5)
    rnd = random.Random(12)
    glow, g = layer()
    top, d = layer()
    for x0, y0, cols, rows, w, h, c in ((60, 470, 7, 11, 62, 66, '#2b4380'), (1010, 610, 8, 9, 62, 66, '#233a72'), (470, 640, 9, 9, 62, 62, '#131f44')):
        W, H = cols * w + 24, rows * h + 400
        d.rectangle([x0, y0, x0 + W, y0 + H], fill=rgb(c) + (255,))
        for j in range(rows):
            d.line([(x0, y0 + 20 + j * h), (x0 + W, y0 + 20 + j * h)], fill=(70, 98, 160, 255), width=4)
            for i in range(cols):
                x, y = x0 + 26 + i * w, y0 + 34 + j * h
                on = rnd.random()
                col = (255, 206, 120, 255) if on < .24 else (255, 120, 170, 255) if on < .29 else (120, 190, 255, 255) if on < .34 else (12, 20, 44, 255)
                d.rectangle([x, y, x + 36, y + 36], fill=col)
                if on < .34:
                    g.rectangle([x, y, x + 36, y + 36], fill=col)
        d.line([(x0 + W * .7, y0), (x0 + W * .7, y0 - 90)], fill=rgb(c) + (255,), width=8)
        d.line([(x0 + W * .7 - 34, y0 - 66), (x0 + W * .7 + 34, y0 - 66)], fill=rgb(c) + (255,), width=6)
    im = light(over(im, top), glow, 24, .8)
    top, d = layer()
    d.polygon([(0, 1120), (400, 1085), (900, 1110), (N, 1075), (N, N), (0, N)], fill=(16, 28, 62, 255))
    for i in range(420):
        x, y, r = rnd.uniform(0, N), rnd.uniform(0, 1150), rnd.choice((3, 4, 5, 8))
        d.ellipse([x - r, y - r, x + r, y + r], fill=(235, 243, 255, rnd.randint(110, 230)))
    im = over(im, top, 1.5)
    im = title(im, 'ПОЛНОЧЬ', 1210, 200, (234, 243, 255, 255), .8, 6, 'C:/Windows/Fonts/bahnschrift.ttf')
    return title(im, 'POLNOCH', 1345, 84, (150, 196, 255, 255), .3, 22)


def undertow():
    y, x = np.mgrid[0:N, 0:N].astype(np.float32)
    dx, dy = x - C, y - 640
    r = np.hypot(dx, dy)
    a = np.arctan2(dy, dx)
    swirl = np.sin(r / 25 + a * 3 + 34 * np.exp(-r / 420)) * .5 + .5
    k = np.clip(1 - r / 860, 0, 1) ** .8
    v = (.16 + .84 * swirl ** 2) * k
    im = np.stack([12 + 60 * v ** 2.4, 26 + 215 * v, 44 + 190 * v ** .9], 2)
    im = Image.fromarray(np.clip(im, 0, 255).astype(np.uint8))
    top, d = layer()
    for rad, col in ((236, (6, 14, 20, 255)), (214, (25, 201, 181, 255)), (196, (8, 20, 27, 255))):
        d.ellipse([C - rad, 640 - rad, C + rad, 640 + rad], fill=col)
    im = over(light(im, top, 40, .5), top)
    cone, d = layer()
    d.ellipse([C - 130, 495, C + 60, 640], fill=(150, 255, 240, 120))
    im = over(im, cone, 34)
    top, d = layer()
    for j, (yy, amp, col) in enumerate(((1030, 46, '#0d5f66'), (1100, 54, '#0a3f4b'), (1175, 50, '#061c25'))):
        pts = [(q, yy + amp * math.sin(q / 118 + j * 1.9) + 16 * math.sin(q / 47 + j)) for q in range(0, N + 12, 12)]
        d.polygon(pts + [(N, N), (0, N)], fill=rgb(col) + (255,))
        d.line(pts, fill=(120, 245, 228, 255 - j * 60), width=9)
    im = over(im, top)
    return title(im, 'UNDERTOW', 1235, 232, (214, 255, 249, 255), .7, 6)


def longway():
    im = gradient((0, '#0d1226'), (.36, '#33304f'), (.56, '#a3694f'), (.655, '#f3c27c'), (.66, '#191a26'), (1, '#0c0d15'))
    rnd = random.Random(21)
    top, d = layer()
    for i in range(150):
        x, y, r = rnd.uniform(0, N), rnd.uniform(0, 560), rnd.choice((2, 3, 3, 5))
        d.ellipse([x - r, y - r, x + r, y + r], fill=(255, 244, 220, int(230 * (1 - y / 620))))
    hills = [(q, 990 - 60 * math.sin(q / 330 + .6) - 28 * math.sin(q / 120)) for q in range(0, N + 16, 16)]
    d.polygon(hills + [(N, N), (0, N)], fill=(22, 22, 36, 255))
    road(d, 985, 640, (32, 33, 46, 255), (214, 190, 150, 255), (232, 196, 138, 255), C)
    z = 1.0
    prev = None
    while z < 14:  # telephone poles going away on the right
        y, x, h = 985 + 470 / z, C + 660 / z, 800 / z
        w = max(3, int(24 / z))
        d.line([(x, y), (x, y - h)], fill=(10, 10, 18, 255), width=w)
        arm = 110 / z
        d.line([(x - arm, y - h * .93), (x + arm, y - h * .93)], fill=(10, 10, 18, 255), width=w)
        if prev:
            for s in (-1, 1):
                p, q = (prev[0] + s * prev[2], prev[1]), (x + s * arm, y - h * .93)
                wire = [(p[0] + (q[0] - p[0]) * t, p[1] + (q[1] - p[1]) * t + 4 * t * (1 - t) * 60 / z) for t in np.linspace(0, 1, 20)]
                d.line(wire, fill=(10, 10, 18, 255), width=max(2, int(6 / z)))
        prev = (x, y - h * .93, arm)
        z *= 1.55
    im = over(im, top)
    car, d = layer()
    cx, cy = C + 62, 1105
    d.rounded_rectangle([cx - 62, cy - 46, cx + 62, cy + 18], 14, fill=(9, 9, 15, 255))
    d.polygon([(cx - 46, cy - 44), (cx - 32, cy - 84), (cx + 32, cy - 84), (cx + 46, cy - 44)], fill=(9, 9, 15, 255))
    im = over(im, car)
    lamps, d = layer()
    for s in (-1, 1):
        d.rounded_rectangle([cx + s * 44 - 14, cy - 28, cx + s * 44 + 14, cy - 12], 5, fill=(255, 52, 40, 255))
    im = over(light(light(im, lamps, 34, 2.6), lamps, 9, 1.2), lamps)
    im = title(im, 'LONG WAY', 1215, 196, (255, 236, 204, 255), .35, 8)
    return title(im, 'HOME', 1365, 150, (232, 196, 138, 255), .35, 30)


def blacktop():
    im = gradient((0, '#17120a'), (.55, '#5c3a08'), (1, '#0d0a06'))
    top, d = layer()
    road(d, 330, 700, (22, 21, 20, 255), (242, 168, 29, 255), (242, 168, 29, 255))
    im = over(light(im, top, 60, .5), top)
    top, d = layer()  # a guitar pick, standing in the road
    pts = [(C + 330 * math.sin(t) * (.55 + .45 * math.cos(t / 2) ** 2 if t < math.pi else .55 + .45 * math.cos(t / 2) ** 2), 640 - 360 * math.cos(t)) for t in np.linspace(0, 2 * math.pi, 200)]
    d.polygon(pts, fill=(242, 168, 29, 255))
    d.polygon([(C + 50, 370), (C - 130, 690), (C - 12, 690), (C - 60, 930), (C + 136, 590), (C + 14, 590)], fill=(18, 14, 8, 255))
    im = over(light(im, top, 40, .45), top)
    return title(im, 'BLACKTOP', 1215, 246, (255, 226, 160, 255), .4, 4)


def causeway():
    im = gradient((0, '#ff7a3d'), (.4, '#ff4d5e'), (.62, '#c22a6b'), (.63, '#1597a5'), (1, '#075468'))
    top, d = layer()
    d.ellipse([C - 270, 380, C + 270, 920], fill=(255, 226, 120, 255))
    im = over(light(im, top, 70, .5), top)
    top, d = layer()
    d.rectangle([0, 966, N, N], fill=(17, 132, 148, 255))
    for i in range(16):
        w = 330 - i * 16
        d.rounded_rectangle([C - w + 40 * math.sin(i * 2.1), 985 + i * 24, C + w + 40 * math.sin(i * 2.1), 994 + i * 24], 5, fill=(255, 214, 120, 210 - i * 9))
    deck = [(q, 890 - 190 * math.exp(-((q - 900) / 330) ** 2)) for q in range(0, N + 12, 12)]
    ink = (52, 10, 44, 255)
    for q in range(60, N, 120):
        y = 890 - 190 * math.exp(-((q - 900) / 330) ** 2)
        d.rectangle([q - 11, y, q + 11, 1012], fill=ink)
    d.line(deck, fill=ink, width=34, joint='curve')
    palm(d, 270, 1130, 620, 60, ink, random.Random(2))
    im = over(im, top)
    return title(im, 'CAUSEWAY', 1210, 236, (255, 244, 220, 255), .4, 4)


def overpass():
    im = gradient((0, '#12082b'), (.6, '#4a21a8'), (1, '#0b0518'))
    glow, g = layer()
    top, d = layer()
    for i, (y0, bend, w) in enumerate(((360, 190, 92), (600, -170, 112), (860, 150, 134))):
        pts = [(q, y0 + bend * math.sin((q / N - .5) * 2.6)) for q in range(-20, N + 24, 12)]
        for px in (330, 1180):
            yy = y0 + bend * math.sin((px / N - .5) * 2.6)
            d.rectangle([px + i * 40 - 32, yy, px + i * 40 + 32, N], fill=(20 + i * 8, 12 + i * 4, 44 + i * 14, 255))
        d.line([(a, b + 18) for a, b in pts], fill=(8, 4, 20, 255), width=w, joint='curve')
        d.line(pts, fill=(58 + i * 12, 40 + i * 8, 104 + i * 18, 255), width=w - 22, joint='curve')
        d.line([(a, b - w * .2) for a, b in pts], fill=(255, 92, 150, 255), width=11)
        d.line([(a, b + w * .18) for a, b in pts], fill=(150, 226, 255, 255), width=11)
        g.line([(a, b - w * .2) for a, b in pts], fill=(255, 60, 130, 255), width=16)
        g.line([(a, b + w * .18) for a, b in pts], fill=(90, 190, 255, 255), width=16)
    im = light(over(im, top), glow, 30, 1.0)
    shade, d = layer()
    d.rectangle([0, 1110, N, N], fill=(9, 4, 20, 220))
    im = over(im, shade, 40)
    return title(im, 'OVERPASS', 1205, 246, (235, 224, 255, 255), .7, 4)


def ninetyfive():
    im = gradient((0, '#061a2b'), (.55, '#10608c'), (1, '#04121f'))
    top, d = layer()
    for i in range(5):
        r = 330 + i * 120
        d.arc([C - r, 560 - r, C + r, 560 + r], 205, 335, fill=(120, 210, 255, 210 - i * 38), width=26)
    im = over(light(im, top, 26, .5), top)
    top, d = layer()
    d.rounded_rectangle([C - 170, 300, C + 170, 850], 170, fill=(232, 240, 246, 255))
    for k in range(7):
        d.line([(C - 150, 440 + k * 44), (C + 150, 440 + k * 44)], fill=(70, 100, 124, 255), width=15)
    d.rectangle([C - 172, 760, C + 172, 800], fill=(47, 168, 224, 255))
    d.arc([C - 260, 560, C + 260, 990], 0, 180, fill=(232, 240, 246, 255), width=36)
    d.rectangle([C - 20, 985, C + 20, 1060], fill=(232, 240, 246, 255))
    im = over(im, top)
    im = title(im, 'THE', 1120, 92, (150, 214, 248, 255), .3, 20)
    return title(im, 'NINETY-FIVE', 1225, 196, (236, 246, 255, 255), .5, 2)


def mine():
    im = gradient((0, '#0c2a1b'), (.6, '#2f9a63'), (1, '#0a2116'))
    top, d = layer()
    w = (236, 255, 244, 255)
    d.polygon([(600, 400), (1040, 300), (1040, 410), (600, 510)], fill=w)
    d.rectangle([600, 420, 648, 960], fill=w)
    d.rectangle([992, 330, 1040, 860], fill=w)
    d.ellipse([430, 860, 650, 1040], fill=w)
    d.ellipse([822, 760, 1042, 940], fill=w)
    im = over(light(im, top, 40, .4), top)
    return title(im, 'MY MUSIC', 1220, 232, w, .4, 6)


def finish(im, color):
    """Grain, a darker edge, a thin ring in the station's color, and the round cut."""
    a = np.asarray(im, np.float32)
    y, x = np.mgrid[0:N, 0:N].astype(np.float32)
    r = np.hypot(x - C, y - C) / C
    a = a * (1 - .42 * np.clip((r - .55) / .45, 0, 1) ** 2)[..., None]
    g = np.random.default_rng(5).normal(0, 1, (N // 3, N // 3)).repeat(3, 0).repeat(3, 1)
    a = np.clip(a + (g * 5.5)[..., None], 0, 255)
    im = Image.fromarray(a.astype(np.uint8)).convert('RGBA')
    d = ImageDraw.Draw(im)
    d.ellipse([10, 10, N - 10, N - 10], outline=(8, 8, 10, 255), width=44)
    d.ellipse([10, 10, N - 10, N - 10], outline=rgb(color) + (255,), width=24)
    cut = Image.new('L', (N, N), 0)
    ImageDraw.Draw(cut).ellipse([8, 8, N - 8, N - 8], fill=255)
    im.putalpha(cut)
    return im.resize((512, 512), Image.LANCZOS)


ART = dict(afterglow=(afterglow, '#FF8A3D'), seance=(seance, '#A45CFF'), feral=(feral, '#FF2E4D'), polnoch=(polnoch, '#3D8BFF'), undertow=(undertow, '#19C9B5'), longway=(longway, '#E8C48A'),
           blacktop=(blacktop, '#F2A81D'), causeway=(causeway, '#FF5A4D'), overpass=(overpass, '#8B5CFF'), ninetyfive=(ninetyfive, '#2FA8E0'), mine=(mine, '#5CC785'))

if __name__ == '__main__':
    args = sys.argv[1:]
    OUT.mkdir(parents=True, exist_ok=True)
    if '--round' in args:
        k = args.index('--round')
        src, sid = Image.open(args[k + 1]).convert('RGB'), args[k + 2]
        s = min(src.size)
        src = src.crop(((src.width - s) // 2, (src.height - s) // 2, (src.width + s) // 2, (src.height + s) // 2)).resize((N, N), Image.LANCZOS)
        finish(src, ART[sid][1]).save(OUT / f'{sid}.png')
        raise SystemExit
    sheet = args[args.index('--sheet') + 1] if '--sheet' in args else None
    ids = [a for a in args if a in ART] or list(ART)
    for i in ids:
        finish(ART[i][0](), ART[i][1]).save(OUT / f'{i}.png')
    if sheet:
        im = Image.new('RGB', (4 * 400, 3 * 400), (28, 30, 34))
        for n, i in enumerate(ART):
            p = Image.open(OUT / f'{i}.png').resize((384, 384), Image.LANCZOS)
            im.paste(p, (n % 4 * 400 + 8, n // 4 * 400 + 8), p)
        im.save(sheet)
