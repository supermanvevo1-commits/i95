using System.Collections.Generic;
using UnityEngine;

namespace SurviveI95.Game
{
    /// <summary>Paint (7b.4): finds a model's painted panels by the names the model builders give them and colors them.
    /// Each material remembers how it came, so the original color can be put back.</summary>
    public static class CarPaint
    {
        public static readonly (string name, Color? color)[] Colors =
        {
            ("AS IT CAME", null), ("SALT WHITE", new Color(.86f, .87f, .87f)), ("ASPHALT", new Color(.03f, .032f, .036f)), ("PRIMER GRAY", new Color(.3f, .31f, .33f)),
            ("BRAKE LIGHT", new Color(.55f, .02f, .03f)), ("INTERSTATE", new Color(.03f, .12f, .45f)), ("CONE ORANGE", new Color(.85f, .2f, .02f)), ("TAXI", new Color(.85f, .5f, .02f)),
            ("EXIT GREEN", new Color(.02f, .26f, .14f)), ("BISCAYNE", new Color(.02f, .42f, .46f)), ("OCEAN DRIVE", new Color(.72f, .1f, .32f)), ("LAST CALL", new Color(.17f, .03f, .3f)),
        };

        class Was { public Color color; public Texture tex; public string prop, texProp; }
        static readonly Dictionary<Material, Was> was = new Dictionary<Material, Was>();

        internal static bool Painted(Renderer r, Material m)
        {
            if (m == null) return false;
            string n = m.name.ToLowerInvariant();
            return n.StartsWith("paint") || n.StartsWith("carpaint") || n.Contains("paint_color") || (r.name.Contains("_body_") && !n.Contains("glass") && !n.Contains("window") && !n.Contains("light"));
        }

        /// <summary>Colors every painted panel under this object. Null puts back what it came with.</summary>
        public static int Apply(Transform root, Color? c)
        {
            if (!Application.isPlaying) return 0;
            int n = 0;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                bool any = false; foreach (var m in r.sharedMaterials) if (Painted(r, m)) any = true;
                if (!any) continue;
                foreach (var m in r.materials) // copies of its own, so traffic and the saved model keep theirs
                {
                    if (!Painted(r, m)) continue;
                    if (!was.TryGetValue(m, out var w))
                    {
                        w = new Was { prop = m.HasProperty("baseColorFactor") ? "baseColorFactor" : "_BaseColor", texProp = m.HasProperty("baseColorTexture") ? "baseColorTexture" : "_BaseMap" };
                        if (!m.HasProperty(w.prop)) continue;
                        w.color = m.GetColor(w.prop); w.tex = m.HasProperty(w.texProp) ? m.GetTexture(w.texProp) : null; was[m] = w;
                    }
                    m.SetColor(w.prop, c ?? w.color);
                    if (w.tex != null) m.SetTexture(w.texProp, c.HasValue ? null : w.tex); // a painted-on color would mix with the new one
                    n++;
                }
            }
            return n;
        }
    }
}
