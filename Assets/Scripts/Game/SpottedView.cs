using SurviveI95.Sim;
using SurviveI95.World;
using UnityEngine;

namespace SurviveI95.Game
{
    /// <summary>
    /// What you can see of the other ways the police find you (8.4): the white lines a quarter mile apart and the sign before
    /// them, the patrol's plane turning overhead, the plate readers on poles by some exit streets, and the school zone with its
    /// flashing beacons and camera. The rules are in Sim/TrafficSpotted.cs.
    /// </summary>
    public class SpottedView : MonoBehaviour
    {
        PlayerCar player; TrafficManager traffic; Transform root, plane, prop; GameObject[] beacons; GameObject lamp; AudioSource engine; Font font;
        /// <summary>Where the aircraft signs were put, for the tests.</summary>
        public string AircraftSigns { get; private set; } = "";
        Material white, black, steel, yellow, glass, paint, amber, flash;

        void Start() { player = GetComponent<PlayerCar>(); traffic = GetComponent<TrafficManager>(); }

        void LateUpdate()
        {
            if (traffic == null || traffic.Sim == null || player.Path == null) return;
            if (root == null) Build(traffic.Sim, player.Path);
            if (beacons != null)
            {
                bool on = TrafficSim.SchoolBeacons(traffic.Sim.DayMinutes), left = Mathf.Repeat(Time.time, 1.1f) < .55f; // one lamp, then the other
                for (int i = 0; i < beacons.Length; i++) { bool lit = on && (i % 2 == 0) == left; if (beacons[i].activeSelf != lit) beacons[i].SetActive(lit); }
            }
            Fly(traffic.Sim);
        }

        // ---------------------------------------------------------------- the plane

        void Fly(TrafficSim sim)
        {
            var p = sim.Plane;
            if (p == null) { if (plane != null) { Destroy(plane.gameObject); plane = null; } return; }
            if (plane == null) MakePlane();
            float middle = p.Section + TrafficSim.AirLength * .5f; var road = player.Path;
            var along = Quaternion.LookRotation(road.Tangent(middle), Vector3.up);
            float age = sim.Clock - p.Since + Mathf.Clamp(Time.time - Time.fixedTime, 0f, Time.fixedDeltaTime);
            var at = SpeedPlane.Offset(age, out var going);
            plane.SetPositionAndRotation(road.Center(middle) + along * at, along * Quaternion.LookRotation(going, Vector3.up) * Quaternion.Euler(0f, 0f, 27f)); // banked left, into the turn
            prop.Rotate(0f, 0f, 2400f * Time.deltaTime, Space.Self);
            lamp.SetActive(Mathf.Repeat(Time.time, 1.3f) < .1f);
            if (!engine.isPlaying) engine.Play();
        }

        void MakePlane()
        {
            // A single-engine, high-wing Cessna's size: 11 m across, 8.3 m long.
            plane = new GameObject("PatrolPlane").transform; plane.SetParent(root, false);
            Part(PrimitiveType.Capsule, plane, new Vector3(0f, 0f, .6f), new Vector3(1.2f, 2.3f, 1.35f), white, new Vector3(90f, 0f, 0f));
            Part(PrimitiveType.Capsule, plane, new Vector3(0f, .15f, -2.9f), new Vector3(.55f, 2.1f, .6f), white, new Vector3(90f, 0f, 0f));
            Part(PrimitiveType.Cube, plane, new Vector3(0f, .35f, 1.1f), new Vector3(1.16f, .5f, 1.9f), glass);
            Part(PrimitiveType.Cube, plane, new Vector3(0f, .78f, .8f), new Vector3(11f, .16f, 1.5f), white);
            Part(PrimitiveType.Cube, plane, new Vector3(0f, .25f, -4.6f), new Vector3(3.4f, .08f, .9f), white);
            Part(PrimitiveType.Cube, plane, new Vector3(0f, 1f, -4.7f), new Vector3(.1f, 1.6f, .9f), black, new Vector3(-22f, 0f, 0f));
            for (int side = -1; side <= 1; side += 2)
            {
                Part(PrimitiveType.Cube, plane, new Vector3(side * 1.55f, .15f, .8f), new Vector3(2.2f, .06f, .14f), white, new Vector3(0f, 0f, side * 32f));
                Part(PrimitiveType.Cylinder, plane, new Vector3(side * 1.2f, -1.05f, .5f), new Vector3(.4f, .08f, .4f), black, new Vector3(0f, 0f, 90f));
            }
            Part(PrimitiveType.Cylinder, plane, new Vector3(0f, -1.05f, 2.4f), new Vector3(.36f, .07f, .36f), black, new Vector3(0f, 0f, 90f));
            prop = new GameObject("Propeller").transform; prop.SetParent(plane, false); prop.localPosition = new Vector3(0f, 0f, 3.05f);
            Part(PrimitiveType.Cube, prop, Vector3.zero, new Vector3(1.9f, .14f, .04f), black);
            lamp = Part(PrimitiveType.Sphere, plane, new Vector3(0f, -.75f, .5f), Vector3.one * .35f, flash);
            engine = plane.gameObject.AddComponent<AudioSource>(); engine.clip = MakeEngine(); engine.loop = true; engine.spatialBlend = 1f; engine.minDistance = 90f; engine.maxDistance = 1800f; engine.dopplerLevel = .4f; engine.volume = .35f;
        }

        /// <summary>A flat-four turning a two-blade propeller at 2,300 rpm: a 77 Hz drone. Loops on whole beats.</summary>
        static AudioClip MakeEngine()
        {
            const int Rate = 44100; var d = new float[Rate]; var rng = new System.Random(4); float low = 0f;
            for (int i = 0; i < Rate; i++)
            {
                float t = i / (float)Rate, w = 2f * Mathf.PI * 77f * t; low += ((float)rng.NextDouble() * 2f - 1f - low) * .06f;
                d[i] = (Mathf.Sin(w) * .4f + Mathf.Sin(w * 2f) * .22f + Mathf.Sin(w * 3f) * .1f + low * .5f) * .6f;
            }
            var c = AudioClip.Create("patrolplane", Rate, 1, Rate, false); c.SetData(d, 0); return c;
        }

        // ---------------------------------------------------------------- beside the road

        void Build(TrafficSim sim, RoutePath road)
        {
            Materials(); root = new GameObject("PoliceSurvey").transform;
            foreach (float a in sim.AirSections)
            {
                foreach (float s in new[] { a, a + TrafficSim.AirLength })
                {
                    float hw = road.HalfWidth(s); // across the lanes and both shoulders, two feet wide so it reads from the air
                    var line = new GameObject("AirLine").transform; line.SetParent(root, false); line.SetPositionAndRotation(road.Point(s, 0f), Quaternion.LookRotation(road.Tangent(s), Vector3.up));
                    Part(PrimitiveType.Cube, line, new Vector3(.6f, .072f, 0f), new Vector3(hw * 2f + 3.4f, .012f, .6f), paint);
                }
                float at = a - 150f, most = -1f; for (float s = a - 450f; s <= a - 150f; s += 10f) { if (road.IsBridge(s) || road.InGate(s) || road.HasBarrier(s) || Ramp(road, s)) continue; float room = Room(road, s); if (room > most + .5f) { most = room; at = s; } }
                AircraftSigns += (AircraftSigns == "" ? "" : " ") + at.ToString("F0");
                Sign(road, at, road.HalfWidth(at) + 5.4f, 1.9f, 2.4f, white, "SPEED LIMIT\nENFORCED\nBY AIRCRAFT", .05f, Color.black);
            }
            foreach (var r in sim.CityReaders) Camera(road.Junctions[r.Exit].road, r.S, true);
            foreach (var j in road.Junctions)
            {
                var z = j.road.School; if (z == null) continue; var street = j.road;
                var first = Sign(street, z.From, Edge(street, z.From), 1.7f, 2.6f, white, "SCHOOL\nSPEED LIMIT\n" + z.LimitMph.ToString("0") + "\nWHEN FLASHING", .042f, Color.black);
                Part(PrimitiveType.Cube, first, new Vector3(0f, 4.75f, 0f), new Vector3(1.7f, .5f, .12f), yellow);
                Words(first, "PHOTO ENFORCED", new Vector3(0f, 4.75f, -.08f), .028f, Color.black);
                beacons = new GameObject[2];
                for (int i = 0; i < 2; i++)
                {
                    var from = new Vector3((i - .5f) * 1.1f, 5.3f, 0f);
                    Part(PrimitiveType.Cylinder, first, from, new Vector3(.42f, .1f, .42f), black, new Vector3(90f, 0f, 0f));
                    beacons[i] = Part(PrimitiveType.Sphere, first, from + new Vector3(0f, 0f, -.1f), new Vector3(.32f, .32f, .12f), amber);
                }
                Camera(street, z.Camera, false);
                Sign(street, z.To, Edge(street, z.To), 1.5f, 1.2f, white, "END\nSCHOOL ZONE", .045f, Color.black);
            }
        }

        // How far it is to the nearest post beside the road, up to 60 m: a mile marker just ahead of the sign would hide a corner
        // of it, and the sign would hide the next one.
        static float Room(RoutePath road, float s)
        {
            float room = 60f, edge = road.HalfWidth(s); foreach (var o in road.Obstacles) if (o.s > s - room && o.s < s + room && o.lat > edge && o.lat < edge + 14f && o.kind == "post") room = Mathf.Abs(o.s - s); return room;
        }
        static bool Ramp(RoutePath road, float s) { foreach (var j in road.Junctions) if (s > j.divergeS - 60f && s < j.mergeS + 60f) return true; return false; }
        /// <summary>Just outside an exit road's low wall.</summary>
        static float Edge(RoutePath street, float s) => street.HalfWidth(s) + RoutePath.ExitWallGap + 1.3f;

        /// <summary>A camera on a black pole with a solar panel, looking at the backs of the cars.</summary>
        void Camera(RoutePath street, float s, bool solar)
        {
            var g = new GameObject(solar ? "PlateReader" : "SchoolCamera").transform; g.SetParent(root, false);
            g.SetPositionAndRotation(street.Point(s, Edge(street, s) - .4f), Quaternion.LookRotation(street.Tangent(s), Vector3.up));
            Part(PrimitiveType.Cylinder, g, new Vector3(0f, 1.9f, 0f), new Vector3(.1f, 1.9f, .1f), black);
            Part(PrimitiveType.Cube, g, new Vector3(-.12f, 3.2f, .1f), new Vector3(.16f, .16f, .34f), black, new Vector3(8f, -20f, 0f));
            if (solar) Part(PrimitiveType.Cube, g, new Vector3(0f, 3.95f, 0f), new Vector3(.65f, .04f, .5f), glass, new Vector3(-25f, 0f, 0f));
            else Part(PrimitiveType.Cube, g, new Vector3(0f, 2.4f, .02f), new Vector3(.45f, .7f, .3f), steel);
        }

        Transform Sign(RoutePath road, float s, float lateral, float width, float height, Material face, string text, float size, Color ink)
        {
            var g = new GameObject("Sign").transform; g.SetParent(root, false); g.SetPositionAndRotation(road.Point(s, lateral), Quaternion.LookRotation(road.Tangent(s), Vector3.up));
            float middle = 2.1f + height * .5f;
            for (int side = -1; side <= 1; side += 2) Part(PrimitiveType.Cylinder, g, new Vector3(side * width * .3f, middle * .5f, .06f), new Vector3(.08f, middle * .5f + .3f, .08f), steel);
            Part(PrimitiveType.Cube, g, new Vector3(0f, middle, 0f), new Vector3(width, height, .04f), face);
            Words(g, text, new Vector3(0f, middle, -.04f), size, ink); return g;
        }

        void Words(Transform parent, string text, Vector3 at, float size, Color ink)
        {
            var g = new GameObject("text"); g.transform.SetParent(parent, false); g.transform.localPosition = at;
            var tm = g.AddComponent<TextMesh>(); tm.font = font; tm.text = text; tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center;
            tm.fontSize = 64; tm.characterSize = size; tm.color = ink; tm.fontStyle = FontStyle.Bold; g.GetComponent<MeshRenderer>().sharedMaterial = font.material;
        }

        static GameObject Part(PrimitiveType type, Transform parent, Vector3 at, Vector3 size, Material m, Vector3 euler = default)
        {
            var p = GameObject.CreatePrimitive(type); Destroy(p.GetComponent<Collider>());
            p.transform.SetParent(parent, false); p.transform.localPosition = at; p.transform.localScale = size; p.transform.localEulerAngles = euler;
            p.GetComponent<MeshRenderer>().sharedMaterial = m; return p;
        }

        void Materials()
        {
            Material Lit(Color c, float smooth, float metal = 0f) { var m = new Material(Shader.Find("Universal Render Pipeline/Lit")); m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal); return m; }
            Material Glow(Color c) { var m = new Material(Shader.Find("Universal Render Pipeline/Unlit")); m.SetColor("_BaseColor", c); return m; }
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            white = Lit(new Color(.86f, .86f, .84f), .4f); black = Lit(new Color(.03f, .03f, .035f), .5f); steel = Lit(new Color(.5f, .5f, .52f), .5f, .8f); yellow = Lit(new Color(.8f, .85f, .05f), .4f);
            glass = Lit(new Color(.02f, .03f, .05f), .92f); paint = Lit(new Color(.72f, .72f, .7f), .15f); amber = Glow(new Color(1f, .55f, .05f) * 5f); flash = Glow(Color.white * 8f);
        }

        void OnDestroy() { if (root != null) Destroy(root.gameObject); }
    }
}
