using System.Collections.Generic;
using SurviveI95.Sim;
using UnityEngine;

namespace SurviveI95.Game
{
    /// <summary>
    /// What troopers look and sound like (8.2 to 8.5): the light bar on the roof, red and blue flashing (seen a long way off),
    /// their glow on the road at night, a siren, the officer walking up to your passenger window, and your answers on the
    /// number keys. The cruiser itself is traffic's SUV in the patrol's black (TrafficManager). The rules are in
    /// Sim/TrafficPolice.cs; what's on screen is Hud.Stop.cs.
    /// </summary>
    public class PoliceView : MonoBehaviour
    {
        class View { public Transform Root; public GameObject Red, Blue; public Light Glow; public AudioSource Siren; }
        readonly Dictionary<PoliceUnit, View> views = new Dictionary<PoliceUnit, View>();
        readonly List<PoliceUnit> gone = new List<PoliceUnit>();
        PlayerCar player; TrafficManager traffic; DayNight dayNight;
        Material red, blue, dark, tan, brown, skin;
        AudioClip wail, yelp;
        Transform officer; Transform[] limbs; float beside; // 0 at the cruiser, 1 at your window

        void Start() { player = GetComponent<PlayerCar>(); traffic = GetComponent<TrafficManager>(); }

        /// <summary>The number keys and the d-pad are answers right now.</summary>
        public bool Answering => traffic != null && traffic.Sim != null && traffic.Sim.Stop == StopPhase.Talking && traffic.Sim.Talk != null && traffic.Sim.Talk.Answers.Count > 0;

        public void Answer(int i)
        {
            if (!Answering || i < 0 || i >= traffic.Sim.Talk.Answers.Count) return;
            traffic.Sim.AnswerOfficer(i);
        }

        void Update()
        {
            if (traffic == null || traffic.Sim == null) return;
            var sim = traffic.Sim;
            if (dayNight == null) dayNight = FindAnyObjectByType<DayNight>();
            float t = Mathf.Clamp01((Time.time - Time.fixedTime) / Time.fixedDeltaTime), night = dayNight != null ? dayNight.Night : 0f;
            gone.Clear();
            foreach (var kv in views) if (!sim.Police.Contains(kv.Key)) gone.Add(kv.Key);
            foreach (var u in gone) { Destroy(views[u].Root.gameObject); views.Remove(u); }
            foreach (var u in sim.Police)
            {
                if (!views.TryGetValue(u, out var v)) views[u] = v = Make(u.Car);
                // On the car as it's drawn when it's near; on the road where it is when it's far.
                var at = traffic.RootOf(u.Car);
                float s = Mathf.Lerp(u.Car.PrevS, u.Car.S, t), lat = Mathf.Lerp(u.Car.PrevLateral, u.Car.Lateral, t);
                if (at != null) v.Root.SetPositionAndRotation(at.position, at.rotation);
                else v.Root.SetPositionAndRotation(player.Path.Point(s, lat), Quaternion.LookRotation(player.Path.Tangent(s), Vector3.up));
                // Two quick flashes a side, then the other side.
                float beat = Mathf.Repeat(Time.time * 1.7f, 1f); bool quick = Mathf.Repeat(beat * 4f, 1f) < .6f;
                bool r = u.Lights && beat < .5f && quick, b = u.Lights && beat >= .5f && quick;
                if (v.Red.activeSelf != r) v.Red.SetActive(r); if (v.Blue.activeSelf != b) v.Blue.SetActive(b);
                v.Glow.enabled = (r || b) && night > .2f; v.Glow.color = r ? new Color(1f, .1f, .06f) : new Color(.15f, .3f, 1f); v.Glow.intensity = 10f * night;
                var clip = sim.Stop == StopPhase.Fleeing ? Yelp : Wail;
                if (u.Siren && (!v.Siren.isPlaying || v.Siren.clip != clip)) { v.Siren.clip = clip; v.Siren.Play(); }
                else if (!u.Siren && v.Siren.isPlaying) v.Siren.Stop();
            }
            StepOfficer(sim);
            if (Answering && !player.InMenu && Time.timeScale > 0f) ReadAnswer();
        }

        void ReadAnswer()
        {
            var k = UnityEngine.InputSystem.Keyboard.current; var pad = UnityEngine.InputSystem.Gamepad.current;
            if (k != null)
            {
                if (k.digit1Key.wasPressedThisFrame || k.numpad1Key.wasPressedThisFrame) Answer(0);
                else if (k.digit2Key.wasPressedThisFrame || k.numpad2Key.wasPressedThisFrame) Answer(1);
                else if (k.digit3Key.wasPressedThisFrame || k.numpad3Key.wasPressedThisFrame) Answer(2);
                else if (k.digit4Key.wasPressedThisFrame || k.numpad4Key.wasPressedThisFrame) Answer(3);
            }
            if (pad != null)
            {
                if (pad.dpad.up.wasPressedThisFrame) Answer(0); else if (pad.dpad.right.wasPressedThisFrame) Answer(1);
                else if (pad.dpad.down.wasPressedThisFrame) Answer(2); else if (pad.dpad.left.wasPressedThisFrame) Answer(3);
            }
        }

        // ---------------------------------------------------------------- the car's lights and siren

        View Make(TrafficCar c)
        {
            Materials();
            var root = new GameObject("Trooper").transform;
            GameObject Bar(string name, Material m, float x, float y, float z, Vector3 size)
            {
                var g = Part(PrimitiveType.Cube, root, new Vector3(x, y, z), size, m); g.name = name; return g;
            }
            const float Roof = 1.82f; float front = c.Length / 2f + .02f;
            Bar("Bar", dark, 0f, Roof + .03f, 0f, new Vector3(1.2f, .06f, .3f));
            var v = new View { Root = root, Red = new GameObject("Red"), Blue = new GameObject("Blue") };
            v.Red.transform.SetParent(root, false); v.Blue.transform.SetParent(root, false);
            for (int side = -1; side <= 1; side += 2)
            {
                var m = side < 0 ? red : blue; var to = side < 0 ? v.Red.transform : v.Blue.transform;
                Part(PrimitiveType.Cube, to, new Vector3(side * .34f, Roof + .11f, 0f), new Vector3(.46f, .1f, .26f), m);
                Part(PrimitiveType.Cube, to, new Vector3(side * .3f, .75f, front), new Vector3(.16f, .06f, .03f), m); // in the grille: what fills your mirror
            }
            var glow = new GameObject("Glow").AddComponent<Light>(); glow.transform.SetParent(root, false); glow.transform.localPosition = Vector3.up * 2.4f;
            glow.type = LightType.Point; glow.range = 28f; glow.shadows = LightShadows.None; glow.enabled = false; v.Glow = glow;
            var a = root.gameObject.AddComponent<AudioSource>();
            a.loop = true; a.playOnAwake = false; a.spatialBlend = 1f; a.minDistance = 9f; a.maxDistance = 700f; a.dopplerLevel = .7f; a.volume = .55f; v.Siren = a;
            v.Red.SetActive(false); v.Blue.SetActive(false);
            return v;
        }

        static GameObject Part(PrimitiveType type, Transform parent, Vector3 at, Vector3 size, Material m, Vector3 euler = default)
        {
            var p = GameObject.CreatePrimitive(type); Destroy(p.GetComponent<Collider>());
            p.transform.SetParent(parent, false); p.transform.localPosition = at; p.transform.localScale = size; p.transform.localEulerAngles = euler;
            p.GetComponent<MeshRenderer>().sharedMaterial = m;
            return p;
        }

        void Materials()
        {
            if (red != null) return;
            Material Lit(Color c, float smooth) { var m = new Material(Shader.Find("Universal Render Pipeline/Lit")); m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); return m; }
            Material Glow(Color c) { var m = new Material(Shader.Find("Universal Render Pipeline/Unlit")); m.SetColor("_BaseColor", c); return m; }
            red = Glow(new Color(1f, .05f, .03f) * 4f); blue = Glow(new Color(.1f, .25f, 1f) * 4f); dark = Lit(new Color(.03f, .03f, .035f), .6f);
            tan = Lit(new Color(.62f, .52f, .37f), .15f); brown = Lit(new Color(.16f, .11f, .07f), .3f); skin = Lit(new Color(.5f, .34f, .25f), .3f);
        }

        AudioClip Wail => wail != null ? wail : wail = MakeSiren("siren_wail", 4.4f, 650f, 1450f);
        AudioClip Yelp => yelp != null ? yelp : yelp = MakeSiren("siren_yelp", .32f, 700f, 1500f);

        /// <summary>One rise and fall that loops without a click: it ends on a whole number of waves, at the pitch it began.</summary>
        static AudioClip MakeSiren(string name, float seconds, float low, float high)
        {
            const int Rate = 44100; int n = Mathf.RoundToInt(Rate * seconds); var pitch = new double[n]; double sum = 0;
            for (int i = 0; i < n; i++) { pitch[i] = Mathf.Lerp(low, high, .5f - .5f * Mathf.Cos(2f * Mathf.PI * i / n)); sum += pitch[i] / Rate; }
            double fit = System.Math.Round(sum) / sum, phase = 0; var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                double w = 2 * System.Math.PI * phase; phase += pitch[i] * fit / Rate;
                d[i] = (float)System.Math.Tanh(1.6 * (System.Math.Sin(w) + .35 * System.Math.Sin(2 * w) + .18 * System.Math.Sin(3 * w))) * .6f;
            }
            var c = AudioClip.Create(name, n, 1, Rate, false); c.SetData(d, 0); return c;
        }

        // ---------------------------------------------------------------- the officer

        /// <summary>Walks from the cruiser to your passenger window (the side away from traffic, as they're taught), goes back to
        /// run your license, and comes back.</summary>
        void StepOfficer(TrafficSim sim)
        {
            bool atStop = sim.StopUnit != null && (sim.Stop == StopPhase.Walking || sim.Stop == StopPhase.Talking || sim.Stop == StopPhase.Over);
            if (!atStop || player.InMenu) { if (officer != null && officer.gameObject.activeSelf) officer.gameObject.SetActive(false); beside = 0f; return; }
            if (officer == null) MakeOfficer();
            if (!officer.gameObject.activeSelf) officer.gameObject.SetActive(true);
            bool here = sim.Stop == StopPhase.Walking || sim.Stop == StopPhase.Talking && !(sim.Talk.Checking && sim.StopFor < 5f) || sim.Stop == StopPhase.Over && sim.StopFor < 5f;
            float was = beside; beside = Mathf.MoveTowards(beside, here ? 1f : 0f, Time.deltaTime / (sim.Stop == StopPhase.Walking ? 5.5f : 3.6f));
            var u = sim.StopUnit.Car; var road = player.Path;
            var from = road.Point(u.S + 1f, u.Lateral + u.Width / 2f + .5f);
            var car = player.transform; float side = player.Sim.HalfWidth + .55f;
            var to = car.position + car.right * side + car.forward * .35f; to.y = road.Point(player.Sim.S, player.Sim.Lateral + side).y;
            var at = Vector3.Lerp(from, to, beside); bool walking = Mathf.Abs(beside - was) > 1e-5f;
            var look = walking ? (beside > was ? to - from : from - to) : -car.right; look.y = 0f;
            if (look.sqrMagnitude < .01f) look = car.forward;
            officer.SetPositionAndRotation(at, Quaternion.Slerp(officer.rotation, Quaternion.LookRotation(look), 1f - Mathf.Exp(-Time.deltaTime * 8f)));
            float swing = walking ? Mathf.Sin(Time.time * 7.5f) * 24f : 0f;
            limbs[0].localRotation = Quaternion.Euler(swing, 0f, 0f); limbs[1].localRotation = Quaternion.Euler(-swing, 0f, 0f);
            limbs[2].localRotation = Quaternion.Euler(-swing * .7f, 0f, 5f); limbs[3].localRotation = Quaternion.Euler(walking ? swing * .7f : -58f, 0f, -5f); // the other hand holds the notepad
        }

        void MakeOfficer()
        {
            Materials();
            officer = new GameObject("Officer").transform;
            Transform Joint(float x, float y) { var j = new GameObject("Joint").transform; j.SetParent(officer, false); j.localPosition = new Vector3(x, y, 0f); return j; }
            limbs = new[] { Joint(-.1f, .92f), Joint(.1f, .92f), Joint(-.25f, 1.45f), Joint(.25f, 1.45f) };
            for (int i = 0; i < 2; i++)
            {
                Part(PrimitiveType.Capsule, limbs[i], new Vector3(0f, -.42f, 0f), new Vector3(.17f, .43f, .18f), tan);
                Part(PrimitiveType.Cube, limbs[i], new Vector3(0f, -.86f, .05f), new Vector3(.11f, .1f, .28f), dark);
                Part(PrimitiveType.Capsule, limbs[i + 2], new Vector3(0f, -.27f, 0f), new Vector3(.11f, .29f, .12f), tan);
                Part(PrimitiveType.Sphere, limbs[i + 2], new Vector3(0f, -.58f, 0f), new Vector3(.1f, .12f, .1f), skin);
            }
            Part(PrimitiveType.Cube, limbs[3], new Vector3(0f, -.64f, .05f), new Vector3(.13f, .02f, .19f), dark);
            Part(PrimitiveType.Capsule, officer, new Vector3(0f, 1.2f, 0f), new Vector3(.42f, .34f, .27f), tan);
            Part(PrimitiveType.Cylinder, officer, new Vector3(0f, .95f, 0f), new Vector3(.38f, .04f, .27f), dark); // the belt
            Part(PrimitiveType.Sphere, officer, new Vector3(-.1f, 1.36f, .13f), new Vector3(.06f, .07f, .02f), Badge());
            Part(PrimitiveType.Capsule, officer, new Vector3(0f, 1.6f, 0f), new Vector3(.12f, .08f, .12f), skin);
            Part(PrimitiveType.Sphere, officer, new Vector3(0f, 1.71f, .01f), new Vector3(.19f, .24f, .21f), skin);
            Part(PrimitiveType.Cylinder, officer, new Vector3(0f, 1.79f, .01f), new Vector3(.4f, .008f, .42f), brown); // the campaign hat
            Part(PrimitiveType.Cylinder, officer, new Vector3(0f, 1.85f, .01f), new Vector3(.2f, .06f, .22f), brown);
        }

        static Material Badge() { var m = new Material(Shader.Find("Universal Render Pipeline/Lit")); m.SetColor("_BaseColor", new Color(.85f, .65f, .2f)); m.SetFloat("_Metallic", .8f); m.SetFloat("_Smoothness", .7f); return m; }

        void OnDestroy() { if (officer != null) Destroy(officer.gameObject); foreach (var v in views.Values) if (v.Root != null) Destroy(v.Root.gameObject); }
    }
}
