using UnityEngine;

namespace SurviveI95.Game
{
    /// <summary>
    /// The radio on screen (M7d.1): from outside the car, a card for three seconds after a change, or the list while it is held (from
    /// the driver's seat the dashboard shows both); and what the hosts say about the road, as text, apart from the trip's own subtitles.
    /// </summary>
    public partial class Hud
    {
        float radioCard, captionShown; string captionText = "", captionWho = ""; Color captionColor;

        /// <summary>The dashboard's screen is there to be read: the HUD doesn't repeat it.</summary>
        bool RadioOnDash => car.Cockpit && car.Dash != null && car.Dash.Has && !car.Dash.Broken;

        void DrawRadio()
        {
            var radio = car.Radio; if (radio == null || radio.Sim == null || car.InMenu) return; float s = scale;
            bool show = !RadioOnDash && (radio.ListOpen || Time.unscaledTime - radio.ChangedAt < 3f); radioCard = Mathf.MoveTowards(radioCard, show ? 1f : 0f, Time.unscaledDeltaTime / .22f);
            if (radioCard > .01f)
            {
                // It slides in from the edge above the map, across from the speedometer.
                float k = Mathf.SmoothStep(0f, 1f, radioCard), w = 340f * s, row = 58f * s, h = radio.ListOpen ? row * radio.StationCount + 12f * s : 78f * s; bool right = Corner == 1 || Corner == 3; float edge = 34f * s, y = Screen.height * .5f - h * .5f; if (!radio.ListOpen) y = Screen.height * .42f;
                float x = right ? Screen.width - (edge + w) * k : edge * k - w * (1f - k); var r = new Rect(x, y, w, h); Panel(r, new Color(.04f, .05f, .06f, .86f * k), 12f * s);
                if (radio.ListOpen) for (int i = 0; i < radio.StationCount; i++) RadioRow(radio.Show(i), new Rect(r.x + 6f * s, r.y + 6f * s + i * row, w - 12f * s, row), i == radio.Pointed, k, s);
                else if (!radio.On) Text(r, "RADIO OFF", label, new Color(Dim.r, Dim.g, Dim.b, k));
                else
                {
                    var on = radio.Show(radio.Station); Panel(new Rect(r.x, r.y + 10f * s, 6f * s, h - 20f * s), new Color(on.Color.r, on.Color.g, on.Color.b, k), 3f * s); var dial = Left(big, 40, s); float dw = dial.CalcSize(new GUIContent(on.Dial)).x; Text(new Rect(r.x + 20f * s, r.y, dw, h), on.Dial, dial, new Color(1f, 1f, 1f, k));
                    float tx = r.x + 36f * s + dw, tw = r.xMax - tx - 14f * s; Clip(new Rect(tx, r.y + 9f * s, tw, 30f * s), on.Name, Left(label, 24, s), Lifted(on.Color, k)); Clip(new Rect(tx, r.y + 38f * s, tw, 26f * s), on.Title + (on.Under != "" ? "  ·  " + on.Under : ""), Left(tiny, 18, s), new Color(.86f, .88f, .9f, k));
                    float v = radio.Volume; Fill(new Rect(r.x + 14f * s, r.yMax - 6f * s, w - 28f * s, 2.5f * s), new Color(1f, 1f, 1f, .16f * k)); Fill(new Rect(r.x + 14f * s, r.yMax - 6f * s, (w - 28f * s) * v, 2.5f * s), new Color(1f, 1f, 1f, .85f * k));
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

        void RadioRow(CarRadio.Shown on, Rect r, bool picked, float k, float s)
        {
            if (picked) Panel(r, new Color(on.Color.r, on.Color.g, on.Color.b, .92f * k), 8f * s); else Panel(new Rect(r.x + 2f * s, r.y + 12f * s, 5f * s, r.height - 24f * s), new Color(on.Color.r, on.Color.g, on.Color.b, k), 2f * s);
            var ink = picked && on.Color.grayscale > .5f ? new Color(.03f, .03f, .04f, k) : new Color(1f, 1f, 1f, k); Text(new Rect(r.x + 16f * s, r.y, 84f * s, r.height), on.Dial, Left(big, 30, s), ink, false); Clip(new Rect(r.x + 104f * s, r.y + 6f * s, r.width - 112f * s, 26f * s), on.Name, Left(label, 23, s), ink); ink.a *= .75f; Clip(new Rect(r.x + 104f * s, r.y + 30f * s, r.width - 112f * s, 22f * s), on.Genre, Left(tiny, 16, s), ink);
        }

        static Color Lifted(Color c, float a) { c = Color.Lerp(c, Color.white, .3f); c.a = a; return c; }
        static GUIStyle Left(GUIStyle like, float size, float s) => new GUIStyle(like) { fontSize = Mathf.Max(1, Mathf.RoundToInt(size * s)), alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip };
        static void Clip(Rect r, string text, GUIStyle st, Color c) { while (text.Length > 4 && st.CalcSize(new GUIContent(text)).x > r.width) text = text.Substring(0, text.Length - 2).TrimEnd('…', ' ') + "…"; Text(r, text, st, c, false); }
    }
}
