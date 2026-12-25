using System;
using System.Collections.Generic;
using SurviveI95.World;
using UnityEngine;

namespace SurviveI95.Sim
{
    public enum PursuitRole { Behind, Pit, Ahead, Beside, Strip, Block }

    /// <summary>One chase, from the moment it's fleeing to the end (8.7, 8.8).</summary>
    public class Pursuit
    {
        public Offense Why;
        public float Seconds, Miles, TopMph;
        /// <summary>Tries at a PIT, strips laid in front of you, roadblocks, and people you wrecked on the way.</summary>
        public int Units = 1, Pits, Strips, Roadblocks, Hurt;
        public bool Helicopter, Spiked, Caught, Over;
        public string Ended = "";
        /// <summary>What the police radio is saying, and when it said it (the sim's clock).</summary>
        public string Radio = ""; public float RadioAt = -99f;
        internal float NextUnit, NextPit, NextStrip, NextBlock, NextRadio, CallHeli, Danger, PitSettled; internal bool Judged;
        /// <summary>The troopers have dropped back with their lights off: the helicopter has you.</summary>
        public bool Dropped;
        internal int HurtBefore;

        /// <summary>What it's charged as: s. 316.1935, a third-degree felony with the lights behind you, second-degree at high speed.</summary>
        public string Charge => Hurt > 0 ? "Fleeing the police and wrecking others" : TopMph >= 90f ? "Fleeing the police at high speed" : "Fleeing the police";
        /// <summary>One line for the arrival card.</summary>
        public string Line => System.FormattableString.Invariant($"{(int)Seconds / 60}:{(int)Seconds % 60:00}  ·  top {TopMph:0} mph") + (Units > 1 ? $"  ·  {Units} troopers" : "") + (Helicopter ? "  ·  a helicopter" : "") + (Over && !Caught ? "  ·  got away, and wanted" : "");
    }

    /// <summary>A strip of hollow spikes on a cord (8.7), thrown across the road as you come and pulled back behind you.</summary>
    public class SpikeStrip { public float S, Lateral; public const float Width = 7.6f; public float Laid; public PoliceUnit Unit; internal bool Thrown, Passed; internal float PassedAt; }

    /// <summary>The police helicopter (8.7b), in road coordinates. Sight: 1 has you, 0 lost you.</summary>
    public class PoliceHelicopter
    {
        public float S, Lateral, Height = 150f, PrevS, PrevLateral, Sight = 1f, OnStation, Angle; public bool Here, Leaving, Covered;
    }

    /// <summary>
    /// The chase (8.7 to 8.8). It follows the Florida Highway Patrol's own policy 17.05 where that can be read: one car and two
    /// backups, no more, unless a supervisor says so; the PIT maneuver on cars but not on trucks, pickups or a car on flat tires,
    /// and away from bridges and ramps; spike strips but never for motorcycles; boxing in is allowed; a full roadblock is the last
    /// resort; motorcycles aren't chased unless for a violent felony; and it's called off when the danger outweighs the arrest.
    /// Troopers used PIT 100 times in 2023 and 286 in 2024, after the rules were loosened, and chase deaths went from 5 to 15.
    /// With a helicopter overhead the cars drop back with their lights off, as Miami-Dade's did (NIJ study, 1998: 39 of 43
    /// chases with a helicopter ended in an arrest). Times and distances are judgment, shortened to fit a game.
    /// </summary>
    public partial class TrafficSim
    {
        /// <summary>The chase going on, or the last one.</summary>
        public Pursuit Chase { get; private set; }
        public PoliceHelicopter Heli { get; private set; }
        public readonly List<SpikeStrip> SpikeStrips = new List<SpikeStrip>();
        public Action<Pursuit> ChaseOver;
        /// <summary>How the radio describes you: "white sedan, Florida tag". Set by the game.</summary>
        public string PlayerLooks = "dark sedan";
        /// <summary>For tests: no helicopter, strips, PIT or backup unless it's in here.</summary>
        public bool ChaseHelicopter = true, ChaseStrips = true, ChasePit = true, ChaseBackup = true;
        /// <summary>Where a roadblock stands, or NaN.</summary>
        public float RoadblockS { get; private set; } = float.NaN;
        /// <summary>The express lane left open too, or -1 where there are none.</summary>
        public int RoadblockOpen { get; private set; } = -1;
        public bool HeliTracks => Heli != null && Heli.Here && !Heli.Leaving && Heli.Sight > 0f;

        const float PitOverlap = 1.3f, BoxGap = 9f, HeliSpeed = 72f, HeliFuel = 240f, DropBack = 230f, StripReach = 12.1f, PitTurn = 7f;
        const float SupervisorAt = 300f; // the policy: past five minutes, the district commander is on the phone

        static bool Chasing(PoliceUnit u) => u.AfterPlayer && u.State == PoliceState.Chase && u.Role != PursuitRole.Strip && u.Role != PursuitRole.Block;
        static bool PlayerChaser(TrafficCar c) => c.Police != null && Chasing(c.Police);
        static bool Pushing(TrafficCar c) => c.Police != null && c.Police.Pushing > 0f;

        void Radio(string line, float quiet = 0f)
        {
            if (Chase == null || clock - Chase.RadioAt < quiet) return;
            Chase.Radio = line; Chase.RadioAt = clock;
        }

        /// <summary>Where you are, the way they'd say it.</summary>
        string Whereabouts()
        {
            string near = ""; float best = 2500f;
            foreach (var e in path.File.exits) { float d = e.s - player.S; if (d > -200f && d < best) { best = d; near = e.name != null && e.name.Contains("Express") ? "" : (e.name ?? "").Split(';')[0]; } }
            return "northbound I-95" + (string.IsNullOrEmpty(near) ? "" : " near " + near);
        }

        void BeginChase()
        {
            Chase = new Pursuit { Why = StopUnit.Clocked, NextUnit = 14f, NextPit = 10f, NextStrip = 38f, NextBlock = 0f, CallHeli = 70f, HurtBefore = CrashesWithPlayer };
            Heli = null; ClearStrips(); StopUnit.Role = PursuitRole.Behind;
            Radio($"\"{PlayerLooks}, failing to stop, {Whereabouts()}.\"");
            Chase.NextRadio = 14f;
        }

        void EndChase(string how, bool caught)
        {
            var p = Chase; if (p == null || p.Over) return;
            p.Over = true; p.Caught = caught; p.Ended = how; p.Hurt = HurtSoFar(p);
            foreach (var u in Police) if (u.AfterPlayer && u != StopUnit) BackOnPatrol(u);
            if (Heli != null) Heli.Leaving = true;
            ClearStrips(); LiftRoadblock();
            ChaseOver?.Invoke(p);
        }

        void ClearStrips() => SpikeStrips.Clear();
        int HurtSoFar(Pursuit p) { int n = 0; foreach (var c in Cars) if (c.Wrecked && c.Cause == CrashCause.Player && c.Police == null) n++; return Mathf.Max(p.Hurt, n); }

        // ---------------------------------------------------------------- one step of it

        void StepPursuit(float dt, DriveSim car)
        {
            var p = Chase; bool onRoad = player.Present && car.Current == null;
            float v = Mathf.Max(onRoad ? player.SpeedS : 0f, Mathf.Abs(car.Speed));
            p.Seconds += dt; p.Miles += v * dt / 1609.34f; p.TopMph = Mathf.Max(p.TopMph, Mph(v));
            if (tick % 30 == 0) p.Hurt = HurtSoFar(p);

            // Who's still after you, nearest first; the nearest one is the one who'd make the arrest.
            chasers.Clear(); float nearest = float.PositiveInfinity; PoliceUnit first = null;
            foreach (var u in Police)
            {
                if (!Chasing(u)) continue;
                chasers.Add(u); float d = Mathf.Abs(player.S - u.Car.S);
                if (onRoad && d < nearest) { nearest = d; first = u; }
            }
            if (first != null) StopUnit = first;
            bool tracked = HeliTracks;

            // Off the highway they can't cross over to follow (traffic only drives the main road). Only the helicopter can.
            if (!onRoad)
            {
                lostFor += dt; StepHelicopter(car, v, dt); foreach (var u in chasers) { u.Car.Desired = Mathf.Min(u.Car.Desired, 22f); u.Pushing = 0f; }
                if (!tracked && lostFor > 6f) { Escaped("You took the exit and the troopers went past."); return; }
                stoppedFor = tracked && v < 1f ? stoppedFor + dt : 0f;
                if (stoppedFor > 9f) Catch("The helicopter had you the whole time. Troopers walk up from every side.");
                return;
            }
            if (chasers.Count == 0 && !tracked) { Escaped("You lost the troopers."); return; }
            // Stopped where they can't drive up, say behind the jam you caused: they leave the cars and run, about 4 m/s.
            bool walk = v < 1f && nearest < 300f;
            onFootFor = walk ? onFootFor + dt : 0f;
            if (onFootFor > 5f + nearest / 4f) { Catch("The troopers left their cars in the jam and came up on foot."); return; }
            lostFor = nearest > LoseThemAt && !tracked && !walk ? lostFor + dt : 0f;
            if (lostFor > LoseThemFor) { Escaped("You lost the troopers."); return; }

            // Stopped, with one of them there: that's that.
            stoppedFor = v < 1f && nearest < 45f ? stoppedFor + dt : 0f;
            if (stoppedFor > 2.5f) { Catch(null); return; }
            // Or boxed in at a crawl, leaning on the one in front.
            bool held = false; if (v < 4f) foreach (var u in chasers) if (u.Role == PursuitRole.Ahead && u.Car.Lane == PlayerLane && u.Car.S > player.S && u.Car.S - player.S < 9f) held = true;
            boxedFor = held ? boxedFor + dt : 0f;
            if (boxedFor > 4f) { Catch("Boxed in. There's nowhere left to go."); return; }

            // The rules say when to let it go.
            if (car.IsBike && p.Hurt == 0 && p.Seconds > 12f && !(p.Why != null && p.Why.Kind == OffenseKind.Theft)) { Escaped("They backed off: Florida troopers don't chase motorcycles over a traffic stop."); return; }
            if (!p.Judged && !tracked && p.Hurt == 0)
            {
                int around = 0; foreach (var c in Cars) if (c.Police == null && Mathf.Abs(c.S - player.S) < 200f) around++;
                if (v > MphToMs(path.LimitMph(player.S) + 45f) && around > 12) p.Danger += dt;
                if (p.Danger > 40f) { p.Judged = true; if (policeRng.NextDouble() < .35) { Escaped("They called it off: too dangerous for everyone else."); return; } }
            }

            Reinforce(p, v);
            Assign(p, car, v, dt);
            StepStrips(p, car, v, dt);
            StepRoadblock(p, v);
            StepHelicopter(car, v, dt);
            if (p.Seconds > p.NextRadio)
            {
                p.NextRadio = p.Seconds + PR(16f, 26f);
                Radio(System.FormattableString.Invariant($"\"{PlayerLooks}, {Whereabouts()}, {Mathf.Round(Mph(v) / 5f) * 5f:0} miles an hour.\""), 6f);
            }
        }
        float boxedFor, onFootFor; readonly List<PoliceUnit> chasers = new List<PoliceUnit>();

        /// <summary>It's over: you stopped, or you couldn't go on.</summary>
        void Catch(string how)
        {
            if (how != null) Notice?.Invoke(how);
            var p = Chase; EndChase("caught", true);
            if (StopUnit != null) { StopUnit.Siren = false; StopUnit.Lights = true; StopUnit.Pushing = 0f; }
            Knock(true); if (Talk.Result != null) { Talk.Result.Why = p.Charge; Talk.Result.For = p.Why ?? Talk.Result.For; }
            Finish();
        }

        /// <summary>Two backups at most. Somebody already near joins first; the rest come up from behind.</summary>
        void Reinforce(Pursuit p, float v)
        {
            if (!ChaseBackup || p.Seconds < p.NextUnit || chasers.Count >= 3 || p.Units >= 6 || p.Dropped) return;
            p.NextUnit = p.Seconds + PR(14f, 24f);
            PoliceUnit u = null;
            foreach (var o in Police) if (!o.AfterPlayer && o.Role == PursuitRole.Behind && o.State != PoliceState.Stopped && o.Car.S > player.S - 500f && o.Car.S < player.S + 260f) { u = o; break; }
            for (float back = 120f; u == null && back < 430f; back += 30f)
            {
                int had = Police.Count; BringTrooper(PoliceState.Patrol, player.S - back);
                if (Police.Count > had) u = Police[Police.Count - 1];
            }
            if (u == null) { p.NextUnit = p.Seconds + 4f; return; }
            Join(u, v); p.Units++;
            Radio(p.Units == 2 ? "\"I'm with you. Coming up behind.\"" : "\"Third unit, joining.\"");
        }

        void Join(PoliceUnit u, float v)
        {
            u.State = PoliceState.Chase; u.AfterPlayer = true; u.Target = null; u.Parked = false; u.Across = 0f; u.Lights = u.Siren = true; u.Since = clock; u.Role = PursuitRole.Behind;
            if (u.Car.Speed < 15f) return; // off the shoulder first
            // Already moving fast when they come into it, but never faster than they could brake for whoever is in front.
            int i = Cars.IndexOf(u.Car); float safe = TopChase;
            if (i >= 0) { SortedScan(u.Car, u.Car.Lane, out float gap, out float lead); if (gap < 220f) safe = Mathf.Sqrt(lead * lead + 2f * 3f * Mathf.Max(0f, gap - 25f)); }
            u.Car.Speed = Mathf.Max(u.Car.Speed, Mathf.Min(v + 9f, safe, TopChase));
        }

        /// <summary>The room ahead in a lane. Doesn't rely on the list being in order, as it isn't right after somebody new joins.</summary>
        void SortedScan(TrafficCar me, int lane, out float gap, out float speed)
        {
            gap = float.PositiveInfinity; speed = 0f; float lat = LaneCenter(me.S, lane);
            foreach (var o in Cars)
            {
                if (o == me || o.S <= me.S || o.S - me.S > 230f || Mathf.Abs(o.Lateral - lat) > (Span(o) + me.Width) / 2f + .35f) continue;
                float g = o.S - me.S - (Extent(o) + me.Length) / 2f; if (g < gap) { gap = g; speed = o.Speed; }
            }
        }

        /// <summary>For tests: a trooper behind you, and you're already running.</summary>
        public string FleeNow()
        {
            if (Stop == StopPhase.Fleeing) return ChaseSpread();
            string got = Stop == StopPhase.None ? PullPlayerOver() : "";
            if (StopUnit == null) return got;
            Flee(); return got + " | " + ChaseSpread();
        }

        // ---------------------------------------------------------------- driving

        /// <summary>Who does what. A car can be turned around with a PIT; anything big, or already on flat tires, gets boxed in.</summary>
        void Assign(Pursuit p, DriveSim car, float v, float dt)
        {
            chasers.Sort((a, b) => Mathf.Abs(a.Car.S - player.S).CompareTo(Mathf.Abs(b.Car.S - player.S)));
            // The helicopter has you: they hang back, dark, so you slow down by yourself.
            bool drop = HeliTracks && Heli.OnStation > 8f && Mph(v) > 80f && p.Hurt < 2;
            if (drop && !p.Dropped) Radio("\"Air has the car. Ground units, back it down.\"");
            if (!drop && p.Dropped && (Mph(v) < 65f || !HeliTracks)) { p.Dropped = false; Radio("\"Slowing down. Move in.\""); }
            p.Dropped = drop || p.Dropped;
            bool pit = !p.Dropped && ChasePit && PitFits(car) && p.Seconds > p.NextPit && Mph(v) < PitSpeed(p) && Mph(v) > 18f;
            bool box = !p.Dropped && chasers.Count >= 2 && !pit && Mph(v) < 100f && (!PitFits(car) || p.Pits >= 3);
            for (int k = 0; k < chasers.Count; k++)
            {
                var u = chasers[k]; u.Pushing -= dt;
                bool busy = u.Pushing > 0f;
                u.Role = pit && k == 0 || busy ? PursuitRole.Pit : box && k == 0 ? PursuitRole.Ahead : box && k == 2 ? PursuitRole.Beside : PursuitRole.Behind;
            }
            if (box)
            {
                // Whoever is already in front stays the one in front.
                PoliceUnit front = null; foreach (var u in chasers) if (front == null || u.Car.S > front.Car.S) front = u;
                if (front.Role != PursuitRole.Ahead) { chasers[0].Role = front.Role; front.Role = PursuitRole.Ahead; }
                // Of the other two, the one already in the next lane rides beside you.
                PoliceUnit b = null, t = null; foreach (var u in chasers) if (u != front) { if (b == null) b = u; else t = u; }
                if (t != null) { bool swap = b.Car.Lane == PlayerLane && t.Car.Lane != PlayerLane; (swap ? t : b).Role = PursuitRole.Beside; (swap ? b : t).Role = PursuitRole.Behind; }
            }
            if (!p.Dropped)
                foreach (var u in chasers)
                    foreach (var o in Cars)
                    {
                        float d = o.S - u.Car.S;
                        if (d > 0f && d < 130f && o.Police == null && !o.EyesDown && !o.PullingOver && !o.Wrecked && (o.Lane == u.Car.Lane || o.Lane == u.Car.AskedLane)) { o.SirenUntil = clock + 2f; o.Cooldown = Mathf.Min(o.Cooldown, .2f); }
                    }
            foreach (var u in chasers)
            {
                u.Lights = u.Siren = !p.Dropped;
                if (u.Role == PursuitRole.Pit) TryPit(p, u, v, dt);
                else if (u.Role == PursuitRole.Ahead) BoxFront(u, v, dt);
                else if (u.Role == PursuitRole.Beside) RideBeside(u, v, dt);
                else Tail(u, v, p.Dropped ? DropBack : u == chasers[0] ? 11f : 26f, dt);
            }
        }

        static bool PitFits(DriveSim car) => !car.IsBike && car.Rig == null && car.Car.id != "pickup" && car.Car.mass < 2400f && car.Flat < .2f;
        /// <summary>The longer it goes, the faster they'll try it. The Justice Department's advice is 40 mph; troopers have done it past 100.</summary>
        static float PitSpeed(Pursuit p) => Mathf.Lerp(50f, 95f, p.Seconds / 90f) + 8f * p.Hurt;

        int PlayerLane => Mathf.Clamp(LaneAt(player.S, player.Lateral), 0, LaneCount(player.S) - 1);
        void Steady(PoliceUnit u, float dt) { var c = u.Car; c.HoldDesired = true; c.PullingOver = false; c.TestHeadway = .55f; if (c.ShoulderOffset > 0f || c.Offset > .4f) Rejoin(u, dt); else c.StayInLane = false; }
        void Take(TrafficCar c, int lane) { if (c.StayInLane) return; if (c.Lane != lane) { c.AskedLane = lane; c.Cooldown = Mathf.Min(c.Cooldown, .1f); } else { c.AskedLane = -1; c.StayInLane = true; } }

        /// <summary>Up behind you: the clearest lane while they're far back, yours once they're close.</summary>
        void Tail(PoliceUnit u, float v, float keep, float dt, int lane = -1)
        {
            var c = u.Car; Steady(u, dt);
            float gap = player.Rear - c.S - c.Length / 2f;
            bool close = gap < 60f && keep < 60f;
            Take(c, lane >= 0 ? lane : close ? PlayerLane : ClearLane(u));
            if (gap < -8f) { c.Desired = Mathf.Max(0f, v - 9f); return; } // went past
            c.Desired = Mathf.Clamp(v + Mathf.Clamp((gap - keep) * .24f, -8f, 28f), v < 3f ? 0f : 5f, TopChase);
            // Right behind you, the following distance holds the gap, not the speed they'd like.
            if (close && gap > 0f && c.Lane == PlayerLane && v > 6f) { c.TestHeadway = keep < 15f ? .3f : .55f; c.Desired = Mathf.Min(v + 9f, TopChase); }
            if (v < 6f) c.Desired = Mathf.Min(c.Desired, Mathf.Sqrt(2f * 2.6f * Mathf.Max(0f, gap - 6f)) + v);
        }

        int ClearLane(PoliceUnit u)
        {
            var c = u.Car; if (clock < u.LaneUntil && u.LanePick < LaneCount(c.S)) return u.LanePick;
            int lanes = LaneCount(c.S), best = Mathf.Min(c.Lane, LaneCount(c.S) - 1); float top = float.NegativeInfinity;
            for (int k = 0; k < lanes; k++)
            {
                if (!float.IsInfinity(LaneEnd(c.S, k, 400f))) continue;
                SortedScan(c, k, out float gap, out float speed);
                float score = Mathf.Min(gap, 220f) + (float.IsInfinity(gap) ? 160f : speed * 4f) - Mathf.Abs(k - c.Lane) * 22f;
                if (score > top) { top = score; best = k; }
            }
            u.LanePick = best; u.LaneUntil = clock + 1f; return best;
        }

        /// <summary>A lane next to yours that's there for a while, on the side where the car already is if it can be.</summary>
        int LaneBeside(TrafficCar c)
        {
            int you = PlayerLane, lanes = LaneCount(player.S);
            int side = c.Lane > you ? 1 : c.Lane < you ? -1 : (you + 1 < lanes ? 1 : -1);
            for (int n = 0; n < 2; n++, side = -side)
            {
                int k = you + side;
                if (k >= 0 && k < lanes && float.IsInfinity(LaneEnd(player.S, k, 250f)) && Mathf.Abs(k - you) == 1) return k;
            }
            return -1;
        }

        /// <summary>Nowhere near a bridge, a ramp or road work, and nobody else close enough to be hit (the policy's own list).</summary>
        bool PitPlace()
        {
            float s = player.S;
            for (float t = s; t < s + 140f; t += 35f) if (path.IsBridge(t)) return false;
            foreach (var j in path.Junctions) if (s > j.divergeS - 160f && s < j.divergeS + 60f || s > j.mergeS - 160f && s < j.mergeS + 60f) return false;
            foreach (var z in path.WorkZones) if (s > z.Start - 300f && s < z.End) return false;
            foreach (var c in Cars) if (c.Police == null && c.S > s - 22f && c.S < s + 60f) return false;
            return true;
        }

        /// <summary>The PIT: front fender level with your back wheel, matched speed, then a steady push sideways.</summary>
        void TryPit(Pursuit p, PoliceUnit u, float v, float dt)
        {
            var c = u.Car;
            if (u.Pushing > 0f) { c.Desired = v; return; }
            Steady(u, dt);
            float level = player.Rear + PitOverlap - (c.S + c.Length / 2f); // how far still to come up
            int lane = LaneBeside(c);
            if (lane < 0 || level > 70f) { Tail(u, v, 11f, dt); return; }
            Take(c, lane);
            if (c.Lane == PlayerLane) { Tail(u, v, 11f, dt, lane); return; }
            c.Desired = Mathf.Clamp(v + Mathf.Clamp(level * .9f, -7f, 14f), 5f, TopChase);
            float across = player.Lateral - c.Lateral, apart = Mathf.Abs(across) - player.HalfWidth - c.Width / 2f;
            bool set = Mathf.Abs(level) < 1f && !c.Changing && c.Lane == lane && apart > 0f && apart < 2.6f && Mathf.Abs(c.Speed - v) < 2.5f;
            p.PitSettled = set ? p.PitSettled + dt : 0f;
            if (p.PitSettled < .35f || !PitPlace()) return;
            p.PitSettled = 0f; p.Pits++; p.NextPit = p.Seconds + PR(11f, 18f);
            u.Pushing = 1.5f; c.ShoveDir = Mathf.Sign(across); c.ShoveLeft = 1.1f;
            Radio("\"Going for the PIT.\"");
        }

        /// <summary>Past you, into your lane, and slower and slower.</summary>
        void BoxFront(PoliceUnit u, float v, float dt)
        {
            var c = u.Car; Steady(u, dt);
            float lead = c.S - c.Length / 2f - (player.S + player.HalfLength); // from your bumper to theirs
            bool inFront = c.Lane == PlayerLane && !c.Changing && lead > -1.5f; // once there they stay there, even if you lean on them
            if (lead < 5f && !inFront)
            {
                u.BoxSpeed = v; int lane = LaneBeside(c);
                if (lane < 0) { Tail(u, v, 14f, dt); return; }
                Take(c, lane); c.Desired = Mathf.Min(v + 11f, TopChase); return;
            }
            Take(c, PlayerLane);
            u.BoxSpeed = inFront && lead < 25f ? Mathf.Max(0f, Mathf.Min(u.BoxSpeed, v + 1f) - 1.7f * dt) : Mathf.Max(u.BoxSpeed, v);
            c.Desired = Mathf.Max(0f, u.BoxSpeed + Mathf.Clamp((BoxGap - lead) * .3f, -5f, 1f));
            if (u.BoxSpeed < 2f && lead < 25f) c.Desired = 0f;
        }

        void RideBeside(PoliceUnit u, float v, float dt)
        {
            var c = u.Car; Steady(u, dt);
            int lane = LaneBeside(c); if (lane < 0) { Tail(u, v, 26f, dt); return; }
            Take(c, lane);
            c.Desired = Mathf.Clamp(v + Mathf.Clamp((player.S - c.S) * .5f, -6f, 10f), 0f, TopChase);
        }

        // ---------------------------------------------------------------- spike strips

        void StepStrips(Pursuit p, DriveSim car, float v, float dt)
        {
            if (ChaseStrips && !car.IsBike && !car.Leaking && SpikeStrips.Count == 0 && p.Seconds > p.NextStrip && v > 12f && !p.Dropped)
            {
                p.NextStrip = p.Seconds + 5f; int had = Police.Count;
                BringTrooper(PoliceState.Hiding, player.S + Mathf.Clamp(v * 13f + 200f, 480f, 900f));
                if (Police.Count > had)
                {
                    var u = Police[Police.Count - 1]; float ahead = u.Car.S - player.S;
                    if (ahead < 300f || ahead > Ahead - 60f) { RemoveUnit(u); }
                    else
                    {
                        u.Role = PursuitRole.Strip; u.AfterPlayer = true; u.Lights = true; p.NextStrip = p.Seconds + PR(55f, 80f); p.Strips++;
                        SpikeStrips.Add(new SpikeStrip { S = u.Car.S - 9f, Unit = u, Lateral = path.HalfWidth(u.Car.S) });
                        Radio("\"Sticks are ready, right shoulder.\"");
                    }
                }
            }
            for (int k = SpikeStrips.Count - 1; k >= 0; k--)
            {
                var t = SpikeStrips[k]; float to = t.S - (player.S + player.HalfLength);
                if (!Police.Contains(t.Unit)) { SpikeStrips.RemoveAt(k); continue; }
                if (!t.Thrown && to < v * 2.7f && to > 5f)
                {
                    // Across the lane you're in, as far as they can throw it from the shoulder.
                    float edge = path.HalfWidth(t.S) + .5f, half = SpikeStrip.Width / 2f;
                    t.Lateral = Mathf.Clamp(player.Lateral, edge - StripReach + half, edge - half);
                    bool clear = true; // never in front of somebody else
                    foreach (var c in Cars) if (!(c.Police != null && c.Police.Parked) && c.S - c.Length / 2f < t.S && c.S > player.S && Mathf.Abs(c.Lateral - t.Lateral) < half + c.Width / 2f + .4f) { clear = false; break; }
                    if (clear) t.Thrown = true;
                }
                if (t.Thrown) t.Laid = Mathf.MoveTowards(t.Laid, t.Passed && clock - t.PassedAt > .3f ? 0f : 1f, dt / (t.Passed ? .4f : .7f));
                if (!t.Passed && to <= 0f)
                {
                    t.Passed = true; t.PassedAt = clock;
                    if (t.Laid > .6f && car.Air < .15f && Mathf.Abs(player.Lateral - t.Lateral) < SpikeStrip.Width / 2f + player.HalfWidth - .25f)
                    { car.Puncture(); p.Spiked = true; Notice?.Invoke("Spikes. You have about 20 seconds of air left in the tires."); }
                    else if (t.Thrown) Notice?.Invoke("You missed the spikes.");
                }
                if (t.Passed && clock - t.PassedAt > 1.2f)
                {
                    SpikeStrips.RemoveAt(k);
                    if (chasers.Count < 3 && !p.Dropped) { Join(t.Unit, v); p.Units++; } else BackOnPatrol(t.Unit);
                }
            }
        }

        void RemoveUnit(PoliceUnit u) { Police.Remove(u); u.Car.Police = null; int i = Cars.IndexOf(u.Car); if (i >= 0) RemoveAt(i); }

        // ---------------------------------------------------------------- the roadblock

        /// <summary>The last resort: past five minutes, or people have been hurt. Cruisers across every lane but the right one (and one of the express lanes), lit up
        /// so everyone sees it in time.</summary>
        void StepRoadblock(Pursuit p, float v)
        {
            if (!float.IsNaN(RoadblockS)) { if (player.S > RoadblockS + 25f || player.S < RoadblockS - 1400f) LiftRoadblock(); return; }
            if (p.Seconds < p.NextBlock || p.Dropped || !(p.Seconds > SupervisorAt || p.Hurt >= 2 && p.Seconds > 60f)) return;
            p.NextBlock = p.Seconds + 1.5f;
            bool up = false; for (float d = Mathf.Clamp(v * 20f, 760f, 1080f); d < 1500f && !up; d += 60f) up = PlaceRoadblock(player.S + d); // the first place with room
            if (up) { p.Roadblocks++; p.NextBlock = p.Seconds + 120f; Radio("\"Roadblock's up. Only the right lane is open.\""); }
        }

        public bool PlaceRoadblock(float s)
        {
            policeRng ??= new System.Random(rngSeed * 6700417 + 5);
            var def = pool.Find(x => x.id == "suv"); int lanes = LaneCount(s);
            // By 95 Express the poles split the road in two, so each side keeps its right lane.
            int open = RunAt(s) != null ? FirstExpressLane(s) : -1;
            if (def == null || lanes < 3 || open >= 0 && (open < 2 || RunAt(s - 400f) == null || RunAt(s + 60f) == null) || !OpenShoulder(s) || !path.HasBarrier(s) && path.IsBridge(s)) return false;
            // They hold traffic back to set it up. This far off (over 650 m) it's too small to see, so the cars that would be in the gap just go.
            bool unseen = !player.Present || s - player.S > 750f;
            bool InGap(TrafficCar o) => o.S > s - 110f && o.S < s + 12f && o.Lateral < LaneCenter(s, 0) - 1.2f && (open < 0 || Mathf.Abs(o.Lateral - LaneCenter(s, open)) > 1.2f);
            foreach (var o in Cars) if (InGap(o) && (!unseen || o.Regular != null || o.Police != null || o.Wrecked)) return false;
            for (int i = Cars.Count - 1; i >= 0; i--) if (InGap(Cars[i])) RemoveAt(i);
            for (int k = 1; k < lanes; k++)
            {
                if (k == open) continue;
                bool tight = k < open; // open lanes on both sides: these stand straighter
                var c = Create(def, DriverKind.Normal, s + k % 2 * 2.5f, k, 0f, FindProfile("everyday"));
                c.Traits = new DriverTraits { Attention = .95f, Aggression = .45f, LaneDiscipline = .9f }; c.Skill = .97f; c.Temper = 0; c.PhoneShare = 0f; c.NoLights = false; c.SpeedHabit = 2f; c.Signals = true; c.Regular = null;
                var u = new PoliceUnit { Car = c, State = PoliceState.Stopped, Since = clock, AfterPlayer = true, Lights = true, Parked = true, Role = PursuitRole.Block, Across = (tight ? .25f : .55f) * (k % 2 == 0 ? 1f : -1f) };
                c.Police = u; c.Lateral = c.PrevLateral = c.Lateral - (tight ? 0f : 1f); // aside, so the open lanes really are open
                c.Yaw = c.PrevYaw = u.Across; c.Speed = 0f; Police.Add(u);
            }
            RoadblockS = s; RoadblockOpen = open; return true;
        }

        void LiftRoadblock()
        {
            RoadblockS = float.NaN; RoadblockOpen = -1;
            foreach (var u in Police) if (u.Role == PursuitRole.Block) { BackOnPatrol(u); u.Car.Yaw = 0f; }
        }

        /// <summary>To everyone else a blocked lane is a lane that ends.</summary>
        float BlockLaneEnd(float s, int lane, float distance) => !float.IsNaN(RoadblockS) && lane > 0 && lane != RoadblockOpen && s < RoadblockS && RoadblockS - s < distance + 30f ? RoadblockS - 30f : float.PositiveInfinity;

        // ---------------------------------------------------------------- the helicopter

        /// <summary>For tests: it's called now, and gets here at once if here.</summary>
        public string BringHelicopter(bool here = false)
        {
            if (Chase == null || Chase.Over) return "no chase";
            Chase.CallHeli = 0f; Heli ??= new PoliceHelicopter { S = player.S - (here ? 250f : 2400f), Lateral = 260f }; Heli.PrevS = Heli.S; Heli.PrevLateral = Heli.Lateral;
            return "the helicopter is coming";
        }

        void StepHelicopter(DriveSim car, float v, float dt)
        {
            var p = Chase;
            if (Heli == null)
            {
                // Sooner for somebody very fast, and for a wrecked car that keeps going.
                if (Mph(v) > 110f || car.Damage > .4f || p.Hurt > 0) p.CallHeli -= dt * 1.5f;
                if (!ChaseHelicopter || p.Helicopter || p.Seconds < p.CallHeli) return;
                BringHelicopter(); Radio("\"Air unit's up. Two minutes out.\"");
            }
            var h = Heli; FlyHelicopter(dt, v);
            if (h.Leaving) return;
            if (!h.Here)
            {
                if (Mathf.Abs(h.S - lastAnchor) > 260f) return;
                h.Here = true; p.Helicopter = true; h.Sight = 1f; Notice?.Invoke("A helicopter. It can follow you anywhere it can see you.");
            }
            h.OnStation += dt;
            // It loses you two ways: stopped under a bridge, or as one more car in the flow, with nobody behind you to point you out.
            float near = float.PositiveInfinity; foreach (var u in Police) if (Chasing(u)) near = Mathf.Min(near, Mathf.Abs(u.Car.S - player.S));
            bool onRoad = player.Present && car.Current == null, under = false, blend = false;
            if (onRoad)
            {
                if (path.File.overpasses != null && v < 4f) foreach (var o in path.File.overpasses) if (Mathf.Abs(o.s - player.S) < 11f) { under = true; break; }
                if (near > 150f && Mph(v) < path.LimitMph(player.S) + 8f)
                {
                    int n = 0; float sum = 0f; foreach (var c in Cars) if (c.Police == null && !c.Wrecked && Mathf.Abs(c.S - player.S) < 80f) { n++; sum += c.Speed; }
                    blend = n >= 4 && Mathf.Abs(sum / n - v) < 5f;
                }
            }
            h.Covered = under || blend;
            h.Sight = Mathf.Clamp01(h.Sight + (under ? -dt / 9f : blend ? -dt / 28f : dt / 5f));
            if (h.Sight <= 0f)
            {
                h.Leaving = true; Radio("\"Air's lost sight.\"");
                if (near > 120f || !Chase.Dropped && under && near > 60f) Escaped(under ? "It circled twice and moved on. They lost you under the bridge." : "One more car in traffic. The helicopter lost you.");
            }
            else if (h.OnStation > HeliFuel) { h.Leaving = true; Notice?.Invoke("The helicopter turns back for fuel."); }
        }

        /// <summary>Straight to you, then a wide slow circle; away again when it's done.</summary>
        void FlyHelicopter(float dt, float v)
        {
            var h = Heli; h.PrevS = h.S; h.PrevLateral = h.Lateral; h.Angle += dt * .22f;
            float s = h.Leaving ? h.S - 900f : lastAnchor + v * 1.5f + Mathf.Cos(h.Angle) * 120f, l = h.Leaving ? 700f : Mathf.Sin(h.Angle) * 130f;
            float ds = s - h.S, dl = l - h.Lateral, far = Mathf.Sqrt(ds * ds + dl * dl), go = Mathf.Min(1f, Mathf.Min(HeliSpeed, far * .8f) * dt / Mathf.Max(.01f, far));
            h.S += ds * go; h.Lateral += dl * go;
            if (h.Leaving && Mathf.Abs(h.S - lastAnchor) > 2500f) Heli = null;
        }

        public string ChaseSpread()
        {
            var p = Chase; if (p == null) return "no chase yet";
            var sb = new System.Text.StringBuilder(System.FormattableString.Invariant($"chase {(p.Over ? "over (" + p.Ended + ")" : "on")} {p.Line} | pits={p.Pits} strips={p.Strips} spiked={p.Spiked} blocks={p.Roadblocks} hurt={p.Hurt} dropped={p.Dropped} radio={p.Radio}"));
            if (Heli != null) sb.Append(System.FormattableString.Invariant($" | heli d={Heli.S - lastAnchor:F0} here={Heli.Here} sight={Heli.Sight:F2} covered={Heli.Covered} station={Heli.OnStation:F0} leaving={Heli.Leaving}"));
            foreach (var t in SpikeStrips) sb.Append(System.FormattableString.Invariant($" | strip d={t.S - lastAnchor:F0} laid={t.Laid:F1} lat={t.Lateral:F1}"));
            foreach (var u in Police) if (u.AfterPlayer) sb.Append(System.FormattableString.Invariant($" | {u.Role} #{u.Car.Id} d={u.Car.S - lastAnchor:F1} {Mph(u.Car.Speed):F0} mph lane {u.Car.Lane} push={u.Pushing:F1}"));
            return sb.ToString();
        }
    }
}
