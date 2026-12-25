using System.Collections.Generic;
using SurviveI95.Sim;
using UnityEngine;

namespace SurviveI95.Game
{
    /// <summary>
    /// What the phone shows (M7e), painted twice from the same Phone: upright for the one in the hand, laid out the way the phone
    /// in your own pocket is (apps in a dock, bubbles, a keyboard, banners; light by day and dark by night, every picture drawn
    /// here), and as a page on the car's own screen, where words from people are never shown, only who wrote. The number to press
    /// is on a little key. PhoneView.Pages.cs has the apps, PhoneView.Games.cs the games.
    /// </summary>
    public partial class PhoneView
    {
        static readonly Color Paper = new Color(.05f, .06f, .08f), Card = new Color(.105f, .125f, .165f), Sign = new Color(0f, .42f, .22f), Ink = new Color(.94f, .95f, .96f), Dim = new Color(.6f, .65f, .71f), Orange = new Color(1f, .42f, .12f), Amber = new Color(1f, .74f, .16f), Red = new Color(1f, .3f, .22f), Route = new Color(.24f, .56f, 1f);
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
            if (paint == null) { paint = new DashPaint("Phone", W, H) { Heavy = Resources.Load<Font>("Fonts/Inter-SemiBold"), Plain = Resources.Load<Font>("Fonts/Inter-Regular") }; }
            paint.Begin(Color.clear); Draw(paint); paint.End();
        }

        /// <summary>Lights the screen of a phone made by Person.Thing: its second piece is the glass.</summary>
        public void Wear(GameObject phone)
        {
            if (Screen == null || phone == null || phone == worn && wornScreen == Screen) return; var parts = phone.GetComponentsInChildren<MeshRenderer>(true); if (parts.Length < 2) return;
            worn = phone; wornScreen = Screen; var m = new Material(Shader.Find("Universal Render Pipeline/Unlit")); m.SetTexture("_BaseMap", Screen); m.SetColor("_BaseColor", Color.white); parts[1].sharedMaterial = m;
        }
        GameObject worn; Texture wornScreen;

        /// <summary>Lays the phone in the hand that holds it, its lit side to the eyes: the driver's, or the rider's.</summary>
        public void Lay(GameObject phone, Person who, Person.Hand h)
        {
            Wear(phone); phone.transform.localPosition = h.Wrist + h.Fingers * who.PalmLength * 1.12f + h.Palm * .029f - Vector3.Cross(h.Fingers, h.Palm) * .022f; phone.transform.localRotation = Quaternion.LookRotation(-h.Palm, -Vector3.Cross(h.Palm, h.Fingers));
        }
        /// <summary>The right hand holding it up in front of eyes that are here, in the person's own space.</summary>
        public static Person.Hand Grasp(Person who, Vector3 at) => who.Reach(at, new Vector3(-1f, .22f, .12f), new Vector3(-.12f, .42f, -.9f), Person.Grip.Phone, .012f, .9f);

        /// <summary>A number to press on the car's screen, as the tab on an exit sign.</summary>
        static void Tab(DashPaint p, Rect r, int n, bool lit = false) { p.Fill(r, Color.white, r.height * .2f); p.Fill(new Rect(r.x + 3f, r.y + 3f, r.width - 6f, r.height - 6f), lit ? Orange : Sign, r.height * .16f); p.Text(r, n.ToString(), Mathf.RoundToInt(r.height * .66f), Color.white, TextAnchor.MiddleCenter); }
        bool Marked(int i) => life.HasButtons && UnityEngine.InputSystem.Gamepad.current != null && life.Cursor == i;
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
