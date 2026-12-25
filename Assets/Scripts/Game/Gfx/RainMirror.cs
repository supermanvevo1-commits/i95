using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SurviveI95.Game
{
    /// <summary>
    /// Two extra pictures the wet surfaces use, taken only while the ground is wet. The mirror: the scene as seen in a mirror lying
    /// on the road under the player (a planar reflection), which puddles and wet asphalt show. The roof: heights seen from
    /// straight above, so the ground under bridges and canopies stays dry.
    /// </summary>
    public class RainMirror : MonoBehaviour
    {
        /// <summary>The mirror picture's size as a share of the screen, and how far it sees: the quality settings' choice. 0 turns it off.</summary>
        public static float Size = .5f, Far = 450f;
        static readonly int Tex = Shader.PropertyToID("_I95Planar"), On = Shader.PropertyToID("_I95PlanarOn"), Plane4 = Shader.PropertyToID("_I95PlanarPlane"), RoofTex = Shader.PropertyToID("_I95Roof"), RoofFrom = Shader.PropertyToID("_I95RoofFrom"), RoofRange = Shader.PropertyToID("_I95RoofRange");
        const float RoofSpan = 260f, RoofUp = 60f, RoofDown = 40f;
        Camera cam, roof; RenderTexture rt, roofRt; PlayerCar car; Vector3 roofAt = Vector3.one * 1e9f; int roofFrames; float roofNext;
        public string State => cam == null ? "no mirror" : $"mirror {(cam.enabled ? rt.width + "x" + rt.height : "off")}";

        void Start()
        {
            car = FindAnyObjectByType<PlayerCar>();
            cam = new GameObject("RainMirror").AddComponent<Camera>(); cam.transform.SetParent(transform, false); cam.enabled = false; cam.depth = -20f; cam.allowMSAA = false; cam.allowHDR = true;
            var d = cam.GetUniversalAdditionalCameraData(); d.renderShadows = false; d.requiresDepthTexture = false; d.requiresColorTexture = false; d.renderPostProcessing = false;
            roof = new GameObject("RainRoof").AddComponent<Camera>(); roof.transform.SetParent(transform, false); roof.enabled = false; roof.depth = -30f; roof.orthographic = true; roof.orthographicSize = RoofSpan / 2f; roof.aspect = 1f; roof.nearClipPlane = 0f; roof.farClipPlane = RoofUp + RoofDown; roof.allowMSAA = false; roof.clearFlags = CameraClearFlags.SolidColor;
            var e = roof.GetUniversalAdditionalCameraData(); e.renderShadows = false; e.requiresDepthTexture = false; e.requiresColorTexture = false; e.renderPostProcessing = false;
            roofRt = new RenderTexture(512, 512, 32, RenderTextureFormat.Depth) { name = "RainRoof", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp }; roof.targetTexture = roofRt;
            RenderPipelineManager.beginCameraRendering += Begin; RenderPipelineManager.endCameraRendering += End;
            Shader.SetGlobalVector(RoofRange, Vector4.zero); Shader.SetGlobalVector(On, Vector4.zero); Shader.SetGlobalTexture(Tex, Texture2D.blackTexture);
        }

        void OnDestroy()
        {
            RenderPipelineManager.beginCameraRendering -= Begin; RenderPipelineManager.endCameraRendering -= End; GL.invertCulling = false;
            if (rt != null) rt.Release(); if (roofRt != null) roofRt.Release(); Shader.SetGlobalVector(RoofRange, Vector4.zero); Shader.SetGlobalVector(On, Vector4.zero);
        }

        // After the player's camera has been placed for this frame.
        void LateUpdate()
        {
            var main = Camera.main; bool wet = Mathf.Max(Weather.Wet, Weather.Damp) > .02f && main != null && car != null && !car.InMenu;
            Roof(wet); cam.enabled = wet && Size > .01f; if (!cam.enabled) return;
            float size = Size * (Weather.Wet > .02f ? 1f : .7f); // a damp lot has few puddles to see yourself in
            int w = Mathf.Max(64, Mathf.RoundToInt(Screen.width * size)), h = Mathf.Max(64, Mathf.RoundToInt(Screen.height * size));
            if (rt == null || rt.width != w || rt.height != h)
            {
                if (rt != null) rt.Release();
                rt = new RenderTexture(w, h, 24, RenderTextureFormat.DefaultHDR) { name = "RainMirror", useMipMap = true, autoGenerateMips = true, filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp };
                cam.targetTexture = rt; Shader.SetGlobalTexture(Tex, rt);
            }
        }

        void Place(Camera main)
        {
            var up = car.transform.up; var at = car.transform.position + up * .01f; float w = -Vector3.Dot(up, at);
            var p = new Vector4(up.x, up.y, up.z, w); Shader.SetGlobalVector(Plane4, p);
            cam.CopyFrom(main); cam.targetTexture = rt; cam.depth = -20f; cam.farClipPlane = Mathf.Min(main.farClipPlane, Far); cam.allowMSAA = false; cam.allowHDR = true; cam.cullingMask = main.cullingMask & ~(1 << Minimap.Layer); cam.rect = new Rect(0f, 0f, 1f, 1f); cam.aspect = main.aspect;
            var flip = Matrix4x4.identity;
            for (int r = 0; r < 3; r++) for (int c = 0; c < 4; c++) flip[r, c] = (r == c ? 1f : 0f) - 2f * p[r] * p[c];
            cam.worldToCameraMatrix = main.worldToCameraMatrix * flip;
            var eye = flip.MultiplyPoint(main.transform.position); cam.transform.position = eye; // for sorting and the distance fades
            // Nothing below the road belongs in it: the near edge of what this camera sees is the road itself.
            var m = cam.worldToCameraMatrix; var q = m.MultiplyPoint(at - up * .06f); var n = m.MultiplyVector(up).normalized;
            var lens = Matrix4x4.Perspective(main.fieldOfView, main.aspect, main.nearClipPlane, cam.farClipPlane);
            cam.projectionMatrix = lens; cam.projectionMatrix = cam.CalculateObliqueMatrix(new Vector4(n.x, n.y, n.z, -Vector3.Dot(q, n)));
            cam.cullingMatrix = lens * m; // pick what to draw with the plain lens: the tilted one would reach to the end of the route
        }

        void Roof(bool wet)
        {
            if (roof.enabled && --roofFrames <= 0)
            {
                roof.enabled = false; var o = roof.transform.position;
                var m = Matrix4x4.identity; m.SetRow(0, new Vector4(1f / RoofSpan, 0f, 0f, .5f - o.x / RoofSpan)); m.SetRow(1, new Vector4(0f, 0f, 1f / RoofSpan, .5f - o.z / RoofSpan)); m.SetRow(2, Vector4.zero);
                Shader.SetGlobalMatrix(RoofFrom, m); Shader.SetGlobalTexture(RoofTex, roofRt); Shader.SetGlobalVector(RoofRange, new Vector4(o.y - RoofUp - RoofDown, RoofUp + RoofDown, 1f, SystemInfo.usesReversedZBuffer ? 1f : 0f));
            }
            if (!wet || roof.enabled) return;
            var at = car.transform.position + car.transform.forward * 50f; if ((at - roofAt).sqrMagnitude < 35f * 35f && Time.time < roofNext) return; // every few seconds even standing still: a station is only built once you're near it
            roofAt = at; roofNext = Time.time + 6f; at.x = Mathf.Round(at.x); at.z = Mathf.Round(at.z); roof.transform.SetPositionAndRotation(new Vector3(at.x, car.transform.position.y + RoofUp, at.z), Quaternion.LookRotation(Vector3.down, Vector3.forward));
            roof.cullingMask = Camera.main.cullingMask & ~(1 << Minimap.Layer); roof.enabled = true; roofFrames = 2;
        }

        void Begin(ScriptableRenderContext ctx, Camera c)
        {
            if (c == cam && Camera.main != null) { Place(Camera.main); GL.invertCulling = true; Shader.SetGlobalVector(On, Vector4.zero); }
            else Shader.SetGlobalVector(On, new Vector4(cam != null && cam.enabled && rt != null && c == Camera.main ? 1f : 0f, 0f, 0f, 0f));
        }

        void End(ScriptableRenderContext ctx, Camera c) { if (c == cam) GL.invertCulling = false; }
    }
}
