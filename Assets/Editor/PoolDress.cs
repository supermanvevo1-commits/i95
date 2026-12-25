using System.Collections.Generic;
using System.Linq;
using SurviveI95.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SurviveI95.EditorTools
{
    /// <summary>
    /// Finishes the backyard pools the scene builder lays out: tells every spot of water where it is in its own pool (which the pool
    /// shader needs to draw what's under the surface), and lays a rounded stone edge around each one with a ladder at the deep
    /// end. Works on the saved meshes in place, once; a rebuild of the city makes new ones and runs this again.
    /// </summary>
    public static class PoolDress
    {
        const string Dir = "Assets/Generated/Materials/"; const float HalfLong = 4.2f, HalfWide = 2.4f, Water = -.1f;

        class Spot { public Vector3 Mid, Along, Across; public MeshFilter In; public string Spoiled; }

        static List<Spot> Find(GameObject root)
        {
            var all = new List<Spot>();
            foreach (var f in root.GetComponentsInChildren<MeshFilter>())
            {
                var m = f.sharedMesh; int slot = System.Array.FindIndex(f.GetComponent<MeshRenderer>().sharedMaterials, x => x != null && x.name == "PoolWater"); if (m == null || slot < 0) continue; var v = m.vertices; var t = m.GetTriangles(slot);
                for (int i = 0; i + 11 < t.Length; i += 12)
                {
                    var ids = t.Skip(i).Take(12).Distinct().Select(q => v[q]).ToList(); var mid = ids.Aggregate(Vector3.zero, (a, q) => a + q) / ids.Count; var corners = ids.Where(q => (q - mid).sqrMagnitude > .01f).ToList(); if (corners.Count != 4) continue;
                    var near = corners.Skip(1).OrderBy(q => Mathf.Abs((q - corners[0]).magnitude - HalfLong * 2f)).First(); var along = near - corners[0]; along.y = 0f; along.Normalize(); all.Add(new Spot { Mid = f.transform.TransformPoint(mid), Along = along, Across = new Vector3(-along.z, 0f, along.x), In = f });
                }
            }
            return all;
        }

        /// <summary>Finds pools with a grass bank, a pond's edge or rails over their water, or somebody's fence running through them.</summary>
        static List<Spot> Judge(GameObject root)
        {
            const float Cell = 8f; var spots = Find(root); var grid = new Dictionary<(int, int), List<int>>(); (int, int) Key(float x, float z) => ((int)Mathf.Floor(x / Cell), (int)Mathf.Floor(z / Cell)); var points = new List<(Vector3, int)>();
            for (int k = 0; k < spots.Count; k++) foreach (var (a, b) in new[] { (0f, 0f), (.85f, .85f), (-.85f, .85f), (.85f, -.85f), (-.85f, -.85f) }) { var p = spots[k].Mid + spots[k].Along * (a * HalfLong) + spots[k].Across * (b * HalfWide); var key = Key(p.x, p.z); if (!grid.TryGetValue(key, out var l)) grid[key] = l = new List<int>(); l.Add(points.Count); points.Add((p, k)); }
            foreach (var f in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Exclude))
            {
                if (f.sharedMesh == null || !f.sharedMesh.isReadable || f.transform.IsChildOf(root.transform) || f.name == "PlantsBlock" || f.name.StartsWith("PoolCage")) continue; var r = f.GetComponent<MeshRenderer>(); if (r == null || !r.enabled || r.bounds.min.y > 1.5f || r.bounds.size.x < 8f && r.bounds.size.z < 8f) continue;
                var v = f.sharedMesh.vertices; var to = f.transform.localToWorldMatrix; for (int i = 0; i < v.Length; i++) v[i] = to.MultiplyPoint3x4(v[i]); bool fence = f.name.StartsWith("Fence");
                for (int sub = 0; sub < f.sharedMesh.subMeshCount; sub++)
                {
                    var t = f.sharedMesh.GetTriangles(sub); string name = f.name + "/" + (sub < r.sharedMaterials.Length && r.sharedMaterials[sub] != null ? r.sharedMaterials[sub].name : "?");
                    for (int i = 0; i + 2 < t.Length; i += 3)
                    {
                        Vector3 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]]; if (Mathf.Min(a.y, Mathf.Min(b.y, c.y)) > 2f) continue; float area = (b.x - a.x) * (c.z - a.z) - (c.x - a.x) * (b.z - a.z);
                        if (fence)
                        {
                            // A panel stands on edge: walk along it.
                            Vector3 p0 = a, p1 = b; float Flat(Vector3 x, Vector3 y) => new Vector2(x.x - y.x, x.z - y.z).magnitude; if (Flat(a, c) > Flat(p0, p1)) p1 = c; if (Flat(b, c) > Flat(p0, p1)) { p0 = b; p1 = c; } float len = Flat(p0, p1);
                            for (float d = 0f; d <= len; d += .5f) { var p = Vector3.Lerp(p0, p1, len > 0f ? d / len : 0f); var key = Key(p.x, p.z); for (int gx = -1; gx <= 1; gx++) for (int gz = -1; gz <= 1; gz++) if (grid.TryGetValue((key.Item1 + gx, key.Item2 + gz), out var l)) foreach (int q in l) { var o = spots[points[q].Item2]; var e = p - o.Mid; if (Mathf.Abs(Vector3.Dot(e, o.Along)) < HalfLong + .3f && Mathf.Abs(Vector3.Dot(e, o.Across)) < HalfWide + .3f) o.Spoiled ??= name; } }
                            continue;
                        }
                        float x0 = Mathf.Min(a.x, Mathf.Min(b.x, c.x)), x1 = Mathf.Max(a.x, Mathf.Max(b.x, c.x)), z0 = Mathf.Min(a.z, Mathf.Min(b.z, c.z)), z1 = Mathf.Max(a.z, Mathf.Max(b.z, c.z)); if ((x1 - x0) * (z1 - z0) > 4e6f || Mathf.Abs(area) < 1e-4f) continue;
                        for (int gx = (int)Mathf.Floor(x0 / Cell); gx <= (int)Mathf.Floor(x1 / Cell); gx++) for (int gz = (int)Mathf.Floor(z0 / Cell); gz <= (int)Mathf.Floor(z1 / Cell); gz++) if (grid.TryGetValue((gx, gz), out var l)) foreach (int k in l)
                                    { var p = points[k].Item1; float u = ((b.x - p.x) * (c.z - p.z) - (c.x - p.x) * (b.z - p.z)) / area, w = ((c.x - p.x) * (a.z - p.z) - (a.x - p.x) * (c.z - p.z)) / area, q = 1f - u - w; if (u < 0f || w < 0f || q < 0f) continue; float y = a.y * u + b.y * w + c.y * q - p.y; if (y > .01f && y < 2f) spots[points[k].Item2].Spoiled ??= name; }
                    }
                }
            }
            return spots;
        }

        public static string Check()
        {
            var root = GameObject.Find("Pools"); if (root == null) return "no pools"; var all = Judge(root); var bad = all.Where(p => p.Spoiled != null).ToList(); return $"{all.Count} pools, {bad.Count} spoiled: " + string.Join(", ", bad.GroupBy(p => p.Spoiled).OrderByDescending(g => g.Count()).Select(g => $"{g.Key} {g.Count()}, first at {g.First().Mid:F0}"));
        }

        /// <summary>A pool half under a bank, or with a fence through it, was never dug: takes its water and edge out and leaves the deck as a patio.</summary>
        public static string Tidy()
        {
            var root = GameObject.Find("Pools"); if (root == null) return "no pools"; int gone = 0;
            foreach (var g in Judge(root).Where(p => p.Spoiled != null).GroupBy(p => p.In))
            {
                var m = g.Key.sharedMesh; var v = m.vertices; var mats = g.Key.GetComponent<MeshRenderer>().sharedMaterials; var here = g.Select(p => (g.Key.transform.InverseTransformPoint(p.Mid), p.Along, p.Across)).ToList(); gone += here.Count;
                bool Inside(Vector3 p) { foreach (var (mid, along, across) in here) { var e = p - mid; if (Mathf.Abs(Vector3.Dot(e, along)) < HalfLong + .6f && Mathf.Abs(Vector3.Dot(e, across)) < HalfWide + .6f) return true; } return false; }
                for (int sub = 0; sub < m.subMeshCount; sub++)
                {
                    string name = sub < mats.Length && mats[sub] != null ? mats[sub].name : ""; if (name != "PoolWater" && name != "PoolCoping" && name != "PoolRail") continue; var t = m.GetTriangles(sub); var keep = new List<int>(t.Length); int step = name == "PoolWater" ? 12 : 3;
                    for (int i = 0; i + step - 1 < t.Length; i += step) { var c = Vector3.zero; for (int k = 0; k < step; k++) c += v[t[i + k]]; if (!Inside(c / step)) for (int k = 0; k < step; k++) keep.Add(t[i + k]); } m.SetTriangles(keep, sub);
                }
                EditorUtility.SetDirty(m);
            }
            return gone + " pools that couldn't be there taken out";
        }

        public static string Run()
        {
            var root = GameObject.Find("Pools"); var shader = Resources.Load<Shader>("Shaders/Pool"); if (root == null || shader == null) return "no pools in the open scene";
            var water = AssetDatabase.LoadAssetAtPath<Material>(Dir + "PoolWater.mat"); if (water == null) return "no pool material"; water.shader = shader; water.renderQueue = -1; EditorUtility.SetDirty(water);
            Material Make(string name, Color c, float smooth, float metal) { var m = AssetDatabase.LoadAssetAtPath<Material>(Dir + name + ".mat"); if (m == null) { m = new Material(SurfaceKit.Surface); AssetDatabase.CreateAsset(m, Dir + name + ".mat"); } m.shader = SurfaceKit.Surface; m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal); EditorUtility.SetDirty(m); return m; }
            var stone = Make("PoolCoping", new Color(.80f, .74f, .64f), .22f, 0f); SurfaceKit.Grain(stone, .16f, 2f, .12f, .16f); stone.SetFloat("_Parallax", .5f); var steel = Make("PoolRail", new Color(.75f, .77f, .79f), .82f, 1f); SurfaceKit.Grain(steel, .01f, 1f, .05f, .02f);
            int done = 0, already = 0;
            foreach (var f in root.GetComponentsInChildren<MeshFilter>())
            {
                var r = f.GetComponent<MeshRenderer>(); var m = f.sharedMesh; if (r == null || m == null) continue; var mats = r.sharedMaterials.ToList(); int slot = mats.FindIndex(x => x == water); if (slot < 0) continue;
                if (mats.Contains(stone)) { already++; continue; }
                var v = m.vertices.ToList(); var n = m.normals.ToList(); var uv = m.uv.ToList(); while (n.Count < v.Count) n.Add(Vector3.up); while (uv.Count < v.Count) uv.Add(Vector2.zero);
                var at = new Vector4[v.Count].ToList(); var axis = new Vector2[v.Count].ToList(); var t = m.GetTriangles(slot); var edge = new List<int>(); var rail = new List<int>();
                void Quad(List<int> to, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 face)
                {
                    var no = Vector3.Cross(b - a, c - a).normalized; if (Vector3.Dot(no, face) < 0f) { (b, d) = (d, b); no = -no; } int k = v.Count; foreach (var p in new[] { a, b, c, d }) { v.Add(p); n.Add(no); uv.Add(new Vector2(p.x, p.z)); at.Add(Vector4.zero); axis.Add(Vector2.zero); }
                    to.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 });
                }
                for (int i = 0; i + 11 < t.Length; i += 12)
                {
                    // One pool: a middle point and four corners.
                    var ids = t.Skip(i).Take(12).Distinct().ToList(); if (ids.Count != 5) continue; var mid = ids.Aggregate(Vector3.zero, (s, q) => s + v[q]) / 5f; var corners = ids.Where(q => (v[q] - mid).sqrMagnitude > .01f).ToList(); if (corners.Count != 4) continue;
                    var c0 = v[corners[0]]; var near = corners.Skip(1).OrderByDescending(q => Mathf.Abs((v[q] - c0).magnitude - HalfLong * 2f) < .05f ? 1f : 0f).First(); var along = (v[near] - c0); if (Mathf.Abs(along.magnitude - HalfLong * 2f) > .1f) continue; along.y = 0f; along.Normalize(); var across = new Vector3(-along.z, 0f, along.x);
                    float seed = Mathf.Repeat(Mathf.Abs(mid.x * .137f + mid.z * .291f), 1f); foreach (int q in ids) { var d = v[q] - mid; at[q] = new Vector4(Vector3.Dot(d, along), Vector3.Dot(d, across), seed, 0f); axis[q] = new Vector2(along.x, along.z); }
                    Vector3 P(float x, float z, float y) => mid + along * x + across * z + Vector3.up * y;
                    // The coping: a lip down to the water, a rounded nose, a flat top, and a small drop to the deck, in cut stones.
                    const float Wide = .34f, Top = .075f; float[] outw = { 0f, .012f, .045f, Wide - .02f, Wide }, up = { -.02f, Top * .72f, Top, Top, -.03f };
                    for (int side = 0; side < 4; side++)
                    {
                        bool lengthwise = side < 2; float sign = side % 2 == 0 ? 1f : -1f, half = lengthwise ? HalfLong : HalfWide; int stones = lengthwise ? 14 : 8;
                        for (int s = 0; s < stones; s++) for (int k = 0; k < 4; k++)
                        {
                            float a0 = -1f + 2f * s / stones, a1 = -1f + 2f * (s + 1) / stones; const float Gap = .004f;
                            // The ends of each side are mitered.
                            Vector3 C(float a, float o, float y, float gap) { float x = a * (half + o) + gap; return lengthwise ? P(x, sign * (HalfWide + o), y) : P(sign * (HalfLong + o), x, y); }
                            Quad(edge, C(a0, outw[k], up[k], Gap), C(a1, outw[k], up[k], -Gap), C(a1, outw[k + 1], up[k + 1], -Gap), C(a0, outw[k + 1], up[k + 1], Gap), k == 0 ? (lengthwise ? across : along) * -sign + Vector3.up * .01f : k == 3 ? (lengthwise ? across : along) * sign + Vector3.up * .01f : Vector3.up);
                        }
                    }
                    // Two bent steel rails into the deep end.
                    foreach (float z in new[] { -.24f, .24f })
                    {
                        Vector3 Bend(float k) { float a = Mathf.PI * k; return P(HalfLong - .10f + .34f - Mathf.Cos(a) * .34f - .22f, HalfWide * .45f + z, .08f + Mathf.Sin(a) * .62f - (k < .02f ? .5f : 0f)); }
                        for (int k = 0; k < 14; k++) { var p0 = Bend(k / 14f); var p1 = Bend((k + 1) / 14f); var dir = (p1 - p0).normalized; var x = across * .021f; var y = Vector3.Cross(dir, across).normalized * .021f; for (int q = 0; q < 6; q++) { float b0 = q * Mathf.PI / 3f, b1 = (q + 1) * Mathf.PI / 3f; var o0 = x * Mathf.Cos(b0) + y * Mathf.Sin(b0); var o1 = x * Mathf.Cos(b1) + y * Mathf.Sin(b1); Quad(rail, p0 + o0, p0 + o1, p1 + o1, p1 + o0, o0 + o1); } }
                    }
                    done++;
                }
                if (edge.Count == 0) continue; int subs = m.subMeshCount; var keep = Enumerable.Range(0, subs).Select(q => m.GetTriangles(q)).ToList(); if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetUVs(1, at); m.SetUVs(2, axis); m.subMeshCount = subs + 2; for (int q = 0; q < subs; q++) m.SetTriangles(keep[q], q); m.SetTriangles(edge, subs); m.SetTriangles(rail, subs + 1); m.RecalculateBounds(); EditorUtility.SetDirty(m);
                while (mats.Count < subs) mats.Add(mats[mats.Count - 1]); mats = mats.Take(subs).ToList(); mats.Add(stone); mats.Add(steel); r.sharedMaterials = mats.ToArray(); EditorUtility.SetDirty(r);
            }
            if (done > 0) EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            string tidy = done > 0 ? Tidy() : "";
            return $"{done} pools finished, {already} blocks were already; {tidy}";
        }
    }
}
