"""Paints the gas stations' textures (Game/SiteView.cs) into Assets/Resources/Sites: a color, a bump and a roughness picture for each
surface. Everything is drawn here, except that asphalt, concrete, plaster and painted block start from Poly Haven photos (CC0)
already used in the game. Brands, products and posters are made up.

    python Tools/art/site_textures.py [name ...]      (none = all; about a minute)

name_c.jpg color, name_n.jpg bumps, name_r.jpg red how open to the sky, green roughness, blue metal (the glTF order).
"""
import os, sys, math, random
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.path.join(ROOT, 'Assets', 'Resources', 'Sites'); PH = os.path.join(ROOT, 'Assets', 'ThirdParty', 'PolyHaven', 'Textures')
BOLD = os.path.join(ROOT, 'Assets', 'ThirdParty', 'Fonts', 'BarlowSemiCondensed-Bold.ttf'); MED = os.path.join(ROOT, 'Assets', 'ThirdParty', 'Fonts', 'BarlowSemiCondensed-Medium.ttf')
N = 1024
os.makedirs(OUT, exist_ok=True)

# ---------------------------------------------------------------- tools (everything wraps, so it tiles)

def noise(cells, seed, n=N, m=None):
    m = m or n; cy = cells if isinstance(cells, int) else cells[1]; cx = cells if isinstance(cells, int) else cells[0]
    g = np.random.default_rng(seed).random((cy, cx)); y = np.arange(m) * cy / m; x = np.arange(n) * cx / n
    y0 = y.astype(int); x0 = x.astype(int); fy = y - y0; fx = x - x0; fy = fy * fy * (3 - 2 * fy); fx = fx * fx * (3 - 2 * fx); y1 = (y0 + 1) % cy; x1 = (x0 + 1) % cx
    a = g[y0][:, x0] * (1 - fx) + g[y0][:, x1] * fx; b = g[y1][:, x0] * (1 - fx) + g[y1][:, x1] * fx
    return a * (1 - fy[:, None]) + b * fy[:, None]

def fbm(cells, seed, octaves=5, n=N, m=None):
    s = 0; w = .5; t = 0
    for o in range(octaves):
        c = cells * 2 ** o if isinstance(cells, int) else (cells[0] * 2 ** o, cells[1] * 2 ** o); s = s + w * noise(c, seed + o * 17, n, m); t += w; w *= .55
    return s / t

def grain(seed, n=N, m=None): return np.random.default_rng(seed).random((m or n, n))

def blur(a, r):
    h, w = a.shape[:2]; fy = np.fft.fftfreq(h)[:, None]; fx = np.fft.rfftfreq(w)[None, :]; k = np.exp(-2 * (math.pi * r) ** 2 * (fx * fx + fy * fy))
    if a.ndim == 2: return np.fft.irfft2(np.fft.rfft2(a) * k, s=(h, w))
    return np.stack([blur(a[..., i], r) for i in range(a.shape[2])], -1)

def step(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
def mix(a, b, t): t = t[..., None] if np.ndim(t) == 2 and np.ndim(a + b) == 3 or np.ndim(t) == 2 and (np.ndim(a) == 1 or np.ndim(b) == 1) else t; return a * (1 - t) + b * t
def rgb(*c): return np.array(c, float)

def bumps(high, meters, strength=1.0):
    """high in meters over a picture this many meters across."""
    k = high.shape[1] / meters / 2 * strength; dx = (np.roll(high, -1, 1) - np.roll(high, 1, 1)) * k; dy = (np.roll(high, 1, 0) - np.roll(high, -1, 0)) * k  # the picture's rows run down, up is up
    n = np.stack([-dx, -dy, np.ones_like(dx)], -1); return n / np.linalg.norm(n, axis=-1, keepdims=True) * .5 + .5

def openness(high, r, k): return np.clip(1 - np.maximum(blur(high, r) - high, 0) * k, .25, 1)

def save(name, color, high=None, meters=1, rough=.8, metal=0., ao=None, normal=None, strength=1.0):
    def w(suffix, a, q): Image.fromarray((np.clip(a, 0, 1) * 255 + .5).astype(np.uint8)).save(os.path.join(OUT, name + suffix + '.jpg'), quality=q, subsampling=0)
    w('_c', color, 88); h, wd = color.shape[:2]
    w('_n', normal if normal is not None else bumps(high, meters, strength), 90)
    r = np.zeros((h, wd, 3)); r[..., 0] = 1 if ao is None else ao; r[..., 1] = rough; r[..., 2] = metal; w('_r', r, 86); print(name)

def photo(which, kind, n=N): return np.asarray(Image.open(os.path.join(PH, which, f'{which}_{kind}.jpg')).convert('RGB').resize((n, n), Image.LANCZOS), float) / 255

def font(size, bold=True): return ImageFont.truetype(BOLD if bold else MED, size)

# ---------------------------------------------------------------- ground

def lot_asphalt():
    """4 m. Coarse old blacktop: gray stones worn flat in dark binder, polished where cars turn, a few hairline cracks."""
    p = photo('worn_asphalt', 'Diffuse'); g = p.mean(-1); g = g / blur(g, 90) ; g = np.clip((g - 1) * 1.15 + 1, .3, 2.6); wide = fbm(3, 5); mid = fbm(9, 8)
    base = .115 * (1 + (wide - .5) * .7 + (mid - .5) * .3); c = np.stack([g * base * 1.0, g * base * .995, g * base * 1.0], -1)
    crack = np.zeros((N, N)); rng = random.Random(4)
    im = Image.new('L', (N * 3, N * 3)); d = ImageDraw.Draw(im)
    for i in range(7):
        x, y, a = rng.random() * N, rng.random() * N, rng.random() * 6.28; pts = [(x, y)]
        for k in range(60): a += (rng.random() - .5) * .9; x += math.cos(a) * 11; y += math.sin(a) * 11; pts.append((x, y))
        for ox in range(3):
            for oy in range(3): d.line([(px + ox * N, py + oy * N) for px, py in pts], fill=255, width=2)
    crack = np.asarray(im.crop((N, N, 2 * N, 2 * N)), float) / 255; crack = blur(crack, .8); crack = np.clip(crack, 0, 1) * (noise(6, 77) > .42)
    c = mix(c, rgb(.02, .02, .02), crack * .85); rough = photo('worn_asphalt', 'Rough').mean(-1); rough = np.clip(.80 + (rough - rough.mean()) * .6 - (wide - .5) * .28, .45, .97)
    nor = photo('worn_asphalt', 'nor_gl'); nor = (nor - .5) * np.array([1.25, 1.25, 1]) + .5; save('lot_asphalt', c ** (1 / 2.2), rough=rough, normal=nor, ao=1 - crack * .5)

def lot_concrete():
    """4 m. The slab under the pumps: broom marks, tire tracks, old drips that never washed out."""
    p = photo('brushed_concrete', 'Diffuse'); g = p.mean(-1); g = g / blur(g, 120); wide = fbm(3, 21); broom = noise((256, 6), 3) - .5
    c = np.stack([g * .40, g * .385, g * .355], -1) * (1 + (wide - .5) * .45 + broom * .10)[..., None]
    drip = np.zeros((N, N)); rng = np.random.default_rng(6); yy, xx = np.mgrid[0:N, 0:N]
    for i in range(38):
        x, y, r = rng.random() * N, rng.random() * N, 3 + rng.random() ** 3 * 46; dx = np.abs(xx - x); dx = np.minimum(dx, N - dx); dy = np.abs(yy - y); dy = np.minimum(dy, N - dy); drip = np.maximum(drip, step(1.2, .55, np.hypot(dx, dy) / r + (fbm(20, 31) - .5) * .9) * (.25 + .55 * rng.random()))
    c = mix(c, rgb(.05, .046, .042), drip); rough = np.clip(.82 + broom * .12 - drip * .38 - (wide - .5) * .22, .3, .95); nor = photo('brushed_concrete', 'nor_gl'); h = broom * .0006
    n2 = bumps(h, 4); nor = np.clip(nor + (n2 - np.array([.5, .5, 1])) * np.array([1, 1, 0]), 0, 1); save('lot_concrete', np.clip(c, 0, 1) ** (1 / 2.2), rough=rough, normal=nor, ao=1 - drip * .1)

# ---------------------------------------------------------------- walls

def brick():
    """1.8 m: 8 bricks by 24 courses, dark and burnt, no two alike, mortar raked back 8 mm."""
    W, H = 8, 24; bw, bh = N / W, N / H; y, x = np.mgrid[0:N, 0:N].astype(float); y += (noise(20, 1) - .5) * 3; x += (noise(20, 2) - .5) * 3
    r = np.floor(y / bh).astype(int) % H; sx = (x + (r % 2) * bw / 2) % N; k = np.floor(sx / bw).astype(int) % W; fx = sx - k * bw; fy = y % bh; e = np.minimum(np.minimum(fx, bw - fx), np.minimum(fy, bh - fy) ); e = e + (fbm(40, 5) - .5) * 3
    body = step(2.2, 6.5, e); rng = np.random.default_rng(12); tone = rng.random((H, W)); hue = rng.random((H, W)); out = rng.random((H, W)); t = tone[r, k]; u = hue[r, k]
    cols = [rgb(.150, .052, .036), rgb(.105, .038, .032), rgb(.205, .078, .048), rgb(.060, .034, .034)]; c = mix(cols[0], cols[1], step(.3, .7, t)); c = mix(c, cols[2], step(.74, .9, u)); c = mix(c, cols[3], step(.80, .92, t))
    c = c * (1 + (fbm(24, 9) - .5) * .7 + (grain(3) - .5) * .25)[..., None]; mortar = rgb(.150, .140, .128) * (1 + (fbm(50, 14) - .5) * .5)[..., None]; c = mix(mortar, c, body)
    soot = step(.52, .8, fbm((6, 2), 40)); c = c * (1 - soot * .35)[..., None]
    high = body * (.008 + .0028 * out[r, k]) + (fbm(60, 7) - .5) * .0016 * body + (grain(8) - .5) * .0005; save('brick', c ** (1 / 2.2), high, 1.8, rough=np.clip(.86 - body * .16 + (fbm(30, 6) - .5) * .25, .4, .98), ao=openness(high, 6, 70))

def stone():
    """2 m of stacked ledgestone: long thin stones in uneven courses, tan, brown and gray, each face split a little differently."""
    rng = random.Random(9); high = np.zeros((N, N)); col = np.zeros((N, N, 3)); y = 0; idx = 0; tint = [rgb(.36, .26, .17), rgb(.27, .19, .125), rgb(.42, .33, .23), rgb(.24, .215, .19), rgb(.33, .22, .13), rgb(.17, .13, .10)]; f = fbm(30, 3); f2 = fbm((60, 22), 13); split = fbm((10, 60), 23)
    hs = []; 
    while sum(hs) < N - 24: hs.append(rng.randint(20, 58))
    hs[-1] += N - sum(hs)
    if hs[-1] < 16: a = hs.pop(); hs[-1] += a
    for h in hs:
        x = rng.randint(0, 200); end = x + N
        while x < end:
            w = min(rng.randint(70, 260), end - x); 
            if end - x - w < 50: w = end - x
            z = rng.random(); cx = np.arange(x, x + w) % N; ys = np.arange(y, y + h); fx = np.minimum(np.arange(w), np.arange(w)[::-1])[None, :]; fy = np.minimum(np.arange(h), np.arange(h)[::-1])[:, None]
            sub = np.ix_(ys, cx); e = np.minimum(fx, fy) + (f[sub] - .5) * 12; face = step(0., 7., e); tilt = (np.arange(h)[:, None] / h - .5) * (rng.random() - .4) * .02 + (np.arange(w)[None, :] / w - .5) * (rng.random() - .5) * .02
            high[sub] = face * (.012 + .032 * z + tilt + (split[sub] - .5) * .018 + (f2[sub] - .5) * .009); c = tint[rng.randrange(6)] * (.8 + .45 * rng.random()); c = mix(c, tint[rng.randrange(6)], .35); col[sub] = c * (1 + (f2[sub] - .5) * .9 + (split[sub] - .5) * .5)[..., None] * (.18 + .82 * face)[..., None]; x += w; idx += 1
        y += h
    high += (grain(5) - .5) * .0008; save('stone', np.clip(col, 0, 1) ** (1 / 2.2), high, 2, rough=np.clip(.84 + (f - .5) * .25, .5, .98), ao=openness(high, 9, 22), strength=.85)

def stucco():
    """3 m, near white: painted plaster to be tinted."""
    g = photo('painted_plaster_wall', 'Diffuse').mean(-1); g = g / blur(g, 160); streak = step(.55, .85, fbm((26, 2), 51)) * .10; c = np.stack([g * .80, g * .795, g * .775], -1) * (1 + (fbm(4, 2) - .5) * .12 - streak)[..., None]
    save('stucco', np.clip(c, 0, 1) ** (1 / 2.2) , rough=np.clip(photo('painted_plaster_wall', 'Rough').mean(-1), .5, .95), normal=photo('painted_plaster_wall', 'nor_gl'))

def block():
    """1.6 m of painted concrete block, near white."""
    g = photo('concrete_wall_004', 'Diffuse').mean(-1); g = np.clip(g / np.percentile(g, 80), 0, 1.15); c = np.stack([g * .74, g * .735, g * .71], -1) * (1 + (fbm(5, 9) - .5) * .16)[..., None]
    save('block', np.clip(c, 0, 1) ** (1 / 2.2), rough=np.clip(photo('concrete_wall_004', 'Rough').mean(-1) * .9, .35, .9), normal=photo('concrete_wall_004', 'nor_gl'))

def ribs():
    """1.2 m of ribbed metal deck, near white: eight ribs, a screw line, a little dirt in the valleys."""
    x = np.arange(N) / N * 8 % 1; p = np.clip(np.minimum((x - .10) / .12, (.62 - x) / .12), 0, 1); high = np.tile(p, (N, 1)) * .038; dirt = (1 - p)[None, :] * fbm((8, 12), 3)
    c = np.ones((N, N, 3)) * rgb(.60, .61, .61) * (1 - dirt * .45 + (fbm(12, 8) - .5) * .10)[..., None]; yy, xx = np.mgrid[0:N, 0:N]
    for i in range(8):
        for q in (.25, .75): d = np.hypot(xx - (i + .36) / 8 * N, yy - q * N); high += step(7, 4, d) * .004; c = mix(c, rgb(.35, .35, .35), step(8, 6, d) * .5)
    save('ribs', c ** (1 / 2.2), high, 1.2, rough=np.clip(.46 + dirt * .4, .3, .9), metal=0., ao=np.tile(.55 + .45 * p, (N, 1)), strength=.8)

def panel():
    """2.4 m of flat sheet cladding, near white: a joint every 1.2 m each way, faint oil-canning, rain streaks under the joints."""
    y, x = np.mgrid[0:N, 0:N] / N * 2; fx = np.minimum(x % 1, 1 - x % 1); fy = np.minimum(y % 1, 1 - y % 1); j = np.minimum(step(.003, .008, fx), step(.003, .008, fy)); high = j * .006 + blur(fbm(3, 5), 30) * .012; streak = step(.5, .9, fbm((70, 2), 9)) * step(1., .1, y % 1) * .16
    c = np.ones((N, N, 3)) * rgb(.80, .80, .79) * ((.22 + .78 * j) * (1 - streak + (fbm(6, 3) - .5) * .05))[..., None]; save('panel', c ** (1 / 2.2), high, 2.4, rough=np.clip(.34 + streak * 1.2 + (fbm(20, 7) - .5) * .12, .2, .9), ao=.5 + .5 * j)

def steel():
    """.6 m of brushed stainless."""
    b = noise((6, 512), 3) * .6 + noise((3, 1024), 5) * .4; c = np.ones((N, N, 3)) * rgb(.56, .57, .58) * (1 + (b - .5) * .22 + (fbm(5, 8) - .5) * .12)[..., None]; save('steel', c ** (1 / 2.2), b * .00012, .6, rough=np.clip(.34 + (b - .5) * .2 + (fbm(6, 12) - .5) * .25, .15, .7), metal=.95)

# ---------------------------------------------------------------- inside

def plank():
    """2.4 m of gray wood-look floor tile: 20 cm by 1.2 m planks, staggered, dark grout, a satin shine scuffed in the aisles."""
    W = 12; bw = N / W; y, x = np.mgrid[0:N, 0:N].astype(float); k = np.floor(x / bw).astype(int) % W; off = np.array([0, .37, .71, .18, .55, .89, .27, .64, .08, .46, .80, .33])[k]; v = (y / N * 2 + off) % 2; r = np.floor(v).astype(int); fy = (v - r) * N / 2; fx = x - k * bw; e = np.minimum(np.minimum(fx, bw - fx), np.minimum(fy, N / 2 - fy)); body = step(1., 2.6, e)
    rng = np.random.default_rng(3); tone = rng.random((2, W))[r, k]; shift = (rng.random((2, W)) * N).astype(int)[r, k]; g = fbm((64, 5), 5, 4); g2 = fbm((160, 7), 6, 3); yi = (y.astype(int) + shift) % N; xi = (x.astype(int) + shift) % N; w = g[yi, xi] * .65 + g2[yi, xi] * .35; ring = .5 + .5 * np.sin((noise((26, 3), 15)[yi, xi] * 5 + w * 4) * 6.28)
    c = mix(rgb(.105, .100, .096), rgb(.235, .225, .215), np.clip(w * 1.1 - .12 + ring * .22, 0, 1)) * (.72 + .55 * tone)[..., None]; c = mix(rgb(.035, .034, .033), c, body); high = body * .0016 + w * .0006
    save('plank', c ** (1 / 2.2), high, 2.4, rough=np.clip(.36 + (1 - w) * .18 + (fbm(5, 31) - .5) * .28 + (1 - body) * .4, .16, .95), ao=.6 + .4 * body, strength=1.4)

def ceiling():
    """1.22 m of dropped ceiling: two by two acoustic tiles, pinholes and fissures, in a dark grid."""
    y, x = np.mgrid[0:N, 0:N] / N * 2; fx = np.minimum(x % 1, 1 - x % 1); fy = np.minimum(y % 1, 1 - y % 1); e = np.minimum(fx, fy); bar = step(.021, .017, e); lip = step(.021, .035, e); g = grain(4); pin = blur((g > .985).astype(float), .9) * 3; worm = step(.66, .74, fbm((90, 60), 8, 3)) * .8; hole = np.clip(pin + worm, 0, 1)
    k = np.floor(x % 2).astype(int) + 2 * np.floor(y % 2).astype(int); old = np.array([0, .05, .02, .09])[k]; c = np.ones((N, N, 3)) * rgb(.74, .73, .70) * (1 - hole * .45 - old + (fbm(5, 2) - .5) * .06)[..., None]; c = mix(c, rgb(.055, .055, .058), bar); high = bar * .009 + lip * (1 - bar) * .003 - hole * .0022 * (1 - bar)
    save('ceiling', c ** (1 / 2.2), high, 1.22, rough=np.where(bar > .5, .5, .95), ao=np.clip(.55 + .45 * step(.02, .07, e) + bar, 0, 1) * (1 - hole * .3))

def terrazzo():
    """1.5 m of pale terrazzo with brass strips: Miami Beach lobbies."""
    c = np.ones((N, N, 3)) * rgb(.66, .63, .57); rng = random.Random(2); im = Image.fromarray((c * 255).astype(np.uint8)); d = ImageDraw.Draw(im); cols = [(196, 120, 104), (92, 128, 122), (232, 226, 210), (150, 138, 120), (72, 74, 78), (214, 178, 130)]
    for i in range(5200):
        x, y, r = rng.random() * N, rng.random() * N, 2 + rng.random() ** 2 * 10; a0 = rng.random() * 6.28; pts = [(x + math.cos(a0 + k * 1.05) * r * (.6 + .6 * rng.random()), y + math.sin(a0 + k * 1.05) * r * (.6 + .6 * rng.random())) for k in range(6)]; col = rng.choice(cols)
        for ox in (-N, 0, N):
            for oy in (-N, 0, N):
                if -12 < x + ox < N + 12 and -12 < y + oy < N + 12: d.polygon([(px + ox, py + oy) for px, py in pts], fill=col)
    c = np.asarray(im, float) / 255; y, x = np.mgrid[0:N, 0:N] / N; e = np.minimum(np.minimum(x, 1 - x), np.minimum(y, 1 - y)); s = step(.004, .003, e); c = mix(c, rgb(.62, .46, .20), s); save('terrazzo', c, s * .0004, 1.5, rough=np.clip(.16 + (fbm(5, 3) - .5) * .16, .06, .5), metal=s * .9)

SETS = dict(lot_asphalt=lot_asphalt, lot_concrete=lot_concrete, brick=brick, stone=stone, stucco=stucco, block=block, ribs=ribs, panel=panel, steel=steel, plank=plank, ceiling=ceiling, terrazzo=terrazzo)

if __name__ == '__main__':
    try:
        import site_prints; SETS.update(site_prints.SETS)
    except ImportError: pass
    for k in (sys.argv[1:] or SETS): SETS[k]()
