using System.Collections.Generic;
using SurviveI95.Sim;
using UnityEngine;

namespace SurviveI95.Game
{
    /// <summary>
    /// What the phone shows (M7e), painted twice from the same Phone: upright for the one in the hand, and as a page on the car's
    /// own screen, where words from people are never shown, only who wrote. The look is ours: the numbers you press are the little
    /// green tabs of exit signs.
    /// </summary>
    public class PhoneView
    {
        static readonly Color Paper = new Color(.05f, .06f, .08f), Card = new Color(.105f, .125f, .165f), Theirs = new Color(.19f, .23f, .3f), Mine = new Color(.02f, .38f, .22f), Sign = new Color(0f, .42f, .22f), Ink = new Color(.94f, .95f, .96f), Dim = new Color(.6f, .65f, .71f), Orange = new Color(1f, .42f, .12f), Amber = new Color(1f, .74f, .16f), Red = new Color(1f, .3f, .22f), Route = new Color(.24f, .56f, 1f);
        const int W = 540, H = 1080; const float Pad = 26f;

        readonly PlayerCar car; readonly PhoneLife life; DashPaint paint; float next; public readonly DashPage Page;
        /// <summary>The phone's own screen: on the one in the driver's hand, and drawn over the view.</summary>
        public Texture Screen => paint?.Texture;
        /// <summary>Draw it flat over the view as well as on the phone in the hand, until that one has been seen to be readable.</summary>
        public static bool Flat = true;
        Phone Sim => life.Sim; float Big => Sim.Rules.Gentle ? 1.18f : 1f;

        public PhoneView(PlayerCar owner, PhoneLife l) { car = owner; life = l; Page = new DashPage(this); }
        public void Dispose() { paint?.Dispose(); paint = null; }

        public void Update()
        {
            // Nobody sees it while it's on the mount; in the hand it's painted thirty times a second.
            if (life.Up <= 0f || Time.unscaledTime < next) return; next = Time.unscaledTime + .033f;
            if (paint == null) paint = new DashPaint("Phone", W, H);
            paint.Begin(Color.clear); paint.Fill(paint.Area, Paper, 54f); Draw(paint); paint.End();
        }

        /// <summary>Lights the screen of a phone made by Person.Thing: its second piece is the glass.</summary>
        public void Wear(GameObject phone)
        {
            if (Screen == null || phone == null || phone == worn && wornScreen == Screen) return; var parts = phone.GetComponentsInChildren<MeshRenderer>(true); if (parts.Length < 2) return;
            worn = phone; wornScreen = Screen; var m = new Material(Shader.Find("Universal Render Pipeline/Unlit")); m.SetTexture("_BaseMap", Screen); m.SetColor("_BaseColor", Color.white); parts[1].sharedMaterial = m;
        }
        GameObject worn; Texture wornScreen;

        // ---------------------------------------------------------------- the phone in the hand

        void Draw(DashPaint p)
        {
            int S(float s) => Mathf.RoundToInt(s * Big);
            p.Label(new Rect(Pad + 10f, 14f, 200f, 34f), car.Trip != null && car.Trip.Plan != null ? car.Trip.Now : "", 24, Dim); if (Sim.MessagesQuiet || Sim.CallsQuiet) p.Label(new Rect(W - 230f, 14f, 200f, 34f), "QUIET", 22, Amber, TextAnchor.MiddleRight);
            var c = Sim.Choices(); var body = new Rect(Pad, 62f, W - Pad * 2f, H - 90f);
            switch (Sim.On)
            {
                case Phone.Page.Home:
                    p.Text(new Rect(Pad, 120f, body.width, 120f), car.Trip != null && car.Trip.Plan != null ? car.Trip.Now : "", 92, Ink, TextAnchor.UpperCenter);
                    p.Text(new Rect(Pad, 240f, body.width, 40f), $"{Miles(car.Hud.MetersLeft() / 1609.34f)} TO {car.Hud.DestinationName}", 24, Dim, TextAnchor.UpperCenter, true); Rows(p, new Rect(Pad, 340f, body.width, 560f), c, S(40f), 96f); break;
                case Phone.Page.Map:
                    var map = new Rect(0f, 60f, W, 610f); Map(p, map, 1f);
                    var band = new Rect(0f, map.yMax, W, 74f); p.Fill(band, Card); p.Label(new Rect(Pad, band.y, 300f, band.height), Title(car.Hud.DestinationName), 30, Ink); p.Label(new Rect(W - 250f, band.y, 224f, band.height), Miles(car.Hud.MetersLeft() / 1609.34f) + (car.Trip != null && car.Trip.Plan != null && !car.Trip.Hold ? "   " + car.Trip.Eta : ""), 28, car.Trip != null && car.Trip.EtaLate > 0f ? Orange : Dim, TextAnchor.MiddleRight);
                    if (Sim.ToastUntil > Sim.Clock) Guide(p, new Rect(14f, 74f, W - 28f, 84f), Sim.Toast, 28); Rows(p, new Rect(Pad, band.yMax + 12f, body.width, H - band.yMax - 30f), c, S(30f), 76f); break;
                case Phone.Page.Messages: Head(p, "Messages", "", S(40f)); People(p, new Rect(Pad, 170f, body.width, 700f), Sim.Inbox, true); if (c.Count == 0) p.Text(new Rect(Pad, 420f, body.width, 60f), "Nobody has written yet", S(28f), Dim, TextAnchor.UpperCenter); Foot(p, "0  BACK"); break;
                case Phone.Page.Calls: Head(p, "Calls", "", S(40f)); People(p, new Rect(Pad, 170f, body.width, 700f), Sim.CallList, false); if (c.Count == 0) p.Text(new Rect(Pad, 420f, body.width, 60f), "Nobody to call", S(28f), Dim, TextAnchor.UpperCenter); Foot(p, "0  BACK"); break;
                case Phone.Page.Quiet: Head(p, "Quiet", "People notice.", S(40f)); Rows(p, new Rect(Pad, 220f, body.width, 300f), c, S(36f), 100f); Foot(p, "0  BACK"); break;
                case Phone.Page.Chat: Chat(p, c, S(29f)); break;
                case Phone.Page.Call: Call(p, c, S(34f)); break;
                case Phone.Page.Stuck: Head(p, "Going nowhere", Sim.Why, S(40f)); if (Halted(p)) Rows(p, new Rect(Pad, 200f, body.width, 560f), c, S(36f), 104f); Foot(p, "0  BACK"); break;
                case Phone.Page.Who: Head(p, "Text somebody", "They might be bored too", S(40f)); if (Halted(p)) People(p, new Rect(Pad, 200f, body.width, 700f), Sim.WhoList, true); Foot(p, "0  BACK"); break;
                case Phone.Page.Holdup: Holdup(p, c); break;
                case Phone.Page.Tailback: Game(p, c); break;
                case Phone.Page.Quiz: Quiz(p, c, S(32f)); break;
            }
        }

        void Head(DashPaint p, string title, string under, int size) { p.Label(new Rect(Pad, 66f, W - Pad * 2f, 56f), title, size, Ink); if (under != "") p.Label(new Rect(Pad, 120f, W - Pad * 2f, 34f), under, 23, Dim, TextAnchor.MiddleLeft, true); }
        void Foot(DashPaint p, string text) => p.Label(new Rect(Pad, H - 66f, W - Pad * 2f, 40f), text, 22, Dim, TextAnchor.MiddleCenter);

        /// <summary>A number to press, as the tab on an exit sign.</summary>
        static void Tab(DashPaint p, Rect r, int n, bool lit = false) { p.Fill(r, Color.white, r.height * .2f); p.Fill(new Rect(r.x + 3f, r.y + 3f, r.width - 6f, r.height - 6f), lit ? Orange : Sign, r.height * .16f); p.Text(r, n.ToString(), Mathf.RoundToInt(r.height * .66f), Color.white, TextAnchor.MiddleCenter); }

        bool Marked(int i) => life.HasButtons && UnityEngine.InputSystem.Gamepad.current != null && life.Cursor == i;

        void Rows(DashPaint p, Rect r, List<Phone.Choice> c, int size, float tall)
        {
            if (c.Count == 0) return; tall = Mathf.Min(tall, r.height / c.Count); float tab = Mathf.Min(tall * .6f, 52f);
            for (int i = 0; i < c.Count; i++)
            {
                var row = new Rect(r.x, r.y + i * tall, r.width, tall - 8f); p.Fill(row, Card, 14f); Tab(p, new Rect(row.x + 12f, row.center.y - tab / 2f, tab * 1.15f, tab), i + 1, Marked(i));
                p.Label(new Rect(row.x + tab * 1.15f + 30f, row.y, row.width - tab * 1.15f - 44f, row.height), c[i].Text, size, c[i].On ? Amber : Ink);
            }
        }

        void People(DashPaint p, Rect r, List<PhoneFriend> list, bool words)
        {
            for (int i = 0; i < list.Count; i++)
            {
                var f = list[i]; var row = new Rect(r.x, r.y + i * 142f, r.width, 130f); p.Fill(row, Card, 18f); Tab(p, new Rect(row.x + 14f, row.y + 16f, 52f, 46f), i + 1, Marked(i)); if (Sim.Rules.Faces && !f.Def.noCalls) Face(p, new Vector2(row.xMax - 34f, row.y + 38f), 18f, f.Feel);
                p.Label(new Rect(row.x + 84f, row.y + 12f, row.width - 150f, 52f), f.Def.name, 31, f.Unread > 0 || f.VoicemailNew ? Color.white : Dim);
                var last = f.Log.Count > 0 ? f.Log[f.Log.Count - 1] : null; string under = words ? last == null ? f.Def.who : last.Mine ? "You: " + last.Text : last.Read ? last.Text : last.Photo ? "Photo" : "New message" : f.VoicemailNew ? "Voicemail" : f.Def.who;
                p.Label(new Rect(row.x + 84f, row.y + 68f, row.width - 130f, 44f), under, 25, f.VoicemailNew ? Amber : Dim, TextAnchor.MiddleLeft, true); if (f.Unread > 0) { p.Fill(new Rect(row.xMax - 52f, row.y + 74f, 36f, 36f), Orange, 18f); p.Text(new Rect(row.xMax - 52f, row.y + 74f, 36f, 36f), f.Unread.ToString(), 23, Color.white, TextAnchor.MiddleCenter); }
            }
        }

        // A small face: how they feel about you, on the settings that say so.
        static void Face(DashPaint p, Vector2 at, float r, float feel)
        {
            var c = feel >= .3f ? new Color(.35f, .85f, .5f) : feel <= -.25f ? Red : Amber; p.Fill(new Rect(at.x - r, at.y - r, r * 2f, r * 2f), c, r); var ink = new Color(.05f, .06f, .08f);
            foreach (float s in new[] { -1f, 1f }) p.Fill(new Rect(at.x + s * r * .36f - r * .12f, at.y - r * .34f, r * .24f, r * .3f), ink, r * .12f);
            float bend = feel >= .3f ? .22f : feel <= -.25f ? -.22f : 0f; p.Line(at + new Vector2(-r * .42f, r * (.36f - bend)), at + new Vector2(0f, r * (.36f + bend)), r * .16f, ink); p.Line(at + new Vector2(0f, r * (.36f + bend)), at + new Vector2(r * .42f, r * (.36f - bend)), r * .16f, ink);
        }

        void Chat(DashPaint p, List<Phone.Choice> c, int size)
        {
            var f = Sim.Chat; if (f == null) return; float bottom = H - 40f;
            // What you can say, or what you're saying, at the bottom; the talk above it, the newest lowest.
            if (Sim.IsTyping)
            {
                string so = Sim.TypedSoFar; float h = Mathf.Max(80f, p.Height(so + "|", size, W - Pad * 2f - 40f) + 36f), y = bottom - h - 30f; p.Fill(new Rect(Pad, y, W - Pad * 2f, h), Card, 22f);
                p.Text(new Rect(Pad + 20f, y + 18f, W - Pad * 2f - 40f, h), so + (Mathf.Repeat(Time.unscaledTime, .8f) < .5f ? "|" : ""), size, Ink); p.Label(new Rect(Pad, bottom - 28f, W - Pad * 2f, 34f), $"{Sim.TypingLeft:0.0} s LEFT     0  STOP", 22, Amber, TextAnchor.MiddleCenter); bottom = y - 14f;
            }
            else
            {
                for (int i = c.Count - 1; i >= 0; i--)
                {
                    float h = Mathf.Max(70f, p.Height(c[i].Text, size, W - Pad * 2f - 190f) + 28f), y = bottom - h; var row = new Rect(Pad, y, W - Pad * 2f, h - 8f); p.Fill(row, Card, 16f); Tab(p, new Rect(row.x + 12f, row.center.y - 23f, 52f, 46f), i + 1, Marked(i));
                    p.Text(new Rect(row.x + 80f, row.y, row.width - 180f, row.height), c[i].Text, size, Ink, TextAnchor.MiddleLeft); if (c[i].Seconds > 0f) p.Label(new Rect(row.xMax - 96f, row.y, 82f, row.height), c[i].Seconds.ToString("0.0") + " s", 25, c[i].Seconds > 4f ? Orange : Dim, TextAnchor.MiddleRight); bottom = y;
                }
                bottom -= 12f;
            }
            const float top = 136f;
            for (int i = f.Log.Count - 1; i >= 0 && bottom > top; i--)
            {
                var e = f.Log[i]; string say = e.Photo ? e.Text : e.Text; float wide = Mathf.Min(W * .72f, p.Wide(say, size) + 44f), h = p.Height(say, size, wide - 40f) + 30f + (e.Photo ? 190f : 0f); if (e.Photo) wide = W * .72f; float y = bottom - h;
                var r = new Rect(e.Mine ? W - Pad - wide : Pad, y, wide, h); if (y < top - 60f) break; p.Fill(r, e.Mine ? e.BySam ? new Color(.3f, .28f, .12f) : Mine : Theirs, 24f);
                if (e.Photo) Photo(p, new Rect(r.x + 12f, r.y + 12f, r.width - 24f, 176f), e.Text); p.Text(new Rect(r.x + 20f, r.y + 14f + (e.Photo ? 184f : 0f), r.width - 40f, h), say, size, Ink); bottom = y - 12f;
            }
            p.Fill(new Rect(0f, 50f, W, top - 52f), Paper); p.Label(new Rect(Pad, 58f, W - 120f, 44f), f.Def.name, 33, Ink); p.Label(new Rect(Pad, 100f, W - 120f, 30f), f.Gone ? "Not answering you any more" : f.Def.who, 21, f.Gone ? Red : Dim, TextAnchor.MiddleLeft, true); if (Sim.Rules.Faces && !f.Def.noCalls) Face(p, new Vector2(W - 54f, 88f), 24f, f.Feel);
            p.Fill(new Rect(0f, top - 4f, W, 2f), Card);
        }

        // Nobody has taken these pictures yet: a soft two-tone square that differs from photo to photo.
        static void Photo(DashPaint p, Rect r, string of) { float h = Mathf.Abs(of.GetHashCode() % 1000) / 1000f; p.Fill(r, Color.HSVToRGB(h, .35f, .45f), 16f); p.Fill(new Rect(r.x, r.y + r.height * .62f, r.width, r.height * .38f), Color.HSVToRGB(h, .45f, .28f), 16f); p.Fill(new Rect(r.x + r.width * .62f, r.y + 22f, 52f, 52f), Color.HSVToRGB(Mathf.Repeat(h + .1f, 1f), .2f, .85f), 26f); }

        // ---------------------------------------------------------------- standing in traffic

        // Rolling again: whatever was on the screen waits.
        bool Halted(DashPaint p) { if (!Sim.Moving) return true; p.Text(new Rect(Pad, 430f, W - Pad * 2f, 60f), "You're moving", 46, Orange, TextAnchor.UpperCenter); p.Text(new Rect(Pad, 500f, W - Pad * 2f, 50f), "It'll be here at the next stop", 26, Dim, TextAnchor.UpperCenter, true); return false; }

        void Holdup(DashPaint p, List<Phone.Choice> c)
        {
            Head(p, "The holdup", "", 40); float tall = p.Height(Sim.Why, 34, W - Pad * 2f - 48f); p.Fill(new Rect(Pad, 140f, W - Pad * 2f, 190f), Card, 18f); float ty = 235f - (tall + 44f) / 2f; p.Text(new Rect(Pad + 24f, ty, W - Pad * 2f - 48f, 110f), Sim.Why, 34, Ink); p.Text(new Rect(Pad + 24f, ty + tall + 8f, W - Pad * 2f - 48f, 50f), Sim.Wait, 26, Amber);
            var map = new Rect(0f, 350f, W, 250f); Map(p, map, .8f); if (Sim.Bet != "") { p.Text(new Rect(Pad, 640f, W - Pad * 2f, 160f), Sim.Bet, 32, Ink, TextAnchor.UpperCenter); p.Text(new Rect(Pad, 800f, W - Pad * 2f, 90f), "Settled when traffic moves", 25, Dim, TextAnchor.UpperCenter, true); }
            else if (c.Count > 0) { p.Label(new Rect(Pad, 612f, W - Pad * 2f, 44f), "Moving again in...", 28, Dim); Rows(p, new Rect(Pad, 660f, W - Pad * 2f, 340f), c, 32, 84f); } else Halted(p);
            Foot(p, "0  BACK");
        }

        static readonly Color[] Paints = { new Color(.92f, .93f, .95f), new Color(.85f, .2f, .17f), new Color(.24f, .5f, .95f), new Color(.98f, .76f, .2f), new Color(.55f, .6f, .66f), new Color(.2f, .72f, .5f) };

        // Seen from above: a road with no lanes, the line of cars, the one waiting to join.
        void Game(DashPaint p, List<Phone.Choice> c)
        {
            var g = Sim.Game; if (g == null) return; const float cell = 38f; float left = (W - Tailback.W * cell) / 2f, top = 136f; var road = new Rect(left, top, Tailback.W * cell, Tailback.H * cell);
            p.Label(new Rect(Pad, 62f, 300f, 60f), "TAILBACK", 38, Ink); p.Label(new Rect(W - 330f, 62f, 304f, 34f), "IN LINE  " + g.Score, 28, Amber, TextAnchor.MiddleRight); p.Label(new Rect(W - 330f, 94f, 304f, 30f), "BEST  " + Mathf.Max(Sim.Records.tailback, g.Score), 22, Dim, TextAnchor.MiddleRight);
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
            if (!g.Over) { float half = (W - Pad * 2f - 14f) / 2f; for (int i = 0; i < 2 && i < c.Count; i++) { var r = new Rect(Pad + i * (half + 14f), under, half, 110f); p.Fill(r, Card, 16f); Tab(p, new Rect(r.x + 16f, r.center.y - 28f, 64f, 56f), i + 1); p.Label(new Rect(r.x + 98f, r.y, r.width - 100f, r.height), c[i].Text, 34, Ink); } Foot(p, Sim.Unread > 0 ? $"{Sim.Unread} NEW MESSAGE{(Sim.Unread == 1 ? "" : "S")}        0  BACK" : "OR LEFT AND RIGHT        0  BACK"); return; }
            // Over: the board, with your friends on it.
            var board = Sim.Board; var card = new Rect(left + 22f, top + 40f, road.width - 44f, 146f + Mathf.Min(board.Count, 5) * 52f); p.Fill(card, new Color(.03f, .04f, .06f, .94f), 18f); p.Text(new Rect(card.x, card.y + 18f, card.width, 60f), Sim.NewBest ? "YOUR BEST YET" : "PILE-UP", 40, Sim.NewBest ? Amber : Ink, TextAnchor.UpperCenter); p.Text(new Rect(card.x, card.y + 72f, card.width, 40f), g.Score + (g.Score == 1 ? " car joined you" : " joined you"), 26, Dim, TextAnchor.UpperCenter);
            for (int i = 0; i < board.Count && i < 5; i++) { var (name, score, you) = board[i]; float y = card.y + 128f + i * 52f; if (you) p.Fill(new Rect(card.x + 16f, y - 2f, card.width - 32f, 46f), Mine, 10f); p.Label(new Rect(card.x + 32f, y, 300f, 42f), name, 28, Ink); p.Label(new Rect(card.xMax - 150f, y, 118f, 42f), score.ToString(), 30, you ? Color.white : Dim, TextAnchor.MiddleRight); }
            Rows(p, new Rect(Pad, under, W - Pad * 2f, 200f), c, 34, 92f); Foot(p, "0  BACK");
        }

        void Quiz(DashPaint p, List<Phone.Choice> c, int size)
        {
            var q = Sim.Question; Head(p, "Road quiz", Sim.Records.quizAsked == 0 ? "Everybody around you has time too" : $"{Sim.Records.quizRight} right of {Sim.Records.quizAsked}" + (Sim.Streak > 1 ? $", {Sim.Streak} in a row" : ""), 40); Foot(p, "0  BACK"); if (q == null || !Halted(p)) return;
            float h = Mathf.Max(170f, p.Height(q.q, size + 4, W - Pad * 2f - 48f) + 50f); Guide(p, new Rect(Pad, 176f, W - Pad * 2f, h), q.q, size + 4); float y = 176f + h + 24f;
            if (Sim.Answered < 0) { Rows(p, new Rect(Pad, y, W - Pad * 2f, 400f), c, size, 106f); return; }
            bool right = Sim.Answered == 1; p.Text(new Rect(Pad, y, W - Pad * 2f, 60f), right ? "Right" : "No. " + q.a[0], size + 6, right ? new Color(.4f, .95f, .55f) : Orange, TextAnchor.UpperLeft); float top = y + p.Height(right ? "Right" : "No. " + q.a[0], size + 6, W - Pad * 2f) + 14f; p.Text(new Rect(Pad, top, W - Pad * 2f, 260f), q.fact, size - 2, Ink);
            Rows(p, new Rect(Pad, top + p.Height(q.fact, size - 2, W - Pad * 2f) + 30f, W - Pad * 2f, 100f), c, size, 96f);
        }

        void Call(DashPaint p, List<Phone.Choice> c, int size)
        {
            var f = Sim.CallWith; if (f == null) return; p.Fill(new Rect(W / 2f - 80f, 190f, 160f, 160f), Theirs, 80f); p.Text(new Rect(W / 2f - 80f, 190f, 160f, 160f), f.Def.unknown ? "?" : f.Def.name.Substring(0, 1), 86, Ink, TextAnchor.MiddleCenter);
            p.Text(new Rect(Pad, 380f, W - Pad * 2f, 60f), f.Def.name, 44, Ink, TextAnchor.UpperCenter); p.Text(new Rect(Pad, 446f, W - Pad * 2f, 40f), CallState(), 27, Dim, TextAnchor.UpperCenter, true); Rows(p, new Rect(Pad, 600f, W - Pad * 2f, 360f), c, size, 104f); Foot(p, "0  HANG UP");
        }
        string CallState() => Sim.Ringing ? "calling you" : Sim.Dialing ? "calling" : $"{(int)Sim.CallFor / 60}:{(int)Sim.CallFor % 60:00}";

        // ---------------------------------------------------------------- the map, on either screen

        /// <summary>The map's square picture cut to the space there is, with you, the way there and where it ends.</summary>
        void Map(DashPaint p, Rect r, float marks)
        {
            var map = car.Hud.Map; if (map == null) { p.Fill(r, Card); return; } bool wide = r.width > r.height; float half = Mathf.Max(r.width, r.height) / 2f, share = Mathf.Min(r.width, r.height) / (half * 2f);
            p.Picture(r, map.Texture, wide ? new Rect(0f, .5f - share / 2f, 1f, share) : new Rect(.5f - share / 2f, 0f, share, 1f)); Vector2 At(Vector2 m) => r.center + m * half;
            var to = car.Hud.DestinationExit; var dest = At(map.ToMap(to != null ? to.road.Center(Mathf.Min(Minimap.RampStop, to.road.Length)) : car.Path.Center(car.Hud.DestinationS))); float d = 13f * marks, edge = d + 8f;
            dest = new Vector2(Mathf.Clamp(dest.x, r.x + edge, r.xMax - edge), Mathf.Clamp(dest.y, r.y + edge, r.yMax - edge)); p.Fill(new Rect(dest.x - d - 3f, dest.y - d - 3f, d * 2f + 6f, d * 2f + 6f), Color.white, d + 3f); p.Fill(new Rect(dest.x - d, dest.y - d, d * 2f, d * 2f), Red, d);
            // In a wide space you sit a little below the middle of what's cut off, so keep the arrow inside it.
            var you = At(map.ToMap(car.transform.position)); you.y = Mathf.Min(you.y, r.yMax - 34f * marks); var fwd = car.transform.forward; float a = (Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg - map.Yaw) * Mathf.Deg2Rad; Vector2 T(float x, float y) => you + new Vector2(x * Mathf.Cos(a) - y * Mathf.Sin(a), x * Mathf.Sin(a) + y * Mathf.Cos(a)) * marks;
            p.Triangle(T(0f, -25f), T(-19f, 20f), T(0f, 9f), Paper); p.Triangle(T(0f, -25f), T(0f, 9f), T(19f, 20f), Paper); p.Triangle(T(0f, -19f), T(-14f, 15f), T(0f, 6f), Color.white); p.Triangle(T(0f, -19f), T(0f, 6f), T(14f, 15f), new Color(.8f, .87f, 1f));
        }

        /// <summary>A direction, or a word from the phone, as a guide sign.</summary>
        static void Guide(DashPaint p, Rect r, string text, int size) { p.Fill(r, Color.white, 14f); p.Fill(new Rect(r.x + 4f, r.y + 4f, r.width - 8f, r.height - 8f), Sign, 11f); p.Text(new Rect(r.x + 16f, r.y + 4f, r.width - 32f, r.height - 8f), text, size, Color.white, TextAnchor.MiddleCenter); }

        static string Miles(float mi) => mi < .19f ? Mathf.Max(100, Mathf.RoundToInt(mi * 52.8f) * 100) + " ft" : mi < 10f ? mi.ToString("0.0") + " mi" : Mathf.RoundToInt(mi) + " mi";
        static string Title(string s) => string.IsNullOrEmpty(s) ? "" : System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(s.ToLowerInvariant()).Replace("'S ", "'s ");

        // ---------------------------------------------------------------- the car's own screen

        /// <summary>The phone on the car's screen: the map, or what you're choosing. Never the words of a message.</summary>
        public class DashPage : IDashPage
        {
            readonly PhoneView v; public DashPage(PhoneView view) { v = view; }
            public int Priority => 10;
            public bool Wants => v.life.Sim != null && v.life.Sim.OnDash;
            public void Draw(DashPaint p, Rect r) => v.Dash(p, r);
        }

        void Dash(DashPaint p, Rect r)
        {
            var sim = Sim; var c = sim.Choices(); bool looking = sim.Eyes == Phone.Look.Dash, mine = looking || sim.Eyes == Phone.Look.Road; int size = Mathf.RoundToInt(Mathf.Min(r.width, r.height * 1.7f) / 13f * (sim.Rules.Gentle ? 1.12f : 1f)); float pad = size * .4f; bool upright = r.height > r.width;
            if (sim.InCall || sim.Ringing)
            {
                p.Fill(r, Paper); var f = sim.CallWith; p.Label(new Rect(r.x + pad, r.y + pad * .6f, r.width - pad * 2f, size * 1.3f), f.Def.name, size, Ink); p.Label(new Rect(r.x + pad, r.y + pad * .6f + size * 1.25f, r.width - pad * 2f, size), CallState(), Mathf.RoundToInt(size * .66f), Dim, TextAnchor.MiddleLeft, true);
                if (mine) List(p, new Rect(r.x + pad, r.y + size * 2.7f, r.width - pad * 2f, r.height - size * 2.9f), c, Mathf.RoundToInt(size * .78f), upright); return;
            }
            if (looking && sim.On != Phone.Page.Map) { p.Fill(r, Paper); List(p, new Rect(r.x + pad, r.y + pad, r.width - pad * 2f, r.height - pad * 2f), c, size, upright); if (c.Count == 0) p.Text(r, sim.On == Phone.Page.Messages ? "No messages" : "Nobody to call", size, Dim, TextAnchor.MiddleCenter); return; }
            float side = looking && !upright ? r.width * .5f : 0f, low = looking && upright ? r.height * .42f : 0f; var map = new Rect(r.x, r.y, r.width - side, r.height - low); Map(p, map, size / 30f);
            string far = Miles(car.Hud.MetersLeft() / 1609.34f), eta = car.Trip != null && car.Trip.Plan != null && !car.Trip.Hold ? car.Trip.Eta : ""; float w = p.Wide(far, size) + pad * 2f, w2 = eta == "" || looking && !upright ? 0f : p.Wide(eta, size) + pad * 1.4f; var tag = new Rect(map.x + pad * .5f, map.yMax - size * 1.55f, w + w2, size * 1.4f); p.Fill(tag, new Color(.03f, .04f, .05f, .85f), size * .3f); p.Label(new Rect(tag.x + pad, tag.y, w, tag.height), far, size, Ink); if (w2 > 0f) p.Label(new Rect(tag.x + w, tag.y, w2, tag.height), eta, size, car.Trip.EtaLate > 0f ? Orange : Dim);
            if (looking) List(p, upright ? new Rect(r.x + pad, map.yMax + pad * .5f, r.width - pad * 2f, low - pad) : new Rect(map.xMax + pad * .5f, r.y + pad * .5f, side - pad, r.height - pad), c, Mathf.RoundToInt(size * .62f), upright);
            else if (sim.ToastUntil > sim.Clock) Guide(p, new Rect(r.x + pad * .5f, r.y + pad * .5f, r.width - pad, size * 2.5f), sim.Toast, Mathf.RoundToInt(size * .86f));
            else if (c.Count > 0) Guide(p, new Rect(r.x + pad * .5f, r.y + pad * .5f, r.width - pad, size * 1.7f), "1 to " + c.Count + "  ·  say it", Mathf.RoundToInt(size * .8f));
            else if (sim.Unread > 0) { var dot = new Rect(r.xMax - size * 1.6f, r.y + pad * .5f, size * 1.3f, size * 1.3f); p.Fill(dot, Orange, dot.width / 2f); p.Text(dot, sim.Unread.ToString(), Mathf.RoundToInt(size * .86f), Color.white, TextAnchor.MiddleCenter); }
        }

        void List(DashPaint p, Rect r, List<Phone.Choice> c, int size, bool upright)
        {
            if (c.Count == 0) return; float tall = Mathf.Min(r.height / Mathf.Max(c.Count, 3), size * 2.4f), tab = Mathf.Min(tall * .72f, size * 1.25f);
            for (int i = 0; i < c.Count; i++) { var row = new Rect(r.x, r.y + i * tall, r.width, tall - 6f); p.Fill(row, Card, 10f); Tab(p, new Rect(row.x + 8f, row.center.y - tab / 2f, tab * 1.1f, tab), i + 1, Marked(i)); p.Label(new Rect(row.x + tab * 1.1f + 20f, row.y, row.width - tab * 1.1f - 26f, row.height), c[i].Text, size, c[i].On ? Amber : Ink); }
        }
    }
}
