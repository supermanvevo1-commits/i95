using System.Collections.Generic;
using SurviveI95.Sim;
using SurviveI95.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SurviveI95.Game
{
    /// <summary>
    /// Out of the car at a gas station (10.8): walk the lot, go in, pick things up, pay the clerk, borrow the restroom key, or
    /// walk out without paying and see what happens. W A S D and the mouse, Shift to hurry, 1 to 3 to pick something up, E to pay
    /// or use something, Backspace to put something back, Enter by the car to get in. You eat and drink in the car.
    /// </summary>
    public partial class GasStop
    {
        public OnFoot Me { get; private set; }
        public StoreVisit Visit { get; private set; }
        /// <summary>What's within reach right now.</summary>
        public StoreSpot Spot { get; private set; }
        /// <summary>Somebody near enough to talk to, and what they're called.</summary>
        public Customer Talker { get; private set; } public string TalkerName { get; private set; } = "";
        CrowdView crowd;
        /// <summary>In the restroom: seconds left.</summary>
        public float Away { get; private set; } public const float RestroomTime = 7f;
        /// <summary>Close enough to the car to get in, and to the pump to use it.</summary>
        public bool ByCar => Me != null && car.Sim.ToCar(Me.S, Me.Lat) < 1.1f;
        public bool AtPump => Me == null || Pump != null && Mathf.Abs(Me.S - Pump.S) < 3.6f && Mathf.Abs(Me.Lat - Pump.Lat) < 3.6f;
        /// <summary>The clerk's words now, for their face and hands.</summary>
        public float ClerkUntil { get; private set; }
        public bool Banned => Here != null && banned.Contains(Here);
        readonly HashSet<RouteSite> banned = new HashSet<RouteSite>(); bool greeted, warned, used; float stepped; string testKey = "";
        const float Eye = 1.64f;

        void GetOut()
        {
            Me = OnFoot.GetOut(car.Sim); if (Me == null) { car.Flash("No room to open the door here", 2f); return; }
            Away = 0f; Spot = null; greeted = warned = false; stepped = 0f; car.Radio?.Duck("foot", true); car.Flash("Enter by the car gets back in  ·  V changes the view", 3.5f); Body.Begin(Me);
            if (car.chaseCamera != null) car.chaseCamera.nearClipPlane = .05f;
        }

        void GetIn()
        {
            StopWalking(); if (Scratch.Cards.Count > 0) { int won = Scratch.AllOfThem(); car.Flash(won > 0 ? $"Scratched the rest in the car: ${won}" : "Scratched the rest in the car. Nothing", 3.5f); }
            if (Visit == null || Visit.Bag.Count == 0) return;
            // What's in the bag, one after the other; the last word is the best one. What isn't for you, or isn't food, goes in the trunk.
            string said = ""; int stowed = 0; foreach (int i in Visit.Bag) { var g = StoreVisit.Goods[i]; if (g.What == "ticket") continue; bool fix = g.What == "tape" && car.Sim.Damage > .1f; if (!g.Eaten && !fix || car.Trip.Wants(g.id)) { car.Trip.Trunk.Add(g.id); stowed++; continue; } string now = Use(g.What, g.Name, g.Strength); if (said == "" || now.Contains("Exactly") || g.What == "tape") said = now; }
            Visit.Bag.Clear(); if (stowed > 0) said += (said != "" ? "  ·  " : "") + (car.Sim.IsBike ? "In the backpack: " : "In the trunk: ") + stowed; if (said != "") car.Flash(said, 3f);
        }

        /// <summary>Back behind the wheel, however it came about.</summary>
        void StopWalking() { if (Me == null) return; Me = null; Spot = null; Talker = null; Shelf.Away(); Body.End(); Scratch.Close(); ringing = false; Visit?.Unring(); Away = 0f; car.Radio?.Duck("foot", false); car.SetCockpit(car.Cockpit); }

        void Walk(Keyboard k, Gamepad pad)
        {
            float dt = Time.deltaTime; string test = testKey; testKey = ""; if (k != null && k.vKey.wasPressedThisFrame) WalkBody.Behind = !WalkBody.Behind;
            if (Body.In >= 1f) { GetIn(); return; }
            if (Scratch.Open) { Me.Step(dt, 0f, 0f, false, car.Sim); return; } if (test == "t" || k != null && k.tKey.wasPressedThisFrame) { if (Scratch.Cards.Count > 0) { Scratch.Take(); return; } }
            if (Away > 0f) { Away -= dt; if (Away <= 0f) { used = true; Use("snack", "", .6f); car.Flash("Much better.", 2f); } return; }
            float ahead = 0f, side = 0f; bool hurry = false; var mouse = Mouse.current;
            if (k != null) { if (k.wKey.isPressed || k.upArrowKey.isPressed) ahead += 1f; if (k.sKey.isPressed || k.downArrowKey.isPressed) ahead -= 1f; if (k.dKey.isPressed || k.rightArrowKey.isPressed) side += 1f; if (k.aKey.isPressed || k.leftArrowKey.isPressed) side -= 1f; hurry = k.leftShiftKey.isPressed; }
            var look = mouse != null && Cursor.lockState == CursorLockMode.Locked ? mouse.delta.ReadValue() * .09f : Vector2.zero;
            if (pad != null) { var st = pad.leftStick.ReadValue(); ahead += st.y; side += st.x; look += pad.rightStick.ReadValue() * (170f * dt); hurry |= pad.leftStickButton.isPressed; }
            Me.Yaw = Mathf.Repeat(Me.Yaw + look.x, 360f); Me.Pitch = Mathf.Clamp(Me.Pitch + look.y, -70f, 70f);
            var store = Here.Store; bool wasIn = Me.Indoors; if (testPath.Count > 0) // a test walks itself: to each point in turn, then turns the way it was told
            {
                var goal = testPath[0]; float ds = store0().DoorS + goal.x - Me.S, dl = store0().FrontLat + goal.y - Me.Lat, d = Mathf.Sqrt(ds * ds + dl * dl); if (d < .18f) { if (testPath.Count > 1) testPath.RemoveAt(0); else { Me.Yaw = Mathf.SmoothDampAngle(Me.Yaw, goal.z, ref testTurn, .32f, 150f, dt); Me.Pitch = Mathf.SmoothDamp(Me.Pitch, goal.w, ref testTilt, .30f, 60f, dt); if (Mathf.Abs(Mathf.DeltaAngle(Me.Yaw, goal.z)) < 1f && Mathf.Abs(Me.Pitch - goal.w) < 1f) testPath.RemoveAt(0); } }
                else { float a = Mathf.Atan2(dl, ds) * Mathf.Rad2Deg; Me.Yaw = Mathf.SmoothDampAngle(Me.Yaw, a, ref testTurn, .30f, 150f, dt); Me.Pitch = Mathf.SmoothDamp(Me.Pitch, -4f, ref testTilt, .4f, 40f, dt); // walks where it is going, looks round after
                    float off = Mathf.DeltaAngle(Me.Yaw, a) * Mathf.Deg2Rad; ahead = Mathf.Cos(off); side = Mathf.Sin(off); hurry = testRun; } StorePlan store0() => Here.Store;
            }
            if (Body.Approach(Me, dt, ref ahead)) { side = 0f; hurry = false; }
            if (Me.Others == null) Me.Others = new List<Vector2>(); Me.Others.Clear(); if (crowd != null && crowd.Crowd != null) foreach (var c in crowd.Crowd.People) if (!c.InCar && c.Up == 0f) Me.Others.Add(new Vector2(c.S, c.Lat)); Trouble.Standing(Me.Others);
            bool still = Pumping || Body.Busy || Wild.Petting; Me.Step(dt, still ? 0f : ahead, still ? 0f : side, hurry, car.Sim); bool isIn = Me.Indoors;
            if (Me.Walked - stepped > (hurry ? 1.05f : .74f)) { stepped = Me.Walked; Play(Footstep, isIn ? .22f : .3f); }
            if (isIn && !wasIn) { Play(ArcadeSounds.Chime, .3f); if (Banned) Clerk("banned"); else if (!greeted) { greeted = true; Clerk(News()); } }
            // At the door with something in your hands: once, they say so. Out past it, you've stolen it.
            Shelf.Look(Here, Me, Eye); if (Visit.Rung.Count + Visit.Mat.Count > 0 && !AtCounter(store)) { Visit.Unring(); ringing = false; }
            if (isIn && Visit.Hands.Count > 0 && Me.Lat < store.FrontLat + 1.7f && Mathf.Abs(Me.S - store.DoorS) < 1.6f) { if (!warned) { warned = true; Clerk("door"); } }
            if (wasIn && !isIn && Visit.Hands.Count > 0) WalkedOut();
            var truck = Here.TruckSpot; Spot = isIn ? store.At(Me.S, Me.Lat) : truck != null && (Me.S - truck.S) * (Me.S - truck.S) + (Me.Lat - truck.Lat) * (Me.Lat - truck.Lat) < truck.Reach * truck.Reach ? truck : null;
            if (crowd == null || Time.frameCount % 30 == 0) { var view = car.GetComponent<SiteView>(); crowd = view != null ? view.CrowdAt(Here) : null; }
            var near = Spot == null && crowd != null && crowd.Crowd != null ? crowd.Crowd.Near(Me.S, Me.Lat, Me.Yaw) : null; if (near != Talker) { Talker = near; TalkerName = near != null ? crowd.NameOf(near) : ""; }

            int pick = test.Length == 1 && test[0] >= '1' && test[0] <= '9' ? test[0] - '1' : k == null ? -1 : k.digit1Key.wasPressedThisFrame ? 0 : k.digit2Key.wasPressedThisFrame ? 1 : k.digit3Key.wasPressedThisFrame ? 2 : k.digit4Key.wasPressedThisFrame ? 3 : k.digit5Key.wasPressedThisFrame ? 4 : k.digit6Key.wasPressedThisFrame ? 5 : k.digit7Key.wasPressedThisFrame ? 6 : -1;
            bool use = test == "e" || k != null && k.eKey.wasPressedThisFrame, padUse = pad != null && pad.buttonSouth.wasPressedThisFrame, back = k != null && k.backspaceKey.wasPressedThisFrame || pad != null && pad.dpad.left.wasPressedThisFrame;
            if (pad != null) { if (pad.dpad.up.wasPressedThisFrame) pick = 0; if (pad.dpad.right.wasPressedThisFrame) pick = 1; if (pad.dpad.down.wasPressedThisFrame) pick = 2; }
            if (back && Visit.PutBack(out int put)) { Shelf.PutBack(); Play(ArcadeSounds.Move, .2f); car.Flash("Put back: " + StoreVisit.Goods[put].Name, 1.5f); }
            if ((use || padUse) && Trouble.Offer != "" && Trouble.Do()) return;
            if ((use || padUse) && Shelf.Aimed >= 0) { if (Banned) Clerk("banned"); else if (Visit.Take(Shelf.AimedGood)) { Shelf.Take(); Play(Rustle, .5f); } else car.Flash("The basket is full", 1.5f); return; }
            Ring();
            if (!Me.Indoors && Spot == null && pick >= 0 && Pump != null && AtPump) { var g = Grades; if (pick < g.Count && g[pick] != Grade) { Grade = g[pick]; Play(ArcadeSounds.Move, .3f); } return; }
            if ((use || padUse) && Trouble.Do() || (use || padUse) && !Me.Indoors && Wild.Do()) return;
            if (Spot != null) At(Spot, pick, use || padUse); else if (Talker != null && (use || padUse) && !(ByCar && AtPump)) { Customer(Talker, TalkerName, News(), "c_"); return; }
            bool enter = k != null && (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame) || pad != null && pad.leftShoulder.wasPressedThisFrame;
            if ((enter || (use || padUse) && Spot == null) && ByCar && !Pumping && Body.Leave()) { }
        }

        void At(StoreSpot spot, int pick, bool use)
        {
            if (spot.Kind == SpotKind.Restroom)
            {
                if (!use) return;
                if (used) car.Flash("You just went.", 1.5f); else if (Banned) Clerk("banned"); else if (!Visit.Customer) Clerk("key"); else if (Visit.Hands.Count > 0) Clerk("payfirst"); else Away = RestroomTime;
                return;
            }
            var goods = StoreVisit.On(spot.Kind);
            if (spot.Kind == SpotKind.Truck)
            {
                if (pick < 0 || pick >= goods.Count) { if (use) Say("truck", spot.Name); return; } var g = StoreVisit.Goods[goods[pick]]; if (!Visit.PayAtTruck(goods[pick], car.Trip.Money)) { Say("truckshort", spot.Name); return; }
                car.Trip.Earn(-Visit.PriceOf(goods[pick])); Play(ArcadeSounds.Count, .4f); Say(pick == 0 ? "truckplate" : "thanks", spot.Name); return;
            }
            if (pick >= 0 && Banned) { Clerk("banned"); return; }
            if (pick >= 0 && pick < goods.Count) { var g = StoreVisit.Goods[goods[pick]]; if (Visit.Take(goods[pick])) { Shelf.Handed(); car.Flash(g.Name, 1.2f); Play(ArcadeSounds.Move, .25f); } else car.Flash("The basket is full", 1.5f); }
            if (spot.Kind != SpotKind.Counter) return;
            if (pick == goods.Count && Pump != null && !car.Trip.CompanyFuel) { Visit.GasInside = !Visit.GasInside; Clerk(Visit.GasInside ? "gas" : "nogas"); }
            if (!use) return; if (Banned) { Clerk("banned"); return; }
            if (ringing) return; if (Visit.Hands.Count > 0 || Visit.Mat.Count > 0) { ringing = true; scanFrom = -1f; ringAt = Time.time + .1f; Clerk("ringup"); return; }
            if (Visit.Rung.Count == 0) { Clerk(News()); return; }
            var tickets = Visit.Rung.FindAll(i => StoreVisit.Goods[i].What == "ticket");
            if (!Visit.Pay(car.Trip.Money, out float cost)) { Clerk("short"); return; }
            car.Trip.Earn(-cost); Shelf.Keep(); Play(ArcadeSounds.Count, .4f); warned = false; Clerk("thanks");
            foreach (int i in tickets) Scratch.Add(i); if (tickets.Count > 0) car.Flash("T  scratches your ticket" + (tickets.Count > 1 ? "s" : ""), 4f);
        }

        bool AtCounter(StorePlan store) { var c = store.Spots.Find(p => p.Kind == SpotKind.Counter); return c != null && (Me.S - c.S) * (Me.S - c.S) + (Me.Lat - c.Lat) * (Me.Lat - c.Lat) < (c.Reach + .7f) * (c.Reach + .7f); }

        // One thing at a time over the scanner, and a look at your ID for what needs one.
        bool ringing; float ringAt; public bool Ringing => ringing;
        void Ring()
        {
            var view = car.GetComponent<SiteView>(); if (view != null && Me.Indoors) view.Till(Here, Visit.Rung.Count > 0 ? "$" + Visit.RungUp.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) : "WELCOME");
            if (!ringing || Time.time < ringAt) return;
            if (Visit.Hands.Count > 0) { Body.Lay(Shelf.MatPoint(Visit.Rung.Count + Visit.Mat.Count)); Visit.Put(); Play(ArcadeSounds.Move, .2f); ringAt = Time.time + .24f; return; }
            if (scanFrom < 0f) { if (Visit.Mat.Count == 0) { ringing = false; Clerk(Visit.RungUp > 40f ? "totalbig" : "total"); return; } var g = StoreVisit.Goods[Visit.Mat[0]]; int years = car.Life != null && car.Life.Who != null ? car.Life.Who.age : 29; if (g.age > 0 && !Visit.Carded) { Visit.Carded = true; Clerk(years >= 55 ? "cardold" : "card"); ringAt = Time.time + 2.2f; return; } scanFrom = Time.time; beeped = false; } // everyone who drives here is over 21, so the ID is only ever a moment
            float at = Scan; if (!beeped && at > .52f) { beeped = true; Play(Beep, .35f); } if (at >= 1f) { Visit.Ring(); scanFrom = -1f; }
        }
        float scanFrom = -1f; bool beeped; public const float ScanTime = .95f;
        /// <summary>How far the clerk is with the first thing on the mat: a hand goes to it, over the scanner at the half, into the bag. -1 when not at it.</summary>
        public float Scan => ringing && scanFrom >= 0f ? Mathf.Clamp01((Time.time - scanFrom) / ScanTime) : -1f;
        /// <summary>Tickets waiting to be scratched.</summary>
        public ScratchView Scratch { get; private set; }

        static AudioClip thud, click;
        /// <summary>A car door shutting, and its latch letting go.</summary>
        static AudioClip DoorThud { get { if (thud != null) return thud; const int hz = 22050, n = 7000; var d = new float[n]; var r = new System.Random(2); float a = 0f; for (int i = 0; i < n; i++) { float t = i / (float)hz; a += ((float)r.NextDouble() * 2f - 1f - a) * .25f; d[i] = (Mathf.Sin(2f * Mathf.PI * (92f - 60f * t) * t) * Mathf.Exp(-t * 22f) * .8f + a * Mathf.Exp(-t * 60f) * 1.1f) * Mathf.Clamp01(t * 1500f); } thud = AudioClip.Create("Door", n, 1, hz, false); thud.SetData(d, 0); return thud; } }
        static AudioClip DoorClick { get { if (click != null) return click; const int hz = 22050, n = 2600; var d = new float[n]; var r = new System.Random(3); for (int i = 0; i < n; i++) { float t = i / (float)hz; float hit = Mathf.Exp(-t * 170f) + .7f * Mathf.Exp(-Mathf.Abs(t - .045f) * 260f); d[i] = ((float)r.NextDouble() * 2f - 1f) * hit * .4f + Mathf.Sin(2f * Mathf.PI * 1300f * t) * hit * .15f; } click = AudioClip.Create("Latch", n, 1, hz, false); click.SetData(d, 0); return click; } }
        static AudioClip beep, rustle;
        /// <summary>The scanner.</summary>
        static AudioClip Beep { get { if (beep != null) return beep; const int hz = 22050, n = 2400; var d = new float[n]; for (int i = 0; i < n; i++) { float t = i / (float)hz; d[i] = Mathf.Sin(2f * Mathf.PI * 1960f * t) * .5f * Mathf.Clamp01(t * 900f) * Mathf.Clamp01((n - i) / 260f); } beep = AudioClip.Create("Beep", n, 1, hz, false); beep.SetData(d, 0); return beep; } }
        /// <summary>A packet coming off a shelf.</summary>
        static AudioClip Rustle { get { if (rustle != null) return rustle; const int hz = 22050, n = 5200; var d = new float[n]; var r = new System.Random(5); float a = 0f, e = 0f; for (int i = 0; i < n; i++) { float t = i / (float)n; if (r.NextDouble() < .012) e = .4f + .6f * (float)r.NextDouble(); e *= .992f; float w = (float)r.NextDouble() * 2f - 1f; a += (w - a) * .55f; d[i] = (w - a) * e * Mathf.Sin(t * Mathf.PI) * .7f; } rustle = AudioClip.Create("Rustle", n, 1, hz, false); rustle.SetData(d, 0); return rustle; } }

        void WalkedOut()
        {
            Shelf.Keep(); ringing = false;
            float worth = Visit.WalkOut(); banned.Add(Here); Clerk("stolen");
            // Most clerks read the plate and call it in; some aren't paid enough to care.
            var road = car.Traffic != null ? car.Traffic.Sim : null; if (Random.value < .65f && road != null) road.ReportTheft(car.Sim.RouteS); car.Flash($"You didn't pay for that (${worth:0.00})", 3f);
        }

        // ---------------------------------------------------------------- what the clerk says
        [System.Serializable] class Line { public string on; public string[] say; } [System.Serializable] class Words { public Line[] lines; }
        static Words words; string lastSaid = "";

        /// <summary>What a clerk would bring up first: whatever is really going on, on the road, with your car or in the store.</summary>
        string News()
        {
            var road = car.Traffic != null ? car.Traffic.Sim : null; float at = car.Sim.RouteS;
            if (road != null) { if (road.Wanted) return "wanted"; foreach (var f in road.Fires) if (!f.Out && Mathf.Abs(f.S - at) < 12000f) return f.S > at ? "fire" : "firebehind"; }
            if (car.Sim.Damage > .4f) return "wreck"; if (Tampered(Pump) && Random.value < .5f) return "skimmer";
            if (road != null) { int wrecks = 0; foreach (var c in road.Cars) if (c.Wrecked && c.S > at) wrecks++; if (wrecks > 0) return "crash"; }
            if (car.IsBike) return "bike"; if (car.Haul != null && car.Haul.On) return "trucker"; if (Station.Stock < GasStation.Capacity * .22f) return "low"; if (Station.Stock > GasStation.Capacity * .7f) return "full";
            return car.Night > .5f ? "night" : "day";
        }

        void Clerk(string on) { float said = Say(on, "Clerk"); if (said > 0f) ClerkUntil = Time.time + 1.4f + said * .045f; }

        /// <summary>A customer has something to say: about the news, or about your driving. kind: which set of lines ("c_" is small talk).</summary>
        public void Customer(Customer c, string name, string on, string kind = "")
        {
            float said = Say(kind + on, name); if (said <= 0f && kind != "") said = Say(kind + "day", name); if (said > 0f && crowd != null && crowd.Crowd != null) c.TalkUntil = crowd.Crowd.Clock + 1.2f + said * .045f;
        }

        /// <summary>One of the lines for this, said by this person. Returns its length, 0 if there's nothing to say.</summary>
        float Say(string on, string who)
        {
            if (words == null) { var file = Resources.Load<TextAsset>("Data/clerks"); words = file != null ? JsonUtility.FromJson<Words>(file.text) : new Words { lines = new Line[0] }; }
            foreach (var l in words.lines)
            {
                if (l.on != on || l.say.Length == 0) continue; string say = l.say[Random.Range(0, l.say.Length)]; if (say == lastSaid) say = l.say[(System.Array.IndexOf(l.say, say) + 1) % l.say.Length]; lastSaid = say;
                say = say.Replace("{price}", Station.Price(false).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)); car.Trip.Speak(who, say, 2f + say.Length * .055f); return say.Length;
            }
            return 0f;
        }

        // ---------------------------------------------------------------- eyes and ears

        /// <summary>The camera, from the player's own eyes.</summary>
        public void See(Camera cam)
        {
            float bob = Mathf.Sin(Me.Walked * Mathf.PI / .74f) * .018f * Mathf.Clamp01(Me.Speed), up = Me.Indoors ? .075f : .045f;
            var at = Here.World(Me.S, Me.Lat, up + Eye + bob); var ahead = Quaternion.LookRotation(Here.Along, Vector3.up) * Quaternion.Euler(-Me.Pitch, Me.Yaw, 0f);
            if (WalkBody.Behind || Body.Busy) Body.See(cam, Here, Here.World(Me.S, Me.Lat, up + Eye), ahead, Time.deltaTime); else Body.Film(cam, at, ahead, Time.deltaTime);
            cam.fieldOfView = car.BaseFov + 4f; Body.Carrying = Visit != null && Visit.Hands.Count > 0; Body.Wants = Shelf.AimedAt; Shelf.Pose(cam, Visit, Me, Body);
        }

        AudioSource feet; static AudioClip footstep;
        static AudioClip Footstep
        {
            get
            {
                if (footstep != null) return footstep; const int hz = 22050, n = 3000; var d = new float[n]; var rng = new System.Random(8); float low = 0f;
                for (int i = 0; i < n; i++) { float t = i / (float)hz; low += ((float)rng.NextDouble() * 2f - 1f - low) * .22f; d[i] = low * Mathf.Exp(-t * 42f) * .9f + low * Mathf.Exp(-Mathf.Abs(t - .055f) * 90f) * .4f; }
                footstep = AudioClip.Create("Footstep", n, 1, hz, false); footstep.SetData(d, 0); return footstep;
            }
        }
        void Play(AudioClip clip, float volume) { if (feet == null) { feet = gameObject.AddComponent<AudioSource>(); feet.spatialBlend = 0f; feet.playOnAwake = false; feet.bypassListenerEffects = true; } feet.PlayOneShot(clip, volume); }

        // ---------------------------------------------------------------- tests
        readonly List<Vector4> testPath = new List<Vector4>(); bool testRun; float testTurn, testTilt;
        public string TestFoot(string[] a)
        {
            float F(int i, float or = 0f) => a.Length > i && float.TryParse(a[i], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v) ? v : or; string what = a.Length > 2 ? a[2] : "status";
            if (what == "out") { if (Here == null) return "ERROR stop at a gas station first (lot ives_gas 0)"; if (Me == null) GetOut(); }
            else if (what == "in") { if (Me != null) GetIn(); }
            else if (what == "leave") { if (Me != null) Body.Leave(); }
            else if (what == "skim") { if (Pump == null) return "ERROR not at a pump"; skimmed = Pump; }
            else if (Me != null && what == "at") { Me = new OnFoot(Here, Here.Store.DoorS + F(3), Here.Store.FrontLat + F(4), F(5, Me.Yaw)); }
            else if (Me != null && what == "find" && a.Length > 3) // stand in front of one of these and look at it
            {
                int i = Shelf.Find(a[3], new Vector2(Me.S, Me.Lat + Here.Half)); if (i < 0) return "ERROR none on the shelves: " + a[3] + " (" + Shelf.Count + " things)"; var it = Shelf.Item(i); float ya = it.Yaw * Mathf.Deg2Rad, back = F(4, .85f); float s = it.At.z - Mathf.Cos(ya) * back, lat = it.At.x - Mathf.Sin(ya) * back - Here.Half; Me = new OnFoot(Here, s, lat, it.Yaw); Me.Pitch = Mathf.Atan2(it.At.y + .08f - (Here.GroundY(s) - Here.Origin.y + .075f + Eye), back) * Mathf.Rad2Deg;
            }
            else if (Me != null && (what == "walk" || what == "run")) { testRun = what == "run"; testPath.Clear(); for (int i = 3; i + 1 < a.Length; i += 2) if (a[i] == "face") { var l = testPath[testPath.Count - 1]; l.z = F(i + 1); l.w = F(i + 2); testPath[testPath.Count - 1] = l; break; } else testPath.Add(new Vector4(F(i), F(i + 1), 0f, 0f)); } // u v [u v ...] [face yaw pitch]
            else if (Me != null && what == "press") testKey = a.Length > 3 ? a[3] : "";
            return Me == null ? "in the car" : System.FormattableString.Invariant($"on foot u={Me.S - Here.Store.DoorS:F1} v={Me.Lat - Here.Store.FrontLat:F1} yaw={Me.Yaw:F0} pitch={Me.Pitch:F0} indoors={Me.Indoors} spot={(Spot != null ? Spot.Name : "-")} aimed={(Shelf.AimedGood >= 0 ? StoreVisit.Goods[Shelf.AimedGood].id : "-")} hands={Visit.Hands.Count} mat={Visit.Mat.Count} rung={Visit.Rung.Count} scratch=[{Scratch.Status()}] ${Visit.Total:F2} bag={Visit.Bag.Count} spent={Visit.Spent:F2} stolen={Visit.Stolen:F2} walking={testPath.Count} busy={Body.Busy} bycar={ByCar} gasInside={Visit.GasInside} banned={Banned} says=\"{lastSaid}\"");
        }
    }
}
