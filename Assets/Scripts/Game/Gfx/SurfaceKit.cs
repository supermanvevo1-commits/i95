using System.Collections.Generic;
using UnityEngine;

namespace SurviveI95.Game
{
    /// <summary>
    /// Everything the game's own surface shader (Resources/Shaders/I95Surface.hlsl) needs that is made in code: a small 3D
    /// picture of procedural noise, the table of how light spreads in skin, and the switch from a model's own materials to
    /// ours. Nothing here is a downloaded picture.
    /// </summary>
    public static class SurfaceKit
    {
        static readonly int NoiseId = Shader.PropertyToID("_I95Noise"), LutId = Shader.PropertyToID("_I95SkinLut"), GfxId = Shader.PropertyToID("_I95Gfx"), GrainId = Shader.PropertyToID("_SpecColor"), WetId = Shader.PropertyToID("_Parallax"), RimId = Shader.PropertyToID("_DetailAlbedoMapScale");
        static Texture3D noise; static Texture2D lut; static Shader surface;

        /// <summary>For comparing with and without: noise, rim light, skin scattering, car paint (1 on, 0 off).</summary>
        public static Vector4 Parts = Vector4.one;
        public static Shader Surface => surface != null ? surface : surface = Resources.Load<Shader>("Shaders/Surface");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        public static void Ready()
        {
            if (noise == null) noise = MakeNoise();
            if (lut == null) lut = MakeSkinTable();
            Shader.SetGlobalTexture(NoiseId, noise); Shader.SetGlobalTexture(LutId, lut); Shader.SetGlobalVector(GfxId, Parts);
        }

        public static void Show(Vector4 parts) { Parts = parts; Ready(); }

        // ---------------------------------------------------------------- noise

        const int N = 64;

        /// <summary>Gradient noise in three sizes (8, 16 and 32 cells to the tile) that repeats without a seam. Red, green and blue
        /// hold which way it slopes and alpha its height, so one look gives both a bump and a value. The smaller copies Unity
        /// makes of it fade to flat, so far-off surfaces go smooth instead of sparkling.</summary>
        static Texture3D MakeNoise()
        {
            var v = new float[N * N * N];
            Octave(v, 8, .55f, 11); Octave(v, 16, .3f, 23); Octave(v, 32, .15f, 37);
            float max = 0f; foreach (float x in v) max = Mathf.Max(max, Mathf.Abs(x)); for (int i = 0; i < v.Length; i++) v[i] /= max;
            var px = new Color32[v.Length]; float At(int x, int y, int z) => v[(z & N - 1) * N * N + (y & N - 1) * N + (x & N - 1)];
            byte B(float f) => (byte)Mathf.Clamp(Mathf.RoundToInt((f * .5f + .5f) * 255f), 0, 255);
            for (int z = 0, i = 0; z < N; z++) for (int y = 0; y < N; y++) for (int x = 0; x < N; x++, i++)
                px[i] = new Color32(B((At(x + 1, y, z) - At(x - 1, y, z)) * 1.6f), B((At(x, y + 1, z) - At(x, y - 1, z)) * 1.6f), B((At(x, y, z + 1) - At(x, y, z - 1)) * 1.6f), B(v[i]));
            var t = new Texture3D(N, N, N, TextureFormat.RGBA32, true) { name = "I95Noise", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, hideFlags = HideFlags.HideAndDontSave };
            t.SetPixels32(px); t.Apply(true, true); return t;
        }

        static void Octave(float[] v, int cells, float weight, int seed)
        {
            var rnd = new System.Random(seed); var g = new Vector3[cells * cells * cells];
            for (int i = 0; i < g.Length; i++) { float z = (float)rnd.NextDouble() * 2f - 1f, a = (float)rnd.NextDouble() * Mathf.PI * 2f, r = Mathf.Sqrt(1f - z * z); g[i] = new Vector3(r * Mathf.Cos(a), r * Mathf.Sin(a), z); }
            int size = N / cells;
            // The same few positions inside a cell come up again and again, so their weights are worked out once.
            var f = new float[size]; var e = new float[size]; for (int i = 0; i < size; i++) { f[i] = (i + .5f) / size; e[i] = f[i] * f[i] * f[i] * (f[i] * (f[i] * 6f - 15f) + 10f); }
            for (int z = 0, i = 0; z < N; z++) for (int y = 0; y < N; y++) for (int x = 0; x < N; x++, i++)
            {
                int cx = x / size, cy = y / size, cz = z / size, ix = x % size, iy = y % size, iz = z % size; float s = 0f;
                for (int k = 0; k < 8; k++)
                {
                    int dx = k & 1, dy = k >> 1 & 1, dz = k >> 2; var q = g[(cz + dz) % cells * cells * cells + (cy + dy) % cells * cells + (cx + dx) % cells];
                    s += (q.x * (f[ix] - dx) + q.y * (f[iy] - dy) + q.z * (f[iz] - dz)) * (dx == 0 ? 1f - e[ix] : e[ix]) * (dy == 0 ? 1f - e[iy] : e[iy]) * (dz == 0 ? 1f - e[iz] : e[iz]);
                }
                v[i] += s * weight;
            }
        }

        // ---------------------------------------------------------------- skin

        // How far red, green and blue light travel in skin before leaving it, as six soft spots of light of growing size
        // (widths in mm squared, weights per color): measured by d'Eon and Luebke, "Advanced Techniques for Realistic Real-Time Skin Rendering".
        static readonly float[] Spot = { .0064f, .0484f, .187f, .567f, 1.99f, 7.41f };
        static readonly Vector3[] Share = { new Vector3(.233f, .455f, .649f), new Vector3(.1f, .336f, .344f), new Vector3(.118f, .198f, 0f), new Vector3(.113f, .007f, .007f), new Vector3(.358f, .004f, 0f), new Vector3(.078f, 0f, 0f) };

        /// <summary>Across: how squarely light falls on the skin. Up: how tightly the skin bends there (from flat to a 1 cm bend, like the side
        /// of a nose). Each point adds up the light leaving there that came in all around the bend.</summary>
        static Texture2D MakeSkinTable()
        {
            const int W = 64, H = 32, Steps = 72; var px = new Color[W * H];
            for (int y = 0; y < H; y++)
            {
                float radius = 10f / Mathf.Max(.02f, (y + .5f) / H); // mm
                float reach = Mathf.Min(Mathf.PI, 9f / radius); // light doesn't travel past about 9 mm
                var w = new Vector3[Steps]; var total = Vector3.zero;
                for (int i = 0; i < Steps; i++)
                {
                    float a = ((i + .5f) / Steps * 2f - 1f) * reach, d = 2f * radius * Mathf.Sin(Mathf.Abs(a) * .5f); var r = Vector3.zero;
                    for (int k = 0; k < Spot.Length; k++) r += Share[k] * (Mathf.Exp(-d * d / (2f * Spot[k])) / Mathf.Sqrt(Spot[k]));
                    w[i] = r; total += r;
                }
                for (int x = 0; x < W; x++)
                {
                    float at = Mathf.Acos(Mathf.Clamp((x + .5f) / W * 2f - 1f, -1f, 1f)); var s = Vector3.zero;
                    for (int i = 0; i < Steps; i++) s += w[i] * Mathf.Max(0f, Mathf.Cos(at + ((i + .5f) / Steps * 2f - 1f) * reach));
                    px[y * W + x] = new Color(s.x / total.x, s.y / total.y, s.z / total.z, 1f);
                }
            }
            var t = new Texture2D(W, H, TextureFormat.RGBAHalf, false, true) { name = "I95SkinTable", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            t.SetPixels(px); t.Apply(false, true); return t;
        }

        // ---------------------------------------------------------------- materials

        /// <summary>Noise on a surface: bump depth, tiles per meter (or per picture, on people), and how much it varies shine and color.</summary>
        public static void Grain(Material m, float bump, float freq, float shine, float color) => m.SetVector(GrainId, new Vector4(bump, freq, shine, color));

        public enum Kind { Plain, Paint, Skin, Cloth, Leather }

        static readonly Dictionary<(Material, Kind), Material> made = new Dictionary<(Material, Kind), Material>();

        /// <summary>Our version of a model's material, made once: the same color, pictures, metal and shine, under the same name.
        /// Glass, cut-out hair, lit lenses and pictures on screens are handed back as they are.</summary>
        public static Material From(Material m, Kind kind)
        {
            if (m == null || Surface == null) return m;
            if (m.shader == Surface) return m;
            if (made.TryGetValue((m, kind), out var done) && done != null) return done;
            bool gltf = m.HasProperty("baseColorFactor"), lit = m.shader.name == "Universal Render Pipeline/Lit";
            if (!gltf && !lit || m.renderQueue > 2400 || m.IsKeywordEnabled("_ALPHATEST_ON") || m.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT")) return m;
            if (gltf && m.HasProperty("emissiveFactor") && m.GetColor("emissiveFactor").maxColorComponent > .001f) return m;
            if (lit && m.IsKeywordEnabled("_EMISSION")) return m;
            Ready();
            var o = new Material(Surface) { name = m.name.Replace(" (Instance)", ""), enableInstancing = m.enableInstancing, hideFlags = HideFlags.DontSave };
            if (lit) { o.CopyPropertiesFromMaterial(m); o.shader = Surface; o.enableInstancing = m.enableInstancing; o.SetFloat(RimId, 0f); o.SetFloat(WetId, 0f); }
            else
            {
                float F(string n, float or) => m.HasProperty(n) ? m.GetFloat(n) : or;
                bool Pic(string from, string to) { if (!m.HasProperty(from) || m.GetTexture(from) == null) return false; o.SetTexture(to, m.GetTexture(from)); return true; }
                var c = m.GetColor("baseColorFactor"); c.a = 1f; o.SetColor("_BaseColor", c);
                if (Pic("baseColorTexture", "_BaseMap"))
                {
                    // glTFast keeps a picture's scale, turn and shift apart; only a plain scale and shift carries over.
                    if (m.HasProperty("baseColorTexture_ST")) { var st = m.GetVector("baseColorTexture_ST"); o.SetTextureScale("_BaseMap", new Vector2(st.x, st.y)); o.SetTextureOffset("_BaseMap", new Vector2(st.z, st.w)); }
                    else { o.SetTextureScale("_BaseMap", m.GetTextureScale("baseColorTexture")); o.SetTextureOffset("_BaseMap", m.GetTextureOffset("baseColorTexture")); }
                }
                o.SetFloat("_Metallic", F("metallicFactor", 0f)); o.SetFloat("_Smoothness", 1f - F("roughnessFactor", 1f));
                if (Pic("normalTexture", "_BumpMap")) { o.EnableKeyword("_NORMALMAP"); o.SetFloat("_BumpScale", F("normalTexture_scale", 1f)); }
                if (Pic("metallicRoughnessTexture", "_MetallicGlossMap")) { o.EnableKeyword("_METALLICSPECGLOSSMAP"); o.EnableKeyword("_GLTF_MR"); }
                if (Pic("occlusionTexture", "_OcclusionMap")) { o.EnableKeyword("_OCCLUSIONMAP"); o.SetFloat("_OcclusionStrength", F("occlusionTexture_strength", 1f)); }
                if (m.HasProperty("_Cull")) o.SetFloat("_Cull", m.GetFloat("_Cull"));
            }
            Style(o, kind); made[(m, kind)] = o; return o;
        }

        /// <summary>The noise, rim and coat each kind of surface wears.</summary>
        public static void Style(Material o, Kind kind)
        {
            switch (kind)
            {
                case Kind.Paint:
                    // Metal flakes under a clear coat: the color loses a little shine of its own and the coat brings it back sharper.
                    o.EnableKeyword("_NOISE_OBJECT"); o.EnableKeyword("_KIND_PAINT"); Grain(o, .008f, 4f, .02f, .02f);
                    o.SetFloat("_Metallic", Mathf.Clamp(o.GetFloat("_Metallic"), .28f, .6f)); o.SetFloat("_Smoothness", Mathf.Clamp(o.GetFloat("_Smoothness"), .45f, .66f));
                    o.SetFloat("_ClearCoatMask", 1f); o.SetFloat("_ClearCoatSmoothness", .95f); o.SetFloat(RimId, .25f); o.SetFloat(WetId, .5f); break;
                case Kind.Skin: o.EnableKeyword("_NOISE_UV"); o.EnableKeyword("_KIND_SKIN"); Grain(o, .05f, 40f, .09f, .04f); o.SetFloat(RimId, .24f); o.SetFloat(WetId, 0f); break;
                case Kind.Cloth: o.EnableKeyword("_NOISE_UV"); Grain(o, .12f, 48f, .08f, .08f); o.SetFloat(RimId, .26f); break;
                case Kind.Leather: o.EnableKeyword("_NOISE_UV"); Grain(o, .14f, 40f, .18f, .08f); o.SetFloat(RimId, .22f); break;
                default: o.EnableKeyword("_NOISE_OBJECT"); Grain(o, .05f, 4f, .12f, .05f); o.SetFloat(RimId, .12f); break;
            }
        }

        static Kind PersonKind(string n)
        {
            if (n.StartsWith("Skin") || n == "ND_Skin" || n == "ND_Head") return Kind.Skin;
            if (n.Contains("Shoe") || n.Contains("Boot") || n.Contains("Glove") || n.Contains("RiderSuit") || n.Contains("RiderPants") || n.Contains("Jacket")) return Kind.Leather;
            return Kind.Cloth;
        }

        static bool Leave(string n) => n.StartsWith("Eye") || n.StartsWith("Hair") || n.StartsWith("Brow") || n.StartsWith("Lash") || n.StartsWith("Teeth") || n.StartsWith("Whisk") || n.StartsWith("Metal") || n.StartsWith("Gold") || n.StartsWith("Visor") || n.StartsWith("Badge") || n.StartsWith("Glasses")
            || n == "ND_Eye" || n == "ND_Cornea" || n == "ND_HairCut" || n == "ND_Brows" || n == "ND_Lashes" || n == "ND_Teeth" || n == "ND_Metal" || n.EndsWith("_Button") || n == "Nothing";

        /// <summary>A person: skin that scatters light, clothes and leather with a grain, a rim of light on all of it.</summary>
        public static void DressPerson(Transform root) => Dress(root, (r, m) => { string n = m.name.Replace(" (Instance)", ""); return Leave(n) ? (Kind?)null : PersonKind(n); });

        /// <summary>A car or a bike: painted panels get flakes and a clear coat, the rest a little unevenness.</summary>
        public static void DressCar(Transform root) => Dress(root, (r, m) => { string n = m.name.ToLowerInvariant(); return n.Contains("mirror") || n.Contains("gauge") || n.Contains("screen") || n.Contains("light") || n.Contains("klosz") || n.Contains("glass") || n.Contains("window") ? (Kind?)null : Coated(r.name, n) ? Kind.Paint : Kind.Plain; });

        /// <summary>Painted metal outside the cabin: trim, seals and the parts inside stay plain, or the cabin would mirror the sky.</summary>
        static bool Coated(string part, string mat) => (mat.Contains("paint") || mat == "gloss") && !part.Contains("interior") && !part.Contains("furniture") && !part.Contains("dashboard") && !part.Contains("steering");

        static void Dress(Transform root, System.Func<Renderer, Material, Kind?> pick)
        {
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;
                var ms = r.sharedMaterials; bool any = false;
                for (int i = 0; i < ms.Length; i++)
                {
                    if (ms[i] == null) continue; var k = pick(r, ms[i]); if (k == null) continue;
                    var to = From(ms[i], k.Value); if (to != ms[i]) { ms[i] = to; any = true; }
                }
                if (any) r.sharedMaterials = ms;
            }
        }
    }
}
