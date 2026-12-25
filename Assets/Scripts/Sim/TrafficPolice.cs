using System.Collections.Generic;
using SurviveI95.World;
using UnityEngine;

namespace SurviveI95.Sim
{
    public enum PoliceState { Hiding, Patrol, Chase, Stopped }
    public enum StopPhase { None, PullOver, Walking, Talking, Fleeing, Over }

    /// <summary>A highway patrol car (8.2). It drives like any other traffic car; this is what it's up to.</summary>
    public class PoliceUnit
    {
        public TrafficCar Car;
        public PoliceState State;
        public bool Lights, Siren;
        /// <summary>Who it's after: a traffic car, or the player.</summary>
        public TrafficCar Target;
        public bool AfterPlayer;
        /// <summary>Standing still on the shoulder: it doesn't drive at all.</summary>
        public bool Parked;
        internal float Since, Radar, NextLook;
        /// <summary>What it has on them.</summary>
        public Offense Clocked;
        /// <summary>What it's doing in a chase (8.7), how it stands in a roadblock (radians across the road), and seconds left of a PIT push.</summary>
        public PursuitRole Role; public float Across, Pushing; internal float BoxSpeed, LaneUntil; internal int LanePick;
        /// <summary>Tucked in on the grass behind a sound wall (8.2), a plate reader on the trunk, and sent to find you (8.4).</summary>
        public bool Tucked, Reader, Sent; internal float Watched = -1f, HitAt, NextGlance, HeldFor;
        internal readonly HashSet<Offense> Weighed = new HashSet<Offense>();
    }

    /// <summary>
    /// Troopers on the road (8.2 to 8.6): parked on the shoulder past an overpass with the radar on, or driving with everyone
    /// else, or already behind somebody with the lights going. Drivers who spot one slow to the limit for about a mile. A
    /// trooper who sees an offense (yours or anyone's, by the same rules of 8.1) decides if it's worth a stop, catches up,
    /// and lights them up. You pull onto the right shoulder and talk (StopTalk), or you keep going, which is a felony
    /// (s. 316.1935). The full pursuit is 8.7: for now one car follows, and you can lose it, but it has your plate.
    /// How many troopers there are and the odds of a stop are judgment: about 2,000 troopers cover all of Florida.
    /// </summary>
    public partial class TrafficSim
    {
        /// <summary>How often a trooper turns up on the stretch around you, per hour. 0 for tests that need none.</summary>
        public float PolicePerHour = 12f;
        public readonly List<PoliceUnit> Police = new List<PoliceUnit>();
        /// <summary>Who's driving the player's car, and the cash they have, for the talk. Set by the game.</summary>
        public DriverSheet PlayerSheet;
        public float PlayerCash;
        /// <summary>You drove off from a stop: the plate is out, and the next trooper who sees the car won't wait for a reason.</summary>
        public bool Wanted { get; private set; }
        /// <summary>The trooper you gave your number to, if any.</summary>
        public string Contact { get; private set; }
        public System.Action<StopResult> StopOver;
        public int StopsOfTraffic, StopsOfPlayer, Escapes, SlowedForPolice;

        // The stop in progress.
        public StopPhase Stop { get; private set; }
        public StopTalk Talk { get; private set; }
        public PoliceUnit StopUnit { get; private set; }
        /// <summary>Seconds in this phase of the stop.</summary>
        public float StopFor { get; private set; }

        const float RadarFar = 220f, RadarNear = 100f;    // judgment: where they read your speed, and by when they've decided
        const float SeesAct = 120f;                       // judgment: close enough to see a phone, or a pass too close to a crew
        const float SlowForPolice = 45f;                  // about a mile at highway speed
        const float LightsAt = 60f, ParkGap = 7f, TopChase = 60f; // lights on when close behind; car lengths left; about 134 mph
        const float PatienceFor = 30f;                    // judgment: seconds of driving on before it's fleeing
        const float TrafficPick = .06f;                   // judgment: a trooper lets most of a fast road go by and picks one
        const float LoseThemAt = 450f, LoseThemFor = 8f;  // judgment

        System.Random policeRng;
        float policeNext = float.NaN, lostFor, ignoring, faster, stoppedFor, contactText = -1f, noStopsUntil;
        bool toldToMove;
        internal static bool IsPolice(TrafficCar c) => c.Police != null;
        float PR(float a, float b) => a + (float)policeRng.NextDouble() * (b - a);

        // ---------------------------------------------------------------- where they come from

        void NextTrooper() => policeNext = PolicePerHour > 0f ? clock - Mathf.Log(1f - (float)policeRng.NextDouble() * .999f) * 3600f / PolicePerHour : float.PositiveInfinity;

        /// <summary>A new run: nobody is after you.</summary>
        public void ClearPolice()
        {
            foreach (var u in Police) { u.AfterPlayer = false; u.Lights = u.Siren = false; if (u.State == PoliceState.Chase) u.State = PoliceState.Patrol; if (u.State == PoliceState.Stopped && u.Target == null) BackOnPatrol(u); }
            ClearSpotted(); LiftRoadblock(); ClearStrips(); Heli = null; Chase = null;
            Stop = StopPhase.None; Talk = null; StopUnit = null; Wanted = false; stolen = null; Contact = null; contactText = -1f; noStopsUntil = 0f;
        }

        void StepPolice(float dt, float anchor, DriveSim car)
        {
            policeRng ??= new System.Random(rngSeed * 6700417 + 5);
            if (float.IsNaN(policeNext)) { NextTrooper(); policeNext = clock + (policeNext - clock) * .5f; }
            for (int k = Police.Count - 1; k >= 0; k--) if (Police[k].Car.Wrecked || !Cars.Contains(Police[k].Car)) Forget(Police[k]);
            if (clock >= policeNext)
            {
                NextTrooper();
                if (Police.Count == 0 && Stop == StopPhase.None)
                {
                    float r = PR(0f, 1f); BringTrooper(r < .55f ? PoliceState.Hiding : r < .8f ? PoliceState.Patrol : PoliceState.Stopped, anchor + PR(750f, 1050f), r < .3f);
                    if (Police.Count == 0) policeNext = clock + 8f; // nowhere to stand here: a little further on
                }
            }
            // A plate that was called in (10.8): once you're back on the highway, one comes up behind you. If one is already about, it's theirs.
            if (stolen != null && !stolen.Cited && Wanted && clock >= theftAt && player.Present && Quiet)
            {
                theftAt = clock + 5f; for (float back = 70f; PolicePerHour > 0f && Police.Count == 0 && back < 115f; back += 15f) BringTrooper(PoliceState.Patrol, player.S - back);
            }
            for (int k = 0; k < Police.Count; k++) StepUnit(Police[k], dt, car);
            StepStop(dt, car);
            StepSpotted(dt, car);
            if (contactText > 0f && clock > contactText) { contactText = -1f; if (Contact != null) Notice?.Invoke($"A text from a number you don't know: \"Get home ok? It's {Contact}.\""); }
        }

        /// <summary>Puts a trooper on the road near s. Returns what it did.</summary>
        public string BringTrooper(PoliceState how, float s, bool tuck = false)
        {
            policeRng ??= new System.Random(rngSeed * 6700417 + 5);
            var def = pool.Find(v => v.id == "suv"); int lane = 0; float grass = -1f;
            if (def == null) return "no vehicle for it";
            if (how != PoliceState.Patrol)
            {
                // Just past an overpass is the classic spot: its shadow and its pillars hide the car until you're there.
                float at = -1f;
                if (tuck && how == PoliceState.Hiding) foreach (float h in HidingPlaces) if (h > s - 200f && h < s + 500f && OpenShoulder(h)) { at = grass = h; break; }
                if (at < 0f && path.File.overpasses != null) foreach (var o in path.File.overpasses) if (o.s > s - 200f && o.s < s + 350f && OpenShoulder(o.s + 22f)) { at = o.s + 22f; break; }
                for (float t = s; at < 0f && t < s + 700f; t += 40f) if (OpenShoulder(t)) at = t;
                if (at < 0f) return "no good shoulder near " + s.ToString("F0");
                s = at;
            }
            else if (s < RouteStart + 20f || s > path.Length - RouteMargin || (lane = OpenLane(s, def.lengthM)) < 0) return "no room at " + s.ToString("F0");
            var c = Create(def, DriverKind.Normal, s, lane, how == PoliceState.Patrol ? -1f : 0f, FindProfile("everyday"));
            c.Traits = new DriverTraits { Attention = .95f, Aggression = .45f, LaneDiscipline = .9f };
            c.Skill = .97f; c.Temper = 0; c.PhoneShare = 0f; c.NoLights = false; c.SpeedHabit = 2f; c.Signals = true; c.License = LicenseStatus.Valid; c.PlateState = "FL"; c.Regular = null;
            var u = new PoliceUnit { Car = c, State = how, Since = clock, Reader = (c.Id * 7 + rngSeed) % 10 < ReaderShare * 10f };
            c.Police = u; Police.Add(u);
            if (how == PoliceState.Patrol) { if (MatchSpeed(c)) return FormattableString(how, c); Police.Remove(u); RemoveAt(Cars.IndexOf(c)); return "no gap in traffic there"; }
            ParkOnShoulder(c); c.PullingOver = false; u.Parked = true;
            if (grass > 0f) { u.Tucked = true; c.NoLights = true; c.ShoulderOffset = c.Offset = path.HalfWidth(c.S) + TuckedOut - LaneCenter(c.S, 0); c.Lateral = c.PrevLateral = path.HalfWidth(c.S) + TuckedOut; }
            if (how == PoliceState.Stopped)
            {
                // Somebody else's bad evening, already under way.
                var them = Create(pool.Find(v => v.id == "sedan") ?? def, DriverKind.Normal, s + def.lengthM + ParkGap, 0, 0f, FindProfile("everyday"));
                ParkOnShoulder(them); them.PullOverLeft = PR(80f, 200f); them.Hazards = true;
                u.Target = them; u.Lights = true; StopsOfTraffic++;
            }
            return FormattableString(how, c);
        }

        string FormattableString(PoliceState how, TrafficCar c) => System.FormattableString.Invariant($"{how} trooper #{c.Id} at {c.S:F0} ({c.S - lastAnchor:F0} m ahead)");

        int OpenLane(float s, float length)
        {
            int lanes = RunAt(s) != null ? FirstExpressLane(s) : LaneCount(s);
            for (int k = 0; k < lanes; k++) { int lane = (k + 1) % lanes; if (SpotIsClear(s, lane, length)) return lane; }
            return -1;
        }

        /// <summary>Room to park beside the road: not on a bridge, at a ramp, or by road work, and the road the same width all along.</summary>
        bool OpenShoulder(float s)
        {
            if (s < 500f || s > path.Length - 800f || path.IsBridge(s) || path.InGate(s)) return false;
            for (float t = s - 60f; t <= s + 60f; t += 20f) if (path.IsBridge(t) || Mathf.Abs(path.Lanes(t) - path.Lanes(s)) > .01f) return false;
            foreach (var j in path.Junctions) if (Mathf.Abs(j.divergeS - s) < 200f || Mathf.Abs(j.mergeS - s) < 200f) return false;
            foreach (var z in path.WorkZones) if (s > z.Start - 700f && s < z.End + 300f) return false;
            foreach (var r in Roadside) if (Mathf.Abs(r.S - s) < 600f) return false;
            foreach (var f in Fires) if (Mathf.Abs(f.S - s) < 800f) return false;
            return true;
        }

        void Forget(PoliceUnit u)
        {
            Police.Remove(u); u.Car.Police = null;
            if (u.Target != null && u.Target.PullOverLeft > 20f) u.Target.PullOverLeft = 20f;
            if (StopUnit != u) return;
            if (Stop == StopPhase.Fleeing) { StopUnit = null; foreach (var o in Police) if (Chasing(o)) { StopUnit = o; break; } if (StopUnit != null || HeliTracks) return; }
            if (Stop == StopPhase.PullOver || Stop == StopPhase.Fleeing) Escaped(u.Car.Wrecked ? "The trooper behind you crashed." : "You lost the trooper.");
            else { Stop = StopPhase.None; Talk = null; StopUnit = null; }
        }

        // ---------------------------------------------------------------- one trooper

        static float Mph(float ms) => ms * DriveSim.MetersPerSecondToMph;

        void StepUnit(PoliceUnit u, float dt, DriveSim car)
        {
            var c = u.Car;
            if (u.Role == PursuitRole.Strip || u.Role == PursuitRole.Block) return; // waiting for you (8.7)
            switch (u.State)
            {
                case PoliceState.Hiding:
                case PoliceState.Patrol:
                    if (SeekYou(u, dt)) break;
                    if (u.State == PoliceState.Patrol && !u.Parked) Rejoin(u, dt);
                    WatchTraffic(u, dt);
                    WatchYou(u, car);
                    break;
                case PoliceState.Chase:
                    if (u.AfterPlayer) break; // StepStop drives it
                    var t = u.Target;
                    if (t == null || t.Wrecked || !Cars.Contains(t) || clock - u.Since > 90f) { u.Target = null; BackOnPatrol(u); break; }
                    float gap = t.S - c.S - (t.Length + c.Length) / 2f;
                    if (!u.Lights && gap < LightsAt && gap > 0f) { u.Lights = true; StopsOfTraffic++; }
                    if (u.Lights && !t.PullingOver && clock - u.Since > 3f) { t.PullingOver = true; t.PullOverLeft = float.PositiveInfinity; }
                    Follow(u, t.S, t.Length / 2f, t.Speed, t.Lateral, t.Lane, t.PullingOver && t.Lane == 0 && t.Offset > 2f, dt);
                    if (u.Parked) { u.State = PoliceState.Stopped; u.Since = clock; t.PullOverLeft = PR(70f, 130f); } // real ones take about 10 minutes
                    break;
                case PoliceState.Stopped:
                    if (u.AfterPlayer) break;
                    // They pull back out first, a good deal slower than they came; then the trooper does.
                    if (u.Target != null && Cars.Contains(u.Target) && u.Target.PullingOver) { u.Since = clock; break; }
                    if (u.Target != null) u.Target.SpeedHabit = Mathf.Min(u.Target.SpeedHabit, 3f);
                    if (clock - u.Since > 12f) { u.Target = null; BackOnPatrol(u); }
                    break;
            }
            // Everyone in the way of the lights moves over.
            if (u.Lights && !u.Parked)
                foreach (var o in Cars)
                    if (o != c && o != u.Target && o.Lane == c.Lane && o.S > c.S && o.S - c.S < 110f && !o.EyesDown && !o.PullingOver) { o.YieldFor = 3f; o.Cooldown = Mathf.Min(o.Cooldown, .3f); }
        }

        void BackOnPatrol(PoliceUnit u)
        {
            var c = u.Car;
            u.State = PoliceState.Patrol; u.AfterPlayer = false; u.Lights = u.Siren = false; u.Parked = u.Sent = false; u.Clocked = null; u.Since = clock;
            c.HoldDesired = false; c.AskedLane = -1; c.PullingOver = false; c.Hazards = false;
            u.Role = PursuitRole.Behind; u.Across = u.Pushing = 0f; c.TestHeadway = 0f; c.StayInLane = false;
        }

        /// <summary>Off the shoulder: along it to get up to speed, then into a gap.</summary>
        void Rejoin(PoliceUnit u, float dt)
        {
            var c = u.Car;
            c.StayInLane = c.ShoulderOffset > 0f || c.Offset > .4f; // off the shoulder first, then other lanes
            if (c.ShoulderOffset <= 0f) return;
            if (u.Tucked) { c.NoLights = false; c.ShoulderOffset = 3.3f; if (c.Offset > 4.2f) { c.Speed = Mathf.Min(c.Speed, 8f); return; } u.Tucked = false; } // across the grass first
            int i = Cars.IndexOf(c); if (i < 0) return;
            Scan(i, LaneCenter(c.S, 0), c.Width, out float gap, out _, out float back, out float backV, out _);
            bool clear = gap > 6f + c.Speed * .4f && back > 8f + backV * .35f + Mathf.Max(0f, backV - c.Speed) * 2.2f;
            if (c.Speed > 9f && clear || c.Speed > 3f && clear && back > 160f) c.ShoulderOffset = 0f;
        }

        /// <summary>Drives a trooper after somebody: up behind them, then onto the shoulder to stop a couple of car lengths back.</summary>
        void Follow(PoliceUnit u, float s, float halfLength, float speed, float lateral, int lane, bool onShoulder, float dt)
        {
            var c = u.Car;
            if (u.Parked) { if (speed < 2f && s - c.S < 120f) return; u.Parked = false; }
            c.HoldDesired = true; c.PullingOver = false;
            float gap = s - halfLength - c.S - c.Length / 2f;
            // You stopped in a lane and they're already past: onto the shoulder just ahead, and they wait for you there.
            if (speed < 2f && gap < -halfLength) onShoulder = true;
            if (onShoulder)
            {
                c.AskedLane = c.Lane == 0 ? -1 : 0;
                bool there = c.Lane == 0 && !c.Changing && (gap < 160f || c.Offset > 2f); c.StayInLane = there;
                if (!there && c.ShoulderOffset > 0f) Rejoin(u, dt);
                // Onto the shoulder only behind you or past you, never alongside: too late to tuck in behind, they go by and stop ahead.
                bool past = gap < -2f * halfLength - c.Length - 2f, tucks = c.Offset > 1.6f && gap > 0f || gap > 3f + c.Speed * 1.8f;
                if (there) c.ShoulderOffset = tucks || past ? Mathf.Clamp(lateral - LaneCenter(c.S, 0), 2.6f, 3.3f) : 0f;
                float room = gap - ParkGap;
                // Overshot: they stop just ahead instead and walk back.
                c.Desired = gap < -halfLength ? (there ? 0f : 8f) : Mathf.Max(speed, Mathf.Sqrt(2f * 2.2f * Mathf.Max(0f, room)));
                if (gap > 0f) c.Desired = Mathf.Min(c.Desired, speed + Mathf.Max(4f, gap * .3f));
                bool off = c.Offset > 2.2f;
                u.HeldFor = off && speed < .6f && c.Speed < .5f && gap < 110f ? u.HeldFor + dt : 0f; // a wreck between you: they walk from here
                if (!off) c.Desired = Mathf.Max(c.Desired, Mathf.Min(7f, c.Speed)); // no stopping dead in a lane to get there
                if (off && speed < .6f && (room < 1.5f && gap > -1f || gap < -halfLength || u.HeldFor > 6f) && c.Speed < 1.2f) { u.Parked = true; c.Speed = c.Accel = 0f; c.Braking = true; }
                return;
            }
            Rejoin(u, dt);
            c.TestHeadway = gap < 160f ? .95f : 0f; // close enough for you to see the lights at any speed
            if (c.Lane != lane && !c.StayInLane) { c.AskedLane = lane; c.Cooldown = Mathf.Min(c.Cooldown, .2f); } else { c.AskedLane = -1; c.StayInLane = true; }
            // Closing hard from far back, easing in behind.
            c.Desired = Mathf.Clamp(speed + Mathf.Clamp((gap - 14f) * .22f, -6f, 24f), 5f, TopChase);
            // You stopped in a lane: they stop behind you with the lights on, and wait for you to move over.
            if (speed < 2f && gap > -halfLength) c.Desired = Mathf.Min(c.Desired, Mathf.Sqrt(2f * 2.2f * Mathf.Max(0f, gap - ParkGap - 3f)));
        }

        // ---------------------------------------------------------------- what they notice

        /// <summary>The odds that this is worth a stop (judgment, from how officers say they work: under 10 over almost never, 20 over nearly always).</summary>
        public static float StopOdds(Offense o)
        {
            switch (o.Kind)
            {
                case OffenseKind.DangerousSpeed: return 1f;
                case OffenseKind.Speeding: float p = o.Over >= 20 ? .92f : o.Over >= 15 ? .6f : o.Over >= 10 ? .22f : o.Over >= 6 ? .02f : 0f; return o.Workers ? Mathf.Min(1f, p * 1.6f) : p;
                case OffenseKind.Theft: return 0f; // nobody sees it from the road: it's the plate they look for
                case OffenseKind.MoveOver: return .6f;
                case OffenseKind.LaneSplit: return .7f;
                case OffenseKind.Phone: return .45f;
                default: return .15f;
            }
        }

        bool Quiet => Stop == StopPhase.None && clock >= noStopsUntil;

        Offense Reading(float s, float mph, int id)
        {
            float limit = Mathf.Max(path.LimitMph(s), path.LimitMph(s - SignGrace));
            bool zone = ZoneAt(s) != null; int over = Mathf.FloorToInt(mph - limit + .05f);
            return new Offense { Kind = over >= FloridaLaw.CrimeOver ? OffenseKind.DangerousSpeed : OffenseKind.Speeding, CarId = id, S = s, At = clock, Mph = mph, Limit = limit, WorkZone = zone, Workers = zone && WorkersPresent };
        }

        void WatchYou(PoliceUnit u, DriveSim car)
        {
            if (car == null || !player.Present || car.Current != null || !Quiet) { u.Radar = 0f; return; }
            float d = player.S - u.Car.S;
            if (KnowsYou(u, d)) { StartStop(u, Last()); return; }
            if (u.Tucked && d < -TuckedSees) { u.Radar = 0f; return; }
            if (Mathf.Abs(d) > RadarFar) { u.Radar = 0f; return; }
            // Things they see you do.
            foreach (var o in PlayerOffenses)
            {
                if (o.Kind == OffenseKind.Speeding || clock - o.At > 1.5f || Mathf.Abs(o.S - u.Car.S) > SeesAct || !u.Weighed.Add(o)) continue;
                if (policeRng.NextDouble() < StopOdds(o)) { StartStop(u, o); return; }
            }
            // The radar: read on the way in, and decided as you go by. A patrol car in traffic looks every so often.
            float limit = Mathf.Max(path.LimitMph(player.S), path.LimitMph(player.S - SignGrace));
            u.Radar = Mathf.Max(u.Radar, Mph(player.SpeedS) - limit);
            if (u.State == PoliceState.Hiding ? d < (u.Tucked ? 5f : -RadarNear) || u.Clocked != null : clock < u.NextLook || Mathf.Abs(d) > RadarNear) return;
            var reading = Reading(player.S, limit + u.Radar, 0);
            u.NextLook = clock + 20f; u.Radar = 0f;
            if (u.State == PoliceState.Hiding) u.Clocked = reading;
            if (policeRng.NextDouble() < StopOdds(reading)) StartStop(u, reading);
        }

        Offense stolen; float theftAt;
        /// <summary>Someone left a store without paying and the clerk rang it in (10.8): every trooper has the plate, and one is on the way.</summary>
        public void ReportTheft(float routeS)
        {
            stolen = new Offense { Kind = OffenseKind.Theft, S = routeS, At = clock }; PlayerOffenses.Add(stolen); Wanted = true;
            policeRng ??= new System.Random(rngSeed * 6700417 + 5); theftAt = clock + 45f + 60f * (float)policeRng.NextDouble();
        }

        /// <summary>Traffic is held to the same rules, and most of the stops you see are somebody else's.</summary>
        void WatchTraffic(PoliceUnit u, float dt)
        {
            if (tick % 6 != 0) return;
            foreach (var c in Cars)
            {
                if (c.Police != null || c.PullingOver || c.Wrecked || c.Regular != null) continue;
                float d = c.S - u.Car.S;
                if (d < 0f || d > (c.Speed - u.Car.Speed) * dt * 6f) continue; // only as they go by
                var o = Reading(c.S, Mph(c.Speed), c.Id);
                if (c.OnPhone && c.EyesDown && policeRng.NextDouble() < .1) o = new Offense { Kind = OffenseKind.Phone, CarId = c.Id, S = c.S, At = clock };
                if (policeRng.NextDouble() >= StopOdds(o) * TrafficPick || !Quiet) continue;
                if (u.State == PoliceState.Patrol && u.Car.ShoulderOffset > 0f) continue;
                u.State = PoliceState.Chase; u.Target = c; u.Since = clock; u.Parked = false; u.Clocked = null;
                return;
            }
        }

        /// <summary>Spotting a trooper: off the gas, down to the limit or a little over, for about a mile.</summary>
        void SeePolice(TrafficCar c)
        {
            if (Police.Count > 0 && c.Police == null && !c.EyesDown && (tick + c.Id) % 15 == 0)
                foreach (var u in Police)
                {
                    float d = u.Car.S - c.S;
                    float sees = u.Lights ? 400f : u.Tucked ? TuckedSees : u.State == PoliceState.Hiding ? Mathf.Lerp(70f, 240f, c.Traits.Attention) : 180f;
                    if (d > sees || d < -40f) continue;
                    if (clock - c.PoliceSeen > SlowForPolice && c.SpeedHabit > 3f) SlowedForPolice++;
                    c.PoliceSeen = clock; break;
                }
            // Lights trying to get over: let them in.
            if (Police.Count > 0 && c.Police == null)
                foreach (var u in Police)
                    if (u.Lights && !u.Parked && u.Car.AskedLane == c.Lane && u.Car.S > c.S && u.Car.S - c.S < 90f) c.Desired = Mathf.Min(c.Desired, u.Car.Speed + 3f);
            if (c.Police != null || c.HoldDesired || clock - c.PoliceSeen > SlowForPolice) return;
            c.Desired = Mathf.Min(c.Desired, MphToMs(path.LimitMph(c.S) + Mathf.Lerp(-1f, 4f, c.Traits.Aggression)));
        }

        // ---------------------------------------------------------------- your stop

        void SetStop(StopPhase to) { Stop = to; StopFor = 0f; }

        void StartStop(PoliceUnit u, Offense o)
        {
            if (!Quiet) return;
            u.State = PoliceState.Chase; u.AfterPlayer = true; u.Target = null; u.Parked = false; u.Clocked = o; u.Since = clock;
            StopUnit = u; Talk = null; ignoring = faster = lostFor = stoppedFor = 0f; toldToMove = false;
            SetStop(StopPhase.PullOver);
        }

        /// <summary>For tests: a trooper behind you for this, right now.</summary>
        public string PullPlayerOver(Offense why = null)
        {
            if (Stop != StopPhase.None) return "already being stopped";
            if (!player.Present) return "not on the highway";
            string got = "the one here";
            for (float back = 70f; Police.Count == 0 && back < 420f; back += 15f) got = BringTrooper(PoliceState.Patrol, player.S - back);
            if (Police.Count == 0) return got;
            noStopsUntil = 0f;
            StartStop(Police[0], why ?? Reading(player.S, Mathf.Max(Mph(player.SpeedS), path.LimitMph(player.S) + 18f), 0));
            return "a trooper is coming up behind: " + got;
        }

        bool PlayerOnShoulder => player.Lateral - player.HalfWidth > path.HalfWidth(player.S) - .5f;

        void StepStop(float dt, DriveSim car)
        {
            if (Stop == StopPhase.None) return;
            var u = StopUnit; StopFor += dt;
            if (Stop == StopPhase.Over)
            {
                // Done: they wait for you to go, then get back to work.
                if (u == null) { if (StopFor > 12f) { Talk = null; SetStop(StopPhase.None); noStopsUntil = clock + 60f; } return; }
                if (StopFor > 25f || player.Present && player.S - u.Car.S > 120f || StopFor > 6f && player.SpeedS > 8f) { BackOnPatrol(u); StopUnit = null; Talk = null; SetStop(StopPhase.None); noStopsUntil = clock + 60f; }
                return;
            }
            if (car == null) return;
            if (Stop == StopPhase.Fleeing) { StepPursuit(dt, car); return; }
            if (!player.Present || car.Current != null)
            {
                // Down an exit: they can't cross over to follow. If the lights weren't on yet, you never knew.
                lostFor += dt;
                if (!u.Lights) { if (lostFor > 2f) { BackOnPatrol(u); StopUnit = null; SetStop(StopPhase.None); } }
                else if (lostFor > 6f) Escaped("You took the exit and the trooper went past.");
                return;
            }
            float gap = player.Rear - u.Car.S - u.Car.Length / 2f, v = Mathf.Max(player.SpeedS, Mathf.Abs(car.Speed)); // backing up isn't stopped either
            if (Stop == StopPhase.PullOver)
            {
                bool shoulder = PlayerOnShoulder && v < 18f;
                Follow(u, (player.S + player.HalfLength + player.Rear) / 2f, (player.S + player.HalfLength - player.Rear) / 2f, v, player.Lateral, LaneAt(player.S, player.Lateral), shoulder, dt);
                if (!u.Lights)
                {
                    if (gap < LightsAt) { u.Lights = u.Siren = true; StopFor = 0f; Notice?.Invoke("Blue lights behind you. Pull onto the right shoulder and stop."); }
                    else { if (clock - u.Since > 75f) { BackOnPatrol(u); StopUnit = null; SetStop(StopPhase.None); } return; }
                }
                lostFor = gap > LoseThemAt ? lostFor + dt : 0f;
                if (lostFor > LoseThemFor) { Escaped("You lost the trooper."); return; }
            }
            switch (Stop)
            {
                case StopPhase.PullOver:
                {
                    if (v < .6f)
                    {
                        stoppedFor += dt; ignoring = 0f;
                        if (!PlayerOnShoulder) { if (stoppedFor > 4f && !toldToMove) { toldToMove = true; Notice?.Invoke("Over the loudspeaker: \"Not here. Move to the right shoulder.\""); } }
                        else if (!u.Parked && stoppedFor > 90f) Escaped(""); // nobody can get to you: they're called away
                        else if (u.Parked) { u.Siren = false; SetStop(StopPhase.Walking); StopsOfPlayer++; }
                        return;
                    }
                    stoppedFor = 0f;
                    // Slowing down, or signaling right, is an answer. Driving on isn't.
                    float limit = path.LimitMph(player.S);
                    bool answering = PlayerSignal > 0 || Mph(v) < limit * .7f || PlayerOnShoulder || playerDecel > 1f;
                    ignoring += answering ? dt * .3f : dt;
                    faster = Mph(v) > limit + 25f && playerDecel < .5f && StopFor > 5f ? faster + dt : 0f;
                    if (ignoring > PatienceFor * .4f && !toldToMove) { toldToMove = true; Notice?.Invoke("Over the loudspeaker: \"Pull over to the right. Now.\""); }
                    if (ignoring > PatienceFor || faster > 7f) Flee();
                    return;
                }
                case StopPhase.Walking:
                case StopPhase.Talking:
                    if (v > 4f) { Flee(); return; }
                    if (Stop == StopPhase.Walking) { if (StopFor > 6f) Knock(false); return; }
                    if (Talk.Checking && StopFor > 9f) { Talk.CheckDone(); StopFor = 0f; }
                    if (Talk.Done) Finish();
                    return;
            }
        }

        void Knock(bool fled)
        {
            var also = new List<Offense>();
            foreach (var o in PlayerOffenses) if (o != (StopUnit != null ? StopUnit.Clocked : null) && !o.Cited && clock - o.At < 60f) also.Add(o);
            Talk = new StopTalk(PlayerSheet, StopUnit != null && StopUnit.Clocked != null ? StopUnit.Clocked : Chase != null && Chase.Why != null ? Chase.Why : Reading(player.S, Mph(player.SpeedS), 0), also, policeRng, PlayerCash, Contact != null, fled);
            SetStop(StopPhase.Talking);
        }

        /// <summary>You say something to the officer (0 to 3).</summary>
        public void AnswerOfficer(int i)
        {
            if (Stop != StopPhase.Talking || Talk == null || Talk.Done) return;
            bool was = Talk.Checking; Talk.Pick(i);
            if (Talk.Checking && !was) StopFor = 0f;
        }

        void Flee()
        {
            Stop = StopPhase.Fleeing; StopFor = 0f; stoppedFor = lostFor = boxedFor = onFootFor = 0f; Wanted = true; Talk = null;
            StopUnit.Lights = StopUnit.Siren = true; StopUnit.Parked = false; StopUnit.State = PoliceState.Chase;
            BeginChase();
            Notice?.Invoke("You're running from the police. That's a felony now.");
        }

        void Escaped(string how)
        {
            // You were doing as you were told, or hadn't had the chance to: no harm done.
            if (Stop == StopPhase.PullOver && ignoring < 8f)
            {
                Notice?.Invoke("The trooper got called to something worse.");
                if (StopUnit != null && StopUnit.Car.Police != null) BackOnPatrol(StopUnit);
                StopUnit = null; Talk = null; SetStop(StopPhase.None); noStopsUntil = clock + 45f; return;
            }
            Wanted = true; Escapes++; EndChase(how, false);
            Notice?.Invoke(how + " They have your plate.");
            if (StopUnit != null && StopUnit.Car.Police != null) BackOnPatrol(StopUnit);
            StopUnit = null; Talk = null; SetStop(StopPhase.None); noStopsUntil = clock + 45f;
        }

        /// <summary>You ran off the end of the road built so far, and it starts you over at the south end.</summary>
        void EndOfRoad() { if (Stop == StopPhase.PullOver || Stop == StopPhase.Fleeing) Escaped("The road ends here for now, and so does this."); }

        void Finish()
        {
            var r = Talk.Result;
            foreach (var o in PlayerOffenses) if (o.At <= clock) o.Cited = true; // settled, one way or the other
            Wanted = false; StopLooking();
            if (r.GaveNumber) { Contact = r.Officer; contactText = clock + PR(120f, 300f); }
            SetStop(StopPhase.Over);
            if (StopUnit != null) { StopUnit.State = PoliceState.Stopped; StopUnit.Siren = false; }
            StopOver?.Invoke(r);
        }

        /// <summary>For tests: the troopers around, and your stop.</summary>
        public string PoliceSpread()
        {
            var sb = new System.Text.StringBuilder(System.FormattableString.Invariant($"stop={Stop} for={StopFor:F1} wanted={Wanted} contact={Contact ?? "none"} | stops: you {StopsOfPlayer}, traffic {StopsOfTraffic}, escapes {Escapes}, drivers slowed {SlowedForPolice} | "));
            foreach (var u in Police) sb.Append(System.FormattableString.Invariant($"[{u.State} #{u.Car.Id} d={u.Car.S - lastAnchor:F0} {Mph(u.Car.Speed):F0} mph lane {u.Car.Lane} offset {u.Car.Offset:F1}{(u.Lights ? " lights" : "")}{(u.Siren ? " siren" : "")}{(u.Parked ? " parked" : "")}{(u.AfterPlayer ? " after you" : u.Target != null ? " after #" + u.Target.Id : "")}] "));
            if (Talk != null) { sb.Append($"\n{Talk.Officer} ({Talk.Kind}, mood {Talk.Mood:F2}): {Talk.Line}"); for (int i = 0; i < Talk.Answers.Count; i++) sb.Append($"\n  {i + 1}. {Talk.Answers[i].say}"); }
            return sb.ToString();
        }
    }
}
