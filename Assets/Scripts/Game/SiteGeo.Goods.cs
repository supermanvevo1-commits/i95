using System.Collections.Generic;
using SurviveI95.Sim;
using UnityEngine;

namespace SurviveI95.Game
{
    /// <summary>
    /// What stands on a station's shelves, one thing at a time (2026-12-30): every packet, bottle and tin is something in Data/goods.json,
    /// and Stock remembers where each one is and which corners of the drawing are its own, so it can be picked up (Game/ShelfView.cs).
    /// Shelves are laid out as stores lay them out: sweets, chips, jerky, food for the house, the medicine aisle, pets and babies, and
    /// the coolers door by door.
    /// </summary>
    public partial class SiteGeo
    {
        /// <summary>One thing on a shelf. At: the middle of its foot, in the lot's own space. Yaw: the way it faces, as for Say.</summary>
        public struct Item { public int Good; public Vector3 At; public float Yaw; public string Part; public int From, To; }
        public readonly List<Item> Stock = new List<Item>();
        /// <summary>The goods' own sheets: how they are cut up.</summary>
        public static Rect Picture(StoreVisit.Good g) => g.sheet == "tickets" ? Cell(g.cell, 4, 2) : Cell(g.cell, 8, g.sheet == "drinks" ? 4 : 8);

        void Stand(int good, float lat, float y, float s, float yaw, float roll = 0f, float push = 0f, float size = 1f)
        {
            var g = StoreVisit.Goods[good]; if (g.cell < 0) return; string part = g.sheet; var p = P(part); p.Pad(); int from = p.V.Count;
            float a = yaw * Mathf.Deg2Rad; var into = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * push; float w = g.w * size, h = g.h * size, d = g.d * size;
            if (g.shape == "round") Bottle(g.cell, lat + into.x, y, s + into.z, Mathf.PI + (yaw - 90f) * Mathf.Deg2Rad * -1f, size); else if (g.shape == "tub") Tin(part, Picture(g), lat + into.x + Mathf.Sin(a) * w * .5f, y, s + into.z + Mathf.Cos(a) * w * .5f, w * .5f, h, yaw);
            else Pack(part, Picture(g), lat, y, s, yaw, w, h, d, roll, push);
            Stock.Add(new Item { Good = good, At = new Vector3(lat + Half, H(s) + y, s) + into, Yaw = yaw, Part = part, From = from, To = p.V.Count });
        }

        /// <summary>One packet: its picture in front, its colors on top and down the sides. yaw as for Say; roll and push are how badly it was put back.</summary>
        void Pack(string part, Rect uv, float lat, float y, float s, float yaw, float w, float h, float d, float roll = 0f, float push = 0f)
        {
            float a = yaw * Mathf.Deg2Rad, r = roll * Mathf.Deg2Rad; var right = new Vector3(Mathf.Cos(a), 0f, -Mathf.Sin(a)); var into = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)); var x = (right * Mathf.Cos(r) + Vector3.up * Mathf.Sin(r)) * (w / 2f); var u = (Vector3.up * Mathf.Cos(r) - right * Mathf.Sin(r)) * h; var c = new Vector3(lat + Half, H(s) + y, s) + into * push; var b = into * d;
            Pane(part, c - x, c + x, c + x + u, c - x + u, uv); var edge = new Rect(uv.x + uv.width * .02f, uv.y + uv.height * .3f, uv.width * .06f, uv.height * .4f); Pane(part, c - x + u, c + x + u, c + x + u + b, c - x + u + b, edge); Pane(part, c + x, c + x + b, c + x + u + b, c + x + u, edge); Pane(part, c - x + b, c - x, c - x + u, c - x + u + b, edge); if (push == 0f) Pane(part, c + x + b, c - x + b, c - x + u + b, c + x + u + b, edge); // out in the open it is seen from behind too
        }

        /// <summary>A tin or a tub: the picture on the side toward you and again behind, a steel-colored lid.</summary>
        void Tin(string part, Rect uv, float lat, float y, float s, float r, float h, float yaw)
        {
            const int N = 12; var c = new Vector3(lat + Half, H(s) + y, s); var p = P(part); p.Pad(); int b = p.V.Count; float a0 = -yaw * Mathf.Deg2Rad - Mathf.PI; // the middle of the picture faces you
            for (int j = 0; j < 2; j++) for (int k = 0; k <= N; k++) { float a = a0 + k * 2f * Mathf.PI / N; var o = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)); float across = Mathf.Repeat(k * 2f / N, 2f); if (k == N) across = 2f; float ux = across <= 1f ? across : 2f - across; p.V.Add(c + o * r + Vector3.up * (h * j)); p.N.Add(o); p.U.Add(new Vector2(uv.x + uv.width * (.03f + .94f * ux), uv.y + uv.height * j)); p.Tan.Add(new Vector4(-o.z, 0f, o.x, -1f)); }
            for (int k = 0; k < N; k++) { int q = b + k; p.T.Add(q); p.T.Add(q + N + 1); p.T.Add(q + 1); p.T.Add(q + 1); p.T.Add(q + N + 1); p.T.Add(q + N + 2); }
            var lid = new Vector2(uv.x + uv.width * .5f, uv.y + uv.height * .97f); int m = p.V.Count; p.V.Add(c + Vector3.up * h); p.N.Add(Vector3.up); p.U.Add(lid); p.Tan.Add(new Vector4(1f, 0f, 0f, 1f)); for (int k = 0; k <= N; k++) { float a = k * 2f * Mathf.PI / N; p.V.Add(c + new Vector3(Mathf.Cos(a) * r, h, Mathf.Sin(a) * r)); p.N.Add(Vector3.up); p.U.Add(lid); p.Tan.Add(new Vector4(1f, 0f, 0f, 1f)); }
            for (int k = 0; k < N; k++) { p.T.Add(m); p.T.Add(m + 2 + k); p.T.Add(m + 1 + k); }
        }

        /// <summary>A bottle or can: its label goes all the way round. The sheet is 8 across and 4 down: bottles, cans, bottles, cans.</summary>
        void Bottle(int cell, float lat, float y, float s, float turn, float size = 1f)
        {
            bool can = (cell / 8) % 2 == 1; const int N = 8; var uv = Cell(cell, 8, 4); var p = P("drinks"); p.Pad(); var c = new Vector3(lat + Half, H(s) + y, s);
            var rows = can ? new[] { (.0f, .029f, 0f), (.008f, .032f, .04f), (.150f, .032f, .96f), (.160f, .027f, 1f), (.1601f, .001f, 1f) } : new[] { (0f, .030f, 0f), (.012f, .034f, .03f), (.148f, .034f, .72f), (.185f, .015f, .905f), (.1855f, .0165f, .94f), (.203f, .0165f, 1f), (.2031f, .001f, 1f) };
            int b = p.V.Count; foreach (var (h, r, t) in rows) for (int k = 0; k <= N; k++) { float a = k * 2f * Mathf.PI / N + turn; var o = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)); p.V.Add(c + (o * r + Vector3.up * h) * size); p.N.Add(r < .01f ? Vector3.up : o); p.U.Add(new Vector2(uv.x + uv.width * (k / (float)N), uv.y + uv.height * t)); p.Tan.Add(new Vector4(-o.z, 0f, o.x, -1f)); }
            for (int i = 0; i + 1 < rows.Length; i++) for (int k = 0; k < N; k++) { int q = b + i * (N + 1) + k; p.T.Add(q); p.T.Add(q + N + 1); p.T.Add(q + 1); p.T.Add(q + 1); p.T.Add(q + N + 1); p.T.Add(q + N + 2); }
        }

        /// <summary>A shape on its own, foot at the origin and facing you (looking along +z at it): for the basket, the counter and what you're pointing at.</summary>
        public static Mesh Alone(int good)
        {
            var geo = new SiteGeo(); var g = StoreVisit.Goods[good]; geo.Stand(good, 0f, 0f, 0f, 0f); if (!geo.Parts.TryGetValue(g.sheet, out var p)) return null;
            var m = new Mesh { name = g.id }; m.SetVertices(p.V); m.SetNormals(p.N); m.SetUVs(0, p.U); m.SetTangents(p.Tan); m.SetTriangles(p.T, 0); m.RecalculateBounds(); return m;
        }
        /// <summary>For Alone: no lot under it.</summary>
        SiteGeo() { }

        // ---------------------------------------------------------------- the shelves, section by section

        /// <summary>A shelf's worth along the store, facing yaw 90 (toward the glass) or -90: the section's things in runs, a gap here and there, a tag under each. start: how far into the section this shelf begins, so no two are alike. clear: the room under the shelf above.</summary>
        void Aisle(System.Random rng, float u, float v, float y, float along, float yaw, List<int> goods, int start, float clear, bool bars = false)
        {
            float R() => (float)rng.NextDouble(); float at = -along / 2f + .04f, into = yaw > 0f ? 1f : -1f; if (goods.Count == 0) return; int next = start;
            while (at < along / 2f - .1f)
            {
                int good = goods[next++ % goods.Count]; var g = StoreVisit.Goods[good]; bool bar = g.shape == "bar"; if (bars && !bar) { bool any = false; foreach (int q in goods) any |= StoreVisit.Goods[q].shape == "bar"; if (any) continue; }
                float size = Mathf.Min(1f, (clear - .03f) / g.h), w = g.w * size;
                if (bar)
                {
                    // Bars lie in the carton they came in, the front torn low.
                    float cw = .30f; if (at + cw > along / 2f) break; Tag(at + cw * .5f); string card = new[] { "goods1", "goods3", "goods6", "goods2", "wood" }[rng.Next(5)]; float ground = H(U(u + at)); Box(card, F(v) + into * .012f, y + .022f, U(u + at + cw / 2f), .012f, .045f, cw - .01f); foreach (float e in new[] { 0f, cw - .01f }) Box(card, F(v) + into * .13f, y + .045f, U(u + at + e), .24f, .09f, .008f);
                    for (int i = 0; i < 3; i++) for (int j = 0; j < 2; j++)
                    {
                        if (R() < .1f) continue; float bs = U(u + at + .055f + i * .092f); var c0 = new Vector3(F(v) + into * (.025f + j * .11f) + Half, ground + y + .035f + j * .03f, bs); var fw = new Vector3(into * .105f, .028f, (R() - .5f) * .02f); var sd = new Vector3(0f, 0f, -into * .041f); var p = P("goods"); p.Pad(); int from = p.V.Count;
                        Pane("goods", c0 - sd, c0 + sd, c0 + sd + fw, c0 - sd + fw, Picture(g)); Stock.Add(new Item { Good = good, At = c0, Yaw = yaw, Part = "goods", From = from, To = p.V.Count });
                    }
                    at += cw + .012f; continue;
                }
                if (at + w > along / 2f) { at += .05f; if (goods.Count > 3) continue; break; }
                Tag(at + w * .5f); int run = w > .2f ? 1 + rng.Next(2) : w > .13f ? 2 + rng.Next(3) : 3 + rng.Next(3); bool stiff = g.shape != "bag";
                for (int i = 0; i < run && at + w < along / 2f; i++, at += w * (stiff ? 1.03f : .95f + .1f * R()))
                {
                    if (R() < .05f) continue; float push = .015f + R() * (stiff ? .02f : .035f); Stand(good, F(v), y, U(u + at + w / 2f), yaw, stiff ? 0f : (R() - .5f) * 7f, push, size);
                    // Small tins are stacked two high.
                    if (g.h < .06f && clear > g.h * 2f + .03f) Stand(good, F(v), y + g.h, U(u + at + w / 2f), yaw, 0f, push + .004f, size);
                }
                at += .014f;
            }
            void Tag(float where) => Card("tags", F(v) - into * .012f, y - .026f, U(u + where), yaw, .062f, .036f, new Rect(0, 0, 1, 1));
        }

        static readonly float[] ShelfUp = { .15f, .47f, .79f, 1.09f, 1.36f }, ShelfClear = { .31f, .31f, .29f, .26f, .32f };

        void Shelves(System.Random rng)
        {
            // Each side of each row is one kind of thing, with its name hung over it.
            var plan = new[] { ("candy", "CANDY"), ("chips", "CHIPS"), ("jerky", "JERKY & NUTS"), ("grocery", "GROCERY"), ("health", "HEALTH & BEAUTY"), ("home", "HOME, BABY & PETS") }; int side = 0;
            foreach (var o in site.Store.Solids)
            {
                float u = o.S - site.Store.DoorS, v = o.Lat - site.Store.FrontLat, l = o.HalfS * 2f, d = o.HalfLat * 2f; if (o.Kind != "shelf") continue;
                In("dark", u, v, Fl, l, .05f, o.Height); In("coping", u, v, Fl, l, d, .11f); var front = StoreVisit.In(plan[side % 6].Item1); var back = StoreVisit.In(plan[(side + 1) % 6].Item1);
                for (int level = 0; level < 5; level++)
                {
                    float y = ShelfUp[level], deep = level == 0 ? d : d * (.98f - level * .05f); In("dark", u, v, y - .012f, l, deep, .018f);
                    foreach (float e in new[] { -1f, 1f })
                    {
                        float edge = v + e * deep / 2f; In("raillight", u, edge + e * .006f, y - .046f, l, .008f, .042f); var goods = e < 0f ? front : back; Aisle(rng, u, edge - e * .015f, y + .008f, l, e < 0f ? 90f : -90f, goods, level * 5 + side, ShelfClear[level], level == 1 && goods == front && side == 0);
                    }
                }
                // Its two names, over the aisle each faces.
                foreach (var (name, vv) in new[] { (plan[side % 6].Item2, v - .62f), (plan[(side + 1) % 6].Item2, v + .62f) }) foreach (float at in new[] { u + 3.4f, u - 3.4f }) { float wide = .4f + name.Length * .125f; In("brandin", at, vv, 2.52f, wide, .04f, .30f); In("steel", at - wide * .4f, vv, 2.82f, .012f, .012f, SCeil - 2.82f); In("steel", at + wide * .4f, vv, 2.82f, .012f, .012f, SCeil - 2.82f); Say(name, F(vv - .03f), 2.67f, U(at), 90f, .032f, White); Say(name, F(vv + .03f), 2.67f, U(at), -90f, .032f, White); }
                // The ends: what they most want you to pick up without thinking.
                foreach (float e in new[] { -1f, 1f })
                {
                    In("dark", u + e * (l / 2f + .02f), v, Fl, .03f, d, o.Height); var pick = e > 0f ? (side == 0 ? StoreVisit.In("chips") : side == 2 ? StoreVisit.In("jerky") : StoreVisit.In("candy")) : back; pick = pick.FindAll(q => StoreVisit.Goods[q].shape == "bag" || StoreVisit.Goods[q].h < .24f && StoreVisit.Goods[q].w < .2f && StoreVisit.Goods[q].shape != "bar"); if (pick.Count == 0) continue;
                    for (int i = 0; i < 4; i++) for (int k = 0; k < 4; k++) { int q = pick[(i * 3 + k / 2 + side) % pick.Count]; var g = StoreVisit.Goods[q]; Stand(q, F(v - .33f + k * .22f), .20f + i * .34f, U(u + e * (l / 2f + .16f)), e > 0f ? 180f : 0f, g.shape == "bag" ? (float)rng.NextDouble() * 8f - 4f : 0f, 0f, Mathf.Min(1f, .27f / g.h, .20f / g.w)); }
                }
                side += 2;
            }
        }

        // ---- a row of whatever is on the car shelf, or cigarettes behind the counter. across: the row runs front to back instead.
        void Row(System.Random rng, float u, float v, float y, float along, float deep, float high, List<int> goods, int start)
        {
            float at = .03f; int next = start; if (goods.Count == 0) return;
            while (at < along - .08f)
            {
                int q = goods[next++ % goods.Count]; var g = StoreVisit.Goods[q]; float size = Mathf.Min(1f, high / g.h), w = g.w * size; int run = w > .14f ? 2 : 3;
                for (int i = 0; i < run && at + w < along; i++, at += w * 1.05f) if (rng.NextDouble() > .06) Stand(q, F(v - deep / 2f), y, U(u - along / 2f + at + w / 2f), 90f, 0f, .02f + (float)rng.NextDouble() * .015f, size); at += .02f;
                Card("tags", F(v - deep / 2f) - .03f, y - .03f, U(u - along / 2f + at - w), 90f, .062f, .036f, new Rect(0, 0, 1, 1));
            }
        }

        /// <summary>The wall of cigarettes: you can't reach it, you ask. Six brands, each a column of its own.</summary>
        void Smokes(System.Random rng, float u, float v, float deep, float along)
        {
            int[] brands = { 48, 49, 59, 58, 60, 50 }; for (int i = 0; i < 6; i++) { float y = 1f + i * .2f; In("raillight", u - along / 2f - .046f, v, y - .03f, .006f, deep, .022f); In("dark", u - along / 2f - .02f, v, y - .012f, .05f, deep, .01f); int n = Mathf.FloorToInt(deep / .066f); for (int k = 0; k < n; k++) { if (rng.NextDouble() < .03) continue; Pack("wares", Cell(brands[(k * 6 / n + i / 3) % 6], 8, 8), F(v - deep / 2f + .033f + k * .066f), y, U(u - along / 2f - .036f), 0f, .058f, .155f, .025f); } }
        }

        void Coolers(System.Random rng, float u, float v, float l, float d, float high)
        {
            // A white box of light behind black doors, five shelves of bottles in runs, a deal on every third door. Each stretch of doors has its own kind of drink and says so.
            float front = v - d / 2f; In("coldwall", u, v + d / 2f - .03f, Fl, l, .04f, high); In("dark", u, v, Fl, l, d, .14f); In("dark", u, v, high - .3f, l, d, .3f); int doors = Mathf.RoundToInt(l / .8f); float w = l / doors;
            var zones = new[] { ("cool_beer", "BEER", 5), ("cool_energy", "ENERGY & COFFEE", 4), ("cool_soda", "SODA", 5), ("cool_water", "WATER & SPORT", 3), ("cool_milk", "MILK & JUICE", 99) }; int door = 0;
            foreach (float y in new[] { .17f, .56f, .95f, 1.34f, 1.73f }) { In("coldwall", u, v + .07f, y, l, d - .2f, .012f); In("raillight", u, front + .165f, y - .02f, l, .006f, .04f); }
            foreach (var (section, name, many) in zones)
            {
                int n = Mathf.Min(many, doors - door); if (n <= 0) break; float a = -l / 2f + door * w + .06f, b = -l / 2f + (door + n) * w - .05f; var goods = StoreVisit.In(section); door += n; if (goods.Count == 0) continue; int next = 0;
                Say(name, F(front - .012f), high - .16f, U(u + (a + b) / 2f), 90f, .034f, White);
                foreach (float y in new[] { .17f, .56f, .95f, 1.34f, 1.73f })
                {
                    float at = a; while (at < b - .06f) { int q = goods[next++ % goods.Count]; int run = 4 + rng.Next(4); for (int i = 0; i < run && at < b; i++, at += .073f) { if (rng.NextDouble() < .05) continue; Stand(q, F(front + .215f), y + .013f, U(u + at), 90f); if (i % 2 == 0) Bottle(StoreVisit.Goods[q].cell, F(front + .30f), y + .013f, U(u + at + .03f), Mathf.PI); } Card("tags", F(front + .155f), y - .001f, U(u + at - .15f), 90f, .062f, .036f, new Rect(0, 0, 1, 1)); at += .015f; }
                }
            }
            for (int i = 0; i <= doors; i++) { float q = u - l / 2f + w * i; In("coping", q, front + .03f, .14f, .07f, .07f, high - .4f); In("tube", q, front + .10f, .25f, .02f, .02f, high - .7f); if (i < doors) { In("steel", q + .10f, front - .02f, .9f, .025f, .04f, .55f); if (i % 5 == 1) Card("posters", F(front + .008f), high - .66f, U(q + w / 2f), 90f, .52f, .52f, Ad(i % 2 == 0 ? 0 : 3)); } }
            In("coping", u, front + .03f, high - .33f, l, .08f, .08f); In("coping", u, front + .03f, .12f, l, .08f, .06f); In("glass", u, front + .05f, .16f, l, .015f, high - .45f);
        }

        /// <summary>Bags on hooks up a wall, front to back. face 1: they look along the store away from the door's left end.</summary>
        void Hooks(System.Random rng, float u, float v0, float v1, float face, string section)
        {
            In("coping", u + face * .015f, (v0 + v1) / 2f, .3f, .03f, v1 - v0, 1.85f); In("brandin", u + face * .02f, (v0 + v1) / 2f, 2.15f, .05f, v1 - v0, .26f); var goods = StoreVisit.In(section).FindAll(i => StoreVisit.Goods[i].shape == "bag" && StoreVisit.Goods[i].h < .27f); int next = 0; if (goods.Count == 0) return;
            for (int r = 0; r < 5; r++) { int q = goods[next++ % goods.Count]; for (float v = v0 + .14f; v < v1 - .1f; v += .215f) { if (rng.Next(3) == 0) q = goods[next++ % goods.Count]; if (rng.Next(12) == 0) continue; float y = .36f + r * .355f; var g = StoreVisit.Goods[q]; Stand(q, F(v), y + .27f - g.h, U(u + face * .15f), face > 0f ? 180f : 0f, (float)rng.NextDouble() * 6f - 3f); In("steel", u + face * .1f, v, y + .275f, .14f, .006f, .006f); } }
        }

        // ---------------------------------------------------------------- the counter

        /// <summary>Where on the counter the scanner is (back from the glass), where your things wait, and where the bag stands.</summary>
        public const float ScanV = 3.50f, MatV = 3.74f, BagV = 3.20f, TopY = 1.045f;
        void Till(System.Random rng)
        {
            // The register: a screen for the clerk and one for you, keys, a drawer, a scanner, the card reader and the penny dish.
            In("dark", 4.98f, 2.62f, 1.04f, .40f, .44f, .10f); In("steel", 4.775f, 2.62f, 1.055f, .012f, .40f, .07f); In("dark", 5.0f, 2.62f, 1.14f, .06f, .08f, .16f); In("dark", 4.99f, 2.62f, 1.27f, .035f, .36f, .25f); In("screen", 4.971f, 2.62f, 1.285f, .006f, .33f, .22f); In("screen", 5.009f, 2.62f, 1.285f, .006f, .33f, .22f); Say("WELCOME", F(2.62f), 1.395f, U(4.966f), 0f, .0105f, new Color(.5f, 1f, .65f), "till");
            for (int i = 0; i < 4; i++) for (int k = 0; k < 6; k++) In(k == 5 ? "goods4" : "coping", 5.06f + i * .03f, 2.47f + k * .055f, 1.14f, .022f, .045f, .012f);
            In("dark", 4.74f, 2.98f, 1.04f, .10f, .09f, .035f); In("dark", 4.72f, 2.98f, 1.07f, .07f, .085f, .14f); In("screen", 4.681f, 2.98f, 1.125f, .004f, .066f, .07f); for (int i = 0; i < 3; i++) for (int k = 0; k < 3; k++) In("coping", 4.68f, 2.956f + k * .024f, 1.075f + i * .015f, .006f, .016f, .009f);
            Round("steel", F(2.26f), 1.075f, U(4.86f), .05f, .015f, 1, 14); In("dark", 4.90f, 2.24f, 1.04f, .14f, .14f, .012f); Round("dark", F(2.28f), 1.13f, U(5.02f), .018f, .18f, 1, 8); Say("TAKE A PENNY", F(1.42f), 1.075f, U(4.63f), 0f, .008f, White); Round("steel", F(1.42f), 1.052f, U(4.74f), .055f, .02f, 1, 12); for (int i = 0; i < 6; i++) Round("goods6", F(1.42f) + .028f * Mathf.Cos(i * 1.05f), 1.064f, U(4.74f) + .028f * Mathf.Sin(i * 1.05f), .0095f, .003f, 1, 8);
            // The rubber mat where you put your things down.
            In("dark", 4.94f, 4.02f, 1.04f, .52f, .66f, .004f); In("steel", 5.0f, ScanV, 1.04f, .30f, .20f, .006f); In("screen", 5.0f, ScanV, 1.046f, .22f, .13f, .002f); In("neonpink", 5.0f, ScanV, 1.0485f, .20f, .006f, .001f); In("neonpink", 5.0f, ScanV, 1.0485f, .006f, .11f, .001f); // and the scanner's glass, let into the counter
            // Scratch-offs under glass, lighters, the little shots, mints, roses nobody planned on.
            var tickets = StoreVisit.In("tickets"); In("wood", 4.95f, 4.98f, 1.04f, .34f, .86f, .02f); In("dark", 4.93f, 4.98f, 1.06f, .02f, .86f, .42f); for (int i = 0; i < tickets.Count; i++) for (int k = 0; k < 2; k++) Stand(tickets[i], F(4.62f + i * .178f), 1.075f + k * .20f, U(4.90f), 0f); In("brandin", 4.915f, 4.98f, 1.48f, .03f, .86f, .16f); Say("SCRATCH-OFFS", F(4.98f), 1.56f, U(4.895f), 0f, .0165f, White);
            for (int i = 0; i < 9; i++) Round(new[] { "goods1", "goods2", "goods3", "slush3" }[i % 4], F(1.62f + (i % 3) * .035f), 1.08f, U(4.75f + i / 3 * .035f), .012f, .08f, 1, 6); int shot = StoreVisit.IndexOf("shot"); if (shot >= 0) { In("goods1", 4.78f, 1.92f, 1.04f, .16f, .26f, .03f); for (int i = 0; i < 5; i++) for (int k = 0; k < 2; k++) Stand(shot, F(1.82f + i * .05f), 1.07f + 0f * k, U(4.72f + k * .06f), 0f); }
        }
    }
}
