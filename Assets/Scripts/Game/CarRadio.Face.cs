using System.Collections.Generic;
using SurviveI95.Sim;
using UnityEngine;

namespace SurviveI95.Game
{
    /// <summary>What the radio puts on the dashboard's screen (DashScreen): the station large, a strip under the phone's map, or the list.</summary>
    public partial class CarRadio : IDashRadio
    {
        static readonly Color MineColor = new Color(.36f, .78f, .52f);
        /// <summary>One station as the screen and the HUD show it.</summary>
        public struct Shown { public string Dial, Band, Name, Title, Under, Genre; public Color Color; public float Progress; public bool Talking; public Texture2D Art; }
        static readonly Dictionary<string, Texture2D> pictures = new Dictionary<string, Texture2D>();
        /// <summary>A station's round picture (Resources/RadioArt, painted by Tools/art/radio_art.py), or null.</summary>
        static Texture2D Picture(string id) { if (!pictures.TryGetValue(id, out var t)) pictures[id] = t = Resources.Load<Texture2D>("RadioArt/" + id); return t; }

        public Shown Show(int i)
        {
            if (Opening && i == Station) return new Shown { Dial = "AUX", Band = "", Name = "Your song", Genre = "Your song", Title = firstTitle, Under = firstArtist, Color = MineColor, Art = Picture("mine"), Progress = first != null && first.clip != null ? first.time / first.clip.length : 0f };
            if (i >= Sim.Stations.Count) return new Shown { Dial = "MY", Band = "MUSIC", Name = "My Music", Genre = mine.Count + (mine.Count == 1 ? " song" : " songs") + " of yours", Title = i == Station && mineTitle != "" ? mineTitle : "Your own songs", Under = i == Station ? mineArtist : "", Color = MineColor, Art = Picture("mine"), Progress = own != null && own.clip != null ? own.time / own.clip.length : 0f };
            var s = Sim.Stations[i]; ColorUtility.TryParseHtmlString(s.Def.color, out var c); var line = s.Line; string host = string.Join(" & ", s.Def.hosts);
            bool news = s.Over != null || s.Now.Kind == RadioKind.Traffic || s.Now.Kind == RadioKind.News; string title = news ? "Traffic" : s.Now.Song != null ? s.Now.Song.title : s.Now.Kind == RadioKind.Ad ? "Back in a moment" : s.Def.talkShow ? "On the air" : "On the mic"; string under = news ? "HAL, The Ninety-Five" : s.Now.Song != null ? s.Now.Song.artist : s.Now.Kind == RadioKind.Ad ? "A word from somebody" : host;
            return new Shown { Dial = s.Def.dial, Band = s.Def.band, Name = s.Def.name, Title = title, Under = under, Genre = s.Def.genre, Color = c, Art = Picture(s.Def.id), Progress = s.Now.Song != null ? Mathf.Clamp01(s.At / s.Now.Length) : 0f, Talking = line != null };
        }

        static readonly Color Ink = DashScreen.Ink, Soft = DashScreen.Soft;
        static Color Dim(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, 1f);

        // A screen is read at arm's length in a glance, so there are three sizes of letters and nothing small: the dial, the title, the rest.
        public void DrawFull(DashPaint p, Rect a)
        {
            if (Sim == null) return; float u = Mathf.Min(a.width, a.height) / 360f; if (a.width < a.height) u = a.width / 400f; int big = Px(104 * u), mid = Px(40 * u), low = Px(29 * u); float pad = 24f * u;
            if (!On) { p.Text(a, "RADIO OFF", mid, Dim(Soft, .6f), TextAnchor.MiddleCenter); return; }
            var s = Show(Station); bool upright = a.width < a.height; p.Fill(a, Dim(s.Color, .13f)); p.Fill(new Rect(a.x, a.y, a.width, 10f * u), s.Color);
            // The dial, its band small beside it, and the name of the station in its own color.
            float y = a.y + 22f * u, dial = p.Wide(s.Dial, big); p.Label(new Rect(a.x + pad, y, a.width - pad * 2f, 104f * u), s.Dial, big, Ink); p.Label(new Rect(a.x + pad + dial + 12f * u, y + 48f * u, a.width - pad * 2f - dial - 12f * u, 40f * u), s.Band, low, Soft);
            float art = !upright && s.Art != null ? 196f * u : 0f; if (art > 0f) p.Picture(new Rect(a.xMax - pad - art, a.y + 24f * u, art, art), s.Art); else if (!upright) Presets(p, new Rect(a.xMax - pad - 168f * u, y + 34f * u, 168f * u, 44f * u), u);
            y += 106f * u; p.Label(new Rect(a.x + pad, y, a.width - pad * 2f - art, 48f * u), OnMine ? s.Genre : s.Name, mid, Bright(s.Color)); y += upright ? 62f * u : 50f * u;
            // What's on: title and artist, with how far along it is. Talk gets bars that move with the voice.
            if (upright) { p.Fill(new Rect(a.x + pad, y, a.width - pad * 2f, 2f * u), new Color(1f, 1f, 1f, .14f)); y += 20f * u; }
            float words = a.width - pad * 2f - art; if (upright && p.Wide(s.Title, mid) > words) { p.Text(new Rect(a.x + pad, y, words, 100f * u), s.Title, mid, Ink); y += 48f * u; } else p.Label(new Rect(a.x + pad, y, words, 44f * u), s.Title, mid, Ink); p.Label(new Rect(a.x + pad, y + 46f * u, words, 34f * u), s.Under, low, Soft, TextAnchor.MiddleLeft, true);
            float foot = a.yMax - 50f * u; if (upright) { Presets(p, new Rect(a.x + pad, foot - 74f * u, a.width - pad * 2f, 48f * u), u); }
            Along(p, new Rect(a.x + pad, foot, a.width - pad * 2f - 120f * u, 26f * u), s, u); Loud(p, new Rect(a.xMax - pad - 104f * u, foot - 6f * u, 104f * u, 38f * u), u);
        }

        // One mark per station in its color, the one you're on filled: how many there are, and which way the next one is.
        void Presets(DashPaint p, Rect r, float u)
        {
            int n = StationCount; float gap = 8f * u, w = Mathf.Min(48f * u, (r.width - gap * (n - 1)) / n), x = r.xMax - n * w - (n - 1) * gap; for (int i = 0; i < n; i++) { var c = Show(i).Color; p.Fill(new Rect(x + i * (w + gap), r.center.y - (i == Station ? 11f : 4f) * u, w, (i == Station ? 22f : 8f) * u), i == Station ? c : Dim(c, .55f), 4f * u); }
        }

        void Along(DashPaint p, Rect r, Shown s, float u)
        {
            if (s.Talking) { for (int i = 0; i < 24; i++) { float h = r.height * (.2f + .8f * Mathf.PerlinNoise(i * .7f, Time.unscaledTime * 6f)), w = r.width / 24f; p.Fill(new Rect(r.x + i * w, r.center.y - h * .5f, w * .5f, h), Bright(s.Color)); } return; }
            var line = new Rect(r.x, r.center.y - 4f * u, r.width, 8f * u); p.Fill(line, new Color(1f, 1f, 1f, .16f), 4f * u); if (s.Progress > 0f) p.Fill(new Rect(line.x, line.y, Mathf.Max(line.height, line.width * s.Progress), line.height), Bright(s.Color), 4f * u);
        }

        // A little speaker and the number, as they show it.
        void Loud(DashPaint p, Rect r, float u)
        {
            float cy = r.center.y, x = r.x; p.Fill(new Rect(x, cy - 7f * u, 10f * u, 14f * u), Soft); p.Triangle(new Vector2(x + 6f * u, cy), new Vector2(x + 24f * u, cy - 16f * u), new Vector2(x + 24f * u, cy + 16f * u), Soft); p.Label(new Rect(x + 34f * u, r.y, r.width - 34f * u, r.height), Mathf.RoundToInt(Volume * 30f).ToString(), Px(34 * u), Ink);
        }

        public void DrawStrip(DashPaint p, Rect a)
        {
            if (Sim == null) return; float u = a.height / 72f, pad = 14f * u; if (!On) { p.Label(a, "RADIO OFF", Px(26 * u), Soft, TextAnchor.MiddleCenter); return; }
            var s = Show(Station); p.Fill(new Rect(a.x, a.y, 10f * u, a.height), s.Color); int big = Px(38 * u); float w = p.Wide(s.Dial, big); p.Label(new Rect(a.x + pad + 10f * u, a.y, w + 4f, a.height), s.Dial, big, Ink); float x = a.x + pad * 2f + 10f * u + w; bool wide = a.width - x > 300f * u;
            var r = new Rect(x + 6f * u, a.y, a.xMax - x - 6f * u - (wide ? 124f * u : pad), a.height); p.Label(new Rect(r.x, a.y + 6f * u, r.width, 32f * u), s.Title, Px(27 * u), Ink); p.Label(new Rect(r.x, a.y + 37f * u, r.width, 28f * u), s.Talking || s.Under == "" ? s.Name : s.Under, Px(23 * u), Bright(s.Color)); if (wide) Loud(p, new Rect(a.xMax - pad - 96f * u, a.y, 96f * u, a.height), u);
        }

        /// <summary>While the wheel is open the dashboard shows the station it points at: its picture, and its name if there's room.</summary>
        public void DrawList(DashPaint p, Rect a)
        {
            if (Sim == null) return; var s = Show(Pointed); bool upright = a.width < a.height; float side = Mathf.Min(a.width, a.height), u = side / 360f, art = side * (upright ? .72f : .8f); p.Fill(a, Dim(s.Color, .13f));
            var pic = upright ? new Rect(a.center.x - art * .5f, a.y + 24f * u, art, art) : new Rect(a.x + 24f * u, a.center.y - art * .5f, art, art); if (s.Art != null) p.Picture(pic, s.Art); else p.Fill(pic, s.Color, art * .5f);
            var words = upright ? new Rect(a.x + 16f * u, pic.yMax + 14f * u, a.width - 32f * u, 150f * u) : new Rect(pic.xMax + 24f * u, a.center.y - 80f * u, a.xMax - pic.xMax - 40f * u, 160f * u); var side_ = upright ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft;
            p.Label(new Rect(words.x, words.y, words.width, 78f * u), s.Dial, Px(70 * u), Ink, side_); p.Label(new Rect(words.x, words.y + 80f * u, words.width, 46f * u), s.Name, Px(36 * u), Bright(s.Color), side_);
        }

        /// <summary>The station's color as letters: lifted toward white, so it reads on a dark screen.</summary>
        static Color Bright(Color c) => Color.Lerp(c, Color.white, .28f);
        static int Px(float v) => Mathf.Max(8, Mathf.RoundToInt(v));
    }
}
