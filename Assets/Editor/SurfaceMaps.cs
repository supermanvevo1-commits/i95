using System.Collections.Generic;
using System.IO;
using System.Text;
using SurviveI95.Game;
using UnityEditor;
using UnityEngine;

namespace SurviveI95.EditorTools
{
    /// <summary>
    /// Bumps and shine for the scene's surfaces. Walls get a normal map and a roughness map drawn alongside their picture (the
    /// painter in FloridaSliceBuilder.CityTex.cs records how far each window, frame, door and slab stands out, and what is
    /// glass); photo surfaces use the photo set's own roughness; the rest is worked out from the picture. Then every solid
    /// material in the scene is switched to the game's own surface shader with its share of procedural noise, rim light and
    /// rain. Runs at the end of every rebuild, and on its own with the bridge's "surfaces" (no rebuild needed: the materials
    /// are changed in place).
    /// </summary>
    public static class SurfaceMaps
    {
        const string Dir = "Assets/Generated/Materials/", Photos = "Assets/ThirdParty/PolyHaven/Textures/";

        [InitializeOnLoadMethod]
        static void Start() { EditorApplication.delayCall += SurfaceKit.Ready; until = EditorApplication.timeSinceStartup + 90.0; EditorApplication.update += CatchUp; } // so edit-mode pictures have the noise too
        static double until;

        /// <summary>The scene's materials aren't in git, so a copy of the project that just got this code still wears the old surface: dress it once.</summary>
        static void CatchUp()
        {
            // When the editor opens, this code is ready before the new shader has been read in: wait for it.
            bool late = EditorApplication.timeSinceStartup > until; if (!late && (EditorApplication.isUpdating || EditorApplication.isCompiling || SurfaceKit.Surface == null)) return;
            EditorApplication.update -= CatchUp; if (EditorApplication.isPlayingOrWillChangePlaymode || Application.isBatchMode || SurfaceKit.Surface == null) return;
            var road = AssetDatabase.LoadAssetAtPath<Material>(Dir + "Asphalt.mat"); if (road == null || road.shader == SurfaceKit.Surface) return;
            Debug.Log("[Surfaces] first time in this copy: " + Paint() + "; " + Dress());
            if (GameObject.Find("DayNight") != null) Debug.Log("[Surfaces] " + LookBuilder.Relight(FloridaSliceBuilder.Look)); // the stronger bloom
        }

        // ---------------------------------------------------------------- making the maps

        /// <summary>Turns recorded heights (m) and smoothness into two pictures: name + "N" (bumps) and name + "S" (red metal, green
        /// how open a spot is to the sky, alpha smoothness).</summary>
        public static void Bake(string name, int w, int h, float[] high, float[] shine, float perMeter, float aoPerMeter = 4f, float glass = .45f)
        {
            float At(float[] v, int x, int y) => v[Mathf.Clamp(y, 0, h - 1) * w + ((x % w) + w) % w];
            // A light blur, so an edge is a bevel a couple of pixels wide and doesn't sparkle.
            var soft = new float[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
                soft[y * w + x] = (At(high, x, y) * 4f + (At(high, x - 1, y) + At(high, x + 1, y) + At(high, x, y - 1) + At(high, x, y + 1)) * 2f + At(high, x - 1, y - 1) + At(high, x + 1, y - 1) + At(high, x - 1, y + 1) + At(high, x + 1, y + 1)) / 16f;
            var wide = Box(soft, w, h, 7);
            var n = new Color32[w * h]; var s = new Color32[w * h];
            byte B(float f) => (byte)Mathf.Clamp(Mathf.RoundToInt(f * 255f), 0, 255);
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            {
                float sx = Mathf.Clamp((At(soft, x + 1, y) - At(soft, x - 1, y)) * perMeter * .5f, -1.3f, 1.3f), sy = Mathf.Clamp((At(soft, x, y + 1) - At(soft, x, y - 1)) * perMeter * .5f, -1.3f, 1.3f);
                var v = new Vector3(-sx, -sy, 1f).normalized; int i = y * w + x;
                n[i] = new Color32(B(v.x * .5f + .5f), B(v.y * .5f + .5f), B(v.z * .5f + .5f), 255);
                // Window glass is coated: it throws back far more sky than bare glass. A share of metal does that.
                s[i] = new Color32(shine[i] > .89f ? B(glass) : (byte)0, B(1f - Mathf.Clamp((wide[i] - soft[i]) * aoPerMeter, 0f, .6f)), 0, B(shine[i]));
            }
            Write(name + "N", w, h, n, true); Write(name + "S", w, h, s, false);
        }

        static float[] Box(float[] v, int w, int h, int r)
        {
            var a = new float[v.Length]; var b = new float[v.Length]; float k = 1f / (2 * r + 1);
            for (int y = 0; y < h; y++) { float sum = 0f; for (int x = -r; x <= r; x++) sum += v[y * w + ((x % w) + w) % w]; for (int x = 0; x < w; x++) { a[y * w + x] = sum * k; sum += v[y * w + (x + r + 1) % w] - v[y * w + (x - r + w) % w]; } }
            for (int x = 0; x < w; x++) { float sum = 0f; for (int y = -r; y <= r; y++) sum += a[Mathf.Clamp(y, 0, h - 1) * w + x]; for (int y = 0; y < h; y++) { b[y * w + x] = sum * k; sum += a[Mathf.Min(h - 1, y + r + 1) * w + x] - a[Mathf.Max(0, y - r) * w + x]; } }
            return b;
        }

        static void Write(string name, int w, int h, Color32[] px, bool normal)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false, true); t.SetPixels32(px); t.Apply(); Directory.CreateDirectory(Dir);
            string file = Dir + name + ".png"; File.WriteAllBytes(file, t.EncodeToPNG()); Object.DestroyImmediate(t); AssetDatabase.ImportAsset(file);
            var ti = (TextureImporter)AssetImporter.GetAtPath(file); var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (ti.textureType == type && ti.anisoLevel == 8 && !ti.sRGBTexture) return;
            ti.textureType = type; ti.sRGBTexture = false; ti.anisoLevel = 8; ti.wrapMode = TextureWrapMode.Repeat; ti.mipmapEnabled = true; ti.alphaIsTransparency = false; ti.maxTextureSize = 2048; ti.SaveAndReimport();
        }

        static Color32[] Read(string file, out int w, out int h) { var t = new Texture2D(2, 2, TextureFormat.RGBA32, false); t.LoadImage(File.ReadAllBytes(file)); w = t.width; h = t.height; var px = t.GetPixels32(); Object.DestroyImmediate(t); return px; }

        /// <summary>For a picture painted without heights: light parts stand out, dark parts (joints, stains, gaps) sit in, and the shine follows.</summary>
        static void FromPicture(string name, float depth, float perMeter, float smooth, float vary)
        {
            if (!File.Exists(Dir + name + ".png")) return;
            var px = Read(Dir + name + ".png", out int w, out int h); var high = new float[px.Length]; var shine = new float[px.Length]; double sum = 0;
            for (int i = 0; i < px.Length; i++) { high[i] = (px[i].r * .3f + px[i].g * .59f + px[i].b * .11f) / 255f; sum += high[i]; }
            float mean = (float)(sum / px.Length); for (int i = 0; i < px.Length; i++) { shine[i] = Mathf.Clamp01(smooth + (high[i] - mean) * vary); high[i] *= depth; }
            Bake(name, w, h, high, shine, perMeter, .25f / Mathf.Max(.001f, depth));
        }

        /// <summary>The roughness that came with a photo set, turned the way Unity reads it.</summary>
        static void FromPhoto(string set)
        {
            string from = Photos + set + "/" + set + "_Rough.jpg", to = Dir + set + "S.png"; if (File.Exists(to) || !File.Exists(from)) return;
            var px = Read(from, out int w, out int h); int step = Mathf.Max(1, w / 1024), W = w / step, H = h / step; var s = new Color32[W * H];
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) { int r = 0; for (int b = 0; b < step; b++) for (int a = 0; a < step; a++) r += px[(y * step + b) * w + x * step + a].r; s[y * W + x] = new Color32(0, 255, 0, (byte)(255 - r / (step * step))); }
            Write(set + "S", W, H, s, false);
        }

        /// <summary>Draws the maps for walls and roofs without touching any material. About half a minute.</summary>
        public static string Paint()
        {
            var t = System.Diagnostics.Stopwatch.StartNew();
            FloridaSliceBuilder.PaintWalls();
            FromPicture("ConcreteTex", .004f, 100f, .16f, .3f); FromPicture("SoundWallTex", .02f, 85f, .14f, .3f); FromPicture("RetainingWallTex", .02f, 85f, .14f, .3f);
            FromPicture("CityPaveTex", .004f, 100f, .14f, .3f); FromPicture("RoofMembrane", .004f, 256f, .2f, .5f); FromPicture("RiprapTex", .12f, 128f, .1f, .25f); FromPicture("WoodFence", .015f, 140f, .12f, .3f); FromPicture("GuardrailSteel", .003f, 268f, .44f, .9f); FromPicture("BarrierTex", 0f, 340f, .13f, .45f);
            foreach (var set in new[] { "asphalt_02", "grass_ground", "clay_roof_tiles_02", "grey_roof_tiles", "worn_asphalt", "gravel_road", "road_damaged" }) FromPhoto(set);
            AssetDatabase.SaveAssets(); return $"maps painted in {t.Elapsed.TotalSeconds:F0} s";
        }

        // ---------------------------------------------------------------- what each material wears

        class Coat { public string maps; public float bump, freq = 1f, shine, color, wet, rim, normal = 1f; public bool road, normals = true; public float smooth = -1f; }

        // bump: slope of the noise. freq: noise tiles per meter (quarters only, so it never jumps). wet: over .55 holds puddles.
        static readonly Dictionary<string, Coat> Coats = new Dictionary<string, Coat>
        {
            ["Asphalt"] = new Coat { maps = "asphalt_02", normals = false, bump = .12f, freq = .5f, shine = .18f, color = .12f, wet = 1f, road = true, smooth = .75f },
            ["RampAsphalt"] = new Coat { maps = "asphalt_02", normals = false, bump = .10f, freq = .5f, shine = .10f, color = .09f, wet = 1f, smooth = .7f },
            ["Shoulder"] = new Coat { maps = "asphalt_02", normals = false, bump = .12f, freq = .5f, shine = .10f, color = .10f, wet = 1f, smooth = .6f },
            ["LocalStreet"] = new Coat { bump = .14f, freq = .5f, shine = .12f, color = .12f, wet = 1f }, ["ParkingLot"] = new Coat { bump = .14f, freq = .5f, shine = .14f, color = .12f, wet = 1f }, ["CityLot"] = new Coat { bump = .14f, freq = .5f, shine = .14f, color = .12f, wet = 1f },
            ["Apron"] = new Coat { bump = .10f, freq = 1f, shine = .10f, color = .10f, wet = .9f }, ["CityPave"] = new Coat { maps = "CityPaveTex", bump = .10f, freq = 1f, shine = .10f, color = .08f, wet = .9f }, ["Rumble"] = new Coat { bump = .06f, freq = 1f, shine = .08f, color = .05f, wet = 1f },
            ["RoadPaintWhite"] = new Coat { bump = .10f, freq = 2f, shine = .16f, color = .05f, wet = 1f }, ["RoadPaintYellow"] = new Coat { bump = .10f, freq = 2f, shine = .16f, color = .05f, wet = 1f }, ["StreetLine"] = new Coat { bump = .10f, freq = 2f, shine = .12f, color = .05f, wet = 1f },
            ["Grass"] = new Coat { maps = "grass_ground", normals = false, bump = .16f, freq = .25f, shine = .04f, color = .16f, wet = .45f, smooth = .5f }, ["WaterBank"] = new Coat { bump = .16f, freq = .25f, shine = .04f, color = .16f, wet = .45f }, ["UrbanGround"] = new Coat { bump = .16f, freq = .25f, shine = .04f, color = .16f, wet = .5f },
            ["Concrete"] = new Coat { maps = "ConcreteTex", bump = .14f, freq = 1f, shine = .12f, color = .10f, wet = .5f }, ["InletConcrete"] = new Coat { bump = .14f, freq = 2f, shine = .12f, color = .10f, wet = .5f }, ["Seawall"] = new Coat { bump = .18f, freq = 1f, shine = .12f, color = .14f, wet = .5f },
            ["Barrier"] = new Coat { maps = "BarrierTex", normals = false, bump = .10f, freq = 2f, shine = .10f, color = .08f, wet = .5f }, ["SoundWall"] = new Coat { maps = "SoundWallTex", bump = .16f, freq = 2f, shine = .10f, color = .10f, wet = .45f }, ["RetainingWall"] = new Coat { maps = "RetainingWallTex", bump = .16f, freq = 2f, shine = .10f, color = .10f, wet = .45f },
            ["HouseWalls"] = new Coat { maps = "HouseAtlas", bump = .13f, freq = 2f, shine = .05f, color = .05f, wet = .35f }, ["AptWalls"] = new Coat { maps = "AptAtlas", bump = .13f, freq = 2f, shine = .05f, color = .05f, wet = .35f },
            ["ShopWalls"] = new Coat { maps = "ShopAtlas", bump = .11f, freq = 2f, shine = .05f, color = .05f, wet = .35f }, ["WareWalls"] = new Coat { maps = "WareAtlas", bump = .13f, freq = 1f, shine = .06f, color = .07f, wet = .35f },
            ["RoofBarrel"] = new Coat { maps = "clay_roof_tiles_02", normals = false, bump = .10f, freq = 1f, shine = .10f, color = .16f, wet = .5f, smooth = .8f }, ["RoofFlat"] = new Coat { maps = "grey_roof_tiles", normals = false, bump = .10f, freq = 1f, shine = .10f, color = .12f, wet = .5f, smooth = .8f },
            ["RoofShingle"] = new Coat { maps = "RoofShingle", bump = .16f, freq = 2f, shine = .05f, color = .14f, wet = .5f }, ["RoofWhite"] = new Coat { maps = "RoofMembrane", bump = .10f, freq = .5f, shine = .12f, color = .08f, wet = .9f }, ["Roof"] = new Coat { bump = .12f, freq = .5f, shine = .08f, color = .10f, wet = .9f },
            ["Riprap"] = new Coat { maps = "RiprapTex", bump = .22f, freq = 1f, shine = .10f, color = .14f, wet = .5f }, ["Ballast"] = new Coat { bump = .34f, freq = 1f, shine = .06f, color = .2f, wet = .45f }, ["WoodFence"] = new Coat { maps = "WoodFence", bump = .10f, freq = 2f, shine = .08f, color = .12f, wet = .45f },
            ["Guardrail"] = new Coat { maps = "GuardrailSteel", bump = .06f, freq = 2f, shine = .12f, color = .06f, wet = .45f, rim = .1f }, ["Bark"] = new Coat { bump = .4f, freq = 1f, shine = .06f, color = .2f, wet = .4f }, ["PalmBark"] = new Coat { bump = .34f, freq = 1f, shine = .06f, color = .2f, wet = .4f }, ["UtilityPole"] = new Coat { bump = .24f, freq = 1f, shine = .08f, color = .2f, wet = .45f },
        };
        static readonly Coat Steel = new Coat { bump = .05f, freq = 2f, shine = .18f, color = .06f, wet = .4f, rim = .1f }, Facade = new Coat { bump = .008f, freq = .5f, shine = .02f, color = .03f, wet = .35f }, SignFace = new Coat { bump = .015f, freq = 1f, shine = .10f, color = .02f, wet = .35f }, Plaster = new Coat { bump = .12f, freq = 2f, shine = .06f, color = .06f, wet = .35f };
        static readonly HashSet<string> Metal = new HashSet<string> { "Post", "LampSteel", "SignSteel", "SignBack", "BillboardSteel", "FencePost", "GuardrailPost", "TransmissionPole", "RailSteel", "InletGrate", "RoofUnit", "CageBronze", "CageWhite", "CityTrim" };
        static readonly HashSet<string> Faces = new HashSet<string> { "SignGreen", "SignBlack", "ShieldRed", "ShieldBlue", "PaintWhite", "PaintYellow", "HazardMarker", "Billboard" };

        static Coat For(string n) => Coats.TryGetValue(n, out var c) ? c : Metal.Contains(n) ? Steel : Faces.Contains(n) || n.StartsWith("AdFace") ? SignFace : n.StartsWith("FacadeStucco") || n == "FacadePeach" || n == "FacadeTan" || n == "FacadeWhite" ? Plaster : n.StartsWith("Facade") ? Facade : null;

        /// <summary>Switches every solid material the scene builder made to the game's own surface, in place.</summary>
        public static string Dress()
        {
            var shader = SurfaceKit.Surface; if (shader == null) return "ERROR no surface shader";
            SurfaceKit.Ready(); int n = 0, mapped = 0; var left = new StringBuilder();
            foreach (var file in Directory.GetFiles(Dir, "*.mat"))
            {
                string name = Path.GetFileNameWithoutExtension(file); var m = AssetDatabase.LoadAssetAtPath<Material>(Dir + name + ".mat"); if (m == null) continue;
                if (name.StartsWith("Pool")) { left.Append(name).Append(' '); continue; } // PoolDress sees to those
                if (name == "Water" && Resources.Load<Shader>("Shaders/Water") is Shader water)
                {
                    m.shader = water; m.SetColor("_BaseColor", new Color(.1f, .22f, .22f)); m.SetFloat("_Clear", 0f); m.SetFloat("_Wave", 1f);
                    EditorUtility.SetDirty(m); n++; continue;
                }
                var c = For(name); if (c == null || m.shader.name != "Universal Render Pipeline/Lit" && m.shader != shader || m.IsKeywordEnabled("_ALPHATEST_ON") || m.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT")) { left.Append(name).Append(' '); continue; }
                m.shader = shader; string maps = c.maps ?? (c == Facade ? name : null);
                if (maps != null)
                {
                    var s = AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + maps + "S.png"); var b = c.normals ? AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + maps + "N.png") : null;
                    if (s != null) { m.SetTexture("_MetallicGlossMap", s); m.EnableKeyword("_METALLICSPECGLOSSMAP"); m.SetTexture("_OcclusionMap", s); m.EnableKeyword("_OCCLUSIONMAP"); m.SetFloat("_OcclusionStrength", 1f); m.SetFloat("_Smoothness", c.smooth > 0f ? c.smooth : 1f); mapped++; }
                    if (b != null) { m.SetTexture("_BumpMap", b); m.EnableKeyword("_NORMALMAP"); m.SetFloat("_BumpScale", c.normal); }
                }
                // What lights up after dark: windows and shop signs by their night picture, billboards by their own.
                var glow = maps != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + maps + "Glow.png") : name.StartsWith("AdFace") ? m.GetTexture("_BaseMap") : null;
                if (glow != null) { m.SetTexture("_EmissionMap", glow); m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", Color.black); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; }
                SurfaceKit.Grain(m, c.bump, c.freq, c.shine, c.color); m.SetFloat("_Parallax", c.wet); m.SetFloat("_DetailAlbedoMapScale", c.rim);
                if (c.road) m.EnableKeyword("_KIND_ROAD");
                EditorUtility.SetDirty(m); n++;
            }
            string pools = PoolDress.Run(); AssetDatabase.SaveAssets(); var scene = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene(); if (scene.isDirty && !string.IsNullOrEmpty(scene.path)) UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene); return $"{pools}; dressed {n} materials, {mapped} with roughness maps; left as they were: {left}";
        }
    }
}
