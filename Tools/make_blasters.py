#!/usr/bin/env python3
"""Writes the music that passing cars blast: Assets/Resources/CarMusic/<id>.ogg (played by Game/BlastingCars.cs).

Dembow, merengue and bachata, the three sounds of the Dominican Republic, all written and played by this script: the
tunes are ours, no recording or sample of anybody's is in them. What makes each style is its rhythm:
- dembow (about 118 a minute): four kicks to the bar under a snare that falls 3-3-2, a deep sliding bass, chopped
  shouts and an air horn.
- merengue (about 152): the scraped guira never stops, the tambora drum rolls into every bar, the bass walks in two,
  and saxophones run a fast broken figure over the top.
- bachata (about 130): bongos in steady eighths with the hit on four, and a bright lead guitar picking arpeggios.
Every track is one seamless loop, mono (it comes from one car), mastered the way it's played: too loud, too much bass,
with a trunk lid that buzzes along.

Run: python3 Tools/make_blasters.py [id ...]     (needs numpy, scipy and ffmpeg; about 20 seconds for all six)
"""
import os, subprocess, sys, tempfile, zlib
import numpy as np
from scipy.io import wavfile
from scipy.signal import lfilter, butter, sosfilt

SR = 44100
rnd = np.random.default_rng(95)
hz = lambda n: 440.0 * 2 ** ((n - 69) / 12)
T = lambda sec: np.arange(int(sec * SR)) / SR
def band(x, lo, hi, order=2):
    if lo and hi: return sosfilt(butter(order, [lo, hi], 'band', fs=SR, output='sos'), x)
    return sosfilt(butter(order, lo or hi, 'high' if lo else 'low', fs=SR, output='sos'), x)
def ends(x, a=.002, r=.01):
    n, m = max(1, int(a * SR)), max(1, int(r * SR)); x = x.copy()
    x[:n] *= np.linspace(0, 1, n); x[-m:] *= np.linspace(1, 0, m); return x
def sweep(f): return 2 * np.pi * np.cumsum(f) / SR
def saw(ph): return 2 * ((ph / (2 * np.pi)) % 1) - 1
noise = lambda n: rnd.uniform(-1, 1, n)

# ------------------------------------------------------------------ the band
def kick(big=1.0):
    t = T(.34); return ends(np.sin(sweep(48 + 150 * np.exp(-t * 42))) * np.exp(-t * 9 / big) + .5 * np.exp(-t * 400) * noise(len(t)))
def snare(bright=1.0):
    t = T(.2); return ends(.6 * np.sin(sweep(185 + 90 * np.exp(-t * 60))) * np.exp(-t * 26) + band(noise(len(t)), 900 * bright, 9000) * np.exp(-t * 24) * 1.1)
def timbal(f):
    t = T(.22); return ends(sum(a * np.sin(2 * np.pi * f * r * t) for r, a in ((1, .7), (1.59, .4), (2.14, .3), (2.65, .2))) * np.exp(-t * 20) + .3 * band(noise(len(t)), 2000, 9000) * np.exp(-t * 60))
def hat(d=.05): t = T(d); return ends(band(noise(len(t)), 7000, 0) * np.exp(-t * 4 / d))
def guira(d, down=True):
    # A metal scraper: a comb of little ticks run together, brighter on the down stroke.
    t = T(d); ticks = .55 + .45 * np.sign(np.sin(2 * np.pi * (95 if down else 120) * t))
    shape = np.sin(np.pi * np.clip(t / d, 0, 1)) ** .6 if down else np.exp(-t * 3 / d)
    return ends(band(noise(len(t)), 3800 if down else 5000, 12000) * ticks * shape)
def drum(f, d, slap=0.0):
    t = T(d * 2.2); return ends(np.sin(sweep(f * (1 + .35 * np.exp(-t * 45)))) * np.exp(-t * 3.2 / d) + slap * band(noise(len(t)), 700, 5000) * np.exp(-t * 85))
def bass808(n0, d, n1=None):
    t = T(d); f = hz(n0) * np.ones(len(t))
    if n1 is not None: k = np.clip((t / d - .45) / .3, 0, 1); f = hz(n0) * (hz(n1) / hz(n0)) ** k
    x = np.sin(sweep(f * (1 + .6 * np.exp(-t * 60)))) * np.exp(-t * 1.3 / d)
    return ends(np.tanh(x * 2.6), .003, .03)
def bass(n, d):
    t = T(d); p = sweep(hz(n) * np.ones(len(t)))
    return ends(np.tanh(1.6 * (np.sin(p) + .45 * np.sin(2 * p) * np.exp(-t * 6) + .2 * np.sin(3 * p) * np.exp(-t * 12)) * np.exp(-t * 1.6 / d)), .004, .03)
strings = {}
def string(n, d, bright=.5, seed=0):
    """A plucked steel string (Karplus and Strong's delay loop)."""
    key = (n, round(d, 3), bright)
    if key in strings: return strings[key]
    N = SR / hz(n); k = int(N - .5); frac = N - .5 - k; m = int(d * SR)
    x = np.zeros(m); burst = noise(k); burst = lfilter([bright], [1, bright - 1], burst); pick = int(k * .13); burst = burst - np.roll(burst, pick); x[:k] = burst
    a = np.zeros(k + 3); a[0] = 1; g = .996
    a[k] -= g * .5 * (1 - frac); a[k + 1] -= g * .5; a[k + 2] -= g * .5 * frac
    y = lfilter([1], a, x); y = ends(y / (np.abs(y).max() + 1e-9), .001, .03); strings[key] = y; return y
def guitar(n, d):
    # Two strings a hair apart and a slow wash through a notch: the bachata lead guitar's chorus.
    y = string(n, d, .85); t = T(d)[:len(y)]; late = np.interp(t - .004 - .0015 * np.sin(2 * np.pi * 1.1 * t + n), t, y, left=0)
    return y * .7 + late * .6
def sax(n, d, growl=.0):
    t = T(d); f = hz(n) * (1 + .006 * np.sin(2 * np.pi * 5.5 * t) * np.clip(t * 6, 0, 1)) * (1 - .04 * np.exp(-t * 60))
    p = sweep(f); x = saw(p) * .6 + .4 * saw(p * 1.004) + growl * np.sin(2 * np.pi * 70 * t) * saw(p)
    y = band(x, 350, 2600, 1) + .8 * band(x, 1100, 1700, 1) + .05 * noise(len(t)); return ends(y * np.minimum(1, t / .018) * np.exp(-t * .8 / d), .004, .025)
def brass(notes, d):
    t = T(d); x = sum(saw(sweep(hz(n) * (1 + c) * (1 - .05 * np.exp(-t * 40)))) for n in notes for c in (-.004, .005)); x = band(x, 250, 4200, 1)
    return ends(x / len(notes) * np.minimum(1, t / .012) * (.6 + .4 * np.exp(-t * 9)), .004, .04)
def piano(n, d):
    t = T(d); f = hz(n); return ends(sum(np.sin(2 * np.pi * f * k * (1 + .0004 * k * k) * t) / k ** 1.15 * np.exp(-t * (2.2 + k * 1.1)) for k in range(1, 9)) + .1 * noise(len(t)) * np.exp(-t * 200))
def pluck(n, d):
    t = T(d); p = sweep(hz(n) * np.ones(len(t))); x = np.sign(np.sin(p)) * .5 + .5 * saw(p * 1.006); return ends(band(x, 200, 3400, 1) * np.exp(-t * 4.5 / d))
VOWELS = dict(a=((800, 1), (1250, .6), (2600, .3), (3500, .15)), e=((520, 1), (1850, .55), (2600, .35), (3500, .15)), o=((470, 1), (850, .5), (2500, .12), (3400, .08)), u=((330, 1), (720, .3), (2300, .06), (3300, .04)))
def shout(vowel, d, f0=230, fall=.8, crowd=3, hard=True):
    """A shouted syllable: buzzing vocal cords through the resonances of a mouth. A few voices, none quite together."""
    out = np.zeros(int((d + .05) * SR))
    for i in range(crowd):
        t = T(d); f = f0 * (1 + .05 * (i - crowd / 2) + .01 * np.sin(2 * np.pi * (5 + i) * t)) * (1 - (1 - fall) * (t / d) ** 1.5) * (1 - .12 * np.exp(-t * 35))
        src = saw(sweep(f)) + .16 * noise(len(t)); y = sum(a * band(src, fm / 1.12, fm * 1.12, 1) for fm, a in VOWELS[vowel])
        y = y * np.minimum(1, t / .015) * np.clip((d - t) / (d * .35), 0, 1)
        if hard: y[:900] += .5 * noise(900) * np.exp(-np.arange(900) / 180)
        k = int(rnd.uniform(0, .02) * SR) if i else 0; out[k:k + len(y)] += y
    return np.tanh(out * 1.6)
def airhorn(d):
    t = T(d); x = sum(saw(sweep(f * (1 + .03 * np.exp(-t * 25)) * np.ones(len(t)))) for f in (466, 472, 587, 698)); return ends(np.tanh(band(x, 350, 4000, 1) * .9), .004, .05)

# ------------------------------------------------------------------ the song sheet: everything lands on a loop that wraps around
class Loop:
    def __init__(s, bpm, bars, swing=0.0):
        s.step = 60 / bpm / 4; s.n = int(round(bars * 16 * s.step * SR)); s.bars = bars; s.tracks = {}; s.swing = swing
    def put(s, track, bar, step, x, gain=1.0):
        buf = s.tracks.setdefault(track, np.zeros(s.n)); late = s.swing * s.step if step % 2 == 1 else 0
        at = int(round(((bar * 16 + step) * s.step + late) * SR)) % s.n; x = x[:s.n]; first = min(len(x), s.n - at)
        buf[at:at + first] += x[:first] * gain; buf[:len(x) - first] += x[first:] * gain
    def pattern(s, track, bars, text, sound, gain=1.0, human=.12):
        """x a hit, o a soft one, . nothing; sixteen to the bar."""
        for b in bars:
            for i, ch in enumerate(text):
                if ch != '.': s.put(track, b, i, sound() if callable(sound) else sound, gain * (1 if ch == 'x' else .5) * rnd.uniform(1 - human, 1))
    def duck(s, track, bars, text, deep=.6):
        env = np.zeros(s.n); t = T(.16); s.tracks['_d'] = env; s.pattern('_d', bars, text, np.exp(-t * 18), 1, 0); s.tracks.pop('_d'); s.tracks[track] = s.tracks[track] * (1 - deep * np.clip(env, 0, 1))

    def master(s, levels, wet=None, low=2.0, drive=1.7):
        """Mixed, then ruined the way a car does it: low end turned up, driven until it folds, the trunk lid buzzing."""
        f = np.fft.rfftfreq(s.n, 1 / SR); wrap = lambda x, g: np.fft.irfft(np.fft.rfft(x) * g, s.n)
        rms = lambda x: np.sqrt(np.mean(x * x)) + 1e-9
        mix = np.zeros(s.n); send = np.zeros(s.n)
        for k, x in s.tracks.items():
            x = x / np.abs(x).max() * levels.get(k, .5); mix += x; send += x * (wet or {}).get(k, 0)
        if wet:
            m = int(1.1 * SR); ir = np.zeros(s.n); ir[:m] = noise(m) * np.exp(-np.arange(m) / SR * 5.5); ir[:int(.012 * SR)] = 0; ir /= np.sqrt(np.sum(ir ** 2))
            mix += np.fft.irfft(np.fft.rfft(send) * np.fft.rfft(ir) * (f > 250) * 1 / (1 + (f / 5200) ** 2), s.n)
        # Low and high are driven apart and set against each other by ear-loudness (low = how much the bass leads, in dB),
        # or the bass alone would swallow the tune.
        cross = 1 / (1 + (f / 130) ** 6); floor = (f / 32) ** 2 / (1 + (f / 32) ** 2); presence = 1 + .5 * np.exp(-((np.log2((f + 1) / 2600)) ** 2) * .5)
        bot = wrap(mix, cross * floor); top = wrap(mix, (1 - cross) * presence); bot = np.tanh(bot / rms(bot) * .8); top = np.tanh(top / rms(top) * .55)
        mix = bot / rms(bot) * 10 ** (low / 20) + top / rms(top); mix /= rms(mix) * 4.2
        beat = np.clip(wrap(np.abs(wrap(mix, 1 / (1 + (f / 90) ** 6))), 1 / (1 + (f / 40) ** 4)), 0, None)
        buzz = wrap(noise(s.n) * np.clip(np.sign(np.sin(np.arange(s.n) / SR * 2 * np.pi * 52)), 0, 1), np.exp(-((np.log2((f + 1) / 420)) ** 2) * 3)); buzz *= beat ** 2 / (rms(buzz) * np.max(beat ** 2)) * .05
        y = np.tanh((mix + buzz) * drive); y = wrap(y, 1 / (1 + (f / 14500) ** 10))
        return y / np.abs(y).max() * .93

# ------------------------------------------------------------------ the tunes
def dembow(root, bpm, riff, chops, horn, bars=12):
    L = Loop(bpm, bars); every = range(bars); full = [b for b in every if b % 12 != 11]
    L.pattern('kick', full, 'x...x...x...x...', kick()); L.pattern('kick', [bars - 1], 'x...x...x.......', kick())
    L.pattern('snare', every, '...x..x....x..x.', snare(), 1); L.pattern('snare', [b for b in every if b % 4 == 3], '.......o....oxxx', snare(1.5), .8)
    L.pattern('timbal', [b for b in every if b % 2], '..........o.x.ox', timbal(410), 1); L.pattern('timbal', [b for b in every if b % 4 == 1], '......x.........', timbal(560), 1)
    L.pattern('hat', every, 'o.x.o.x.o.x.o.xo', hat(), 1)
    move = [0, 0, -4, -2] if riff[0] % 2 == 0 else [0, 0, 3, -2]
    for b in every:
        n = root + move[b % 4]; nxt = root + move[(b + 1) % 4]
        L.put('bass', b, 0, bass808(n, L.step * 5.6)); L.put('bass', b, 6, bass808(n, L.step * 4.6)); L.put('bass', b, 11, bass808(n + 12 if b % 2 else n, L.step * 4.8, nxt))
        up = move[b % 4]
        if b % 12 < 10:
            for i, k in enumerate(riff[1:]):
                if k is not None and (b % 12 >= 4 or i % 4 < 3): L.put('lead', b, i, pluck(root + 36 + k + (up if up == -2 else 0), L.step * 2.2), 1 if i % 3 == 0 else .75)
        if b % 12 >= 4:
            for i, (v, f) in chops.items(): L.put('voice', b, i, shout(v, L.step * 1.7, f, .93, 1), 1)
        if b % 4 == 0: L.put('crowd', b, 0, shout('e', .32, 250, .75, 4)); L.put('crowd', b, 4, shout('e', .28, 240, .7, 4), .8)
        if b % 4 == 3: L.put('crowd', b, 12, shout('a', .4, 300, .85, 4))
    if horn:
        for i, d in ((0, .14), (2, .14), (4, .14), (6, .75)): L.put('horn', bars - 1, i + 6, airhorn(d))
    L.duck('bass', full, 'x...x...x...x...', .45)
    return L.master(dict(kick=1., snare=.62, timbal=.32, hat=.2, bass=.6, lead=.42, voice=.36, crowd=.42, horn=.5), dict(snare=.12, lead=.35, voice=.3, crowd=.45, horn=.4, timbal=.3), 3, 1.9)

CH = dict(m=(0, 3, 7), M=(0, 4, 7), d=(0, 4, 7, 10))
def merengue(bpm, chords, figure, bars=16):
    L = Loop(bpm, bars, .06); every = range(bars)
    L.pattern('guira', every, '..o...o...o...o.', lambda: guira(.055, False), 1); L.pattern('guira', every, 'x..xx...x..xx...', lambda: guira(.1), 1); L.pattern('guira', every, '.o...o...o...o..', lambda: guira(.04, False), .7)
    # The tambora: a stick on the rim, the open palm on two and four, and the roll into the next bar.
    L.pattern('rim', every, 'x.x.x.x.x.x.....', timbal(900), 1); L.pattern('tambora', every, '......x.....xxx.', drum(118, .12, .3), 1); L.pattern('slap', every, 'x.......x.......', drum(240, .05, .8), 1)
    L.pattern('kick', every, 'x.......x.......', kick(.8)); L.pattern('conga', every, '..o.x...o.x.x.x.', drum(215, .07, .35), 1)
    for b in every:
        r, kind = chords[b % len(chords)]; ch = CH[kind]
        L.put('bass', b, 0, bass(r - 12, L.step * 5)); L.put('bass', b, 8, bass(r - 12 + (7 if r < 45 else -5), L.step * 4)); L.put('bass', b, 13, bass(r - 12 + 12, L.step * 2), .7)
        for i in (0, 3, 6, 10, 12, 14):
            for k in ch: L.put('piano', b, i, piano(r + 12 + k + (12 if i in (3, 10) else 0), .24))
        if b % 16 < 12:
            for i, (deg, octv) in enumerate(figure[b % 2]):
                if deg is None: continue
                n = r + 24 + ch[deg % len(ch)] + 12 * octv
                L.put('sax', b, i * 2, sax(n, L.step * 1.75, .15), 1 if i % 4 == 0 else .8); L.put('sax', b, i * 2, sax(r + 24 + ch[(deg + 1) % len(ch)] + 12 * octv - (12 if deg % len(ch) == len(ch) - 1 else 0), L.step * 1.75), .5)
        else:
            for i, d in ((0, 2.), (3, 2.), (6, 3.5), (12, 1.5), (14, 1.5)): L.put('brass', b, i, brass([r + 24 + k for k in ch], L.step * d))
        if b % 8 == 7: L.put('crowd', b, 8, shout('e', .35, 280, .75, 5)); L.put('crowd', b, 12, shout('a', .4, 320, .85, 5))
    return L.master(dict(guira=.42, rim=.1, tambora=.6, slap=.4, kick=.7, conga=.3, bass=.6, piano=.42, sax=.55, brass=.6, crowd=.4), dict(sax=.25, brass=.3, crowd=.4, piano=.12, tambora=.12), 1, 1.75)

def bachata(bpm, chords, picks, bars=16):
    L = Loop(bpm, bars, .04); every = range(bars)
    L.pattern('bongo', every, 'x.o.o.o.x.o.....', drum(330, .06, .4), 1); L.pattern('low', every, '............x.o.', drum(175, .12, .25), 1)
    L.pattern('guira', every, 'x...x...x...x...', lambda: guira(.12), 1); L.pattern('guira', every, '..oo..oo..oo..oo', lambda: guira(.045, False), .8); L.pattern('kick', every, 'o...........x...', kick(.9))
    for b in every:
        r, kind = chords[b % len(chords)]; ch = CH[kind]; tones = [r + 12 + k + 12 * o for o in range(3) for k in ch[:3]]
        L.put('bass', b, 0, bass(r - 12, L.step * 7)); L.put('bass', b, 8, bass(r - 5, L.step * 3.5)); L.put('bass', b, 12, bass(r - 12 + (12 if b % 2 else 0), L.step * 3.6))
        for i in (4, 6, 12, 14):
            for j, k in enumerate(ch[:3]): L.put('strum', b, i + j * .12, string(r + 12 + k, .3, .6), 1 if i == 12 else .6)
        if b % 16 >= 14: # the lead guitar runs down in sixteenths before the tune comes round again
            scale = [0, 2, 3, 5, 7, 8, 11] if chords[0][1] == 'm' else [0, 2, 4, 5, 7, 9, 11]; top = chords[0][0] + 36
            for i in range(16 if b % 16 == 14 else 14):
                k = (15 - i) + (4 if b % 16 == 14 else 0); L.put('lead', b, i, guitar(top - 12 + scale[k % 7] + 12 * (k // 7) - 12, L.step * 3), .9)
        else:
            for i, k in enumerate(picks[b % len(picks)]):
                if k is not None: L.put('lead', b, i * 2, guitar(tones[k], L.step * (5 if i % 4 == 0 else 3.5)), 1 if i % 2 == 0 else .8)
        if b % 8 == 7: L.put('voice', b, 4, shout('a', .75, 330, .72, 1, False)); L.put('voice', b, 11, shout('e', .4, 300, .8, 1, False), .7)
    return L.master(dict(bongo=.5, low=.5, guira=.36, kick=.6, bass=.55, strum=.3, lead=.72, voice=.26), dict(lead=.35, voice=.6, bongo=.12, strum=.2), .5, 1.55)

_ = None
SONGS = {
    # Two of each. Roots are MIDI notes.
    'dembow_1': lambda: dembow(29, 118, [0, 0, _, _, 0, _, _, 3, _, 0, _, 7, _, _, 5, 3, _], {2: ('a', 311), 3: ('a', 311), 8: ('e', 262), 14: ('o', 233)}, True),
    'dembow_2': lambda: dembow(26, 124, [1, 12, _, 12, _, _, 10, _, 12, _, _, 7, _, 8, _, 7, 5], {0: ('o', 294), 3: ('o', 294), 6: ('e', 349), 7: ('e', 349), 10: ('a', 294)}, False),
    'merengue_1': lambda: merengue(152, [(45, 'm'), (45, 'm'), (40, 'd'), (40, 'd'), (40, 'd'), (40, 'd'), (45, 'm'), (45, 'm')], [[(0, 0), (1, 0), (2, 0), (1, 0), (0, 1), (2, 0), (1, 0), (2, 0)], [(0, 1), (_, 0), (2, 0), (1, 0), (2, 0), (0, 0), (1, 0), (2, 0)]]),
    'merengue_2': lambda: merengue(160, [(43, 'M'), (48, 'M'), (50, 'd'), (43, 'M'), (40, 'm'), (45, 'm'), (50, 'd'), (50, 'd')], [[(2, 0), (0, 1), (2, 0), (1, 0), (2, 0), (0, 1), (1, 0), (2, 0)], [(0, 1), (2, 0), (1, 0), (2, 0), (0, 0), (2, 0), (0, 1), (_, 0)]]),
    'bachata_1': lambda: bachata(128, [(45, 'm'), (41, 'M'), (48, 'M'), (43, 'M')], [[3, 5, 6, 5, 7, 5, 6, 5], [6, _, 5, 4, 5, 3, 4, 5], [3, 5, 6, 5, 7, 6, 5, 4], [7, 6, 5, _, 6, 5, 4, 3]]),
    'bachata_2': lambda: bachata(136, [(40, 'm'), (45, 'm'), (47, 'd'), (40, 'm')], [[6, _, 7, 6, 5, 6, 5, 4], [5, 6, 7, _, 6, 5, 4, 5], [4, 5, 7, 5, 6, 5, 4, 5], [6, 5, 4, 3, 4, 5, 6, _]]),
}

if __name__ == '__main__':
    out = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'Assets', 'Resources', 'CarMusic'); os.makedirs(out, exist_ok=True)
    for name in sys.argv[1:] or SONGS:
        rnd = np.random.default_rng(zlib.crc32(name.encode())); strings.clear(); y = SONGS[name]()
        with tempfile.TemporaryDirectory() as tmp:
            wav = os.path.join(tmp, 'x.wav'); wavfile.write(wav, SR, (y * 32767).astype(np.int16)); ogg = os.path.join(out, name + '.ogg')
            subprocess.run(['ffmpeg', '-v', 'error', '-y', '-i', wav, '-map_metadata', '-1', '-c:a', 'libvorbis', '-q:a', '4', ogg], check=True)
        print(f"{name}: {len(y) / SR:.1f} s, {os.path.getsize(ogg) // 1024} KB, seam step {abs(y[0] - y[-1]):.3f} (usual {np.percentile(np.abs(np.diff(y)), 99):.3f}), rms {np.sqrt(np.mean(y * y)):.2f}")
