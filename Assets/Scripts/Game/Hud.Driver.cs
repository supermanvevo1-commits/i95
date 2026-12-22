using UnityEngine;

namespace SurviveI95.Game
{
    /// <summary>The driver on screen (7b.3): a chip under the trip's strip with their name and what they need, the phone
    /// coming up when they look at it, the lighter's glow, and their eyelids.</summary>
    public partial class Hud
    {
        Texture2D fade;
        void DrawDriver()
        {
            var life = car.Life; var mind = life != null ? life.Mind : null;
            if (mind == null || car.Trip != null && car.Trip.Arrived) return;
            float s = scale, W = Screen.width, H = Screen.height;

            // Eyes on the phone or the lighter: the road above goes dark and small.
            if (life.EyesDown > .01f)
            {
                float k = Mathf.SmoothStep(0f, 1f, life.EyesDown);
                if (fade == null) { fade = new Texture2D(1, 64) { wrapMode = TextureWrapMode.Clamp }; for (int i = 0; i < 64; i++) fade.SetPixel(0, i, new Color(0f, 0f, 0f, Mathf.Lerp(.28f, .7f, Mathf.SmoothStep(0f, 1f, (i / 63f - .2f) / .6f)))); fade.Apply(); }
                var keepC = GUI.color; GUI.color = new Color(1f, 1f, 1f, k); GUI.DrawTexture(new Rect(0, 0, W, H), fade); GUI.color = keepC;
                if (life.Who.need == "phone") DrawPhone(life, k, s, W, H);
                if (life.LooksUp) DrawVisor(life, k, s, W);
            }
            if (mind.Busy > 0f && life.Who.need == "smoke")
            {
                // The flame, then the ember.
                float flick = mind.BusyShare < .3f ? .26f + .08f * Mathf.PerlinNoise(Time.time * 14f, 0f) : .05f;
                var keep = GUI.color; GUI.color = new Color(1f, .55f, .15f, flick); GUI.DrawTexture(new Rect(W * .28f, H * .5f, W * .44f, H * .75f), soft); GUI.color = keep;
            }

            // The chip.
            string name = life.Who.@short.ToUpper(), need = life.Who.needName;
            bool any = !string.IsNullOrEmpty(need); float level = Mathf.Clamp01(mind.Level);
            bool asking = mind.Asking, own = mind.Busy > 0f && mind.OnTheirOwn;
            string say = own ? OwnWords(life.Who.need) : mind.Busy > 0f ? BusyWords(life.Who.need) : asking ? HowTo(life.Who.need) : "";
            float nw = small.CalcSize(new GUIContent(name)).x, dw = any ? tiny.CalcSize(new GUIContent(need)).x : 0f, sw = say == "" ? 0f : small.CalcSize(new GUIContent(say)).x + 16f * s;
            float bar = any ? 84f * s : 0f, pad = 14f * s, h = 30f * s, w = pad * 2f + nw + (any ? dw + bar + 24f * s : 0f) + sw;
            float beat = asking ? .5f + .5f * Mathf.Sin(Time.time * 7f) : 0f;
            var r = new Rect((W - w) / 2f, 56f * s, w, h);
            Panel(r, own ? new Color(.62f, .08f, .05f, .9f) : Color.Lerp(ChipColor, new Color(.5f, .18f, .04f, .85f), beat), 8f * s);
            float x = r.x + pad;
            Text(new Rect(x, r.y, nw, h), name, small, SubtitleName); x += nw + 14f * s;
            if (any)
            {
                Text(new Rect(x, r.y, dw, h), need, tiny, Dim, false); x += dw + 10f * s;
                Fill(new Rect(x, r.y + 11f * s, bar, 8f * s), new Color(1f, 1f, 1f, .15f));
                Fill(new Rect(x, r.y + 11f * s, bar * level, 8f * s), level >= 1f ? Accent : Color.Lerp(CruiseGreen, LimitAmber, level)); x += bar;
            }
            if (say != "") Text(new Rect(x + 14f * s, r.y, sw, h), say, small, Ink);

            // Eyelids: shut from above and below, over everything.
            if (life.EyesShut > .01f)
            {
                float k = Mathf.SmoothStep(0f, 1f, life.EyesShut);
                Fill(new Rect(0, 0, W, H * .56f * k), Color.black); Fill(new Rect(0, H - H * .5f * k, W, H * .5f * k), Color.black);
                Fill(new Rect(0, 0, W, H), new Color(0f, 0f, 0f, .7f * k));
            }
        }

        static string HowTo(string need) => need == "mirror" ? "T  ·  CHECK IT" : need == "phone" ? "T  ·  LOOK AT IT" : need == "tired" ? "T  ·  COFFEE" : need == "smoke" ? "T  ·  LIGHT ONE" : need == "thrill" ? "GO FAST" : need == "temper" ? "HOLD THE HORN" : "";
        static string BusyWords(string need) => need == "mirror" ? "TOUCHING UP" : need == "phone" ? "READING" : need == "tired" ? "ONE HAND ON THE WHEEL" : need == "smoke" ? "ONE HAND ON THE WHEEL" : "";
        static string OwnWords(string need) => need == "mirror" || need == "phone" ? "LOOKING ANYWAY" : need == "tired" ? "ASLEEP" : need == "thrill" ? "FLOORING IT" : need == "temper" ? "ON THE HORN" : "";

        void Fill(Rect r, Color c) { var keep = GUI.color; GUI.color = c; GUI.DrawTexture(r, white); GUI.color = keep; }

        // Her own face in the visor's mirror, coming down over the top of the road.
        void DrawVisor(DriverLife life, float k, float s, float W)
        {
            if (visorFace == null) visorFace = Resources.Load<Texture2D>("Menu/" + life.Who.id);
            float w = 620f * s, h = 250f * s, x = (W - w) / 2f, y = 96f * s - (h + 110f * s) * (1f - k);
            Panel(new Rect(x - 46f * s, y - 30f * s, w + 92f * s, h + 60f * s), new Color(.2f, .19f, .18f, 1f), 26f * s); Panel(new Rect(x, y, w, h), new Color(.42f, .5f, .56f, 1f), 10f * s);
            if (visorFace != null) GUI.DrawTextureWithTexCoords(new Rect(x + w * .5f - 225f * s, y, 450f * s, h), visorFace, new Rect(1f, .4f, -1f, .444f)); // a mirror: left is right
        }
        Texture2D visorFace;

        void DrawPhone(DriverLife life, float k, float s, float W, float H)
        {
            float w = 360f * s, h = 470f * s, x = W * .5f + 60f * s, y = H - (h - 40f * s) * k;
            Panel(new Rect(x - 10f * s, y - 10f * s, w + 20f * s, h + 60f * s), new Color(.02f, .02f, .025f, 1f), 44f * s);
            Panel(new Rect(x, y, w, h + 40f * s), new Color(.09f, .11f, .15f, 1f), 34f * s);
            Text(new Rect(x, y + 14f * s, w, 26f * s), car.Trip != null ? car.Trip.Now : "", tiny, Dim, false);
            Text(new Rect(x, y + 48f * s, w, 34f * s), life.TextFrom, label, Ink, false);
            var st = new GUIStyle(notice) { fontSize = Mathf.RoundToInt(27f * s), alignment = TextAnchor.UpperLeft };
            float th = st.CalcHeight(new GUIContent(life.TextSays), w - 84f * s);
            Panel(new Rect(x + 22f * s, y + 100f * s, w - 44f * s, th + 32f * s), new Color(.2f, .24f, .31f, 1f), 20f * s);
            Text(new Rect(x + 42f * s, y + 116f * s, w - 84f * s, th), life.TextSays, st, Ink, false);
            float dots = Mathf.Repeat(Time.time * 2.4f, 3f);
            for (int i = 0; i < 3; i++) Panel(new Rect(x + (40f + i * 18f) * s, y + 158f * s + th, 10f * s, 10f * s), new Color(.7f, .76f, .85f, (int)dots == i ? 1f : .35f), 5f * s);
        }
    }
}
