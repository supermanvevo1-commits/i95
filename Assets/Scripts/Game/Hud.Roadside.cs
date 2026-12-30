using UnityEngine;

namespace SurviveI95.Game
{
    /// <summary>The dash's warning lights, and the car's troubles: what you can do on the shoulder, the wait, and the garage's bill (9.5).</summary>
    public partial class Hud
    {
        static readonly Color WarnRed = new Color(1f, .25f, .18f), WarnAmber = new Color(1f, .68f, .12f);
        void DrawRoadside()
        {
            var r0 = car.Trouble; if (r0 == null || r0.Care == null) return; float s = scale;
            // Lit words under the strip, blinking when they first come on.
            if (r0.Lights.Count > 0 && r0.Now == Roadside.Stage.None) { float wide = 0f; foreach (var l in r0.Lights) wide += (l.text.Length * 11f + 34f) * s; float x = Screen.width * .5f - wide * .5f, y = 62f * s; foreach (var (text, red) in r0.Lights) { float w = (text.Length * 11f + 26f) * s; var c = red ? WarnRed : WarnAmber; float k = red ? .75f + .25f * Mathf.Sin(Time.time * 7f) : 1f; Panel(new Rect(x, y, w, 28f * s), new Color(c.r * .22f, c.g * .22f, c.b * .22f, .85f), 7f * s); Text(new Rect(x, y, w, 28f * s), text, tiny, new Color(c.r, c.g, c.b, k), false); x += w + 8f * s; } }
            var left = new GUIStyle(small) { alignment = TextAnchor.MiddleLeft }; var right = new GUIStyle(small) { alignment = TextAnchor.MiddleRight };
            if (r0.Now == Roadside.Stage.Choose)
            {
                float w = 760f * s, h = (62f + r0.Options.Count * 38f + 30f) * s; var r = new Rect((Screen.width - w) * .5f, Screen.height - h - 150f * s, w, h); Panel(r, new Color(.05f, .06f, .07f, .88f), 12f * s); Text(new Rect(r.x, r.y + 12f * s, w, 28f * s), Spaced(r0.Title), small, Accent, false); float y = r.y + 50f * s;
                for (int i = 0; i < r0.Options.Count; i++) { var o = r0.Options[i]; Text(new Rect(r.x + 22f * s, y, 30f * s, 32f * s), (i + 1).ToString(), left, LimitAmber, false); Text(new Rect(r.x + 54f * s, y, w, 32f * s), o.What + "  ·  " + o.Detail, left, o.Off ? Dim : Ink, false); Text(new Rect(r.x + 22f * s, y, w - 44f * s, 32f * s), o.Price, right, CruiseGreen, false); y += 38f * s; }
                Text(new Rect(r.x, y, w, 24f * s), "You have $" + car.Trip.Money.ToString("0") + "  ·  " + car.Trip.Now, tiny, Dim, false);
            }
            else if (r0.Now == Roadside.Stage.Waiting)
            {
                var keep = GUI.color; GUI.color = new Color(0f, 0f, 0f, .45f); GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), white); GUI.color = keep; Text(new Rect(0f, Screen.height * .40f, Screen.width, 70f * s), car.Trip.Now, big, Ink); Text(new Rect(0f, Screen.height * .40f + 78f * s, Screen.width, 34f * s), r0.Waiting, label, Dim); float w = 420f * s; Panel(new Rect((Screen.width - w) * .5f, Screen.height * .40f + 126f * s, w, 6f * s), new Color(1f, 1f, 1f, .18f), 3f * s); Panel(new Rect((Screen.width - w) * .5f, Screen.height * .40f + 126f * s, Mathf.Max(6f * s, w * r0.WaitShare), 6f * s), Accent, 3f * s);
            }
            else if (r0.Now == Roadside.Stage.Garage)
            {
                var keep = GUI.color; GUI.color = new Color(.03f, .035f, .04f, .94f); GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), white); GUI.color = keep; float w = 720f * s, h = (210f + r0.Jobs.Count * 44f) * s; var r = new Rect((Screen.width - w) * .5f, (Screen.height - h) * .5f, w, h); Panel(r, new Color(.93f, .91f, .85f, 1f), 6f * s); var dark = new Color(.12f, .12f, .14f); var faint = new Color(.42f, .41f, .38f); var stamp = new Color(.70f, .10f, .10f);
                Text(new Rect(r.x + 32f * s, r.y + 22f * s, w, 36f * s), (r0.Shop != null ? r0.Shop.Row.name : "") + " GARAGE", new GUIStyle(label) { alignment = TextAnchor.MiddleLeft }, dark, false); Text(new Rect(r.x + 32f * s, r.y + 56f * s, w, 24f * s), "WORK ORDER   ·   " + car.Trip.Now + "   ·   " + car.Sim.Car.name.ToUpper(), new GUIStyle(tiny) { alignment = TextAnchor.MiddleLeft }, faint, false); float y = r.y + 98f * s;
                for (int i = 0; i < r0.Jobs.Count; i++) { var j = r0.Jobs[i]; Text(new Rect(r.x + 32f * s, y, 40f * s, 36f * s), j.Must ? "■" : (i + 1).ToString(), left, j.Must ? dark : stamp, false); Text(new Rect(r.x + 72f * s, y, w, 36f * s), j.What + (j.Must ? "" : j.On ? "" : "   (skip)"), left, j.On ? dark : faint, false); Text(new Rect(r.x + 32f * s, y, w - 64f * s, 36f * s), "$" + j.Price.ToString("0"), right, j.On ? dark : faint, false); var k2 = GUI.color; GUI.color = new Color(0f, 0f, 0f, .12f); GUI.DrawTexture(new Rect(r.x + 32f * s, y + 40f * s, w - 64f * s, 1f * s), white); GUI.color = k2; y += 44f * s; }
                Text(new Rect(r.x + 32f * s, y + 8f * s, w, 40f * s), "TOTAL", left, dark, false); Text(new Rect(r.x + 32f * s, y + 8f * s, w - 64f * s, 40f * s), "$" + r0.Bill.ToString("0"), new GUIStyle(label) { alignment = TextAnchor.MiddleRight }, stamp, false); bool can = car.Trip.Money >= r0.Bill; Text(new Rect(r.x, r.yMax - 46f * s, w, 30f * s), can ? "ENTER  pays it.  You have $" + car.Trip.Money.ToString("0") + (HasExtras(r0) ? "   ·   numbers add or skip the rest" : "") : "You have $" + car.Trip.Money.ToString("0") + ".   ENTER  asks somebody for the rest", tiny, faint, false);
            }
        }
        static bool HasExtras(Roadside r) => r.Jobs.Exists(j => !j.Must);
    }
}
