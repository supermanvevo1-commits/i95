using System.Collections.Generic;
using UnityEngine;

namespace SurviveI95.Game
{
    /// <summary>
    /// Paints a small screen inside the game: the dashboard's, or a phone's. Everything is in pixels with 0,0 at the top left,
    /// like a page: boxes with round corners, letters that wrap, and pictures (the map). Call Begin, draw, End; the picture is
    /// Texture. Nothing here knows what it is showing.
    /// </summary>
    public sealed class DashPaint
    {
        public RenderTexture Texture { get; }
        public int Width { get; }
        public int Tall { get; }
        /// <summary>The whole screen.</summary>
        public Rect Area => new Rect(0f, 0f, Width, Tall);

        /// <summary>The letters: the HUD's own fonts, set by the car as it wakes.</summary>
        public static Font Bold, Medium;
        /// <summary>Letters of this screen's own, instead of the HUD's: a heavy one and a plain one.</summary>
        public Font Heavy, Plain;
        Font Face(bool medium) => medium ? Plain != null ? Plain : Medium != null ? Medium : Bold : Heavy != null ? Heavy : Bold;

        static Material shapes, letters;
        RenderTexture was; bool open;

        public DashPaint(string name, int width, int height)
        {
            Width = width; Tall = height;
            Texture = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32) { name = name, antiAliasing = 4, useMipMap = true, autoGenerateMips = true, filterMode = FilterMode.Trilinear, anisoLevel = 4, wrapMode = TextureWrapMode.Clamp };
        }

        public void Dispose() { if (Texture != null) { Texture.Release(); Object.Destroy(Texture); } }

        /// <summary>Starts a fresh page. Leave the color out for black; a phone with round corners wants clear.</summary>
        public void Begin(Color? paper = null)
        {
            if (shapes == null)
            {
                var shader = Resources.Load<Shader>("Shaders/DashPaint");
                shapes = new Material(shader) { hideFlags = HideFlags.HideAndDontSave }; letters = new Material(shader) { hideFlags = HideFlags.HideAndDontSave }; letters.SetFloat("_Letters", 1f);
            }
            was = RenderTexture.active; RenderTexture.active = Texture; open = true;
            GL.PushMatrix(); GL.LoadPixelMatrix(0f, Width, Tall, 0f); GL.Clear(false, true, paper ?? Color.black);
        }

        public void End() { if (!open) return; open = false; GL.PopMatrix(); RenderTexture.active = was; }

        // Colors are picked by eye, as on any screen; the video card wants them linear.
        static void Tint(Color c) { if (QualitySettings.activeColorSpace == ColorSpace.Linear) { float a = c.a; c = c.linear; c.a = a; } GL.Color(c); }
        static void Point(float x, float y, float u = .5f, float v = .5f) { GL.TexCoord2(u, v); GL.Vertex3(x, y, 0f); }

        /// <summary>A box, with round corners if asked.</summary>
        public void Fill(Rect r, Color color, float radius = 0f)
        {
            if (!open || r.width <= 0f || r.height <= 0f) return;
            shapes.mainTexture = Texture2D.whiteTexture; shapes.SetPass(0);
            radius = Mathf.Min(radius, Mathf.Min(r.width, r.height) * .5f);
            if (radius < .5f) { GL.Begin(GL.QUADS); Tint(color); Point(r.xMin, r.yMin); Point(r.xMax, r.yMin); Point(r.xMax, r.yMax); Point(r.xMin, r.yMax); GL.End(); return; }
            int steps = Mathf.Clamp(Mathf.CeilToInt(radius * .6f), 4, 16); var mid = r.center; GL.Begin(GL.TRIANGLES); Tint(color); Vector2 first = default, last = default; bool any = false;
            for (int corner = 0; corner < 4; corner++)
            {
                var c = new Vector2(corner == 0 || corner == 3 ? r.xMax - radius : r.xMin + radius, corner < 2 ? r.yMax - radius : r.yMin + radius);
                for (int i = 0; i <= steps; i++)
                {
                    float a = (corner + i / (float)steps) * Mathf.PI * .5f; var at = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
                    if (any) { Point(mid.x, mid.y); Point(last.x, last.y); Point(at.x, at.y); } else { first = at; any = true; }
                    last = at;
                }
            }
            Point(mid.x, mid.y); Point(last.x, last.y); Point(first.x, first.y); GL.End();
        }

        /// <summary>A straight stroke (cracks in the glass, a slider).</summary>
        public void Line(Vector2 a, Vector2 b, float thick, Color color)
        {
            if (!open) return; var n = b - a; if (n.sqrMagnitude < .01f) return; n = new Vector2(-n.y, n.x).normalized * thick * .5f;
            shapes.mainTexture = Texture2D.whiteTexture; shapes.SetPass(0); GL.Begin(GL.QUADS); Tint(color); Point(a.x + n.x, a.y + n.y); Point(b.x + n.x, b.y + n.y); Point(b.x - n.x, b.y - n.y); Point(a.x - n.x, a.y - n.y); GL.End();
        }

        /// <summary>Three corners (a play mark, an arrow).</summary>
        public void Triangle(Vector2 a, Vector2 b, Vector2 c, Color color)
        {
            if (!open) return; shapes.mainTexture = Texture2D.whiteTexture; shapes.SetPass(0); GL.Begin(GL.TRIANGLES); Tint(color); Point(a.x, a.y); Point(b.x, b.y); Point(c.x, c.y); GL.End();
        }

        /// <summary>A picture, or the part of it that uv names (0,0 is its bottom left, as Unity counts).</summary>
        public void Picture(Rect r, Texture picture, Rect? uv = null, Color? tint = null)
        {
            if (!open || picture == null) return; var u = uv ?? new Rect(0f, 0f, 1f, 1f);
            shapes.mainTexture = picture; shapes.SetPass(0); GL.Begin(GL.QUADS); Tint(tint ?? Color.white);
            Point(r.xMin, r.yMin, u.xMin, u.yMax); Point(r.xMax, r.yMin, u.xMax, u.yMax); Point(r.xMax, r.yMax, u.xMax, u.yMin); Point(r.xMin, r.yMax, u.xMin, u.yMin); GL.End(); shapes.mainTexture = Texture2D.whiteTexture;
        }

        // ---------------------------------------------------------------- letters
        readonly List<string> lines = new List<string>();
        static float LineHeight(Font f, int size) => f.lineHeight * size / (float)Mathf.Max(1, f.fontSize);

        static float Measure(Font f, string s, int size, int from, int to)
        {
            float w = 0f; for (int i = from; i < to; i++) if (f.GetCharacterInfo(s[i], out var c, size)) w += c.advance; return w;
        }

        void Wrap(Font f, string s, int size, float width)
        {
            lines.Clear(); f.RequestCharactersInTexture(s + "…", size); int start = 0;
            while (start <= s.Length)
            {
                int hard = s.IndexOf('\n', start); if (hard < 0) hard = s.Length; int end = hard;
                if (Measure(f, s, size, start, hard) > width)
                {
                    // The last space that still fits; a word longer than the line is broken where it must be.
                    end = start; int space = -1; float w = 0f;
                    while (end < hard) { if (s[end] == ' ') space = end; if (f.GetCharacterInfo(s[end], out var c, size)) w += c.advance; if (w > width && end > start) break; end++; }
                    if (space > start && end < hard) end = space;
                }
                lines.Add(s.Substring(start, end - start).TrimEnd()); if (end >= s.Length) break; start = s[end] == ' ' || s[end] == '\n' ? end + 1 : end;
            }
        }

        /// <summary>How tall this text comes out at this size, wrapped to this width.</summary>
        public float Height(string s, int size, float width, bool medium = false) { var f = Face(medium); if (f == null || string.IsNullOrEmpty(s)) return 0f; Wrap(f, s, size, width); return lines.Count * LineHeight(f, size); }

        /// <summary>How wide this text is on one line.</summary>
        public float Wide(string s, int size, bool medium = false) { var f = Face(medium); if (f == null || string.IsNullOrEmpty(s)) return 0f; f.RequestCharactersInTexture(s, size); return Measure(f, s, size, 0, s.Length); }

        /// <summary>Text wrapped inside the box and set to the side the align says. Lines that don't fit the box are left off.</summary>
        public void Text(Rect r, string s, int size, Color color, TextAnchor align = TextAnchor.UpperLeft, bool medium = false)
        {
            var f = Face(medium); if (!open || f == null || string.IsNullOrEmpty(s)) return;
            Wrap(f, s, size, r.width); Letters(f, r, size, color, align);
        }

        /// <summary>One line, cut short with three dots if it's too long for the box.</summary>
        public void Label(Rect r, string s, int size, Color color, TextAnchor align = TextAnchor.MiddleLeft, bool medium = false)
        {
            var f = Face(medium); if (!open || f == null || string.IsNullOrEmpty(s)) return;
            f.RequestCharactersInTexture(s + "…", size);
            if (Measure(f, s, size, 0, s.Length) > r.width) { float dots = Measure(f, "…", size, 0, 1); int n = s.Length; while (n > 0 && Measure(f, s, size, 0, n) + dots > r.width) n--; s = s.Substring(0, n).TrimEnd() + "…"; }
            lines.Clear(); lines.Add(s); Letters(f, r, size, color, align);
        }

        void Letters(Font f, Rect r, int size, Color color, TextAnchor align)
        {
            float lh = LineHeight(f, size), rise = f.ascent * size / (float)Mathf.Max(1, f.fontSize); int fit = Mathf.Max(1, Mathf.FloorToInt(r.height / lh + .15f)), n = Mathf.Min(lines.Count, fit);
            int row = (int)align / 3, col = (int)align % 3; float y = row == 0 ? r.yMin : row == 1 ? r.center.y - n * lh * .5f : r.yMax - n * lh;
            letters.mainTexture = f.material.mainTexture; letters.SetPass(0); GL.Begin(GL.QUADS); Tint(color);
            for (int l = 0; l < n; l++, y += lh)
            {
                var s = lines[l]; float w = Measure(f, s, size, 0, s.Length), x = col == 0 ? r.xMin : col == 1 ? r.center.x - w * .5f : r.xMax - w; x = Mathf.Round(x); float b = Mathf.Round(y + rise);
                foreach (char ch in s)
                {
                    if (!f.GetCharacterInfo(ch, out var c, size)) continue;
                    Point(x + c.minX, b - c.maxY, c.uvTopLeft.x, c.uvTopLeft.y); Point(x + c.maxX, b - c.maxY, c.uvTopRight.x, c.uvTopRight.y); Point(x + c.maxX, b - c.minY, c.uvBottomRight.x, c.uvBottomRight.y); Point(x + c.minX, b - c.minY, c.uvBottomLeft.x, c.uvBottomLeft.y);
                    x += c.advance;
                }
            }
            GL.End();
        }
    }
}
