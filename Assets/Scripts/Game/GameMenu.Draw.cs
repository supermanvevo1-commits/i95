using System.Collections.Generic;
using SurviveI95.Sim;
using UnityEngine;

namespace SurviveI95.Game
{
    /// <summary>
    /// The menu's pages, drawn on a 1920x1080 sheet fitted to the screen. The look is the interstate itself: the shield as
    /// the logo, scenarios as overhead guide signs, a driver's page like a file on them, the garage's figures like a window
    /// sticker, all in the highway type the HUD uses.
    /// </summary>
    public partial class GameMenu
    {
        static readonly Color White = new Color(.97f, .97f, .94f), Ink = new Color(.05f, .05f, .07f), Orange = new Color(1f, .42f, .06f), Sign = new Color(0f, .33f, .2f), Grey = new Color(.68f, .71f, .75f), Night = new Color(.03f, .035f, .055f), Blue = new Color(.07f, .22f, .55f), Red = new Color(.8f, .09f, .15f), Yellow = new Color(1f, .8f, .12f);
        static readonly Color[] DriverColors = { new Color(.86f, .37f, .1f), new Color(.08f, .55f, .55f), new Color(.72f, .08f, .14f), new Color(.22f, .42f, .62f), new Color(.38f, .2f, .55f), new Color(.42f, .45f, .2f), new Color(.86f, .16f, .47f) };
        const float GoLength = 2.3f;
        const float Gone = -9999f;

        Texture2D white, shield, dots; readonly Dictionary<string, Texture2D> faces = new Dictionary<string, Texture2D>();
        readonly Dictionary<(int, int, bool), GUIStyle> styles = new Dictionary<(int, int, bool), GUIStyle>();
        float u, ox, oy; Color tint = Color.white; float nudge; bool ghost;

        void LoadArt()
        {
            white = new Texture2D(1, 1); white.SetPixel(0, 0, Color.white); white.Apply();
            shield = Resources.Load<Texture2D>("Menu/shield"); dots = Resources.Load<Texture2D>("Menu/halftone"); if (dots != null) dots.wrapMode = TextureWrapMode.Repeat;
            foreach (var d in drivers) faces[d.id] = Resources.Load<Texture2D>("Menu/" + d.id);
        }

        // ---------------------------------------------------------------- pens

        Rect R(float x, float y, float w, float h) => new Rect(ox + (x + nudge) * u, oy + y * u, w * u, h * u);
        Color C(Color c) => new Color(c.r * tint.r, c.g * tint.g, c.b * tint.b, c.a * tint.a);
        void Box(float x, float y, float w, float h, Color c, float round = 0f) => GUI.DrawTexture(R(x, y, w, h), white, ScaleMode.StretchToFill, true, 0f, C(c), 0f, round * u);
        void Frame(float x, float y, float w, float h, Color c, float line, float round = 0f) => GUI.DrawTexture(R(x, y, w, h), white, ScaleMode.StretchToFill, true, 0f, C(c), line * u, round * u);
        void Full(Color c) => GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), white, ScaleMode.StretchToFill, true, 0f, C(c), 0f, 0f);
        void Img(Texture t, float x, float y, float w, float h, Color c) { if (t != null) GUI.DrawTexture(R(x, y, w, h), t, ScaleMode.StretchToFill, true, 0f, C(c), 0f, 0f); }

        GUIStyle Style(float size, int align, bool medium)
        {
            int px = Mathf.Max(1, Mathf.RoundToInt(size * u)); var key = (px, align, medium);
            if (!styles.TryGetValue(key, out var s))
            {
                if (styles.Count > 200) styles.Clear();
                s = styles[key] = new GUIStyle { font = medium && car.hudFontMedium != null ? car.hudFontMedium : car.hudFontBold, fontSize = px, alignment = align < 0 ? TextAnchor.UpperLeft : align > 0 ? TextAnchor.UpperRight : TextAnchor.UpperCenter, wordWrap = false, clipping = TextClipping.Overflow };
            }
            return s;
        }

        /// <summary>Words with their top at y. align -1 left, 0 middle, 1 right of the box; wraps when asked. Returns the height used.</summary>
        float Say(string text, float x, float y, float w, float size, Color c, int align = -1, bool medium = false, bool wrap = false, float shadow = 0f)
        {
            var s = Style(size, align, medium); s.wordWrap = wrap; var r = R(x, y, w, 10f); float h = wrap ? s.CalcHeight(new GUIContent(text), w * u) : s.lineHeight; r.height = h;
            if (shadow > 0f && !ghost) { s.normal.textColor = C(new Color(0f, 0f, 0f, c.a * .75f)); GUI.Label(new Rect(r.x + shadow * u, r.y + shadow * u, r.width, r.height), text, s); }
            s.normal.textColor = C(c); GUI.Label(r, text, s); return h / u;
        }
        float Wide(string text, float size, bool medium = false) => Style(size, -1, medium).CalcSize(new GUIContent(text)).x / u;

        void Bar(float x, float y, float w, float k, Color c)
        {
            // Ten cells, like a fuel gauge.
            for (int i = 0; i < 10; i++) Box(x + i * w / 10f, y, w / 10f - 4f, 14f, i < Mathf.RoundToInt(k * 10f) ? c : new Color(1f, 1f, 1f, .13f));
        }

        void Spot(float x, float y, float w, float h, System.Action<bool> act) { if (!ghost) spots.Add((R(x, y, w, h), act)); }

        // A page part flies in from one side, a little later than the one before it.
        float In(float delay, float from) { float k = Mathf.Clamp01((T - pageAt - delay) / .22f); k = 1f - Mathf.Pow(1f - k, 4f); return (1f - k) * from; }

        // ---------------------------------------------------------------- the frame

        void OnGUI()
        {
            if (Now == Page.Off || Event.current.type != EventType.Repaint || car.hudFontBold == null) return;
            GUI.depth = -50; spots.Clear();
            u = Mathf.Min(Screen.width / 1920f, Screen.height / 1080f); ox = (Screen.width - 1920f * u) / 2f; oy = (Screen.height - 1080f * u) / 2f;
            tint = Color.white; nudge = 0f; ghost = false; Backdrop(); DrawPolice();
            float p = Soft ? 0f : punch * punch; var keep = GUI.matrix;
            // On a hit the page swells and shakes, and its red and blue come apart.
            float grow = 1f + .09f * p; var mid = new Vector3(Screen.width / 2f, Screen.height / 2f);
            var jolt = p > .01f ? new Vector3(Random.Range(-1f, 1f), Random.Range(-1f, 1f)) * 16f * p * u : Vector3.zero;
            GUI.matrix = keep * Matrix4x4.TRS(mid + jolt, Quaternion.Euler(0f, 0f, p > .01f ? Random.Range(-.6f, .6f) * p : 0f), Vector3.one * grow) * Matrix4x4.Translate(-mid);
            if (p > .03f)
            {
                ghost = true; tint = new Color(1f, .1f, .15f, .5f); nudge = -26f * p; Draw(); tint = new Color(.1f, .85f, 1f, .5f); nudge = 26f * p; Draw();
                tint = Color.white; nudge = 0f; ghost = false;
            }
            Draw(); GUI.matrix = keep;
            // The white.
            float w = T - chosenAt, a = w < 0f ? 0f : w < WhiteAt ? w / WhiteAt : w < WhiteHold ? 1f : 1f - Mathf.Clamp01((w - WhiteHold) / (WhiteGone - WhiteHold));
            if (Now == Page.Go) a = Mathf.Max(a, 0f);
            if (a > 0f) Full(new Color(1f, 1f, 1f, a * a * (Soft ? .22f : 1f)));
        }

        void Backdrop()
        {
            switch (Now)
            {
                case Page.Title:
                    if (slamAt < 0f) { Full(new Color(0f, 0f, 0f, T - openedAt < .5f ? 1f : Mathf.Clamp01(.93f - .85f * Beat))); } // the build: the road shows only on the hits
                    else Full(new Color(.01f, .015f, .04f, .08f));
                    break;
                case Page.Mode: Full(new Color(.01f, .015f, .04f, .55f)); break;
                case Page.Scenario: Full(new Color(.01f, .015f, .04f, .45f)); break;
                case Page.Driver: var c = DriverColors[driver % DriverColors.Length]; Full(new Color(c.r * .3f, c.g * .3f, c.b * .3f, .9f)); break;
                case Page.Go: Full(Color.black * (1f - Mathf.Clamp01((T - pageAt - GoLength + .5f) / .5f))); break;
                case Page.Pause: Full(new Color(.01f, .015f, .03f, .72f)); break;
                case Page.Style: Full(new Color(.01f, .015f, .04f, .78f)); break;
            }
        }

        void Draw()
        {
            switch (Now)
            {
                case Page.Title: DrawTitle(); break; case Page.Mode: DrawMode(); break; case Page.Scenario: DrawScenario(); break;
                case Page.Driver: DrawDriver(); break; case Page.Garage: DrawGarage(); break; case Page.Go: DrawGo(); break; case Page.Pause: DrawPause(); break; case Page.Style: DrawStyle(); break;
            }
        }

        void Logo(float cx, float cy, float size)
        {
            Img(shield, cx - size / 2f, cy - size / 2f, size, size, Color.white);
            Say("SURVIVE THE", cx - size / 2f, cy - size * .355f, size, size * .1f, White, 0);
            Say("I-95", cx - size / 2f, cy - size * .19f, size, size * .39f, White, 0, false, false, size * .008f);
        }

        void Help(string text) => Say(text, Now == Page.Driver ? 670f : 0f, 1022f, Now == Page.Driver ? 1250f : 1920f, 24f, new Color(1f, 1f, 1f, .75f), 0, true, false, 2f);

        // ---------------------------------------------------------------- pages

        void DrawTitle()
        {
            if (slamAt < 0f) return;
            float since = T - slamAt, drop = 1f + 1.5f * Mathf.Pow(1f - Mathf.Clamp01(since / .16f), 2f), beat = Soft ? 0f : Beat;
            float settle = Mathf.SmoothStep(0f, 1f, (since - 1.6f) / .35f); // then up out of the car's way
            Logo(960f, Mathf.Lerp(430f, 300f, settle), Mathf.Lerp(640f, 470f, settle) * drop * (1f + .022f * beat));
            if (since < .3f) return;
            Say("MIAMI  TO  HOULTON, MAINE", 0f, 762f, 1920f, 40f, White, 0, false, false, 3f);
            Say("1,908 MILES. EVERYONE ON IT HAS SOMEWHERE TO BE.", 0f, 812f, 1920f, 26f, new Color(1f, 1f, 1f, .8f), 0, true, false, 2f);
            float on = Soft ? 1f : Mathf.Repeat(since, 1.1f) < .72f ? 1f : 0f;
            if (on > 0f) { float w = 430f + 14f * beat; Box(960f - w / 2f, 890f, w, 84f, Orange, 6f); Say("PRESS START", 0f, 896f, 1920f, 62f, Ink, 0); }
            // Left alone, it introduces the people, as a cabinet shows its high scores.
            float idle = since - 7f; if (idle < 0f) return;
            int who = (int)(idle / 6f) % drivers.Count; float k = idle % 6f, slide = k < .25f ? Mathf.Pow(1f - k / .25f, 3f) : k > 5.7f ? Mathf.Pow((k - 5.7f) / .3f, 2f) : 0f;
            var d = drivers[who]; float x = 1370f + 640f * slide;
            Box(x, 560f, 640f, 16f, DriverColors[who % DriverColors.Length]); Img(faces[d.id], x + 90f, 130f, 344f, 430f, Color.white);
            Box(x, 576f, 640f, 132f, new Color(.02f, .02f, .035f, .92f)); Say(d.name, x + 26f, 584f, 560f, 50f, White); Say(d.tag, x + 26f, 646f, 500f, 26f, Yellow, -1, true);
        }

        void DrawMode()
        {
            Logo(1400f + In(.05f, 700f), 470f, 560f);
            string[] names = { "SINGLE PLAYER", "MULTIPLAYER", "PLAYSTYLE", "FLASHING LIGHTS", "RUDE GESTURES", "QUIT" };
            string[] under = { "Pick a road, a person and something to drive", "Coming later: a friend in your passenger seat, or in the next lane", StyleLine, Soft ? "Gentle: no white-outs, no shaking" : "Full arcade. Turn it down if flashing bothers you", PlayerCar.Rude ? "Q  the finger      B  the Italian one      7  cuckoo      8  loser      (1 to 6 are the friendly ones)" : "Off: only the friendly ones, 1 to 6", "" };
            for (int i = 0; i < 6; i++)
            {
                string label = names[i] + (i == 2 ? ":  " + How.Name(How.Current).ToUpper() : i == 3 ? Soft ? ":  GENTLE" : ":  FULL" : i == 4 ? PlayerCar.Rude ? ":  ON" : ":  OFF" : ""); bool on = i == mode; float y = 210f + i * 168f - (i > 1 ? (i - 1) * 58f - 24f : 0f), x = 150f + In(i * .05f, -900f), size = i < 2 ? 100f : 60f, h = i < 2 ? 122f : 82f;
                int me = i; Spot(120f, y - 6f, 900f, h, click => { if (mode != me) { mode = me; Moved(); } if (click) Pick(); });
                if (on) { float push = (deniedAt > 0f && T - deniedAt < .3f) ? Mathf.Sin((T - deniedAt) * 70f) * 12f : 0f; Box(x - 40f + push, y, Wide(label, size) + 110f, h, i == 1 ? new Color(.45f, .47f, .5f) : Orange, 5f); x += 16f + push; }
                Say(label, x, y + (i < 2 ? 0f : 4f), 1200f, size, on ? Ink : i == 1 ? new Color(1f, 1f, 1f, .4f) : White, -1, false, false, on ? 0f : 3f);
                if (on && under[i] != "") Say(under[i], 154f, 944f, 1000f, 34f, White, -1, true, false, 2f);
            }
            Help("UP / DOWN  CHOOSE        ENTER  SELECT        ESC  BACK");
        }

        void DrawScenario()
        {
            // The gantry: a truss across the road, with the signs hanging from it.
            float drop = In(0f, -700f);
            Box(-400f, 236f + drop, 2720f, 12f, new Color(.5f, .52f, .55f)); Box(-400f, 296f + drop, 2720f, 12f, new Color(.42f, .44f, .47f));
            for (int i = -4; i < 24; i++) Box(i * 100f, 240f + drop, 7f, 62f, new Color(.4f, .42f, .45f));
            Say("WHERE ARE YOU GOING?", 0f, 84f, 1920f, 74f, White, 0, false, false, 4f);
            shift = Mathf.Lerp(shift, scenario, ghost ? 0f : 1f - Mathf.Exp(-Time.unscaledDeltaTime * 26f));
            for (int pass = 0; pass < 2; pass++) for (int i = 0; i < Scenarios.Length; i++)
            {
                bool on = i == scenario; if (on != (pass == 1)) continue;
                var s = Scenarios[i]; bool closed = s.when != null; float off = i - shift, w = on ? 760f : 560f, h = on ? 440f : 330f, x = 960f + off * 640f + (on ? 0f : Mathf.Sign(off) * 40f) - w / 2f, y = 318f + drop + (on ? 0f : 24f);
                if (x > 2300f || x + w < -400f) continue;
                if (on && T - deniedAt < .35f) x += Mathf.Sin((T - deniedAt) * 70f) * 12f;
                var face = closed ? new Color(.17f, .2f, .22f) : Sign; float dim = on ? 1f : .62f; face = new Color(face.r * dim, face.g * dim, face.b * dim); var ink = new Color(White.r, White.g, White.b, (closed ? .6f : 1f) * (on ? 1f : .7f));
                int me = i; Spot(x, y, w, h, click => { if (scenario != me) { if (click) { scenario = me; Moved(); } } else if (click) Pick(); });
                // The exit tab on top, then the sign, with the white border inside its edge as on the real ones.
                float tw = on ? 210f : 160f, th = on ? 62f : 48f; Box(x + w - tw - 24f, y - th + 8f, tw, th, face, 10f); Frame(x + w - tw - 18f, y - th + 14f, tw - 12f, th, ink, 3f, 8f);
                Say("EXIT " + s.exit, x + w - tw - 24f, y - th + (on ? 13f : 14f), tw, on ? 38f : 28f, ink, 0);
                Box(x, y, w, h, face, 18f); Frame(x + 9f, y + 9f, w - 18f, h - 18f, ink, 5f, 13f);
                float size = on ? 92f : 62f; while (Wide(s.name, size) > w - 70f) size -= 4f;
                Say(s.name, x, y + h * .2f, w, size, ink, 0); if (on) Say(s.line, x + 60f, y + h * .5f, w - 120f, 34f, ink, 0, true, true);
                if (closed) { float bh = on ? 74f : 52f; Box(x + 9f, y + h - bh - 26f, w - 18f, bh, Orange); Say("ROAD CLOSED  ·  OPENS LATER", x, y + h - bh - 26f + (on ? 12f : 9f), w, on ? 44f : 30f, Ink, 0); }
                else if (on) Say("↓", x, y + h - 104f, w, 76f, ink, 0);
            }
            Help("LEFT / RIGHT  CHOOSE        ENTER  SELECT        ESC  BACK");
        }
        float shift;

        static float Good(float v) => v;

        void DrawDriver()
        {
            var d = Driver; var c = DriverColors[driver % DriverColors.Length]; float since = T - movedAt, jump = Soft ? 0f : Mathf.Pow(1f - Mathf.Clamp01(since / .13f), 2f);
            // Left: the face, on their own color.
            float px = In(0f, -900f); Box(-400f + px, 0f, 1070f, 1080f, c);
            if (dots != null) { GUI.color = C(new Color(0f, 0f, 0f, .2f)); GUI.DrawTextureWithTexCoords(R(-400f + px, 545f, 1070f, 535f), dots, new Rect(0f, 0f, 2f, 1f)); GUI.color = Color.white; }
            float big = 1f + .1f * jump, fw = 760f * big, fh = 950f * big; var film = studio != null ? studio.Film : null; if (film != null) { fw = 864f * big; fh = 1080f * big; GUI.color = C(Color.white); float fx = 335f - fw / 2f + px - 60f * jump, cut = Mathf.Clamp01((670f + px - fx) / fw); GUI.DrawTextureWithTexCoords(R(fx, 1080f - fh, fw * cut, fh), film, new Rect(0f, 0f, cut, 1f), true); GUI.color = Color.white; } else Img(faces[d.id], 335f - fw / 2f + px - 60f * jump, 1084f - fh, fw, fh, Color.white);
            // Right: what's on file.
            float x = 730f + In(.05f, 900f), y = 52f; float size = 104f; while (Wide(d.name, size) > 1120f) size -= 4f;
            Say(d.name, x + 40f * jump, y, 1100f, size, White, -1, false, false, 4f);
            Say($"{d.age}  ·  {d.job}  ·  {d.from}", x + 4f, y + 116f, 1100f, 30f, new Color(1f, 1f, 1f, .85f), -1, true);
            Say("“" + d.tag + "”", x + 4f, y + 158f, 1100f, 40f, Yellow, -1, true);
            Say(d.reason, x + 4f, y + 214f, 1090f, 29f, White, -1, true, true);

            float cy = 366f; string[] names = { "HANDS", "REFLEXES", "NERVE", "LUCK", "WITH POLICE" }; float[] v = { d.hands, d.reflexes, d.nerve, d.luck, d.police };
            for (int i = 0; i < 5; i++) { float yy = cy + i * 42f; Say(names[i], x + 4f, yy, 220f, 28f, White); float k = Mathf.Max(.1f, v[i]) * (Soft ? 1f : Mathf.Clamp01(since / .2f + .15f)); Bar(x + 184f, yy + 10f, 330f, k, v[i] >= .7f ? new Color(.35f, .95f, .5f) : v[i] >= .4f ? Yellow : new Color(1f, .33f, .22f)); }
            float rx = x + 580f; Say("RECORD", rx, cy, 500f, 28f, new Color(1f, 1f, 1f, .6f));
            var stamp = d.standing == "clean" ? new Color(.35f, .95f, .5f) : d.standing == "points" ? Yellow : new Color(1f, .33f, .22f); string word = d.standing == "clean" ? "CLEAN" : d.standing == "points" ? "POINTS ON LICENSE" : d.standing == "suspended" ? "LICENSE SUSPENDED" : "OPEN WARRANT";
            float ww = Wide(word, 28f) + 28f; Frame(rx + 120f, cy - 5f, ww, 44f, stamp, 3f, 4f); Say(word, rx + 120f, cy, ww, 28f, stamp, 0);
            float ry = cy + 54f; foreach (var line in d.record) { Say(line, rx, ry, 520f, 28f, White, -1, true); ry += 38f; }

            float by = 600f; Box(x, by, 1100f, 2f, new Color(1f, 1f, 1f, .25f));
            for (int i = 0; i < d.pros.Length; i++) Say("+  " + d.pros[i], x + 4f, by + 18f + i * 40f, 540f, 31f, new Color(.5f, 1f, .62f));
            for (int i = 0; i < d.cons.Length; i++) Say("−  " + d.cons[i], rx, by + 18f + i * 40f, 540f, 31f, new Color(1f, .5f, .4f));
            Say(NeedLine(d), x + 4f, by + 112f, 1090f, 29f, White, -1, true, true);

            // Everyone, along the bottom.
            float tw = (1104f - 12f * (drivers.Count - 1)) / drivers.Count, tx = 730f + In(.1f, 1300f);
            for (int i = 0; i < drivers.Count; i++)
            {
                bool on = i == driver; float bx = tx + i * (tw + 12f), up = on ? 16f : 0f; int me = i; Spot(bx, 800f, tw, 200f, click => { if (driver != me) { if (click) { driver = me; Moved(); } } else if (click) Pick(); });
                Box(bx, 812f - up, tw, 186f + up, DriverColors[i % DriverColors.Length] * (on ? 1f : .55f)); var still = studio != null ? studio.Still(drivers[i].id) : null; var face = still == null ? faces[drivers[i].id] : null;
                if (still != null) { GUI.color = C(new Color(1f, 1f, 1f, on ? 1f : .6f)); float hh = 186f + up, share = tw / hh * 404f / 344f; GUI.DrawTextureWithTexCoords(R(bx, 812f - up, tw, hh), still, share <= 1f ? new Rect(.5f - share / 2f, 0f, share, 1f) : new Rect(0f, .5f - .5f / share, 1f, 1f / share)); GUI.color = Color.white; }
                if (face != null) { GUI.color = C(new Color(1f, 1f, 1f, on ? 1f : .6f)); GUI.DrawTextureWithTexCoords(R(bx, 812f - up, tw, 186f + up), face, new Rect(.5f - .31f * tw / 172f, .3f, .62f * tw / 172f, .62f)); GUI.color = Color.white; }
                Box(bx, 966f, tw, 34f, new Color(0f, 0f, 0f, .7f)); Say(drivers[i].@short.ToUpper(), bx, 965f, tw, 29f, on ? Yellow : White, 0); if (on) Frame(bx - 5f, 807f - up, tw + 10f, 198f + up, White, 5f);
            }
            Help("LEFT / RIGHT  CHOOSE        ENTER  DRIVE AS " + d.@short.ToUpper() + "        ESC  BACK");
        }

        static string NeedLine(DriverSheet d)
        {
            switch (d.need)
            {
                case "mirror": return "Checks the visor mirror about once a minute. Allow it (T) or it happens in traffic.";
                case "tired": return "Needs coffee every few minutes (T). Skip it and the eyes start to close.";
                case "phone": return "The phone goes off about once a minute. Let it be read (T), or it gets read anyway.";
                case "thrill": return "Needs to go fast now and then. Hold back too long and the right foot decides for you.";
                case "temper": return "Slow traffic builds it up. Lean on the horn (E) to let it out, or it comes out by itself.";
                case "smoke": return "Needs a cigarette (T) to keep steady. Lighting it takes a hand off the wheel.";
                default: return "Needs nothing at all.";
            }
        }

        void DrawGarage()
        {
            var car = CarHandling.Load(Vehicles[vehicle]); var d = Driver; float since = T - movedAt, jump = Soft || row == 1 ? 0f : Mathf.Pow(1f - Mathf.Clamp01(since / .13f), 2f);
            float size = 104f; string name = car.name.ToUpper(); while (Wide(name, size) > 1000f) size -= 4f;
            Say(name, 90f + 40f * jump + In(0f, -900f), 56f, 1100f, size, White, -1, false, false, 4f);
            Say(Blurb[vehicle], 94f + In(.04f, -900f), 172f, 1000f, 32f, Yellow, -1, true, false, 2f);

            // The window sticker.
            float x = 1290f + In(.05f, 900f), y = 70f, w = 560f; Box(x, y, w, 690f, new Color(.95f, .95f, .92f), 6f); Box(x, y, w, 76f, Blue, 6f); Say("THE NUMBERS", x + 28f, y + 14f, 400f, 44f, White);
            var rows = new (string, string, float)[]
            {
                ("0 TO 60", $"{car.test060:0.0} s", Mathf.InverseLerp(9f, 2.8f, car.test060)), ("TOP SPEED", $"{car.topMph:0} mph", Mathf.InverseLerp(90f, 180f, car.topMph)),
                ("GRIP", $"{car.gripG:0.00} g", Mathf.InverseLerp(.65f, 1.05f, car.gripG)), ("60 TO 0", $"{car.test600:0} ft", Mathf.InverseLerp(150f, 100f, car.test600)), ("HIGHWAY", $"{car.mpgHwy:0} mpg", Mathf.InverseLerp(12f, 55f, car.mpgHwy)),
            };
            for (int i = 0; i < rows.Length; i++)
            {
                float yy = y + 98f + i * 66f; Say(rows[i].Item1, x + 28f, yy, 300f, 30f, new Color(.3f, .32f, .36f)); Say(rows[i].Item2, x + 28f, yy - 6f, w - 56f, 42f, Ink, 1);
                float k = Mathf.Clamp01(rows[i].Item3) * (Soft ? 1f : Mathf.Clamp01(since / .18f + .1f)); Box(x + 28f, yy + 42f, w - 56f, 8f, new Color(0f, 0f, 0f, .12f)); Box(x + 28f, yy + 42f, (w - 56f) * Mathf.Max(.03f, k), 8f, Red);
            }
            // The person and the machine together.
            float my = y + 442f; Box(x, my, w, 248f, DriverColors[driver % DriverColors.Length], 6f); Say("WITH " + d.@short.ToUpper() + " DRIVING", x + 28f, my + 14f, w, 38f, White);
            int stop = Mathf.RoundToInt(car.test600 + d.ExtraStopFeet), extra = stop - Mathf.RoundToInt(car.test600);
            float hh = Say(extra >= 4 ? $"Stops from 60 in {stop} ft: {extra} more than the car needs" : $"Stops from 60 in {stop} ft: as good as the car gets", x + 28f, my + 66f, w - 50f, 27f, White, -1, true, true);
            hh += 6f + Say(Pairing(d, car), x + 28f, my + 72f + hh, w - 50f, 27f, White, -1, true, true); Say($"${d.wallet:0} in the wallet, {d.startFuel * 100f:0}% of a tank", x + 28f, my + 80f + hh, w - 50f, 27f, White, -1, true, true);

            // What to drive, and its color.
            float tw = 184f, ty = 800f + In(.1f, 500f); if (row == 0) Box(76f, ty - 14f, (tw + 10f) * Vehicles.Length + 18f, 96f, new Color(1f, 1f, 1f, .12f), 6f);
            for (int i = 0; i < Vehicles.Length; i++)
            {
                bool on = i == vehicle; float bx = 90f + i * (tw + 10f); int me = i; Spot(bx, ty, tw, 68f, click => { if (!click) return; row = 0; if (vehicle != me) { vehicle = me; ShowVehicle(); Moved(); } else Pick(); });
                Box(bx, ty, tw, 68f, on ? Orange : new Color(.02f, .02f, .035f, .85f), 5f); Say(ShortNames[i], bx, ty + 15f, tw, 31f, on ? Ink : White, 0);
            }
            float sw = 88f, sy = 904f + In(.14f, 500f); if (row == 1) Box(76f, sy - 14f, (sw + 9f) * CarPaint.Colors.Length + 20f, 96f, new Color(1f, 1f, 1f, .12f), 6f);
            for (int i = 0; i < CarPaint.Colors.Length; i++)
            {
                bool on = i == paint; float bx = 90f + i * (sw + 9f); int me = i; Spot(bx, sy, sw, 68f, click => { if (!click) return; row = 1; if (paint != me) { paint = me; ShowVehicle(); Moved(); } });
                var col = CarPaint.Colors[i].color; Box(bx, sy, sw, 68f, (col ?? new Color(.3f, .32f, .35f)).gamma, 5f); if (!col.HasValue) Say("STOCK", bx, sy + 19f, sw, 25f, White, 0); if (on) Frame(bx - 4f, sy - 4f, sw + 8f, 76f, White, 5f, 7f);
            }
            Say(CarPaint.Colors[paint].name, 1290f + In(.14f, 700f), sy + 14f, 560f, 40f, White, -1, false, false, 3f);
            Help("LEFT / RIGHT  CHOOSE        UP / DOWN  VEHICLE OR PAINT        ENTER  GET ON THE ROAD        ESC  BACK");
        }

        static readonly string[] ShortNames = { "SEDAN", "SPORT", "MUSCLE", "PICKUP", "SPORT BIKE", "CRUISER" };
        static readonly string[] Blurb = { "Nobody has ever looked at it twice", "Quick, quiet, and quicker than it looks", "Loud enough to be its own warning", "Tall, heavy, and in no hurry to turn", "Two wheels, no seat belt, no excuses", "Low, loud and comfortable" };

        static string Pairing(DriverSheet d, CarHandling c)
        {
            bool quick = c.test060 < 5f, bike = c.maxLean > 0f;
            if (bike && d.need == "phone") return "Reading a phone on a motorcycle. Think about that.";
            if (bike && d.need == "tired") return "There is no nodding off on a motorcycle twice.";
            if (bike && d.need == "none") return "He hasn't ridden since 1978. It's fine.";
            if (d.need == "mirror") return bike ? "No mirror worth using, and a helmet. She hates it already." : quick ? "She looks right in it, and she knows." : "It has a mirror. It will do.";
            if (d.need == "thrill") return quick ? "This is exactly what everyone was afraid of." : "It won't go fast enough to keep Nico happy for long.";
            if (d.need == "smoke") return quick ? "A fast car with a warrant in it draws eyes." : "Plain car, plain driver. Nobody looks twice.";
            if (d.need == "none") return quick ? "More car than he will ever use." : "They were made for each other.";
            if (d.need == "temper") return quick ? "Enough power to act on it." : "Not enough power to get around people. That won't help.";
            if (d.need == "tired") return c.id == "pickup" ? "Feels like home, minus thirteen gears." : "Too comfortable. Watch the eyelids.";
            return quick ? "At this speed two seconds on the phone is a football field." : "Easy to drive, which leaves a hand for the phone.";
        }

        void DrawGo()
        {
            float t = T - pageAt; if (t < .28f || t > GoLength - .35f) return;
            var d = Driver; bool free = scenario == 1;
            Say(d.name, 0f, 330f, 1920f, 130f, White, 0); Box(560f, 486f, 800f * Mathf.Clamp01((t - .28f) / .2f), 8f, Orange);
            if (t > .62f) Say(Trucking ? "MIAMI FREIGHT YARD" : free ? "NOWHERE TO BE" : "MIAMI  →  FORT LAUDERDALE", 0f, 510f, 1920f, 72f, Yellow, 0);
            if (t > .96f) Say(Cannoning ? "The clock starts when you move." : d.stop != null && d.standing != "clean" ? "Try not to get pulled over." : "Drive safe.", 0f, 620f, 1920f, 38f, Grey, 0, true);
            if (!ghost) { int beat = t > .96f ? 3 : t > .62f ? 2 : 1; if (beat != goBeat) { goBeat = beat; if (beat > 1) { hits.PlayOneShot(ArcadeSounds.Count, .9f); punch = Mathf.Max(punch, .45f); } } }
        }
        int goBeat;

        /// <summary>The radio's volume as the dashboard counts it, 0 to 30, with arrows since left and right change it.</summary>
        static string Loudness(CarRadio r) => "RADIO VOLUME:  " + (r == null ? "NO RADIO" : r.On ? "<  " + Mathf.RoundToInt(r.Volume * 30f) + " OF 30  >" : "OFF");

        void DrawPause()
        {
            Say("PAUSED", 0f, 210f, 1920f, 150f, White, 0, false, false, 5f); string[] names = { "KEEP DRIVING", "PLAYSTYLE", "START OVER", "BACK TO THE TITLE" };
            for (int i = 0; i < 4; i++)
            {
                bool on = i == pauseItem; float y = 384f + i * 100f, w = Wide(names[i], 72f) + 90f; int me = i; Spot(960f - w / 2f, y, w, 92f, click => { if (pauseItem != me) { pauseItem = me; Moved(); } if (click) Pick(); });
                if (on) Box(960f - w / 2f, y, w, 92f, Orange, 5f); Say(names[i], 0f, y + 2f, 1920f, 72f, on ? Ink : White, 0, false, false, on ? 0f : 3f);
            }
            string[] set = { "RADIO WORDS ON SCREEN:  " + new[] { "OFF", "TRAFFIC NEWS", "EVERYTHING" }[CarRadio.Captions], "MY MUSIC:  " + (CarRadio.StreamSafe ? "HIDDEN, SAFE FOR STREAMING" : "ON THE DIAL"), "GRAPHICS:  " + GfxQuality.Names[GfxQuality.Level], Loudness(car.Radio) };
            for (int i = 0; i < 4; i++)
            {
                bool on = pauseItem == i + 4; float y = 790f + i * 56f, w = Wide(set[i], 36f) + 60f; int me = i + 4; Spot(960f - w / 2f, y, w, 54f, click => { if (pauseItem != me) { pauseItem = me; Moved(); } if (click) Pick(); });
                if (on) Box(960f - w / 2f, y, w, 54f, Orange, 4f); Say(set[i], 0f, y + 4f, 1920f, 36f, on ? Ink : White, 0, false, false, on ? 0f : 2f);
            }
            Help("UP / DOWN  CHOOSE        ENTER  SELECT        ESC  KEEP DRIVING");
        }
    }
}
