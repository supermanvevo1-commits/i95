using SurviveI95.World;
using UnityEngine;

namespace SurviveI95.Sim
{
    /// <summary>How the vehicle sits against a marked bay: meters still to go, meters off to the side, degrees out of line.</summary>
    public struct BayFit
    {
        /// <summary>For a door: the gap from the trailer's back to the dock (m). For a marked box: how far past (+) or short (-) of the middle.</summary>
        public float Gap;
        /// <summary>Off the bay's line, + to the truck's right (m), and the angle out of line (degrees, + turned right).</summary>
        public float Side, Angle;
        public bool Good, Stopped;
        /// <summary>How square and centered, 1 perfect to 0 just inside the marks.</summary>
        public float Neatness;
    }

    /// <summary>
    /// Yards and gas stations (10.5d): getting on and off a lot through its driveways, what's solid there, and backing up.
    /// A lot is its own straight road (RouteSite.Lot), so the car model runs on it unchanged. The tractor and the trailer are
    /// two boxes against the lot's boxes; a move that would push either into something solid doesn't happen. Also the load:
    /// liquid in a tank that keeps moving when the truck stops.
    /// </summary>
    public partial class DriveSim
    {
        /// <summary>The lot the car is on, or null.</summary>
        public RouteSite Site => Current?.Site;
        public bool InLot => Current != null && Current.Site != null;
        /// <summary>Distance along the highway, wherever the car is: on it, on an exit road or on a lot beside one.</summary>
        public float RouteS => Current == null ? S : CurrentJunction.divergeS + ExitS;
        /// <summary>Distance along the exit road, also from the lot beside it.</summary>
        public float ExitS => InLot ? Mathf.Clamp(Site.Row.at + S, 0f, CurrentJunction.road.Length) : S;

        /// <summary>Counts bumps against something solid on a lot, and what the last one was.</summary>
        public int LotHits; public string LotHitKind = "";
        /// <summary>The trailer has swung up against the cab: it can't fold any further. Pull forward.</summary>
        public bool TrailerPinned;

        /// <summary>A rig backs up at a walk: at most about 6 mph, and it doesn't leap there.</summary>
        const float RigReverseTop = 2.7f, RigReversePull = .7f, RigFold = 1.3f;
        bool Articulated => Rig != null && TrailerModel;

        // ---------------------------------------------------------------- on and off a lot

        /// <summary>From the exit road onto the lot through a driveway, and back. The car keeps its exact place and heading.</summary>
        void CheckLots()
        {
            if (Current == null) return;
            if (!InLot)
            {
                var site = CurrentJunction.site;
                if (site == null || Lateral < RouteSite.WallOut || !site.OpenAt(S)) return;
                MoveTo(site.Lot, Current.Point(S, Lateral), Rotate(Current.Tangent(S), Theta), site);
                return;
            }
            var here = Site;
            if (Lateral > -here.Half) return;
            var world = Current.Point(S, Lateral); here.ToExitRoad(world, out float rs, out float rlat);
            if (rlat > RouteSite.WallOut - 1f) return; // still on the driveway's apron
            var forward = Rotate(Current.Tangent(S), Theta);
            Current = CurrentJunction.road; S = rs; Lateral = rlat; Theta = HeadingFrom(Current.Tangent(rs), forward); RoadSwitches++;
        }

        /// <summary>The recovery key: the same place, straight, stopped and fixed. On an exit road or a lot it stays there instead of
        /// jumping to the highway.</summary>
        public void Recover(RoutePath main)
        {
            if (InLot) { PlaceOnLot(main, Site, null); return; }
            if (Current == null) { Reset(main, S); return; }
            var j = CurrentJunction; float at = Mathf.Clamp(S, RoutePath.ExitOpen + 5f, j.road.Length - RoutePath.ExitOpen - 5f);
            Reset(main, j.divergeS); Current = j.road; CurrentJunction = j; S = at; Lateral = 0f; RoadSwitches++;
        }

        /// <summary>A stop-gap repair (10.5d): takes off up to this much damage, never all of it.</summary>
        public void Patch(float upTo) { Damage = Mathf.Max(Mathf.Min(Damage, .08f), Damage - upTo); FrontCrush *= .5f; }

        void MoveTo(RoutePath lot, Vector3 world, Vector3 forward, RouteSite site)
        {
            site.ToLot(world, out float s, out float lat);
            Current = lot; S = s; Lateral = lat; Theta = HeadingFrom(lot.Tangent(s), forward); RoadSwitches++;
        }

        /// <summary>Sets the car down on a lot, stopped: at a door with its trailer's back to the dock, on a marked box, or (no
        /// bay) just inside the first driveway.</summary>
        public void PlaceOnLot(RoutePath main, RouteSite site, LotBay bay)
        {
            Reset(main, site.Exit.divergeS); CurrentJunction = site.Exit; Current = site.Lot; Gear = 'P';
            if (bay == null) { S = site.InTo - 6f; Lateral = -site.Half + 9f; Theta = 0f; RoadSwitches++; return; }
            Theta = bay.Heading; float ahead = 0f;
            bool door = bay.Kind == BayKind.Straight || bay.Kind == BayKind.Alley;
            // From the dock's face to the driving point: the trailer behind the hitch, and the hitch behind the point.
            if (door) ahead = .15f + (Articulated ? Rig.BodyLength - Car.trailerFront + HitchBehind : HalfLength + BodyBehind);
            else if (bay.Kind == BayKind.Pump) ahead = BodyBehind; // the tank fillers beside the pump, the trailer wherever it falls
            else if (Articulated) ahead = RigMiddleBehind;
            S = bay.S + ahead * Mathf.Cos(Theta); Lateral = bay.Lat + ahead * Mathf.Sin(Theta); RoadSwitches++;
        }

        /// <summary>From the driving point back to the middle of the whole rig (m).</summary>
        float RigMiddleBehind
        {
            get { float nose = HalfLength - BodyBehind, tail = Rig.BodyLength - Car.trailerFront + HitchBehind; return (tail - nose) / 2f; }
        }

        // ---------------------------------------------------------------- what's solid

        struct Body2 { public float S, Lat, Heading, HalfL, HalfW; }

        /// <summary>The tractor (or car) and the trailer as boxes in the lot's terms, whether the car is on the lot or on the exit road beside it.</summary>
        int LotBodies(RouteSite site, out Body2 a, out Body2 b)
        {
            a = new Body2 { S = S - BodyBehind * Mathf.Cos(Theta), Lat = Lateral - BodyBehind * Mathf.Sin(Theta), Heading = Theta, HalfL = HalfLength, HalfW = HalfWidth };
            b = default; int n = 1;
            if (TrailerBox(out float ts, out float tl, out float th, out float thl, out float thw)) { b = new Body2 { S = ts, Lat = tl, Heading = th, HalfL = thl, HalfW = thw }; n = 2; }
            if (!InLot)
            {
                // From the exit road: the same place and heading, seen from the lot. The road is all but straight over a truck's length.
                var road = Current; var t = road.Tangent(S); var at = road.Center(S); var r = road.Right(S);
                float turn = HeadingFrom(site.Lot.Tangent(10f), t);
                void Turn(ref Body2 x) { site.ToLot(at + t * (x.S - S) + r * x.Lat, out x.S, out x.Lat); x.Heading += turn; }
                Turn(ref a); if (n == 2) Turn(ref b);
            }
            return n;
        }

        /// <summary>How deep a box on the ground sits in a box on the lot (0 = clear).</summary>
        static float Overlap(in Body2 b, LotBox o)
        {
            if (o.Heading != 0f)
            {
                // A car standing at an angle: the same question, seen from square to it.
                float co = Mathf.Cos(o.Heading), si = Mathf.Sin(o.Heading), rs = b.S - o.S, rl = b.Lat - o.Lat; var q = b; q.S = rs * co + rl * si; q.Lat = -rs * si + rl * co; q.Heading = b.Heading - o.Heading;
                return Overlap(q, new LotBox { HalfS = o.HalfS, HalfLat = o.HalfLat });
            }
            float ds = b.S - o.S, dl = b.Lat - o.Lat, c = Mathf.Cos(b.Heading), s = Mathf.Sin(b.Heading), ac = Mathf.Abs(c), as_ = Mathf.Abs(s);
            float x = o.HalfS + b.HalfL * ac + b.HalfW * as_ - Mathf.Abs(ds); if (x <= 0f) return 0f;
            float y = o.HalfLat + b.HalfL * as_ + b.HalfW * ac - Mathf.Abs(dl); if (y <= 0f) return 0f;
            float along = b.HalfL + o.HalfS * ac + o.HalfLat * as_ - Mathf.Abs(ds * c + dl * s); if (along <= 0f) return 0f;
            float across = b.HalfW + o.HalfS * as_ + o.HalfLat * ac - Mathf.Abs(-ds * s + dl * c); if (across <= 0f) return 0f;
            return Mathf.Min(Mathf.Min(x, y), Mathf.Min(along, across));
        }

        float DeepestOnLot(RouteSite site, out string kind)
        {
            kind = ""; float deep = 0f; int n = LotBodies(site, out var a, out var b);
            foreach (var o in site.Boxes)
            {
                float d = Overlap(a, o); if (n == 2) d = Mathf.Max(d, Overlap(b, o));
                if (d > deep) { deep = d; kind = o.Kind; }
            }
            foreach (var o in site.Movers) { float d = Overlap(a, o); if (n == 2) d = Mathf.Max(d, Overlap(b, o)); if (d > deep) { deep = d; kind = o.Kind; } }
            return deep;
        }

        struct Pose2 { public float S, Lat, Theta, Fold; public RoutePath On; }
        Pose2 PoseNow() => new Pose2 { S = S, Lat = Lateral, Theta = Theta, Fold = Rig != null ? Rig.Angle : 0f, On = Current };

        /// <summary>
        /// Undoes this step's move if it pushed the car or its trailer further into something. Backing out the way you came
        /// always works. Touching the dock at a crawl is how docking ends; anything faster than a slow walk does damage.
        /// </summary>
        void StepLotSolids(Pose2 was)
        {
            TrailerPinned = false;
            if (Articulated && Mathf.Abs(Speed) < 4f && Mathf.Abs(Rig.Angle) > RigFold && Mathf.Abs(Rig.Angle) > Mathf.Abs(was.Fold)) { TrailerPinned = true; Undo(was); return; }
            var site = CurrentJunction?.site; if (site == null || was.On != Current || Current == null) return;
            float now = DeepestOnLot(site, out string kind); if (now < .02f) return;
            var pose = PoseNow(); Restore(was); float before = DeepestOnLot(site, out _); Restore(pose);
            if (now <= before + 1e-4f) return; // on the way out of it
            float v = Mathf.Abs(Speed);
            MaybeEject(v, Speed * Mathf.Cos(Theta), Speed * Mathf.Sin(Theta)); Undo(was);
            if (v < .35f) return;
            LotHits++; LotHitKind = kind; LastHitKind = kind;
            if (v > 1.2f) { HitWall = true; TakeDamage(Mathf.Clamp(.35f * Mathf.Pow(v / 9f, 2f) + .004f, 0f, .8f), v, 0f); if (v > 7f) stunned = .4f; }
        }

        void Restore(Pose2 p) { S = p.S; Lateral = p.Lat; Theta = p.Theta; if (Rig != null) Rig.Angle = p.Fold; }
        void Undo(Pose2 p) { if (p.On == Current) Restore(p); else if (Rig != null) Rig.Angle = p.Fold; Speed = SideSpeed = YawRate = 0f; if (Rig != null) Rig.YawRate = 0f; }

        // ---------------------------------------------------------------- someone on foot beside it (10.8)

        /// <summary>Is the car or its trailer where this box is? nearby: also from the exit road beside the lot.</summary>
        public bool InTheWay(RouteSite site, LotBox o, bool nearby = false)
        {
            if (Site != site && !(nearby && !InLot && Current != null && CurrentJunction == site.Exit)) return false; int n = LotBodies(site, out var a, out var b); return Overlap(a, o) > 0f || n == 2 && Overlap(b, o) > 0f;
        }
        /// <summary>Where you stand after getting out: 0 the driver's side, 1 the other side, 2 behind (a car) and 3 in front.</summary>
        public void DoorAt(int way, out float s, out float lat)
        {
            float c = Mathf.Cos(Theta), n = Mathf.Sin(Theta), side = way == 0 ? -1f : way == 1 ? 1f : 0f, along = way < 2 ? .15f * HalfLength : way == 2 ? -HalfLength - .5f : HalfLength + .5f;
            along -= BodyBehind; float across = side * (HalfWidth + .5f); s = S + along * c - across * n; lat = Lateral + along * n + across * c;
        }
        /// <summary>Meters from a point on the lot to the side of the car (not the trailer): how far you are from getting in.</summary>
        public float ToCar(float s, float lat)
        {
            float c = Mathf.Cos(Theta), n = Mathf.Sin(Theta), ds = s - S, dl = lat - Lateral, x = Mathf.Max(0f, Mathf.Abs(ds * c + dl * n + BodyBehind) - HalfLength), y = Mathf.Max(0f, Mathf.Abs(-ds * n + dl * c) - HalfWidth); return Mathf.Sqrt(x * x + y * y);
        }

        // ---------------------------------------------------------------- lining up

        /// <summary>How the vehicle sits against a bay on this lot. A door wants the trailer's back within half a meter of the
        /// dock, within 35 cm of its middle and 3 degrees of square: the dock plate has to reach and the door has to clear.</summary>
        public BayFit FitTo(LotBay bay)
        {
            var fit = new BayFit { Stopped = Mathf.Abs(Speed) < .15f }; if (!InLot) return fit;
            LotBodies(Site, out var a, out var b); bool rig = Articulated; if (!rig) b = a;
            float c = Mathf.Cos(bay.Heading), s = Mathf.Sin(bay.Heading);
            fit.Angle = Mathf.DeltaAngle(bay.Heading * Mathf.Rad2Deg, b.Heading * Mathf.Rad2Deg);
            if (bay.Kind == BayKind.Straight || bay.Kind == BayKind.Alley)
            {
                float rs = b.S - b.HalfL * Mathf.Cos(b.Heading) - bay.S, rl = b.Lat - b.HalfL * Mathf.Sin(b.Heading) - bay.Lat;
                fit.Gap = rs * c + rl * s; fit.Side = -rs * s + rl * c;
                fit.Good = fit.Gap < .5f && Mathf.Abs(fit.Side) < .35f && Mathf.Abs(fit.Angle) < 3f;
                fit.Neatness = Mathf.Clamp01(1f - Mathf.Max(Mathf.Abs(fit.Side) / .35f, Mathf.Abs(fit.Angle) / 3f));
                return fit;
            }
            // A marked box: the middle of the whole vehicle against the middle of the box.
            float back = rig ? RigMiddleBehind : BodyBehind;
            float ms = S - back * Mathf.Cos(Theta) - bay.S, ml = Lateral - back * Mathf.Sin(Theta) - bay.Lat;
            if (bay.Kind == BayKind.Pump) { ms = a.S - bay.S; ml = a.Lat - bay.Lat; fit.Angle = Mathf.DeltaAngle(bay.Heading * Mathf.Rad2Deg, a.Heading * Mathf.Rad2Deg); }
            fit.Gap = ms * c + ml * s; fit.Side = -ms * s + ml * c;
            float reach = bay.Kind == BayKind.Pump ? 2.4f : 2f, wide = bay.Kind == BayKind.Pump ? 1.1f : .9f;
            // A car can take a pump facing either way.
            float off = Mathf.Abs(fit.Angle); if (bay.Kind == BayKind.Pump && off > 90f) off = 180f - off;
            fit.Good = Mathf.Abs(fit.Gap) < reach && Mathf.Abs(fit.Side) < wide && off < (bay.Kind == BayKind.Pump ? 25f : 6f);
            fit.Neatness = Mathf.Clamp01(1f - Mathf.Max(Mathf.Abs(fit.Side) / wide, Mathf.Abs(fit.Gap) / reach));
            return fit;
        }

        // ---------------------------------------------------------------- a liquid load

        /// <summary>
        /// The share of the whole rig's mass that is liquid free to move (0 = none). A tank with room in it sloshes: the liquid
        /// lags behind a change of speed, then arrives. Fuel tanks are split by bulkheads, so it's a part of the load, not all.
        /// FMCSA found partial loads in 63% of cargo tank rollovers.
        /// </summary>
        public float LiquidShare;
        /// <summary>How hard the liquid is pushing against how the truck itself is moving (m/s²): + shoves it forward, or to the right.</summary>
        public float SurgeAhead => LiquidShare <= 0f ? 0f : LongAccel - liquidLong;
        public float SurgeSide => LiquidShare <= 0f ? 0f : -(LateralAccel - liquidSide);
        float liquidLong, liquidLongRate, liquidSide, liquidSideRate;
        /// <summary>Swings back and forth about every 2.2 s end to end and 1.7 s side to side, dying out over several swings.</summary>
        const float SurgeLongHz = .45f, SurgeSideHz = .6f, SurgeDamping = .12f;

        void ResetLoad() { liquidLong = liquidLongRate = liquidSide = liquidSideRate = 0f; TrailerPinned = false; }

        static void Swing(ref float x, ref float rate, float to, float hz, float dt)
        {
            float w = 2f * Mathf.PI * hz; rate += (w * w * (to - x) - 2f * SurgeDamping * w * rate) * dt; x += rate * dt;
        }

        /// <summary>The engine and brakes push the truck; the truck pushes the liquid, which answers late. before: the speed at
        /// the start of the step.</summary>
        void StepSurge(float before, float dt)
        {
            if (LiquidShare <= 0f) return;
            float rigid = (Speed - before) / dt; // what the pedals would do to a solid load
            float truck = (rigid - LiquidShare * liquidLong) / (1f - LiquidShare);
            if (Mathf.Abs(Speed) < .05f && Mathf.Abs(before) < .05f) truck = 0f; // held by the brakes
            else
            {
                float next = before + truck * dt;
                // The surge can hold a stopping truck back or nudge it on, but doesn't turn it around.
                Speed = before > 0f && next < 0f && rigid <= 0f ? 0f : next;
            }
            Swing(ref liquidLong, ref liquidLongRate, truck, SurgeLongHz, dt);
            Swing(ref liquidSide, ref liquidSideRate, LateralAccel, SurgeSideHz, dt);
        }

        /// <summary>The sideways pull that tips the rig, with the liquid's part arriving late and overshooting.</summary>
        float TippingPull(float ay)
        {
            if (LiquidShare <= 0f) return ay;
            return Mathf.Abs((1f - LiquidShare) * ay * (LateralAccel >= 0f ? 1f : -1f) + LiquidShare * liquidSide);
        }
    }
}
