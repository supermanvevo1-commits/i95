using System.Collections.Generic;
using UnityEngine;

namespace SurviveI95.Game
{
    /// <summary>
    /// The driver's door (2026-12-30). None of the car models came with one that opens, so it is cut out of the body when the car is
    /// put on: whole pieces that lie inside the door's outline go as they are, and what is one with the body is cut along the
    /// outline. The gap gets a dark frame, the door a lining, and it swings on its front edge.
    /// </summary>
    public class CarDoor : MonoBehaviour
    {
        /// <summary>The outline from the side, in meters from the driver's eye (z ahead, y up), going round it; how deep the door goes in, low down and at the glass.</summary>
        class Spec { public Vector2[] Line; public float Low = -.33f, High = -.13f, Belt = -.22f, Skin = -.47f; public bool Trim = true; }
        static readonly Dictionary<string, Spec> Specs = new Dictionary<string, Spec>
        {
            ["sedan"] = new Spec { Line = new[] { new Vector2(.90f, -.89f), new Vector2(.955f, -.25f), new Vector2(.62f, .0f), new Vector2(.33f, .145f), new Vector2(.05f, .188f), new Vector2(-.245f, .195f), new Vector2(-.25f, -.89f) } },
            ["sport_sedan"] = new Spec { Line = new[] { new Vector2(1.075f, -.95f), new Vector2(1.125f, -.27f), new Vector2(.70f, -.035f), new Vector2(.35f, .11f), new Vector2(.05f, .163f), new Vector2(-.10f, .175f), new Vector2(-.10f, -.95f) }, Skin = -.50f },
            ["muscle"] = new Spec { Line = new[] { new Vector2(1.05f, -.92f), new Vector2(1.06f, -.17f), new Vector2(.70f, -.02f), new Vector2(.35f, .115f), new Vector2(.0f, .145f), new Vector2(-.36f, .10f), new Vector2(-.40f, -.35f), new Vector2(-.20f, -.92f) }, Skin = -.50f },
            ["pickup"] = new Spec { Line = new[] { new Vector2(.965f, -1.0f), new Vector2(.965f, -.30f), new Vector2(.42f, .20f), new Vector2(-.36f, .25f), new Vector2(-.37f, -1.0f) }, Belt = -.30f, Skin = -.52f, Low = -.30f, High = -.27f },
            ["semi"] = new Spec { Line = new[] { new Vector2(.62f, -1.28f), new Vector2(.62f, .40f), new Vector2(-.17f, .40f), new Vector2(-.17f, -1.28f) }, Belt = -.50f, Skin = -.50f, Low = -.30f, High = -.30f },
        };
        public Transform Pivot { get; private set; } Spec spec; Vector3 eye; float shown;
        /// <summary>How far open: 0 shut, 1 as far as it goes.</summary>
        public float Open { get => shown; set { shown = Mathf.Clamp01(value); if (Pivot != null) Pivot.localRotation = rest * Quaternion.AngleAxis(shown * 64f, Vector3.up); } }
        Quaternion rest;
        /// <summary>The back edge of the door at hand height, in the car's space: what a hand pulls and pushes.</summary>
        public Vector3 Edge(Transform car, float high) => car.InverseTransformPoint(Pivot.TransformPoint(new Vector3(-.02f, Mathf.Clamp(high - eye.y, spec.Line[0].y + .12f, spec.Belt - .03f), Back - Front + .08f)));
        /// <summary>The pull on its inside.</summary>
        public Vector3 Inside(Transform car) => car.InverseTransformPoint(Pivot.TransformPoint(new Vector3(spec.Low - spec.Skin, spec.Belt - .10f, Back - Front + .40f)));
        float Front => spec.Line[0].x; float Back => spec.Line[spec.Line.Length - 1].x; public int Pieces { get; private set; } public int CutThrough { get; private set; }

        public static CarDoor Cut(PlayerCar car, Transform root, string id)
        {
            if (root == null || !Specs.TryGetValue(id, out var spec)) return null; var d = root.gameObject.AddComponent<CarDoor>(); d.spec = spec; d.eye = car.Eye; d.Make(car.transform, root); return d;
        }

        bool Within(Vector2 p, float slack) { var l = spec.Line; int n = l.Length; for (int i = 0; i < n; i++) { var a = l[i]; var b = l[(i + 1) % n]; var e = (b - a).normalized; if ((p.x - a.x) * e.y - (p.y - a.y) * e.x > slack) return false; } return true; } // the line goes up the front, back over the top and down
        float Inner(float y) => y > spec.Belt ? spec.High : spec.Low;

        void Make(Transform car, Transform root)
        {
            Pivot = new GameObject("DriverDoor").transform; Pivot.SetParent(root, false); Pivot.position = car.TransformPoint(eye + new Vector3(spec.Skin + .04f, 0f, Front)); Pivot.rotation = car.rotation; rest = Pivot.localRotation;
            Vector2 lo = spec.Line[0], hi = lo; foreach (var p in spec.Line) { lo = Vector2.Min(lo, p); hi = Vector2.Max(hi, p); } var toEye = Matrix4x4.Translate(-eye) * car.worldToLocalMatrix;
            foreach (var f in root.GetComponentsInChildren<MeshFilter>(true))
            {
                var r = f.GetComponent<MeshRenderer>(); if (r == null || f.sharedMesh == null || f.transform.IsChildOf(Pivot) || f.name.StartsWith("Gauge") || f.transform.name == "SteeringWheel") continue; string low = f.name.ToLowerInvariant(); if (low.Contains("steering") || low.Contains("needle") || low.Contains("shifter")) continue;
                var M = toEye * f.transform.localToWorldMatrix; var b = f.sharedMesh.bounds; Vector3 a0 = Vector3.positiveInfinity, a1 = Vector3.negativeInfinity; for (int i = 0; i < 8; i++) { var p = M.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1))); a0 = Vector3.Min(a0, p); a1 = Vector3.Max(a1, p); }
                if (a0.x > spec.High || a1.z < lo.x || a0.z > hi.x || a1.y < lo.y || a0.y > hi.y) continue;
                // A mirror's glass (it carries a camera's picture) goes with the door as it is.
                if (low.StartsWith("mirror_l") || a1.x < spec.High && a0.z > lo.x - .1f && a1.z < hi.x + .1f && a0.y > lo.y && a1.y < hi.y && (a1 - a0).magnitude < .5f) { f.transform.SetParent(Pivot, true); Pieces++; continue; }
                if (f.sharedMesh.isReadable) Split(f, r, M, lo, hi);
            }
            if (Pieces == 0) { Destroy(Pivot.gameObject); Pivot = null; return; }
            Frame(root, car); if (spec.Trim) Lining();
        }

        struct Corner { public Vector3 P, N; public Vector2 U; public Vector4 T; }
        static Corner Mix(Corner a, Corner b, float k) => new Corner { P = Vector3.Lerp(a.P, b.P, k), N = (Vector3.Lerp(a.N, b.N, k) + a.N * 1e-4f).normalized, U = Vector2.Lerp(a.U, b.U, k), T = new Vector4(Mathf.Lerp(a.T.x, b.T.x, k), Mathf.Lerp(a.T.y, b.T.y, k), Mathf.Lerp(a.T.z, b.T.z, k), a.T.w) };

        void Split(MeshFilter f, MeshRenderer r, Matrix4x4 M, Vector2 lo, Vector2 hi)
        {
            var src = f.sharedMesh; var v = src.vertices; var n = src.normals; var u = src.uv; var g = src.tangents; int count = v.Length; var at = new Vector3[count]; var near = new bool[count]; var room = new bool[count];
            for (int i = 0; i < count; i++) { var p = at[i] = M.MultiplyPoint3x4(v[i]); near[i] = p.x < .05f && p.z > lo.x - .35f && p.z < hi.x + .35f && p.y > lo.y - .35f && p.y < hi.y + .35f; room[i] = p.x < spec.High + .06f && p.z > lo.x - .045f && p.z < hi.x + .06f && p.y > lo.y - .06f && p.y < hi.y + .05f; }
            // Which corners belong together: the same place, or joined by a triangle. A piece with any corner out of the door's room stays on the car.
            var group = new int[count]; for (int i = 0; i < count; i++) group[i] = i; int Find(int i) { while (group[i] != i) i = group[i] = group[group[i]]; return i; } void Join(int a, int b) { a = Find(a); b = Find(b); if (a != b) group[a] = b; }
            var places = new Dictionary<Vector3Int, int>(); for (int i = 0; i < count; i++) if (near[i]) { var k = Vector3Int.RoundToInt(at[i] * 2500f); if (places.TryGetValue(k, out int o)) Join(i, o); else places[k] = i; }
            var tris = new List<int[]>(); for (int s = 0; s < src.subMeshCount; s++) { var t = src.GetTriangles(s); tris.Add(t); for (int i = 0; i < t.Length; i += 3) if (near[t[i]] || near[t[i + 1]] || near[t[i + 2]]) { Join(t[i], t[i + 1]); Join(t[i], t[i + 2]); } }
            var stays = new HashSet<int>(); var mid = new Dictionary<int, (Vector2 sum, int n, float inner)>(); for (int i = 0; i < count; i++) { int k = Find(i); if (!near[i] || !room[i]) { if (near[i] || group[i] != i || k != i) stays.Add(k); if (!near[i]) stays.Add(k); } else { mid.TryGetValue(k, out var q); mid[k] = (q.sum + new Vector2(at[i].z, at[i].y), q.n + 1, q.n == 0 ? at[i].x : Mathf.Max(q.inner, at[i].x)); } }
            bool Whole(int i) { int k = Find(i); return !stays.Contains(k) && mid.TryGetValue(k, out var q) && Within(q.sum / q.n, .03f); }

            Corner C(int i) => new Corner { P = v[i], N = n.Length > 0 ? n[i] : Vector3.up, U = u.Length > 0 ? u[i] : Vector2.zero, T = g.Length > 0 ? g[i] : new Vector4(1f, 0f, 0f, 1f) };
            var door = new List<List<Corner>>(); var mats = new List<Material>(); var body = new List<List<int>>(); var extra = new List<Corner>(); bool any = false;
            for (int s = 0; s < tris.Count; s++)
            {
                var t = tris[s]; var keep = new List<int>(t.Length); var take = new List<Corner>();
                for (int i = 0; i < t.Length; i += 3)
                {
                    int a = t[i], b = t[i + 1], c = t[i + 2]; if (!near[a] && !near[b] && !near[c]) { keep.Add(a); keep.Add(b); keep.Add(c); continue; } if (Whole(a)) { take.Add(C(a)); take.Add(C(b)); take.Add(C(c)); continue; }
                    Vector3 pa = at[a], pb = at[b], pc = at[c]; float x = Mathf.Max(pa.x, pb.x, pc.x), y = (pa.y + pb.y + pc.y) / 3f; float z0 = Mathf.Min(pa.z, pb.z, pc.z), z1 = Mathf.Max(pa.z, pb.z, pc.z), y0 = Mathf.Min(pa.y, pb.y, pc.y), y1 = Mathf.Max(pa.y, pb.y, pc.y);
                    if (x > Inner(y) || z1 < lo.x || z0 > hi.x || y1 < lo.y || y0 > hi.y) { keep.Add(a); keep.Add(b); keep.Add(c); continue; }
                    // Cut along each side of the outline in turn: what falls outside goes back on the car.
                    var poly = new List<Corner> { C(a), C(b), C(c) }; var outside = new List<List<Corner>>(); var l = spec.Line;
                    for (int e = 0; e < l.Length && poly.Count > 2; e++)
                    {
                        var p0 = l[e]; var way = (l[(e + 1) % l.Length] - p0).normalized; float Off(Corner q) { var w = M.MultiplyPoint3x4(q.P); return (w.z - p0.x) * way.y - (w.y - p0.y) * way.x; }
                        var inn = new List<Corner>(); var outt = new List<Corner>(); for (int k = 0; k < poly.Count; k++) { var q0 = poly[k]; var q1 = poly[(k + 1) % poly.Count]; float d0 = Off(q0), d1 = Off(q1); if (d0 <= 0f) inn.Add(q0); if (d0 >= 0f) outt.Add(q0); if (d0 < 0f && d1 > 0f || d0 > 0f && d1 < 0f) { var m = Mix(q0, q1, d0 / (d0 - d1)); inn.Add(m); outt.Add(m); } }
                        if (outt.Count > 2 && inn.Count < 3) { outside.Add(poly); poly = new List<Corner>(); break; } if (outt.Count > 2) outside.Add(outt); poly = inn;
                    }
                    if (poly.Count < 3) { keep.Add(a); keep.Add(b); keep.Add(c); continue; }
                    CutThrough++; for (int k = 1; k + 1 < poly.Count; k++) { take.Add(poly[0]); take.Add(poly[k]); take.Add(poly[k + 1]); } foreach (var o in outside) { int at0 = count + extra.Count; extra.AddRange(o); for (int k = 1; k + 1 < o.Count; k++) { keep.Add(at0); keep.Add(at0 + k); keep.Add(at0 + k + 1); } }
                }
                body.Add(keep); if (take.Count > 0) { any = true; door.Add(take); mats.Add(r.sharedMaterials[Mathf.Min(s, r.sharedMaterials.Length - 1)]); }
            }
            if (!any) return; Pieces++;
            // The car's own mesh, a copy, with the hole in it.
            var V = new List<Vector3>(v); var N = new List<Vector3>(n); var U = new List<Vector2>(u); var T = new List<Vector4>(g); var K = new List<Color>(src.colors); var U2 = new List<Vector2>(src.uv2); bool tinted = K.Count > 0, second = U2.Count > 0;
            foreach (var q in extra) { V.Add(q.P); if (n.Length > 0) N.Add(q.N); if (u.Length > 0) U.Add(q.U); if (g.Length > 0) T.Add(q.T); if (tinted) K.Add(K[0]); if (second) U2.Add(q.U); }
            var hole = new Mesh { name = src.name + "_open", indexFormat = V.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : src.indexFormat }; hole.SetVertices(V); if (N.Count > 0) hole.SetNormals(N); if (U.Count > 0) hole.SetUVs(0, U); if (T.Count > 0) hole.SetTangents(T); if (tinted) hole.SetColors(K); if (second) hole.SetUVs(1, U2);
            hole.subMeshCount = body.Count; for (int s = 0; s < body.Count; s++) hole.SetTriangles(body[s], s, false); hole.bounds = src.bounds; f.sharedMesh = hole;
            var part = new GameObject(f.name); part.transform.SetParent(Pivot, false); part.transform.SetPositionAndRotation(f.transform.position, f.transform.rotation); var ls = f.transform.lossyScale; var ps = Pivot.lossyScale; part.transform.localScale = new Vector3(ls.x / ps.x, ls.y / ps.y, ls.z / ps.z);
            var mesh = new Mesh { name = "Door_" + f.name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; var DV = new List<Vector3>(); var DN = new List<Vector3>(); var DU = new List<Vector2>(); var DT = new List<Vector4>(); foreach (var list in door) foreach (var q in list) { DV.Add(q.P); DN.Add(q.N); DU.Add(q.U); DT.Add(q.T); }
            mesh.SetVertices(DV); mesh.SetNormals(DN); mesh.SetUVs(0, DU); mesh.SetTangents(DT); mesh.subMeshCount = door.Count; int from = 0; for (int s = 0; s < door.Count; s++) { var t = new int[door[s].Count]; for (int i = 0; i < t.Length; i++) t[i] = from + i; from += t.Length; mesh.SetTriangles(t, s, false); } mesh.RecalculateBounds();
            part.AddComponent<MeshFilter>().sharedMesh = mesh; var pr = part.AddComponent<MeshRenderer>(); pr.sharedMaterials = mats.ToArray(); pr.renderingLayerMask = r.renderingLayerMask; pr.shadowCastingMode = r.shadowCastingMode;
        }

        static Material dark, soft;
        /// <summary>Four corners a sheet, seen from both sides: each side has corners of its own, or its light cancels out.</summary>
        static Mesh Sheets(List<Vector3> q) { var v = new List<Vector3>(); var t = new List<int>(); for (int i = 0; i + 3 < q.Count; i += 4) { if (Vector3.Cross(q[i + 1] - q[i], q[i + 3] - q[i]).sqrMagnitude < 1e-9f) continue; int a = v.Count; for (int k = 0; k < 4; k++) v.Add(q[i + k]); for (int k = 3; k >= 0; k--) v.Add(q[i + k]); foreach (int o in new[] { a, a + 4 }) t.AddRange(new[] { o, o + 1, o + 2, o, o + 2, o + 3 }); } var m = new Mesh { name = "DoorTrim" }; m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds(); return m; }
        static void Kit() { if (dark != null) return; dark = new Material(Shader.Find("Universal Render Pipeline/Lit")); dark.SetColor("_BaseColor", new Color(.018f, .018f, .02f)); dark.SetFloat("_Smoothness", .3f); soft = new Material(dark); soft.SetColor("_BaseColor", new Color(.045f, .045f, .048f)); soft.SetFloat("_Smoothness", .22f); }
        void Show(string name, Transform on, List<Vector3> v, Material m) { var g = new GameObject(name); g.transform.SetParent(on, false); g.AddComponent<MeshFilter>().sharedMesh = Sheets(v); g.AddComponent<MeshRenderer>().sharedMaterial = m; }

        // The way in: a dark frame round the hole, as deep as the door is thick.
        void Frame(Transform root, Transform car)
        {
            Kit(); var v = new List<Vector3>(); var l = spec.Line; Vector3 P(Vector2 q, float x) => root.InverseTransformPoint(car.TransformPoint(eye + new Vector3(x, q.y, q.x)));
            for (int i = 0; i < l.Length; i++) { var a = l[i]; var b = l[(i + 1) % l.Length]; if (Mathf.Max(a.y, b.y) > spec.Belt + .05f && Mathf.Min(a.y, b.y) > spec.Belt - .1f) continue; float ta = Mathf.Min(a.y, spec.Belt), tb = Mathf.Min(b.y, spec.Belt); a = new Vector2(a.x, ta); b = new Vector2(b.x, tb); v.Add(P(a, spec.Skin + .035f)); v.Add(P(b, spec.Skin + .035f)); v.Add(P(b, spec.Low - .01f)); v.Add(P(a, spec.Low - .01f)); }
            Show("DoorFrame", root, v, dark);
        }

        // The door's inside, for models that never had one: a panel, an armrest and a pull, and the edge you see as it opens.
        void Lining()
        {
            var v = new List<Vector3>(); var l = spec.Line; float back = Back, front = Front, bottom = l[0].y, belt = spec.Belt; Vector3 Q(float z, float y, float x) => new Vector3(x - spec.Skin - .04f, y, z - front); float skin = spec.Skin + .03f, face = spec.Low - .035f;
            void Slab(float z0, float z1, float y0, float y1, float x0, float x1) { var c = new[] { Q(z0, y0, x0), Q(z1, y0, x0), Q(z1, y1, x0), Q(z0, y1, x0), Q(z0, y0, x1), Q(z1, y0, x1), Q(z1, y1, x1), Q(z0, y1, x1) }; foreach (var q in new[] { new[] { 4, 5, 6, 7 }, new[] { 0, 3, 7, 4 }, new[] { 1, 2, 6, 5 }, new[] { 3, 2, 6, 7 }, new[] { 0, 1, 5, 4 } }) foreach (int i in q) v.Add(c[i]); }
            Slab(Mathf.Max(back, l[l.Length - 1].x) + .02f, front - .03f, bottom + .03f, belt - .02f, skin, face); Show("DoorPanel", Pivot, v, dark); v.Clear(); Slab(back + .12f, front - .42f, belt - .22f, belt - .17f, face, face + .055f); Slab(back + .30f, back + .42f, belt - .12f, belt - .09f, face, face + .03f); Show("DoorRest", Pivot, v, soft);
        }
        public string Status() => Pivot == null ? "no door" : $"door from {Pieces} pieces, {CutThrough} triangles cut, open {shown:F2}";
    }
}
