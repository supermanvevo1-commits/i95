using System;
using System.Collections.Generic;
using SurviveI95.Data;
using SurviveI95.World;
using UnityEngine;

namespace SurviveI95.Sim
{
    public enum DriverKind { Normal, Camper, Tailgater, Truck, Weaver }

    /// <summary>All 0..1. Attention: how quickly they react. Aggression: speed and gaps. LaneDiscipline: keeping right and signaling.</summary>
    public struct DriverTraits { public float Attention, Aggression, LaneDiscipline; }

    public class TrafficCar
    {
        public int Id;
        public VehicleDefinition Def;
        public DriverKind Kind;
        public DriverTraits Traits;
        public float S, Lateral, Speed, Accel, Desired, Length, Width, Mass, Yaw;
        public float PrevS, PrevLateral, PrevYaw;
        /// <summary>Lane counted from the right edge, 0 being the rightmost.</summary>
        public int Lane;
        /// <summary>-1 left, +1 right, 0 off.</summary>
        public int Signal;
        public bool Braking, Wrecked, Hazards, FlashingHighBeams;
        /// <summary>Forgot their headlights: at night this car shows no lights at all until it brakes (about 1 in 80; 5b.3b).</summary>
        public bool NoLights;
        /// <summary>True once this car has been hit, or hit a wreck, so a crash always has a traceable cause.</summary>
        public bool Involved;
        /// <summary>When a motorcycle went down (sim clock) and to which side (+1 right), for its fall; -1 while upright.</summary>
        public float DownAt = -1f, DownSide = 1f;
        /// <summary>The driver went out through the windshield (7.6): nobody is in it any more.</summary>
        public bool Thrown;
        /// <summary>How hard the last hit changed this car's speed (m/s), and how fast the driver left it: for what they shout (Fright).</summary>
        public float LastPush, ThrownAt;
        /// <summary>After a minor crash the driver keeps control, pulls onto the right shoulder, stops with hazards on and
        /// waits, as Florida's "Move It" law asks when only property is damaged (s. 316.061).</summary>
        public bool PullingOver;
        /// <summary>A knock the driver caught: extra heading (radians) that swings and dies away.</summary>
        public float Wobble;
        internal float WobbleRate, PullOverLeft, TailRidden, TailTapLeft, TailNext, ShoulderOffset;
        internal int TailTaps;
        /// <summary>Set once this driver has had a run-in with the player. They then stay in the run, on screen or not.</summary>
        public Regular Regular;
        /// <summary>The furthest this driver will ever take a grudge: 0 shrugs it off, 1 honks, 2 follows and blocks, 3 yells and cuts in, 4 rams.</summary>
        public int Temper;
        /// <summary>How many mph over the posted limit this driver likes to go. Negative is under.</summary>
        public float SpeedHabit;
        /// <summary>Keeps Desired as set, ignoring the limit. For tests that place a car at a fixed speed.</summary>
        public bool HoldDesired;
        /// <summary>For tests: never changes lanes.</summary>
        public bool StayInLane;
        /// <summary>For tests: the following distance in seconds, in place of the one the driver's traits give.</summary>
        public float TestHeadway;
        /// <summary>Who tends to drive this kind of vehicle, which shifted this driver's traits.</summary>
        public DriverProfile Profile;
        internal float RaceLeft, TapLeft, Age, GapSum;
        /// <summary>Who's driving: age, how good they are (0-1, mostly from experience), and their license.</summary>
        public AgeBand AgeBand = AgeBand.Adult;
        public int AgeYears = 40;
        public float Skill = .75f;
        public LicenseStatus License;
        /// <summary>Where the plate is from: "FL", "NY", "QC" and so on.</summary>
        public string PlateState = "FL";
        internal float WanderLeft, WanderTarget, WanderNow;
        // Getting out of the way: how much they've noticed someone faster behind, and how long they're moving over for.
        internal float Noticed, YieldFor, EntryHeadway = 9f, HonkedAt;
        // Left-lane campers: how long someone has ridden their bumper, how long they'll take it, and how long they stay over after giving in.
        internal float Pressured, Patience = float.PositiveInfinity, YieldedFor;
        internal int Changes, GapSamples;
        internal bool Raced, PlayerWasBehind;
        public bool Racing => RaceLeft > 0f;
        public object View;

        internal int PendingLane, Paint;
        internal bool Signals;
        internal float SignalLeft, ChangeFrom, ChangeTime, ChangeDuration, Cooldown, ReactionLeft, SeenLeadSpeed = -1f;
        /// <summary>The vehicle's stats sheet (7.1), which heavy vehicles drive by (7.4), and its air brakes' pressure (0-1).</summary>
        public CarHandling Sheet; internal float BrakeLevel;
        /// <summary>The sway and offset inside the lane last step, so a lane change starts from where the car really is (7.2).</summary>
        internal float Sway;
        public float Offset, OffsetVelocity, YawRate, Phase, StartledLeft, FlashTimer, BehindTimer, LastPlayerHit = -10f;
        // Run-ins with the player
        internal float PlayerLeadTime, TailTime, BlockTime, GrudgeCooldown, HonkCooldown, RageTimer, BrakeCheckLeft, AlongsideTime, RamCooldown;
        internal float RamAt = -10f, RamAccel = float.NaN, SinceChange = 99f, BlockSpeed, BlockLeft, ShoveLeft, ShoveDir;
        internal int WantLane = -1, AskedLane = -1; // AskedLane: a test's request, kept until it's done
        internal bool AngryFlash, CutIn, FlippedOff, RamNoticed, TightFollow;
        /// <summary>Seconds left of a skilled chaser speeding off after getting their gesture in (6.0b).</summary>
        internal float PeelLeft;
        /// <summary>On the phone (6.1): seconds left of this stretch of texting. EyesDown while looking at the screen.</summary>
        public float PhoneLeft;
        public bool EyesDown;
        public bool OnPhone => PhoneLeft > 0f;
        /// <summary>Share of their driving time this driver spends on the phone (0 for most).</summary>
        public float PhoneShare;
        internal float PhoneNext, PhoneGlance, PhoneDrift, PhoneDriftTarget, PhoneDriftRate, PhoneHeldAccel, PhoneHeard, PhoneSlow = 1f;
        internal bool PhoneHold, PhoneSeen, PhoneJerk;
        /// <summary>Why this driver is braking hard or crashed (6.2). Crashes trace back through it to what set them off.</summary>
        public CrashCause Cause;
        /// <summary>Which crash this vehicle is part of (0 none), to count how many vehicles each one draws in.</summary>
        public int Incident;
        /// <summary>How much this driver is looking at a crash scene instead of the road (0-1).</summary>
        public float Rubberneck;
        internal float EvadedAt = -99f, CauseLeft, SurpriseLeft, SurpriseHeld, SuddenLeft, SuddenAccel, RunOffRate, ObjectReact;
        internal object SurpriseFrom;
        internal bool WasDown, Hurry, Alert;
        /// <summary>95 Express (6.4): wants in at the next gap, wants out, is cutting through the poles; until where they stay in.</summary>
        internal bool WantsIn, WantsOut, CutPoles;
        internal float ExpressUntil, GapDecided = -1f;
        /// <summary>Stopped in traffic: seconds before they notice the car ahead has moved off (6.5).</summary>
        internal float StartWait = -1f;
        /// <summary>Drifting out of the lane toward the edge (+1 right, -1 left) until the rumble strip wakes them.</summary>
        internal int RunOff, SeenObject, LastObject;
        /// <summary>What the law checks remember about this driver (8.1).</summary>
        internal TrafficSim.LawWatch Law;
        /// <summary>Set on a highway patrol car (8.2). PoliceSeen: when this driver last spotted one.</summary>
        public PoliceUnit Police; internal float PoliceSeen = -999f, SirenUntil = -999f;

        public bool Changing => ChangeDuration > 0f && ChangeTime < ChangeDuration;
        public int PaintIndex => Paint;
    }

    /// <summary>
    /// Highway traffic in road coordinates. Holds no scene objects, so hours of driving can be tested without rendering.
    /// Cars exist only in a window around the player and follow the Intelligent Driver Model, with lane changes decided per driver.
    /// </summary>
    public partial class TrafficSim
    {
        public const float Ahead = 1250f, Behind = 600f, FarDistance = 350f;
        const int FarThinkEvery = 6;
        const float RouteMargin = 170f, RouteStart = 25f, LaneEndLook = 900f;

        readonly RoutePath path;
        readonly List<VehicleDefinition> pool = new List<VehicleDefinition>();
        readonly List<float> weights = new List<float>();
        readonly System.Random rng;
        float totalWeight, lastAnchor = float.NaN, clock;
        int nextId, tick; readonly int rngSeed;
        /// <summary>Seconds of simulated time, for animations that follow events (a bike falling over).</summary>
        public float Clock => clock;

        struct Body
        {
            public bool Present; public float S, Lateral, SpeedS, SpeedLat, HalfLength, HalfWidth;
            /// <summary>A rig's trailer (7.4): a second box behind the tractor.</summary>
            public bool HasTrailer; public float TS, TLateral, THalfLength, THalfWidth;
            public float Rear => HasTrailer ? Mathf.Min(S - HalfLength, TS - THalfLength) : S - HalfLength;
        }
        Body player;

        public readonly List<TrafficCar> Cars = new List<TrafficCar>();
        public Action<TrafficCar> Removed;
        public int Target = 40;
        public int ChaserCrashes;
        public int CrashesWithPlayer, ChainCrashes, UnprovokedCrashes, LaneChanges, LaneChangesSignaled, Spawned;

        public TrafficSim(RoutePath path, VehicleCatalog catalog, ChapterTraffic chapter, int seed)
        {
            this.path = path;
            rng = new System.Random(seed); rngSeed = seed;
            phoneRng = new System.Random(seed * 7919 + 13);
            crashRng = new System.Random(seed * 104729 + 7);
            oncomingRng = new System.Random(seed * 15485863 + 3);
            foreach (var row in chapter.mix)
            {
                var def = catalog.vehicles.Find(v => v.id == row.id);
                if (def == null) throw new InvalidOperationException("Traffic mix names unknown vehicle: " + row.id);
                pool.Add(def); weights.Add(row.weight); totalWeight += row.weight;
            }
        }

        float Rand(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        public static float MphToMs(float mph) => mph / DriveSim.MetersPerSecondToMph;

        // --------------------------------------------------------------- lanes

        public int LaneCount(float s) => Mathf.Max(1, Mathf.FloorToInt(path.Lanes(s) + 0.2f));
        public float LaneCenter(float s, int lane) => path.HalfWidth(s) - RoutePath.LaneWidth * (lane + 0.5f);

        /// <summary>Where this lane ends within the distance ahead, or infinity if it carries on.</summary>
        float LaneEnd(float s, int lane, float distance)
        {
            float zone = Mathf.Min(ZoneLaneEnd(s, lane, distance), Mathf.Min(BlockLaneEnd(s, lane, distance), FireLaneEnd(s, lane, distance))); // closed for road work (6.3) or at a fire (6.7)
            for (float d = 40f; d <= distance; d += 40f)
                if (lane >= LaneCount(s + d)) return Mathf.Min(zone, s + d);
            return zone;
        }

        // --------------------------------------------------------------- creating drivers

        VehicleDefinition PickVehicle(float s)
        {
            float total = 0f;
            for (int i = 0; i < pool.Count; i++) total += weights[i] * VehicleFactor(pool[i], s);
            float r = Rand(0f, total);
            for (int i = 0; i < pool.Count; i++) { r -= weights[i] * VehicleFactor(pool[i], s); if (r <= 0f) return pool[i]; }
            return pool[pool.Count - 1];
        }

        // Campers are memorable, not common: about one driver in ten who could be one is.
        static float Weight(string personality) => personality == "normal" ? 58f : personality == "camper" ? 9f : personality == "rager" ? 13f : personality == "weaver" ? 11f : 100f;

        // A profile makes tailgaters and weavers more or less likely: a lifted truck far more, a minivan far less.
        static float Weight(string personality, DriverProfile profile) => Weight(personality) * (personality == "rager" || personality == "weaver" ? profile.rager : 1f);

        DriverKind PickKind(VehicleDefinition def, DriverProfile profile)
        {
            float total = 0f;
            foreach (var p in def.personalities) total += Weight(p, profile);
            float r = Rand(0f, total);
            foreach (var p in def.personalities) { r -= Weight(p, profile); if (r <= 0f) return ToKind(p); }
            return ToKind(def.personalities[0]);
        }

        static DriverKind ToKind(string p) => p == "camper" ? DriverKind.Camper : p == "rager" ? DriverKind.Tailgater : p == "truck" ? DriverKind.Truck : p == "weaver" ? DriverKind.Weaver : DriverKind.Normal;

        DriverTraits MakeTraits(DriverKind k)
        {
            switch (k)
            {
                case DriverKind.Camper: return new DriverTraits { Attention = Rand(.45f, .8f), Aggression = Rand(.05f, .25f), LaneDiscipline = Rand(0f, .15f) };
                case DriverKind.Tailgater: return new DriverTraits { Attention = Rand(.7f, .95f), Aggression = Rand(.8f, 1f), LaneDiscipline = Rand(.15f, .5f) };
                case DriverKind.Truck: return new DriverTraits { Attention = Rand(.75f, 1f), Aggression = Rand(.05f, .35f), LaneDiscipline = Rand(.8f, 1f) };
                case DriverKind.Weaver: return new DriverTraits { Attention = Rand(.6f, .9f), Aggression = Rand(.65f, .95f), LaneDiscipline = Rand(.05f, .4f) };
                default: return new DriverTraits { Attention = Rand(.55f, 1f), Aggression = Rand(.2f, .6f), LaneDiscipline = Rand(.55f, 1f) };
            }
        }

        static float MassOf(VehicleDefinition d)
        {
            if (d.category == "motorcycle") return 300f;
            if (d.category == "freight" || d.category == "recreation") return Mathf.Max(3200f, d.lengthM * d.lengthM * 45f);
            return 1500f * (d.lengthM / 4.8f) * (d.widthM / 1.85f);
        }

        float MaxLaneFor(DriverKind k, int lanes) => k == DriverKind.Truck ? Mathf.Min(1, lanes - 1) : lanes - 1;

        public TrafficCar Create(VehicleDefinition def, DriverKind kind, float s, int lane, float speed = -1f, DriverProfile profile = null)
        {
            profile ??= PickProfile(def);
            var traits = Shift(MakeTraits(kind), profile);
            // Trucks and campers keep their own habit; everyone else carries the profile's lean.
            float habit = PickHabit(def, kind, traits) + (kind == DriverKind.Truck || kind == DriverKind.Camper ? 0f : profile.habit);
            var c = new TrafficCar
            {
                Id = ++nextId, Def = def, Kind = kind, Traits = traits, S = s, Lane = lane, PendingLane = -1, SpeedHabit = habit,
                Desired = CruiseAt(def, habit, s), Length = def.lengthM, Width = def.widthM, Mass = MassOf(def),
                Phase = Rand(0f, 6.28f), Paint = rng.Next(0, 1000), Cooldown = Rand(1f, 8f),
                Signals = rng.NextDouble() < 0.25f + 0.75f * traits.LaneDiscipline
            };
            c.Profile = profile; c.Sheet = SheetFor(def.id);
            // Picked from values the car already drew, so the rest of the traffic stays exactly as it was.
            c.NoLights = (c.Paint * 31 + c.Id * 17) % 1000 < 12;
            PickPerson(c, profile);
            ApplyPerson(c);
            PickPlate(c);
            ApplyPlate(c);
            LogSpawn(c);
            // Fewer low-skill drivers bother with the blinker.
            c.Signals = rng.NextDouble() < (.35f + .65f * c.Traits.LaneDiscipline) * Mathf.Lerp(.75f, 1.05f, c.Skill);
            c.Desired = CruiseAt(def, c.SpeedHabit, s);
            if (kind == DriverKind.Camper && rng.NextDouble() > .33) c.Patience = Rand(10f, 45f);
            c.Temper = PickTemper(def, kind, c.Traits, profile.temper);
            PickPhone(c);
            if (RunAt(s) != null && lane >= FirstExpressLane(s)) c.ExpressUntil = s + CR(3000f, 16000f); // already in the toll lanes
            c.Speed = speed >= 0f ? speed : c.Desired;
            c.Lateral = LaneCenter(s, lane);
            c.PrevS = c.S; c.PrevLateral = c.Lateral;
            Insert(c);
            Spawned++;
            return c;
        }

        void Insert(TrafficCar c)
        {
            int i = Cars.Count;
            Cars.Add(c);
            while (i > 0 && Cars[i - 1].S > c.S) { Cars[i] = Cars[i - 1]; i--; }
            Cars[i] = c;
        }

        void RemoveAt(int i) { var c = Cars[i]; Cars.RemoveAt(i); Detach(c); LogProfile(c); LogAge(c); Removed?.Invoke(c); }

        public void Clear()
        {
            for (int i = Cars.Count - 1; i >= 0; i--) RemoveAt(i);
            ClearObjects();
            foreach (var o in Oncoming) OncomingRemoved?.Invoke(o);
            Oncoming.Clear();
        }

        bool SpotIsClear(float s, int lane, float length)
        {
            float lat = LaneCenter(s, lane);
            foreach (var o in Cars)
                if (Mathf.Abs(o.S - s) < (o.Length + length) / 2f + SpawnClearance && Mathf.Abs(o.Lateral - lat) < 3f) return false;
            if (player.Present && Mathf.Abs(player.S - s) < Mathf.Lerp(60f, 15f, Jam) && Mathf.Abs(player.Lateral - lat) < 3f) return false;
            return true;
        }

        bool TrySpawn(float s, float anchorSpeed, bool behindPlayer, bool filling = false)
        {
            if (s < RouteStart || s > path.Length - RouteMargin) return false;
            var def = PickVehicle(s);
            var profile = PickProfile(def);
            var kind = PickKind(def, profile);
            int lanes = LaneCount(s);
            int lane;
            if (kind == DriverKind.Camper && lanes >= 2) lane = lanes - 1;
            else if (kind == DriverKind.Truck) lane = rng.Next(0, Mathf.Min(2, lanes));
            else lane = Mathf.Min(lanes - 1, (int)(Mathf.Pow(Rand(0f, 1f), 1.25f) * lanes));
            // On 95 Express, the toll lanes get their share of drivers (more when the regular lanes crawl), and a left-lane camper
            // camps in the leftmost regular lane: nobody pays to sit at 55 (6.4).
            if (RunAt(s) != null && lane >= FirstExpressLane(s) && (kind == DriverKind.Camper || !Chance(.2f + .5f * Congestion))) lane = Mathf.Max(0, FirstExpressLane(s) - 1);
            // A lane that ends right here would make the driver's first move an emergency.
            while (lane > 0 && !float.IsInfinity(LaneEnd(s, lane, LaneEndLook + 300f))) lane--;
            if (!float.IsInfinity(LaneEnd(s, lane, LaneEndLook + 300f))) { if (lane + 1 >= lanes || !float.IsInfinity(LaneEnd(s, lane + 1, LaneEndLook + 300f))) return false; lane++; } // a closed right lane
            if (!SpotIsClear(s, lane, def.lengthM)) return false;
            var c = Create(def, kind, s, lane, -1f, profile);
            // At the speed of the traffic it joins (6.5); not at all if the car behind couldn't stop for it.
            if (!filling && !MatchSpeed(c)) { RemoveAt(Cars.IndexOf(c)); return false; }
            // Cars behind must be able to catch up, or they would sit out of sight forever.
            if (behindPlayer && c.Desired < anchorSpeed + 2f) { RemoveAt(Cars.IndexOf(c)); return false; }
            return true;
        }

        void Fill(float anchor)
        {
            for (int tries = 0; tries < Target * 12 && Cars.Count < Target; tries++)
            {
                float s = anchor + Rand(-Behind * .7f, Ahead * .92f);
                // Cars behind need room to see a parked player and stop.
                if (s > anchor + 70f || s < anchor - 260f) TrySpawn(s, 0f, false, true);
            }
            SettleSpeeds();
        }

        void Manage(float anchor, float anchorSpeed)
        {
            for (int i = Cars.Count - 1; i >= 0; i--)
            {
                float d = Cars[i].S - anchor;
                if (d > Ahead || d < -Behind || Cars[i].S > path.Length - RouteMargin && !(Cars[i].Police != null && Cars[i].Police.AfterPlayer)) RemoveAt(i); // whoever's after you stays to the end
            }
            BringBackRegulars(anchor);
            for (int n = 0; n < 3 && Cars.Count < Target; n++)
            {
                bool behind = rng.NextDouble() < (anchorSpeed < 24f ? .55f : .22f);
                float s = behind ? anchor - Rand(380f, Behind - 40f) : anchor + Rand(Ahead * .72f, Ahead - 30f);
                // Near the start of the road there is less room behind, but cars still have to come from somewhere.
                if (behind && s < RouteStart && anchor - RouteStart > 200f) s = RouteStart + Rand(0f, 30f);
                TrySpawn(s, anchorSpeed, behind);
            }
        }

        // --------------------------------------------------------------- reading the player

        float ReadPlayer(DriveSim car, out float anchorSpeed)
        {
            player = default;
            anchorSpeed = 0f;
            if (car == null) return lastAnchor;
            float c = Mathf.Cos(car.Theta), sn = Mathf.Sin(car.Theta);
            anchorSpeed = Mathf.Max(0f, car.Speed * c - car.SideSpeed * sn);
            float anchor = car.S;
            bool solid = true;
            float mainS = car.S, lat = car.Lateral;
            if (car.Current != null)
            {
                var j = car.CurrentJunction;
                float len = j.road.Length;
                anchor = j.divergeS + car.ExitS / len * (j.mergeS - j.divergeS);
                if (car.InLot) solid = false; // off the road altogether, on a yard or at a gas station (10.5d)
                else if (car.S < RoutePath.ExitOpen) mainS = j.divergeS + car.S;
                else if (car.S > len - RoutePath.ExitOpen) mainS = j.mergeS - (len - car.S);
                else solid = false;
                if (solid) lat = Vector3.Dot(car.Current.Point(car.S, car.Lateral) - path.Center(mainS), path.Right(mainS));
            }
            if (solid)
            {
                float ac = Mathf.Abs(c), as_ = Mathf.Abs(sn), hl = car.HalfLength, hw = car.HalfWidth, back = car.BodyBehind;
                player = new Body
                {
                    Present = true, S = mainS - back * c, Lateral = lat - back * sn,
                    SpeedS = anchorSpeed, SpeedLat = car.Speed * sn + car.SideSpeed * c,
                    HalfLength = hl * ac + hw * as_,
                    HalfWidth = hl * as_ + hw * ac
                };
                if (car.Current == null && car.TrailerBox(out float ts, out float tl, out float th, out float thl, out float thw))
                {
                    float tc = Mathf.Abs(Mathf.Cos(th)), tsn = Mathf.Abs(Mathf.Sin(th));
                    player.HasTrailer = true; player.TS = ts; player.TLateral = tl;
                    player.THalfLength = thl * tc + thw * tsn; player.THalfWidth = thl * tsn + thw * tc;
                }
            }
            return anchor;
        }

        // --------------------------------------------------------------- one step

        /// <summary>Advances all traffic. Without a player car, the window follows anchorS instead, for automated tests.</summary>
        public void Step(float dt, DriveSim car, float anchorS = 0f, float anchorSpeedNoCar = 0f)
        {
            clock += dt; tick++;
            StepRush();
            float anchorSpeed = anchorSpeedNoCar;
            float anchor = car != null ? ReadPlayer(car, out anchorSpeed) : anchorS;
            lastDt = dt;
            if (player.Present) { playerDecel = Mathf.Lerp(playerDecel, (playerPrevSpeed - anchorSpeed) / dt, .3f); playerPrevSpeed = anchorSpeed; }
            else playerDecel = 0f;
            StepRegulars(dt, anchor, anchorSpeed);
            WatchPlayer();
            if (float.IsNaN(lastAnchor) || Mathf.Abs(anchor - lastAnchor) > 200f) { if (lastAnchor > path.Length - 200f && anchor < 400f) EndOfRoad(); Clear(); Fill(anchor); }
            lastAnchor = anchor;
            if (tick % 12 == 0) Manage(anchor, anchorSpeed);

            // Nearly sorted already, so insertion sort is close to free and allocates nothing.
            for (int i = 1; i < Cars.Count; i++)
            {
                var c = Cars[i]; int k = i - 1;
                while (k >= 0 && Cars[k].S > c.S) { Cars[k + 1] = Cars[k]; k--; }
                Cars[k + 1] = c;
            }

            StepZones(anchor);
            StepRoadside(dt, anchor);
            StepIncidents(dt, anchor);
            StepObjects(dt, anchor);
            StepFires(dt, anchor);
            StepPolice(dt, anchor, car);
            FindScenes();
            StepOncoming(dt, anchor);
            StepExpress(dt, anchor);
            for (int i = 0; i < Cars.Count; i++)
            {
                var c = Cars[i];
                c.PrevS = c.S; c.PrevLateral = c.Lateral; c.PrevYaw = c.Yaw;
                bool far = Mathf.Abs(c.S - anchor) > FarDistance;
                if (c.Police != null && c.Police.Parked) { c.Speed = c.Accel = 0f; c.Signal = 0; c.PullingOver = false; c.Hazards = c.Police.Lights; continue; } // a trooper sitting on the shoulder
                if (!far || (tick + c.Id) % FarThinkEvery == 0) Think(c, i, far ? dt * FarThinkEvery : dt, far);
            }
            foreach (var c in Cars) Move(c, dt);
            Collide();
            StepLaw(dt, car);
        }

        // --------------------------------------------------------------- driving decisions

        bool Occupies(TrafficCar o, float lat, float width)
        {
            float reach = (Span(o) + width) / 2f + .35f;
            if (Mathf.Abs(o.Lateral - lat) < reach) return true;
            // A car moving into a lane already counts there; a wreck or a car stopped on the shoulder only where it really is.
            return !o.Wrecked && !(o.Police != null && o.Police.Across != 0f) && Mathf.Abs(o.Offset) < 2f && Mathf.Abs(LaneCenter(o.S, o.Lane) - lat) < reach;
        }

        /// <summary>Finds the nearest vehicle ahead of and behind car i across the given strip of road.</summary>
        void Scan(int i, float lat, float width, out float leadGap, out float leadSpeed, out float backGap, out float backSpeed, out TrafficCar leader)
        {
            var me = Cars[i];
            leadGap = backGap = float.PositiveInfinity; leadSpeed = backSpeed = 0f; leader = null;
            scanLeadPlayer = scanBackPlayer = false;
            for (int j = i + 1; j < Cars.Count; j++)
            {
                var o = Cars[j];
                float gap = o.S - me.S - (Extent(o) + me.Length) / 2f;
                if (gap > 220f) break;
                if (Occupies(o, lat, width)) { leadGap = gap; leadSpeed = o.Speed; leader = o; break; }
            }
            for (int j = i - 1; j >= 0; j--)
            {
                var o = Cars[j];
                float gap = me.S - o.S - (Extent(o) + me.Length) / 2f;
                if (gap > 130f) break;
                if (Occupies(o, lat, width)) { backGap = gap; backSpeed = o.Speed; break; }
            }
            if (!player.Present || Mathf.Abs(player.Lateral - lat) >= player.HalfWidth + width / 2f + .35f) return;
            float pFront = player.S + player.HalfLength, pRear = player.Rear; // a rig's trailer is part of it (7.4)
            float d = (pFront + pRear) / 2f - me.S;
            float g = Mathf.Abs(d) - (pFront - pRear) / 2f - me.Length / 2f;
            if (d >= 0f && g < leadGap) { leadGap = g; leadSpeed = player.SpeedS; leader = null; scanLeadPlayer = true; }
            else if (d < 0f && g < backGap) { backGap = g; backSpeed = player.SpeedS; scanBackPlayer = true; }
        }

        static float Idm(float v, float v0, float a, float b, float headway, float minGap, float gap, float leadV)
        {
            float free = 1f - Mathf.Pow(Mathf.Clamp(v / Mathf.Max(1f, v0), 0f, 2.5f), 4f);
            if (float.IsInfinity(gap)) return a * free;
            float want = minGap + Mathf.Max(0f, v * headway + v * (v - leadV) / (2f * Mathf.Sqrt(a * b)));
            float ratio = want / Mathf.Max(.5f, gap);
            return a * (free - ratio * ratio);
        }

        static float MaxAccel(TrafficCar c) => c.Racing || c.Police != null && c.Police.State == PoliceState.Chase ? RaceAccel(c) : Heavy(c) && c.Sheet != null ? HeavyPull(c) : c.Kind == DriverKind.Truck ? .55f + .3f * c.Traits.Aggression : 1.3f + 1.3f * c.Traits.Aggression;

        /// <summary>For tests: asks a vehicle to move to a lane as soon as it can.</summary>
        public void AskLane(TrafficCar c, int lane) { c.AskedLane = lane; c.Cooldown = 0f; }

        // ---------------------------------------------------------------- heavy vehicles (7.4)
        static readonly System.Collections.Generic.Dictionary<string, CarHandling> sheets = new System.Collections.Generic.Dictionary<string, CarHandling>();
        internal static CarHandling SheetFor(string id)
        {
            if (sheets.Count == 0) foreach (var h in CarHandling.All()) sheets[h.id] = h;
            return sheets.TryGetValue(id, out var s) ? s : null;
        }
        /// <summary>Trucks, buses, motorhomes and anything towing: they speed up, stop and follow by their own sheets.</summary>
        internal static bool Heavy(TrafficCar c) => c.Def.category == "freight" || c.Def.category == "recreation" || c.Def.id == "landscape_trailer";
        /// <summary>
        /// What a heavy vehicle can pull at its speed, by its sheet (a loaded semi about 0.9 m/s² from a stop, a third of that
        /// at 50 mph, its 0-60 near a minute), a calm trucker a little under it. Its brakes: no harder than its sheet, and air
        /// brakes take about 0.45 s to build.
        /// </summary>
        static float HeavyPull(TrafficCar c)
        {
            var h = c.Sheet;
            float free = (h.freeMph > 0f ? h.freeMph : h.topMph) / DriveSim.MetersPerSecondToMph, pull = h.pull > 0f ? h.pull : 2.4f;
            float a = h.accel * (1f - Mathf.Pow(Mathf.Clamp01(c.Speed / free), pull));
            return Mathf.Max(.05f, a * Mathf.Lerp(.75f, 1f, c.Traits.Aggression));
        }
        // A sporty car with the pedal down: strong off the line, fading at speed as a real one does (about 2 m/s² at 115 mph).
        static float RaceAccel(TrafficCar c) => Mathf.Lerp(5f, 1.2f, Mathf.InverseLerp(20f, 62f, c.Speed));
        static float Headway(TrafficCar c)
        {
            if (c.TestHeadway > 0f) return c.TestHeadway;
            if (c.Kind == DriverKind.Tailgater) return .42f + (1f - c.Traits.Aggression) * .4f;
            if (c.Kind == DriverKind.Truck) return 2.6f; // truckers follow farther back: they know how long they take to stop
            return 1.75f - .85f * c.Traits.Aggression + (1f - c.Traits.Attention) * .35f;
        }
        static float MinGap(TrafficCar c) => c.Kind == DriverKind.Truck ? 6f : c.Kind == DriverKind.Tailgater ? 1.6f : 3f;
        // Unskilled drivers don't ease off early: they leave the braking late and then brake harder.
        static float ComfortBrake(TrafficCar c) => Heavy(c) ? Mathf.Lerp(2.6f, 1.7f, c.Skill) : Mathf.Lerp(3.8f, 2.3f, c.Skill); // a heavy vehicle plans its stops gentler
        float AccelFor(TrafficCar c, float gap, float leadV) => Idm(c.Speed, c.Desired, MaxAccel(c), ComfortBrake(c), Headway(c), MinGap(c), gap, leadV);

        void Think(TrafficCar c, int i, float dt, bool far)
        {
            if (c.Wrecked)
            {
                // Out of control: a car skidding sideways sheds speed fast (about 0.7 g); a bike sliding on its side less (about 0.45 g).
                float skid = c.Def.category == "motorcycle" ? 4.4f : Mathf.Abs(c.Yaw) > .3f ? 6.9f : 6f;
                c.Accel = c.Speed > 0f ? -skid : 0f; c.Braking = c.Speed > .1f; c.Signal = 0; c.Hazards = true; return;
            }
            c.Cooldown -= dt;
            c.StartledLeft -= dt;
            c.Hurry = false;
            if (c.Cause != CrashCause.None && !c.Involved && (c.CauseLeft -= dt) <= 0f) c.Cause = CrashCause.None;

            float laneCenter = LaneCenter(c.S, c.Lane);
            Scan(i, laneCenter, c.Width, out float gap, out float leadV, out float backGap, out float backV, out var leader);
            // A camper with someone riding their bumper wears down, unless they're the stubborn kind.
            bool leadPlayer = scanLeadPlayer, backPlayer = scanBackPlayer;
            if (c.Kind == DriverKind.Camper)
            {
                // The player's horn and high beams wear a camper down faster.
                float push = backPlayer ? 1f + (PlayerHorn ? 2f : 0f) + (PlayerFlash ? 1.5f : 0f) : 1f;
                c.Pressured = backGap < Mathf.Max(12f, c.Speed * .9f) && backV > c.Speed - 1f ? c.Pressured + dt * push : Mathf.Max(0f, c.Pressured - dt * .5f);
            }
            else if (!c.EyesDown) Yielding(c, backGap, backV, backPlayer, dt); // looking at the phone, nobody checks the mirror
            if (!c.EyesDown) Tailgated(c, backGap, backPlayer, dt);
            if (Mathf.Abs(c.Lateral - laneCenter) > .4f)
            {
                Scan(i, c.Lateral, c.Width, out float g2, out float v2, out _, out _, out var l2);
                if (g2 < gap) { gap = g2; leadV = v2; leader = l2; leadPlayer = scanLeadPlayer; }
            }
            // Something lying in the road (6.2): seen in time it's a lane to leave (and, if big, a stop to make).
            float objectGap = ObjectAhead(c, i, dt, out bool brakeFor, out int avoid);
            if (brakeFor && objectGap < gap) { gap = objectGap; leadV = 0f; leader = null; leadPlayer = false; }
            // Rush hour: the jam past the window ahead (6.5).
            float jamGap = JamAhead(c, out float jamV);
            if (jamGap < gap) { gap = jamGap; leadV = jamV; leader = null; leadPlayer = false; }
            float fireGap = FireAhead(c); // nobody drives into burning fuel (6.7)
            if (fireGap < gap) { gap = fireGap; leadV = 0f; leader = null; leadPlayer = false; }

            // Reactions lag by a moment, more for an inattentive driver, and more again with a phone in hand (6.1).
            c.ReactionLeft -= dt;
            if ((c.ReactionLeft <= 0f && !c.EyesDown) || c.SeenLeadSpeed < 0f) { c.SeenLeadSpeed = float.IsInfinity(gap) ? -1f : leadV; c.ReactionLeft = .1f + (1f - c.Traits.Attention) * .7f + (c.OnPhone ? .5f : 0f); }
            float seen = c.SeenLeadSpeed >= 0f ? c.SeenLeadSpeed : leadV;

            // A lane that ends behaves like a parked car at its end.
            float end = LaneEnd(c.S, c.Lane, LaneEndLook);
            float endGap = float.IsInfinity(end) ? float.PositiveInfinity : Mathf.Max(0f, end - c.S - 30f);

            // A driver with a grudge drives at the player, not just around them.
            c.SinceChange += dt; c.HonkCooldown -= dt; c.BrakeCheckLeft -= dt; c.RageTimer -= dt; c.RamCooldown -= dt; c.GrudgeCooldown -= dt; c.YieldedFor -= dt; c.YieldFor -= dt;
            c.AngryFlash = false; c.TightFollow = false; c.RamAccel = float.NaN; c.WantLane = c.AskedLane;
            bool near = !far && player.Present && c.Police == null;
            float cap = float.PositiveInfinity;
            // The speed this driver wants follows the posted limit as it changes.
            if (!c.HoldDesired) c.Desired = c.Regular != null ? CruiseFor(c.Regular, c.S) : CruiseAt(c, c.S);
            // Slowing down on a tailgater to make the point (regulars with a grudge do this in Personal).
            if (c.Regular == null && c.BlockLeft > 0f) { c.BlockLeft -= dt; c.Desired = Mathf.Min(c.Desired, c.BlockSpeed); }
            SeePolice(c);
            StepPhone(c, i, dt, near);
            if (c.OnPhone && !c.HoldDesired) c.Desired *= c.PhoneSlow; // texting drivers drift a few mph under their usual pace
            if (c.PullingOver) PullOver(c, dt);
            else if (Pushing(c)) c.RamAccel = Mathf.Clamp((player.SpeedS - c.Speed) * 3f, -6f, 4f); // a PIT (8.7)
            else if (near) cap = Personal(c, gap, leadPlayer, backGap, backPlayer, dt);
            if (near) Challenge(c, dt);
            StartWander(c, i, dt);
            WatchScenes(c, i, dt, ref avoid);
            if (avoid >= 0 && c.WantLane < 0 && !c.PullingOver) c.WantLane = avoid;
            StepRunOff(c, dt);
            ExpressPlan(c, i, dt);
            // For tests: how long this driver has been around, and the gap they keep when following at speed.
            c.Age += dt;
            if (!float.IsInfinity(gap) && gap < 80f && c.Speed > 15f) { c.GapSum += gap / c.Speed; c.GapSamples++; }

            float a = c.TightFollow && leadPlayer ? Idm(c.Speed, c.Desired, MaxAccel(c), 2.6f, .35f, 1.5f, gap, seen) : AccelFor(c, gap, seen);
            a = PhoneAccel(c, a);
            a = Surprise(c, a, gap, leadV, leader, leadPlayer, dt); // brake lights ahead take a moment to register (6.2)
            a = BrakeTaps(c, a, dt);
            if (c.TailTapLeft > 0f) { c.TailTapLeft -= dt; a = Mathf.Min(a, -1.8f); } // a warning tap: brake lights, a little slowing
            if (c.SuddenLeft > 0f) { c.SuddenLeft -= dt; a = Mathf.Min(a, c.SuddenAccel); } // braking hard for a missed exit (6.2)
            if (c.Alert && !PlayerChaser(c)) a = Mathf.Min(a, -.8f); // trouble ahead: off the gas
            a = Mathf.Min(a, LetIn(c, i)); // making room for someone whose lane ends (6.3)
            a = SlowStart(c, a, dt);
            if (endGap < 160f) a = Mathf.Min(a, AccelFor(c, endGap, 0f));
            if (c.StartledLeft > 0f) a = Mathf.Min(a, -2.5f);
            a = Mathf.Min(a, cap);
            if (c.PullingOver && c.Desired <= 0f) a = Mathf.Min(a, -1.5f); // stopped on the shoulder means stopped, not creeping
            if (c.BrakeCheckLeft > 0f) a = Mathf.Min(a, -7f);
            bool ramming = !float.IsNaN(c.RamAccel);
            if (ramming) a = c.RamAccel;

            // Once they've seen it, they brake as hard as it takes. Looking at the phone, or in the moment before it registers,
            // nothing happens (6.2: until then this caught every distracted driver in time).
            float closing = c.Speed - leadV;
            if (!ramming && !c.EyesDown && c.SurpriseLeft <= 0f && !float.IsInfinity(gap) && (gap < c.Speed * .22f + 1f || (closing > 1f && gap / closing < 1.7f)))
            {
                a = Mathf.Min(a, -Mathf.Lerp(5f, 8.5f, Mathf.Clamp01(closing / 14f)));
                if (c.OnPhone && closing > 3f) PhoneScare(c); // a near miss puts the phone down
                if (c.Cause == CrashCause.None && leader != null && leader.Cause != CrashCause.None) SetCause(c, leader.Cause); // their trouble is now mine
                if (closing > 2f) Evade(c, i, gap, closing);
            }
            if (near) Judge(c, a, gap, leadPlayer, backGap, backPlayer, dt);

            float brakeCap = Grip(c);
            if (c.Sheet != null && c.Sheet.brakeLag > 0f)
            {
                // Air brakes (7.4): the pressure builds over about 0.45 s; meanwhile only the engine and the air slow it.
                float want = Mathf.Clamp01(-a / brakeCap);
                c.BrakeLevel = Mathf.MoveTowards(c.BrakeLevel, want, dt / (want > c.BrakeLevel ? c.Sheet.brakeLag : .3f));
                if (a < 0f) a = Mathf.Max(a, -brakeCap * c.BrakeLevel - .3f);
            }
            c.Accel = Mathf.Clamp(a, -brakeCap, MaxAccel(c)); // no harder than the tires (or a heavy vehicle's brakes) allow
            c.Braking = c.Accel < -1.1f;
            UpdateTailgate(c, gap, leadV, leader, dt);
            c.Hazards = c.PullingOver && (c.Lane == 0 && c.Offset > 1.5f || c.Speed < 8f);
            if (c.PullingOver) c.Signal = c.Hazards ? 0 : 1;
            if (!far || !float.IsInfinity(end)) UpdateLaneChange(c, i, a, dt, !float.IsInfinity(end));
        }

        void UpdateTailgate(TrafficCar c, float gap, float leadV, TrafficCar leader, float dt)
        {
            bool stuck = (c.Kind == DriverKind.Tailgater && !float.IsInfinity(gap) && gap < 26f && leadV < c.Desired - 1.5f && c.Speed > 12f) || c.AngryFlash;
            c.BehindTimer = stuck ? c.BehindTimer + dt : Mathf.Max(0f, c.BehindTimer - dt * 2f);
            c.FlashTimer -= dt;
            if (c.BehindTimer > 1.5f && c.FlashTimer < -1.6f) c.FlashTimer = .9f; // a burst of high beams every couple of seconds
            c.FlashingHighBeams = c.FlashTimer > 0f && Mathf.Repeat(clock * 5f, 1f) < .5f;
        }

        void UpdateLaneChange(TrafficCar c, int i, float currentAccel, float dt, bool laneEnding)
        {
            if (c.Changing) { if (c.ChangeTime / c.ChangeDuration > .75f) c.Signal = 0; return; }
            if (c.PendingLane >= 0)
            {
                c.SignalLeft -= dt;
                if (!Allowed(c, i, c.PendingLane, laneEnding || c.Hurry, out _)) { CancelSignal(c); return; }
                if (c.SignalLeft <= 0f) StartChange(c, c.PendingLane);
                return;
            }
            c.Signal = 0;
            if (c.Cooldown > 0f && !c.Hurry) return;
            if (c.OnPhone && !laneEnding && !c.Hurry || c.StayInLane) return; // a texter stays put unless their lane is running out
            if (c.RunOff != 0) return; // half asleep

            int lanes = LaneCount(c.S);
            int maxLane = (int)MaxLaneFor(c.Kind, lanes);
            int best = -1; float bestScore = 0f;
            // Lanes are numbered from the right, so a higher number is further left.
            for (int dir = -1; dir <= 1; dir += 2)
            {
                int to = c.Lane + dir;
                if (to < 0 || to > maxLane) continue;
                if (!float.IsInfinity(LaneEnd(c.S, to, LaneEndLook))) continue; // never into a lane that ends (or is closed) ahead
                if (!ExpressAllows(c, to)) continue; // the 95 Express poles (6.4)
                if (!Allowed(c, i, to, laneEnding || c.Hurry, out float newAccel)) continue;
                float score = Score(c, dir, newAccel - currentAccel, laneEnding, lanes);
                if (score > bestScore) { bestScore = score; best = to; }
            }
            if (best < 0) { c.Cooldown = .4f; return; }
            BeginSignal(c, best, laneEnding || c.Hurry);
        }

        float Score(TrafficCar c, int dir, float gain, bool laneEnding, int lanes)
        {
            if (laneEnding) return dir == MergeDir(c) ? 10f + gain : -1f; // out of the ending lane, on the side with lanes left
            if (clock < c.SirenUntil && c.Police == null) return gain > -2.5f ? (dir < 0 ? 5f : 3.5f) + gain : -1f; // a siren right behind: out of its way, either side (8.7)
            if (c.WantLane >= 0) return c.WantLane != c.Lane && Math.Sign(c.WantLane - c.Lane) == dir ? 2.5f + gain * .2f : -1f;
            // Moving over for someone faster: right is the only way, even into a slightly slower lane.
            if (c.YieldFor > 0f && c.Kind != DriverKind.Camper && c.Kind != DriverKind.Truck) return dir < 0 && gain > -.8f ? 3f + gain : -1f;
            bool wantsPass = c.Speed < c.Desired - 1f;
            switch (c.Kind)
            {
                case DriverKind.Camper:
                    // Heads for the left lane and sits there. Most give in and move over once someone has ridden their bumper long
                    // enough, then drift back left a while later; about a third never do.
                    if (c.Pressured > c.Patience)
                    {
                        if (dir > 0) return -1f;
                        if (gain > -.6f) { c.Pressured = 0f; c.YieldedFor = Rand(25f, 70f); CamperYields++; return 2f + gain; }
                        return -1f;
                    }
                    if (c.YieldedFor > 0f) return -1f;
                    return dir > 0 ? 3f + gain : -1f;
                case DriverKind.Truck:
                    if (dir < 0) return c.Lane > 0 && gain > -.15f ? .4f + gain : -1f;
                    return wantsPass && gain > .45f && c.Speed > 18f ? gain - .3f : -1f;
                case DriverKind.Tailgater:
                    // Rides the bumper for a while before giving up and going around.
                    if (c.BehindTimer < 7f && gain > 0f && c.Speed > 15f) return -1f;
                    return wantsPass && gain > .1f ? gain + .3f : -1f;
                case DriverKind.Weaver:
                    return wantsPass && gain > .06f ? gain + .1f : -1f;
                default:
                {
                    if (!LaneSorting)
                    {
                        if (dir < 0) return gain > -.2f ? c.Traits.LaneDiscipline * .55f + gain : -1f;
                        return wantsPass && gain > .22f ? gain - .05f : -1f;
                    }
                    // Lanes sort by speed: each driver has a lane they settle in, further left the faster they like to go.
                    int pref = PreferredLane(c, lanes);
                    if (dir < 0)
                    {
                        if (gain <= -.2f) return -1f;
                        // Keep right when they belong further right; a fast driver doesn't drop back just to be polite.
                        return c.Lane > pref ? c.Traits.LaneDiscipline * .55f + .25f + gain : c.Traits.LaneDiscipline * .2f - .15f + gain;
                    }
                    // Most drivers pull out to pass once the car ahead is clearly slower than they want to go.
                    if (wantsPass && gain > .22f) return gain - .05f;
                    // Fast drivers drift over toward their lane even without a car to pass, as long as it isn't slower.
                    return c.Lane < pref && gain > -.05f ? .3f + gain : -1f;
                }
            }
        }

        bool Allowed(TrafficCar c, int i, int lane, bool urgent, out float newAccel)
        {
            float lat = LaneCenter(c.S, lane);
            Scan(i, lat, c.Width, out float gap, out float leadV, out float backGap, out float backV, out _);
            newAccel = AccelFor(c, gap, leadV);
            float boldness = c.Traits.Aggression;
            // Unskilled drivers misjudge gaps and squeeze into tighter ones.
            float judge = Mathf.Lerp(.75f, 1.05f, c.Skill);
            float front = ((urgent ? 4f : 7f) + c.Speed * Mathf.Lerp(.55f, .28f, boldness)) * judge;
            // Closing in on the player is the whole point for someone with a grudge.
            if (scanLeadPlayer && c.WantLane == lane && c.Regular != null && c.Regular.Level >= 2) front = 4f + c.Speed * .12f;
            // Weaving after the player: a skilled driver threads gaps they can read; a bad one squeezes into ones they can't.
            else if (Chasing(c)) { var st = Style(c.Regular); judge *= st == ChaseStyle.Skilled ? .7f : st == ChaseStyle.Sloppy ? .45f : 1f; front = ((urgent ? 4f : 7f) + c.Speed * Mathf.Lerp(.55f, .28f, boldness)) * judge; }
            else if (PlayerChaser(c)) { judge *= .5f; front = (4f + c.Speed * .28f) * .5f + Mathf.Max(0f, c.Speed - leadV) * 1.1f; } // lights and siren, and trained for it (8.7)
            else if (leadV < c.Speed && gap / Mathf.Max(.1f, c.Speed - leadV) < 3.5f) return false;
            if (gap < front) return false;
            float rear = ((urgent ? 5f : 8f) + backV * Mathf.Lerp(.5f, .25f, boldness) + Mathf.Max(0f, backV - c.Speed) * 2.4f) * judge;
            // Cutting in on the player on purpose leaves them a fraction of the room anyone else would get.
            if (c.CutIn && scanBackPlayer) rear = 3f + Mathf.Max(0f, backV - c.Speed) * .8f;
            if (scanBackPlayer && PlayerChaser(c)) rear = 2.5f + Mathf.Max(0f, backV - c.Speed) * .8f; // cutting in front of you to box you in (8.7)
            else if (c.Police != null && c.Police.Lights) rear = 7f + backV * .2f + Mathf.Max(0f, backV - c.Speed) * 1.8f; // the lights are asking
            return backGap >= rear;
        }

        void BeginSignal(TrafficCar c, int lane, bool urgent)
        {
            c.PendingLane = lane;
            c.Signal = lane > c.Lane ? -1 : 1;
            c.SignalLeft = c.Signals ? (urgent ? .7f : Mathf.Lerp(.5f, 1.8f, c.Traits.LaneDiscipline)) : 0f;
            if (!c.Signals) c.Signal = 0; // some people just don't
        }

        void CancelSignal(TrafficCar c) { c.PendingLane = -1; c.Signal = 0; c.Cooldown = Rand(.8f, 2.5f); }

        void StartChange(TrafficCar c, int lane)
        {
            int was = c.Lane;
            c.ChangeFrom = c.Lateral - c.Sway - LaneCenter(c.S, lane); // the sway carries on on top, so leave it out (it twitched the car before)
            c.Lane = lane; c.PendingLane = -1; if (lane == c.AskedLane) c.AskedLane = -1; c.SinceChange = 0f; c.Changes++;
            c.ChangeTime = 0f;
            // Measured US lane changes take about 4.6 s on average, most 3 to 7 (Toledo and Zohar 2007; NHTSA's naturalistic
            // study, Lee et al. 2004, longer still). Weavers cut across in a little over 2; emergency swerves set their own (6.2).
            c.ChangeDuration = c.Kind == DriverKind.Truck ? 6.5f : (c.Kind == DriverKind.Weaver ? 2.3f : Mathf.Lerp(5.2f, 3f, c.Traits.Aggression)) * Mathf.Lerp(.8f, 1.05f, c.Skill);
            if (PlayerChaser(c)) c.ChangeDuration = 2f; // trained, and in a hurry (8.7)
            float wait = Chasing(c) ? (Style(c.Regular) == ChaseStyle.Hothead ? 3f : Style(c.Regular) == ChaseStyle.Skilled ? .5f : .9f) : c.Regular != null && c.Regular.Level >= 2 ? 1.2f : c.Kind == DriverKind.Weaver ? 2.5f : c.Kind == DriverKind.Tailgater ? 5f : c.Kind == DriverKind.Camper ? 1.5f : Mathf.Lerp(11f, 5f, c.Traits.Aggression);
            c.Cooldown = c.ChangeDuration + Rand(wait * .6f, wait * 1.5f);
            // With another lane closing just beyond this one, there is no time to dawdle.
            if (!float.IsInfinity(LaneEnd(c.S, lane, LaneEndLook))) c.Cooldown = c.ChangeDuration + .4f;
            LaneChanges++;
            if (c.Signal != 0) LaneChangesSignaled++;
            ExpressCrossed(c, was, lane);
        }

        // --------------------------------------------------------------- motion

        void Move(TrafficCar c, float dt)
        {
            if (c.Police != null && c.Police.Parked && c.Police.Across != 0f) { c.Yaw = c.Police.Across; return; } // across the road (8.7)
            c.Speed = Mathf.Max(0f, c.Speed + c.Accel * dt);
            c.S += c.Speed * dt;
            if (c.Wrecked)
            {
                c.Lateral += c.OffsetVelocity * dt;
                c.OffsetVelocity = Mathf.MoveTowards(c.OffsetVelocity, 0f, 5f * dt);
                // Out to the median wall on the left, or the guardrail line past the right shoulder: a car sliding into either
                // bounces off it and loses speed.
                float hw = path.HalfWidth(c.S), half = Span(c) / 2f;
                float lo = -hw - World.RoutePath.BarrierLeft + half, hi = hw + World.RoutePath.BarrierRight - half;
                if (c.Lateral < lo || c.Lateral > hi)
                {
                    float into = c.Lateral < lo ? -c.OffsetVelocity : c.OffsetVelocity;
                    if (into > 1f) { c.OffsetVelocity *= -.3f; c.Speed *= .85f; c.YawRate += (c.Lateral < lo ? 1f : -1f) * Mathf.Min(1.5f, into * .3f); }
                    else if (into > 0f) c.OffsetVelocity = 0f;
                    c.Lateral = Mathf.Clamp(c.Lateral, lo, hi);
                }
                c.Yaw += c.YawRate * dt;
                // Skidding tires (or a bike's side on the asphalt) slow the spin down.
                c.YawRate = Mathf.MoveTowards(c.YawRate, 0f, (c.Def.category == "motorcycle" ? .8f : 1.1f) * dt);
                return;
            }
            float from = 0f;
            if (c.ChangeDuration > 0f)
            {
                c.ChangeTime += dt;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(c.ChangeTime / c.ChangeDuration));
                from = c.ChangeFrom * (1f - k);
                if (c.ChangeTime >= c.ChangeDuration) c.ChangeDuration = 0f;
            }
            if (c.ShoveLeft > 0f && Mathf.Abs(c.Offset) < (Pushing(c) ? 3.4f : 2.6f))
            {
                // Swerving into the player on purpose, not drifting back to the lane.
                c.ShoveLeft -= dt;
                c.OffsetVelocity = Mathf.MoveTowards(c.OffsetVelocity, c.ShoveDir * 4.5f, 25f * dt);
            }
            else { c.ShoveLeft = 0f; c.OffsetVelocity += ((c.ShoulderOffset - c.Offset) * 3f - c.OffsetVelocity * 3.2f) * dt; }
            c.Offset += c.OffsetVelocity * dt;
            // Everyone sways a little in the lane; inattentive and unskilled drivers sway more, and now and then drift onto the line.
            float drift = Mathf.Sin(clock * .55f + c.Phase) * ((1f - c.Traits.Attention) * .32f + (1f - c.Skill) * .2f + (Chasing(c) && Style(c.Regular) == ChaseStyle.Sloppy ? .45f : 0f)) + WanderOffset(c, dt) + c.PhoneDrift;
            float lat = LaneCenter(c.S, c.Lane) + from + drift + c.Offset;
            c.Sway = drift + c.Offset;
            float side = (lat - c.Lateral) / Mathf.Max(.001f, dt);
            c.Lateral = lat;
            // A driver still in control never points more than about 25° off the lane, however hard a bump pushed them
            // sideways; past that they'd have lost it (and be wrecked). This was the sideways snap of the second playtest.
            // A knock the driver caught swings the nose and dies away in about a second (a damped spring).
            c.WobbleRate += (-c.Wobble * 28f - c.WobbleRate * 6.5f) * dt;
            c.Wobble += c.WobbleRate * dt;
            c.Yaw = Mathf.Clamp(Mathf.Atan2(side, Mathf.Max(4f, c.Speed)) + c.Wobble, -.44f, .44f);
        }

        // --------------------------------------------------------------- contact

        // Contact between traffic vehicles (Collide, EndHit, SideHit) is in TrafficCrashes.cs (6.2).

        /// <summary>For tests: wrecks a car as a crash would, spinning at the given rate (rad/s).</summary>
        public void ForceWreck(TrafficCar c, float yawRate) { if (c.Cause == CrashCause.None) SetCause(c, CrashCause.Player, float.PositiveInfinity); Wreck(c, yawRate); }

        void Wreck(TrafficCar c, float yawRate, float side = 0f)
        {
            if (!c.Wrecked) { c.YawRate = yawRate; MaybeIgnite(c, c.Speed); } // a crashed tanker may burn (6.7)
            if (c.Def.category == "motorcycle" && c.DownAt < 0f) { c.DownAt = clock; c.DownSide = side != 0f ? Mathf.Sign(side) : (yawRate >= 0f ? 1f : -1f); thrown.Add(c); }
            c.Wrecked = true; c.Involved = true; c.Signal = 0; c.PendingLane = -1; c.ChangeDuration = 0f; c.PullingOver = false; c.Wobble = 0f;
            c.RunOff = 0; c.ShoulderOffset = 0f; c.SuddenLeft = 0f; c.PhoneLeft = 0f; c.EyesDown = false;
        }

        /// <summary>After a minor crash: signal right, work over to the right lane, onto the shoulder, stop, hazards on, and
        /// wait a while (police come in M8), then carry on.</summary>
        void PullOver(TrafficCar c, float dt)
        {
            c.PullOverLeft -= dt;
            if (c.PullOverLeft <= 0f) { c.PullingOver = false; c.ShoulderOffset = 0f; return; }
            c.WantLane = 0;
            bool onShoulder = c.Lane == 0 && c.Offset > 2.4f;
            c.ShoulderOffset = c.Lane == 0 ? 3.3f : 0f;
            c.Desired = onShoulder ? 0f : Mathf.Min(c.Desired, c.Lane == 0 ? 9f : 16f);
            c.HoldDesired = false;
        }

        /// <summary>
        /// Resolves contact between one traffic vehicle and the player as two bodies trading a push (6.0, reworked after the
        /// creator's playtest): the push along the line of contact depends on how fast they close and on both masses, with a
        /// little bounce (bodywork absorbs most of it) and some sliding friction across it. Where the push lands, away from a
        /// vehicle's middle, turns it. The other driver keeps control unless the push slides their tires past their grip
        /// (about 7 degrees of slip for a car, far less for a bike, or a spin a driver can't catch); a knock they catch makes
        /// the car wobble, then they pull over. A fallen bike is under the car, not in front of it. Player position, speed,
        /// spin and damage come back through ApplyVehicleHit.
        /// </summary>
        public void HitPlayer(DriveSim car)
        {
            if (car == null) return;
            if (!player.Present) { car.SetGround(0f, 0f, 0f); return; } // on an exit road: the road itself
            const float Bounce = .15f, Friction = .45f;
            // The tractor's box, then a rig's trailer's (7.4): the trailer is hit as part of the whole rig.
            for (int box = 0; box < (player.HasTrailer ? 2 : 1); box++)
            for (int k = 0; k < Cars.Count; k++)
            {
                var c = Cars[k];
                float pS = box == 0 ? player.S : player.TS, pL = box == 0 ? player.Lateral : player.TLateral;
                float pHL = box == 0 ? player.HalfLength : player.THalfLength, pHW = box == 0 ? player.HalfWidth : player.THalfWidth;
                float ds = pS - c.S, dl = pL - c.Lateral;
                bool across = !c.Wrecked && c.Police != null && c.Police.Across != 0f; // a roadblock (8.7)
                float overS = pHL + (across ? Extent(c) : c.Length) / 2f - Mathf.Abs(ds);
                float overL = pHW + (across ? Span(c) : c.Width) / 2f - Mathf.Abs(dl);
                if (overS <= 0f || overL <= 0f) continue;
                if (box == 0 && RideOrClear(c, car, dl)) continue; // a ramp, a roof, or flying over it (6.6)

                float mp = car.Car.mass, mc = c.Mass, mEff = mp * mc / (mp + mc);
                bool fresh = clock - c.LastPlayerHit > .45f;
                bool bike = c.Def.category == "motorcycle";
                if (bike && c.DownAt >= 0f) { RunOver(c, car, dl, fresh); continue; }

                // The player's velocity relative to this vehicle, and the line of contact (from the vehicle toward the player).
                float cLat = (c.Lateral - c.PrevLateral) / Mathf.Max(.001f, lastDt);
                float relS = player.SpeedS - c.Speed, relL = player.SpeedLat - cLat;
                bool endHit = overS < overL;
                float nS = endHit ? (ds >= 0f ? 1f : -1f) : 0f, nL = endHit ? 0f : (dl >= 0f ? 1f : -1f);
                float closing = -(relS * nS + relL * nL);
                float sepS = nS * overS, sepL = nL * overL;
                float dvS = 0f, dvL = 0f, damage = 0f, crush = 0f, yawKick = 0f, impact = 0f;
                bool playerFault = endHit ? nS < 0f : Mathf.Abs(player.SpeedLat) >= Mathf.Abs(cLat);

                if (closing > .05f)
                {
                    // Pressed together after the first moment, only the closing is taken out (no bounce, no friction, no
                    // damage): pushing a car along is possible, being glued to one is not.
                    float jn = (fresh ? 1f + Bounce : 1f) * mEff * closing;
                    float tS = endHit ? 0f : relS, tL = endHit ? relL : 0f, tSpeed = Mathf.Sqrt(tS * tS + tL * tL);
                    float jt = fresh && tSpeed > .01f ? Mathf.Min(Friction * jn, mEff * tSpeed) : 0f;
                    // The push on the traffic vehicle (and the opposite on the player's car).
                    float jS = -nS * jn + (jt > 0f ? tS / tSpeed * jt : 0f), jL = -nL * jn + (jt > 0f ? tL / tSpeed * jt : 0f);
                    float dvcS = jS / mc, dvcL = jL / mc;
                    // Where it landed on each body, from its middle, and how much that turns it (+ is nose to the right).
                    float rS = endHit ? nS * c.Length / 2f : Mathf.Clamp(ds, -c.Length / 2f, c.Length / 2f);
                    float rL = endHit ? Mathf.Clamp(dl, -c.Width / 2f, c.Width / 2f) : nL * c.Width / 2f;
                    float spinC = (rS * jL - rL * jS) / (mc * (c.Length * c.Length + c.Width * c.Width) / 12f);
                    float prS = endHit ? -nS * pHL : Mathf.Clamp(-ds, -pHL, pHL);
                    float prL = endHit ? Mathf.Clamp(-dl, -pHW, pHW) : -nL * pHW;
                    float spinP = (prS * -jL - prL * -jS) / (mp * 2.1f);
                    dvS = -jS / mp; dvL = -jL / mp;
                    if (fresh && box == 0) yawKick = Mathf.Clamp(spinP, -1.4f, 1.4f);
                    else if (fresh && car.Rig != null) car.Rig.YawRate += Mathf.Clamp(spinP * 3f, -.6f, .6f); // a hit on the trailer swings it

                    // The PIT isn't a bump but a steady push on the back corner: the tail goes one way and the nose the other (8.7).
                    if (!endHit && box == 0 && Pushing(c) && ds > .8f) yawKick -= nL * PitTurn * lastDt;
                    c.Speed = Mathf.Max(0f, c.Speed + dvcS);
                    c.OffsetVelocity += dvcL;
                    if (fresh)
                    {
                        impact = closing;
                        // Will this driver keep it? Sideways slip at either axle against the road speed, and the spin.
                        float v = Mathf.Max(8f, c.Speed), axle = c.Length * .38f;
                        float slip = Mathf.Max(Mathf.Abs(dvcL + spinC * axle), Mathf.Abs(dvcL - spinC * axle)) / v;
                        bool loses = bike ? slip > .045f || Mathf.Abs(spinC) > .3f || Mathf.Abs(dvcS) > 2.6f
                                          : slip > .14f || Mathf.Abs(spinC) > .9f || Mathf.Abs(dvcS) > 9f; // stability control (standard since 2012) catches a fair twist
                        LastHit = System.FormattableString.Invariant($"{(endHit ? "end" : "side")} closing={closing:F1} dvS={dvcS:F1} dvL={dvcL:F1} spin={spinC:F2} slip={slip:F3} loses={loses} rS={rS:F1} rL={rL:F1}");
                        c.LastPush = Mathf.Sqrt(dvcS * dvcS + dvcL * dvcL); MaybeThrow(c, c.Speed - dvcS, c.Speed); // no seatbelt (7.6)
                        bool chaser = PlayerChaser(c); // trained for this: it takes a good deal more to lose one, and nothing if they're the one pushing
                        if (chaser) loses = !Pushing(c) && (slip > .24f || Mathf.Abs(spinC) > 1.8f || Mathf.Abs(dvcS) > 9f);
                        if (c.Wrecked) c.YawRate += spinC;
                        else if (loses) Wreck(c, Mathf.Clamp(spinC * 1.3f, -3.5f, 3.5f), dvcL); // the rear lets go, so the turn keeps building a moment
                        else
                        {
                            // Caught it: the nose swings and settles, they brake, and after a real knock they pull over.
                            c.WobbleRate += spinC * .8f + dvcL / v;
                            if (!chaser) c.StartledLeft = 1.3f;
                            float knock = Mathf.Sqrt(dvcS * dvcS + dvcL * dvcL);
                            if (!c.PullingOver && c.Police == null && c.Kind != DriverKind.Truck && (knock > 1.2f || bike && knock > .6f))
                            {
                                c.PullingOver = true; c.PullOverLeft = Rand(60f, 120f); PullOvers++;
                                Notice?.Invoke($"The {c.Def.name.ToLower()} pulls onto the shoulder after the crash. In Florida, leaving the scene of a crash is a crime.");
                            }
                        }
                        // The player's damage grows with the speed change they took; the nose crumples when they hit with it.
                        float change = Mathf.Sqrt(dvS * dvS + dvL * dvL);
                        damage = impact < 1f ? 0f : .75f * Mathf.Pow(change / 26f, 2f) + jt / mp * .02f; // two cars resting against each other don't wear each other out
                        if (endHit && nS < 0f) crush = Mathf.Min(.5f, change * .022f);
                    }
                }
                if (fresh && impact >= 1f)
                {
                    c.LastPlayerHit = clock; c.Involved = true; c.ShoveLeft = 0f;
                    if (c.Cause == CrashCause.None) SetCause(c, CrashCause.Player, float.PositiveInfinity);
                    CrashesWithPlayer++;
                    if (playerFault && c.Police == null && clock - c.RamAt > 1.5f) Grudge(c, Grievance.Hit, .3f + impact * .025f + (c.Wrecked ? .3f : 0f));
                }
                car.ApplyVehicleHit(sepS, sepL, dvS, dvL, damage, crush, yawKick, impact, -dl);
                player.S += sepS; player.Lateral += sepL; player.TS += sepS; player.TLateral += sepL;
            }
            SetPlayerGround(car);
            PlayerInFire(car);
            PlayerHitsObjects(car);
            PoleBump(car);
        }

        public int PullOvers, RunOvers;
        /// <summary>For tests: the numbers behind the last fresh hit.</summary>
        public string LastHit = "";

        // A bike on its side is low enough to go under the car: the car rides over it with a jolt (front wheels, then rear),
        // and drags and flings the bike along a little.
        void RunOver(TrafficCar bike, DriveSim car, float dl, bool fresh)
        {
            if (!fresh || Mathf.Abs(player.SpeedS - bike.Speed) < 1f) return;
            bike.LastPlayerHit = clock; bike.Involved = true; RunOvers++;
            float rel = player.SpeedS - bike.Speed;
            bike.Speed = Mathf.Max(0f, bike.Speed + rel * .45f);
            bike.YawRate += (dl >= 0f ? -1f : 1f) * Mathf.Min(2f, Mathf.Abs(rel) * .08f);
            car.ApplyVehicleHit(0f, 0f, -Mathf.Sign(rel) * Mathf.Min(1.2f, Mathf.Abs(rel) * bike.Mass / car.Car.mass * .5f), 0f, .015f, 0f, 0f, 2.5f, -dl);
            car.RunOverBumps++;
        }
    }
}
