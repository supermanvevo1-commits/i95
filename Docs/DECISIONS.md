# Survive the I-95: where things stand, and what the creator has decided

For a Claude that has never seen this project. CLAUDE.md says how to work, ROADMAP.md says what is built step by step, VISION.md is the design. This file holds what was only ever said in chats: the current state, the creator's taste, and the choices already made.

Keep it current: when the creator decides something, likes or rejects something, or the state below changes, edit this file in the same turn. Replace what is out of date instead of adding to the end. The repository is public, so leave out anything personal.

Written from the project chats of 2026-12-23 to 2026-12-25. Where this file and the code disagree, trust the code and fix this file.

## Where things stand (2026-12-30)
- **The road:** Miami to Fort Lauderdale, 25.3 miles, 12 exits you can drive.
- **Playable from the menu:** Road Trip, Just Driving, Trucker, Cannonballer. **Shown but locked:** Family, Smuggler, Medical Courier. **Ideas only:** rideshare, tow or repo driver, moving truck.
- **Working in the game:** traffic with 38 bodies of our own that bounce and lean, crashes, police stops, hidden troopers, chases with a helicopter, the phone, the radio (placeholder songs and mumbled hosts), truck jobs, four walk-in gas stations, rain, fog and the graphics upgrade.
- **Added and saved to GitHub on 2026-12-28:** the Cannonballer (10.9), people thrown through windshields and seatbelts (7.6), the one-scream rule in crashes, "Life Is Real" opening the Road Trip, and the creator's own radio stations. The songs and scream recordings themselves are only on the PC.
- **Added on 2026-12-30:** the hand really turning the knobs and holding the shifter, doors that open and getting in and out like GTA, the driver seen on foot, 130 things to buy with a basket and a teller who scans them, scratch tickets, errands by text, gas grades and wrong gas, breakdowns with a tow truck and a garage, animals, a car wash, and a fight now and then. How it all works: `Docs/STATIONS.md`.
- Many roadmap entries say "NOT yet tested in Unity" although the feature was tested later that day. Check the commit log before believing that line.

## Versions and copies on the creator's PC
- `C:\Users\Fuji\survive-the-i95-unity`, branch `one-version`, is **the version the creator plays**. Don't build half-finished work in it. Work in a copy under `.claude/worktrees/`, test there, then bring it over once it passes, with a way back (a `kept/...` tag or a backup). Before touching it, check that the creator isn't playing and Unity has nothing unsaved.
- Only one thread should use the PC's Unity editor at a time. Others work from GitHub and hand over a branch or a patch with a test list.
- Newest code on GitHub: `claude/project-thread-0adsbv` (matches `one-version` as of its last commit). `m3-traffic` and the default branch `m2-crashes` are old, and `m2-crashes` has no CLAUDE.md at all.
- **Never push the local branch `public-upload`.** Its history holds the first new driver's model, which the creator chose to keep off the public repository (2026-12-25). Before any push, check: `git log --oneline <branch> -- Assets/Resources/People/newdriver.fbx Assets/Resources/People/newdriver` must print nothing. (`newdriver2`, the second woman, may be public.)
- That model, the title song, the bought-in models and the recorded sounds are not on GitHub, so never delete them from the PC. The project's files hold packs of the model; nothing shows that the song has a second copy.
- The creator chose to leave the repository public (2026-12-23).

## How the creator likes to work
- Not a programmer, and often on the phone. Lead with what they can see or play, and attach pictures or short clips. Say which keys to press.
- "Go ahead" and "keep it pushing" mean keep building without more questions. It is still not "commit": that word, or "push" or "save it to GitHub", has to be said.
- Ask before downloading anything to the PC: say what it is, its size, where it's from and its license.
- They notice when something was only claimed. Say plainly what hasn't been run in Unity, and that Claude can't hear sound, so music and voices need their ears.
- They trust Claude's taste and like being offered a pick with a reason. They like ideas that go one step further than what they asked.
- When they say something looks wrong, look at real photos or footage of that thing before fixing it.

## The big idea (agreed 2026-12-25: "this is perfect. Keep that in mind")
One highway on one night, and who you are changes what you see. Every scenario shares the road and the traffic, but has its own screen, sounds and point of view, and their stories cross. Details in ROADMAP.md, M10.
- The Cannonballer is the first proof: intense, shaking, almost no screen. Every other scenario stays calm, so that switching to it hits. Shake always has a real cause, and F3 turns it off.
- The Invite is its main story (six strangers, one midnight text). The Dead Friend's Time may be the ending you unlock.
- Next after it: its crossing with the Trucker.

## Who the game is for
- Everyone. All bodies, ages, genders and couples belong in it, and nobody is the joke. It should also be loved by people who play The Sims: a driver you pick, dress and live through.
- The mood is the craziness of I-95: mostly regular people, plus a few larger-than-life standouts.
- Say curvy, thick or plus-size, never "fat". A bikini is the most revealing outfit, and nobody is ever nude. Every character is an adult.
- Pictures of real people are for clothes, hair and attitude only. Never copy a face, a body or a likeness, and never put their names in the game or in these files.
- Rude gestures are in, with a switch to turn them off (F6). No blood in crashes for now: that was Claude's choice, for the same audience.

## People and clothes
- Confident, relaxed and natural. What the creator rejects every time: stiff mannequin poses, long necks, tiny heads, shoulders that don't match the body, plastic hair, clothes that look cheap, baggy or generic.
- Show people in a natural stance, never in the test pose with their arms out. Compare with photos of real people sitting in cars.
- Walt's face was right from the start: don't change it. Ray's new face was loved and set the standard for the others.
- **First new driver** (`newdriver`): full-bodied and confident. Her size was settled over several rounds and ended with a lifted shape at the same size (2026-12-25). Don't change her body unless asked. Loved: the ivory blouse with the black wrap skirt. Rejected: the first emerald skirt, the champagne gown, the long red leather coat, the varsity jacket.
- **Second woman** (`newdriver2`): mid-twenties, big dark curls and hoops, burgundy top and jeans.
- **Both still need names from the creator**, and the first also a strength, a flaw and a history, before they go on the driver page. Until then F8 seats them.
- The full wardrobe, players making their own driver, and riding as another player's passenger are saved for Unreal: https://claude.ai/artifact/1DMvwDbHUCYKddhfvCXPZF

## Crashes
- "Like in GTA IV": people without a belt go through the windshield, in traffic and in your own car. The creator likes how the windshield breaks. L buckles you; every drive starts unbuckled.
- About 1 in 5 traffic drivers go unbelted (real life is about 1 in 11), so that you see it. It's one number, `TrafficSim.GameShare`.
- Named drivers are never the ones thrown from traffic cars.
- Screams: the first set was rejected on 2026-12-25 as fake, repetitive and badly timed. The rule now: one agonized scream at the moment of the crash, nothing before or after it, and every recording heard once before any repeats. 23 screams by eight real people (Freesound, CC0; the creator said yes to the download), played as recorded. The creator hasn't judged the new ones yet.

## Road, traffic and places
- Traffic must feel alive, never gliding stiffly. Cars that twitch in a turn are noticed (fixed 2026-12-30: it was the road, not the cars). Some cars blast Dominican music (dembow, merengue, bachata) as they pass. The tracks are our own, because real songs need licenses.
- Gas stations each have their own mood, from the creator's photos: foggy yellow neon, a giant travel center, all red neon. Light, wet ground and clutter matter more than the building. You get out, pump and pay yourself; paying inside is safer than the pump, where a skimmer may wait.
- Some stations are cheap and some are a rip-off, and money is tight on purpose: gas has to come out of the same wallet (asked for 2026-12-30). The wrong gas hurts the car.
- You must see the driver: getting out like in GTA with the door opening, walking in, their arms carrying things, and a teller who takes each thing and scans it. A crouch instead of a door was noticed at once.
- **Jacksonville is to be the chaotic, scary city** (2026-12-30: "chaotic as fuck", "a scary place to be"). Saved for it, once the road reaches there: the tire story. You're inside getting food, somebody asks "is that your car on 6?", they're taking your tires, and you run out and confront them; how it goes depends on the driver's size and personality. It comes from a true story, so keep it recognizable and leave real people out. `Scuffle.Weigh` already works out who gets listened to.
- Saved for the Unreal version, because this one is the demo: screens with ads on the pumps, and richer pump textures.
- The truck job borrows from American Truck Simulator: take a load, drive it, back it in, get paid, take the next.
- **Agreed but not started:** rooms you can see behind every window (interior mapping), and wave function collapse for store interiors, alleys, lots and empty fields. Not for the streets, which come from the real map. Claude suggested rooms first.

## Phone, radio and difficulty
- The phone should feel like an iPhone in layout, with our own icons. Every text has five answers, and many lead to five more. Kill-time games are like the silly ones in ads (Honk Horde).
- The map can be on the phone or on the car's dashboard screen, CarPlay-style but with our own name (none chosen yet).
- Easy, medium and hard presets, each setting changeable, plus the player's own custom presets.
- The creator's own 97 songs are six stations on the car radio, with round pictures on a wheel like GTA 5's (hold N; asked for 2026-12-28). The sorting, names and pictures are Claude's; the creator asked for pictures from Pinterest or similar, and Claude drew them instead so they are ours to keep. None of the songs is cleared: they stay off GitHub and must come out before the game is sold.
- Volume: the creator asked for a knob or setting (2026-12-28). Both are in: the mouse wheel while looking at the radio, and the pause page. The air conditioning was a "maybe", so it is a simple one: a hot cabin makes the driver a little worse, the fan costs a little gas. The creator said it looks pretty good (2026-12-30), but noticed that the driver's hand doesn't reach the console to turn the knobs: that is to be built.
- No made-up music on the radio (2026-12-30). The creator hated "Hold Music No. 4", the computer-made elevator tune under the Cannonballer's chase in a clip, then said to pull every made-up song and keep the hosts and the traffic news. All 28 are gone, and so is the code that made them. Never add computer-made songs to the radio or a clip again.
- So the hosts now play the creator's own songs between their talk (Claude's choice): Lorna on Blacktop from Feral, Marisol on Causeway from Afterglow, Dex on Overpass from Undertow. The Ninety-Five is talk, with a song from Long Way Home about every ten turns. The Cannonballer starts on Feral, whoever drives.
- The Dominican tracks from passing cars are ours and made up too, but the creator finds them funny: they stay (2026-12-30).
- Radio hosts will be voiced by real people, not computer voices. Songs need written licenses. "Life Is Real" by Dj Johnny By opens the Road Trip (the creator's song, Claude's pick of scenario). It is a released record, so it needs a license before the game is sold.

## Police and law
- 100+ mph follows the law's wording: a ticket and a court date on an empty road, a crime near other people.
- Real Florida rules decide what exists. That's why the one speed camera is at a school.

## Later
- The creator plans to remake the game in Unreal Engine from January 13, 2027. This Unity version is the first iteration, so prefer work that carries over: stories, rules, numbers, FBX models with separate pictures.

## Waiting for the creator
- Names for the two new drivers.
- How the Cannonballer feels: is 150 intense enough, is 13:33 the right time to beat in traffic, is the night too dark, and how do the wind, heartbeat and breathing sound?

## Design documents (Claude Docs, private to the creator)
- Game design: https://claude.ai/artifact/JUggd3xGSXasPELeM9vHZv
- Phone: https://claude.ai/artifact/7erNYLdNQKQ5NyFXztw5qV
- Radio: https://claude.ai/artifact/NFSABxrX4C1Ydf1cx3F5zZ
- Florida traffic law: https://claude.ai/artifact/T8K7wQ622SRekGfgMEDvmD
- Characters and wardrobe, for Unreal: https://claude.ai/artifact/1DMvwDbHUCYKddhfvCXPZF
- Gas stations, 2026-12-30: X said yes to "Local Forecast - Elevator" by Kevin MacLeod (CC BY 4.0) in the stores; he must be named in the game's credits before release. X wants relaxed arms, a gliding camera and nothing you can walk through. A full set of walking animations waits for Unreal. The work is in the main folder and on `claude/project-thread-7q12kq`; the version before it is the tag `kept/before-stations-life`. How it works: `Docs/STATIONS.md`.
