using System.Collections.Generic;
using SurviveI95.World;
using UnityEngine;

namespace SurviveI95.Sim
{
    /// <summary>
    /// Watching for offenses (8.1): the same rules for the player and for everyone else, ten times a second. This only writes
    /// down what happened; who saw it and what comes of it is 8.4 to 8.6. The law leaves some things to an officer's judgment,
    /// so the times and distances below marked "judgment" are the game's, to be tuned in play.
    /// Sources: the Claude Doc "Survive the I-95: Florida traffic law rules (M8.1)".
    /// </summary>
    public partial class TrafficSim
    {
        const int LawEvery = 6;
        const float SignGrace = 200f;                                      // judgment: room to slow after a lower limit's sign
        const float ThreatAhead = 150f, ThreatNear = 50f, ThreatFor = 3f;  // judgment: who a car at 100+ threatens
        const float MoveOverView = 200f;                                   // judgment: road you had to react in
        const float BlockingFor = 10f, BlockingGap = 2f, BlockingMph = 40f; // judgment: seconds held up, seconds behind, and not in a jam
        const float SplitFor = 1f;                                         // judgment

        /// <summary>What the player did since the trip began.</summary>
        public readonly List<Offense> PlayerOffenses = new List<Offense>();
        /// <summary>How many of each kind the rest of the traffic did, by OffenseKind.</summary>
        public readonly int[] TrafficOffenses = new int[7];
        /// <summary>The player's driver is reading the phone. Set by the game each step.</summary>
        public bool PlayerPhone;
        /// <summary>For tests: workers in every zone, or in none, whatever the clock says.</summary>
        public bool? WorkersOverride;

        /// <summary>What's being watched about one driver.</summary>
        internal class LawWatch
        {
            // The least they were over in each of the last six half seconds: what they held for 3 s.
            readonly float[] least = new float[6];
            int filled, next; float now = float.PositiveInfinity, nowFor;
            public Offense Speeding;
            public float SpeedOffFor, Threatening, Blocking, Splitting, SplitOffFor, PhoneOffFor = 99f, PrevS = float.NaN;
            public bool Texting, BlockingDone, SplitDone;

            /// <summary>The mph over the limit held for the last 3 seconds.</summary>
            public float Held(float over, float dt)
            {
                now = Mathf.Min(now, over); nowFor += dt;
                if (nowFor >= .49f) { least[next] = now; next = (next + 1) % least.Length; filled = Mathf.Min(filled + 1, least.Length); now = float.PositiveInfinity; nowFor = 0f; }
                if (filled < least.Length) return float.NegativeInfinity;
                float held = least[0]; for (int i = 1; i < least.Length; i++) held = Mathf.Min(held, least[i]);
                return held;
            }
        }

        /// <summary>A driver as the law sees them.</summary>
        struct Seen { public TrafficCar Car; public float S, Lateral, Speed, HalfLength, HalfWidth; public bool Phone, Bike; }

        /// <summary>A stopped vehicle the Move Over law covers.</summary>
        struct Stopped { public float S, Since; public bool Left; }

        LawWatch playerLaw = new LawWatch();
        readonly List<Stopped> stopped = new List<Stopped>();
        Dictionary<object, float> stoppedSince = new Dictionary<object, float>(), stoppedBefore = new Dictionary<object, float>();
        WorkZone zoneAnnounced;

        public void ClearPlayerOffenses() { PlayerOffenses.Clear(); playerLaw = new LawWatch(); }

        /// <summary>Crews close lanes between the rush hours and overnight (judgment: real schedules vary by project).</summary>
        public static bool WorkersAt(float minutes)
        {
            float h = Mathf.Repeat(minutes, 1440f) / 60f;
            return h >= 9f && h < 15.5f || h >= 21.5f || h < 5.5f;
        }
        public bool WorkersPresent => WorkersOverride ?? WorkersAt(DayMinutes);

        WorkZone ZoneAt(float s) { foreach (var z in path.WorkZones) if (s >= z.LimitFrom && s <= z.End) return z; return null; }

        void StepLaw(float dt, DriveSim car)
        {
            if (tick % LawEvery != 0) return;
            dt *= LawEvery;
            FindStopped();
            foreach (var c in Cars)
            {
                if (c.Wrecked || c.PullingOver || c.Police != null) { c.Law = null; continue; }
                Watch(c.Law ??= new LawWatch(), new Seen { Car = c, S = c.S, Lateral = c.Lateral, Speed = c.Speed, HalfLength = c.Length / 2f, HalfWidth = c.Width / 2f, Phone = c.OnPhone, Bike = IsBike(c) }, dt);
            }
            // On an exit road there's no posted limit yet and no lanes to share.
            if (car == null || !player.Present || car.Current != null) { playerLaw = new LawWatch(); return; }
            if (Mathf.Abs(player.S - playerLaw.PrevS) > 60f) playerLaw = new LawWatch(); // a jump, not driving
            Watch(playerLaw, new Seen { S = player.S, Lateral = player.Lateral, Speed = player.SpeedS, HalfLength = player.HalfLength, HalfWidth = player.HalfWidth, Phone = PlayerPhone, Bike = car.IsBike }, dt);
            var zone = ZoneAt(player.S);
            if (zone != null && zone != zoneAnnounced && WorkersPresent) Notice?.Invoke("Road crew at work. Speeding fines are doubled here.");
            zoneAnnounced = zone;
        }

        void Watch(LawWatch w, Seen d, float dt)
        {
            WatchSpeed(w, d, dt); WatchPhone(w, d, dt); WatchMoveOver(w, d); WatchLeftLane(w, d, dt);
            if (d.Bike && d.Car == null) WatchSplitting(w, d, dt); // traffic's motorcycles keep to their lanes
            w.PrevS = d.S;
        }

        Offense Record(OffenseKind kind, Seen d)
        {
            bool zone = ZoneAt(d.S) != null;
            var o = new Offense { Kind = kind, CarId = d.Car != null ? d.Car.Id : 0, S = d.S, At = clock, Mph = d.Speed * DriveSim.MetersPerSecondToMph, Limit = path.LimitMph(d.S), WorkZone = zone, Workers = zone && WorkersPresent };
            if (d.Car == null) PlayerOffenses.Add(o); else TrafficOffenses[(int)kind]++;
            return o;
        }

        // ---------------------------------------------------------------- speed

        /// <summary>One stretch of speeding is one offense, at its worst 3 seconds.</summary>
        void WatchSpeed(LawWatch w, Seen d, float dt)
        {
            float mph = d.Speed * DriveSim.MetersPerSecondToMph, limit = Mathf.Max(path.LimitMph(d.S), path.LimitMph(d.S - SignGrace));
            float held = w.Held(mph - limit, dt);
            w.Threatening = mph >= FloridaLaw.CrimeMph - .05f && Threatens(d) ? w.Threatening + dt : 0f;
            if (w.Speeding != null)
            {
                w.SpeedOffFor = mph - limit < FloridaLaw.TicketOver - .05f ? w.SpeedOffFor + dt : 0f;
                if (w.SpeedOffFor > 3f) { w.Speeding = null; return; }
                w.Speeding.Seconds += dt;
            }
            if (held < FloridaLaw.TicketOver - .05f) return;
            bool zone = ZoneAt(d.S) != null, crime = held >= FloridaLaw.CrimeOver - .05f || w.Threatening >= ThreatFor;
            var now = new Offense { Kind = crime ? OffenseKind.DangerousSpeed : OffenseKind.Speeding, Mph = limit + held, Limit = limit, WorkZone = zone, Workers = zone && WorkersPresent };
            if (w.Speeding == null) { w.Speeding = Record(now.Kind, d); w.SpeedOffFor = 0f; w.Speeding.Seconds = 3f; }
            else if (!Worse(now, w.Speeding)) return;
            else if (now.Kind != w.Speeding.Kind && d.Car != null) TrafficOffenses[(int)now.Kind]++;
            var o = w.Speeding;
            o.Kind = now.Kind; o.Mph = now.Mph; o.Limit = now.Limit; o.WorkZone = now.WorkZone; o.Workers = now.Workers; o.S = d.S; o.At = clock;
        }

        static bool Worse(Offense a, Offense b)
        {
            if (a.Kind != b.Kind) return a.Kind == OffenseKind.DangerousSpeed;
            int x = FloridaLaw.Of(a).Dollars, y = FloridaLaw.Of(b).Dollars;
            return x > y || x == y && a.Mph - a.Limit > b.Mph - b.Limit;
        }

        /// <summary>Anyone close enough to be put in danger by a car at this speed?</summary>
        bool Threatens(Seen d)
        {
            foreach (var c in Cars) if (c != d.Car && c.S - d.S < ThreatAhead && c.S - d.S > -ThreatNear) return true;
            return d.Car != null && player.Present && player.S - d.S < ThreatAhead && player.S - d.S > -ThreatNear;
        }

        // ---------------------------------------------------------------- the phone

        /// <summary>Reading or typing while moving; stopped is legal. One stretch is one offense.</summary>
        void WatchPhone(LawWatch w, Seen d, float dt)
        {
            if (!d.Phone) { w.PhoneOffFor += dt; if (w.PhoneOffFor > 5f) w.Texting = false; return; }
            w.PhoneOffFor = 0f;
            if (w.Texting || d.Speed < .5f) return;
            w.Texting = true; Record(OffenseKind.Phone, d);
        }

        // ---------------------------------------------------------------- Move Over

        /// <summary>
        /// Who has to be given room (s. 316.126): police, fire, ambulance and tow crews, and any car stopped with its hazards
        /// on, at the roadside. Not a mowing crew: road work behind its own signs and cones isn't covered. Not a wreck in a
        /// lane, which nobody can drive through anyway.
        /// </summary>
        void FindStopped()
        {
            stopped.Clear();
            var was = stoppedSince; stoppedSince = stoppedBefore; stoppedBefore = was; stoppedSince.Clear();
            void Add(object key, float s, float lateral, float halfWidth)
            {
                float hw = path.HalfWidth(s);
                if (Mathf.Abs(lateral) - halfWidth < hw - .2f) return; // in a lane
                float since = stoppedBefore.TryGetValue(key, out float at) ? at : clock;
                stoppedSince[key] = since; stopped.Add(new Stopped { S = s, Since = since, Left = lateral < 0f });
            }
            foreach (var c in Cars)
            {
                if (c.Speed > 1f || !c.Hazards || !c.Wrecked && !c.PullingOver && c.Police == null) continue;
                bool mowing = false; foreach (var r in Roadside) if (r.Truck == c && r.Kind == RoadsideKind.Mowing) mowing = true;
                if (!mowing) Add(c, c.S, c.Lateral, c.Width / 2f);
            }
            foreach (var o in RoadObjects) if (o.Kind >= RoadObjectKind.Trooper) Add(o, o.S, o.Lateral, o.Width / 2f);
        }

        /// <summary>Going by in the lane beside them, faster than 20 under the limit, with road enough to have reacted.</summary>
        void WatchMoveOver(LawWatch w, Seen d)
        {
            if (stopped.Count == 0 || float.IsNaN(w.PrevS)) return;
            foreach (var x in stopped)
            {
                if (w.PrevS >= x.S || d.S < x.S || (clock - x.Since) * d.Speed < MoveOverView) continue;
                if (LaneAt(d.S, d.Lateral) != (x.Left ? LaneCount(d.S) - 1 : 0)) continue;
                if (Mathf.FloorToInt(d.Speed * DriveSim.MetersPerSecondToMph + .05f) > path.LimitMph(d.S) - 20f) Record(OffenseKind.MoveOver, d);
                return; // a crew of several vehicles is one offense at a time
            }
        }

        // ---------------------------------------------------------------- the left lane

        /// <summary>
        /// Staying in the furthest left lane with someone faster behind (s. 316.081(3)), when there's room to move right and
        /// nobody being passed. Beside the 95 Express it's the leftmost regular lane that counts, and not the toll lanes.
        /// </summary>
        void WatchLeftLane(LawWatch w, Seen d, float dt)
        {
            int lane = LaneAt(d.S, d.Lateral), left = RunAt(d.S) != null ? FirstExpressLane(d.S) - 1 : LaneCount(d.S) - 1;
            bool blocking = lane == left && lane > 0 && d.Speed * DriveSim.MetersPerSecondToMph > BlockingMph && HoldingUp(d, lane) && RoomRight(d, lane - 1);
            w.Blocking = blocking ? w.Blocking + dt : Mathf.Max(0f, w.Blocking - 2f * dt);
            if (w.Blocking <= 0f) w.BlockingDone = false;
            if (w.Blocking < BlockingFor) return;
            w.Blocking = BlockingFor;
            if (!w.BlockingDone) { w.BlockingDone = true; Record(OffenseKind.LeftLane, d).Seconds = BlockingFor; }
        }

        bool HoldingUp(Seen d, int lane)
        {
            float best = Mathf.Max(8f, d.Speed * BlockingGap); bool faster = false;
            foreach (var c in Cars)
            {
                float gap = d.S - c.S - d.HalfLength - c.Length / 2f;
                if (c == d.Car || c.S >= d.S || c.Police != null && c.Police.Sent || // the one looking you over isn't held up
                     gap >= best || LaneAt(c.S, c.Lateral) != lane) continue;
                best = gap; faster = Mathf.Max(c.Speed, c.Desired) > d.Speed + 1.3f;
            }
            if (d.Car == null || !player.Present || player.S >= d.S || LaneAt(player.S, player.Lateral) != lane) return faster;
            return d.S - player.S - d.HalfLength - player.HalfLength < best ? player.SpeedS > d.Speed + 1.3f || PlayerFlash || PlayerHorn : faster;
        }

        bool RoomRight(Seen d, int lane)
        {
            bool InTheWay(float s, float speed, float halfLength)
            {
                float gap = Mathf.Abs(s - d.S) - halfLength - d.HalfLength;
                return s >= d.S ? gap < (speed < d.Speed - .5f ? d.Speed * 3f : 12f) : gap < 10f + Mathf.Max(0f, speed - d.Speed) * 3f; // slower ones ahead are being passed
            }
            foreach (var c in Cars) if (c != d.Car && LaneAt(c.S, c.Lateral) == lane && InTheWay(c.S, c.Speed, c.Length / 2f)) return false;
            return d.Car == null || !player.Present || LaneAt(player.S, player.Lateral) != lane || !InTheWay(player.S, player.SpeedS, player.HalfLength);
        }

        // ---------------------------------------------------------------- lane splitting

        /// <summary>A motorcycle on the line between two lanes with vehicles on both sides (s. 316.209).</summary>
        void WatchSplitting(LawWatch w, Seen d, float dt)
        {
            float leftGap = float.PositiveInfinity, rightGap = float.PositiveInfinity, leftSpeed = 0f, rightSpeed = 0f;
            float fromEdge = (path.HalfWidth(d.S) - d.Lateral) / RoutePath.LaneWidth; int line = Mathf.RoundToInt(fromEdge);
            bool onLine = d.Speed > 2f && line > 0 && line < LaneCount(d.S) && Mathf.Abs(fromEdge - line) * RoutePath.LaneWidth < d.HalfWidth;
            if (onLine)
                foreach (var c in Cars)
                {
                    float gap = Mathf.Abs(c.S - d.S) - c.Length / 2f - d.HalfLength; int lane = LaneAt(c.S, c.Lateral);
                    if (lane == line && gap < leftGap) { leftGap = gap; leftSpeed = c.Speed; }
                    else if (lane == line - 1 && gap < rightGap) { rightGap = gap; rightSpeed = c.Speed; }
                }
            // Rows of cars have gaps: beside one, and level with or just off the other.
            bool splitting = Mathf.Min(leftGap, rightGap) < 1f && Mathf.Max(leftGap, rightGap) < 5f;
            if (!splitting)
            {
                w.Splitting = Mathf.Max(0f, w.Splitting - .5f * dt); w.SplitOffFor += dt;
                if (w.SplitOffFor > 5f) w.SplitDone = false;
                return;
            }
            w.SplitOffFor = 0f; w.Splitting += dt;
            if (w.SplitDone || w.Splitting < SplitFor) return;
            w.SplitDone = true;
            Record(OffenseKind.LaneSplit, d).FasterBy = (d.Speed - (leftSpeed + rightSpeed) / 2f) * DriveSim.MetersPerSecondToMph;
        }

        /// <summary>For tests: stops this car on the right shoulder with its hazards on, for good.</summary>
        public void ParkOnShoulder(TrafficCar c)
        {
            c.PullingOver = true; c.PullOverLeft = float.PositiveInfinity; c.ShoulderOffset = c.Offset = 3.3f;
            c.Lateral = c.PrevLateral = LaneCenter(c.S, 0) + 3.3f; c.Speed = c.Desired = 0f;
        }

        /// <summary>For tests: what the player did and its price, and what the rest of the traffic did.</summary>
        public string LawSpread()
        {
            var sb = new System.Text.StringBuilder(System.FormattableString.Invariant($"workers={WorkersPresent} | you: {PlayerOffenses.Count}"));
            foreach (var o in PlayerOffenses)
            {
                var c = FloridaLaw.Of(o);
                sb.Append(System.FormattableString.Invariant($" [{o.Kind} s={o.S:F0} {o.Mph:F0} in {o.Limit:F0} for {o.Seconds:F0}s{(o.WorkZone ? o.Workers ? " zone+workers" : " zone" : "")}{(o.Kind == OffenseKind.LaneSplit ? $" fasterBy={o.FasterBy:F0}" : "")}: ${c.Dollars} {c.Points}pts{(c.Crime ? " CRIME" : c.Court ? " court" : "")}]"));
            }
            sb.Append(" | traffic:");
            for (int i = 0; i < TrafficOffenses.Length; i++) sb.Append($" {(OffenseKind)i}={TrafficOffenses[i]}");
            return sb.ToString();
        }
    }
}
