# The new driver: Unity setup notes

She is `Assets/Resources/People/newdriver.fbx`, made from your `FemaleBase_Hourglass.fbx`. In the game she is called `newdriver` until she has a name.

## What was changed in your model, and what wasn't
- **Bust and hips are smaller by volume, as you asked.** Bust twice by 17.5% (9.45 to 6.43 litres), hips and seat once (21.55 to 17.78 litres). The builder measures and prints it; the figures are `REDUCE` in `build_newdriver.py`.
- **The waist and back are softened** at the same bust and hip size: the narrowest part of the waist went from 16.0 to 20.5 cm wide, and the hollow of the back from 14.6 to 10.5 cm deep. `SOFTEN = False` brings the shape before it back.
- Arms, legs, shoulders and hips' outline are your mesh, point for point. The whole model was scaled evenly to 1.70 m (1.62 m once her heels are down).
- The file had no skeleton, weights, texture layout or textures. All of those are new.
- Her feet stood on tiptoe. They are turned flat at the ankle.
- Her sculpted head had shut eyes, so she has a new adult head (Alexander Antipov's, CC BY 4.0) with eyes, lids, teeth and facial movement we added, joined at the neck, and a low bun (CliffUnderside's, CC BY 4.0). **Both creators must stay in the game's credits.**
- Under the clothes the skin's picture has a plain sports layer painted on, so she is never undressed, whatever set is worn.

Rebuild: `blender --background --python Tools/blender/build_newdriver.py -- <FemaleBase_Hourglass.fbx> [preview folder]`, then the test command `newdriver all`.

## Avatar
- Rig: **Humanoid**, "Create From This Model". 54 bones mapped (`NewDriverSetup.cs` has the list); the file's T-pose is the reference pose.
- **Optimize Game Objects must stay off.** The game finds her bones by name.
- Blend shapes on (`blink_l`, `blink_r`, `open`, `smile`, `frown`, `pucker`, `brows`, `wide`), normals imported.
- Hair and brows use alpha clipping at 0.4, drawn from both sides.

## Animations (`Assets/Animations/Driver`)
| Clip | What it does |
|---|---|
| `Drive_Idle` | Both hands on the wheel, breathing, eyes on the road (8 s loop) |
| `Drive_SteerLeft`, `Drive_SteerRight` | Hands turned with the wheel, 55 degrees each way |
| `Look_Left`, `Look_Center`, `Look_Right` | Head turns, 62 degrees |
| `Shift_Automatic` | Down to the lever, P back to D, and home |
| `Shift_Manual_1to2` ... `5to6` | Clutch in, through the gate, clutch out |
| `Shift_ManualRest` | Hand resting on the lever |

`SeatedDriver.controller` puts them together:
- **Base layer:** a blend by `Steer` (-1 to 1).
- **Head layer** (head mask): a blend by `Look` (-1 to 1).
- **Right hand and clutch layer** (right arm, right fingers, left leg): triggers `ShiftAutomatic`; `ShiftManual` with `Gear` set to the gear you're going into; `HandOnShifter` to leave the hand there.

Downshifts have no clips of their own yet: play the same clip at speed -1. The clips work on any Humanoid, but arm lengths differ, so turn on **IK Pass** and pin the hands to the rim for a different body or car.

**In this game you don't need the controller.** `DriverBody.cs` works her pose out live for each car: hands on that car's real wheel, the shifter, the pedals and head turns. The clips are for cutscenes or other projects. Use one or the other on a character, never both.

## First-person camera
- Put it at the car's eye point, not on the head bone, so breathing and head turns don't shake it.
- Near clip about 0.05 m, field of view 60 to 70. To look down at her own body, pitch 35 to 50 degrees.
- Hide the head from that camera: `Person.HideHead(true)` hides everything named `Head_*` and `Body_Head`. Mirrors and the outside view still need it.
- Her arms are shorter than the other drivers'. The game slides her about 5.6 cm forward by itself until her hands reach.

## Clothes
Pieces are named `Set<number>_<Slot>`, skin zones `Body_<Zone>`. `Outfit.cs` shows one set and hides the skin under it.
- Set 1: ivory blouse and black wrap skirt. Set 2: emerald satin bodice and wrap skirt. Set 3: pinstripe jacket and skirt over a white top. Set 4: champagne gown. Set 5: red leather coat and black trousers. Set 6: red sundress. While driving, F8 puts her in the seat and O changes her outfit (remembered). All bought garments (ASSET_CREDITS.md), refitted by `Tools/blender/garments.py` with each one's settings in `Tools/blender/wardrobe.py`; the files are fetched by hand into `Tools/Downloads/clothes` (git-ignored).
- In code: `person.Clothes.Wear("2")`.
- A new garment: skin it to the same bone names, name it `Set3_Top` and so on. From another file, `person.Clothes.Add(renderer, "3", "Top")`.
- Slots: `Top`, `LongTop`, `Jacket`, `Dress` (takes the place of top and legs), `Gown` (the same, with bare shoulders), `Skirt`, `Jeans` or `Legs`, `Shoes`, `Gloves`. An unknown set changes nothing.

## Trying her
In Play mode, through `Tools/live.ps1`: `seat newdriver` (`seat off` to end), `wear 1`, `wear 2`, `body hand shifter`, `body hold ten-two`. She isn't on the driver page yet: she needs a name, a record and her strengths and flaws first.
