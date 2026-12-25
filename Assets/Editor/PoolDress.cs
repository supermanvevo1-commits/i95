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
            return $"{done} pools finished, {already} blocks were already";
        }
    }
}
