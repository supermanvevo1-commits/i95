using UnityEngine;

namespace SurviveI95.World
{
    /// <summary>Where on a lot something stands in the way of a person, ten centimeters to a cell. In the lot's own terms: S along it, Lat from its middle.</summary>
    public class WalkMask
    {
        public const float Cell = .1f; readonly bool[] on; readonly int ns, nl; readonly float half;
        public WalkMask(float length, float depth) { ns = Mathf.CeilToInt(length / Cell) + 1; nl = Mathf.CeilToInt(depth / Cell) + 1; half = depth / 2f; on = new bool[ns * nl]; }

        /// <summary>One triangle of something drawn (x across the lot from its edge, y up, z along it): marks the cells it stands over, as far as it is between two heights.</summary>
        public void Add(Vector3 a, Vector3 b, Vector3 c, float low, float high)
        {
            float big = Mathf.Max((b - a).magnitude, (c - a).magnitude, (c - b).magnitude); int n = Mathf.Clamp(Mathf.CeilToInt(big / (Cell * .7f)), 1, 400);
            for (int i = 0; i <= n; i++) for (int j = 0; j <= n - i; j++) { float u = i / (float)n, w = j / (float)n; var p = a + (b - a) * u + (c - a) * w; if (p.y < low || p.y > high) continue; int s = Mathf.RoundToInt(p.z / Cell), l = Mathf.RoundToInt(p.x / Cell); if (s >= 0 && l >= 0 && s < ns && l < nl) on[s * nl + l] = true; }
        }
        public bool At(int s, int l) => s >= 0 && l >= 0 && s < ns && l < nl && on[s * nl + l]; public int Along => ns; public int Across => nl;
        /// <summary>Is there anything within this far of a point?</summary>
        public bool Hits(float s, float lat, float radius)
        {
            float x = s / Cell, y = (lat + half) / Cell, r = radius / Cell; int s0 = Mathf.FloorToInt(x - r), s1 = Mathf.CeilToInt(x + r), l0 = Mathf.FloorToInt(y - r), l1 = Mathf.CeilToInt(y + r); r *= r;
            for (int i = s0; i <= s1; i++) for (int j = l0; j <= l1; j++) if (At(i, j) && (i - x) * (i - x) + (j - y) * (j - y) < r) return true; return false;
        }
    }
}
