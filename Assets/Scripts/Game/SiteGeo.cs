using System.Collections.Generic;
using SurviveI95.Sim;
using SurviveI95.World;
using UnityEngine;

namespace SurviveI95.Game
{
    /// <summary>
    /// The shapes of a truck yard or gas station (10.5d), worked out from the same boxes the truck bumps into, so what you see is
    /// what's solid. Only lists of corners, by material: SiteView turns them into meshes. In the lot's own space: x away from
    /// the exit road, y up, z along it, from the lot's first corner.
    /// </summary>
    public partial class SiteGeo
    {
        public class Part { public readonly List<Vector3> V = new List<Vector3>(), N = new List<Vector3>(); public readonly List<int> T = new List<int>(); }
        public struct Label { public string Text, Key; public Vector3 At; public float Yaw, Size; public Color Ink; }
        public readonly Dictionary<string, Part> Parts = new Dictionary<string, Part>();
        public readonly List<Label> Labels = new List<Label>();
        /// <summary>Where the lot's lights shine down from.</summary>
        public readonly List<Vector3> Lamps = new List<Vector3>();
        readonly RouteSite site; float Half => site.Half;

        static readonly Color White = new Color(.95f, .95f, .93f), Black = new Color(.05f, .05f, .05f), Amber = new Color(1f, .72f, .12f);

        public SiteGeo(RouteSite s) { site = s; Ground(); foreach (var b in s.Boxes) Solid(b); if (s.IsStation) Station(); else Yard(); }

        // ---------------------------------------------------------------- building blocks

        Part P(string m) { if (!Parts.TryGetValue(m, out var p)) Parts[m] = p = new Part(); return p; }
        /// <summary>The exit road's pavement is drawn 5 cm over its center line; the lot's is level with it.</summary>
        float H(float s) => site.GroundY(s) - site.Origin.y + .045f;

        void Quad(string m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 facing)
        {
            var p = P(m); var n = Vector3.Cross(b - a, c - a).normalized; if (Vector3.Dot(n, facing) < 0f) { var t = b; b = d; d = t; n = -n; }
            int i = p.V.Count; p.V.Add(a); p.V.Add(b); p.V.Add(c); p.V.Add(d); for (int k = 0; k < 4; k++) p.N.Add(n);
            p.T.Add(i); p.T.Add(i + 1); p.T.Add(i + 2); p.T.Add(i); p.T.Add(i + 2); p.T.Add(i + 3);
        }

        /// <summary>A box by its middle (offset, height, along) and full size, over the ground there.</summary>
        void Box(string m, float lat, float y, float s, float wLat, float hUp, float lS)
        {
            float x = lat + Half, g = H(s); var a = new Vector3(x - wLat / 2f, g + y - hUp / 2f, s - lS / 2f); var b = new Vector3(x + wLat / 2f, g + y + hUp / 2f, s + lS / 2f);
            Vector3 V(int i) => new Vector3((i & 1) == 0 ? a.x : b.x, (i & 2) == 0 ? a.y : b.y, (i & 4) == 0 ? a.z : b.z);
            Quad(m, V(0), V(2), V(6), V(4), new Vector3(-1, 0, 0)); Quad(m, V(1), V(3), V(7), V(5), new Vector3(1, 0, 0));
            Quad(m, V(2), V(3), V(7), V(6), new Vector3(0, 1, 0)); Quad(m, V(0), V(1), V(5), V(4), new Vector3(0, -1, 0));
            Quad(m, V(0), V(1), V(3), V(2), new Vector3(0, 0, -1)); Quad(m, V(4), V(5), V(7), V(6), new Vector3(0, 0, 1));
        }

        /// <summary>A round post, wheel or cap: axis 0 across, 1 up, 2 along.</summary>
        void Round(string m, float lat, float y, float s, float radius, float length, int axis, int sides = 12)
        {
            var c = new Vector3(lat + Half, H(s) + y, s); var ax = axis == 0 ? Vector3.right : axis == 1 ? Vector3.up : Vector3.forward; var u = axis == 0 ? Vector3.up : Vector3.right; var w = Vector3.Cross(ax, u);
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * 2f * Mathf.PI / sides, a1 = (i + 1) * 2f * Mathf.PI / sides; var d0 = u * Mathf.Cos(a0) + w * Mathf.Sin(a0); var d1 = u * Mathf.Cos(a1) + w * Mathf.Sin(a1); var h = ax * (length / 2f);
                Quad(m, c + d0 * radius - h, c + d1 * radius - h, c + d1 * radius + h, c + d0 * radius + h, d0 + d1);
                Quad(m, c + h, c + d0 * radius + h, c + d1 * radius + h, c + h, ax); Quad(m, c - h, c + d0 * radius - h, c + d1 * radius - h, c - h, -ax);
            }
        }

        /// <summary>Flat paint on the pavement.</summary>
        void Paint(string m, float lat, float s, float wLat, float lS)
        {
            float x = lat + Half, y0 = H(s - lS / 2f) + .025f, y1 = H(s + lS / 2f) + .025f, a = wLat / 2f, b = lS / 2f;
            Quad(m, new Vector3(x - a, y0, s - b), new Vector3(x + a, y0, s - b), new Vector3(x + a, y1, s + b), new Vector3(x - a, y1, s + b), Vector3.up);
        }

        void Frame(string m, float lat, float s, float wLat, float lS, float line = .12f)
        {
            Paint(m, lat - wLat / 2f, s, line, lS); Paint(m, lat + wLat / 2f, s, line, lS); Paint(m, lat, s - lS / 2f, wLat, line); Paint(m, lat, s + lS / 2f, wLat, line);
        }

        /// <summary>Words standing up. yaw 0 reads for someone driving along the lot, 90 for someone looking away from the exit road.</summary>
        void Say(string text, float lat, float y, float s, float yaw, float size, Color ink, string key = null) =>
            Labels.Add(new Label { Text = text, Key = key, At = new Vector3(lat + Half, H(s) + y, s), Yaw = yaw, Size = size, Ink = ink });

        // ---------------------------------------------------------------- the ground and what's solid

        void Ground()
        {
            // The pad, five meters at a time so it follows the exit road's climb, with a curb down to the grass around it.
            const float Down = 2.6f;
            for (float s = 0f; s < site.Length - .1f; s += 5f)
            {
                float e = Mathf.Min(site.Length, s + 5f), y0 = H(s), y1 = H(e), w = site.Depth; string m = "asphalt";
                Quad(m, new Vector3(0, y0, s), new Vector3(w, y0, s), new Vector3(w, y1, e), new Vector3(0, y1, e), Vector3.up);
                Quad("concrete", new Vector3(w, y0, s), new Vector3(w, y1, e), new Vector3(w, y1 - Down, e), new Vector3(w, y0 - Down, s), Vector3.right);
                Quad("concrete", new Vector3(0, y0, s), new Vector3(0, y1, e), new Vector3(0, y1 - Down, e), new Vector3(0, y0 - Down, s), -Vector3.right);
            }
            float d = site.Depth, h0 = H(0f), h1 = H(site.Length), L = site.Length;
            Quad("concrete", new Vector3(0, h0, 0), new Vector3(d, h0, 0), new Vector3(d, h0 - Down, 0), new Vector3(0, h0 - Down, 0), -Vector3.forward);
            Quad("concrete", new Vector3(0, h1, L), new Vector3(d, h1, L), new Vector3(d, h1 - Down, L), new Vector3(0, h1 - Down, L), Vector3.forward);
            // The driveways: concrete aprons from the exit road's edge to the pad.
            Apron(site.InFrom, site.InTo); Apron(site.OutFrom, site.OutTo);
        }

        Vector3 RoadEdge(float s)
        {
            site.ToExitRoad(site.World(s, -Half), out float rs, out _); var road = site.Exit.road; var w = road.Point(rs, road.HalfWidth(rs) + RoutePath.ExitWallGap - .1f);
            site.ToLot(w, out float ls, out float lat); return new Vector3(lat + Half, H(s) + .012f, ls);
        }

        void Apron(float from, float to)
        {
            for (float s = from; s < to - .1f; s += 3f)
            {
                float e = Mathf.Min(to, s + 3f); var a = RoadEdge(s); var b = RoadEdge(e);
                Quad("concrete", a, b, new Vector3(.3f, H(e) + .012f, e), new Vector3(.3f, H(s) + .012f, s), Vector3.up);
            }
            // Yellow posts either side, so the opening shows from the road.
            foreach (float s in new[] { from - .3f, to + .3f }) { Round("yellow", -Half + .3f, .55f, s, .11f, 1.1f, 1); Round("yellow", -Half - .35f, .55f, s, .11f, 1.1f, 1); }
        }

        void Solid(LotBox b)
        {
            float w = b.HalfLat * 2f, l = b.HalfS * 2f;
            switch (b.Kind)
            {
                case "fence":
                    // Chain link: posts, a rail top and bottom, and the mesh between as a see-through sheet.
                    bool along = l > w; float n = Mathf.Max(1f, Mathf.Round((along ? l : w) / 5f));
                    for (int i = 0; i <= n; i++) { float k = i / n * 2f - 1f; Round("steel", b.Lat + (along ? 0f : k * b.HalfLat), 1.15f, b.S + (along ? k * b.HalfS : 0f), .045f, 2.3f, 1, 6); }
                    for (int i = 0; i < n; i++)
                    {
                        float k0 = i / n * 2f - 1f, k1 = (i + 1) / n * 2f - 1f, s0 = b.S + (along ? k0 * b.HalfS : 0f), s1 = b.S + (along ? k1 * b.HalfS : 0f), x0 = b.Lat + Half + (along ? 0f : k0 * b.HalfLat), x1 = b.Lat + Half + (along ? 0f : k1 * b.HalfLat);
                        void Sheet(string m, float y0, float y1, Vector3 face) => Quad(m, new Vector3(x0, H(s0) + y0, s0), new Vector3(x1, H(s1) + y0, s1), new Vector3(x1, H(s1) + y1, s1), new Vector3(x0, H(s0) + y1, s0), face);
                        var f = along ? Vector3.right : Vector3.forward; foreach (var dir in new[] { f, -f }) { Sheet("mesh", .05f, 2.2f, dir); Sheet("steel", 2.2f, 2.27f, dir); Sheet("steel", .05f, .1f, dir); }
                    }
                    break;
                case "pole": Round("steel", b.Lat, 5.5f, b.S, .12f, 11f, 1, 8); Box("concrete", b.Lat, .35f, b.S, .7f, .7f, .7f); Box("steel", b.Lat + 1.1f, 10.9f, b.S, 2.4f, .1f, .12f); Box("lamp", b.Lat + 2f, 10.82f, b.S, .8f, .1f, .4f); Lamps.Add(new Vector3(b.Lat + Half + 2f, H(b.S) + 10.6f, b.S)); break;
                case "trailer": ParkedTrailer(b); break;
                case "island": Box("concrete", b.Lat, .08f, b.S, w, .16f, l); foreach (float e in new[] { -1f, 1f }) Round("yellow", b.Lat, .5f, b.S + e * (b.HalfS - .3f), .1f, 1f, 1, 8); if (b.HalfS > 5f) IslandThings(b); break;
                case "bed": Bed(b); break; case "palm": break; case "ice": break; case "foodtruck": FoodTruck(b); break; case "table": Table(b); break; case "bulbpole": Round("wood", b.Lat, 1.9f, b.S, .06f, 3.8f, 1, 7); break; case "dumpsters": Dumpsters(b); break; case "air": Air(b); break; case "propane": Propane(b); break;
                case "store": Store(b); break;
                default: // the warehouse
                    Box("wall", b.Lat, b.Height / 2f - .6f, b.S, w, b.Height + 1.2f, l); Box("trim", b.Lat, b.Height - .35f, b.S, w + .16f, .7f, l + .16f); Box("trim", b.Lat, .3f, b.S, w + .08f, 1.8f, l + .08f); break;
            }
        }

        void ParkedTrailer(LotBox b)
        {
            float l = b.HalfLat * 2f, nose = b.Lat - b.HalfLat, tail = b.Lat + b.HalfLat;
            Box("trailer", b.Lat, 2.62f, b.S, l, 2.75f, 2.58f); Box("dark", b.Lat, 1.12f, b.S, l - .4f, .25f, 1.1f);
            foreach (float at in new[] { tail - 2.3f, tail - 3.55f }) foreach (float side in new[] { -1f, 1f }) Round("dark", at, .52f, b.S + side * 1f, .52f, .5f, 2);
            foreach (float side in new[] { -.9f, .9f }) { Box("steel", nose + 2.6f, .55f, b.S + side, .14f, 1.1f, .14f); Box("steel", nose + 2.6f, .05f, b.S + side, .3f, .08f, .3f); }
        }

        // ---------------------------------------------------------------- a truck yard

        void Yard()
        {
            float face = site.DockFace; int number = 2;
            foreach (float s in site.Doors)
            {
                bool open = false; foreach (var b in site.Bays) if (b.Kind == BayKind.Alley && Mathf.Abs(b.S - s) < .1f) open = true;
                // A door in the dock's face: the rubber frame, the door, two bumpers and its number.
                Box("dark", face - .12f, 2.65f, s, .3f, 3.3f, 3.1f); Box(open ? "dooropen" : "door", face - .29f, 2.6f, s, .06f, 2.8f, 2.5f);
                foreach (float e in new[] { -.95f, .95f }) Box("dark", face - .16f, .95f, s + e, .3f, .5f, .3f);
                Say(number.ToString(), face - .22f, 4.85f, s, 90f, .09f, White); number++;
                // White lines out from between the doors, and the open door's in yellow to steer by.
                foreach (float e in new[] { -1f, 1f }) Paint(open ? "yellow" : "white", face - 9.5f, s + e * RouteSite.DoorPitch / 2f, 18f, open ? .2f : .1f);
                if (open) { Box("green", face - .2f, 3.2f, s + 1.8f, .2f, .35f, .25f); Paint("yellow", face - 19.5f, s, 1.6f, .3f); Paint("yellow", face - 22f, s, 1.6f, .3f); Paint("yellow", face - 24.5f, s, 1.6f, .3f); }
            }
            foreach (var b in site.Bays)
            {
                if (b.Kind == BayKind.Straight)
                {
                    Box("dark", b.Lat, 2.65f, b.S + .12f, 3.1f, 3.3f, .3f); Box("dooropen", b.Lat, 2.6f, b.S + .29f, 2.5f, 2.8f, .06f); foreach (float e in new[] { -.95f, .95f }) Box("dark", b.Lat + e, .95f, b.S + .16f, .3f, .5f, .3f);
                    Say("1", b.Lat, 4.85f, b.S + .24f, 180f, .09f, White); foreach (float e in new[] { -1.9f, 1.9f }) Paint("yellow", b.Lat + e, b.S + 14f, .2f, 28f); Box("green", b.Lat + 1.8f, 3.2f, b.S + .2f, .25f, .35f, .2f);
                }
                else if (b.Kind == BayKind.PullThrough)
                {
                    Frame("white", b.Lat, b.S, 3.6f, 23f, .18f); for (int i = -4; i <= 4; i++) Paint("white", b.Lat, b.S + i * 2.4f, 3.2f, .1f);
                }
            }
            Say("RECEIVING", site.DockFace - .12f, 7.4f, site.Length / 2f + 10f, 90f, .22f, White);
            NameBoard(site.InTo + 2.7f, 6f);
            Box("white", -Half + 1.55f, 2.6f, site.InTo + 2.8f, .8f, .9f, .05f); Say("SPEED\n5", -Half + 1.55f, 2.6f, site.InTo + 2.75f, 0f, .045f, Black);
            // Pallets by the wing, and a dumpster: somewhere people work.
            for (int i = 0; i < 4; i++) Box("wood", site.DockFace - 2f - i * .05f, .1f + i * .15f, 18.5f, 1.2f, .13f, 1f);
            Box("green", site.DockFace - 2f, .75f, 22.5f, 1.8f, 1.5f, 3f); Lamps.Add(new Vector3(site.DockFace + Half - 1f, H(70f) + 7.2f, 70f)); Box("lamp", site.DockFace - .4f, 7.2f, 70f, .7f, .2f, .5f);
        }

        /// <summary>The name, hung on the light pole by the first driveway above a trailer's roof, facing the exit road's traffic.</summary>
        void NameBoard(float s, float wide)
        {
            float lat = -Half + wide / 2f + .3f;
            Box("sign", lat, 5.6f, s, wide, 1.7f, .16f); Box("steel", lat, 4.7f, s, wide + .1f, .1f, .2f); Box("steel", lat, 6.5f, s, wide + .1f, .1f, .2f);
            string name = site.Row.name; Say(name, lat, 5.6f, s - .1f, 0f, Mathf.Min(.13f, wide * .16f / name.Length / .72f), White);
        }

        // ---------------------------------------------------------------- a gas station

        // From the store's own terms (StorePlan: along from the door, back from the glass) to the lot's.
        float U(float u) => site.Store.DoorS + u; float F(float v) => site.Store.FrontLat + v;
        /// <summary>A box in the store: middle along, middle back, bottom and size.</summary>
        void In(string m, float u, float v, float y, float along, float deep, float high) => Box(m, F(v), y + high / 2f, U(u), deep, high, along);
        /// <summary>Lights inside the store, on day and night.</summary>
        public readonly List<Vector3> Indoors = new List<Vector3>();

        /// <summary>The store, inside and out (10.8), drawn from the same boxes that stop someone walking (StorePlan).</summary>
        void Store(LotBox b)
        {
            const float E = StorePlan.Long / 2f, D = StorePlan.Deep, W = StorePlan.Wall, Top = 5f, Ceil = StorePlan.Ceiling, Fl = .03f;
            var rng0 = new System.Random(site.Row.id.Length * 17 + 3);
            // The shell: solid back and ends, and a glass front between posts with a low wall under it.
            In("wall", 0f, D - W / 2f, -1f, E * 2f, W, Top + 1f); foreach (float e in new[] { -1f, 1f }) In("wall", e * (E - W / 2f), D / 2f, -1f, W, D, Top + 1f);
            In("wall", 0f, W / 2f, 2.75f, E * 2f, W, Top - 2.75f); In("brand", 0f, D / 2f, Top - .65f, E * 2f + .5f, D + .5f, 1.1f);
            foreach (float e in new[] { -1f, 1f })
            {
                float from = StorePlan.DoorHalf, wide = E - from; In("wall", e * (from + wide / 2f), W / 2f, -1f, wide, W, 1.45f); In("glass", e * (from + wide / 2f), W / 2f, .45f, wide, .03f, 2.3f);
                for (int i = 0; i <= 5; i++) In("steel", e * (from + .05f + (wide - .1f) * i / 5f), W / 2f, .45f, .09f, W + .02f, 2.3f);
                In("glass", e * 1.75f, -.12f, .05f, 1.1f, .03f, 2.35f); In("steel", e * 1.2f, -.12f, .05f, .05f, .06f, 2.35f); // the sliding doors, standing open
            }
            In("tile", 0f, D / 2f, -.4f, E * 2f - W, D - W, .4f + Fl); Inside(rng0); In("ceiling", 0f, D / 2f, Ceil, E * 2f - W, D - W, .1f); In("dark", 0f, 1f, Fl, 2.2f, 1.2f, .012f);
            for (int i = -2; i <= 2; i++) foreach (float v in new[] { 3.4f, 7.8f }) In("lamp", i * 6.6f, v, Ceil - .05f, 1.2f, .6f, .06f);
            for (int i = -1; i <= 1; i++) Indoors.Add(new Vector3(F(5.5f) + Half, H(U(0f)) + Ceil - .4f, U(i * 11.5f)));
            // Outside: the walk, ice, and what they sell on the glass.
            In("concrete", 0f, -1f, 0f, E * 2f, 2f, .05f); In("trailer", 5.5f, -.7f, .05f, 1.9f, .9f, 1.9f); Say("ICE", F(-1.17f), 1.5f, U(5.5f), 90f, .07f, new Color(.1f, .35f, .8f));
            Say(site.Row.name, F(-.28f), Top - .1f, U(0f), 90f, .12f, White); Say("COFFEE   HOT FOOD   SMOKES", F(-.02f), 3.4f, U(0f), 90f, .055f, Black);
            var rng = new System.Random(site.Row.id.Length * 31 + 7);
            foreach (var o in site.Store.Solids)
            {
                float u = o.S - site.Store.DoorS, v = o.Lat - site.Store.FrontLat, l = o.HalfS * 2f, d = o.HalfLat * 2f;
                switch (o.Kind)
                {
                    case "shelf":
                        In("steel", u, v, Fl, l, .06f, o.Height); foreach (float y in new[] { .12f, .52f, .92f, 1.3f }) { In("trailer", u, v, y, l, d, .03f); foreach (float side in new[] { -1f, 1f }) Row(rng, u, v + side * .28f, y + .03f, l, .2f, y > 1.2f ? .22f : .3f); }
                        In("brand", u, v, o.Height, l, .3f, .07f); break;
                    case "cooler":
                        // Glass doors with light behind them, and drinks in rows.
                        In("trailer", u, v + d / 2f - .03f, Fl, l, .06f, o.Height); In("dark", u, v, Fl, l, d, .12f); In("trailer", u, v, o.Height - .25f, l, d, .25f); foreach (float y in new[] { .16f, .62f, 1.08f, 1.54f }) { In("steel", u, v + .1f, y, l, d - .25f, .02f); Bottles(rng, u, v - .02f, y + .02f, l); }
                        In("lamp", u, v - .15f, o.Height - .27f, l, .05f, .02f); int doors = Mathf.RoundToInt(l / .8f); for (int i = 0; i <= doors; i++) In("dark", u - l / 2f + l * i / doors, v - d / 2f + .02f, .12f, .05f, .05f, 2.1f); In("glass", u, v - d / 2f + .03f, .14f, l, .02f, 2.08f); break;
                    case "coffee":
                        In("wood", u, v, Fl, l, d, .85f); In("dark", u, v, .88f, l + .04f, d + .04f, .05f); for (int i = 0; i < 4; i++) { In("steel", u - .08f, v - 1.8f + i * .55f, .93f, .32f, .3f, .5f); In("dark", u + .14f, v - 1.8f + i * .55f, .95f, .12f, .14f, .2f); }
                        for (int i = 0; i < 5; i++) In("white", u, v + .6f + i * .13f, .93f, .09f, .09f, .22f + .05f * (i % 3)); break;
                    case "hot":
                        In("steel", u, v, Fl, l, d, .87f); In("dark", u, v, .9f, l + .04f, d + .04f, .05f); In("glass", u - .9f, v, .95f, 1.5f, .5f, .4f); for (int i = 0; i < 6; i++) In("red", u - .9f, v - .15f + i * .06f, 1f, 1.2f, .03f, .03f); // the roller
                        In("steel", u + 1.1f, v, .95f, .9f, .5f, .35f); In("lamp", u + 1.1f, v - .1f, 1.28f, .7f, .1f, .02f); break; // and the sandwich press
                    case "auto": In("steel", u, v, Fl, l, .06f, o.Height); foreach (float y in new[] { .15f, .6f, 1.05f, 1.5f }) { In("trailer", u, v, y, l, d, .03f); Row(rng, u, v - .05f, y + .03f, l, .25f, .3f); } break;
                    case "stack": for (int i = 0; i < 3; i++) for (int j = 0; j < 2; j++) for (int k = 0; k < 5 - i - j; k++) { string cc = new[] { "goods1", "goods3", "goods4" }[(i + j) % 3]; In(cc, u - .4f + i * .4f, v - .25f + j * .5f, Fl + k * .25f, .385f, .48f, .24f); In("white", u - .4f + i * .4f, v - .25f + j * .5f, Fl + k * .25f + .08f, .39f, .485f, .07f); } Say("2 FOR $9", F(v - .6f), 1.55f, U(u), 90f, .05f, White); In("red", u, v - .56f, 1.38f, 1f, .03f, .34f); break;
                    case "atm": In("sign", u, v, Fl, l, d, 1.5f); In("neon", u, v, 1.53f, l, d * .6f, .25f); In("glow", u, v + d / 2f, 1.1f, .4f, .03f, .3f); In("dark", u, v + d / 2f, .8f, .5f, .06f, .2f); Say("ATM", F(v + d * .32f), 1.66f, U(u), -90f, .05f, White); break;
                    case "arcade": Arcade(u, v, l, d); break;
                    case "counter": In("wood", u, v, Fl, l, d, o.Height - .09f); In("dark", u, v, o.Height - .06f, l + .08f, d + .08f, .05f); break;
                    case "smokes": In("dark", u, v, Fl, l, d, o.Height); for (int i = 0; i < 6; i++) Row(rng, u - .2f, v, 1f + i * .2f, .08f, d - .3f, .13f, true); break;
                    case "restroom": In("wall", u, v, Fl, l, d, Ceil - Fl); In("trim", u, v - d / 2f - .02f, Fl, .95f, .05f, 2.1f); In("steel", u + .36f, v - d / 2f - .06f, 1f, .12f, .05f, .04f); Say("RESTROOM", F(v - d / 2f - .06f), 2.35f, U(u), 90f, .04f, Black); Say("KEY AT COUNTER", F(v - d / 2f - .06f), 1.55f, U(u), 90f, .022f, White); break;
                }
            }
            // On the counter: the register, a scratch-off case, and mints.
            In("dark", 4.95f, 2.6f, 1.04f, .34f, .4f, .12f); In("glow", 5.1f, 2.6f, 1.16f, .05f, .34f, .26f); In("glass", 4.95f, 4.2f, 1.04f, .45f, 1f, .22f); for (int i = 0; i < 6; i++) In(new[] { "goods1", "goods2", "goods3" }[i % 3], 4.95f, 3.8f + i * .16f, 1.05f, .36f, .12f, .02f); Row(rng, 4.8f, 1.6f, 1.04f, .2f, .5f, .1f, true);
            // Words over things, so you can find them from the door.
            void Hang(string text, float u, float v) { In("brand", u, v, 2.75f, .25f + text.Length * .19f, .05f, .38f); Say(text, F(v - .04f), 2.94f, U(u), 90f, .042f, White); }
            Hang("COLD DRINKS", -9f, 10.9f); Hang("HOT FOOD", 2.2f, 10.9f); Hang("AUTO", 8.3f, 10.9f); Hang("SNACKS", -9f, 2.9f);
            In("brand", 4.95f, 3.3f, 2.6f, .05f, 1.9f, .38f); Say("PAY HERE", F(3.3f), 2.79f, U(4.91f), 0f, .042f, White); In("brand", -17.1f, 4.1f, 2.4f, .05f, 1.5f, .38f); Say("COFFEE", F(4.1f), 2.59f, U(-17.06f), 180f, .042f, White);
        }

        // A row of packets, cans or bottles: no two shelves alike. across: the row runs front to back instead.
        void Row(System.Random rng, float u, float v, float y, float along, float deep, float high, bool across = false)
        {
            float len = across ? deep : along, at = 0f;
            while (at < len - .06f)
            {
                float w = .12f + .22f * (float)rng.NextDouble(), h = high * (.65f + .35f * (float)rng.NextDouble()); w = Mathf.Min(w, len - at); string m = "goods" + (1 + rng.Next(6));
                if (rng.NextDouble() > .07) { if (across) In(m, u, v - len / 2f + at + w / 2f, y, along, w * .92f, h); else In(m, u - len / 2f + at + w / 2f, v, y, w * .92f, deep, h); }
                at += w;
            }
        }

        void Station()
        {
            float top = 5.3f; Outside();
            // The canopy over the car pumps, a lower-key one over the truck diesel, both lit from under.
            void Canopy(float lat, float wide, float s, float longS, float y)
            {
                Box("brand", lat, y + .45f, s, wide, .9f, longS); Box("white", lat, y + .82f, s, wide + .06f, .12f, longS + .06f); Box("neon", lat, y + .06f, s, wide + .08f, .07f, longS + .08f); Box("trailer", lat, y + .02f, s, wide - .3f, .06f, longS - .3f);
                for (float q = s - longS / 2f + 2.5f; q < s + longS / 2f - 1f; q += 4.5f) foreach (float e in wide > 10f ? new[] { -.27f, .27f } : new[] { 0f }) Box("lamp", lat + e * wide, y - .03f, q, .9f, .06f, .9f);
                Lamps.Add(new Vector3(lat + Half, H(s) + y - .4f, s - longS / 4f)); Lamps.Add(new Vector3(lat + Half, H(s) + y - .4f, s + longS / 4f));
            }
            Canopy(2.5f, 17f, 48f, 26f, top); Canopy(RouteSite.TruckIsland - 1.2f, 7f, 48f, 13f, top + .4f);
            foreach (float lat in RouteSite.CarIslands) { Box("trailer", lat, top / 2f, 48f, .4f, top, .4f); foreach (float s in RouteSite.PumpAt) PumpBox(lat, s, false); }
            foreach (float s in new[] { 45.2f, 50.8f }) Box("trailer", RouteSite.TruckIsland, (top + .4f) / 2f, s, .3f, top + .4f, .3f);
            PumpBox(RouteSite.TruckIsland, 48f, true); Say("DIESEL", RouteSite.TruckIsland - 4.75f, top + .85f, 48f, 90f, .09f, White); Say(site.Row.name, 2.5f - 8.56f, top + .45f, 48f, 90f, .13f, White);
            foreach (var b in site.Bays)
            {
                // The seal on each card reader: it says VOID once somebody has had the panel open.
                if (b.Kind == BayKind.Pump && !b.Diesel) { float isle = b.Lat > 2.5f ? RouteSite.CarIslands[1] : RouteSite.CarIslands[0]; float side = Mathf.Sign(b.Lat - isle); Box("white", isle + side * .325f, 1.12f, b.S, .012f, .09f, .3f); Say("SEALED", isle + side * .335f, 1.12f, b.S, side > 0f ? -90f : 90f, .011f, new Color(.1f, .3f, .75f), "seal " + b.Name); Say(b.Name.Substring(5), isle + side * .335f, 1.79f, b.S, side > 0f ? -90f : 90f, .022f, Black); }
                if (b.Kind == BayKind.Pump) Frame("white", b.Lat, b.S, b.Diesel ? 3.4f : 2.7f, b.Diesel ? 14f : 6f, .1f);
                if (b.Kind == BayKind.Pump && !b.Diesel) { float isle = b.Lat > 2.5f ? RouteSite.CarIslands[1] : RouteSite.CarIslands[0], side = Mathf.Sign(b.Lat - isle); Say("$0.00\n0.000 GAL", isle + side * .345f, 1.5f, b.S, side > 0f ? -90f : 90f, .02f, new Color(.05f, .12f, .05f), "screen " + b.Name); }
                if (b.Kind != BayKind.FuelDrop) continue;
                // Where the tanker stops: hatched, with the fill caps in the grade's colors beside it.
                Frame("yellow", b.Lat, b.S, 3.6f, 21f, .18f); for (int i = -5; i <= 5; i++) Paint("yellow", b.Lat, b.S + i * 1.8f, 3.2f, .1f);
                string[] caps = { "red", "white", "yellow" }; for (int i = 0; i < 3; i++) Round(caps[i], b.Lat + 2.7f, .03f, b.S - 5f + i * 1.6f, .32f, .05f, 1, 14);
                Say("TANKER ONLY", b.Lat + 2.7f, 1.5f, b.S - 7.5f, 0f, .04f, Black); Box("trailer", b.Lat + 2.7f, 1.5f, b.S - 7.4f, 1.9f, .5f, .05f); Round("steel", b.Lat + 2.7f, .75f, b.S - 7.36f, .04f, 1.5f, 1, 6);
            }
            // The price sign: tall enough to read from the exit.
            float sl = -Half + 2.6f, ss = site.InTo + 2.65f; // on the light pole, above a truck's roof
            Box("brand", sl, 8.4f, ss, 4.4f, 1.5f, .35f); Box("dark", sl, 6.2f, ss, 4.4f, 2.8f, .3f); Say(site.Row.name, sl, 8.4f, ss - .2f, 0f, .085f * Mathf.Min(1f, 10f / site.Row.name.Length), White);
            Say("REGULAR", sl - 1.05f, 6.95f, ss - .17f, 0f, .045f, White); Say("3.50", sl + 1.05f, 6.95f, ss - .17f, 0f, .1f, new Color(1f, .3f, .15f), "regular"); Say("DIESEL", sl - 1.05f, 5.5f, ss - .17f, 0f, .045f, White); Say("5.00", sl + 1.05f, 5.5f, ss - .17f, 0f, .1f, new Color(.3f, 1f, .4f), "diesel");
        }

    }
}
