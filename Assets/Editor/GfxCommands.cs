using System;
using System.Globalization;
using System.Linq;
using SurviveI95.Game;
using UnityEditor;
using UnityEngine;

namespace SurviveI95.EditorTools
{
    /// <summary>The bridge's "gfx" command: switches parts of the picture on and off for before-and-after shots, and reports what is on.</summary>
    public static class GfxCommands
    {
        static readonly string[] Parts = { "noise", "rim", "skin", "paint" };

        /// <summary>How long one version of the surface shader takes to compile, and how much work it is: road (or a kind: _KIND_SKIN, _KIND_PAINT).</summary>
        static string Time(string kind)
        {
            var keys = "_MAIN_LIGHT_SHADOWS_CASCADE _LIGHT_LAYERS _CLUSTER_LIGHT_LOOP FOG_EXP _NORMALMAP _DETAIL_MULX2 _ADDITIONAL_LIGHTS _ADDITIONAL_LIGHT_SHADOWS _REFLECTION_PROBE_BLENDING _REFLECTION_PROBE_BOX_PROJECTION _REFLECTION_PROBE_ATLAS _SHADOWS_SOFT _SCREEN_SPACE_OCCLUSION _LIGHT_COOKIES _METALLICSPECGLOSSMAP _OCCLUSIONMAP".Split(' ').ToList();
            keys.Add(kind == "" ? "_KIND_ROAD" : kind); if (kind == "_KIND_PAINT") keys.Add("_NOISE_OBJECT");
            string One(string shader, string[] k)
            {
                var pass = ShaderUtil.GetShaderData(Shader.Find(shader)).GetSubshader(0).GetPass(0); var t = System.Diagnostics.Stopwatch.StartNew();
                var v = pass.CompileVariant(UnityEditor.Rendering.ShaderType.Fragment, k, UnityEditor.Rendering.ShaderCompilerPlatform.D3D, BuildTarget.StandaloneWindows64);
                return $"{shader}: {(v.Success ? "ok" : "FAILED " + string.Join("; ", v.Messages.Select(m => m.message)))} {t.Elapsed.TotalSeconds:F1} s, {v.ShaderData?.Length ?? 0} bytes";
            }
            return One("SurviveI95/Surface", keys.ToArray()) + " | " + One("Universal Render Pipeline/Lit", keys.Where(k => !k.StartsWith("_KIND") && k != "_NOISE_OBJECT").ToArray());
        }

        /// <summary>Draws the game at a full screen's size whatever size its window is, to measure the frame rate there: "view 1920 1080", then "view back".</summary>
        static string View(string[] a)
        {
            var type = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView"); var size = type.GetProperty("selectedSizeIndex", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
            var window = EditorWindow.GetWindow(type, false, null, false);
            if (a[3] == "back") size.SetValue(window, SessionState.GetInt("SurviveI95.ViewSize", 0));
            else
            {
                if (SessionState.GetInt("SurviveI95.ViewSize", -1) < 0) SessionState.SetInt("SurviveI95.ViewSize", (int)size.GetValue(window));
                PlayModeWindow.SetCustomRenderingResolution(uint.Parse(a[3]), uint.Parse(a[4]), "Full screen test");
            }
            window.Repaint(); PlayModeWindow.GetRenderingResolution(out uint w, out uint h); return $"game view {w}x{h}, size choice {size.GetValue(window)}";
        }

        /// <summary>For a before picture (Play mode only, gone at stop): puts the standard surface back on one scene material, or "all".</summary>
        static string Plain(string name)
        {
            if (!EditorApplication.isPlaying) return "ERROR Play mode only"; var lit = Shader.Find("Universal Render Pipeline/Lit"); var made = new System.Collections.Generic.Dictionary<Material, Material>();
            foreach (var r in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude))
            {
                var ms = r.sharedMaterials; bool any = false;
                for (int i = 0; i < ms.Length; i++)
                {
                    var m = ms[i]; if (m == null || m.shader.name != "SurviveI95/Surface" || name != "all" && !m.name.StartsWith(name)) continue;
                    if (!made.TryGetValue(m, out var o)) { o = made[m] = new Material(m) { name = m.name, shader = lit }; o.SetFloat("_DetailAlbedoMapScale", 1f); if (o.IsKeywordEnabled("_METALLICSPECGLOSSMAP") && !o.IsKeywordEnabled("_NOISE_OBJECT")) { o.DisableKeyword("_METALLICSPECGLOSSMAP"); o.DisableKeyword("_OCCLUSIONMAP"); o.SetFloat("_Smoothness", .12f); if (o.GetTexture("_BumpMap") is Texture b && b.name.EndsWith("N")) o.DisableKeyword("_NORMALMAP"); } }
                    ms[i] = o; any = true;
                }
                if (any) r.sharedMaterials = ms;
            }
            return made.Count + " materials back to the standard surface until stop";
        }

        /// <summary>A close look at a traffic vehicle: car name [kind|any] [which] [meters] [angle: 90 its right side, 0 behind] [height]. Says what its body is doing.</summary>
        static string Car(string[] a, PlayerCar car)
        {
            float N(int i, float or) => a.Length > i ? float.Parse(a[i], CultureInfo.InvariantCulture) : or; string kind = a.Length > 4 ? a[4] : "any";
            var all = car.GetComponent<TrafficManager>().Sim.Cars.Where(c => c.View != null && (kind == "any" || c.Def.id == kind) && c.Def.category != "motorcycle").OrderBy(c => Mathf.Abs(c.S - car.Sim.S)).ToList(); int k = (int)N(5, 0f); if (all.Count <= k) return "ERROR no such vehicle near";
            var it = all[k]; var root = ((GameObject)it.View.GetType().GetField("Root").GetValue(it.View)).transform; var body = it.View.GetType().GetField("Body")?.GetValue(it.View); var cam = Camera.main; var at = cam.transform.position; var turn = cam.transform.rotation; float ang = N(7, 90f) * Mathf.Deg2Rad;
            var flat = Quaternion.LookRotation(Vector3.ProjectOnPlane(root.forward, Vector3.up), Vector3.up); var mid = root.position + Vector3.up * .7f; cam.transform.position = mid + flat * new Vector3(Mathf.Sin(ang), 0f, -Mathf.Cos(ang)) * N(6, 6f) + Vector3.up * N(8, .3f); cam.transform.rotation = Quaternion.LookRotation(mid - cam.transform.position);
            var shot = LiveBridge.Shot(a[3]); cam.transform.SetPositionAndRotation(at, turn); string says = body == null ? "" : string.Join(" ", new[] { "Roll", "Pitch", "Heave" }.Select(p => FormattableString.Invariant($"{p}={body.GetType().GetProperty(p).GetValue(body):F3}"))); return FormattableString.Invariant($"{it.Def.id}#{it.Id} {it.Speed * 2.237f:F0} mph accel={it.Accel:F1} {says}");
        }

        /// <summary>A picture of a pool: name, camera height, which one (0 the nearest to the camera), how far back to stand.</summary>
        static string Pool(string name, float height, int which, float back)
        {
            var cam = Camera.main; var all = new System.Collections.Generic.List<Vector3>();
            foreach (var f in UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Exclude))
            {
                var r = f.GetComponent<MeshRenderer>(); if (r == null || f.sharedMesh == null) continue; int slot = Array.FindIndex(r.sharedMaterials, m => m != null && m.name == "PoolWater"); if (slot < 0 || slot >= f.sharedMesh.subMeshCount) continue;
                var v = f.sharedMesh.vertices; var t = f.sharedMesh.GetTriangles(slot); for (int i = 0; i + 11 < t.Length; i += 12) all.Add(f.transform.TransformPoint(v[t[i]]));
            }
            if (all.Count <= which) return "ERROR no such pool"; var from = cam.transform.position; var at = all.OrderBy(p => (p - from).sqrMagnitude).ElementAt(which);
            var turn = cam.transform.rotation; cam.transform.position = at + new Vector3(back * .8f, height, -back * .6f); cam.transform.rotation = Quaternion.LookRotation(at - Vector3.up * .3f - cam.transform.position);
            var shot = LiveBridge.Shot(name); cam.transform.SetPositionAndRotation(from, turn); return $"{shot} pool {which} of {all.Count}, {Vector3.Distance(from, at):F0} m away";
        }

        public static string Run(string[] a, PlayerCar car)
        {
            if (a.Length > 2 && a[2] == "time") return Time(a.Length > 3 ? a[3] : "");
            if (a.Length > 3 && a[2] == "view") return View(a);
            if (a.Length > 3 && a[2] == "site") return a[3] == "off" ? SiteCam.Off() : SiteCam.Hold(car, a.Skip(3).Select(x => float.Parse(x, CultureInfo.InvariantCulture)).ToArray()); // lat height s, then the same for what it looks at
            if (a.Length > 3 && a[2] == "car") return Car(a, car);
            if (a.Length > 3 && a[2] == "plain") return Plain(a[3]);
            if (a.Length > 2 && a[2] == "sway") return a.Length > 3 && a[3] == "all" ? TrafficProbe.All(car, a.Length > 4) : TrafficProbe.Sway(car, a);
            if (a.Length > 2 && a[2] == "hear") return TrafficProbe.Hear();
            if (a.Length > 2 && a[2] == "poolcheck") return PoolDress.Check();
            if (a.Length > 2 && a[2] == "pooltidy") { if (EditorApplication.isPlaying) return "ERROR edit mode only"; var said = PoolDress.Tidy(); AssetDatabase.SaveAssets(); return said; }
            if (a.Length > 3 && a[2] == "pool") return Pool(a[3], a.Length > 4 ? float.Parse(a[4], CultureInfo.InvariantCulture) : 5f, a.Length > 5 ? int.Parse(a[5]) : 0, a.Length > 6 ? float.Parse(a[6], CultureInfo.InvariantCulture) : 6f);
            if (a.Length > 3)
            {
                int i = Array.IndexOf(Parts, a[2]); bool on = a[3] == "on";
                if (i >= 0) { var p = SurfaceKit.Parts; p[i] = on ? 1f : 0f; SurfaceKit.Show(p); }
                else if (a[2] == "fog") { if (a[3] == "on" || a[3] == "off") VolumetricFog.On = on; else VolumetricFog.Test = a[3] == "auto" ? (float?)null : float.Parse(a[3], CultureInfo.InvariantCulture); }
                else if (a[2] == "rain") { Weather.TestRain = a[3] == "auto" ? (float?)null : float.Parse(a[3], CultureInfo.InvariantCulture); Weather.SoakNow = a.Length <= 4; } // <0-1>|auto [slow]
                else if (a[2] == "quality") GfxQuality.Level = Array.FindIndex(GfxQuality.Names, q => q.Equals(a[3], StringComparison.OrdinalIgnoreCase)); // low|medium|high
                else if (a[2] == "mirror" && a[3] == "shot")
                {
                    // What the wet ground's mirror camera sees, as a picture (.livebridge/shots/mirror.png).
                    var seen = Shader.GetGlobalTexture("_I95Planar") as RenderTexture; if (seen == null) return "ERROR the mirror is off"; var was = RenderTexture.active; var flat = RenderTexture.GetTemporary(seen.width, seen.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); Graphics.Blit(seen, flat); RenderTexture.active = flat;
                    var pic = new Texture2D(seen.width, seen.height, TextureFormat.RGB24, false); pic.ReadPixels(new Rect(0, 0, seen.width, seen.height), 0, 0); System.IO.File.WriteAllBytes(".livebridge/shots/mirror.png", pic.EncodeToPNG()); RenderTexture.active = was; RenderTexture.ReleaseTemporary(flat); UnityEngine.Object.DestroyImmediate(pic); return $"{seen.width}x{seen.height}";
                }
                else if (a[2] == "mirror") RainMirror.Size = on ? .5f : 0f;
                else return "ERROR unknown part " + a[2];
            }
            return "quality=" + GfxQuality.Names[GfxQuality.Level] + " " + string.Join(" ", Parts.Select((p, i) => p + "=" + (SurfaceKit.Parts[i] > .5f ? "on" : "off"))) + " " + VolumetricFog.State + " " + (UnityEngine.Object.FindAnyObjectByType<Weather>() is Weather w ? w.Status() : "");
        }
    }
}
