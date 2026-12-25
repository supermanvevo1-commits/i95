using System.Collections.Generic;
using SurviveI95.Sim;
using UnityEngine;

namespace SurviveI95.Game
{
    /// <summary>The games on the phone (M7e): Tailback from above, and Honk Horde the way the ads show it, loud and with its hand out.</summary>
    public partial class PhoneView
    {
        void Foot(DashPaint p, string text) { p.Label(new Rect(60f, H - 72f, W - 220f, 40f), text, 21, dim, TextAnchor.MiddleLeft, true); BackHome2(p, H - 70f); }
        void BackHome2(DashPaint p, float y) { p.Label(new Rect(W - 150f, y, 76f, 34f), "Quit", 22, Blue, TextAnchor.MiddleRight, true); Key(p, W - 60f, y, 0, 34f); }

        static readonly Color[] Paints = { new Color(.92f, .93f, .95f), new Color(.85f, .2f, .17f), new Color(.24f, .5f, .95f), new Color(.98f, .76f, .2f), new Color(.55f, .6f, .66f), new Color(.2f, .72f, .5f) };

        // Seen from above: a road with no lanes, the line of cars, the one waiting to join.
        void DrawTailback(DashPaint p, List<Phone.Choice> c)
        {
            var g = Sim.Game; if (g == null) return; const float cell = 38f; float left = (W - Tailback.W * cell) / 2f, top = 146f; var road = new Rect(left, top, Tailback.W * cell, Tailback.H * cell);
            p.Label(new Rect(Pad, 66f, 300f, 60f), "TAILBACK", 38, Ink); p.Label(new Rect(W - 330f, 66f, 304f, 34f), "IN LINE  " + g.Score, 28, Amber, TextAnchor.MiddleRight); p.Label(new Rect(W - 330f, 100f, 304f, 30f), "BEST  " + Mathf.Max(Sim.Records.tailback, g.Score), 22, Dim, TextAnchor.MiddleRight);
            p.Fill(new Rect(road.x - 8f, road.y - 8f, road.width + 16f, road.height + 16f), new Color(.93f, .93f, .9f), 12f); p.Fill(new Rect(road.x - 3f, road.y - 3f, road.width + 6f, road.height + 6f), new Color(.17f, .18f, .2f), 8f);
            Rect At((int x, int y) a, float inset) => new Rect(road.x + a.x * cell + inset, road.y + a.y * cell + inset, cell - inset * 2f, cell - inset * 2f);
            var faint = new Color(1f, 1f, 1f, .045f); for (int i = 1; i < Tailback.W; i++) p.Fill(new Rect(road.x + i * cell, road.y, 1.5f, road.height), faint); for (int i = 1; i < Tailback.H; i++) p.Fill(new Rect(road.x, road.y + i * cell, road.width, 1.5f), faint);
            foreach (var k in g.Cones) { var r = At(k, 6f); p.Fill(new Rect(r.x - 1f, r.yMax - 6f, r.width + 2f, 6f), Orange, 2f); p.Triangle(new Vector2(r.center.x, r.y), new Vector2(r.x + 4f, r.yMax - 5f), new Vector2(r.xMax - 4f, r.yMax - 5f), Orange); }
            float beat = Mathf.Repeat(Time.unscaledTime, .7f) < .45f ? 1f : .55f; var next = At(g.Next, 5f); p.Fill(new Rect(next.x - 4f, next.y - 4f, next.width + 8f, next.height + 8f), new Color(1f, 1f, 1f, .16f * beat), 9f); p.Fill(next, Paints[g.NextColor], 7f); if (g.Truck) p.Text(next, "2", 22, Paper, TextAnchor.MiddleCenter);
            for (int i = g.Line.Count - 1; i >= 0; i--)
            {
                // Each car a touch longer than wide, along the way it's going; brake lights on the ones behind.
                var a = g.Line[i]; var ahead = i > 0 ? g.Line[i - 1] : (x: a.x + (g.Way == 1 ? 1 : g.Way == 3 ? -1 : 0), y: a.y + (g.Way == 2 ? 1 : g.Way == 0 ? -1 : 0)); bool across = ahead.x != a.x; var r = At(a, 2f); r = across ? new Rect(r.x, r.y + 5f, r.width, r.height - 10f) : new Rect(r.x + 5f, r.y, r.width - 10f, r.height);
                p.Fill(r, i == 0 ? Route : Paints[g.Colors[i]], 7f); int dx = ahead.x - a.x, dy = ahead.y - a.y; var glass = across ? new Rect(r.center.x + dx * 6f - 4f, r.y + 4f, 8f, r.height - 8f) : new Rect(r.x + 4f, r.center.y + dy * 6f - 4f, r.width - 8f, 8f); p.Fill(glass, new Color(.05f, .08f, .12f, .8f), 2f);
                var tail = across ? new Rect(dx > 0 ? r.x : r.xMax - 4f, r.y + 2f, 4f, r.height - 4f) : new Rect(r.x + 2f, dy > 0 ? r.y : r.yMax - 4f, r.width - 4f, 4f); p.Fill(tail, Red, 1f);
            }
            float under = road.yMax + 24f; if (!Halted(p)) return;
            if (!g.Over) { float half = (W - Pad * 2f - 14f) / 2f; for (int i = 0; i < 2 && i < c.Count; i++) { var r = new Rect(Pad + i * (half + 14f), under, half, 110f); p.Fill(r, card, 16f); Key(p, r.x + 20f, r.center.y - 25f, i + 1, 50f); p.Label(new Rect(r.x + 98f, r.y, r.width - 100f, r.height), c[i].Text, 34, Ink); } Foot(p, Sim.Unread > 0 ? $"{Sim.Unread} new message{(Sim.Unread == 1 ? "" : "s")}" : "or the left and right arrows"); return; }
            // Over: the board, with your friends on it.
            var board = Sim.Board; var sheet = new Rect(left + 22f, top + 40f, road.width - 44f, 146f + Mathf.Min(board.Count, 5) * 52f); p.Fill(sheet, new Color(.03f, .04f, .06f, .94f), 18f); p.Text(new Rect(sheet.x, sheet.y + 18f, sheet.width, 60f), Sim.NewBest ? "YOUR BEST YET" : "PILE-UP", 40, Sim.NewBest ? Amber : Ink, TextAnchor.UpperCenter); p.Text(new Rect(sheet.x, sheet.y + 72f, sheet.width, 40f), g.Score + (g.Score == 1 ? " car joined you" : " joined you"), 26, Dim, TextAnchor.UpperCenter);
            for (int i = 0; i < board.Count && i < 5; i++) { var (name, score, you) = board[i]; float y = sheet.y + 128f + i * 52f; if (you) p.Fill(new Rect(sheet.x + 16f, y - 2f, sheet.width - 32f, 46f), new Color(.02f, .38f, .22f), 10f); p.Label(new Rect(sheet.x + 32f, y, 300f, 42f), name, 28, Ink); p.Label(new Rect(sheet.xMax - 150f, y, 118f, 42f), score.ToString(), 30, you ? Color.white : Dim, TextAnchor.MiddleRight); }
            Rows(p, under, c, 30, 88f);
        }

        // ---------------------------------------------------------------- Honk Horde

        // What the ads promise. A different lie each level.
        static readonly string[] Lies = { "98% FAIL THIS LEVEL", "ONLY 200 IQ CAN WIN", "MY GRANDMA GOT TO 40", "CAN YOU BEAT THIS??", "PRO vs NOOB", "I CAN'T STOP PLAYING", "WHY IS THIS SO HARD" };
        static readonly string[] Pity = { "SO CLOSE!", "OOF.", "WRONG GATE...", "MATH IS HARD", "GRANDMA WINS AGAIN", "THE TRUCK SAYS HI" };
        static readonly Color Good = new Color(.1f, .45f, 1f), Bad = new Color(.95f, .2f, .22f), Gold = new Color(1f, .8f, .15f);

        // Fat white letters with a dark edge.
        static void Loud(DashPaint p, Rect r, string t, int size, Color c, TextAnchor a = TextAnchor.MiddleCenter) { float e = Mathf.Max(2f, size * .055f); var edge = new Color(.06f, .05f, .16f); foreach (var (x, y) in new[] { (-1f, -1f), (1f, -1f), (-1f, 1f), (1f, 1f), (0f, 1.9f) }) p.Text(new Rect(r.x + x * e, r.y + y * e, r.width, r.height), t, size, edge, a); p.Text(r, t, size, c, a); }

        // A car from behind and above, s wide.
        static void Car(DashPaint p, Vector2 at, float s, Color c)
        {
            float h = s * 1.02f; p.Fill(new Rect(at.x - s * .54f, at.y - h * .3f, s * 1.08f, h * .92f), Shade(0f, .25f), s * .24f); p.Fill(new Rect(at.x - s * .5f, at.y - h * .28f, s, h * .72f), c, s * .2f); p.Fill(new Rect(at.x - s * .38f, at.y - h * .5f, s * .76f, h * .5f), new Color(c.r * .82f, c.g * .82f, c.b * .82f), s * .16f); p.Fill(new Rect(at.x - s * .29f, at.y - h * .4f, s * .58f, h * .25f), new Color(.1f, .16f, .26f), s * .08f);
            p.Fill(new Rect(at.x - s * .44f, at.y + h * .12f, s * .22f, h * .13f), new Color(1f, .22f, .16f), s * .04f); p.Fill(new Rect(at.x + s * .22f, at.y + h * .12f, s * .22f, h * .13f), new Color(1f, .22f, .16f), s * .04f);
        }

        const float Skyline = 236f, Base = 800f;
        // The road runs away from you: how big things are that far ahead, and where across and down they come out.
        static float Far(float z) => 1f / (1f + Mathf.Max(-4f, z) / 8f);
        static Vector2 On(float x, float z) { float k = Far(z); return new Vector2(W / 2f + x * 236f * k, Skyline + (Base - Skyline) * k); }
        static int Fit(float size) => Mathf.Clamp(Mathf.RoundToInt(size / 8f) * 8, 16, 72); // few sizes, so the letters aren't made again every frame

        void DrawHorde(DashPaint p, List<Phone.Choice> c)
        {
            var g = Sim.Horde; if (g == null) return; if (g.Now == HonkHorde.Stage.Ad) { Advert(p, g, c); return; } float shake = g.Now == HonkHorde.Stage.Lost ? Mathf.Sin(g.For * 60f) * 9f * Mathf.Max(0f, 1f - g.For * 3f) : 0f;
            // Sky, sand and road.
            for (int i = 0; i < 9; i++) p.Fill(new Rect(0f, i * 27f, W, 28f), new Color(.2f + i * .05f, .62f + i * .03f, 1f)); Dot(p, new Vector2(446f, 150f), 44f, new Color(1f, .95f, .6f)); p.Fill(new Rect(0f, Skyline, W, H - Skyline), new Color(.55f, .82f, .42f)); for (int i = 9; i >= -1; i--) { float a = i * 6f - g.S % 6f; if (((int)(g.S / 6f) + i) % 2 != 0) continue; float y0 = On(0f, a + 6f).y, y1 = On(0f, a).y; p.Fill(new Rect(0f, y0, W, Mathf.Min(y1, H) - y0), new Color(.5f, .77f, .38f)); }
            void Quad(float x0, float x1, float z0, float z1, Color k) { Vector2 a = On(x0, z0), b = On(x1, z0), d = On(x0, z1), e = On(x1, z1); p.Triangle(a, b, e, k); p.Triangle(a, e, d, k); } Quad(-1.12f, 1.12f, -3.6f, 200f, Shade(.96f)); Quad(-1.05f, 1.05f, -3.6f, 200f, new Color(.32f, .34f, .4f)); for (int i = -1; i < 14; i++) { float z = i * 5f - g.S % 5f; if (z > -3.4f) Quad(-.025f, .025f, z, z + 2.4f, Shade(1f, .85f)); }
            for (int i = 8; i >= 0; i--) { float z = i * 7f - g.S % 7f; float side = ((int)(g.S / 7f) + i) % 2 == 0 ? -1.62f : 1.62f; if (z < -1.5f) continue; var at = On(side, z); float k = Far(z); p.Line(at, at + new Vector2(8f * k, -120f * k), 13f * k, new Color(.55f, .38f, .22f)); for (int l = 0; l < 5; l++) { float an = -.2f - l * .69f; p.Line(at + new Vector2(8f * k, -120f * k), at + new Vector2(8f * k + Mathf.Cos(an) * 56f * k, (-120f + Mathf.Sin(an) * 26f + 12f) * k), 14f * k, new Color(.16f, .55f, .25f)); } }
            // The truck, then the rows from far to near.
            float tz = g.Now == HonkHorde.Stage.Run ? g.End - g.S + 3.5f : 3.5f; if (tz < 70f && g.Playing) Truck(p, On(0f, tz), Far(tz), g.Boss);
            for (int i = g.Rows.Count - 1; i >= 0; i--) { var r = g.Rows[i]; float z = r.At - g.S; if (z > 48f || z < -2.2f) continue; if (!(r.Done && r.Took < 0)) Side(p, r.Left, -.52f, z); if (!(r.Done && r.Took > 0)) Side(p, r.Right, .52f, z); }
            // You: as many as fit, and how many there are.
            if (g.Count > 0) Crowd(p, g, shake);
            if (g.LastFor < .8f && g.Playing) { bool up = g.Last > 0; var at = On(g.X, 0f); Loud(p, new Rect(at.x - 120f, at.y - 262f - g.LastFor * 90f, 240f, 70f), (up ? "+" : "") + g.Last, 56, up ? new Color(.5f, 1f, .55f) : new Color(1f, .5f, .45f)); }
            // Level, coins, how far; and what the ad would say.
            Loud(p, new Rect(0f, 58f, W, 44f), "LEVEL " + (g.Now == HonkHorde.Stage.Won ? g.Level - 1 : g.Level), 34, Shade(1f)); Dot(p, new Vector2(40f, 80f), 15f, new Color(.85f, .6f, .05f)); Dot(p, new Vector2(40f, 79f), 11f, Gold); p.Label(new Rect(62f, 62f, 120f, 36f), (g.Coins + (g.Playing ? g.Earned : 0)).ToString(), 25, Shade(1f)); float done = Mathf.Clamp01(g.S / g.End); p.Fill(new Rect(120f, 108f, W - 240f, 14f), Shade(0f, .35f), 7f); p.Fill(new Rect(120f, 108f, (W - 240f) * done, 14f), Gold, 7f);
            if (g.Now == HonkHorde.Stage.Run) { float pop = 1f + .04f * Mathf.Sin(Time.unscaledTime * 7f); Loud(p, new Rect(0f, 138f, W, 60f), Lies[g.Level % Lies.Length], pop > 1f ? 38 : 36, Gold); if (Halted(p)) for (int i = 0; i < 2 && i < c.Count; i++) { var r = new Rect(i == 0 ? 20f : W - 214f, H - 146f, 194f, 100f); bool on = g.Side == (i == 0 ? -1 : 1); p.Fill(new Rect(r.x, r.y + 6f, r.width, r.height), new Color(.05f, .25f, .6f), 30f); p.Fill(r, on ? new Color(.35f, .7f, 1f) : Good, 30f); Key(p, i == 0 ? r.x + 18f : r.xMax - 68f, r.center.y - 25f, i + 1, 50f); Chevron(p, r.center.x + (i == 0 ? 34f : -34f), r.center.y, 22f, Shade(1f), i == 0 ? -1f : 1f); } return; }
            if (g.Now == HonkHorde.Stage.Fight) { Loud(p, new Rect(0f, 138f, W, 60f), "FIGHT!", 56, Shade(1f)); Halted(p); return; }
            Ended(p, g, c, shake);
        }

        void Crowd(DashPaint p, HonkHorde g, float shake)
        {
            int n = Mathf.Min(g.Count, 44); var at = On(g.X, 0f); at.x += shake; float s = n < 10 ? 46f : n < 24 ? 38f : 32f; spots.Clear(); for (int i = 0; i < n; i++) { float a = i * 2.4f, d = Mathf.Sqrt(i) * s * .62f; spots.Add(new Vector2(at.x + Mathf.Cos(a) * d, at.y + Mathf.Sin(a) * d * .8f + Mathf.Sin(Time.unscaledTime * 16f + i) * 1.5f)); } spots.Sort((a, b) => a.y.CompareTo(b.y)); int k = 0; foreach (var q in spots) Car(p, q, s, k++ % 4 == 0 ? new Color(.3f, .85f, 1f) : k % 3 == 0 ? new Color(.15f, .4f, .95f) : new Color(.2f, .58f, 1f));
            float top = spots[0].y - s * .6f - 56f, w = Mathf.Max(84f, p.Wide(g.Count.ToString(), 36) + 40f); p.Fill(new Rect(at.x - w / 2f - 3f, top - 3f, w + 6f, 54f), Good, 27f); p.Fill(new Rect(at.x - w / 2f, top, w, 48f), Shade(1f), 24f); p.Text(new Rect(at.x - w / 2f, top - 1f, w, 48f), g.Count.ToString(), 36, Good, TextAnchor.MiddleCenter);
        }
        readonly List<Vector2> spots = new List<Vector2>();

        void Side(DashPaint p, HonkHorde.Thing t, float x, float z)
        {
            var at = On(x, z); float k = Far(z); if (z < 0f) return; float w = 222f * k, h = 150f * k; var r = new Rect(at.x - w / 2f, at.y - h, w, h); int size = Fit(74f * k);
            switch (t.Is)
            {
                case HonkHorde.Kind.Add: case HonkHorde.Kind.Times: case HonkHorde.Kind.Half:
                    var c = t.Good ? Good : Bad; p.Fill(new Rect(r.x, r.y, 9f * k, h + 6f * k), Shade(.95f)); p.Fill(new Rect(r.xMax - 9f * k, r.y, 9f * k, h + 6f * k), Shade(.95f)); p.Fill(new Rect(r.x, r.y, w, h), Clear(c, .72f), 6f * k); p.Fill(new Rect(r.x, r.y, w, 14f * k), c, 6f * k); Loud(p, new Rect(at.x - 150f, r.y, 300f, h), t.Is == HonkHorde.Kind.Times ? "\u00d7" + t.N : t.Is == HonkHorde.Kind.Half ? "\u00f7" + t.N : (t.N >= 0 ? "+" : "") + t.N, size, Shade(1f)); break;
                case HonkHorde.Kind.Rivals: for (int i = 0, n = Mathf.Min(9, t.N); i < n; i++) { float a = i * 2.4f, d = Mathf.Sqrt(i) * 27f * k; Car(p, new Vector2(at.x + Mathf.Cos(a) * d * 1.3f, at.y - 34f * k + Mathf.Sin(a) * d * .7f), 42f * k, Bad); } p.Fill(new Rect(at.x - 42f * k, at.y - 138f * k, 84f * k, 48f * k), Bad, 24f * k); p.Text(new Rect(at.x - 60f * k, at.y - 138f * k, 120f * k, 48f * k), t.N.ToString(), Fit(38f * k), Shade(1f), TextAnchor.MiddleCenter); break;
                case HonkHorde.Kind.Cones: for (int i = -1; i < 2; i++) { var b = new Vector2(at.x + i * 66f * k, at.y - 8f * k); p.Triangle(b + new Vector2(0f, -78f * k), b + new Vector2(-24f * k, 0f), b + new Vector2(24f * k, 0f), Orange); p.Fill(new Rect(b.x - 30f * k, b.y - 4f * k, 60f * k, 10f * k), new Color(.85f, .3f, .05f), 3f * k); p.Fill(new Rect(b.x - 13f * k, b.y - 40f * k, 26f * k, 12f * k), Shade(1f)); } break;
                case HonkHorde.Kind.Coins: for (int i = 0; i < 3; i++) { var b = new Vector2(at.x + (i - 1) * 58f * k, at.y - (i == 1 ? 78f : 44f) * k); Dot(p, b, 29f * k, new Color(.85f, .6f, .05f)); Dot(p, b + new Vector2(0f, -2f * k), 22f * k, Gold); } Loud(p, new Rect(at.x - 100f * k, at.y - 170f * k, 200f * k, 60f * k), "+" + t.N, Fit(46f * k), Gold); break;
            }
        }

        void Truck(DashPaint p, Vector2 at, float k, int n)
        {
            float w = 300f * k, h = 330f * k; if (Sim.Horde.Now == HonkHorde.Stage.Fight) at.x += Mathf.Sin(Time.unscaledTime * 50f) * 5f; p.Fill(new Rect(at.x - w * .56f, at.y - h * .1f, w * 1.12f, h * .16f), Shade(0f, .3f), h * .08f); foreach (float s in new[] { -1f, 1f }) p.Fill(new Rect(at.x + s * w * .38f - w * .1f, at.y - h * .14f, w * .2f, h * .17f), Shade(.08f), w * .04f); p.Fill(new Rect(at.x - w / 2f, at.y - h, w, h * .9f), new Color(.7f, .1f, .14f), 16f * k); p.Fill(new Rect(at.x - w * .43f, at.y - h * .94f, w * .86f, h * .72f), new Color(.88f, .16f, .2f), 10f * k);
            foreach (float s in new[] { -1f, 1f }) { p.Triangle(new Vector2(at.x + s * w * .34f, at.y - h * .8f), new Vector2(at.x + s * w * .08f, at.y - h * .7f), new Vector2(at.x + s * w * .3f, at.y - h * .62f), Gold); p.Fill(new Rect(at.x + s * w * .4f - w * .05f, at.y - h * .2f, w * .1f, h * .06f), Gold, 3f * k); } for (int i = 0; i < 6; i++) { float x = at.x - w * .3f + i * w * .1f; p.Triangle(new Vector2(x, at.y - h * .32f), new Vector2(x + w * .1f, at.y - h * .32f), new Vector2(x + w * .05f, at.y - h * .24f), Shade(1f)); } Loud(p, new Rect(at.x - w, at.y - h * .6f, w * 2f, h * .26f), n.ToString(), Fit(92f * k), Shade(1f));
        }

        void Ended(DashPaint p, HonkHorde g, List<Phone.Choice> c, float shake)
        {
            bool won = g.Now == HonkHorde.Stage.Won; p.Fill(new Rect(0f, 0f, W, H), Shade(0f, .45f * Mathf.Clamp01(g.For * 4f)), 0f); float drop = 60f * Mathf.Max(0f, 1f - g.For * 5f);
            if (won) { for (int i = 0; i < 26; i++) { float x = (i * 97 + 31) % W, y = (g.For * (150f + i * 17 % 90) + i * 61) % (H - 60f); p.Fill(new Rect(x, y, 13f, 20f), Paints[1 + i % 5], 3f); } Loud(p, new Rect(0f, 190f - drop, W, 100f), "LEVEL " + (g.Level - 1), 72, Shade(1f)); Loud(p, new Rect(0f, 278f - drop, W, 90f), "CLEARED!", 72, Gold); for (int i = 0; i < 3; i++) Star(p, new Vector2(W / 2f + (i - 1) * 124f, 440f - (i == 1 ? 22f : 0f)), i == 1 ? 62f : 48f, g.Count > g.BossWas * i / 3 ? Gold : Shade(.45f)); Loud(p, new Rect(0f, 520f, W, 56f), $"+{g.Earned} coins", 40, Gold); }
            else { Loud(p, new Rect(shake, 210f - drop, W, 150f), "FAIL", 136, new Color(1f, .27f, .25f)); Loud(p, new Rect(0f, 372f, W, 60f), Pity[(g.Level * 5 + g.Coins) % Pity.Length], 40, Shade(1f)); Loud(p, new Rect(0f, 450f, W, 50f), g.Boss > 0 && g.S >= g.End ? $"{g.Boss} short" : "nobody left", 30, Gold); }
            if (!Halted(p)) return; float y0 = 620f; for (int i = 0; i < c.Count; i++) { var r = new Rect(56f, y0, W - 112f, 82f); var k = i == 0 ? new Color(.2f, .78f, .35f) : c[i].Text.StartsWith("Watch") ? new Color(.62f, .3f, .95f) : c[i].Text.StartsWith("One") ? new Color(1f, .62f, .1f) : Blue; p.Fill(new Rect(r.x, r.y + 7f, r.width, r.height), new Color(k.r * .6f, k.g * .6f, k.b * .6f), 28f); p.Fill(r, k, 28f); Key(p, r.x + 18f, r.center.y - 23f, i + 1, 46f); p.Text(new Rect(r.x + 74f, r.y, r.width - 86f, r.height), c[i].Text, 25, Shade(1f), TextAnchor.MiddleLeft); y0 += 100f; }
            BackHome2(p, H - 66f);
        }
        static void Star(DashPaint p, Vector2 at, float r, Color c) { for (int pass = 0; pass < 2; pass++) { float s = pass == 0 ? r * 1.16f : r; var k = pass == 0 ? new Color(.06f, .05f, .16f) : c; for (int i = 0; i < 5; i++) { float a = -Mathf.PI / 2f + i * Mathf.PI * .4f; Vector2 D(float b, float d) => at + new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * d; p.Triangle(D(a, s), D(a - Mathf.PI / 5f, s * .45f), D(a + Mathf.PI / 5f, s * .45f), k); p.Triangle(at, D(a - Mathf.PI / 5f, s * .46f), D(a + Mathf.PI / 5f, s * .46f), k); } } }

        // Five seconds of somebody's business.
        void Advert(DashPaint p, HonkHorde g, List<Phone.Choice> c)
        {
            var ad = g.Ad; float h = Sum(ad[0]) % 100 / 100f; Color a = Color.HSVToRGB(h, .75f, .95f), b = Color.HSVToRGB(Mathf.Repeat(h + .45f, 1f), .8f, .9f); p.Fill(new Rect(0f, 0f, W, H), a); var mid = new Vector2(W / 2f, 520f); for (int i = 0; i < 12; i++) { float t = i * Mathf.PI / 6f + Time.unscaledTime * .3f; p.Triangle(mid, mid + new Vector2(Mathf.Cos(t), Mathf.Sin(t)) * 760f, mid + new Vector2(Mathf.Cos(t + .26f), Mathf.Sin(t + .26f)) * 760f, Shade(1f, .16f)); }
            float pop = Mathf.Sin(Time.unscaledTime * 6f) * 6f; Loud(p, new Rect(20f, 190f + pop, W - 40f, 190f), ad[0], ad[0].Length > 13 ? 60 : 76, Shade(1f)); Dot(p, mid, 132f, b); Dot(p, mid, 116f, Shade(1f)); p.Text(new Rect(mid.x - 116f, mid.y - 116f, 232f, 232f), ad[0].Substring(0, 1), 150, b, TextAnchor.MiddleCenter); p.Fill(new Rect(330f, 560f, 150f, 62f), Gold, 31f); p.Text(new Rect(330f, 560f, 150f, 62f), "WOW!!", 32, new Color(.7f, .1f, .1f), TextAnchor.MiddleCenter);
            Loud(p, new Rect(30f, 676f, W - 60f, 130f), ad[1], 38, Shade(1f)); p.Fill(new Rect(110f, 838f, W - 220f, 88f), new Color(.1f, .62f, .25f), 44f); p.Fill(new Rect(110f, 832f, W - 220f, 88f), new Color(.2f, .82f, .38f), 44f); p.Text(new Rect(110f, 832f, W - 220f, 88f), "GET IT NOW", 36, Shade(1f), TextAnchor.MiddleCenter); p.Text(new Rect(30f, 956f, W - 60f, 60f), ad[2], 19, Shade(1f, .85f), TextAnchor.UpperCenter, true);
            p.Fill(new Rect(24f, 66f, 46f, 30f), Shade(0f, .4f), 8f); p.Text(new Rect(24f, 66f, 46f, 30f), "Ad", 19, Shade(1f), TextAnchor.MiddleCenter); if (c.Count == 0) { Dot(p, new Vector2(W - 54f, 96f), 28f, Shade(0f, .5f)); p.Text(new Rect(W - 82f, 68f, 56f, 56f), Mathf.CeilToInt(g.AdLeft).ToString(), 28, Shade(1f), TextAnchor.MiddleCenter); }
            else { var x = new Vector2(W - 48f, 96f); Dot(p, x, 24f, Shade(0f, .5f)); p.Line(x + new Vector2(-8f, -8f), x + new Vector2(8f, 8f), 4f, Shade(1f)); p.Line(x + new Vector2(-8f, 8f), x + new Vector2(8f, -8f), 4f, Shade(1f)); Key(p, W - 122f, 77f, 1); }
        }
    }
}
