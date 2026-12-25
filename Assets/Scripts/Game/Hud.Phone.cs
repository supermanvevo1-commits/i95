using System.Collections.Generic;
using SurviveI95.Sim;
using UnityEngine;

namespace SurviveI95.Game
{
    /// <summary>The phone on the player's screen (M7e): the phone itself coming up into view, what you can say without looking,
    /// directions, and who just wrote. And when the corner map shows.</summary>
    public partial class Hud
    {
        static readonly Color GuideGreen = new Color(0f, .36f, .2f, .94f);
        /// <summary>The map's picture, for the phone's screen and the car's.</summary>
        public Minimap Map => map;
        /// <summary>Where you are now, as people say it: "Hollywood".</summary>
        public string PlaceName { get { int i = PlaceAt(RouteS()); return i < 0 ? "Miami" : System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(places[i].name.ToLowerInvariant()); } }
        public static string ShortName(string name) => Short(name);

        /// <summary>Easy always has the small map, hard never does; on medium it's the phone on its mount, so it's gone while the phone isn't there.</summary>
        bool CornerMapShown
        {
            get
            {
                var phone = car.Phone != null ? car.Phone.Sim : null; if (MapExpanded || phone == null) return true;
                return phone.Rules.CornerMap == PhoneRules.Corner.Always || phone.Rules.CornerMap == PhoneRules.Corner.WhileMounted && (phone.Where == Phone.Spot.Mount || phone.Where == Phone.Spot.Passenger);
            }
        }

        // The road goes dark and small while your eyes are on the phone or reaching for it, not when they're on the dashboard.
        float PhoneDark => car.Phone == null || car.Phone.Sim == null || !car.Phone.Sim.EyesDown ? phoneDark = Mathf.MoveTowards(phoneDark, 0f, Time.deltaTime / .22f) : phoneDark = Mathf.MoveTowards(phoneDark, car.Phone.Sim.Rules.Gentle ? .45f : 1f, Time.deltaTime / .22f);
        float phoneDark, phoneBig;

        void DrawPhone()
        {
            var life = car.Phone; if (life == null || life.Sim == null || car.Trip != null && car.Trip.Arrived) return; var phone = life.Sim; float s = scale, W = Screen.width, H = Screen.height;
            if (life.Up > .01f && PhoneView.Flat && life.View.Screen != null)
            {
                phoneBig = Mathf.MoveTowards(phoneBig, phone.Moving ? 1f : 0f, Time.deltaTime / .4f); // nearer the eyes while you drive: there's only a glance to read it in
                float k = Mathf.SmoothStep(0f, 1f, life.Up), h = Mathf.Lerp(800f, 920f, phoneBig) * s, w = h * .5f, x = W * .5f + 70f * s, y = H - (h + 16f * s) * k; float round = 40f * s;
                Panel(new Rect(x - 9f * s, y - 9f * s, w + 18f * s, h + 18f * s), new Color(.015f, .015f, .02f, 1f), round + 9f * s); GUI.DrawTexture(new Rect(x, y, w, h), life.View.Screen, ScaleMode.StretchToFill, true, 0f, Color.white, 0f, round);
            }
            // Who just wrote, or a direction, under the driver's name.
            float top = Mathf.Max(98f * s, Time.time - noticeAt < .1f ? noticeBottom + 8f * s : 0f); // under a notice from the road
            if (phone.ToastUntil > phone.Clock && !string.IsNullOrEmpty(phone.Toast)) { bool way = phone.Toast.StartsWith("In ") || phone.Toast.Contains("Exit") || phone.Toast.StartsWith("Express"); Banner(phone.Toast, "", top, way ? GuideGreen : ChipColor, way); }
            else if (!phone.EyesDown && Time.time - life.BuzzedAt < 4f) Banner(life.Buzzed + (phone.Ringing ? "  is calling" : ""), phone.Where == Phone.Spot.Passenger ? "" : "M  LOOK", top, ChipColor, false);
            else if (life.Hint) Banner("Going nowhere for a while", "M  KILL SOME TIME", top, ChipColor, false);
            else if (phone.Where == Phone.Spot.Passenger && Time.time - life.SamAt < 7f) Banner(phone.PartnerName + " has the phone", "1 NEXT EXIT   2 TOLLS   3 DIRECTIONS   4 ZOOM   M TAKE IT BACK", top, ChipColor, false);
            else if (phone.Where == Phone.Spot.Floor && phone.Eyes == Phone.Look.Road && phone.Clock % 14f < 4f) Banner("The phone is on the floor", "M  REACH FOR IT", top, ChipColor, false);
            DrawSay(life, phone, s, W, H);
        }

        // With the phone up, words at the bottom go beside it: from the corner map, or whatever is in that corner, to the phone's edge.
        bool PhoneUp => car.Phone != null && car.Phone.Up > .3f && PhoneView.Flat && car.Phone.View.Screen != null;
        (float from, float to) Beside { get { float s = scale, W = Screen.width; bool corner = Corner == 1 ? !CabView : Corner == 0 && CornerMapShown; return ((corner ? (Corner == 1 ? 334f : 304f) : 48f) * s, W * .5f + 41f * s); } }
        float lineRise; // how far a line that wrapped has grown, for the radio's words above it

        // A subtitle in that narrower space: on as many lines as it takes, growing upward.
        void DrawBeside(string who, string line)
        {
            float s = scale; var (from, to) = Beside; var st = new GUIStyle(label) { wordWrap = true, alignment = TextAnchor.UpperLeft }; float ww = st.CalcSize(new GUIContent(who)).x, room = to - from - ww, one = st.CalcSize(new GUIContent(line)).x + 2f, lw = Mathf.Min(one, room), h = st.CalcHeight(new GUIContent(line), lw), x = from + (to - from - ww - lw) / 2f, y = Screen.height - 84f * s - h;
            Panel(new Rect(x - 14f * s, y - 8f * s, ww + lw + 28f * s, h + 16f * s), new Color(0f, 0f, 0f, .5f), 10f * s); Text(new Rect(x, y, ww, h), who, st, SubtitleName); Text(new Rect(x + ww, y, lw, h), line, st, Ink); lineRise = h - 34f * s;
        }

        void Banner(string text, string key, float y, Color c, bool sign)
        {
            float s = scale, h = (sign ? 46f : 36f) * s; var st = sign ? label : small; float tw = st.CalcSize(new GUIContent(text)).x, kw = key == "" ? 0f : tiny.CalcSize(new GUIContent(key)).x + 18f * s; var r = new Rect((Screen.width - tw - kw - 36f * s) / 2f, y, tw + kw + 36f * s, h); Panel(r, c, 9f * s);
            if (sign) GUI.DrawTexture(new Rect(r.x + 3f * s, r.y + 3f * s, r.width - 6f * s, r.height - 6f * s), white, ScaleMode.StretchToFill, true, 0f, Color.white, 1.8f * s, 7f * s);
            Text(new Rect(r.x + 18f * s, r.y, tw, h), text, st, Ink, false); if (key != "") Text(new Rect(r.x + 36f * s + tw, r.y, kw - 18f * s, h), key, tiny, Dim, false);
        }

        /// <summary>How far the subtitles move up to leave room for what you can answer (in the HUD's own units).</summary>
        float SayRise => sayRows * 52f; int sayRows;

        // What you can say back with your eyes on the road: numbered, along the bottom.
        void DrawSay(PhoneLife life, Phone phone, float s, float W, float H)
        {
            sayRows = 0; if (!life.Asking) return; var c = phone.Choices(); float max = W - 660f * s, h = 46f * s, gap = 10f * s; var rows = new List<List<(int i, float w)>> { new List<(int, float)>() }; float x = 0f;
            for (int i = 0; i < c.Count; i++) { float w = label.CalcSize(new GUIContent(c[i].Text)).x + 66f * s; if (x > 0f && x + w > max) { rows.Add(new List<(int, float)>()); x = 0f; } rows[rows.Count - 1].Add((i, w)); x += w + gap; }
            sayRows = rows.Count; float y = H - 34f * s - rows.Count * 52f * s;
            foreach (var row in rows)
            {
                float total = -gap; foreach (var (_, w) in row) total += w + gap; x = (W - total) / 2f;
                foreach (var (i, w) in row)
                {
                    var r = new Rect(x, y, w, h); bool on = UnityEngine.InputSystem.Gamepad.current != null && life.Cursor == i; Panel(r, on ? new Color(.5f, .2f, .05f, .9f) : new Color(.03f, .04f, .05f, .82f), 9f * s); var tab = new Rect(r.x + 6f * s, r.y + 6f * s, 36f * s, h - 12f * s); Panel(tab, ExitGreen, 5f * s); GUI.DrawTexture(tab, white, ScaleMode.StretchToFill, true, 0f, Color.white, 1.3f * s, 5f * s);
                    Text(tab, (i + 1).ToString(), label, Color.white, false); Text(new Rect(r.x + 50f * s, r.y, w - 58f * s, h), c[i].Text, label, Ink, false); x += w + gap;
                }
                y += 52f * s;
            }
        }

        // On the corner map: how many are waiting.
        void DrawUnread(Rect r)
        {
            var phone = car.Phone != null ? car.Phone.Sim : null; if (phone == null || phone.Unread == 0) return; float s = scale, d = 30f * s; var at = new Rect(r.xMax - d * .7f, r.y - d * .3f, d, d); Panel(at, Accent, d / 2f); Text(at, phone.Unread.ToString(), small, Color.white, false);
        }
    }
}
