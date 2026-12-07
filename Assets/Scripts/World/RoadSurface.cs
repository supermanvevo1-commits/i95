using System.Collections.Generic;
using UnityEngine;

namespace SurviveI95.World
{
    /// <summary>
    /// The shape of the pavement under the tires (7.2), in one place, so what you see is what you feel. The tar-sealed
    /// cracks and repair patches painted on the lanes (the wear layer, 4 lanes by 150 m, laid from the left edge of the
    /// lanes) come from <see cref="Layout"/>, which the scene builder paints from and the cars ride over. On top of that:
    /// a gentle unevenness at every scale (a smooth Florida interstate rides at an IRI of roughly 1 to 1.5 m/km),
    /// an expansion joint over every pier of the raised road (old simple spans, 32 m apart: the "da-dunk" rhythm), and
    /// the classic dip where a bridge meets the ground, the approach slab settled a few centimetres.
    /// Heights in metres, negative is down. No scene objects, so it runs on a server too.
    /// </summary>
    public static class RoadSurface
    {
        public const float WearLanes = 4f, LaneW = 3.66f, Across = WearLanes * LaneW, Along = 150f;
        // The wear texture's size: the crack lines below step one pixel at a time, exactly as they're painted.
        public const int TexW = 512, TexH = 2048;
        public const float PierSpacing = 32f, PierFirst = 16f;

        public struct Patch { public float u0, u1, v0, v1, tone; }
        public class Crack { public bool across; public List<Vector2> points = new List<Vector2>(); public float min, max; }

        static List<Patch> patches; static List<Crack> cracks;
        public static List<Patch> Patches { get { if (patches == null) Layout(); return patches; } }
        public static List<Crack> Cracks { get { if (cracks == null) Layout(); return cracks; } }

        /// <summary>Repairs and sealed cracks on one tile of road, in metres across from the lanes' left edge (u) and along it (v).
        /// The random sequence is the one the wear texture was always made with, so the paint doesn't change.</summary>
        static void Layout()
        {
            patches = new List<Patch>(); cracks = new List<Crack>();
            var rnd = new System.Random(95);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            float pxU = TexW / (WearLanes * LaneW), pxV = TexH / Along;
            for (int i = 0; i < 9; i++)
            {
                int lane = rnd.Next(4); float w = R(1.4f, 3.3f), len = R(2.5f, 11f);
                float u0 = lane * LaneW + R(.1f, LaneW - w - .1f), v0 = R(0f, Along);
                patches.Add(new Patch { u0 = u0, u1 = u0 + w, v0 = v0, v1 = v0 + len, tone = rnd.NextDouble() < .7 ? R(.8f, .88f) : R(1.04f, 1.09f) });
            }
            for (int i = 0; i < 26; i++)
            {
                int lane = rnd.Next(4); float v = R(0f, Along), u = lane * LaneW + R(0f, .4f), end = lane * LaneW + LaneW - R(0f, .4f);
                if (rnd.NextDouble() < .35) end = u + R(.8f, 2.2f); // part way across
                var c = new Crack { across = true };
                for (; u < end; u += 1f / pxU) { v += R(-.02f, .02f) + .004f; c.points.Add(new Vector2(u, v)); }
                Bounds(c, true); cracks.Add(c);
            }
            for (int i = 0; i < 7; i++)
            {
                float u = Mathf.Floor(R(1f, 4f)) * LaneW + R(-.15f, .15f), v = R(0f, Along), len = R(6f, 30f);
                var c = new Crack { across = false };
                for (float d = 0f; d < len; d += 1f / pxV) { u += R(-.012f, .012f); c.points.Add(new Vector2(u, v + d)); }
                Bounds(c, false); cracks.Add(c);
            }
        }

        static void Bounds(Crack c, bool across)
        {
            c.min = float.MaxValue; c.max = float.MinValue;
            foreach (var p in c.points) { float x = across ? p.x : p.y; c.min = Mathf.Min(c.min, x); c.max = Mathf.Max(c.max, x); }
        }

        // ---------------------------------------------------------------- heights

        /// <summary>How deep each feature is, for tests and tuning: a sealed crack, a patch edge (new patches sit a little
        /// proud, old ones a little sunk), a pier joint, and the settled approach slab.</summary>
        public static float CrackDepth = .003f, PatchStep = .006f, JointDepth = .009f, ApproachDip = .025f, ApproachLength = 9f, Rough = 1f;
        /// <summary>The tire's footprint smooths anything narrower than it: a crack is felt over about this length.</summary>
        const float Footprint = .14f;

        class Ends { public List<float> pierJoints = new List<float>(), deckEnds = new List<float>(); }
        static readonly Dictionary<RoutePath, Ends> ends = new Dictionary<RoutePath, Ends>();

        /// <summary>The raised road's joints and ends, found once per road the way the scene builder stands the piers.</summary>
        static Ends EndsOf(RoutePath p)
        {
            if (ends.TryGetValue(p, out var e)) return e;
            e = new Ends();
            for (float s = PierFirst; s < p.Length; s += PierSpacing) if (Raised(p, s)) e.pierJoints.Add(s);
            bool was = Raised(p, 0f);
            for (float s = RoutePath.Step; s < p.Length; s += RoutePath.Step)
            {
                bool on = Raised(p, s);
                if (on != was) e.deckEnds.Add(s - RoutePath.Step * .5f);
                was = on;
            }
            ends[p] = e;
            return e;
        }

        static bool Raised(RoutePath p, float s) { float y = p.Center(s).y; return y >= 2.4f && (y >= 6f || p.IsBridge(s)); }

        public static int PierJointCount(RoutePath p) => EndsOf(p).pierJoints.Count;
        public static int DeckEndCount(RoutePath p) => EndsOf(p).deckEnds.Count;
        public static List<float> DeckEnds(RoutePath p) => EndsOf(p).deckEnds;

        /// <summary>Pavement height at distance s along the road and lat right of its center (main lanes; on a ramp only the
        /// unevenness and the joints apply).</summary>
        public static float Height(RoutePath p, float s, float lat, bool lanesPainted = true)
        {
            float h = Unevenness(s, lat) * Rough;
            var e = EndsOf(p);
            h += Near(e.pierJoints, s, .2f, d => -JointDepth * Bump(d, .2f));
            h += Near(e.deckEnds, s, ApproachLength + 1f, d => -JointDepth * Bump(d, .2f) - ApproachDip * Bump(Mathf.Abs(d) - .5f, ApproachLength));
            if (!lanesPainted) return h;
            float u = lat + p.HalfWidth(s);
            if (u < 0f || u > p.HalfWidth(s) * 2f) return h; // on the shoulder
            float tu = Mathf.Repeat(u, Across), tv = Mathf.Repeat(s, Along);
            foreach (var q in Patches)
            {
                float vv = tv; if (vv < q.v0) vv += Along; // wraps around the end of the tile
                if (tu < q.u0 - Footprint || tu > q.u1 + Footprint || vv < q.v0 - Footprint || vv > q.v1 + Footprint) continue;
                float inside = Mathf.Min(Mathf.Min(tu - q.u0, q.u1 - tu), Mathf.Min(vv - q.v0, q.v1 - vv));
                float k = Mathf.Clamp01(inside / Footprint * .5f + .5f);
                h += (q.tone < 1f ? PatchStep : -PatchStep) * k * k * (3f - 2f * k);
            }
            foreach (var c in Cracks)
            {
                float a = c.across ? tu : tv, b = c.across ? tv : tu;
                if (!c.across && a < c.min) a += Along; // a crack running over the end of the tile
                if (a < c.min || a > c.max) continue;
                // The crack's other coordinate where we are: the points are one texture pixel apart.
                int i = Mathf.Clamp(Mathf.RoundToInt((a - c.min) / (c.max - c.min + 1e-5f) * (c.points.Count - 1)), 0, c.points.Count - 1);
                float at = c.across ? c.points[i].y : c.points[i].x;
                float d = Mathf.Abs(Wrap(b - at, c.across ? Along : Across));
                if (d < Footprint) h -= CrackDepth * Bump(d, Footprint);
            }
            return h;
        }

        static float Wrap(float d, float period) { d = Mathf.Repeat(d + period * .5f, period) - period * .5f; return d; }
        /// <summary>A smooth bump of height 1 at 0, gone at +-width.</summary>
        static float Bump(float d, float width) { float x = Mathf.Clamp01(Mathf.Abs(d) / width); return .5f + .5f * Mathf.Cos(x * Mathf.PI); }

        static float Near(List<float> at, float s, float reach, System.Func<float, float> shape)
        {
            // Sorted, so a binary search finds the nearest.
            int lo = 0, hi = at.Count - 1; if (hi < 0) return 0f;
            while (lo < hi) { int mid = (lo + hi) / 2; if (at[mid] < s) lo = mid + 1; else hi = mid; }
            float h = 0f;
            for (int i = Mathf.Max(0, lo - 1); i <= Mathf.Min(at.Count - 1, lo); i++) { float d = s - at[i]; if (Mathf.Abs(d) < reach) h += shape(d); }
            return h;
        }

        /// <summary>Long and short waves in the pavement, a little different under the left and right wheels.</summary>
        static float Unevenness(float s, float lat)
        {
            float a = (Mathf.PerlinNoise(s / 31f, 3.7f) - .5f) * .016f;   // long swells, about 30 m
            float b = (Mathf.PerlinNoise(s / 9f, 11.3f) - .5f) * .007f;   // shorter waves
            float c = (Mathf.PerlinNoise(s / 2.6f, 19.1f + lat * .35f) - .5f) * .0028f; // short ripples, differ side to side
            float d = (Mathf.PerlinNoise(s / 14f, 41.7f) - .5f) * .006f * Mathf.Clamp(lat * .55f, -1f, 1f); // crossfall wander
            return a + b + c + d;
        }

        // ---------------------------------------------------------------- the international roughness index

        /// <summary>
        /// IRI in m/km along a wheel track, with the standard "golden car" quarter car at 80 km/h (World Bank, Sayers 1986):
        /// the sum of how far the suspension moves, per km. New smooth interstate: under 1; FHWA "good": under 1.5; "poor": over 2.7.
        /// </summary>
        public static float Iri(RoutePath p, float from, float to, float lat)
        {
            const float k1 = 653f, k2 = 63.3f, c = 6f, mu = .15f, v = 80f / 3.6f, dx = .05f;
            float zs = 0f, vs = 0f, zu = 0f, vu = 0f, sum = 0f, dt = dx / v;
            float z0 = Height(p, from, lat); zs = zu = z0;
            for (float s = from; s < to; s += dx)
            {
                float zr = Height(p, s, lat);
                for (int i = 0; i < 4; i++)
                {
                    float h = dt / 4f;
                    float fs = k2 * (zu - zs) + c * (vu - vs);
                    float fu = k1 * (zr - zu) - fs;
                    vs += fs * h; vu += fu / mu * h;
                    zs += vs * h; zu += vu * h;
                }
                sum += Mathf.Abs(vs - vu) * dt;
            }
            return sum / ((to - from) / 1000f);
        }
    }
}
