# Survive the I-95: working rules

An arcade survival driving game along I-95, from Miami to Maine. Unity 6 (6000.6.8f1), URP. The creator is often away from the PC, so Claude builds, tests in Play mode, and fixes on its own.

## Read first
- `Docs/ROADMAP.md`: phases and milestones, and what's done. The first unchecked step in the current milestone is next.
- `Docs/VISION.md`: the creator's design, decisions and research numbers.
- `Docs/STATES.md`: speed limits, weather, police, tolls and character for each state.
- `Docs/npc_behaviors.md`: the NPC wishlist.
- The shareable game design doc for the creator and Noah is the Claude Doc "Survive the I-95: Game Design" (https://claude.ai/artifact/JUggd3xGSXasPELeM9vHZv). Refresh it at the end of each milestone.

## How each step is done
1. Build the step, test it live in Play mode, and measure it with numbers where possible.
2. Give it a second look before checking it off. Does it behave like real driving and real drivers on that road? Does it fit with the steps before it? Rework if not. Write the findings under the step in ROADMAP.md.
3. Visual steps get before-and-after screenshots from the same spot. Describe what each screenshot shows, what looks wrong, and what to fix.
4. Report in plain language. The creator is not a programmer.
5. Ground behavior in real data (surveys, crash statistics, laws). Rare events stay rare.

## Git
- Commit only when the creator says "commit". Never commit on your own: the permission check blocks it.
- Branch `m3-traffic`. Remote: `github.com/supermanvevo1-commits/i95`.
- git on the command line has no saved login. Push through GitHub Desktop with `Tools/desktop_push.ps1 -Send`, which brings its window forward and presses Ctrl+P. Then confirm with `git ls-remote --heads origin`. If the push didn't land, look at `.livebridge/desktop.png`: a window on top (a Windows Update dialog did this once) swallows the key press.
- PowerShell 5.1 can't pass a here-string to `git commit -F -`. Write the message to a file and use `-F <file>`.

## Tools (set up 2026-12-05, approved by the creator)
- **MCP for Unity (CoplayDev, package `com.coplaydev.unity-mcp`)**: 49 standard editor tools (scenes, game objects, assets, materials, shaders, packages, profiler, console, scripts). Unity starts its server itself on every editor load (`MCPForUnity.AutoStartOnLoad`, set with the bridge's `mcpautostart`) at `http://127.0.0.1:8080/mcp`; it's registered in `~/.claude.json` as `unityMCP`. It complements the live bridge below, which keeps all the game-specific test commands.
- **MCP for Blender** (`uvx mcp-for-blender`, registered as `blender`): Claude models, edits and renders in Blender 5.3. Start Blender with `Tools/blender_mcp.ps1` (the add-on listens on localhost:9876, Poly Haven on, Sketchfab on when SKETCHFAB_TOKEN is set). Use it for real traffic vehicles, props, people and textures; export as glTF/FBX into `Assets/`. Poly Haven assets are CC0 (no credit needed, but list them in ASSET_CREDITS.md anyway). No real makes or logos on vehicles.
- **VFX Graph** (`com.unity.visualeffectgraph` 17.6.0) for fire, smoke, sparks, rain and spray.
- **Video clips for the creator's phone**: in Play mode `record <name> <seconds>` (Unity Recorder, game view with sound, 720p MP4 to `.livebridge/clips/`), `recording` shows when it's done, then `Tools/clip.ps1 <name>` makes a small `<name>_phone.mp4` (a few MB) to send with SendUserFile. Check a clip with an ffmpeg contact sheet before sending (`ffmpeg -i x.mp4 -vf "fps=1,scale=400:-2,tile=4x5" -frames:v 1 sheet.png`). Recorder game time runs at 30 fps, so allow a few seconds more than the real-time wait suggests.
- After a reboot Unity isn't running: start the Hub, then the editor (see below); MCP for Unity reconnects by itself.

## Unity live bridge
- `Tools/live.ps1 <command> [args]` sends commands to the open editor through `.livebridge/`. Commands are in `Assets/Editor/LiveBridge.cs` (`Run`): play, stop, refresh, rebuild, launch, drive, cruise, place, shot, status, traffic, cars, speeds, profiles, tempers, regulars, notices, trafficbench and more.
- Screenshots land in `.livebridge/shots/`. `shot` renders the 3D view only, at 1600x900. `screen <name> [factor]` captures the game view as the player sees it, with the HUD, at the game window's size times the factor (use 3 to read small HUD details).
- The minimap (`Game/Minimap.cs`, drawn in `Hud.Map.cs`) films a flat copy of the roads at y = -4000 on layer 31, which every other camera must leave out. Its streets come from `Resources/Data/Routes/<route>_map.json`, made by `node Tools/make_map.js <route>` from the street data `fetch_ground.js` saved.
- Lamp and HUD test commands: `lamps`, `brakelights on|off|auto`, `hazards on|off`, `blink on|off|auto` (holds the flasher for screenshots), `signal -1|0|1`, `highbeams on|off`, `hudcorner 0-3`, `notice <text>`.
- `trafficbench <seconds> <cars> <anchor m/s> <seed> [season]` runs traffic without rendering, much faster than real time, and reports lane speeds, age bands, plates and driver profiles. Unprovoked and chain crashes must stay at 0.
- `Tools/compile.ps1` stops Play mode, refreshes, and waits for the compile.
- Compile errors do NOT appear in `.livebridge/console.log`. After a refresh, compare the timestamps of `Library/ScriptAssemblies/Assembly-CSharp.dll` and `Assembly-CSharp-Editor.dll` with your edit. A stale dll means the compile failed: Unity keeps running old code and Play mode silently won't start. The errors are in `Library/Bee/tundra.log.json` (search for `error CS`).
- `LiveBridge.Run` is one big switch. Unbraced cases declare locals (`r`, `s`) for the whole switch, so don't reuse those names.
- Lighting comes from `Assets/Resources/Data/looks.json`, applied by `Assets/Editor/LookBuilder.cs` (sky, sun, haze, shade light, grade, bloom). After editing the file, `relight` re-applies it to the open scene without a rebuild (saved in edit mode; in Play mode it lasts until stop, and the first frame after it can be garbage). `sunshot <name>` takes a screenshot aimed at the sun, which must be in the center. `ambient` prints the shade light and haze as the renderer has them.
- Unity treats `RenderSettings` ambient and fog colors as screen (gamma) values. Light measured in linear units needs `.gamma` first, or shade comes out navy and far too dark.
- Shadow distance, shadow map size, edge smoothing and ambient occlusion are in `Assets/Settings/PC_RPAsset.asset` and `PC_Renderer.asset`.
- `viewshot <name> <s> <lat> <height> <lookS> <lookLat> <lookHeight>` renders a camera placed anywhere along the road, in edit or Play mode, for before-and-after pairs from the same spot. The first shot after a scene change can be garbage (a mirror-like ground); take a throwaway shot first.
- `rebuildpart signs`, `barriers`, `road` (pavement, paint and wear, exit roads), `guardrail`, `embankment` (earth fill, abutments and pillars) `water` (ponds, canals, fountains) or `swales` (verge shape, drain inlets, and the verge widths the grass reads) rebuilds just that part of the open scene in seconds, for trying a look. It does not rewrite what you can hit, so finish with a full `rebuild`. `signcheck` counts sign text that sticks out of its panel and must report 0.
- Wheel tests: `fakewheel add` plugs in a pretend steering wheel (`Assets/Editor/TestWheel.cs`), `fakewheel set <steer -1..1> <gas 0..1> <brake 0..1> [button mask]` moves it, `wheelsetup` starts the F4 setup, `wheelstatus` shows what the game read, `fakewheel remove` unplugs it and forgets its setup. The editor keeps its own copy of device input, so read devices from game code (Update), never from a bridge command: there they always read 0. `swishes` counts pass-by swishes. `bigmap on|off` opens the expanded map (M). `trip [begin]` shows (or restarts) the first trip; `takeexit 15 45` takes Exit 27, the trip's destination. Exit-free test stretch: s 42200-44000. `edge <mph> <offset>` drives that far right of the lane edge (0.4 is the rumble strip, 6 the grass).
- Vehicle sheets (7.1): every vehicle id in `car_handling.json` (`test060`/`test600` are the real targets). `statsheet` measures all 24 and rewrites `Docs/VEHICLES.md`; `statsheet tune` searches accel and brake to hit the targets and lists them (copy them into the JSON; keep the player cars' M5b values).
- If Unity doesn't answer (`TIMEOUT`) after a reboot: start the Hub with `Start-Process "shell:AppsFolder\UnityTechnologies.UnityHub_2vrhnee42bhxm!UnityHub"`, wait ~35 s, then start the editor with `-projectPath`; it compiles on opening.
- `usecar sedan|muscle|pickup` (F5 in the game) swaps the player's handling, body motion and engine while driving. `bench` runs the drive bench for all three (0-60, 0-100, 60-0, grip, handbrake) and writes `.livebridge/bench.txt`. Each car's figures and what they're based on are in `Assets/Resources/Data/car_handling.json`.
- Crash tests: `crashbench` scripts ten crashes with one traffic vehicle (no Play mode needed) and prints what each did, with the push behind each first hit. `wreckahead <spin>` wrecks the nearest car ahead. `tailgate <seconds> <lane>` rides bumpers at that gap; `tailstats` counts brake taps, brake-checks, slowdowns, yields, crashes and pull-overs. After `place`, wait a second before `trafficspawn`: the jump resets traffic and removes anything spawned at once.
- Chase styles (6.0b): `anger <car id> <0-1> [skill 0-1]` angers a driver (skill under 0.4 sloppy, 0.7+ skilled, else hothead); `chasestats` counts peel-aways, chaser crashes, rams and brake-checks.
- Phones (6.1): `phones` (share on the phone, snaps, scares), `phoneahead [seconds] [within m]` puts the nearest car ahead on its phone, `phonecar <id>` shows what it's doing, `phonebrake [headway]` compares braking with eyes on the road against 1-3 s glances down. `horn on|off` honks. Cars from `trafficspawn` hold their speed, so they don't show the phone slowdown.
- Crashes (6.2): `crashes` (incidents, crashes by kind and cause, vehicles per crash, details of any crash with no cause), `incident <rearend|sideswipe|runoff|debris|gator|spill> [m ahead]`, `dropobject <tread|tire|ladder|mattress|plywood|box|crate|gator> <m ahead> <lane>`, `objects`, `wrecks`, `incidentrate <per hour>` (use 0 for tests that need a quiet road). No Play mode needed: `chainbench [attention]` (a column at 0.8-2.5 s, the first stops dead), `incidentbench <kind> [runs] [cars] [seed] [trace]`. `trafficbench ... <season> <incidents per hour>`: the crash line must show unprovoked=0. Status prints `km=` (route s / 1000), not `s=`.
- Southbound (6.2b): `oncoming` (count, speeds, how many are slowing to look), `southcount <n>` (0 empties that side, for before shots), `lookbench [runs]` (southbound speed and flow past a wreck on our side, with and without). After `play`, wait about 12 s before commands, or they fail with a null reference.
- Work zones (6.3): `zones` (where they are, traffic in the nearest), `zonebench [cars] [zone index] [seconds]` (no Play mode). Zones come from `RoutePath.WorkZones`; their limit is part of `RoutePath.LimitMph`, so the HUD and traffic both follow it. Miami slice: left lane closed at s 8600-9600 and 28150-29150.
- 95 Express (6.4): `express` (toll, speeds in and out, entries, exits, cuts, player tolls), `expressbench [cars] [seconds] [window m/s]` (no Play mode; a slow window means denser traffic). Stretches come from `RoutePath.Express`. `trip` shows the money after tolls.
- Rush hour (6.5): traffic follows the clock (`clock HH:MM` for tests; `clock off` after). `rush` (clock, level, jam, speeds near you), `rushlevel <x>` (a fixed multiple of midday; 0 gives it back to the clock), `rushbench <level> [seconds] [midday cars] [start m/s]` (no Play mode). `trafficcount` now switches the clock off for that session (`rushlevel 0` brings it back). Frame rate: `fps`, then `fardrawn` (batched cars, draws, sim and placing ms, shadow reach); `batchdistance <m>` (150 default), `drawfar on|off`.
- Ramps (6.6): `rampahead landscape_trailer|rollback [m ahead] [lane] [mph]` puts one ahead at a steady speed; `roadside mowing|tow [m ahead]` sets a crew on the shoulder (where ramps really are), `crews` lists them, `edge <mph> 1.47` drives the shoulder lined up with one; `air` shows the player's height, vertical speed, nose angle, landings and launches. Use `drive <mph> <lane>` (ignores traffic) to hit a ramp; `cruise` brakes for it.
- Road feel (7.2): `roadbench [mph] [car|all]` (no Play mode: IRI per lane, thumps per km, body travel, tire load, a hard turn with and without the road, a bridge end). In Play mode: `road` (body travel, jolt, axle loads, thumps, pavement height under the car), `bodies` (each traffic kind's biggest lean, dive and squat since the last call, or the cause of any strong one), `roadinput on|off` (off = flat road), `trafficbody on|off`, `roadbody <x>` (how much of the road shows in the body, 2.5). `wearcheck` repaints the lane wear texture from `RoadSurface` (it must stay identical).
- Tanker fire (6.7): `tankerfire [m ahead]` (the nearest tanker burns, or one is brought in), `fires` (radius, stage, lanes open, hurt), `firebench [cars]` (no Play mode; the whole response, 20 game minutes). The response runs at a third of real time (`TrafficSim.FireTimeScale`).
- PowerShell text edits: `string.Replace` changes every match. For an edit that must happen once, find it with IndexOf and check it's unique (a failed Substring once duplicated 160 lines of TrafficManager.cs; `git checkout -- <file>` restored it).
- If a push opens GitHub Desktop's "Open a pull request" preview instead of pushing, Alt was stuck down (Ctrl+Alt+P). `desktop_push.ps1` now releases Alt first; to close the preview, bring Desktop forward and click Cancel. Never create the pull request.
- PowerShell: don't name a helper function `R` (it's the alias for Invoke-History); use a Verb-Noun name. Most source files have LF line endings, a few CRLF: normalize before matching multi-line text.
- `Tools/desktop_push.ps1` only presses Ctrl+P when GitHub Desktop is really in front (it retries three times); in Unity Ctrl+P toggles Play mode.
- `steerbench [car]` compares keyboard steering laws without rendering (dodge time, tap strength, spin). `kbswerve <mph> <secRight> <secLeft>` then `swerveresult` runs an exactly timed dodge in the running game.
- Test bots stay attached to the player's car after a test. Always finish with `release` (or `stop`), or the creator finds the car driving itself with a jittering wheel.
- After bumping `SliceAutoRebuild.Version`, the automatic rebuild does not always start. Check `Assets/Generated/build_version.txt`; if it is stale, run `rebuild`.
- Materials changed after `Lit(...)` returns (transparency, cull) need `EditorUtility.SetDirty(mat)`, or the change never reaches the saved file and Play mode shows the old material.
- `rebuildpart city` rebuilds buildings, the far city, plants and pools (about 5 minutes; the bridge times out but it keeps going: wait for "[FloridaSlice] plants:" in console.log). A builder error shows only as a one-line `res_*.txt` reply in `.livebridge/`, so wrap new build steps to log the full error.
- The city (`FloridaSliceBuilder.City.cs`, textures in `CityTex.cs`) sorts buildings by OSM tag, zone (`Tools/fetch_landuse.js`, writes `Tools/Data/<route>_landuse.json`; the main Overpass server often times out, the kumi mirror is tried first) and size. Plants (`Plants.cs`) photograph each model into "cards" at build time; models come from `node Tools/fetch_assets.js plants`, then unzip each `Tools/Downloads/plants/<name>.zip` into `Assets/ThirdParty/Sketchfab/<name>` (Expand-Archive); both folders are git-ignored.
- `rebuild` regenerates the Miami scene (`Assets/Generated/FloridaSlice.unity`) and can take minutes. The bridge may time out while it keeps working.

## Code map
- `Assets/Scripts/Sim/`: plain C# simulation with no scene objects (server-friendly for co-op later).
  - `DriveSim`: the player's car.
  - `TrafficSim`: traffic. Partial class with `TrafficRegulars` (grudges, road rage), `TrafficSpeed` (speed habits), `TrafficDrivers` (driver profiles).
- `Assets/Scripts/World/RoutePath.cs`: the road, lanes, exits and speed limits.
- `Assets/Scripts/Game/`: Unity side: player car, traffic views and models, mirrors.
- `Assets/Resources/Data/`: vehicles, driver profiles, state traffic mixes, routes.
- `Tools/*.js`: map data importers (OpenStreetMap, USGS). Run with node.

## Don'ts
- Don't copy code or files from other games, or from GPL projects.
- Don't print the `SKETCHFAB_TOKEN` environment variable.
- Ask before installing new software on the creator's PC.
