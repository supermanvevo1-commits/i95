using System.Collections.Generic;
using SurviveI95.World;
using UnityEngine;

namespace SurviveI95.Game
{
    /// <summary>
    /// What makes a gas station a place and not a parking lot (10.8): palms and flowers in the beds, a fiberglass animal on the roof
    /// the way old Florida roadside stops had them, a food truck under string lights, a postcard painted on the end wall, and the
    /// ordinary clutter: ice, propane, dumpsters, posters, stains. All drawn from code, nothing downloaded.
    /// </summary>
    public partial class SiteGeo
    {
        // ---------------------------------------------------------------- rounder building blocks

        void Tri(string m, Vector3 a, Vector3 b, Vector3 c, bool both)
        {
            var p = P(m); var n = Vector3.Cross(b - a, c - a).normalized; int i = p.V.Count; p.V.Add(a); p.V.Add(b); p.V.Add(c); for (int k = 0; k < 3; k++) p.N.Add(n); p.T.Add(i); p.T.Add(i + 1); p.T.Add(i + 2);
            if (both) { i += 3; p.V.Add(a); p.V.Add(c); p.V.Add(b); for (int k = 0; k < 3; k++) p.N.Add(-n); p.T.Add(i); p.T.Add(i + 1); p.T.Add(i + 2); }
        }

        struct Ring { public Vector3 C; public float X, Y; public Ring(float x, float y, float z, float rx, float ry) { C = new Vector3(x, y, z); X = rx; Y = ry; } }

        /// <summary>A smooth tube through rings: X its half width, Y its half height. to puts a point where it goes on the lot.</summary>
        void Tube(string m, System.Func<Vector3, Vector3> to, int sides, params Ring[] r)
        {
            var p = P(m); int n = r.Length; var v = new Vector3[n * sides];
            for (int i = 0; i < n; i++)
            {
                var t = (r[Mathf.Min(n - 1, i + 1)].C - r[Mathf.Max(0, i - 1)].C).normalized; var x = Vector3.Cross(Vector3.up, t); if (x.magnitude < .05f) x = Vector3.right; x = x.normalized; var y = Vector3.Cross(t, x).normalized;
                for (int k = 0; k < sides; k++) { float a = k * 2f * Mathf.PI / sides; v[i * sides + k] = to(r[i].C + x * (Mathf.Cos(a) * r[i].X) + y * (Mathf.Sin(a) * r[i].Y)); }
            }
            Skin(p, v, n, sides, i => to(r[i].C));
        }

        // Joins rings of points into a surface with soft edges, turned outward from each ring's own middle.
        void Skin(Part p, Vector3[] v, int n, int sides, System.Func<int, Vector3> mid)
        {
            int b = p.V.Count; var no = new Vector3[v.Length]; var tr = new List<int>();
            for (int i = 0; i + 1 < n; i++) for (int k = 0; k < sides; k++)
            {
                int a = i * sides + k, c = i * sides + (k + 1) % sides, d = a + sides, e = c + sides; var f = Vector3.Cross(v[c] - v[a], v[d] - v[a]) + Vector3.Cross(v[e] - v[c], v[d] - v[c]); var o = (v[a] + v[c] + v[d] + v[e]) * .25f - (mid(i) + mid(i + 1)) * .5f;
                bool flip = Vector3.Dot(f, o) < 0f; if (flip) { f = -f; tr.Add(a); tr.Add(d); tr.Add(c); tr.Add(c); tr.Add(d); tr.Add(e); } else { tr.Add(a); tr.Add(c); tr.Add(d); tr.Add(c); tr.Add(e); tr.Add(d); } no[a] += f; no[c] += f; no[d] += f; no[e] += f;
            }
            for (int i = 0; i < v.Length; i++) { p.V.Add(v[i]); p.N.Add(no[i].magnitude > 1e-4f ? no[i].normalized : Vector3.up); } foreach (int i in tr) p.T.Add(b + i);
        }

        /// <summary>Long curved blades out of one point.</summary>
        void Agave(float lat, float y, float s, float size, int seed)
        {
            var rng = new System.Random(seed); float R() => (float)rng.NextDouble(); var to = Lot(lat, y, s);
            for (int k = 0; k < 34; k++)
            {
                float a = k * 2.4f + R() * .3f, rise = Mathf.Lerp(1.45f, .35f, k / 34f), l = size * (.7f + .3f * R()); var o = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)); var x = new Vector3(-o.z, 0f, o.x); Vector3 At(float t) => o * (l * t * Mathf.Cos(rise)) + Vector3.up * (l * t * Mathf.Sin(rise) - l * .28f * t * t * (1.5f - rise)); string m = k % 5 == 0 ? "leafdry" : k % 2 == 0 ? "leaf" : "leafdark";
                float W(float t) => size * .055f * Mathf.Sin(Mathf.PI * Mathf.Min(1f, .22f + t * .78f)); for (int j = 0; j < 4; j++) { float t0 = j / 4f, t1 = (j + 1) / 4f; Vector3 p = to(At(t0) - x * W(t0)), q = to(At(t0) + x * W(t0)), r = to(At(t1) + x * W(t1)), z = to(At(t1) - x * W(t1)); Quad(m, p, q, r, z, Vector3.up); Quad(m, p, q, r, z, Vector3.down); }
            }
        }

        /// <summary>A clipped bush: a dark heart with leaves standing off it every way, so its edge isn't a ball's.</summary>
        void Bush(System.Func<Vector3, Vector3> to, Vector3 at, float rx, float ry, float rz, int seed, int leaves = 75)
        {
            var rng = new System.Random(seed); float R() => (float)rng.NextDouble(); Ball("leafdark", to, at, rx * .86f, ry * .86f, rz * .86f, .16f, seed, 9, 6);
            for (int k = 0; k < leaves; k++)
            {
                float a = R() * 6.283f, e = Mathf.Asin(R() * 1.35f - .35f); var d = new Vector3(Mathf.Cos(a) * Mathf.Cos(e), Mathf.Sin(e), Mathf.Sin(a) * Mathf.Cos(e)); var c = at + new Vector3(d.x * rx, d.y * ry, d.z * rz) * (.84f + .1f * R()); float s = .075f + .06f * R(); var x = Vector3.Cross(d, new Vector3(R() - .5f, 1f, R() - .5f)).normalized * s * .6f; var u = (d * (.35f + .5f * R()) + Vector3.up * (.7f * R()) + x * 4f * (R() - .5f)).normalized * s * 2f;
                Tri(k % 3 == 0 ? "leafdark" : k % 11 == 0 ? "leafdry" : "leaf", to(c - x), to(c + x), to(c + u), true);
            }
        }

        /// <summary>A ball, squashed and lumpy as wanted.</summary>
        void Ball(string m, System.Func<Vector3, Vector3> to, Vector3 at, float rx, float ry, float rz, float lumps = 0f, int seed = 0, int sides = 12, int rings = 8)
        {
            var rng = new System.Random(seed); var v = new Vector3[rings * sides];
            for (int i = 0; i < rings; i++) for (int k = 0; k < sides; k++) { float e = Mathf.PI * (i / (rings - 1f) - .5f), a = k * 2f * Mathf.PI / sides, q = i == 0 || i == rings - 1 ? 1f : 1f + lumps * ((float)rng.NextDouble() * 2f - 1f); v[i * sides + k] = to(at + new Vector3(Mathf.Cos(e) * Mathf.Cos(a) * rx, Mathf.Sin(e) * ry, Mathf.Cos(e) * Mathf.Sin(a) * rz) * q); }
            var c = to(at); Skin(P(m), v, rings, sides, i => c);
        }

        System.Func<Vector3, Vector3> Lot(float lat, float y, float s, float scale = 1f, float yaw = 0f)
        {
            var o = new Vector3(lat + Half, H(s) + y, s); float c = Mathf.Cos(yaw * Mathf.Deg2Rad), n = Mathf.Sin(yaw * Mathf.Deg2Rad); return p => o + new Vector3(p.x * c + p.z * n, p.y, -p.x * n + p.z * c) * scale;
        }

        /// <summary>A patch on the pavement with a ragged edge: oil, a repair, somebody's spilled drink.</summary>
        void Blot(string m, float lat, float s, float size, System.Random rng)
        {
            const int N = 11; var c = new Vector3(lat + Half, H(s) + .018f, s); var e = new Vector3[N]; for (int i = 0; i < N; i++) { float a = i * 2f * Mathf.PI / N, r = size * (.55f + .6f * (float)rng.NextDouble()); float q = s + Mathf.Sin(a) * r; e[i] = new Vector3(lat + Half + Mathf.Cos(a) * r, H(q) + .018f, q); }
            for (int i = 0; i < N; i++) { var a = e[i]; var b = e[(i + 1) % N]; if (Vector3.Cross(a - c, b - c).y < 0f) { var t = a; a = b; b = t; } Tri(m, c, a, b, false); }
        }

        /// <summary>A poster flat against something: a colored card and words on it. yaw as for Say.</summary>
        void Poster(string m, string text, float lat, float y, float s, float yaw, float wide, float high, float size, Color ink)
        {
            // The words never run off the card.
            var lines = text.Split('\n'); int most = 1; foreach (var l in lines) most = Mathf.Max(most, l.Length); size = Mathf.Min(size, Mathf.Min(wide * .92f / (most * 4.1f), high * .94f / (lines.Length * 7.4f)));
            float a = yaw * Mathf.Deg2Rad, fx = Mathf.Sin(a), fz = Mathf.Cos(a); bool side = Mathf.Abs(fx) > .5f; Box(m, lat, y, s, side ? .02f : wide, high, side ? wide : .02f); Say(text, lat - fx * .018f, y, s - fz * .018f, yaw, size, ink);
        }

        // ---------------------------------------------------------------- plants

        void Palm(float lat, float s, float tall, int seed)
        {
            var rng = new System.Random(seed); float R() => (float)rng.NextDouble(); float lx = (R() - .5f) * 1.1f, lz = (R() - .5f) * 1.1f; var to = Lot(lat, .1f, s); var rings = new Ring[7];
            for (int i = 0; i < 7; i++) { float k = i / 6f; rings[i] = new Ring(lx * k * k, tall * k, lz * k * k, Mathf.Lerp(.2f, .115f, Mathf.Sqrt(k)) * (i == 0 ? 1.35f : 1f), Mathf.Lerp(.2f, .115f, Mathf.Sqrt(k)) * (i == 0 ? 1.35f : 1f)); }
            Tube("trunk", to, 9, rings); var top = new Vector3(lx, tall, lz); Tube("leafdark", to, 8, new Ring(lx * .9f, tall - .25f, lz * .9f, .12f, .12f), new Ring(lx, tall + .1f, lz, .15f, .15f), new Ring(lx, tall + .55f, lz, .05f, .05f));
            // Fronds: a rib that rises and falls over, with narrow leaves down both sides of it.
            const int Fronds = 17, Leaves = 13;
            for (int f = 0; f < Fronds; f++)
            {
                float a = f * 2.39996f + R() * .3f, age = f / (float)Fronds, up = Mathf.Lerp(74f, -28f, age) * Mathf.Deg2Rad, len = 2.5f + .7f * R(), fall = 1.1f + .5f * R(); var outw = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)); var side = new Vector3(-outw.z, 0f, outw.x); string m = age > .72f ? "leafdry" : f % 3 == 0 ? "leafdark" : "leaf";
                Vector3 Rib(float t) { float e = up - fall * t * t * .9f; return top + new Vector3(0f, .15f, 0f) + outw * (len * t * Mathf.Cos(up * .85f - fall * t * .45f)) + Vector3.up * (len * t * Mathf.Sin(up) - fall * len * .42f * t * t); }
                for (int k = 0; k < 6; k++) { var p0 = Rib(k / 6f); var p1 = Rib((k + 1) / 6f); var w = side * (.03f * (1f - k / 7f)); Tri(m, to(p0 - w), to(p0 + w), to(p1), true); }
                for (int k = 0; k < Leaves; k++)
                {
                    float t = .16f + .84f * k / Leaves, w = .75f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(.14f + t * .8f)) + .08f; var p = Rib(t); var q = Rib(Mathf.Min(1f, t + .06f)); var fw = (q - p).normalized;
                    foreach (float e in new[] { -1f, 1f }) { var tip = p + (side * e * .84f + fw * .55f) * w + Vector3.down * (.32f * w); Tri(m, to(p - fw * .02f), to(p + fw * .1f), to(tip), true); }
                }
            }
            for (int i = 0; i < 4; i++) Ball("wood", to, top + new Vector3(Mathf.Cos(i * 1.7f) * .2f, -.12f, Mathf.Sin(i * 1.7f) * .2f), .1f, .12f, .1f, 0f, i, 7, 5);
        }

        void Bed(LotBox b)
        {
            float w = b.HalfLat * 2f, l = b.HalfS * 2f; Box("concrete", b.Lat, .08f, b.S, w, .16f, l); Box("grass", b.Lat, .12f, b.S, w - .3f, .14f, l - .3f); var rng = new System.Random((int)(b.S * 31f + b.Lat * 7f)); float R() => (float)rng.NextDouble();
            foreach (var p in site.Palms) if (Mathf.Abs(p.x - b.S) < b.HalfS && Mathf.Abs(p.y - b.Lat) < b.HalfLat) { Blot2(p.y, p.x, .8f); Palm(p.y, p.x, 5.4f + 2.6f * R(), rng.Next(9999)); }
            // Low bushes, some in flower, and tufts of taller grass between.
            int n = Mathf.RoundToInt(w * l / 3.2f);
            for (int i = 0; i < n; i++)
            {
                float lat = b.Lat + (R() * 2f - 1f) * (b.HalfLat - .65f), s = b.S + (R() * 2f - 1f) * (b.HalfS - .65f), size = .34f + .3f * R(); bool nearPalm = false; foreach (var p in site.Palms) nearPalm |= Mathf.Abs(p.x - s) + Mathf.Abs(p.y - lat) < .7f; if (nearPalm) continue;
                if (R() < .45f)
                {
                    var to = Lot(lat, .15f, s); Bush(to, new Vector3(0f, size * .55f, 0f), size, size * .8f, size, rng.Next(9999)); if (R() < .45f) continue; string bloom = R() < .6f ? "flower" : "flower2";
                    for (int k = 0; k < 16; k++) { float a = R() * 6.28f, e = R() * 1.35f; var d = new Vector3(Mathf.Cos(a) * Mathf.Cos(e), Mathf.Sin(e) * .8f, Mathf.Sin(a) * Mathf.Cos(e)); var c = new Vector3(0f, size * .55f, 0f) + d * (size * 1.06f); var x = Vector3.Cross(d, Vector3.up).normalized * .07f; var y = Vector3.Cross(x, d).normalized * .07f; Tri(bloom, to(c - x - y), to(c + x - y), to(c + y * 1.3f), true); Tri(bloom, to(c - x + y), to(c + x + y), to(c - y * 1.3f), true); }
                }
                else { var to = Lot(lat, .15f, s); for (int k = 0; k < 9; k++) { float a = R() * 6.28f, h = .3f + .4f * R(); var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)); var x = new Vector3(-d.z, 0f, d.x) * .035f; Tri(k % 3 == 0 ? "leafdry" : "leaf", to(-x), to(x), to(d * (h * .55f) + Vector3.up * h), true); } }
            }
        }
        void Blot2(float lat, float s, float r) => Round("mulch", lat, .2f, s, r, .02f, 1, 14);

        // ---------------------------------------------------------------- the lot

        void Outside()
        {
            var rng = new System.Random(site.Row.id.Length * 101 + (int)site.Row.nearS); float R() => (float)rng.NextDouble(); float L = site.Length;
            // Under the pumps it's concrete, poured in squares, because gas eats asphalt.
            float pm = (site.Pumps[0] + site.PumpEnd - 3f) / 2f, pl = site.PumpEnd - site.Pumps[0] + 14f, p0 = pm - pl / 2f, p1 = pm + pl / 2f; Slab("concrete", 2.7f, pm, 19.4f, pl); Slab("concrete", RouteSite.TruckIsland - 1.2f, 48f, 8.4f, 24f); for (float q = p0; q < p1 + .5f; q += 4.14f) Joint(-7f, q, 12.4f, q); for (float q = -7f; q < 12.6f; q += 3.88f) Joint(q, p0, q, p1); for (float q = 36f; q < 60.1f; q += 4f) Joint(RouteSite.TruckIsland - 5.4f, q, RouteSite.TruckIsland + 3f, q);
            // Years of cars: oil where they stop, tar over the cracks, a few squares of newer blacktop.
            foreach (var b in site.Bays) if (b.Kind == BayKind.Pump) for (int i = 0; i < 4; i++) Blot("stain", b.Lat + (R() - .5f) * .9f, b.S + (R() - .3f) * 3.4f, .18f + .4f * R(), rng);
            foreach (float s in site.Stalls) for (int i = 0; i < 2; i++) Blot("stain", site.StallLat - 1f + R() * 2f, s + (R() - .5f) * .8f, .2f + .35f * R(), rng);
            for (int i = 0; i < 14; i++) Blot("stain", -Half + 4f + R() * (site.Depth - 20f), 5f + R() * (L - 10f), .15f + .5f * R(), rng);
            for (int i = 0; i < 7; i++) { float lat = -Half + 5f + R() * (site.Depth - 24f), s = 8f + R() * (L - 16f), w = 1.5f + 3f * R(), l = 2f + 5f * R(); Slab("patch", lat, s, w, l); }
            for (int i = 0; i < 9; i++) { float lat = -Half + 3f + R() * (site.Depth - 18f), s = 6f + R() * (L - 20f), a = R() * 6.28f; for (int k = 0; k < 14; k++) { a += (R() - .5f) * .8f; float s2 = s + Mathf.Cos(a) * .8f, l2 = lat + Mathf.Sin(a) * .8f; if (s2 < 4f || s2 > L - 4f || l2 < -Half + 3f || l2 > Half - 15f) break; Crack(lat, s, l2, s2); s = s2; lat = l2; } }
            // The way in and out, painted; the parking stalls, the first one the accessible one.
            Arrow(-Half + 5f, 20f, 90f); Arrow(RouteSite.TruckIsland + 3.6f, 33f, 0f); Arrow(RouteSite.TruckIsland + 3.6f, 63f, 0f); Arrow(-Half + 6f, L - 24f, -90f);
            float sl = site.StallLat; for (int i = 0; i <= site.Stalls.Count; i++) Paint(i < 2 ? "bluepaint" : "white", sl, site.Stalls[0] - 1.5f + i * 3f, 5.4f, .1f);
            foreach (float s in site.Stalls) Box("concrete", sl + 2.75f, .07f, s, .16f, .14f, 1.8f);
            Paint("bluepaint", sl - .6f, site.Stalls[0], 1.5f, 1.5f); Round("steel", Half - .9f, .9f, site.Stalls[0], .03f, 1.8f, 1, 6); Poster("bluepaint", "PARKING BY\nPERMIT ONLY", Half - .95f, 1.65f, site.Stalls[0], 90f, .5f, .6f, .022f, White);
            // Out front of the store: planters, newspapers, a bin, a bench, cold drinks in machines, posters on the glass.
            float f = site.Store.FrontLat, d = site.Store.DoorS;
            foreach (float u in new[] { -2.6f, 2.6f }) { Tube("terracotta", Lot(f - .5f, 0f, d + u), 16, new Ring(0f, 0f, 0f, .2f, .2f), new Ring(0f, .5f, 0f, .32f, .32f), new Ring(0f, .56f, 0f, .35f, .35f), new Ring(0f, .57f, 0f, .27f, .27f)); Round("mulch", f - .5f, .5f, d + u, .3f, .04f, 1, 14); Agave(f - .5f, .5f, d + u, .7f, (int)(u * 10f) + 99); }
            int box = 0; foreach (string m in new[] { "red", "sign", "yellow" }) { float s = d - 4.1f - box++ * .55f; Box(m, f - .45f, .62f, s, .42f, .75f, .46f); Box("steel", f - .45f, .15f, s, .1f, .3f, .1f); Box("white", f - .67f, .72f, s, .01f, .34f, .34f); }
            Round("dark", f - .5f, .5f, d - 6.6f, .28f, .95f, 1, 12); Round("brand", f - .5f, 1f, d - 6.6f, .3f, .1f, 1, 12);
            Box("wood", f - .55f, .45f, d - 9.4f, .45f, .06f, 1.9f); Box("wood", f - .36f, .75f, d - 9.4f, .06f, .3f, 1.9f); foreach (float e in new[] { -.75f, .75f }) Box("steel", f - .52f, .22f, d - 9.4f + e, .4f, .44f, .06f);
            int vm = 0; foreach (string m in new[] { "goods1", "goods3" }) { float s = d - 12.6f - vm * 1.05f; Box(m, f - .5f, 1f, s, .75f, 1.9f, .98f); Box("neon", f - .885f, 1.25f, s - .12f, .02f, 1.05f, .62f); Box("dark", f - .885f, .45f, s - .12f, .02f, .25f, .62f); Say(vm++ == 0 ? "COLD\nPOP" : "ICE\nCOLD", f - .9f, 1.4f, s - .12f, 90f, .04f, White); }
            foreach (var (u, pic) in new[] { (-15.8f, 0), (-12.6f, 4), (-6.4f, 5), (8.6f, 6), (14.8f, 7) }) Card("posters", f - .035f, 1.62f, d + u, 90f, 1.05f, 1.05f, Ad(pic)); // on the glass, as they all have
            Poster("dark", "OPEN", f - .05f, 2.35f, d + 3.1f, 90f, 1.15f, .44f, .07f, new Color(1f, .25f, .3f)); foreach (float e in new[] { -.24f, .24f }) Box("neonpink", f - .07f, 2.35f + e, d + 3.1f, .02f, .03f, 1.2f); foreach (float e in new[] { -.6f, .6f }) Box("neonpink", f - .07f, 2.35f, d + 3.1f + e, .02f, .5f, .03f);
            Poster("dark", "24 HOURS", f - .05f, 2.35f, d - 3.1f, 90f, 1.3f, .4f, .05f, new Color(.4f, .95f, 1f));
            // The roof: machines nobody looks at, light along the edge, and the reason people pull over for a picture.
            foreach (float u in new[] { -13f, -8.5f, 13.5f }) { Box("steel", f + 8.2f, 5.75f, d + u, 1.7f, 1.2f, 2.1f); Round("dark", f + 8.2f, 6.38f, d + u, .55f, .06f, 1, 14); }
            Mascot(f + 3.6f, 5.85f, d + (site.Row.mascot == "gator" ? -9.5f : -11.5f)); if (Look == "travel" || Look == "deco") Pennants();
            // The flag feather by the way in, and a second lamp over the tables.
            if (Look == "travel" || Look == "deco") foreach (float s in new[] { site.InTo + 5.6f, site.OutFrom - 5.2f }) Feather(-Half + 1.6f, s, site.Row.truck);
            if (Look == "travel" || Look == "deco") foreach (float u in new[] { -12f, 0f, 12f }) Lamps.Add(new Vector3(f + Half - 2.2f, H(d + u) + 4.4f, d + u)); Lamps.Add(new Vector3(Half + site.StallLat - 3f, H(76f) + 7f, 76f)); Round("steel", Half - .8f, 3.6f, 76f, .07f, 7.2f, 1, 7); Box("lamp", Half - 1.5f, 7.1f, 76f, 1.2f, .1f, .4f);
            Lamps.Add(new Vector3(site.TruckLat + Half - 3.4f, H(site.TruckS) + 3.9f, site.TruckS));
        }

        void Slab(string m, float lat, float s, float w, float l) { for (float q = s - l / 2f; q < s + l / 2f - .01f; q += 1f) { float e = Mathf.Min(q + 1f, s + l / 2f); float x = lat + Half; Quad(m, new Vector3(x - w / 2f, H(q) + .008f, q), new Vector3(x + w / 2f, H(q) + .008f, q), new Vector3(x + w / 2f, H(e) + .008f, e), new Vector3(x - w / 2f, H(e) + .008f, e), Vector3.up); } }
        void Joint(float l0, float s0, float l1, float s1) => Crack(l0, s0, l1, s1, .02f);
        void Crack(float l0, float s0, float l1, float s1, float wide = .035f) { var a = new Vector3(l0 + Half, H(s0) + .014f, s0); var b = new Vector3(l1 + Half, H(s1) + .014f, s1); var t = (b - a).normalized; var x = new Vector3(-t.z, 0f, t.x) * wide; Quad("tar", a - x, a + x, b + x, b - x, Vector3.up); }
        void Arrow(float lat, float s, float yaw)
        {
            float c = Mathf.Cos(yaw * Mathf.Deg2Rad), n = Mathf.Sin(yaw * Mathf.Deg2Rad); Vector3 A(float along, float across) { float q = s + along * c - across * n; return new Vector3(lat + along * n + across * c + Half, H(q) + .022f, q); }
            Quad("white", A(-1.5f, -.13f), A(.5f, -.13f), A(.5f, .13f), A(-1.5f, .13f), Vector3.up); var p = A(.5f, -.5f); var q2 = A(.5f, .5f); var tip = A(1.7f, 0f); if (Vector3.Cross(p - tip, q2 - tip).y > 0f) Tri("white", tip, p, q2, false); else Tri("white", tip, q2, p, false);
        }

        void Feather(float lat, float s, string text)
        {
            Round("steel", lat, 1.9f, s, .025f, 3.8f, 1, 6); for (int i = 0; i < 8; i++) { float y0 = .9f + i * .36f, y1 = y0 + .36f, w0 = .72f - (i > 5 ? (i - 5) * .22f : 0f), w1 = .72f - (i > 4 ? (i - 4) * .22f : 0f); var a = new Vector3(lat + Half, H(s) + y0, s); var b = a + Vector3.right * w0; var c = new Vector3(lat + Half + w1, H(s) + y1, s); var d = new Vector3(lat + Half, H(s) + y1, s); foreach (float e in new[] { -1f, 1f }) Quad("truckpaint", a, b, c, d, Vector3.forward * e); }
            Say("EAT\nHERE", lat + .36f, 2f, s - .02f, 0f, .05f, White); Say("EAT\nHERE", lat + .36f, 2f, s + .02f, 180f, .05f, White);
        }

        /// <summary>Little flags on a line from the canopy to the light poles.</summary>
        void Pennants()
        {
            string[] m = { "red", "white", "yellow", "goods3", "goods4" }; void Line(Vector3 a, Vector3 b, float sag) { int n = Mathf.RoundToInt(Vector3.Distance(a, b) / .55f); var t = (b - a).normalized; for (int i = 0; i < n; i++) { float k = (i + .5f) / n; var p = a + (b - a) * k + Vector3.down * (sag * 4f * k * (1f - k)); Tri(m[i % 5], p - t * .17f, p + t * .17f, p + Vector3.down * .42f, true); var q = a + (b - a) * ((i + 1.5f) / n) + Vector3.down * (sag * 4f * Mathf.Clamp01((i + 1.5f) / n) * (1f - Mathf.Clamp01((i + 1.5f) / n))); if (i < n - 1) Tri("dark", p, q, p + Vector3.up * .02f, true); } }
            Vector3 At(float lat, float y, float s) => new Vector3(lat + Half, H(s) + y, s); float pole = -Half + 1.35f; Line(At(pole, 7.3f, site.InTo + 3f), At(-6f, Look == "travel" ? 7.7f : 6.1f, 36f), .9f); Line(At(pole, 7.3f, site.OutFrom - 3f), At(-6f, Look == "travel" ? 7.7f : 6.1f, 60f), .9f);
        }

        /// <summary>The end wall people see as they pull in: a postcard, painted on the blocks.</summary>
        void Mural()
        {
            float s = RouteSite.StoreFrom - .02f, f = site.Store.FrontLat, w = 11.6f; var c = new Vector3(f + 6f + Half, H(s) + 1.55f, s); Vector3 A(float x, float y, float z = 0f) => new Vector3(c.x + x, c.y + y, s - z); string[] sky = { "mural1", "mural2", "mural3", "mural4", "mural5" };
            for (int i = 0; i < 5; i++) { float y0 = 2.55f - i * .52f, y1 = y0 + .53f; Quad(sky[i], A(-w / 2f, y0 - .1f), A(w / 2f, y0 - .1f), A(w / 2f, y1 - .1f), A(-w / 2f, y1 - .1f), Vector3.back); }
            for (int i = 0; i < 24; i++) { float a0 = Mathf.PI * i / 24f, a1 = Mathf.PI * (i + 1) / 24f; Tri2("muralsun", A(1.4f, .37f, .01f), A(1.4f + Mathf.Cos(a0) * 1.35f, .37f + Mathf.Sin(a0) * 1.35f, .01f), A(1.4f + Mathf.Cos(a1) * 1.35f, .37f + Mathf.Sin(a1) * 1.35f, .01f)); }
            Quad("muralsea", A(-w / 2f, -1.3f, .005f), A(w / 2f, -1.3f, .005f), A(w / 2f, .37f, .005f), A(-w / 2f, .37f, .005f), Vector3.back); for (int i = 0; i < 2; i++) { float y = .25f - i * .17f, x = 1.4f + Mathf.Sin(i * 2.1f) * .25f, hw = 1.2f - i * .07f; Quad("muralsun", A(x - hw, y - .03f, .015f), A(x + hw, y - .03f, .015f), A(x + hw, y + .02f, .015f), A(x - hw, y + .02f, .015f), Vector3.back); }
            foreach (var (x, h, lean) in new[] { (-4.6f, 3f, .5f), (-3.7f, 2.3f, -.3f), (4.9f, 2.7f, -.6f) })
            {
                for (int k = 0; k < 8; k++) { float t0 = k / 8f, t1 = (k + 1) / 8f; Quad("dark", A(x + lean * t0 * t0 - .09f, -1.3f + (h + .4f) * t0, .02f), A(x + lean * t0 * t0 + .09f, -1.3f + (h + .4f) * t0, .02f), A(x + lean * t1 * t1 + .06f, -1.3f + (h + .4f) * t1, .02f), A(x + lean * t1 * t1 - .06f, -1.3f + (h + .4f) * t1, .02f), Vector3.back); }
                for (int k = 0; k < 9; k++) { float a = Mathf.PI * (k / 8f) * 1.3f - .47f; var o = new Vector2(x + lean, -.9f + h); for (int j = 0; j < 4; j++) { float t0 = j / 4f, t1 = (j + 1) / 4f, r = 1.15f; Vector2 Q(float t) => o + new Vector2(Mathf.Cos(a) * r * t, Mathf.Sin(a) * r * t - .55f * t * t); var p0 = Q(t0); var p1 = Q(t1); float w0 = .13f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t0 + .12f)), w1 = .13f * Mathf.Sin(Mathf.PI * Mathf.Min(.99f, t1 + .02f)); Quad("dark", A(p0.x, p0.y - w0, .022f), A(p0.x, p0.y + w0, .022f), A(p1.x, p1.y + w1, .022f), A(p1.x, p1.y - w1, .022f), Vector3.back); } }
            }
            Say("GREETINGS FROM", f + 5.3f, 3.75f, s - .03f, 0f, .075f, White); Say("INTERSTATE 95", f + 6f, 1.25f, s - .03f, 0f, .15f, White); Say("wish you were moving", f + 7.4f, .62f, s - .03f, 0f, .06f, new Color(1f, .85f, .5f));
        }
        void Tri2(string m, Vector3 a, Vector3 b, Vector3 c) { if (Vector3.Cross(b - a, c - a).z > 0f) { var t = b; b = c; c = t; } Tri(m, a, b, c, false); }

        // ---------------------------------------------------------------- the animal on the roof

        void Mascot(float lat, float y, float s)
        {
            Box("white", lat, y - .3f, s, 3.4f, .6f, site.Row.mascot == "gator" ? 11f : 4.4f); Box("neon", lat, y - .04f, s, 3.46f, .06f, site.Row.mascot == "gator" ? 11.06f : 4.46f); Lamps.Add(new Vector3(lat + Half - 1f, H(s) + y + 5f, s));
            switch (site.Row.mascot)
            {
                case "gator":
                {
                    var to = Lot(lat, y, s, 1.55f, 196f); // nose toward the cars coming in, a little toward the road
                    Tube("gator", to, 14, new Ring(.9f, .3f, -4.1f, .03f, .04f), new Ring(.55f, .36f, -3.2f, .16f, .2f), new Ring(.15f, .5f, -2.2f, .34f, .36f), new Ring(0f, .72f, -1.2f, .62f, .5f), new Ring(0f, .85f, -.1f, .82f, .6f), new Ring(0f, .88f, .9f, .74f, .55f), new Ring(0f, .98f, 1.6f, .52f, .42f), new Ring(0f, 1.12f, 2.1f, .5f, .4f), new Ring(0f, 1.2f, 2.6f, .46f, .3f), new Ring(0f, 1.26f, 3.2f, .32f, .17f), new Ring(0f, 1.3f, 3.8f, .3f, .15f), new Ring(0f, 1.32f, 4.05f, .1f, .06f));
                    Tube("gatorbelly", to, 12, new Ring(0f, .55f, -1.4f, .4f, .3f), new Ring(0f, .56f, -.1f, .66f, .42f), new Ring(0f, .62f, 1f, .58f, .38f), new Ring(0f, .78f, 1.8f, .4f, .26f), new Ring(0f, .8f, 2.3f, .4f, .14f), new Ring(0f, .72f, 3f, .3f, .09f), new Ring(0f, .66f, 3.75f, .24f, .07f), new Ring(0f, .66f, 3.95f, .06f, .03f));
                    Tube("red", to, 10, new Ring(0f, .92f, 2.2f, .3f, .1f), new Ring(0f, .88f, 2.9f, .22f, .05f), new Ring(0f, .84f, 3.5f, .12f, .03f));
                    for (int i = 0; i < 8; i++) foreach (float e in new[] { -1f, 1f }) { float z = 2.65f + i * .16f, x = e * Mathf.Lerp(.36f, .26f, i / 7f); Tri("white", to(new Vector3(x - .04f, 1.15f, z - .05f)), to(new Vector3(x + .04f, 1.15f, z + .05f)), to(new Vector3(x, .96f, z)), true); Tri("white", to(new Vector3(x - .04f, .76f, z - .03f)), to(new Vector3(x + .04f, .76f, z + .07f)), to(new Vector3(x, .92f, z + .02f)), true); }
                    foreach (float e in new[] { -1f, 1f }) { Ball("gator", to, new Vector3(e * .27f, 1.5f, 2.25f), .17f, .16f, .2f, 0f, 1, 10, 7); Ball("gator", to, new Vector3(e * .13f, 1.46f, 3.75f), .09f, .07f, .1f, 0f, 1, 8, 5); }
                    // Sunglasses, because it's Florida.
                    foreach (float e in new[] { -1f, 1f }) Tube("dark", to, 12, new Ring(e * .25f, 1.52f, 2.42f, .23f, .17f), new Ring(e * .25f, 1.5f, 2.5f, .23f, .17f), new Ring(e * .25f, 1.5f, 2.51f, .01f, .01f)); Tube("dark", to, 6, new Ring(-.1f, 1.57f, 2.45f, .03f, .03f), new Ring(.1f, 1.57f, 2.45f, .03f, .03f));
                    foreach (float z in new[] { -.75f, 1.05f }) foreach (float e in new[] { -1f, 1f }) { Tube("gator", to, 9, new Ring(e * .55f, .72f, z, .22f, .26f), new Ring(e * 1.05f, .62f, z + .12f, .2f, .2f), new Ring(e * 1.18f, .28f, z + .2f, .13f, .13f), new Ring(e * 1.2f, .06f, z + .34f, .16f, .06f), new Ring(e * 1.22f, .05f, z + .62f, .2f, .04f)); }
                    for (int i = 0; i < 15; i++) { float z = -3.3f + i * .33f, h = z < -1.2f ? Mathf.Lerp(.42f, .72f, (z + 3.3f) / 2.1f) + Mathf.Lerp(.2f, .48f, (z + 3.3f) / 2.1f) : 1.42f; foreach (float e in new[] { -.14f, .14f }) Tri("gatordark", to(new Vector3(e, h - .06f, z - .13f)), to(new Vector3(e, h - .06f, z + .13f)), to(new Vector3(e, h + .16f, z - .05f)), true); }
                    break;
                }
                case "orange":
                {
                    var to = Lot(lat, y, s, 1f, 200f); Ball("orange", to, new Vector3(0f, 1.9f, 0f), 2f, 1.9f, 2f, .012f, 5, 28, 18); Tube("trunk", to, 8, new Ring(0f, 3.7f, 0f, .12f, .12f), new Ring(.1f, 4.2f, -.1f, .09f, .09f));
                    foreach (float a in new[] { .4f, 2.4f }) for (int k = 0; k < 6; k++) { float t0 = k / 6f, t1 = (k + 1) / 6f; Vector3 Q(float t, float e) => new Vector3(Mathf.Cos(a) * (.1f + 1.5f * t) - Mathf.Sin(a) * e * .42f * Mathf.Sin(Mathf.PI * t), 4.05f + .5f * t - .75f * t * t, Mathf.Sin(a) * (.1f + 1.5f * t) + Mathf.Cos(a) * e * .42f * Mathf.Sin(Mathf.PI * t)); foreach (float e in new[] { -1f, 1f }) { Tri("leaf", to(Q(t0, 0f)), to(Q(t0, e)), to(Q(t1, e)), true); Tri("leaf", to(Q(t0, 0f)), to(Q(t1, e)), to(Q(t1, 0f)), true); } }
                    foreach (float e in new[] { -1f, 1f }) Tube("dark", to, 16, new Ring(e * .62f, 2.4f, 1.74f, .52f, .36f), new Ring(e * .64f, 2.38f, 1.95f, .52f, .36f), new Ring(e * .64f, 2.38f, 1.96f, .02f, .02f)); Tube("dark", to, 6, new Ring(-.3f, 2.52f, 1.93f, .06f, .06f), new Ring(.3f, 2.52f, 1.93f, .06f, .06f));
                    for (int k = 0; k < 14; k++) { float a = Mathf.PI * (1.15f + .7f * k / 13f); float mx = Mathf.Cos(a) * .85f, my = 1.75f + Mathf.Sin(a) * .55f + .1f; Ball("dark", to, new Vector3(mx, my, Mathf.Sqrt(Mathf.Max(0f, 4.05f - mx * mx - (my - 1.9f) * (my - 1.9f) * 1.1f))), .1f, .08f, .06f, 0f, k, 7, 5); }
                    break;
                }
                case "pelican":
                {
                    var to = Lot(lat, y, s, 1.35f, 180f); Round("wood", lat, y + .45f, s, .5f, .9f, 1, 12); Round("rope", lat, y + .82f, s, .53f, .12f, 1, 12); System.Func<Vector3, Vector3> up = p => to(p + Vector3.up * .66f);
                    foreach (float e in new[] { -.16f, .16f }) { Tube("orange", up, 7, new Ring(e, .45f, -.05f, .05f, .05f), new Ring(e, .05f, 0f, .05f, .05f)); Tube("orange", up, 7, new Ring(e, .04f, -.05f, .1f, .03f), new Ring(e, .03f, .24f, .15f, .02f)); }
                    Tube("pelican", up, 14, new Ring(0f, .55f, -1.05f, .05f, .03f), new Ring(0f, .62f, -.75f, .24f, .14f), new Ring(0f, .82f, -.3f, .44f, .38f), new Ring(0f, .98f, .12f, .42f, .44f), new Ring(0f, 1.15f, .42f, .24f, .3f)); Tube("cream", up, 12, new Ring(0f, 1.1f, .36f, .24f, .26f), new Ring(0f, 1.45f, .56f, .14f, .15f), new Ring(0f, 1.8f, .48f, .12f, .12f), new Ring(0f, 2.05f, .4f, .13f, .13f), new Ring(0f, 2.2f, .48f, .17f, .17f), new Ring(0f, 2.2f, .68f, .13f, .13f), new Ring(0f, 2.16f, .78f, .05f, .05f));
                    foreach (float e in new[] { -1f, 1f }) { Tube("pelicandark", up, 10, new Ring(e * .34f, 1.12f, .34f, .1f, .2f), new Ring(e * .44f, .98f, -.1f, .09f, .32f), new Ring(e * .34f, .78f, -.65f, .07f, .2f), new Ring(e * .16f, .62f, -1.15f, .03f, .05f)); Ball("white", up, new Vector3(e * .14f, 2.25f, .62f), .05f, .05f, .05f, 0f, 1, 8, 6); Ball("dark", up, new Vector3(e * .165f, 2.255f, .645f), .032f, .032f, .032f, 0f, 1, 8, 6); }
                    Tube("goods2", up, 10, new Ring(0f, 2.18f, .72f, .08f, .06f), new Ring(0f, 2.02f, 1.2f, .07f, .035f), new Ring(0f, 1.86f, 1.75f, .06f, .03f), new Ring(0f, 1.8f, 1.8f, .02f, .03f)); Tube("orange", up, 12, new Ring(0f, 2.1f, .7f, .07f, .06f), new Ring(0f, 1.82f, .95f, .11f, .2f), new Ring(0f, 1.76f, 1.25f, .1f, .19f), new Ring(0f, 1.78f, 1.6f, .05f, .06f));
                    break;
                }
                case "flamingo":
                {
                    var to = Lot(lat, y, s, 1.25f, 180f); Tube("flamingodark", to, 7, new Ring(.14f, 0f, 0f, .05f, .05f), new Ring(.14f, .95f, -.12f, .055f, .055f), new Ring(.14f, 1.75f, .02f, .06f, .06f)); Tube("flamingodark", to, 7, new Ring(-.14f, 1.75f, .02f, .06f, .06f), new Ring(-.12f, 1.1f, -.42f, .055f, .055f), new Ring(.02f, 1.02f, .15f, .045f, .045f)); Tube("flamingodark", to, 8, new Ring(.14f, .03f, -.12f, .1f, .03f), new Ring(.14f, .03f, .28f, .17f, .02f));
                    Tube("flamingo", to, 14, new Ring(0f, 1.72f, -1.05f, .03f, .03f), new Ring(0f, 1.86f, -.7f, .22f, .18f), new Ring(0f, 2.02f, -.15f, .42f, .4f), new Ring(0f, 2.1f, .3f, .34f, .36f), new Ring(0f, 2.25f, .58f, .16f, .2f), new Ring(0f, 2.55f, .82f, .1f, .1f), new Ring(0f, 2.95f, .78f, .09f, .09f), new Ring(0f, 3.25f, .5f, .085f, .085f), new Ring(0f, 3.6f, .36f, .085f, .085f), new Ring(0f, 3.95f, .5f, .1f, .1f), new Ring(0f, 4.05f, .76f, .15f, .14f), new Ring(0f, 3.96f, .98f, .1f, .1f), new Ring(0f, 3.9f, 1.05f, .06f, .06f));
                    foreach (float e in new[] { -1f, 1f }) { Tube("flamingodark", to, 10, new Ring(e * .3f, 2.18f, .34f, .09f, .18f), new Ring(e * .42f, 2.06f, -.12f, .08f, .3f), new Ring(e * .3f, 1.9f, -.65f, .06f, .18f), new Ring(e * .1f, 1.75f, -1.15f, .02f, .04f)); Ball("white", to, new Vector3(e * .13f, 4.09f, .84f), .045f, .045f, .045f, 0f, 1, 8, 6); Ball("dark", to, new Vector3(e * .155f, 4.09f, .86f), .028f, .028f, .028f, 0f, 1, 8, 6); }
                    Tube("cream", to, 8, new Ring(0f, 3.92f, 1f, .075f, .07f), new Ring(0f, 3.84f, 1.2f, .065f, .065f)); Tube("dark", to, 8, new Ring(0f, 3.85f, 1.18f, .066f, .068f), new Ring(0f, 3.72f, 1.32f, .05f, .055f), new Ring(0f, 3.58f, 1.34f, .015f, .02f));
                    break;
                }
            }
        }

        // ---------------------------------------------------------------- somewhere to eat

        void FoodTruck(LotBox b)
        {
            float s0 = b.S - b.HalfS, s1 = b.S + b.HalfS, front = b.Lat - b.HalfLat, back = b.Lat + b.HalfLat, w0 = b.S - 1.7f, w1 = b.S + 1.7f; const float Fl = .58f, Top = 2.95f, Lo = 1.5f, Hi = 2.55f; float w = b.HalfLat * 2f, l = b.HalfS * 2f;
            void Wall(string m, float a, float e, float y0, float y1) => Box(m, front + .03f, (y0 + y1) / 2f, (a + e) / 2f, .06f, y1 - y0, e - a);
            // The side with the window in it, then the other walls, floor and roof.
            Wall("truckpaint", s0 + 1.3f, w0, Fl - .15f, Top); Wall("truckpaint", w1, s1, Fl - .15f, Top); Wall("truckpaint", w0, w1, Fl - .15f, Lo); Wall("truckpaint", w0, w1, Hi, Top); Wall("cream", s0 + 1.3f, s1, Fl - .15f, Fl + .2f);
            Box("truckpaint", back - .03f, (Fl + Top) / 2f, b.S + .65f, .06f, Top - Fl + .15f, l - 1.3f); foreach (float s in new[] { s0 + 1.33f, s1 - .03f }) Box("truckpaint", b.Lat, (Fl + Top) / 2f - .07f, s, w, Top - Fl + .15f, .06f); Box("steel", b.Lat, Fl - .06f, b.S, w - .1f, .12f, l - .1f); Box("white", b.Lat, Top + .03f, b.S + .65f, w + .06f, .08f, l - 1.24f);
            Box("steel", back - .1f, 1.9f, b.S, .06f, 1.7f, 3.4f); Box("steel", back - .35f, 1.02f, b.S, .5f, .86f, 3.2f); Box("dark", back - .35f, 1.47f, b.S - .8f, .46f, .05f, 1.2f); Box("lamp", b.Lat, Top - .06f, b.S, .3f, .05f, 2.8f);
            for (int i = 0; i < 7; i++) Round(new[] { "goods1", "goods2", "goods4" }[i % 3], back - .2f, 2.05f, b.S - 1.2f + i * .4f, .05f, .2f, 1, 7);
            // The cab, its glass and lamps.
            Box("truckpaint", b.Lat, 1.15f, s0 + .75f, w - .1f, 1.1f, 1.3f); Box("truckpaint", b.Lat, 2.3f, s0 + 1f, w - .14f, .2f, .7f); Box("dark", b.Lat, 1.95f, s0 + .95f, w - .2f, .62f, .66f); Box("cream", b.Lat, .8f, s0 + .09f, w - .2f, .3f, .06f); foreach (float e in new[] { -.85f, .85f }) Box("lamp", b.Lat + e, 1.12f, s0 + .09f, .32f, .22f, .05f);
            foreach (float s in new[] { s0 + 1.35f, s1 - 1.5f }) foreach (float e in new[] { -1f, 1f }) { Round("dark", b.Lat + e * (b.HalfLat - .16f), .4f, s, .4f, .28f, 0, 14); Round("steel", b.Lat + e * (b.HalfLat - .01f), .4f, s, .2f, .04f, 0, 10); }
            // The shelf, the striped awning on two arms, the menu, and the name in lights.
            Box("steel", front - .22f, Lo - .03f, b.S, .46f, .05f, 3.5f); for (int i = 0; i < 9; i++) { float a = w0 + (w1 - w0) * i / 9f, e = w0 + (w1 - w0) * (i + 1) / 9f; string m = i % 2 == 0 ? "white" : "truckpaint"; Vector3 V(float lat, float y, float s) => new Vector3(lat + Half, H(s) + y, s); foreach (float up in new[] { 1f, -1f }) Quad(m, V(front, 2.78f, a), V(front - 1.25f, 2.46f, a), V(front - 1.25f, 2.46f, e), V(front, 2.78f, e), Vector3.up * up); foreach (float f in new[] { 1f, -1f }) Quad(m, V(front - 1.25f, 2.46f, a), V(front - 1.25f, 2.28f, a), V(front - 1.25f, 2.28f, e), V(front - 1.25f, 2.46f, e), Vector3.right * f); }
            Poster("dark", "MENU\n" + (site.Row.dish ?? "").ToUpper() + "\n$8.50\nCOLD DRINKS $2\nCASH OR CARD", front - .02f, 1.95f, w1 + .85f, 90f, 1.35f, 1.15f, Mathf.Min(.026f, .42f / Mathf.Max(8f, (site.Row.dish ?? "").Length)), White);
            Box("dark", front + .1f, Top + .42f, b.S + .5f, .12f, .62f, 4.6f); foreach (float e in new[] { -.31f, .31f }) Box("bulb", front + .03f, Top + .42f + e, b.S + .5f, .05f, .05f, 4.66f); Say(site.Row.truck ?? "", front + .03f, Top + .42f, b.S + .5f, 90f, .075f, new Color(1f, .93f, .7f));
            foreach (float e in new[] { -.9f, -.6f, .9f }) Round(e < 0f ? "red" : "goods2", front - .3f, Lo + .08f, b.S + e, .035f, .17f, 1, 8); Box("white", front - .28f, Lo + .06f, b.S + .5f, .16f, .1f, .2f);
            // String lights over the tables, truck to poles.
            Vector3 P3(float lat, float y, float s) => new Vector3(lat + Half, H(s) + y, s); var a0 = P3(front, Top, s0 + 1.4f); var a1 = P3(front, Top, s1); var p0 = P3(Half - 13.7f, 3.7f, 3.6f); var p1 = P3(Half - 13.7f, 3.7f, 14.6f); Bulbs(a0, p0); Bulbs(a1, p1); Bulbs(p0, p1); Bulbs(a0, p1); Bulbs(a1, p0);
        }

        void Bulbs(Vector3 a, Vector3 b)
        {
            float d = Vector3.Distance(a, b); int n = Mathf.RoundToInt(d / .6f); Vector3 At(float k) => a + (b - a) * k + Vector3.down * (d * .16f * k * (1f - k));
            for (int i = 0; i < n; i++) { var p = At((i + .5f) / n); var q0 = At(i / (float)n); var q1 = At((i + 1f) / n); Tri("dark", q0, q1, q1 + Vector3.up * .018f, true); Ball("bulb", x => x, p + Vector3.down * .05f, .04f, .05f, .04f, 0f, 0, 6, 5); }
        }

        void Table(LotBox b)
        {
            Box("wood", b.Lat, .95f, b.S, 1.1f, .06f, 1.5f); foreach (float e in new[] { -.5f, .5f }) { Box("wood", b.Lat, .48f, b.S + e, .9f, .08f, .08f); foreach (float q in new[] { -.38f, .38f }) Box("wood", b.Lat + q, .48f, b.S + e, .08f, .92f, .08f); }
            Round("steel", b.Lat, 1.55f, b.S, .025f, 2.6f, 1, 7); var to = Lot(b.Lat, 2.45f, b.S); const int N = 10; for (int i = 0; i < N; i++) { float a0 = i * 2f * Mathf.PI / N, a1 = (i + 1) * 2f * Mathf.PI / N; Tri(i % 2 == 0 ? "truckpaint" : "white", to(new Vector3(0f, .5f, 0f)), to(new Vector3(Mathf.Cos(a0) * 1.35f, 0f, Mathf.Sin(a0) * 1.35f)), to(new Vector3(Mathf.Cos(a1) * 1.35f, 0f, Mathf.Sin(a1) * 1.35f)), true); }
            Round("red", b.Lat - .1f, 1.06f, b.S + .3f, .03f, .16f, 1, 7); Round("yellow", b.Lat - .02f, 1.06f, b.S + .38f, .03f, .16f, 1, 7); Box("white", b.Lat - .3f, .995f, b.S - .25f, .24f, .03f, .3f); Box("goods6", b.Lat - .3f, 1.03f, b.S - .25f, .12f, .05f, .2f);
        }

        // ---------------------------------------------------------------- odds and ends

        void Dumpsters(LotBox b)
        {
            float l = b.HalfS * 2f, w = b.HalfLat * 2f; Box("wall", b.Lat + b.HalfLat - .1f, .95f, b.S, .2f, 1.9f, l); foreach (float e in new[] { -1f, 1f }) Box("wall", b.Lat, .95f, b.S + e * (b.HalfS - .1f), w, 1.9f, .2f); foreach (float e in new[] { -1f, 1f }) for (int i = 0; i < 9; i++) Box("wood", b.Lat - b.HalfLat + .04f, .95f, b.S + e * (.12f + i * .26f), .04f, 1.7f, .22f);
            foreach (float e in new[] { -1.1f, 1.1f }) { Box("green", b.Lat + .1f, .8f, b.S + e, 1.7f, 1.4f, 1.9f); Box("dark", b.Lat + .1f, 1.54f, b.S + e, 1.74f, .08f, 1.94f); } Poster("trim", "SMILE\nYOU'RE ON CAMERA", b.Lat - b.HalfLat, 1.35f, b.S - 1.3f, 90f, 1f, .5f, .03f, White);
        }

        void Air(LotBox b) { Box("red", b.Lat, .85f, b.S, .5f, 1.5f, .7f); Box("glow", b.Lat - .26f, 1.2f, b.S, .02f, .4f, .5f); Say("AIR\n+\nWATER", b.Lat - .275f, 1.22f, b.S, 90f, .024f, Black); var to = Lot(b.Lat - .3f, 0f, b.S); for (int c = 0; c < 2; c++) for (int i = 0; i < 12; i++) { float a0 = i * Mathf.PI / 6f, a1 = (i + 1) * Mathf.PI / 6f, r = .24f + c * .05f; Tube("dark", to, 5, new Ring(0f, .6f + Mathf.Sin(a0) * r, Mathf.Cos(a0) * r, .018f, .018f), new Ring(0f, .6f + Mathf.Sin(a1) * r, Mathf.Cos(a1) * r, .018f, .018f)); } Paint("white", b.Lat - 3.5f, b.S - 1.6f, 5f, .1f); Paint("white", b.Lat - 3.5f, b.S + 1.6f, 5f, .1f); }

        void Propane(LotBox b)
        {
            for (int i = 0; i < 4; i++) for (int j = 0; j < 2; j++) { float s = b.S - .9f + i * .6f, y = .32f + j * .8f; Round("white", b.Lat, y, s, .17f, .38f, 1, 12); var to = Lot(b.Lat, y + .19f, s); Ball("white", to, Vector3.zero, .17f, .1f, .17f, 0f, 0, 12, 6); Round("steel", b.Lat, y + .32f, s, .08f, .08f, 1, 8); }
            foreach (float y in new[] { .06f, .86f, 1.72f }) Box("steel", b.Lat, y, b.S, .74f, .05f, 2.4f); foreach (float e in new[] { -1f, 1f }) foreach (float q in new[] { -.35f, .35f }) Box("steel", b.Lat + q, .88f, b.S + e * 1.18f, .05f, 1.7f, .05f); for (int i = 0; i < 14; i++) Box("steel", b.Lat - .36f, .88f, b.S - 1.1f + i * .17f, .012f, 1.6f, .012f); Poster("red", "PROPANE  ·  NO SMOKING", b.Lat - .38f, 1.6f, b.S, 90f, 2.3f, .24f, .026f, White);
        }

        /// <summary>On a pump island: a bin, a squeegee in its bucket, and columns that say which way is out.</summary>
        void IslandThings(LotBox b) { foreach (float e in new[] { -4.2f, 4.2f }) { Round("dark", b.Lat, .55f, b.S + e, .2f, .8f, 1, 10); Round("brand", b.Lat, .98f, b.S + e, .22f, .08f, 1, 10); } foreach (float e in new[] { -2.3f, 2.3f }) { Box("goods3", b.Lat, .36f, b.S + e, .24f, .4f, .24f); Round("steel", b.Lat, .75f, b.S + e, .015f, .6f, 1, 5); Box("yellow", b.Lat, 1.05f, b.S + e, .03f, .05f, .26f); } }

        void Hose(float lat, float s, float e) { var to = Lot(lat, 0f, s); Vector3 Q(float t) => new Vector3(e * (.06f + .2f * Mathf.Sin(Mathf.PI * t)), Mathf.Lerp(1.85f, .95f, t) - .85f * Mathf.Sin(Mathf.PI * t) * (1f - .25f * t), .1f * Mathf.Sin(Mathf.PI * t)); var r = new Ring[9]; for (int i = 0; i < 9; i++) { var p = Q(i / 8f); r[i] = new Ring(p.x, p.y, p.z, .017f, .017f); } Tube("dark", to, 6, r); }

        // ---------------------------------------------------------------- inside the store

        /// <summary>A tunnel you could drive through if it weren't out of order: open ends, brushes, a sign with a wave on it. Every one of these is out of order.</summary>
        void CarWash(LotBox b)
        {
            float w = b.HalfLat * 2f, l = b.HalfS * 2f, s = b.S, lat = b.Lat, near = lat - b.HalfLat; string wall = Look == "travel" ? "stone" : Look == "deco" ? "front" : Look == "neon" ? "ribdark" : "wall";
            foreach (float e in new[] { -1f, 1f }) { Box(wall, lat, 1.9f, s + e * (b.HalfS - .15f), w, 3.8f, .3f); Box("edge", lat, .95f, s + e * (b.HalfS + .012f), w, .10f, .02f); for (int i = 0; i < 3; i++) Box("glass", lat - w * .3f + i * w * .3f, 2.1f, s + e * (b.HalfS - .15f), 2.2f, 1.1f, .34f); }
            Box("brandin", lat, 3.95f, s, w + .5f, .75f, l + .5f); Box("edge", lat, 3.60f, s, w + .56f, .07f, l + .56f); Box("coping", lat, 4.36f, s, w + .3f, .08f, l + .3f); Box("concrete", lat, .02f, s, w, .05f, l - .5f); Box("dark", lat, .05f, s - 1.1f, w, .02f, .35f); Box("steel", lat, .07f, s + 1.1f, w, .05f, .12f);
            // The brushes, blue and red, hanging where they stopped.
            for (int i = 0; i < 3; i++) foreach (float e in new[] { -1f, 1f }) { float at = lat - w * .28f + i * w * .28f; Round(i % 2 == 0 ? "slush2" : "goods1", at, 1.6f, s + e * 2.3f, .52f, 2.5f, 1, 14); Round("steel", at, 1.9f, s + e * 2.3f, .06f, 3.6f, 1, 8); } Round("slush2", lat - 1f, 2.75f, s, .42f, l - 2f, 2, 14); foreach (float at in new[] { near + .5f, lat + b.HalfLat - .5f }) for (int i = 0; i < 9; i++) Box(i % 2 == 0 ? "goods3" : "white", at, 2.5f, s - 2.6f + i * .65f, .02f, 1.7f, .58f);
            Card("posters", near - .27f, 3.95f, s, 90f, 1.1f, .72f, Ad(15)); foreach (float e in new[] { -1f, 1f }) Say("CAR WASH", near - .27f, 3.97f, s + e * 2.7f, 90f, .062f, White); Say("CAR WASH", lat, 3.97f, s - b.HalfS - .27f, 0f, .075f, White); Poster("yellow", "OUT OF ORDER\nSORRY", near - .1f, 1.55f, s, 90f, 1.5f, .62f, .03f, Black); foreach (float e in new[] { -1.5f, 1.5f }) { Round("goods6", near - .5f, .35f, s + e, .16f, .7f, 1, 10); Round("white", near - .5f, .48f, s + e, .145f, .10f, 1, 10); }
            Spill(near - 1.5f, 3.4f, s, Look == "neon" ? "FF1408" : Look == "deco" ? "35D6FF" : "FFE2A8", 9f, 9f); Box("lamp", lat, 3.52f, s, w * .7f, .05f, .25f); for (int i = 0; i < 4; i++) Frame("white", near - 4.5f, s - 3f + i * 2f, 6f, .02f, .10f);
        }
        void Vacuums(LotBox b)
        {
            Box("concrete", b.Lat, .08f, b.S, b.HalfLat * 2f, .16f, b.HalfS * 2f); foreach (float e in new[] { -1f, 0f, 1f }) { float at = b.Lat + e * 3.3f; Round("goods1", at, 1.05f, b.S, .30f, 1.5f, 1, 16); Round("steel", at, 1.86f, b.S, .31f, .12f, 1, 16); Box("dark", at - .29f, 1.25f, b.S, .06f, .4f, .28f); Say("VACUUM\n$2", at - .33f, 1.27f, b.S, 90f, .016f, White); var to = Lot(at, 0f, b.S); Tube("tar", to, 8, new Ring(0f, 1.5f, .28f, .045f, .045f), new Ring(.1f, 1.75f, .55f, .045f, .045f), new Ring(.25f, 1.1f, .72f, .045f, .045f), new Ring(.3f, .35f, .62f, .045f, .045f), new Ring(.18f, .10f, .38f, .045f, .045f)); }
            // A striped shade over them.
            for (int i = 0; i < 9; i++) { float a = b.Lat - 4.3f + i * .956f; Quad(i % 2 == 0 ? "brandin" : "white", new Vector3(a + Half, H(b.S) + 2.75f, b.S - 1.7f), new Vector3(a + .956f + Half, H(b.S) + 2.75f, b.S - 1.7f), new Vector3(a + .956f + Half, H(b.S) + 3.15f, b.S + 1.5f), new Vector3(a + Half, H(b.S) + 3.15f, b.S + 1.5f), Vector3.up); Quad(i % 2 == 0 ? "brandin" : "white", new Vector3(a + Half, H(b.S) + 2.74f, b.S - 1.7f), new Vector3(a + .956f + Half, H(b.S) + 2.74f, b.S - 1.7f), new Vector3(a + .956f + Half, H(b.S) + 3.14f, b.S + 1.5f), new Vector3(a + Half, H(b.S) + 3.14f, b.S + 1.5f), Vector3.down); } foreach (float e in new[] { -4.2f, 0f, 4.2f }) Round("steel", b.Lat + e, 1.5f, b.S + .1f, .05f, 3f, 1, 8);
        }

        /// <summary>What collects at the edges of a lot: a hedge along the fence, wind-blown litter, weeds in the cracks, crates and pallets behind, a pay phone nobody took away, and on the rough one, what people write on walls.</summary>
        void Edges()
        {
            var rng = new System.Random(site.Row.id.Length * 97 + 5); float R() => (float)rng.NextDouble(); float L = site.Length, back = Half - .9f, end = RouteSite.StoreTo + .02f, f = site.Store.FrontLat; bool rough = Look == "night";
            // Sea grape along the back fence, thick in places and thin in others.
            for (float s = 68f; s < L - 14f; s += 1.15f) { if (R() < .14f) continue; float r = .55f + .35f * R(); var to = Lot(back - .15f * R(), 0f, s, 1f, R() * 360f); Tube(R() < .5f ? "leaf" : "leafdark", to, 8, new Ring(0f, 0f, 0f, r * .55f, r * .55f), new Ring(.03f, r * .5f, .02f, r * .95f, r * .9f), new Ring(-.03f, r * 1.15f, 0f, r * .85f, r * .8f), new Ring(0f, r * 1.7f, .02f, r * .4f, r * .4f), new Ring(0f, r * 1.86f, 0f, .04f, .04f)); }
            // The end wall by the parking stalls: meters, pipes, a hose, a gas cage of milk crates and pallets.
            Box("steel", f + 3.2f, 1.45f, end + .12f, .42f, .62f, .22f); Box("coping", f + 3.8f, 1.35f, end + .10f, .36f, .46f, .18f); foreach (float v in new[] { 3.1f, 3.35f, 3.8f }) Round("steel", f + v, 2.7f, end + .05f, .03f, 2.2f, 1, 7); Round("yellow", f + 4.4f, .75f, end + .06f, .035f, 1.5f, 1, 8); Round("green", f + 5.3f, .85f, end + .14f, .24f, .12f, 2, 16); Round("dark", f + 5.3f, .85f, end + .14f, .12f, .13f, 2, 14);
            for (int i = 0; i < 9; i++) { string c = new[] { "goods3", "goods1", "goods6", "dark" }[rng.Next(4)]; int col = i % 3, row = i / 3; if (row > 1 && col == 2) continue; Box(c, f + 7.2f + col * .37f, .15f + row * .29f, end + .28f + R() * .03f, .34f, .27f, .34f); } for (int i = 0; i < 5; i++) Box("wood", f + 9.6f, .08f + i * .145f, end + .75f + R() * .05f, 1.05f, .12f, 1.2f);
            // The pay phone. It works. Nobody knows who pays for it.
            Round("steel", f - .35f, .55f, end - .7f, .05f, 1.1f, 1, 8); Box("steel", f - .35f, 1.4f, end - .7f, .30f, .72f, .52f); Box("goods3", f - .51f, 1.72f, end - .7f, .03f, .14f, .50f); Box("dark", f - .51f, 1.36f, end - .76f, .05f, .34f, .22f); Say("PHONE", f - .53f, 1.72f, end - .7f, 90f, .014f, White);
            // Litter against curbs, weeds where the slabs meet.
            string[] trash = { "white", "goods1", "goods2", "goods5", "slush2", "goods6" }; for (int i = 0; i < (rough ? 60 : 24); i++) { float s = 3.5f + R() * (L - 8f), lat = R() < .5f ? Half - 14.6f - R() * .8f : -Half + 3f + R() * 1.4f; if (s > 28f && s < 68f && lat > 0f && !rough) continue; Box(trash[rng.Next(6)], lat, .018f + R() * .02f, s, .05f + .10f * R(), .015f + .05f * R(), .06f + .12f * R()); }
            for (int i = 0; i < (rough ? 46 : 26); i++) { float s = 4f + R() * (L - 8f), lat = -Half + 4f + R() * (site.Depth - 20f); if (s > 36f && s < 72f) continue; var to = Lot(lat, 0f, s, .5f + R() * .6f, R() * 360f); for (int k = 0; k < 5; k++) { float a = k * 1.26f + R(), q = .10f + .10f * R(); Tri(R() < .3f ? "leafdry" : "leaf", to(new Vector3(Mathf.Cos(a + .5f) * .02f, 0f, Mathf.Sin(a + .5f) * .02f)), to(new Vector3(Mathf.Cos(a - .5f) * .02f, 0f, Mathf.Sin(a - .5f) * .02f)), to(new Vector3(Mathf.Cos(a) * q, .10f + .12f * R(), Mathf.Sin(a) * q)), true); } }
            if (!rough) return; // the walls of the one on 62nd Street have been written on, painted over, and written on again
            foreach (var (v, y, w, h) in new[] { (2.2f, 1.2f, 2.6f, 1.2f), (8.8f, 1.5f, 2.2f, 1.0f) }) Box("cream", f + v, y, end + .012f, w, h, .012f); foreach (var (t, v, y, size, c) in new[] { ("SLOW", 2.2f, 1.35f, .085f, new Color(.10f, .10f, .55f)), ("95 KINGS", 8.8f, 1.6f, .06f, new Color(.62f, .05f, .12f)), ("CALL YOUR\nMOTHER", 6.2f, 2.0f, .045f, new Color(.85f, .85f, .82f)) }) Say(t, f + v, y, end + .03f, 180f, size, c);
        }

        void Shirt(string m, float u, float v)
        {
            // Cut like a shirt, on a hanger: shoulders that slope, sleeves that hang, a hem that isn't quite straight.
            Vector3 V(float x, float y, float off = 0f) => new Vector3(F(v - off) + Half, H(U(u)) + y, U(u + x)); void Q(Vector3 a, Vector3 b, Vector3 c, Vector3 d) => Quad(m, a, b, c, d, Vector3.left);
            Q(V(-.25f, 1.40f, .03f), V(0f, 1.385f, .05f), V(0f, 1.98f, .045f), V(-.235f, 1.97f, .02f)); Q(V(0f, 1.385f, .05f), V(.25f, 1.40f, .03f), V(.235f, 1.97f, .02f), V(0f, 1.98f, .045f));
            foreach (float e in new[] { -1f, 1f }) { Q(V(e * .235f, 1.97f, .02f), V(0f, 1.98f, .045f), V(e * .085f, 2.045f, .03f), V(e * .19f, 2.02f, .02f)); Q(V(e * .19f, 2.02f, .02f), V(e * .235f, 1.97f, .02f), V(e * .245f, 1.80f, .025f), V(e * .375f, 1.86f, .012f)); Q(V(e * .245f, 1.80f, .025f), V(e * .375f, 1.86f, .012f), V(e * .395f, 1.77f, .012f), V(e * .285f, 1.70f, .02f)); Q(V(e * .235f, 1.97f, .02f), V(e * .245f, 1.80f, .025f), V(e * .285f, 1.70f, .02f), V(e * .375f, 1.86f, .012f)); }
            In("steel", u, v - .02f, 2.05f, .015f, .015f, .09f); In("steel", u, v - .02f, 2.035f, .20f, .012f, .012f); Say("I SURVIVED\nI-95", F(v - .062f), 1.80f, U(u), 90f, .0145f, White);
        }

        void Arcade(float u, float v, float l, float d)
        {
            // Faces back along the store. The one machine in Florida nobody has ever finished.
            In("goods3", u + .1f, v, .03f, l - .2f, d, 1.8f); In("flower", u - .02f, v, 1.62f, l - .1f, d + .02f, .22f); In("dark", u - .32f, v, .95f, .3f, d - .04f, .08f); In("neon", u - .34f, v - .2f, 1.03f, .05f, .05f, .05f); In("red", u - .34f, v + .2f, 1.03f, .05f, .05f, .03f); In("dark", u - .24f, v, 1.08f, .06f, d - .1f, .52f); In("slush2", u - .275f, v, 1.14f, .02f, d - .24f, .4f); Say("MERGE!", F(v), 1.73f, U(u - .49f), 0f, .05f, White); Say("INSERT\nCOIN", F(v), 1.34f, U(u - .29f), 0f, .035f, White);
        }

    }
}
