using System.Collections.Generic;
using SurviveI95.World;
using UnityEngine;

namespace SurviveI95.Game
{
    /// <summary>
    /// What you'd bump into (2026-12-30): everything drawn between your shins and your shoulders, on a grid ten centimeters fine. The
    /// boxes in StorePlan and RouteSite are what a car hits and what the plan is made of; this catches all the rest - racks, bins,
    /// baskets of candy, benches, posts - so nothing you can see can be walked through, whatever gets added later.
    /// </summary>
    public partial class SiteGeo
    {
        const float Shin = .30f, Shoulder = 1.62f;
        /// <summary>Things that give way or hang there: words, light, thin leaves, pictures on the wall behind you.</summary>
        static readonly HashSet<string> Soft = new HashSet<string> { "mesh", "stain", "tags", "rope", "flower", "flower2", "leafdry", "coldwall", "neonsign", "signs", "edge" };

        public WalkMask Bumps()
        {
            var m = new WalkMask(site.Length, site.Depth); foreach (var kv in Parts)
            {
                if (Soft.Contains(kv.Key)) continue; var v = kv.Value.V; var t = kv.Value.T; for (int i = 0; i + 2 < t.Count; i += 3)
                {
                    Vector3 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]]; float g = H(Mathf.Clamp(a.z, 0f, site.Length)); if (Mathf.Max(a.y, b.y, c.y) < g + Shin || Mathf.Min(a.y, b.y, c.y) > g + Shoulder) continue; m.Add(a, b, c, g + Shin, g + Shoulder);
                }
            }
            return m;
        }
    }
}
