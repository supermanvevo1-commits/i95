using System;
using System.Collections.Generic;
using SurviveI95.World;
using UnityEngine;

namespace SurviveI95.Sim
{
    [Serializable] public class HaulJob
    {
        public string id, from, to, rig, cargo, note;
        public float tons, fill, care, @base, perMile;
    }
    [Serializable] public class HaulRig { public string id, handling; public float empty, liquid; }
    [Serializable] public class HaulFile { public HaulRig[] rigs; public HaulJob[] jobs; }

    /// <summary>
    /// Truck jobs (10.5d): pick a load, take it up I-95, back it in, get paid, take the next one. This is the whole of the
    /// rules with nothing drawn, so a robot can play it in a test. The shape follows American Truck Simulator's quick jobs:
    /// the truck comes with its trailer on, the company pays the fuel, and how hard a parking spot you choose is worth money.
    /// </summary>
    public class HaulRun
    {
        public enum Stage
        {
            /// <summary>Parked at a yard, choosing a load.</summary>
            Board,
            /// <summary>Driving, or lining up.</summary>
            Driving,
            /// <summary>In place: the doors are open and they're unloading, or the hose is on.</summary>
            Unloading,
            /// <summary>Paid. The bill of lading is on screen.</summary>
            Paid,
            /// <summary>The load is lost: over on its side, wrecked or burned.</summary>
            Lost
        }

        public readonly RoutePath Path; public readonly HaulFile File;
        public Stage Now { get; private set; } = Stage.Board;
        public HaulJob Job { get; private set; }
        public RouteSite At { get; private set; } // where the truck is waiting for a load
        public RouteSite To { get; private set; }
        public LotBay Bay { get; private set; } public int BayIndex { get; private set; }
        /// <summary>Tests: the door to use at the next drop.</summary>
        public void TestDoor(int i) => BayIndex = i;

        /// <summary>Minutes on the clock since the shift began, and when this load is due.</summary>
        public float Clock, Due, StartedAt;
        /// <summary>The load, 1 perfect to 0 ruined.</summary>
        public float Condition { get; private set; } = 1f;
        public float Unloaded { get; private set; }
        /// <summary>Money earned this shift, and loads delivered.</summary>
        public float Earned { get; private set; } public int Delivered { get; private set; }

        // ---- what the box on the dash wrote down
        public int HardBrakes, Speeding, LeftLane, Express, Bumps; public float Miles;
        /// <summary>The last thing worth telling the driver, once.</summary>
        public Action<string> Say;

        // ---- the pay slip
        public struct Line { public string What; public float Dollars; }
        public readonly List<Line> Slip = new List<Line>(); public float Total { get; private set; }

        public HaulRun(RoutePath path, HaulFile file) { Path = path; File = file; }
        public static HaulRun Load(RoutePath path)
        {
            var asset = Resources.Load<TextAsset>("Data/haul");
            return asset == null || path.Sites.Count == 0 ? null : new HaulRun(path, JsonUtility.FromJson<HaulFile>(asset.text));
        }

        public RouteSite Find(string id) { foreach (var s in Path.Sites) if (s.Row.id == id) return s; return null; }
        public HaulRig RigOf(HaulJob j) { foreach (var r in File.rigs) if (r.id == j.rig) return r; return File.rigs[0]; }

        /// <summary>The loads waiting at a yard.</summary>
        public List<HaulJob> Board()
        {
            var list = new List<HaulJob>(); if (At == null) return list;
            foreach (var j in File.jobs) if (j.from == At.Row.id && Find(j.to) != null) list.Add(j);
            return list;
        }

        /// <summary>Highway miles between a job's two exits.</summary>
        public float MilesOf(HaulJob j) => Mathf.Max(1f, (Find(j.to).Exit.divergeS - Find(j.from).Exit.divergeS) / 1609.34f);
        public float PayOf(HaulJob j) => Mathf.Round(j.@base + j.perMile * MilesOf(j));
        /// <summary>How long they give you: the run at 45 mph in light traffic, less in a rush, and time to dock.</summary>
        public float MinutesFor(HaulJob j, float rush = 0f) => Mathf.Ceil(MilesOf(j) / Mathf.Lerp(45f, 30f, Mathf.Clamp01(rush)) * 60f + 12f);
        public static float DoorPay(BayKind k) => k == BayKind.Alley ? 90f : k == BayKind.Straight ? 40f : 0f;

        /// <summary>The truck as it drives with this load on: a full trailer is slow away and slow to stop; an empty one isn't.
        /// The tractor weighs what it always does.</summary>
        public CarHandling Handling(HaulJob j)
        {
            var rig = RigOf(j); var c = CarHandling.Load(rig.handling).Copy(); float tow = c.mass - c.trailerMass, full = c.mass, fullTrailer = c.trailerMass;
            c.trailerMass = (rig.empty + j.tons) * 1000f; c.mass = tow + c.trailerMass;
            // The same engine pulls less weight; the same brakes stop less of it, up to what the tires hold.
            c.accel *= Mathf.Min(1.7f, full / c.mass); c.brake = Mathf.Min(c.brake * Mathf.Min(1.35f, full / c.mass), 5.2f);
            // An empty trailer rides low and tips late.
            c.rolloverG = Mathf.Lerp(.6f, c.rolloverG, Mathf.Clamp01(c.trailerMass / fullTrailer));
            return c;
        }

        /// <summary>The share of the whole rig that is liquid free to slosh: most in a tank about half full, none in a full or empty one.</summary>
        public float LiquidShare(HaulJob j)
        {
            var rig = RigOf(j); if (rig.liquid <= 0f || j.fill <= 0f || j.tons <= 0f) return 0f;
            float room = Mathf.Clamp01(4f * j.fill * (1f - j.fill)); // 1 at half full
            return Mathf.Min(.4f, rig.liquid * room * j.tons * 1000f / Handling(j).mass * 1.6f);
        }

        // ---------------------------------------------------------------- the day

        /// <summary>Starts a shift at a yard, choosing a load.</summary>
        public void Begin(RouteSite at) { At = at; Now = Stage.Board; Job = null; To = null; Bay = null; Clock = Earned = 0f; Delivered = 0; }

        /// <summary>Signs for a load. The caller puts the truck in its door (DriveSim.PlaceOnLot) with Handling(job).</summary>
        public void Take(HaulJob j, float rush = 0f)
        {
            Job = j; To = Find(j.to); Now = Stage.Driving; Condition = 1f; Unloaded = 0f; StartedAt = Clock; Due = Clock + MinutesFor(j, rush);
            HardBrakes = Speeding = LeftLane = Express = Bumps = 0; Miles = 0f; braking = false; toldBrake = -9f; overFor = leftFor = expressFor = 0f; first = true; toldClosed = false;
            Slip.Clear(); Total = 0f; PickBay(BayIndex);
        }

        /// <summary>The places at this drop a truck can use: a yard's three doors, or the tank fill at a station.</summary>
        public List<LotBay> Choices()
        {
            var list = new List<LotBay>(); if (To == null) return list;
            foreach (var b in To.Bays)
                if (To.IsStation ? b.Kind == BayKind.FuelDrop : b.Kind != BayKind.Pump && (Job.tons > 0f || b.Kind == BayKind.PullThrough)) list.Add(b);
            return list;
        }

        public void PickBay(int i) { var c = Choices(); if (c.Count == 0) return; if (c.Count > 1) BayIndex = Mathf.Clamp(i, 0, c.Count - 1); Bay = c[Mathf.Clamp(i, 0, c.Count - 1)]; }

        int impacts, lotHits; bool braking, first, toldClosed; float toldBrake = -9f; float overFor, leftFor, expressFor, lastS;

        /// <summary>One fixed step of a run. limitMph: the posted limit (0 off the highway); poles: where the
        /// express lanes' line of poles stands here (left of it is express), or null where there are none.</summary>
        public void Step(float dt, DriveSim car, float limitMph, float? poles = null)
        {
            if (Now == Stage.Board || Now == Stage.Paid) return;
            Clock += dt / 60f;
            if (Now == Stage.Lost) return;
            if (first) { first = false; impacts = car.ImpactCount; lotHits = car.LotHits; lastS = car.S; }
            if (car.RolledOver || car.Disabled) { Lose(car.RolledOver ? "The truck is on its side. The load is gone." : "The truck is done. The load is going nowhere."); return; }
            if (Now == Stage.Unloading)
            {
                if (Mathf.Abs(car.Speed) > .4f) { Now = Stage.Driving; Say?.Invoke("They're still unloading! Back in and stop."); return; }
                Unloaded = Mathf.Min(1f, Unloaded + dt / UnloadTook); if (Unloaded >= 1f) Pay(car); return;
            }
            float moved = Mathf.Abs(car.S - lastS); if (moved < 60f) Miles += moved / 1609.34f; lastS = car.S;
            Watch(dt, car, limitMph, poles);
        }

        public const float UnloadTook = 9f;

        void Hurt(float amount) { if (Job.tons <= 0f || RigOf(Job).liquid > 0f) return; Condition = Mathf.Max(0f, Condition - amount * Mathf.Lerp(.25f, 1f, Job.care)); }

        void Watch(float dt, DriveSim car, float limitMph, float? poles)
        {
            float mph = Mathf.Abs(car.Speed) * DriveSim.MetersPerSecondToMph, ay = Mathf.Abs(car.LateralAccel) / 9.81f, stop = -car.LongAccel * Mathf.Sign(car.Speed) / 9.81f;
            // A hit, on the road or against something in a yard.
            if (car.ImpactCount != impacts) { impacts = car.ImpactCount; if (car.LastImpact > 1f) { Hurt(.05f + .02f * car.LastImpact); if (Condition < .97f) Say?.Invoke("Something in the back just broke loose."); } }
            if (car.LotHits != lotHits) { lotHits = car.LotHits; Bumps++; Hurt(.02f); }
            // Loads shift past about a quarter g; the dash box calls a truck stop past a third of a g a hard brake.
            if (stop > .33f && mph > 12f) { if (!braking) { braking = true; HardBrakes++; if (Clock - toldBrake > .7f) { toldBrake = Clock; Say?.Invoke("Hard brake. The box on the dash wrote that down."); } } Hurt(.08f * dt); }
            else if (stop < .15f) braking = false;
            if (ay > .22f) Hurt((ay - .22f) * 1.2f * dt);
            // Held for a few seconds, not a moment's drift.
            bool over = limitMph > 0f && mph > limitMph + 5f; overFor = over ? overFor + dt : 0f; if (overFor > 6f) { overFor = -30f; Speeding++; Say?.Invoke($"Speeding. {limitMph:0} means {limitMph:0} in a truck."); }
            if (car.Current != null) { leftFor = expressFor = 0f; return; }
            bool inExpress = poles.HasValue && car.Lateral < poles.Value; float edge = poles ?? -Path.HalfWidth(car.S);
            expressFor = inExpress ? expressFor + dt : 0f; if (expressFor > 3f) { expressFor = -45f; Express++; Say?.Invoke("Trucks can't use the express lanes. That's a ticket."); }
            // FDOT keeps trucks out of the left lane on I-95 in South Florida (three lanes or more each way).
            bool left = !inExpress && car.Lateral < edge + RoutePath.LaneWidth && Path.HalfWidth(car.S) - edge > RoutePath.LaneWidth * 2.6f && mph > 25f;
            leftFor = left ? leftFor + dt : Mathf.Min(leftFor, 0f) + (leftFor < 0f ? dt : 0f); if (leftFor > 9f) { leftFor = -45f; LeftLane++; Say?.Invoke("No trucks in the left lane here. Move right."); }
        }

        /// <summary>The road ahead has shut (a tanker fire): dispatch gives you the time back, once.</summary>
        public void RoadClosed() { if (Now != Stage.Driving || toldClosed) return; toldClosed = true; Due += 20f; Say?.Invoke("Dispatch: we see the fire. Take 20 more minutes."); }

        /// <summary>Drove past the exit: another way around costs time.</summary>
        public void WentAround() { Clock += 12f; Say?.Invoke("Off at the next exit, back south, around again. 12 minutes gone."); }

        public bool Fits(DriveSim car, out BayFit fit) { fit = default; if (Bay == null || car.Site != To) return false; fit = car.FitTo(Bay); return fit.Good && fit.Stopped; }

        /// <summary>Enter, once the marks are green: the doors open.</summary>
        public bool Finish(DriveSim car)
        {
            if (Now != Stage.Driving || !Fits(car, out var fit)) return false;
            neat = fit.Neatness; Now = Stage.Unloading; return true;
        }
        float neat;

        void Pay(DriveSim car)
        {
            void Add(string what, float d) { if (Mathf.Abs(d) >= .5f) Slip.Add(new Line { What = what, Dollars = Mathf.Round(d) }); }
            float pay = PayOf(Job), late = Clock - Due; Slip.Clear();
            Add($"{Job.cargo}, {MilesOf(Job):0} miles", pay);
            Add(Bay.Kind == BayKind.Alley ? "Backed in at 90 degrees" : "Backed it in yourself", DoorPay(Bay.Kind));
            if (Bay.Kind != BayKind.PullThrough && neat > .6f) Add("Square to the door", 25f * neat);
            if (late <= 0f) Add("On time", pay * .1f); else Add($"{Mathf.CeilToInt(late)} min late", -Mathf.Min(pay * .5f, 4f * late));
            if (Condition < .97f) Add($"Damaged goods ({(1f - Condition) * 100f:0}%)", -pay * (1f - Condition));
            if (HardBrakes > 0) Add($"Hard braking x{HardBrakes}", -Mathf.Min(64f, 8f * HardBrakes));
            // Your own tickets, as in real life: the company pays the fuel, you pay these.
            if (Speeding > 0) Add($"Speeding x{Speeding}", -60f * Speeding);
            if (LeftLane > 0) Add($"Left lane x{LeftLane}", -50f * LeftLane);
            if (Express > 0) Add($"Express lanes x{Express}", -75f * Express);
            if (Bumps > 0) Add($"Bumped the yard x{Bumps}", -20f * Bumps);
            Total = 0f; foreach (var l in Slip) Total += l.Dollars;
            Earned += Total; Delivered++; Now = Stage.Paid; At = To;
        }

        void Lose(string why)
        {
            Now = Stage.Lost; Slip.Clear(); Slip.Add(new Line { What = "Load lost", Dollars = 0f }); Slip.Add(new Line { What = "Your share of the damage", Dollars = -150f });
            Total = -150f; Earned += Total; Say?.Invoke(why);
        }

        /// <summary>After the slip: the board where the truck is, or, if nothing leaves here (the road only runs north), a lift back
        /// down to the first yard with an hour gone. After a lost load, always the first yard.</summary>
        public void Next()
        {
            if (Now != Stage.Paid && Now != Stage.Lost) return;
            bool lost = Now == Stage.Lost; Now = Stage.Board; WentHome = false;
            if (lost || Board().Count == 0) { At = Find(File.jobs[0].from); Clock += 55f; WentHome = true; }
            Job = null;
        }
        public bool WentHome { get; private set; }
    }
}
