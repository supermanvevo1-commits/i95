using System;
using System.Collections.Generic;
using SurviveI95.Sim;
using SurviveI95.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SurviveI95.Game
{
    /// <summary>
    /// A thin first trip (5b.3): a reason to go, a time you're expected, a partner who says a few lines when something
    /// happens, a destination exit, and an arrival card. A thin wallet: a budget, gas burned by the car's real tank and
    /// mileage, and what the worst thing you did would have cost in Florida (8.1), or
    /// what the stops you did get came to (8.5). The full economy is M9. Trips and the partner's lines are in Resources/Data/trips.json.
    /// </summary>
    public class Trip : MonoBehaviour
    {
        [Serializable] public class Lines { public string on; public string[] say; }
        [Serializable] public class Def
        {
            public string id, kind, goal, to, exit, place, where, partner, leave;
            public float dueMinutes, budget, gasPrice, startFuel;
            public Lines[] lines;
        }
        [Serializable] class File { public Def[] trips; }

        public Def Plan { get; private set; }
        /// <summary>The clock is stopped: the menu is up, or there's nowhere to be (7b).</summary>
        [NonSerialized] public bool Hold;
        DriverSheet who => car != null && car.Life != null ? car.Life.Who : null; // their wallet, tank and how late they leave (7b.3)
        float DueIn => Plan.dueMinutes - (who != null ? who.lateMin : 0f);
        /// <summary>Whose line is showing: the partner's, or the driver's own.</summary>
        public string Speaker { get; private set; }
        /// <summary>The driver says something themselves (7b.3), in the same subtitles.</summary>
        public void Speak(string name, string line, float seconds = 3.5f) { Speaker = name; Line = line; LineUntil = Time.time + seconds; lastSaid = Time.time; }
        PlayerCar car;
        RouteJunction dest; bool missed;
        float leaveMinutes, elapsed, startS;

        // ---- what the HUD shows
        public float Gallons { get; private set; }
        public float GallonsUsed { get; private set; }
        public float TankGal => car.Sim.Car.tankGal > 0f ? car.Sim.Car.tankGal : 15f;
        public float FuelFraction => Mathf.Clamp01(Gallons / TankGal);
        public float Money => (who != null ? who.wallet : Plan.budget) + Extra - FuelPaid - Tolls - Fines - (Arrived && !CompanyFuel ? Mathf.Max(0f, GallonsUsed - Filled) * Plan.gasPrice : 0f);
        /// <summary>Money leaves at the pump, and whatever the tank is short of at the end is counted on arrival (10.5d). Extra: earned
        /// less spent at the counter.</summary>
        public float Extra { get; private set; } public float FuelPaid { get; private set; } public float Filled { get; private set; }
        /// <summary>Driving for a company: it pays for the fuel, and you don't see the bill.</summary>
        [NonSerialized] public bool CompanyFuel;
        public void Earn(float dollars) => Extra += dollars;
        /// <summary>What's in the trunk, by its id in goods.json: an errand's shopping, or something for a breakdown.</summary>
        public readonly List<string> Trunk = new List<string>();
        /// <summary>What somebody asked you to pick up on the way, or null.</summary>
        public Errand Task { get; private set; } float askAt;
        /// <summary>Still needed for the errand.</summary>
        public bool Wants(string id) { if (Task == null || !Task.Told || Task.Outcome != 0) return false; int need = 0, have = 0; foreach (var i in Task.items) if (i == id) need++; foreach (var i in Trunk) if (i == id) have++; return have < need; }
        void Ask(string who, string line) { if (car.Phone != null && !car.IsBike) car.Phone.Alert(who, line); else car.Flash(who + ": " + line, 7f); }
        /// <summary>Tests: ask now, or give this one.</summary>
        public string TestTask(string id) { if (id != "") { for (int i = 0; i < 400 && (Task == null || Task.id != id); i++) Task = Errand.For(who != null ? who.id : "", new System.Random(i)); } if (Task == null) return "no errand"; askAt = elapsed; Task.Told = false; return Task.id + " from " + Task.who + ": " + Task.List; }
        /// <summary>At the door with the shopping, or without it.</summary>
        void HandOver()
        {
            if (Task == null || !Task.Told || Task.Outcome != 0) return; bool all = Task.Have(Trunk) == Task.items.Length; Task.Outcome = all ? 1 : -1; if (!all) return; foreach (var i in Task.items) Trunk.Remove(i); if (Task.tip > 0f) Earn(Mathf.Ceil(Task.Worth) + Task.tip);
        }

        /// <summary>The yard tops the truck up between loads.</summary>
        public void Refuel(float share) => Gallons = Mathf.Max(Gallons, TankGal * share);
        /// <summary>Puts gas in at the pump. False when the tank is full or the money's gone.</summary>
        public bool Fill(float gallons, float price, Fuel kind = Fuel.Regular)
        {
            float g = Mathf.Min(gallons, TankGal - Gallons); if (!CompanyFuel) g = Mathf.Min(g, Mathf.Max(0f, Money) / price);
            if (g < .0005f) return false;
            if (car.Trouble != null && car.Trouble.Care != null) car.Trouble.Care.Pour(kind, g, Gallons); Gallons += g; Filled += g; if (!CompanyFuel) FuelPaid += g * price; if (Gallons > .05f) car.OutOfGas = false; return true;
        }
        /// <summary>Gas somebody gave you, or that is on another bill; and the tank emptied but for this much that is good.</summary>
        public void Gift(float gallons) { Gallons = Mathf.Min(TankGal, Gallons + gallons); Filled += gallons; if (Gallons > .05f) car.OutOfGas = false; }
        public void Drained(float leaves) { float was = Gallons; Gallons = leaves; Filled -= Mathf.Max(0f, was - leaves); car.OutOfGas = false; }
        /// <summary>The clock moves on this many minutes: a tow truck, a garage.</summary>
        public void Wait(float minutes) => elapsed += minutes * 60f;
        /// <summary>95 Express tolls billed to the plate this trip (6.4).</summary>
        public float Tolls { get; private set; }
        public void PayToll(float amount) => Tolls += amount;
        /// <summary>Tickets, and cash that went into a trooper's pocket (8.6). They come out of what you have, now rather than in 30 days.</summary>
        public float Fines { get; private set; }
        /// <summary>Every stop this trip and how it ended.</summary>
        public readonly List<StopResult> Stops = new List<StopResult>();
        /// <summary>You're not arriving: you were arrested.</summary>
        public bool Busted { get; private set; }
        /// <summary>A school camera's ticket (8.4): it goes to the owner, with no points.</summary>
        public int CameraBills { get; private set; }
        public void CameraBill(int dollars) { CameraBills += dollars; Fines += dollars; }
        public void Stopped(StopResult r)
        {
            Stops.Add(r); Fines += r.Dollars + r.Bribe;
            elapsed += Mathf.Max(0f, r.Minutes - 1f) * 60f; // a real stop takes 7 to 18 minutes; about one has gone by on screen
            if (r.Verdict == StopVerdict.Arrest) bustAt = Time.time + 5f; // time to read what they said
        }
        /// <summary>Every chase this trip (8.8).</summary>
        public readonly List<Pursuit> Chases = new List<Pursuit>();
        public void Chased(Pursuit p) { Chases.Add(p); if (!p.Caught) Say("gotaway", 0f, true); }
        /// <summary>The longest one, for the card.</summary>
        public string ChaseLine { get { Pursuit best = null; foreach (var p in Chases) if (best == null || p.Seconds > best.Seconds) best = p; return best == null ? "" : best.Line + (Chases.Count > 1 ? $"  ·  {Chases.Count} chases" : ""); } }
        float bustAt = -1f; bool pulledSaid, fleeSaid;
        /// <summary>The stop that cost the most, for the card.</summary>
        public string StopLine
        {
            get
            {
                StopResult worst = null; foreach (var r in Stops) if (worst == null || r.Verdict > worst.Verdict || r.Verdict == worst.Verdict && r.Dollars > worst.Dollars) worst = r;
                return worst == null ? "" : worst.Line + (Stops.Count > 1 ? $"  ·  {Stops.Count} stops" : "");
            }
        }
        public bool Arrived { get; private set; }
        public float ArriveMinutes { get; private set; }
        public string Line { get; private set; } public float LineUntil { get; private set; }
        public float Miles { get; private set; }
        public float TopMph { get; private set; }
        public int Crashes { get; private set; }
        float overFor;
        TrafficManager traffic;
        TrafficSim Law { get { if (traffic == null) traffic = GetComponent<TrafficManager>(); return traffic != null ? traffic.Sim : null; } }
        public bool Missed => missed;
        public float Elapsed => elapsed;
        public float LeaveMinutes => leaveMinutes;

        public string Clock(float minutesAfterLeaving) => ClockText(leaveMinutes + DayNight.StartShift + minutesAfterLeaving);
        public string Now => Clock(elapsed / 60f);
        public string Due => Clock(DueIn);
        float pace = 1f, etaMinutes;
        /// <summary>When you'll arrive at this rate, and how many minutes after you're due.</summary>
        public string Eta => Clock(etaMinutes);
        public float EtaLate => etaMinutes - DueIn;
        public float MinutesLate => (Arrived ? ArriveMinutes : elapsed / 60f) - DueIn;

        static string ClockText(float m)
        {
            int t = Mathf.FloorToInt(m) % (24 * 60), h = t / 60, mm = t % 60;
            return $"{(h % 12 == 0 ? 12 : h % 12)}:{mm:00} {(h < 12 ? "AM" : "PM")}";
        }

        void Start()
        {
            car = GetComponent<PlayerCar>();
            var asset = Resources.Load<TextAsset>("Data/trips");
            if (asset == null) { enabled = false; return; }
            Plan = JsonUtility.FromJson<File>(asset.text).trips[0];
            Begin();
        }

        /// <summary>Starts the trip from the beginning: back at the start, tank as it was, the clock at leaving time.</summary>
        public void Begin()
        {
            startS = car.startS;
            if (Arrived || elapsed > 0f) car.Place(startS);
            Arrived = missed = false; elapsed = 0f; Miles = TopMph = 0f; Crashes = 0; overFor = 0f; Law?.ClearPlayerOffenses(); Law?.ClearPolice(); Fines = 0f; CameraBills = 0; Stops.Clear(); Chases.Clear(); fleeSaid = false; Busted = false; bustAt = -1f; pulledSaid = false;
            if (who != null) car.Life.Begin(who); // rested, for a fresh start
            var hm = Plan.leave.Split(':'); leaveMinutes = int.Parse(hm[0]) * 60 + int.Parse(hm[1]) + (who != null ? who.lateMin : 0f);
            countyDone = exitSoonDone = lowFuelDone = lateDone = false; pace = 1f; etaMinutes = Plan.dueMinutes * .8f;
            Gallons = TankGal * (who != null ? who.startFuel : Plan.startFuel); GallonsUsed = 0f; Tolls = Extra = FuelPaid = Filled = 0f; CompanyFuel = false; car.OutOfGas = false;
            Trunk.Clear(); Task = Errand.For(who != null ? who.id : "", new System.Random(UnityEngine.Random.Range(1, 1000000))); askAt = UnityEngine.Random.Range(70f, 130f); // once you're settled on the road
            said.Clear(); lastSaid = -99f; Line = null; lastImpacts = car.Sim.ImpactCount; lastS = car.Sim.S;
            dest = FindExit(Plan.exit, 0f);
            Aim(); if (car.Phone != null) car.Phone.Begin(); // everyone in it starts over too (M7e)
        }

        // The ramp built at a numbered exit (or the first ramp after a point, once you've missed yours).
        RouteJunction FindExit(string number, float after)
        {
            RouteJunction best = null; float at = -1f;
            if (number != null && car.Path.File.exits != null)
                foreach (var e in car.Path.File.exits) if (e.@ref == number) { at = e.s; break; }
            foreach (var j in car.Path.Junctions)
            {
                if (number != null && at >= 0f) { if (Mathf.Abs(j.divergeS - at) < 400f && (best == null || Mathf.Abs(j.divergeS - at) < Mathf.Abs(best.divergeS - at))) best = j; }
                else if (j.divergeS > after && (best == null || j.divergeS < best.divergeS)) best = j;
            }
            return best;
        }

        void Aim()
        {
            if (car.Hud == null) return;
            car.Hud.DestinationName = Plan.place; car.Hud.DestinationExit = dest;
            car.Hud.DestinationS = dest != null ? dest.divergeS : car.Path.Length;
        }

        float lastS; int lastImpacts; bool countyDone, exitSoonDone, lowFuelDone, lateDone;

        void Update()
        {
            if (Plan == null || car.InMenu) return;
            var k = Keyboard.current;
            if (bustAt > 0f && Time.time > bustAt) { bustAt = -1f; Busted = Arrived = true; ArriveMinutes = elapsed / 60f; Line = null; }
            if (Hold && !Arrived) { BurnFuel(Time.deltaTime, Mathf.Abs(car.Sim.Speed)); return; }
            if (Arrived)
            {
                if (k != null && (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame)) { countyDone = exitSoonDone = lowFuelDone = lateDone = false; Begin(); }
                return;
            }
            float dt = Time.deltaTime; var s = car.Sim;
            elapsed += dt;
            float v = Mathf.Abs(s.Speed), mph = v * DriveSim.MetersPerSecondToMph;
            float routeS = s.RouteS;
            float moved = Mathf.Abs(s.S - lastS); if (moved < 60f) Miles += moved / 1609.34f; lastS = s.S;
            TopMph = Mathf.Max(TopMph, mph);
            BurnFuel(dt, v);
            // When you'll get there: what's left at the limits, at the pace you've been keeping (the last couple of minutes).
            if (Miles > .4f) pace = Mathf.Lerp(pace, Mathf.Clamp(mph / Mathf.Max(45f, car.LimitMph), .25f, 1.5f), 1f - Mathf.Exp(-dt / 120f)); // not while you're still pulling away
            if (car.Hud != null) etaMinutes = elapsed / 60f + car.Hud.MetersLeft() / 1609.34f / (62f * Mathf.Max(.35f, pace)) * 60f;

            // The partner's lines, when something happens.
            if (elapsed > 6f) Say("start"); if (Task != null && !Task.Told && elapsed > askAt && !(car.Haul != null && car.Haul.On)) { Task.Told = true; Ask(Task.who, Task.ask); }
            float limit = car.LimitMph, over = limit > 0f ? mph - limit : 0f;
            overFor = over >= 6f ? overFor + dt : 0f;
            if (over >= 25f && overFor > 3f) Say("wayover", 45f);
            else if (over >= 12f && overFor > 4f) Say("speeding", 60f);
            if (s.ImpactCount != lastImpacts)
            {
                lastImpacts = s.ImpactCount;
                if (s.LastImpact > 3f) { Crashes++; Say("crash", 20f, true); }
            }
            else if (s.LongAccel < -7f && v > 10f) Say("hardbrake", 40f);
            var law = Law; bool lit = law != null && law.Stop == StopPhase.PullOver && law.StopUnit != null && law.StopUnit.Lights;
            if (lit && !pulledSaid) { pulledSaid = true; Say("pulledover", 0f, true); } else if (!lit) pulledSaid = false;
            bool running = law != null && law.Stop == StopPhase.Fleeing;
            if (running && !fleeSaid) { fleeSaid = true; Say("fleeing", 0f, true); } else if (!running) fleeSaid = false;
            if (!countyDone && routeS > 25300f) { countyDone = true; Say("county", 0f, true); }
            if (dest != null && !exitSoonDone && s.Current == null && dest.divergeS - s.S < 3200f && dest.divergeS > s.S) { exitSoonDone = true; Say("exitsoon", 0f, true); }
            if (!lowFuelDone && FuelFraction < .125f) { lowFuelDone = true; Say("lowfuel", 0f, true); }
            if (!lateDone && elapsed / 60f > DueIn) { lateDone = true; Say("late", 0f, true); }

            // Missed the exit: the next one will do, a little late.
            // (Or took a ramp that comes back past it.)
            bool past = dest != null && (s.Current == null ? s.S > dest.divergeS + RoutePath.GateLength + 5f : s.CurrentJunction != dest && s.CurrentJunction.mergeS > dest.divergeS);
            if (past)
            {
                var next = FindExit(null, Mathf.Max(dest.mergeS, s.Current != null ? s.CurrentJunction.mergeS : 0f));
                if (next != null) { missed = true; dest = next; Aim(); car.Hud.Rerouted(); Say("missed", 0f, true); }
            }
            // Arrived: well along the destination's ramp.
            if (dest != null && s.Current != null && s.CurrentJunction == dest && !s.InLot && s.S > 300f)
            {
                Arrived = true; ArriveMinutes = elapsed / 60f; HandOver();
                float late = MinutesLate;
                Say(late < -2f ? "early" : late <= 2f ? "ontime" : "lateArrive", 0f, true);
                LineUntil = float.MaxValue;
            }
        }

        // Fuel from the power the engine makes: what it takes to push the car along (air and rolling drag) and to speed it
        // up, at an efficiency set so a steady 55 mph gives the EPA highway figure. Coasting cuts fuel, as modern engines do;
        // stopped, it idles. So speed and hard launches cost gas, just as on a real trip.
        void BurnFuel(float dt, float v)
        {
            var c = car.Sim.Car;
            float hwy = c.mpgHwy > 0f ? c.mpgHwy : 30f, idle = c.engine == "v8" ? .55f : .28f; // gallons an hour
            float v55 = 55f / DriveSim.MetersPerSecondToMph, drag55 = .35f + .00042f * v55 * v55;
            float k = (55f / hwy - idle) / (c.mass * drag55 * v55);
            float drag = .35f + .00042f * v * v;
            float throttle = car.LastInput.Throttle;
            float power = throttle > .02f ? c.mass * Mathf.Max(0f, Mathf.Max(car.Sim.LongAccel, 0f) + drag) * v : 0f;
            float gph = (v < 4f || throttle > .02f ? idle : 0f) + k * power;
            if (car.Climate != null && car.Climate.Has) gph += car.Climate.Air.Gph;
            if (car.Trouble != null && car.Trouble.Care != null) gph *= car.Trouble.EngineDead ? 0f : car.Trouble.Care.Thirst;
            float used = Mathf.Min(Gallons, gph * dt / 3600f);
            Gallons -= used; GallonsUsed += used;
            if (Gallons <= 0f && !car.OutOfGas) { car.OutOfGas = true; car.Flash("Out of gas", 4f); }
        }

        readonly Dictionary<string, float> said = new Dictionary<string, float>();
        float lastSaid;

        /// <summary>The partner says one of the lines for a moment. Each moment once (or again after its cooldown); never two lines on top of each other unless it matters.</summary>
        void Say(string on, float cooldown = -1f, bool urgent = false)
        {
            if (car.Sim.IsBike) return; // the passenger rides in the car; a motorcycle (7.5) is the player alone
            float now = Time.time;
            if (said.TryGetValue(on, out var at) && (cooldown < 0f || now - at < cooldown)) return;
            if (!urgent && now - lastSaid < 8f) return;
            Lines pick = null; foreach (var l in Plan.lines) if (l.on == on) pick = l;
            if (pick == null || pick.say.Length == 0) return;
            said[on] = now; lastSaid = now; Speaker = Plan.partner;
            Line = pick.say[UnityEngine.Random.Range(0, pick.say.Length)].Replace("{due}", Due);
            LineUntil = now + 4.5f;
        }

        /// <summary>What Florida would charge for the worst thing you did this trip (8.1, FloridaLaw).</summary>
        public string Ticket(out float dollars)
        {
            dollars = 0f; var law = Law;
            return law == null ? "Nothing to write you up for" : FloridaLaw.Summary(law.PlayerOffenses, who != null ? who.phoneTickets : 0, out dollars);
        }

        public string Status() => Plan == null ? "no trip" :
            FormattableString.Invariant($"trip={Plan.id} now={Now} due={Due} elapsedMin={elapsed / 60f:F1} miles={Miles:F1} fuel={Gallons:F2}/{TankGal:F1}gal used={GallonsUsed:F3} money={Money:F2} top={TopMph:F0} crashes={Crashes} fines={Fines:F0} stops={Stops.Count} busted={Busted} chases={Chases.Count} ticket=\"{Ticket(out _)}\" arrived={Arrived} missed={missed} dest={(dest != null ? dest.divergeS : -1f):F0} line=\"{Line}\"");
    }
}
