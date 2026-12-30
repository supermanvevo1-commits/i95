using System.Collections.Generic;
using SurviveI95.Sim;
using SurviveI95.World;
using UnityEngine;

namespace SurviveI95.Game
{
    /// <summary>
    /// The store at a gas station, inside and out, drawn from the same boxes that stop someone walking (StorePlan). Outside it belongs
    /// to its station's style; inside every one is the same crammed Florida corner store: aisles of candy with a price tag under
    /// everything, a wall of lit coolers, a dropped ceiling, a plank floor scuffed down the middle, socks on a rack.
    /// </summary>
    public partial class SiteGeo
    {
        // From the store's own terms (StorePlan: along from the door, back from the glass) to the lot's.
        float U(float u) => site.Store.DoorS + u; float F(float v) => site.Store.FrontLat + v;
        /// <summary>A box in the store: middle along, middle back, bottom and size.</summary>
        void In(string m, float u, float v, float y, float along, float deep, float high) => Box(m, F(v), y + high / 2f, U(u), deep, high, along);
        /// <summary>Lights inside the store, on day and night.</summary>
        public readonly List<Vector3> Indoors = new List<Vector3>();
        const float SE = StorePlan.Long / 2f, SD = StorePlan.Deep, SW = StorePlan.Wall, SCeil = StorePlan.Ceiling, Fl = .03f;

        void Store(LotBox b)
        {
            const float Top = 5f; var rng = new System.Random(site.Row.id.Length * 31 + 7);
            // The shell: solid back and ends, and a glass front between posts with a low wall under it. A lining inside, so brick stays outside.
            In("wall", 0f, SD - SW / 2f, -1f, SE * 2f, SW, Top + 1f); foreach (float e in new[] { -1f, 1f }) In("wall", e * (SE - SW / 2f), SD / 2f, -1f, SW, SD, Top + 1f);
            In("front", 0f, SW / 2f, 2.75f, SE * 2f, SW, Top - 2.75f); In("roof", 0f, SD / 2f, Top - .16f, SE * 2f - .1f, SD - .1f, .12f);
            foreach (float e in new[] { -1f, 1f })
            {
                float from = StorePlan.DoorHalf, wide = SE - from; In("front", e * (from + wide / 2f), SW / 2f, -1f, wide, SW, 1.45f); In("glass", e * (from + wide / 2f), SW / 2f, .45f, wide, .03f, 2.3f);
                for (int i = 0; i <= 8; i++) In("mullion", e * (from + .05f + (wide - .1f) * i / 8f), SW / 2f, .45f, .07f, SW + .02f, 2.3f); In("mullion", e * (from + wide / 2f), SW / 2f, .45f, wide, SW + .03f, .06f); In("mullion", e * (from + wide / 2f), SW / 2f, 2.69f, wide, SW + .03f, .06f);
                In("glass", e * 1.75f, -.12f, .05f, 1.1f, .03f, 2.35f); In("mullion", e * 1.2f, -.12f, .05f, .05f, .06f, 2.35f); In("mullion", e * 2.28f, -.12f, .05f, .05f, .06f, 2.35f); // the sliding doors, standing open
                In("lining", e * (SE - SW - .012f), SD / 2f, Fl, .02f, SD - SW * 2f, SCeil);
            }
            In("mullion", 0f, SW / 2f, 2.38f, 2.3f, SW + .08f, .12f); In("lining", 0f, SD - SW - .012f, Fl, SE * 2f - SW * 2f, .02f, SCeil); In("lining", 0f, SW + .012f, 2.75f, SE * 2f - SW * 2f, .02f, SCeil - 2.75f);
            In("tile", 0f, SD / 2f, -.4f, SE * 2f - SW, SD - SW, .4f + Fl); In("ceiling", 0f, SD / 2f, SCeil, SE * 2f - SW, SD - SW, .1f); In("dark", 0f, 1f, Fl, 2.4f, 1.4f, .012f);
            // Long bare tubes in the ceiling, two rows, and an air vent gone gray.
            for (int i = -3; i <= 3; i++) foreach (float v in new[] { 3f, 7f, 10.1f }) { In("steel", i * 5f, v, SCeil - .05f, 2.5f, .16f, .05f); In("tube", i * 5f, v, SCeil - .085f, 2.42f, .075f, .05f); }
            foreach (float u in new[] { -11f, 6.5f }) In("dark", u, 5.2f, SCeil - .012f, 1.2f, .6f, .02f); for (int i = -2; i <= 2; i++) foreach (float v in new[] { 4.1f, 8.8f }) Indoors.Add(new Vector3(F(v) + Half, H(U(0f)) + SCeil - .45f, U(i * 7.2f)));
            // Outside: the walk, ice, posters on the glass.
            In("concrete", 0f, -1.1f, 0f, SE * 2f + .6f, 2.2f, .05f); In("trailer", 5.5f, -.7f, .05f, 1.9f, .9f, 1.9f); Card("posters", F(-1.165f), 1.05f, U(5.5f), 90f, 1.7f, 1.6f, Ad(8)); In("wall2", 0f, SD - SW - .03f, 2.62f, SE * 2f - SW * 2f, .03f, .06f);
            Face(Top); Shelves(rng); Fittings(rng); Clutter(rng);
        }

        // ---------------------------------------------------------------- outside, by style

        void Face(float top)
        {
            float endS = RouteSite.StoreFrom - .02f;
            switch (Look)
            {
                case "night":
                    // Brick piers between the windows, a dark cap along the top, wall lamps washing down, and the red tube sign.
                    foreach (float u in new[] { -17.2f, -11.8f, -6.4f, 6.4f, 11.8f, 17.2f }) { In("front", u, SW / 2f - .02f, .4f, 1.5f, SW + .1f, 2.4f); Sconce(-.12f, u); }
                    In("front", 0f, SW / 2f, top, SE * 2f, SW, .55f); foreach (float e in new[] { -1f, 1f }) In("front", e * (SE - SW / 2f), SD / 2f, top, SW, SD, .55f); In("coping", 0f, SW / 2f, top + .55f, SE * 2f + .1f, SW + .14f, .08f); foreach (float e in new[] { -1f, 1f }) In("coping", e * (SE - SW / 2f), SD / 2f, top + .55f, SW + .14f, SD, .08f);
                    Card("neonsign", F(-.1f), 4.05f, U(-9.2f), 90f, 4.9f, 1.84f, new Rect(0, 0, 1, 1)); Spill(site.Store.FrontLat - 1.1f, 3.9f, U(-9.2f), "FF1A14", 11f, 16f);
                    Card("neonsign", F(5.2f), 3.5f, endS - .06f, 0f, 5.6f, 2.1f, new Rect(0, 0, 1, 1)); Spill(site.Store.FrontLat + 5.2f, 3.3f, endS - 1.2f, "FF1A14", 13f, 24f);
                    foreach (float v in new[] { 1.2f, 9.8f }) { Box("coping", F(v), 2.9f, endS - .1f, .16f, .34f, .16f); Shines.Add(new Shine { At = new Vector3(F(v) + Half, H(endS) + 2.75f, endS - .28f), Color = new Color(1f, .74f, .42f), Range = 6f, Power = 14f, Down = true }); }
                    NameSign(F(-.1f), 4.05f, U(8.4f), 90f, .62f); break;
                case "travel":
                    // Stone to the sill, a gabled stone porch with the badge in its arch, green metal awnings over the glass.
                    foreach (float e in new[] { -1f, 1f }) { In("stone", e * (1.1f + (SE - 1.1f) / 2f), SW / 2f - .04f, -1f, SE - 1.1f, SW + .1f, 1.5f); In("trimlight", e * (1.1f + (SE - 1.1f) / 2f), SW / 2f - .07f, .5f, SE - 1.1f, SW + .18f, .09f); In("stone", e * 2.75f, -.35f, 0f, 1f, 1.1f, 5.3f); In("trimlight", e * 2.75f, -.35f, 5.3f, 1.2f, 1.3f, .16f); In("stone", e * (SE - .5f), SW / 2f - .06f, -1f, 1f, SW + .14f, top + 1f); }
                    In("fascia", 0f, -.35f, 3.1f, 4.5f, .9f, 2.5f); Arch(F(-.35f), U(0f), 6.7f, 5.4f, 2.1f, 1f); Emblem(F(-.92f), 5.55f, U(0f), 90f, 2.5f); Spill(site.Store.FrontLat - 2f, 4.6f, U(0f), "FFE2A8", 9f, 9f);
                    foreach (float u in new[] { -14.6f, -10.2f, -5.8f, 5.8f, 10.2f, 14.6f }) Awning(u, 3.9f); In("trimdark", 0f, SW / 2f - .05f, top, SE * 2f + .3f, SW + .3f, .3f); foreach (float e in new[] { -1f, 1f }) In("trimdark", e * (SE - SW / 2f), SD / 2f, top, SW + .3f, SD, .3f);
                    NameSign(F(-.06f), 4.2f, U(-9.5f), 90f, .62f); NameSign(F(-.06f), 4.2f, U(9.5f), 90f, .62f); Mural(); break;
                case "neon":
                    // Black band with white words, a red line under it and ribbed steel above.
                    In("ribdark", 0f, SW / 2f - .05f, 3.75f, SE * 2f + .1f, SW + .1f, top - 3.35f); In("coping", 0f, SW / 2f - .12f, 2.72f, SE * 2f + .2f, SW + .25f, 1.05f); In("edge", 0f, SW / 2f - .14f, 2.66f, SE * 2f + .24f, SW + .27f, .07f); foreach (float e in new[] { -1f, 1f }) { In("ribdark", e * (SE - SW / 2f - .02f), SD / 2f, 3.4f, SW + .1f, SD, top - 3f); In("fasciaglow", e * (SE - .3f), SW / 2f - .06f, 0f, .62f, SW + .16f, 2.7f); }
                    Say("NEVER CLOSED", F(-.27f), 3.24f, U(-10.5f), 90f, .085f, White); Say("COFFEE  ·  HOT FOOD  ·  COLD BEER", F(-.27f), 3.24f, U(9f), 90f, .06f, White); NameSign(F(-.28f), 3.24f, U(0f), 90f, .42f); for (int i = -3; i <= 3; i++) Spill(site.Store.FrontLat - 1.4f, 2.7f, U(i * 5.6f), "FF1408", 8f, 11f);
                    Emblem(F(4f), 3f, endS - .24f, 0f, 2.6f); Spill(site.Store.FrontLat + 4f, 2.6f, endS - 1.6f, "FF1408", 13f, 26f); break;
                default:
                    // Eyebrows over the windows, blue lines, a stepped fin with the badge, portholes on the end.
                    In("trimlight", 0f, -.45f, 2.74f, SE * 2f + .3f, 1.1f, .13f); In("trimlight", 0f, -.12f, 3.5f, SE * 2f + .2f, .45f, .1f); foreach (float y in new[] { 2.86f, 3.62f, 4.72f }) In("edge", 0f, SW / 2f - .13f, y, SE * 2f + .1f, SW, .05f); In("trimlight", 0f, SD / 2f, top - .05f, SE * 2f + .3f, SD + .3f, .16f);
                    foreach (var (w, h, d) in new[] { (3.6f, 6.2f, .5f), (2.5f, 7.6f, .8f), (1.4f, 9f, 1.1f) }) In("front", 0f, -.1f - d / 2f + .4f, 2.9f, w, d, h - 2.9f); foreach (float e in new[] { -.8f, .8f }) In("edge", e, -.82f, 3.3f, .06f, .05f, 5.4f); Emblem(F(-.95f), 6.4f, U(0f), 90f, 2.1f); foreach (float u in new[] { -9.6f, 9.6f }) { In("brandin", u, -.06f, 3.8f, 3.7f, .06f, .76f); NameSign(F(-.105f), 4.18f, U(u), 90f, .5f); } Spill(site.Store.FrontLat - 1.6f, 5f, U(0f), "35D6FF", 10f, 10f); foreach (float u in new[] { -12f, 12f }) Spill(site.Store.FrontLat - 1.4f, 3.4f, U(u), "35D6FF", 9f, 6f);
                    Mural(); break;
            }
        }

        void Sconce(float v, float u) { In("coping", u, v - .07f, 2.2f, .16f, .15f, .34f); In("lamp", u, v - .07f, 2.17f, .1f, .1f, .03f); Shines.Add(new Shine { At = new Vector3(F(v - .22f) + Half, H(U(u)) + 2.15f, U(u)), Color = new Color(1f, .74f, .42f), Range = 5f, Power = 9f, Down = true }); }
        void Awning(float u, float wide)
        {
            Vector3 V(float v, float y, float q) => new Vector3(F(v) + Half, H(U(q)) + y, U(q)); float a = u - wide / 2f, e = u + wide / 2f; Quad("awning", V(-.02f, 3.55f, a), V(-1.25f, 2.75f, a), V(-1.25f, 2.75f, e), V(-.02f, 3.55f, e), Vector3.up); Quad("awning", V(-.02f, 3.52f, a), V(-1.25f, 2.72f, a), V(-1.25f, 2.72f, e), V(-.02f, 3.52f, e), Vector3.down); Quad("awning", V(-1.25f, 2.76f, a), V(-1.25f, 2.55f, a), V(-1.25f, 2.55f, e), V(-1.25f, 2.76f, e), Vector3.left);
            foreach (float q in new[] { a, e }) Tri("awning", V(-.02f, 3.55f, q), V(-1.25f, 2.75f, q), V(-.02f, 2.75f, q), true);
        }

        // ---------------------------------------------------------------- what's for sale

        void Fittings(System.Random rng)
        {
            foreach (var o in site.Store.Solids)
            {
                float u = o.S - site.Store.DoorS, v = o.Lat - site.Store.FrontLat, l = o.HalfS * 2f, d = o.HalfLat * 2f;
                switch (o.Kind)
                {
                    case "cooler": Coolers(rng, u, v, l, d, o.Height); In("lining", u, v, o.Height, l, d, SCeil - o.Height); break;
                    case "coffee":
                        In("wood", u, v, Fl, l, d, .85f); In("counter", u, v, .88f, l + .04f, d + .04f, .05f); for (int i = 0; i < 4; i++) { In("steel", u - .08f, v - 1.8f + i * .55f, .93f, .32f, .3f, .5f); In("dark", u + .14f, v - 1.8f + i * .55f, .95f, .12f, .14f, .2f); In("glow", u + .085f, v - 1.8f + i * .55f, 1.3f, .01f, .16f, .06f); }
                        for (int i = 0; i < 5; i++) Round(i % 2 == 0 ? "white" : "goods1", F(v + .6f + i * .13f), 1.03f + .02f * (i % 3), U(u), .042f, .2f + .04f * (i % 3), 1, 10); Card("posters", F(v), 2f, U(-SE + SW + .03f), 180f, 1.9f, 1f, Ad(6)); break;
                    case "hot":
                        In("steel", u, v, Fl, l, d, .87f); In("counter", u, v, .9f, l + .04f, d + .04f, .05f); In("glass", u - .9f, v, .95f, 1.5f, .5f, .4f); for (int i = 0; i < 7; i++) { var to = Lot(F(v - .18f + i * .06f), 1.02f, U(u - .9f)); Round("steel", F(v - .18f + i * .06f), .985f, U(u - .9f), .018f, 1.35f, 2, 8); if (i < 6) for (int k = 0; k < 5; k++) if (rng.NextDouble() > .2) Tube(k == 3 ? "wood" : "sausage", to, 7, new Ring(.03f, .02f, -.55f + k * .24f, .004f, .004f), new Ring(.03f, .02f, -.53f + k * .24f, .016f, .016f), new Ring(.03f, .02f, -.37f + k * .24f, .016f, .016f), new Ring(.03f, .02f, -.35f + k * .24f, .004f, .004f)); }
                        In("lamp", u - .9f, v + .1f, 1.33f, 1.4f, .05f, .02f); In("steel", u + 1.1f, v, .95f, .9f, .5f, .35f); In("lamp", u + 1.1f, v - .1f, 1.28f, .7f, .1f, .02f); In("lining", u, SD - SW - .06f, 1.6f, l, .06f, .02f); Card("posters", F(SD - SW - .04f), 2.15f, U(u - .7f), 90f, 1.3f, 1.05f, Ad(10)); Card("posters", F(SD - SW - .04f), 2.15f, U(u + .85f), 90f, 1.1f, 1.05f, Ad(4)); break;
                    case "auto": In("dark", u, v, Fl, l, .06f, o.Height); foreach (float y in new[] { .15f, .6f, 1.05f, 1.5f }) { In("dark", u, v, y, l, d, .03f); In("raillight", u, v - d / 2f, y - .03f, l, .008f, .045f); Row(rng, u, v - .05f, y + .03f, l, .25f, .31f, StoreVisit.In("auto"), (int)(y * 7f)); } break;
                    case "stack": for (int i = 0; i < 3; i++) for (int j = 0; j < 2; j++) for (int k = 0; k < 5 - i - j; k++) { int c = new[] { 0, 2, 3 }[(i + j) % 3]; string cc = new[] { "goods1", "goods4", "goods6" }[(i + j) % 3]; float cu = u - .4f + i * .4f, cv = v - .25f + j * .5f, y = Fl + k * .25f; In(cc, cu, cv, y, .385f, .48f, .24f); foreach (float e in new[] { -1f, 1f }) Card("drinks", F(cv + e * .242f), y + .12f, U(cu), e < 0f ? 90f : -90f, .36f, .22f, LabelUv(c)); } Card("posters", F(v - .58f), 1.6f, U(u), 90f, .8f, .5f, Ad(14)); break;
                    case "atm": In("sign", u, v, Fl, l, d, 1.5f); In("edge", u, v, 1.53f, l, d * .6f, .25f); In("glow", u, v + d / 2f, 1.1f, .4f, .03f, .3f); In("dark", u, v + d / 2f, .8f, .5f, .06f, .2f); Say("ATM", F(v + d * .32f), 1.66f, U(u), -90f, .05f, White); break;
                    case "arcade": Arcade(u, v, l, d); break;
                    case "freezer": In("trailer", u, v, Fl, l, d, .8f); In("coping", u, v, .8f, l + .02f, d + .02f, .06f); In("coldwall", u, v, .56f, l - .1f, d - .1f, .02f); In("glass", u, v, .87f, l - .04f, d - .04f, .02f); for (int i = 0; i < 9; i++) for (int j = 0; j < 3; j++) { float a = U(u - l / 2f + .16f + i * .2f); int cell = (i * 11 + j * 5) % 64; var c = new Vector3(F(v - .2f + j * .2f) + Half, H(a) + .66f + .01f * ((i + j) % 3), a); Pane("goods", c + new Vector3(-.09f, 0f, .08f), c + new Vector3(-.09f, 0f, -.08f), c + new Vector3(.09f, .02f, -.08f), c + new Vector3(.09f, .02f, .08f), Cell(cell, 8, 8)); } Card("posters", F(v + d / 2f + .012f), .42f, U(u - .45f), -90f, .62f, .62f, Ad(13)); Card("posters", F(v + d / 2f + .012f), .42f, U(u + .45f), -90f, .62f, .62f, Ad(8)); Say("ICE CREAM", F(v), 1.95f, U(u), -90f, .06f, White); In("brandin", u, v - .02f, 1.74f, 1.7f, .04f, .42f); foreach (float e in new[] { -.8f, .8f }) In("steel", u + e, v - .02f, .86f, .03f, .03f, .9f); break;
                    case "counter": In("counterside", u, v, Fl, l, d, o.Height - .09f); In("coping", u, v, Fl, l + .015f, d + .015f, .1f); In("counter", u, v, o.Height - .06f, l + .08f, d + .08f, .05f); break;
                    case "smokes": In("dark", u, v, Fl, l, d, o.Height); Smokes(rng, u, v, d - .3f, l); break;
                    case "restroom": In("lining", u, v, Fl, l, d, SCeil - Fl); In("trim", u, v - d / 2f - .02f, Fl, .95f, .05f, 2.1f); In("steel", u + .36f, v - d / 2f - .06f, 1f, .12f, .05f, .04f); Say("RESTROOM", F(v - d / 2f - .06f), 2.35f, U(u), 90f, .04f, Black); Say("KEY AT\nCOUNTER", F(v - d / 2f - .06f), 1.55f, U(u), 90f, .02f, White); Card("posters", F(v - d / 2f - .03f), 1.75f, U(u - 1.6f), 90f, .9f, .9f, Ad(13)); break;
                }
            }
            // The tall beach picture between the coolers and the hot food, as every one of these has.
            In("lining", -.5f, SD - SW - .12f, Fl, 1.1f, .2f, SCeil); Card("posters", F(SD - SW - .23f), 1.75f, U(-.5f), 90f, 1f, 3.1f, Ad(1));
        }
        static Rect LabelUv(int cell) { var r = Cell(cell, 8, 4); return new Rect(r.x, r.y + r.height * .31f, r.width * .5f, r.height * .36f); }

        // ---------------------------------------------------------------- the clutter that makes it real

        void Clutter(System.Random rng)
        {
            float R() => (float)rng.NextDouble();
            Till(rng);
            // Words over things, so you can find them from the door.
            void Hang(string text, float u, float v) { In("brandin", u, v, 2.75f, .25f + text.Length * .19f, .05f, .38f); Say(text, F(v - .04f), 2.94f, U(u), 90f, .042f, White); }
            Hang("HOT FOOD", 2.2f, 10.9f); Hang("CAR STUFF", 8.3f, 10.9f);
            In("brandin", 4.95f, 3.3f, 2.6f, .05f, 1.9f, .38f); Say("PAY HERE", F(3.3f), 2.79f, U(4.91f), 0f, .042f, White); In("brandin", -17.1f, 4.1f, 2.6f, .05f, 1.5f, .38f); Say("COFFEE", F(4.1f), 2.79f, U(-17.06f), 180f, .042f, White);
            In("brandin", 0f, SD - SW - .03f, 2.72f, SE * 2f - SW * 2f, .02f, .34f); In("edge", 0f, SD - SW - .04f, 2.68f, SE * 2f - SW * 2f, .03f, .03f);
            // Slush on the coffee counter, going round in three colors that aren't found in nature.
            float cu = -17.4f; string[] slush = { "slush1", "slush2", "slush3" }; for (int i = 0; i < 3; i++) { In("steel", cu, 5.15f + i * .42f, .93f, .42f, .4f, .22f); Round(slush[i], F(5.15f + i * .42f), 1.4f, U(cu), .15f, .46f, 1, 16); In("dark", cu, 5.15f + i * .42f, 1.63f, .4f, .38f, .1f); }
            // Hats, sunglasses and Florida for sale by the door, and what's on the walls.
            Round("steel", F(9.6f), .95f, U(5.2f), .03f, 1.8f, 1, 7); for (int i = 0; i < 4; i++) for (int k = 0; k < 6; k++) { float a = k * Mathf.PI / 3f + i * .4f; int gift = StoreVisit.IndexOf(new[] { "sunscreen", "cards", "greeting", "toy", "poncho", "freshener" }[(k + i) % 6]); if (gift >= 0) Stand(gift, F(9.6f) + Mathf.Cos(a) * .24f, .5f + i * .36f, U(5.2f) + Mathf.Sin(a) * .24f, 60f * k, R() * 8f - 4f); }
            Say("T-SHIRTS 3 FOR $20", F(SD - SW - .06f), 2.3f, U(5.6f), 90f, .04f, Black); for (int i = 0; i < 4; i++) Shirt(new[] { "flower", "goods3", "goods6", "goods4" }[i], 4.35f + i * .85f, SD - SW - .05f);
            Card("posters", F(SW + .03f), 2.05f, U(7.2f), -90f, 1.2f, 1f, Ad(5)); Card("posters", F(SW + .03f), 2.05f, U(8.7f), -90f, 1f, 1f, Ad(9)); Poster("dark", "LOTTO", F(5.35f), 1.28f, U(8.6f), 90f, .8f, .34f, .05f, new Color(1f, .85f, .2f)); Poster("sign", "NO SHIRT  NO SHOES\nNO GAS", F(.42f), 1.9f, U(-1.95f), -90f, 1.1f, .5f, .03f, White);
            // Over the cooler doors, a band in the station's color; bags on hooks where a wall would be bare; a board nobody's cleared since 2019.
            In("brandin", -9.3f, 11.035f, 2.6f, 16.2f, .02f, .56f); foreach (float y in new[] { 2.56f, 3.17f }) In("edge", -9.3f, 11.02f, y, 16.2f, .03f, .03f); Say("ICE COLD DRINKS", F(11f), 2.88f, U(-9.3f), 90f, .1f, White); foreach (var (u, p) in new[] { (-15.9f, 0), (-14.4f, 1), (-4.2f, 3), (-2.6f, 14) }) Card("posters", F(11.015f), 2.88f, U(u), 90f, .6f, .6f, Ad(p));
            Hooks(rng, -SE + SW + .02f, 7f, 10.7f, 1f, "chips"); Hooks(rng, 10.02f, .5f, 5.4f, 1f, "jerky"); Hooks(rng, SE - SW - .02f, 4.2f, 7.2f, -1f, "candy");
            In("wood", 16.65f, 7.38f, 1.05f, 2f, .03f, 1.1f); foreach (var (u, y, p, r) in new[] { (-.75f, 1.8f, 5, 3f), (-.25f, 1.75f, 7, -4f), (.3f, 1.82f, 12, 2f), (.75f, 1.7f, 9, -2f), (-.65f, 1.32f, 14, -3f), (-.1f, 1.28f, 10, 1f), (.5f, 1.3f, 4, 5f) }) Card("posters", F(7.355f), y, U(16.65f + u), 90f, .4f, .4f, Ad(p), r);
            // The front of the counter, where your eyes land while you wait: gum, bars and scratch cards.
            foreach (var (v0, v1) in new[] { (1.3f, 2.8f), (3.9f, 5.4f) })
            {
                foreach (float e in new[] { v0, v1 }) In("coping", 4.47f, e, Fl, .27f, .025f, .84f); In("coping", 4.585f, (v0 + v1) / 2f, Fl, .02f, v1 - v0, .84f);
                foreach (float y in new[] { .1f, .36f, .62f }) { In("coping", 4.47f, (v0 + v1) / 2f, y, .25f, v1 - v0, .015f); In("raillight", 4.343f, (v0 + v1) / 2f, y - .012f, .006f, v1 - v0, .036f); var sweets = StoreVisit.In("candy").FindAll(q => StoreVisit.Goods[q].shape != "bar"); int sweet = rng.Next(99); for (float v = v0 + .09f; v < v1 - .07f && sweets.Count > 0; v += .137f) { if (rng.Next(3) == 0) sweet++; int q = sweets[sweet % sweets.Count]; if (rng.Next(14) > 0) Stand(q, F(v), y + .018f, U(4.36f + R() * .02f), 0f, R() * 5f - 2.5f, 0f, Mathf.Min(.125f / StoreVisit.Goods[q].w, .19f / StoreVisit.Goods[q].h)); } }
            }
            Card("posters", F(3.35f), .6f, U(4.588f), 0f, .8f, .8f, Ad(5));
            // The sock rack: nobody knows why, but there always is one.
            Round("coping", F(10.1f), 1f, U(-2.3f), .02f, 1.9f, 1, 7); Round("coping", F(10.1f), .06f, U(-2.3f), .22f, .05f, 1, 12); string[] sock = { "goods1", "slush2", "flower", "goods2", "leaf", "white", "goods3", "orange" };
            for (int i = 0; i < 3; i++) for (int k = 0; k < 7; k++) { float a = k * .9f + i * .5f, x = Mathf.Cos(a) * .15f, z = Mathf.Sin(a) * .15f; var to = Lot(F(10.1f) + x, 1.75f - i * .5f, U(-2.3f) + z, 1f, a * 57f); string m = sock[rng.Next(8)]; Tube(m, to, 7, new Ring(0f, 0f, 0f, .03f, .012f), new Ring(0f, -.2f, 0f, .032f, .014f), new Ring(0f, -.29f, .02f, .032f, .02f), new Ring(0f, -.35f, .09f, .028f, .016f), new Ring(0f, -.35f, .13f, .008f, .008f)); Round("white", F(10.1f) + x, 1.735f - i * .5f, U(-2.3f) + z, .034f, .03f, 1, 7); }
            // A bin of dollar candy in the way, a wet floor sign, the mop bucket.
            In("goods3", -1.9f, 5.6f, Fl, .7f, .7f, .62f); for (int i = 0; i < 26; i++) { float x = R() * .56f - .28f, z = R() * .56f - .28f; var c = new Vector3(F(5.6f) + Half + x, H(U(-1.9f)) + .68f + R() * .08f, U(-1.9f) + z); float a = R() * 6.28f; var r = new Vector3(Mathf.Cos(a), (R() - .5f) * .5f, Mathf.Sin(a)) * .07f; var f = new Vector3(-Mathf.Sin(a), (R() - .5f) * .5f, Mathf.Cos(a)) * .08f; int cell = rng.Next(64); Pane("goods", c - r - f, c + r - f, c + r + f, c - r + f, Cell(cell, 8, 8)); Pane("goods", c + r - f, c - r - f, c - r + f, c + r + f, Cell(cell, 8, 8)); } Say("2 / $1", F(5.24f), .42f, U(-1.9f), 90f, .05f, White);
            { var to = Lot(F(8.6f), Fl, U(1.9f)); foreach (float e in new[] { -1f, 1f }) { Vector3 a = new Vector3(-.14f, 0f, e * .17f), b = new Vector3(.14f, 0f, e * .17f), c = new Vector3(.09f, .62f, 0f), d = new Vector3(-.09f, .62f, 0f); Quad("yellow", to(a), to(b), to(c), to(d), Vector3.forward * e); Quad("yellow", to(a), to(b), to(c), to(d), Vector3.forward * -e); } }
        }
    }
}
