using System.Collections.Generic;
using SurviveI95.World;
using UnityEngine;

namespace SurviveI95.Game
{
    /// <summary>
    /// Four kinds of gas station, so no two stops feel alike (the creator's photos, 2026-12-25). All made up, brands included.
    ///   night:  an older corner station that's best after dark: one bright yellow band around a ribbed steel canopy, dark brick with a
    ///           red tube sign, the lot still wet from the hose, mist in the lamps.
    ///   travel: the giant off the interstate: a long tan canopy with a cornice and an arched front on stacked-stone columns, a third row
    ///           of pumps, stone and stucco, a badge on a tower you can see for a mile.
    ///   neon:   everything red: a glowing red fascia, open steel beams with tube lights, big square columns, black beyond it.
    ///   deco:   Miami Beach: white stucco, rounded columns, three blue lines of neon, eyebrow ledges and a fin.
    /// </summary>
    public partial class SiteGeo
    {
        string Look => string.IsNullOrEmpty(site.Row.style) ? "plain" : site.Row.style;
        int Badge => Look == "night" ? 0 : Look == "travel" ? 1 : Look == "neon" ? 2 : 3;

        // ---------------------------------------------------------------- pictures

        /// <summary>A flat piece with its own picture on it, corners as you'd see them: bottom left, bottom right, top right, top left.</summary>
        void Pane(string m, Vector3 bl, Vector3 br, Vector3 tr, Vector3 tl, Rect uv)
        {
            var p = P(m); p.Pad(); var n = Vector3.Cross(tl - bl, tr - bl).normalized; var t = (br - bl).normalized; float w = Vector3.Dot(Vector3.Cross(n, t), tl - bl) < 0f ? -1f : 1f; int i = p.V.Count;
            p.V.Add(bl); p.V.Add(tl); p.V.Add(tr); p.V.Add(br); p.U.Add(new Vector2(uv.xMin, uv.yMin)); p.U.Add(new Vector2(uv.xMin, uv.yMax)); p.U.Add(new Vector2(uv.xMax, uv.yMax)); p.U.Add(new Vector2(uv.xMax, uv.yMin));
            for (int k = 0; k < 4; k++) { p.N.Add(n); p.Tan.Add(new Vector4(t.x, t.y, t.z, w)); } p.T.Add(i); p.T.Add(i + 1); p.T.Add(i + 2); p.T.Add(i); p.T.Add(i + 2); p.T.Add(i + 3);
        }

        /// <summary>A picture standing up, by its middle. yaw as for Say: 90 reads for someone looking away from the exit road.</summary>
        void Card(string m, float lat, float y, float s, float yaw, float wide, float high, Rect uv, float roll = 0f)
        {
            float a = yaw * Mathf.Deg2Rad, r = roll * Mathf.Deg2Rad; var right = new Vector3(Mathf.Cos(a), 0f, -Mathf.Sin(a)); var c = new Vector3(lat + Half, H(s) + y, s); var x = (right * Mathf.Cos(r) + Vector3.up * Mathf.Sin(r)) * (wide / 2f); var u = (Vector3.up * Mathf.Cos(r) - right * Mathf.Sin(r)) * (high / 2f);
            Pane(m, c - x - u, c + x - u, c + x + u, c - x + u, uv);
        }

        /// <summary>A cell of a sheet, counted from the top left, across then down.</summary>
        static Rect Cell(int i, int across, int down) { float w = 1f / across, h = 1f / down; return new Rect((i % across) * w + w * .004f, 1f - (i / across + 1) * h + h * .004f, w * .992f, h * .992f); }
        static Rect Ad(int i) => Cell(i, 4, 4);
        Rect BadgeUv => new Rect(0f, 1f - (Badge + 1) * .25f, .25f, .25f); Rect NameUv => new Rect(.25f, 1f - (Badge + 1) * .25f, .75f, .25f);
        /// <summary>The brand's round badge, lit, on a drum so it has a side.</summary>
        void Emblem(float lat, float y, float s, float yaw, float size)
        {
            float a = yaw * Mathf.Deg2Rad; var f = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)); int axis = Mathf.Abs(f.x) > .5f ? 0 : 2; Round("coping", lat + f.x * .11f, y, s + f.z * .11f, size * .505f, .2f, axis, 28); Card("signs", lat - f.x * .012f, y, s - f.z * .012f, yaw, size, size, BadgeUv);
        }
        /// <summary>The station's name in lit letters. high is the letters' own height, about.</summary>
        void NameSign(float lat, float y, float s, float yaw, float high) => Card("signs", lat, y, s, yaw, high * 1.85f * 3f, high * 1.85f, NameUv);
        void Spill(float lat, float y, float s, string color, float range, float power, bool down = false) => Shines.Add(new Shine { At = new Vector3(lat + Half, H(s) + y, s), Color = Rgb(color), Range = range, Power = power, Down = down });

        static Color Rgb(string hex) { int v = System.Convert.ToInt32(hex, 16); return new Color((v >> 16 & 255) / 255f, (v >> 8 & 255) / 255f, (v & 255) / 255f); }

        // ---------------------------------------------------------------- the forecourt

        void Station()
        {
            Outside(); var pumps = site.Pumps; float mid = (pumps[0] + pumps[pumps.Length - 1]) / 2f, longS = pumps[pumps.Length - 1] - pumps[0] + 14f, tf = RouteSite.TruckIsland - 1.2f;
            switch (Look)
            {
                case "night": BandCanopy(2.5f, 17f, mid, longS, 4.95f); BandCanopy(tf, 7.4f, 48f, 14f, 5.45f); break;
                case "travel": StoneCanopy(2.5f, 18f, mid, longS + 3f, 5.5f); BandlessCanopy(tf, 7.2f, 48f, 14f, 5.7f); break;
                case "neon": RedCanopy(2.5f, 17f, mid, longS, 4.9f); RedCanopy(tf, 7.2f, 48f, 13.5f, 5.5f); break;
                default: DecoCanopy(2.5f, 17f, mid, longS, 5f); DecoCanopy(tf, 7.2f, 48f, 13.5f, 5.5f); break;
            }
            foreach (float lat in RouteSite.CarIslands) foreach (float s in pumps) PumpBox(lat, s, false);
            foreach (float s in new[] { 45.2f, 50.8f }) if (Look == "travel") { Box("stone", RouteSite.TruckIsland, 2.85f, s, .7f, 5.7f, .7f); } else if (Look == "deco") Round("column", RouteSite.TruckIsland, 2.75f, s, .17f, 5.5f, 1, 18); else Box("column", RouteSite.TruckIsland, 2.75f, s, .34f, 5.5f, .34f);
            PumpBox(RouteSite.TruckIsland, 48f, true); Say("DIESEL", RouteSite.TruckIsland - 5.05f, 6.05f, 48f, 90f, .085f, Look == "travel" ? new Color(.2f, .16f, .12f) : White);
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
            PriceSign(); Around(); Edges();
        }

        // Round lamps let into a canopy's underside, some of them really lighting the ground.
        void Downlights(float lat, float wide, float s, float longS, float y, float apart, float size, int lightEvery)
        {
            int n = 0; foreach (float e in wide > 10f ? new[] { -.31f, 0f, .31f } : new[] { -.24f, .24f }) for (float q = s - longS / 2f + 2.2f; q < s + longS / 2f - 1f; q += apart) { Round("steel", lat + e * wide, y - .02f, q, size * 1.25f, .06f, 1, 14); Round("lamp", lat + e * wide, y - .055f, q, size, .03f, 1, 14); if (n++ % lightEvery == 0) Lamps.Add(new Vector3(lat + e * wide + Half, H(q) + y - .12f, q)); }
        }

        // night: a deep flat edge with one fat glowing tube run round it.
        void BandCanopy(float lat, float wide, float s, float longS, float y)
        {
            Box("fascia", lat, y + .6f, s, wide, 1.2f, longS); Box("coping", lat, y + 1.22f, s, wide + .08f, .07f, longS + .08f); Box("soffit", lat, y - .01f, s, wide - .24f, .05f, longS - .24f); Box("coping", lat, y + .02f, s, wide + .05f, .07f, longS + .05f);
            // The tube: a rounded band standing off the edge, with a dark seam every few meters where the lengths meet.
            foreach (var (h, o) in new[] { (.09f, .20f), (.20f, .165f), (.27f, .10f) }) Box("edge", lat, y + .52f, s, wide + o, h, longS + o);
            for (float q = s - longS / 2f + 4f; q < s + longS / 2f - 1f; q += 4f) foreach (float e in new[] { -1f, 1f }) Box("coping", lat + e * (wide / 2f + .07f), y + .52f, q, .075f, .29f, .025f);
            Downlights(lat, wide, s, longS, y, wide > 10f ? 5.6f : 4.6f, .17f, wide > 10f ? 2 : 3);
            for (float q = s - longS / 2f + 2f; q <= s + longS / 2f; q += 7.3f) { Spill(lat - wide / 2f - 2f, y - .5f, q, "FFC400", 14f, 16f); if (wide > 10f) Spill(lat + wide / 2f + 1.6f, y - .4f, q, "FFC400", 12f, 7f); }
            if (wide < 10f) return; foreach (float e in new[] { -1f, 1f }) Spill(lat, y - .5f, s + e * (longS / 2f + 2f), "FFC400", 14f, 16f);
            foreach (float isle in RouteSite.CarIslands) foreach (float q in site.Columns) { Box("column", isle, y / 2f, q, .36f, y, .36f); Box("steel", isle, .22f, q, .5f, .1f, .5f); Round("steel", isle + .23f, y / 2f, q, .035f, y - .4f, 1, 7); Box("sign", isle - .19f, 3f, q, .04f, .7f, .42f); Say(q < s ? "1" : "2", isle - .22f, 3f, q, 90f, .07f, White); }
            float board = s - longS / 2f + 3.2f; Box("coping", lat - wide / 2f + .2f, y + 1.78f, board, .2f, 1.1f, 4.3f); NameSign(lat - wide / 2f + .09f, y + 1.8f, board, 90f, .64f); Box("coping", lat - wide * .22f, y + 1.78f, s - longS / 2f + .2f, 4.3f, 1.1f, .2f); NameSign(lat - wide * .22f, y + 1.8f, s - longS / 2f + .09f, 0f, .64f);
        }

        // travel: tall tan panels under a cornice, an arch in the middle, on columns of stacked stone.
        void StoneCanopy(float lat, float wide, float s, float longS, float y)
        {
            Box("fascia", lat, y + .95f, s, wide, 1.9f, longS); Box("trimlight", lat, y + .1f, s, wide + .22f, .22f, longS + .22f); Box("trimlight", lat, y + .25f, s, wide + .1f, .08f, longS + .1f);
            Box("trimdark", lat, y + 1.86f, s, wide + .2f, .14f, longS + .2f); Box("trimdark", lat, y + 1.98f, s, wide + .44f, .12f, longS + .44f); Box("trimdark", lat, y + 2.1f, s, wide + .7f, .13f, longS + .7f); Box("soffit", lat, y - .01f, s, wide - .2f, .05f, longS - .2f);
            foreach (float e in new[] { -1f, 1f }) { float face = lat + e * (wide / 2f + .06f); Arch(face, s, 11.5f, y + 1.7f, 2.5f, .5f); Emblem(face - e * -.29f, y + 2.05f, s, e < 0f ? 90f : -90f, 3.1f); Spill(face + e * 1.6f, y + 1f, s, "FFE2A8", 9f, 7f); }
            foreach (float e in new[] { -1f, 1f }) NameSign(lat, y + 1.05f, s + e * (longS / 2f + .02f), e < 0f ? 0f : 180f, .85f); foreach (float e in new[] { -1f, 1f }) NameSign(lat - wide / 2f - .02f, y + 1.02f, s + e * (longS / 2f - 6.2f), 90f, .8f);
            foreach (float isle in RouteSite.CarIslands) foreach (float q in site.Columns) StoneColumn(isle, q, y);
            Downlights(lat, wide, s, longS, y, 4.7f, .2f, 3); for (float q = s - longS / 2f + 3f; q <= s + longS / 2f; q += 8.5f) Spill(lat - wide / 2f - 3f, y - .4f, q, "FFD9A0", 16f, 20f); foreach (float e in new[] { -1f, 1f }) Spill(lat, y - .4f, s + e * (longS / 2f + 3f), "FFD9A0", 16f, 20f);
        }
        void StoneColumn(float lat, float s, float y) { Box("stone", lat, y / 2f, s, .92f, y, .92f); Box("trimlight", lat, .16f, s, 1.02f, .32f, 1.02f); Box("trimlight", lat, y - .1f, s, 1.12f, .2f, 1.12f); Box("trimlight", lat, y - .25f, s, 1.02f, .1f, 1.02f); }
        /// <summary>A raised arch with a molding over it, standing on a canopy's long edge. Seen from both sides.</summary>
        void Arch(float lat, float s, float span, float y, float rise, float deep)
        {
            const int N = 22; Vector3 Pt(float k, float grow, float x) { float a = Mathf.PI * (1f - k), flat = .16f; float along = -Mathf.Cos(a) * -1f; float c = Mathf.Cos(a), up = Mathf.Pow(Mathf.Max(0f, 1f - c * c), .62f); return new Vector3(lat + x + Half, H(s) + y + up * (rise + grow) + (up > .01f ? flat * 0f : 0f), s + c * (span / 2f + grow)); }
            for (int i = 0; i < N; i++)
            {
                float k0 = i / (float)N, k1 = (i + 1f) / N; foreach (float e in new[] { -1f, 1f }) { float x = e * deep / 2f; var a = Pt(k0, 0f, x); var b = Pt(k1, 0f, x); Quad("fascia", new Vector3(a.x, H(s) + y, a.z), new Vector3(b.x, H(s) + y, b.z), b, a, Vector3.right * e); }
                // The molding: a band that stands proud of the face and the top.
                foreach (var (g0, g1, o) in new[] { (-.02f, .16f, .10f), (.16f, .30f, .24f) }) { foreach (float e in new[] { -1f, 1f }) { float x = e * (deep / 2f + o); Quad("trimdark", Pt(k0, g0, x), Pt(k1, g0, x), Pt(k1, g1, x), Pt(k0, g1, x), Vector3.right * e); } float w = deep / 2f + o; var up = (Pt((k0 + k1) / 2f, 1f, 0f) - Pt((k0 + k1) / 2f, 0f, 0f)).normalized; Quad("trimdark", Pt(k0, g1, -w), Pt(k0, g1, w), Pt(k1, g1, w), Pt(k1, g1, -w), up); Quad("trimdark", Pt(k0, g0, -w), Pt(k0, g0, w), Pt(k1, g0, w), Pt(k1, g0, -w), -up); }
            }
        }
        // travel's truck pumps: the same tan panels, lower key.
        void BandlessCanopy(float lat, float wide, float s, float longS, float y) { Box("fascia", lat, y + .6f, s, wide, 1.2f, longS); Box("trimlight", lat, y + .08f, s, wide + .16f, .18f, longS + .16f); Box("trimdark", lat, y + 1.2f, s, wide + .3f, .13f, longS + .3f); Box("soffit", lat, y - .01f, s, wide - .2f, .05f, longS - .2f); Downlights(lat, wide, s, longS, y, 4.4f, .18f, 3); }

        // neon: the whole edge glows red with a hotter line along its top; underneath, bare steel and tubes.
        void RedCanopy(float lat, float wide, float s, float longS, float y)
        {
            foreach (float e in new[] { -1f, 1f }) { Box("fasciaglow", lat + e * (wide / 2f - .1f), y + .42f, s, .2f, .84f, longS); Box("fasciaglow", lat, y + .42f, s + e * (longS / 2f - .1f), wide - .4f, .84f, .2f); }
            Box("edge", lat, y + .88f, s, wide + .10f, .085f, longS + .10f); Box("coping", lat, y + .97f, s, wide + .02f, .1f, longS + .02f); Box("soffit", lat, y + .62f, s, wide - .3f, .05f, longS - .3f);
            for (float q = s - longS / 2f + 1.6f; q < s + longS / 2f - 1f; q += 3.1f) { Box("beam", lat, y + .57f, q, wide - .5f, .04f, .2f); Box("beam", lat, y + .44f, q, wide - .5f, .24f, .03f); Box("beam", lat, y + .31f, q, wide - .5f, .04f, .2f); }
            foreach (float e in wide > 10f ? new[] { -.235f, .235f } : new[] { 0f }) { Box("beam", lat + e * wide, y + .2f, s, .26f, .22f, longS - .6f); }
            int n = 0; foreach (float e in wide > 10f ? new[] { -.36f, -.1f, .1f, .36f } : new[] { -.25f, .25f }) for (float q = s - longS / 2f + 3.1f; q < s + longS / 2f - 1f; q += 6.2f) { Box("steel", lat + e * wide, y + .27f, q, .2f, .06f, 1.5f); Box("tube", lat + e * wide, y + .225f, q, .13f, .04f, 1.42f); if (n++ % 4 == 1) Lamps.Add(new Vector3(lat + e * wide + Half, H(q) + y + .1f, q)); }
            // Red on everything near it.
            for (float q = s - longS / 2f + 1f; q <= s + longS / 2f; q += 6f) { Spill(lat - wide / 2f - 2.8f, y - 1.2f, q, "FF1408", 15f, 30f); if (wide > 10f) Spill(lat + wide / 2f + 1.7f, y - 1f, q, "FF1408", 13f, 16f); }
            if (wide < 10f) return; foreach (float e in new[] { -1f, 1f }) foreach (float x in new[] { -.3f, .3f }) Spill(lat + x * wide, y - 1.2f, s + e * (longS / 2f + 2.8f), "FF1408", 15f, 28f);
            foreach (float isle in RouteSite.CarIslands) foreach (float q in site.Columns)
            {
                Box("colnavy", isle, 3.62f, q, .74f, 2.7f, .74f); Box("colgray", isle, 1.45f, q, .78f, 1.66f, .78f); Box("fasciaglow", isle, .39f, q, .80f, .48f, .80f); Box("coping", isle, 2.29f, q, .8f, .04f, .8f);
                foreach (float e in new[] { -1f, 1f }) { Card("signs", isle + e * .376f, 4.2f, q, e < 0f ? 90f : -90f, .56f, .56f, BadgeUv); Card("signs", isle, 4.2f, q + e * .376f, e < 0f ? 0f : 180f, .56f, .56f, BadgeUv); }
            }
            float corner = s - longS / 2f; NameSign(lat - wide / 2f - .03f, y + .45f, corner + 5.2f, 90f, .52f); NameSign(lat - wide * .18f, y + .45f, corner - .03f, 0f, .52f);
            Box("steel", lat - wide / 2f + 1.3f, y + 1.3f, corner + .8f, .12f, .8f, .12f); Emblem(lat - wide / 2f + 1.3f, y + 2.35f, corner + .7f, 0f, 1.9f); Card("signs", lat - wide / 2f + 1.3f, y + 2.35f, corner + .93f, 180f, 1.9f, 1.9f, BadgeUv);
        }

        // deco: soft white with three lines of blue light, on round columns that open out at the top like mushrooms.
        void DecoCanopy(float lat, float wide, float s, float longS, float y)
        {
            // The slab's corners are round: a core and a skirt of quarter circles.
            const float R = 1.6f; void Slab(string m, float grow, float y0, float y1)
            {
                var ring = new List<Vector2>(); float a = wide / 2f + grow, b = longS / 2f + grow, r = R + grow; for (int c = 0; c < 4; c++) for (int k = 0; k <= 7; k++) { float t = (c + k / 7f) * Mathf.PI / 2f; ring.Add(new Vector2((c == 0 || c == 3 ? a - r : r - a) + Mathf.Cos(t) * r, (c < 2 ? b - r : r - b) + Mathf.Sin(t) * r)); }
                Vector3 V(Vector2 q, float h) => new Vector3(lat + q.x + Half, H(s) + h, s + q.y);
                for (int i = 0; i < ring.Count; i++) { var p = ring[i]; var q = ring[(i + 1) % ring.Count]; if ((p - q).sqrMagnitude < 1e-6f) continue; var o = p + q; Quad(m, V(p, y0), V(q, y0), V(q, y1), V(p, y1), new Vector3(o.x, 0f, o.y)); if (m == "edge") continue; Quad(m, V(Vector2.zero, y1), V(p, y1), V(q, y1), V(Vector2.zero, y1), Vector3.up); Quad("soffit", V(Vector2.zero, y0), V(p, y0), V(q, y0), V(Vector2.zero, y0), Vector3.down); }
            }
            Slab("fascia", 0f, y, y + 1f); Slab("trimlight", .16f, y + .98f, y + 1.1f); foreach (float h in new[] { .22f, .46f, .70f }) Slab("edge", .045f, y + h, y + h + .065f);
            Downlights(lat, wide - 2f, s, longS - 2f, y, 5f, .19f, 3);
            for (float q = s - longS / 2f + 2f; q <= s + longS / 2f; q += 7.3f) { Spill(lat - wide / 2f - 2.4f, y - .7f, q, "35D6FF", 13f, 14f); if (wide > 10f) Spill(lat + wide / 2f + 1.6f, y - .6f, q, "35D6FF", 11f, 6f); }
            if (wide < 10f) return; foreach (float isle in RouteSite.CarIslands) foreach (float q in site.Columns)
            {
                Round("column", isle, y / 2f, q, .23f, y, 1, 22); for (int k = 0; k < 9; k++) { float t = k / 8f; Round("column", isle, y - .85f + t * .85f, q, .23f + 1.05f * t * t * t, .115f, 1, 24); } foreach (float h in new[] { 1.1f, 1.25f, 1.4f }) Round("edge", isle, h, q, .245f, .045f, 1, 22); Round("trimlight", isle, .2f, q, .33f, .24f, 1, 22);
            }
            Box("brandin", lat - wide / 2f - .03f, y + .51f, s, .1f, .72f, 3.6f); NameSign(lat - wide / 2f - .095f, y + .51f, s, 90f, .5f); Emblem(lat - wide / 2f + .5f, y + 2.05f, s, 90f, 2f); Box("trimlight", lat - wide / 2f + .6f, y + 1.15f, s, .5f, .3f, 1.4f);
        }

        // ---------------------------------------------------------------- pumps

        void Island(LotBox b)
        {
            float w = b.HalfLat * 2f, l = b.HalfS * 2f; Box("concrete", b.Lat, .08f, b.S, w, .16f, l); Box(Look == "neon" ? "fasciaglow" : Look == "deco" ? "trimlight" : "yellow", b.Lat, .115f, b.S, w + .012f, .07f, l + .012f); foreach (float e in new[] { -1f, 1f }) Round("concrete", b.Lat, .08f, b.S + e * b.HalfS, b.HalfLat, .16f, 1, 20);
            if (Look == "travel" && b.HalfS > 5f) { foreach (float s in site.Pumps) foreach (float e in new[] { -1.35f, 1.35f }) Hoop(b.Lat, s + e); } else foreach (float e in new[] { -1f, 1f }) Round("yellow", b.Lat, .5f, b.S + e * (b.HalfS + .15f), .1f, 1f, 1, 10);
            if (b.HalfS > 5f) IslandThings(b);
        }
        /// <summary>A bent steel pipe that keeps bumpers off a pump.</summary>
        void Hoop(float lat, float s) { var to = Lot(lat, .1f, s); var r = new Ring[15]; for (int i = 0; i < 15; i++) { float k = i / 14f, x, y; if (k < .3f) { x = -.44f; y = k / .3f * .8f; } else if (k > .7f) { x = .44f; y = (1f - k) / .3f * .8f; } else { float a = Mathf.PI * (1f - (k - .3f) / .4f); x = Mathf.Cos(a) * .44f; y = .8f + Mathf.Sin(a) * .24f; } r[i] = new Ring(x, y, 0f, .06f, .06f); } Tube("cream", to, 9, r); }

        void PumpBox(float lat, float s, bool truck)
        {
            Box("pumpbody", lat, .95f, s, .56f, 1.6f, .95f); Box("dark", lat, .24f, s, .6f, .18f, 1f); Box("pumphead", lat, 1.93f, s, .64f, .36f, 1.06f); if (Look != "travel") Box("edge", lat, 2.13f, s, .66f, .035f, 1.08f); if (Look == "night") Box("yellow", lat, .62f, s, .568f, .14f, .958f);
            foreach (float e in new[] { -.4f, .4f }) Box("steel", lat, 2.24f, s + e, .05f, .22f, .05f); Box("dark", lat, 2.62f, s, .1f, .62f, 1.02f);
            foreach (float e in new[] { -1f, 1f })
            {
                float yaw = e > 0f ? -90f : 90f; Card("posters", lat + e * .055f, 2.62f, s, yaw, .96f, .56f, Ad(truck ? 6 : s > 50f ? 2 : e > 0f ? 3 : 15)); Card("signs", lat + e * .326f, 1.93f, s, yaw, .3f * 3f, .3f, NameUv);
                Box("steel", lat + e * .285f, 1.36f, s, .02f, .86f, .8f); Box("glow", lat + e * .3f, 1.5f, s, .03f, .26f, .56f); Box("dark", lat + e * .3f, 1.12f, s - .22f, .025f, .16f, .14f); Card("signs", lat + e * .286f, .62f, s, yaw, .42f, .42f, BadgeUv);
                string[] g = truck ? new[] { "green" } : new[] { "white", "goods2", "goods1" }; for (int i = 0; i < g.Length; i++) Box(g[i], lat + e * .3f, .99f, s - .2f + i * .2f, .03f, .09f, .15f);
                foreach (float q in new[] { -.36f, .36f }) { if (truck && q < 0f) continue; Box(truck ? "green" : "dark", lat + e * .34f, 1.02f, s + q * 1.05f, .1f, .26f, .07f); Hose(lat + e * .3f, s + q, e); }
            }
        }

        // ---------------------------------------------------------------- the price sign, and what stands around

        void PriceSign()
        {
            float sl = -Half + 2.6f, ss = site.InTo + 2.65f; // on the light pole, above a truck's roof
            bool tall = Look == "travel"; float up = tall ? 3.4f : 0f; if (tall) { Round("steel", sl, 8f, ss + .2f, .24f, 16f, 1, 14); Emblem(sl, 14.4f, ss - .3f, 0f, 4f); Card("signs", sl, 14.4f, ss + .04f, 180f, 4f, 4f, BadgeUv); Box("brand", sl, 11.7f, ss, 4.2f, .95f, .3f); Say(site.Row.street.Split(',')[0].ToUpper(), sl, 11.7f, ss - .17f, 0f, .06f, White); }
            else { Emblem(sl, 9.6f, ss - .15f, 0f, 2.3f); Card("signs", sl, 9.6f, ss + .07f, 180f, 2.3f, 2.3f, BadgeUv); }
            // Price board: dark glass in a lit frame, both sides.
            Box("coping", sl, 6.3f + up, ss, 4.3f, 3.1f, .34f); foreach (float e in new[] { -1f, 1f }) { Box("edge", sl + e * 2.17f, 6.3f + up, ss, .06f, 3.14f, .36f); Box("edge", sl, 6.3f + up + e * 1.57f, ss, 4.4f, .06f, .36f); }
            Say("REGULAR", sl - 1.05f, 6.98f + up, ss - .19f, 0f, .045f, White); Say("3.50", sl + 1.05f, 6.98f + up, ss - .19f, 0f, .1f, new Color(1f, .3f, .15f), "regular"); Say("DIESEL", sl - 1.05f, 5.55f + up, ss - .19f, 0f, .045f, White); Say("5.00", sl + 1.05f, 5.55f + up, ss - .19f, 0f, .1f, new Color(.3f, 1f, .4f), "diesel"); Spill(sl, 5f + up, ss - 1.2f, Look == "neon" ? "FF1408" : Look == "night" ? "FFC400" : "BFE4FF", 9f, 5f);
        }

        void Around()
        {
            float L = site.Length, f = site.Store.FrontLat; var rng = new System.Random((int)site.Row.nearS); float R() => (float)rng.NextDouble();
            // Tall lot lamps with a cold light, their cones standing in the mist.
            var poles = new List<(float, float, float)> { (24f, Half - 2f, -1f), (L - 15f, -Half + 5f, 1f), (L - 4.5f, 6f, -1f), (4.2f, -6f, 1f) }; if (Look == "travel" || Look == "deco") { poles.Add((37f, -Half + 1.1f, 1f)); poles.Add((63f, -Half + 1.1f, 1f)); }
            foreach (var (s, lat, yaw) in poles) { Round("steel", lat, 4f, s, .085f, 8f, 1, 9); Round("concrete", lat, .3f, s, .3f, .6f, 1, 12); Box("coping", lat + yaw * .55f, 7.95f, s, 1.1f, .08f, .12f); Box("coolamp", lat + yaw * 1f, 7.88f, s, .62f, .06f, .3f); Shines.Add(new Shine { At = new Vector3(lat + yaw + Half, H(s) + 7.7f, s), Color = new Color(.72f, .88f, 1f), Range = 26f, Power = Look == "travel" ? 260f : Look == "deco" ? 190f : 70f, Down = true }); }
            // The pavement's own furniture: drains, covers, patched trenches, painted stop lines, bollards at the door.
            foreach (var (lat, s) in new[] { (-Half + 5.5f, 52f), (-6.6f, 30f), (12.2f, 63f) }) { Box("dark", lat, .006f, s, .62f, .02f, .92f); for (int i = 0; i < 8; i++) Box("steel", lat, .014f, s - .38f + i * .108f, .56f, .02f, .035f); }
            foreach (var (lat, s) in new[] { (-9f, 27f), (-4.6f, 71f), (13.4f, 38f) }) { Round("steel", lat, .008f, s, .42f, .03f, 1, 22); Round("dark", lat, .012f, s, .34f, .03f, 1, 22); Round("steel", lat, .016f, s, .31f, .03f, 1, 22); }
            foreach (float u in new[] { -3.9f, -2f, 2f, 3.9f }) Round(Look == "neon" ? "fasciaglow" : "yellow", f - 2.2f, .5f, site.Store.DoorS + u, .085f, 1f, 1, 12);
            // Shopping trolleys of the place: propane, ice and air stand by the store already; a phone nobody uses, a newspaper of cones, a pallet of water.
            Box("steel", f - .4f, 1.05f, site.Store.DoorS + 11.2f, .3f, 2.1f, .5f); Box("bluepaint", f - .57f, 1.6f, site.Store.DoorS + 11.2f, .03f, .7f, .44f); Box("dark", f - .6f, 1.35f, site.Store.DoorS + 11.2f, .06f, .3f, .2f); Say("PHONE", f - .59f, 1.98f, site.Store.DoorS + 11.2f, 90f, .03f, White);
            for (int i = 0; i < 4; i++) for (int j = 0; j < 3; j++) for (int k = 0; k < 4 - (i + j) % 2; k++) { float s = site.Store.DoorS + 6.9f + j * .42f, y = .16f + k * .3f; Box("goods3", f - .5f - (i % 2) * .34f, y + .14f, s, .32f, .27f, .4f); Box("white", f - .5f - (i % 2) * .34f, y + .16f, s, .325f, .09f, .405f); if (i > 1) break; }
            if (Look == "night") { foreach (float lat in new[] { Half - 1.6f }) { Box("rust", lat, 1.3f, 24.6f, 2.2f, 2.4f, .1f); } Skip(Half - 3.2f, 26.2f); }
            if (Look == "travel") { Flag(-Half + 4.2f, 50f, 15f); for (int i = 0; i < 4; i++) Charger(Half - 1.3f, 71.6f + i * 3f); }
            // A hedge along the back fence, broken here and there.
            for (float s = 3f; s < L - 3f; s += 1.05f) { if (s > 28f && s < 68f || R() < .08f) continue; var to = Lot(Half - .75f, .1f, s); Bush(to, new Vector3(0f, .62f + .1f * R(), 0f), .55f, .72f + .22f * R(), .72f, rng.Next(9999), 110); }
        }

        /// <summary>A steel skip full of somebody's old kitchen.</summary>
        void Skip(float lat, float s) { Box("rust", lat, .75f, s, 2.2f, 1.3f, .08f); foreach (float e in new[] { -1f, 1f }) { Box("rust", lat + e * 1.08f, .75f, s + 1.9f, .08f, 1.3f, 3.8f); for (int i = 0; i < 6; i++) Box("rust", lat + e * 1.14f, .75f, s + .3f + i * .66f, .08f, 1.26f, .1f); } Box("rust", lat, .75f, s + 3.8f, 2.2f, 1.3f, .08f); Box("rust", lat, .14f, s + 1.9f, 2.1f, .1f, 3.8f); foreach (var (x, y, z, w) in new[] { (-.4f, 1.2f, .8f, .8f), (.4f, 1.3f, 1.7f, .7f), (-.2f, 1.25f, 2.8f, .9f) }) Box(w > .75f ? "wood" : "white", lat + x, y, s + z, w, .5f, w * .8f); }
        /// <summary>The flag every place this size has, half the size of a house.</summary>
        void Flag(float lat, float s, float tall)
        {
            Round("steel", lat, tall / 2f, s, .11f, tall, 1, 12); Ball("yellow", Lot(lat, tall + .1f, s), Vector3.zero, .16f, .16f, .16f, 0f, 1, 10, 7); const int N = 16; Vector3 At(float k, float v) => new Vector3(lat + Half + .1f + k * 5.2f, H(s) + tall - 2.95f + v * 2.75f - k * k * .7f, s + Mathf.Sin(k * 7f + v) * .28f * k);
            for (int i = 0; i < N; i++) for (int j = 0; j < 13; j++) { float k0 = i / (float)N, k1 = (i + 1f) / N, v0 = j / 13f, v1 = (j + 1f) / 13f; string m = k1 < .405f && j > 5 ? "sign" : j % 2 == 0 ? "red" : "white"; foreach (float e in new[] { -1f, 1f }) Quad(m, At(k0, v0), At(k1, v0), At(k1, v1), At(k0, v1), Vector3.forward * e); }
        }
        void Charger(float lat, float s) { Box("trimlight", lat, 1.05f, s, .38f, 2.1f, .62f); Box("edge", lat - .195f, 1.95f, s, .01f, .05f, .56f); Box("dark", lat - .195f, 1.5f, s, .02f, .5f, .4f); Box("glow", lat - .21f, 1.55f, s, .01f, .3f, .32f); Hose(lat - .18f, s + .2f, -1f); Paint("green", lat - 3f, s, .8f, .8f); }
    }
}
