"""Turns a folder of the creator's own songs into stations for the car radio (Docs/RADIO.md, "Stations from your own songs").

    python Tools/make_my_stations.py [folder of the radio] [--again]

Reads my_stations_source.json there (which file is on which station, with its title and artist), and writes next to it:
  Resources/Radio/<song id>.ogg     a copy of each song's sound, all brought to the same loudness
  Resources/Radio/my_stations.json  the stations, as the game reads them (RadioStationDef)
The songs themselves are only read, never changed. The whole folder is in Assets/ThirdParty, which git ignores: these are other
people's records, so neither they nor the list go in the public repository. Needs ffmpeg."""
import json, re, subprocess, sys
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

LOUDNESS = -12.0   # LUFS: a little under a loud modern record, so nothing has to be crushed to get there
MOST_BOOST = 9.0   # dB, for the very quiet ones; the limiter catches what sticks out

args = [a for a in sys.argv[1:] if not a.startswith('--')]
root = Path(args[0]) if args else Path(__file__).resolve().parent.parent / 'Assets/ThirdParty/Radio'
out = root / 'Resources/Radio'
out.mkdir(parents=True, exist_ok=True)
source = json.loads((root / 'my_stations_source.json').read_text(encoding='utf-8'))
folder = Path(source['folder']).expanduser()


def run(*a):
    return subprocess.run(['ffmpeg', '-hide_banner', '-nostats', '-nostdin', *a], capture_output=True).stderr.decode('utf-8', 'replace')


def loudness(path):
    return float(re.findall(r'I:\s+(-?[\d.]+) LUFS', run('-i', str(path), '-map', '0:a:0', '-af', 'ebur128', '-f', 'null', '-'))[-1])


def seconds(path):
    return float(subprocess.run(['ffprobe', '-v', 'error', '-show_entries', 'format=duration', '-of', 'csv=p=0', str(path)], capture_output=True, text=True).stdout)


def convert(job):
    sid, song = job
    to = out / (sid + '.ogg')
    if not to.exists() or '--again' in sys.argv:
        src = folder / song['file']
        gain = min(MOST_BOOST, LOUDNESS - loudness(src))
        part = to.with_suffix('.part')
        said = run('-y', '-i', str(src), '-map', '0:a:0', '-map_metadata', '-1', '-af', f'volume={gain:.2f}dB,alimiter=limit=0.89:level=disabled',
                   '-ac', '2', '-ar', '48000', '-c:a', 'libvorbis', '-q:a', '7', '-f', 'ogg', str(part))
        if not part.exists() or abs(seconds(part) - seconds(src)) > 1.5:
            raise SystemExit(f'could not convert {song["file"]}:\n{said[-800:]}')
        part.replace(to)
    return sid, round(seconds(to), 2)


jobs = [(f'my_{s["id"]}_{i + 1:02}', song) for s in source['stations'] for i, song in enumerate(s['songs'])]
with ThreadPoolExecutor(8) as pool:
    length = dict(pool.map(convert, jobs))
stations = []
for s in source['stations']:
    songs = [dict(id=f'my_{s["id"]}_{i + 1:02}', title=x['title'], artist=x['artist'], style='', bpm=0, seconds=length[f'my_{s["id"]}_{i + 1:02}'], gainDb=0, placeholder=False,
                  license=dict(owner='', signed='', credit='', song=False, recording=False, clips=False, streams=False)) for i, x in enumerate(s['songs'])]
    stations.append(dict(id=s['id'], name=s['name'], dial=s['dial'], band='FM', genre=s['genre'], color=s['color'], news='', hosts=[], reachFrom=-60, reachTo=3000, talkShow=False,
                         nonstop=True, songs=songs, idents=[], links=[], ads=[], bulletins=[]))
(out / 'my_stations.json').write_text(json.dumps(dict(stations=stations, drivers=[dict(driver=a, station=b) for a, b in source.get('drivers', {}).items()]), ensure_ascii=False, indent=1), encoding='utf-8')
print(f'{len(jobs)} songs on {len(stations)} stations, {sum(length.values()) / 3600:.1f} hours')
