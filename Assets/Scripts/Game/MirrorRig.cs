using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace SurviveI95.Game
{
    /// <summary>Live mirror images for the cockpit view. Cameras only run while the player is inside the car.</summary>
    public class MirrorRig : MonoBehaviour
    {
        Camera[] cams;
        readonly System.Collections.Generic.List<(Camera cam, Quaternion rest)> all = new System.Collections.Generic.List<(Camera, Quaternion)>();
        /// <summary>The glass shivering, degrees across and up (M10); zero for everyone but the Cannonballer.</summary>
        [System.NonSerialized] public Vector2 Shake; bool shook;

        void LateUpdate()
        {
            if (Shake == Vector2.zero && !shook) return; shook = Shake != Vector2.zero;
            for (int i = all.Count - 1; i >= 0; i--) { var (c, rest) = all[i]; if (c == null) { all.RemoveAt(i); continue; } c.transform.localRotation = rest * Quaternion.Euler(Shake.y, Shake.x, 0f); }
        }

        void Awake()
        {
            cams = new[]
            {
                // Sharp enough to read a car's color and shape when the driver zooms in on a mirror.
                Make("Mirror_L", 512, 512, 12f, 0.5f, null),
                Make("Mirror_R", 512, 512, -12f, 0.5f, null),
                Make("Mirror_Rear", 1024, 384, 0f, 0.2f, new Vector3(0, 1.1f, -2.45f)),
            };
            SetActive(true);
        }

        Camera Make(string part, int w, int h, float yaw, float near, Vector3? position)
        {
            var target = transform.Find("Model/" + part);
            if (target == null) return null;
            var r = target.GetComponent<MeshRenderer>();
            var rt = new RenderTexture(w, h, 16, RenderTextureFormat.ARGB32) { name = part };
            var go = new GameObject(part + "Camera", typeof(Camera));
            go.transform.SetParent(transform, false);
            go.transform.localPosition = position ?? transform.InverseTransformPoint(r.bounds.center);
            go.transform.localRotation = Quaternion.Euler(0, 180f + yaw, 0);
            var cam = go.GetComponent<Camera>();
            cam.targetTexture = rt; cam.fieldOfView = 34f; cam.nearClipPlane = near; cam.farClipPlane = 1500f; cam.depth = -10; cam.allowHDR = false; cam.allowMSAA = false;
            cam.cullingMask &= ~(1 << Minimap.Layer); // the minimap's flat world lies far below and isn't for mirrors
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderShadows = false; data.requiresDepthTexture = false; data.requiresColorTexture = false;
            var mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            mat.SetTexture("_BaseMap", rt);
            mat.SetColor("_BaseColor", new Color(.86f, .88f, .9f));
            r.sharedMaterial = mat;
            all.Add((cam, cam.transform.localRotation));
            return cam;
        }

        public void SetActive(bool on)
        {
            foreach (var c in cams) if (c != null) c.enabled = on;
        }

        /// <summary>
        /// A mirror on another body (7.4b: a truck's west-coast mirrors): a camera at the glass looking back along the
        /// side (yaw: degrees out from straight back), its picture on the glass. The camera hangs on parent, so it goes
        /// when that body does.
        /// </summary>
        public Camera AddMirror(Renderer glass, Transform parent, int w, int h, float yaw, float fov) =>
            AddMirrorAt(glass, parent, parent.InverseTransformPoint(glass.bounds.center), w, h, yaw, fov, .3f);

        /// <summary>A mirror whose camera stands somewhere else (position in the parent's space): the one inside a car films
        /// from just behind it, as the family sedan's does, so it shows the road and not the cabin.</summary>
        public Camera AddMirrorAt(Renderer glass, Transform parent, Vector3 position, int w, int h, float yaw, float fov, float near)
        {
            var rt = new RenderTexture(w, h, 16, RenderTextureFormat.ARGB32) { name = glass.name };
            var go = new GameObject(glass.name + "Camera", typeof(Camera));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.rotation = parent.rotation * Quaternion.Euler(0, 180f + yaw, 0);
            var cam = go.GetComponent<Camera>();
            cam.targetTexture = rt; cam.fieldOfView = fov; cam.nearClipPlane = near; cam.farClipPlane = 1500f; cam.depth = -10; cam.allowHDR = false; cam.allowMSAA = false;
            cam.cullingMask &= ~(1 << Minimap.Layer);
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderShadows = false; data.requiresDepthTexture = false; data.requiresColorTexture = false;
            var mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            mat.SetTexture("_BaseMap", rt); mat.SetColor("_BaseColor", new Color(.86f, .88f, .9f));
            // A mirror shows the world reversed left to right: flip the picture across.
            mat.SetTextureScale("_BaseMap", new Vector2(-1f, 1f)); mat.SetTextureOffset("_BaseMap", new Vector2(1f, 0f));
            glass.sharedMaterial = mat;
            all.Add((cam, cam.transform.localRotation));
            return cam;
        }
    }
}
