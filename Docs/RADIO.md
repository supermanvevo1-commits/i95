# The car radio (M7d)

How it works, how a real song or voice goes in, and what is still a stand-in. The design with the reasons is the "In-car radio" doc in the project.

## Playing it
Each driver has their own station and the game remembers a change. A Cannonball run has its own too, whoever drives: it starts on Feral (`RunStation` in `CarRadio.cs`).

| | Keyboard | Gamepad |
|---|---|---|
| Next station | N | LB + d-pad right (or the wheel's "Next station" button) |
| Station before | Shift + N | LB + d-pad left |
| Station wheel | hold N, move the mouse toward a station, let go | |
| Volume | , and . ; or look at the radio, or hold N, and turn the mouse wheel; or the pause page | LB + d-pad down and up |
| Air conditioning | I up, U down | |
| On and off | / | |

- Pause page: which words show on screen (off, traffic news, everything), and "My Music" on or hidden for streaming.
- My Music: MP3, OGG or WAV files in `Documents/Survive the I-95/My Music`, read when the game starts. "Artist - Title.mp3" shows both.

## The parts
- The wheel (`Hud.Radio.cs`) shows every station's round picture, `Assets/Resources/RadioArt/<station id>.png`, painted by `Tools/art/radio_art.py`. To use another picture: `python Tools/art/radio_art.py --round <file> <station id>`.
- `Tools/make_radio.py` writes `Assets/Resources/Data/radio.json`: stations, hosts, everything they say, the song list. That script is not in the repository or on the PC (looked 2026-12-30), so change the file itself until it turns up. An older copy is in the project files (`m7-radio/new/Tools/make_radio.py`), but it still has the made-up songs, which the creator had taken out: running it as it is would bring them back.
- `Sim/RadioSim.cs` keeps every station on the air, heard or not. `Sim/RadioNews.cs` writes the traffic from what is really on the road (`RadioFacts`). `Sim/RadioBench.cs` tests both.
- `Game/CarRadio.cs` (keys and sound), `CarRadio.Face.cs` (the dashboard's picture), `CarRadio.Mine.cs` (My Music), `Hud.Radio.cs` (card, list and words on screen).
- `Game/DashScreen.cs` is the screen and knobs in every car, shared with the phone's map (`IDashPage`). `Game/DashPaint.cs` draws on it. `PlayerCar.Radio.cs`: who has the driver's right hand and eyes.
- `Sim/RadioTunes.cs` mumbles a line with no voice yet. It no longer makes up tunes (the creator's decision, 2026-12-30): a song with no recording is skipped.
- Stations with a host have no songs of their own. `songsFrom` in `radio.json` names the creator's station they play from, and `RadioFile.With` puts the dial together.
- Anyone who talks over the radio calls `car.Radio?.Duck("who", true)`, and `false` when done.

## Stations from your own songs (2026-12-28)
Six stations made from the creator's folder `Downloads/i95 songs` (97 songs), first on the dial: Afterglow (house), Séance (witch house), Feral (electro-punk), Polnoch (Russian), Undertow (bass and phonk), Long Way Home (slow). They play one song after another: no host, no ads, no news (`nonstop`).
- Everything is in `Assets/ThirdParty/Radio`, which git ignores, song list included: these are other people's records. Without that folder, or with "Safe for streaming" on, only The Ninety-Five is on the dial, all talk.
- To move, rename or add a song: edit `my_stations_source.json` there (a song's file, title, artist), delete the changed stations' `my_<station>_*.ogg` (files are numbered in the order of the list), then `python Tools/make_my_stations.py`. It reads the original files, never changes them, and brings every song to -12 LUFS.
- "Safe for streaming" on the pause page takes them off the dial. `radiocheck` lists every one as not cleared, and a release build stops on them.
- Bridge: `radio list on`, `radio point <n>` (on the open wheel), `radio station <n>`, `radio skip <seconds>`.

## Putting in a real song
1. Get it in writing: the song as written, the recording, and videos and streams of the game with it in. All four `license` answers must be true, with the owner and the date signed.
2. Put it in a station's `songs` in `radio.json`: `id`, `title`, `artist`, `seconds`, `license`, and `placeholder` false.
3. Save the file as `Assets/ThirdParty/Radio/Resources/Radio/<song id>.ogg`. That folder is not in the public repository, and must never be: the repository is public and the songs aren't ours to hand out.
4. `radiocheck` must not list it.

## Putting in a voice
- `python3 Tools/radio_script.py` writes a reading script per host, with the file name each line is saved under: `Assets/ThirdParty/Radio/Resources/Radio/Voices/<name>.ogg`. Changing a line's words changes its name.
- `Assets/ThirdParty/Radio/Resources/Radio/voices.txt` holds the length of each, one per line: `<name> <seconds>`.
- Voices are real people (the creator's decision, 2026-12-22). A temporary computer voice may stand in while building if its file starts with `temp_`; the game won't build for release with one in.
- Still open: Hal's traffic is put together from the road (exit names, your car, lanes), so it can't all be read in advance as whole lines. Until that is recorded in pieces, he mumbles it and the words show on screen.

## Before release
`Survive I-95 > Build Windows Game` stops if a recording has no complete license, if a file isn't listed, or if a `temp_` voice is there. No emergency alert tones, real or imitated, ever (the FCC fines for them).
