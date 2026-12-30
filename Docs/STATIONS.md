# Gas stations, the car's troubles, and getting in and out (2026-12-30)

How it works and how to test it. All commands go through `Tools/live.ps1` in Play mode unless it says otherwise.

## In the car
- **Hand on the knobs and the shifter:** `Game/DriverBody.cs`. The hand pinches the volume, station and fan knobs (`DashScreen.KnobAt/KnobInto/KnobTurned`) and turns with them, letting go and taking hold again when the wrist runs out. Where a person's fingertips really are is learned once (`LearnTips`), so it works for every driver. What's past arm's reach is leaned to (`stretch`), and the camera goes along. The seat's place (`SeatForward`) moves the camera too.
- **Levers:** `Game/ShiftLever.cs`. The family sedan's is in the scene, the semi's on its floor; the sport sedan and muscle car got one made in code; the pickup's is cut out of its body so it can move. `lever P|R|N|D|auto`, `body hand climate|radio|shifter|auto`.
- **Finding places in a car:** `cabinprobe down|ahead ...` prints heights and depths from the driver's eye; `cabinshot name x y z tx ty tz [fov]` takes a picture from anywhere, in the same terms.
- Looking at the fan knob puts the mouse wheel on it (`PlayerCar.AtFan`).

## Doors
- `Game/CarDoor.cs` cuts the driver's door out of each body when the car is put on: whole pieces inside the outline go as they are, the rest is cut along it. Outlines are in meters from the driver's eye. It must run before the crumple zone is noted. `door [0-1]`.
- `Game/WalkBody.cs` is you on foot: `Dance(t)` is getting out (t 0 to 1); getting in is the same backwards. `getout 0-1|off` holds it at a moment. `footview behind|eyes` (V in the game). A motorcycle has no door: you just step off.
- Sheets seen from both sides need corners of their own for each side: shared ones cancel out and the bloom blows up white.

## The store
- Everything for sale is listed in `Tools/art/goods_list.py`, which writes `Data/goods.json`; `python Tools/art/site_textures.py wares drinks tickets` paints the packaging. All brands are made up.
- `SiteGeo.Goods.cs` lays the shelves out by section and remembers which corners belong to which packet (`Stock`); `ShelfView.cs` lifts, takes, carries and lays things down; `StoreVisit.cs` is the basket, the mat, what's rung up and the bag. The clerk's hand follows `GasStop.Scan` (`StoreClerk.cs`).
- `foot find <id> [m]` stands you in front of something, `foot press e` takes it, `foot walk u v ... [face yaw pitch]` walks there, `foot leave` gets in.
- Scratch-offs: `Sim/ScratchCard.cs`, `Game/ScratchView.cs`; T scratches. `scratchbench`: about 69 cents back on the dollar, one in four wins.
- Errands: `Data/errands.json`, one a drive, by text after a minute or two. `errand [id]`.
- `shelf` in `miami_ftl_sites.json` is how dear a store is (Cypress Stop 1.6, Pelican .85).

## Gas and breakdowns
- `Sim/CarCare.cs`: the mix in the tank, coolant, oil, wear. `octane` and `flex` in `car_handling.json` say what a car asks for (sport sedan and muscle car 93; the pickup takes E85). `carebench` checks every mistake. In benches `DriveSim.Engine` stays 1.
- `Game/Roadside.cs`: lights, the choice on the shoulder, the wait, the garage. If you can't pay, somebody sends it and you owe them. Off in the Cannonballer, in truck jobs and on motorcycles. `care [set coolant|oil|wear|temp v | pour <fuel> <gal> | nail | pick n | ok]`.
- *347 and what the Road Rangers do for free are real. Garage and tow prices are game numbers near Florida's.

## Around the lot
- Animals: `Game/Critter.cs` draws them from their bones each frame, `Game/Wildlife.cs` is how they behave. `wild all|cat|iguana|ibis|gator|panther|none|trust|forget`, `wild shot <kind> <name> [angle] [m]`. Gators turn up at about one stop in twenty, a panther at about one night stop in fifty.
- The rough side: `Game/Scuffle.cs`, `rough` in the sites file (Sunny Side). `scuffle start|fists|beggar|e`. `Weigh` is how much people listen to a driver: size, nerve, temper, age (`size` in `characters.json`).
- The road's direction used to jump every five meters on a bend, which made every car twitch; `RoutePath.Tangent` now turns evenly. `twitch` measures it (it must stay under about 0.1 degrees). Lot cars follow the line with both axles (`StationCrowd.Axles`).
- A comment in the middle of a one-line statement hid the clerk for five days: put `//` only at the end of a line.

## Walking and the room (smoothing pass, 2026-12-30)
- Everything drawn between .30 and 1.62 m high is solid (`SiteGeo.Bumps`, kept in `World/WalkMask.cs`), for you and for customers: a new rack or column needs nothing extra. `walkcheck` (no Play mode) looks for places where you'd stand inside something, or goods and doors you can't reach. Both must be 0.
- The arms hang in `Bystander.cs`; the body and camera turn in `WalkBody.cs`, both eased. The creator wants arms relaxed and the camera never whipping round. A full set of walking animations waits for the Unreal version.
- Sound: `Game/StoreSound.cs`. The room (fridges, tubes, slush machine) is ours, from `python Tools/make_store_room.py`. The tune is `Resources/StoreMusic/tune_a`, "Local Forecast - Elevator" by Kevin MacLeod (CC BY 4.0: he must be named in the credits when the game comes out; X said yes 2026-12-30). A `tune_b` would play at the night and neon stations. No computer-made songs anywhere in the game (X, 2026-12-30). Inside, a filter on the listener dulls the road; sounds made in the store set `bypassListenerEffects`, or they go dull too. `storesound [on|off]`.
