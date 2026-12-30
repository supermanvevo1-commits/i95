using System.Collections.Generic;
using SurviveI95.Sim;
using SurviveI95.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SurviveI95.Game
{
    /// <summary>
    /// The phone (M7e) in the running game: Phone does the thinking, this gives it the drive and the player's buttons, turns the
    /// eyes and takes the hand, plays its sounds, and speaks its calls and messages as subtitles until there are voices.
    /// M (gamepad View, the wheel's Phone button) looks down and up; held, it puts the phone away or turns to the dashboard.
    /// 1 to 5 choose, 0 goes back. PhoneView.cs draws it.
    /// </summary>
    public class PhoneLife : MonoBehaviour
    {
        PlayerCar car; TrafficManager traffic; DayNight dayNight; AudioSource voice; PhoneView view;
        public Phone Sim { get; private set; }
        public PhoneView View => view;
        /// <summary>Which choice the gamepad or the wheel is on.</summary>
        public int Cursor { get; private set; }
        /// <summary>0 to 1: the view leaning in to the dashboard's screen.</summary>
        public float Lean { get; private set; }
        /// <summary>0 to 1: the phone up in front of the driver.</summary>
        public float Up { get; private set; }
        /// <summary>Someone wrote or rang while your eyes were on the road: who, until when.</summary>
        public string Buzzed { get; private set; } = ""; public float BuzzedAt { get; private set; } = -99f;
        /// <summary>How it ended with whoever mattered most, for the arrival card.</summary>
        public string EndingFrom { get; private set; } = ""; public string Ending { get; private set; } = "";
        public float SamAt { get; private set; } = -99f;
        int impacts, repairs, styleSeen, ways; float hitNow, ringAt, downAt = -1f, oneAt = -1f, tapAt = -9f, stopped, sayNext; bool held, cut, done, county, late, missed, low, jam, ducked, begun;
        readonly Queue<(string who, string line, float seconds)> lines = new Queue<(string, string, float)>();

        public void Init(PlayerCar owner) { car = owner; view = new PhoneView(owner, this); Begin(); car.Dash.Add(view.Page); }
        void OnDestroy() => view?.Dispose();

        /// <summary>A fresh trip: this driver's phone, with everyone in it feeling as they do before anything has been said.</summary>
        public void Begin()
        {
            var who = car.Life != null ? car.Life.Who : null; string id = who != null ? who.id : ""; styleSeen = Playstyles.Now.Version;
            Sim = new Phone(id, PhoneBook.For(id), PhoneRules.From(Playstyles.Now), Random.Range(1, 1000000)) { DriverName = who != null ? who.@short : "You", PartnerName = car.Trip != null && car.Trip.Plan != null && !string.IsNullOrEmpty(car.Trip.Plan.partner) ? car.Trip.Plan.partner : "Sam", Quiz = RoadQuestion.Load(), Records = JsonUtility.FromJson<PhoneRecords>(PlayerPrefs.GetString("phoneRecords", "{}")) ?? new PhoneRecords() };
            lines.Clear(); sayNext = 0f; impacts = car.Sim.ImpactCount; done = county = late = missed = low = jam = held = cut = false; stopped = 0f; hintAt = -99f; hinted = false; Ending = EndingFrom = Buzzed = ""; BuzzedAt = SamAt = -99f; Cursor = 0; begun = true; Release();
        }
        void Release() { car.LookDown("phone", 0f, default); car.FreeHand("phone"); if (ducked) { ducked = false; car.Radio?.Duck("phone", false); } }

        bool Awake_ => begun && car != null && car.Sim != null && !car.InMenu && !car.OnFoot && Time.timeScale > 0f;
        /// <summary>A question is waiting that can be answered with eyes up: a call, or a message the car has read out.</summary>
        public bool Asking => Sim.Eyes == Phone.Look.Road && Sim.Where != Phone.Spot.Passenger && Sim.Choices().Count > 0;
        public bool HasButtons => Awake_ && !car.TalkingToOfficer && !Sim.OwnLook && (Sim.Eyes == Phone.Look.Phone || Sim.Eyes == Phone.Look.Dash || Asking);

        // ---------------------------------------------------------------- the drive, as the phone sees it

        void FixedUpdate()
        {
            if (!Awake_) return; var trip = car.Trip; var s = car.Sim; float dt = Time.fixedDeltaTime;
            if (s.ImpactCount != impacts) { impacts = s.ImpactCount; hitNow = s.LastImpact; if (hitNow > 3f) Sim.Event("crash"); }
            if (trip != null && trip.Arrived || s.Down) { if (!done && trip != null && trip.Arrived) { done = true; Ending = Sim.Arrive(trip.MinutesLate, out var from); EndingFrom = from; } else if (s.Down) Sim.LookUp(); return; }
            if (dayNight == null) dayNight = FindAnyObjectByType<DayNight>();
            if (Playstyles.Now.Version != styleSeen) { styleSeen = Playstyles.Now.Version; Sim.Rules = PhoneRules.From(Playstyles.Now); } // changed from the pause menu
            bool plan = trip != null && trip.Plan != null && !trip.Hold; float routeS = s.Current == null ? s.S : s.CurrentJunction.divergeS + s.S, mph = Mathf.Abs(s.Speed) * DriveSim.MetersPerSecondToMph;
            Around(mph, dt); var to = Target; bool zone = false; foreach (var z in car.Path.WorkZones) zone |= routeS >= z.LimitFrom && routeS <= z.End;
            var w = new PhoneWorld
            {
                Mph = mph, LimitMph = car.LimitMph, BrakeG = Mathf.Max(0f, -s.LongAccel / 9.81f), SideG = s.LateralAccel / 9.81f, Hit = hitNow, Rough = s.OffRoad ? 1f : s.OnRumble ? .8f : Mathf.Clamp01(Mathf.Abs(s.RoadJolt) / 30f),
                RouteS = routeS, MilesLeft = car.Hud.MetersLeft() / 1609.34f, MilesDriven = trip != null ? trip.Miles : 0f, MinutesLeft = plan ? Mathf.Max(1f, trip.EtaLate - trip.MinutesLate) : 0f, MinutesLate = plan ? trip.EtaLate : 0f,
                ToExit = to != null && s.Current == null ? to.divergeS - s.S : 99999f, Exit = to != null && s.Current == null ? ExitName(to) : "", Place = car.Hud.PlaceName, Due = plan ? trip.Due : "",
                Holdup = holdup, WaitMinutes = guess, Gap = gapAhead, Holding = behind != null, WorkZone = zone, Passenger = plan && !s.IsBike, Bike = s.IsBike, DashScreen = car.Dash.Has, Night = car.Night > .5f, NoPlan = !plan
            };
            Sim.DashBroken = car.Dash.Broken; hitNow = 0f;
            if (plan)
            {
                if (!county && routeS > 25300f) { county = true; Sim.Event("county"); }
                if (!late && trip.MinutesLate > 0f) { late = true; Sim.Event("late"); }
                if (!missed && trip.Missed) { missed = true; Sim.Event("missed"); }
                if (!low && trip.FuelFraction < .125f) { low = true; Sim.Event("lowfuel"); }
                stopped = mph < 4f && !Elsewhere ? stopped + dt : 0f; if (!jam && stopped > 60f) { jam = true; Sim.Event("jam"); }
            }
            Tolls(routeS); Sim.Step(dt, w); Mind(); Happened();
            // The stop you asked for is over once you've left the road there, or gone past it.
            if (Sim.StopNext && via != null && (s.Current != null && s.CurrentJunction == via && s.S > 200f || s.Current == null && s.S > via.divergeS + 60f)) { Sim.Stopped(); via = null; }
        }

        /// <summary>Something to choose on it, and nobody at the window.</summary>
        public bool TakesNumbers => Awake_ && !car.TalkingToOfficer && Sim.Choices().Count > 0;
        /// <summary>Words on a phone in the hand, eyes down on it and rolling, for long enough to be noticed: what a trooper looks for (8.1).</summary>
        public bool Texting => Awake_ && Sim.InHand && Sim.ReadingWords && Sim.DownFor >= Sim.Rules.SeenAfter;
        /// <summary>Stopped, but not in traffic: with a trooper, at a pump or at a loading dock.</summary>
        bool Elsewhere => car.Sim.InLot || car.Held || traffic != null && traffic.Sim != null && traffic.Sim.Stop != StopPhase.None;

        // ---- standing in traffic: what's ahead, and who's behind
        string holdup = ""; float guess = -1f, gapAhead, lookNext, honkNext, hintAt = -99f; bool hinted; TrafficCar behind;
        /// <summary>Stopped, with nothing to do: the screen says once that the phone is there.</summary>
        public bool Hint => Time.time - hintAt < 6f && !Elsewhere && Sim.Eyes == Phone.Look.Road && Sim.Waiting;

        void Around(float mph, float dt)
        {
            if (mph > 6f) { gapAhead = 0f; behind = null; lookNext = 0f; honkNext = 0f; return; }
            if (Sim.Waiting && !hinted && !Elsewhere && Sim.Eyes == Phone.Look.Road) { hinted = true; hintAt = Time.time; }
            // Head down while the road opens up: the car behind lets you know, then says it again.
            if (Sim.EyesDown && Sim.HoldingUpFor > 3.5f && behind != null) { honkNext -= dt; if (honkNext <= 0f) { honkNext = Random.Range(3.5f, 6f); traffic.Sim.Honk?.Invoke(behind, Sim.HoldingUpFor > 9f); } } else honkNext = 0f;
            if ((lookNext -= dt) > 0f) return; lookNext = .3f; if (traffic == null) traffic = car.GetComponent<TrafficManager>(); var ts = traffic != null ? traffic.Sim : null; if (ts == null || car.Sim.Current != null) { holdup = ""; guess = -1f; gapAhead = 0f; behind = null; return; }
            float s = car.Sim.S, lat = car.Sim.Lateral, near = 200f, back = 18f, crash = 99999f, moving = 0f; int wrecks = 0, line = 0; behind = null;
            foreach (var c in ts.Cars)
            {
                float d = c.S - s; if (c.Wrecked) { if (d > 0f && d < 4000f) { wrecks++; crash = Mathf.Min(crash, d); } }
                if (Mathf.Abs(c.Lateral - lat) < 1.7f) { float g = Mathf.Abs(d) - c.Length / 2f - DriveSim.CarHalfLength; if (d > 0f) near = Mathf.Min(near, g); else if (g < back && !c.Wrecked) { back = g; behind = c; } }
                if (d > 20f && d < 900f && !c.Wrecked) { line++; moving += c.Speed; }
            }
            // On the shoulder or past the last lane you're nobody's holdup.
            if (Mathf.Abs(lat) > car.Path.HalfWidth(s)) behind = null; gapAhead = near;
            // The reason nearest ahead, from what is really on the road.
            float pace = line > 0 ? moving / line : 0f, to = 99999f; holdup = ""; string Far(float m) => m < 320f ? "just ahead" : (m / 1609.34f).ToString("0.0") + " mi ahead"; bool shut = false;
            foreach (var f in ts.Fires) if (f.S > s - 50f && (f.Closed || !f.Out)) { to = Mathf.Max(0f, f.ClosureS - s); shut = f.Closed && f.LanesOpen == 0; holdup = "Tanker fire " + Far(f.S - s) + (shut ? ". The road is closed" : f.LanesOpen > 0 ? $". {f.LanesOpen} lane{(f.LanesOpen == 1 ? "" : "s")} open" : ""); break; }
            if (holdup == "" && wrecks > 0) { to = crash; holdup = "Crash " + Far(crash) + (wrecks > 1 ? $", {wrecks} vehicles" : ""); }
            if (holdup == "") foreach (var z in car.Path.WorkZones) if (z.Start > s - 100f && z.Start - s < 3000f || s > z.Start && s < z.End) { to = Mathf.Max(0f, z.Start - s); holdup = "Road work, " + (z.Start > s ? "a lane closed " + Far(z.Start - s) : "a lane closed here"); break; }
            if (holdup == "" && ts.Jam > .15f) { to = 1500f; holdup = "Rush hour. No crash, just everybody"; }
            if (to < 80f && ts.Fires.Exists(f => f.Closed) || crash < 80f) gapAhead = Mathf.Min(gapAhead, 3f); // the open road past the front of the queue isn't for you yet
            guess = holdup == "" || shut ? -1f : Mathf.Clamp(to / Mathf.Max(.9f, pace) / 60f, 1f, 60f);
        }

        // ---- where the map is taking you
        RouteJunction via;
        /// <summary>The ramp to take next: the stop you asked for, or where the trip ends.</summary>
        RouteJunction Target
        {
            get
            {
                if (!Sim.StopNext) { via = null; return car.Hud.DestinationExit; }
                // a gas station within about five miles, or whatever exit comes next
                if (via == null && car.Sim.Current == null) foreach (var j in car.Path.Junctions) if (j.site != null && j.site.IsStation && j.divergeS > car.Sim.S + 450f && j.divergeS < car.Sim.S + 8000f && (via == null || j.divergeS < via.divergeS)) via = j;
                if (via == null && car.Sim.Current == null) foreach (var j in car.Path.Junctions) if (j.divergeS > car.Sim.S + 450f && (via == null || j.divergeS < via.divergeS)) via = j;
                return via ?? car.Hud.DestinationExit;
            }
        }
        /// <summary>For the blue line: a stop on the way, or null.</summary>
        public RouteJunction Via => Sim != null && Sim.StopNext ? via : null;

        string ExitName(RouteJunction j)
        {
            var exits = car.Path.File.exits; string best = "the exit"; float near = 500f; if (exits != null) foreach (var e in exits) { float d = Mathf.Abs(e.s - j.divergeS); if (!string.IsNullOrEmpty(e.@ref) && d < near) { near = d; best = "Exit " + e.@ref + (string.IsNullOrEmpty(e.name) ? "" : ", " + Hud.ShortName(e.name.Split(';')[0])); } }
            return best;
        }

        // 95 Express: said once before each way in, as you set it.
        void Tolls(float s)
        {
            var runs = car.Path.Express; if (ways >= runs.Count || !Sim.Directions || car.Sim.Current != null) return;
            if (s > runs[ways].From) { ways++; return; }
            if (runs[ways].From - s < 1200f && runs[ways].From - s > 300f) { ways++; Sim.Direct(Sim.UseExpress ? "Express Lanes in half a mile, on the left" : "Express Lanes ahead. Stay right of the poles"); }
        }

        // The driver who can't leave it alone (Tee): a message pulls at her, reading one settles her, Quiet slows it down.
        void Mind()
        {
            var mind = car.Life.Mind; if (mind == null) return; mind.ExtraLag = Sim.FootLag;
            mind.OnCall = Sim.InCall; if (mind.Who.need != "phone") return;
            mind.Pull = Sim.MessagesQuiet ? .5f : 1f; if (Sim.JustBuzzed) mind.Tempt(.3f); if (Sim.JustRead && !Sim.OwnLook) mind.Feed();
        }
        /// <summary>She looks whether you do or not.</summary>
        public void LooksAnyway() { if (Awake_ && !car.Sim.IsBike) Sim.LookByThemselves(1.9f); }

        void Happened()
        {
            if (Sim.JustBuzzed) { Play(Sim.OnDash ? ArcadeSounds.Chime : ArcadeSounds.Buzz, .5f); var f = Sim.LastFrom; if (f != null) { Buzzed = f.Def.name; BuzzedAt = Time.time; } }
            if (Sim.JustRang) { ringAt = 0f; Buzzed = Sim.CallWith.Def.unknown ? "UNKNOWN NUMBER" : Sim.CallWith.Def.name; BuzzedAt = Time.time; }
            if (Sim.Ringing) { if (Time.time > ringAt) { ringAt = Time.time + 2.4f; Play(ArcadeSounds.Buzz, .6f); BuzzedAt = Time.time; } } else if (ringAt > 0f) ringAt = 0f;
            if (Sim.JustChimed) Play(ArcadeSounds.Chime, .45f);
            if (Sim.JustJoined) Play(ArcadeSounds.Move, .4f); if (Sim.JustCrashed) Play(ArcadeSounds.No, .45f); if (Sim.JustRight) Play(ArcadeSounds.Chime, .35f); if (Sim.JustWrong) Play(ArcadeSounds.No, .3f);
            if (Sim.JustWon) Play(ArcadeSounds.Pick, .5f); if (Sim.JustPaid > 0f && car.Trip != null) car.Trip.Earn(-Sim.JustPaid);
            if (Sim.JustScored) { PlayerPrefs.SetString("phoneRecords", JsonUtility.ToJson(Sim.Records)); PlayerPrefs.Save(); }
            if (Sim.JustSent) Play(ArcadeSounds.Move, .3f);
            if (Sim.JustDropped) Play(ArcadeSounds.Count, .5f);
            while (Sim.Spoken.Count > 0) { var l = Sim.Spoken.Dequeue(); Split(l.who, l.line, l.seconds); }
        }

        /// <summary>A message from outside anyone's thread, such as the bank's fraud alert (10.8): it buzzes and is read out.</summary>
        public void Alert(string who, string line) { Play(ArcadeSounds.Buzz, .6f); Buzzed = who; BuzzedAt = Time.time; Split(who, line, 7f); }

        // A long voicemail comes as several subtitles.
        void Split(string who, string line, float seconds)
        {
            float each = seconds / Mathf.Max(1, line.Length);
            while (line.Length > 92) { int at = line.LastIndexOf(". ", 88); if (at < 30) at = line.LastIndexOf(' ', 88); if (at < 1) at = 88; else at++; lines.Enqueue((who, line.Substring(0, at).Trim(), each * at)); line = line.Substring(at).Trim(); }
            lines.Enqueue((who, line, Mathf.Max(2.2f, each * line.Length)));
        }

        void Play(AudioClip clip, float volume)
        {
            if (voice == null) { voice = gameObject.AddComponent<AudioSource>(); voice.spatialBlend = 0f; voice.playOnAwake = false; voice.bypassListenerEffects = true; }
            voice.PlayOneShot(clip, volume);
        }

        // ---------------------------------------------------------------- the player

        void Update()
        {
            if (!begun || car == null || car.Sim == null) return;
            if (!Awake_) { downAt = oneAt = -1f; held = false; if ((car.InMenu || car.OnFoot) && !Paused) Release(); return; }
            if (!done) Buttons();
            // Texting is first person only: the view cuts inside until the phone is back where it lives.
            bool inside = Sim.Eyes != Phone.Look.Road || Sim.Where == Phone.Spot.Hand;
            if (inside && !car.Cockpit && !cut) { cut = true; car.SetCockpit(true); }
            else if (cut && inside && !car.Cockpit) { cut = false; Sim.LookUp(); Sim.Hold(); } // you asked for the other camera: that puts it away
            else if (cut && !inside) { cut = false; if (car.Cockpit) car.SetCockpit(false); }

            var eye = car.Eye; Vector3 at = default; float want = 0f;
            switch (Sim.Eyes) { case Phone.Look.Phone: at = eye + new Vector3(.10f, -.20f, .345f); want = 1f; break; case Phone.Look.Floor: at = eye + new Vector3(.10f, -.80f, .42f); want = 1f; break; case Phone.Look.Dash: at = car.Dash.ScreenAt; want = .95f; break; }
            car.LookDown("phone", want, at);
            Lean = Mathf.MoveTowards(Lean, Sim.Eyes == Phone.Look.Dash ? 1f : 0f, Time.deltaTime / .3f); Up = Mathf.MoveTowards(Up, Sim.Eyes == Phone.Look.Phone ? 1f : Sim.Where == Phone.Spot.Hand ? .16f : 0f, Time.deltaTime / .22f);
            if (Sim.InHand) car.TakeHand("phone"); else car.FreeHand("phone");
            if (Sim.Talking != ducked) { ducked = Sim.Talking; car.Radio?.Duck("phone", ducked); }
            if (lines.Count > 0 && Time.time >= sayNext && car.Trip != null) { var l = lines.Dequeue(); sayNext = Time.time + l.seconds; car.Trip.Speak(l.who, l.line, l.seconds + .3f); }
            view.Update();
        }
        bool Paused => Time.timeScale == 0f;

        void Buttons()
        {
            if (car.TalkingToOfficer) { downAt = oneAt = -1f; held = false; if (Sim.Eyes != Phone.Look.Road && !Sim.OwnLook) Sim.LookUp(); return; } // manners
            var k = Keyboard.current; var pad = Gamepad.current; float now = Time.unscaledTime;
            bool press = k != null && k.mKey.wasPressedThisFrame || pad != null && pad.selectButton.wasPressedThisFrame || Wheel.Pressed(Wheel.Phone), down = k != null && k.mKey.isPressed || pad != null && pad.selectButton.isPressed || Wheel.Held(Wheel.Phone);
            if (press)
            {
                if (now - tapAt < .4f && pad != null && pad.selectButton.wasPressedThisFrame && Sim.Where != Phone.Spot.Passenger && car.Passenger != null) { tapAt = -9f; Pass(); }
                else { downAt = now; held = Sim.Eyes != Phone.Look.Road; if (held) { Sim.Tap(); tapAt = now; } } // looking up never waits
            }
            if (down && downAt >= 0f && now - downAt > .38f) { downAt = -1f; if (!held || Sim.Where == Phone.Spot.Hand) Sim.Hold(); held = false; }
            else if (!down && downAt >= 0f) { downAt = -1f; if (!held) { Sim.Tap(); tapAt = now; } held = false; }

            if (k != null)
            {
                for (int i = 0; i < Phone.Most; i++) if (Digit(k, i + 1).wasPressedThisFrame) if (Sim.Choices().Count > 0) Choose(i + 1);
                if (oneAt >= 0f && !k.digit0Key.isPressed && !k.numpad0Key.isPressed) oneAt = -1f;
                if (oneAt >= 0f && now - oneAt > .55f) { oneAt = -1f; if (Sim.Eyes == Phone.Look.Road) Pass(); }
                if (Steering) { if (k.leftArrowKey.wasPressedThisFrame || k.aKey.wasPressedThisFrame) Choose(1); else if (k.rightArrowKey.wasPressedThisFrame || k.dKey.wasPressedThisFrame) Choose(2); }
                if (k.digit0Key.wasPressedThisFrame || k.numpad0Key.wasPressedThisFrame) { if (Sim.Eyes == Phone.Look.Road) oneAt = now; Sim.Back(); } // held with your eyes on the road, 0 hands it to Sam (1 to 8 are gestures)
            }
            int n = HasButtons ? Sim.Choices().Count : 0; Cursor = n == 0 ? 0 : Mathf.Clamp(Cursor, 0, n - 1); if (!HasButtons) return;
            if (pad != null && pad.leftShoulder.isPressed) pad = null; // that's the radio's d-pad
            if (Steering) { if (pad != null && pad.dpad.left.wasPressedThisFrame || Wheel.Pressed(Wheel.SignalLeft)) Choose(1); else if (pad != null && pad.dpad.right.wasPressedThisFrame || Wheel.Pressed(Wheel.SignalRight)) Choose(2); if (pad != null && pad.buttonEast.wasPressedThisFrame || Wheel.Pressed(Wheel.Hazards)) Sim.Back(); return; }
            bool up = pad != null && pad.dpad.up.wasPressedThisFrame || Wheel.Pressed(Wheel.SignalLeft), next = pad != null && pad.dpad.down.wasPressedThisFrame || Wheel.Pressed(Wheel.SignalRight);
            if (n > 0 && (up || next)) Cursor = (Cursor + (next ? 1 : n - 1)) % n;
            if (n > 0 && (pad != null && pad.buttonWest.wasPressedThisFrame || Wheel.Pressed(Wheel.HighBeams))) { Choose(Cursor + 1); Cursor = 0; }
            if (pad != null && pad.buttonEast.wasPressedThisFrame || Wheel.Pressed(Wheel.Hazards)) Sim.Back();
        }
        /// <summary>A game is running: the car isn't going anywhere, so left and right are the game's.</summary>
        public bool Steering => Sim.Eyes == Phone.Look.Phone && !Sim.OwnLook && !Sim.Moving && (Sim.On == Phone.Page.Tailback && Sim.Game != null && !Sim.Game.Over || Sim.On == Phone.Page.Horde && Sim.Horde != null && Sim.Horde.Playing);
        static UnityEngine.InputSystem.Controls.KeyControl Digit(Keyboard k, int n) => n == 1 ? k.digit1Key : n == 2 ? k.digit2Key : n == 3 ? k.digit3Key : n == 4 ? k.digit4Key : k.digit5Key;

        void Choose(int n) { if (Sim.Where == Phone.Spot.Passenger) SamAt = Time.time; Sim.Choose(n); car.Dash.Dirty(); }
        void Pass() { Sim.Pass(); SamAt = Time.time; }

        /// <summary>The key each driver's own need is on, for the one whose need is the phone; and the tests.</summary>
        public void Press() { if (Awake_ && !done) Sim.Tap(); }
        public void Press(int n) { if (Awake_ && !done) Choose(n); }

        public string Status() => Sim == null ? "no phone" : Sim.Status() + $"\n  playstyle {Playstyles.Now.Name(Playstyles.Now.Current)}, dash {(car.Dash.Has ? car.Dash.Broken ? "broken" : "lit" : "none")}, on it {(car.Dash.Showing == view.Page ? "the phone" : "the radio")}, hand {(car.HandBy == "" ? "free" : car.HandBy)}, eyes off {car.EyesOff:F2}, up {Up:F2}, drawn over the view {(PhoneView.Flat ? "yes" : "no")}, painted {(view.Screen != null ? "yes" : "no")}, lines waiting {lines.Count}" + (Ending == "" ? "" : $"\n  ending from {EndingFrom}: {Ending}");
    }
}
