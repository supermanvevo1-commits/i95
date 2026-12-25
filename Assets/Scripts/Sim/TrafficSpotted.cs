using System.Collections.Generic;
using SurviveI95.World;
using UnityEngine;

namespace SurviveI95.Sim
{
    /// <summary>How the police came to know about you.</summary>
    public enum Tip { None, Caller, Plane, Reader }

    /// <summary>A highway patrol plane over a marked quarter mile (8.4), timing cars from one white line to the next.</summary>
    public class SpeedPlane
    {
        public float Section, Since, Until;
        internal float From = float.NaN; internal bool Judged;
        /// <summary>Left turns over the section at 1,000 ft, the lowest allowed over a city (14 CFR 91.119), and 100 mph. FHP usually flies
        /// about 2,000 ft up, but from the road that's only a speck. Offset from the section's middle: x across, y up, z along.</summary>
        public static Vector3 Offset(float age, out Vector3 going)
        {
            const float Radius = 400f, Speed = 45f, Up = 305f; float a = age * Speed / Radius;
            going = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a));
            return new Vector3(Mathf.Cos(a) * Radius, Up, Mathf.Sin(a) * Radius);
        }
    }

    /// <summary>A plate reader on a city street by an exit: which exit, how far along its road.</summary>
    public struct CityReader { public int Exit; public float S; }

    /// <summary>
    /// The other ways they find you (the rest of 8.2 and 8.4), besides a trooper watching the road:
    /// - Tucked in on the grass behind the end of a sound wall. The median has a wall down it, so there's no hiding there.
    /// - Plate readers. In August 2026 the state ordered fixed readers off its own roads, so on I-95 they're on the patrol cars
    ///   (FHP policy 17.25: an alarm, then the trooper checks the plate before moving). City streets still have theirs. They
    ///   only matter to a plate that's wanted.
    /// - A plane. FHP times cars between white lines a quarter mile apart and radios a description to a trooper down the road.
    /// - Other drivers calling *347. Not every call gets a car, and the trooper who comes wants to see it for themselves.
    /// - A speed camera by a school. Florida allows them nowhere else: over 10 above the school limit is $100 to the owner, no
    ///   points (s. 316.1896). Here it only works while the beacons flash.
    /// How often each happens is judgment, marked below.
    /// </summary>
    public partial class TrafficSim
    {
        public const float AirLength = 402.336f; // a quarter mile
        const float TuckedSees = 40f;            // the wall blocks their view of the road behind them, and yours of them
        const float LookFor = 25f, GiveUp = 200f, CallsForget = 300f;                      // judgment, seconds
        const float CallOver = 25f, CallLeast = .002f, CallMost = .04f;                    // judgment: odds that a driver you fly past calls
        const float PlaneRush = .3f, PlaneDay = .1f, PlaneSeen = 1600f;                    // judgment: odds that one is up, per marked stretch
        const float ReaderReach = 30f, ReaderShare = .6f, KnowsTheCar = .35f;              // judgment: lanes over; patrol cars with one; by eye alone

        public int CallsMade, TimesLookedAt;
        /// <summary>For tests: calls are counted but nobody comes.</summary>
        public bool CallsAnswered = true;
        /// <summary>A camera's bill, in dollars. It comes in the mail to the car's owner.</summary>
        public System.Action<int> CameraTicket;
        /// <summary>A trooper is on the way to find you, or already looking, because of this.</summary>
        public Tip LookingFrom { get; private set; }
        public SpeedPlane Plane { get; private set; }

        int callsOpen; float lastCall, lookAt, lookUntil, schoolBefore = -1f, readerBefore = -1f; Offense fromTheAir;
        readonly HashSet<float> airRolled = new HashSet<float>();

        void ClearSpotted()
        {
            foreach (var u in Police) u.Sent = false;
            CallsMade = TimesLookedAt = callsOpen = 0; LookingFrom = Tip.None; Plane = null; fromTheAir = null; airRolled.Clear();
        }

        // ---------------------------------------------------------------- places

        List<float> hidingPlaces;
        /// <summary>Just past the end of a sound wall, on the grass behind its line, where a car fits and can drive back out.</summary>
        public List<float> HidingPlaces
        {
            get
            {
                if (hidingPlaces != null) return hidingPlaces;
                hidingPlaces = new List<float>();
                for (float s = 600f; s < path.Length - 900f; s += 2f)
                    if (path.HasSoundWall(s - 2f) && !path.HasSoundWall(s) && OpenShoulder(s + 4f) && GrassIsClear(s + 4f)) hidingPlaces.Add(s + 4f);
                return hidingPlaces;
            }
        }
        /// <summary>How far the middle of a tucked-in car is from the lane edge: behind the wall's line.</summary>
        const float TuckedOut = RoutePath.SoundWallOffset + 1.6f;

        bool GrassIsClear(float s)
        {
            for (float t = s - 4f; t <= s + 60f; t += 2f) if (path.HasBarrier(t) || path.IsBridge(t) || path.VergeReach(t, 1) < 9f) return false;
            float hw = path.HalfWidth(s);
            foreach (var o in path.Obstacles)
                if (o.s + o.halfS > s - 3.5f && o.s - o.halfS < s + 45f && o.lat + o.halfLat > hw + 3.4f && o.lat - o.halfLat < hw + TuckedOut + 1.4f) return false;
            return true;
        }

        List<float> airSections;
        /// <summary>Where the marked quarter miles start: open road, well apart.</summary>
        public List<float> AirSections
        {
            get
            {
                if (airSections != null) return airSections;
                airSections = new List<float>();
                for (float s = 4000f; s < path.Length - 5000f; s += 50f)
                {
                    bool ok = airSections.Count == 0 || s - airSections[airSections.Count - 1] > 12000f;
                    for (float t = s - 200f; ok && t <= s + AirLength + 100f; t += 20f)
                        if (path.IsBridge(t) || path.LimitMph(t) != path.LimitMph(s) || Mathf.Abs(path.Curvature(t)) > .0006f) ok = false;
                    if (ok) foreach (var z in path.WorkZones) if (s < z.End + 800f && s + AirLength > z.Start - 1500f) { ok = false; break; }
                    if (ok) foreach (var o in path.File.overpasses) if (o.s > s - 60f && o.s < s + AirLength + 60f) { ok = false; break; }
                    if (ok) { bool room = false; for (float t = s + AirLength + 700f; t < s + AirLength + 1500f && !room; t += 40f) room = OpenShoulder(t); ok = room; }
                    if (ok) airSections.Add(s);
                }
                return airSections;
            }
        }

        List<CityReader> cityReaders;
        /// <summary>Every fourth exit's street has a plate reader (judgment).</summary>
        public List<CityReader> CityReaders
        {
            get
            {
                if (cityReaders != null) return cityReaders;
                cityReaders = new List<CityReader>();
                for (int i = 1; i < path.Junctions.Count; i += 4) cityReaders.Add(new CityReader { Exit = i, S = path.Junctions[i].road.Length * .5f });
                return cityReaders;
            }
        }

        /// <summary>The height of the ground under a car off the pavement, against the road beside it.</summary>
        public float GroundOff(float s, float lateral)
        {
            float d = lateral - path.PavedEdge(s, 1);
            return d <= 0f ? 0f : RoutePath.VergeY(d, path.SwaleAmount(s, 1), path.VergeReach(s, 1));
        }

        // ---------------------------------------------------------------- each step

        void StepSpotted(float dt, DriveSim car)
        {
            if (car == null) return;
            StepStreet(car);
            StepAir();
            if (tick % LawEvery == 0) DriversYouPass(dt * LawEvery);
            StepLooking();
        }

        // ---------------------------------------------------------------- other drivers

        void DriversYouPass(float dt)
        {
            if (PolicePerHour <= 0f || !player.Present || Stop != StopPhase.None) return;
            float over = Mph(player.SpeedS) - path.LimitMph(player.S); if (over < CallOver) return;
            float odds = Mathf.Lerp(CallLeast, CallMost, (over - CallOver) / 35f);
            foreach (var c in Cars)
            {
                float d = player.S - c.S; // only as you go by, close enough to scare them
                if (d < 0f || d > (player.SpeedS - c.Speed) * dt || Mathf.Abs(c.Lateral - player.Lateral) > 6f) continue;
                if (c.Police == null && !c.Wrecked && !c.EyesDown && policeRng.NextDouble() < odds) { CallIn(Describe(c.Def, c.Paint)); return; }
            }
        }

        /// <summary>You did something to this driver themselves. The worse it was, the likelier they are to call (judgment).</summary>
        void MayCall(TrafficCar c, Grievance why)
        {
            if (PolicePerHour <= 0f || c.Police != null || Stop != StopPhase.None) return;
            policeRng ??= new System.Random(rngSeed * 6700417 + 5);
            float odds = why == Grievance.Hit ? .5f : why == Grievance.BrakeCheck ? .12f : why == Grievance.CutOff ? .04f : why == Grievance.Tailgated ? .03f : 0f;
            if (policeRng.NextDouble() < odds) CallIn(Describe(c.Def, c.Paint));
        }

        /// <summary>A driver calls the highway patrol about you.</summary>
        public void CallIn(string who)
        {
            policeRng ??= new System.Random(rngSeed * 6700417 + 5);
            if (CallsMade > 0 && clock - lastCall < 5f && callsOpen > 1) return; // one scare, one call
            if (clock - lastCall > CallsForget) callsOpen = 0;
            CallsMade++; callsOpen++; lastCall = clock;
            Notice?.Invoke(callsOpen == 1 ? $"The {who} is on the phone with the highway patrol. It's about you." : "Another driver just called you in.");
            if (CallsAnswered && LookingFrom == Tip.None && (callsOpen >= 2 || policeRng.NextDouble() < .5)) Look(Tip.Caller, PR(60f, 150f));
        }

        void Look(Tip from, float after) { LookingFrom = from; lookAt = clock + after; lookUntil = lookAt + GiveUp; }

        /// <summary>Someone is sent to where you should be by now.</summary>
        void StepLooking()
        {
            if (LookingFrom == Tip.None || clock < lookAt) return;
            foreach (var u in Police) if (u.Sent) return;
            if (clock > lookUntil) { StopLooking(); return; }
            if (!Quiet || !player.Present || tick % 60 != 0) return;
            PoliceUnit it = null;
            foreach (var u in Police) if ((u.State == PoliceState.Hiding || u.State == PoliceState.Patrol) && Mathf.Abs(u.Car.S - player.S) < 1200f) it = u;
            if (it == null && Police.Count == 0)
            {
                // The plane's man is parked down the road. The rest come up from behind.
                if (LookingFrom == Tip.Plane) BringTrooper(PoliceState.Hiding, player.S + 750f);
                else for (float back = 90f; Police.Count == 0 && back < 420f; back += 15f) BringTrooper(PoliceState.Patrol, player.S - back);
                if (Police.Count > 0) it = Police[0];
            }
            if (it != null) { it.Sent = true; it.Since = clock; it.Watched = -1f; }
        }

        void StopLooking() { LookingFrom = Tip.None; callsOpen = 0; fromTheAir = null; }

        /// <summary>A trooper sent to find you. True while they're busy with that.</summary>
        bool SeekYou(PoliceUnit u, float dt)
        {
            if (!u.Sent) return false;
            if (clock - u.Since > GiveUp || LookingFrom == Tip.None || u.Watched < 0f && !player.Present && clock > lookUntil) { u.Sent = false; StopLooking(); BackOff(u); return false; }
            if (!player.Present || !Quiet) { if (u.State == PoliceState.Patrol) { u.Car.HoldDesired = false; if (!u.Parked) Rejoin(u, dt); } return true; }
            float d = player.S - u.Car.S;
            if (LookingFrom == Tip.Plane) { if (Mathf.Abs(d) < SeesAct) { var o = fromTheAir; StopLooking(); u.Sent = false; StartStop(u, o); } return true; }
            // Parked: they let you go by, then come out behind you.
            if (u.State == PoliceState.Hiding) { if (d < 25f) return true; u.State = PoliceState.Patrol; u.Parked = false; }
            Follow(u, player.S, player.HalfLength, player.SpeedS, player.Lateral, LaneAt(player.S, player.Lateral), false, dt);
            if (Mathf.Abs(d) > SeesAct) return true;
            if (u.Watched < 0f) { u.Watched = clock; TimesLookedAt++; }
            if (Wanted) { var o = Last(); o.From = LookingFrom; StopLooking(); u.Sent = false; StartStop(u, o); return true; }
            // They want to see it themselves. Three calls or more is reason enough to stop you and ask.
            Offense saw = null; foreach (var o in PlayerOffenses) if (!o.Cited && o.At > u.Watched && StopOdds(o) > .1f) saw = o;
            var now = Reading(player.S, Mph(player.SpeedS), 0); float watched = clock - u.Watched;
            if (saw == null && (watched > 4f && now.Over >= 10 || watched > 10f && callsOpen >= 3)) saw = now;
            if (saw != null) { saw.From = Tip.Caller; StopLooking(); u.Sent = false; StartStop(u, saw); return true; }
            if (watched > LookFor) { u.Sent = false; StopLooking(); BackOff(u); Notice?.Invoke("The trooper has seen enough. You drove fine."); return false; }
            return true;
        }

        void BackOff(PoliceUnit u) { if (u.State == PoliceState.Patrol) BackOnPatrol(u); }

        Offense Last() => stolen != null && !stolen.Cited ? stolen : PlayerOffenses.Count > 0 ? PlayerOffenses[PlayerOffenses.Count - 1] : Reading(player.S, Mph(player.SpeedS), 0);

        // ---------------------------------------------------------------- wanted plates

        /// <summary>For tests: your plate is on the list.</summary>
        public void MarkWanted() => Wanted = true;

        /// <summary>
        /// A trooper near a wanted car. A reader catches the plate as you pass, and they check it first (17.25); without one it
        /// takes a good look. One who's after a shoplifter's plate already knows it.
        /// </summary>
        bool KnowsYou(PoliceUnit u, float d)
        {
            if (!Wanted) { u.HitAt = 0f; return false; }
            if (stolen != null && !stolen.Cited) return Mathf.Abs(d) < SeesAct;
            if (u.HitAt > 0f && clock >= u.HitAt) { u.HitAt = 0f; var o = Last(); o.From = Tip.Reader; return true; }
            if (Mathf.Abs(d) > ReaderReach || u.HitAt > 0f) return false;
            if (u.Reader) { u.HitAt = clock + PR(5f, 9f); return false; }
            if (clock < u.NextGlance) return false;
            u.NextGlance = clock + 60f; return policeRng.NextDouble() < KnowsTheCar;
        }

        // ---------------------------------------------------------------- the plane

        /// <summary>The odds that a plane is up over a marked stretch: weekday rush mostly, some by day, never after dark.</summary>
        static float PlaneOdds(float minutes)
        {
            float h = Mathf.Repeat(minutes, 1440f) / 60f;
            return h < 7f || h > 18.5f ? 0f : h < 9.5f || h > 15f ? PlaneRush : PlaneDay;
        }

        public void LaunchPlane(float section) { policeRng ??= new System.Random(rngSeed * 6700417 + 5); airRolled.Add(section); Plane = new SpeedPlane { Section = section, Since = clock, Until = clock + 480f }; }

        void StepAir()
        {
            if (Plane == null)
            {
                if (PolicePerHour <= 0f || !player.Present || tick % 30 != 0) return;
                foreach (float a in AirSections) if (a - player.S > 0f && a - player.S < PlaneSeen && airRolled.Add(a) && policeRng.NextDouble() < PlaneOdds(DayMinutes)) { LaunchPlane(a); return; }
                return;
            }
            var p = Plane;
            if (clock > p.Until) { Plane = null; return; }
            float in_ = player.S - p.Section;
            if (!player.Present || p.Judged || in_ < 0f) { p.From = float.NaN; return; }
            if (float.IsNaN(p.From)) { if (in_ < 5f) p.From = clock - in_ / Mathf.Max(1f, player.SpeedS); else p.Judged = in_ > AirLength; return; }
            if (in_ < AirLength) return;
            // Two clicks of a stopwatch: the average over the quarter mile, whatever you did in between.
            p.Judged = true; float over = in_ - AirLength, mph = Mph(AirLength / Mathf.Max(1f, clock - p.From - over / Mathf.Max(1f, player.SpeedS)));
            var o = Reading(p.Section + AirLength * .5f, mph, 0);
            if (!Quiet || policeRng.NextDouble() >= StopOdds(o)) return;
            o.From = Tip.Plane; fromTheAir = o; Look(Tip.Plane, 0f);
        }

        // ---------------------------------------------------------------- city streets

        /// <summary>School beacons: around the morning bell, and the afternoon ones (elementary first, middle schools last).</summary>
        public static bool SchoolBeacons(float minutes) { float h = Mathf.Repeat(minutes, 1440f) / 60f; return h >= 7f && h < 9.5f || h >= 14f && h < 16.4f; }

        void StepStreet(DriveSim car)
        {
            foreach (var j in path.Junctions) if (j.road.School != null) j.road.School.Flashing = SchoolBeacons(DayMinutes);
            var road = car.Current; float was = schoolBefore, s = road != null && car.CurrentJunction != null && road == car.CurrentJunction.road ? car.S : -1f;
            schoolBefore = s; if (s < 0f || was < 0f || s <= was || s - was > 5f) return;
            var z = road.School;
            if (z != null && z.Flashing && was < z.Camera && s >= z.Camera && Mph(car.Speed) - z.LimitMph > z.Over)
            { CameraTicket?.Invoke(z.Dollars); Notice?.Invoke($"The school zone camera got you: {Mph(car.Speed):0} in a {z.LimitMph:0}. That's ${z.Dollars}, in the mail."); }
            if (!Wanted || LookingFrom != Tip.None) return;
            foreach (var r in CityReaders)
                if (path.Junctions[r.Exit].road == road && was < r.S && s >= r.S) { Look(Tip.Reader, PR(45f, 90f)); Notice?.Invoke("A camera on a pole just read your plate. The city still has those."); }
        }

        /// <summary>For tests: whether this driver has a trooper on their mind.</summary>
        public bool SawPolice(TrafficCar c) => clock - c.PoliceSeen < .5f;

        public string SpottedSpread() => System.FormattableString.Invariant($"calls={CallsMade} open={callsOpen} looking={LookingFrom}{(LookingFrom != Tip.None ? $" in {lookAt - clock:F0} s" : "")} watched={TimesLookedAt} plane={(Plane == null ? "none" : Plane.Section.ToString("F0"))} wanted={Wanted} beacons={SchoolBeacons(DayMinutes)} | hiding places {string.Join(" ", HidingPlaces.ConvertAll(x => x.ToString("F0")))} | air {string.Join(" ", AirSections.ConvertAll(x => x.ToString("F0")))} | street readers {string.Join(" ", CityReaders.ConvertAll(r => "exit " + r.Exit))}");
    }
}
