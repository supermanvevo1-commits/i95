using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SurviveI95.Game;
using SurviveI95.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace SurviveI95.EditorTools
{
    /// <summary>Generates the Florida test stretch from route data. Safe to re-run at any time.</summary>
    public static partial class FloridaSliceBuilder
    {
        public const string RouteId = "miami_ftl", Look = "miami_day";
        const string Gen = "Assets/Generated", PH = "Assets/ThirdParty/PolyHaven";
        const string CarPath = "Assets/ThirdParty/Sketchfab/corolla/scene.gltf";
        const float CarYawFix = 0f; // degrees, corrects the imported model's facing

        class Mats { public Material asphalt, shoulder, grass, concrete, white, yellow, roadWhite, roadYellow, rumble, signGreen, post, billboard, text; }

        [MenuItem("Survive I-95/Build Florida Slice")]
        public static void Build()
        {
            Directory.CreateDirectory(Gen + "/Meshes");
            AssetDatabase.Refresh();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var path = RoutePath.Load(RouteId);
            var m = MakeMaterials();

            placed.Clear();
            var road = new GameObject("Road");
            Func<float, float> half = path.HalfWidth;
            Func<float, float> south = s => -(2 * path.HalfWidth(s) + RoutePath.MedianGap);

            Add(road, "Ground", GroundPlane(path, 3200f, -0.25f, 12f), m.grass);
            BuildCarriageway(road, "Northbound", path, s => 0, m);
            BuildCarriageway(road, "Southbound", path, south, m);
            PrepareLookup(path, south);
            ComputeExits(path);
            BuildBarriers(road, path, m);
            BuildOverpasses(road, path, south, m);
            BuildSigns(path, m);
            PrepareLookup(path, south);
            BuildGroundDetail(path, m);
            BuildBuildings(path, south, m);
            BuildSwales(road, path, m); // needs the streets and water the city loads
            BuildLamps(path);
            BuildPillars(road, path, south, m);
            BuildEmbankments(road, path, south, m);
            BuildExitRoads(road, path, m);
            BuildSoundWalls(road, path, south, m);
            BuildPlants(path, south);

            var cam = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
            cam.tag = "MainCamera"; cam.farClipPlane = 3000f; cam.fieldOfView = 62f;
            Debug.Log("[FloridaSlice] " + LookBuilder.Apply(Look, cam));
            var car = BuildCar(cam, m);
            car.Place(3000f);

            WriteObstacles();
            SurfaceMaps.Paint(); Debug.Log("[Surfaces] " + SurfaceMaps.Dress());
            EditorSceneManager.SaveScene(scene, Gen + "/FloridaSlice.unity");
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Gen + "/FloridaSlice.unity", true) };
            AssetDatabase.SaveAssets();
            SliceAutoRebuild.WriteStamp();
            Debug.Log("[FloridaSlice] built " + (path.Length / 1000f).ToString("F1") + " km");

            var shots = ArgValue("-shotDir");
            if (shots != null) Screenshots(car, cam, path, shots);
        }

        static void AssignHudFonts(PlayerCar player)
        {
            player.hudFontBold = AssetDatabase.LoadAssetAtPath<Font>("Assets/ThirdParty/Fonts/BarlowSemiCondensed-Bold.ttf");
            player.hudFontMedium = AssetDatabase.LoadAssetAtPath<Font>("Assets/ThirdParty/Fonts/BarlowSemiCondensed-Medium.ttf");
            if (player.hudFontBold == null) Debug.LogWarning("[FloridaSlice] HUD font missing (run node Tools/fetch_assets.js environment)");
            EditorUtility.SetDirty(player);
        }

        static Mats LoadMats()
        {
            Material M(string name) => AssetDatabase.LoadAssetAtPath<Material>($"{Gen}/Materials/{name}.mat");
            return new Mats { asphalt = M("Asphalt"), shoulder = M("Shoulder"), grass = M("Grass"), concrete = M("Concrete"), white = M("PaintWhite"), yellow = M("PaintYellow"), rumble = M("Rumble"), signGreen = M("SignGreen"), post = M("Post"), billboard = M("Billboard"), text = M("SignText"), roadWhite = M("RoadPaintWhite"), roadYellow = M("RoadPaintYellow") };
        }

        /// <summary>
        /// Rebuilds only the signs or the barriers in the open scene, in seconds, for trying out a look.
        /// What you can hit is not rewritten, so finish with a full rebuild before checking a step off.
        /// </summary>
        public static string RebuildPart(string part)
        {
            var path = RoutePath.Load(RouteId);
            var m = LoadMats();
            placed.Clear();
            if (part == "hud") AssignHudFonts(UnityEngine.Object.FindAnyObjectByType<PlayerCar>());
            else if (part == "signs")
            {
                var old = GameObject.Find("Signs"); if (old != null) UnityEngine.Object.DestroyImmediate(old);
                BuildSigns(path, m);
            }
            else if (part == "barriers")
            {
                // Exit ramps have parts called "Road" too, so take the one at the top of the scene, and clear every old set.
                var road = EditorSceneManager.GetActiveScene().GetRootGameObjects().First(o => o.name == "Road");
                foreach (var old in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(o => o.name == "Barriers").Select(o => o.gameObject).ToList())
                    UnityEngine.Object.DestroyImmediate(old);
                BuildBarriers(road, path, m);
            }
            else if (part == "swales")
            {
                var road = EditorSceneManager.GetActiveScene().GetRootGameObjects().First(o => o.name == "Road");
                meshCount = 500000;
                PrepareLookup(path, s => -(2 * path.HalfWidth(s) + RoutePath.MedianGap));
                LoadLand();
                exitCorridor.Clear();
                foreach (var j in path.Junctions)
                    for (float s = 0f; s < j.road.Length; s += 8f) { var c = j.road.Center(s); exitCorridor.Add(new Vector2(c.x, c.z)); }
                AddLots(path);
                BuildSwales(road, path, m);
            }
            else if (part == "water")
            {
                PrepareLookup(path, s => -(2 * path.HalfWidth(s) + RoutePath.MedianGap));
                LoadLand();
                BuildWater(path);
            }
            else if (part == "embankment")
            {
                var road = EditorSceneManager.GetActiveScene().GetRootGameObjects().First(o => o.name == "Road");
                var oldP = road.transform.Find("Pillars"); if (oldP != null) UnityEngine.Object.DestroyImmediate(oldP.gameObject);
                meshCount = 400000;
                Func<float, float> sth = s => -(2 * path.HalfWidth(s) + RoutePath.MedianGap);
                BuildPillars(road, path, sth, m);
                BuildEmbankments(road, path, sth, m);
            }
            else if (part == "guardrail")
            {
                var bar = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).First(o => o.name == "Barriers");
                foreach (var name in new[] { "Guardrail", "GuardrailPosts", "GuardrailMarkers" })
                {
                    var old = bar.Find(name); if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
                }
                meshCount = 200000;
                BuildGuardrails(bar.gameObject, path);
            }
            else if (part == "road")
            {
                // The pavement, paint and exit roads, with the road materials re-dressed in place.
                DressRoad(m);
                var road = EditorSceneManager.GetActiveScene().GetRootGameObjects().First(o => o.name == "Road");
                foreach (var name in new[] { "Northbound", "Southbound", "DrivableExits" })
                {
                    var old = road.transform.Find(name); if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
                }
                meshCount = 100000; // new mesh files, so nothing else in the scene loses its mesh
                BuildCarriageway(road, "Northbound", path, s => 0, m);
                BuildCarriageway(road, "Southbound", path, s => -(2 * path.HalfWidth(s) + RoutePath.MedianGap), m);
                BuildExitRoads(road, path, m);
            }
            else if (part == "city")
            {
                foreach (var name in new[] { "City", "FarCity" })
                {
                    var old = GameObject.Find(name); if (old != null) UnityEngine.Object.DestroyImmediate(old);
                }
                PrepareLookup(path, s => -(2 * path.HalfWidth(s) + RoutePath.MedianGap));
                exitCorridor.Clear();
                foreach (var j in path.Junctions)
                    for (float s = 0f; s < j.road.Length; s += 8f) { var c = j.road.Center(s); exitCorridor.Add(new Vector2(c.x, c.z)); }
                AddLots(path);
                meshCount = 300000;
                BuildBuildings(path, s => -(2 * path.HalfWidth(s) + RoutePath.MedianGap), m);
                foreach (var name in new[] { "Trees", "Shrubs", "Plants", "Palms" })
                {
                    var old = GameObject.Find(name); if (old != null) UnityEngine.Object.DestroyImmediate(old);
                }
                BuildPlants(path, s => -(2 * path.HalfWidth(s) + RoutePath.MedianGap));
            }
            else return "ERROR unknown part " + part;
            placed.Clear();
            Debug.Log("[Surfaces] " + SurfaceMaps.Dress());
            var scene = EditorSceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            return "rebuilt " + part;
        }

        // Everything solid is recorded as it is placed, so what you see and what you hit can never disagree.
        static readonly List<RouteObstacle> placed = new List<RouteObstacle>();
        static void Solid(float s, float lat, float halfS, float halfLat, string kind) =>
            placed.Add(new RouteObstacle { s = s, lat = lat, halfS = halfS, halfLat = halfLat, kind = kind });

        static void WriteObstacles()
        {
            string file = $"Assets/Resources/Data/Routes/{RouteId}_obstacles.json";
            File.WriteAllText(file, JsonUtility.ToJson(new RouteObstacleFile { items = placed.OrderBy(o => o.s).ToArray() }));
            AssetDatabase.ImportAsset(file);
            Debug.Log("[FloridaSlice] solid objects: " + placed.Count);
        }

        static string ArgValue(string name)
        {
            var a = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(a, name);
            return i >= 0 && i + 1 < a.Length ? a[i + 1] : null;
        }

        static void Screenshots(PlayerCar car, Camera cam, RoutePath path, string dir)
        {
            ShaderUtil.allowAsyncCompilation = false;
            var rt = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32);
            Action<string> shot = name =>
            {
                RenderPipeline.SubmitRenderRequest(cam, new RenderPipeline.StandardRequest { destination = rt });
                RenderTexture.active = rt;
                var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                File.WriteAllBytes(Path.Combine(dir, "view_" + name + ".png"), tex.EncodeToPNG());
            };
            car.Place(500f); car.SetCockpit(false); shot("warmup");
            car.Place(3000f); car.SetTestView(0.8f, 0, 0); shot("chase_steer");
            var c = car.transform;
            cam.transform.position = c.position + c.right * 3.4f + c.forward * 1.2f + Vector3.up * 0.55f;
            cam.transform.rotation = Quaternion.LookRotation(c.position + Vector3.up * 0.45f + c.forward * 0.6f - cam.transform.position);
            shot("side_ground");
            car.SetCockpit(true);
            foreach (var v in new[] { ("ahead", 0f, 0f, 0f), ("left", -80f, -8f, 0f), ("right", 75f, -10f, 0f), ("rear", 130f, 0f, 0f), ("down", 0f, -34f, 1f) })
            { car.SetTestView(v.Item4, v.Item2, v.Item3); shot("cockpit_" + v.Item1); }
            RenderTexture.active = null;
        }

        // ---------- materials ----------
        static Texture2D Tex(string file, bool normal)
        {
            if (normal)
            {
                var imp = AssetImporter.GetAtPath(file) as TextureImporter;
                if (imp != null && imp.textureType != TextureImporterType.NormalMap) { imp.textureType = TextureImporterType.NormalMap; imp.SaveAndReimport(); }
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(file);
        }

        static Material Lit(string name, Color color, float smooth, string texSet = null)
        {
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", smooth);
            if (texSet != null)
            {
                var b = $"{PH}/Textures/{texSet}/{texSet}_";
                mat.SetTexture("_BaseMap", Tex(b + "Diffuse.jpg", false));
                var n = Tex(b + "nor_gl.jpg", true);
                if (n != null) { mat.SetTexture("_BumpMap", n); mat.EnableKeyword("_NORMALMAP"); }
            }
            return Save(mat, name);
        }

        static Material Save(Material mat, string name)
        {
            Directory.CreateDirectory(Gen + "/Materials");
            var file = $"{Gen}/Materials/{name}.mat";
            AssetDatabase.DeleteAsset(file);
            AssetDatabase.CreateAsset(mat, file);
            return mat;
        }

        static Material Textured(string name, Texture2D tex, float smooth)
        {
            var mat = Lit(name, Color.white, smooth);
            mat.SetTexture("_BaseMap", tex);
            return mat;
        }

        // Light concrete with soft blotches; panels > 0 adds the vertical joints of a sound wall.
        static Texture2D MakeConcrete(string name, Color baseColor, int panels)
        {
            const int size = 256;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            var rnd = new System.Random(name.Length * 97);
            var blotch = new float[17, 17];
            for (int a = 0; a < 17; a++) for (int b = 0; b < 17; b++) blotch[a, b] = (float)rnd.NextDouble();
            for (int a = 0; a < 17; a++) { blotch[a, 16] = blotch[a, 0]; blotch[16, a] = blotch[0, a]; }
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
            {
                float gx = x / 16f, gy = y / 16f; int ix = (int)gx, iy = (int)gy; float fx = gx - ix, fy = gy - iy;
                float soft = Mathf.Lerp(Mathf.Lerp(blotch[ix, iy], blotch[ix + 1, iy], fx), Mathf.Lerp(blotch[ix, iy + 1], blotch[ix + 1, iy + 1], fx), fy);
                float shade = .93f + soft * .12f + (float)(rnd.NextDouble() - .5) * .04f;
                if (panels > 0)
                {
                    int cell = size / panels, px = x % cell, py = y % (size / 3);
                    if (px < 4) shade *= .62f; else if (px < 7) shade *= 1.08f;
                    if (py < 2) shade *= .82f;
                }
                var c = baseColor * shade; c.a = 1f;
                tex.SetPixel(x, y, c);
            }
            tex.Apply();
            string file = $"{Gen}/Materials/{name}.png";
            Directory.CreateDirectory(Gen + "/Materials");
            File.WriteAllBytes(file, tex.EncodeToPNG());
            AssetDatabase.ImportAsset(file);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(file);
        }

        static Mats MakeMaterials()
        {
            var m = new Mats
            {
                asphalt = Lit("Asphalt", new Color(.62f, .62f, .62f), .18f, "asphalt_02"),
                shoulder = Lit("Shoulder", new Color(.9f, .9f, .88f), .12f, "asphalt_02"),
                grass = Lit("Grass", new Color(.72f, .88f, .52f), .08f, "grass_ground"), // a stronger green tint turns neon in full sun
                concrete = Textured("Concrete", MakeConcrete("ConcreteTex", new Color(.74f, .73f, .7f), 0), .18f),
                white = Lit("PaintWhite", new Color(.95f, .95f, .92f), .3f),
                yellow = Lit("PaintYellow", new Color(.95f, .72f, .1f), .3f),
                signGreen = Lit("SignGreen", new Color(.02f, .3f, .16f), .45f),
                post = Lit("Post", new Color(.45f, .46f, .47f), .4f),
                billboard = Lit("Billboard", new Color(.95f, .9f, .75f), .2f),
            };
            var grooves = new Texture2D(4, 16) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Repeat };
            for (int y = 0; y < 16; y++) for (int x = 0; x < 4; x++) grooves.SetPixel(x, y, y < 7 ? new Color(.1f, .1f, .1f) : new Color(.42f, .42f, .4f));
            grooves.Apply();
            File.WriteAllBytes(Gen + "/Materials/Rumble.png", grooves.EncodeToPNG());
            AssetDatabase.ImportAsset(Gen + "/Materials/Rumble.png");
            m.rumble = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.rumble.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Gen + "/Materials/Rumble.png"));
            m.rumble.SetFloat("_Smoothness", .1f);
            Save(m.rumble, "Rumble");
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            m.text = new Material(Shader.Find("SurviveI95/SignText")) { mainTexture = font.material.mainTexture };
            Save(m.text, "SignText");
            DressRoad(m);
            return m;
        }

        // ---------- geometry ----------
        // uFromLeft measures the texture across from the left edge, so anything painted per lane lines up with the lanes.
        static Mesh Ribbon(RoutePath p, Func<float, float> left, Func<float, float> right, float y, float uTile, float vTile, float from = 0, float to = -1, float step = 10f, bool flat = false, bool uFromLeft = false)
        {
            if (to < 0) to = p.Length;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            int rows = Mathf.Max(1, Mathf.CeilToInt((to - from) / step));
            for (int r = 0; r <= rows; r++)
            {
                float s = from + (to - from) * r / rows, l = left(s), rr = right(s), u0 = uFromLeft ? l : 0f;
                var pl = p.Point(s, l) + Vector3.up * y; var pr = p.Point(s, rr) + Vector3.up * y;
                if (flat) { pl.y = y; pr.y = y; }
                v.Add(pl); v.Add(pr);
                uv.Add(new Vector2((l - u0) / uTile, s / vTile)); uv.Add(new Vector2((rr - u0) / uTile, s / vTile));
                if (r > 0) { int a = (r - 1) * 2; tris.AddRange(new[] { a, a + 2, a + 1, a + 1, a + 2, a + 3 }); }
            }
            return Finish(v, uv, tris);
        }

        // A single flat sheet: a ribbon this wide would fold over itself on the inside of curves.
        static Mesh GroundPlane(RoutePath p, float margin, float y, float tile)
        {
            float x0 = float.MaxValue, x1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue;
            for (float s = 0; s < p.Length; s += 50f) { var c = p.Center(s); x0 = Mathf.Min(x0, c.x); x1 = Mathf.Max(x1, c.x); z0 = Mathf.Min(z0, c.z); z1 = Mathf.Max(z1, c.z); }
            x0 -= margin; x1 += margin; z0 -= margin; z1 += margin;
            var v = new List<Vector3> { new Vector3(x0, y, z0), new Vector3(x0, y, z1), new Vector3(x1, y, z0), new Vector3(x1, y, z1) };
            var uv = v.Select(q => new Vector2(q.x / tile, q.z / tile)).ToList();
            return Finish(v, uv, new List<int> { 0, 1, 2, 2, 1, 3 });
        }

        static Mesh Finish(List<Vector3> v, List<Vector2> uv, List<int> tris)
        {
            var mesh = new Mesh { indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds();
            return mesh;
        }

        static int meshCount;
        static void Add(GameObject parent, string name, Mesh mesh, Material mat, bool shadows = false) => Add(parent, name, mesh, mat, shadows ? ShadowCastingMode.On : ShadowCastingMode.Off);

        static void Add(GameObject parent, string name, Mesh mesh, Material mat, ShadowCastingMode shadows)
        {
            var file = $"{Gen}/Meshes/{parent.name}_{name}_{meshCount++}.asset";
            AssetDatabase.DeleteAsset(file);
            AssetDatabase.CreateAsset(mesh, file);
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent.transform);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = shadows;
        }

        // Distance from each end of an exit, or -1 outside one.
        static float ExitEnd(RoutePath p, float s, out float d)
        {
            d = 0f;
            foreach (var j in p.Junctions) if (s >= j.divergeS && s <= j.mergeS) { d = s - j.divergeS; return Mathf.Min(d, j.mergeS - s); }
            return -1f;
        }

        // Beside the highway the exit lane IS the highway's own pavement widening, so there is only ever one surface.
        static float AuxLane(RoutePath p, float s)
        {
            float e = ExitEnd(p, s, out var d);
            if (e < 0f || e > RoutePath.ExitHold) return 0f;
            return (RoutePath.ExitOffset(d) + RoutePath.ExitHalf + RoutePath.ExitWallGap) * Mathf.SmoothStep(0f, 1f, e / RoutePath.ExitTaper);
        }

        // Past the split the shoulder stops exactly where the exit road starts, then widens back out as the road leaves.
        static float ShoulderWidth(RoutePath p, float s, float normal)
        {
            float e = ExitEnd(p, s, out var d);
            if (e < RoutePath.ExitHold - 15f) return normal; // the widened pavement hides the shoulder until then
            float left = RoutePath.ExitOffset(d) - RoutePath.ExitHalf - Mathf.Lerp(.2f, RoutePath.ExitWallGap, Mathf.InverseLerp(RoutePath.ExitOpen, RoutePath.ExitOpen + 20f, e));
            return Mathf.Clamp(left - .05f, .05f, normal);
        }

        // A white arrow painted on the road; a positive angle leans it to the right.
        static void RoadArrow(List<Vector3> v, List<Vector2> uv, List<int> t, RoutePath p, float s, float lat, float angle)
        {
            float r = angle * Mathf.Deg2Rad, c = Mathf.Cos(r), n = Mathf.Sin(r);
            Func<float, float, Vector3> at = (u, w) => p.Point(s + u * c - w * n, lat + u * n + w * c) + Vector3.up * .03f;
            const float shaft = .18f, body = 4.2f, head = .62f, tip = 6.2f;
            int a = v.Count;
            v.Add(at(0f, -shaft)); v.Add(at(0f, shaft)); v.Add(at(body, -shaft)); v.Add(at(body, shaft));
            t.AddRange(new[] { a, a + 2, a + 1, a + 1, a + 2, a + 3 });
            v.Add(at(body, -head)); v.Add(at(body, head)); v.Add(at(tip, 0f));
            t.AddRange(new[] { a + 4, a + 6, a + 5 });
            for (int i = 0; i < 7; i++) uv.Add(Vector2.zero);
        }

        static void BuildCarriageway(GameObject root, string name, RoutePath p, Func<float, float> c, Mats m)
        {
            bool main = Mathf.Abs(c(0f)) < .01f;
            Func<float, float> aux = s => main ? AuxLane(p, s) : 0f;
            Func<float, float> shoulder = s => main ? ShoulderWidth(p, s, 3.05f) : 3.05f;
            Func<float, bool> plainEdge = s => !main || p.RightRumble(s);
            var g = new GameObject(name); g.transform.SetParent(root.transform);
            Func<float, float> h = p.HalfWidth;
            const float rightShoulder = 3.05f, leftShoulder = 1.3f;
            Add(g, "Shoulder", Ribbon(p, s => c(s) - h(s) - leftShoulder, s => c(s) + h(s) + shoulder(s), 0.0f, 5, 5, step: 5f), m.shoulder);
            Add(g, "Lanes", Ribbon(p, s => c(s) - h(s), s => c(s) + h(s) + aux(s), 0.012f, 7, 7, step: 5f, uFromLeft: true), m.asphalt);
            // The deck's underside: casts the shadow an elevated road throws on the ground below. On the ground it sits
            // below the grass and does nothing.
            Add(g, "DeckShadow", Ribbon(p, s => c(s) - h(s) - leftShoulder - .2f, s => c(s) + h(s) + Mathf.Max(shoulder(s), aux(s)) + .2f, -1.5f, 7, 7, step: 5f), m.concrete, ShadowCastingMode.ShadowsOnly);
            Add(g, "RumbleLeft", Ribbon(p, s => c(s) - h(s) - .95f, s => c(s) - h(s) - .4f, 0.02f, 1, .6f, step: 10f), m.rumble);
            Add(g, "RumbleRight", Ribbon(p, s => c(s) + h(s) + .4f, s => c(s) + h(s) + (plainEdge(s) ? .95f : .4f), 0.02f, 1, .6f, step: 5f), m.rumble);
            Add(g, "EdgeLeft", Ribbon(p, s => c(s) - h(s) - .08f, s => c(s) - h(s) + .08f, 0.03f, 1, 1), m.roadYellow);
            Add(g, "EdgeRight", Ribbon(p, s => c(s) + h(s) - .08f, s => c(s) + h(s) + (aux(s) > 0f ? -.08f : .08f), 0.03f, 1, 1, step: 5f), m.roadWhite);

            // US standard broken lane line: 10 ft painted, 30 ft gap.
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (float s = 0; s < p.Length - 4; s += 12.19f)
            {
                int lanes = Mathf.RoundToInt(p.Lanes(s));
                for (int i = 1; i < lanes; i++)
                {
                    float x = c(s) - h(s) + i * (2 * h(s)) / lanes;
                    int a = v.Count;
                    v.Add(p.Point(s, x - .06f) + Vector3.up * .03f); v.Add(p.Point(s, x + .06f) + Vector3.up * .03f);
                    v.Add(p.Point(s + 3.05f, x - .06f) + Vector3.up * .03f); v.Add(p.Point(s + 3.05f, x + .06f) + Vector3.up * .03f);
                    uv.Add(Vector2.zero); uv.Add(Vector2.right); uv.Add(Vector2.up); uv.Add(Vector2.one);
                    t.AddRange(new[] { a, a + 2, a + 1, a + 1, a + 2, a + 3 });
                }
            }
            // The speed-change lane is separated from the through lanes by a broken line.
            if (main)
                foreach (var j in p.Junctions)
                    foreach (var from in new[] { j.divergeS, j.mergeS - RoutePath.ExitHold })
                        for (float s = from; s < from + RoutePath.ExitHold - 3f; s += 9f)
                        {
                            float x = h(s); int a = v.Count;
                            v.Add(p.Point(s, x - .1f) + Vector3.up * .03f); v.Add(p.Point(s, x + .1f) + Vector3.up * .03f);
                            v.Add(p.Point(s + 3f, x - .1f) + Vector3.up * .03f); v.Add(p.Point(s + 3f, x + .1f) + Vector3.up * .03f);
                            uv.Add(Vector2.zero); uv.Add(Vector2.right); uv.Add(Vector2.up); uv.Add(Vector2.one);
                            t.AddRange(new[] { a, a + 2, a + 1, a + 1, a + 2, a + 3 });
                        }
            if (main)
                foreach (var j in p.Junctions)
                {
                    float gap = RoutePath.ExitWallGap, hold = RoutePath.ExitHold;
                    Func<float, float> edge = s => h(s) + Mathf.Max(0f, aux(s) - gap);
                    Add(g, "AuxEdgeOut", Ribbon(p, s => edge(s) - .08f, s => edge(s) + .08f, 0.035f, 1, 1, j.divergeS, j.divergeS + hold, 3f), m.roadWhite);
                    Add(g, "AuxEdgeIn", Ribbon(p, s => edge(s) - .08f, s => edge(s) + .08f, 0.035f, 1, 1, j.mergeS - hold, j.mergeS, 3f), m.roadWhite);
                    RoadArrow(v, uv, t, p, j.divergeS + 62f, h(j.divergeS + 62f) + RoutePath.ExitEdge, 16f);
                    RoadArrow(v, uv, t, p, j.mergeS - 66f, h(j.mergeS - 66f) + RoutePath.ExitEdge, -16f);
                    // Painted stripes fill the wedge where the two roads part.
                    foreach (var dir in new[] { 1f, -1f })
                        for (float e = hold + 8f; e < hold + 118f; e += 5f)
                        {
                            float s = dir > 0f ? j.divergeS + e : j.mergeS - e, d = s - j.divergeS;
                            float w = Mathf.Min(RoutePath.ExitOffset(d) - RoutePath.ExitHalf - .4f, 3f);
                            if (w < .7f) continue;
                            float x0 = h(s) + .2f, x1 = h(s) + w, run = dir * Mathf.Min(3f, w * 1.2f); int a = v.Count;
                            v.Add(p.Point(s, x0) + Vector3.up * .03f); v.Add(p.Point(s + run, x1) + Vector3.up * .03f);
                            v.Add(p.Point(s + .4f, x0) + Vector3.up * .03f); v.Add(p.Point(s + run + .4f, x1) + Vector3.up * .03f);
                            uv.Add(Vector2.zero); uv.Add(Vector2.right); uv.Add(Vector2.up); uv.Add(Vector2.one);
                            t.AddRange(new[] { a, a + 2, a + 1, a + 1, a + 2, a + 3 });
                        }
                }
            // Paint is textured in meters straight from above, so worn spots keep their size on every stripe.
            for (int i = 0; i < v.Count; i++) uv[i] = new Vector2(v[i].x, v[i].z);
            Add(g, "Dashes", Finish(v, uv, t), m.roadWhite);
            Add(g, "SkirtR", WallStrip(p, s => c(s) + h(s) + Mathf.Max(shoulder(s), aux(s)), 0f, p.Length, -1.6f, 0f), m.concrete);
            Add(g, "SkirtL", WallStrip(p, s => c(s) - h(s) - leftShoulder, 0f, p.Length, -1.6f, 0f), m.concrete);
        }

        // Jersey barrier cross-section in meters: 0.6 wide at the foot, 0.81 tall. Each flat face gets its own corners,
        // so the creases stay crisp instead of being smoothed into a blur.
        static readonly Vector2[] BarrierProfile = { new Vector2(-.3f, 0), new Vector2(-.1f, .3f), new Vector2(-.08f, .81f), new Vector2(.08f, .81f), new Vector2(.1f, .3f), new Vector2(.3f, 0) };
        const float BarrierSkin = 1.9f, BarrierSection = 6f; // meters of surface across the wall, and the length of one cast section

        static Mesh Extrude(RoutePath p, float lateral, float from, float to)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            int rows = Mathf.Max(1, Mathf.CeilToInt((to - from) / 5f));
            float across = 0f;
            for (int j = 0; j + 1 < BarrierProfile.Length; j++)
            {
                float len = Vector2.Distance(BarrierProfile[j], BarrierProfile[j + 1]);
                int start = v.Count;
                for (int r = 0; r <= rows; r++)
                {
                    float s = from + (to - from) * r / rows;
                    float lat = lateral < 0 ? lateral - p.HalfWidth(s) : lateral + p.HalfWidth(s);
                    for (int e = 0; e < 2; e++)
                    {
                        var q = BarrierProfile[j + e];
                        v.Add(p.Point(s, lat + q.x) + Vector3.up * q.y);
                        uv.Add(new Vector2((across + e * len) / BarrierSkin, s / BarrierSection));
                    }
                    if (r > 0) { int a = start + (r - 1) * 2; t.AddRange(new[] { a, a + 2, a + 1, a + 1, a + 2, a + 3 }); }
                }
                across += len;
            }
            return Finish(v, uv, t);
        }

        static Color32[] ReadImage(string file, out int w, out int h)
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            tex.LoadImage(File.ReadAllBytes(file));
            w = tex.width; h = tex.height;
            var px = tex.GetPixels32();
            UnityEngine.Object.DestroyImmediate(tex);
            return px;
        }

        // Height above the road at a point across the barrier's skin (0 at one foot, BarrierSkin at the other).
        static float BarrierHeight(float across)
        {
            float d = 0f;
            for (int j = 0; j + 1 < BarrierProfile.Length; j++)
            {
                float len = Vector2.Distance(BarrierProfile[j], BarrierProfile[j + 1]);
                if (across <= d + len) return Mathf.Lerp(BarrierProfile[j].y, BarrierProfile[j + 1].y, (across - d) / len);
                d += len;
            }
            return 0f;
        }

        /// <summary>
        /// The skin of a highway barrier: real concrete, plus what a median wall collects. A joint every cast section,
        /// rain streaks down from the top, road grime along the foot, and black tire scuffs where cars have rubbed it.
        /// </summary>
        static Material BarrierMaterial()
        {
            const int W = 512, H = 2048;
            string set = PH + "/Textures/brushed_concrete/brushed_concrete_";
            var src = ReadImage(set + "Diffuse.jpg", out int sw, out int sh);
            var nrm = ReadImage(set + "nor_gl.jpg", out int nw, out int nh);
            double sum = 0; for (int i = 0; i < src.Length; i += 37) sum += (src[i].r + src[i].g + src[i].b) / 765.0;
            float gain = .84f / (float)(sum / Mathf.Ceil(src.Length / 37f)); // the same light gray whatever the photo's exposure
            var rnd = new System.Random(95);
            var streak = new float[H];
            for (int k = 0; k < 60; k++)
            {
                int at = rnd.Next(H), wide = rnd.Next(4, 60); float strength = .25f + (float)rnd.NextDouble() * .75f;
                for (int y = -wide; y <= wide; y++) { int q = ((at + y) % H + H) % H; streak[q] = Mathf.Max(streak[q], strength * (1f - Mathf.Abs(y) / (float)wide)); }
            }
            var blotch = new float[9, 17];
            for (int a = 0; a < 9; a++) for (int b = 0; b < 17; b++) blotch[a, b] = (float)rnd.NextDouble();
            for (int a = 0; a < 9; a++) blotch[a, 16] = blotch[a, 0];
            var scuffs = new List<(int y, int len, float x, float thick, float strength)>();
            for (int k = 0; k < 9; k++)
            {
                float across = Mathf.Lerp(.42f, .7f, (float)rnd.NextDouble()); // 0.35 to 0.65 m up the face, bumper and tire height
                if (k % 2 == 1) across = BarrierSkin - across;
                scuffs.Add((rnd.Next(H), rnd.Next(120, 700), across / BarrierSkin * W, 3f + (float)rnd.NextDouble() * 9f, .35f + (float)rnd.NextDouble() * .45f));
            }
            var col = new Color32[W * H]; var nor = new Color32[W * H];
            int stepX = sw / W, stepY = Mathf.Max(1, sh * 3 / H);
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    // One photo tile across the wall and three along a section, averaged down so the grain doesn't sparkle.
                    int bx = x * stepX, by = (int)((long)y * sh * 3 / H);
                    int r = 0, g = 0, b = 0, n = 0, nx = 0, ny = 0, nz = 0;
                    for (int dy = 0; dy < stepY; dy++)
                        for (int dx = 0; dx < stepX; dx += 2)
                        {
                            int sx = (bx + dx) % sw, sy = (by + dy) % sh;
                            var c = src[sy * sw + sx]; r += c.r; g += c.g; b += c.b;
                            var q = nrm[(sy * nh / sh) * nw + (sx * nw / sw)]; nx += q.r; ny += q.g; nz += q.b; n++;
                        }
                    float height = BarrierHeight((x + .5f) / W * BarrierSkin);
                    float gx = (x + .5f) / W * 8f, gy = (y + .5f) / H * 16f; int ix = (int)gx, iy = (int)gy; float fx = gx - ix, fy = gy - iy;
                    float soft = Mathf.Lerp(Mathf.Lerp(blotch[ix, iy], blotch[ix + 1, iy], fx), Mathf.Lerp(blotch[ix, iy + 1], blotch[ix + 1, iy + 1], fx), fy);
                    float f = gain * (.94f + soft * .12f);
                    f *= Mathf.Lerp(.5f, 1f, Mathf.SmoothStep(0f, 1f, height / .34f));                   // grime thrown up along the foot
                    f *= 1f - .2f * streak[y] * Mathf.Pow(Mathf.Clamp01(height / .81f), .7f);             // rain streaks, strongest near the top
                    int edge = Mathf.Min(y, H - 1 - y);
                    if (edge < 4) f *= .32f; else if (edge < 9) f *= .82f;                                  // the joint between cast sections
                    float rf = r / (float)n / 255f * f, gf = g / (float)n / 255f * f * .995f, bf = b / (float)n / 255f * f * .98f;
                    foreach (var s in scuffs)
                    {
                        int along = ((y - s.y) % H + H) % H;
                        if (along >= s.len) continue;
                        float d = Mathf.Abs(x - s.x) / s.thick;
                        if (d >= 1f) continue;
                        float ends = Mathf.Min(1f, Mathf.Min(along, s.len - along) / 60f);
                        float a = s.strength * (1f - d * d) * ends * (.6f + .4f * soft);
                        rf = Mathf.Lerp(rf, .07f, a); gf = Mathf.Lerp(gf, .07f, a); bf = Mathf.Lerp(bf, .07f, a);
                    }
                    col[y * W + x] = new Color32((byte)Mathf.Clamp(rf * 255f, 0, 255), (byte)Mathf.Clamp(gf * 255f, 0, 255), (byte)Mathf.Clamp(bf * 255f, 0, 255), 255);
                    nor[y * W + x] = new Color32((byte)(nx / n), (byte)(ny / n), (byte)(nz / n), 255);
                }
            Directory.CreateDirectory(Gen + "/Materials");
            foreach (var (name, px, normal) in new[] { ("BarrierTex", col, false), ("BarrierNormal", nor, true) })
            {
                var tex = new Texture2D(W, H, TextureFormat.RGBA32, false); tex.SetPixels32(px); tex.Apply();
                string file = $"{Gen}/Materials/{name}.png";
                File.WriteAllBytes(file, tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(file);
                var imp = (TextureImporter)AssetImporter.GetAtPath(file);
                imp.anisoLevel = 8; imp.wrapMode = TextureWrapMode.Repeat; imp.maxTextureSize = 2048; imp.sRGBTexture = !normal;
                if (normal) imp.textureType = TextureImporterType.NormalMap;
                imp.SaveAndReimport();
            }
            var mat = Lit("Barrier", Color.white, .12f);
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Gen + "/Materials/BarrierTex.png"));
            mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Gen + "/Materials/BarrierNormal.png"));
            mat.EnableKeyword("_NORMALMAP");
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static void BuildBarriers(GameObject root, RoutePath p, Mats m)
        {
            var g = new GameObject("Barriers"); g.transform.SetParent(root.transform);
            var spans = new List<(float a, float b)>();
            float start = -1;
            for (float s = 0; s < p.Length; s += 5)
            {
                bool on = p.HasConcrete(s) && !p.InGate(s); // must match the collision rule exactly, or walls become invisible
                if (on && start < 0) start = s;
                if (!on && start >= 0) { spans.Add((start, s)); start = -1; }
            }
            var skin = BarrierMaterial();
            foreach (var (a, b) in spans)
            {
                Add(g, "Right", Extrude(p, 4.0f, a, b), skin, true);
            }
            Add(g, "Median", Extrude(p, -RoutePath.BarrierLeft, 0, p.Length), skin, true);
            Debug.Log("[FloridaSlice] barrier spans " + spans.Count);
            BuildGuardrails(g, p);
        }

        static GameObject Box(Transform parent, Vector3 pos, Quaternion rot, Vector3 size, Material mat, string name = "Box")
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            go.name = name; go.transform.SetParent(parent); go.transform.SetPositionAndRotation(pos, rot); go.transform.localScale = size;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        static void BuildOverpasses(GameObject root, RoutePath p, Func<float, float> south, Mats m)
        {
            var g = new GameObject("Overpasses"); g.transform.SetParent(root.transform);
            float last = -999; int count = 0;
            foreach (var o in p.File.overpasses.OrderBy(x => x.s))
            {
                if (o.s - last < 60) continue;
                last = o.s; count++;
                var rot = Quaternion.LookRotation(p.Tangent(o.s), Vector3.up);
                float mid = south(o.s) / 2f, span = -south(o.s) + 2 * p.HalfWidth(o.s) + 30f;
                var c = p.Point(o.s, mid);
                Box(g.transform, c + Vector3.up * 6.3f, rot, new Vector3(span, 1.2f, 14f), m.concrete, o.name).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.On;
                foreach (var lat in new[] { p.HalfWidth(o.s) + 7f, -p.HalfWidth(o.s) - RoutePath.BarrierLeft, south(o.s) - p.HalfWidth(o.s) - 7f })
                    Box(g.transform, p.Point(o.s, lat) + Vector3.up * 2.9f, rot, new Vector3(1.2f, 5.8f, 10f), m.concrete, "Pier");
                foreach (var lat in new[] { p.HalfWidth(o.s) + 7f, -p.HalfWidth(o.s) - RoutePath.BarrierLeft, south(o.s) - p.HalfWidth(o.s) - 7f }) Solid(o.s, lat, 5f, 0.6f, "pier");
            }
            Debug.Log("[FloridaSlice] overpasses " + count);
        }

        // Lightweight stand-ins until proper game-ready Florida vegetation is sourced.
        static void Cone(List<Vector3> v, List<int> t, Vector3 c, float r0, float r1, float h, int sides = 7)
        {
            int start = v.Count;
            for (int i = 0; i <= sides; i++)
            {
                float a = i * Mathf.PI * 2 / sides;
                var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                v.Add(c + d * r0); v.Add(c + d * r1 + Vector3.up * h);
                if (i > 0) { int q = start + (i - 1) * 2; t.AddRange(new[] { q, q + 1, q + 2, q + 2, q + 1, q + 3 }); }
            }
        }

        static Mesh PalmMesh(int variant)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var bark = new List<int>(); var leaf = new List<int>();
            var rnd = new System.Random(40 + variant);
            float bend = 0.35f + variant * 0.28f;
            Func<float, Vector3> spine = k => new Vector3(bend * k * k, 10f * k, 0);
            const int rings = 9, sides = 7;
            for (int r = 0; r <= rings; r++)
            {
                float k = r / (float)rings, rad = Mathf.Lerp(.27f, .15f, k) * (1f + 0.06f * Mathf.Sin(r * 2.7f));
                for (int s = 0; s <= sides; s++) { float a = s * Mathf.PI * 2 / sides; v.Add(spine(k) + new Vector3(Mathf.Cos(a) * rad, 0, Mathf.Sin(a) * rad)); uv.Add(new Vector2(s / (float)sides, k * 6f)); }
                if (r > 0) for (int s = 0; s < sides; s++) { int q = (r - 1) * (sides + 1) + s, w = sides + 1; bark.AddRange(new[] { q, q + w, q + 1, q + 1, q + w, q + w + 1 }); }
            }
            var top = spine(1f);
            int fronds = 15 + variant * 2;
            for (int f = 0; f < fronds; f++)
            {
                float az = f * 2.4f + (float)rnd.NextDouble() * .4f;
                float lift = (f % 3 == 0 ? 1.7f : f % 3 == 1 ? .9f : .25f) + (float)rnd.NextDouble() * .3f;
                float reach = 4.4f + (float)rnd.NextDouble() * 1.5f;
                var dir = new Vector3(Mathf.Cos(az), 0, Mathf.Sin(az)); var side = new Vector3(-dir.z, 0, dir.x);
                int start = v.Count; const int seg = 8;
                for (int i = 0; i <= seg; i++)
                {
                    float k = i / (float)seg, w = 0.68f * Mathf.Sin(Mathf.PI * Mathf.Min(.97f, k * .9f + .08f));
                    var c = top + dir * (reach * k) + Vector3.up * (lift * k - (lift + 2.7f) * k * k);
                    var droop = Vector3.down * w * .28f;
                    v.Add(c - side * w + droop); uv.Add(new Vector2(0, k)); v.Add(c + side * w + droop); uv.Add(new Vector2(1, k));
                    if (i > 0) { int q = start + (i - 1) * 2; leaf.AddRange(new[] { q, q + 2, q + 1, q + 1, q + 2, q + 3 }); }
                }
            }
            var mesh = new Mesh { indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.subMeshCount = 2; mesh.SetTriangles(bark, 0); mesh.SetTriangles(leaf, 1);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            var file = Gen + "/Meshes/Palm_" + variant + ".asset";
            AssetDatabase.DeleteAsset(file); AssetDatabase.CreateAsset(mesh, file);
            return mesh;
        }

        static Material FrondMaterial()
        {
            var tex = new Texture2D(128, 256, TextureFormat.RGBA32, true);
            var rnd = new System.Random(7);
            var tones = new Color[32];
            for (int i = 0; i < 32; i++) tones[i] = Color.Lerp(new Color(.27f, .5f, .13f), new Color(.56f, .72f, .22f), (float)rnd.NextDouble());
            for (int y = 0; y < 256; y++) for (int x = 0; x < 128; x++)
            {
                float d = Mathf.Abs(x - 63.5f) / 63.5f, k = y / 255f;
                float env = Mathf.Lerp(1f, .25f, k * k);
                float slant = y + d * 46f;
                bool blade = d < env && Mathf.Repeat(slant, 9f) < 5.2f;
                bool rib = d < .05f;
                var c = rib ? new Color(.42f, .45f, .18f) : tones[(int)(slant / 9f) & 31];
                c.a = blade || rib ? 1f : 0f;
                tex.SetPixel(x, y, c);
            }
            tex.Apply();
            const string file = Gen + "/Materials/Frond.png";
            File.WriteAllBytes(file, tex.EncodeToPNG());
            AssetDatabase.ImportAsset(file);
            var imp = (TextureImporter)AssetImporter.GetAtPath(file);
            imp.alphaIsTransparency = true; imp.mipMapsPreserveCoverage = true; imp.alphaTestReferenceValue = 0.4f; imp.SaveAndReimport();
            var mat = Lit("PalmFrond", Color.white, .25f);
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(file));
            mat.SetFloat("_AlphaClip", 1f); mat.SetFloat("_Cutoff", .4f); mat.EnableKeyword("_ALPHATEST_ON");
            mat.SetFloat("_Cull", 0f); mat.renderQueue = 2450; mat.enableInstancing = true;
            return mat;
        }

        [Serializable] class BuildingRow { public float h; public string k; public float[] p; }
        [Serializable] class BuildingFile { public BuildingRow[] items; }
        static readonly HashSet<(int, int)> occupied = new HashSet<(int, int)>();

        /// <summary>
        /// Office and tower walls, 8 bays by 8 floors (3.6 m by 3.4 m each). Kind 0: a glass curtain wall with aluminum
        /// mullions, a dark spandrel at each floor, sky and cloud reflections that drift across the face, and blinds at
        /// random heights. Kind 1: a white condo tower with slab edges, glass balcony rails and sliding doors.
        /// Kind 2: an office with ribbon windows between concrete bands. Kind 3: punched windows in stucco.
        /// </summary>
        static Material Facade(string name, Color wall, Color glass, int kind, int seed, float smooth)
        {
            var tex = PaintFacade(name, wall, glass, kind, seed);
            var mat = Lit(name, Color.white, smooth);
            mat.SetTexture("_BaseMap", tex);
            NightWindows(mat, name);
            return mat;
        }

        static Texture2D PaintFacade(string name, Color wall, Color glass, int kind, int seed)
        {
            const int size = 1024, cells = 8, cw = size / cells;
            var rnd = new System.Random(seed);
            var cv = new Canvas(size, size, wall); cv.PerMeter = cw / 3.5f;
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++) cv.px[y * size + x] = Grain(wall, x, y, seed + 900, .06f);
            // Glass tinted by what it reflects: brighter sky at the top of each pane, big soft clouds drifting across.
            Color Pane(int x, int y, float top)
            {
                float cloud = Noise(x / 150f, y / 110f, 7, 10, seed + 7);
                var c = Color.Lerp(glass * .78f, Color.Lerp(glass, new Color(.62f, .7f, .78f), .45f), top * .7f + cloud * .35f);
                c *= .95f + Hash(x / cw, y / cw, seed) * .1f; c.a = 1f; return c;
            }
            for (int fy = 0; fy < cells; fy++) for (int bx = 0; bx < cells; bx++)
            {
                int x0 = bx * cw, y0 = fy * cw;
                float blind = rnd.NextDouble() < (kind == 0 ? .25 : .35) ? (float)rnd.NextDouble() : 0f; // blinds pulled part way down
                var blindC = new Color(.78f, .76f, .7f) * (.9f + (float)rnd.NextDouble() * .15f);
                // Offices: some floors still lit for cleaning crews and late workers; condos: about half the units at home.
                if (Hash(bx, fy, seed + 31) < (kind == 0 ? .32f : kind == 1 ? .5f : .38f))
                {
                    var room = Hash(bx, fy, seed + 32) < .5f && kind == 0 ? new Color(.85f, .9f, 1f) : new Color(1f, .74f, .48f);
                    room *= .55f + .45f * Hash(bx, fy, seed + 33);
                    if (kind == 0) cv.Glow(x0 + 4, y0 + 24, x0 + cw, y0 + cw, room);
                    else if (kind == 1) cv.Glow(x0 + 6, y0 + 53, x0 + cw - 6, y0 + cw - 6, room);
                    else if (kind == 2) cv.Glow(x0, y0 + 44, x0 + cw, y0 + 100, room);
                    else cv.Glow(x0 + 40, y0 + 38, x0 + 88, y0 + 100, room);
                }
                switch (kind)
                {
                    case 0:
                        for (int y = y0 + 22; y < y0 + cw; y++) for (int x = x0; x < x0 + cw; x++)
                        {
                            float top = (y - y0 - 22) / (float)(cw - 22);
                            cv.px[y * size + x] = blind > 0 && top > 1f - blind * .6f ? Color.Lerp(Pane(x, y, top), blindC, .55f) : Pane(x, y, top);
                        }
                        // Every pane leans a hair its own way, as real curtain walls do, so reflections break from pane to pane.
                        cv.Relief(x0, y0 + 22, x0 + cw, y0 + cw, 0f, .95f); cv.Lean(x0 + 4, y0 + 24, x0 + cw / 2 - 1, y0 + cw, seed); cv.Lean(x0 + cw / 2 + 2, y0 + 24, x0 + cw, y0 + cw, seed); cv.Relief(x0, y0, x0 + cw, y0 + 22, .02f, .8f); cv.Relief(x0, y0 + 20, x0 + cw, y0 + 24, .08f, .6f); cv.Relief(x0, y0, x0 + 4, y0 + cw, .1f, .6f); cv.Relief(x0 + cw / 2 - 1, y0 + 22, x0 + cw / 2 + 2, y0 + cw, .08f, .6f);
                        cv.Rect(x0, y0, x0 + cw, y0 + 22, Color.Lerp(glass, wall, .5f) * .7f);   // spandrel
                        cv.Rect(x0, y0 + 20, x0 + cw, y0 + 24, new Color(.62f, .64f, .66f));     // transom
                        cv.Rect(x0, y0, x0 + 4, y0 + cw, new Color(.62f, .64f, .66f));            // mullion
                        cv.Rect(x0 + cw / 2 - 1, y0 + 22, x0 + cw / 2 + 2, y0 + cw, new Color(.55f, .57f, .6f));
                        break;
                    case 1:
                        cv.Rect(x0, y0, x0 + cw, y0 + 14, new Color(.95f, .95f, .93f));           // slab edge
                        cv.Relief(x0, y0, x0 + cw, y0 + 14, .25f, .15f); cv.Relief(x0 + 6, y0 + 14, x0 + cw - 6, y0 + cw - 6, -.1f, .92f); cv.Lean(x0 + 8, y0 + 54, x0 + cw / 2 - 2, y0 + cw - 8, seed); cv.Relief(x0, y0 + 14, x0 + cw, y0 + 50, .15f, .9f); cv.Relief(x0, y0 + 50, x0 + cw, y0 + 53, .2f, .5f);
                        for (int y = y0 + 14; y < y0 + cw - 6; y++) for (int x = x0 + 6; x < x0 + cw - 6; x++)
                        {
                            float top = (y - y0 - 14) / (float)(cw - 20);
                            cv.px[y * size + x] = blind > 0 && top > 1f - blind * .5f ? Color.Lerp(Pane(x, y, top), blindC, .7f) : Pane(x, y, top) * .85f;
                        }
                        cv.Rect(x0 + cw / 2 - 2, y0 + 14, x0 + cw / 2 + 2, y0 + cw - 6, new Color(.8f, .8f, .78f));
                        // The balcony's glass rail, lighter and see-through, with its cap.
                        cv.Rect(x0, y0 + 14, x0 + cw, y0 + 50, new Color(.6f, .75f, .8f), .45f);
                        cv.Rect(x0, y0 + 50, x0 + cw, y0 + 53, new Color(.85f, .86f, .86f));
                        if (bx % 4 == 0) cv.Rect(x0, y0, x0 + 8, y0 + cw, wall * .92f);
                        break;
                    case 2:
                        for (int y = y0 + 44; y < y0 + 100; y++) for (int x = x0; x < x0 + cw; x++)
                        {
                            float top = (y - y0 - 44) / 56f;
                            cv.px[y * size + x] = blind > 0 && top > 1f - blind * .7f ? Color.Lerp(Pane(x, y, top), blindC, .6f) : Pane(x, y, top);
                        }
                        cv.Relief(x0, y0 + 44, x0 + cw, y0 + 100, -.12f, .93f);
                        for (int mx = x0; mx < x0 + cw; mx += cw / 3) { cv.Lean(mx + 3, y0 + 45, mx + cw / 3, y0 + 99, seed); cv.Rect(mx, y0 + 44, mx + 3, y0 + 100, new Color(.5f, .52f, .55f)); cv.Relief(mx, y0 + 44, mx + 3, y0 + 100, -.04f, .55f); }
                        cv.Mul(x0, y0 + 38, x0 + cw, y0 + 44, .85f);
                        break;
                    default:
                        if (rnd.NextDouble() < .2) break;
                        for (int y = y0 + 38; y < y0 + 100; y++) for (int x = x0 + 40; x < x0 + 88; x++) cv.px[y * size + x] = Pane(x, y, (y - y0 - 38) / 62f);
                        cv.Frame(x0 + 38, y0 + 36, x0 + 90, y0 + 102, 3, new Color(.93f, .93f, .9f));
                        cv.Relief(x0 + 38, y0 + 36, x0 + 90, y0 + 102, .03f, .3f); cv.Relief(x0 + 41, y0 + 39, x0 + 87, y0 + 99, -.08f, .92f);
                        break;
                }
            }
            return cv.Save(name);
        }

        /// <summary>Gives a wall material its night picture: emission off by day (DayNight turns it up after dark).</summary>
        static void NightWindows(Material mat, string texName)
        {
            if (!Glows.TryGetValue(texName, out var g)) return;
            mat.SetTexture("_EmissionMap", g); mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", Color.black);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(mat);
        }

        const int FacadeCount = 10, RoofSlot = 10, ApronSlot = 11, SlotCount = 12;
        class Bucket
        {
            public List<Vector3>[] v; public List<Vector2>[] uv; public List<int>[] t;
            public Bucket(int n)
            {
                v = new List<Vector3>[n]; uv = new List<Vector2>[n]; t = new List<int>[n];
                for (int i = 0; i < n; i++) { v[i] = new List<Vector3>(); uv[i] = new List<Vector2>(); t[i] = new List<int>(); }
            }
        }

        static Dictionary<(int, int), List<float>> cells;
        static RoutePath lookupPath;
        static Func<float, float> lookupSouth;

        static void PrepareLookup(RoutePath p, Func<float, float> south)
        {
            lookupPath = p; lookupSouth = south;
            cells = new Dictionary<(int, int), List<float>>();
            for (float s = 0; s < p.Length; s += 20f)
            {
                var c = p.Center(s); var key = ((int)Mathf.Floor(c.x / 150f), (int)Mathf.Floor(c.z / 150f));
                if (!cells.TryGetValue(key, out var list)) cells[key] = list = new List<float>();
                list.Add(s);
            }
        }

        static bool Locate(Vector2 q, out float s, out float lat)
        {
            int cx = (int)Mathf.Floor(q.x / 150f), cz = (int)Mathf.Floor(q.y / 150f);
            float best = float.MaxValue; s = -1; lat = 0;
            for (int ring = 1; ring <= 6 && s < 0; ring += 5)
                for (int a = -ring; a <= ring; a++) for (int b = -ring; b <= ring; b++)
                    if (cells.TryGetValue((cx + a, cz + b), out var list))
                        foreach (var ss in list) { var c = lookupPath.Center(ss); float d = (c.x - q.x) * (c.x - q.x) + (c.z - q.y) * (c.z - q.y); if (d < best) { best = d; s = ss; } }
            if (s < 0) return false;
            var at = lookupPath.Center(s);
            lat = Vector3.Dot(new Vector3(q.x, at.y, q.y) - at, lookupPath.Right(s));
            return true;
        }

        static bool OnRoad(Vector2 q, float margin = 14f)
        {
            if (!Locate(q, out var s, out var lat)) return false;
            return lat > lookupSouth(s) - lookupPath.HalfWidth(s) - margin && lat < lookupPath.HalfWidth(s) + margin + 2f;
        }

        static void Fan(Bucket bk, int slot, List<Vector2> pts, float y, float uvScale)
        {
            var c = new Vector2(pts.Average(q => q.x), pts.Average(q => q.y));
            var v = bk.v[slot]; var uv = bk.uv[slot]; int n = v.Count;
            v.Add(new Vector3(c.x, y, c.y)); uv.Add(c / uvScale);
            for (int i = 0; i < pts.Count; i++)
            {
                v.Add(new Vector3(pts[i].x, y, pts[i].y)); uv.Add(pts[i] / uvScale);
                bk.t[slot].AddRange(new[] { n, n + 1 + (i + 1) % pts.Count, n + 1 + i });
            }
        }

        static void Walls(Bucket bk, int style, List<Vector2> pts, float y0, float y1, float shift)
        {
            const float TileU = 28.8f, TileV = 27.2f;
            float run = shift;
            for (int i = 0; i < pts.Count; i++)
            {
                var a = pts[i]; var c = pts[(i + 1) % pts.Count]; float len = (c - a).magnitude;
                var v = bk.v[style]; var uv = bk.uv[style]; int n = v.Count;
                v.Add(new Vector3(a.x, y0, a.y)); v.Add(new Vector3(a.x, y1, a.y)); v.Add(new Vector3(c.x, y0, c.y)); v.Add(new Vector3(c.x, y1, c.y));
                float u0 = Mathf.Round(run / 3.6f) * 3.6f / TileU, u1 = u0 + Mathf.Max(1f, Mathf.Round(len / 3.6f)) * 3.6f / TileU, top = Mathf.Max(1f, Mathf.Round((y1 - y0) / 3.4f)) * 3.4f / TileV;
                uv.Add(new Vector2(u0, shift)); uv.Add(new Vector2(u0, shift + top)); uv.Add(new Vector2(u1, shift)); uv.Add(new Vector2(u1, shift + top));
                bk.t[style].AddRange(new[] { n, n + 1, n + 2, n + 2, n + 1, n + 3 });
                run += len;
            }
        }

        static Bucket Get(Dictionary<(int, int), Bucket> map, Vector2 at, float size, int slots = SlotCount)
        {
            var key = ((int)Mathf.Floor(at.x / size), (int)Mathf.Floor(at.y / size));
            if (!map.TryGetValue(key, out var bk)) map[key] = bk = new Bucket(slots);
            return bk;
        }

        static int Flush(Dictionary<(int, int), Bucket> map, string name, Material[] mats, int slots, bool shadows)
        {
            var parent = new GameObject(name); int chunk = 0;
            foreach (var bk in map.Values)
            {
                var mesh = new Mesh { indexFormat = IndexFormat.UInt32 };
                var all = new List<Vector3>(); var allUv = new List<Vector2>(); var subs = new List<int[]>();
                for (int i = 0; i < slots; i++) { int off = all.Count; all.AddRange(bk.v[i]); allUv.AddRange(bk.uv[i]); subs.Add(bk.t[i].Select(x => x + off).ToArray()); }
                mesh.SetVertices(all); mesh.SetUVs(0, allUv); mesh.subMeshCount = slots;
                for (int i = 0; i < slots; i++) mesh.SetTriangles(subs[i], i);
                mesh.RecalculateNormals(); mesh.RecalculateBounds();
                var meshFile = $"{Gen}/Meshes/{name}_{chunk++}.asset";
                AssetDatabase.DeleteAsset(meshFile); AssetDatabase.CreateAsset(mesh, meshFile);
                var go = new GameObject(name + "Block", typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(parent.transform);
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.GetComponent<MeshRenderer>(); r.sharedMaterials = mats;
                r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            }
            return chunk;
        }

        static bool Inside(List<Vector2> poly, Vector2 q)
        {
            bool inside = false;
            for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
                if ((poly[i].y > q.y) != (poly[j].y > q.y) && q.x < (poly[j].x - poly[i].x) * (q.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x) inside = !inside;
            return inside;
        }

        static readonly List<Vector2> exitCorridor = new List<Vector2>();
        /// <summary>The truck yards and gas station (10.5d) count as exit road too: nothing is planted or built on them.</summary>
        static void AddLots(RoutePath path)
        {
            foreach (var site in path.Sites)
                for (float s = 0f; s <= site.Length; s += 8f) for (float l = -site.Half; l <= site.Half; l += 8f) { var w = site.World(s, l); exitCorridor.Add(new Vector2(w.x, w.z)); }
        }

        static bool NearExit(Vector2 q, float margin)
        {
            float m2 = margin * margin;
            foreach (var c in exitCorridor) if ((c - q).sqrMagnitude < m2) return true;
            return false;
        }

        // Every exit has the same engineered shape, placed at a real exit: a lane peeling off the shoulder, a wide sweep down to street level, and a merge lane back on.
        static void ComputeExits(RoutePath p)
        {
            const float minGap = 1900f, first = 900f, clearOverpass = 60f, streetY = .35f;
            var rows = new List<RouteExitRow>();
            float last = -9999f;
            foreach (var e in p.File.exits.Where(x => System.Text.RegularExpressions.Regex.IsMatch(x.@ref ?? "", "^[0-9]+[A-Z]?$")).OrderBy(x => x.s))
            {
                if (rows.Count >= 20) break; // every exit the spacing allows, through Fort Lauderdale (5b.3 ends at one)
                float at = -1f;
                for (int n = 0; n <= 12 && at < 0f; n++)
                {
                    float c = e.s + (n % 2 == 0 ? n : -n - 1) * 20f;
                    if (c < first || c - last < minGap || c + RoutePath.ExitSpan > p.Length - 200f) continue;
                    if (!p.File.overpasses.Any(o => o.s > c - clearOverpass && o.s < c + RoutePath.ExitSpan + clearOverpass)) at = c;
                }
                if (at < 0f) continue;
                var xyz = new List<float>();
                int steps = Mathf.RoundToInt(RoutePath.ExitSpan / 5f);
                for (int i = 0; i <= steps; i++)
                {
                    float d = RoutePath.ExitSpan * i / steps, s = at + d;
                    var q = p.Point(s, p.HalfWidth(s) + RoutePath.ExitOffset(d));
                    float k = RoutePath.ExitBlend(d);
                    xyz.Add(q.x); xyz.Add(Mathf.Lerp(q.y, streetY, k)); xyz.Add(q.z);
                }
                rows.Add(new RouteExitRow { divergeS = at, mergeS = at + RoutePath.ExitSpan, xyz = xyz.ToArray() });
                last = at;
            }
            var data = new RouteExitFile { items = rows.ToArray() };
            string outFile = $"Assets/Resources/Data/Routes/{RouteId}_exits.json";
            File.WriteAllText(outFile, JsonUtility.ToJson(data));
            AssetDatabase.ImportAsset(outFile);
            p.LoadJunctions(data);
            exitCorridor.Clear();
            foreach (var j in p.Junctions)
                for (float s = 0f; s < j.road.Length; s += 8f) { var c = j.road.Center(s); exitCorridor.Add(new Vector2(c.x, c.z)); }
            AddLots(p);
            Debug.Log("[FloridaSlice] drivable exits " + rows.Count + ": " + string.Join(", ", rows.Select(r => Mathf.RoundToInt(r.divergeS))));
        }

        static void BuildExitRoads(GameObject root, RoutePath p, Mats m)
        {
            var g = new GameObject("DrivableExits"); g.transform.SetParent(root.transform);
            foreach (var j in p.Junctions)
            {
                var r = j.road; Func<float, float> h = r.HalfWidth; float open = RoutePath.ExitOpen, gap = RoutePath.ExitWallGap;
                // Stays on the shoulder at both ends, so it never paints over the highway's lanes.
                Func<float, float> leftEdge = s => -h(s) - Mathf.Lerp(.2f, gap, Mathf.Min(Mathf.InverseLerp(open, open + 20f, s), Mathf.InverseLerp(open, open + 20f, r.Length - s)));
                float pave = RoutePath.ExitHold; // beside the highway the pavement belongs to the highway
                Add(g, "Road", Ribbon(r, leftEdge, s => h(s) + gap, 0.05f, 7, 7, pave - 12f, r.Length - pave + 12f, 3f, uFromLeft: true), m.asphalt);
                Add(g, "DeckShadow", Ribbon(r, s => -h(s) - gap - .2f, s => h(s) + gap + .2f, -1.2f, 7, 7, pave, r.Length - pave, 3f), m.concrete, ShadowCastingMode.ShadowsOnly);
                Add(g, "EdgeL", Ribbon(r, s => -h(s) - .08f, s => -h(s) + .08f, 0.07f, 1, 1, pave, r.Length - pave, 3f), m.roadYellow);
                Add(g, "EdgeR", Ribbon(r, s => h(s) - .08f, s => h(s) + .08f, 0.07f, 1, 1, pave, r.Length - pave, 3f), m.roadWhite);
                Add(g, "WallL", WallStrip(r, s => -h(s) - gap, open, r.Length - open, -0.1f, 0.9f), m.concrete, true);
                Add(g, "WallR", WallStrip(r, s => h(s) + gap, RoutePath.ExitTaper, r.Length - RoutePath.ExitTaper, -0.1f, 0.9f), m.concrete, true);
                for (float s = 15f; s < r.Length; s += 24f)
                {
                    float y = r.Center(s).y; if (y < 2.4f) continue;
                    var at = r.Center(s);
                    Box(g.transform, new Vector3(at.x, y / 2f - .4f, at.z), Quaternion.identity, new Vector3(1.3f, y - .8f, 1.3f), m.concrete, "Pillar");
                }
            }
        }


        [Serializable] class GroundRow { public float w; public float[] p; }
        [Serializable] class GroundFile { public GroundRow[] roads; public GroundRow[] lots; }

        static void BuildGroundDetail(RoutePath p, Mats m)
        {
            var file = $"Tools/Data/{RouteId}_ground.json";
            if (!File.Exists(file)) { Debug.LogError("[FloridaSlice] no ground data"); return; }
            var data = JsonUtility.FromJson<GroundFile>(File.ReadAllText(file));
            var street = Lit("LocalStreet", new Color(.58f, .58f, .57f), .15f, "asphalt_02");
            var line = Lit("StreetLine", new Color(.86f, .68f, .15f), .2f);
            var stripes = new Texture2D(64, 64, TextureFormat.RGBA32, true);
            for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++)
                stripes.SetPixel(x, y, (x < 3 && y > 6) ? new Color(.86f, .86f, .82f) : new Color(.3f, .3f, .3f) * (1f + (x * 7 + y * 13) % 5 * .012f));
            stripes.Apply();
            const string sf = Gen + "/Materials/ParkingStripes.png";
            File.WriteAllBytes(sf, stripes.EncodeToPNG()); AssetDatabase.ImportAsset(sf);
            var lot = Lit("ParkingLot", Color.white, .15f);
            lot.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(sf));
            var mats = new[] { street, line, lot };
            var map = new Dictionary<(int, int), Bucket>();
            int seg = 0;
            foreach (var r in data.roads)
                for (int i = 0; i + 3 < r.p.Length; i += 2)
                {
                    var a = new Vector2(r.p[i], r.p[i + 1]); var b = new Vector2(r.p[i + 2], r.p[i + 3]);
                    if (OnRoad((a + b) / 2f, 3f)) continue;
                    var bk = Get(map, (a + b) / 2f, 1200f);
                    var dir = (b - a).normalized; var n = new Vector2(-dir.y, dir.x);
                    Strip(bk, 0, a, b, n * r.w / 2f, -0.17f, r.w);
                    if (r.w >= 10f) Strip(bk, 1, a, b, n * .09f, -0.155f, 1f);
                    seg++;
                }
            foreach (var l in data.lots)
            {
                var pts = new List<Vector2>();
                for (int i = 0; i + 1 < l.p.Length; i += 2) pts.Add(new Vector2(l.p[i], l.p[i + 1]));
                if (pts.Any(q => OnRoad(q, 3f) || NearExit(q, 8f))) continue;
                float area = 0;
                for (int i = 0; i < pts.Count; i++) { var a = pts[i]; var c = pts[(i + 1) % pts.Count]; area += a.x * c.y - c.x * a.y; }
                if (area < 0) pts.Reverse();
                Fan(Get(map, pts[0], 1200f), 2, pts, -0.16f, 5.4f);
            }
            Flush(map, "Streets", mats, 3, false);
            Debug.Log($"[FloridaSlice] street segments {seg}");
        }

        static void Strip(Bucket bk, int slot, Vector2 a, Vector2 b, Vector2 half, float y, float uvW)
        {
            var v = bk.v[slot]; var uv = bk.uv[slot]; int n = v.Count; float len = (b - a).magnitude;
            v.Add(new Vector3(a.x - half.x, y, a.y - half.y)); v.Add(new Vector3(a.x + half.x, y, a.y + half.y));
            v.Add(new Vector3(b.x - half.x, y, b.y - half.y)); v.Add(new Vector3(b.x + half.x, y, b.y + half.y));
            uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(uvW / 7f, 0)); uv.Add(new Vector2(0, len / 7f)); uv.Add(new Vector2(uvW / 7f, len / 7f));
            bk.t[slot].AddRange(new[] { n, n + 1, n + 2, n + 2, n + 1, n + 3 });
        }

        static Mesh WallStrip(RoutePath p, Func<float, float> lat, float from, float to, float y0, float y1)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            int rows = Mathf.Max(1, Mathf.CeilToInt((to - from) / 8f));
            for (int r = 0; r <= rows; r++)
            {
                float s = from + (to - from) * r / rows; var c = p.Point(s, lat(s));
                v.Add(c + Vector3.up * y0); v.Add(c + Vector3.up * y1);
                uv.Add(new Vector2(s / 4f, 0)); uv.Add(new Vector2(s / 4f, (y1 - y0) / 4f));
                if (r > 0) { int a = (r - 1) * 2; t.AddRange(new[] { a, a + 1, a + 2, a + 2, a + 1, a + 3 }); }
            }
            // The back face needs its own vertices: shared ones average opposite normals to zero and render black.
            int front = v.Count, frontTris = t.Count;
            v.AddRange(v.ToArray()); uv.AddRange(uv.ToArray());
            for (int i = 0; i < frontTris; i += 3) t.AddRange(new[] { t[i] + front, t[i + 2] + front, t[i + 1] + front });
            return Finish(v, uv, t);
        }

        static void BuildPillars(GameObject root, RoutePath p, Func<float, float> south, Mats m)
        {
            var g = new GameObject("Pillars"); g.transform.SetParent(root.transform);
            int count = 0;
            for (float s = 16f; s < p.Length; s += 32f)
            {
                float y = p.Center(s).y;
                if (y < 2.4f || (y < FillTop && !p.IsBridge(s))) continue; // lower than that it stands on earth fill
                var rot = Quaternion.LookRotation(p.Tangent(s), Vector3.up);
                foreach (var c in new[] { 0f, south(s) })
                {
                    var at = p.Point(s, c); float top = y - 1.5f;
                    Box(g.transform, new Vector3(at.x, top / 2f, at.z), rot, new Vector3(1.7f, top, 1.5f), m.concrete, "Pillar");
                    Box(g.transform, new Vector3(at.x, y - 1.15f, at.z), rot, new Vector3(p.HalfWidth(s) * 2f + 2f, 1.1f, 1.8f), m.concrete, "Cap");
                    count++;
                }
            }
            Debug.Log("[FloridaSlice] pillars " + count);
        }

        static void BuildSoundWalls(GameObject root, RoutePath p, Func<float, float> south, Mats m)
        {
            var g = new GameObject("SoundWalls"); g.transform.SetParent(root.transform);
            var panels = Textured("SoundWall", MakeConcrete("SoundWallTex", new Color(.78f, .75f, .68f), 2), .15f);
            float start = -1; int count = 0;
            for (float s = 0; s < p.Length; s += 10f)
            {
                bool on = p.HasSoundWall(s);
                if (on && start < 0) start = s;
                if ((!on || s + 10f >= p.Length) && start >= 0)
                {
                    float a = start; start = -1;
                    Add(g, "North", WallStrip(p, q => p.HalfWidth(q) + RoutePath.SoundWallOffset, a, s, -0.3f, 5.2f), panels, true);
                    Add(g, "South", WallStrip(p, q => south(q) - p.HalfWidth(q) - RoutePath.SoundWallOffset, a, s, -0.3f, 5.2f), panels, true);
                    count++;
                }
            }
            Debug.Log("[FloridaSlice] sound wall sections " + count);
        }

        static void LampBox(List<Vector3> v, List<int> t, Vector3 c, Vector3 size)
        {
            int n = v.Count;
            for (int i = 0; i < 8; i++) v.Add(c + new Vector3((i & 1) == 0 ? -size.x : size.x, (i & 2) == 0 ? -size.y : size.y, (i & 4) == 0 ? -size.z : size.z) * .5f);
            int[] q = { 0, 2, 1, 1, 2, 3, 4, 5, 6, 5, 7, 6, 0, 1, 4, 1, 5, 4, 2, 6, 3, 3, 6, 7, 0, 4, 2, 2, 4, 6, 1, 3, 5, 3, 7, 5 };
            foreach (var i in q) t.Add(n + i);
        }

        // Twin-arm lights standing on the concrete median, as on urban stretches of I-95.
        static void BuildLamps(RoutePath p)
        {
            var v = new List<Vector3>(); var t = new List<int>();
            Cone(v, t, Vector3.zero, .13f, .08f, 12.5f, 8);
            LampBox(v, t, new Vector3(1.7f, 12.5f, 0), new Vector3(3.4f, .09f, .09f));
            LampBox(v, t, new Vector3(-1.7f, 12.5f, 0), new Vector3(3.4f, .09f, .09f));
            LampBox(v, t, new Vector3(3.5f, 12.42f, 0), new Vector3(.75f, .13f, .32f));
            LampBox(v, t, new Vector3(-3.5f, 12.42f, 0), new Vector3(.75f, .13f, .32f));
            var mesh = new Mesh { indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(v); mesh.SetTriangles(t, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            var file = Gen + "/Meshes/StreetLamp.asset";
            AssetDatabase.DeleteAsset(file); AssetDatabase.CreateAsset(mesh, file);
            var mat = Lit("LampSteel", new Color(.47f, .49f, .5f), .45f); mat.enableInstancing = true;
            var g = new GameObject("StreetLamps");
            int count = 0;
            for (float s = 40f; s < p.Length - 30f; s += 75f)
            {
                var go = new GameObject("Lamp", typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(g.transform);
                go.transform.position = p.Point(s, -p.HalfWidth(s) - RoutePath.BarrierLeft) + Vector3.up * .7f;
                go.transform.rotation = Quaternion.LookRotation(p.Tangent(s), Vector3.up);
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                go.GetComponent<MeshRenderer>().sharedMaterial = mat;
                count++;
            }
            Debug.Log("[FloridaSlice] street lamps " + count);
        }

        static void BuildTrees(RoutePath p, Func<float, float> south)
        {
            var bark = Lit("PalmBark", new Color(.56f, .49f, .39f), .1f); bark.enableInstancing = true;
            var frond = FrondMaterial();
            var palms = new[] { PalmMesh(0), PalmMesh(1), PalmMesh(2) };
            var dome = new List<Vector3>(); var domeT = new List<int>();
            Cone(dome, domeT, Vector3.zero, .95f, .55f, .55f, 7); Cone(dome, domeT, Vector3.up * .55f, .55f, .04f, .4f, 7);
            var shrubMesh = new Mesh(); shrubMesh.SetVertices(dome); shrubMesh.SetTriangles(domeT, 0); shrubMesh.RecalculateNormals(); shrubMesh.RecalculateBounds();
            AssetDatabase.DeleteAsset(Gen + "/Meshes/Shrub.asset"); AssetDatabase.CreateAsset(shrubMesh, Gen + "/Meshes/Shrub.asset");
            var shrubMat = Lit("Shrub", new Color(.13f, .36f, .13f), .12f); shrubMat.enableInstancing = true;
            var g = new GameObject("Trees");
            var rnd = new System.Random(95);
            const int count = 2200;
            float gap = p.Length / count;
            for (int i = 0; i < count; i++)
            {
                float s = (i + (float)rnd.NextDouble()) * gap, off = 12f + (float)(rnd.NextDouble() * rnd.NextDouble()) * 190f;
                bool right = rnd.NextDouble() < .55;
                float lat = right ? p.HalfWidth(s) + off : south(s) - p.HalfWidth(s) - off;
                var spot = p.Point(s, lat);
                if (occupied.Contains(((int)(spot.x / 30f), (int)(spot.z / 30f))) || OnRoad(new Vector2(spot.x, spot.z), 11f) || NearExit(new Vector2(spot.x, spot.z), 8f)) continue;
                var t = new GameObject("Palm", typeof(MeshFilter), typeof(MeshRenderer));
                t.transform.SetParent(g.transform);
                t.transform.position = new Vector3(spot.x, -.25f, spot.z);
                t.transform.rotation = Quaternion.Euler(0, (float)rnd.NextDouble() * 360f, 0);
                t.transform.localScale = Vector3.one * (.85f + (float)rnd.NextDouble() * .55f);
                t.GetComponent<MeshFilter>().sharedMesh = palms[rnd.Next(3)];
                t.GetComponent<MeshRenderer>().sharedMaterials = new[] { bark, frond };
                Solid(s, lat, 0.3f, 0.3f, "tree");
            }
            var sg = new GameObject("Shrubs");
            for (int i = 0; i < 2600; i++)
            {
                float s = (float)rnd.NextDouble() * p.Length, off = 10f + (float)rnd.NextDouble() * 45f;
                bool right = rnd.NextDouble() < .5;
                float lat = right ? p.HalfWidth(s) + off : south(s) - p.HalfWidth(s) - off;
                var spot = p.Point(s, lat);
                if (occupied.Contains(((int)(spot.x / 30f), (int)(spot.z / 30f))) || OnRoad(new Vector2(spot.x, spot.z), 9f) || NearExit(new Vector2(spot.x, spot.z), 8f)) continue;
                var t = new GameObject("Shrub", typeof(MeshFilter), typeof(MeshRenderer));
                t.transform.SetParent(sg.transform);
                t.transform.position = new Vector3(spot.x, -.25f, spot.z);
                t.transform.localScale = new Vector3(1f + (float)rnd.NextDouble() * 1.8f, .8f + (float)rnd.NextDouble() * .9f, 1f + (float)rnd.NextDouble() * 1.8f);
                t.GetComponent<MeshFilter>().sharedMesh = shrubMesh;
                var r = t.GetComponent<MeshRenderer>(); r.sharedMaterial = shrubMat; r.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        static Bounds Bounds(GameObject g)
        {
            var rs = g.GetComponentsInChildren<Renderer>();
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        static PlayerCar BuildCar(Camera cam, Mats m)
        {
            var root = new GameObject("PlayerCar");
            var player = root.AddComponent<PlayerCar>();
            root.AddComponent<TrafficManager>();
            player.chaseCamera = cam;
            player.routeId = RouteId;
            AssignHudFonts(player);
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(CarPath);
            if (model == null) { Debug.LogError("[FloridaSlice] car model missing"); return player; }
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
            PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            var holder = new GameObject("Model");
            holder.transform.SetParent(root.transform, false);
            inst.transform.position = Vector3.zero;
            var b = Bounds(inst);
            inst.transform.localScale *= 4.63f / Mathf.Max(b.size.x, b.size.z);
            b = Bounds(inst);

            // Rest the car on its tires. Overall bounds are unreliable because some interior meshes overshoot.
            var wheels = inst.GetComponentsInChildren<MeshRenderer>().Where(r => r.name.Contains("wheels")).ToList();
            float ground = wheels.Min(r => r.bounds.min.y);
            inst.transform.position -= new Vector3(b.center.x, ground, b.center.z);
            inst.transform.SetParent(holder.transform, true);
            Debug.Log($"[FloridaSlice] car lowered by {ground:F2} m onto its tires");

            FixCarMaterials(inst);
            RemoveBadges(inst);
            SplitWheels(root.transform, wheels);
            BuildSteeringPivot(holder.transform, inst);
            MakeBodyDeformable(inst);
            BuildMirrors(holder.transform, inst);
            BuildShifter(holder.transform, inst);
            BuildGauges(holder.transform, m);
            var smokeShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            var smokeMat = new Material(smokeShader); smokeMat.SetFloat("_Surface", 1f); smokeMat.SetFloat("_Blend", 0f); smokeMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); smokeMat.renderQueue = 3000;
            smokeMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha); smokeMat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha); smokeMat.SetInt("_ZWrite", 0);
            smokeMat.SetTexture("_BaseMap", SoftDot());
            player.smokeMaterial = Save(smokeMat, "Smoke");
            return player;
        }

        // Corrects problems in the downloaded model: leaky roof shadows, heavy glass tint and broken paint normals.
        static void FixCarMaterials(GameObject inst)
        {
            var copies = new Dictionary<Material, Material>();
            foreach (var r in inst.GetComponentsInChildren<MeshRenderer>())
            {
                bool glass = r.name.Contains("windows");
                r.shadowCastingMode = glass ? ShadowCastingMode.Off : ShadowCastingMode.TwoSided;
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var src = mats[i];
                    bool paint = src.name.StartsWith("main_paint") || src.name.StartsWith("tyre");
                    if (!glass && !paint) continue;
                    if (!copies.TryGetValue(src, out var copy))
                    {
                        copy = new Material(src);
                        if (paint && copy.HasProperty("normalTexture")) { copy.SetTexture("normalTexture", null); copy.DisableKeyword("_NORMALMAP"); }
                        if (glass && copy.HasProperty("baseColorFactor")) { var c = copy.GetColor("baseColorFactor"); c.a *= 0.3f; copy.SetColor("baseColorFactor", c); }
                        Debug.Log($"[Check] {src.name} shader {src.shader.name} hasNormal {src.HasProperty("normalTexture")} hasColor {src.HasProperty("baseColorFactor")}");
                        Save(copy, "Car_" + src.name.Replace(".", "_"));
                        copies[src] = copy;
                    }
                    mats[i] = copy;
                }
                r.sharedMaterials = mats;
            }
        }

        static void SplitWheels(Transform root, List<MeshRenderer> wheels)
        {
            string[] names = { "FL", "FR", "RL", "RR" };
            Func<Vector3, int> quadrant = p => (p.z > 0 ? 0 : 2) + (p.x < 0 ? 0 : 1);
            var pivotMin = new Vector3[4]; var pivotMax = new Vector3[4]; var seen = new bool[4];
            foreach (var r in wheels)
            {
                var mesh = r.GetComponent<MeshFilter>().sharedMesh; var m = r.transform.localToWorldMatrix;
                foreach (var v in mesh.vertices)
                {
                    var w = m.MultiplyPoint3x4(v); int q = quadrant(w);
                    if (!seen[q]) { pivotMin[q] = pivotMax[q] = w; seen[q] = true; }
                    pivotMin[q] = Vector3.Min(pivotMin[q], w); pivotMax[q] = Vector3.Max(pivotMax[q], w);
                }
            }
            for (int q = 0; q < 4; q++)
            {
                var pivot = (pivotMin[q] + pivotMax[q]) / 2f;
                var node = new GameObject("Wheel_" + names[q]).transform;
                node.SetParent(root, false); node.position = pivot;
                var spin = new GameObject("Spin").transform;
                spin.SetParent(node, false);
                foreach (var r in wheels)
                {
                    var src = r.GetComponent<MeshFilter>().sharedMesh; var m = r.transform.localToWorldMatrix;
                    var verts = src.vertices; var norms = src.normals; var uvs = src.uv; var tris = src.triangles;
                    var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
                    var map = new Dictionary<int, int>();
                    for (int i = 0; i < tris.Length; i += 3)
                    {
                        var c = (m.MultiplyPoint3x4(verts[tris[i]]) + m.MultiplyPoint3x4(verts[tris[i + 1]]) + m.MultiplyPoint3x4(verts[tris[i + 2]])) / 3f;
                        if (quadrant(c) != q) continue;
                        for (int j = 0; j < 3; j++)
                        {
                            int id = tris[i + j];
                            if (!map.TryGetValue(id, out int ni))
                            {
                                ni = v.Count; map[id] = ni;
                                v.Add(m.MultiplyPoint3x4(verts[id]) - pivot);
                                n.Add(m.MultiplyVector(norms[id]).normalized);
                                uv.Add(uvs[id]);
                            }
                            t.Add(ni);
                        }
                    }
                    if (t.Count == 0) continue;
                    var mesh = new Mesh { indexFormat = IndexFormat.UInt32 };
                    mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.SetTriangles(t, 0);
                    mesh.RecalculateTangents(); mesh.RecalculateBounds();
                    var file = $"{Gen}/Meshes/Wheel_{names[q]}_{meshCount++}.asset";
                    AssetDatabase.DeleteAsset(file); AssetDatabase.CreateAsset(mesh, file);
                    var go = new GameObject(r.sharedMaterial.name, typeof(MeshFilter), typeof(MeshRenderer));
                    go.transform.SetParent(spin, false);
                    go.GetComponent<MeshFilter>().sharedMesh = mesh;
                    go.GetComponent<MeshRenderer>().sharedMaterials = r.sharedMaterials;
                }
            }
            foreach (var r in wheels) UnityEngine.Object.DestroyImmediate(r.gameObject);
        }

        // Live instruments laid over the model's painted-on dials. Positions measured from the instrument panel.
        static void BuildGauges(Transform holder, Mats m)
        {
            var root = new GameObject("Gauges").transform;
            root.SetParent(holder, false); root.localPosition = new Vector3(0, 0, 0.872f);
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            Func<string, Color, Material> mat = (n, c) => { var x = new Material(unlit); x.SetColor("_BaseColor", c); return Save(x, n); };
            var face = mat("GaugeFace", new Color(.035f, .04f, .05f));
            var tick = mat("GaugeTick", new Color(.92f, .93f, .95f));
            var needle = mat("GaugeNeedle", new Color(1f, .16f, .08f));
            const float y = 0.95f, r = 0.058f;
            string[] speed = { "0", "20", "40", "60", "80", "100", "120", "140" };
            string[] tach = { "0", "1", "2", "3", "4", "5", "6", "7", "8" };
            Dial(root, "Tach", -0.48f, y, r, tach, face, tick, needle, m);
            Dial(root, "Speed", -0.28f, y, r, speed, face, tick, needle, m);

            Part(root, "Screen", new Vector3(-0.38f, y, 0), Quaternion.identity, Quad(0.062f, 0.098f, false), face);
            Label(root, "SpeedText", new Vector3(-0.38f, y + 0.012f, -0.001f), "0", 0.022f, m);
            Label(root, "MphText", new Vector3(-0.38f, y - 0.008f, -0.001f), "MPH", 0.007f, m);
            Label(root, "GearText", new Vector3(-0.38f, y - 0.03f, -0.001f), "P", 0.016f, m);
        }

        static void Dial(Transform root, string name, float x, float y, float r, string[] labels, Material face, Material tick, Material needle, Mats m)
        {
            var c = new Vector3(x, y, 0);
            Part(root, name + "Face", c, Quaternion.identity, Disc(r), face);
            for (int i = 0; i < labels.Length; i++)
            {
                float a = 135f - 270f * i / (labels.Length - 1);
                var rot = Quaternion.Euler(0, 0, a);
                Part(root, name + "Tick", c + rot * Vector3.up * (r * .88f) + Vector3.back * .0006f, rot, Quad(.0022f, r * .17f, false), tick);
                Label(root, name + "Label", c + rot * Vector3.up * (r * .62f) + Vector3.back * .0008f, labels[i], 0.0095f, m);
            }
            var pivot = new GameObject(name + "Needle").transform;
            pivot.SetParent(root, false); pivot.localPosition = c + Vector3.back * .0014f;
            Part(pivot, "Blade", Vector3.zero, Quaternion.identity, Quad(.003f, r * .84f, true), needle);
            Part(root, name + "Hub", c + Vector3.back * .002f, Quaternion.identity, Disc(r * .1f), tick);
        }

        static void Part(Transform parent, string name, Vector3 pos, Quaternion rot, Mesh mesh, Material mat)
        {
            var file = $"{Gen}/Meshes/Gauge_{meshCount++}.asset";
            AssetDatabase.DeleteAsset(file); AssetDatabase.CreateAsset(mesh, file);
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false); go.transform.localPosition = pos; go.transform.localRotation = rot;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off;
        }

        // Dashboard lettering, in the built-in font. Road signs have their own (see FloridaSliceBuilder.Signs.cs).
        static void Text(Transform parent, Vector3 pos, Quaternion rot, string text, float height, Color color, Material mat)
        {
            var go = new GameObject("Text", typeof(TextMesh));
            go.transform.SetParent(parent); go.transform.SetPositionAndRotation(pos, rot);
            var tm = go.GetComponent<TextMesh>();
            tm.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            tm.text = text; tm.fontSize = 96; tm.characterSize = height / 9.6f;
            tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center; tm.color = color;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        static void Label(Transform parent, string name, Vector3 pos, string text, float height, Mats m)
        {
            Text(parent, Vector3.zero, Quaternion.identity, text, height, Color.white, m.text);
            var go = parent.GetChild(parent.childCount - 1);
            go.name = name; go.localPosition = pos; go.localRotation = Quaternion.identity;
        }

        static Mesh Disc(float r)
        {
            var v = new List<Vector3> { Vector3.zero }; var t = new List<int>();
            const int n = 40;
            for (int i = 0; i <= n; i++) { float a = i * Mathf.PI * 2 / n; v.Add(new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0)); if (i > 0) t.AddRange(new[] { 0, i + 1, i }); }
            return Plain(v, t);
        }

        static Mesh Quad(float w, float h, bool fromBase)
        {
            float lo = fromBase ? 0 : -h / 2, hi = fromBase ? h : h / 2;
            return Plain(new List<Vector3> { new Vector3(-w / 2, lo), new Vector3(w / 2, lo), new Vector3(-w / 2, hi), new Vector3(w / 2, hi) }, new List<int> { 0, 2, 1, 1, 2, 3 });
        }

        static Mesh Plain(List<Vector3> v, List<int> t)
        {
            var mesh = new Mesh(); mesh.SetVertices(v); mesh.SetTriangles(t, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }

        // Rebuilds the mirror glass with UVs that map a whole camera image across each mirror.
        static void BuildMirrors(Transform holder, GameObject inst)
        {
            var sources = inst.GetComponentsInChildren<MeshRenderer>().Where(r => r.name.Contains("_miror")).ToList();
            foreach (var r in sources.Where(x => x.name.Contains("body_miror")))
            {
                MirrorPart(holder, "Mirror_L", r, c => c.x < 0, 0);
                MirrorPart(holder, "Mirror_R", r, c => c.x >= 0, 0);
            }
            foreach (var r in sources.Where(x => x.name.Contains("interior1_miror"))) MirrorPart(holder, "Mirror_Rear", r, c => true, 0);
            foreach (var r in sources) UnityEngine.Object.DestroyImmediate(r.gameObject);
        }

        static void MirrorPart(Transform holder, string name, MeshRenderer r, Func<Vector3, bool> keep, int unused)
        {
            var src = r.GetComponent<MeshFilter>().sharedMesh; var m = r.transform.localToWorldMatrix;
            var verts = src.vertices; var tris = src.triangles;
            var v = new List<Vector3>(); var t = new List<int>(); var map = new Dictionary<int, int>();
            for (int i = 0; i < tris.Length; i += 3)
            {
                var c = (m.MultiplyPoint3x4(verts[tris[i]]) + m.MultiplyPoint3x4(verts[tris[i + 1]]) + m.MultiplyPoint3x4(verts[tris[i + 2]])) / 3f;
                if (!keep(c)) continue;
                for (int j = 0; j < 3; j++)
                {
                    int id = tris[i + j];
                    if (!map.TryGetValue(id, out int ni)) { ni = v.Count; map[id] = ni; v.Add(m.MultiplyPoint3x4(verts[id])); }
                    t.Add(ni);
                }
            }
            if (v.Count == 0) { Debug.LogError("[FloridaSlice] empty mirror " + name); return; }
            float minX = v.Min(p => p.x), maxX = v.Max(p => p.x), minY = v.Min(p => p.y), maxY = v.Max(p => p.y);
            // A mirror flips left and right compared with the backward-looking camera.
            var uv = v.Select(p => new Vector2(1f - (p.x - minX) / (maxX - minX), (p.y - minY) / (maxY - minY))).ToList();
            var mesh = new Mesh(); mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(t, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            var file = $"{Gen}/Meshes/{name}.asset";
            AssetDatabase.DeleteAsset(file); AssetDatabase.CreateAsset(mesh, file);
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(holder, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = r.sharedMaterial;
            go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        // The maker's badges on the downloaded sedan (7.4b: fictional makes only). Each is a small piece (under 22 cm) of the
        // chrome-painted mesh whose middle lies in one of these boxes (centre and half size, car coordinates: x right, y up,
        // z forward, after sizing). Found with Tools/blender/prep_cars.py ("find sedan ..."); the middle, not the whole
        // piece, is tested, because the editor sizes the car from bounding boxes a hair larger than the model itself. The
        // dark plate behind the grille emblem stays, as a blank.
        static readonly (Vector3 centre, Vector3 half)[] SedanBadges =
        {
            (new Vector3(0f, .673f, 2.225f), new Vector3(.06f, .05f, .05f)),      // the emblem in the grille
            (new Vector3(0f, .98f, -2.191f), new Vector3(.05f, .05f, .05f)),      // the emblem on the trunk lid
            (new Vector3(-.54f, 1f, -2.11f), new Vector3(.09f, .04f, .06f)),      // the maker's name on the trunk lid
            (new Vector3(-.383f, .903f, .564f), new Vector3(.04f, .04f, .04f)),   // the emblem on the steering wheel
        };

        static void RemoveBadges(GameObject inst)
        {
            int removed = 0;
            foreach (var r in inst.GetComponentsInChildren<MeshRenderer>())
            {
                if (r.sharedMaterial == null || !r.sharedMaterial.name.Contains("main_paint")) continue; // saved copies are named "Car_main_paint..."
                var filter = r.GetComponent<MeshFilter>(); var src = filter.sharedMesh; var m = r.transform.localToWorldMatrix;
                if (src.subMeshCount != 1) continue;
                var verts = src.vertices; var tris = src.triangles;
                // Connected pieces: vertices joined by triangles, and vertices at the same spot (split at seams).
                var parent = Enumerable.Range(0, verts.Length).ToArray();
                Func<int, int> find = x => { while (parent[x] != x) { parent[x] = parent[parent[x]]; x = parent[x]; } return x; };
                for (int i = 0; i < tris.Length; i += 3) { parent[find(tris[i])] = find(tris[i + 1]); parent[find(tris[i])] = find(tris[i + 2]); }
                var spot = new Dictionary<Vector3Int, int>();
                for (int i = 0; i < verts.Length; i++)
                {
                    var key = Vector3Int.RoundToInt(verts[i] * 10000f);
                    if (spot.TryGetValue(key, out int j)) parent[find(i)] = find(j); else spot[key] = i;
                }
                var lo = new Dictionary<int, Vector3>(); var hi = new Dictionary<int, Vector3>();
                for (int i = 0; i < verts.Length; i++)
                {
                    var w = m.MultiplyPoint3x4(verts[i]); int g = find(i);
                    lo[g] = lo.TryGetValue(g, out var a) ? Vector3.Min(a, w) : w; hi[g] = hi.TryGetValue(g, out var b) ? Vector3.Max(b, w) : w;
                }
                var badge = new HashSet<int>(lo.Keys.Where(g =>
                {
                    var size = hi[g] - lo[g]; var mid = (lo[g] + hi[g]) / 2f;
                    if (Mathf.Max(size.x, size.y, size.z) > .22f) return false;
                    return SedanBadges.Any(box => Mathf.Abs(mid.x - box.centre.x) <= box.half.x && Mathf.Abs(mid.y - box.centre.y) <= box.half.y && Mathf.Abs(mid.z - box.centre.z) <= box.half.z);
                }));
                foreach (var g in badge) Debug.Log(FormattableString.Invariant($"[FloridaSlice] badge off {r.name}: middle ({(lo[g].x + hi[g].x) / 2:F3}, {(lo[g].y + hi[g].y) / 2:F3}, {(lo[g].z + hi[g].z) / 2:F3})"));
                if (badge.Count == 0) continue;
                var keep = new List<int>();
                for (int i = 0; i < tris.Length; i += 3)
                    if (badge.Contains(find(tris[i]))) removed++; else keep.AddRange(new[] { tris[i], tris[i + 1], tris[i + 2] });
                var rest = UnityEngine.Object.Instantiate(src);
                rest.SetTriangles(keep, 0); rest.RecalculateBounds();
                var file = $"{Gen}/Meshes/Debadged_{meshCount++}.asset";
                AssetDatabase.DeleteAsset(file); AssetDatabase.CreateAsset(rest, file);
                filter.sharedMesh = rest;
            }
            Debug.Log("[FloridaSlice] badge triangles removed: " + removed);
        }

        // The lever is fused into the dash meshes, so its pieces are found by position and moved to their own object.
        static void BuildShifter(Transform holder, GameObject inst)
        {
            var pivot = new GameObject("Shifter").transform;
            pivot.SetParent(holder, false); pivot.localPosition = new Vector3(0.01f, 0.55f, 0.62f);
            Vector3 lo = new Vector3(-0.03f, 0.51f, 0.585f), hi = new Vector3(0.055f, 0.73f, 0.685f);
            int moved = 0;
            foreach (var r in inst.GetComponentsInChildren<MeshRenderer>().Where(x => x.name.Contains("_dashboard_")).ToList())
            {
                var filter = r.GetComponent<MeshFilter>(); var src = filter.sharedMesh; var m = r.transform.localToWorldMatrix;
                var verts = src.vertices; var norms = src.normals; var uvs = src.uv; var tris = src.triangles;
                var parent = Enumerable.Range(0, verts.Length).ToArray();
                Func<int, int> find = x => { while (parent[x] != x) { parent[x] = parent[parent[x]]; x = parent[x]; } return x; };
                for (int i = 0; i < tris.Length; i += 3) { parent[find(tris[i])] = find(tris[i + 1]); parent[find(tris[i])] = find(tris[i + 2]); }
                var inside = new Dictionary<int, bool>();
                for (int i = 0; i < verts.Length; i++)
                {
                    var w = m.MultiplyPoint3x4(verts[i]); int g = find(i);
                    bool ok = w.x > lo.x && w.x < hi.x && w.y > lo.y && w.y < hi.y && w.z > lo.z && w.z < hi.z;
                    inside[g] = (!inside.ContainsKey(g) || inside[g]) && ok;
                }
                var keep = new List<int>(); var take = new List<int>();
                for (int i = 0; i < tris.Length; i += 3) (inside[find(tris[i])] ? take : keep).AddRange(new[] { tris[i], tris[i + 1], tris[i + 2] });
                if (take.Count == 0) continue;

                var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t2 = new List<int>(); var map = new Dictionary<int, int>();
                foreach (int id in take)
                {
                    if (!map.TryGetValue(id, out int ni)) { ni = v.Count; map[id] = ni; v.Add(m.MultiplyPoint3x4(verts[id]) - pivot.position); n.Add(m.MultiplyVector(norms[id]).normalized); uv.Add(uvs[id]); }
                    t2.Add(ni);
                }
                var part = new Mesh { indexFormat = IndexFormat.UInt32 };
                part.SetVertices(v); part.SetNormals(n); part.SetUVs(0, uv); part.SetTriangles(t2, 0); part.RecalculateTangents(); part.RecalculateBounds();
                var file = $"{Gen}/Meshes/Shifter_{meshCount++}.asset";
                AssetDatabase.DeleteAsset(file); AssetDatabase.CreateAsset(part, file);
                var go = new GameObject(r.sharedMaterial.name, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(pivot, false);
                go.GetComponent<MeshFilter>().sharedMesh = part;
                go.GetComponent<MeshRenderer>().sharedMaterials = r.sharedMaterials;

                var rest = UnityEngine.Object.Instantiate(src);
                rest.SetTriangles(keep, 0);
                var restFile = $"{Gen}/Meshes/DashRest_{meshCount++}.asset";
                AssetDatabase.DeleteAsset(restFile); AssetDatabase.CreateAsset(rest, restFile);
                filter.sharedMesh = rest;
                moved += take.Count / 3;
            }
            Debug.Log("[FloridaSlice] shifter triangles moved: " + moved);
        }

        static Texture2D SoftDot()
        {
            const string file = Gen + "/Materials/SoftDot.png";
            var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++)
            {
                float d = Mathf.Clamp01(Vector2.Distance(new Vector2(x, y), new Vector2(31.5f, 31.5f)) / 31.5f);
                tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.Pow(1f - d, 1.6f)));
            }
            File.WriteAllBytes(file, tex.EncodeToPNG());
            AssetDatabase.ImportAsset(file);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(file);
        }

        // Crumple needs vertex access at runtime, which imported meshes do not allow in a built game.
        static void MakeBodyDeformable(GameObject inst)
        {
            foreach (var r in inst.GetComponentsInChildren<MeshRenderer>().Where(x => x.name.Contains("_body_") || x.name.Contains("frontlights")))
            {
                var filter = r.GetComponent<MeshFilter>(); var src = filter.sharedMesh;
                var copy = new Mesh { indexFormat = IndexFormat.UInt32 };
                copy.SetVertices(src.vertices); copy.SetNormals(src.normals); copy.SetUVs(0, src.uv); copy.SetTriangles(src.triangles, 0);
                copy.RecalculateTangents(); copy.RecalculateBounds();
                var file = $"{Gen}/Meshes/Body_{meshCount++}.asset";
                AssetDatabase.DeleteAsset(file); AssetDatabase.CreateAsset(copy, file);
                filter.sharedMesh = copy;
            }
        }

        static void BuildSteeringPivot(Transform holder, GameObject inst)
        {
            var parts = inst.GetComponentsInChildren<MeshRenderer>().Where(r => r.name.Contains("steering_wheel")).ToList();
            if (parts.Count == 0) { Debug.LogError("[FloridaSlice] no steering wheel found"); return; }
            var rim = parts.OrderByDescending(r => r.bounds.size.sqrMagnitude).First();
            var pivot = new GameObject("SteeringPivot").transform;
            pivot.SetParent(holder, false); pivot.position = rim.bounds.center;
            foreach (var r in parts) r.transform.SetParent(pivot, true);
        }

    }
}
