using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace SurviveI95.Game
{
    /// <summary>
    /// Fog that light shows up in (Resources/Shaders/VolumetricFog.shader): faint beams on a clear day, a low mist over warm wet
    /// ground at night and dawn that lamps and headlights glow in, and grey air in the rain. How thick it is comes from the
    /// clock and the weather; F7 and the weather change it by themselves. On the player's view only, not the mirrors or map.
    /// </summary>
    public class VolumetricFog : MonoBehaviour
    {
        public static bool On = true;
        /// <summary>For tests: how foggy, 0 (clear) to 1 (thick); null leaves it to the clock and the weather.</summary>
        public static float? Test;
        /// <summary>How many steps each ray takes: the quality settings' choice.</summary>
        public static int Steps = 24;
        /// <summary>Mist hanging around one place, a lit gas station at night: set by SiteView, 0-1.</summary>
        public static float Here;
        /// <summary>A foggy morning, 0-1, on top of the everyday air: set by the weather.</summary>
        public static float Bank;

        static readonly int Air = Shader.PropertyToID("_FogAir"), Look = Shader.PropertyToID("_FogLook"), DriftId = Shader.PropertyToID("_FogDrift"), Tint = Shader.PropertyToID("_FogTint"), Way = Shader.PropertyToID("_FogWay"), Picture = Shader.PropertyToID("_FogPicture");
        Material mat; Pass pass; Vector3 drift; DayNight day; PlayerCar car;
        public static string State { get; private set; } = "";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            Test = null; Bank = Here = 0f; if (FindAnyObjectByType<PlayerCar>() == null || FindAnyObjectByType<VolumetricFog>() != null) return;
            new GameObject("VolumetricFog").AddComponent<VolumetricFog>();
        }

        void OnEnable()
        {
            var sh = Resources.Load<Shader>("Shaders/VolumetricFog"); if (sh == null) { enabled = false; return; }
            mat = new Material(sh) { hideFlags = HideFlags.DontSave };
            pass = new Pass(mat) { renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing - 1 }; // before the heat shimmer
            RenderPipelineManager.beginCameraRendering += Begin;
        }

        void OnDisable() { RenderPipelineManager.beginCameraRendering -= Begin; if (mat != null) Destroy(mat); }

        void Update()
        {
            if (day == null) day = FindAnyObjectByType<DayNight>(); if (car == null) car = FindAnyObjectByType<PlayerCar>();
            drift += new Vector3(CloudShadows.Wind.x, .15f, CloudShadows.Wind.y) * (.22f * Time.deltaTime);
            float el = day != null ? day.SunElevation : 40f, wet = Weather.Rain, bank = Test ?? Mathf.Max(Bank, Here);
            // Low sun: more air to shine through, and beams. Night: damp ground gives off a thin mist about shoulder high.
            float low = Mathf.InverseLerp(22f, 4f, el), night = Mathf.InverseLerp(3f, -8f, el);
            float all = Mathf.Lerp(.00035f, .0009f, Mathf.Max(low, night)) + wet * .0018f + bank * .004f;
            float ground = night * .0016f + low * .0006f + wet * .0008f + bank * bank * .05f + bank * .008f;
            float at = car != null ? car.transform.position.y : 0f;
            mat.SetVector(Air, new Vector4(all, ground, Mathf.Lerp(.28f, .09f, bank), at));
            mat.SetVector(Look, new Vector4(Mathf.Lerp(260f, 150f, bank), .55f, Mathf.Lerp(1f, 4f, night) * Mathf.Lerp(1f, .3f, bank) * Mathf.Lerp(1f, .55f, wet), Mathf.Lerp(2.4f, 3.4f, low)));
            mat.SetVector(DriftId, new Vector4(drift.x, drift.y, drift.z, Steps)); mat.SetVector(Tint, new Vector4(.94f, .97f, 1f, 1f));
            State = System.FormattableString.Invariant($"fog={(On ? "on" : "off")} air={all:F5} ground={ground:F4} bank={bank:F2} steps={Steps}");
        }

        void Begin(ScriptableRenderContext ctx, Camera cam)
        {
            if (!On || mat == null || cam.cameraType != CameraType.Game || cam.targetTexture != null || cam != Camera.main) return;
            cam.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(pass);
        }

        class Pass : ScriptableRenderPass
        {
            class Data { public TextureHandle src; public Material mat; public int index; public Vector4 way; }
            class LayData { public TextureHandle src, fog; public Material mat; }
            readonly Material mat;
            public Pass(Material m) { mat = m; requiresIntermediateTexture = true; ConfigureInput(ScriptableRenderPassInput.Depth); }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                var res = frame.Get<UniversalResourceData>(); if (res.isActiveTargetBackBuffer) return;
                var src = res.activeColorTexture; var desc = graph.GetTextureDesc(src);
                var half = new TextureDesc(Mathf.Max(1, desc.width / 2), Mathf.Max(1, desc.height / 2)) { name = "Fog", format = GraphicsFormat.R16G16B16A16_SFloat, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, clearBuffer = false };
                var a = graph.CreateTexture(half); half.name = "FogSmooth"; var b = graph.CreateTexture(half);
                Draw(graph, "Fog march", src, a, 0, Vector4.zero, res);
                Draw(graph, "Fog across", a, b, 1, new Vector4(1f / half.width, 0f), res); Draw(graph, "Fog down", b, a, 1, new Vector4(0f, 1f / half.height), res);
                desc.name = "FogLaid"; desc.clearBuffer = false; desc.msaaSamples = MSAASamples.None; var dst = graph.CreateTexture(desc);
                using (var pass = graph.AddRasterRenderPass<LayData>("Fog lay over", out var d))
                {
                    d.src = src; d.fog = a; d.mat = mat; pass.UseTexture(src); pass.UseTexture(a); if (res.cameraDepthTexture.IsValid()) pass.UseTexture(res.cameraDepthTexture);
                    pass.SetRenderAttachment(dst, 0); pass.AllowGlobalStateModification(true);
                    pass.SetRenderFunc((LayData x, RasterGraphContext c) => { c.cmd.SetGlobalTexture(Picture, x.fog); Blitter.BlitTexture(c.cmd, x.src, new Vector4(1f, 1f, 0f, 0f), x.mat, 2); });
                }
                res.cameraColor = dst;
            }

            void Draw(RenderGraph graph, string name, TextureHandle from, TextureHandle to, int index, Vector4 way, UniversalResourceData res)
            {
                using (var pass = graph.AddRasterRenderPass<Data>(name, out var d))
                {
                    d.src = from; d.mat = mat; d.index = index; d.way = way; pass.UseTexture(from); pass.UseAllGlobalTextures(true);
                    if (res.mainShadowsTexture.IsValid()) pass.UseTexture(res.mainShadowsTexture); if (res.cameraDepthTexture.IsValid()) pass.UseTexture(res.cameraDepthTexture);
                    pass.SetRenderAttachment(to, 0); pass.AllowGlobalStateModification(true);
                    pass.SetRenderFunc((Data x, RasterGraphContext c) => { c.cmd.SetGlobalVector(Way, x.way); Blitter.BlitTexture(c.cmd, x.src, new Vector4(1f, 1f, 0f, 0f), x.mat, x.index); });
                }
            }
        }
    }
}
