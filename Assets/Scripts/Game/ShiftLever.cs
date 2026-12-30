using System.Collections.Generic;
using UnityEngine;

namespace SurviveI95.Game
{
    /// <summary>
    /// The automatic's lever on the console (7c.3). The family sedan's is part of its model and the semi's is on its floor; the other
    /// cars came without one, so theirs is made here: a boot, a shaft, a knob to fit the car, and P R N D beside it with the gear
    /// you're in lit. It leans from P (away from you) to D as the gate moves, and Knob is where a hand takes hold of it.
    /// </summary>
    public class ShiftLever : MonoBehaviour
    {
        /// <summary>Where the lever comes out of the console from the driver's eye (x right, y up, z ahead, measured on each model with
        /// cabinprobe), how long it is, how far it leans back at rest, and its knob: "slab", "ball" or "truck". Made: false where the model has its own.</summary>
        class Spec { public Vector3 At; public float Tall, Lean = 8f, Top = .024f, LettersX = .062f; public string Knob = "slab"; public bool Made = true; /* the model has one, part of its body: cut out of it between these corners so it can move */ public Bounds? Cut; }
        static readonly Dictionary<string, Spec> Specs = new Dictionary<string, Spec>
        {
            ["sport_sedan"] = new Spec { At = new Vector3(.372f, -.549f, .415f), Tall = .098f, Knob = "slab" },
            ["muscle"] = new Spec { At = new Vector3(.372f, -.512f, .505f), Tall = .125f, Knob = "ball", Lean = 14f, LettersX = .058f },
            ["pickup"] = new Spec { At = new Vector3(.510f, -.795f, .645f), Tall = .150f, Lean = 0f, Cut = new Bounds(new Vector3(.510f, -.703f, .660f), new Vector3(.062f, .176f, .130f)) },
            ["semi"] = new Spec { At = new Vector3(.425f, -.555f, .375f), Tall = 0f, Made = false }, // the top of the one on its floor
        };
        static readonly string Gears = "PRND"; static readonly float[] Tilt = { 13f, 5f, 0f, -9f }; // degrees ahead of its rest at each gear

        PlayerCar car; string fittedFor; Spec spec; Transform holder, pivot, top; readonly TextMesh[] letters = new TextMesh[4]; float tilt = 13f;
        static Material leather, chrome, black, ink;

        public void Init(PlayerCar owner) { car = owner; }
        /// <summary>This car's lever is made here, or known here. False: the scene's family sedan, whose lever is its own part.</summary>
        public bool Has => spec != null;
        /// <summary>The top of the knob, in car space.</summary>
        public Vector3 Knob { get { if (spec == null) return car.Eye; if (top == null) return car.Eye + spec.At; return car.IsRig && car.RigBody != null ? car.RigBody.InverseTransformPoint(top.position) : car.BodySpace.inverse.MultiplyPoint3x4(top.position); } }
        /// <summary>The way the shaft points, in car space.</summary>
        public Vector3 Up => pivot == null ? Vector3.up : car.BodySpace.inverse.MultiplyVector(pivot.up).normalized;

        /// <summary>Called as the gate moves: how far from P (0) to D (3), with the stops between.</summary>
        public void Move(float gear, char shown)
        {
            if (pivot == null) return; int a = Mathf.Clamp(Mathf.FloorToInt(gear), 0, 2); tilt = Mathf.Lerp(Tilt[a], Tilt[a + 1], gear - a);
            pivot.localRotation = Quaternion.Euler(-spec.Lean + tilt * (spec.Cut != null ? .55f : 1f), 0f, 0f); for (int i = 0; i < 4; i++) if (letters[i] != null) letters[i].color = Gears[i] == shown ? (shown == 'R' ? new Color(1f, .32f, .2f) : new Color(1f, .97f, .9f)) : new Color(.42f, .43f, .45f);
        }

        public void Fit()
        {
            string want = car.Sim.IsBike ? "#bike" : car.VehicleId; if (want == fittedFor && (spec == null || !spec.Made || holder != null)) return;
            fittedFor = want; if (holder != null) Destroy(holder.gameObject); holder = pivot = top = null; Specs.TryGetValue(want, out spec); if (spec == null || !spec.Made) return;
            if (leather == null)
            {
                Material M(Color c, float smooth, float metal) { var m = new Material(Shader.Find("Universal Render Pipeline/Lit")); m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal); return m; }
                leather = M(new Color(.030f, .029f, .029f), .34f, 0f); chrome = M(new Color(.62f, .63f, .65f), .78f, 1f); black = M(new Color(.012f, .012f, .014f), .72f, 0f);
            }
            holder = new GameObject("ShiftLever").transform; car.Dash.Seat(holder, car.Eye + spec.At, Quaternion.identity);
            if (spec.Cut is Bounds cut) { CutOut(cut); return; }
            // The plate it moves in, its bright edge, and the folded boot.
            float px = .040f, pz = .072f; Part("Trim", Slab(px + .004f, .0035f, pz + .004f, .014f), chrome, holder, Vector3.zero, Quaternion.identity); Part("Plate", Slab(px, .005f, pz, .011f), black, holder, Vector3.zero, Quaternion.identity);
            pivot = new GameObject("Lever").transform; pivot.SetParent(holder, false); pivot.localRotation = Quaternion.Euler(-spec.Lean + tilt, 0f, 0f); float h = spec.Tall;
            float boot = Mathf.Min(.075f, h * .55f); Part("Boot", Lathe(4, new[] { (.034f, -.004f), (.031f, boot * .18f), (.0325f, boot * .26f), (.024f, boot * .5f), (.0255f, boot * .58f), (.0165f, boot * .84f), (.0135f, boot) }, 1.25f), leather, pivot, Vector3.zero, Quaternion.identity);
            Part("Shaft", Lathe(14, new[] { (.0062f, 0f), (.0062f, h - .02f) }), chrome, pivot, Vector3.zero, Quaternion.identity); Part("Collar", Lathe(18, new[] { (.0095f, 0f), (.0115f, .004f), (.0115f, .010f), (.0095f, .013f) }), chrome, pivot, new Vector3(0f, h - .046f, 0f), Quaternion.identity);
            if (spec.Knob == "ball") { Part("Knob", Ball(.0245f), leather, pivot, new Vector3(0f, h - .016f, 0f), Quaternion.identity); Part("Cap", Lathe(20, new[] { (.0115f, 0f), (.0100f, .0022f), (.0001f, .0028f) }), chrome, pivot, new Vector3(0f, h + .0062f, 0f), Quaternion.identity); }
            else
            {
                // A grip a palm can sit on: wider ahead than behind, with a bright band and the release button on the driver's side.
                bool truck = spec.Knob == "truck"; float w = truck ? .0235f : .021f, l = truck ? .036f : .033f, t = truck ? .042f : .036f; Part("Knob", Slab(w, t, l, .013f, .010f), leather, pivot, new Vector3(0f, h - t, 0f), Quaternion.Euler(-7f, 0f, 0f));
                Part("Band", Slab(w + .0008f, .0035f, l + .0008f, .0135f), chrome, pivot, new Vector3(0f, h - t * .80f, 0f), Quaternion.Euler(-7f, 0f, 0f)); Part("Button", Slab(.003f, .013f, .009f, .003f), chrome, pivot, new Vector3(-w - .0006f, h - t * .55f, .006f), Quaternion.identity);
            }
            top = new GameObject("Top").transform; top.SetParent(pivot, false); top.localPosition = new Vector3(0f, h, 0f);
            // P R N D on the driver's side of the plate, read from the seat.
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); if (ink == null) { var sign = Shader.Find("SurviveI95/SignText"); if (sign != null) ink = new Material(sign) { mainTexture = font.material.mainTexture }; }
            Part("Strip", Slab(.010f, .004f, .052f, .004f), black, holder, new Vector3(-spec.LettersX, 0f, 0f), Quaternion.identity);
            for (int i = 0; i < 4; i++)
            {
                var g = new GameObject("Gear" + Gears[i]); g.transform.SetParent(holder, false); g.transform.localPosition = new Vector3(-spec.LettersX, .0058f, .036f - i * .024f); g.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); g.transform.localScale = Vector3.one * .0021f;
                var x = g.AddComponent<TextMesh>(); x.font = font; x.text = Gears[i].ToString(); x.fontSize = 60; x.fontStyle = FontStyle.Bold; x.anchor = TextAnchor.MiddleCenter; x.alignment = TextAlignment.Center; var r = g.GetComponent<MeshRenderer>(); r.sharedMaterial = ink != null ? ink : font.material; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; letters[i] = x;
            }
        }

        void CutOut(Bounds box)
        {
            pivot = new GameObject("Lever").transform; pivot.SetParent(holder, false); top = new GameObject("Top").transform; top.SetParent(pivot, false); float high = -9f, ahead = 0f;
            foreach (var f in car.BodyRoot.GetComponentsInChildren<MeshFilter>())
            {
                var r = f.GetComponent<MeshRenderer>(); if (f.transform.IsChildOf(holder) || r == null || f.sharedMesh == null || !f.sharedMesh.isReadable) continue; var near = r.bounds; near.Expand(.1f); if (!near.Contains(holder.TransformPoint(box.center - spec.At))) continue;
                var toCar = Matrix4x4.Translate(-car.Eye) * car.BodySpace.inverse * f.transform.localToWorldMatrix; var v = f.sharedMesh.vertices; var inside = new bool[v.Length]; bool any = false; for (int i = 0; i < v.Length; i++) any |= inside[i] = box.Contains(toCar.MultiplyPoint3x4(v[i])); if (!any) continue;
                var m = f.mesh; var parts = new List<List<int>>(); var mats = new List<Material>(); int taken = 0;
                for (int sub = 0; sub < m.subMeshCount; sub++)
                {
                    var t = m.GetTriangles(sub); var keep = new List<int>(t.Length); var cut = new List<int>(); for (int i = 0; i < t.Length; i += 3) { var to = inside[t[i]] && inside[t[i + 1]] && inside[t[i + 2]] ? cut : keep; to.Add(t[i]); to.Add(t[i + 1]); to.Add(t[i + 2]); }
                    if (cut.Count == 0) continue; m.SetTriangles(keep, sub, false); parts.Add(cut); mats.Add(r.sharedMaterials[Mathf.Min(sub, r.sharedMaterials.Length - 1)]); taken += cut.Count / 3;
                }
                if (taken == 0) continue;
                // Only the points it uses, about its own pivot.
                var n = m.normals; var u = m.uv; var g = m.tangents; var map = new Dictionary<int, int>(); var nv = new List<Vector3>(); var nn = new List<Vector3>(); var nu = new List<Vector2>(); var ng = new List<Vector4>(); var toPivot = Matrix4x4.Translate(-spec.At) * toCar;
                foreach (var list in parts) for (int i = 0; i < list.Count; i++) { int o = list[i]; if (!map.TryGetValue(o, out int at)) { map[o] = at = nv.Count; var p = toPivot.MultiplyPoint3x4(v[o]); nv.Add(p); if (p.y > high) { high = p.y; ahead = p.z; } if (n.Length > 0) nn.Add(toPivot.MultiplyVector(n[o]).normalized); if (u.Length > 0) nu.Add(u[o]); if (g.Length > 0) { var w = toPivot.MultiplyVector(g[o]).normalized; ng.Add(new Vector4(w.x, w.y, w.z, g[o].w)); } } list[i] = at; }
                var lever = new Mesh { name = "Lever" }; lever.SetVertices(nv); if (nn.Count > 0) lever.SetNormals(nn); if (nu.Count > 0) lever.SetUVs(0, nu); if (ng.Count > 0) lever.SetTangents(ng); lever.subMeshCount = parts.Count; for (int i = 0; i < parts.Count; i++) lever.SetTriangles(parts[i], i); lever.RecalculateBounds();
                var part = new GameObject("Own"); part.transform.SetParent(pivot, false); part.AddComponent<MeshFilter>().sharedMesh = lever; var pr = part.AddComponent<MeshRenderer>(); pr.sharedMaterials = mats.ToArray(); pr.renderingLayerMask = r.renderingLayerMask;
            }
            top.localPosition = high > 0f ? new Vector3(0f, high, ahead - .012f) : new Vector3(0f, spec.Tall, .03f);
        }

        void Part(string name, Mesh mesh, Material mat, Transform on, Vector3 at, Quaternion turn)
        {
            var g = new GameObject(name); g.transform.SetParent(on, false); g.transform.localPosition = at; g.transform.localRotation = turn; g.AddComponent<MeshFilter>().sharedMesh = mesh; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.renderingLayerMask |= 1u << 7;
        }

        // ---- shapes
        /// <summary>A shape turned on a lathe: radius and height from the bottom up. square: how much it bulges to its corners when it has only four sides.</summary>
        static Mesh Lathe(int sides, (float r, float y)[] rows, float square = 1f)
        {
            int n = sides == 4 ? 32 : sides; var v = new List<Vector3>(); var t = new List<int>();
            foreach (var (r, y) in rows) for (int i = 0; i <= n; i++) { float a = i * 2f * Mathf.PI / n, c = Mathf.Cos(a), s = Mathf.Sin(a), k = sides == 4 ? Mathf.Lerp(1f, 1f / Mathf.Max(Mathf.Abs(c), Mathf.Abs(s)), .55f) : 1f; v.Add(new Vector3(c * r * k, y, s * r * k * square)); }
            for (int j = 0; j + 1 < rows.Length; j++) for (int i = 0; i < n; i++) { int q = j * (n + 1) + i; t.AddRange(new[] { q, q + n + 1, q + 1, q + 1, q + n + 1, q + n + 2 }); }
            return Done(v, t);
        }
        static Mesh Ball(float r) { var rows = new (float, float)[13]; for (int i = 0; i < 13; i++) { float a = Mathf.Lerp(-78f, 90f, i / 12f) * Mathf.Deg2Rad; rows[i] = (Mathf.Max(.0001f, Mathf.Cos(a) * r), Mathf.Sin(a) * r); } return Lathe(28, rows); }
        /// <summary>A block with rounded corners seen from above and a softened top edge: half width, height, half length, corner, how far the top draws in.</summary>
        static Mesh Slab(float hx, float high, float hz, float corner, float soft = .001f)
        {
            var v = new List<Vector3>(); var t = new List<int>(); const int C = 6; int n = C * 4; corner = Mathf.Min(corner, hx * .98f, hz * .98f);
            void Ring(float inset, float y) { for (int q = 0; q < 4; q++) for (int i = 0; i < C; i++) { float a = (q * 90f + i * 90f / (C - 1)) * Mathf.Deg2Rad, cx = (q == 0 || q == 3 ? 1f : -1f) * (hx - corner), cz = (q < 2 ? 1f : -1f) * (hz - corner), r = Mathf.Max(.0004f, corner - inset); v.Add(new Vector3(cx + Mathf.Cos(a) * r, y, cz + Mathf.Sin(a) * r)); } }
            int rings = 0; Ring(soft * .35f, 0f); rings++; Ring(0f, high * .22f); rings++; for (int i = 0; i <= 4; i++) { float a = i * 22.5f * Mathf.Deg2Rad; Ring(soft * (1f - Mathf.Cos(a)), high - soft + Mathf.Sin(a) * soft); rings++; }
            for (int j = 0; j + 1 < rings; j++) for (int i = 0; i < n; i++) { int a = j * n + i, b = j * n + (i + 1) % n; t.AddRange(new[] { a, a + n, b, b, a + n, b + n }); }
            int mid = v.Count; v.Add(new Vector3(0f, high, 0f)); int last = (rings - 1) * n; for (int i = 0; i < n; i++) t.AddRange(new[] { last + i, mid, last + (i + 1) % n }); return Done(v, t);
        }
        static Mesh Done(List<Vector3> v, List<int> t) { var m = new Mesh { name = "Lever" }; m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds(); return m; }
    }
}
