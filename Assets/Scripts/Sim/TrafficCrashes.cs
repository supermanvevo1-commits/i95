using System;
using System.Collections.Generic;
using UnityEngine;

namespace SurviveI95.Sim
{
    /// <summary>Why a driver is braking hard or lost control (6.2). Every crash traces back to one of these; None is a bug.</summary>
    public enum CrashCause { None, Phone, SuddenBrake, BlindSpot, Drowsy, Debris, Gator, Spill, Player, Chaser, Rubberneck, Drifting, WorkZone, TankerFire }

    /// <summary>What the incident schedule can set off, in the creator's game weights (VISION.md).</summary>
    public enum IncidentKind { RearEnd, Sideswipe, RunOff, Debris, Gator, Spill, Tanker }

    public enum RoadObjectKind { Tread, Tire, Ladder, Mattress, Plywood, Box, Crate, Gator, Rider, Drum, ArrowBoard, Sign, Tractor, DisabledCar, Trooper, FireEngine, Ambulance, TowTruck, Hazmat }

    /// <summary>Something lying (or walking) on the road: a lost load, a tire tread, an alligator.</summary>
    public class RoadObject
    {
        public int Id; public RoadObjectKind Kind; public CrashCause Cause;
        public float S, Lateral, Yaw, PrevS, PrevLateral, PrevYaw, Length, Width, Height;
        public bool Walking;
        public object View;
        /// <summary>Work zone devices (6.3): which way the arrow points (+1 right, -1 left; 0 on a sign: a white limit sign), and
        /// a sign's words. Moved once something knocked it.</summary>
        public int Dir; public string Text; public bool Moved;
        internal bool PlayerHit, Announced; internal float Born;
        /// <summary>A thrown motorcycle rider (7.5): the bike they came off.</summary>
        public TrafficCar Rider;
        /// <summary>Out through a windshield rather than off a bike (7.6); how high they are over the road and how fast they rise (the ragdoll says, once there is one).</summary>
        public bool FromCar; public float Up; internal float SpeedUp;
        /// <summary>Its place comes from outside (the player's own body), so it isn't moved here.</summary>
        internal bool Held;
        /// <summary>The vehicle it came off, as a notice would name it ("silver pickup"), or null.</summary>
        internal string From;
        internal float SpeedS, SpeedLat, YawRate, PauseLeft;
        /// <summary>Worth stopping for when there's no way around: it can wreck a car. Treads and empty boxes get driven over.</summary>
        public bool Big => Kind != RoadObjectKind.Tread && Kind != RoadObjectKind.Box && Kind != RoadObjectKind.Sign;
    }

    /// <summary>
    /// Crashes between other drivers (6.2). Until now traffic always stopped in time; here each driver brakes after their own
    /// reaction time and only as hard as their tires allow, so a sudden stop catches whoever follows too close. Triggers stay
    /// rare and real: a driver looking at the phone, someone braking hard for a missed exit, a lane change into the blind spot,
    /// a drowsy drift off the road, debris, an alligator, a spilled load, or the player. A crash ahead blocks lanes; drivers
    /// merge around it and slow down to look.
    /// Reaction times: Green (2000), "How long does it take to stop?": about 0.75 s for an alert driver who expects to brake,
    /// about 1.25 s for an unexpected but common signal like brake lights ahead, 1.5 s for a real surprise.
    /// </summary>
    public partial class TrafficSim
    {
        readonly System.Random crashRng;
        float CR(float a, float b) => a + (float)crashRng.NextDouble() * (b - a);
        bool Chance(float p) => crashRng.NextDouble() < p;
        static readonly object PlayerLead = new object();

        /// <summary>How often something goes wrong on the road around the player. Real I-95 in Miami-Dade: about one crash
        /// per 400,000 vehicle-miles, so a driver passes a fresh scene roughly every hour or two; the game runs a busy day.</summary>
        public float IncidentsPerHour = 2f;
        float incidentNext = -1f;
        static readonly float[] IncidentWeights = { 45f, 25f, 15f, 10f, 3f, 2f, .6f }; // the last: a tanker fire (6.7), once in many runs

        public readonly List<RoadObject> RoadObjects = new List<RoadObject>();
        public Action<RoadObject> ObjectRemoved;
        /// <summary>A knock between traffic cars that didn't wreck either one: where, and the closing speed (m/s), for sound.</summary>
        public Action<TrafficCar, float> Bumped;
        public readonly int[] Incidents = new int[7];
        public int TrafficCrashes, NearMisses;
        public readonly Dictionary<string, int> CrashKinds = new Dictionary<string, int>();
        public readonly Dictionary<CrashCause, int> CrashCauses = new Dictionary<CrashCause, int>();
        /// <summary>Details of every crash with no cause, for finding why. Should stay empty.</summary>
        public readonly List<string> CrashLog = new List<string>();
        public string LastIncident = "";
        /// <summary>For tests: log every crash, not only those without a cause.</summary>
        public bool LogAll;
        readonly Dictionary<int, int> incidentSize = new Dictionary<int, int>();
        int incidentIds, objectIds;
        HashSet<long> contacts = new HashSet<long>(), contactsBefore = new HashSet<long>();
        readonly HashSet<long> counted = new HashSet<long>();
        /// <summary>For tests: how many vehicles each crash so far drew in.</summary>
        public IReadOnlyDictionary<int, int> IncidentSizes => incidentSize;
        float crashNoticeAt = -99f, hitNoticeAt = -99f;

        struct Scene { public float S, Lateral, Weight, Span; }
        readonly List<Scene> scenes = new List<Scene>();
        // Cars out of control or braking very hard, which drivers behind can see over and around the car in front.
        readonly List<Scene> trouble = new List<Scene>();

        // ------------------------------------------------------------ physical limits

        /// <summary>The hardest a driver can brake: tire grip with ABS. A loaded semi stops at about half a g; most riders
        /// don't use all of a bike's brakes.</summary>
        static float Grip(TrafficCar c) => c.Def.category == "motorcycle" ? 6.8f : Heavy(c) && c.Sheet != null ? Mathf.Min(c.Sheet.brake, c.Sheet.gripG * DriveSim.BrakeGrip * 9.81f) : c.Def.category == "freight" || c.Def.category == "recreation" ? 5.2f : c.Def.id.Contains("pickup") || c.Def.id == "suv" || c.Def.id == "minivan" ? 7.8f : 8.3f;

        static bool IsBike(TrafficCar c) => c.Def.category == "motorcycle";

        /// <summary>Seconds from seeing trouble ahead to the foot on the brake (Green 2000). Already braking, it's quicker.</summary>
        float BrakeReaction(TrafficCar c)
        {
            float rt = Mathf.Lerp(1.35f, .75f, c.Traits.Attention);
            if (c.AgeBand == AgeBand.Senior) rt += .12f; else if (c.AgeBand == AgeBand.Elderly) rt += .28f;
            if (c.OnPhone) rt += .3f;
            rt += c.Rubberneck * .35f; // looking at a crash scene, not the road
            rt += CR(-.12f, .12f);
            if (c.Accel < -1f || c.Alert) rt *= .6f; // the foot is already over the brake
            return rt;
        }

        // What a vehicle covers on the road: a wreck that spun sideways blocks more lanes and less length.
        static float Span(TrafficCar c) => c.Wrecked || c.Police != null && c.Police.Across != 0f ? Mathf.Abs(Mathf.Cos(c.Yaw)) * c.Width + Mathf.Abs(Mathf.Sin(c.Yaw)) * c.Length : c.Width;
        static float Extent(TrafficCar c) => c.Wrecked || c.Police != null && c.Police.Across != 0f ? Mathf.Abs(Mathf.Cos(c.Yaw)) * c.Length + Mathf.Abs(Mathf.Sin(c.Yaw)) * c.Width : c.Length;

        /// <summary>
        /// Brake lights or a stop ahead take a moment to register. Until they do, the driver keeps doing what they were doing.
        /// Looking at the phone, the moment doesn't start until they look up (a looming car ahead can pull their eyes up).
        /// </summary>
        float Surprise(TrafficCar c, float a, float gap, float leadV, TrafficCar leader, bool leadPlayer, float dt)
        {
            float closing = c.Speed - leadV;
            bool danger = !float.IsInfinity(gap) && (gap < 8f || (closing > 1f && gap / closing < 2.6f));
            // Eyes down with the car ahead looming: something in the corner of the eye pulls them up, sooner for an alert driver.
            if (c.EyesDown && danger && Chance(Mathf.Lerp(.25f, .8f, c.Traits.Attention) * dt)) c.PhoneGlance = 0f;
            // Just looked up into trouble: a startled moment before the foot comes down.
            if (c.WasDown && !c.EyesDown && danger) { c.SurpriseFrom = leader ?? (leadPlayer ? PlayerLead : c); c.SurpriseLeft = Mathf.Lerp(.7f, .4f, c.Traits.Attention); c.SurpriseHeld = c.Accel; }
            c.WasDown = c.EyesDown;

            object from = null;
            if (!float.IsInfinity(gap) && gap < 120f && leadV < c.Speed + 1f)
            {
                if (leader != null && (leader.Accel < -3.5f || leader.Wrecked)) from = leader;
                // A car swinging into the lane right in front (or right beside): as much a surprise as brake lights.
                else if (leader != null && leader.Changing && leader.Lane == c.Lane && gap < c.Speed * .6f + 4f) from = leader;
                else if (leadPlayer && playerDecel > 3.5f) from = PlayerLead;
            }
            if (from == null && c.SurpriseFrom != c && !(c.SurpriseFrom is RoadObject)) { c.SurpriseFrom = null; c.SurpriseLeft = 0f; }
            else if (from != null && from != c.SurpriseFrom)
            {
                c.SurpriseFrom = from; c.SurpriseLeft = BrakeReaction(c); c.SurpriseHeld = c.Accel;
                // Braking hard for someone else's trouble carries the cause back down the line.
                var why = from == PlayerLead ? CrashCause.Player : leader != null ? leader.Cause : CrashCause.None;
                if (why != CrashCause.None && c.Cause == CrashCause.None) SetCause(c, why);
            }
            if (c.SurpriseLeft <= 0f) return a;
            if (!c.EyesDown) c.SurpriseLeft -= dt;
            if (c.SurpriseLeft <= 0f && c.SurpriseFrom == c) c.SurpriseFrom = null;
            return Mathf.Max(a, c.SurpriseHeld);
        }

        void SetCause(TrafficCar c, CrashCause why, float seconds = 10f) { c.Cause = why; c.CauseLeft = seconds; }

        /// <summary>
        /// Braking won't be enough: steer for the next lane. Most drivers try it (more of the skilled ones; some just freeze on
        /// the brake), and a careless one doesn't check the lane first. One try per scare.
        /// </summary>
        void Evade(TrafficCar c, int i, float gap, float closing)
        {
            if (c.Changing || c.StayInLane || c.Speed < 8f || c.Wrecked || IsBike(c) && c.Speed < 12f) return;
            float need = closing * closing / (2f * Mathf.Max(.5f, gap - .5f));
            if (need < Grip(c) * .85f || c.EvadedAt > clock - 4f) return;
            c.EvadedAt = clock;
            if (!Chance(Mathf.Lerp(.35f, .85f, c.Skill))) return;
            bool looks = Chance(Mathf.Lerp(.5f, .95f, c.Skill));
            int lanes = LaneCount(c.S), first = (c.Id & 1) == 0 ? 1 : -1;
            for (int k = 0; k < 2; k++)
            {
                int to = c.Lane + (k == 0 ? first : -first);
                if (to < 0 || to >= lanes || !float.IsInfinity(LaneEnd(c.S, to, 120f))) continue;
                Scan(i, LaneCenter(c.S, to), c.Width, out float g, out float lv, out float bg, out float bv, out _);
                if (g < 5f + Mathf.Max(0f, c.Speed - lv) * .8f) continue;
                if (looks && bg < 2f + Mathf.Max(0f, bv - c.Speed) * .8f) continue;
                StartChange(c, to); c.ChangeDuration = Mathf.Min(c.ChangeDuration, 1.2f); c.Signal = 0; c.Cooldown = 3f;
                Evasions++;
                return;
            }
        }
        public int Evasions;

        // ------------------------------------------------------------ the scene around each driver

        /// <summary>Wrecks, cars stopped on the shoulder and an alligator: what drivers slow down to look at and steer around.</summary>
        void FindScenes()
        {
            scenes.Clear(); trouble.Clear();
            foreach (var c in Cars)
            {
                if (c.Wrecked && c.Speed >= 4f || c.Accel < -5f) trouble.Add(new Scene { S = c.S, Lateral = c.Lateral });
                if (c.Wrecked && c.Speed < 4f) scenes.Add(new Scene { S = c.S, Lateral = c.Lateral, Weight = 1f, Span = Span(c) });
                else if ((c.PullingOver || c.Police != null) && c.Hazards && c.Speed < 4f) scenes.Add(new Scene { S = c.S, Lateral = c.Lateral, Weight = .45f, Span = c.Width });
            }
            foreach (var o in RoadObjects)
                if (o.Kind == RoadObjectKind.Gator) scenes.Add(new Scene { S = o.S, Lateral = o.Lateral, Weight = .8f, Span = o.Length });
                else if (o.Kind == RoadObjectKind.Rider) (o.SpeedS < 4f ? scenes : trouble).Add(new Scene { S = o.S, Lateral = o.Lateral, Weight = 1f, Span = o.Width }); // someone lying in the road closes that lane (7.5)
            // A tanker fire: flames, a smoke column and every responder in the county; nobody passes without looking.
            foreach (var f in Fires) scenes.Add(new Scene { S = f.S, Lateral = f.Lateral, Weight = 1.6f, Span = Mathf.Max(2f * f.Radius, 6f) });
        }

        /// <summary>
        /// Rubbernecking, merging around a blocked lane, and Florida's Move Over law (s. 316.126; since 2025 it covers any
        /// stopped vehicle with its hazards on): move a lane away, or slow to 20 mph under the limit.
        /// </summary>
        void WatchScenes(TrafficCar c, int i, float dt, ref int avoid)
        {
            float look = 0f, block = float.PositiveInfinity, hw = path.HalfWidth(c.S);
            bool shoulderAhead = false;
            foreach (var sc in scenes)
            {
                float d = sc.S - c.S;
                if (d < -25f || d > 240f || Mathf.Abs(d) < .5f && Mathf.Abs(sc.Lateral - c.Lateral) < 1f) continue;
                look = Mathf.Max(look, sc.Weight * (d < 50f ? 1f : 1f - (d - 50f) / 190f));
                if (d <= 0f) continue;
                if (sc.Lateral - sc.Span / 2f > hw - .2f || sc.Lateral + sc.Span / 2f < -hw + .2f) { if (c.Lane == 0 && sc.Lateral > 0f || c.Lane == LaneCount(c.S) - 1 && sc.Lateral < 0f) shoulderAhead |= d < 200f; continue; }
                if (Mathf.Abs(sc.Lateral - LaneCenter(c.S, c.Lane)) < sc.Span / 2f + 1.4f) block = Mathf.Min(block, d);
            }
            c.Rubberneck = look;
            // Trouble ahead in this lane or the next: off the gas, foot over the brake. Not while looking at the phone.
            c.Alert = false;
            if (!c.EyesDown)
                foreach (var t in trouble)
                {
                    float d = t.S - c.S;
                    if (d > 3f && d < 90f && Mathf.Abs(t.Lateral - c.Lateral) < 6f) { c.Alert = true; break; }
                }
            if (look > 0f && !c.HoldDesired)
            {
                // Everyone slows to look; how much is up to the driver (studies find a lane's flow drops by a tenth to a half).
                float curious = .55f + .3f * ((c.Id * 7919 % 100) / 100f);
                c.Desired *= Mathf.Lerp(1f, curious, look);
            }
            if (!float.IsInfinity(block) && avoid < 0)
            {
                int lanes = LaneCount(c.S);
                bool leftOk = c.Lane + 1 < lanes && !LaneBlocked(c.S + block, c.Lane + 1), rightOk = c.Lane > 0 && !LaneBlocked(c.S + block, c.Lane - 1);
                if (leftOk || rightOk) { avoid = rightOk && (!leftOk || (c.Id & 1) == 0) ? c.Lane - 1 : c.Lane + 1; if (block < 160f) c.Hurry = true; }
            }
            else if (shoulderAhead && avoid < 0 && LaneCount(c.S) > 1 && !c.PullingOver)
            {
                avoid = c.Lane == 0 ? 1 : c.Lane - 1;
                if (!c.HoldDesired) c.Desired = Mathf.Min(c.Desired, MphToMs(Mathf.Max(25f, path.LimitMph(c.S) - 20f)));
            }
        }

        bool LaneBlocked(float s, int lane)
        {
            foreach (var sc in scenes)
                if (sc.Weight >= 1f && Mathf.Abs(sc.S - s) < 30f && Mathf.Abs(sc.Lateral - LaneCenter(s, lane)) < sc.Span / 2f + 1.4f) return true;
            return false;
        }

        // ------------------------------------------------------------ things on the road

        /// <summary>
        /// The nearest object in this car's path, once they've seen it. Seen in time, they move a lane over (or slow for it);
        /// seen late, they swerve if the next lane looks clear, or stand on the brakes. Looking at the phone, they see nothing.
        /// </summary>
        float ObjectAhead(TrafficCar c, int i, float dt, out bool brakeFor, out int avoid)
        {
            brakeFor = false; avoid = -1;
            RoadObject best = null; float bestGap = float.PositiveInfinity;
            foreach (var o in RoadObjects)
            {
                float gap = o.S - c.S - (c.Length + o.Length) / 2f;
                if (gap < -.5f || gap > 200f || Mathf.Abs(o.Lateral - c.Lateral) > (c.Width + o.Width) / 2f + .15f) continue;
                if (gap < bestGap) { bestGap = gap; best = o; }
            }
            if (best == null) return float.PositiveInfinity;
            if (c.SeenObject != best.Id)
            {
                // Small dark things are seen late: a tire tread at 70 mph is about as visible as a pothole.
                float size = best.Kind == RoadObjectKind.Tread ? .45f : best.Kind == RoadObjectKind.Box ? .7f : best.Kind == RoadObjectKind.Gator ? .65f : best.Kind == RoadObjectKind.Rider ? .8f : 1f;
                if (c.EyesDown || bestGap > Mathf.Lerp(60f, 170f, c.Traits.Attention) * size) return float.PositiveInfinity;
                c.SeenObject = best.Id; c.ObjectReact = BrakeReaction(c) * .8f;
            }
            if (c.ObjectReact > 0f) { c.ObjectReact -= dt; return float.PositiveInfinity; }

            int lanes = LaneCount(c.S);
            bool left = c.Lane + 1 < lanes && Mathf.Abs(LaneCenter(c.S, c.Lane + 1) - best.Lateral) > (c.Width + best.Width) / 2f + .2f;
            bool right = c.Lane > 0 && Mathf.Abs(LaneCenter(c.S, c.Lane - 1) - best.Lateral) > (c.Width + best.Width) / 2f + .2f;
            if (left || right) { avoid = left && (!right || best.Lateral > c.Lateral) ? c.Lane + 1 : c.Lane - 1; c.Hurry = true; }
            // Too close to wait for a gap: a quick look and a jerk of the wheel, if nothing is right alongside.
            if (avoid >= 0 && !c.Changing && bestGap < c.Speed * 1.1f && c.Speed > 8f)
            {
                Scan(i, LaneCenter(c.S, avoid), c.Width, out float g, out _, out float bg, out _, out _);
                if (g > 4f && bg > 2f + (c.Traits.Attention < .6f ? 0f : 3f)) { StartChange(c, avoid); c.ChangeDuration = Mathf.Min(c.ChangeDuration, 1.3f); c.Signal = 0; return float.PositiveInfinity; }
            }
            brakeFor = best.Big;
            if (bestGap < c.Speed * 2f && c.Cause == CrashCause.None) SetCause(c, best.Cause);
            return bestGap;
        }

        /// <summary>Riders whose bikes went down since the last step: they come off as someone lying in the road (7.5).</summary>
        readonly List<TrafficCar> thrown = new List<TrafficCar>();
        public int RidersThrown;

        void ThrowRiders()
        {
            foreach (var c in thrown)
            {
                // Off the bike at its speed, over the side it fell to. Leathers on asphalt hold about 0.6 g, a bike on its
                // side about 0.45, so the rider stops short of the bike.
                var o = new RoadObject { Id = ++objectIds, Kind = RoadObjectKind.Rider, Rider = c, Born = clock, Cause = c.Cause == CrashCause.None ? CrashCause.Debris : c.Cause,
                    S = c.S, Lateral = c.Lateral, PrevS = c.S, PrevLateral = c.Lateral, Yaw = c.Yaw, PrevYaw = c.Yaw, SpeedS = c.Speed, SpeedLat = c.OffsetVelocity + c.DownSide * .8f };
                Size(o); RoadObjects.Add(o); RidersThrown++;
                // Their own bike, and whoever is touching it (they did the knocking), don't run them over in the same instant.
                foreach (var x in Cars) if (x == c || Mathf.Abs(x.S - o.S) < (x.Length + o.Length) / 2f + 1f && Mathf.Abs(x.Lateral - o.Lateral) < (Span(x) + o.Width) / 2f + .3f) x.LastObject = o.Id;
                if (player.Present && Mathf.Abs(player.S - o.S) < player.HalfLength + o.Length / 2f + 1f && Mathf.Abs(player.Lateral - o.Lateral) < player.HalfWidth + o.Width / 2f + .3f) o.PlayerHit = true;
            }
            thrown.Clear();
        }

        void StepObjects(float dt, float anchor)
        {
            if (thrown.Count > 0) ThrowRiders();
            if (goingOut.Count > 0) ThrowDrivers();
            for (int k = RoadObjects.Count - 1; k >= 0; k--)
            {
                var o = RoadObjects[k];
                o.PrevS = o.S; o.PrevLateral = o.Lateral; o.PrevYaw = o.Yaw;
                if (o.S < anchor - Behind || o.S > anchor + Ahead + 100f) { RoadObjects.RemoveAt(k); ObjectRemoved?.Invoke(o); continue; }
                ObjectNotice(o);
                float hw = path.HalfWidth(o.S);
                if (o.Walking)
                {
                    // An alligator crossing: slow, steady, and it freezes when a car rushes by close.
                    o.PauseLeft -= dt;
                    bool rush = false;
                    foreach (var c in Cars) if (Mathf.Abs(c.S - o.S) < 18f && Mathf.Abs(c.Lateral - o.Lateral) < 3f && c.Speed > 5f) { rush = true; break; }
                    if (rush) o.PauseLeft = CR(1.5f, 4f);
                    o.SpeedLat = o.PauseLeft > 0f ? 0f : -.45f;
                    o.Yaw = Mathf.MoveTowards(o.Yaw, -Mathf.PI / 2f, dt);
                    if (o.Lateral < -hw - .9f) { o.Walking = false; o.SpeedLat = 0f; } // reached the median shoulder: the wall stops it
                    o.Lateral += o.SpeedLat * dt;
                    continue;
                }
                if (o.Held) continue;
                if (o.Up > 0f) { o.SpeedUp -= 9.81f * dt; o.Up = Mathf.Max(0f, o.Up + o.SpeedUp * dt); o.S += o.SpeedS * dt; o.Lateral += o.SpeedLat * dt; continue; } // still in the air (7.6)
                // Tumbling to a stop after it falls or is hit: about 0.7 g of scraping.
                o.S += o.SpeedS * dt; o.SpeedS = Mathf.MoveTowards(o.SpeedS, 0f, (o.Kind == RoadObjectKind.Mattress ? 5f : o.Kind == RoadObjectKind.Rider ? 5.9f : 7f) * dt);
                o.Lateral += o.SpeedLat * dt; o.SpeedLat = Mathf.MoveTowards(o.SpeedLat, 0f, 4f * dt);
                o.Yaw += o.YawRate * dt; o.YawRate = Mathf.MoveTowards(o.YawRate, 0f, 3f * dt);
                if (o.Kind != RoadObjectKind.Tractor && o.Kind != RoadObjectKind.DisabledCar && !(o.Kind == RoadObjectKind.Sign && !o.Moved)) o.Lateral = Mathf.Clamp(o.Lateral, -hw - 1.6f, hw + 3.4f); // the crews' tractor and the towed car sit out in the grass
            }
            // Cars running over or into them.
            foreach (var o in RoadObjects)
                foreach (var c in Cars)
                {
                    if (Mathf.Abs(c.S - o.S) > (c.Length + o.Length) / 2f || Mathf.Abs(c.Lateral - o.Lateral) > (Span(c) + o.Width) / 2f - .1f) continue;
                    if (c.LastObject == o.Id || o.Up > .9f) continue; // over it
                    c.LastObject = o.Id;
                    HitObject(c, o);
                }
        }

        /// <summary>A car meets the object: a thump, a flat tire they pull over with, or (now and then) a blowout or a torn
        /// wheel that takes the car out of their hands. Bikes fare far worse. The object gets kicked down the road.</summary>
        void HitObject(TrafficCar c, RoadObject o)
        {
            float speedFactor = Mathf.InverseLerp(5f, 30f, c.Speed);
            float harm = Harm(o.Kind) * (IsBike(c) ? 2.2f : 1f) * speedFactor;
            bool heavy = o.Kind == RoadObjectKind.Crate || o.Kind == RoadObjectKind.Gator || o.Kind == RoadObjectKind.Rider || o.Kind >= RoadObjectKind.ArrowBoard && o.Kind != RoadObjectKind.Sign;
            o.Moved = true;
            o.SpeedS = Mathf.Max(o.SpeedS, c.Speed * (heavy ? .25f : .7f)); o.SpeedLat += CR(-1.8f, 1.8f); o.YawRate += CR(-3f, 3f);
            o.Walking = false;
            if (heavy) c.Speed = Mathf.Max(0f, c.Speed - CR(1f, 3f));
            if (c.Wrecked) return;
            if (c.Cause == CrashCause.None) SetCause(c, o.Cause);
            float side = Chance(.5f) ? 1f : -1f;
            if (Chance(harm))
            {
                Wreck(c, side * CR(1f, 2.4f) * (IsBike(c) ? .6f : 1f), side);
                c.OffsetVelocity += side * CR(.8f, 2.5f);
                CountSingle(c, o.Kind == RoadObjectKind.Gator ? "gator" : "debris");
            }
            else if (Chance(Mathf.Min(1f, harm * 2.5f)) && !c.PullingOver)
            {
                // A flat: the car pulls to one side, they catch it and head for the shoulder.
                c.WobbleRate += side * .5f; c.StartledLeft = .8f;
                c.PullingOver = true; c.PullOverLeft = CR(300f, 700f); PullOvers++;
            }
            else c.StartledLeft = Mathf.Max(c.StartledLeft, .25f);
        }

        static float Harm(RoadObjectKind k) => k == RoadObjectKind.Tread ? .04f : k == RoadObjectKind.Tire ? .2f : k == RoadObjectKind.Ladder ? .4f : k == RoadObjectKind.Mattress ? .15f
            : k == RoadObjectKind.Plywood ? .1f : k == RoadObjectKind.Crate || k == RoadObjectKind.Rider ? .14f : k == RoadObjectKind.Gator ? .45f : k == RoadObjectKind.ArrowBoard ? .35f : k == RoadObjectKind.Sign ? .03f : k >= RoadObjectKind.Tractor ? .35f : 0f;

        /// <summary>Real sizes, then the space it covers on the road at its angle (along the road, across it).</summary>
        static void Size(RoadObject o)
        {
            switch (o.Kind)
            {
                case RoadObjectKind.Tread: o.Length = 1.4f; o.Width = .3f; o.Height = .04f; break;
                case RoadObjectKind.Tire: o.Length = .72f; o.Width = .72f; o.Height = .24f; break;
                case RoadObjectKind.Ladder: o.Length = 3f; o.Width = .45f; o.Height = .1f; break;
                case RoadObjectKind.Mattress: o.Length = 1.9f; o.Width = 1.4f; o.Height = .22f; break;
                case RoadObjectKind.Plywood: o.Length = 2.4f; o.Width = 1.2f; o.Height = .02f; break;
                case RoadObjectKind.Box: o.Length = .6f; o.Width = .5f; o.Height = .45f; break;
                case RoadObjectKind.Crate: o.Length = 1.1f; o.Width = 1f; o.Height = .8f; break;
                case RoadObjectKind.Gator: o.Length = .55f; o.Width = 3f; o.Height = .35f; return; // crossing: its length lies across the lanes
                case RoadObjectKind.Rider: o.Length = 1.7f; o.Width = .7f; o.Height = .3f; break;
                case RoadObjectKind.Drum: o.Length = .6f; o.Width = .6f; o.Height = .95f; break;
                case RoadObjectKind.ArrowBoard: o.Length = 3.2f; o.Width = 2f; o.Height = 2.6f; break;
                case RoadObjectKind.Sign: o.Length = .3f; o.Width = 1.3f; o.Height = 2.4f; break;
                case RoadObjectKind.Tractor: o.Length = 3.6f; o.Width = 2.4f; o.Height = 2.6f; break;
                case RoadObjectKind.DisabledCar: o.Length = 4.7f; o.Width = 1.85f; o.Height = 1.45f; break;
                case RoadObjectKind.Trooper: o.Length = 5f; o.Width = 2f; o.Height = 1.8f; break;
                case RoadObjectKind.FireEngine: o.Length = 10.5f; o.Width = 2.5f; o.Height = 3.2f; break;
                case RoadObjectKind.Ambulance: o.Length = 7f; o.Width = 2.4f; o.Height = 2.9f; break;
                case RoadObjectKind.TowTruck: o.Length = 9.5f; o.Width = 2.5f; o.Height = 3f; break;
                case RoadObjectKind.Hazmat: o.Length = 9f; o.Width = 2.5f; o.Height = 3.2f; break;
            }
            float c = Mathf.Abs(Mathf.Cos(o.Yaw)), sn = Mathf.Abs(Mathf.Sin(o.Yaw));
            float len = o.Length * c + o.Width * sn, wid = o.Length * sn + o.Width * c;
            o.Length = len; o.Width = wid;
        }

        RoadObject AddObject(RoadObjectKind kind, CrashCause cause, float s, float lat)
        {
            var o = new RoadObject { Id = ++objectIds, Kind = kind, Cause = cause, S = s, Lateral = lat, PrevS = s, PrevLateral = lat, Yaw = kind == RoadObjectKind.Ladder ? CR(-1.4f, 1.4f) : kind == RoadObjectKind.Gator ? -Mathf.PI / 2f : CR(-.6f, .6f) };
            Size(o);
            RoadObjects.Add(o);
            return o;
        }

        // ------------------------------------------------------------ the incident schedule

        float NextIncident() => -Mathf.Log(1f - (float)crashRng.NextDouble() * .999f) * 3600f / Mathf.Max(.01f, IncidentsPerHour);

        void StepIncidents(float dt, float anchor)
        {
            if (IncidentsPerHour <= 0f) return;
            if (incidentNext < 0f) incidentNext = NextIncident();
            // Busier roads have more of them: the rate is for the usual 40 cars around the player.
            incidentNext -= dt * Mathf.Clamp(Cars.Count / 40f, .3f, 2.5f);
            if (incidentNext > 0f) return;
            if (pendingKind < 0)
            {
                float total = 0f; foreach (var w in IncidentWeights) total += w;
                float r = CR(0f, total); int kind = 0;
                for (; kind < IncidentWeights.Length - 1; kind++) { r -= IncidentWeights[kind]; if (r <= 0f) break; }
                pendingKind = kind; pendingTries = 0;
            }
            string res = StartIncident((IncidentKind)pendingKind, anchor, -1f);
            // Nothing suitable right now (no one in a blind spot, no truck to lose a load): the same kind, a little later,
            // so the mix keeps its proportions.
            if (res.StartsWith("no ") && ++pendingTries < 40) { incidentNext = 3f; return; }
            pendingKind = -1; incidentNext = NextIncident();
        }
        int pendingKind = -1, pendingTries;

        /// <summary>Sets off an incident ahead of the anchor (at about that distance, or anywhere from 150 to 1000 m).</summary>
        public string StartIncident(IncidentKind kind, float anchor, float at)
        {
            float lo = at > 0f ? anchor + Mathf.Max(60f, at - 200f) : anchor + 150f, hi = at > 0f ? anchor + at + 200f : anchor + 1000f;
            string res;
            switch (kind)
            {
                case IncidentKind.RearEnd: res = StartRearEnd(lo, hi); break;
                case IncidentKind.Sideswipe: res = StartSideswipe(lo, hi); break;
                case IncidentKind.RunOff: res = StartRunOff(lo, hi); break;
                case IncidentKind.Debris: res = StartDebris(lo, hi, false); break;
                case IncidentKind.Spill: res = StartDebris(lo, hi, true); break;
                case IncidentKind.Tanker: res = StartTankerFire(lo, hi); break;
                default: res = StartGator(lo, hi, anchor); break;
            }
            if (!res.StartsWith("no ")) { Incidents[(int)kind]++; LastIncident = $"{kind}: {res}"; }
            return res;
        }

        bool Free(TrafficCar c) => !c.Wrecked && !c.PullingOver && !c.Racing && c.RunOff == 0 && (c.Regular == null || c.Regular.Level < 2) && c.Speed > 14f;

        /// <summary>Someone brakes hard (for a missed exit, a car cutting in, nothing at all) in front of a driver following
        /// close or looking at the phone. Distraction is behind most rear-ends (SHRP2), so mostly the phone.</summary>
        string StartRearEnd(float lo, float hi)
        {
            bool phone = Chance(.65f);
            TrafficCar back = null, front = null; float bestScore = float.PositiveInfinity;
            for (int i = 0; i < Cars.Count; i++)
            {
                var c = Cars[i];
                if (c.S < lo || c.S > hi || !Free(c) || IsBike(c)) continue;
                Scan(i, LaneCenter(c.S, c.Lane), c.Width, out float gap, out _, out _, out _, out var leader);
                if (leader == null || !Free(leader) || gap < 6f) continue;
                float headway = gap / c.Speed;
                if (headway > (phone ? 2.4f : 1.1f)) continue;
                float score = phone ? Mathf.Abs(headway - 1.2f) : headway;
                if (score < bestScore) { bestScore = score; back = c; front = leader; }
            }
            if (back == null) return "no one following close";
            // With the phone, traffic ahead has stopped short and the car in front brakes nearly to a stop; without, someone
            // brakes hard for a moment (a missed exit, a car cutting in).
            float headwayNow = (front.S - back.S) / Mathf.Max(1f, back.Speed);
            front.SuddenLeft = phone ? CR(2.5f, 3f) + headwayNow * .6f : CR(2f, 3.5f); front.SuddenAccel = -CR(phone ? 5.5f : 6.5f, phone ? 7.5f : 8f);
            SetCause(front, CrashCause.SuddenBrake, 15f);
            if (phone) { ForcePhone(back, CR(15f, 30f), CR(3f, 4.5f)); back.PhoneHold = true; SetCause(back, CrashCause.Phone, 15f); }
            return $"{back.Def.id}#{back.Id} {(phone ? "on the phone" : "following close")} behind {front.Def.id}#{front.Id}, {front.S - back.S:F0} m apart, at {back.S:F0}";
        }

        /// <summary>A lane change straight into a car in the blind spot (no look, or a look that missed it).</summary>
        string StartSideswipe(float lo, float hi)
        {
            TrafficCar mover = null; int to = -1;
            for (int i = 0; i < Cars.Count && mover == null; i++)
            {
                var c = Cars[i];
                if (c.S < lo || c.S > hi || !Free(c) || c.Changing || c.PendingLane >= 0) continue;
                foreach (var o in Cars)
                {
                    if (o == c || !Free(o) || Mathf.Abs(o.Lane - c.Lane) != 1 || o.Changing) continue;
                    // Beside the rear quarter, where a mirror doesn't show it.
                    float d = o.S - c.S;
                    if (d > -c.Length * .2f || d < -c.Length / 2f - o.Length / 2f - 1.5f || Mathf.Abs(o.Speed - c.Speed) > 4f) continue;
                    if (!float.IsInfinity(LaneEnd(c.S, o.Lane, 300f))) continue;
                    mover = c; to = o.Lane; break;
                }
            }
            if (mover == null) return "no one in a blind spot";
            if (mover.Signals) { mover.Signal = to > mover.Lane ? -1 : 1; }
            StartChange(mover, to);
            SetCause(mover, CrashCause.BlindSpot, 8f);
            return $"{mover.Def.id}#{mover.Id} moves into lane {to} at {mover.S:F0}";
        }

        /// <summary>A drowsy (or distracted) driver drifts out of the lane toward the edge, until the rumble strip wakes them.</summary>
        string StartRunOff(float lo, float hi)
        {
            var pick = new List<TrafficCar>();
            foreach (var c in Cars)
                if (c.S >= lo && c.S <= hi && Free(c) && !c.Changing && (c.Lane == 0 || c.Lane == LaneCount(c.S) - 1)) pick.Add(c);
            if (pick.Count == 0) return "no one in an edge lane";
            var car = pick[crashRng.Next(pick.Count)];
            car.RunOff = car.Lane == 0 ? 1 : -1; car.RunOffRate = CR(.25f, .6f);
            SetCause(car, car.OnPhone ? CrashCause.Phone : CrashCause.Drowsy, 30f);
            return $"{car.Def.id}#{car.Id} drifts {(car.RunOff > 0 ? "right" : "left")} at {car.S:F0}";
        }

        /// <summary>Part of a load comes off a pickup, a trailer or a truck (or a tread off a semi's tire) and tumbles down the
        /// lane behind it. With no such vehicle around, something is already lying in a lane further on.</summary>
        string StartDebris(float lo, float hi, bool spill)
        {
            TrafficCar src = null;
            var pick = new List<TrafficCar>();
            foreach (var c in Cars)
                if (c.S >= lo && c.S <= hi && !c.Wrecked && c.Speed > 12f && (c.Def.id.Contains("pickup") || c.Def.category == "freight" || c.Def.id == "suv_boat" || c.Def.id == "fifth_wheel")) pick.Add(c);
            if (pick.Count > 0) src = pick[crashRng.Next(pick.Count)];
            var cause = spill ? CrashCause.Spill : CrashCause.Debris;
            if (spill)
            {
                if (src == null) return "no truck to spill";
                int n = crashRng.Next(3, 9);
                for (int k = 0; k < n; k++)
                {
                    var o = AddObject(Chance(.25f) ? RoadObjectKind.Crate : RoadObjectKind.Box, cause, src.S - src.Length / 2f - CR(.5f, 3f), src.Lateral + CR(-1.6f, 1.6f));
                    o.SpeedS = src.Speed * CR(.6f, .95f); o.SpeedLat = CR(-1.5f, 1.5f); o.YawRate = CR(-4f, 4f); o.From = Describe(src.Def, src.Paint);
                }
                return $"{src.Def.id}#{src.Id} spills {n} crates at {src.S:F0}";
            }
            RoadObjectKind kind;
            if (src != null && src.Def.category == "freight") kind = Chance(.7f) ? RoadObjectKind.Tread : RoadObjectKind.Tire;
            else if (src != null) { float r = CR(0f, 1f); kind = r < .3f ? RoadObjectKind.Ladder : r < .5f ? RoadObjectKind.Mattress : r < .7f ? RoadObjectKind.Plywood : r < .85f ? RoadObjectKind.Box : RoadObjectKind.Tire; }
            else { float r = CR(0f, 1f); kind = r < .4f ? RoadObjectKind.Tread : r < .55f ? RoadObjectKind.Ladder : r < .7f ? RoadObjectKind.Tire : r < .85f ? RoadObjectKind.Plywood : RoadObjectKind.Mattress; }
            if (src != null)
            {
                var o = AddObject(kind, cause, src.S - src.Length / 2f - .6f, src.Lateral + CR(-.4f, .4f));
                o.SpeedS = src.Speed * CR(.75f, .9f); o.YawRate = CR(-4f, 4f); o.From = Describe(src.Def, src.Paint);
                return $"{src.Def.id}#{src.Id} drops a {kind.ToString().ToLower()} at {src.S:F0}";
            }
            float s = CR(Mathf.Max(lo, hi - 500f), hi);
            int lane = crashRng.Next(0, LaneCount(s));
            AddObject(kind, cause, s, LaneCenter(s, lane) + CR(-.8f, .8f));
            return $"a {kind.ToString().ToLower()} lies in lane {lane} at {s:F0}";
        }

        /// <summary>An alligator walks out from the canal side and across the lanes (they do, after rain and in mating season).</summary>
        string StartGator(float lo, float hi, float anchor)
        {
            float s = CR(Mathf.Max(lo, anchor + 220f), hi);
            var o = AddObject(RoadObjectKind.Gator, CrashCause.Gator, s, path.HalfWidth(s) + 2.2f);
            o.Walking = true;
            return $"an alligator starts across at {s:F0}";
        }

        // ------------------------------------------------------------ run-off and sudden braking, per driver

        void StepRunOff(TrafficCar c, float dt)
        {
            if (c.RunOff == 0) return;
            if (c.Wrecked || c.PullingOver) { c.RunOff = 0; c.ShoulderOffset = 0f; return; }
            int dir = c.RunOff;
            c.ShoulderOffset += dir * c.RunOffRate * dt;
            float edge = dir > 0 ? path.HalfWidth(c.S) : -path.HalfWidth(c.S);
            float outer = c.Lateral + dir * c.Width / 2f;
            if (dir * (outer - edge) < .5f) return;
            // The rumble strip wakes them: a yank of the wheel. A skilled driver eases it back; many overcorrect, the tail lets
            // go and the car spins back across the lanes or off into the grass (the classic run-off-road crash).
            c.RunOff = 0; c.ShoulderOffset = 0f;
            float lose = Mathf.Lerp(.85f, .3f, c.Skill) * Mathf.InverseLerp(15f, 33f, c.Speed);
            if (Chance(lose))
            {
                bool across = Chance(.6f);
                Wreck(c, -dir * CR(1.2f, 2.4f) * (across ? 1f : -1f));
                c.OffsetVelocity = across ? -dir * CR(2f, 4.5f) : dir * CR(.6f, 1.6f);
                CountSingle(c, "run-off");
            }
            else { c.OffsetVelocity -= dir * 1.4f; c.WobbleRate -= dir * .35f; c.StartledLeft = .6f; NearMisses++; }
        }

        // ------------------------------------------------------------ contact between traffic vehicles

        void Collide()
        {
            (contactsBefore, contacts) = (contacts, contactsBefore);
            contacts.Clear();
            for (int i = 0; i < Cars.Count; i++)
            {
                var a = Cars[i]; float ea = Extent(a);
                for (int j = i + 1; j < Cars.Count; j++)
                {
                    var b = Cars[j];
                    float ds = b.S - a.S;
                    if (ds >= (ea + 22f) / 2f) break;
                    float overS = (ea + Extent(b)) / 2f - ds, overL = (Span(a) + Span(b)) / 2f - Mathf.Abs(a.Lateral - b.Lateral);
                    if (overS <= 0f || overL <= 0f) continue;
                    long key = a.Id < b.Id ? ((long)a.Id << 32) | (uint)b.Id : ((long)b.Id << 32) | (uint)a.Id;
                    contacts.Add(key);
                    bool fresh = !contactsBefore.Contains(key);
                    if (overS <= overL) EndHit(a, b, overS, fresh); else SideHit(a, b, overL, fresh);
                }
            }
        }

        /// <summary>One car into the back of another. Most rear-ends are fender benders: both drivers keep control and pull
        /// over (Florida's Move It law). A hit that changes a car's speed by more than about 11 mph spins it; a bike goes down.</summary>
        void EndHit(TrafficCar back, TrafficCar front, float over, bool fresh)
        {
            float total = back.Mass + front.Mass;
            back.S -= over * front.Mass / total; front.S += over * back.Mass / total;
            float closing = back.Speed - front.Speed;
            if (closing <= 0f) return;
            float dvBack = 1.15f * closing * front.Mass / total, dvFront = 1.15f * closing * back.Mass / total;
            float backWas = back.Speed, frontWas = front.Speed; if (fresh) { back.LastPush = dvBack; front.LastPush = dvFront; }
            back.Speed = Mathf.Max(0f, back.Speed - dvBack);
            front.Speed += dvFront;
            if (!fresh || closing < .5f) return;
            Count(back, front, "rear-end", closing);
            float side = front.Lateral >= back.Lateral ? 1f : -1f;
            // Off-center hits spin harder (the PIT effect), but never past about a turn every three seconds.
            float spin = Mathf.Min(2f, closing * .12f * (1f + .5f * Mathf.Abs(front.Lateral - back.Lateral)));
            if (dvBack > 5f || IsBike(back) && dvBack > 1.2f) Wreck(back, -side * spin, -side); else Knock(back, dvBack);
            if (dvFront > 5f || IsBike(front) && dvFront > 1.2f) Wreck(front, side * spin, side); else Knock(front, dvFront);
            MaybeThrow(back, backWas, back.Speed); MaybeThrow(front, frontWas, front.Speed); // no seatbelt (7.6)
        }

        /// <summary>Side to side: one moved into the other. The push follows the masses; the lane changer jerks back to their
        /// lane. Most sideswipes leave both in control (they pull over); a hard one, a big speed difference or a bike doesn't.</summary>
        void SideHit(TrafficCar a, TrafficCar b, float over, bool fresh)
        {
            float total = a.Mass + b.Mass, n = b.Lateral >= a.Lateral ? 1f : -1f;
            Shift(a, -n * over * b.Mass / total); Shift(b, n * over * a.Mass / total);
            float va = (a.Lateral - a.PrevLateral) / Mathf.Max(.001f, lastDt), vb = (b.Lateral - b.PrevLateral) / Mathf.Max(.001f, lastDt);
            float closing = (va - vb) * n, ja = 0f, jb = 0f;
            if (closing > 0f)
            {
                ja = 1.2f * closing * b.Mass / total; jb = 1.2f * closing * a.Mass / total;
                a.OffsetVelocity -= n * ja; b.OffsetVelocity += n * jb;
            }
            if (!fresh) return;
            float rel = Mathf.Abs(a.Speed - b.Speed), severity = Mathf.Max(0f, closing) + rel * .25f;
            if (severity < .4f) return;
            var striker = Mathf.Abs(va) >= Mathf.Abs(vb) ? a : b;
            Count(striker, striker == a ? b : a, "sideswipe", severity);
            Abort(a); Abort(b);
            foreach (var c in new[] { a, b })
            {
                if (c.Wrecked) continue;
                float push = c == a ? ja : jb, away = c == a ? -n : n;
                var other = c == a ? b : a;
                bool loses = IsBike(c) ? push > .4f || rel > 2f : push > 1.7f || rel > 7f && c.Mass < other.Mass * 1.5f && Chance(.5f);
                if (loses) { Wreck(c, away * CR(1f, 2.2f), away); c.OffsetVelocity += away * CR(.5f, 1.5f); }
                else Knock(c, push + rel * .1f, away);
            }
        }

        void Shift(TrafficCar c, float d) { c.Lateral += d; if (!c.Wrecked) c.Offset += d; }

        /// <summary>Caught it: the nose swings and settles, a stab at the brakes, then over to the shoulder.</summary>
        void Knock(TrafficCar c, float dv, float side = 0f)
        {
            if (c.Wrecked) return;
            c.WobbleRate += (side != 0f ? side : (Chance(.5f) ? 1f : -1f)) * Mathf.Min(.8f, .1f + dv * .12f);
            c.StartledLeft = Mathf.Max(c.StartledLeft, 1.2f);
            c.RunOff = 0; c.SuddenLeft = 0f;
            if (!c.PullingOver) { c.PullingOver = true; c.PullOverLeft = CR(300f, 800f); PullOvers++; }
            Bumped?.Invoke(c, dv);
        }

        /// <summary>A lane change cut short by a crash: back to the lane they came from.</summary>
        void Abort(TrafficCar c)
        {
            if (!c.Changing || c.Wrecked) return;
            int from = c.Lane + (c.ChangeFrom > 0f ? -1 : 1);
            if (from < 0 || from >= LaneCount(c.S)) return;
            float now = c.ChangeFrom * (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(c.ChangeTime / c.ChangeDuration)));
            c.ChangeFrom = LaneCenter(c.S, c.Lane) + now - LaneCenter(c.S, from);
            c.Lane = from; c.ChangeTime = 0f; c.ChangeDuration = 1.4f; c.Cooldown = 4f; c.Signal = 0;
        }

        /// <summary>Why these two met. The one who hit the other is asked first.</summary>
        CrashCause CauseOf(TrafficCar striker, TrafficCar struck)
        {
            foreach (var c in new[] { striker, struck })
            {
                if (c.Cause != CrashCause.None) return c.Cause;
                if (c.OnPhone) return CrashCause.Phone;
                if (Chasing(c)) return CrashCause.Chaser;
            }
            // Hitting what's left of an earlier crash: that crash's own story (before 6.2, every crash was with the player).
            if (striker.Involved || struck.Involved) return CrashCause.Player;
            if (striker.Rubberneck > .3f) return CrashCause.Rubberneck;
            // A careless driver letting the car wander onto the line (M4's wander): inattention, a real cause.
            foreach (var c in new[] { striker, struck }) if (Mathf.Abs(c.WanderNow) > .4f || Mathf.Abs(c.PhoneDrift) > .4f) return CrashCause.Drifting;
            return CrashCause.None;
        }

        void Count(TrafficCar striker, TrafficCar struck, string kind, float closing)
        {
            if (striker.Wrecked && struck.Wrecked) return; // two wrecks sliding together: the same crash
            // The same two bumping again after they bounced apart: still the same crash.
            long key = striker.Id < struck.Id ? ((long)striker.Id << 32) | (uint)struck.Id : ((long)struck.Id << 32) | (uint)striker.Id;
            if (counted.Count > 4000) counted.Clear();
            if (!counted.Add(key)) return;
            var cause = CauseOf(striker, struck);
            bool chain = striker.Involved || struck.Involved;
            if (cause == CrashCause.None || LogAll)
            {
                if (cause == CrashCause.None) UnprovokedCrashes++;
                if (CrashLog.Count < 30) CrashLog.Add(cause + " " +System.FormattableString.Invariant($"{kind} t={clock:F0} s={striker.S:F0} {striker.Def.id}#{striker.Id} {striker.Kind} v={striker.Speed:F1} a={striker.Accel:F1} lane={striker.Lane} chg={striker.Changing} wr={striker.Wrecked} lat={striker.Lateral:F1} -> {struck.Def.id}#{struck.Id} {struck.Kind} v={struck.Speed:F1} a={struck.Accel:F1} lane={struck.Lane} chg={struck.Changing} wr={struck.Wrecked} lat={struck.Lateral:F1} closing={closing:F1} surprise={striker.SurpriseLeft:F2}"));
            }
            else if (cause == CrashCause.Chaser && !chain) ChaserCrashes++;
            if (chain) ChainCrashes++;
            TrafficCrashes++;
            CrashKinds.TryGetValue(kind, out int k); CrashKinds[kind] = k + 1;
            CrashCauses.TryGetValue(cause, out int n); CrashCauses[cause] = n + 1;
            int inc = striker.Incident != 0 ? striker.Incident : struck.Incident != 0 ? struck.Incident : ++incidentIds;
            Join(striker, inc); Join(struck, inc);
            foreach (var c in new[] { striker, struck }) { c.Involved = true; if (c.Cause == CrashCause.None) c.Cause = cause; c.CauseLeft = float.PositiveInfinity; }
            CrashNotice(striker, struck, kind);
        }

        void CountSingle(TrafficCar c, string kind)
        {
            var cause = c.Cause != CrashCause.None ? c.Cause : c.OnPhone ? CrashCause.Phone : CrashCause.None;
            if (cause == CrashCause.None) { UnprovokedCrashes++; if (CrashLog.Count < 30) CrashLog.Add($"{kind} {c.Def.id}#{c.Id} alone"); }
            TrafficCrashes++;
            CrashKinds.TryGetValue(kind, out int k); CrashKinds[kind] = k + 1;
            CrashCauses.TryGetValue(cause, out int n); CrashCauses[cause] = n + 1;
            Join(c, c.Incident != 0 ? c.Incident : ++incidentIds);
            c.Involved = true; c.Cause = cause; c.CauseLeft = float.PositiveInfinity;
            CrashNotice(c, null, kind);
        }

        void Join(TrafficCar c, int incident)
        {
            if (c.Incident == incident) return;
            c.Incident = incident;
            incidentSize.TryGetValue(incident, out int n); incidentSize[incident] = n + 1;
        }

        string LaneName(float s, float lat)
        {
            int lanes = LaneCount(s);
            float hw = path.HalfWidth(s);
            if (lat > hw) return "on the right shoulder";
            if (lat < -hw) return "by the median wall";
            int lane = Mathf.Clamp(Mathf.FloorToInt((hw - lat) / World.RoutePath.LaneWidth), 0, lanes - 1);
            return lane == 0 ? "in the right lane" : lane == lanes - 1 ? "in the left lane" : "in a middle lane";
        }

        void CrashNotice(TrafficCar a, TrafficCar b, string kind)
        {
            if (!player.Present || clock - crashNoticeAt < 8f) return;
            float d = a.S - player.S;
            if (d < -60f || d > 450f) return;
            crashNoticeAt = clock;
            string where = d < 0f ? "Crash behind you" : d < 120f ? "Crash right ahead" : "Crash ahead";
            string what = b == null ? (kind == "run-off" ? $"the {Describe(a.Def, a.Paint)} ran off the road" : $"the {Describe(a.Def, a.Paint)} hit {(kind == "gator" ? "the alligator" : "something in the road")}")
                : kind == "sideswipe" ? $"the {Describe(a.Def, a.Paint)} sideswiped the {Describe(b.Def, b.Paint)}" : $"the {Describe(a.Def, a.Paint)} rear-ended the {Describe(b.Def, b.Paint)}";
            Notice?.Invoke($"{where} {LaneName(a.S, a.Lateral)}: {what}.");
        }

        /// <summary>The first time the player comes within sight of an object, once per spill.</summary>
        void ObjectNotice(RoadObject o)
        {
            if (o.Kind == RoadObjectKind.Rider && clock - o.Born < 6f) return; // the crash itself was just announced
            if (o.Announced || !player.Present || o.S < player.S + 5f || o.S - player.S > 260f) return;
            foreach (var x in RoadObjects) if (x.Cause == o.Cause && x.From == o.From && Mathf.Abs(x.S - o.S) < 80f) x.Announced = true;
            string what = o.Kind == RoadObjectKind.Gator ? "There's an alligator crossing the road ahead."
                : o.Kind == RoadObjectKind.Rider && o.FromCar ? "Somebody is lying in the road ahead, thrown from a car."
                : o.Kind == RoadObjectKind.Rider ? "A motorcycle rider is down in the road ahead."
                : o.From != null && o.Cause == CrashCause.Spill ? $"The {o.From} ahead is losing its load."
                : o.From != null ? $"The {o.From} ahead dropped {Article(o.Kind)}."
                : $"There's {Article(o.Kind)} in the road ahead.";
            Notice?.Invoke(what);
        }

        static string Article(RoadObjectKind k) => k == RoadObjectKind.Tread ? "a tire tread" : k == RoadObjectKind.Tire ? "a tire" : k == RoadObjectKind.Ladder ? "a ladder"
            : k == RoadObjectKind.Mattress ? "a mattress" : k == RoadObjectKind.Plywood ? "a sheet of plywood" : k == RoadObjectKind.Box ? "a box" : k == RoadObjectKind.Crate ? "a crate" : k == RoadObjectKind.Drum ? "a construction drum" : k == RoadObjectKind.ArrowBoard ? "the arrow board" : k == RoadObjectKind.Sign ? "a work zone sign" : k == RoadObjectKind.Rider ? "the fallen rider" : "an alligator";

        // ------------------------------------------------------------ the player meeting road objects

        void PlayerHitsObjects(DriveSim car)
        {
            foreach (var o in RoadObjects)
            {
                float ds = player.S - o.S, dl = player.Lateral - o.Lateral;
                if (Mathf.Abs(ds) > player.HalfLength + o.Length / 2f || Mathf.Abs(dl) > player.HalfWidth + o.Width / 2f - .1f) continue;
                if (o.PlayerHit || o.Up > .9f || car.Air > o.Height) continue; // sailing over it, or it over you
                o.PlayerHit = true;
                float v = Mathf.Max(0f, player.SpeedS - o.SpeedS);
                bool heavy = o.Kind == RoadObjectKind.Crate || o.Kind == RoadObjectKind.Gator || o.Kind == RoadObjectKind.Rider || o.Kind >= RoadObjectKind.ArrowBoard && o.Kind != RoadObjectKind.Sign;
                o.Moved = true;
                float dv = heavy ? Mathf.Min(3f, v * .08f) : o.Big ? Mathf.Min(1.2f, v * .03f) : .2f;
                float damage = Harm(o.Kind) * .12f * Mathf.InverseLerp(5f, 35f, v);
                float yaw = (dl >= 0f ? 1f : -1f) * Harm(o.Kind) * Mathf.InverseLerp(5f, 35f, v) * .8f;
                o.SpeedS = Mathf.Max(o.SpeedS, player.SpeedS * (heavy ? .35f : .7f)); o.SpeedLat += CR(-1.5f, 1.5f); o.YawRate += CR(-3f, 3f); o.Walking = false;
                car.ApplyVehicleHit(0f, 0f, -dv, 0f, damage, 0f, yaw, Mathf.Max(2.5f, dv * 4f), -dl);
                car.RunOverBumps++;
                // Plowing through a row of drums is one notice, not twenty.
                if (clock - hitNoticeAt > 4f) { hitNoticeAt = clock; Notice?.Invoke($"You hit {(o.FromCar ? "somebody lying in the road" : Article(o.Kind))}."); }
            }
        }

        // ------------------------------------------------------------ tests and reports

        /// <summary>For tests: drops an object in the road at a distance ahead, in a lane.</summary>
        public RoadObject PlaceObject(RoadObjectKind kind, float s, int lane)
        {
            var o = AddObject(kind, kind == RoadObjectKind.Gator ? CrashCause.Gator : CrashCause.Debris, s, LaneCenter(s, Mathf.Clamp(lane, 0, LaneCount(s) - 1)));
            if (kind == RoadObjectKind.Gator) { o.Lateral = path.HalfWidth(s) + 2.2f; o.Walking = true; }
            return o;
        }

        public string CrashSpread()
        {
            var sb = new System.Text.StringBuilder();
            sb.Append(System.FormattableString.Invariant($"incidents rearEnd={Incidents[0]} sideswipe={Incidents[1]} runOff={Incidents[2]} debris={Incidents[3]} gator={Incidents[4]} spill={Incidents[5]} tanker={Incidents[6]} | crashes={TrafficCrashes} unprovoked={UnprovokedCrashes} chain={ChainCrashes} nearMisses={NearMisses} swerves={Evasions} pullOvers={PullOvers} ridersThrown={RidersThrown} | kinds:"));
            foreach (var kv in CrashKinds) sb.Append($" {kv.Key}={kv.Value}");
            sb.Append(" | causes:");
            foreach (var kv in CrashCauses) sb.Append($" {kv.Key}={kv.Value}");
            int[] sizes = new int[5];
            foreach (var kv in incidentSize) sizes[Mathf.Min(4, kv.Value)]++;
            sb.Append($" | vehicles per crash: 1={sizes[1]} 2={sizes[2]} 3={sizes[3]} 4+={sizes[4]}");
            return sb.ToString();
        }
    }
}
