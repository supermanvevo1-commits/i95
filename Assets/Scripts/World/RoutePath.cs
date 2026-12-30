using System;
using UnityEngine;

namespace SurviveI95.World
{
    [Serializable] public class RoutePoint { public float x, y, z, s, lanes, bridge; }
    [Serializable] public class RouteExit { public float s; public string @ref; public string name; }
    [Serializable] public class RouteOverpass { public float s; public string name; }
    [Serializable] public class RouteFile
    {
        public string id; public float length;
        public RoutePoint[] points; public RouteExit[] exits; public RouteOverpass[] overpasses;
    }

    public class RouteJunction { public float divergeS, mergeS; public RoutePath road; public RouteSite site; } // site: the yard or gas station off this exit, if any (10.5d)

    /// <summary>
    /// A school zone on an exit's street (8.4), with the one kind of speed camera Florida allows. 20 mph while the beacons flash.
    /// </summary>
    public class SchoolZone
    {
        public float From, To, Camera, LimitMph = 20f, Over = 10f; public int Dollars = 100;
        /// <summary>The yellow lights are going: the lower limit counts. Set by the traffic sim from the clock.</summary>
        public bool Flashing;
    }

    /// <summary>A stretch of 95 Express (6.4): the two left lanes, the gaps in the poles (from, to) and the toll gantries.</summary>
    public class ExpressRun
    {
        public float From, To;
        public readonly System.Collections.Generic.List<Vector2> Gaps = new System.Collections.Generic.List<Vector2>();
        public readonly System.Collections.Generic.List<float> Gantries = new System.Collections.Generic.List<float>();
        public bool InGap(float s) { foreach (var g in Gaps) if (s >= g.x && s <= g.y) return true; return false; }
    }

    /// <summary>
    /// A lane closed for road work (6.3), laid out as the MUTCD and FDOT's standard plans do for a freeway: warning signs
    /// from about 1,500 ft out, a flashing arrow board, a taper of drums L = W x S feet long (12 ft lane x 65 mph = 780 ft),
    /// drums every S feet in the taper and 2S along the closed lane, and the limit 10 mph lower through the zone.
    /// </summary>
    public class WorkZone
    {
        /// <summary>Where the taper begins, and where the lane opens again.</summary>
        public float Start, End;
        /// <summary>+1: the left lane is closed; -1: the right lane.</summary>
        public int Side;
        public const float Taper = 238f;
        public float TaperEnd => Start + Taper;
        public float LimitFrom => Start - 150f;
        public float LimitMph(float posted) => Mathf.Max(45f, posted - 10f);
        public int ClosedLane(int lanes) => Side > 0 ? lanes - 1 : 0;
        /// <summary>For the sim: which devices are already on the road.</summary>
        public int Placed;
    }
    [Serializable] public class RouteExitRow { public float divergeS, mergeS; public float[] xyz; }
    [Serializable] public class RouteExitFile { public RouteExitRow[] items; }
    [Serializable] public class RouteObstacle { public float s, lat, halfS, halfLat; public string kind; }
    [Serializable] public class RouteObstacleFile { public RouteObstacle[] items; }
    /// <summary>How far the open verge reaches from the paved edge, every `step` meters, before a street, water or ramp.</summary>
    [Serializable] public class RouteVergeFile { public float step; public float[] north, south; }
    /// <summary>A posted speed limit that holds from s until the next entry.</summary>
    [Serializable] public class RouteLimit { public float s, mph; }
    [Serializable] public class RouteLimitFile { public RouteLimit[] limits; }

    /// <summary>Smoothed centerline of one carriageway, built from real map data.</summary>
    public class RoutePath
    {
        public const float LaneWidth = 3.66f, Step = 5f;
        readonly Vector3[] pos;
        readonly float[] lanes, bridge;
        public RouteFile File { get; }
        /// <summary>Solid roadside objects, sorted by distance along the road.</summary>
        public RouteObstacle[] Obstacles { get; private set; } = new RouteObstacle[0];
        public float MaxObstacleHalfS { get; private set; }
        /// <summary>True for exit roads that branch off the highway.</summary>
        public bool IsRamp { get; }
        /// <summary>Set on a lot's own road: the yard or gas station it belongs to (10.5d).</summary>
        public RouteSite Site { get; set; }
        /// <summary>The school zone on this exit road, if there is one.</summary>
        public SchoolZone School { get; set; }
        /// <summary>The limit posted on an exit road right now: the school's while it flashes, otherwise none (0).</summary>
        public float StreetLimitMph(float s) => School != null && School.Flashing && s >= School.From && s <= School.To ? School.LimitMph : 0f;
        /// <summary>Places to pull into off this road's exits (10.5d).</summary>
        public System.Collections.Generic.List<RouteSite> Sites { get; } = new System.Collections.Generic.List<RouteSite>();
        /// <summary>Drivable exits leaving this road.</summary>
        public System.Collections.Generic.List<RouteJunction> Junctions { get; } = new System.Collections.Generic.List<RouteJunction>();
        public const float GateLength = 150f;
        /// <summary>Shape shared by the exit builder and the driving sim, so what you see is what you hit.</summary>
        public const float ExitSpan = 720f, ExitSwing = 260f, ExitReach = 36f, ExitEdge = 3f, ExitHalf = 2.745f, ExitWallGap = 1.5f, ExitOpen = 135f, ExitHold = 90f, ExitTaper = 80f;

        /// <summary>How far the exit lane's center sits outside the highway's lane edge, a given distance past the split.</summary>
        public static float ExitOffset(float d) => ExitEdge + (ExitReach - ExitEdge) * ExitBlend(d);

        /// <summary>0 while running beside the highway as a speed-change lane, 1 once fully away from it.</summary>
        public static float ExitBlend(float d) => Mathf.Min(Mathf.SmoothStep(0f, 1f, (d - ExitHold) / ExitSwing), Mathf.SmoothStep(0f, 1f, (ExitSpan - d - ExitHold) / ExitSwing));

        public bool InGate(float s)
        {
            foreach (var j in Junctions) if ((s > j.divergeS - 5f && s < j.divergeS + GateLength) || (s > j.mergeS - GateLength && s < j.mergeS + 40f)) return true;
            return false;
        }

        /// <summary>Builds a one-lane branch road from world points.</summary>
        public static RoutePath Branch(System.Collections.Generic.IList<Vector3> pts)
        {
            var file = new RouteFile { points = new RoutePoint[pts.Count], exits = new RouteExit[0], overpasses = new RouteOverpass[0] };
            float s = 0;
            for (int i = 0; i < pts.Count; i++)
            {
                if (i > 0) s += Vector3.Distance(pts[i], pts[i - 1]);
                file.points[i] = new RoutePoint { x = pts[i].x, y = pts[i].y, z = pts[i].z, s = s, lanes = 1.5f };
            }
            file.length = s;
            return new RoutePath(file, 1, 1, true); // already a smooth curve; more averaging would pull it off the pavement it joins
        }
        public float Length => (pos.Length - 1) * Step;

        /// <summary>Posted limits along the road, from real map data. Empty means the default applies.</summary>
        public RouteLimit[] Limits { get; private set; } = new RouteLimit[0];
        public const float DefaultLimitMph = 65f, RampLimitMph = 45f;

        /// <summary>The posted speed limit at this point, in mph. A work zone posts its own, lower one (6.3).</summary>
        public float LimitMph(float s)
        {
            if (IsRamp) return RampLimitMph;
            float mph = Limits.Length > 0 ? Limits[0].mph : DefaultLimitMph;
            foreach (var l in Limits) { if (l.s > s) break; mph = l.mph; }
            foreach (var z in WorkZones) if (s >= z.LimitFrom && s <= z.End) return Mathf.Min(mph, z.LimitMph(mph));
            return mph;
        }

        System.Collections.Generic.List<ExpressRun> express;
        /// <summary>Stretches where the two left lanes are 95 Express toll lanes (6.4).</summary>
        public System.Collections.Generic.List<ExpressRun> Express => express ??= FindExpress();

        /// <summary>
        /// 95 Express runs the length of I-95 from Miami into Palm Beach County: the two left lanes, behind a line of flexible
        /// poles, wherever the road has four lanes or more. Drivers get in and out only at gaps in the poles, a few miles apart;
        /// a toll gantry stands a little past each way in.
        /// </summary>
        System.Collections.Generic.List<ExpressRun> FindExpress()
        {
            var list = new System.Collections.Generic.List<ExpressRun>();
            if (IsRamp) return list;
            const float MinRun = 3000f, Gap = 500f, Between = 4500f;
            float from = -1f;
            for (float s = 0f; s <= Length; s += 20f)
            {
                bool four = s < Length - 20f && Mathf.FloorToInt(Lanes(s) + .2f) >= 4;
                if (four && from < 0f) from = s;
                if (four || from < 0f) continue;
                if (s - from >= MinRun)
                {
                    var run = new ExpressRun { From = from, To = s };
                    // A way in at the start, then a gap every few miles, and the run's last stretch open so everyone can get out.
                    for (float g = from; g < s - Gap - 600f; g += Between) run.Gaps.Add(new Vector2(g, g + Gap));
                    run.Gaps.Add(new Vector2(s - 450f, s));
                    foreach (var gap in run.Gaps) if (gap.y + 250f < s - 450f) run.Gantries.Add(gap.y + 250f);
                    list.Add(run);
                }
                from = -1f;
            }
            return list;
        }

        System.Collections.Generic.List<WorkZone> workZones;
        /// <summary>Lane closures for road work along this road, sorted by distance (6.3).</summary>
        public System.Collections.Generic.List<WorkZone> WorkZones => workZones ??= FindWorkZones();

        /// <summary>
        /// Long-term work zones like the ones on I-95 in South Florida: a stretch with one lane closed behind drums, on a part
        /// of the road with the same lane count and no exit close enough to tangle with the merge. About one every 18 km,
        /// alternating the left and the right lane. Placed from the road itself, so the same road always has the same zones.
        /// </summary>
        System.Collections.Generic.List<WorkZone> FindWorkZones()
        {
            var list = new System.Collections.Generic.List<WorkZone>();
            if (IsRamp) return list;
            const float Signs = 500f, Work = 1000f, Spacing = 12000f;
            float next = 8000f;
            for (float s = next; s < Length - 4000f; s += 50f)
            {
                if (s < next) continue;
                int lanesAt = Mathf.FloorToInt(Lanes(s) + .2f);
                if (lanesAt < 3) continue;
                // Alternate sides where the road allows; a right-lane closure needs a stretch clear of exits, which this
                // part of Miami seldom has, so it falls back to the left lane (where the long-term median work is anyway).
                int want = list.Count % 2 == 0 ? 1 : -1;
                int found = 0;
                foreach (int side in new[] { want, -want })
                {
                    float work = side > 0 ? Work : 800f;
                    float from = s - Signs, to = s + work + 200f;
                    bool ok = true;
                    for (float t = from; t <= to && ok; t += 20f) if (Mathf.FloorToInt(Lanes(t) + .2f) != lanesAt) ok = false;
                    // Exits leave and join on the right: a left-lane closure can run past them, a right-lane one can't. Every
                    // exit on the map counts, not only the drivable ones: its lane starts a few hundred meters before the gore.
                    if (side < 0) foreach (var j in Junctions) if (j.divergeS > from - 100f && j.divergeS < to + 50f || j.mergeS > from - 100f && j.mergeS < to + 50f) ok = false;
                    if (side < 0 && File.exits != null) foreach (var e in File.exits) if (e.s > from - 150f && e.s < to + 400f) ok = false;
                    if (!ok) continue;
                    list.Add(new WorkZone { Start = s, End = s + work, Side = side });
                    found = side;
                    break;
                }
                if (found == 0) continue;
                next = s + Spacing;
            }
            return list;
        }

        public RoutePath(RouteFile file, int xzRadius = 14, int yRadius = 50, bool isRamp = false)
        {
            File = file; IsRamp = isRamp;
            int n = Mathf.FloorToInt(file.points[file.points.Length - 1].s / Step) + 1;
            var raw = new Vector3[n];
            var rawLanes = new float[n];
            var rawBridge = new float[n];
            int k = 0;
            for (int i = 0; i < n; i++)
            {
                float s = i * Step;
                while (k < file.points.Length - 2 && file.points[k + 1].s < s) k++;
                var a = file.points[k]; var b = file.points[k + 1];
                float t = b.s > a.s ? Mathf.Clamp01((s - a.s) / (b.s - a.s)) : 0;
                raw[i] = Vector3.Lerp(new Vector3(a.x, a.y, a.z), new Vector3(b.x, b.y, b.z), t);
                rawLanes[i] = t < 0.5f ? a.lanes : b.lanes;
                rawBridge[i] = a.bridge > 0 && b.bridge > 0 ? 1 : 0;
            }
            // Short bridge records in the map belong to one continuous viaduct, so join them before adding height.
            for (int i = 0; i < n; i++)
            {
                bool deck = false;
                for (int j = Mathf.Max(0, i - 45); j <= Mathf.Min(n - 1, i + 45) && !deck; j++) deck = rawBridge[j] > 0.5f;
                if (deck) raw[i].y += DeckRise;
            }
            // Map vertices are coarse; average them so curves flow and terrain noise disappears.
            var xz = Average(Average(raw, xzRadius), xzRadius);
            var y = Average(Average(raw, yRadius), yRadius);
            pos = new Vector3[n];
            for (int i = 0; i < n; i++) pos[i] = new Vector3(xz[i].x, y[i].y, xz[i].z);
            lanes = Average(rawLanes, 30);
            bridge = rawBridge;
        }

        static Vector3[] Average(Vector3[] v, int r)
        {
            var o = new Vector3[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                int a = Mathf.Max(0, i - r), b = Mathf.Min(v.Length - 1, i + r), m = Mathf.Min(i - a, b - i);
                Vector3 sum = Vector3.zero;
                for (int j = i - m; j <= i + m; j++) sum += v[j];
                o[i] = sum / (2 * m + 1);
            }
            return o;
        }

        static float[] Average(float[] v, int r)
        {
            var o = new float[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                int a = Mathf.Max(0, i - r), b = Mathf.Min(v.Length - 1, i + r);
                float sum = 0;
                for (int j = a; j <= b; j++) sum += v[j];
                o[i] = sum / (b - a + 1);
            }
            return o;
        }

        int Index(float s, out float t)
        {
            float f = Mathf.Clamp(s / Step, 0, pos.Length - 1.001f);
            int i = (int)f; t = f - i; return i;
        }

        public Vector3 Center(float s) { int i = Index(s, out var t); return Vector3.Lerp(pos[i], pos[i + 1], t); }
        /// <summary>The way the road runs. Each five-meter piece has a direction of its own, true at its middle; between middles it
        /// turns evenly. (It used to hold still for five meters and then jump, and every car on a bend twitched with it.)</summary>
        public Vector3 Tangent(float s)
        {
            int i = Index(s, out var t); int j = t < .5f ? i - 1 : i; return Vector3.Lerp(Piece(j), Piece(j + 1), t < .5f ? t + .5f : t - .5f).normalized;
        }
        Vector3 Piece(int i) { i = Mathf.Clamp(i, 0, pos.Length - 2); return (pos[Mathf.Min(pos.Length - 1, i + 3)] - pos[Mathf.Max(0, i - 2)]).normalized; }
        /// <summary>For tests: how far the direction jumps, in degrees, over a quarter of a meter anywhere on this road; as it is, and as it was.</summary>
        public string Twitch()
        {
            float now = 0f, was = 0f, at = 0f; int n = 0; for (float s = 20f; s < Length - 20f; s += .25f) { float a = Vector3.Angle(Tangent(s), Tangent(s + .25f)); if (a > now) { now = a; at = s; } int i = Index(s, out _), j = Index(s + .25f, out _); if (i != j) { float b = Vector3.Angle(Piece(i), Piece(j)); was = Mathf.Max(was, b); if (b > .15f) n++; } }
            return System.FormattableString.Invariant($"{Length:F0} m: worst step {now:F2} deg at {at:F0}, before {was:F2} deg ({n} jumps over 0.15)");
        }
        public Vector3 Right(float s) { var t = Tangent(s); return new Vector3(t.z, 0, -t.x).normalized; }
        public Vector3 Point(float s, float lateral) => Center(s) + Right(s) * lateral;
        public float Lanes(float s) { int i = Index(s, out var t); return Mathf.Lerp(lanes[i], lanes[i + 1], t); }
        public float HalfWidth(float s) => Lanes(s) * LaneWidth * 0.5f;
        public bool IsBridge(float s) { int i = Index(s, out _); return bridge[i] > 0.5f; }

        /// <summary>Barrier offsets measured outward from the lane edges.</summary>
        public const float BarrierLeft = 2.2f, BarrierRight = 4.0f, MedianGap = 6f, DeckRise = 9f, SoundWallOffset = 7.5f;
        /// <summary>Sound walls run in long sections, with gaps at structures and interchanges.</summary>
        public bool HasSoundWall(float s)
        {
            if (IsBridge(s) || Center(s).y > 1.5f || (int)(s / 1200f) % 3 == 0) return false;
            foreach (var j in Junctions) if (s > j.divergeS - 30f && s < j.mergeS + 60f) return false;
            foreach (var e in File.exits) if (Mathf.Abs(e.s - s) < 430f) return false;
            return true;
        }

        // ---------- roadside swales ----------
        /// <summary>
        /// Florida drains its highways into grassy swales in the verge: from the edge of the paved shoulder the ground
        /// falls about 0.2 m over 4 m to a flat bottom 1.4 m wide, then climbs a back slope to a low rise about 0.3 m high 9 to 12 m
        /// out before easing down to the field. Lateral distances below are from the outer edge of the paved shoulder.
        /// </summary>
        static readonly Vector2[] SwaleProfile = { new Vector2(0f, -.02f), new Vector2(1.2f, -.1f), new Vector2(4.2f, -.21f), new Vector2(5.6f, -.21f), new Vector2(9f, .28f), new Vector2(12f, .32f), new Vector2(22f, -.255f) };
        /// <summary>Where the swale's bottom runs, and how far the verge reaches before it's back at field level.</summary>
        public const float SwaleBottom = 4.9f, SwaleReach = 22f, Field = -.255f;
        /// <summary>The paved edge each side: northbound's 3.05 m shoulder; southbound's outer edge.</summary>
        /// <summary>
        /// Whether the right edge has its milled rumble strip here: not where an exit lane widens the pavement, nor
        /// where the shoulder past the split is too narrow for one (the builder paints by the same rule).
        /// </summary>
        public bool RightRumble(float s)
        {
            foreach (var j in Junctions)
                if (s >= j.divergeS && s <= j.mergeS)
                {
                    float d = s - j.divergeS, e = Mathf.Min(d, j.mergeS - s);
                    if (e <= ExitHold) return e <= 0f;
                    float left = ExitOffset(d) - ExitHalf - Mathf.Lerp(.2f, ExitWallGap, Mathf.InverseLerp(ExitOpen, ExitOpen + 20f, e));
                    return Mathf.Clamp(left - .05f, .05f, 3.05f) >= 1.3f;
                }
            return true;
        }

        public float PavedEdge(float s, int side) => side > 0 ? HalfWidth(s) + 3.05f : -(2f * HalfWidth(s) + MedianGap) - HalfWidth(s) - 1.3f;

        /// <summary>
        /// Height of the verge d meters out from the paved edge, with the swale k of the way in (0 = plain field). Where
        /// the open verge is narrower than the full profile (a street or a pond close by), the profile is squeezed to fit.
        /// </summary>
        public static float VergeY(float d, float k, float reach = SwaleReach)
        {
            if (reach < SwaleReach) d *= SwaleReach / Mathf.Max(reach, 1f);
            float flat = d >= 1.2f ? Field : Mathf.Lerp(-.02f, Field, d / 1.2f);
            if (k <= 0f) return flat;
            float sw = Field;
            for (int i = 0; i + 1 < SwaleProfile.Length; i++)
                if (d >= SwaleProfile[i].x && d <= SwaleProfile[i + 1].x)
                {
                    float t = Mathf.InverseLerp(SwaleProfile[i].x, SwaleProfile[i + 1].x, d);
                    sw = Mathf.Lerp(SwaleProfile[i].y, SwaleProfile[i + 1].y, Mathf.SmoothStep(0f, 1f, t));
                    break;
                }
            return Mathf.Lerp(flat, sw, k);
        }

        RouteVergeFile verge;
        /// <summary>Open verge widths written by the scene builder (null until it has run: the verge is then taken as open).</summary>
        public RouteVergeFile Verge { get => verge; set { verge = value; swaleN = swaleS = null; } }
        /// <summary>The narrowest a verge can be and still hold a swale.</summary>
        public const float SwaleMinReach = 10f;

        /// <summary>Meters of open verge out from the paved edge on this side before a street, water or a ramp.</summary>
        public float VergeReach(float s, int side)
        {
            var a = verge == null ? null : side > 0 ? verge.north : verge.south;
            if (a == null || a.Length == 0) return SwaleReach + 4f;
            return a[Mathf.Clamp(Mathf.RoundToInt(s / verge.step), 0, a.Length - 1)];
        }

        float[] swaleN, swaleS;
        /// <summary>How much swale there is here on this side: 1 along open verge, easing to 0 over 40 m toward walls, ramps, structures and streets.</summary>
        public float SwaleAmount(float s, int side)
        {
            ref float[] sw = ref (side > 0 ? ref swaleN : ref swaleS);
            if (sw == null)
            {
                int n = Mathf.FloorToInt(Length / Step) + 1; var on = new bool[n]; sw = new float[n];
                for (int i = 0; i < n; i++) on[i] = SwaleHere(i * Step) && VergeReach(i * Step, side) >= SwaleMinReach;
                for (int i = 0; i < n; i++)
                {
                    int near = 9;
                    for (int j = 0; j <= 8 && near > 8; j++) if ((i - j >= 0 && !on[i - j]) || (i + j < n && !on[i + j])) near = j;
                    sw[i] = Mathf.SmoothStep(0f, 1f, Mathf.Min(near, 8) / 8f);
                }
            }
            return sw[Mathf.Clamp(Mathf.RoundToInt(s / Step), 0, sw.Length - 1)];
        }

        bool SwaleHere(float s)
        {
            if (IsBridge(s) || Center(s).y > .2f || HasSoundWall(s)) return false;
            foreach (var j in Junctions) if (s > j.divergeS - 60f && s < j.mergeS + 60f) return false;
            foreach (var o in File.overpasses) if (Mathf.Abs(o.s - s) < 35f) return false;
            return true;
        }

        /// <summary>Something solid along the right edge at BarrierRight: a concrete barrier or a steel guardrail.</summary>
        public bool HasBarrier(float s) => HasConcrete(s) || HasGuardrail(s);

        /// <summary>Concrete barrier: on bridges, on raised road, and past overpass piers.</summary>
        public bool HasConcrete(float s)
        {
            if (IsBridge(s) || Center(s).y > 1.5f) return true;
            foreach (var o in File.overpasses) if (Mathf.Abs(o.s - s) < 90f) return true;
            return false;
        }

        /// <summary>
        /// Steel guardrail where open roadside meets a concrete barrier, as on Florida interstates: about 75 m leading
        /// up to it and 30 m trailing after it, never across an exit or entrance.
        /// </summary>
        public bool HasGuardrail(float s)
        {
            if (guardrail == null) MapGuardrail();
            int i = Mathf.FloorToInt(s / RailStep);
            return i >= 0 && i < guardrail.Length && guardrail[i];
        }

        public const float RailLead = 75f, RailTrail = 30f, RailStep = 2.5f;
        /// <summary>Overhead signs stand half a mile before each exit, as on Florida's urban interstates.</summary>
        public const float SignBridgeAhead = 805f, SignBridgeShield = 45f;

        /// <summary>
        /// Where overhead sign bridges span the northbound lanes: half a mile before each exit, unless that spot falls
        /// inside another interchange (its column would stand in an exit lane), in which case the sign goes on posts.
        /// </summary>
        public System.Collections.Generic.List<float> SignBridges()
        {
            var list = new System.Collections.Generic.List<float>();
            foreach (var j in Junctions)
            {
                float s = j.divergeS - SignBridgeAhead;
                if (s < 60f) continue;
                bool clear = true;
                foreach (var k in Junctions) if (s > k.divergeS - SignBridgeShield - 40f && s < k.mergeS + 60f) { clear = false; break; }
                if (clear) list.Add(s);
            }
            return list;
        }
        bool[] guardrail;

        void MapGuardrail()
        {
            int n = Mathf.CeilToInt(Length / RailStep) + 1;
            var concrete = new bool[n];
            for (int i = 0; i < n; i++) concrete[i] = HasConcrete(i * RailStep);
            guardrail = new bool[n];
            int lead = Mathf.RoundToInt(RailLead / RailStep), trail = Mathf.RoundToInt(RailTrail / RailStep);
            for (int i = 1; i < n; i++)
            {
                if (concrete[i] && !concrete[i - 1]) for (int k = 1; k <= lead && i - k >= 0 && !concrete[i - k]; k++) guardrail[i - k] = true; // leading up to it
                if (!concrete[i] && concrete[i - 1]) for (int k = 0; k < trail && i + k < n && !concrete[i + k]; k++) guardrail[i + k] = true; // trailing after
            }
            // A guardrail shields the roadside column of each overhead sign bridge.
            foreach (float b in SignBridges())
                for (float s = b - SignBridgeShield; s <= b + 10f; s += RailStep) { int i = Mathf.FloorToInt(s / RailStep); if (i >= 0 && i < n && !concrete[i]) guardrail[i] = true; }
            for (int i = 0; i < n; i++)
            {
                float s = i * RailStep;
                if (!guardrail[i]) continue;
                foreach (var j in Junctions) if (s > j.divergeS - 30f && s < j.mergeS + 60f) { guardrail[i] = false; break; }
            }
        }

        /// <summary>Signed curvature in 1/m; positive means the road bends right.</summary>
        public float Curvature(float s)
        {
            var a = Tangent(s - 20); var b = Tangent(s + 20);
            return Vector3.SignedAngle(a, b, Vector3.up) * Mathf.Deg2Rad / 40f;
        }

        public void LoadJunctions(RouteExitFile data)
        {
            Junctions.Clear(); guardrail = null; workZones = null; express = null; // zones keep clear of exits, so they're placed after them
            foreach (var row in data.items)
            {
                var pts = new System.Collections.Generic.List<Vector3>();
                for (int i = 0; i + 2 < row.xyz.Length; i += 3) pts.Add(new Vector3(row.xyz[i], row.xyz[i + 1], row.xyz[i + 2]));
                Junctions.Add(new RouteJunction { divergeS = row.divergeS, mergeS = row.mergeS, road = Branch(pts) });
            }
        }

        /// <summary>Puts the yards and gas stations beside their exits. Needs the exits loaded first.</summary>
        public void LoadSites(string id)
        {
            Sites.Clear(); foreach (var j in Junctions) j.site = null;
            var asset = Resources.Load<TextAsset>("Data/Routes/" + id + "_sites"); if (asset == null) return;
            foreach (var row in JsonUtility.FromJson<SiteFile>(asset.text).sites)
            {
                RouteJunction best = null; foreach (var j in Junctions) if (best == null || Mathf.Abs(j.divergeS - row.nearS) < Mathf.Abs(best.divergeS - row.nearS)) best = j;
                if (best == null || Mathf.Abs(best.divergeS - row.nearS) > 200f || best.site != null) continue; // the exit moved: better no lot than one in the wrong place
                best.site = RouteSite.Place(row, best); Sites.Add(best.site);
            }
        }

        public static RoutePath Load(string id)
        {
            var asset = Resources.Load<TextAsset>("Data/Routes/" + id);
            if (asset == null) throw new InvalidOperationException("Missing route: " + id);
            var path = new RoutePath(JsonUtility.FromJson<RouteFile>(asset.text));
            var solids = Resources.Load<TextAsset>("Data/Routes/" + id + "_obstacles");
            if (solids != null) path.Obstacles = JsonUtility.FromJson<RouteObstacleFile>(solids.text).items;
            var loops = Resources.Load<TextAsset>("Data/Routes/" + id + "_exits");
            if (loops != null) path.LoadJunctions(JsonUtility.FromJson<RouteExitFile>(loops.text));
            path.LoadSites(id);
            // NW 62nd Street's (exit 6A) runs 26 m from a school on the map, about 270 m along. The only exit road that has one beside it.
            if (id == "miami_ftl") foreach (var j in path.Junctions) if (Mathf.Abs(j.divergeS - 8131f) < 60f) j.road.School = new SchoolZone { From = 200f, To = 340f, Camera = 280f };
            var limits = Resources.Load<TextAsset>("Data/Routes/" + id + "_limits");
            if (limits != null) path.Limits = JsonUtility.FromJson<RouteLimitFile>(limits.text).limits;
            var verge = Resources.Load<TextAsset>("Data/Routes/" + id + "_verge");
            if (verge != null) path.Verge = JsonUtility.FromJson<RouteVergeFile>(verge.text);
            foreach (var o in path.Obstacles) path.MaxObstacleHalfS = Mathf.Max(path.MaxObstacleHalfS, o.halfS);
            return path;
        }
    }
}
