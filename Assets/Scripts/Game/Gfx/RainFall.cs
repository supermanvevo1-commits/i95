using UnityEngine;
using UnityEngine.Rendering;

namespace SurviveI95.Game
{
    /// <summary>
    /// Falling rain: thousands of thin streaks in a box that travels with the camera, moved entirely on the graphics card
    /// (Resources/Shaders/Rain.shader). At speed they slant toward you as real drops do, none fall under bridges or inside the
    /// car, and they catch the lamps and headlights they pass.
    /// </summary>
    public class RainFall : MonoBehaviour
    {
        /// <summary>The most streaks at once: the quality settings' choice.</summary>
        public static int Most = 9000;
        static readonly int Move = Shader.PropertyToID("_RainMove"), Shift = Shader.PropertyToID("_RainShift"), Car = Shader.PropertyToID("_RainCar"), CarSize = Shader.PropertyToID("_RainCarSize"), Hard = Shader.PropertyToID("_RainHard");
        Material mat; Mesh mesh; PlayerCar car; Vector3 fallen, eyeWas; Vector3 eyeSpeed; int built;
        public string State => $"{(Weather.Rain > .01f ? Mathf.RoundToInt(built * Mathf.Lerp(.25f, 1f, Weather.Rain)) : 0)} streaks";

        void Start()
        {
            car = FindAnyObjectByType<PlayerCar>(); var sh = Resources.Load<Shader>("Shaders/Rain"); if (sh == null) { enabled = false; return; }
            mat = new Material(sh) { hideFlags = HideFlags.DontSave };
        }

        void OnDestroy() { if (mat != null) Destroy(mat); if (mesh != null) Destroy(mesh); }

        void Build(int n)
        {
            built = n; if (mesh != null) Destroy(mesh);
            // Every corner of a streak carries the streak's own random place; the shader spreads the corners.
            var v = new Vector3[n * 4]; var uv = new Vector3[n * 4]; var t = new int[n * 6]; var rnd = new System.Random(5);
            for (int i = 0; i < n; i++)
            {
                var p = new Vector3((float)rnd.NextDouble(), (float)rnd.NextDouble(), (float)rnd.NextDouble()); float order = i / (float)n; int k = i * 4;
                for (int c = 0; c < 4; c++) { v[k + c] = p; uv[k + c] = new Vector3(c & 1, c >> 1, order); }
                int q = i * 6; t[q] = k; t[q + 1] = k + 2; t[q + 2] = k + 1; t[q + 3] = k + 1; t[q + 4] = k + 2; t[q + 5] = k + 3;
            }
            mesh = new Mesh { name = "Rain", indexFormat = IndexFormat.UInt32 }; mesh.vertices = v; mesh.SetUVs(0, uv); mesh.triangles = t; mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1e5f);
        }

        void LateUpdate()
        {
            var cam = Camera.main; if (cam == null || mat == null) return; var eye = cam.transform.position; float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            var moved = (eye - eyeWas) / dt; eyeWas = eye; if (moved.sqrMagnitude < 120f * 120f) eyeSpeed = Vector3.Lerp(eyeSpeed, moved, 1f - Mathf.Exp(-dt * 10f));
            if (Weather.Rain < .01f) return; if (built != Most) Build(Most);
            var wind = new Vector3(CloudShadows.Wind.x, 0f, CloudShadows.Wind.y) * .35f; var v = new Vector3(wind.x, -8.6f, wind.z); // big drops fall at about 9 m/s
            fallen += v * Time.deltaTime; const float wrap = 1024f; fallen = new Vector3(Mathf.Repeat(fallen.x, wrap), Mathf.Repeat(fallen.y, wrap), Mathf.Repeat(fallen.z, wrap));
            var seen = v - eyeSpeed; // what the eye sees is the drop's movement against its own
            mat.SetVector(Move, new Vector4(seen.x, seen.y, seen.z, 1f / 60f)); mat.SetVector(Shift, fallen); mat.SetFloat(Hard, Weather.Rain);
            bool inside = car != null && !car.IsBike && !car.OnFoot; mat.SetMatrix(Car, car != null ? car.transform.worldToLocalMatrix : Matrix4x4.identity); mat.SetVector(CarSize, inside ? new Vector4(1.05f, 1.5f, 2.4f, 1f) : Vector4.zero);
            Graphics.RenderMesh(new RenderParams(mat) { camera = cam, worldBounds = new Bounds(eye, Vector3.one * 200f), shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false }, mesh, 0, Matrix4x4.identity);
        }
    }
}
