using System.Collections.Generic;
using SurviveI95.Sim;
using UnityEngine;

namespace SurviveI95.Game
{
    /// <summary>The apps on the phone in the hand (M7e): home screen, messages, calls, settings, map, and what there is to do in a jam.</summary>
    public partial class PhoneView
    {
        // Light by day, dark by night, like the one in your pocket.
        Color page, card, ink, dim, hair, grey, key, keyEdge; bool dark;
        static readonly Color Blue = new Color(.04f, .48f, 1f), Green = new Color(.2f, .78f, .35f), Stop = new Color(1f, .23f, .19f), Warm = new Color(1f, .58f, 0f);
        static Color Shade(float v, float a = 1f) => new Color(v, v, v, a);
        static Color Clear(Color c, float a) => new Color(c.r, c.g, c.b, a);

        void Light(bool night)
        {
            dark = night; page = night ? Shade(0f) : new Color(.95f, .95f, .97f); card = night ? new Color(.11f, .11f, .118f) : Shade(1f); ink = night ? Shade(1f) : Shade(.04f); dim = night ? new Color(.6f, .6f, .63f) : new Color(.45f, .45f, .48f);
            hair = night ? Shade(.2f) : new Color(.83f, .83f, .85f); grey = night ? new Color(.16f, .16f, .175f) : new Color(.9f, .9f, .92f); key = night ? new Color(.27f, .27f, .285f) : Shade(1f); keyEdge = night ? Shade(.42f) : new Color(.72f, .72f, .75f);
        }

        int Size(float s) => Mathf.RoundToInt(s * Big);
        string Now => car.Trip != null && car.Trip.Plan != null ? car.Trip.Now : "";
        bool Planned => car.Trip != null && car.Trip.Plan != null && !car.Trip.Hold;
        static string Name(PhoneFriend f) => f.Def.unknown ? f.Def.name : Title(f.Def.name);
        string Ago(float at) { float s = Sim.Clock - at; return s < 60f ? "now" : s < 3600f ? $"{(int)(s / 60f)} min" : "1 hr"; }

        void Draw(DashPaint p)
        {
            var on = Sim.On; bool games = on == Phone.Page.Tailback || on == Phone.Page.Horde; Light(Sim.Night || games || on == Phone.Page.Call); var c = Sim.Choices(); p.Fill(p.Area, page, 54f);
            switch (on)
            {
                case Phone.Page.Home: Home(p, c); break;
                case Phone.Page.Map: MapApp(p, c); break;
                case Phone.Page.Messages: Top(p, "Home", "Messages"); People(p, 168f, Sim.Inbox, true); if (c.Count == 0) Empty(p, "No messages"); break;
                case Phone.Page.Calls: Top(p, "Home", "Recents"); People(p, 168f, Sim.CallList, false); if (c.Count == 0) Empty(p, "No calls"); break;
                case Phone.Page.Quiet: Settings(p, c); break;
                case Phone.Page.Chat: Chat(p, c); break;
                case Phone.Page.Call: Call(p, c); break;
                case Phone.Page.Stuck: Bored(p, c); break;
                case Phone.Page.Who: Top(p, "Games", "New message"); if (Halted(p)) People(p, 168f, Sim.WhoList, true); break;
                case Phone.Page.Holdup: Holdup(p, c); break;
                case Phone.Page.Quiz: Quiz(p, c); break;
                case Phone.Page.Tailback: DrawTailback(p, c); break;
                case Phone.Page.Horde: DrawHorde(p, c); break;
            }
            Status(p, on == Phone.Page.Home || on == Phone.Page.Stuck || on == Phone.Page.Call || on == Phone.Page.Horde || on == Phone.Page.Map ? Shade(1f) : ink); News(p); Ring(p);
        }

        // ---------------------------------------------------------------- what's on every page

        // The time, the camera, the bars; and the line at the bottom.
        void Status(DashPaint p, Color c)
        {
            if (Sim.On == Phone.Page.Map) { p.Fill(new Rect(0f, 0f, W, 56f), Shade(0f, .4f)); }
            if (Sim.InCall && Sim.On != Phone.Page.Call) { p.Fill(new Rect(34f, 14f, 104f, 34f), Green, 17f); p.Text(new Rect(34f, 14f, 104f, 34f), CallState(), 20, Shade(1f), TextAnchor.MiddleCenter); }
            else p.Label(new Rect(46f, 14f, 140f, 34f), Now.Replace(" PM", "").Replace(" AM", ""), 24, c);
            p.Fill(new Rect(W / 2f - 62f, 14f, 124f, 34f), Shade(0f), 17f); p.Fill(new Rect(W / 2f + 32f, 22f, 18f, 18f), new Color(.07f, .08f, .13f), 9f); p.Fill(new Rect(W / 2f + 38f, 26f, 6f, 6f), new Color(.16f, .2f, .36f), 3f);
            if (Sim.MessagesQuiet || Sim.CallsQuiet) Moon(p, new Vector2(144f, 31f), 9f, c, Sim.On == Phone.Page.Home || Sim.On == Phone.Page.Stuck ? new Color(.2f, .28f, .5f) : page);
            float x = W - 142f; for (int i = 0; i < 4; i++) p.Fill(new Rect(x + i * 7f, 37f - i * 4f, 5f, 5f + i * 4f), i < 3 ? c : Clear(c, .35f), 1.5f); p.Label(new Rect(x + 34f, 14f, 30f, 34f), "5G", 18, c);
            p.Fill(new Rect(W - 76f, 21f, 36f, 19f), Clear(c, .4f), 6f); p.Fill(new Rect(W - 74f, 23f, 25f, 15f), c, 4f); p.Fill(new Rect(W - 38f, 27f, 3f, 7f), Clear(c, .4f), 1.5f);
            p.Fill(new Rect(W / 2f - 92f, H - 14f, 184f, 6f), Sim.On == Phone.Page.Map ? ink : c, 3f);
        }
        static void Moon(DashPaint p, Vector2 at, float r, Color c, Color behind) { p.Fill(new Rect(at.x - r, at.y - r, r * 2f, r * 2f), c, r); p.Fill(new Rect(at.x - r * .35f, at.y - r * 1.3f, r * 1.8f, r * 1.8f), behind, r); }

        // The glass has round corners: whatever was painted into them goes black. (Under the frame, but the hand's phone shows them.)
        void Ring(DashPaint p)
        {
            const float r = 54f; const int n = 7; for (int k = 0; k < 4; k++)
            {
                float cx = k % 2 == 0 ? 0f : W, cy = k < 2 ? 0f : H, sx = k % 2 == 0 ? 1f : -1f, sy = k < 2 ? 1f : -1f; Vector2 On(float a) => new Vector2(cx + sx * r * (1f - Mathf.Cos(a)), cy + sy * r * (1f - Mathf.Sin(a)));
                for (int i = 0; i < n; i++) p.Triangle(new Vector2(cx, cy), On(i * Mathf.PI / 2f / n), On((i + 1) * Mathf.PI / 2f / n), Shade(0f));
            }
        }

        // Someone writes while you're on another page.
        void News(DashPaint p)
        {
            var f = Sim.LastFrom; if (f == null || f.Unread == 0 || Sim.MessagesQuiet || Sim.On == Phone.Page.Messages || Sim.On == Phone.Page.Call || Sim.On == Phone.Page.Chat && Sim.Chat == f || Sim.On == Phone.Page.Horde && Sim.Horde != null && Sim.Horde.Now == HonkHorde.Stage.Ad) return; float t = Sim.Clock - f.LastAt; if (t > 5f) return; var e = f.Log[f.Log.Count - 1]; if (e.Mine) return;
            float y = 58f - 180f * (Mathf.Max(0f, 1f - t / .22f) + Mathf.Max(0f, (t - 4.75f) / .25f)); var r = new Rect(14f, y, W - 28f, 104f); p.Fill(new Rect(r.x - 1f, r.y + 2f, r.width + 2f, r.height + 2f), Shade(0f, .22f), 31f); p.Fill(r, dark ? new Color(.17f, .17f, .185f) : Shade(.98f), 30f);
            Avatar(p, new Vector2(r.x + 50f, r.center.y), 32f, f); p.Label(new Rect(r.x + 98f, r.y + 14f, r.width - 190f, 36f), Name(f), 24, ink); p.Label(new Rect(r.xMax - 80f, r.y + 14f, 60f, 36f), "now", 18, dim, TextAnchor.MiddleRight, true); p.Label(new Rect(r.x + 98f, r.y + 52f, r.width - 122f, 36f), e.Photo ? "Photo" : Plainly(e.Text, out _), 22, ink, TextAnchor.MiddleLeft, true);
        }

        /// <summary>A number to press, as a key; the one the gamepad is on is blue.</summary>
        void Key(DashPaint p, float x, float y, int n, float size = 38f)
        {
            bool lit = n > 0 && Marked(n - 1); var r = new Rect(x, y, size, size); p.Fill(new Rect(r.x, r.y + 2f, r.width, r.height), lit ? new Color(0f, .3f, .7f) : keyEdge, size * .27f); p.Fill(new Rect(r.x, r.y, r.width, r.height - 1f), lit ? Blue : keyEdge, size * .27f); p.Fill(new Rect(r.x + 1.5f, r.y + 1.5f, r.width - 3f, r.height - 4f), lit ? Blue : key, size * .24f);
            p.Text(new Rect(r.x, r.y - 1f, r.width, r.height), n.ToString(), Mathf.RoundToInt(size * .58f), lit ? Shade(1f) : ink, TextAnchor.MiddleCenter);
        }

        static void Chevron(DashPaint p, float x, float y, float s, Color c, float way = 1f) { p.Line(new Vector2(x - way * s * .5f, y - s), new Vector2(x + way * s * .5f, y), 3.4f, c); p.Line(new Vector2(x + way * s * .5f, y), new Vector2(x - way * s * .5f, y + s), 3.4f, c); }

        // The way back, and a big title.
        void Top(DashPaint p, string back, string title) { BackTo(p, back, 62f); p.Label(new Rect(28f, 104f, W - 56f, 56f), title, Size(42f), ink); }
        void BackTo(DashPaint p, string back, float y) { Chevron(p, 34f, y + 19f, 10f, Blue, -1f); p.Label(new Rect(48f, y, 150f, 38f), back, 24, Blue, TextAnchor.MiddleLeft, true); Key(p, 60f + p.Wide(back, 24, true), y + 3f, 0, 32f); }
        void Empty(DashPaint p, string text) => p.Text(new Rect(0f, 480f, W, 60f), text, Size(28f), dim, TextAnchor.UpperCenter, true);
        // Rolling again: whatever was on the screen waits.
        bool Halted(DashPaint p) { if (!Sim.Moving) return true; p.Fill(new Rect(46f, 420f, W - 92f, 150f), card, 32f); p.Text(new Rect(46f, 446f, W - 92f, 60f), "You're moving", 38, Warm, TextAnchor.UpperCenter); p.Text(new Rect(46f, 504f, W - 92f, 40f), "It'll be here at the next stop", 23, dim, TextAnchor.UpperCenter, true); return false; }

        static readonly Color[] Faces = { new Color(.98f, .45f, .4f), new Color(.98f, .66f, .25f), new Color(.35f, .76f, .5f), new Color(.3f, .68f, .9f), new Color(.52f, .52f, .92f), new Color(.86f, .47f, .8f), new Color(.45f, .6f, .66f) };
        static int Sum(string s) { int n = 0; foreach (char ch in s) n = (n * 131 + ch) % 10007; return n; }

        // The round picture: a letter, a stranger's outline, or two of them for a group.
        static void Avatar(DashPaint p, Vector2 at, float r, PhoneFriend f)
        {
            if (f.Def.noCalls && !f.Def.unknown) { Dot(p, at + new Vector2(-r * .28f, -r * .22f), r * .68f, Faces[1]); Dot(p, at + new Vector2(r * .34f, r * .3f), r * .62f, Faces[4]); return; }
            string n = f.Def.name; bool none = n.Length == 0 || !char.IsLetter(n[0]); var c = none ? new Color(.62f, .64f, .69f) : Faces[Sum(n) % Faces.Length]; Dot(p, at, r, c); if (!none) { p.Text(new Rect(at.x - r, at.y - r, r * 2f, r * 2f), n.Substring(0, 1), Mathf.RoundToInt(r * 1.02f), Shade(1f), TextAnchor.MiddleCenter); return; }
            Dot(p, at + new Vector2(0f, -r * .2f), r * .32f, Shade(1f)); p.Fill(new Rect(at.x - r * .52f, at.y + r * .22f, r * 1.04f, r * .46f), Shade(1f), r * .4f);
        }
        static void Dot(DashPaint p, Vector2 at, float r, Color c) => p.Fill(new Rect(at.x - r, at.y - r, r * 2f, r * 2f), c, r);

        // A small face: how they feel about you, on the settings that say so.
        static void Face(DashPaint p, Vector2 at, float r, float feel)
        {
            var c = feel >= .3f ? new Color(.35f, .85f, .5f) : feel <= -.25f ? Red : Amber; Dot(p, at, r, c); var mark = new Color(.05f, .06f, .08f);
            foreach (float s in new[] { -1f, 1f }) p.Fill(new Rect(at.x + s * r * .36f - r * .12f, at.y - r * .34f, r * .24f, r * .3f), mark, r * .12f);
            float bend = feel >= .3f ? .22f : feel <= -.25f ? -.22f : 0f; p.Line(at + new Vector2(-r * .42f, r * (.36f - bend)), at + new Vector2(0f, r * (.36f + bend)), r * .16f, mark); p.Line(at + new Vector2(0f, r * (.36f + bend)), at + new Vector2(r * .42f, r * (.36f - bend)), r * .16f, mark);
        }

        // ---------------------------------------------------------------- the home screen

        // An evening over the water, ours.
        static readonly Color[] Sky = { new Color(.13f, .2f, .44f), new Color(.36f, .3f, .58f), new Color(.86f, .42f, .5f), new Color(1f, .66f, .42f) };
        void Wall(DashPaint p, bool soft)
        {
            const int n = 45; float dusk = Sim.Night ? .5f : 1f; bool set = false; for (int i = 0; i < n; i++) { float t = i / (n - 1f) * 1.25f; if (t >= 1f && !set) { set = true; if (!soft) Dot(p, new Vector2(W * .5f, i * H / n - 26f), 74f, new Color(1f, .86f * (dusk + 1f) / 2f, .62f)); } Color c; if (t < 1f) { float u = t * 3f; int k = Mathf.Min(2, (int)u); u -= k; var a = Sky[k]; var b = Sky[k + 1]; c = new Color(a.r + (b.r - a.r) * u, a.g + (b.g - a.g) * u, a.b + (b.b - a.b) * u); } else c = new Color(.16f, .3f - (t - 1f) * .4f, .5f - (t - 1f) * .7f); p.Fill(new Rect(0f, i * H / n, W, H / n + 1f), new Color(c.r * dusk, c.g * dusk, c.b * dusk)); }
            if (soft) { p.Fill(new Rect(0f, 0f, W, H), Shade(0f, .28f)); return; }
            p.Fill(new Rect(0f, 864f, W, 3f), Shade(1f, .25f)); for (int i = 0; i < 5; i++) p.Fill(new Rect(W * .5f - 62f + i * 11f, 872f + i * 13f, 124f - i * 22f, 4f), new Color(1f, .8f, .6f, .5f), 2f);
        }

        void Home(DashPaint p, List<Phone.Choice> c)
        {
            Wall(p, false); bool late = Planned && car.Trip.EtaLate > 0f;
            // The way there, always on top.
            var w = new Rect(26f, 74f, W - 52f, 262f); p.Fill(w, card, 36f); var m = new Rect(w.x + 14f, w.y + 14f, w.width - 28f, 138f); Map(p, m, .7f); p.Label(new Rect(w.x + 26f, w.y + 162f, 300f, 40f), Title(car.Hud.DestinationName), 28, ink); p.Label(new Rect(w.x + 26f, w.y + 204f, 280f, 34f), Miles(car.Hud.MetersLeft() / 1609.34f) + " to go", 22, dim, TextAnchor.MiddleLeft, true);
            if (Planned) { p.Label(new Rect(w.xMax - 206f, w.y + 162f, 180f, 40f), car.Trip.Eta, 28, late ? Warm : ink, TextAnchor.MiddleRight); p.Label(new Rect(w.xMax - 206f, w.y + 204f, 180f, 34f), late ? $"{Mathf.CeilToInt(car.Trip.EtaLate)} min late" : "on time", 22, late ? Warm : Green, TextAnchor.MiddleRight, true); }
            Clock(p, new Rect(26f, 354f, 235f, 235f));
            // The folder that opens when nothing moves.
            var g = new Rect(279f, 354f, 235f, 235f); bool open = c.Count > 4; p.Fill(g, Shade(1f, open ? .3f : .16f), 36f); float s = 80f; for (int i = 0; i < 4; i++) { var at = new Rect(g.x + 26f + i % 2 * 103f, g.y + 26f + i / 2 * 103f, s, s); App(p, at, i == 0 ? "horde" : i == 1 ? "tailback" : i == 2 ? "quiz" : "holdup"); if (!open) p.Fill(at, new Color(.35f, .33f, .5f, .62f), s * .225f); }
            if (open) Key(p, g.x - 8f, g.y - 8f, 5, 42f); p.Text(new Rect(g.x, g.yMax + 6f, g.width, 30f), open ? "Kill time" : "When you're stopped", 20, Shade(1f), TextAnchor.UpperCenter, true); p.Text(new Rect(26f, 595f, 235f, 30f), "Clock", 20, Shade(1f), TextAnchor.UpperCenter, true);
            string[] apps = { "map", "messages", "phone", "settings" }, names = { "Map", "Messages", "Phone", "Settings" }; var d = new Rect(16f, H - 186f, W - 32f, 156f); p.Fill(d, Shade(1f, .3f), 46f);
            for (int i = 0; i < 4; i++) { var at = new Rect(d.x + 24f + i * 122.6f, d.y + 20f, 92f, 92f); App(p, at, apps[i]); p.Text(new Rect(at.x - 14f, at.yMax + 6f, 120f, 28f), names[i], 19, Shade(1f), TextAnchor.UpperCenter, true); Key(p, at.x - 10f, at.y - 10f, i + 1); int n = i == 1 ? Sim.Unread : i == 2 ? Mails : 0; if (n > 0) Count(p, new Vector2(at.xMax - 4f, at.y + 4f), n); }
        }
        int Mails { get { int n = 0; foreach (var f in Sim.Friends) if (f.VoicemailNew) n++; return n; } }
        static void Count(DashPaint p, Vector2 at, int n) { float w = n > 9 ? 44f : 34f; p.Fill(new Rect(at.x - w / 2f, at.y - 17f, w, 34f), Stop, 17f); p.Text(new Rect(at.x - w / 2f, at.y - 18f, w, 34f), n.ToString(), 21, Shade(1f), TextAnchor.MiddleCenter); }

        void Clock(DashPaint p, Rect r)
        {
            p.Fill(r, dark ? card : new Color(.1f, .1f, .115f), 36f); var c = r.center; Dot(p, c, 100f, dark ? Shade(.93f) : Shade(1f)); for (int i = 0; i < 12; i++) { float a = i * Mathf.PI / 6f; var d = new Vector2(Mathf.Sin(a), -Mathf.Cos(a)); p.Line(c + d * 84f, c + d * 93f, i % 3 == 0 ? 5f : 3f, Shade(.15f)); }
            var parts = Now.Split(':', ' '); if (parts.Length < 2 || !int.TryParse(parts[0], out int h) || !int.TryParse(parts[1], out int m)) return; float ma = m * Mathf.PI / 30f, ha = (h % 12 + m / 60f) * Mathf.PI / 6f; p.Line(c, c + new Vector2(Mathf.Sin(ha), -Mathf.Cos(ha)) * 50f, 9f, Shade(.08f)); p.Line(c, c + new Vector2(Mathf.Sin(ma), -Mathf.Cos(ma)) * 78f, 7f, Shade(.08f)); float sa = Sim.Clock * Mathf.PI / 30f; p.Line(c, c + new Vector2(Mathf.Sin(sa), -Mathf.Cos(sa)) * 82f, 3f, Warm); Dot(p, c, 7f, Warm);
        }

        /// <summary>An app's picture, drawn here: nobody else's.</summary>
        static void App(DashPaint p, Rect r, string what)
        {
            float s = r.width; Vector2 At(float x, float y) => new Vector2(r.x + x * s, r.y + y * s); Rect Box(float x, float y, float w, float h) => new Rect(r.x + x * s, r.y + y * s, w * s, h * s); void Bg(Color c) => p.Fill(r, c, s * .225f); var white = Shade(1f);
            switch (what)
            {
                case "map":
                    Bg(new Color(.85f, .93f, .82f)); p.Fill(Box(.56f, .05f, .39f, .42f), new Color(.62f, .83f, .97f), s * .16f); p.Line(At(.05f, .66f), At(.95f, .4f), s * .1f, white); p.Line(At(.2f, .97f), At(.34f, .03f), s * .13f, white); p.Line(At(.26f, .97f), At(.38f, .06f), s * .075f, Blue);
                    Dot(p, At(.7f, .46f), s * .15f, Stop); p.Triangle(At(.565f, .52f), At(.835f, .52f), At(.7f, .8f), Stop); Dot(p, At(.7f, .46f), s * .06f, white); break;
                case "messages": Bg(Green); p.Fill(Box(.15f, .19f, .7f, .54f), white, s * .27f); p.Triangle(At(.26f, .6f), At(.22f, .84f), At(.48f, .7f), white); break;
                case "phone": Bg(Green); Handset(p, r.center, s * .3f, white, 0f); break;
                case "settings": Bg(new Color(.56f, .57f, .6f)); for (int i = 0; i < 10; i++) { float a = i * Mathf.PI / 5f; var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a)); p.Line(r.center + d * (s * .2f), r.center + d * (s * .37f), s * .1f, white); } Dot(p, r.center, s * .29f, white); Dot(p, r.center, s * .13f, new Color(.56f, .57f, .6f)); break;
                case "holdup": Bg(new Color(1f, .62f, .1f)); p.Triangle(At(.5f, .12f), At(.1f, .82f), At(.9f, .82f), white); p.Fill(Box(.45f, .36f, .1f, .25f), new Color(.95f, .5f, 0f), s * .05f); Dot(p, At(.5f, .71f), s * .055f, new Color(.95f, .5f, 0f)); break;
                case "quiz": Bg(new Color(.45f, .3f, .85f)); p.Text(r, "?", Mathf.RoundToInt(s * .72f), white, TextAnchor.MiddleCenter); break;
                case "tailback": Bg(new Color(.2f, .22f, .26f)); var line = new[] { (.16f, .16f), (.41f, .16f), (.66f, .16f), (.66f, .41f), (.66f, .66f) }; for (int i = 0; i < line.Length; i++) p.Fill(Box(line[i].Item1, line[i].Item2, .2f, .2f), i == 0 ? Blue : Paints[i], s * .05f); p.Triangle(At(.26f, .56f), At(.14f, .84f), At(.38f, .84f), Orange); break;
                case "horde": Bg(new Color(.3f, .72f, 1f)); p.Triangle(At(.5f, .1f), At(.08f, .97f), At(.92f, .97f), new Color(.32f, .34f, .39f)); p.Fill(Box(.1f, .2f, .36f, .24f), new Color(.1f, .4f, 1f), s * .05f); p.Fill(Box(.54f, .2f, .36f, .24f), new Color(.95f, .2f, .2f), s * .05f); p.Text(Box(.1f, .19f, .36f, .24f), "x2", Mathf.RoundToInt(s * .2f), white, TextAnchor.MiddleCenter); p.Text(Box(.54f, .19f, .36f, .24f), "-9", Mathf.RoundToInt(s * .2f), white, TextAnchor.MiddleCenter); foreach (var (x, y) in new[] { (.42f, .56f), (.28f, .66f), (.56f, .68f), (.42f, .74f) }) Car(p, At(x + .08f, y + .1f), s * .2f, new Color(1f, .8f, .15f)); break;
            }
        }

        // A handset: an arc with two ends. Turn is in quarter circles.
        static void Handset(DashPaint p, Vector2 at, float r, Color c, float turn)
        {
            Vector2 On(float a, float d) { a += turn * Mathf.PI / 2f; return at + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d; } const float mid = 2.36f; var o = On(mid + Mathf.PI, r * .75f) - at; Vector2 P(float a, float d) => On(a, d) + o;
            for (int i = 0; i < 6; i++) { float a = mid - .62f + i * .2067f; p.Line(P(a, r * 1.62f), P(a + .23f, r * 1.62f), r * .4f, c); } foreach (float a in new[] { mid - .62f, mid + .62f }) { p.Line(P(a, r * 1.08f), P(a, r * 1.8f), r * .62f, c); Dot(p, P(a, r * 1.12f), r * .31f, c); }
        }

        // ---------------------------------------------------------------- lists

        void People(DashPaint p, float top, List<PhoneFriend> list, bool words)
        {
            float tall = Mathf.Min(142f, 116f * Big); for (int i = 0; i < list.Count; i++)
            {
                var f = list[i]; float y = top + i * tall; bool isNew = words ? f.Unread > 0 : f.VoicemailNew; if (isNew) Dot(p, new Vector2(15f, y + tall / 2f), 7f, Blue); Avatar(p, new Vector2(64f, y + tall / 2f), 34f, f);
                var last = f.Log.Count > 0 ? f.Log[f.Log.Count - 1] : null; string under = !words ? f.VoicemailNew ? "Voicemail" : f.Def.who : last == null ? f.Def.who : last.Photo ? "Photo" : last.Mine ? "You: " + last.Text : Plainly(last.Text, out _);
                p.Label(new Rect(112f, y + 14f, W - 112f - 118f, 36f), Name(f), Size(26f), !words && f.VoicemailNew ? Stop : ink); if (words && last != null) p.Label(new Rect(W - 116f, y + 14f, 92f, 34f), Ago(f.LastAt), 19, dim, TextAnchor.MiddleRight, true);
                p.Text(new Rect(112f, y + 50f, W - 112f - 84f, tall - 52f), Cut(p, under, Size(22f), W - 112f - 84f), Size(22f), dim, TextAnchor.UpperLeft, true); Key(p, W - 62f, y + 58f, i + 1); if (Sim.Rules.Faces && !f.Def.noCalls) Face(p, new Vector2(88f, y + tall / 2f + 26f), 13f, f.Feel); p.Fill(new Rect(112f, y + tall - 1f, W - 112f, 1.5f), hair);
            }
        }
        // Two lines and no more, with dots if there was more.
        static string Cut(DashPaint p, string s, int size, float width) { float two = p.Height("a\nb", size, width, true) + 1f; if (p.Height(s, size, width, true) <= two) return s; int n = s.Length; while (n > 4 && p.Height(s.Substring(0, n) + "…", size, width, true) > two) n -= 2; return s.Substring(0, n).TrimEnd() + "…"; }

        void Rows(DashPaint p, float top, List<Phone.Choice> c, int size, float tall)
        {
            if (c.Count == 0) return; for (int i = 0; i < c.Count; i++)
            {
                float h = Mathf.Max(tall, p.Height(c[i].Text, size, W - 150f, true) + 28f); p.Fill(new Rect(24f, top, W - 48f, h - 10f), card, 20f); Key(p, 40f, top + (h - 10f) / 2f - 20f, i + 1, 40f); p.Text(new Rect(98f, top, W - 150f, h - 10f), c[i].Text, size, c[i].On ? Warm : ink, TextAnchor.MiddleLeft, true); top += h;
            }
        }

        void Settings(DashPaint p, List<Phone.Choice> c)
        {
            Top(p, "Home", "Settings"); p.Fill(new Rect(24f, 184f, W - 48f, 184f), card, 24f); string[] names = { "Silence messages", "Silence calls" };
            for (int i = 0; i < 2 && i < c.Count; i++)
            {
                float y = 184f + i * 92f; Key(p, 42f, y + 26f, i + 1, 40f); App(p, new Rect(98f, y + 22f, 48f, 48f), i == 0 ? "messages" : "phone"); p.Label(new Rect(162f, y, 230f, 92f), names[i], Size(25f), ink, TextAnchor.MiddleLeft, true); bool on = c[i].On;
                p.Fill(new Rect(W - 118f, y + 26f, 74f, 42f), on ? Green : hair, 21f); Dot(p, new Vector2(on ? W - 65f : W - 97f, y + 47f), 18f, Shade(1f)); if (i == 0) p.Fill(new Rect(98f, y + 91f, W - 122f, 1.5f), hair);
            }
            p.Text(new Rect(44f, 384f, W - 88f, 80f), "Nothing buzzes and nothing rings. People notice when you don't answer.", 21, dim, TextAnchor.UpperLeft, true);
        }

        // ---------------------------------------------------------------- a conversation

        // The letters have no little pictures, so the two that people send are drawn.
        static string Plainly(string s, out string face) { face = ""; int i = s.IndexOf('\ud83d'); if (i < 0 || i + 1 >= s.Length) return s; face = s.Substring(i, 2); return s.Remove(i, 2).TrimEnd(); }
        static void Little(DashPaint p, Vector2 at, float r, string what) { if (what == "\ud83d\udc4d") { var c = new Color(1f, .8f, .25f); p.Fill(new Rect(at.x - r, at.y - r * .1f, r * .5f, r * 1.05f), new Color(.3f, .5f, .9f), r * .1f); p.Fill(new Rect(at.x - r * .42f, at.y - r * .15f, r * 1.35f, r * 1.1f), c, r * .3f); p.Line(at + new Vector2(-r * .1f, r * .1f), at + new Vector2(r * .15f, -r * .85f), r * .5f, c); } else Face(p, at, r, 1f); }

        void Chat(DashPaint p, List<Phone.Choice> c)
        {
            var f = Sim.Chat; if (f == null) return; page = card = dark ? Shade(0f) : Shade(1f); if (dark) card = new Color(.11f, .11f, .118f); p.Fill(p.Area, page, 54f); bool rolling = Sim.Moving; int size = Size(rolling ? 30f : 25f); var mine = f.Def.unknown ? Green : Blue; float bottom = Sim.IsTyping ? Typing(p, f, mine, size) : Answers(p, c, f, mine, size, rolling && Sim.HasAnswers);
            const float top = 176f; bottom -= 12f;
            // They're writing.
            if (Sim.WritingBack(f) && !Sim.HasAnswers) { var r = new Rect(24f, bottom - 50f, 88f, 50f); Bubble(p, r, grey, false); for (int i = 0; i < 3; i++) Dot(p, new Vector2(r.x + 24f + i * 20f, r.center.y), 6f, Clear(dim, .4f + .6f * Mathf.Max(0f, Mathf.Sin(Time.unscaledTime * 6f - i * .9f)))); bottom = r.y - 12f; }
            bool first = true, toldRead = false; PhoneEntry below = null;
            for (int i = f.Log.Count - 1; i >= 0 && bottom > top; i--)
            {
                var e = f.Log[i]; if (e.Mine && !toldRead) { toldRead = true; if (first) { bool seen = !f.Gone && Sim.Clock - e.At > 1.6f; p.Label(new Rect(W - 164f, bottom - 26f, 140f, 26f), e.BySam ? "Sent by " + Sim.PartnerName : seen ? "Read" : "Delivered", 18, dim, TextAnchor.MiddleRight, true); bottom -= 30f; } } first = false;
                string say = Plainly(e.Text, out var small); float wide = Mathf.Min(W * .74f, p.Wide(say, size, true) + 42f + (small != "" ? size * 1.5f : 0f)), h = p.Height(say, size, wide - 38f, true) + 24f; if (e.Photo) { wide = W * .7f; h = p.Height(say, size, wide - 38f, true) + 24f + 200f; } float y = bottom - h; if (y < top - 80f) break;
                var r = new Rect(e.Mine ? W - 24f - wide : 24f, y, wide, h); bool end = below == null || below.Mine != e.Mine; if (e.Photo) { Photo(p, new Rect(r.x, r.y, r.width, 192f), e.Text); r = new Rect(r.x, r.y + 200f, Mathf.Min(wide, p.Wide(say, size, true) + 42f), h - 200f); }
                Bubble(p, r, e.Mine ? e.BySam ? new Color(.55f, .4f, .8f) : mine : grey, e.Mine, end); p.Text(new Rect(r.x + 20f, r.y + 11f, r.width - 36f, r.height), say, size, e.Mine ? Shade(1f) : ink, TextAnchor.UpperLeft, true); if (small != "") Little(p, new Vector2(r.xMax - 20f - size * .55f, r.center.y), size * .5f, small); if (e.Liked) Heart(p, new Vector2(r.x - 2f, r.y - 2f));
                below = e; bottom = y - (i > 0 && f.Log[i - 1].Mine == e.Mine ? 5f : 16f) - (e.Liked ? 8f : 0f); if (i == 0 && bottom > top + 20f) p.Label(new Rect(0f, bottom - 30f, W, 28f), "Today " + Now, 18, dim, TextAnchor.MiddleCenter, true);
            }
            // Who it is, over whatever scrolled under.
            p.Fill(new Rect(0f, 0f, W, top - 6f), dark ? new Color(.075f, .075f, .08f) : new Color(.965f, .965f, .97f)); p.Fill(new Rect(0f, top - 7f, W, 1.5f), hair); Chevron(p, 32f, 98f, 12f, Blue, -1f); int others = Sim.Unread - f.Unread; if (others > 0) { p.Fill(new Rect(46f, 82f, others > 9 ? 42f : 32f, 32f), Blue, 16f); p.Text(new Rect(46f, 81f, others > 9 ? 42f : 32f, 32f), others.ToString(), 20, Shade(1f), TextAnchor.MiddleCenter); } Key(p, others > 0 ? 92f : 50f, 82f, 0, 32f);
            Avatar(p, new Vector2(W / 2f, 88f), 29f, f); if (Sim.Rules.Faces && !f.Def.noCalls) Face(p, new Vector2(W / 2f + 28f, 108f), 14f, f.Feel); p.Label(new Rect(60f, 119f, W - 120f, 26f), Name(f), 20, ink, TextAnchor.MiddleCenter); p.Label(new Rect(40f, 143f, W - 80f, 22f), f.Gone ? "Not answering you any more" : f.Def.who, 16, f.Gone ? Stop : dim, TextAnchor.MiddleCenter, true); if (!f.Def.noCalls) Handset(p, new Vector2(W - 46f, 98f), 13f, Blue, 0f);
        }

        static void Bubble(DashPaint p, Rect r, Color c, bool mine, bool tail = true)
        {
            p.Fill(r, c, 24f); if (!tail) return; float x = mine ? r.xMax : r.x, s = mine ? 1f : -1f; p.Triangle(new Vector2(x - s * 26f, r.yMax), new Vector2(x - s * 3f, r.yMax - 20f), new Vector2(x + s * 3f, r.yMax - 5f), c); p.Triangle(new Vector2(x - s * 26f, r.yMax), new Vector2(x + s * 3f, r.yMax - 5f), new Vector2(x + s * 9f, r.yMax), c);
        }
        void Heart(DashPaint p, Vector2 at) { Dot(p, at, 17f, page); Dot(p, at, 15f, grey); var c = new Color(1f, .35f, .55f); Dot(p, at + new Vector2(-3.6f, -2f), 4.6f, c); Dot(p, at + new Vector2(3.6f, -2f), 4.6f, c); p.Triangle(at + new Vector2(-7.8f, .4f), at + new Vector2(7.8f, .4f), at + new Vector2(0f, 9f), c); }
        // Nobody has taken these pictures yet: a soft two-tone square that differs from photo to photo.
        static void Photo(DashPaint p, Rect r, string of) { float h = Sum(of) % 1000 / 1000f; p.Fill(r, Color.HSVToRGB(h, .35f, .75f), 24f); p.Fill(new Rect(r.x, r.y + r.height * .62f, r.width, r.height * .38f), Color.HSVToRGB(h, .45f, .45f), 24f); Dot(p, new Vector2(r.x + r.width * .7f, r.y + 48f), 26f, Color.HSVToRGB(Mathf.Repeat(h + .1f, 1f), .2f, .95f)); }

        // What you can say, each with its key and how long your eyes would be down, over the empty line. Rolling, there's no empty
        // line and the answers are as big as still leaves room for what they're answers to: a glance has to be enough.
        float Answers(DashPaint p, List<Phone.Choice> c, PhoneFriend f, Color mine, int size, bool large)
        {
            float y = H - 92f; if (large) y = H - 30f; else { p.Fill(new Rect(20f, y, 44f, 44f), grey, 22f); p.Line(new Vector2(32f, y + 22f), new Vector2(52f, y + 22f), 3f, dim); p.Line(new Vector2(42f, y + 12f), new Vector2(42f, y + 32f), 3f, dim); p.Fill(new Rect(76f, y, W - 100f, 46f), hair, 23f); p.Fill(new Rect(77.5f, y + 1.5f, W - 103f, 43f), page, 22f); p.Label(new Rect(96f, y, 300f, 46f), f.Gone ? "Not delivered" : "Text message", 22, Clear(dim, .7f), TextAnchor.MiddleLeft, true); y -= 8f; }
            int s = size - 1; var tint = dark ? new Color(mine.r * .25f, mine.g * .25f, mine.b * .28f) : new Color(1f - (1f - mine.r) * .13f, 1f - (1f - mine.g) * .13f, 1f - (1f - mine.b) * .13f);
            float edge = large ? 10f : 20f, tab = large ? 48f : 36f, text = tab + (large ? 20f : 24f), least = large ? 74f : 54f; string Say(int i) => c[i].Text == "Call " + f.Def.name ? "Call " + Name(f) : c[i].Text; float Wide(int i) => W - edge * 2f - text - (c[i].Seconds > 0f ? large ? 86f : 76f : 16f); float Tall(int i) => Mathf.Max(least, p.Height(Say(i), s, Wide(i), true) + 20f);
            if (large) for (s = Size(38f); s > size; s -= 2) { float all = 0f; for (int i = 0; i < c.Count; i++) all += Tall(i) + 7f; if (all < 640f) break; }
            for (int i = c.Count - 1; i >= 0; i--)
            {
                float h = Tall(i); y -= h + 7f; var r = new Rect(edge, y, W - edge * 2f, h); p.Fill(r, tint, 22f); Key(p, r.x + 10f, r.center.y - tab / 2f, i + 1, tab); p.Text(new Rect(r.x + text, r.y, Wide(i), h), Say(i), s, ink, TextAnchor.MiddleLeft, true);
                if (c[i].Seconds > 0f) p.Label(new Rect(r.xMax - 74f, r.y, 60f, h), c[i].Seconds.ToString("0.0") + "s", large ? 24 : 20, c[i].Seconds > 4f ? Warm : dim, TextAnchor.MiddleRight, true); // how long it keeps your eyes down
            }
            return y;
        }

        static readonly string[] Letters = { "qwertyuiop", "asdfghjkl", "zxcvbnm" };
        // The keyboard is up, and the letters come only while you look.
        float Typing(DashPaint p, PhoneFriend f, Color mine, int size)
        {
            const float kw = 46f, kh = 52f, gap = 6.4f, row = 63f; float top = H - 40f - row * 4f; string so = Sim.TypedSoFar; p.Fill(new Rect(0f, top - 56f, W, H - top + 56f), dark ? new Color(.13f, .13f, .14f) : new Color(.82f, .835f, .86f)); p.Label(new Rect(28f, top - 52f, 250f, 44f), $"{Sim.TypingLeft:0.0}s to go", 23, Warm); Key(p, W - 170f, top - 48f, 0, 34f); p.Label(new Rect(W - 128f, top - 52f, 110f, 44f), "stop", 23, ink, TextAnchor.MiddleLeft, true);
            var cap = dark ? new Color(.42f, .42f, .435f) : Shade(1f); var fn = dark ? new Color(.27f, .27f, .285f) : new Color(.68f, .7f, .74f); var under = dark ? Shade(.05f) : new Color(.55f, .56f, .59f); char last = so.Length > 0 ? char.ToLowerInvariant(so[so.Length - 1]) : '\0'; Rect hot = default;
            void Cap(Rect r, string t, Color c, int s) { p.Fill(new Rect(r.x, r.y + 2f, r.width, r.height), under, 9f); p.Fill(r, c, 9f); p.Text(r, t, s, ink, TextAnchor.MiddleCenter, true); }
            for (int k = 0; k < 3; k++) { float wide = Letters[k].Length * (kw + gap) - gap, x = (W - wide) / 2f; foreach (char ch in Letters[k]) { var r = new Rect(x, top + k * row, kw, kh); Cap(r, ch.ToString(), cap, 28); if (ch == last) hot = r; x += kw + gap; } }
            Cap(new Rect(10f, top + row * 2f, 62f, kh), "", fn, 20); var up = new Vector2(41f, top + row * 2f + kh / 2f); p.Triangle(up + new Vector2(-13f, 2f), up + new Vector2(13f, 2f), up + new Vector2(0f, -13f), ink); p.Fill(new Rect(up.x - 6f, up.y + 2f, 12f, 10f), ink); Cap(new Rect(W - 72f, top + row * 2f, 62f, kh), "", fn, 20); var del = new Vector2(W - 41f, up.y); p.Line(del + new Vector2(-7f, -7f), del + new Vector2(7f, 7f), 3.4f, ink); p.Line(del + new Vector2(-7f, 7f), del + new Vector2(7f, -7f), 3.4f, ink);
            Cap(new Rect(10f, top + row * 3f, 116f, kh), "123", fn, 22); Cap(new Rect(134f, top + row * 3f, W - 268f, kh), "space", last == ' ' ? fn : cap, 22); Cap(new Rect(W - 126f, top + row * 3f, 116f, kh), "return", fn, 22);
            if (hot.width > 0f) { p.Fill(new Rect(hot.x - 9f, hot.y - 62f, hot.width + 18f, 70f), under, 14f); p.Fill(new Rect(hot.x - 8f, hot.y - 61f, hot.width + 16f, 68f), cap, 14f); p.Fill(new Rect(hot.x, hot.y - 4f, hot.width, hot.height + 2f), cap, 9f); p.Text(new Rect(hot.x - 8f, hot.y - 61f, hot.width + 16f, 62f), last.ToString(), 40, ink, TextAnchor.MiddleCenter, true); }
            string line = so + (Mathf.Repeat(Time.unscaledTime, .8f) < .5f ? "|" : ""); float h = Mathf.Max(50f, p.Height(so + "|", size, W - 150f, true) + 20f), y = top - 68f - h; p.Fill(new Rect(24f, y, W - 48f, h), hair, 24f); p.Fill(new Rect(25.5f, y + 1.5f, W - 51f, h - 3f), page, 23f); p.Text(new Rect(44f, y + 9f, W - 150f, h), line, size, ink, TextAnchor.UpperLeft, true);
            var go = new Vector2(W - 51f, y + h - 25f); Dot(p, go, 19f, mine); p.Line(go + new Vector2(0f, 10f), go + new Vector2(0f, -8f), 3.6f, Shade(1f)); p.Line(go + new Vector2(-7f, -2f), go + new Vector2(0f, -9f), 3.6f, Shade(1f)); p.Line(go + new Vector2(7f, -2f), go + new Vector2(0f, -9f), 3.6f, Shade(1f)); return y;
        }

        // ---------------------------------------------------------------- a call

        void Call(DashPaint p, List<Phone.Choice> c)
        {
            var f = Sim.CallWith; if (f == null) return; var tone = f.Def.unknown ? new Color(.35f, .38f, .45f) : Faces[Sum(f.Def.name) % Faces.Length]; for (int i = 0; i < 36; i++) { float k = .62f - .46f * i / 35f; p.Fill(new Rect(0f, i * 30f, W, 31f), new Color(tone.r * k, tone.g * k, tone.b * k)); }
            p.Text(new Rect(0f, 92f, W, 36f), Sim.Ringing ? "calling you" : CallState(), 24, Shade(1f, .75f), TextAnchor.UpperCenter, true); p.Text(new Rect(20f, 126f, W - 40f, 60f), Name(f), 44, Shade(1f), TextAnchor.UpperCenter); p.Text(new Rect(20f, 186f, W - 40f, 34f), f.Def.who, 22, Shade(1f, .7f), TextAnchor.UpperCenter, true); Avatar(p, new Vector2(W / 2f, 320f), 74f, f);
            void Round(float x, float y, Color col, string word, int n, float turn) { Dot(p, new Vector2(x, y), 50f, col); Handset(p, new Vector2(x, y), 22f, Shade(1f), turn); p.Text(new Rect(x - 90f, y + 58f, 180f, 32f), word, 22, Shade(1f), TextAnchor.UpperCenter, true); Key(p, x - 62f, y - 56f, n, 40f); }
            if (Sim.Ringing && c.Count == 2) { Round(136f, 900f, Stop, "Decline", 2, 1.5f); Round(W - 136f, 900f, Green, "Accept", 1, 0f); return; }
            int size = Size(27f); float y0 = 440f; for (int i = 0; i < c.Count; i++) { float h = Mathf.Max(80f, p.Height(c[i].Text, size, W - 150f, true) + 32f); var r = new Rect(24f, y0, W - 48f, h); p.Fill(r, Shade(1f, .17f), 24f); Key(p, r.x + 16f, r.center.y - 21f, i + 1, 42f); p.Text(new Rect(r.x + 76f, r.y, W - 150f, h), c[i].Text, size, Shade(1f), TextAnchor.MiddleLeft, true); y0 += h + 12f; }
            Round(W / 2f, 930f, Stop, "End", 0, 1.5f);
        }

        // ---------------------------------------------------------------- the map

        void MapApp(DashPaint p, List<Phone.Choice> c)
        {
            Map(p, new Rect(0f, 0f, W, 738f), 1f); bool late = Planned && car.Trip.EtaLate > 0f; if (Sim.ToastUntil > Sim.Clock) { var b = new Rect(14f, 64f, W - 28f, 96f); p.Fill(b, new Color(0f, .38f, .22f), 26f); var a = new Vector2(b.x + 46f, b.center.y); p.Line(a + new Vector2(0f, 24f), a + new Vector2(0f, -14f), 8f, Shade(1f)); p.Triangle(a + new Vector2(-16f, -8f), a + new Vector2(16f, -8f), a + new Vector2(0f, -28f), Shade(1f)); p.Text(new Rect(b.x + 88f, b.y, b.width - 104f, b.height), Sim.Toast, 25, Shade(1f), TextAnchor.MiddleLeft); }
            var s = new Rect(0f, 712f, W, H - 712f); p.Fill(new Rect(s.x, s.y, s.width, s.height + 60f), dark ? new Color(.11f, .11f, .118f) : new Color(.96f, .96f, .97f), 34f); p.Fill(new Rect(W / 2f - 28f, s.y + 10f, 56f, 6f), hair, 3f); p.Label(new Rect(28f, s.y + 24f, 300f, 42f), Title(car.Hud.DestinationName), 29, ink); BackHome(p, s.y + 28f);
            string[] big = { Planned ? car.Trip.Eta : "--", Miles(car.Hud.MetersLeft() / 1609.34f), !Planned ? "--" : late ? $"{Mathf.CeilToInt(car.Trip.EtaLate)} min" : "On time" }, small = { "arrival", "left", late ? "late" : Planned ? "for " + Sim.DueAt : "" }; for (int i = 0; i < 3; i++) { float x = 28f + i * 164f; p.Label(new Rect(x, s.y + 74f, 160f, 34f), big[i], 25, i == 2 && Planned ? late ? Warm : Green : ink); p.Label(new Rect(x, s.y + 106f, 160f, 26f), small[i], 19, dim, TextAnchor.MiddleLeft, true); }
            for (int i = 0; i < c.Count && i < 4; i++) { var r = new Rect(22f + i % 2 * 252f, s.y + 146f + i / 2 * 92f, 244f, 84f); p.Fill(r, dark ? new Color(.19f, .19f, .2f) : Shade(1f), 20f); Key(p, r.x + 12f, r.center.y - 19f, i + 1); p.Text(new Rect(r.x + 62f, r.y, r.width - 70f, r.height), c[i].Text, 21, ink, TextAnchor.MiddleLeft, true); }
        }
        void BackHome(DashPaint p, float y) { p.Label(new Rect(W - 150f, y, 76f, 34f), "Home", 22, Blue, TextAnchor.MiddleRight, true); Key(p, W - 60f, y, 0, 34f); }

        // ---------------------------------------------------------------- standing in traffic

        // The folder, open: why nothing moves, and what there is to do about it.
        void Bored(DashPaint p, List<Phone.Choice> c)
        {
            Wall(p, true); p.Text(new Rect(0f, 74f, W, 60f), "Going nowhere", 42, Shade(1f), TextAnchor.UpperCenter); var w = new Rect(26f, 146f, W - 52f, 150f); p.Fill(w, card, 32f); App(p, new Rect(w.x + 22f, w.y + 38f, 74f, 74f), "holdup"); p.Text(new Rect(w.x + 116f, w.y + 18f, w.width - 136f, 76f), Sim.Why, 24, ink, TextAnchor.MiddleLeft); p.Label(new Rect(w.x + 116f, w.y + 100f, w.width - 130f, 32f), Sim.Wait, 20, Warm, TextAnchor.MiddleLeft, true);
            if (!Halted(p)) return; var box = new Rect(26f, 326f, W - 52f, 500f); p.Fill(box, Shade(1f, .2f), 48f); for (int i = 0; i < c.Count; i++) { bool two = c.Count == 5 && i > 2; float x = two ? box.x + 98f + (i - 3) * 162f : box.x + 24f + i % 3 * 154f; var r = new Rect(x, box.y + 44f + i / 3 * 226f, 130f, 130f); App(p, r, Picture(c[i].Text)); Key(p, r.x - 12f, r.y - 12f, i + 1, 42f); p.Text(new Rect(r.x - 14f, r.yMax + 8f, r.width + 28f, 60f), c[i].Text, 20, Shade(1f), TextAnchor.UpperCenter, true); }
            Key(p, W / 2f - 82f, 772f, 0, 36f); p.Label(new Rect(W / 2f - 36f, 770f, 180f, 38f), "home screen", 21, Shade(1f), TextAnchor.MiddleLeft, true);
        }
        static string Picture(string t) => t.StartsWith("Text") ? "messages" : t.StartsWith("Honk") ? "horde" : t.StartsWith("Tail") ? "tailback" : t.StartsWith("Road") ? "quiz" : "holdup";

        void Holdup(DashPaint p, List<Phone.Choice> c)
        {
            Top(p, "Games", "The holdup"); var w = new Rect(24f, 176f, W - 48f, 420f); p.Fill(w, card, 28f); Map(p, new Rect(w.x + 14f, w.y + 14f, w.width - 28f, 240f), .8f); p.Text(new Rect(w.x + 26f, w.y + 268f, w.width - 52f, 90f), Sim.Why, 27, ink, TextAnchor.MiddleLeft); p.Label(new Rect(w.x + 26f, w.y + 364f, w.width - 52f, 36f), Sim.Wait, 23, Warm, TextAnchor.MiddleLeft, true);
            if (Sim.Bet != "") { p.Text(new Rect(40f, 640f, W - 80f, 160f), Sim.Bet, 30, ink, TextAnchor.UpperCenter); p.Text(new Rect(40f, 800f, W - 80f, 60f), "Settled when traffic moves", 22, dim, TextAnchor.UpperCenter, true); } else if (c.Count > 0) { p.Label(new Rect(32f, 612f, 400f, 40f), "Moving again in...", 24, dim, TextAnchor.MiddleLeft, true); Rows(p, 658f, c, 26, 88f); } else Halted(p);
        }

        void Quiz(DashPaint p, List<Phone.Choice> c)
        {
            var q = Sim.Question; int size = Size(27f); Top(p, "Games", "Road quiz"); p.Label(new Rect(W - 290f, 62f, 266f, 38f), Sim.Records.quizAsked == 0 ? "" : $"{Sim.Records.quizRight} of {Sim.Records.quizAsked}" + (Sim.Streak > 1 ? $", {Sim.Streak} in a row" : ""), 22, dim, TextAnchor.MiddleRight, true); if (q == null || !Halted(p)) return;
            float h = Mathf.Max(170f, p.Height(q.q, size + 4, W - 104f) + 56f); Guide(p, new Rect(24f, 178f, W - 48f, h), q.q, size + 4); float y = 178f + h + 26f; if (Sim.Answered < 0) { Rows(p, y, c, size, 96f); return; }
            bool right = Sim.Answered == 1; string say = right ? "Right!" : "No. " + q.a[0]; p.Text(new Rect(32f, y, W - 64f, 90f), say, size + 6, right ? Green : Stop, TextAnchor.UpperLeft); y += p.Height(say, size + 6, W - 64f) + 12f; p.Text(new Rect(32f, y, W - 64f, 300f), q.fact, size - 1, ink, TextAnchor.UpperLeft, true); Rows(p, y + p.Height(q.fact, size - 1, W - 64f, true) + 28f, c, size, 92f);
        }
    }
}
