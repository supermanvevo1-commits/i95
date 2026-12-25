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
            Away = 0f; Spot = null; greeted = warned = false; stepped = 0f; car.Radio?.Duck("foot", true); car.Flash("Enter by the car gets back in", 3f);
            if (car.chaseCamera != null) car.chaseCamera.nearClipPlane = .05f;
        }

        void GetIn()
        {
            StopWalking(); if (Visit == null || Visit.Bag.Count == 0) return;
            // What's in the bag, one after the other; the last word is the best one.
            string said = ""; foreach (int i in Visit.Bag) { var g = StoreVisit.Goods[i]; if (g.What == "ticket") continue; string now = Use(g.What, g.Name, g.Strength); if (said == "" || now.Contains("Exactly") || g.What == "tape") said = now; }
            Visit.Bag.Clear(); if (said != "") car.Flash(said, 3f);
        }

        /// <summary>Back behind the wheel, however it came about.</summary>
        void StopWalking() { if (Me == null) return; Me = null; Spot = null; Talker = null; Away = 0f; car.Radio?.Duck("foot", false); car.SetCockpit(car.Cockpit); }

        void Walk(Keyboard k, Gamepad pad)
        {
            float dt = Time.deltaTime; string test = testKey; testKey = "";
            if (Away > 0f) { Away -= dt; if (Away <= 0f) { used = true; Use("snack", "", .6f); car.Flash("Much better.", 2f); } return; }
            float ahead = 0f, side = 0f; bool hurry = false; var mouse = Mouse.current;
            if (k != null) { if (k.wKey.isPressed || k.upArrowKey.isPressed) ahead += 1f; if (k.sKey.isPressed || k.downArrowKey.isPressed) ahead -= 1f; if (k.dKey.isPressed || k.rightArrowKey.isPressed) side += 1f; if (k.aKey.isPressed || k.leftArrowKey.isPressed) side -= 1f; hurry = k.leftShiftKey.isPressed; }
            var look = mouse != null && Cursor.lockState == CursorLockMode.Locked ? mouse.delta.ReadValue() * .09f : Vector2.zero;
            if (pad != null) { var st = pad.leftStick.ReadValue(); ahead += st.y; side += st.x; look += pad.rightStick.ReadValue() * (170f * dt); hurry |= pad.leftStickButton.isPressed; }
            Me.Yaw = Mathf.Repeat(Me.Yaw + look.x, 360f); Me.Pitch = Mathf.Clamp(Me.Pitch + look.y, -70f, 70f);
            var store = Here.Store; bool wasIn = Me.Indoors; Me.Step(dt, Pumping ? 0f : ahead, Pumping ? 0f : side, hurry, car.Sim); bool isIn = Me.Indoors;
            if (Me.Walked - stepped > (hurry ? 1.05f : .74f)) { stepped = Me.Walked; Play(Footstep, isIn ? .22f : .3f); }
            if (isIn && !wasIn) { Play(ArcadeSounds.Chime, .3f); if (Banned) Clerk("banned"); else if (!greeted) { greeted = true; Clerk(News()); } }
            // At the door with something in your hands: once, they say so. Out past it, you've stolen it.
            if (isIn && Visit.Hands.Count > 0 && Me.Lat < store.FrontLat + 1.7f && Mathf.Abs(Me.S - store.DoorS) < 1.6f) { if (!warned) { warned = true; Clerk("door"); } }
            if (wasIn && !isIn && Visit.Hands.Count > 0) WalkedOut();
            var truck = Here.TruckSpot; Spot = isIn ? store.At(Me.S, Me.Lat) : truck != null && (Me.S - truck.S) * (Me.S - truck.S) + (Me.Lat - truck.Lat) * (Me.Lat - truck.Lat) < truck.Reach * truck.Reach ? truck : null;
            if (crowd == null || Time.frameCount % 30 == 0) { var view = car.GetComponent<SiteView>(); crowd = view != null ? view.CrowdAt(Here) : null; }
            var near = Spot == null && crowd != null && crowd.Crowd != null ? crowd.Crowd.Near(Me.S, Me.Lat, Me.Yaw) : null; if (near != Talker) { Talker = near; TalkerName = near != null ? crowd.NameOf(near) : ""; }

            int pick = test.Length == 1 && test[0] >= '1' && test[0] <= '9' ? test[0] - '1' : k == null ? -1 : k.digit1Key.wasPressedThisFrame ? 0 : k.digit2Key.wasPressedThisFrame ? 1 : k.digit3Key.wasPressedThisFrame ? 2 : -1;
            bool use = test == "e" || k != null && k.eKey.wasPressedThisFrame, padUse = pad != null && pad.buttonSouth.wasPressedThisFrame, back = k != null && k.backspaceKey.wasPressedThisFrame || pad != null && pad.dpad.left.wasPressedThisFrame;
            if (pad != null) { if (pad.dpad.up.wasPressedThisFrame) pick = 0; if (pad.dpad.right.wasPressedThisFrame) pick = 1; if (pad.dpad.down.wasPressedThisFrame) pick = 2; }
            if (back && Visit.PutBack(out string put)) car.Flash("Put back: " + put, 1.5f);
            if (Spot != null) At(Spot, pick, use || padUse); else if (Talker != null && (use || padUse) && !(ByCar && AtPump)) { Customer(Talker, TalkerName, News(), "c_"); return; }
            bool enter = k != null && (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame) || pad != null && pad.leftShoulder.wasPressedThisFrame;
            if ((enter || (use || padUse) && Spot == null) && ByCar && !Pumping) GetIn();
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
                car.Trip.Earn(-g.Price); Play(ArcadeSounds.Count, .4f); Say(pick == 0 ? "truckplate" : "thanks", spot.Name); return;
            }
            if (pick >= 0 && Banned) { Clerk("banned"); return; }
            if (pick >= 0 && pick < goods.Count) { var g = StoreVisit.Goods[goods[pick]]; if (Visit.Take(goods[pick])) { car.Flash(g.Name, 1.2f); Play(ArcadeSounds.Move, .25f); } else car.Flash("Your hands are full", 1.5f); }
            if (spot.Kind != SpotKind.Counter) return;
            if (pick == goods.Count && Pump != null && !car.Trip.CompanyFuel) { Visit.GasInside = !Visit.GasInside; Clerk(Visit.GasInside ? "gas" : "nogas"); }
            if (!use) return; if (Banned) { Clerk("banned"); return; }
            if (Visit.Hands.Count == 0) { Clerk(News()); return; }
            int tickets = 0; foreach (int i in Visit.Hands) if (StoreVisit.Goods[i].What == "ticket") tickets++;
            if (!Visit.Pay(car.Trip.Money, out float cost)) { Clerk("short"); return; }
            car.Trip.Earn(-cost); Play(ArcadeSounds.Count, .4f); warned = false; Clerk("thanks");
            for (; tickets > 0; tickets--) { int won = StoreVisit.Scratch(Random.value); if (won > 0) car.Trip.Earn(won); car.Flash(won >= 50 ? $"The ticket pays ${won}!" : won > 0 ? $"The ticket wins ${won}" : "Nothing on the ticket", 3f); if (won >= 50) Play(ArcadeSounds.Chime, .6f); }
        }

        void WalkedOut()
        {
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
            cam.transform.SetPositionAndRotation(at, ahead); cam.fieldOfView = car.BaseFov + 4f;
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
        void Play(AudioClip clip, float volume) { if (feet == null) { feet = gameObject.AddComponent<AudioSource>(); feet.spatialBlend = 0f; feet.playOnAwake = false; } feet.PlayOneShot(clip, volume); }

        // ---------------------------------------------------------------- tests
        public string TestFoot(string[] a)
        {
            float F(int i, float or = 0f) => a.Length > i && float.TryParse(a[i], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v) ? v : or; string what = a.Length > 2 ? a[2] : "status";
            if (what == "out") { if (Here == null) return "ERROR stop at a gas station first (lot ives_gas 0)"; if (Me == null) GetOut(); }
            else if (what == "in") { if (Me != null) GetIn(); }
            else if (what == "skim") { if (Pump == null) return "ERROR not at a pump"; skimmed = Pump; }
            else if (Me != null && what == "at") { Me = new OnFoot(Here, Here.Store.DoorS + F(3), Here.Store.FrontLat + F(4), F(5, Me.Yaw)); }
            else if (Me != null && what == "press") testKey = a.Length > 3 ? a[3] : "";
            return Me == null ? "in the car" : System.FormattableString.Invariant($"on foot u={Me.S - Here.Store.DoorS:F1} v={Me.Lat - Here.Store.FrontLat:F1} yaw={Me.Yaw:F0} indoors={Me.Indoors} spot={(Spot != null ? Spot.Name : "-")} hands={Visit.Hands.Count} ${Visit.Total:F2} bag={Visit.Bag.Count} spent={Visit.Spent:F2} stolen={Visit.Stolen:F2} bycar={ByCar} gasInside={Visit.GasInside} banned={Banned} says=\"{lastSaid}\"");
        }
    }
}
