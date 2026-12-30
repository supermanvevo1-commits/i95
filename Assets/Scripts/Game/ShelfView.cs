using System.Collections.Generic;
using SurviveI95.Sim;
using SurviveI95.World;
using UnityEngine;

namespace SurviveI95.Game
{
    /// <summary>
    /// Picking things up in the store (2026-12-30): what you're looking at on the shelf comes forward a little, a press takes it (the
    /// gap stays), it goes into the basket on your arm, and at the counter it's laid on the mat one thing at a time as the clerk rings
    /// it up. Which corners of the shelves' drawing belong to which packet is in SiteGeo.Stock.
    /// </summary>
    public class ShelfView : MonoBehaviour
    {
        const float Reach = 1.75f; PlayerCar car; SiteView sites; SiteView.Shelved at; readonly Dictionary<int, Mesh> shapes = new Dictionary<int, Mesh>();
        /// <summary>Where each thing in the basket came from, so it can go back; -1 for what was handed over.</summary>
        readonly List<int> from = new List<int>(); readonly Dictionary<int, Vector3[]> gone = new Dictionary<int, Vector3[]>();
        GameObject lifted, basket; int liftedGood = -1; readonly List<GameObject> carried = new List<GameObject>(), laid = new List<GameObject>(); string carriedKey = "", laidKey = "|"; float swing, walked;
        /// <summary>The thing on the shelf you're looking at: its place in the stock, or -1.</summary>
        public int Aimed { get; private set; } = -1;
        public Vector3? AimedAt => Aimed >= 0 && at != null ? at.Root.TransformPoint(at.Stock[Aimed].At + Vector3.up * Mathf.Min(.15f, StoreVisit.Goods[at.Stock[Aimed].Good].h * .5f)) : (Vector3?)null;
        public int AimedGood => Aimed >= 0 && at != null ? at.Stock[Aimed].Good : -1;

        void Awake() { car = GetComponent<PlayerCar>(); }

        /// <summary>Once a frame on foot: what's in front of the eyes, near enough to take.</summary>
        public void Look(RouteSite site, OnFoot me, float eye)
        {
            if (sites == null) sites = GetComponent<SiteView>(); var now = sites != null ? sites.ShelvesAt(site) : null; if (now != at) { at = now; gone.Clear(); from.Clear(); } Aimed = -1; if (at == null || me == null || !me.Indoors) { Lift(-1); return; }
            float yaw = me.Yaw * Mathf.Deg2Rad, pitch = me.Pitch * Mathf.Deg2Rad; var o = new Vector3(me.Lat + site.Half, site.GroundY(me.S) - site.Origin.y + .075f + eye, me.S); var d = new Vector3(Mathf.Sin(yaw) * Mathf.Cos(pitch), Mathf.Sin(pitch), Mathf.Cos(yaw) * Mathf.Cos(pitch)); float best = .21f;
            for (int i = 0; i < at.Stock.Count; i++)
            {
                var s = at.Stock[i]; float dx = s.At.x - o.x, dz = s.At.z - o.z; if (dx * dx + dz * dz > Reach * Reach || gone.ContainsKey(i)) continue; var g = StoreVisit.Goods[s.Good]; var to = new Vector3(dx, s.At.y + Mathf.Min(g.h, .3f) * .5f - o.y, dz); float t = Vector3.Dot(to, d); if (t < .25f) continue;
                float a = s.Yaw * Mathf.Deg2Rad; if (Mathf.Sin(a) * dx + Mathf.Cos(a) * dz < 0f) continue; // from behind the shelf
                float off = (to - d * t).magnitude - g.w * .25f + t * .04f; if (off < best) { best = off; Aimed = i; }
            }
            Lift(Aimed);
        }

        Mesh Shape(int good) { if (!shapes.TryGetValue(good, out var m)) shapes[good] = m = SiteGeo.Alone(good); return m; }
        GameObject Copy(int good, Transform on)
        {
            var m = Shape(good); if (m == null) return null; var g = new GameObject(StoreVisit.Goods[good].id); g.transform.SetParent(on, false); g.AddComponent<MeshFilter>().sharedMesh = m; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = sites.ShelfMaterial(at != null ? at.Site : null, StoreVisit.Goods[good].sheet); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; return g;
        }

        // The one you're looking at stands a hand's width nearer and a little bigger than its neighbors.
        void Lift(int i)
        {
            int good = i >= 0 ? at.Stock[i].Good : -1; if (good != liftedGood || lifted == null && good >= 0) { if (lifted != null) Destroy(lifted); lifted = null; liftedGood = good; if (good >= 0) lifted = Copy(good, at.Root); }
            if (lifted == null) return; var s = at.Stock[i]; var q = Quaternion.Euler(0f, s.Yaw, 0f); var want = s.At + q * new Vector3(0f, .012f, -.045f); var t = lifted.transform; if ((t.localPosition - want).sqrMagnitude > .25f) t.localPosition = s.At; t.localPosition = Vector3.Lerp(t.localPosition, want, 1f - Mathf.Exp(-Time.deltaTime * 22f)); t.localRotation = q; var g = StoreVisit.Goods[good]; t.localScale = Vector3.one * Mathf.Min(1.06f, .30f / g.h);
        }

        /// <summary>Takes it off the shelf: its place is left empty.</summary>
        public void Take() { if (Aimed < 0) return; int good = AimedGood; if (car.Shop.Body != null) car.Shop.Body.Grab(AimedAt.Value, good, Shape(good), sites.ShelfMaterial(at.Site, StoreVisit.Goods[good].sheet)); fillAt = Time.time + WalkBody.GrabTime; Hide(Aimed); from.Add(Aimed); Aimed = -1; Lift(-1); }
        /// <summary>Something handed over the counter or poured: it came from no shelf.</summary>
        public void Handed() => from.Add(-1);
        /// <summary>The last thing goes back where it was.</summary>
        public void PutBack() { if (from.Count == 0) return; int i = from[from.Count - 1]; from.RemoveAt(from.Count - 1); if (i >= 0) Show(i); }
        /// <summary>Paid for, or walked out with: the gaps stay until somebody restocks.</summary>
        public void Keep() => from.Clear();
        public int Find(string id, Vector2 near)
        {
            int good = StoreVisit.IndexOf(id), best = -1; float d = 1e9f; if (at == null) return -1; for (int i = 0; i < at.Stock.Count; i++) { var s = at.Stock[i]; if (s.Good != good || gone.ContainsKey(i) || s.At.y - at.Site.GroundY(s.At.z) + at.Site.Origin.y < .7f && d < 1e8f) continue; float q = (new Vector2(s.At.z, s.At.x) - near).sqrMagnitude; if (q < d) { d = q; best = i; } } return best;
        }
        public SiteGeo.Item Item(int i) => at.Stock[i];
        public int Count => at != null ? at.Stock.Count : 0;

        readonly List<Vector3> corners = new List<Vector3>();
        void Hide(int i)
        {
            var s = at.Stock[i]; if (gone.ContainsKey(i) || !at.Drawn.TryGetValue(s.Part, out var m)) return; m.GetVertices(corners); var was = new Vector3[s.To - s.From]; for (int k = s.From; k < s.To; k++) { was[k - s.From] = corners[k]; corners[k] = corners[s.From]; } gone[i] = was; m.SetVertices(corners);
        }
        void Show(int i) { if (!gone.TryGetValue(i, out var was)) return; var s = at.Stock[i]; gone.Remove(i); if (!at.Drawn.TryGetValue(s.Part, out var m)) return; m.GetVertices(corners); for (int k = 0; k < was.Length; k++) corners[s.From + k] = was[k]; m.SetVertices(corners); }

        // ---------------------------------------------------------------- the basket and the mat

        /// <summary>After the camera is placed: the basket hangs on the right arm, with what's in it on show, and what's rung up lies on the counter.</summary>
        float fillAt; public void Pose(Camera cam, StoreVisit visit, OnFoot me, WalkBody body)
        {
            bool show = visit != null && me != null && visit.Hands.Count > 0; int count = show ? visit.Hands.Count - (Time.time < fillAt ? 1 : 0) : 0; string key = count > 0 ? string.Join(",", visit.Hands.GetRange(0, count)) : ""; if (basket == null && show) basket = MakeBasket();
            if (basket != null)
            {
                if (basket.activeSelf != show) basket.SetActive(show);
                if (show)
                {
                    walked = Mathf.Lerp(walked, me.Speed, 1f - Mathf.Exp(-Time.deltaTime * 6f)); swing = Mathf.Sin(me.Walked * Mathf.PI / .74f) * 2.6f * Mathf.Clamp01(walked); 
                    float face = body.Facing + at.Root.eulerAngles.y; basket.transform.SetPositionAndRotation(body.BasketGrip + Vector3.down * .312f, Quaternion.Euler(swing * .6f, face + 78f, swing)); // hanging from the hand, long ways ahead
                }
            }
            if (key != carriedKey) { carriedKey = key; foreach (var g in carried) if (g != null) Destroy(g); carried.Clear(); if (count > 0) Fill(visit.Hands.GetRange(0, count)); }
            string on = visit != null ? string.Join(",", visit.Rung) + "|" + string.Join(",", visit.Mat) : "|"; if (on != laidKey) { laidKey = on; foreach (var g in laid) if (g != null) Destroy(g); laid.Clear(); if (at != null && on != "|") Lay(visit); }
            float scan = car.Shop.Scan; if (scan >= 0f && first != null) { first.transform.localPosition = ScanPoint(scan, visit.Rung.Count, visit.Mat[0]); first.transform.localRotation = Quaternion.Euler(scan > .3f && scan < .72f ? -28f * Mathf.Sin((scan - .3f) / .42f * Mathf.PI) : 0f, 180f * Mathf.SmoothStep(0f, 1f, (scan - .3f) / .5f), 0f); }
        }

        // Tallest at the back, everything leaning a little, no more than the basket's floor holds.
        void Fill(List<int> goods)
        {
            var order = new List<int>(goods); order.Sort((a, b) => StoreVisit.Goods[b].h.CompareTo(StoreVisit.Goods[a].h)); float x = -.17f, z = .085f, row = 0f; int n = 0;
            foreach (int q in order)
            {
                var g = StoreVisit.Goods[q]; var c = Copy(q, basket.transform); if (c == null) continue; float size = Mathf.Min(1f, .25f / g.h, .20f / g.w), w = g.w * size, d = Mathf.Max(.035f, g.d * size); if (x + w > .18f) { x = -.17f; z -= Mathf.Max(.05f, row); row = 0f; if (z < -.10f) z = .06f; }
                float jog = Mathf.Sin(n * 12.9f); c.transform.localPosition = new Vector3(x + w * .5f, .012f + (n % 3) * .004f, z - d * .5f); c.transform.localRotation = Quaternion.Euler(-7f + jog * 4f, jog * 9f, jog * 5f); c.transform.localScale = Vector3.one * size; x += w * 1.02f; row = Mathf.Max(row, d); n++; carried.Add(c);
            }
        }

        GameObject first; Material paper;
        Vector3 Counter(float u, float v, float up) { var site = at.Site; var plan = site.Store; return new Vector3(plan.FrontLat + v + site.Half, site.GroundY(plan.DoorS + u) - site.Origin.y + .045f + up, plan.DoorS + u); }
        /// <summary>Where the nth thing of this sale stands on the mat: two rows of four, then on again.</summary>
        Vector3 MatSpot(int n) => Counter(5.02f - (n / 4 % 2) * .17f, SiteGeo.MatV + .06f + (n % 4) * .165f, SiteGeo.TopY + .002f);
        public Vector3 MatPoint(int n) => at != null ? at.Root.TransformPoint(MatSpot(n)) : transform.position;
        /// <summary>Where the thing being rung up is, by how far the clerk has got (GasStop.Scan), in the lot's space: still, over the glass, down into the bag.</summary>
        public Vector3 ScanPoint(float k, int n, int good)
        {
            Vector3 a = MatSpot(n), b = Counter(5.02f, SiteGeo.ScanV, SiteGeo.TopY + .07f), c = Counter(5.06f, SiteGeo.BagV, SiteGeo.TopY + .34f), d = Counter(5.06f, SiteGeo.BagV, SiteGeo.TopY + .04f); if (k < .25f) return a; if (k < .52f) return Vector3.Lerp(a, b, Mathf.SmoothStep(0f, 1f, (k - .25f) / .27f)) + Vector3.up * (.06f * Mathf.Sin((k - .25f) / .27f * Mathf.PI)); if (k < .82f) return Vector3.Lerp(b, c, Mathf.SmoothStep(0f, 1f, (k - .52f) / .30f)); return Vector3.Lerp(c, d, (k - .82f) / .18f);
        }

        void Lay(StoreVisit visit)
        {
            first = null; int n = visit.Rung.Count;
            foreach (int q in visit.Mat) { var g = StoreVisit.Goods[q]; var c = Copy(q, at.Root); if (c == null) { n++; continue; } float size = Mathf.Min(1f, .27f / g.h, .19f / g.w); c.transform.localPosition = MatSpot(n); c.transform.localRotation = Quaternion.Euler(0f, Mathf.Sin(n * 7.7f) * 12f, 0f); c.transform.localScale = Vector3.one * size; if (first == null) first = c; n++; laid.Add(c); }
            // The paper bag, open, with the last couple of things showing over the top.
            if (paper == null) { paper = new Material(Shader.Find("Universal Render Pipeline/Lit")); paper.SetColor("_BaseColor", new Color(.58f, .43f, .27f)); paper.SetFloat("_Smoothness", .08f); }
            var bag = new GameObject("PaperBag"); bag.transform.SetParent(at.Root, false); bag.transform.localPosition = Counter(5.06f, SiteGeo.BagV, SiteGeo.TopY); laid.Add(bag); foreach (var (p, sz) in new[] { (new Vector3(0f, .15f, -.075f), new Vector3(.22f, .30f, .004f)), (new Vector3(0f, .15f, .075f), new Vector3(.22f, .30f, .004f)), (new Vector3(-.11f, .15f, 0f), new Vector3(.004f, .30f, .15f)), (new Vector3(.11f, .15f, 0f), new Vector3(.004f, .30f, .15f)) }) { var w = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(w.GetComponent<Collider>()); w.transform.SetParent(bag.transform, false); w.transform.localPosition = p; w.transform.localScale = sz; w.GetComponent<MeshRenderer>().sharedMaterial = paper; }
            for (int i = Mathf.Max(0, visit.Rung.Count - 2); i < visit.Rung.Count; i++) { var g = StoreVisit.Goods[visit.Rung[i]]; var c = Copy(visit.Rung[i], bag.transform); if (c == null) continue; float size = Mathf.Min(1f, .24f / g.h, .13f / g.w); float side = i % 2 == 0 ? -.05f : .05f; c.transform.localPosition = new Vector3(side, .35f - g.h * size * .62f, 0f); c.transform.localRotation = Quaternion.Euler(0f, 90f, side * 90f); c.transform.localScale = Vector3.one * size; }
        }

        GameObject MakeBasket()
        {
            var root = new GameObject("Basket"); var lit = Shader.Find("Universal Render Pipeline/Lit"); var red = new Material(lit); red.SetColor("_BaseColor", new Color(.70f, .06f, .05f)); red.SetFloat("_Smoothness", .45f); var steel = new Material(lit); steel.SetColor("_BaseColor", new Color(.62f, .63f, .65f)); steel.SetFloat("_Metallic", .9f); steel.SetFloat("_Smoothness", .6f);
            var v = new List<Vector3>(); var t = new List<int>(); void Bar(Vector3 a, Vector3 b, float w) { var f = (b - a).normalized; var r = Vector3.Cross(Mathf.Abs(f.y) > .9f ? Vector3.right : Vector3.up, f).normalized * w; var u = Vector3.Cross(f, r).normalized * w; int i = v.Count; foreach (var e in new[] { a, b }) { v.Add(e - r - u); v.Add(e + r - u); v.Add(e + r + u); v.Add(e - r + u); } for (int k = 0; k < 4; k++) { int n = (k + 1) % 4; t.AddRange(new[] { i + k, i + 4 + k, i + n, i + n, i + 4 + k, i + 4 + n }); } }
            // A plastic hand basket: a thick rim, slats down the sides, narrower at the foot.
            Vector3 P(float x, float y, float z) { float k = Mathf.Lerp(.86f, 1f, y / .17f); return new Vector3(x * .215f * k, y, z * .145f * k); } for (int s = 0; s < 4; s++) { float a = s * 90f * Mathf.Deg2Rad; Vector2 A = new Vector2(s == 0 || s == 3 ? 1 : -1, s < 2 ? 1 : -1), B = new Vector2(s == 0 || s == 1 ? -1 : 1, s == 0 || s == 3 ? 1 : -1); if (s == 0) B = new Vector2(-1, 1); else if (s == 1) B = new Vector2(-1, -1); else if (s == 2) B = new Vector2(1, -1); else B = new Vector2(1, 1); foreach (var (y, w) in new[] { (.004f, .005f), (.062f, .0035f), (.115f, .0035f), (.170f, .0085f) }) Bar(P(A.x, y, A.y), P(B.x, y, B.y), w); int n = s % 2 == 0 ? 11 : 7; for (int i = 0; i <= n; i++) { var c = Vector2.Lerp(A, B, i / (float)n); Bar(P(c.x, 0f, c.y), P(c.x, .17f, c.y), .0035f); } }
            for (int i = -4; i <= 4; i++) Bar(P(i / 4.5f, .004f, -1f), P(i / 4.5f, .004f, 1f), .012f);
            void Put(string name, Material m) { var mesh = new Mesh { name = name }; mesh.SetVertices(v); mesh.SetTriangles(t, 0); var flat = mesh; flat.RecalculateNormals(); flat.RecalculateBounds(); var g = new GameObject(name); g.transform.SetParent(root.transform, false); g.AddComponent<MeshFilter>().sharedMesh = flat; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; v.Clear(); t.Clear(); }
            Put("Red", red); foreach (float z in new[] { -.012f, .012f }) { Vector3 was = new Vector3(-.215f, .165f, 0f); for (int i = 1; i <= 14; i++) { float a = Mathf.PI * (1f - i / 14f); var now = new Vector3(Mathf.Cos(a) * .215f, .165f + Mathf.Sin(a) * .15f, z * Mathf.Sin(a) * 2f); Bar(was, now, .003f); was = now; } } Put("Handle", steel); return root;
        }

        /// <summary>Back in the car, or gone.</summary>
        public void Away() { Lift(-1); Aimed = -1; from.Clear(); if (basket != null) basket.SetActive(false); foreach (var g in laid) if (g != null) Destroy(g); laid.Clear(); laidKey = "|"; carriedKey = ""; foreach (var g in carried) if (g != null) Destroy(g); carried.Clear(); }
    }
}
