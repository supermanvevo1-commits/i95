using System.Collections.Generic;
using SurviveI95.Data;
using SurviveI95.Sim;
using SurviveI95.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace SurviveI95.Game
{
    /// <summary>Draws the traffic simulation with pooled objects, so cars appearing and leaving never allocate scene objects.</summary>
    [DefaultExecutionOrder(50)]
    [RequireComponent(typeof(PlayerCar))]
    public partial class TrafficManager : MonoBehaviour
    {
        public string chapterId = "florida";
        public int carCount = 40;
        public int seed = 95;
        /// <summary>Beyond this, cars are drawn in batches with their simpler model and no shadow (6.5).</summary>
        public float batchDistance = 150f;

        static readonly Color[] Paints =
        {
            new Color(.82f, .83f, .84f), new Color(.82f, .83f, .84f), new Color(.5f, .52f, .54f), new Color(.28f, .29f, .31f), new Color(.035f, .037f, .04f), new Color(.035f, .037f, .04f),
            new Color(.42f, .05f, .05f), new Color(.08f, .15f, .36f), new Color(.05f, .09f, .2f), new Color(.46f, .42f, .34f), new Color(.1f, .22f, .17f), new Color(.68f, .69f, .71f)
        };
        const float ShadowDistance = 160f;

        class View
        {
            public GameObject Root; public MeshFilter Filter; public MeshRenderer Renderer;
            public GameObject SignalLeft, SignalRight, Brake, High, Tail, Low;
            public TrafficModels.Set Set; public bool IsFar, Used, PhoneLit;
            public AudioSource Horn;
            // The body on its springs (7.2): lean, dive or squat, and the road under it.
            public float Roll, RollV, Pitch, PitchV, Heave, HeaveV, LatVel; public bool Fresh = true;
            public string Key; public List<(Transform at, MeshRenderer shown, float radius)> Wheels; public bool Close; public float Rolled; // its look, and wheels that turn (7.8, TrafficManager.Bodies.cs)
            // The trailer (7.4): its own piece on the hitch, its swing worked out by its own physics as the truck pulls it.
            public Trailer Rig; public Transform TrailerRoot; public MeshRenderer TrailerRenderer; public GameObject TSignalLeft, TSignalRight;
            public BikeParts Bike; // a motorcycle with its own model (7.5, TrafficManager.Bikes.cs)
            public float RigYaw, TowYaw; public Vector3 PrevHitch, HitchVel, HitchAcc; public bool RigFresh = true;
            public void Lamp(GameObject g, bool on) { if (g.activeSelf != on) g.SetActive(on); }
        }

        public TrafficSim Sim { get; private set; }
        PlayerCar player;
        Transform root;
        readonly Dictionary<string, TrafficModels.Set> sets = new Dictionary<string, TrafficModels.Set>();
        readonly Dictionary<string, Stack<View>> free = new Dictionary<string, Stack<View>>();
        Material[][] paintMaterials, phoneMaterials;
        Material[] taxi, taxiPhone, trooper;
        Material amber, red, white, tailGlow, lowGlow;
        DayNight dayNight; readonly Light[] beams = new Light[10];
        AudioClip carHorn, carHornLong, airHorn, airHornLong;
        string notice; float noticeUntil;
        /// <summary>Every line shown this session, for tests.</summary>
        public readonly List<string> NoticeLog = new List<string>();

        void Start()
        {
            player = GetComponent<PlayerCar>();
            var catalog = GameData.LoadVehicles();
            var chapter = GameData.LoadStateTraffic().chapters.Find(c => c.id == chapterId);
            Sim = new TrafficSim(player.Path, catalog, chapter, seed) { Target = carCount, Removed = Release, Notice = Show, BaseTarget = carCount, Honk = PlayHorn, ObjectRemoved = ReleaseObject, OncomingRemoved = Release };
            carHorn = MakeHorn(.38f, 415f, 518f); carHornLong = MakeHorn(1.3f, 415f, 518f);
            airHorn = MakeHorn(.6f, 233f, 294f); airHornLong = MakeHorn(1.6f, 233f, 294f);
            root = new GameObject("Traffic").transform;
            // 95 Express (6.4): tolls go on the trip's bill; the poles, gantries and price signs are drawn by ExpressView.
            var trip = GetComponent<Trip>(); if (trip != null) { Sim.TollCharged = trip.PayToll; Sim.StopOver = trip.Stopped; Sim.ChaseOver = trip.Chased; Sim.CameraTicket = trip.CameraBill; }
            if (GetComponent<ExpressView>() == null) gameObject.AddComponent<ExpressView>();
            if (GetComponent<FireView>() == null) gameObject.AddComponent<FireView>();
            if (GetComponent<PoliceView>() == null) gameObject.AddComponent<PoliceView>();
            if (GetComponent<ChaseView>() == null) gameObject.AddComponent<ChaseView>();
            if (GetComponent<SpottedView>() == null) gameObject.AddComponent<SpottedView>();
            MakeMaterials();
            // Build every model up front: making one mid-drive would show up as a hitch.
            foreach (var row in chapter.mix)
            {
                var def = catalog.vehicles.Find(v => v.id == row.id);
                sets[def.id] = TrafficModels.Create(def);
                if (def.category == "motorcycle") sets[def.id] = BikeSet(def.id, sets[def.id]); else LoadLooks(def);
            }
        }

        static Shader Find(string name) => Shader.Find(name) ?? Shader.Find("Universal Render Pipeline/Lit");

        static Material Surface(Shader s, Color c, float smooth, float metal = 0f)
        {
            var m = new Material(s) { enableInstancing = true };
            m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal);
            return m;
        }

        /// <summary>Car paint: metal flakes under a clear coat (SurfaceKit).</summary>
        static Material Paint(Color c) { var m = Surface(SurfaceKit.Surface ?? Find("Universal Render Pipeline/Lit"), c, .62f, .1f); if (SurfaceKit.Surface != null) SurfaceKit.Style(m, SurfaceKit.Kind.Paint); return m; }

        static Material Glow(Color c) { var m = new Material(Find("Universal Render Pipeline/Unlit")) { enableInstancing = true }; m.SetColor("_BaseColor", c); return m; }

        void MakeMaterials()
        {
            var lit = Find("Universal Render Pipeline/Lit");
            var glass = Surface(lit, new Color(.05f, .07f, .09f), .9f);
            var dark = Surface(lit, new Color(.035f, .035f, .04f), .2f);
            var trim = Surface(lit, new Color(.72f, .73f, .74f), .55f, .2f);
            var head = Surface(lit, new Color(.85f, .86f, .8f), .8f);
            var tail = Surface(lit, new Color(.3f, .015f, .02f), .7f);
            // At night a phone screen lights the cabin a cold blue-white you can see through the glass (6.1).
            var phoneGlass = Surface(lit, new Color(.05f, .07f, .09f), .9f);
            phoneGlass.EnableKeyword("_EMISSION"); phoneGlass.SetColor("_EmissionColor", new Color(.022f, .038f, .075f)); // faint: a screen, not a dome light
            phoneGlass.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            Material[] Set(Material paint, Material g) => new[] { paint, g, dark, trim, head, tail };
            paintMaterials = new Material[Paints.Length][]; phoneMaterials = new Material[Paints.Length][];
            for (int i = 0; i < Paints.Length; i++)
            {
                var paint = Paint(Paints[i]);
                paintMaterials[i] = Set(paint, glass); phoneMaterials[i] = Set(paint, phoneGlass);
            }
            trooper = Set(Paint(new Color(.022f, .022f, .025f)), glass); // the highway patrol's black (8.2)
            var taxiPaint = Paint(new Color(.85f, .55f, .03f));
            taxi = Set(taxiPaint, glass); taxiPhone = Set(taxiPaint, phoneGlass);
            amber = Glow(CarLamps.Amber); red = Glow(CarLamps.Red); white = Glow(CarLamps.White); // the same lit colors as the player car
            tailGlow = Glow(CarLamps.DimRed); lowGlow = Glow(CarLamps.White * .8f); // lights on at night: tail lamps dimmer than the brake
        }

        void FixedUpdate()
        {
            if (Sim == null) return;
            // What other drivers can see and hear from the player.
            Sim.PlayerSignal = player.Signal; Sim.PlayerHorn = player.Honking; Sim.PlayerFlash = player.HighBeams;
            Sim.PlayerPhone = player.Phone != null && player.Phone.Texting; // the law is watching (8.1)
            Sim.PlayerSheet = player.Life != null ? player.Life.Who : null; Sim.PlayerCash = player.Trip != null && player.Trip.Plan != null ? player.Trip.Money : 100f; // for the talk at a stop (8.5)
            if (looksFor != player.Sim.Car.id || looksPaint != player.Paint) { looksFor = player.Sim.Car.id; looksPaint = player.Paint; Sim.PlayerLooks = LooksLike(player.Sim.Car, player.Paint); } // how the radio describes you (8.7b)
            // Rush hour follows the game clock (6.5).
            if (dayNight == null) dayNight = FindAnyObjectByType<DayNight>();
            if (dayNight != null) Sim.DayMinutes = dayNight.Minutes;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            Sim.Step(Time.fixedDeltaTime, player.Sim);
            Sim.HitPlayer(player.Sim);
            SyncRiders(); // thrown riders: the ragdolls and the simulation agree on where they lie (7.5)
            SimMs = Mathf.Lerp(SimMs, (float)sw.Elapsed.TotalMilliseconds, .05f);
        }

        string looksFor; Color? looksPaint;
        /// <summary>"White family sedan": the paint picked in the garage, in the words a dispatcher would use.</summary>
        static string LooksLike(CarHandling c, Color? paint)
        {
            string what = string.IsNullOrEmpty(c.name) ? "car" : c.name.ToLowerInvariant();
            if (paint == null) return char.ToUpperInvariant(what[0]) + what.Substring(1);
            Color.RGBToHSV(paint.Value, out float h, out float s, out float v); h *= 360f;
            string color = v < .16f ? "Black" : s < .16f ? v > .72f ? "White" : v > .42f ? "Silver" : "Gray" : h < 18f || h >= 335f ? "Red" : h < 42f ? v < .55f ? "Brown" : "Orange" : h < 70f ? "Yellow" : h < 170f ? "Green" : h < 262f ? "Blue" : "Purple";
            return color + " " + what;
        }

        View Acquire(TrafficCar c)
        {
            string look = LookOf(c);
            if (!free.TryGetValue(look, out var stack)) free[look] = stack = new Stack<View>();
            View v = stack.Count > 0 ? stack.Pop() : Make(c);
            v.Root.SetActive(true);
            v.Used = false; v.PhoneLit = false;
            v.Roll = v.RollV = v.Pitch = v.PitchV = v.Heave = v.HeaveV = 0f; v.Fresh = true;
            if (v.Bike != null) { DressBike(v, c); return v; }
            Dress(c, v, false);
            if (v.TrailerRoot != null) { v.RigFresh = true; v.TrailerRoot.localRotation = Quaternion.identity; v.Rig?.Reset(); }
            return v;
        }

        Material[] MaterialsFor(TrafficCar c, bool phone) =>
            c.Police != null ? trooper : c.Def.id == "taxi" ? (phone ? taxiPhone : taxi) : (phone ? phoneMaterials : paintMaterials)[c.PaintIndex % paintMaterials.Length];

        void Dress(TrafficCar c, View v, bool phone)
        {
            if (v.Set.Body != null) { DressBody(c, v, phone); return; }
            v.Renderer.sharedMaterials = MaterialsFor(c, phone);
            if (v.TrailerRoot != null) v.TrailerRenderer.sharedMaterials = MaterialsFor(c, false);
        }

        View Make(TrafficCar c)
        {
            string look = LookOf(c); var set = sets[look];
            var go = new GameObject(c.Def.id);
            go.transform.SetParent(root, false);
            var v = new View { Root = go, Key = look, Set = set, Filter = go.AddComponent<MeshFilter>(), Renderer = go.AddComponent<MeshRenderer>() };
            v.Filter.sharedMesh = set.Near;
            MakeBike(v, c.Def.id);
            v.Renderer.shadowCastingMode = ShadowCastingMode.On;
            v.SignalLeft = Lamp(go.transform, "SignalL", set.SignalLeft, amber);
            v.SignalRight = Lamp(go.transform, "SignalR", set.SignalRight, amber);
            v.Brake = Lamp(go.transform, "Brake", set.Brake, red);
            v.High = Lamp(go.transform, "High", set.HighBeam, white);
            v.Tail = Lamp(go.transform, "Tail", set.Brake, tailGlow);
            v.Low = Lamp(go.transform, "Low", set.HighBeam, lowGlow);
            if (set.Trailer != null)
            {
                // The trailer hangs on the hitch: its back lamps (brake, tail, signals) go with it.
                var tr = new GameObject("Trailer").transform; tr.SetParent(go.transform, false); tr.localPosition = new Vector3(0f, 0f, set.HitchZ);
                tr.gameObject.AddComponent<MeshFilter>().sharedMesh = set.Trailer;
                v.TrailerRenderer = tr.gameObject.AddComponent<MeshRenderer>(); v.TrailerRenderer.shadowCastingMode = ShadowCastingMode.On;
                v.TrailerRoot = tr;
                Destroy(v.Brake); Destroy(v.Tail);
                v.Brake = Lamp(tr, "Brake", set.TrailerBrake, red); v.Tail = Lamp(tr, "Tail", set.TrailerBrake, tailGlow);
                v.TSignalLeft = Lamp(tr, "SignalL", set.TrailerSignalLeft, amber); v.TSignalRight = Lamp(tr, "SignalR", set.TrailerSignalRight, amber);
                v.Rig = Trailer.From(SheetOf(c.Def.id));
            }
            MakeWheels(v);
            return v;
        }

        static GameObject Lamp(Transform parent, string name, Mesh mesh, Material mat)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            g.SetActive(false);
            return g;
        }

        void Release(TrafficCar c)
        {
            if (c.View is View v) { v.Root.SetActive(false); free[v.Key].Push(v); c.View = null; }
        }

        public void Show(string line)
        {
            notice = line; noticeUntil = Time.time + 4.5f;
            NoticeLog.Add(line);
        }

        // A two-tone horn built from odd harmonics, so the game needs no sound files for it.
        /// <summary>A two-tone horn. With loop on there's no fade, so whole-number frequencies and a whole-second length loop without a click.</summary>
        public static AudioClip MakeHorn(float seconds, float low, float high, bool loop = false)
        {
            const int Rate = 44100;
            int n = Mathf.RoundToInt(Rate * seconds);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate, s = 0f;
                for (int h = 1; h <= 7; h += 2) s += (Mathf.Sin(2f * Mathf.PI * low * h * t) + Mathf.Sin(2f * Mathf.PI * high * h * t)) / h;
                float env = loop ? 1f : Mathf.Clamp01(t / .02f) * Mathf.Clamp01((seconds - t) / .05f);
                data[i] = (float)System.Math.Tanh(s * .9f) * .7f * env;
            }
            var clip = AudioClip.Create("Horn", n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>Where a traffic car is drawn, for sounds that come from it.</summary>
        public Transform RootOf(TrafficCar c) => c.View is View v && v.Root != null ? v.Root.transform : null;

        void PlayHorn(TrafficCar c, bool angry)
        {
            if (!(c.View is View v)) return;
            var audio = GetComponent<GameAudio>();
            if (audio != null) { audio.Honk(v.Root.transform, c.Def.category == "freight" || c.Def.category == "recreation", angry, c.GetHashCode()); return; }
            if (v.Horn == null)
            {
                v.Horn = v.Root.AddComponent<AudioSource>();
                v.Horn.spatialBlend = 1f; v.Horn.minDistance = 7f; v.Horn.maxDistance = 320f; v.Horn.dopplerLevel = .6f; v.Horn.playOnAwake = false;
            }
            bool big = c.Def.category == "freight" || c.Def.category == "recreation";
            v.Horn.clip = big ? (angry ? airHornLong : airHorn) : (angry ? carHornLong : carHorn);
            v.Horn.Play();
        }

        void OnGUI()
        {
            if (string.IsNullOrEmpty(notice) || Time.time > noticeUntil || player.InMenu) return;
            float alpha = Mathf.Clamp01((noticeUntil - Time.time) / .6f);
            if (player.Hud != null) player.Hud.DrawNotice(notice, alpha);
        }

        void Update()
        {
            if (Sim == null) return;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            RoutePath road = player.Path;
            float t = Mathf.Clamp01((Time.time - Time.fixedTime) / Time.fixedDeltaTime);
            float playerS = player.Sim.RouteS;
            bool blink = CarLamps.Blink;
            // In dense traffic only the nearest cars (about 25) cast shadows: each shadow redraws the car (6.5).
            shadowReach = Mathf.Clamp(ShadowDistance * 25f / Mathf.Max(1f, nearCount * ShadowDistance / Mathf.Max(1f, batchDistance)), 45f, ShadowDistance);
            nearCount = 0;
            if (dayNight == null) dayNight = FindAnyObjectByType<DayNight>();
            bool night = dayNight != null && dayNight.LampsOn > .5f; // drivers put their lights on about when the street lamps come on
            for (int side = 0; side < 2; side++) foreach (var c in side == 0 ? Sim.Cars : Sim.Oncoming) // ours, then southbound (6.2b)
            {
                float s = Mathf.Lerp(c.PrevS, c.S, t), lat = Mathf.Lerp(c.PrevLateral, c.Lateral, t);
                var rot = Quaternion.LookRotation(road.Tangent(s), Vector3.up) * Quaternion.Euler(0, Mathf.LerpAngle(c.PrevYaw, c.Yaw, t) * Mathf.Rad2Deg, 0);
                // A bike that goes down topples over in about half a second (falling faster as it goes) toward the side it was
                // pushed, and lies there; one whose rider caught a knock leans with the wobble. A car wreck sits crooked on a
                // broken corner (which corner and how much picked from the car itself).
                bool bike = c.Def.category == "motorcycle";
                if (bike && c.DownAt >= 0f) { float fall = Mathf.Clamp01((Sim.Clock - c.DownAt) / .55f); rot *= Quaternion.Euler(0f, 0f, -c.DownSide * 82f * fall * fall); }
                else if (bike) rot *= Quaternion.Euler(0f, 0f, -c.Wobble * 55f);
                else if (c.Wrecked) rot *= Quaternion.Euler((c.Id % 3 - 1) * 2.5f, 0f, ((c.Id & 1) == 0 ? 1f : -1f) * 3.5f);
                var pos = road.Point(s, lat) + (c.Wrecked && !bike ? Vector3.down * .06f : Vector3.zero);
                if (c.Police != null) pos.y += Sim.GroundOff(s, lat); // tucked in on the grass (8.2)
                float distance = Mathf.Abs(s - playerS);
                bool far = distance > batchDistance;
                // Far away, a car is no scene object at all: it goes into a batch drawn in one go (6.5).
                if (far) { if (c.View != null) Release(c); Batch(c, pos, rot, night); continue; }
                var v = c.View as View;
                if (v == null) c.View = v = Acquire(c);
                if (v.TrailerRoot != null) Swing(c, v, pos, rot);
                if (v.Bike != null) RideBike(c, v, road, s, lat, distance, ref pos, ref rot);
                if (BodyMotion && !bike && !c.Wrecked) { Lean(c, v, road, s, lat, distance); rot *= Quaternion.Euler(v.Pitch, 0f, v.Roll); pos += Vector3.up * v.Heave; }
                v.Root.transform.SetPositionAndRotation(pos, rot);
                if (v.Set.Body != null) ShowBody(c, v, distance);
                else if (far != v.IsFar || !v.Used)
                {
                    v.IsFar = far; v.Used = true;
                    v.Filter.sharedMesh = far ? v.Set.Far : v.Set.Near;
                }
                nearCount++;
                var shadow = distance > shadowReach ? ShadowCastingMode.Off : ShadowCastingMode.On;
                if (v.Renderer.shadowCastingMode != shadow) { v.Renderer.shadowCastingMode = shadow; if (v.TrailerRenderer != null) v.TrailerRenderer.shadowCastingMode = shadow; if (v.Bike != null) foreach (var piece in v.Bike.Pieces) piece.shadowCastingMode = shadow; if (v.Wheels != null) foreach (var w in v.Wheels) w.shown.shadowCastingMode = shadow; }

                bool lamps = !far;
                v.Lamp(v.SignalLeft, lamps && blink && (c.Hazards || c.Signal < 0));
                v.Lamp(v.SignalRight, lamps && blink && (c.Hazards || c.Signal > 0));
                if (v.TSignalLeft != null) { v.Lamp(v.TSignalLeft, lamps && blink && (c.Hazards || c.Signal < 0)); v.Lamp(v.TSignalRight, lamps && blink && (c.Hazards || c.Signal > 0)); }
                v.Lamp(v.Brake, lamps && c.Braking);
                v.Lamp(v.High, lamps && c.FlashingHighBeams);
                bool lightsOn = night && !c.NoLights && !c.Wrecked;
                v.Lamp(v.Tail, lightsOn && !c.Braking); // the brake lamp is the brighter one over it
                v.Lamp(v.Low, lightsOn && !c.FlashingHighBeams);
                bool phoneLit = night && !far && c.OnPhone && !c.Wrecked;
                if (phoneLit != v.PhoneLit) { v.PhoneLit = phoneLit; Dress(c, v, phoneLit); }
            }
            DrawBatches();
            UpdateBeams(playerS, night);
            UpdateWreckSmoke(playerS);
            UpdateObjects(road, t, playerS);
            ViewMs = Mathf.Lerp(ViewMs, (float)sw.Elapsed.TotalMilliseconds, .05f);
        }

        // ---------------------------------------------------------------- trailers (7.4)
        /// <summary>Off = trailers ride rigid behind their trucks, as before 7.4 (for comparisons).</summary>
        public static bool TrailerSwing = true;
        /// <summary>The biggest trailer angle seen since the last read (degrees), for tests.</summary>
        public static float BiggestSwing;

        /// <summary>
        /// The trailer follows the hitch as the truck pulls it: on a curve it cuts inside, in a lane change it lags and swings
        /// back, by its own physics (Sim/Trailer: its mass swinging about the hitch, its tires holding its back). The hitch's
        /// motion comes from where it is each frame, smoothed.
        /// </summary>
        void Swing(TrafficCar c, View v, Vector3 pos, Quaternion rot)
        {
            float dt = Mathf.Min(Time.deltaTime, .05f); if (dt <= 0f || v.Rig == null) return;
            var hitch = pos + rot * new Vector3(0f, 0f, v.Set.HitchZ);
            float towYaw = rot.eulerAngles.y;
            if (v.RigFresh || !TrailerSwing || c.Wrecked)
            {
                if (v.RigFresh || !TrailerSwing) { v.RigYaw = towYaw; v.TowYaw = towYaw; v.PrevHitch = hitch; v.HitchVel = rot * Vector3.forward * c.Speed; v.HitchAcc = Vector3.zero; v.RigFresh = false; v.Rig.Reset(); }
                v.TrailerRoot.localRotation = Quaternion.Euler(0f, Mathf.DeltaAngle(towYaw, v.RigYaw), 0f);
                return;
            }
            var vel = (hitch - v.PrevHitch) / dt; v.PrevHitch = hitch;
            if ((vel - v.HitchVel).sqrMagnitude > 900f) vel = rot * Vector3.forward * c.Speed; // a jump (placed, or a lane renumbered): not driving
            var before = v.HitchVel;
            v.HitchVel = Vector3.Lerp(v.HitchVel, vel, 1f - Mathf.Exp(-dt / .08f));
            v.HitchAcc = Vector3.Lerp(v.HitchAcc, (v.HitchVel - before) / dt, 1f - Mathf.Exp(-dt / .12f));
            float yawRad = v.RigYaw * Mathf.Deg2Rad;
            var fwd = new Vector3(Mathf.Sin(yawRad), 0f, Mathf.Cos(yawRad)); var right = new Vector3(fwd.z, 0f, -fwd.x);
            float towRate = Mathf.DeltaAngle(v.TowYaw, towYaw) * Mathf.Deg2Rad / dt; v.TowYaw = towYaw;
            v.Rig.StepTowed(Vector3.Dot(v.HitchVel, fwd), Vector3.Dot(v.HitchVel, right), Vector3.Dot(v.HitchAcc, right), towRate, dt);
            v.RigYaw += v.Rig.YawRate * Mathf.Rad2Deg * dt;
            float angle = Mathf.Clamp(Mathf.DeltaAngle(towYaw, v.RigYaw), -60f, 60f);
            v.RigYaw = towYaw + angle;
            BiggestSwing = Mathf.Max(BiggestSwing, Mathf.Abs(angle));
            v.TrailerRoot.localRotation = Quaternion.Euler(0f, angle, 0f);
        }

        // ---------------------------------------------------------------- the body on its springs (7.2)
        /// <summary>Off = traffic sits rigid on the road, as before 7.2 (for before-and-after comparisons).</summary>
        public static bool BodyMotion = true;
        static List<CarHandling> sheets;
        readonly Dictionary<string, CarHandling> sheetFor = new Dictionary<string, CarHandling>();

        CarHandling SheetOf(string id)
        {
            if (sheetFor.TryGetValue(id, out var h)) return h;
            if (sheets == null) sheets = CarHandling.All();
            return sheetFor[id] = sheets.Find(x => x.id == id);
        }

        /// <summary>
        /// Every vehicle leans and pitches by its own sheet (7.1): a box truck or a bus rolls far more than a sports car,
        /// dives when its driver brakes and squats as it pulls away, swings back a touch after a lane change and settles.
        /// Close by, it rides the same pavement you do: the dip at a bridge end, a pier joint.
        /// </summary>
        void Lean(TrafficCar c, View v, RoutePath road, float s, float lat, float distance)
        {
            float dt = Time.deltaTime; if (dt <= 0f) return;
            var h = SheetOf(c.Def.id);
            float rollPerG = h != null && h.rollPerG > 0f ? h.rollPerG : PlayerCar.RollPerG, dive = h != null && h.divePerG > 0f ? h.divePerG : PlayerCar.DivePerG;
            float squat = h != null && h.squatPerG > 0f ? h.squatPerG : PlayerCar.SquatPerG, hz = h != null && h.rideHz > 0f ? h.rideHz : 1.3f;
            float L = h != null && h.wheelbase > 0f ? h.wheelbase : Mathf.Max(2.5f, c.Length * .6f);
            // Sideways: the push of a lane change (how fast the sideways speed changes) and of the curve.
            float latVel = (c.Lateral - c.PrevLateral) / Time.fixedDeltaTime;
            // A jump sideways in one step isn't driving (a car placed, or its lane renumbered where one is added): skip it.
            if (Mathf.Abs(latVel) > 7f) latVel = v.LatVel;
            if (v.Fresh) { v.LatVel = Mathf.Abs(latVel) < 2f ? latVel : 0f; v.Fresh = false; } // just placed: no history yet
            float before = v.LatVel; v.LatVel = Mathf.Lerp(v.LatVel, latVel, 1f - Mathf.Exp(-dt * 6f));
            float ay = (v.LatVel - before) / dt + road.Curvature(s) * c.Speed * c.Speed;
            float grip = c.Def.category == "freight" || c.Def.category == "recreation" ? 4f : 8f; // no more than the tires hold
            // A southbound car faces the other way: the road's right is its left.
            float facing = Mathf.Cos(c.Yaw) < 0f ? -1f : 1f;
            float rollTo = Mathf.Clamp(Mathf.Clamp(ay, -grip, grip) / 9.81f * rollPerG, -9f, 9f) * facing;
            if (Mathf.Abs(ay) > 2.5f && BigLean.Length < 1500) BigLean += System.FormattableString.Invariant($"{c.Def.id}#{c.Id} ay={ay:F1} latVel={latVel:F2} smooth={v.LatVel:F2} v={c.Speed:F0} change={c.ChangeTime:F1}/{c.ChangeDuration:F1}; ");
            float decel = -c.Accel / 9.81f;
            float pitchTo = Mathf.Clamp(decel * (decel > 0f ? dive : squat), -3f, 5f), heaveTo = 0f;
            if (distance < 90f && c.Speed > 1f)
            {
                float zf = RoadSurface.Height(road, s + L * .5f, lat), zr = RoadSurface.Height(road, s - L * .5f, lat);
                pitchTo -= Mathf.Atan2(zf - zr, L) * Mathf.Rad2Deg * PlayerCar.RoadBody;
                heaveTo = (zf + zr) * .5f * PlayerCar.RoadBody;
            }
            int n = Mathf.CeilToInt(dt * 120f); float step = dt / n;
            for (int i = 0; i < n; i++)
            {
                Spring(ref v.Roll, ref v.RollV, rollTo, hz, .35f, step);
                Spring(ref v.Pitch, ref v.PitchV, pitchTo, hz + .1f, .35f, step);
                Spring(ref v.Heave, ref v.HeaveV, heaveTo, hz + .2f, .35f, step);
            }
            bodyPeaks.TryGetValue(c.Def.id, out var pk);
            bodyPeaks[c.Def.id] = new Vector3(Mathf.Max(pk.x, Mathf.Abs(v.Roll)), Mathf.Max(pk.y, v.Pitch), Mathf.Max(pk.z, -v.Pitch));
        }

        /// <summary>For tests: the largest lean and pitch each nearby vehicle has shown since the last call, by kind.</summary>
        public static string BigLean = "";
        public string BodySpread()
        {
            if (BigLean.Length > 0) { var b = BigLean; BigLean = ""; return b; }
            var sb = new System.Text.StringBuilder();
            foreach (var kv in bodyPeaks) sb.Append(System.FormattableString.Invariant($"{kv.Key}: roll {kv.Value.x:F1} dive {kv.Value.y:F1} squat {kv.Value.z:F1} | "));
            bodyPeaks.Clear();
            return sb.Length == 0 ? "no vehicles near" : sb.ToString();
        }
        readonly Dictionary<string, Vector3> bodyPeaks = new Dictionary<string, Vector3>();

        static void Spring(ref float x, ref float vel, float target, float hz, float zeta, float h)
        {
            float w = 2f * Mathf.PI * hz;
            vel += (w * w * (target - x) - 2f * zeta * w * vel) * h;
            x += vel * h;
        }

        /// <summary>For tests: milliseconds spent stepping traffic (per physics step) and placing it (per frame), smoothed.</summary>
        public float SimMs, ViewMs;
        int nearCount; float shadowReach = ShadowDistance;
        public float ShadowReach => shadowReach;

        // ---------------------------------------------------------------- the response to a tanker fire (6.7)

        Material respRed, respWhite, respBlack, respTan, respYellow, respChrome, flashRed, flashBlue, flashAmber;

        /// <summary>Trooper SUVs (black and tan), fire engines (red), an ambulance (white), a tow truck and a hazmat truck
        /// (yellow): simple shapes at real sizes, each with a light bar that flashes (children named FlashA and FlashB).</summary>
        void BuildResponder(RoadObject o, Transform root, System.Func<PrimitiveType, Vector3, Vector3, Material, Vector3, GameObject> part)
        {
            if (respRed == null)
            {
                var lit = Find("Universal Render Pipeline/Lit");
                respRed = Surface(lit, new Color(.6f, .03f, .03f), .55f, .1f); respWhite = Surface(lit, new Color(.9f, .9f, .88f), .5f);
                respBlack = Surface(lit, new Color(.03f, .03f, .035f), .6f, .1f); respTan = Surface(lit, new Color(.62f, .53f, .38f), .5f);
                respYellow = Surface(lit, new Color(.9f, .7f, .05f), .45f); respChrome = Surface(lit, new Color(.7f, .7f, .72f), .7f, .8f);
                flashRed = Glow(new Color(1f, .04f, .025f) * 9f); flashBlue = Glow(new Color(.07f, .2f, 1f) * 11f); flashAmber = Glow(CarLamps.Amber * 2f);
            }
            float L = 5f, W = 2f, H = 1.8f; Material body = respBlack, cab = respTan, a = flashRed, b = flashBlue;
            switch (o.Kind)
            {
                case RoadObjectKind.FireEngine: L = 10.5f; W = 2.5f; H = 3.2f; body = respRed; cab = respRed; b = flashRed; break;
                case RoadObjectKind.Ambulance: L = 7f; W = 2.4f; H = 2.9f; body = respWhite; cab = respWhite; b = flashRed; break;
                case RoadObjectKind.TowTruck: L = 9.5f; W = 2.5f; H = 3f; body = respYellow; cab = respWhite; a = flashAmber; b = flashAmber; break;
                case RoadObjectKind.Hazmat: L = 9f; W = 2.5f; H = 3.2f; body = respYellow; cab = respYellow; a = flashAmber; break;
            }
            if (o.Kind == RoadObjectKind.Trooper)
            {
                part(PrimitiveType.Cube, new Vector3(W, .7f, L), new Vector3(0f, .65f, 0f), body, default);
                part(PrimitiveType.Cube, new Vector3(W * .92f, .6f, L * .55f), new Vector3(0f, 1.3f, -.3f), cab, default); // the tan upper body
            }
            else
            {
                float cabLen = 2.4f;
                part(PrimitiveType.Cube, new Vector3(W, H - .55f, L - cabLen), new Vector3(0f, .55f + (H - .55f) / 2f, -cabLen / 2f), body, default);
                part(PrimitiveType.Cube, new Vector3(W * .96f, H * .8f - .5f, cabLen), new Vector3(0f, .5f + (H * .8f - .5f) / 2f, L / 2f - cabLen / 2f), cab, default);
                part(PrimitiveType.Cube, new Vector3(W * .9f, .2f, L * .9f), new Vector3(0f, .45f, 0f), respChrome, default);
            }
            foreach (float z in new[] { -L * .3f, L * .3f })
                foreach (float x in new[] { -W / 2f + .1f, W / 2f - .1f })
                    part(PrimitiveType.Cylinder, new Vector3(.75f, .12f, .75f), new Vector3(x, .38f, z), respBlack, new Vector3(0f, 0f, 90f));
            float top = o.Kind == RoadObjectKind.Trooper ? 1.62f : H * .8f + .06f;
            float barZ = o.Kind == RoadObjectKind.Trooper ? -.3f : L / 2f - 1.2f;
            var fa = part(PrimitiveType.Cube, new Vector3(W * .4f, .12f, .25f), new Vector3(-W * .22f, top, barZ), a, default); fa.name = "FlashA";
            var fb = part(PrimitiveType.Cube, new Vector3(W * .4f, .12f, .25f), new Vector3(W * .22f, top, barZ), b, default); fb.name = "FlashB";
        }

        // ---------------------------------------------------------------- distant cars (6.5)

        /// <summary>Distant cars of one model and paint, and their lamps, drawn together each frame with GPU instancing, so a
        /// jam of hundreds costs a few draws instead of hundreds of scene objects.</summary>
        class FarBatch { public Mesh Mesh; public Material[] Mats; public readonly List<Matrix4x4> At = new List<Matrix4x4>(); }
        readonly Dictionary<VehicleDefinition, FarBatch[]> farCars = new Dictionary<VehicleDefinition, FarBatch[]>();
        readonly Dictionary<Mesh, List<Matrix4x4>> farBrakes = new Dictionary<Mesh, List<Matrix4x4>>(), farTails = new Dictionary<Mesh, List<Matrix4x4>>(), farHeads = new Dictionary<Mesh, List<Matrix4x4>>();
        public int FarDrawn { get; private set; }
        public int FarCalls { get; private set; }
        public int FarTris { get; private set; }

        void Batch(TrafficCar c, Vector3 pos, Quaternion rot, bool night)
        {
            var m = Matrix4x4.TRS(pos, rot, Vector3.one);
            var set = sets[LookOf(c)];
            if (!BatchBody(c, set, m))
            {
                if (!farCars.TryGetValue(c.Def, out var row)) farCars[c.Def] = row = new FarBatch[Paints.Length + 2];
                int k = c.Police != null ? Paints.Length + 1 : c.Def.id == "taxi" ? Paints.Length : Tone(c.PaintIndex % Paints.Length);
                var b = row[k] ??= new FarBatch { Mesh = TwoPart(c.Def.id), Mats = new[] { MaterialsFor(c, false)[0], paintMaterials[0][2] } };
                b.At.Add(m);
            }
            // A jam ahead is a river of brake lights; at night tail lamps and headlights too.
            if (c.Braking) Add(farBrakes, set.Brake, m);
            else if (night && !c.NoLights && !c.Wrecked) Add(farTails, set.Brake, m);
            if (night && !c.NoLights && !c.Wrecked) Add(farHeads, set.HighBeam, m);
        }

        // Far off, similar paints share a batch: white and silver, the grays and black, the blues and the green, red, tan.
        static int Tone(int paint) => paint == 1 || paint == 11 ? 0 : paint == 3 || paint == 5 ? 4 : paint == 8 || paint == 10 ? 7 : paint;

        readonly Dictionary<string, Mesh> twoPart = new Dictionary<string, Mesh>();
        /// <summary>The distant model with only two parts, the paint and everything else (glass, trim, lamps) in one dark part:
        /// two draws per batch instead of six.</summary>
        Mesh TwoPart(string id)
        {
            if (twoPart.TryGetValue(id, out var m)) return m;
            var far = sets[id].Far;
            m = Instantiate(far); m.name = far.name + " (two parts)";
            var rest = new List<int>();
            for (int i = 1; i < far.subMeshCount; i++) rest.AddRange(far.GetTriangles(i));
            var paint = far.GetTriangles(0);
            m.subMeshCount = 2; m.SetTriangles(paint, 0); m.SetTriangles(rest, 1);
            twoPart[id] = m;
            return m;
        }

        static void Add(Dictionary<Mesh, List<Matrix4x4>> d, Mesh mesh, Matrix4x4 m)
        {
            if (mesh == null) return;
            if (!d.TryGetValue(mesh, out var l)) d[mesh] = l = new List<Matrix4x4>();
            l.Add(m);
        }

        /// <summary>For tests: draw the batched distant cars (off shows what they cost).</summary>
        public bool drawFar = true;

        void DrawBatches()
        {
            int n = 0, calls = 0, tris = 0;
            DrawBodies(ref n, ref calls, ref tris);
            if (!drawFar) { foreach (var row in farCars.Values) foreach (var b in row) b?.At.Clear(); foreach (var d in new[] { farBrakes, farTails, farHeads }) foreach (var l in d.Values) l.Clear(); return; }
            foreach (var row in farCars.Values)
                foreach (var b in row)
                {
                    if (b == null || b.At.Count == 0) continue;
                    n += b.At.Count;
                    int subs = Mathf.Min(b.Mesh.subMeshCount, b.Mats.Length);
                    for (int i = 0; i < subs; i++) { if (b.Mesh.GetIndexCount(i) == 0) continue; Graphics.DrawMeshInstanced(b.Mesh, i, b.Mats[i], b.At, null, ShadowCastingMode.Off, false); calls++; tris += (int)b.Mesh.GetIndexCount(i) / 3 * b.At.Count; }
                    b.At.Clear();
                }
            foreach (var kv in farBrakes) { if (kv.Value.Count > 0) Graphics.DrawMeshInstanced(kv.Key, 0, red, kv.Value, null, ShadowCastingMode.Off, false); kv.Value.Clear(); }
            foreach (var kv in farTails) { if (kv.Value.Count > 0) Graphics.DrawMeshInstanced(kv.Key, 0, tailGlow, kv.Value, null, ShadowCastingMode.Off, false); kv.Value.Clear(); }
            foreach (var kv in farHeads) { if (kv.Value.Count > 0) Graphics.DrawMeshInstanced(kv.Key, 0, lowGlow, kv.Value, null, ShadowCastingMode.Off, false); kv.Value.Clear(); }
            FarDrawn = n; FarCalls = calls; FarTris = tris;
        }

        // ---------------------------------------------------------------- things in the road (6.2)

        readonly Dictionary<RoadObjectKind, Stack<GameObject>> objectPool = new Dictionary<RoadObjectKind, Stack<GameObject>>();
        Material rubber, aluminum, fabric, plywood, cardboard, crateWood, gatorSkin, rim;

        void UpdateObjects(RoutePath road, float t, float playerS)
        {
            foreach (var o in Sim.RoadObjects)
            {
                if (o.Kind == RoadObjectKind.Rider) { UpdateRider(o, road, playerS); continue; }
                if (!(o.View is GameObject g)) o.View = g = TrafficSim.IsZoneDevice(o.Kind) ? MakeDevice(o) : AcquireObject(o.Kind);
                float s = Mathf.Lerp(o.PrevS, o.S, t), lat = Mathf.Lerp(o.PrevLateral, o.Lateral, t);
                var rot = Quaternion.LookRotation(road.Tangent(s), Vector3.up) * Quaternion.Euler(0f, Mathf.LerpAngle(o.PrevYaw * Mathf.Rad2Deg, o.Yaw * Mathf.Rad2Deg, t), 0f);
                g.transform.SetPositionAndRotation(road.Point(s, lat) + Vector3.up * .01f, rot);
                if (o.Kind >= RoadObjectKind.Trooper) { bool on = Mathf.Repeat(Time.time * 2.2f + o.Id * .37f, 1f) < .5f; var ta = g.transform.Find("FlashA"); var tb = g.transform.Find("FlashB"); if (ta) ta.gameObject.SetActive(on); if (tb) tb.gameObject.SetActive(!on); }
            }
        }

        GameObject AcquireObject(RoadObjectKind k)
        {
            if (!objectPool.TryGetValue(k, out var stack)) objectPool[k] = stack = new Stack<GameObject>();
            var g = stack.Count > 0 ? stack.Pop() : MakeObject(k);
            g.SetActive(true);
            return g;
        }

        void ReleaseObject(RoadObject o)
        {
            if (o.View is RiderDoll doll) { doll.Remove(); o.View = null; ridersOut--; return; }
            if (!(o.View is GameObject g)) return;
            o.View = null;
            if (TrafficSim.IsZoneDevice(o.Kind)) { devicePool.TryGetValue(DeviceKey(o), out var st); if (st == null) devicePool[DeviceKey(o)] = st = new Stack<GameObject>(); g.SetActive(false); st.Push(g); return; }
            g.SetActive(false); objectPool[o.Kind].Push(g);
        }

        // ---------------------------------------------------------------- work zones (6.3)

        readonly Dictionary<string, Stack<GameObject>> devicePool = new Dictionary<string, Stack<GameObject>>();
        Material drumOrange, drumWhite, signOrange, signWhite, post, boardBlack, arrowLit, trailer;
        Font signFont;
        static string DeviceKey(RoadObject o) => o.Kind + "|" + o.Dir + "|" + o.Text;

        /// <summary>Drums (orange and white reflective bands on a black base), the flashing arrow board on its trailer, and
        /// the orange diamond warning signs and white limit sign on posts.</summary>
        GameObject MakeDevice(RoadObject o)
        {
            if (devicePool.TryGetValue(DeviceKey(o), out var st) && st.Count > 0) { var pooled = st.Pop(); pooled.SetActive(true); return pooled; }
            if (drumOrange == null)
            {
                var lit = Find("Universal Render Pipeline/Lit");
                drumOrange = Surface(lit, new Color(.95f, .32f, .02f), .5f); drumWhite = Surface(lit, new Color(.92f, .92f, .9f), .55f);
                signOrange = Surface(lit, new Color(1f, .45f, .02f), .35f); signWhite = Surface(lit, new Color(.93f, .93f, .92f), .35f);
                post = Surface(lit, new Color(.5f, .5f, .52f), .4f, .5f); boardBlack = Surface(lit, new Color(.03f, .03f, .03f), .3f);
                trailer = Surface(lit, new Color(.85f, .55f, .05f), .4f); arrowLit = Glow(CarLamps.Amber);
                signFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }
            var root = new GameObject("Work" + o.Kind);
            root.transform.SetParent(this.root, false);
            GameObject Part(PrimitiveType type, Vector3 size, Vector3 at, Material m, Vector3 euler = default)
            {
                var p = GameObject.CreatePrimitive(type);
                Destroy(p.GetComponent<Collider>());
                p.transform.SetParent(root.transform, false);
                p.transform.localScale = size; p.transform.localPosition = at; p.transform.localEulerAngles = euler;
                var r = p.GetComponent<MeshRenderer>(); r.sharedMaterial = m;
                return p;
            }
            if (o.Kind >= RoadObjectKind.Trooper) { BuildResponder(o, root.transform, Part); return root; }
            switch (o.Kind)
            {
                case RoadObjectKind.Drum:
                    Part(PrimitiveType.Cylinder, new Vector3(.75f, .05f, .75f), new Vector3(0f, .05f, 0f), boardBlack); // the ballast ring
                    float[] bands = { .1f, .3f, .5f, .7f };
                    for (int b = 0; b < 4; b++) Part(PrimitiveType.Cylinder, new Vector3(.56f, .1f, .56f), new Vector3(0f, bands[b] + .1f, 0f), b % 2 == 0 ? drumOrange : drumWhite);
                    Part(PrimitiveType.Cylinder, new Vector3(.5f, .03f, .5f), new Vector3(0f, .92f, 0f), drumOrange);
                    break;
                case RoadObjectKind.ArrowBoard:
                {
                    Part(PrimitiveType.Cube, new Vector3(1.6f, .8f, 2.6f), new Vector3(0f, .7f, .3f), trailer);
                    Part(PrimitiveType.Cube, new Vector3(.08f, 1.6f, .08f), new Vector3(0f, 1.6f, -.6f), post);
                    // The panel faces oncoming traffic (toward -z) with the arrow pointing the way to merge.
                    Part(PrimitiveType.Cube, new Vector3(2.4f, 1.2f, .08f), new Vector3(0f, 2.3f, -.65f), boardBlack);
                    float d = o.Dir;
                    for (int k = 0; k < 7; k++) Part(PrimitiveType.Cube, new Vector3(.16f, .16f, .04f), new Vector3((-.9f + k * .26f) * d, 2.3f, -.7f), arrowLit);
                    Part(PrimitiveType.Cube, new Vector3(.16f, .16f, .04f), new Vector3(.64f * d, 2.56f, -.7f), arrowLit);
                    Part(PrimitiveType.Cube, new Vector3(.16f, .16f, .04f), new Vector3(.64f * d, 2.04f, -.7f), arrowLit);
                    Part(PrimitiveType.Cube, new Vector3(.16f, .16f, .04f), new Vector3(.4f * d, 2.74f, -.7f), arrowLit);
                    Part(PrimitiveType.Cube, new Vector3(.16f, .16f, .04f), new Vector3(.4f * d, 1.86f, -.7f), arrowLit);
                    break;
                }
                case RoadObjectKind.Sign:
                {
                    bool diamond = o.Dir != 0;
                    Part(PrimitiveType.Cube, new Vector3(.08f, 2.2f, .08f), new Vector3(0f, 1.1f, .05f), post);
                    if (diamond) Part(PrimitiveType.Cube, new Vector3(1.15f, 1.15f, .03f), new Vector3(0f, 2.55f, 0f), signOrange, new Vector3(0f, 0f, 45f));
                    else Part(PrimitiveType.Cube, new Vector3(1.2f, 1.5f, .03f), new Vector3(0f, 2.55f, 0f), signWhite);
                    // The words, black, facing the drivers who come up on it.
                    var text = new GameObject("Text");
                    text.transform.SetParent(root.transform, false);
                    text.transform.localPosition = new Vector3(0f, 2.55f, -.03f);
                    var tm = text.AddComponent<TextMesh>();
                    tm.font = signFont; tm.text = o.Text; tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center;
                    tm.fontSize = 48; tm.characterSize = diamond ? .04f : .034f; tm.color = Color.black; tm.fontStyle = FontStyle.Bold; tm.lineSpacing = .9f;
                    text.GetComponent<MeshRenderer>().sharedMaterial = signFont.material;
                    break;
                }
            }
            return root;
        }

        /// <summary>Simple shapes for now, at real sizes: x across the road, z along it, y up.</summary>
        GameObject MakeObject(RoadObjectKind k)
        {
            if (rubber == null)
            {
                var lit = Find("Universal Render Pipeline/Lit");
                rubber = Surface(lit, new Color(.03f, .03f, .032f), .25f); rim = Surface(lit, new Color(.45f, .46f, .47f), .5f, .6f);
                aluminum = Surface(lit, new Color(.62f, .64f, .66f), .55f, .7f); fabric = Surface(lit, new Color(.78f, .77f, .72f), .1f);
                plywood = Surface(lit, new Color(.66f, .52f, .34f), .2f); cardboard = Surface(lit, new Color(.5f, .37f, .22f), .12f);
                crateWood = Surface(lit, new Color(.42f, .31f, .19f), .15f); gatorSkin = Surface(lit, new Color(.11f, .13f, .085f), .45f); // wet and dark
            }
            var root = new GameObject("Road" + k);
            root.transform.SetParent(this.root, false);
            GameObject Part(PrimitiveType type, Vector3 size, Vector3 at, Material m)
            {
                var p = GameObject.CreatePrimitive(type);
                Destroy(p.GetComponent<Collider>());
                p.transform.SetParent(root.transform, false);
                p.transform.localScale = size; p.transform.localPosition = at;
                var r = p.GetComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.On;
                return p;
            }
            switch (k)
            {
                case RoadObjectKind.Tread: // a strip peeled off a truck tire, curling at one end
                    Part(PrimitiveType.Cube, new Vector3(.26f, .025f, 1.1f), new Vector3(0f, .013f, -.15f), rubber);
                    Part(PrimitiveType.Cube, new Vector3(.26f, .025f, .4f), new Vector3(.05f, .07f, .55f), rubber);
                    break;
                case RoadObjectKind.Tire:
                    Part(PrimitiveType.Cylinder, new Vector3(.72f, .12f, .72f), new Vector3(0f, .12f, 0f), rubber);
                    Part(PrimitiveType.Cylinder, new Vector3(.42f, .125f, .42f), new Vector3(0f, .12f, 0f), rim);
                    break;
                case RoadObjectKind.Ladder: // an aluminum extension ladder off a work truck
                    Part(PrimitiveType.Cube, new Vector3(.05f, .07f, 3f), new Vector3(-.2f, .035f, 0f), aluminum);
                    Part(PrimitiveType.Cube, new Vector3(.05f, .07f, 3f), new Vector3(.2f, .035f, 0f), aluminum);
                    for (float z = -1.35f; z <= 1.36f; z += .3f) Part(PrimitiveType.Cube, new Vector3(.4f, .03f, .035f), new Vector3(0f, .04f, z), aluminum);
                    break;
                case RoadObjectKind.Mattress: Part(PrimitiveType.Cube, new Vector3(1.4f, .22f, 1.9f), new Vector3(0f, .11f, 0f), fabric); break;
                case RoadObjectKind.Plywood: Part(PrimitiveType.Cube, new Vector3(1.2f, .02f, 2.4f), new Vector3(0f, .01f, 0f), plywood); break;
                case RoadObjectKind.Box: Part(PrimitiveType.Cube, new Vector3(.5f, .45f, .6f), new Vector3(0f, .225f, 0f), cardboard); break;
                case RoadObjectKind.Crate: Part(PrimitiveType.Cube, new Vector3(1f, .8f, 1.1f), new Vector3(0f, .4f, 0f), crateWood); break;
                case RoadObjectKind.Tractor: // a mowing tractor with a side-arm flail deck and an amber beacon
                {
                    var green = Surface(Find("Universal Render Pipeline/Lit"), new Color(.12f, .35f, .12f), .45f);
                    Part(PrimitiveType.Cube, new Vector3(1.2f, .9f, 2.6f), new Vector3(0f, 1.1f, .2f), green);
                    Part(PrimitiveType.Cube, new Vector3(1.3f, 1.2f, 1.2f), new Vector3(0f, 2f, -.4f), green);
                    Part(PrimitiveType.Cube, new Vector3(1.1f, .9f, 1f), new Vector3(0f, 2.05f, -.4f), rim); // cab glass, gray
                    foreach (var x in new[] { -.9f, .9f }) { Part(PrimitiveType.Cylinder, new Vector3(1.5f, .25f, 1.5f), new Vector3(x, .75f, -.8f), rubber).transform.localEulerAngles = new Vector3(0f, 0f, 90f); Part(PrimitiveType.Cylinder, new Vector3(.9f, .2f, .9f), new Vector3(x, .45f, 1.2f), rubber).transform.localEulerAngles = new Vector3(0f, 0f, 90f); }
                    Part(PrimitiveType.Cube, new Vector3(2.2f, .35f, 1.2f), new Vector3(-1.9f, .3f, .3f), crateWood); // the mower deck reaching out to the side
                    Part(PrimitiveType.Cylinder, new Vector3(.2f, .12f, .2f), new Vector3(0f, 2.7f, -.4f), Glow(CarLamps.Amber * 2f));
                    break;
                }
                case RoadObjectKind.DisabledCar: // a car that broke down or ran off the road, waiting for the tow
                    Part(PrimitiveType.Cube, new Vector3(1.85f, .7f, 4.7f), new Vector3(0f, .6f, 0f), rim);
                    Part(PrimitiveType.Cube, new Vector3(1.6f, .55f, 2.3f), new Vector3(0f, 1.2f, -.3f), rubber);
                    Part(PrimitiveType.Cube, new Vector3(1.5f, .08f, 1.2f), new Vector3(0f, 1.3f, 1.9f), rim).transform.localEulerAngles = new Vector3(-50f, 0f, 0f); // hood up
                    break;
                case RoadObjectKind.Gator: // about 3 m nose to tail, low and dark
                    Part(PrimitiveType.Cube, new Vector3(.5f, .28f, 1.3f), new Vector3(0f, .17f, 0f), gatorSkin);
                    Part(PrimitiveType.Cube, new Vector3(.32f, .17f, .5f), new Vector3(0f, .13f, .88f), gatorSkin);
                    Part(PrimitiveType.Cube, new Vector3(.2f, .11f, .34f), new Vector3(0f, .1f, 1.28f), gatorSkin);
                    Part(PrimitiveType.Cube, new Vector3(.3f, .2f, .6f), new Vector3(0f, .12f, -.92f), gatorSkin);
                    Part(PrimitiveType.Cube, new Vector3(.16f, .12f, .65f), new Vector3(0f, .08f, -1.5f), gatorSkin);
                    foreach (var x in new[] { -.32f, .32f }) foreach (var z in new[] { -.45f, .45f })
                        Part(PrimitiveType.Cube, new Vector3(.14f, .1f, .22f), new Vector3(x, .05f, z), gatorSkin);
                    break;
            }
            return root;
        }
    
        // The nearest cars with their lights on throw real light ahead of them; the rest only show their lamps.
        void UpdateBeams(float playerS, bool night)
        {
            if (beams[0] == null)
                for (int i = 0; i < beams.Length; i++)
                {
                    var l = new GameObject("TrafficBeam").AddComponent<Light>();
                    l.type = LightType.Spot; l.spotAngle = 55f; l.innerSpotAngle = 25f; l.range = 45f; l.intensity = 0f;
                    l.color = new Color(1f, .97f, .92f); l.shadows = LightShadows.None; l.enabled = false;
                    l.transform.SetParent(root, false); beams[i] = l;
                }
            int n = 0;
            if (night)
            {
                var near = new List<TrafficCar>();
                foreach (var c in Sim.Cars) if (!c.NoLights && !c.Wrecked && c.View is View v && v.Root.activeSelf && Mathf.Abs(c.S - playerS) < 160f) near.Add(c);
                near.Sort((a, b) => Mathf.Abs(a.S - playerS).CompareTo(Mathf.Abs(b.S - playerS)));
                foreach (var c in near)
                {
                    if (n >= beams.Length) break;
                    var t = ((View)c.View).Root.transform;
                    var l = beams[n++]; l.enabled = true; l.intensity = 6f;
                    l.transform.position = t.position + t.forward * (c.Length * .5f + .2f) + Vector3.up * .75f;
                    l.transform.rotation = Quaternion.LookRotation(t.forward * 1f - t.up * .09f, Vector3.up); // low beams aim a little down
                }
            }
            for (int i = n; i < beams.Length; i++) if (beams[i] != null && beams[i].enabled) beams[i].enabled = false;
        }
    
        // Smoke rising from the nearest wrecked cars' engines (a few at a time: far wrecks don't need it).
        readonly ParticleSystem[] wreckSmoke = new ParticleSystem[4];
        void UpdateWreckSmoke(float playerS)
        {
            int n = 0;
            foreach (var c in Sim.Cars)
            {
                if (n >= wreckSmoke.Length) break;
                if (!c.Wrecked || c.Def.category == "motorcycle" || Mathf.Abs(c.S - playerS) > 220f || !(c.View is View v)) continue;
                if (wreckSmoke[n] == null) wreckSmoke[n] = player.MakeWreckSmoke(root);
                var ps = wreckSmoke[n++];
                var t = v.Root.transform;
                ps.transform.position = t.position + t.forward * (c.Length * .35f) + Vector3.up * 1.1f;
                if (!ps.isEmitting) ps.Play();
            }
            for (int i = n; i < wreckSmoke.Length; i++) if (wreckSmoke[i] != null && wreckSmoke[i].isEmitting) wreckSmoke[i].Stop();
        }
    }
}
