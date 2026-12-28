using System.Collections.Generic;
using SurviveI95.Sim;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SurviveI95.Game
{
    /// <summary>
    /// Your seatbelt (7.6). A drive starts with it off, as you do when you get in: L buckles and unbuckles it. The chime rings for
    /// a few seconds once you're rolling and comes back now and then, and a red light stays on until you do. Without it a hard
    /// crash puts your driver through the windshield, and you watch from outside until R puts you back.
    /// </summary>
    public partial class PlayerCar
    {
        AudioSource chime; float ringFrom = -1f; GameObject hole;
        /// <summary>The red light on the dash.</summary>
        public bool BeltLight => !IsBike && !Sim.Belted && !InMenu && !OnFoot && !Sim.Ejected;
        const float RingFor = 6f, RingAgain = 45f;

        public void Buckle(bool on)
        {
            if (IsBike || Sim.Belted == on || Sim.Ejected) return; Sim.Belted = on; ringFrom = -1f; Flash(on ? "Seatbelt on" : "Seatbelt off"); GetComponent<GameAudio>()?.Click();
        }

        void UpdateBelt(Keyboard k)
        {
            if (k != null && !InMenu && !OnFoot && k.lKey.wasPressedThisFrame) Buckle(!Sim.Belted);
            Chime();
            if (IsBike) { if (hole != null) Destroy(hole); return; }
            if (Sim.Ejected && thrown == null) ThrowDriver();
            else if (!Sim.Ejected && thrown != null) { DropDoll(); if (hole != null) Destroy(hole); }
        }

        void Chime()
        {
            bool rolling = BeltLight && Mathf.Abs(Sim.Speed) > 3f && !Sim.Disabled; if (!rolling) { if (!BeltLight) ringFrom = -1f; if (chime != null && chime.isPlaying) chime.Stop(); return; }
            if (ringFrom < 0f) ringFrom = Time.time;
            if (chime == null) { chime = gameObject.AddComponent<AudioSource>(); chime.clip = MakeChime(); chime.loop = true; chime.spatialBlend = 0f; chime.playOnAwake = false; }
            chime.volume = Cockpit ? .2f : .09f; bool ring = Mathf.Repeat(Time.time - ringFrom, RingAgain) < RingFor; if (ring != chime.isPlaying) { if (ring) chime.Play(); else chime.Stop(); }
        }

        /// <summary>One soft bell a second.</summary>
        static AudioClip MakeChime()
        {
            const int Rate = 44100; var data = new float[Rate]; for (int i = 0; i < Rate; i++) { float t = i / (float)Rate; data[i] = (Mathf.Sin(2f * Mathf.PI * 784f * t) + .45f * Mathf.Sin(2f * Mathf.PI * 1568f * t) * Mathf.Exp(-t * 6f) + .2f * Mathf.Sin(2f * Mathf.PI * 2350f * t) * Mathf.Exp(-t * 12f)) * Mathf.Exp(-t * 4.5f) * Mathf.Clamp01(t / .003f) * Mathf.Clamp01((1f - t) / .02f) * .55f; }
            var clip = AudioClip.Create("BeltChime", Rate, 1, Rate, false); clip.SetData(data, 0); return clip;
        }

        void ThrowDriver()
        {
            var figure = Traffic != null ? Traffic.SeatedFigure : null; if (figure == null) return;
            var road = Sim.Current ?? Path; Vector3 fwd = road.Tangent(Sim.S), right = road.Right(Sim.S); var facing = transform.rotation;
            var at = transform.TransformPoint(cockpitEye + new Vector3(0f, -.2f, .55f)); var vel = fwd * Sim.EjectSpeedS + right * Sim.EjectSpeedLat + Vector3.up * Mathf.Clamp(1.6f + Mathf.Abs(Sim.EjectSpeedS) * .05f, 1.8f, 3.2f);
            thrown = RiderDoll.Throw(figure, ThrownBody.RootFor(figure, at, facing * ThrownBody.HeadFirst), facing * ThrownBody.HeadFirst, vel, ThrownBody.Tumble(transform.right, transform.forward, Mathf.Abs(Sim.EjectSpeedS), Sim.EjectSpeedLat >= 0f ? 1f : -1f), 1f, true);
            if (Driver != null && Driver.Who != null) thrown.Unseen(); // your own body goes with it (DriverBody)
            FollowGround(); Traffic.FromCar(thrown, this, road, Sim.S); ThrownBody.Burst(at, vel, facing); GetComponent<GameAudio>()?.Glass(at); BreakWindshield();
            Flash("You weren't wearing your seatbelt. R gets you back in, L buckles it.", 7f);
        }

        /// <summary>A sheet of cracks laid on your windshield where you went through. Found by looking for the glass ahead of the eyes.</summary>
        void BreakWindshield()
        {
            var on = rigBody != null ? rigBody : model; if (on == null) return; var from = transform.TransformPoint(cockpitEye); var hits = new List<Vector3>(); var glass = new List<(Vector3 a, Vector3 e1, Vector3 e2)>();
            foreach (var r in on.GetComponentsInChildren<MeshRenderer>()) { var f = r.GetComponent<MeshFilter>(); bool clear = false; foreach (var m in r.sharedMaterials) clear |= m != null && m.renderQueue >= 2900; if (!clear || f == null || f.sharedMesh == null || !f.sharedMesh.isReadable) continue; var mv = f.sharedMesh.vertices; var to = r.transform.localToWorldMatrix;
                for (int i = 0; i < mv.Length; i++) mv[i] = to.MultiplyPoint3x4(mv[i]);
                for (int sub = 0; sub < f.sharedMesh.subMeshCount; sub++) { var sm = r.sharedMaterials[Mathf.Min(sub, r.sharedMaterials.Length - 1)]; if (sm == null || sm.renderQueue < 2900) continue; var t = f.sharedMesh.GetTriangles(sub); for (int i = 0; i < t.Length; i += 3) { var a = mv[t[i]]; var off = transform.InverseTransformPoint(a) - cockpitEye; if (off.z > 0f && off.z < 1.9f && Mathf.Abs(off.x) < 1.4f && Mathf.Abs(off.y) < 1f) glass.Add((a, mv[t[i + 1]] - a, mv[t[i + 2]] - a)); } } }
            foreach (var aim in new[] { new Vector3(0f, .02f, 1f), new Vector3(.18f, .02f, 1f), new Vector3(0f, .22f, 1f) }) if (Through(glass, from, transform.TransformDirection(aim.normalized), out var p)) hits.Add(p);
            Vector3 mid, x, y;
            if (hits.Count == 3 && (hits[1] - hits[0]).magnitude < .6f && (hits[2] - hits[0]).magnitude < .8f) { mid = hits[0]; x = (hits[1] - hits[0]).normalized; y = hits[2] - hits[0]; y = (y - x * Vector3.Dot(x, y)).normalized; }
            else { mid = transform.TransformPoint(cockpitEye + new Vector3(0f, .0f, .62f)); x = transform.right; y = transform.TransformDirection(new Vector3(0f, .5f, -.86f)); }
            var n = Vector3.Cross(x, y); if (Vector3.Dot(n, transform.forward) < 0f) n = -n; bool found = hits.Count == 3;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>(); const int Around = 40, Out = 5; var shows = new List<bool>();
            for (int i = 0; i <= Around; i++) for (int j = 0; j <= Out; j++)
            {
                float a = i / (float)Around * Mathf.PI * 2f, inner = .27f * ThrownBody.Ragged(a), rim = Mathf.Min(.5f / Mathf.Max(.01f, Mathf.Abs(Mathf.Cos(a))), .3f / Mathf.Max(.01f, Mathf.Abs(Mathf.Sin(a)))), d = Mathf.Lerp(inner, Mathf.Max(inner, rim), j / (float)Out); var p = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d;
                var spot = mid + x * p.x + y * p.y; bool there = !found || Through(glass, from, (spot - from).normalized, out spot); shows.Add(there); v.Add(on.InverseTransformPoint(spot + n * .008f)); // on the glass itself, which curves, and nowhere past its edge
                uv.Add(p / ThrownBody.CrackSize + Vector2.one * .5f); }
            for (int i = 0; i < Around; i++) for (int j = 0; j < Out; j++) { int q = i * (Out + 1) + j; void Tri(int a, int b, int c) { if (shows[a] && shows[b] && shows[c]) tris.AddRange(new[] { a, b, c }); } Tri(q, q + 1, q + Out + 1); Tri(q + 1, q + Out + 2, q + Out + 1); }
            if (hole != null) Destroy(hole); hole = new GameObject("BrokenWindshield", typeof(MeshFilter), typeof(MeshRenderer)); hole.transform.SetParent(on, false);
            var mesh = new Mesh(); mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(tris, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds(); hole.GetComponent<MeshFilter>().sharedMesh = mesh; var shown = hole.GetComponent<MeshRenderer>(); shown.sharedMaterial = ThrownBody.Cracked(); shown.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        static bool Through(List<(Vector3 a, Vector3 e1, Vector3 e2)> glass, Vector3 from, Vector3 way, out Vector3 at)
        {
            float best = 2.5f;
            foreach (var (a, e1, e2) in glass)
            {
                var p = Vector3.Cross(way, e2); float det = Vector3.Dot(e1, p); if (Mathf.Abs(det) < 1e-9f) continue;
                var s = from - a; float u = Vector3.Dot(s, p) / det; if (u < 0f || u > 1f) continue; var q = Vector3.Cross(s, e1); float w = Vector3.Dot(way, q) / det; if (w < 0f || u + w > 1f) continue; float d = Vector3.Dot(e2, q) / det; if (d > .2f && d < best) best = d;
            }
            at = from + way * best; return best < 2.5f;
        }
    }
}
