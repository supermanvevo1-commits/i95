using System.Collections.Generic;
using System.IO;
using System.Text;
using SurviveI95.Game;
using SurviveI95.Sim;
using SurviveI95.World;
using UnityEngine;

namespace SurviveI95.EditorTools
{
    /// <summary>
    /// Walks a pretend person over every gas station (no pictures needed): from the pumps, everywhere they can get to, by the game's own
    /// rules. Says whether the door, every counter and shelf can be reached, and whether anybody ever stands inside something drawn.
    /// The picture: gray where you can walk, black what's solid, red solid only because it is drawn there (no box of its own), blue the places that matter.
    /// </summary>
    public static class WalkCheck
    {
        public static string Run(PlayerCar car)
        {
            var sb = new StringBuilder(); foreach (var site in car.Path.Sites)
            {
                if (!site.IsStation) continue; var keep = site.Bumps; if (site.Bumps == null) site.Bumps = new SiteGeo(site).Bumps(); const float C = .1f; int ns = Mathf.CeilToInt(site.Length / C), nl = Mathf.CeilToInt(site.Depth / C); var free = new bool[ns * nl]; var boxes = site.Bumps;
                for (int i = 0; i < ns; i++) for (int j = 0; j < nl; j++) free[i * nl + j] = !OnFoot.Solid(site, i * C, j * C - site.Half, OnFoot.Radius);
                // Everywhere a walk from the first pump gets to.
                var seen = new bool[ns * nl]; var todo = new Queue<int>(); int si = Mathf.RoundToInt(36f / C), sj = Mathf.RoundToInt((site.Half - 9f - 13f) / C); for (int r = 0; r < 60 && todo.Count == 0; r++) for (int di = -r; di <= r && todo.Count == 0; di++) for (int dj = -r; dj <= r; dj++) { int n = (si + di) * nl + sj + dj; if (n >= 0 && n < free.Length && free[n]) { seen[n] = true; todo.Enqueue(n); break; } }
                while (todo.Count > 0) { int n = todo.Dequeue(), i = n / nl, j = n % nl; foreach (var (x, y) in new[] { (i + 1, j), (i - 1, j), (i, j + 1), (i, j - 1) }) { if (x < 0 || y < 0 || x >= ns || y >= nl) continue; int m = x * nl + y; if (free[m] && !seen[m]) { seen[m] = true; todo.Enqueue(m); } } }
                bool Near(float s, float lat, float reach) { int r = Mathf.CeilToInt(reach / C), a = Mathf.RoundToInt(s / C), b = Mathf.RoundToInt((lat + site.Half) / C); for (int di = -r; di <= r; di++) for (int dj = -r; dj <= r; dj++) { int x = a + di, y = b + dj; if (x >= 0 && y >= 0 && x < ns && y < nl && di * di + dj * dj <= r * r && seen[x * nl + y]) return true; } return false; }
                var bad = new List<string>(); foreach (var p in site.Store.Spots) if (!Near(p.S, p.Lat, .35f)) bad.Add(p.Name); if (!Near(site.Store.DoorS, site.Store.FrontLat, .2f)) bad.Add("the door"); foreach (var b in site.Bays) if (b.Kind == BayKind.Pump && !b.Diesel && !Near(b.S - 1f, b.Lat, .6f)) bad.Add(b.Name); if (!Near(site.TruckSpot.S, site.TruckSpot.Lat, .3f)) bad.Add(site.TruckSpot.Name);
                // Nobody inside anything: every place they can stand, against what is drawn there.
                int inside = 0, cells = 0; for (int i = 0; i < ns; i++) for (int j = 0; j < nl; j++) if (seen[i * nl + j]) { cells++; if (boxes.Hits(i * C, j * C - site.Half, .2f)) inside++; }
                var tex = new Texture2D(ns, nl, TextureFormat.RGB24, false); site.Bumps = null; int only = 0; for (int i = 0; i < ns; i++) for (int j = 0; j < nl; j++) { bool box = OnFoot.Solid(site, i * C, j * C - site.Half, .02f), drawn = boxes.At(i, j); if (drawn && !box) only++; tex.SetPixel(i, j, box ? Color.black : drawn ? new Color(.85f, .1f, .1f) : seen[i * nl + j] ? new Color(.82f, .82f, .80f) : new Color(.55f, .55f, .60f)); } site.Bumps = keep ?? boxes;
                foreach (var p in site.Store.Spots) for (int di = -2; di <= 2; di++) for (int dj = -2; dj <= 2; dj++) tex.SetPixel(Mathf.RoundToInt(p.S / C) + di, Mathf.RoundToInt((p.Lat + site.Half) / C) + dj, new Color(.1f, .3f, .9f)); tex.Apply(); File.WriteAllBytes(Path.Combine(Path.GetFullPath(".livebridge"), "shots", "walk_" + site.Row.id + ".png"), tex.EncodeToPNG()); Object.DestroyImmediate(tex);
                sb.Append($"{site.Row.id}: {cells * C * C:F0} square meters to walk on, {only} cells only the drawing makes solid, standing inside something: {inside}, can't reach: {(bad.Count == 0 ? "nothing" : string.Join(", ", bad))}\n");
            }
            return sb.ToString();
        }
    }
}
