using System.Collections.Generic;
using UnityEngine;

namespace SurviveI95.Game
{
    /// <summary>
    /// An animal (2026-12-30), drawn from its bones every frame: a spine of rings, legs with real joints, a tail with a mind of its
    /// own. One mesh, about a thousand corners, its coat painted here. Cats of four colors, green iguanas, white ibis; an alligator,
    /// if you're lucky; a Florida panther, if you're very lucky. No model files: nobody else's animal.
    /// </summary>
    public class Critter
    {
        public enum Kind { Cat, Iguana, Ibis, Gator, Panther }
        public readonly Kind What; public readonly GameObject Root; public float Scale;
        /// <summary>How it moves now: speed m/s; walked so far; sitting 0-1; head turned (degrees right) and up; pecking or bobbing 0-1; frightened 0-1.</summary>
        public float Speed, Walked, Sit, Look, Up, Bob, Fear; float sit, look, up, bob, fear, phase, seed;
        readonly Mesh mesh; readonly List<Vector3> v = new List<Vector3>(); readonly List<Vector2> u = new List<Vector2>(); readonly List<int> t = new List<int>(); bool built; const int Sides = 10;
        struct Ring { public Vector3 At; public float X, Y; public Ring(float x, float y, float z, float rx, float ry) { At = new Vector3(x, y, z); X = rx; Y = ry; } }

        public Critter(Kind what, int look, Transform on)
        {
            What = what; seed = look * 1.7f; Root = new GameObject(what.ToString()); Root.transform.SetParent(on, false); mesh = new Mesh { name = "Critter" }; mesh.MarkDynamic(); Root.AddComponent<MeshFilter>().sharedMesh = mesh; var r = Root.AddComponent<MeshRenderer>(); r.sharedMaterials = new[] { Coat(what, look), Trim(what) }; Scale = what == Kind.Panther ? 2.55f : what == Kind.Gator ? 2.5f : what == Kind.Cat ? 1f + .05f * (look % 3) : what == Kind.Iguana ? .85f + .12f * (look % 4) : 1f; Root.transform.localScale = Vector3.one * Scale;
        }

        // ---------------------------------------------------------------- one frame
        readonly List<int> t2 = new List<int>();
        public void Pose(float dt)
        {
            float e = 1f - Mathf.Exp(-dt * 6f); sit = Mathf.Lerp(sit, Sit, e); look = Mathf.Lerp(look, Look, e); up = Mathf.Lerp(up, Up, e); bob = Mathf.Lerp(bob, Bob, e); fear = Mathf.Lerp(fear, Fear, e); v.Clear(); u.Clear(); if (!built) { t.Clear(); t2.Clear(); } float now = Time.time + seed;
            switch (What) { case Kind.Cat: case Kind.Panther: Cat(now); break; case Kind.Iguana: case Kind.Gator: Lizard(now); break; default: Ibis(now); break; }
            mesh.SetVertices(v); if (!built) { mesh.SetUVs(0, u); mesh.subMeshCount = 2; mesh.SetTriangles(t, 0); mesh.SetTriangles(t2, 1); built = true; } mesh.RecalculateNormals(); mesh.RecalculateBounds();
        }

        /// <summary>A skin over rings. along: which stretch of the coat's picture it wears (0 the tail, 1 the nose).</summary>
        void Skin(IList<Ring> r, float from, float to, bool trim = false)
        {
            int b = v.Count, n = r.Count; for (int i = 0; i < n; i++) { var way = (i == 0 ? r[1].At - r[0].At : i == n - 1 ? r[i].At - r[i - 1].At : r[i + 1].At - r[i - 1].At).normalized; var side = Vector3.Cross(Mathf.Abs(way.y) > .92f ? Vector3.forward : Vector3.up, way).normalized; var top = Vector3.Cross(way, side); for (int k = 0; k <= Sides; k++) { float a = k * 2f * Mathf.PI / Sides - Mathf.PI * .5f; v.Add(r[i].At + side * (Mathf.Cos(a) * r[i].X) + top * (Mathf.Sin(a) * r[i].Y)); u.Add(new Vector2(k / (float)Sides, Mathf.Lerp(from, to, i / (n - 1f)))); } }
            if (built) return; var l = trim ? t2 : t; for (int i = 0; i + 1 < n; i++) for (int k = 0; k < Sides; k++) { int q = b + i * (Sides + 1) + k; l.Add(q); l.Add(q + 1); l.Add(q + Sides + 1); l.Add(q + 1); l.Add(q + Sides + 2); l.Add(q + Sides + 1); }
        }
        static readonly Ring[] five = new Ring[5];
        /// <summary>A leg: hip, a joint that bends back or forward, a foot that points ahead.</summary>
        void Leg(Vector3 hip, Vector3 foot, float bend, float thick, float thin, float paw, float coat, float long_ = 1.04f)
        {
            var d = foot - hip; float len = Mathf.Max(d.magnitude * long_, .001f), half = len * .5f, off = Mathf.Sqrt(Mathf.Max(0f, half * half - d.sqrMagnitude * .25f)); var pole = Vector3.Cross(d.normalized, Vector3.right) * Mathf.Sign(bend); var knee = (hip + foot) * .5f + pole * (off + Mathf.Abs(bend));
            five[0] = new Ring(hip.x, hip.y, hip.z, thick, thick * 1.25f); five[1] = new Ring((hip.x + knee.x) / 2f, (hip.y + knee.y) / 2f, (hip.z + knee.z) / 2f, thick * .8f, thick * .95f); five[2] = new Ring(knee.x, knee.y, knee.z, thin * 1.15f, thin * 1.2f); five[3] = new Ring(foot.x, foot.y + paw * .9f, foot.z, thin, thin); five[4] = new Ring(foot.x, foot.y + paw * .35f, foot.z + paw * 1.7f, paw * .8f, paw * .55f); Skin(five, coat, coat + .02f);
        }
        void Spike(Vector3 a, Vector3 b, Vector3 tip, bool trim) { int i = v.Count; foreach (var p in new[] { a, b, tip, b, a, tip }) { v.Add(p); u.Add(new Vector2(.5f, .97f)); } if (!built) (trim ? t2 : t).AddRange(new[] { i, i + 1, i + 2, i + 3, i + 4, i + 5 }); }
        void Ball(Vector3 c, float r) { var s = new[] { new Ring(c.x, c.y, c.z - r, r * .1f, r * .1f), new Ring(c.x, c.y, c.z - r * .6f, r * .8f, r * .8f), new Ring(c.x, c.y, c.z, r, r), new Ring(c.x, c.y, c.z + r * .6f, r * .8f, r * .8f), new Ring(c.x, c.y, c.z + r, r * .1f, r * .1f) }; Skin(s, .2f, .8f, true); }
        /// <summary>One foot of a walk: on the ground and going back, then up and forward.</summary>
        static Vector2 Step(float f, float stride, float lift) { f = Mathf.Repeat(f, 1f); if (f < .62f) return new Vector2(Mathf.Lerp(stride * .5f, -stride * .5f, f / .62f), 0f); float q = (f - .62f) / .38f; return new Vector2(Mathf.Lerp(-stride * .5f, stride * .5f, Mathf.SmoothStep(0f, 1f, q)), lift * Mathf.Sin(q * Mathf.PI)); }

        void Cat(float now)
        {
            bool big = What == Kind.Panther; float walk = Mathf.Clamp01(Speed / (.25f * Scale)), run = Mathf.InverseLerp(1.6f, 3.5f, Speed / Mathf.Sqrt(Scale)), stride = Mathf.Lerp(.17f, .42f, run); phase = Walked / Scale / (stride / .62f); float gait = run > .5f ? .08f : .5f;
            float breathe = Mathf.Sin(now * 2.2f) * .0015f, bounce = Mathf.Sin(phase * 4f * Mathf.PI) * (.004f + .02f * run) * walk, low = fear * .035f; float H = .225f - low + bounce, seat = .115f * sit, chest = H + .012f * sit;
            // From the hips to the nose. Sitting, the hips come down and forward and the back stands up.
            var hip = new Vector3(0f, H - seat, -.125f + .05f * sit); var mid = new Vector3(0f, H - .008f - seat * .45f + fear * .03f, -.01f + .03f * sit); var sh = new Vector3(0f, chest, .115f - .01f * sit); float nod = walk * .006f * Mathf.Sin(phase * 4f * Mathf.PI + 1f);
            var neck = sh + new Vector3(0f, .036f + .020f * sit, .050f - .024f * sit); var head = neck + new Vector3(0f, .030f + .010f * sit - .05f * bob - .02f * run + nod, .058f - .01f * sit); var q = Quaternion.Euler(-up + 26f * bob, look, 0f); float g = big ? 1.0f : 1.22f; Vector3 At(float x, float y, float z) => head + q * new Vector3(x * g, y * g, z * g); var nape = At(0f, -.010f, -.016f);
            float fat = big ? .92f : 1f; Skin(new[] { new Ring(hip.x, hip.y - .005f, hip.z - .052f, .012f, .014f), new Ring(hip.x, hip.y, hip.z - .035f, .040f, .048f), new Ring(hip.x, hip.y, hip.z, .052f * fat, .062f), new Ring(mid.x, (hip.y + mid.y) * .5f, (hip.z + mid.z) * .5f, .053f * fat, .060f + breathe), new Ring(mid.x, mid.y, mid.z, .054f * fat, .060f + breathe * 2f), new Ring(sh.x, sh.y - .004f, sh.z - .035f, .050f, .064f), new Ring(sh.x, sh.y, sh.z, .044f, .058f), new Ring(neck.x, neck.y - .012f, neck.z - .008f, .034f, .041f), new Ring((neck.x + nape.x) / 2f, (neck.y + nape.y) / 2f, (neck.z + nape.z) / 2f, .034f, .037f), new Ring(nape.x, nape.y, nape.z, .034f * g, .032f * g) }, .14f, .80f);
            var h = new List<Ring>(); foreach (var (z, y, rx, ry) in new[] { (-.036f, -.002f, .020f, .020f), (-.022f, .002f, .038f, .035f), (.000f, .004f, .044f, .039f), (.018f, .000f, .039f, .034f), (.030f, -.009f, .0265f, .0215f), (.039f, -.012f, .0185f, .0140f), (.0445f, -.011f, .007f, .0065f) }) { var p = At(0f, y, z); h.Add(new Ring(p.x, p.y, p.z, rx * g, ry * g)); } Skin(h, .82f, 1f);
            // Ears that go flat when it's scared, eyes, a nose.
            foreach (float s in new[] { -1f, 1f }) { float flat = fear * .8f; Spike(At(s * .012f, .031f, -.004f), At(s * .038f, .022f, -.008f), At(s * Mathf.Lerp(.031f, .055f, flat), Mathf.Lerp(big ? .054f : .068f, .030f, flat), -.012f - .02f * flat), false); Ball(At(s * .0190f, .0080f, .0265f), .0082f * g); }
            // Legs: a cat's hind foot lands where the front one was.
            for (int i = 0; i < 4; i++) { bool front = i < 2; float s = i % 2 == 0 ? -1f : 1f; var st = Step(phase + (front ? .25f : 0f) + (i % 2) * gait, stride, .045f) * walk; var root = front ? sh + new Vector3(s * .030f, -.026f, .002f) : hip + new Vector3(s * .036f, -.012f, .004f); var foot = new Vector3(s * (front ? .026f : .033f), st.y, (front ? sh.z + .008f : Mathf.Lerp(-.135f, -.045f, sit)) + st.x); Leg(root, foot, front ? -.012f : .034f + .03f * sit, front ? .020f : .031f - .003f * walk, .0115f, .0145f, .5f); }
            // The tail: up and curled at the tip when it likes you, low and big when it doesn't, round the feet when it sits.
            var tail = new List<Ring>(); var p0 = hip + new Vector3(0f, .018f, -.045f); float lift = Mathf.Lerp(big ? -.55f : .35f, -.75f, Mathf.Max(fear, run * .6f)); for (int i = 0; i <= 9; i++) { float k = i / 9f, thick = Mathf.Lerp(.0165f, .0095f, k) * (1f + fear * 1.1f * Mathf.Sin(k * 3f)); tail.Add(new Ring(p0.x, p0.y, p0.z, thick, thick)); float a = lift + k * (big ? 1.5f : 1.1f) + .25f * Mathf.Sin(now * 1.6f - k * 3f), side = .5f * Mathf.Sin(now * 1.1f - k * 2.4f) * (.3f + k); var d = new Vector3(Mathf.Sin(side) * .6f, Mathf.Sin(a), -Mathf.Cos(a)).normalized; var round = Quaternion.Euler(0f, -165f * k, 0f) * Vector3.back; round.y = p0.y > .02f ? -.8f : 0f; p0 += Vector3.Lerp(d, round.normalized, sit) * (big ? .036f : .031f); p0.y = Mathf.Max(.013f, p0.y); } tail.Reverse(); Skin(tail, .02f, .14f);
        }

        void Lizard(float now)
        {
            bool big = What == Kind.Gator; float walk = Mathf.Clamp01(Speed / .25f), stride = Mathf.Lerp(.13f, .26f, Mathf.InverseLerp(.6f, 3f, Speed / Scale)); phase = Walked / Scale / (stride / .62f); float H = big ? .070f : .078f + .02f * bob; float wave = walk * .034f; float Bend(float z) => Mathf.Sin(phase * 2f * Mathf.PI - z * 7f) * wave;
            // Body and tail in one S that runs back along it.
            var r = new List<Ring>(); for (int i = 0; i <= 13; i++) { float k = i / 13f, z = -.72f + k * .60f, thick = Mathf.Lerp(.004f, big ? .056f : .034f, Mathf.Pow(k, 1.15f)); r.Add(new Ring(Bend(z) * (2.3f - 1.6f * k) + (1f - walk) * .035f * Mathf.Sin(now * .5f) * (1f - k), Mathf.Lerp(.014f, H - .012f, k * k), z, thick * (big ? 1f : .8f), thick * (big ? .8f : 1.15f))); }
            foreach (var (z, rx, ry, y) in new[] { (-.07f, .052f, .044f, 0f), (0f, .062f, .049f, .002f), (.07f, .056f, .046f, .004f), (.125f, .038f, .036f, .010f) }) r.Add(new Ring(Bend(z) * .7f, H + y + .0015f * Mathf.Sin(now * 1.8f), z, rx * (big ? 1.28f : 1f), ry * (big ? .92f : 1f))); Skin(r, .0f, .8f);
            var neck = new Vector3(Bend(.13f) * .7f, H + .012f, .128f); var q = Quaternion.Euler(-up - 14f * bob * Mathf.Sin(now * 9f) - (big ? 0f : 8f), look * .8f, 0f); Vector3 At(float x, float y, float z) => neck + q * new Vector3(x, y, z);
            var h = new List<Ring>(); if (big) foreach (var (z, y, rx, ry) in new[] { (-.01f, 0f, .046f, .036f), (.025f, .003f, .050f, .034f), (.060f, 0f, .040f, .024f), (.110f, -.004f, .031f, .016f), (.165f, -.006f, .030f, .014f), (.190f, -.006f, .022f, .010f), (.198f, -.006f, .006f, .004f) }) { var p = At(0f, y, z); h.Add(new Ring(p.x, p.y, p.z, rx, ry)); } else foreach (var (z, y, rx, ry) in new[] { (-.01f, 0f, .030f, .031f), (.018f, .006f, .031f, .031f), (.042f, .006f, .026f, .025f), (.064f, .002f, .019f, .018f), (.080f, 0f, .012f, .012f), (.086f, 0f, .004f, .004f) }) { var p = At(0f, y, z); h.Add(new Ring(p.x, p.y, p.z, rx, ry)); } Skin(h, .82f, 1f);
            foreach (float s in new[] { -1f, 1f }) if (big) { Ball(At(s * .024f, .033f, .040f), .0085f); Ball(At(s * .010f, .007f, .186f), .0035f); } else { Ball(At(s * .0265f, .016f, .040f), .0058f); Ball(At(s * .027f, -.006f, .016f), .0075f); }
            // The comb down an iguana's back and the flap under its chin; the ridges on a gator.
            if (!big) { for (int i = 0; i < 26; i++) { float z = .12f - i * .021f; float top = 0f, x = 0f; for (int k = 0; k + 1 < r.Count; k++) if (z >= r[k].At.z && z <= r[k + 1].At.z) { float f = (z - r[k].At.z) / (r[k + 1].At.z - r[k].At.z); top = Mathf.Lerp(r[k].At.y + r[k].Y, r[k + 1].At.y + r[k + 1].Y, f); x = Mathf.Lerp(r[k].At.x, r[k + 1].At.x, f); } float tall = Mathf.Lerp(.030f, .006f, i / 25f); Spike(new Vector3(x, top - .004f, z + .008f), new Vector3(x, top - .004f, z - .010f), new Vector3(x, top + tall, z - .016f), true); } Spike(At(0f, -.026f, .040f), At(0f, -.026f, -.006f), At(0f, -.070f - .02f * bob, .008f), false); }
            else for (int i = 0; i < 22; i++) for (int s = -1; s <= 1; s += 2) { float z = .10f - i * .034f; float top = 0f, x = 0f; for (int k = 0; k + 1 < r.Count; k++) if (z >= r[k].At.z && z <= r[k + 1].At.z) { float f = (z - r[k].At.z) / (r[k + 1].At.z - r[k].At.z); top = Mathf.Lerp(r[k].At.y + r[k].Y, r[k + 1].At.y + r[k + 1].Y, f); x = Mathf.Lerp(r[k].At.x, r[k + 1].At.x, f); } float sx = s * (z > -.15f ? .02f : .008f); Spike(new Vector3(x + sx, top - .005f, z + .010f), new Vector3(x + sx, top - .005f, z - .012f), new Vector3(x + sx, top + .010f, z - .008f), false); }
            for (int i = 0; i < 4; i++) { bool front = i < 2; float s = i % 2 == 0 ? -1f : 1f, z = front ? .082f : -.088f; var st = Step(phase + (front ? 0f : .5f) + (i % 2) * .5f, stride, .022f) * walk; var root = new Vector3(Bend(z) * .7f + s * .034f, H - .010f, z); var foot = new Vector3(Bend(z) * .7f + s * (big ? .098f : .092f), st.y, z + (front ? .012f : -.004f) + st.x); var elbow = new Vector3((root.x + foot.x) * .5f + s * .018f, H + .010f, (root.z + foot.z) * .5f - .010f); five[0] = new Ring(root.x, root.y, root.z, .017f, .019f); five[1] = new Ring((root.x + elbow.x) * .5f, (root.y + elbow.y) * .5f, (root.z + elbow.z) * .5f, .016f, .016f); five[2] = new Ring(elbow.x, elbow.y, elbow.z, .0125f, .0125f); five[3] = new Ring(foot.x, foot.y + .010f, foot.z, .0085f, .0085f); five[4] = new Ring(foot.x + s * .014f, foot.y + .004f, foot.z + .024f, .0135f, .004f); Skin(five, .45f, .5f); }
        }

        void Ibis(float now)
        {
            float walk = Mathf.Clamp01(Speed / .3f), stride = .22f; phase = Walked / (stride / .62f); float H = .33f, nod = walk * .02f * Mathf.Sin(phase * 4f * Mathf.PI), fly = fear; var body = new Vector3(0f, H + .012f * Mathf.Sin(phase * 4f * Mathf.PI) * walk, 0f);
            Skin(new[] { new Ring(0f, body.y - .020f, -.200f, .014f, .008f), new Ring(0f, body.y - .012f, -.150f, .040f, .026f), new Ring(0f, body.y, -.080f, .064f, .058f), new Ring(0f, body.y + .004f, -.005f, .070f, .070f), new Ring(0f, body.y + .012f, .060f, .054f, .056f), new Ring(0f, body.y + .036f, .098f, .026f, .030f) }, .1f, .7f);
            // The neck is an S; feeding, the whole of it tips over and the bill goes in the grass.
            Vector3 a = body + new Vector3(0f, .040f, .100f), b = a + Vector3.Lerp(new Vector3(0f, .075f, .040f), new Vector3(0f, -.075f, .085f), bob), c = b + Vector3.Lerp(new Vector3(0f, .085f, .002f + nod), new Vector3(0f, -.100f, .035f), bob), d = c + Vector3.Lerp(new Vector3(0f, .012f, .022f), new Vector3(0f, -.022f, .012f), bob); var q = Quaternion.Euler(Mathf.Lerp(16f, 72f + 8f * Mathf.Sin(now * 7f), bob), look * (1f - bob), 0f); Vector3 At(float y, float z) => d + q * new Vector3(0f, y, z);
            Skin(new[] { new Ring(a.x, a.y, a.z, .026f, .030f), new Ring(b.x, b.y, b.z, .0165f, .0165f), new Ring((b.x + c.x) / 2f, (b.y + c.y) / 2f, (b.z + c.z) / 2f - .008f, .014f, .014f), new Ring(c.x, c.y, c.z, .0145f, .0145f), new Ring(d.x, d.y, d.z, .021f, .021f), new Ring(At(0f, .020f).x, At(0f, .020f).y, At(0f, .020f).z, .013f, .013f) }, .7f, .9f);
            var bill = new List<Ring>(); for (int i = 0; i <= 6; i++) { float k = i / 6f; var p = At(-.055f * k * k, .018f + .135f * k); bill.Add(new Ring(p.x, p.y, p.z, Mathf.Lerp(.0085f, .0022f, k), Mathf.Lerp(.0095f, .0025f, k))); } Skin(bill, .0f, 1f, true);
            for (int i = 0; i < 2; i++) { float s = i == 0 ? -1f : 1f; var st = Step(phase + i * .5f, stride, .05f) * walk; var hip = body + new Vector3(s * .028f, -.050f, -.012f); var foot = new Vector3(s * .028f, st.y + fly * .16f, -.004f + st.x - fly * .16f); var knee = (hip + foot) * .5f + new Vector3(0f, .01f, -.022f - .05f * (st.y / .05f)); five[0] = new Ring(hip.x, hip.y, hip.z, .018f, .022f); five[1] = new Ring(hip.x, hip.y - .035f, hip.z - .004f, .0085f, .009f); five[2] = new Ring(knee.x, knee.y, knee.z, .0055f, .0055f); five[3] = new Ring(foot.x, foot.y + .006f, foot.z, .004f, .004f); five[4] = new Ring(foot.x, foot.y + .002f, foot.z + .042f, .015f, .002f); Skin(five, .3f, .9f, true); }
            // Wings: folded along the back, or out and beating.
            float beat = Mathf.Sin(now * 15f) * .75f; foreach (float s in new[] { -1f, 1f }) { var w = new List<Ring>(); for (int i = 0; i <= 5; i++) { float k = i / 5f; var fold = new Vector3(s * (.052f + .012f * Mathf.Sin(k * 3f)), body.y + .030f - .030f * k, .055f - .255f * k); float lift = beat * (.3f + k); var open = new Vector3(s * (.05f + .40f * k), body.y + .035f + .30f * k * lift, .035f - .07f * k * k); var p = Vector3.Lerp(fold, open, fly); w.Add(new Ring(p.x, p.y, p.z, Mathf.Lerp(.016f, .008f, k), Mathf.Lerp(Mathf.Lerp(.045f, .010f, k), .010f, fly))); } Skin(w, i0(s), .62f); if (fly > .02f) { int k0 = v.Count; for (int i = 0; i <= 5; i++) { v.Add(w[i].At); u.Add(new Vector2(.5f, .5f)); v.Add(w[i].At + new Vector3(0f, -.01f, -.16f * fly * (1f - .5f * i / 5f))); u.Add(new Vector2(.5f, i > 3 ? .98f : .5f)); } } else for (int i = 0; i <= 5; i++) { v.Add(w[i].At); u.Add(new Vector2(.5f, .5f)); v.Add(w[i].At); u.Add(new Vector2(.5f, .5f)); } if (!built) { int k0 = v.Count - 12; for (int i = 0; i < 5; i++) { int o = k0 + i * 2; t.AddRange(new[] { o, o + 1, o + 2, o + 1, o + 3, o + 2, o + 2, o + 1, o, o + 2, o + 3, o + 1 }); } } }
            foreach (float s in new[] { -1f, 1f }) Ball(d + q * new Vector3(s * .0175f, .005f, .008f), .0042f); static float i0(float s) => .35f;
        }

        // ---------------------------------------------------------------- coats
        static readonly Dictionary<string, Material> coats = new Dictionary<string, Material>();
        static Material Coat(Kind k, int look)
        {
            int which = k == Kind.Cat ? look % 4 : k == Kind.Iguana ? look % 2 : 0; string key = k + "/" + which; if (coats.TryGetValue(key, out var m) && m != null) return m; const int W = 128, H = 256; var tex = new Texture2D(W, H, TextureFormat.RGB24, true) { wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp, name = "Coat" }; var px = new Color[W * H];
            Color C(float r, float g, float b) => new Color(r, g, b); float N(float x, float y, float f) => Mathf.PerlinNoise(x * f + which * 9f, y * f + 3f);
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
            {
                float a = x / (float)W, l = y / (float)H, top = .5f + .5f * Mathf.Sin((a - .25f) * 2f * Mathf.PI + Mathf.PI * .5f - Mathf.PI * .5f); top = .5f - .5f * Mathf.Cos(a * 2f * Mathf.PI); float w = N(a * 4f, l * 8f, 2.2f), fine = N(a * 40f, l * 90f, 1f); Color c; // top: 1 along the back, 0 under the belly
                switch (k)
                {
                    case Kind.Cat when l > .985f: c = C(.36f, .17f, .16f); break;
                    case Kind.Cat:
                        if (which == 3 && l > .81f) { c = top < .42f ? C(.88f, .86f, .82f) : a < .5f ? C(.55f, .31f, .13f) : C(.07f, .06f, .06f); break; }
                        if (which == 1) c = C(.035f, .033f, .036f); // black
                        else if (which == 3) { float p = N(a * 2.2f, l * 5f, 1.6f); c = p > .56f ? C(.55f, .31f, .13f) : p < .40f ? C(.05f, .045f, .045f) : C(.86f, .83f, .78f); if (top < .35f) c = C(.88f, .86f, .82f); } // calico
                        else { bool gray = which == 2; var ground = gray ? C(.42f, .40f, .37f) : C(.74f, .42f, .16f); var stripe = gray ? C(.11f, .10f, .10f) : C(.47f, .20f, .055f); float s = Mathf.Sin(l * 74f + (w - .5f) * 7f + top * 1.6f); c = Color.Lerp(ground, stripe, Mathf.SmoothStep(.15f, .75f, s) * Mathf.Clamp01(top * 1.7f - .3f) * .9f); c = Color.Lerp(gray ? C(.72f, .69f, .64f) : C(.90f, .74f, .54f), c, Mathf.Clamp01(top * 2.6f - .15f)); }
                        break;
                    case Kind.Panther when l > .985f: c = C(.16f, .08f, .07f); break;
                    case Kind.Panther: c = Color.Lerp(C(.80f, .72f, .60f), C(.58f, .39f, .22f), Mathf.Clamp01(top * 2.2f)); if (l < .045f) c = C(.10f, .07f, .05f); break;
                    case Kind.Iguana: { var g = which == 0 ? C(.33f, .47f, .13f) : C(.52f, .36f, .13f); c = Color.Lerp(g * 1.25f, g * .75f, top); if (l < .52f) c = Color.Lerp(c, C(.09f, .09f, .06f), Mathf.SmoothStep(.0f, .5f, Mathf.Sin(l * 88f)) * .85f); c = Color.Lerp(c, C(.55f, .56f, .34f), Mathf.SmoothStep(.62f, .74f, w) * .5f); if (l > .83f) c = Color.Lerp(c, C(.50f, .55f, .40f), .5f); c *= .82f + .36f * Mathf.Abs(Mathf.Sin(a * 118f) * Mathf.Sin(l * 210f)); break; }
                    case Kind.Gator: c = Color.Lerp(C(.62f, .58f, .42f), C(.105f, .115f, .085f), Mathf.Clamp01(top * 2.4f - .1f)); c *= .72f + .5f * Mathf.Abs(Mathf.Sin(a * 62f) * Mathf.Sin(l * 120f)); break;
                    default: c = l > .93f ? C(.04f, .04f, .05f) : C(.90f, .89f, .86f); break; // ibis: white, black at the wingtips
                }
                px[y * W + x] = c * (.90f + .20f * fine);
            }
            tex.SetPixels(px); tex.Apply(true); m = Lit(Color.white, k == Kind.Iguana || k == Kind.Gator ? .38f : .12f); m.SetTexture("_BaseMap", tex); coats[key] = m; return m;
        }
        static Material Trim(Kind k)
        {
            string key = "trim/" + k; if (coats.TryGetValue(key, out var m) && m != null) return m; m = k == Kind.Ibis ? Lit(new Color(.80f, .32f, .20f), .4f) : k == Kind.Iguana ? Lit(new Color(.42f, .44f, .22f), .5f) : k == Kind.Gator ? Lit(new Color(.42f, .36f, .08f), .8f) : Lit(new Color(.40f, .42f, .10f), .9f); if (k == Kind.Cat || k == Kind.Panther || k == Kind.Gator) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", m.GetColor("_BaseColor") * .25f); } coats[key] = m; return m;
        }
        static Material Lit(Color c, float smooth) { var m = new Material(Shader.Find("Universal Render Pipeline/Lit")); m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); return m; }
        public void Destroy() { Object.Destroy(mesh); Object.Destroy(Root); }
    }
}
