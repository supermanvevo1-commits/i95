using System;
using System.Globalization;
using System.IO;
using SurviveI95.Game;
using SurviveI95.Sim;
using SurviveI95.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace SurviveI95.EditorTools
{
    /// <summary>
    /// Local-only remote control for the open editor. Tools/live.ps1 drops a command file in .livebridge/,
    /// and this answers it, so play mode can be entered, driven, inspected and photographed while running.
    /// </summary>
    [InitializeOnLoad]
    public static class LiveBridge
    {
        static PeopleStudio standing;
        static readonly string Dir = Path.GetFullPath(".livebridge");
        static double nextPoll, nextBeat;
        static float slowest;
        static int fpsFrames; static float fpsTime;
        static SurviveI95.World.RoutePath viewRoad;
        static LaneBot bot;
        static string swerve = "";

        static LiveBridge()
        {
            if (Application.isBatchMode) return;
            Directory.CreateDirectory(Path.Combine(Dir, "shots"));
            PlayerSettings.runInBackground = true;
            Application.logMessageReceivedThreaded += OnLog;
            EditorApplication.update += Tick;
        }

        // Writes tagged log lines to .livebridge/console.log for the command line to read.
        static void OnLog(string message, string stack, LogType type)
        {
            if (type == LogType.Log && !message.StartsWith("[")) return;
            // An error carries where it happened (the first lines of its stack), or there's no telling which of a hundred places it was.
            var lines = string.IsNullOrEmpty(stack) ? new string[0] : stack.Split('\n');
            string where = (type == LogType.Exception || type == LogType.Error) && lines.Length > 0 ? " @ " + string.Join(" < ", lines, 0, Math.Min(3, lines.Length)).Trim() : "";
            try { File.AppendAllText(Path.Combine(Dir, "console.log"), $"{DateTime.Now:HH:mm:ss} {type}: {message}{where}\n"); } catch (IOException) { }
        }

        static void Tick()
        {
            if (EditorApplication.isPlaying) slowest = Mathf.Max(slowest, Time.unscaledDeltaTime);
            double now = EditorApplication.timeSinceStartup;
            if (now > nextBeat)
            {
                nextBeat = now + 0.5;
                try { File.WriteAllText(Path.Combine(Dir, "heartbeat.txt"), $"{DateTime.UtcNow:o} playing={EditorApplication.isPlaying} compiling={EditorApplication.isCompiling}"); } catch (IOException) { }
            }
            if (now < nextPoll) return;
            nextPoll = now + 0.05;
            string file = Path.Combine(Dir, "cmd.txt");
            if (!File.Exists(file)) return;
            string text;
            try { text = File.ReadAllText(file).Trim(); File.Delete(file); } catch (IOException) { return; }
            var parts = text.Split(' ');
            string reply;
            try { reply = Run(parts); } catch (Exception e) { reply = "ERROR " + e.Message; }
            File.WriteAllText(Path.Combine(Dir, "res_" + parts[0] + ".txt"), reply);
        }

        static float F(string[] a, int i) => float.Parse(a[i], CultureInfo.InvariantCulture);

        static string Run(string[] a)
        {
            var car = EditorApplication.isPlaying ? UnityEngine.Object.FindAnyObjectByType<PlayerCar>() : null;
            switch (a[1])
            {
                case "ping": return "ok";
                case "laneaudit": return LaneAudit.Run(Path.Combine(Dir, "audit.txt"));
                case "cannonbench": return CannonBench.Run(); // the clock, the pace, the record and the speed feel (no Play mode, a second)
                case "crashbench": return CrashBench.Run(Path.Combine(Dir, "crashbench.txt")); // scripted crashes with one traffic vehicle (6.0)
                case "ejectbench": return EjectBench.Run(); // the seatbelt's rules, no Play mode (7.6)
                case "roadbench": return RoadBench.Run(a.Length > 2 ? F(a, 2) : 70f, a.Length > 3 ? a[3] : "all"); // [mph] [car|all] (7.2, no Play mode)
                case "wearcheck": FloridaSliceBuilder.MakeLaneWear(); return "lane wear texture remade from RoadSurface";
                case "steertrace": { DriveSim.DriveModel = Array.IndexOf(a, "nodrive") < 0; var r = SteerBench.TraceDodge(a[2], F(a, 3), F(a, 4), a.Length > 5 && a[5] != "nodrive" ? F(a, 5) : .15f); DriveSim.DriveModel = true; return r; } // car mph switchAt [lead] [nodrive] // car mph switchAt: one keyboard dodge, step by step
                case "drivemodel": DriveSim.DriveModel = a.Length < 3 || a[2] != "off"; return "drive model " + (DriveSim.DriveModel ? "on" : "off (the engine just pushes)");
                case "heavybench": return HeavyBench.Run(a.Length > 2 ? a[2] : "all"); // [vehicle|all]: trucks and trailers (7.4, no Play mode)
                case "heavytrace": return HeavyBench.Trace(a[2], F(a, 3));
                case "driver": // [id|off]: who is driving, or swaps them in mid-drive; "driver bots on|off": their hands on the test bots too
                    if (a.Length > 3 && a[2] == "bots") { DriverLife.OnBots = a[3] == "on"; return "bots drive " + (DriverLife.OnBots ? "as the driver" : "as themselves"); }
                    if (a.Length > 2) car.Life.Begin(a[2] == "off" ? null : DriverSheet.All().Find(d => d.id == a[2]));
                    return car.Life.Status();
                case "body": // the person in the seat; body hold <name>|auto, body hand <what>|auto (what the right hand does)
                    if (a.Length > 3 && a[2] != "sam") { string bw = string.Join(" ", a, 3, a.Length - 3); if (bw == "auto") bw = ""; if (a[2] == "hold") DriverBody.TestHold = bw; else DriverBody.TestHand = bw; }
                    if (a.Length > 3 && a[2] == "sam") { PassengerBody.Test = a[3] == "auto" ? "" : a[3]; return car.Passenger.Status(); }
                    return car.Driver.Status() + "\n" + car.Passenger.Status() + "\n" + car.Rider.Status();
                case "cabinshot": return CabinProbe.Shot(car, a[2], new Vector3(F(a, 3), F(a, 4), F(a, 5)), new Vector3(F(a, 6), F(a, 7), F(a, 8)), a.Length > 9 ? F(a, 9) : 40f); // name x y z tx ty tz [fov], from the driver's eye
                case "knobgrip": DriverBody.Knobbing = new Person.Grip(F(a, 2), F(a, 3), F(a, 4), F(a, 5), F(a, 6), F(a, 7)); return "grip"; // index middle ring little thumb oppose: while looking for how a hand holds a knob
                case "cabinprobe": return CabinProbe.Run(car, a[2], F(a, 3), F(a, 4), F(a, 5), F(a, 6), a.Length > 7 ? F(a, 7) : .05f); // down x0 x1 z0 z1 [step] | ahead x0 x1 y0 y1 [step]: the inside of the car, from the driver's eye
                case "people": // on|off: the driver, the passenger and the rider, to measure what they cost (7c)
                    foreach (var pb in new MonoBehaviour[] { car.Driver, car.Passenger, car.Rider }) if (pb != null) pb.enabled = a[2] == "on";
                    foreach (var who in car.GetComponentsInChildren<Person>(true)) who.gameObject.SetActive(a[2] == "on");
                    return "people " + a[2] + ": " + car.GetComponentsInChildren<Person>(false).Length + " shown";
                case "newdriver": return SurviveI95.EditorTools.NewDriverSetup.Run(a.Length > 2 ? a[2] : "all"); // [import|clips|all] (edit mode): her Humanoid import, materials, and the seated clips with their controller
                case "seat": DriverBody.TestBody = a.Length > 2 && a[2] != "off" ? a[2] : ""; return "in the seat: " + (DriverBody.TestBody == "" ? "whoever is driving" : DriverBody.TestBody); // <person id>|off: anyone in People/ behind the wheel
                case "stand": // <id> <set|-> <name> [degrees]: a whole-body picture, standing as on the driver page
                { if (standing == null) { standing = new GameObject("StandStudio").AddComponent<PeopleStudio>(); standing.Build(); } var sx = standing.Whole(a[2], a[3] != "-" ? a[3] : "", a.Length > 5 ? F(a, 5) : 18f, 2.2f); File.WriteAllBytes(Path.Combine(Dir, "shots", a[4] + ".png"), sx.EncodeToPNG()); UnityEngine.Object.Destroy(sx); standing.gameObject.SetActive(false); return "stand " + a[4]; }
                case "key": // <Key> [Key...]|up: keys held down on the keyboard itself, so the game reads it as a press
                { var kb = UnityEngine.InputSystem.Keyboard.current; if (kb == null) return "ERROR no keyboard"; var st = a.Length > 2 && a[2] != "up" ? new UnityEngine.InputSystem.LowLevel.KeyboardState(Array.ConvertAll(new ArraySegment<string>(a, 2, a.Length - 2).ToArray(), n => (UnityEngine.InputSystem.Key)Enum.Parse(typeof(UnityEngine.InputSystem.Key), n, true))) : new UnityEngine.InputSystem.LowLevel.KeyboardState(); UnityEngine.InputSystem.InputSystem.QueueStateEvent(kb, st); return "key " + (a.Length > 2 ? a[2] : "up"); }
                case "say": car.TestSay = a.Length > 2 ? a[2] : ""; return "saying " + car.TestSay + ", rude " + PlayerCar.Rude; // [finger|umbrella]: a rude gesture, held
                case "rude": PlayerCar.Rude = a[2] == "on"; return "rude " + PlayerCar.Rude;
                case "wear": { var wp = car.Driver.Who; if (wp == null || wp.Clothes == null) return "no swappable clothes on whoever is in the seat"; if (a.Length > 2) wp.Clothes.Wear(a[2]); return wp.Clothes.Describe(); } // [set]: their clothes
                case "faceshot": // name [front|side|top|wheel|feet]: the person in the seat from close up
                {
                    var fp = car.IsBike ? car.Rider.Who : car.Driver.Who; if (fp == null) return "ERROR nobody in the seat";
                    string fw = a.Length > 3 ? a[3] : "front"; bool grip = fw.StartsWith("grip"); var fc = Camera.main; var ft = car.transform; var fe = ft.TransformPoint(car.Eye); bool hid = car.Cockpit; fp.HideHead(false);
                    var fo = fw == "behind" ? new Vector3(.62f, .22f, -.55f) : fw == "side" ? new Vector3(-1.5f, .05f, .25f) : fw == "top" ? new Vector3(.42f, .15f, -.2f) : fw == "sam" ? new Vector3(.42f, .1f, 1.15f) : fw == "both" ? new Vector3(.38f, .12f, 1.5f) : fw == "feet" ? new Vector3(.45f, -.25f, .15f) : fw == "wheel" ? new Vector3(.45f, .1f, .1f) : new Vector3(.35f, .1f, 1.15f); var fl = fw == "behind" ? new Vector3(-.02f, -.28f, .35f) : fw == "side" ? new Vector3(0f, -.2f, .25f) : fw == "top" ? new Vector3(-.05f, -.35f, .4f) : fw == "sam" ? new Vector3(-2f * car.Eye.x, -.12f, 0f) : fw == "both" ? new Vector3(-car.Eye.x, -.14f, 0f) : fw == "feet" ? new Vector3(-.1f, -.8f, .8f) : fw == "wheel" ? new Vector3(0f, -.3f, .5f) : new Vector3(0f, -.06f, 0f);
                    var kp2 = fc.transform.position; var kr2 = fc.transform.rotation; float kf = fc.fieldOfView, kn = fc.nearClipPlane; fc.transform.position = fe + ft.TransformVector(fo); fc.transform.rotation = Quaternion.LookRotation(ft.TransformPoint(car.Eye + fl) - fc.transform.position, ft.up); if (fw.StartsWith("hand")) { int hs = fw.EndsWith("L") ? 0 : 1; var hw = fp.transform.TransformPoint(fp.WristNow(hs)) + fp.HandWay(hs) * .07f; fc.transform.position = hw + ft.TransformVector(fw.StartsWith("handin") ? new Vector3(.02f, .10f, -.30f) : new Vector3(hs == 0 ? -.10f : .10f, .10f, .28f)); fc.transform.rotation = Quaternion.LookRotation(hw - fc.transform.position, ft.up); } if (grip) { var gh = fp.transform.TransformPoint(fp.WristNow(0)) + ft.TransformVector(new Vector3(.02f, .02f, .06f)); fc.transform.position = gh + ft.TransformVector(fw == "gripside" ? new Vector3(-.38f, .06f, .04f) : fw == "gripfront" ? new Vector3(.12f, .14f, .36f) : new Vector3(.16f, .20f, -.30f)); fc.transform.rotation = Quaternion.LookRotation(gh - fc.transform.position, ft.up); } fc.fieldOfView = fw.StartsWith("hand") ? 38f : fw == "front" || fw == "sam" ? 42f : 55f; fc.nearClipPlane = .02f;
                    var rt2 = new RenderTexture(1000, 750, 24); var was2 = fc.targetTexture; fc.targetTexture = rt2; fc.Render(); fc.targetTexture = was2; RenderTexture.active = rt2; var tx = new Texture2D(1000, 750, TextureFormat.RGB24, false); tx.ReadPixels(new Rect(0, 0, 1000, 750), 0, 0); RenderTexture.active = null;
                    File.WriteAllBytes(Path.Combine(Dir, "shots", a[2] + ".png"), tx.EncodeToPNG()); UnityEngine.Object.Destroy(tx); rt2.Release(); fc.transform.SetPositionAndRotation(kp2, kr2); fc.fieldOfView = kf; fc.nearClipPlane = kn; fp.HideHead(hid); return "faceshot " + a[2];
                }
                case "need": car.Life.TestNeed(F(a, 2)); return car.Life.Status(); // level: 1 asks, 1.5 and they do it themselves
                case "feed": return "fed: " + car.Life.Feed() + "  " + car.Life.Status();
                case "menu": // what's on screen; or a key: menu left|right|up|down|pick|back, "menu page <name>"
                {
                    var gm = UnityEngine.Object.FindAnyObjectByType<GameMenu>();
                    if (gm == null) return "no menu (start with: play menu)";
                    if (a.Length > 2) gm.TestKey(a[2]);
                    return gm.Status();
                }
                case "phone": return PhoneCommands.Phone(a, car); // the driver's phone (M7e): see PhoneCommands
                case "phonebench": return PhoneBench.Check(); // every rule of the phone, and all seven drivers' trips (no Play mode, about 5 s)
                case "phonetrip": return PhoneBench.Trip(a.Length > 2 ? a[2] : "tee", a.Length > 3 ? a[3] : "kind", a.Length > 4 ? a[4] : "medium"); // <driver> [kind|cold|liar|silent] [easy|medium|hard]: one trip's messages, minute by minute
                case "playstyle": return PhoneCommands.Style(a); // [easy|medium|hard|n]
                case "driverbench": return DriverBench.Run(a.Length > 2 ? a[2] : "sedan"); // [car]: what each playable person does to a drive (7b.3, no Play mode)
                case "radiobench": return SurviveI95.Sim.RadioBench.Run(CarRadio.LoadStations(), a.Length > 2 ? (int)F(a, 2) : 100, 120f); // [drives]: two hours of every station each (M7d, no Play mode)
                case "airbench": return SurviveI95.Sim.CabinAir.Bench(); // the cabin's heat and the air conditioning (no Play mode)
                case "radiocheck": return RadioCheck.Report(); // which songs and voices may ship (M7d, no Play mode)
                case "bikebench": return BikeBench.Run(a.Length > 2 ? a[2] : "all"); // [bike|all]: how each motorcycle rides (7.5, no Play mode)
                case "biketrace": return BikeBench.Trace(a[2], F(a, 3)); // bike mph: a held key step by step
                case "feelbench": return FeelBench.Run(a.Length > 2 ? a[2] : "player"); // [car|player|cars]: how each car drives (7.3, no Play mode)
                case "statsheet": return DriveSmokeTest.Sheet(a.Length > 2 && a[2] == "tune", Path.Combine(Application.dataPath, "..", "Docs", "VEHICLES.md"));
                case "bench": DriveSmokeTest.Run(Path.Combine(Dir, "bench.txt")); return File.ReadAllText(Path.Combine(Dir, "bench.txt"));
                case "islands": return Islands();
                case "refresh": AssetDatabase.Refresh(); return "refreshing";
                case "play": SessionState.SetBool("SurviveI95.SkipMenu", a.Length < 3 || a[2] != "menu"); EditorApplication.isPlaying = true; return "entering play"; // [menu]: tests start on the road; "play menu" starts at the title, as the Play button does (7b)
                case "stop": PlayerCar.AutoDriver = null; EditorApplication.isPlaying = false; return "stopping";
                case "lanesort": TrafficSim.LaneSorting = a[2] == "on"; return "lane sorting " + a[2];
                case "phonebrake": return PhoneBrakeBench(a.Length > 2 ? F(a, 2) : 1.6f, a.Length > 3 && a[3] == "trace");
                case "incidentbench": return IncidentBench((IncidentKind)Enum.Parse(typeof(IncidentKind), a[2], true), a.Length > 3 ? (int)F(a, 3) : 20, a.Length > 4 ? (int)F(a, 4) : 60, a.Length > 5 ? (int)F(a, 5) : 1, a.Length > 6 && a[6] == "trace");
                case "chainbench": return ChainBench(a.Length > 2 ? F(a, 2) : .75f);
                case "lookbench": return LookBench(a.Length > 2 ? (int)F(a, 2) : 6);
                case "express": return car.GetComponent<TrafficManager>().Sim.ExpressSpread();
                case "expressbench": return ExpressBench(a.Length > 2 ? (int)F(a, 2) : 60, a.Length > 3 ? F(a, 3) : 600f, a.Length > 4 ? F(a, 4) : 31f);
                case "rush": return car.GetComponent<TrafficManager>().Sim.RushSpread(car.Sim.S);
                case "rushbench": return RushBench(F(a, 2), a.Length > 3 ? F(a, 3) : 600f, a.Length > 4 ? (int)F(a, 4) : 40, a.Length > 5 ? F(a, 5) : 8f);
                case "rampahead": // landscape_trailer|rollback [m ahead] [lane] [mph]: a ramp vehicle ahead at a steady speed (6.6)
                { var tsr2 = car.GetComponent<TrafficManager>().Sim; var rc = tsr2.PlaceRamp(a[2], car.Sim.S + (a.Length > 3 ? F(a, 3) : 120f), a.Length > 4 ? (int)F(a, 4) : 1, (a.Length > 5 ? F(a, 5) : 45f) / 2.237f); return rc == null ? "no such vehicle in the mix" : $"#{rc.Id} {rc.Def.id} lane {rc.Lane} lateral {rc.Lateral:F2} at {rc.Speed * 2.237f:F0} mph"; }
                case "air": { var ds2 = car.Sim; return FormattableString.Invariant($"air={ds2.Air:F2}m vz={ds2.AirSpeed:F1} pitch={ds2.AirPitch:F0} flying={ds2.Flying} landings={ds2.Landings} lastAir={ds2.LastAirTime:F2}s peak={ds2.LastAirHeight:F2}m landing={ds2.LastLanding:F1}m/s damage={ds2.Damage:F2} launches={car.GetComponent<TrafficManager>().Sim.Launches}"); }
                case "tankerfire": { var tsf = car.GetComponent<TrafficManager>().Sim; return tsf.ForceTankerFire(car.Sim.S + (a.Length > 2 ? F(a, 2) : 300f)); } // [m ahead]: a tanker burns there (6.7)
                case "firebench": return FireBench(a.Length > 2 ? (int)F(a, 2) : 60);
                case "fires": return car.GetComponent<TrafficManager>().Sim.FireSpread(car.Sim.S);
                case "roadside": { var tsr3 = car.GetComponent<TrafficManager>().Sim; return tsr3.StartRoadside((RoadsideKind)Enum.Parse(typeof(RoadsideKind), a[2], true), car.Sim.S + (a.Length > 3 ? F(a, 3) : 500f)); } // mowing|tow [m ahead]: a crew on the shoulder (6.6)
                case "crews": return car.GetComponent<TrafficManager>().Sim.RoadsideSpread(car.Sim.S);
                case "record": return SurviveI95.EditorTools.ClipRecorder.Start(a[2], a.Length > 3 ? F(a, 3) : 15f); // name [seconds]: a video clip of the game view (sound too)
                case "recording": return SurviveI95.EditorTools.ClipRecorder.State + " " + SurviveI95.EditorTools.ClipRecorder.LastFile;
                case "resolvepackages": UnityEditor.PackageManager.Client.Resolve(); return "resolving packages";
                case "mcpautostart": EditorPrefs.SetBool("MCPForUnity.AutoStartOnLoad", true); EditorPrefs.SetBool("MCPForUnity.UseHttpTransport", true); EditorUtility.RequestScriptReload(); return "MCP for Unity starts its server and connects on every editor load (reloading scripts now)";
                case "lawbench": return LawBench.Run(); // Florida's rules against scripted traffic (8.1, no Play mode)
                case "chasebench": return ChaseBench.Run(a.Length > 2 ? a[2] : ""); // chases (8.7-8.8, no Play mode)
                case "chase": // [flee | heli | view on|off | roadblock [m ahead] | spike | get]: the chase, step by step
                {
                    var road = car.GetComponent<TrafficManager>().Sim; string act = a.Length > 2 ? a[2] : "";
                    if (act == "flee") return road.FleeNow();
                    if (act == "heli") return road.BringHelicopter(true);
                    if (act == "view") { car.GetComponent<ChaseView>().ForceView = a.Length > 3 && a[3] == "on"; return "helicopter view " + (a.Length > 3 ? a[3] : "off"); }
                    if (act == "roadblock") { float from = car.Sim.S + (a.Length > 3 ? F(a, 3) : 800f); for (float at = from; at < from + 800f; at += 25f) if (road.PlaceRoadblock(at)) return $"roadblock up at s {at:F0}"; return "no room in the 800 m from there (not at ramps, bridges or road work)"; }
                    if (act == "spike") { car.Sim.Puncture(); return "tires going down"; }
                    return road.ChaseSpread();
                }
                case "policebench": return PoliceBench.Run(); // troopers and stops against the real road and traffic (8.2-8.6, no Play mode)
                case "spottedbench": return SpottedBench.Run(); // hidden troopers, plate readers, the plane, callers, the school camera (8.2, 8.4, no Play mode)
                case "spotted": // [call | plane | hide | wanted | places]: the other ways they find you (8.4)
                {
                    var eyes = car.GetComponent<TrafficManager>().Sim; string how = a.Length > 2 ? a[2] : ""; float here = car.Sim.S;
                    if (how == "call") eyes.CallIn("white sedan");
                    else if (how == "wanted") eyes.MarkWanted();
                    else if (how == "plane") { foreach (float at in eyes.AirSections) if (at > here) { eyes.LaunchPlane(at); break; } }
                    else if (how == "hide") { foreach (float at in eyes.HidingPlaces) if (at > here) return eyes.BringTrooper(PoliceState.Hiding, at, true) + $" at s {at:F0}"; }
                    var signs = car.GetComponent<SpottedView>(); return eyes.SpottedSpread() + (signs != null ? "\n  aircraft signs at s " + signs.AircraftSigns : "");
                }
                case "police": // [hiding|patrol|stopped [m ahead] | pullme | answer 1-4 | rate <per hour> | clear]: troopers and your stop
                {
                    var cops = car.GetComponent<TrafficManager>().Sim; string how = a.Length > 2 ? a[2] : "";
                    if (how == "pullme") return cops.PullPlayerOver();
                    if (how == "answer" && a.Length > 3) cops.AnswerOfficer(int.Parse(a[3]) - 1);
                    else if (how == "rate" && a.Length > 3) cops.PolicePerHour = F(a, 3);
                    else if (how == "clear") cops.ClearPolice();
                    else if (Enum.TryParse<PoliceState>(how, true, out var state) && state != PoliceState.Chase) return cops.BringTrooper(state, car.Sim.S + (a.Length > 3 ? F(a, 3) : 500f));
                    return cops.PoliceSpread();
                }
                case "law": // [clear | workers on|off|auto]: what you did and its price, and what traffic did (8.1)
                {
                    var law = car.GetComponent<TrafficManager>().Sim;
                    if (a.Length > 2 && a[2] == "clear") law.ClearPlayerOffenses();
                    if (a.Length > 3 && a[2] == "workers") law.WorkersOverride = a[3] == "on" ? true : a[3] == "off" ? false : (bool?)null;
                    return law.LawSpread();
                }
                case "zones": return car.GetComponent<TrafficManager>().Sim.ZoneSpread(car.Sim.S);
                case "zonebench": return ZoneBench(a.Length > 2 ? (int)F(a, 2) : 60, a.Length > 3 ? (int)F(a, 3) : 0, a.Length > 4 ? F(a, 4) : 300f);
                case "southcount": car.GetComponent<TrafficManager>().Sim.SetOncoming((int)F(a, 2)); return "southbound target " + a[2];
                case "oncoming": { var ts = car.GetComponent<TrafficManager>().Sim; float at = car.Sim.S; foreach (var o in ts.Cars) if (o.Wrecked && o.S > car.Sim.S - 100f) { at = o.S; break; } return ts.OncomingSpread(at); }
                case "trafficbench": return TrafficBench(F(a, 2), (int)F(a, 3), a.Length > 4 ? F(a, 4) : 31f, a.Length > 5 ? (int)F(a, 5) : 95, a.Length > 6 ? (Season)Enum.Parse(typeof(Season), a[6], true) : Season.Winter, a.Length > 7 ? F(a, 7) : 2f);
                case "rebuild": if (EditorApplication.isPlaying) return "ERROR stop first"; FloridaSliceBuilder.Build(); return "rebuilt";
                case "steerbench": // [car] [keyTap keyBuild]: keyboard steering compared across laws, without rendering
                    if (a.Length > 4) { DriveSim.KeyTap = F(a, 3); DriveSim.KeyBuild = F(a, 4); }
                    if (a.Length > 6) { DriveSim.EscSlip = F(a, 5); DriveSim.EscYaw = F(a, 6); }
                    SteerBench.Verbose = a.Length > 7;
                    return SteerBench.Run(a.Length > 2 ? a[2] : "sedan", Path.Combine(Dir, "steerbench.txt"));
                case "rebuildpart": if (EditorApplication.isPlaying) return "ERROR stop first"; return FloridaSliceBuilder.RebuildPart(a[2]); // signs | barriers: seconds, not minutes
                case "signcheck": return FloridaSliceBuilder.CheckSigns(); // sign text that sticks out past its panel; must be 0
                case "surfaces": if (EditorApplication.isPlaying) return "ERROR stop first"; return (a.Length > 2 && a[2] == "dress" ? "" : SurfaceMaps.Paint() + "; ") + SurfaceMaps.Dress(); // [dress]: draws the bump and roughness maps and puts the game's own surface on every scene material (no rebuild)
                case "gfx": return GfxCommands.Run(a, car); // what is on, or: gfx <part> on|off, gfx quality <low|medium|high>, gfx rain <0-1>, gfx fog <0-1>
                case "relight": return LookBuilder.Relight(a.Length > 2 ? a[2] : FloridaSliceBuilder.Look); // re-applies sky, sun, haze and grade from looks.json
                case "ambient": // the light that reaches shade, as the renderer has it: facing up, sideways and down
                {
                    var dirs = new[] { Vector3.up, Vector3.right, Vector3.forward, Vector3.down }; var got = new Color[4];
                    RenderSettings.ambientProbe.Evaluate(dirs, got);
                    return FormattableString.Invariant($"mode={RenderSettings.ambientMode} up={got[0]} east={got[1]} north={got[2]} down={got[3]} reflections={RenderSettings.defaultReflectionMode} x{RenderSettings.reflectionIntensity:F2} fog={RenderSettings.fogColor} density={RenderSettings.fogDensity}");
                }
                case "viewshot": // name s lat height lookS lookLat lookHeight: a camera anywhere along the road, for before-and-after pairs (edit or Play mode)
                {
                    var vr = car != null ? car.Path : (viewRoad ??= SurviveI95.World.RoutePath.Load("miami_ftl"));
                    var vc = Camera.main; var keepPos = vc.transform.position; var keepRot = vc.transform.rotation;
                    var from = vr.Point(F(a, 3), F(a, 4)) + Vector3.up * F(a, 5); var to = vr.Point(F(a, 6), F(a, 7)) + Vector3.up * F(a, 8);
                    vc.transform.SetPositionAndRotation(from, Quaternion.LookRotation(to - from));
                    var vp = Shot(a[2]);
                    vc.transform.SetPositionAndRotation(keepPos, keepRot);
                    return vp;
                }
                case "mats": // name: triangles drawn with each material under that scene object
                {
                    var mc = new System.Collections.Generic.Dictionary<string, int>();
                    foreach (var mt in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
                        if (mt.name == a[2]) foreach (var mr in mt.GetComponentsInChildren<Renderer>(true))
                            {
                                var mf = mr.GetComponent<MeshFilter>(); var mms = mr.sharedMaterials;
                                for (int mi = 0; mi < mms.Length; mi++) { string mk = mms[mi] == null ? "null" : mms[mi].name; int tri = mf != null && mf.sharedMesh != null && mi < mf.sharedMesh.subMeshCount ? (int)mf.sharedMesh.GetIndexCount(mi) / 3 : 0; mc[mk] = (mc.TryGetValue(mk, out var mn) ? mn : 0) + tri; }
                            }
                    return mc.Count == 0 ? "none" : string.Join(", ", System.Linq.Enumerable.Select(mc, kv => kv.Key + " " + kv.Value));
                }
                case "shimmer": SurviveI95.Game.HeatShimmer.Strength = a.Length > 2 ? F(a, 2) : 2.2f; return $"heat shimmer {SurviveI95.Game.HeatShimmer.Strength} px";
                case "hide": // name on|off: hide or show every scene object with that name (for before-and-after shots)
                {
                    int hn = 0; bool hon = a.Length < 4 || a[3] != "off";
                    foreach (var ht in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include)) if (ht.name == a[2]) { ht.gameObject.SetActive(!hon); hn++; }
                    return $"{(hon ? "hid" : "showed")} {hn}";
                }
                case "kids": // name: how many objects and renderers sit under each scene object with that name
                {
                    var kl = new System.Collections.Generic.List<string>();
                    foreach (var kt in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
                        if (kt.name == a[2]) kl.Add($"{kt.name}: children {kt.childCount}, renderers {kt.GetComponentsInChildren<Renderer>(true).Length}, first [{(kt.childCount > 0 ? kt.GetChild(0).name : "")}]");
                    return kl.Count == 0 ? "none" : string.Join(" | ", kl);
                }
                case "where": // name [max]: road position (s, lateral) of scene objects with that name
                {
                    var wr = car != null ? car.Path : (viewRoad ??= SurviveI95.World.RoutePath.Load("miami_ftl"));
                    int wmax = a.Length > 3 ? (int)F(a, 3) : 20; var wl = new System.Collections.Generic.List<string>();
                    foreach (var go in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude))
                    {
                        if (go.name != a[2] || wl.Count >= wmax) continue;
                        var wp = go.position; float ws = 0, wd = float.MaxValue;
                        for (float q = 0; q < wr.Length; q += 10f) { var c = wr.Center(q); float d = (c.x - wp.x) * (c.x - wp.x) + (c.z - wp.z) * (c.z - wp.z); if (d < wd) { wd = d; ws = q; } }
                        float wlat = Vector3.Dot(wp - wr.Center(ws), wr.Right(ws));
                        wl.Add($"s={ws:F0} lat={wlat:F0}");
                    }
                    return string.Join(" | ", wl);
                }
                case "sunshot": return Shot(a[2], true); // a screenshot aimed straight at the sun, to check the sky and the shadows agree
            }
            if (car == null) return "ERROR not in play mode";
            switch (a[1])
            {
                case "drive":
                    bot = new LaneBot { SpeedMph = F(a, 2), TargetLaneFromRight = a.Length > 3 ? (int)F(a, 3) : 0, Smooth = Array.IndexOf(a, "keys") < 0 }; // smooth hands unless "keys"
                    PlayerCar.AutoDriver = (p, c) => bot.Think(p, c);
                    return "driving";
                case "oldbody": PlayerCar.OldBody = a[2] == "on"; return "old body motion " + a[2];
                case "roadinput": DriveSim.RoadInput = a[2] == "on"; return "road under the tires " + a[2]; // 7.2: off = a flat sheet
                case "bodies": return car.GetComponent<TrafficManager>().BodySpread();
                case "trafficbody": // on, off (rigid), or how many times larger than life (1.7)
                    if (float.TryParse(a[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float bodyShow)) BodySprings.Show = bodyShow; else TrafficManager.BodyMotion = a[2] == "on";
                    return "traffic body motion " + a[2];
                case "blast": { var bc = car.GetComponent<BlastingCars>(); return bc == null ? "no car music here" : bc.Command(a.Length > 2 ? a[2] : "status", a.Length > 3 ? a[3] : null); } // music from passing cars
                case "roadbody": PlayerCar.RoadBody = F(a, 2); return "road shows in the body x" + a[2];
                case "road": { var dr = car.Sim; return FormattableString.Invariant($"heave={dr.RoadHeave * 100f:F2}cm pitch={dr.RoadPitch:F2} roll={dr.RoadRoll:F2} jolt={dr.RoadJolt:F1} load F={dr.FrontLoad:F2} R={dr.RearLoad:F2} thumps={dr.Thumps} under={RoadSurface.Height(car.Path, dr.S, dr.Lateral) * 1000f:F1}mm km={dr.S / 1000f:F3}"); }
                case "usecar": car.UseCar(a[2]); return "now driving " + car.Sim.Car.name;
                case "bigmap": car.Hud.MapExpanded = a[2] == "on"; return "big map " + a[2];
                case "clock": // HH:MM sets the clock for tests, off gives it back to the trip
                    if (a[2] == "off") SurviveI95.Game.DayNight.TestMinutes = null; else { var clk = a[2].Split(':'); SurviveI95.Game.DayNight.TestMinutes = int.Parse(clk[0]) * 60 + int.Parse(clk[1]); }
                    return "clock " + a[2];
                case "wreckahead": { TrafficCar best = null; foreach (var o in car.GetComponent<TrafficManager>().Sim.Cars) if (a.Length > 3 ? o.Id == (int)F(a, 3) : o.S > car.Sim.S && (best == null || o.S < best.S)) best = o; /* a third word picks the vehicle by id */ if (best == null) return "no car ahead"; car.GetComponent<TrafficManager>().Sim.ForceWreck(best, F(a, 2)); return $"wrecked {best.Def.id} {best.S - car.Sim.S:F0} m ahead"; }
                case "swishes": { var pb = car.GetComponent<SurviveI95.Game.PassBy>(); return pb == null ? "no pass-by" : "swishes " + pb.Swishes; }
                case "nightlamps": { int tails = 0, lows = 0, cars = 0; foreach (var tf in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include)) { if (tf.name == "Tail" && tf.gameObject.activeInHierarchy) tails++; if (tf.name == "Low" && tf.gameObject.activeInHierarchy) lows++; if (tf.name == "Brake") cars++; } return $"traffic cars {cars}, tail lamps lit {tails}, headlights lit {lows}, player lights {car.LightsOn}"; }
                case "daynight": { var dn = UnityEngine.Object.FindAnyObjectByType<SurviveI95.Game.DayNight>(); return dn == null ? "no day-night" : dn.Status(); }
                case "scratchbench": return SurviveI95.Sim.ScratchCard.Bench(); // what the tickets pay (no Play mode)
                case "scratch": { var sv = car.Shop.Scratch; if (a.Length > 3 && a[2] == "give") sv.Add(SurviveI95.Sim.StoreVisit.IndexOf(a[3])); else if (a.Length > 2 && a[2] == "take") sv.Take(); else if (a.Length > 4 && a[2] == "rub") sv.Move(new Vector2(F(a, 3), F(a, 4))); else if (a.Length > 2 && a[2] == "close") sv.Close(); return sv.Status(); } // give <id>|take|rub <x> <y>|close
                case "door": if (car.Door == null) return "no door"; if (a.Length > 2) car.Door.Open = F(a, 2); return car.Door.Status(); // [0-1]: how far the driver's door is open
                case "getout": WalkBody.TestAt = a[2] == "off" ? -1f : F(a, 2); return "held at " + WalkBody.TestAt; // 0-1|off: getting out of the car, held there for a look
                case "twitch": { var tw = new System.Text.StringBuilder("route " + car.Path.Twitch()); foreach (var jt in car.Path.Junctions) if (jt.road != null) tw.Append("\nramp " + jt.road.Twitch()); foreach (var st1 in car.Path.Sites) if (st1.IsStation) tw.Append("\n" + st1.Row.id + " (deg per half meter / change of it): " + new SurviveI95.Sim.StationCrowd(st1, SurviveI95.Data.GameData.LoadVehicles(), 3).Turns()); return tw.ToString(); } // how smoothly the road and the lots turn a car
                case "care": return car.Trouble.Test(a); // the engine, tank and tires: [set <coolant|oil|wear|temp> <v> | pour <fuel> <gal> | nail [s] | pick <n> | ok | again] (9.5)
                case "carebench": return SurviveI95.Sim.CarCare.Bench(); // no Play mode
                case "wild": { var wl = car.Shop.Wild; if (a.Length > 4 && a[2] == "shot") { var wt = wl.First(a[3]); if (wt == null) return "none here: " + wl.Test(a); float wz = wt.localScale.x; var wm = car.BodySpace.inverse; Vector3 WE(Vector3 p) => wm.MultiplyPoint3x4(wt.TransformPoint(p)) - car.Eye; float wa = (a.Length > 5 ? F(a, 5) : 50f) * Mathf.Deg2Rad, wr = a.Length > 6 ? F(a, 6) : 1.3f; return CabinProbe.Shot(car, a[4], WE(new Vector3(Mathf.Sin(wa) * wr, .45f * wr, Mathf.Cos(wa) * wr)), WE(new Vector3(0f, .14f, 0f)), 42f); } return wl.Test(a); } // animals: [all|cat|iguana|ibis|gator|panther|none|trust|forget] | shot <kind> <name> [angle] [m]
                case "scuffle": return car.Shop.Trouble.Test(a.Length > 2 ? a[2] : ""); // start|fists|beggar|e: a fight in the store, or somebody by the door
                case "walkcheck": return WalkCheck.Run(car); // every station: can you reach everything, and can you get inside anything (writes shots/walk_<id>.png)
                case "walkmap": { var wm = car.Shop.Here; var wt = new System.Text.StringBuilder(); for (float v = 13f; v > -3f; v -= .25f) { wt.Append(v.ToString("00.0")).Append(" "); for (float u = -7f; u <= 7f; u += .25f) wt.Append(OnFoot.Solid(wm, wm.Store.DoorS + u, wm.Store.FrontLat + v, OnFoot.Radius) ? "#" : "."); wt.Append("\n"); } return wt.ToString(); } // the store floor you are at, u -7 to 7
                case "footview": WalkBody.Behind = a[2] != "eyes"; return "on foot: " + (WalkBody.Behind ? "over the shoulder" : "through their eyes"); // behind|eyes
                case "storesound": { var ss = UnityEngine.Object.FindAnyObjectByType<StoreSound>(); if (a.Length > 2) StoreSound.Music = a[2] != "off"; return ss != null ? ss.Status() : "not playing"; } // [on|off] the tune in the store
                case "errand": return car.Trip.TestTask(a.Length > 2 ? a[2] : ""); // [id]: asked for now (Data/errands.json, one of this driver's)
                case "trip": if (a.Length > 2 && a[2] == "begin") car.Trip.Begin(); return car.Trip.Status(); // [begin]: the first trip, from the start
                case "body": return FormattableString.Invariant($"roll={car.BodyRoll:F2} pitch={car.BodyPitch:F2} latG={car.Sim.LateralAccel / 9.81f:F2} longG={car.Sim.LongAccel / 9.81f:F2} shift={car.Sim.LoadShift * 100f:F0}% mph={car.Sim.Speed * DriveSim.MetersPerSecondToMph:F0}");
                case "fakewheel": return TestWheel.Command(a); // add | remove | set steer gas brake [buttons]
                case "wheelstatus": return SurviveI95.Game.Wheel.Status();
                case "wheelsetup": SurviveI95.Game.Wheel.Begin(); return "wheel setup started";
                case "edge": // mph offset: drives that far right of the lane edge (0.4 rumble strip, 5 grass)
                    bot = new LaneBot { SpeedMph = F(a, 2), EdgeOffset = F(a, 3) };
                    PlayerCar.AutoDriver = (p, c) => bot.Think(p, c);
                    return "edge driving";
                case "hold":
                    float hs = F(a, 2), hm = F(a, 3);
                    PlayerCar.AutoDriver = (p, c) => new DriveInput { Steer = hs, Throttle = c.Speed * DriveSim.MetersPerSecondToMph < hm ? 1f : 0f };
                    return "holding steering";
                case "reverse": PlayerCar.AutoDriver = (p, c) => new DriveInput { Brake = c.HeldStill ? 0f : 1f }; return "reversing"; // stops first, lets go, presses again
                case "park": PlayerCar.AutoDriver = (p, c) => new DriveInput(); return "no input";
                case "lever": car.LeverOverride = a[2] == "auto" ? (char?)null : a[2][0]; return "lever to " + a[2];
                case "teleport": car.Place(F(a, 2)); car.Sim.Lateral = car.Path.HalfWidth(F(a, 2)) + F(a, 3); return "teleported";
                case "aim":
                    foreach (var o in car.Path.Obstacles)
                        if (o.kind == a[2] && o.s > 3000f) { car.Place(o.s - 130f); car.Sim.Lateral = o.lat + (a.Length > 3 ? F(a, 3) : 0f); return $"aimed at {o.kind} s={o.s:F0}"; }
                    return "ERROR none found";
                case "launch": car.Place(F(a, 2)); car.Sim.Lateral = car.Path.HalfWidth(F(a, 2)) + F(a, 3); car.Sim.Speed = F(a, 4) / DriveSim.MetersPerSecondToMph; car.Sim.Theta = F(a, 5) * Mathf.Deg2Rad; return "launched";
                case "launchat":
                    foreach (var o in car.Path.Obstacles)
                        if (o.kind == a[2] && o.s > 3000f && o.halfS > -1f) { car.Place(o.s - o.halfS - 25f); car.Sim.Lateral = o.lat + F(a, 3); car.Sim.Speed = F(a, 4) / DriveSim.MetersPerSecondToMph; return "launched at " + o.kind; }
                    return "ERROR none found";
                case "repair": car.Sim.Reset(car.Path, car.Sim.S); return "repaired";
                case "setdamage": car.Sim.Damage = F(a, 2); return "damage set";
                case "setcrush": car.Sim.FrontCrush = F(a, 2); return "front pushed in " + a[2] + " m"; // 7.4b: each body's crumple zone
                case "frontview": car.FrontView = a[2] == "on"; return "front view " + a[2];
                case "topview": car.TopView = F(a, 2); return "top view";
                case "findwall": for (float q = F(a, 2); q < car.Path.Length; q += 50f) if (car.Path.HasSoundWall(q) && car.Path.HasSoundWall(q + 300f)) { car.Place(q); car.Sim.Speed = 25f; return "wall at " + q; } return "ERROR no wall";
                case "takeexit":
                    var j = car.Path.Junctions[(int)F(a, 2)];
                    car.Place(j.divergeS - 260f);
                    car.Sim.Speed = 27f;
                    bot = new LaneBot { SpeedMph = F(a, 3), TargetLaneFromRight = 0, ExitAtS = j.divergeS - 120f };
                    PlayerCar.AutoDriver = (p, c) => bot.Think(p, c);
                    return $"exit {a[2]} at s={j.divergeS:F0} merge {j.mergeS:F0} length {j.road.Length:F0} of {car.Path.Junctions.Count}";
                case "route": return car.Hud.MapStatus(); // what the map's blue line covers, how far is left and when you'd arrive
                case "release": PlayerCar.AutoDriver = null; return "released";
                case "cockpit": car.SetCockpit(a[2] == "on"); return "cockpit " + a[2];
                case "orbit": car.TestOrbit(F(a, 2), F(a, 3)); return "orbit set; now " + car.OrbitYaw.ToString("F0"); // yaw pitch: swings the chase camera as the mouse would
                case "planes": { var at = UnityEngine.Object.FindAnyObjectByType<SurviveI95.Game.AirTraffic>(); return at == null ? "no air traffic" : $"{at.Count} planes: {at.Describe()}"; }
                case "planeshot": // name: from the player's car (1.5 m up), aimed at the nearest plane
                {
                    var at = UnityEngine.Object.FindAnyObjectByType<SurviveI95.Game.AirTraffic>(); var pl = at != null ? at.Nearest(car.transform.position) : null;
                    if (pl == null) return "ERROR no plane";
                    var pc = Camera.main; var kp = pc.transform.position; var kr = pc.transform.rotation;
                    var eye = car.transform.position + Vector3.up * 1.5f;
                    pc.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(pl.position - eye));
                    var ps = Shot(a[2]); pc.transform.SetPositionAndRotation(kp, kr);
                    return ps + $" plane at {(pl.position - eye).magnitude:F0} m, {pl.position.y:F0} m up";
                }
                case "trains": { var tr = UnityEngine.Object.FindAnyObjectByType<SurviveI95.Game.Trains>(); return tr == null ? "no trains (no rail data)" : $"{tr.Count} trains: {tr.Describe()}"; }
                case "trainshot": // name: from the player's car, aimed at the first train's locomotive
                {
                    var tr = UnityEngine.Object.FindAnyObjectByType<SurviveI95.Game.Trains>(); var lo = tr != null ? tr.First : null;
                    if (lo == null) return "ERROR no train";
                    var tc = Camera.main; var tk = tc.transform.position; var tkr = tc.transform.rotation;
                    var teye = car.transform.position + Vector3.up * 1.5f;
                    tc.transform.SetPositionAndRotation(teye, Quaternion.LookRotation(lo.position + Vector3.up * 2f - teye));
                    var tsp = Shot(a[2]); tc.transform.SetPositionAndRotation(tk, tkr);
                    return tsp + $" train at {(lo.position - teye).magnitude:F0} m";
                }
                case "audio": // the sound mix right now
                {
                    var ga = car.GetComponent<SurviveI95.Game.GameAudio>(); if (ga == null) return "no audio";
                    var parts = new System.Collections.Generic.List<string> { $"rpm={ga.Rpm:F0} gear={ga.Gear}" };
                    foreach (var src in car.GetComponentsInChildren<AudioSource>()) if (src.isPlaying && src.volume > .005f) parts.Add($"{src.clip.name}:{src.volume:F2}@{src.pitch:F2}");
                    int voices = 0; foreach (var src in UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Exclude)) if (src.gameObject.name == "TrafficVoice" && src.volume > .01f) voices++;
                    return string.Join(" ", parts) + $" trafficVoices={voices / 2}";
                }
                case "audiorec": // name seconds: records what the player hears to .livebridge/shots/name.wav
                {
                    var ap = Path.Combine(Dir, "shots", a[2] + ".wav"); SurviveI95.Game.AudioRecorder.Start(ap, F(a, 3)); return "recording " + ap;
                }
                case "orbitnow": return "orbit yaw " + car.OrbitYaw.ToString("F1");
                case "look": car.ScriptedLook = new Vector2(F(a, 2), F(a, 3)); return "looking";
                case "place": car.Place(F(a, 2)); return "placed";
                case "status":
                    var s = car.Sim;
                    string r = FormattableString.Invariant($"mph={s.Speed * DriveSim.MetersPerSecondToMph:F1} km={s.S / 1000f:F2} lateral={s.Lateral:F2} heading={s.Theta * Mathf.Rad2Deg:F1} steer={s.Steer:F2} offroad={s.OffRoad} rumble={s.OnRumble} half={(s.Current ?? car.Path).HalfWidth(s.S):F2} wall={s.HitWall} slowestFrameMs={slowest * 1000f:F0} cockpit={car.Cockpit} gear={s.Gear} onRamp={s.Current != null} rampS={(s.Current != null ? s.S : 0f):F0} roadY={(s.Current ?? car.Path).Center(s.S).y:F1} damage={s.Damage * 100f:F0} crush={s.FrontCrush:F2} disabled={s.Disabled} impacts={s.ImpactCount} lastHit={s.LastHitKind}@{s.LastImpact * DriveSim.MetersPerSecondToMph:F0}mph slide={s.Sliding} latG={s.LateralAccel / 9.81f:F2} slipDeg={s.Beta * Mathf.Rad2Deg:F1}");
                    slowest = 0;
                    return r;
                case "fps":
                    float fpsDt = Time.realtimeSinceStartup - fpsTime; int fpsN = Time.frameCount - fpsFrames;
                    fpsTime = Time.realtimeSinceStartup; fpsFrames = Time.frameCount;
                    return $"fps={fpsN / Mathf.Max(.001f, fpsDt):F1} frames={fpsN} seconds={fpsDt:F1}";
                case "shot": return Shot(a[2]);
                case "traffic": return TrafficStatus(car);
                case "trafficcount": { var tsc = car.GetComponent<TrafficManager>().Sim; tsc.BaseTarget = 0; tsc.Target = (int)F(a, 2); tsc.OncomingTarget = Mathf.RoundToInt(tsc.Target * .85f); return "traffic target " + a[2] + " (the clock no longer sets it; rushlevel brings it back)"; }
                case "rushlevel": { var tsr = car.GetComponent<TrafficManager>(); tsr.Sim.BaseTarget = tsr.carCount; tsr.Sim.LevelOverride = F(a, 2); return "traffic level " + a[2] + (F(a, 2) <= 0f ? " (from the clock)" : " times midday"); }
                case "batchdistance": car.GetComponent<TrafficManager>().batchDistance = F(a, 2); return "batch beyond " + a[2] + " m";
                case "drawfar": car.GetComponent<TrafficManager>().drawFar = a[2] == "on"; return "draw far " + a[2];
                case "trafficlooks": return car.GetComponent<TrafficManager>().LooksReport();
                case "fardrawn": { var tmf = car.GetComponent<TrafficManager>(); return FormattableString.Invariant($"distant cars drawn in batches: {tmf.FarDrawn} in {tmf.FarCalls} draws, {tmf.FarTris / 1000} k triangles, sim {tmf.SimMs:F2} ms a step, placing {tmf.ViewMs:F2} ms a frame, physics steps per second {1f / Time.fixedDeltaTime:F0}, shadows to {tmf.ShadowReach:F0} m"); }
                case "tailgate": // seconds lane: rides the bumper of whatever is ahead at that many seconds of gap, braking a quarter second late, as a person would
                {
                    var tm = car.GetComponent<TrafficManager>();
                    float headway = F(a, 2);
                    bot = new LaneBot { SpeedMph = 85f, TargetLaneFromRight = (int)F(a, 3) };
                    var seen = new System.Collections.Generic.Queue<float>();
                    PlayerCar.AutoDriver = (p, c) =>
                    {
                        var input = bot.Think(p, c);
                        float gap = float.MaxValue, lead = 0f;
                        foreach (var o in tm.Sim.Cars)
                        {
                            float d = o.S - c.S - o.Length / 2f - DriveSim.CarHalfLength;
                            if (d > -3f && d < gap && Mathf.Abs(o.Lateral - c.Lateral) < (o.Width / 2f + 1.1f)) { gap = d; lead = o.Speed; }
                        }
                        // What the driver sees is a quarter second old (15 steps at 60 Hz).
                        seen.Enqueue(gap < 200f ? lead : -1f); float leadSeen = seen.Count > 15 ? seen.Dequeue() : lead;
                        if (gap > 200f || leadSeen < 0f) return input;
                        float want = leadSeen + (gap - headway * c.Speed) * .6f;
                        input.Throttle = want > c.Speed + .3f ? Mathf.Clamp01((want - c.Speed) * .4f) : 0f;
                        input.Brake = want < c.Speed - .3f ? Mathf.Clamp01((c.Speed - want) * .35f) : 0f;
                        return input;
                    };
                    return "tailgating at " + headway + " s";
                }
                case "phones": return car.GetComponent<TrafficManager>().Sim.PhoneSpread();
                case "phoneahead": // [seconds] [max distance]: puts the nearest car ahead on the phone (6.1)
                {
                    var ts = car.GetComponent<TrafficManager>().Sim; TrafficCar best = null;
                    float within = a.Length > 3 ? F(a, 3) : 150f;
                    foreach (var o in ts.Cars) if (!o.Wrecked && o.Def.category != "motorcycle" && o.S > car.Sim.S + 8f && o.S < car.Sim.S + within && (best == null || o.S < best.S)) best = o;
                    if (best == null) return "no car ahead";
                    ts.ForcePhone(best, a.Length > 2 ? F(a, 2) : 60f);
                    return $"car {best.Id} {best.Def.id} lane {best.Lane} {best.S - car.Sim.S:F0} m ahead is on the phone";
                }
                case "phonecar": // id: what that driver is doing right now
                {
                    var ts = car.GetComponent<TrafficManager>().Sim;
                    foreach (var o in ts.Cars)
                        if (o.Id == (int)F(a, 2)) return FormattableString.Invariant($"onPhone={o.OnPhone} left={o.PhoneLeft:F1} eyesDown={o.EyesDown} offLane={o.Lateral - ts.LaneCenter(o.S, o.Lane):F2} mph={o.Speed * DriveSim.MetersPerSecondToMph:F1} desiredMph={o.Desired * DriveSim.MetersPerSecondToMph:F1} lane={o.Lane} gap={o.S - car.Sim.S:F0} accel={o.Accel:F2} wrecked={o.Wrecked} pullingOver={o.PullingOver} cause={o.Cause} rubberneck={o.Rubberneck:F2}");
                    return "no such car";
                }
                // Crashes between other drivers (6.2)
                case "crashes": { var ts = car.GetComponent<TrafficManager>().Sim; return ts.CrashSpread() + " | last: " + ts.LastIncident + (ts.CrashLog.Count > 0 ? " | unprovoked: " + string.Join(" ; ", ts.CrashLog) : ""); }
                case "incident": // kind [distance ahead m]: sets one off now (rearend, sideswipe, runoff, debris, gator, spill)
                {
                    var ts = car.GetComponent<TrafficManager>().Sim;
                    var kind = (IncidentKind)Enum.Parse(typeof(IncidentKind), a[2], true);
                    return ts.StartIncident(kind, car.Sim.S, a.Length > 3 ? F(a, 3) : 250f);
                }
                case "dropobject": // kind distance lane: puts an object in the road (tread, tire, ladder, mattress, plywood, box, crate, gator)
                {
                    var ts = car.GetComponent<TrafficManager>().Sim;
                    var o = ts.PlaceObject((RoadObjectKind)Enum.Parse(typeof(RoadObjectKind), a[2], true), car.Sim.S + F(a, 3), a.Length > 4 ? (int)F(a, 4) : 1);
                    return $"{o.Kind} at {o.S - car.Sim.S:F0} m, lateral {o.Lateral:F1}";
                }
                case "objects": { var ts = car.GetComponent<TrafficManager>().Sim; var sb = new System.Text.StringBuilder(); foreach (var o in ts.RoadObjects) sb.Append(FormattableString.Invariant($"[{o.Kind} d={o.S - car.Sim.S:F0} lat={o.Lateral:F1} {(o.Walking ? "walking" : "")}] ")); return sb.Length == 0 ? "none" : sb.ToString(); }
                case "objview": // where each road object is drawn, against the road point it should be at
                {
                    var ts = car.GetComponent<TrafficManager>().Sim; var sb = new System.Text.StringBuilder();
                    foreach (var o in ts.RoadObjects) sb.Append($"[{o.Kind} view={(o.View is GameObject g ? g.transform.position + (g.activeInHierarchy ? " on" : " off") : "none")} road={car.Path.Point(o.S, o.Lateral)}] ");
                    return sb.Length == 0 ? "none" : sb.ToString();
                }
                case "incidentrate": { var ts = car.GetComponent<TrafficManager>().Sim; ts.IncidentsPerHour = F(a, 2); return "incidents per hour " + ts.IncidentsPerHour; }
                case "wrecks": // the wrecks and stopped cars near the player, with their causes
                {
                    var ts = car.GetComponent<TrafficManager>().Sim; var sb = new System.Text.StringBuilder();
                    foreach (var o in ts.Cars) if ((o.Wrecked || o.PullingOver || o.Incident != 0) && Mathf.Abs(o.S - car.Sim.S) < 1300f) sb.Append(FormattableString.Invariant($"[#{o.Id} {o.Def.id} d={o.S - car.Sim.S:F0} lat={o.Lateral:F1} {(o.Wrecked ? "wrecked" : o.PullingOver ? "pulling over" : "")} {o.Speed * 2.237f:F0}mph cause={o.Cause} inc={o.Incident}] "));
                    return sb.Length == 0 ? "none" : sb.ToString();
                }
                case "tailstats": { var ts = car.GetComponent<TrafficManager>().Sim; return $"runOvers={ts.RunOvers} maxRidden={ts.MaxRidden:F1}s backSeen={ts.BackPlayerSeen} ridden={ts.RiddenSeen} taps={ts.TailTapsGiven} brakeChecks={ts.TailBrakeChecks} slowdowns={ts.TailSlowdowns} yields={ts.Yields} crashes={ts.CrashesWithPlayer} pullovers={ts.PullOvers} | {ts.LastHit}"; }
                case "cruise": // mph lane: stays in lane and brakes for traffic, like a careful driver
                {
                    var tm = car.GetComponent<TrafficManager>();
                    float want = F(a, 2);
                    bot = new LaneBot { SpeedMph = want, TargetLaneFromRight = (int)F(a, 3) };
                    PlayerCar.AutoDriver = (p, c) =>
                    {
                        var input = bot.Think(p, c);
                        float gap = float.MaxValue, lead = 0f;
                        foreach (var o in tm.Sim.Cars)
                        {
                            float d = o.S - c.S - o.Length / 2f - DriveSim.CarHalfLength;
                            if (d > -3f && d < gap && Mathf.Abs(o.Lateral - c.Lateral) < (o.Width / 2f + 1.3f)) { gap = d; lead = o.Speed; }
                        }
                        float safe = 8f + c.Speed * 1.4f + Mathf.Max(0f, c.Speed - lead) * 2.2f;
                        if (gap < safe) { input.Throttle = 0f; input.Brake = gap < safe * .7f ? 1f : .35f; }
                        return input;
                    };
                    return "cruising";
                }
                case "cars": return TrafficNear(car);
                case "lineup":
                {
                    var ts = car.GetComponent<TrafficManager>().Sim; ts.Target = 0; ts.Clear();
                    PlayerCar.AutoDriver = (p, c) => new DriveInput();
                    var all = SurviveI95.Data.GameData.LoadVehicles().vehicles;
                    int from = (int)F(a, 2), n = 0; float z = 16f;
                    for (int i = from; i < all.Count && n < (int)F(a, 3); i++, n++)
                    {
                        int lane = n % 3; var c = ts.Create(all[i], DriverKind.Normal, car.Sim.S + z + all[i].lengthM / 2f, lane, 0f);
                        c.Desired = 0.01f; c.HoldDesired = true; if (lane == 2) z += 26f;
                    }
                    return "lineup " + n;
                }
                case "trafficclear": { var ts = car.GetComponent<TrafficManager>().Sim; ts.Target = 0; ts.ForgetRegulars(); ts.Clear(); return "traffic cleared"; }
                case "regulars": return Regulars(car);
                case "speeds": // the posted limit here, and how far over it drivers are going
                {
                    var ts = car.GetComponent<TrafficManager>().Sim;
                    float lim = car.Path.LimitMph(car.Sim.S), sum = 0f; int n = 0;
                    foreach (var c in ts.Cars) if (Mathf.Abs(c.S - car.Sim.S) < 400f && c.Kind != DriverKind.Truck) { sum += c.Speed * DriveSim.MetersPerSecondToMph - car.Path.LimitMph(c.S); n++; }
                    // Measured the way road studies do: actual speed over the limit, every car but trucks.
                    var over = new System.Collections.Generic.List<float>();
                    float wantOver = 0f; int held = 0, inWindow = 0;
                    foreach (var c in ts.Cars) if (c.Kind != DriverKind.Truck && c.Speed > 4f)
                    {
                        over.Add(c.Speed * DriveSim.MetersPerSecondToMph - car.Path.LimitMph(c.S));
                        wantOver += c.Desired * DriveSim.MetersPerSecondToMph - car.Path.LimitMph(c.S);
                        if (c.Speed < c.Desired - 1.3f) held++;
                    }
                    wantOver /= Mathf.Max(1, over.Count);
                    string diag = FormattableString.Invariant($" wantOver={wantOver:F1} heldBack={100 * held / Mathf.Max(1, over.Count)}%");
                    over.Sort();
                    float P(float q) => over.Count == 0 ? 0f : over[Mathf.Clamp((int)(q * over.Count), 0, over.Count - 1)];
                    float mean = 0f; foreach (var o in over) mean += o; mean /= Mathf.Max(1, over.Count);
                    return FormattableString.Invariant($"limit={lim:F0} nearCars={n} nearAvgOver={(n > 0 ? sum / n : 0f):F1} | all: n={over.Count} meanOver={mean:F1} p50={P(.5f):F1} p85={P(.85f):F1} p99={P(.99f):F1}{diag} | habits: {ts.SpeedSpread()}");
                }
                case "lanes": { var ts = car.GetComponent<TrafficManager>().Sim; ts.SampleLanes(); return ts.LaneSpeeds(); }
                case "validate": SurviveI95.EditorTools.DataValidator.Validate(); return "validated (see console)";
                case "profiles": { var ts = car.GetComponent<TrafficManager>().Sim; return $"races={ts.Races} " + ts.ProfileSpread(); }
                case "season": { var ts = car.GetComponent<TrafficManager>().Sim; ts.Season = (Season)Enum.Parse(typeof(Season), a[2], true); ts.Clear(); return "season " + ts.Season; }
                case "plates": return car.GetComponent<TrafficManager>().Sim.PlateSpread();
                case "yields": { var ts = car.GetComponent<TrafficManager>().Sim; return $"yields={ts.Yields} refusals={ts.YieldRefusals} grudges={ts.Grudges} shrugs={ts.Shrugs}"; }
                case "signal": car.TestSignal((int)F(a, 2)); return "signal " + a[2];
                case "highbeams": car.TestHighBeams = a[2] == "on"; return "high beams " + a[2];
                case "kbsteer": // dir mph: keyboard steering held in one direction, throttle holding mph
                {
                    int kd = (int)F(a, 2); float km = F(a, 3);
                    PlayerCar.AutoDriver = (p, c) => new DriveInput { Steer = car.KeyboardSteer(kd, false), Throttle = c.Speed * DriveSim.MetersPerSecondToMph < km ? 1f : 0f };
                    return "keyboard steering " + kd;
                }
                case "kbswerve": // mph secondsRight secondsLeft: a timed dodge on the keys, then hands off. Read the result with swerveresult
                {
                    float sm = F(a, 2), tr = F(a, 3), tl = F(a, 4), st = 0f, startLat = car.Sim.Lateral; swerve = "running";
                    float pg = 0f, ps = 0f, pt = 0f;
                    PlayerCar.AutoDriver = (p, c) =>
                    {
                        st += Time.fixedDeltaTime;
                        int kd2 = st < tr ? 1 : st < tr + tl ? -1 : 0;
                        pg = Mathf.Max(pg, Mathf.Abs(c.LateralAccel) / 9.81f); ps = Mathf.Max(ps, Mathf.Abs(c.Beta) * Mathf.Rad2Deg); pt = Mathf.Max(pt, Mathf.Abs(c.Theta) * Mathf.Rad2Deg);
                        if (st > tr + tl + 2f && swerve == "running")
                            swerve = FormattableString.Invariant($"moved={c.Lateral - startLat:F1}m peakG={pg:F2} peakSlip={ps:F0}deg peakHeading={pt:F0}deg endHeading={c.Theta * Mathf.Rad2Deg:F1}deg mph={c.Speed * DriveSim.MetersPerSecondToMph:F0} offroad={c.OffRoad} wall={c.HitWall}");
                        return new DriveInput { Steer = car.KeyboardSteer(kd2, false), Throttle = c.Speed * DriveSim.MetersPerSecondToMph < sm ? 1f : 0f };
                    };
                    return "swerving";
                }
                case "kbdodge": // mph [switch m] [lead s]: a lane change to the right on the keys as the steering bench drives it (over until
                                // switch m across, back until the car will point straight, hands off), then holds the speed. Result: swerveresult
                {
                    float dm = F(a, 2), sw = a.Length > 3 ? F(a, 3) : 1.2f, ld = a.Length > 4 ? F(a, 4) : .15f, startLat = car.Sim.Lateral, dt2 = 0f, pg = 0f, pt = 0f;
                    int ph = 0; swerve = "running";
                    PlayerCar.AutoDriver = (p, c) =>
                    {
                        float moved = c.Lateral - startLat;
                        if (ph == 0 && moved >= sw) ph = 1;
                        else if (ph == 1 && c.Theta + c.YawRate * ld <= 0f) ph = 2;
                        if (ph == 2) dt2 += Time.fixedDeltaTime;
                        pg = Mathf.Max(pg, Mathf.Abs(c.LateralAccel) / 9.81f); pt = Mathf.Max(pt, Mathf.Abs(c.Theta) * Mathf.Rad2Deg);
                        if (dt2 > 2f && swerve == "running")
                            swerve = FormattableString.Invariant($"moved={moved:F1}m peakG={pg:F2} peakHeading={pt:F0}deg endHeading={c.Theta * Mathf.Rad2Deg:F1}deg mph={c.Speed * DriveSim.MetersPerSecondToMph:F0} offroad={c.OffRoad} wall={c.HitWall}");
                        int kd = ph == 0 ? 1 : ph == 1 ? -1 : 0;
                        return new DriveInput { Steer = car.KeyboardSteer(kd, false), Throttle = c.Speed * DriveSim.MetersPerSecondToMph < dm ? 1f : 0f };
                    };
                    return "dodging";
                }
                case "swerveresult": return swerve;
                case "lamps": return car.LampState;
                case "screen": { string sp = Path.Combine(Dir, "shots", a[2] + ".png"); if (File.Exists(sp)) File.Delete(sp); ScreenCapture.CaptureScreenshot(sp, a.Length > 3 ? (int)F(a, 3) : 1); return sp + " (game view, with the HUD; written at the end of the frame)"; }
                case "notice": car.GetComponent<TrafficManager>().Show(string.Join(" ", a, 2, a.Length - 2)); return "notice shown";
                case "card": { var cp = string.Join(" ", a, 2, a.Length - 2).Split('|'); car.Hud.ShowCard(cp[0], cp.Length > 1 ? cp[1] : "", cp.Length > 2 ? cp[2] : "", 30f); return "card"; } // top|BIG|small, held 30 s for screenshots
                case "hudcorner": car.Hud.SetCorner((int)F(a, 2)); return "hud corner " + a[2];
                case "flashtest": car.ScrollCruise(0); return "ok";
                case "blink": CarLamps.BlinkTest = a[2] == "auto" ? (bool?)null : a[2] == "on"; return "blink " + a[2];
                case "brakelights": car.TestBrakeLights = a[2] == "auto" ? (bool?)null : a[2] == "on"; return "brake lights " + a[2];
                case "hazards": car.TestHazards(a[2] == "on"); return "hazards " + a[2];
                case "carparts": // the player model's parts in car space (x right, y up, z forward), with materials, to find lamps and glass
                {
                    var sbp = new System.Text.StringBuilder();
                    foreach (var pr in car.BodyRoot.GetComponentsInChildren<MeshRenderer>())
                    {
                        var pb = pr.bounds; var pc = car.transform.InverseTransformPoint(pb.center);
                        var pm = pr.sharedMaterial; string col = "";
                        if (pm != null) foreach (var prop in new[] { "baseColorFactor", "_BaseColor", "_Color" }) if (pm.HasProperty(prop)) { var cc = pm.GetColor(prop); col = FormattableString.Invariant($"col({cc.r:F2},{cc.g:F2},{cc.b:F2},{cc.a:F2}) "); break; }
                        if (pm != null && pm.HasProperty("emissiveFactor")) { var ec = pm.GetColor("emissiveFactor"); col += FormattableString.Invariant($"emit({ec.r:F2},{ec.g:F2},{ec.b:F2}) "); }
                        sbp.AppendLine(FormattableString.Invariant($"{pr.name} | {string.Join(",", Array.ConvertAll(pr.sharedMaterials, x => x ? x.name : "null"))} | {col}{(pm ? pm.shader.name : "")} | c({pc.x:F2},{pc.y:F2},{pc.z:F2}) s({pb.size.x:F2},{pb.size.y:F2},{pb.size.z:F2})"));
                    }
                    File.WriteAllText(Path.Combine(Dir, "carparts.txt"), sbp.ToString());
                    return "written carparts.txt";
                }
                case "person": // carId years skill: who's driving that car, for tests
                {
                    var c = car.GetComponent<TrafficManager>().Sim.Cars.Find(o => o.Id == (int)F(a, 2));
                    if (c == null) return "ERROR no car";
                    c.AgeYears = (int)F(a, 3); c.Skill = F(a, 4);
                    c.Traits = new DriverTraits { Aggression = c.Traits.Aggression, Attention = Mathf.Min(c.Traits.Attention, c.Skill + .1f), LaneDiscipline = c.Traits.LaneDiscipline };
                    return $"#{c.Id} now {c.AgeYears}y skill {c.Skill:F2}";
                }
                case "forcerace": // carId: this driver always takes up a challenge
                {
                    var c = car.GetComponent<TrafficManager>().Sim.Cars.Find(o => o.Id == (int)F(a, 2));
                    if (c == null) return "ERROR no car";
                    var p = c.Profile;
                    c.Profile = new SurviveI95.Data.DriverProfile { id = p.id + "_test", name = p.name, habit = p.habit, aggression = p.aggression, temper = p.temper, discipline = p.discipline, attention = p.attention, rager = p.rager, racer = 1f, brakeTaps = p.brakeTaps };
                    c.HoldDesired = false; // a test-spawned car holds its speed; a racer has to be free to chase
                    return "racer set";
                }
                case "tempers": { var n = car.GetComponent<TrafficManager>().Sim.TemperCounts(); return $"shrug={n[0]} honk={n[1]} follow={n[2]} yell={n[3]} ram={n[4]}"; }
                case "temper": { var c = car.GetComponent<TrafficManager>().Sim.Cars.Find(o => o.Id == (int)F(a, 2)); if (c == null) return "ERROR no car"; c.Temper = (int)F(a, 3); return "temper " + c.Temper; }
                case "wheel": car.ScrollCruise((int)F(a, 2)); return car.CruiseStatus;
                case "cruisebot": // lane: the test bot steers, the player's own cruise control works the pedals
                {
                    bot = new LaneBot { SpeedMph = 0f, TargetLaneFromRight = (int)F(a, 2) };
                    PlayerCar.AutoDriver = (p, c) => { var input = bot.Think(p, c); input.Throttle = 0f; input.Brake = 0f; return car.ApplyCruise(input); };
                    return "cruise bot";
                }
                case "glance": car.TestGlance = a[2] == "off" ? null : a[2]; return "glance " + a[2];
                case "radio": // what's on every station | next | prev | on | off | station <n> | point <n> | aim <x> <y> (the mouse, on the open wheel) | pick (let go) | skip <s> (this station, that far ahead) | volume <0-30> | news (as it would be read now) | list on|off | break on|off | duck on|off (M7d)
                {
                    var rad = car.Radio; if (rad == null) return "no radio"; if (a.Length < 3) return rad.Status();
                    switch (a[2])
                    {
                        case "next": rad.Next(1); break; case "prev": rad.Next(-1); break; case "on": rad.Power(true); break; case "off": rad.Power(false); break;
                        case "station": rad.Tune((int)F(a, 3) - 1); break; case "point": rad.Point((int)F(a, 3) - 1); break; case "aim": rad.Aim(new Vector2(F(a, 3), F(a, 4))); return "aims at " + (rad.Pointed + 1); case "pick": rad.CloseList(true); break; case "skip": rad.Skip(F(a, 3)); break; case "volume": rad.SetVolume(F(a, 3) / 30f); break; case "news": return rad.NewsNow();
                        case "list": if (a[3] == "on") rad.OpenList(); else rad.CloseList(false); break; case "break": car.Dash.Break(a[3] == "on"); break; case "duck": rad.Duck("test", a[3] == "on"); break;
                        default: return "ERROR radio " + a[2];
                    }
                    return rad.Status();
                }
                case "ac": if (a.Length > 3 && a[2] == "later") car.Climate.Later(F(a, 3)); else if (a.Length > 2) car.Climate.Set((int)F(a, 2)); return car.Climate.Status(); // [0-3 | later <s>]
                case "scroll": return "knob " + car.ScrollKnob((int)F(a, 2)) + ", at it " + car.AtKnob + ", volume " + Mathf.RoundToInt(car.Radio.Volume * 30f); // the mouse wheel, as notches
                case "lookback": car.TestLookBack = a[2] == "on"; return "look back " + a[2];
                case "cannon": return CannonBench.Command(a, car); // start | end | status | feel <mph> (0 = the car's own) | dial on|off | record forget (M10)
                case "haul": // truck jobs (10.5d): haul start | take n | door n | enter | above on|off | end | status
                    switch (a.Length > 2 ? a[2] : "status")
                    {
                        case "start": car.Trip.Hold = true; car.Trip.Begin(); car.Haul.Begin(); break;
                        case "take": car.Haul.Take((int)F(a, 3) - 1); break;
                        case "door": car.Haul.TestDoor((int)F(a, 3) - 1); break;
                        case "enter": car.Haul.TestEnter(); break;
                        case "above": car.Haul.TestAbove(a[3] == "on"); break;
                        case "end": car.Haul.End(); break;
                    }
                    return car.Haul.Status();
                case "lot": // siteId [bay number]: sets the car down on a lot, just inside or in a bay (10.5d)
                {
                    var site = car.Path.Sites.Find(x => x.Row.id == a[2]); if (site == null) return "ERROR no such lot";
                    car.PlaceOnLot(site, a.Length > 3 ? site.Bays[(int)F(a, 3)] : null); return "at " + site.Row.name + " " + car.GetComponent<SiteView>().Status();
                }
                case "gas": // gas pump on|off | status (10.5d)
                    if (a.Length > 3 && a[2] == "pump") car.Shop.TestPump = a[3] == "on";
                    return car.Shop.Status();
                case "foot": // foot out | in | at <u> <v> [yaw] | press <1-9, e> | status: out of the car at a gas station (10.8). u along the store from its door, v back from the glass
                    return car.Shop.TestFoot(a);
                case "crowd": // who is at the station you're at (10.8)
                { var view = car.GetComponent<SiteView>().CrowdAt(car.Sim.Site); return view == null ? "ERROR no station here" : view.Status(); }
                case "horn": car.TestHorn = a[2] == "on"; return "horn " + a[2];
                case "hornstate": { var src = car.GetComponent<AudioSource>(); return $"honking={car.Honking} playing={(src != null && src.isPlaying)} loop={(src != null && src.loop)}"; }
                case "fovset": car.SetBaseFov(F(a, 2)); return "fov " + car.BaseFov;
                case "camera": return FormattableString.Invariant($"fov={car.chaseCamera.fieldOfView:F1} glance={car.Glance:F2} pos={car.chaseCamera.transform.position} fwd={car.chaseCamera.transform.forward}");
                case "notices": { var log = car.GetComponent<TrafficManager>().NoticeLog; var res = string.Join(" | ", log); log.Clear(); return res; }
                case "anger": // carId anger: sets how much this driver hates the player
                {
                    var ts = car.GetComponent<TrafficManager>().Sim;
                    var c = ts.Cars.Find(o => o.Id == (int)F(a, 2));
                    if (c == null) return "ERROR no car " + a[2];
                    c.Temper = 4;
                    var reg = ts.Grudge(c, Grievance.CutOff, 0f);
                    reg.Anger = F(a, 3);
                    if (a.Length > 4) { reg.Skill = c.Skill = F(a, 4); } // optional: driver skill 0-1, picks the chase style (6.0b)
                    return $"{reg.Name} anger {reg.Anger:F2} level {reg.Level} skill {reg.Skill:F2} style {TrafficSim.Style(reg)}";
                }
                case "chasestats":
                {
                    var ts = car.GetComponent<TrafficManager>().Sim;
                    return $"peels {ts.Peels} chaserCrashes {ts.ChaserCrashes} unprovoked {ts.UnprovokedCrashes} chain {ts.ChainCrashes} rams {ts.Rams} brakeChecks {ts.BrakeChecks}";
                }
                case "pedals": // throttle brake steer: holds the pedals and the wheel there (a wheel, not keys: nothing softens it). release ends it
                {
                    float ht = F(a, 2), hbk = F(a, 3), hst = F(a, 4);
                    PlayerCar.AutoDriver = (p, c) => new DriveInput { Throttle = ht, Brake = hbk, Steer = hst };
                    return FormattableString.Invariant($"holding throttle {ht} brake {hbk} steer {hst}");
                }
                case "carbody": return car.BodyState; // 7.4b: which body the player wears and what was found on it
                case "rig": { var rs = car.Sim; return rs.Rig == null ? "no trailer" : FormattableString.Invariant($"trailer angle {rs.Rig.Angle * Mathf.Rad2Deg:F1} deg, its sideways g {rs.Rig.LateralAccel / 9.81f:F2}, tractor g {rs.LateralAccel / 9.81f:F2}, tipping {rs.RollRisk * 100f:F0}%, rolled {rs.RolledOver}, jackknifed {rs.Jackknifed}, air brakes {rs.BrakeApplied * 100f:F0}%"); }
                case "drivestats": // how busy the drive bot's hands are since the last read (the jitter check)
                {
                    if (bot == null || bot.Steps == 0) return "no bot steps";
                    var ds = FormattableString.Invariant($"{(bot.Smooth ? "smooth" : "keys")}: {bot.Steps} steps; per second the wheel input travels {bot.SteerMove * 60f / bot.Steps:F2}, the pedal {bot.PedalMove * 60f / bot.Steps:F2}; step-to-step shake: yaw {Mathf.Sqrt(bot.YawJerkSq / bot.Steps) * Mathf.Rad2Deg * 60f:F1} deg/s2, fore-aft {Mathf.Sqrt(bot.AccJerkSq / bot.Steps) * 60f:F1} m/s3; lane error {bot.ErrSum / bot.Steps:F2} m");
                    bot.Steps = 0; bot.SteerMove = bot.PedalMove = bot.YawJerkSq = bot.AccJerkSq = bot.ErrSum = 0f; return ds;
                }
                case "bike": // the motorcycle's state (7.5)
                {
                    var bs = car.Sim; var tr = car.ThrownRider;
                    return FormattableString.Invariant($"lean {bs.Lean * Mathf.Rad2Deg:F1} deg (asked {bs.LeanWanted * Mathf.Rad2Deg:F1}), shown {car.LeanShown:F1}, scrape {bs.Scrape:F2}, down {bs.Down} ({bs.FallCause}) falls {bs.Falls}, mph {bs.Speed * DriveSim.MetersPerSecondToMph:F1}") +
                        (tr == null ? "" : FormattableString.Invariant($", rider at {Vector3.Distance(tr.position, car.transform.position):F1} m from the bike moving {tr.linearVelocity.magnitude * DriveSim.MetersPerSecondToMph:F1} mph, {tr.position.y - car.transform.position.y:F2} m above it; {car.Thrown.Report()}"));
                }
                case "bikes": return car.GetComponent<TrafficManager>().BikeReport(); // traffic's bikes: lean, the turn they're making, foot down, thrown riders (7.5)
                case "bikeshot": // name id|rider [metres] [angle: 0 behind, 90 its right, 180 ahead] [height]: a close look at a traffic bike or the last thrown rider (7.5)
                {
                    var bsim = car.GetComponent<TrafficManager>(); Transform bt = null; var bc = Camera.main; Vector3 bAt, bFwd;
                    if (a[3] == "rider")
                    {
                        var lies = bsim.Sim.RoadObjects.FindLast(o => o.Kind == RoadObjectKind.Rider && o.View is RiderDoll); if (lies == null) return "no thrown rider in sight";
                        bAt = ((RiderDoll)lies.View).Pelvis.position; bFwd = car.Path.Tangent(lies.S);
                    }
                    else
                    {
                        int bid = (int)F(a, 3); var bk = bsim.Sim.Cars.Find(o => o.Id == bid); bt = bk != null ? bsim.RootOf(bk) : null; if (bt == null) return "no bike " + a[3] + " in sight";
                        bAt = bt.position + Vector3.up * .75f; bFwd = car.Path.Tangent(bk.S);
                    }
                    bFwd.y = 0f; float bDist = a.Length > 4 ? F(a, 4) : 4f, bAng = a.Length > 5 ? F(a, 5) : 30f, bUp = a.Length > 6 ? F(a, 6) : .5f;
                    var bKeepP = bc.transform.position; var bKeepR = bc.transform.rotation;
                    bc.transform.position = bAt - Quaternion.Euler(0f, -bAng, 0f) * bFwd.normalized * bDist + Vector3.up * bUp; bc.transform.LookAt(bAt);
                    var bShot = Shot(a[2]); bc.transform.SetPositionAndRotation(bKeepP, bKeepR); return bShot;
                }
                case "bikespeed": // id mph: a traffic bike holds this speed (0 = it stops) (7.5)
                {
                    var hb = car.GetComponent<TrafficManager>().Sim.Cars.Find(o => o.Id == (int)F(a, 2)); if (hb == null) return "no bike " + a[2];
                    hb.Desired = F(a, 3) / DriveSim.MetersPerSecondToMph; hb.HoldDesired = true; return "holds " + a[3] + " mph";
                }
                case "bikeleans": { var bl = TrafficManager.BigBikeLean; TrafficManager.BigBikeLean = ""; return bl.Length == 0 ? "no hard leans" : bl; } // what traffic bikes were doing past 0.4 g since the last read
                case "screams": { var sc = car.GetComponent<Screams>(); if (a.Length > 2) Screams.On = a[2] != "off"; var said = string.Join("\n", sc.Said); if (a.Length > 2 && a[2] == "clear") sc.Said.Clear(); return said == "" ? "nobody has made a sound" : said; } // [on|off|clear]: who cried out, how, and from how far (7.6)
                case "belts": // off|on|auto: nobody in traffic buckled up, everybody, or as they are; alone: how many aren't (7.6)
                    if (a.Length > 2) TrafficSim.TestBelts = a[2] == "off" ? false : a[2] == "on" ? true : (bool?)null; return car.GetComponent<TrafficManager>().Sim.BeltReport();
                case "throwtest": // mph [m ahead] [vehicle that hits] [vehicle that's hit] [its mph]: one car into the back of another, right now (7.6)
                {
                    var tts = car.GetComponent<TrafficManager>().Sim; var defs = SurviveI95.Data.GameData.LoadVehicles().vehicles; float tm = F(a, 2) / DriveSim.MetersPerSecondToMph, ta = a.Length > 3 ? F(a, 3) : 30f;
                    var hd = defs.Find(v => v.id == (a.Length > 4 ? a[4] : "sedan")); var sd = defs.Find(v => v.id == (a.Length > 5 ? a[5] : "sedan"));
                    var hc = tts.Create(hd, DriverKind.Normal, car.Sim.S + ta, 1, tm); var sc = tts.Create(sd, DriverKind.Normal, car.Sim.S + ta + (hd.lengthM + sd.lengthM) / 2f + 9f, 1, a.Length > 6 ? F(a, 6) / DriveSim.MetersPerSecondToMph : 0f);
                    foreach (var tc2 in new[] { hc, sc }) { tc2.Desired = tc2.Speed; tc2.HoldDesired = true; tc2.StayInLane = true; tc2.Traits = new DriverTraits { Attention = .2f, Aggression = .1f, LaneDiscipline = .9f }; tc2.Temper = 0; }
                    return $"{hc.Def.id}#{hc.Id} into {sc.Def.id}#{sc.Id}";
                }
                case "belt": if (a.Length > 2) car.Sim.Belted = a[2] == "on"; return $"your seatbelt is {(car.Sim.Belted ? "on" : "off")}; ejected {car.Sim.Ejected}, {car.Sim.Ejections} times" + (car.GetComponent<TrafficManager>().LastThrown is RiderDoll lastOut && lastOut.Root != null ? "; last body: " + lastOut.Report() : ""); // [on|off] (7.6)
                case "ejectfilm": return a.Length < 3 ? EjectFilm.State : EjectFilm.Go(car, Path.Combine(Dir, "shots", a[2] + ".png"), a.Length > 3 ? F(a, 3) : .12f, a.Length > 4 ? F(a, 4) : 60f, a.Length > 5 ? F(a, 5) : 5f, a.Length > 6 ? F(a, 6) : 1.4f); // name [seconds between] [angle] [m] [height]: waits for somebody to be thrown from a car and films it as 20 pictures (7.6)
                case "bikecam": return a[2] == "off" ? SurviveI95.EditorTools.BikeCam.Off() : SurviveI95.EditorTools.BikeCam.Follow(car, (int)F(a, 2), a.Length > 3 ? F(a, 3) : 5f, a.Length > 4 ? F(a, 4) : 20f, a.Length > 5 ? F(a, 5) : .8f); // id [metres] [angle] [height] | off: the camera follows a traffic bike, for clips (7.5)
                case "bikefall": car.Sim.Fall(a.Length > 2 ? a[2] : "test", a.Length > 3 ? F(a, 3) : 1f); return "down"; // [cause] [side]
                case "fallstrip": if (a.Length < 3) return SurviveI95.EditorTools.FallStrip.State; return SurviveI95.EditorTools.FallStrip.Go(car, Path.Combine(Dir, "shots", a[2] + ".png"), a.Length > 3 ? a[3] : "test", a.Length > 4 ? F(a, 4) : 1f, a.Length > 5 ? F(a, 5) : .2f); // name [cause] [side] [seconds between]: a fall as a sheet of 20 pictures (7.5)
                case "campos": { var cam = car.chaseCamera.transform; var lp = car.transform.InverseTransformPoint(cam.position); return FormattableString.Invariant($"camera at {lp.x:F2} {lp.y:F2} {lp.z:F2} from the car, looking {cam.forward}, near {car.chaseCamera.nearClipPlane}"); }
                case "swing": { float sw = TrafficManager.BiggestSwing; TrafficManager.BiggestSwing = 0f; return "biggest trailer angle in traffic since the last read: " + sw.ToString("F1") + " deg"; } // 7.4
                case "trafficswing": TrafficManager.TrailerSwing = a[2] == "on"; return "traffic trailers " + (TrafficManager.TrailerSwing ? "swing on their hitches" : "ride rigid");
                case "movelane": // id lane: tells a traffic vehicle to change lanes (7.4 tests)
                {
                    var ts = car.GetComponent<TrafficManager>().Sim; var tc = ts.Cars.Find(o => o.Id == (int)F(a, 2));
                    if (tc == null) return "no car " + a[2];
                    ts.AskLane(tc, (int)F(a, 3)); return $"{tc.Def.id}#{tc.Id} wants lane {a[3]}";
                }
                case "trafficspawn": // vehicleId kind distanceAhead laneFromRight mph
                {
                    var ts = car.GetComponent<TrafficManager>().Sim;
                    var def = SurviveI95.Data.GameData.LoadVehicles().vehicles.Find(v => v.id == a[2]);
                    var kind = (DriverKind)Enum.Parse(typeof(DriverKind), a[3]);
                    int spawnLane = F(a, 5) < 0f ? ts.LaneCount(car.Sim.S) - 1 : (int)F(a, 5);
                    var prof = a.Length > 7 ? TrafficSim.FindProfile(a[7]) : null;
                    var c = ts.Create(def, kind, car.Sim.S + F(a, 4), spawnLane, F(a, 6) / DriveSim.MetersPerSecondToMph, prof);
                    c.Desired = c.Speed; c.HoldDesired = true;
                    return $"spawned {def.id} {kind} id={c.Id}";
                }
            }
            return "ERROR unknown command " + a[1];
        }

        static string TrafficNear(PlayerCar car)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var c in car.GetComponent<TrafficManager>().Sim.Cars)
                if (Mathf.Abs(c.S - car.Sim.S) < 90f) sb.Append(FormattableString.Invariant($"[#{c.Id} {c.Def.id} {c.Kind} {(c.Profile != null ? c.Profile.id : "-")} {c.AgeYears}y skill={c.Skill:F2} {c.License} {c.PlateState}{(c.Racing ? " RACING" : "")} off={(c.Changing ? "chg" : (c.Lateral - car.GetComponent<TrafficManager>().Sim.LaneCenter(c.S, c.Lane)).ToString("F2", CultureInfo.InvariantCulture))}{(c.Regular != null ? " REG" + c.Regular.Level : "")} d={c.S - car.Sim.S:F0} lane={c.Lane} lat={c.Lateral:F1} {c.Speed * 2.237f:F0}mph sig={c.Signal} brk={c.Braking} flash={c.FlashingHighBeams} wreck={c.Wrecked}] "));
            return sb.ToString();
        }

        static string Regulars(PlayerCar car)
        {
            var ts = car.GetComponent<TrafficManager>().Sim;
            var sb = new System.Text.StringBuilder(FormattableString.Invariant($"regulars={ts.Regulars.Count} grudges={ts.Grudges} shrugs={ts.Shrugs} returns={ts.Returns} honks={ts.Honks} brakeChecks={ts.BrakeChecks} rams={ts.Rams} "));
            foreach (var r in ts.Regulars)
            {
                float s = r.Car != null ? r.Car.S : r.S;
                sb.Append(FormattableString.Invariant($"[{r.Name} '{r.Plate}' {r.Kind} temper={r.Temper} anger={r.Anger:F2} lvl={r.Level} last={r.Last} n={r.Grievances} d={s - car.Sim.S:F0} {(r.Car != null ? r.Car.Speed : r.Speed) * 2.237f:F0}mph {(r.Car != null ? "on" : "off")}{(r.Wrecked || (r.Car != null && r.Car.Wrecked) ? " wrecked" : "")}] "));
            }
            return sb.ToString();
        }

        static string TrafficStatus(PlayerCar car)
        {
            var ts = car.GetComponent<TrafficManager>().Sim;
            int[] kinds = new int[5]; int signaling = 0, braking = 0, wrecks = 0, leftCampers = 0; float nearest = float.MaxValue, minSp = 999f, maxSp = 0f;
            foreach (var c in ts.Cars)
            {
                kinds[(int)c.Kind]++;
                if (c.Signal != 0) signaling++; if (c.Braking) braking++; if (c.Wrecked) wrecks++;
                if (c.Kind == DriverKind.Camper && c.Lane >= ts.LaneCount(c.S) - 1) leftCampers++;
                nearest = Mathf.Min(nearest, Mathf.Abs(c.S - car.Sim.S));
                minSp = Mathf.Min(minSp, c.Speed); maxSp = Mathf.Max(maxSp, c.Speed);
            }
            return FormattableString.Invariant($"cars={ts.Cars.Count} normal={kinds[0]} camper={kinds[1]} (left lane {leftCampers}) tailgater={kinds[2]} truck={kinds[3]} weaver={kinds[4]} signaling={signaling} braking={braking} wrecks={wrecks} nearest={nearest:F0}m speedMph={minSp * 2.237f:F0}-{maxSp * 2.237f:F0} laneChanges={ts.LaneChanges} signaled={ts.LaneChangesSignaled} playerCrashes={ts.CrashesWithPlayer} chain={ts.ChainCrashes} unprovoked={ts.UnprovokedCrashes} spawned={ts.Spawned}");
        }

        // Runs traffic with no rendering and no player, following a moving window down the whole route.
        static string TrafficBench(float seconds, int cars, float windowMs, int seed, Season season = Season.Winter, float incidentsPerHour = 2f)
        {
            var path = RoutePath.Load("miami_ftl");
            var chapter = SurviveI95.Data.GameData.LoadStateTraffic().chapters.Find(c => c.id == "florida");
            var sim = new TrafficSim(path, SurviveI95.Data.GameData.LoadVehicles(), chapter, seed) { Target = cars, Season = season, IncidentsPerHour = incidentsPerHour };
            const float dt = 1f / 60f;
            float anchor = 400f, top = path.Length - 1500f, minGapAll = 999f; int steps = Mathf.RoundToInt(seconds / dt), under = 0, totalCars = 0, jams = 0;
            var stops = new System.Text.StringBuilder(); int campers = 0, campersLeft = 0, trucks = 0, trucksLeft = 0;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < steps; i++)
            {
                anchor += windowMs * dt;
                if (anchor > top) { anchor = 400f; }
                sim.Step(dt, null, anchor, windowMs);
                if (i % 60 != 0) continue;
                sim.SampleLanes();
                foreach (var c in sim.Cars)
                {
                    int leftLane = sim.LaneCount(c.S) - 1;
                    if (c.Kind == DriverKind.Camper) { campers++; if (c.Lane >= leftLane) campersLeft++; }
                    else if (c.Kind == DriverKind.Truck && leftLane >= 2) { trucks++; if (c.Lane >= leftLane) trucksLeft++; }
                }
                totalCars += sim.Cars.Count; if (sim.Cars.Count < cars * .9f) under++;
                foreach (var c in sim.Cars) if (c.Speed < 3f) { jams++; if (jams % 25 == 1) stops.AppendLine(FormattableString.Invariant($"t={i / 60} {c.Def.id} {c.Kind} s={c.S:F0} d={c.S - anchor:F0} lane={c.Lane} laneCount={sim.LaneCount(c.S)} ahead400={sim.LaneCount(c.S + 400f)} lanes={path.Lanes(c.S):F2} v={c.Speed:F1} desired={c.Desired:F1}")); }
            }
            watch.Stop();
            string res = FormattableString.Invariant($"seconds={seconds:F0} target={cars} avgCars={totalCars / Mathf.Max(1f, seconds):F1} under90pct={under} unprovoked={sim.UnprovokedCrashes} chain={sim.ChainCrashes} stoppedCarSamples={jams} laneChanges={sim.LaneChanges} signaled={sim.LaneChangesSignaled} spawned={sim.Spawned} msPerStep={watch.Elapsed.TotalMilliseconds / steps:F4} campersInLeftLane={100f * campersLeft / Mathf.Max(1, campers):F0}pct trucksInLeftLane={100f * trucksLeft / Mathf.Max(1, trucks):F1}pct\n  lanes: {sim.LaneSpeeds()}\n  ages: {sim.AgeSpread()}\n  plates: {sim.PlateSpread()}\n  profiles: {sim.ProfileSpread()}\n  phones: {sim.PhoneSpread()}\n  southbound: {sim.OncomingSpread(anchor)}\n  crashes: {sim.CrashSpread()}{(sim.CrashLog.Count > 0 ? "\n  unprovoked: " + string.Join(" ; ", sim.CrashLog) : "")}");
            File.WriteAllText(Path.Combine(Dir, "trafficbench.txt"), res + "\n" + stops);
            return res;
        }

        /// <summary>
        /// 6.1: a car ahead brakes hard (5 m/s², from 56 to 30 mph) while the driver behind, following at the given headway,
        /// watches the road or has just looked down at the phone for 1, 2 or 3 s. Reports when they first brake, how hard, and
        /// the closest they come. No rendering, no player.
        /// </summary>
        static string PhoneBrakeBench(float headway, bool trace = false)
        {
            var path = RoutePath.Load("miami_ftl");
            var chapter = SurviveI95.Data.GameData.LoadStateTraffic().chapters.Find(c => c.id == "florida");
            var defs = SurviveI95.Data.GameData.LoadVehicles();
            var sedan = defs.vehicles.Find(v => v.id == "sedan");
            var sb = new System.Text.StringBuilder();
            foreach (float look in new[] { 0f, 1f, 2f, 3f })
            {
                var sim = new TrafficSim(path, defs, chapter, 5) { Target = 0 };
                const float dt = 1f / 60f, v0 = 25f, s0 = 42400f;
                sim.Step(dt, null, s0, v0); // the first step clears and fills the window, so cars go in after it
                var lead = sim.Create(sedan, DriverKind.Normal, s0 + v0 * headway + 4.8f, 1, v0, TrafficSim.FindProfile("everyday"));
                var back = sim.Create(sedan, DriverKind.Normal, s0, 1, v0, TrafficSim.FindProfile("everyday"));
                // The follower's own following distance comes from aggression (Headway in TrafficSim): solved for the asked headway.
                float aggr = Mathf.Clamp01((1.75f + .25f * .35f - headway) / .85f);
                foreach (var c in new[] { lead, back }) { c.Desired = c == back ? v0 * 1.12f : v0; c.HoldDesired = true; c.StayInLane = true; c.Traits = new DriverTraits { Attention = .75f, Aggression = aggr, LaneDiscipline = .8f }; c.Skill = .75f; c.PhoneShare = 0f; }
                const float Settle = 12f; // the follower settles into their own following distance first
                float t = 0f, onset = -1f, minGap = 999f, maxDecel = 0f, leadV = v0, startGap = 0f, startV = v0; bool braking = false, around = false;
                for (int i = 0; i < 60 * 30; i++, t += dt)
                {
                    if (!braking && t >= Settle) { braking = true; startGap = lead.S - back.S - 4.8f; startV = back.Speed; if (look > 0f) sim.ForcePhone(back, 30f, look); }
                    sim.Step(dt, null, back.S, back.Speed);
                    if (braking) leadV = Mathf.Max(13.4f, leadV - 5f * dt); // a sudden slowdown ahead: 56 to 30 mph at half a g
                    lead.Speed = leadV; lead.Braking = braking;
                    float gap = lead.S - back.S - 4.8f;
                    if (trace && look >= 3f && braking && i % 12 == 0) sb.Append(FormattableString.Invariant($"[t={t - Settle:F1} gap={gap:F1} close={back.Speed - lead.Speed:F1} a={back.Accel:F1} down={back.EyesDown} lat={back.Lateral - lead.Lateral:F2}] "));
                    if (Mathf.Abs(back.Lateral - lead.Lateral) > 1.8f) around = true; // steered into the next lane instead
                    if (braking && !around) { minGap = Mathf.Min(minGap, gap); maxDecel = Mathf.Max(maxDecel, -back.Accel); if (onset < 0f && back.Accel < -1.1f) onset = t - Settle; }
                    if (braking && t > Settle + 12f) break;
                }
                sb.Append(FormattableString.Invariant($"lookDown={look:F0}s: gapAtStart={startGap:F1}m ({startGap / Mathf.Max(1f, startV):F1}s) brakesAfter={onset:F2}s hardest={maxDecel / 9.81f:F2}g closest={minGap:F1}m{(around ? " (went around)" : "")} crashes={sim.TrafficCrashes} scares={sim.PhoneScares} | "));
            }
            return $"headway {headway:F1}s: " + sb;
        }

        /// <summary>
        /// 6.2: sets off one kind of incident again and again in ordinary traffic (no player, nothing else scheduled) and
        /// counts what came of it: crashes, how many vehicles each drew in, chain crashes, close calls.
        /// </summary>
        static string IncidentBench(IncidentKind kind, int runs, int cars, int seed, bool trace = false)
        {
            var path = RoutePath.Load("miami_ftl");
            var chapter = SurviveI95.Data.GameData.LoadStateTraffic().chapters.Find(c => c.id == "florida");
            var defs = SurviveI95.Data.GameData.LoadVehicles();
            int started = 0, withCrash = 0, crashes = 0, chain = 0, unprovoked = 0, vehicles = 0, near = 0, maxVehicles = 0;
            var sizes = new int[6]; var notes = new System.Text.StringBuilder(); var causes = new System.Collections.Generic.Dictionary<string, int>();
            for (int r = 0; r < runs; r++)
            {
                var sim = new TrafficSim(path, defs, chapter, seed * 1000 + r) { Target = cars, IncidentsPerHour = 0f, LogAll = trace };
                const float dt = 1f / 60f, v = 31f;
                float anchor = 3000f + r * 1700f % (path.Length - 9000f);
                for (int i = 0; i < 60 * 40; i++) { anchor += v * dt; sim.Step(dt, null, anchor, v); }
                string res = "";
                for (int tries = 0; tries < 30; tries++)
                {
                    res = sim.StartIncident(kind, anchor, 450f);
                    if (!res.StartsWith("no ")) break;
                    for (int i = 0; i < 60 * 2; i++) { anchor += v * dt; sim.Step(dt, null, anchor, v); }
                }
                if (res.StartsWith("no ")) continue;
                started++;
                for (int i = 0; i < 60 * 90; i++) { anchor += v * dt; sim.Step(dt, null, anchor, v); }
                var inc = sim.IncidentSizes;
                if (sim.TrafficCrashes > 0) withCrash++;
                foreach (var line in sim.CrashLog) if (notes.Length < 6000) notes.Append((trace ? "[" : "[UNPROVOKED ") + line + "] ");
                crashes += sim.TrafficCrashes; chain += sim.ChainCrashes; unprovoked += sim.UnprovokedCrashes; near += sim.NearMisses;
                foreach (var kv in sim.CrashCauses) { causes.TryGetValue(kv.Key.ToString(), out int n); causes[kv.Key.ToString()] = n + kv.Value; }
                foreach (var kv in inc) { sizes[Mathf.Min(5, kv.Value)]++; vehicles += kv.Value; maxVehicles = Mathf.Max(maxVehicles, kv.Value); }
                if (r < 6) notes.Append($"[{res} -> crashes {sim.TrafficCrashes}] ");
            }
            var causeText = new System.Text.StringBuilder(); foreach (var kv in causes) causeText.Append($" {kv.Key}={kv.Value}");
            string text = FormattableString.Invariant($"{kind}: started={started}/{runs} withCrash={withCrash} crashes={crashes} chain={chain} unprovoked={unprovoked} closeCalls={near} vehiclesPerCrashScene 1={sizes[1]} 2={sizes[2]} 3={sizes[3]} 4={sizes[4]} 5+={sizes[5]} most={maxVehicles} causes:{causeText}\n  {notes}");
            File.WriteAllText(Path.Combine(Dir, "incidentbench.txt"), text);
            return text;
        }

        /// <summary>
        /// 6.7: a gasoline tanker set on fire 300 m ahead of a still window in ordinary traffic; the response runs its course
        /// (20 game minutes, an hour of real time). Logs each stage as it comes, the queue behind the closure, cars burned,
        /// crashes, and the southbound speed at the fire.
        /// </summary>
        static string FireBench(int cars)
        {
            var path = RoutePath.Load("miami_ftl");
            var chapter = SurviveI95.Data.GameData.LoadStateTraffic().chapters.Find(c => c.id == "florida");
            var sim = new TrafficSim(path, SurviveI95.Data.GameData.LoadVehicles(), chapter, 9) { Target = cars, IncidentsPerHour = 0f, OncomingTarget = cars };
            const float dt = 1f / 60f; float anchor = 30000f;
            for (int i = 0; i < 60 * 30; i++) sim.Step(dt, null, anchor, 0f);
            string res = sim.ForceTankerFire(anchor + 300f);
            var f = sim.Fires[0]; string stage = ""; var log = new System.Text.StringBuilder(); int maxQueue = 0; float southAt = 0f; int southN = 0;
            for (int i = 0; i < 60 * 60 * 20; i++)
            {
                sim.Step(dt, null, anchor, 0f);
                if (f.Stage != stage) { stage = f.Stage; log.Append(FormattableString.Invariant($"[{f.Age / 60f:F1} min ({f.Age * TrafficSim.FireTimeScale / 60f:F0} real): {stage}, radius {f.Radius:F0} m] ")); }
                if (i % 600 != 0) continue;
                int q = 0; foreach (var c in sim.Cars) if (c.S < f.S && c.S > f.S - 1500f && c.Speed < 2f) q++;
                maxQueue = Mathf.Max(maxQueue, q);
                foreach (var c in sim.Oncoming) if (Mathf.Abs(c.S - f.S) < 40f) { southAt += c.Speed; southN++; }
            }
            return FormattableString.Invariant($"{res} | {log}| burned={f.Burned} hurt={f.Hurt} longest queue={maxQueue} cars stopped behind it, southbound at the fire {southAt / Mathf.Max(1, southN) * 2.237f:F0} mph | {sim.CrashSpread()}{(sim.CrashLog.Count > 0 ? " | " + string.Join(" ; ", sim.CrashLog) : "")}");
        }
        /// <summary>
        /// 6.5: traffic at a rush-hour level (a multiple of the midday count) with the window crawling at the given speed,
        /// as the player would in it. Samples the speeds near the window every 10 s: how slow, how many stopped, how much it
        /// swings (stop-and-go), and what it costs to simulate.
        /// </summary>
        static string RushBench(float level, float seconds, int baseCars, float windowMs)
        {
            var path = RoutePath.Load("miami_ftl");
            var chapter = SurviveI95.Data.GameData.LoadStateTraffic().chapters.Find(c => c.id == "florida");
            var sim = new TrafficSim(path, SurviveI95.Data.GameData.LoadVehicles(), chapter, 17) { BaseTarget = baseCars, LevelOverride = level, IncidentsPerHour = 0f };
            const float dt = 1f / 60f; float anchor = 30000f;
            var speeds = new System.Collections.Generic.List<float>(); int stoppedSamples = 0, samples = 0, carsMax = 0;
            var watch = System.Diagnostics.Stopwatch.StartNew(); int steps = Mathf.RoundToInt(seconds / dt);
            for (int i = 0; i < steps; i++)
            {
                // The window rides with the traffic around it, as a player stuck in it would (windowMs is where it starts).
                if (i % 30 == 0 && i > 0) { float wsp = 0f; int wn = 0; foreach (var c in sim.Cars) if (Mathf.Abs(c.S - anchor) < 60f) { wsp += c.Speed; wn++; } if (wn > 0) windowMs = Mathf.Lerp(windowMs, wsp / wn, .3f); }
                anchor += windowMs * dt;
                sim.Step(dt, null, anchor, windowMs);
                carsMax = Mathf.Max(carsMax, sim.Cars.Count + sim.Oncoming.Count);
                if (i < 60 * 60 || i % 600 != 0) continue;
                float sp = 0f; int n = 0;
                foreach (var c in sim.Cars) if (Mathf.Abs(c.S - anchor) < 150f) { sp += c.Speed; n++; samples++; if (c.Speed < 1f) stoppedSamples++; }
                if (n > 0) speeds.Add(sp / n * 2.237f);
            }
            watch.Stop();
            float lo = 999f, hi = 0f, sum = 0f; foreach (var v in speeds) { lo = Mathf.Min(lo, v); hi = Mathf.Max(hi, v); sum += v; }
            var trace = new System.Text.StringBuilder(); for (int k = 0; k < speeds.Count && k < 40; k++) trace.Append(speeds[k].ToString("F0")).Append(' ');
            return FormattableString.Invariant($"level={level:F1} target={sim.Target} cars={sim.Cars.Count} south={sim.Oncoming.Count} (max both {carsMax}) jam={sim.Jam:F2} window={windowMs * 2.237f:F0}mph: speed near the window avg={sum / Mathf.Max(1, speeds.Count):F0} min={lo:F0} max={hi:F0} mph, stopped {100f * stoppedSamples / Mathf.Max(1, samples):F0}% | every 10 s: {trace}| msPerStep={watch.Elapsed.TotalMilliseconds / steps:F3} | crashes: {sim.CrashSpread()}{(sim.CrashLog.Count > 0 ? " | " + string.Join(" ; ", sim.CrashLog) : "")}");
        }
        /// <summary>
        /// 6.4: traffic along the 95 Express stretch with the window moving at the given speed (m/s; slow means a jam to price),
        /// sampling the toll, speeds in and out of the express lanes, entries, exits and cuts through the poles.
        /// </summary>
        static string ExpressBench(int cars, float seconds, float windowMs)
        {
            var path = RoutePath.Load("miami_ftl");
            var chapter = SurviveI95.Data.GameData.LoadStateTraffic().chapters.Find(c => c.id == "florida");
            var sim = new TrafficSim(path, SurviveI95.Data.GameData.LoadVehicles(), chapter, 33) { Target = cars, IncidentsPerHour = 0f };
            if (path.Express.Count == 0) return "no 95 Express on this road";
            const float dt = 1f / 60f; float anchor = path.Express[0].From + 800f, tollSum = 0f, tollMax = 0f; int n = 0, wrongSide = 0;
            for (int i = 0; i < Mathf.RoundToInt(seconds / dt); i++)
            {
                anchor += windowMs * dt;
                if (anchor > path.Express[0].To - 1500f) anchor = path.Express[0].From + 800f;
                sim.Step(dt, null, anchor, windowMs);
                if (i % 600 != 0 || i == 0) continue;
                n++; tollSum += sim.Toll; tollMax = Mathf.Max(tollMax, sim.Toll);
            }
            return FormattableString.Invariant($"cars={cars} window={windowMs * 2.237f:F0}mph: toll avg=${tollSum / Mathf.Max(1, n):0.00} max=${tollMax:0.00} | {sim.ExpressSpread()} | crashes: {sim.CrashSpread()}{(sim.CrashLog.Count > 0 ? " | " + string.Join(" ; ", sim.CrashLog) : "")}");
        }
        /// <summary>
        /// 6.3: traffic through one work zone, the window held just before it, for that many seconds. Samples how many are
        /// inside, their speed, anyone still in the closed lane, a queue before the taper, crashes.
        /// </summary>
        static string ZoneBench(int cars, int zoneIndex, float seconds)
        {
            var path = RoutePath.Load("miami_ftl");
            var chapter = SurviveI95.Data.GameData.LoadStateTraffic().chapters.Find(c => c.id == "florida");
            var sim = new TrafficSim(path, SurviveI95.Data.GameData.LoadVehicles(), chapter, 21) { Target = cars, IncidentsPerHour = 0f, LogAll = true };
            if (path.WorkZones.Count == 0) return "no work zones on this road";
            var z = path.WorkZones[Mathf.Clamp(zoneIndex, 0, path.WorkZones.Count - 1)];
            const float dt = 1f / 60f; float anchor = z.Start - 200f;
            int samples = 0, inside = 0, inClosed = 0, queued = 0, maxQueue = 0; float speed = 0f, before = 0f; int beforeN = 0;
            int closed = z.ClosedLane(sim.LaneCount(z.Start));
            for (int i = 0; i < Mathf.RoundToInt(seconds / dt); i++)
            {
                sim.Step(dt, null, anchor, 0f);
                if (i < 60 * 30 || i % 60 != 0) continue; // let it settle first
                samples++; int q = 0;
                foreach (var c in sim.Cars)
                {
                    if (c.S > z.TaperEnd && c.S < z.End) { inside++; speed += c.Speed; if (c.Lane == closed && !c.Changing && !c.Wrecked) inClosed++; }
                    if (c.S > z.Start - 400f && c.S < z.TaperEnd && c.Speed < 4f) q++;
                    if (c.S > z.Start - 1100f && c.S < z.Start - 700f) { before += c.Speed; beforeN++; }
                }
                queued += q; maxQueue = Mathf.Max(maxQueue, q);
            }
            int moved = 0, devices = 0; foreach (var o in sim.RoadObjects) if (TrafficSim.IsZoneDevice(o.Kind)) { devices++; if (o.Moved) moved++; }
            return FormattableString.Invariant($"laneEnd0@-300={sim.TestLaneEnd(z.Start - 300f, 0):F0} laneEnd1={sim.TestLaneEnd(z.Start - 300f, 1):F0} lanes={sim.LaneCount(z.Start)} {(z.Side > 0 ? "left" : "right")} lane closed {z.Start:F0}-{z.End:F0}, limit {path.LimitMph(z.Start + 500f):F0} (before {path.LimitMph(z.Start - 800f):F0}): speed before={before / Mathf.Max(1, beforeN) * 2.237f:F0} mph, inside={speed / Mathf.Max(1, inside) * 2.237f:F0} mph, cars inside avg={inside / Mathf.Max(1f, samples):F1}, stuck in closed lane={inClosed}, stopped before the taper avg={queued / Mathf.Max(1f, samples):F1} max={maxQueue}, devices={devices} knocked={moved} | crashes: {sim.CrashSpread()}{(sim.CrashLog.Count > 0 ? " | " + string.Join(" ; ", sim.CrashLog) : "")}");
        }

        /// <summary>
        /// 6.2b: southbound traffic passing a crash on our side, against the same road with no crash. A car is wrecked in
        /// our lanes 250 m ahead of a still window; over 3 minutes, southbound speeds within 60 m of the spot, and how many
        /// southbound cars got past it per minute.
        /// </summary>
        static string LookBench(int runs)
        {
            var path = RoutePath.Load("miami_ftl");
            var chapter = SurviveI95.Data.GameData.LoadStateTraffic().chapters.Find(c => c.id == "florida");
            var defs = SurviveI95.Data.GameData.LoadVehicles();
            var sb = new System.Text.StringBuilder();
            foreach (bool crash in new[] { false, true })
            {
                float speedSum = 0f; int samples = 0, passed = 0;
                for (int r = 0; r < runs; r++)
                {
                    var sim = new TrafficSim(path, defs, chapter, 40 + r) { Target = 50, IncidentsPerHour = 0f, OncomingTarget = 60 };
                    const float dt = 1f / 60f; float anchor = 30000f + r * 2500f, spot = anchor + 250f;
                    for (int i = 0; i < 60 * 20; i++) sim.Step(dt, null, anchor, 0f);
                    if (crash)
                    {
                        TrafficCar best = null; foreach (var c in sim.Cars) if (best == null || Mathf.Abs(c.S - spot) < Mathf.Abs(best.S - spot)) best = c;
                        best.Speed = 0f; sim.ForceWreck(best, .5f); spot = best.S;
                    }
                    var before = new System.Collections.Generic.Dictionary<TrafficCar, float>();
                    for (int i = 0; i < 60 * 180; i++)
                    {
                        foreach (var c in sim.Oncoming) before[c] = c.S;
                        sim.Step(dt, null, anchor, 0f);
                        foreach (var c in sim.Oncoming)
                        {
                            if (before.TryGetValue(c, out float was) && was >= spot && c.S < spot) passed++;
                            if (i % 30 == 0 && Mathf.Abs(c.S - spot) < 60f) { speedSum += c.Speed; samples++; }
                        }
                        if (i % 600 == 0) before.Clear();
                    }
                }
                sb.Append(FormattableString.Invariant($"{(crash ? "crash on our side" : "no crash")}: southbound mph at the spot={speedSum / Mathf.Max(1, samples) * 2.237f:F1} passing per minute={passed / (runs * 3f):F1} | "));
            }
            return sb.ToString();
        }

        /// <summary>
        /// 6.2: a column of five sedans at one following distance; the first one stops dead (it hits something). Who behind
        /// gets stopped in time? Run at 0.8, 1.0, 1.5, 2.0 and 2.5 s, for drivers of the given attention.
        /// </summary>
        static string ChainBench(float attention)
        {
            var path = RoutePath.Load("miami_ftl");
            var chapter = SurviveI95.Data.GameData.LoadStateTraffic().chapters.Find(c => c.id == "florida");
            var defs = SurviveI95.Data.GameData.LoadVehicles();
            var sedan = defs.vehicles.Find(v => v.id == "sedan");
            var sb = new System.Text.StringBuilder();
            foreach (float h in new[] { .8f, 1f, 1.5f, 2f, 2.5f })
            {
                var sim = new TrafficSim(path, defs, chapter, 11) { Target = 0, IncidentsPerHour = 0f };
                const float dt = 1f / 60f, v0 = 29f, s0 = 42300f;
                sim.Step(dt, null, s0, v0);
                var column = new TrafficCar[5];
                for (int k = 0; k < 5; k++)
                {
                    var c = sim.Create(sedan, DriverKind.Normal, s0 + (4 - k) * (v0 * h + 3f + 4.8f), 1, v0, TrafficSim.FindProfile("everyday"));
                    c.Desired = v0; c.HoldDesired = true; c.StayInLane = true; c.TestHeadway = h; c.PhoneShare = 0f;
                    c.Traits = new DriverTraits { Attention = attention, Aggression = .5f, LaneDiscipline = .8f }; c.Skill = .75f; c.AgeBand = AgeBand.Adult;
                    column[k] = c;
                }
                for (int i = 0; i < 60 * 8; i++) sim.Step(dt, null, column[2].S, v0);
                // The lead hits something solid: most of its speed gone at once, then it skids.
                var lead = column[0];
                lead.Speed *= .3f; sim.ForceWreck(lead, .4f);
                var stopGaps = new float[5]; for (int k = 1; k < 5; k++) stopGaps[k] = 999f;
                for (int i = 0; i < 60 * 15; i++)
                {
                    sim.Step(dt, null, column[2].S, column[2].Speed);
                    for (int k = 1; k < 5; k++) stopGaps[k] = Mathf.Min(stopGaps[k], column[k - 1].S - column[k].S - 4.8f);
                }
                sb.Append(FormattableString.Invariant($"{h:F1}s: "));
                for (int k = 1; k < 5; k++) sb.Append(column[k].Involved ? $"car{k + 1}=HIT({column[k].Speed * 2.237f:F0}) " : FormattableString.Invariant($"car{k + 1}=stopped({stopGaps[k]:F1}m) "));
                sb.Append($"crashes={sim.TrafficCrashes} | ");
            }
            return $"attention {attention:F2}: " + sb;
        }

        // Lists separate mesh pieces around the center console, used to locate parts fused into larger meshes.
        static string Islands()
        {
            var car = UnityEngine.Object.FindAnyObjectByType<PlayerCar>();
            var sb = new System.Text.StringBuilder();
            foreach (var r in car.GetComponentsInChildren<MeshRenderer>(true))
            {
                var f = r.GetComponent<MeshFilter>(); if (f == null) continue;
                var m = f.sharedMesh; var v = m.vertices; var tr = m.triangles;
                var parent = new int[v.Length]; for (int i = 0; i < v.Length; i++) parent[i] = i;
                System.Func<int, int> find = null; find = x => { while (parent[x] != x) { parent[x] = parent[parent[x]]; x = parent[x]; } return x; };
                for (int i = 0; i < tr.Length; i += 3) { parent[find(tr[i])] = find(tr[i + 1]); parent[find(tr[i])] = find(tr[i + 2]); }
                var boxes = new System.Collections.Generic.Dictionary<int, Bounds>(); var counts = new System.Collections.Generic.Dictionary<int, int>();
                for (int i = 0; i < v.Length; i++)
                {
                    int g = find(i); var p = car.transform.InverseTransformPoint(r.transform.TransformPoint(v[i]));
                    if (boxes.TryGetValue(g, out var b)) { b.Encapsulate(p); boxes[g] = b; counts[g]++; } else { boxes[g] = new Bounds(p, Vector3.zero); counts[g] = 1; }
                }
                foreach (var kv in boxes)
                {
                    var c = kv.Value.center; var s = kv.Value.size;
                    if (Mathf.Abs(c.x) < 0.22f && c.z > -0.2f && c.z < 0.75f && c.y > 0.3f && c.y < 1.1f && s.y < 0.45f && s.magnitude > 0.03f)
                        sb.AppendLine(FormattableString.Invariant($"{r.name} v{counts[kv.Key]} c({c.x:F2},{c.y:F2},{c.z:F2}) s({s.x:F2},{s.y:F2},{s.z:F2})"));
                }
            }
            File.WriteAllText(Path.Combine(Dir, "islands.txt"), sb.ToString());
            return "written";
        }

        internal static string Shot(string name, bool atSun = false)
        {
            var cam = Camera.main; foreach (var other in Camera.allCameras) if (other.targetTexture == null && other.depth > cam.depth) cam = other; // what the player sees: the helicopter's own camera, when that's on
            if (atSun) cam.transform.rotation = Quaternion.LookRotation(-RenderSettings.sun.transform.forward);
            var rt = RenderTexture.GetTemporary(1600, 900, 24, RenderTextureFormat.ARGB32);
            RenderPipeline.SubmitRenderRequest(cam, new RenderPipeline.StandardRequest { destination = rt });
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            string path = Path.Combine(Dir, "shots", name + ".png");
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            return path;
        }
    }
}
