using SurviveI95.Sim;
using UnityEngine;

namespace SurviveI95.Game
{
    /// <summary>
    /// The radio on screen (M7d.1): the wheel of stations while N is held, a card with the station's picture for a few seconds after a
    /// change; and what the hosts say about the road, as text, apart from the trip's own subtitles.
    /// </summary>
    public partial class Hud
    {
        float radioCard, captionShown; string captionText = "", captionWho = ""; Color captionColor;

        /// <summary>The dashboard's screen is there to be read: the HUD doesn't repeat it.</summary>
        bool RadioOnDash => car.Cockpit && car.Dash != null && car.Dash.Has && !car.Dash.Broken;

        void DrawRadio()
        {
            var radio = car.Radio; if (radio == null || radio.Sim == null || car.InMenu) return; float s = scale;
            Wheel(radio, s); Knobs(radio, s);
            // The card: whenever the station changes, and for the volume and the switch when there is no dashboard to read them on.
            bool show = !radio.ListOpen && (Time.unscaledTime - radio.TunedAt < 3.5f || !RadioOnDash && Time.unscaledTime - radio.ChangedAt < 3f); radioCard = Mathf.MoveTowards(radioCard, show ? 1f : 0f, Time.unscaledDeltaTime / .22f);
            if (radioCard > .01f)
            {
                // It slides in from the edge above the map, across from the speedometer.
                float k = Mathf.SmoothStep(0f, 1f, radioCard), w = 400f * s, h = 104f * s; bool right = Corner == 1 || Corner == 3; float edge = 34f * s; float x = right ? Screen.width - (edge + w) * k : edge * k - w * (1f - k); var r = new Rect(x, Screen.height * .42f, w, h); Panel(r, new Color(.04f, .05f, .06f, .86f * k), 14f * s);
                if (!radio.On) Text(r, "RADIO OFF", label, new Color(Dim.r, Dim.g, Dim.b, k));
                else
                {
                    var on = radio.Show(radio.Station); float art = 84f * s; Badge(on, new Vector2(r.x + 10f * s + art * .5f, r.center.y), art, k); float tx = r.x + 22f * s + art, tw = r.xMax - tx - 14f * s;
                    var dial = Left(label, 20, s); float dw = dial.CalcSize(new GUIContent(on.Dial)).x; Text(new Rect(r.xMax - 14f * s - dw, r.y + 10f * s, dw + 2f, 30f * s), on.Dial, dial, new Color(1f, 1f, 1f, .7f * k), false); Clip(new Rect(tx, r.y + 9f * s, tw - dw - 8f * s, 32f * s), on.Name, Left(label, 26, s), Lifted(on.Color, k));
                    Clip(new Rect(tx, r.y + 41f * s, tw, 26f * s), on.Title, Left(tiny, 20, s), new Color(1f, 1f, 1f, k)); Clip(new Rect(tx, r.y + 65f * s, tw, 22f * s), on.Under, Left(tiny, 16, s), new Color(.78f, .8f, .83f, k));
                    float v = radio.Volume; Fill(new Rect(tx, r.yMax - 10f * s, tw, 2.5f * s), new Color(1f, 1f, 1f, .16f * k)); Fill(new Rect(tx, r.yMax - 10f * s, tw * v, 2.5f * s), new Color(1f, 1f, 1f, .85f * k));
                }
            }

            // What Hal says about the road. It stays a moment after the voice stops, so a glance is enough.
            var line = radio.Caption; if (line != null) { captionText = line.Text; captionWho = line.Who; captionColor = radio.Show(radio.Station).Color; captionShown = Mathf.MoveTowards(captionShown, 1f, Time.unscaledDeltaTime / .15f); } else captionShown = Mathf.MoveTowards(captionShown, 0f, Time.unscaledDeltaTime / .5f);
            if (captionShown > .01f && captionText != "" && (car.Trip == null || !car.Trip.Arrived))
            {
                float k = captionShown; var (from, to) = PhoneUp ? Beside : (0f, (float)Screen.width); float w = Mathf.Min(Mathf.Min(760f * s, Screen.width * .5f), to - from); var st = new GUIStyle(label) { wordWrap = true, fontSize = Mathf.RoundToInt(23 * s), alignment = TextAnchor.UpperLeft }; var who = Left(small, 17, s); string name = captionWho + (radio.Caption == null || radio.Caption.News ? "  ·  TRAFFIC" : ""); float th = st.CalcHeight(new GUIContent(captionText), w - 40f * s), h = th + 42f * s;
                var r = new Rect(from + (to - from - w) * .5f, Screen.height - (136f + SayRise) * s - lineRise - h, w, h); Panel(r, new Color(.04f, .05f, .06f, .78f * k), 10f * s); Panel(new Rect(r.x, r.y + 8f * s, 5f * s, h - 16f * s), new Color(captionColor.r, captionColor.g, captionColor.b, k), 2.5f * s);
                Text(new Rect(r.x + 20f * s, r.y + 7f * s, w - 40f * s, 22f * s), name, who, Lifted(captionColor, k), false); Text(new Rect(r.x + 20f * s, r.y + 31f * s, w - 40f * s, th), captionText, st, new Color(Ink.r, Ink.g, Ink.b, k), false);
            }
        }

        float knobShown;
        /// <summary>What the mouse wheel does while the driver looks at the radio, and the air conditioning; the second also for a moment after it changes.</summary>
        void Knobs(CarRadio radio, float s)
        {
            var air = car.Climate; bool at = (car.AtKnob || car.AtFan) && !radio.ListOpen, aired = air != null && air.Has && Time.unscaledTime - air.ChangedAt < 2.5f; if (Event.current.type == EventType.Repaint) knobShown = Mathf.MoveTowards(knobShown, at || aired && !radio.ListOpen ? 1f : 0f, Time.unscaledDeltaTime / .15f); if (knobShown <= .01f) return;
            float k = Mathf.SmoothStep(0f, 1f, knobShown), w = 420f * s, h = 92f * s; var r = new Rect(Screen.width * .5f - w * .5f, Screen.height * .68f, w, h); Panel(r, new Color(.04f, .05f, .06f, .84f * k), 12f * s);
            void Row(float y, string name, string value, float share, Color c, string how)
            {
                Text(new Rect(r.x + 18f * s, y, 110f * s, 32f * s), name, Left(label, 20, s), new Color(1f, 1f, 1f, k), false); Fill(new Rect(r.x + 112f * s, y + 14f * s, 130f * s, 5f * s), new Color(1f, 1f, 1f, .18f * k)); Fill(new Rect(r.x + 112f * s, y + 14f * s, 130f * s * share, 5f * s), new Color(c.r, c.g, c.b, k));
                Text(new Rect(r.x + 254f * s, y, 74f * s, 32f * s), value, Left(label, 20, s), Lifted(c, k), false); Text(new Rect(r.x + 330f * s, y, 84f * s, 32f * s), how, Left(tiny, 16, s), new Color(.75f, .78f, .82f, k), false);
            }
            Row(r.y + 10f * s, "VOLUME", radio.On ? Mathf.RoundToInt(radio.Volume * 30f).ToString() : "OFF", radio.On ? radio.Volume : 0f, radio.Show(radio.Station).Color, car.AtKnob ? "SCROLL" : ",  and  .");
            if (air != null) Row(r.y + 48f * s, "AC", (air.Air.Fan == 0 ? "OFF" : air.Air.Fan.ToString()) + "  " + Mathf.RoundToInt(air.Air.Temp) + "°", air.Air.Fan / (float)CabinAir.Most, new Color(.45f, .75f, 1f), car.AtFan ? "SCROLL" : "U  and  I");
        }

        float wheelOpen; readonly System.Collections.Generic.List<float> wheelGrow = new System.Collections.Generic.List<float>();

        /// <summary>The wheel of stations, while N is held: every station's picture in a ring, the one the mouse is on larger and lit, and in the middle what it is and what's playing on it right now.</summary>
        void Wheel(CarRadio radio, float s)
        {
            wheelOpen = Mathf.MoveTowards(wheelOpen, radio.ListOpen ? 1f : 0f, Time.unscaledDeltaTime / .14f); if (wheelOpen <= .01f) return;
            int n = radio.StationCount, at = radio.Pointed; float k = Mathf.SmoothStep(0f, 1f, wheelOpen), R = 330f * s * (.86f + .14f * k), size = Mathf.Min(142f * s, 2f * R * Mathf.Sin(Mathf.PI / Mathf.Max(3, n)) * .84f); var mid = new Vector2(Screen.width * .5f, Screen.height * .47f); while (wheelGrow.Count < n) wheelGrow.Add(0f);
            Fill(new Rect(0f, 0f, Screen.width, Screen.height), new Color(0f, 0f, 0f, .34f * k));
            for (int i = 0; i < n; i++)
            {
                if (Event.current.type == EventType.Repaint) wheelGrow[i] = Mathf.MoveTowards(wheelGrow[i], i == at ? 1f : 0f, Time.unscaledDeltaTime / .1f); float g = wheelGrow[i], a = i * 2f * Mathf.PI / n; var c = mid + new Vector2(Mathf.Sin(a), -Mathf.Cos(a)) * R; var on = radio.Show(i);
                if (g > .01f) { float d = size * (1f + .2f * g) + 12f * s; Panel(new Rect(c.x - d * .5f, c.y - d * .5f, d, d), new Color(on.Color.r, on.Color.g, on.Color.b, g * k), d * .5f); }
                Badge(on, c, size * (1f + .2f * g), k * (.72f + .28f * g));
                if (i == radio.Station && radio.On) { float d = 14f * s; var p = mid + new Vector2(Mathf.Sin(a), -Mathf.Cos(a)) * (R - size * .5f - 24f * s); Panel(new Rect(p.x - d * .5f, p.y - d * .5f, d, d), new Color(1f, 1f, 1f, .9f * k), d * .5f); } // the one that's on
            }
            float hole = 2f * (R - size * .6f - 44f * s); Panel(new Rect(mid.x - hole * .5f, mid.y - hole * .5f, hole, hole), new Color(.03f, .035f, .05f, .8f * k), hole * .5f); // words need a quiet ground
            var pick = radio.Show(at); float w = 2f * (R - size * .5f) - 90f * s; var box = new Rect(mid.x - w * .5f, mid.y - 100f * s, w, 200f * s);
            Middle(new Rect(box.x, box.y, w, 30f * s), pick.Dial + (pick.Band != "" ? " " + pick.Band : ""), 24, new Color(1f, 1f, 1f, .75f * k), s); Middle(new Rect(box.x, box.y + 30f * s, w, 54f * s), pick.Name, 44, Lifted(pick.Color, k), s); Middle(new Rect(box.x, box.y + 84f * s, w, 26f * s), pick.Genre, 19, new Color(.82f, .85f, .88f, k), s);
            float vol = radio.Volume; var bar = new Rect(mid.x - 80f * s, box.y + 206f * s, 160f * s, 4f * s); Fill(bar, new Color(1f, 1f, 1f, .2f * k)); Fill(new Rect(bar.x, bar.y, bar.width * vol, bar.height), new Color(1f, 1f, 1f, .9f * k)); Middle(new Rect(box.x, bar.y + 6f * s, w, 22f * s), "SCROLL  ·  VOLUME " + Mathf.RoundToInt(vol * 30f), 15, new Color(.8f, .83f, .87f, k), s);
            Middle(new Rect(box.x, box.y + 128f * s, w, 32f * s), pick.Title, 25, new Color(1f, 1f, 1f, k), s); Middle(new Rect(box.x, box.y + 160f * s, w, 26f * s), pick.Under, 19, new Color(.82f, .85f, .88f, k), s);
        }

        void Middle(Rect r, string text, float size, Color c, float s) { if (string.IsNullOrEmpty(text)) return; var st = Left(label, size, s); st.alignment = TextAnchor.MiddleCenter; while (text.Length > 4 && st.CalcSize(new GUIContent(text)).x > r.width) text = text.Substring(0, text.Length - 2).TrimEnd('…', ' ') + "…"; Text(r, text, st, c); }

        /// <summary>A station's round picture, or a disc of its color with the dial on it when it has none.</summary>
        void Badge(CarRadio.Shown on, Vector2 c, float d, float alpha)
        {
            var r = new Rect(c.x - d * .5f, c.y - d * .5f, d, d); if (on.Art != null) { var keep = GUI.color; GUI.color = new Color(1f, 1f, 1f, alpha); GUI.DrawTexture(r, on.Art, ScaleMode.ScaleToFit, true); GUI.color = keep; return; }
            Panel(r, new Color(on.Color.r * .6f, on.Color.g * .6f, on.Color.b * .6f, alpha), d * .5f); var st = Left(label, 24, scale); st.alignment = TextAnchor.MiddleCenter; Text(r, on.Dial, st, new Color(1f, 1f, 1f, alpha), false);
        }

        static Color Lifted(Color c, float a) { c = Color.Lerp(c, Color.white, .3f); c.a = a; return c; }
        static GUIStyle Left(GUIStyle like, float size, float s) => new GUIStyle(like) { fontSize = Mathf.Max(1, Mathf.RoundToInt(size * s)), alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip };
        static void Clip(Rect r, string text, GUIStyle st, Color c) { while (text.Length > 4 && st.CalcSize(new GUIContent(text)).x > r.width) text = text.Substring(0, text.Length - 2).TrimEnd('…', ' ') + "…"; Text(r, text, st, c, false); }
    }
}
