"""The sound of a gas station store with nobody talking: fridges, fans, tubes that buzz, a slush machine. Made from nothing:
python Tools/make_store_room.py   (numpy, ffmpeg) writes Assets/Resources/StoreMusic/room.ogg, which loops.
No tunes here: the creator does not want computer-made songs in the game (2026-12-30)."""
import numpy as np, subprocess, wave, os, tempfile
SR = 32000; OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'Assets', 'Resources', 'StoreMusic')
rng = np.random.default_rng(95)

def band(x, lo, hi):  # a tiled ceiling's little speaker; done on the whole loop at once so it still loops
    F = np.fft.rfft(x); f = np.fft.rfftfreq(len(x), 1 / SR); F *= 1 / np.sqrt(1 + (lo / np.maximum(f, 1)) ** 4) / np.sqrt(1 + (f / hi) ** 6); return np.fft.irfft(F, len(x))
def save(name, x, level=.16):
    x = x * (level / np.sqrt((x ** 2).mean())); x = np.tanh(x * 1.1) / 1.1; tmp = os.path.join(tempfile.gettempdir(), name + '.wav')
    with wave.open(tmp, 'wb') as w: w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes((np.clip(x, -1, 1) * 32000).astype('<i2').tobytes())
    subprocess.run(['ffmpeg', '-y', '-loglevel', 'error', '-i', tmp, '-c:a', 'libvorbis', '-q:a', '4', os.path.join(OUT, name + '.ogg')], check=True); os.remove(tmp)
    print(f'{name}: {len(x) / SR:.1f} s, peak {np.abs(x).max():.2f}, seam {abs(x[0] - x[-1]):.3f}')

def fridges():  # compressors, a wall of fans, tubes that buzz, a slush machine going round
    n = SR * 12; t = np.arange(n) / SR; w = lambda f: np.round(f * 12) / 12
    x = sum(a * np.sin(2 * np.pi * w(f) * t + p) for f, a, p in ((60, .5, 0), (120, .8, 1), (180, .22, 2), (240, .3, .5), (360, .12, 1.7), (480, .06, .3), (58.7, .3, 2.2), (117.5, .35, .2)))
    fans = band(rng.standard_normal(n), 90, 700); buzz = sum(np.sin(2 * np.pi * 120 * k * t) / k for k in range(8, 34)) * (.8 + .2 * np.sin(2 * np.pi * w(.5) * t))
    slush = band(rng.standard_normal(n), 300, 1500) * np.clip(np.sin(2 * np.pi * w(.75) * t), 0, 1) ** 3
    save('room', x * .30 + fans / fans.std() * .30 + buzz * .05 + slush / slush.std() * .06, .10)

if __name__ == '__main__': os.makedirs(OUT, exist_ok=True); fridges()
