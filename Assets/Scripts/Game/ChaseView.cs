using System.Collections.Generic;
using SurviveI95.Sim;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace SurviveI95.Game
{
    /// <summary>
    /// A police chase as you see and hear it (8.7, 8.7b): the spike strips across the road, the helicopter with its rotor, its
    /// lamps and at night its searchlight on your car, and the view from its camera while you hold K. The cruisers themselves are
    /// PoliceView's; the rules are in Sim/TrafficPursuit.cs; the words on screen are in Hud.Chase.cs.
    /// </summary>
    public class ChaseView : MonoBehaviour
    {
        PlayerCar player; TrafficManager traffic; DayNight dayNight;
        readonly Dictionary<SpikeStrip, Transform> strips = new Dictionary<SpikeStrip, Transform>(); readonly List<SpikeStrip> gone = new List<SpikeStrip>();
        Transform heli, rotor, tail; Light beam; GameObject redLamp, whiteLamp; AudioSource blades; Camera eye;
        Material black, steel, glass, redGlow, whiteGlow;
        /// <summary>For tests and clips: the helicopter's camera without holding the key.</summary>
        public bool ForceView;
        /// <summary>You're looking through the helicopter's camera.</summary>
        public bool Watching => eye != null && eye.enabled;

        void Start() { player = GetComponent<PlayerCar>(); traffic = GetComponent<TrafficManager>(); }

        void LateUpdate()
        {
            if (traffic == null || traffic.Sim == null) return;
            var sim = traffic.Sim; float t = Mathf.Clamp01((Time.time - Time.fixedTime) / Time.fixedDeltaTime);
            if (dayNight == null) dayNight = FindAnyObjectByType<DayNight>();
            Strips(sim); Helicopter(sim, t);
        }

        // ---------------------------------------------------------------- the strips

        void Strips(TrafficSim sim)
        {
            gone.Clear(); foreach (var kv in strips) if (!sim.SpikeStrips.Contains(kv.Key)) gone.Add(kv.Key);
            foreach (var g in gone) { Destroy(strips[g].gameObject); strips.Remove(g); }
            foreach (var s in sim.SpikeStrips)
            {
                if (!strips.TryGetValue(s, out var v)) strips[s] = v = MakeStrip();
                bool show = s.Laid > .02f; if (v.gameObject.activeSelf != show) v.gameObject.SetActive(show); if (!show) continue;
                // It slides out from the shoulder on its cord and back again.
                float edge = player.Path.HalfWidth(s.S) + 2.6f, lat = Mathf.Lerp(edge, s.Lateral, s.Laid);
                v.SetPositionAndRotation(player.Path.Point(s.S, lat) + Vector3.up * .02f, Quaternion.LookRotation(player.Path.Tangent(s.S), Vector3.up));
            }
        }

        Transform MakeStrip()
        {
            Materials(); var root = new GameObject("SpikeStrip").transform;
            Part(PrimitiveType.Cube, root, new Vector3(0f, .02f, 0f), new Vector3(SpikeStrip.Width, .04f, .1f), black);
            for (int i = 0; i < 26; i++) Part(PrimitiveType.Cube, root, new Vector3((i - 12.5f) * SpikeStrip.Width / 26f, .055f, (i % 2 - .5f) * .05f), new Vector3(.012f, .05f, .012f), steel);
            return root;
        }

        // ---------------------------------------------------------------- the helicopter

        void Helicopter(TrafficSim sim, float t)
        {
            var h = sim.Heli;
            if (h == null) { if (heli != null) { Destroy(heli.gameObject); heli = null; } if (eye != null) eye.enabled = false; return; }
            if (heli == null) MakeHelicopter();
            float s = Mathf.Clamp(Mathf.Lerp(h.PrevS, h.S, t), 1f, player.Path.Length - 1f), lat = Mathf.Lerp(h.PrevLateral, h.Lateral, t);
            var at = player.Path.Point(s, lat); at.y = player.Path.Center(s).y + h.Height;
            var was = heli.position; var go = at - was; go.y = 0f; float dt = Mathf.Max(.001f, Time.deltaTime), v = go.magnitude / dt;
            heli.position = at;
            if (v > 1f && v < 200f)
            {
                // Nose down when it's hurrying, banked into its turns.
                var face = Quaternion.LookRotation(go.normalized, Vector3.up); float turn = Mathf.DeltaAngle(heli.eulerAngles.y, face.eulerAngles.y);
                heli.rotation = Quaternion.Slerp(heli.rotation, face * Quaternion.Euler(Mathf.Clamp(v * .16f, 0f, 14f), 0f, Mathf.Clamp(-turn * .8f, -18f, 18f)), 1f - Mathf.Exp(-dt * 2f));
            }
            rotor.Rotate(0f, 2100f * dt, 0f, Space.Self); tail.Rotate(3100f * dt, 0f, 0f, Space.Self);
            redLamp.SetActive(Mathf.Repeat(Time.time, 1.1f) < .12f); whiteLamp.SetActive(Mathf.Repeat(Time.time + .55f, 1.1f) < .06f);
            var you = player.transform.position + Vector3.up * .6f;
            bool tracks = sim.HeliTracks; float night = dayNight != null ? dayNight.Night : 0f;
            beam.enabled = tracks && night > .25f && h.Sight > .25f; beam.intensity = 95000f * night; // from 150 m up, about as bright on the road as the headlights
            // The beam wanders off you as it loses you.
            float miss = (1f - h.Sight) * 14f; var aim = you + new Vector3(Mathf.Sin(Time.time * .9f), 0f, Mathf.Cos(Time.time * .7f)) * miss;
            beam.transform.rotation = Quaternion.LookRotation(aim - beam.transform.position);
            if (!blades.isPlaying) blades.Play();
            View(sim, you);
        }

        void View(TrafficSim sim, Vector3 you)
        {
            var k = UnityEngine.InputSystem.Keyboard.current;
            bool on = sim.HeliTracks && !player.InMenu && Time.timeScale > 0f && (ForceView || k != null && k.kKey.isPressed) && player.chaseCamera != null;
            if (eye == null) { if (!on) return; MakeEye(); }
            eye.enabled = on; if (!on) return;
            // A long lens on a gimbal: it holds you with a small sway, and zooms to keep you the same size.
            var from = heli.position - Vector3.up * 1.6f; var to = you - from; float d = Mathf.Max(20f, to.magnitude);
            var sway = Quaternion.Euler((Mathf.PerlinNoise(Time.time * .5f, 1.3f) - .5f) * .5f, (Mathf.PerlinNoise(Time.time * .45f, 7.1f) - .5f) * .7f, 0f);
            eye.transform.SetPositionAndRotation(from, Quaternion.LookRotation(to, Vector3.up) * sway);
            eye.fieldOfView = Mathf.Clamp(2f * Mathf.Atan(17f / d) * Mathf.Rad2Deg, 5f, 40f);
        }

        void MakeEye()
        {
            var g = new GameObject("HelicopterCamera"); eye = g.AddComponent<Camera>(); eye.CopyFrom(player.chaseCamera);
            eye.targetTexture = null; eye.depth = player.chaseCamera.depth + 5f; eye.nearClipPlane = 2f; eye.enabled = false;
            var d = eye.GetUniversalAdditionalCameraData(); var from = player.chaseCamera.GetUniversalAdditionalCameraData();
            d.renderPostProcessing = from.renderPostProcessing; d.antialiasing = from.antialiasing; d.renderShadows = from.renderShadows;
        }

        void MakeHelicopter()
        {
            Materials(); heli = new GameObject("PoliceHelicopter").transform; heli.position = player.transform.position + Vector3.up * 400f;
            // About the size of the light helicopters police fly: 12.7 m long, an 11.3 m rotor.
            Part(PrimitiveType.Sphere, heli, new Vector3(0f, 0f, 1.4f), new Vector3(2.2f, 2.1f, 4.2f), black);
            Part(PrimitiveType.Sphere, heli, new Vector3(0f, .1f, 2.35f), new Vector3(1.95f, 1.6f, 2.7f), glass);
            Part(PrimitiveType.Cylinder, heli, new Vector3(0f, .35f, -3.6f), new Vector3(.55f, 3.3f, .55f), black, new Vector3(90f, 0f, 0f));
            Part(PrimitiveType.Cube, heli, new Vector3(0f, 1.05f, -6.6f), new Vector3(.12f, 1.9f, .9f), black, new Vector3(-20f, 0f, 0f));
            Part(PrimitiveType.Cube, heli, new Vector3(0f, .4f, -5.6f), new Vector3(2.2f, .08f, .5f), black);
            Part(PrimitiveType.Cylinder, heli, new Vector3(0f, 1.35f, .6f), new Vector3(.25f, .45f, .25f), steel);
            for (int side = -1; side <= 1; side += 2)
            {
                Part(PrimitiveType.Cylinder, heli, new Vector3(side * 1.05f, -1.45f, .9f), new Vector3(.1f, 1.8f, .1f), steel, new Vector3(90f, 0f, 0f));
                Part(PrimitiveType.Cylinder, heli, new Vector3(side * .85f, -1.1f, 1.7f), new Vector3(.07f, .45f, .07f), steel, new Vector3(0f, 0f, side * 25f));
                Part(PrimitiveType.Cylinder, heli, new Vector3(side * .85f, -1.1f, .1f), new Vector3(.07f, .45f, .07f), steel, new Vector3(0f, 0f, side * 25f));
            }
            rotor = new GameObject("Rotor").transform; rotor.SetParent(heli, false); rotor.localPosition = new Vector3(0f, 1.8f, .6f);
            for (int i = 0; i < 3; i++) Part(PrimitiveType.Cube, rotor, Quaternion.Euler(0f, i * 120f, 0f) * new Vector3(0f, 0f, 2.85f), new Vector3(.28f, .04f, 5.6f), black, new Vector3(0f, i * 120f, 0f));
            tail = new GameObject("TailRotor").transform; tail.SetParent(heli, false); tail.localPosition = new Vector3(.2f, 1.1f, -6.7f);
            Part(PrimitiveType.Cube, tail, Vector3.zero, new Vector3(.04f, 1.8f, .14f), steel);
            redLamp = Part(PrimitiveType.Sphere, heli, new Vector3(0f, -1.15f, .4f), Vector3.one * .3f, redGlow); whiteLamp = Part(PrimitiveType.Sphere, heli, new Vector3(0f, 2.05f, -6.9f), Vector3.one * .3f, whiteGlow);
            beam = new GameObject("Searchlight").AddComponent<Light>(); beam.transform.SetParent(heli, false); beam.transform.localPosition = new Vector3(.4f, -1.3f, 2.4f);
            beam.type = LightType.Spot; beam.range = 420f; beam.spotAngle = 5.5f; beam.innerSpotAngle = 3.5f; beam.color = new Color(.9f, .95f, 1f); beam.shadows = LightShadows.None; beam.enabled = false;
            blades = heli.gameObject.AddComponent<AudioSource>(); blades.clip = MakeBlades(); blades.loop = true; blades.spatialBlend = 1f; blades.minDistance = 55f; blades.maxDistance = 1800f; blades.dopplerLevel = .5f; blades.volume = .7f;
        }

        /// <summary>The slap of the blades, about 20 a second (three blades at 400 turns a minute), over the turbine. Loops on whole beats.</summary>
        static AudioClip MakeBlades()
        {
            const int Rate = 44100, Beats = 20; int n = Rate; var d = new float[n]; var rng = new System.Random(12); float low = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate, beat = Mathf.Repeat(t * Beats, 1f), slap = Mathf.Exp(-beat * 9f);
                low += ((float)rng.NextDouble() * 2f - 1f - low) * .09f;
                d[i] = (float)System.Math.Tanh(slap * (low * 5f + .5f * Mathf.Sin(2f * Mathf.PI * 60f * t)) + low * .5f + .035f * Mathf.Sin(2f * Mathf.PI * 1180f * t)) * .6f;
            }
            var c = AudioClip.Create("helicopter", n, 1, Rate, false); c.SetData(d, 0); return c;
        }

        static GameObject Part(PrimitiveType type, Transform parent, Vector3 at, Vector3 size, Material m, Vector3 euler = default)
        {
            var p = GameObject.CreatePrimitive(type); Destroy(p.GetComponent<Collider>());
            p.transform.SetParent(parent, false); p.transform.localPosition = at; p.transform.localScale = size; p.transform.localEulerAngles = euler;
            p.GetComponent<MeshRenderer>().sharedMaterial = m; return p;
        }

        void Materials()
        {
            if (black != null) return;
            Material Lit(Color c, float smooth, float metal = 0f) { var m = new Material(Shader.Find("Universal Render Pipeline/Lit")); m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal); return m; }
            Material Glow(Color c) { var m = new Material(Shader.Find("Universal Render Pipeline/Unlit")); m.SetColor("_BaseColor", c); return m; }
            black = Lit(new Color(.03f, .03f, .035f), .55f); steel = Lit(new Color(.5f, .5f, .52f), .5f, .8f); glass = Lit(new Color(.02f, .03f, .04f), .93f);
            redGlow = Glow(new Color(1f, .05f, .03f) * 6f); whiteGlow = Glow(Color.white * 8f);
        }

        void OnDestroy() { if (heli != null) Destroy(heli.gameObject); if (eye != null) Destroy(eye.gameObject); foreach (var v in strips.Values) if (v != null) Destroy(v.gameObject); }
    }
}
