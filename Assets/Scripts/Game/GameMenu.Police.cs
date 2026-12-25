using UnityEngine;

namespace SurviveI95.Game
{
    /// <summary>
    /// Red and blue on the title while the song's sirens sound. The times were measured from the song itself: a yelp sweeping
    /// 650 to 1000 Hz every 0.408 s, from the moment the band comes in until the first verse, and nowhere else. Each yelp is
    /// red, then blue, so either color comes round 2.45 times a second (under the three that can trouble people). The gentle
    /// setting fades slowly between them instead.
    /// </summary>
    public partial class GameMenu
    {
        const float SirenFrom = 7.09f, SirenEvery = .408f; const int Yelps = 65;
        static readonly Color CopRed = new Color(1f, .04f, .06f), CopBlue = new Color(.05f, .2f, 1f);
        Light redLamp, blueLamp; Texture2D glow; float red, blue;

        void BuildPolice()
        {
            Light Lamp(string name, Color c)
            {
                var l = new GameObject(name).AddComponent<Light>(); l.transform.SetParent(transform, false); l.type = LightType.Point; l.color = c;
                l.range = 42f; l.intensity = 0f; l.shadows = LightShadows.None; l.renderMode = LightRenderMode.ForcePixel; l.enabled = false; return l;
            }
            redLamp = Lamp("SirenRed", CopRed); blueLamp = Lamp("SirenBlue", CopBlue);
            // Strongest at the left edge's middle, gone well before the logo.
            glow = new Texture2D(64, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++)
            {
                float dx = x / 63f, dy = (y / 63f - .5f) * 1.5f, k = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy)); glow.SetPixel(x, y, new Color(1f, 1f, 1f, k * k * (3f - 2f * k)));
            }
            glow.Apply();
        }

        /// <summary>How bright each color is at this moment of the song.</summary>
        static void SirenAt(float time, bool gentle, out float r, out float b)
        {
            r = b = 0f; float t = (time - SirenFrom) / SirenEvery; if (t < 0f || t >= Yelps) return;
            if (gentle) { float w = .5f + .5f * Mathf.Cos(t * Mathf.PI / 4f), ends = Mathf.Clamp01(t / 3f) * Mathf.Clamp01((Yelps - t) / 3f); r = .4f * w * ends; b = .4f * (1f - w) * ends; return; }
            float p = t - Mathf.Floor(t); r = Pulse(p); b = Pulse(p - .5f);
        }
        // Up at once, held, then dying away, inside half a yelp.
        static float Pulse(float p) => p < 0f || p > .5f ? 0f : Mathf.Clamp01(p / .04f) * (1f - Mathf.SmoothStep(0f, 1f, (p - .2f) / .3f));

        void PoliceLights()
        {
            red = blue = 0f; bool road = Now == Page.Title || Now == Page.Mode || Now == Page.Scenario;
            if (road && music != null && music.isPlaying && music.clip != null) SirenAt((float)music.timeSamples / music.clip.frequency, Soft, out red, out blue);
            if (redLamp == null) return;
            // As from a patrol car close behind: its light runs up the road, the wall and the traffic.
            var t = car.transform; redLamp.transform.position = t.TransformPoint(-2.2f, 3.4f, -6f); blueLamp.transform.position = t.TransformPoint(2.2f, 3.4f, -6f);
            redLamp.intensity = red * SirenPower; blueLamp.intensity = blue * SirenPower * 1.5f; redLamp.enabled = red > .004f; blueLamp.enabled = blue > .004f;
        }
        const float SirenPower = 620f;

        /// <summary>The spill at the edges of the screen, red from the left and blue from the right; fainter behind the menus.</summary>
        void DrawPolice()
        {
            if (red + blue < .004f || glow == null) return;
            float w = Screen.width * .46f, h = Screen.height * 1.3f, y = -Screen.height * .15f, k = Now == Page.Title ? .5f : .25f;
            GUI.DrawTexture(new Rect(0f, y, w, h), glow, ScaleMode.StretchToFill, true, 0f, new Color(CopRed.r, CopRed.g, CopRed.b, red * k), 0f, 0f);
            GUI.DrawTextureWithTexCoords(new Rect(Screen.width - w, y, w, h), GlowBlue(blue * k), new Rect(1f, 0f, -1f, 1f), true);
            GUI.color = Color.white;
        }
        Texture GlowBlue(float a) { GUI.color = new Color(CopBlue.r, CopBlue.g, CopBlue.b, a); return glow; }
    }
}
