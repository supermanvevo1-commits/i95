using System;
using System.Linq;
using SurviveI95.Sim;
using SurviveI95.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SurviveI95.Game
{
    public partial class PlayerCar : MonoBehaviour
    {
        public string routeId = "florida_jupiter";
        public string handlingId = "sedan";
        public float startS = 300f;
        public Camera chaseCamera;
        public Material smokeMaterial;
        /// <summary>The HUD's dashboard font (Barlow Semi Condensed), set by the scene builder.</summary>
        public Font hudFontBold, hudFontMedium;
        public Hud Hud { get; private set; }
        /// <summary>Test view from in front of the car, for inspecting crash damage.</summary>
        public bool FrontView;
        /// <summary>Test view from high above, for inspecting the surroundings.</summary>
        public float TopView;
        public float cameraBack = 6.6f, cameraUp = 2.25f;
        /// <summary>The point the chase camera circles: about the roof of the car.</summary>
        const float PivotHeight = 1.45f;

        /// <summary>When set, replaces the keyboard. Used by automated play tests.</summary>
        public static Func<RoutePath, DriveSim, DriveInput> AutoDriver;
        public RoutePath Path { get; private set; }
        public DriveSim Sim { get; private set; }
        public bool Cockpit { get; private set; }

        // Driver's eye relative to the steering wheel center, so it stays right wherever the model sits.
        static readonly Vector3 EyeFromSteeringWheel = new Vector3(0, 0.28f, -0.56f);
        Vector3 cockpitEye = new Vector3(-0.38f, 1.17f, 0.04f);
        bool eyeMeasured;
        /// <summary>When set, drives the cockpit look direction (yaw, pitch). Used by automated tests.</summary>
        public Vector2? ScriptedLook;
        const float WheelRadius = 0.33f;
        static readonly Vector3 SteeringAxis = new Vector3(0, 0.38f, -0.925f);

        float prevS, prevLat, prevTheta, camYaw, roll, pitch, wheelSpin, lookYaw, lookPitch, lookIdle, rumbleShake;
        Transform model, steeringPivot, fl, fr, rl, rr, flSpin, frSpin, rlSpin, rrSpin;
        Light cabinLight;
        MirrorRig mirrors;
        Transform speedNeedle, tachNeedle;
        TextMesh speedText, gearText;
        float visualSteer, tachSmooth, mouseSettle, shifterTravel;
        Transform shifter;
        Vector3 shifterHome;
        int shownMph = -1;
        string shownGear = "";

        // ---- view: field of view, mirror glances, looking back
        const float DefaultFov = 58f;
        /// <summary>Cockpit vertical field of view in degrees. The chase camera runs a little narrower. [ and ] change it.</summary>
        public float BaseFov { get; private set; } = DefaultFov;
        /// <summary>0 looking ahead, 1 eyes fully on a mirror.</summary>
        public float Glance { get; private set; }
        /// <summary>Forces a mirror glance in tests: "L", "Rear" or "R".</summary>
        [NonSerialized] public string TestGlance;
        [NonSerialized] public bool TestLookBack, TestHorn;
        /// <summary>Whether rude gestures are in the game at all (main menu, or F6 while driving).</summary>
        public static bool Rude { get => PlayerPrefs.GetInt("rudeGestures", 1) == 1; set => PlayerPrefs.SetInt("rudeGestures", value ? 1 : 0); }
        /// <summary>What the driver's hands are saying: "finger" (Q, as long as it's held), "umbrella" (B: the Italian one, a hand in the crook of the arm and up comes the fist), or nothing.</summary>
        public string Saying { get; private set; } = "";
        /// <summary>Seconds since it began.</summary>
        public float SayingFor { get; private set; }
        [NonSerialized] public string TestSay = "";
        /// <summary>The gestures on the number row, in order from 1: what it is, how long one press lasts, and whether it goes with the rude ones.</summary>
        public static readonly (string name, float seconds, bool rude)[] Emotes = { ("wave", 1.6f, false), ("thumbsup", 1.4f, false), ("peace", 1.4f, false), ("mano", 1.8f, false), ("facepalm", 1.5f, false), ("kiss", 1.5f, false), ("cuckoo", 1.7f, true), ("loser", 1.5f, true) };
        float fingerUntil, emoteUntil; string emote = "";
        void UpdateSaying(Keyboard k)
        {
            if (k != null && k.f6Key.wasPressedThisFrame) { Rude = !Rude; Flash(Rude ? "Rude gestures on" : "Rude gestures off"); }
            // The number row: friendly ones 1 to 6, and two more that go with the rude switch. Held, they go on.
            if (k != null && !NumbersTaken) for (int i = 0; i < Emotes.Length; i++)
            {
                var key = k[Key.Digit1 + i]; if (key.wasPressedThisFrame) { emote = Emotes[i].name; emoteUntil = Time.time + Emotes[i].seconds; } else if (key.isPressed && emote == Emotes[i].name) emoteUntil = Mathf.Max(emoteUntil, Time.time + .1f);
            }
            if (Time.time > emoteUntil) emote = "";
            if (k != null && k.oKey.wasPressedThisFrame) { var who = Driver != null ? Driver.Who : null; string now = who != null && who.Clothes != null ? who.Clothes.Next() : ""; if (now != "") Flash(now); }
            if (k != null && k.f8Key.wasPressedThisFrame && !IsBike) { string b = DriverBody.TestBody; DriverBody.TestBody = b == "newdriver" ? "newdriver2" : b == "newdriver2" ? "" : "newdriver"; Flash(b == "newdriver" ? "Second new driver in the seat" : b == "newdriver2" ? "Back to your driver" : "New driver in the seat (O changes her outfit)"); } // until they have names and places on the driver page
            if (k != null && k.qKey.isPressed) fingerUntil = Mathf.Max(fingerUntil, Time.time + (k.qKey.wasPressedThisFrame ? .9f : .1f)); string want = Saying == "umbrella" && SayingFor < 1.35f && TestSay == "" ? "umbrella" : k != null && k.bKey.wasPressedThisFrame && !(Haul != null && Haul.On) ? "umbrella" : Time.time < fingerUntil ? "finger" : TestSay != "" ? TestSay : emote;
            if (IsBike || InMenu || !Rude && (want == "finger" || want == "umbrella" || System.Array.Exists(Emotes, e => e.rude && e.name == want))) want = ""; SayingFor = want == Saying ? SayingFor + Time.deltaTime : 0f; Saying = want;
        }
        /// <summary>True while the player is on the horn.</summary>
        public bool Honking { get; private set; }
        /// <summary>What the driver asked of the car on the last physics step (for sound).</summary>
        public DriveInput LastInput { get; private set; }
        /// <summary>Set by the trip when the tank runs dry.</summary>
        [NonSerialized] public bool OutOfGas;
        public Trip Trip { get; private set; }
        /// <summary>Truck jobs and the gas station (10.5d).</summary>
        public Haul Haul { get; private set; }
        public GasStop Shop { get; private set; }
        /// <summary>The person driving (7b.3): their hands, foot and needs come between the controls and the car.</summary>
        public DriverLife Life { get; private set; }
        /// <summary>The menu is up (7b.1): it has the keys and the camera, and a bot drives.</summary>
        [NonSerialized] public bool InMenu;
        TrafficManager trafficHere; PoliceView police;
        public TrafficManager Traffic => trafficHere != null ? trafficHere : trafficHere = GetComponent<TrafficManager>();
        /// <summary>A trooper is waiting for an answer: the d-pad picks one instead of signaling or setting the cruise (8.5).</summary>
        bool Answering { get { if (police == null) police = GetComponent<PoliceView>(); return police != null && police.Answering; } }
        /// <summary>The paint picked in the garage (7b.4), or null for the color the model came in.</summary>
        public Color? Paint { get; private set; }
        public void SetPaint(Color? c) { Paint = c; CarPaint.Apply(transform, c); }
        AudioSource horn;
        static readonly string[] MirrorParts = { "Mirror_L", "Mirror_Rear", "Mirror_R" };
        Renderer[] mirrorParts;
        float[] mirrorHalfWidth;
        int glanceMirror = 1;
        float glanceDown, glanceSwitch, fovSmooth = DefaultFov, glanceFov = 30f;
        Vector3 glanceDir = Vector3.forward;
        bool glancing, lookingBack;
        string flash; float flashUntil;

        // ---- keyboard steering
        float keyHeld; int keyDir;

        /// <summary>
        /// A key is all or nothing, so how long it's held stands in for how far the wheel is turned (see DriveSim.KeySteer):
        /// a tap nudges, a hold builds to the hardest turn the tires can make. Gamepad sticks skip this: they're already analog.
        /// </summary>
        public float KeyboardSteer(int dir, bool handbrake)
        {
            if (dir != keyDir) { keyDir = dir; keyHeld = 0f; }
            if (dir == 0) return 0f;
            keyHeld += Time.fixedDeltaTime;
            if (handbrake) return dir; // the handbrake is for throwing it around on purpose
            return dir * Sim.KeySteer(keyHeld);
        }

        // ---- signals, high beams
        /// <summary>The player's turn signal: -1 left, +1 right, 0 off (same as traffic). Z and X toggle it.</summary>
        public int Signal { get; private set; }
        public bool HighBeams { get; private set; }
        /// <summary>Headlights on (automatic at dusk).</summary>
        public bool LightsOn { get; private set; }
        DayNight dayNight; Light[] headBeams;

        // Two real light beams from the headlights: low beams light about 60 m of road, aimed a little down;
        // high beams reach about twice as far, level. Off in daylight.
        void UpdateHeadlightBeams()
        {
            bool on = LightsOn || (HighBeams && dayNight != null && dayNight.Night > .1f);
            if (headBeams == null)
            {
                if (!on) return;
                headBeams = new Light[2];
                for (int i = 0; i < 2; i++)
                {
                    var l = new GameObject(i == 0 ? "HeadlightL" : "HeadlightR").AddComponent<Light>();
                    l.transform.SetParent(transform, false);
                    l.transform.localPosition = new Vector3(i == 0 ? -headBeamAt.x : headBeamAt.x, headBeamAt.y, headBeamAt.z);
                    l.type = LightType.Spot; l.shadows = LightShadows.None; l.color = new Color(.95f, .97f, 1f); // no shadows: they cost about a sixth of the frame rate
                    headBeams[i] = l;
                }
            }
            foreach (var l in headBeams)
            {
                l.enabled = on;
                if (!on) continue;
                l.range = HighBeams ? 160f : 75f; l.spotAngle = HighBeams ? 40f : 62f; l.innerSpotAngle = HighBeams ? 14f : 28f;
                l.intensity = HighBeams ? 420f : 160f;
                l.transform.localRotation = Quaternion.Euler(HighBeams ? 0f : 1.1f, 0f, 0f); // low beams dip about 1 degree, reaching 50-60 m
            }
        }
        /// <summary>Hazard lights, toggled with G.</summary>
        public bool Hazards { get; private set; }
        /// <summary>True while the brake lights are on: the brake pedal is down (cruise's gentle braking counts, as in a real car).</summary>
        public bool BrakeLights { get; private set; }
        CarLamps lamps;
        public string LampState => lamps == null ? "no lamps" : lamps.State() + $" signal={Signal} hazards={Hazards} brake={BrakeLights} high={HighBeams}";
        [System.NonSerialized] public bool? TestBrakeLights;
        public void TestHazards(bool on) => Hazards = on;
        float signalSince, signalLat;

        // Keyboard: Z and X signal, H flashes the high beams, G hazards. Gamepad: d-pad left and right signal,
        // X (Square) flashes the high beams, B (Circle) hazards.
        void UpdateSignals(Keyboard k, Gamepad pad)
        {
            bool wheel = !PhoneHasButtons; if (!wheel) pad = null; // choosing on the phone borrows these (M7e)
            bool radio = pad != null && pad.leftShoulder.isPressed; // left bumper and the d-pad work the radio (M7d)
            bool left = (k != null && k.zKey.wasPressedThisFrame) || (pad != null && !radio && !Answering && pad.dpad.left.wasPressedThisFrame) || wheel && Wheel.Pressed(Wheel.SignalLeft);
            bool rightSig = (k != null && k.xKey.wasPressedThisFrame) || (pad != null && !radio && !Answering && pad.dpad.right.wasPressedThisFrame) || wheel && Wheel.Pressed(Wheel.SignalRight);
            if (left) SetSignal(Signal == -1 ? 0 : -1);
            if (rightSig) SetSignal(Signal == 1 ? 0 : 1);
            // Cancels itself once the lane change is done, or after a while, like a real stalk.
            if (Signal != 0 && (Mathf.Abs(Sim.Lateral - signalLat) > 3.2f || Time.time - signalSince > 12f)) Signal = 0;
            HighBeams = TestHighBeams || (k != null && k.hKey.isPressed) || (pad != null && pad.buttonWest.isPressed) || wheel && Wheel.Held(Wheel.HighBeams);
            if ((k != null && k.gKey.wasPressedThisFrame) || (pad != null && pad.buttonEast.wasPressedThisFrame) || wheel && Wheel.Pressed(Wheel.Hazards)) { Hazards = !Hazards; Flash(Hazards ? "Hazards on" : "Hazards off"); }
        }

        void SetSignal(int s) { Signal = s; signalSince = Time.time; signalLat = Sim.Lateral; }
        [NonSerialized] public bool TestHighBeams;
        public void TestSignal(int s) => SetSignal(s);

        // ---- cruise control on the mouse wheel
        const float CruiseStepMph = 5f;
        bool cruiseOn;
        float cruiseSet, cruiseI;
        public bool CruiseOn => cruiseOn;
        public float CruiseSetMph => cruiseSet * DriveSim.MetersPerSecondToMph;
        public bool LookingBack => lookingBack && !OwnNeck;
        /// <summary>A short confirmation on screen ("Cruise 70 mph"), or null.</summary>
        public string FlashText => flash != null && Time.unscaledTime < flashUntil ? flash : null;
        /// <summary>The gear the lever shows: P, R, N or D.</summary>
        public string GearLetter => string.IsNullOrEmpty(shownGear) ? Sim.Gear.ToString() : shownGear;
        /// <summary>The posted limit where the car is, in mph, or 0 off the highway.</summary>
        public float LimitMph => Sim.Current == null ? Path.LimitMph(Sim.S) : Sim.Current.StreetLimitMph(Sim.S);
        public string CruiseStatus => cruiseOn ? $"cruise {Mathf.RoundToInt(cruiseSet * DriveSim.MetersPerSecondToMph)} mph" : "cruise off";

        void Awake()
        {
            Time.fixedDeltaTime = 1f / 60f; Setup(); EnsureCabinLight(); mirrors = gameObject.AddComponent<MirrorRig>(); if (model != null) SurfaceKit.DressCar(model); lamps = new CarLamps(transform, model); Hud = gameObject.AddComponent<Hud>(); Hud.Init(this); Trip = gameObject.AddComponent<Trip>(); Haul = gameObject.AddComponent<Haul>(); Shop = gameObject.AddComponent<GasStop>(); gameObject.AddComponent<SiteView>(); AddDash(); AddRush(); Life = gameObject.AddComponent<DriverLife>(); Life.Init(this); AddPhone(); Driver = gameObject.AddComponent<DriverBody>(); Driver.Init(this); Passenger = gameObject.AddComponent<PassengerBody>(); Passenger.Init(this); Rider = gameObject.AddComponent<BikeBody>(); Rider.Init(this); gameObject.AddComponent<Screams>().Init(this); SetupDamageVisuals(); Sim.Reset(Path, startS); StorePrevious();
            BaseFov = Mathf.Clamp(PlayerPrefs.GetFloat("fov", DefaultFov), 40f, 80f); fovSmooth = BaseFov; RoadShake = PlayerPrefs.GetInt("roadShake", 1) == 1;
            FindMirrors();
            UpdateBike();
            UpdateCarBody();
        }

        void FindMirrors()
        {
            mirrorParts = new Renderer[MirrorParts.Length]; mirrorHalfWidth = new float[MirrorParts.Length];
            for (int i = 0; i < MirrorParts.Length; i++)
            {
                var t = transform.Find("Model/" + MirrorParts[i]);
                if (t == null) continue;
                mirrorParts[i] = t.GetComponent<Renderer>();
                var mf = t.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) { mirrorHalfWidth[i] = .12f; continue; }
                var e = Vector3.Scale(mf.sharedMesh.bounds.extents, t.lossyScale);
                mirrorHalfWidth[i] = Mathf.Max(Mathf.Abs(e.x), Mathf.Abs(e.y), Mathf.Abs(e.z));
            }
        }

        public void SetBaseFov(float fov)
        {
            BaseFov = Mathf.Clamp(Mathf.Round(fov), 40f, 80f);
            PlayerPrefs.SetFloat("fov", BaseFov);
            Flash($"Field of view {BaseFov:F0}°");
        }

        public void Flash(string text, float seconds = 1.6f) { flash = text; flashUntil = Time.unscaledTime + seconds; }

        // ---------------------------------------------------------------- cruise control

        /// <summary>Wheel up raises the set speed, wheel down lowers it. The first notch sets it from the current speed.</summary>
        public void ScrollCruise(int notches)
        {
            if (notches == 0) return;
            float step = CruiseStepMph / DriveSim.MetersPerSecondToMph;
            if (!cruiseOn)
            {
                cruiseOn = true; cruiseI = .3f;
                cruiseSet = Mathf.Round(Mathf.Max(0f, Sim.Speed) / step) * step;
            }
            cruiseSet = Mathf.Min(cruiseSet + notches * step, Sim.TopSpeed);
            if (cruiseSet < 9.9f / DriveSim.MetersPerSecondToMph) { CruiseOff(); return; }
            Flash("Cruise " + Mathf.RoundToInt(cruiseSet * DriveSim.MetersPerSecondToMph) + " mph");
        }

        void CruiseOff() { if (cruiseOn) Flash("Cruise off"); cruiseOn = false; }

        /// <summary>Works the pedals while cruise is on. Braking cancels it; the gas pedal overrides it while held.</summary>
        public DriveInput ApplyCruise(DriveInput input)
        {
            if (!cruiseOn) return input;
            if (input.Brake > .05f || input.Handbrake || Sim.Disabled) { CruiseOff(); return input; }
            if (input.Throttle > .05f) { cruiseI = Mathf.Max(cruiseI, .3f); return input; }
            float err = cruiseSet - Sim.Speed, dt = Time.fixedDeltaTime;
            cruiseI = Mathf.Clamp(cruiseI + .06f * err * dt, 0f, .9f);
            input.Throttle = Mathf.Clamp01(.35f * err + cruiseI);
            // A gentle brake when well over, so wheel-down slows the car without making anyone behind think it's a brake-check.
            if (err < -1.3f) { input.Throttle = 0f; input.Brake = Mathf.Min(.18f, (-err - 1.3f) * .1f); }
            return input;
        }

        void UpdateControls(Keyboard k, Gamepad pad)
        {
            var mouse = Mouse.current;
            if (k != null)
            {
                if (k.leftBracketKey.wasPressedThisFrame || k.minusKey.wasPressedThisFrame) SetBaseFov(BaseFov - 2f);
                if (k.rightBracketKey.wasPressedThisFrame || k.equalsKey.wasPressedThisFrame) SetBaseFov(BaseFov + 2f);
            }
            if (mouse != null)
            {
                // Windows reports 120 per notch; newer input settings report 1.
                float y = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(y) > .01f) { int notches = (int)Mathf.Sign(y) * Mathf.Max(1, Mathf.RoundToInt(Mathf.Abs(y) >= 10f ? Mathf.Abs(y) / 120f : Mathf.Abs(y))); if (!ScrollKnob(notches)) ScrollCruise(notches); }
                if (mouse.middleButton.wasPressedThisFrame)
                {
                    if (cruiseOn) CruiseOff();
                    else if (cruiseSet > 4f) { cruiseOn = true; cruiseI = .3f; Flash("Cruise resumed " + Mathf.RoundToInt(cruiseSet * DriveSim.MetersPerSecondToMph) + " mph"); }
                }
            }
            if (pad != null && !Answering && !PhoneHasButtons && !pad.leftShoulder.isPressed)
            {
                if (pad.dpad.up.wasPressedThisFrame) ScrollCruise(1);
                if (pad.dpad.down.wasPressedThisFrame) ScrollCruise(-1);
            }

            bool right = mouse != null && mouse.rightButton.isPressed;
            bool wantGlance = Cockpit && (TestGlance != null || right || (pad != null && pad.leftShoulder.isPressed && !(Radio != null && Radio.PadUsed)));
            if (wantGlance && !glancing)
            {
                // Eyes go to the mirror nearest where the driver is already looking.
                glanceMirror = TestGlance == "L" ? 0 : TestGlance == "R" ? 2 : TestGlance == "Rear" ? 1 : lookYaw < -18f ? 0 : lookYaw > 18f ? 2 : 1;
                glanceSwitch = 0f;
            }
            if (wantGlance && mirrorParts != null && mirrorParts[glanceMirror] == null) glanceMirror = lookYaw > 0f || TestGlance == "R" ? 2 : 0; // a truck has no mirror in the middle: the side you look
            glancing = wantGlance && mirrorParts != null && mirrorParts[glanceMirror] != null;
            lookingBack = TestLookBack || (k != null && k.cKey.isPressed) || (pad != null && pad.rightStickButton.isPressed) || Wheel.Held(Wheel.LookBack) || (!Cockpit && right);
            UpdateRushLooks(k, glanceDown);
            UpdateSignals(k, pad);
            UpdateSaying(k); Honking = TestHorn || (k != null && k.eKey.isPressed) || (pad != null && pad.leftStickButton.isPressed) || Wheel.Held(Wheel.Horn) || (Life != null && Life.Horn);
            if (Honking && horn == null)
            {
                horn = gameObject.AddComponent<AudioSource>();
                // A recorded horn held as long as the key is down; the made-up two-tone one only if the recordings are missing.
                horn.clip = rigBody != null ? TrafficManager.MakeHorn(1f, 233f, 294f, loop: true) : Resources.Load<AudioClip>("Sound/horn_hold") ?? TrafficManager.MakeHorn(1f, 415f, 518f, loop: true); horn.pitch = rigBody != null ? 1f : 1.1f;
                horn.loop = true; horn.spatialBlend = 0f; horn.volume = .38f; horn.playOnAwake = false;
            }
            if (horn != null && Honking != horn.isPlaying) { if (Honking) horn.Play(); else horn.Stop(); }
            Glance = Mathf.MoveTowards(Glance, glancing && !lookingBack ? 1f : 0f, Time.deltaTime / Mathf.Lerp(.4f, .22f, Rush.Feel.Build)); // quicker eyes on a Cannonball run (M10)
        }

        /// <summary>The player's cars, for F5 to step through until there is a garage.</summary>
        public static readonly string[] CarIds = { "sedan", "sport_sedan", "muscle", "pickup", "semi", "motorcycle_sport", "motorcycle_cruiser" };

        /// <summary>Swaps to another car's handling, engine and body motion on the move, and its own body with its interior
        /// (7.4b, PlayerCar.Body.cs); a rig gets its own: the tractor and its trailer (7.4).</summary>
        public void UseCar(string id) => UseCar(CarHandling.Load(id));

        /// <summary>The same with a sheet of its own: a truck with this load on it (10.5d).</summary>
        public void UseCar(CarHandling c, bool quiet = false)
        {
            string id = c.id;
            handlingId = id; Sim.ChangeCar(c); Sim.LiquidShare = 0f;
            Sim.Rig?.Reset(); // the trailer starts straight behind
            if (horn != null) { Destroy(horn); horn = null; } // a truck has an air horn
            UpdateRig();
            UpdateBike();
            UpdateCarBody();
            CarPaint.Apply(transform, Paint);
            if (!InMenu && !quiet) Flash($"{c.name ?? id}  (F5: next car)", 2.5f);
        }

        // ---- a rig (7.4): the tractor and its trailer, two pieces bending at the hitch
        Transform rigBody, rigTrailer; GameObject rigBrake; string rigFor = "";
        // The rig's own model (7.4b): the steering wheel, gauge needles and wheels the game moves.
        Transform rigSteering; Quaternion rigSteeringBase; readonly System.Collections.Generic.List<(Transform pivot, string gauge)> rigNeedles = new System.Collections.Generic.List<(Transform, string)>();
        readonly System.Collections.Generic.List<(Transform t, Quaternion rest)> rigWheels = new System.Collections.Generic.List<(Transform, Quaternion)>();
        float carCameraBack, carCameraUp, pivotHeight = PivotHeight, rigRoll, rigRollSide; bool cameraSaved, rollWarned, rolledShown, jackShown;
        public bool IsRig => rigBody != null;

        void UpdateRig()
        {
            string want = Sim.Rig != null ? Sim.Car.id : "";
            if (want == rigFor) return;
            rigFor = want;
            if (rigBody != null) { Destroy(rigBody.gameObject); rigBody = null; rigTrailer = null; rigBrake = null; }
            if (!cameraSaved) { carCameraBack = cameraBack; carCameraUp = cameraUp; cameraSaved = true; }
            bool rig = want != "";
            if (model) model.gameObject.SetActive(!rig);
            foreach (var w in new[] { fl, fr, rl, rr }) if (w) w.gameObject.SetActive(!rig);
            rigRoll = 0f; rollWarned = rolledShown = jackShown = false;
            if (!rig)
            {
                cameraBack = carCameraBack; cameraUp = carCameraUp; pivotHeight = PivotHeight;
                eyeMeasured = false; MeasureEye();
                return;
            }
            var def = SurviveI95.Data.GameData.LoadVehicles().vehicles.Find(v => v.id == want);
            float hb = Sim.HitchBehind;
            var (tow, trailer, brake) = TrafficModels.PlayerRig(def, hb);
            rigSteering = null; rigNeedles.Clear(); rigWheels.Clear();
            var towModel = Resources.Load<GameObject>("Rigs/" + want + "_tractor"); var trailerModel = Resources.Load<GameObject>("Rigs/" + want + "_trailer");
            // A tanker's own tractor (10.5d) is the same one; its tank is the shape traffic's tankers have.
            if (towModel == null && want.StartsWith("tanker")) towModel = Resources.Load<GameObject>("Rigs/semi_tractor");
            if (towModel != null && (trailerModel != null || want.StartsWith("tanker")))
            {
                BuildRigModel(towModel, trailerModel, brake, hb, want, trailer);
                return;
            }
            var mats = TrafficModels.Materials(new Color(.42f, .05f, .05f)); // a dark red tractor
            rigBody = new GameObject("RigBody").transform; rigBody.SetParent(transform, false);
            rigBody.gameObject.AddComponent<MeshFilter>().sharedMesh = tow;
            rigBody.gameObject.AddComponent<MeshRenderer>().sharedMaterials = mats;
            rigTrailer = new GameObject("RigTrailer").transform; rigTrailer.SetParent(rigBody, false); rigTrailer.localPosition = new Vector3(0f, 0f, -hb);
            rigTrailer.gameObject.AddComponent<MeshFilter>().sharedMesh = trailer;
            rigTrailer.gameObject.AddComponent<MeshRenderer>().sharedMaterials = mats;
            rigBrake = new GameObject("RigBrake"); rigBrake.transform.SetParent(rigTrailer, false);
            rigBrake.AddComponent<MeshFilter>().sharedMesh = brake;
            var lampMat = new Material(Shader.Find("Universal Render Pipeline/Unlit")); lampMat.SetColor("_BaseColor", CarLamps.Red);
            var lr = rigBrake.AddComponent<MeshRenderer>(); lr.sharedMaterial = lampMat; lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // The view from behind a truck: farther back and higher, circling a point about the cab roof. The driver sits about
            // 2.5 m up, on the left, a little behind the front bumper.
            var shape = TrafficModels.RigShapeOf(want);
            cameraBack = 30f; cameraUp = 9.5f; pivotHeight = 4f;
            cockpitEye = new Vector3(-.55f, 2.45f, (shape != null ? shape.HitchD : 6.5f) - 1.7f - hb); eyeMeasured = true;
        }

        /// <summary>
        /// The rig from its own model (7.4b, Tools/blender/build_semi.py): the tractor with its cab interior about the
        /// hitch, the trailer about its kingpin. Finds the parts the game moves: the steering wheel, the gauges (needles
        /// added here), the wheels, the mirror glass (live pictures), and where the driver's eyes are.
        /// </summary>
        void BuildRigModel(GameObject towModel, GameObject trailerModel, Mesh brake, float hb, string id, Mesh plainTrailer = null)
        {
            rigBody = new GameObject("RigBody").transform; rigBody.SetParent(transform, false);
            var tow = Instantiate(towModel, rigBody); tow.name = "Tractor";
            tow.transform.localPosition = new Vector3(0f, 0f, -hb); tow.transform.localRotation = Quaternion.identity;
            rigTrailer = new GameObject("RigTrailer").transform; rigTrailer.SetParent(rigBody, false); rigTrailer.localPosition = new Vector3(0f, 0f, -hb);
            var tr = trailerModel != null ? Instantiate(trailerModel, rigTrailer) : new GameObject("Trailer"); tr.name = "Trailer"; if (trailerModel == null) tr.transform.SetParent(rigTrailer, false);
            if (trailerModel == null) { tr.AddComponent<MeshFilter>().sharedMesh = plainTrailer; tr.AddComponent<MeshRenderer>().sharedMaterials = TrafficModels.Materials(new Color(.8f, .81f, .82f)); }
            tr.transform.localPosition = Vector3.zero; tr.transform.localRotation = Quaternion.identity;
            var needleMat = new Material(Shader.Find("Universal Render Pipeline/Unlit")); needleMat.SetColor("_BaseColor", new Color(1f, .35f, .05f));
            Renderer mirrorL = null, mirrorR = null;
            foreach (var t in tow.GetComponentsInChildren<Transform>(true).Concat(tr.GetComponentsInChildren<Transform>(true)))
            {
                if (t.name == "SteeringWheel") { rigSteering = t; rigSteeringBase = t.localRotation; }
                else if (t.name.StartsWith("Gauge_") && t.GetComponent<MeshFilter>() != null) rigNeedles.Add((Needle(t, needleMat), t.name.Substring(6)));
                else if (t.name.StartsWith("Wheel_")) rigWheels.Add((t, t.localRotation));
                else if (t.name == "Mirror_L") mirrorL = t.GetComponent<Renderer>();
                else if (t.name == "Mirror_R") mirrorR = t.GetComponent<Renderer>();
                else if (t.name == "DriverEye") { cockpitEye = transform.InverseTransformPoint(t.position); eyeMeasured = true; }
            }
            // West-coast mirrors look back along the trailer's sides; a glance goes to the one on the side you look.
            if (mirrors != null)
            {
                if (mirrorL != null) mirrors.AddMirror(mirrorL, rigBody, 384, 768, 4f, 30f);
                if (mirrorR != null) mirrors.AddMirror(mirrorR, rigBody, 384, 768, -4f, 30f);
            }
            rigDoor = CarDoor.Cut(this, tow.transform, "semi");
            mirrorParts = new[] { mirrorL, null, mirrorR }; mirrorHalfWidth = new[] { .14f, .12f, .14f };
            rigBrake = new GameObject("RigBrake"); rigBrake.transform.SetParent(rigTrailer, false);
            rigBrake.AddComponent<MeshFilter>().sharedMesh = brake;
            var lampMat = new Material(Shader.Find("Universal Render Pipeline/Unlit")); lampMat.SetColor("_BaseColor", CarLamps.Red);
            var lr = rigBrake.AddComponent<MeshRenderer>(); lr.sharedMaterial = lampMat; lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            cameraBack = 30f; cameraUp = 9.5f; pivotHeight = 4f;
        }

        /// <summary>A needle on a gauge face: it turns about the face's normal (the gauge's local up), from 12 o'clock.</summary>
        static Transform Needle(Transform gauge, Material mat)
        {
            var mf = gauge.GetComponent<MeshFilter>(); float r = mf.sharedMesh.bounds.extents.x;
            var pivot = new GameObject("Needle").transform; pivot.SetParent(gauge, false); pivot.localPosition = new Vector3(0f, .01f, 0f);
            var bar = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(bar.GetComponent<Collider>());
            bar.transform.SetParent(pivot, false); bar.transform.localScale = new Vector3(r * .07f, .003f, r * .85f); bar.transform.localPosition = new Vector3(0f, 0f, r * .35f);
            var rend = bar.GetComponent<MeshRenderer>(); rend.sharedMaterial = mat; rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return pivot;
        }

        /// <summary>The rig's body each frame: the trailer's angle on the hitch, the lean, the brake lamps, and over on its side after a rollover.</summary>
        void RigVisuals()
        {
            if (rigBody == null) return;
            rigTrailer.localRotation = Quaternion.Euler(0f, Sim.Rig.Angle * Mathf.Rad2Deg, 0f);
            // A truck's big wheel turns about two and a half turns lock to lock (7.4b).
            if (rigSteering != null) rigSteering.localRotation = rigSteeringBase * Quaternion.AngleAxis(visualSteer * 300f, Vector3.up);
            foreach (var (pivot, gauge) in rigNeedles)
            {
                float v = gauge == "Speed" ? Mathf.Abs(Sim.Speed) * DriveSim.MetersPerSecondToMph / 80f
                        : gauge == "Tach" ? (GetComponent<GameAudio>() is GameAudio au ? au.Rpm / 2500f : .3f)
                        : gauge.StartsWith("Air") ? (120f - 18f * Sim.BrakeApplied) / 150f
                        : gauge == "Fuel" ? (Trip != null ? Trip.FuelFraction : .7f) : .5f;
                pivot.localRotation = Quaternion.AngleAxis(-135f + 270f * Mathf.Clamp01(v), Vector3.up);
            }
            foreach (var (w, rest) in rigWheels) w.localRotation = rest * Quaternion.Euler(wheelSpin, 0f, 0f);
            rigBrake.SetActive(BrakeLights);
            var lean = Quaternion.Euler(pitch - Sim.RoadPitch * RoadBody, 0, roll - Sim.RoadRoll * RoadBody);
            var pos = Vector3.up * (heave + Sim.RoadHeave * RoadBody);
            if (Sim.RolledOver)
            {
                // Over onto its side, about the wheels on the outside of the turn, in about a second.
                if (rigRoll == 0f) rigRollSide = Sim.LateralAccel >= 0f ? -1f : 1f;
                rigRoll = Mathf.MoveTowards(rigRoll, 1f, Time.deltaTime / 1.1f);
                float angle = 86f * rigRoll * rigRoll, w = Sim.Car.bodyWidth > 0f ? Sim.Car.bodyWidth / 2f : 1.3f;
                var pivot = new Vector3(rigRollSide * w, 0f, 0f);
                var tip = Quaternion.AngleAxis(-rigRollSide * angle, Vector3.forward);
                lean = tip; pos = pivot + tip * -pivot;
            }
            rigBody.localRotation = lean; rigBody.localPosition = pos;
        }

        /// <summary>Plain words for what a rig is doing: wheels lifting, over on its side, jackknifed.</summary>
        void RigNotices()
        {
            if (rigBody == null) return;
            if (Sim.RollRisk > .9f && !rollWarned && !Sim.RolledOver) { rollWarned = true; Flash("The trailer's inside wheels are lifting! Ease off the turn.", 3f); }
            if (Sim.RollRisk < .6f) rollWarned = false;
            if (Sim.RolledOver && !rolledShown) { rolledShown = true; Flash("The rig rolled over.", 5f); }
            if (Sim.Jackknifed && !jackShown) { jackShown = true; Flash("Jackknifed: the trailer swung around on the cab.", 5f); }
        }

        void NextCar() => UseCar(CarIds[(Array.IndexOf(CarIds, handlingId) + 1) % CarIds.Length]);

        void Setup()
        {
            Path ??= RoutePath.Load(routeId);
            Sim ??= new DriveSim(CarHandling.Load(handlingId));
            if (model == null) model = transform.Find("Model");
            if (Sim.Rig != null && rigFor == "" && Application.isPlaying) UpdateRig();
            if (steeringPivot == null) steeringPivot = transform.Find("Model/SteeringPivot");
            if (fl == null)
            {
                fl = transform.Find("Wheel_FL"); fr = transform.Find("Wheel_FR");
                rl = transform.Find("Wheel_RL"); rr = transform.Find("Wheel_RR");
                flSpin = fl ? fl.Find("Spin") : null; frSpin = fr ? fr.Find("Spin") : null;
                rlSpin = rl ? rl.Find("Spin") : null; rrSpin = rr ? rr.Find("Spin") : null;
            }
            MeasureEye();
            if (shifter == null) { shifter = transform.Find("Model/Shifter"); if (shifter) shifterHome = shifter.localPosition; }
            if (speedNeedle == null)
            {
                speedNeedle = transform.Find("Model/Gauges/SpeedNeedle"); tachNeedle = transform.Find("Model/Gauges/TachNeedle");
                var a = transform.Find("Model/Gauges/SpeedText"); var b = transform.Find("Model/Gauges/GearText");
                speedText = a ? a.GetComponent<TextMesh>() : null; gearText = b ? b.GetComponent<TextMesh>() : null;
            }
        }

        void MeasureEye()
        {
            if (eyeMeasured) return;
            MeshRenderer rim = null;
            foreach (var r in GetComponentsInChildren<MeshRenderer>(true))
                if (r.name.Contains("steering_wheel") && (rim == null || r.bounds.size.sqrMagnitude > rim.bounds.size.sqrMagnitude)) rim = r;
            if (rim == null) return;
            cockpitEye = transform.InverseTransformPoint(rim.bounds.center) + EyeFromSteeringWheel;
            eyeMeasured = true;
        }

        void StorePrevious() { prevS = Sim.S; prevLat = Sim.Lateral; prevTheta = Sim.Theta; prevLean = Sim.Lean * Mathf.Rad2Deg; }

        public void Place(float s)
        {
            Setup();
            Sim.Reset(Path, s);
            StorePrevious();
            Pose(s, Sim.Lateral, 0);
            SnapCamera();
        }

        /// <summary>Sets the car down on a lot (10.5d).</summary>
        public void PlaceOnLot(RouteSite site, LotBay bay)
        {
            Setup(); Sim.PlaceOnLot(Path, site, bay); StorePrevious(); Pose(Sim.S, Sim.Lateral, Sim.Theta); SnapCamera();
        }

        void FixedUpdate()
        {
            FollowGround(); // the thrown rider's floor (7.5)
            var input = AutoDriver != null ? AutoDriver(Path, Sim) : InMenu ? new DriveInput() : ReadKeyboard();
            if (Life != null) input = Life.Drive(input, AutoDriver != null);
            if (AutoDriver == null) input = Distracted(input);
            StorePrevious();
            int roads = Sim.RoadSwitches;
            BrakeLights = TestBrakeLights ?? (input.Brake > .02f && Sim.Speed > -.3f);
            if (Held || OnFoot) input = new DriveInput { Handbrake = true }; // choosing a load, or paying inside (10.5d)
            if (OutOfGas || Trouble != null && (Trouble.EngineDead || Trouble.Busy)) input.Throttle = 0f; if (Trouble != null && Trouble.Busy) input = new DriveInput { Handbrake = true }; // the engine has quit; the car coasts
            LastInput = input;
            Sim.Step(Path, input, Time.fixedDeltaTime);
            if (Mathf.Abs(Sim.S - prevS) > 20f || roads != Sim.RoadSwitches) StorePrevious(); // respawned or changed road
        }

        /// <summary>The player is out of the car, on foot at a gas station (10.8).</summary>
        public bool OnFoot => Shop != null && Shop.Me != null;
        // The mouse belongs to the game again after a click, as in the car.
        void FootKeys(Keyboard k)
        {
            if (k != null && k.escapeKey.wasPressedThisFrame) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; } var m = Mouse.current;
            if (m != null && m.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
        }

        /// <summary>Something on screen has the truck stopped (the load board).</summary>
        [NonSerialized] public bool Held;
        float brakeHeld;

        DriveInput ReadKeyboard()
        {
            var input = new DriveInput();
            var k = Keyboard.current;
            if (k != null)
            {
                input.Throttle = k.wKey.isPressed || k.upArrowKey.isPressed ? 1f : 0f;
                input.Brake = k.sKey.isPressed || k.downArrowKey.isPressed ? 1f : 0f;
                // A key is all or nothing, and a loaded truck braked to the floor throws its load: the key squeezes the pedal,
                // about half in the first moment and all the way if it's held (10.5d). Backing up it's full at once.
                brakeHeld = input.Brake > 0f ? brakeHeld + Time.fixedDeltaTime : 0f;
                if (Sim.Rig != null && Sim.Speed > .3f) input.Brake *= Mathf.Lerp(.4f, 1f, (brakeHeld - .8f) / 1f);
                int dir = ((k.dKey.isPressed || k.rightArrowKey.isPressed) ? 1 : 0) - ((k.aKey.isPressed || k.leftArrowKey.isPressed) ? 1 : 0);
                input.Handbrake = k.spaceKey.isPressed;
                input.Steer = KeyboardSteer(Phone != null && Phone.Steering ? 0 : dir, input.Handbrake);
            }
            // Mouse side buttons: front floors it (cruise picks up again on release), back brakes.
            var m = Mouse.current;
            if (m != null && m.forwardButton.isPressed) input.Throttle = 1f;
            if (m != null && m.backButton.isPressed) { input.Brake = 1f; input.Throttle = 0f; }
            var pad = Gamepad.current;
            if (pad != null)
            {
                float stick = pad.leftStick.x.ReadValue();
                if (Mathf.Abs(stick) > 0.08f) input.Steer = stick * Mathf.Abs(stick);
                input.Throttle = Mathf.Max(input.Throttle, pad.rightTrigger.ReadValue());
                input.Brake = Mathf.Max(input.Brake, pad.leftTrigger.ReadValue());
                input.Handbrake |= pad.buttonSouth.isPressed || pad.rightShoulder.isPressed; // A, or RB as in GTA
            }
            // A steering wheel and pedals (Wheel.cs), once set up with F4. Keys and the stick still work alongside it.
            if (Wheel.Ready && Wheel.Step < 0)
            {
                bool stickUsed = pad != null && Mathf.Abs(pad.leftStick.x.ReadValue()) > 0.08f;
                if (keyDir == 0 && !stickUsed) input.Steer = Wheel.Steer;
                input.Throttle = Mathf.Max(input.Throttle, Wheel.Gas);
                input.Brake = Mathf.Max(input.Brake, Wheel.Brake);
                input.Handbrake |= Wheel.Held(Wheel.Handbrake);
            }
            return ApplyCruise(input);
        }

        void Update()
        {
            var k = Keyboard.current;
            var pad = Gamepad.current;
            Wheel.Update(this);
            RigNotices(); UpdateEyes();
            if (!InMenu && !OnFoot) PlayerKeys(k, pad); else if (OnFoot) FootKeys(k);
            float t = Mathf.Clamp01((Time.time - Time.fixedTime) / Time.fixedDeltaTime);
            Pose(Mathf.Lerp(prevS, Sim.S, t), Mathf.Lerp(prevLat, Sim.Lateral, t), Mathf.Lerp(prevTheta, Sim.Theta, t));

            UpdateBody();
            // Real rotation is too fast for a display and strobes on the spokes, so cap the step per frame.
            // smoothDeltaTime removes the frame-to-frame jitter that showed up as a slight stutter.
            float spinStep = Sim.Speed / wheelRadius * Mathf.Rad2Deg * Time.smoothDeltaTime;
            wheelSpin = Mathf.Repeat(wheelSpin + Mathf.Clamp(spinStep, -11f, 11f), 360f);
            visualSteer = Mathf.Lerp(visualSteer, Sim.Steer, 1f - Mathf.Exp(-Time.deltaTime * 32f));
            rumbleShake = Mathf.Lerp(rumbleShake, Sim.OnRumble && Mathf.Abs(Sim.Speed) > 5f ? 1f : 0f, 1f - Mathf.Exp(-Time.deltaTime * 18f));
            ApplyVisuals(visualSteer);
            BikeVisuals(t); UpdateBelt(k);
            UpdateGauges();
            UpdateDamageVisuals();
            if (dayNight == null) dayNight = FindAnyObjectByType<DayNight>();
            // Automatic headlights, as on modern cars: on when the street lamps come on.
            LightsOn = dayNight != null && dayNight.LampsOn > .5f;
            lamps?.Update(Signal, Hazards, BrakeLights, HighBeams, LightsOn);
            UpdateHeadlightBeams();
            // The cabin light fills shadow in daylight; at night the cabin is dark but for the gauges.
            if (cabinLight != null) { cabinLight.intensity = dayNight != null ? Mathf.Lerp(.42f, .03f, dayNight.Night) : .42f; cabinLight.transform.localPosition = cockpitEye + new Vector3(.30f, -.20f, .24f); } // by the driver in any car: nearer the dashboard it burns a white spot on the trim
            if (Sim.BrokenCount != shownBroken) { shownBroken = Sim.BrokenCount; KnockDownSign(); }
        }

        /// <summary>The player's keys that aren't steering or pedals. The menu holds them while it's up.</summary>
        void PlayerKeys(Keyboard k, Gamepad pad)
        {
            if (k != null && k.rKey.wasPressedThisFrame) { if (Haul == null || !Haul.Recover()) Sim.Recover(Path); StorePrevious(); }
            // GTA-style layout: V changes the camera, C looks back, E is the horn.
            if ((k != null && k.vKey.wasPressedThisFrame) || (pad != null && pad.buttonNorth.wasPressedThisFrame) || Wheel.Pressed(Wheel.Camera)) SetCockpit(!Cockpit);
            if (k != null && k.escapeKey.wasPressedThisFrame) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; } // and GameMenu pauses (7b.5)
            if (k != null && k.f5Key.wasPressedThisFrame && !Haul.On && !Rushing) NextCar();
            if (k != null && k.f3Key.wasPressedThisFrame) { RoadShake = !RoadShake; PlayerPrefs.SetInt("roadShake", RoadShake ? 1 : 0); Flash(RoadShake ? "Road feel on" : "Road feel off"); }
            // A click in the game takes the mouse back, as games do after Escape.
            var mClick = Mouse.current;
            if (mClick != null && mClick.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; mouseSettle = 0.3f; }
            UpdateControls(k, pad);
            if (Cockpit) UpdateLook(pad); else UpdateOrbit(pad);
        }

        // Staggered gate: the lever steps sideways between detents as it travels P, R, N, D.
        static readonly Vector2[] Gate =
        {
            new Vector2(0f, 0f), new Vector2(-0.015f, -0.012f), new Vector2(-0.015f, -0.042f),
            new Vector2(0f, -0.054f), new Vector2(0f, -0.078f), new Vector2(-0.015f, -0.09f), new Vector2(-0.015f, -0.112f)
        };
        static readonly int[] DetentNode = { 0, 2, 4, 6 };
        static readonly string[] DetentName = { "P", "R", "N", "D" };
        /// <summary>Overrides where the lever is sent. Used by live tests to inspect each position.</summary>
        public char? LeverOverride;
        float leverPause; char leverWas;

        static float NodeDistance(int node)
        {
            float d = 0;
            for (int i = 1; i <= node; i++) d += (Gate[i] - Gate[i - 1]).magnitude;
            return d;
        }

        string UpdateShifter()
        {
            char want = LeverOverride ?? Sim.Gear;
            float target = NodeDistance(DetentNode[Mathf.Max(0, Array.IndexOf(DetentName, want.ToString()))]);
            if (want != leverWas) { leverWas = want; if (Mathf.Abs(target - shifterTravel) > .001f) leverPause = .30f; } // the hand gets there first
            leverPause -= Time.deltaTime; LeverMoving = Mathf.Abs(target - shifterTravel) > .001f;
            if (leverPause <= 0f)
            {
                float next = Mathf.MoveTowards(shifterTravel, target, 0.3f * Time.deltaTime);
                // The lever briefly seats in each gear it passes through.
                foreach (int node in DetentNode)
                {
                    float d = NodeDistance(node);
                    if (d != target && ((shifterTravel < d && next >= d) || (shifterTravel > d && next <= d))) { next = d; leverPause = 0.07f; break; }
                }
                shifterTravel = next;
            }
            Vector2 pos = Gate[Gate.Length - 1]; float walked = 0;
            for (int i = 1; i < Gate.Length; i++)
            {
                float len = (Gate[i] - Gate[i - 1]).magnitude;
                if (shifterTravel <= walked + len) { pos = Vector2.Lerp(Gate[i - 1], Gate[i], (shifterTravel - walked) / len); break; }
                walked += len;
            }
            if (shifter) shifter.localPosition = shifterHome + new Vector3(pos.x, 0, pos.y);
            int best = 0;
            for (int i = 1; i < DetentNode.Length; i++) if (Mathf.Abs(NodeDistance(DetentNode[i]) - shifterTravel) < Mathf.Abs(NodeDistance(DetentNode[best]) - shifterTravel)) best = i;
            if (Lever != null) { Lever.Fit(); float g = 0f; for (int i = 0; i < 3; i++) g += Mathf.InverseLerp(NodeDistance(DetentNode[i]), NodeDistance(DetentNode[i + 1]), shifterTravel); Lever.Move(g, DetentName[best][0]); }
            return DetentName[best];
        }

        int shownBroken, shownImpacts, shownRepairs;
        float shake, appliedCrush;
        ParticleSystem smoke, burst;
        readonly System.Collections.Generic.List<(Mesh mesh, Vector3[] rest, Matrix4x4 toModel, Matrix4x4 fromModel)> crumple = new System.Collections.Generic.List<(Mesh, Vector3[], Matrix4x4, Matrix4x4)>();

        void SetupDamageVisuals()
        {
            if (model == null) return; if (Application.isPlaying) sceneDoor = CarDoor.Cut(this, model, "sedan"); // before the dents take note of the panels
            foreach (var r in model.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!r.name.Contains("_body_") && !r.name.Contains("frontlights")) continue;
                var filter = r.GetComponent<MeshFilter>();
                if (filter == null || !filter.sharedMesh.isReadable) continue;
                var m = filter.mesh;
                var toModel = model.worldToLocalMatrix * r.transform.localToWorldMatrix;
                crumple.Add((m, m.vertices, toModel, toModel.inverse));
            }
            smoke = MakeParticles("HoodSmoke", new Vector3(0, 0.95f, 1.5f), 0.9f, 1.4f, 2.4f, new Color(.25f, .25f, .25f, .55f), 0);
            burst = MakeParticles("ImpactBurst", new Vector3(0, 0.55f, 2.2f), 0.18f, 6f, 0.5f, new Color(.45f, .45f, .42f, .9f), 0);
        }

        /// <summary>Engine smoke for a wrecked traffic car, the same smoke as the player's own damage (6.0).</summary>
        public ParticleSystem MakeWreckSmoke(Transform parent) => MakeParticles("WreckSmoke", Vector3.zero, 1.2f, 1.3f, 3.2f, new Color(.32f, .32f, .33f, .55f), 22f, parent);

        ParticleSystem MakeParticles(string name, Vector3 at, float size, float speed, float life, Color color, float rate, Transform parent = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent != null ? parent : transform, false); go.transform.localPosition = at;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.startSize = size; main.startSpeed = speed; main.startLifetime = life; main.startColor = color; main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = 400; main.gravityModifier = name == "ImpactBurst" ? 1.2f : -0.05f;
            var em = ps.emission; em.rateOverTime = rate;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = name == "ImpactBurst" ? 55f : 12f; sh.radius = 0.25f; sh.rotation = name == "ImpactBurst" ? Vector3.zero : new Vector3(-90f, 0, 0);
            if (smokeMaterial != null) go.GetComponent<ParticleSystemRenderer>().sharedMaterial = smokeMaterial;
            ps.Play();
            return ps;
        }

        void ApplyCrumple(float amount)
        {
            float zoneStart = crumpleStart, nose = crumpleNose;
            foreach (var part in crumple)
            {
                var v = new Vector3[part.rest.Length];
                for (int i = 0; i < v.Length; i++)
                {
                    var w = part.toModel.MultiplyPoint3x4(part.rest[i]);
                    if (w.z > zoneStart)
                    {
                        float k = (w.z - zoneStart) / (nose - zoneStart); k *= k;
                        float ripple = 1f + 0.3f * Mathf.Sin(w.x * 9f + w.y * 6f);
                        w.z -= amount * k * ripple;
                        w.y -= 0.12f * amount * k * ripple;
                    }
                    v[i] = part.fromModel.MultiplyPoint3x4(w);
                }
                part.mesh.vertices = v;
                part.mesh.RecalculateBounds();
            }
            appliedCrush = amount;
        }

        void UpdateDamageVisuals()
        {
            if (Sim.ImpactCount != shownImpacts)
            {
                shownImpacts = Sim.ImpactCount;
                float force = Mathf.Clamp01(Sim.LastImpact / 30f);
                shake = Mathf.Max(shake, force);
                if (Sim.LastImpact > 3f) CruiseOff(); // like a real car, a crash knocks cruise control off
                if (burst != null && Sim.LastImpact > 4f) burst.Emit(Mathf.RoundToInt(10f + force * 60f));
            }
            if (Sim.RepairCount != shownRepairs) { shownRepairs = Sim.RepairCount; if (smoke != null) smoke.Clear(); }
            if (!Mathf.Approximately(appliedCrush, Sim.FrontCrush) && crumple.Count > 0) ApplyCrumple(Sim.FrontCrush);
            if (smoke != null) { var em = smoke.emission; em.rateOverTime = Sim.Damage > 0.3f ? Mathf.Lerp(4f, 40f, (Sim.Damage - 0.3f) / 0.7f) : 0f; }
            shake = Mathf.MoveTowards(shake, 0f, Time.deltaTime * 2.2f);
        }

        void KnockDownSign()
        {
            var signs = GameObject.Find("Signs");
            if (signs == null) return;
            var at = Path.Point(Sim.LastBrokenS, Sim.LastBrokenLat);
            var hinge = new GameObject("BrokenSign").transform;
            hinge.position = at; hinge.rotation = Quaternion.LookRotation(Path.Tangent(Sim.LastBrokenS), Vector3.up);
            for (int i = signs.transform.childCount - 1; i >= 0; i--)
            {
                var c = signs.transform.GetChild(i);
                var flat = c.position - at; flat.y = 0;
                if (flat.magnitude < 5.5f) c.SetParent(hinge, true);
            }
            StartCoroutine(Fall(hinge));
        }

        System.Collections.IEnumerator Fall(Transform hinge)
        {
            for (float t = 0; t < 0.55f; t += Time.deltaTime)
            {
                hinge.localRotation *= Quaternion.Euler(Mathf.Lerp(40f, 230f, t / 0.55f) * Time.deltaTime, 0, 0);
                yield return null;
            }
        }

        void UpdateGauges()
        {
            float mph = Mathf.Abs(Sim.Speed) * DriveSim.MetersPerSecondToMph, shown = Rushing && RoadShake ? Mathf.Max(0f, mph + Rush.Feel.Needle) : mph;
            if (speedNeedle) speedNeedle.localRotation = Quaternion.Euler(0, 0, 135f - 270f * Mathf.Clamp01(shown / 140f));
            float gearPos = Mathf.Clamp01(Mathf.Abs(Sim.Speed) / Sim.TopSpeed) * 6f;
            float rpm = mph < 1f ? 0.1f : 0.3f + 0.45f * (gearPos - Mathf.Min(5, (int)gearPos));
            // With sound on, the needle follows the same engine the player hears (8,000 RPM full scale).
            var audio = GetComponent<GameAudio>(); if (audio != null) rpm = audio.Rpm / 8000f;
            tachSmooth = Mathf.Lerp(tachSmooth, rpm, 1f - Mathf.Exp(-Time.deltaTime * 10f));
            if (tachNeedle) tachNeedle.localRotation = Quaternion.Euler(0, 0, 135f - 270f * tachSmooth);
            BodyGauges(shown, tachSmooth);
            int rounded = Mathf.RoundToInt(mph);
            if (speedText && rounded != shownMph) { shownMph = rounded; speedText.text = rounded.ToString(); }
            string gear = UpdateShifter();
            if (gearText && gear != shownGear) { shownGear = gear; gearText.text = gear; }
        }

        void UpdateLook(Gamepad pad)
        {
            if (ScriptedLook.HasValue)
            {
                float ease = 1f - Mathf.Exp(-Time.deltaTime * 4f);
                lookYaw = Mathf.Lerp(lookYaw, ScriptedLook.Value.x, ease); lookPitch = Mathf.Lerp(lookPitch, ScriptedLook.Value.y, ease);
                return;
            }
            var mouse = Mouse.current;
            // Capturing the cursor produces one huge fake mouse movement; ignore input until it passes.
            mouseSettle -= Time.unscaledDeltaTime;
            Vector2 delta = mouse != null && mouseSettle <= 0 && !MouseTaken ? mouse.delta.ReadValue() * 0.09f : Vector2.zero;
            if (pad != null) delta += pad.rightStick.ReadValue() * 170f * Time.deltaTime;
            if (glancing)
            {
                // While on a mirror, a flick of the mouse moves the eyes to the next mirror over.
                glanceSwitch += delta.x; glanceDown = Mathf.Max(0f, glanceDown - delta.y);
                if (Mathf.Abs(glanceSwitch) > 6f)
                {
                    int next = Mathf.Clamp(glanceMirror + (int)Mathf.Sign(glanceSwitch), 0, MirrorParts.Length - 1);
                    if (mirrorParts[next] != null) glanceMirror = next;
                    glanceSwitch = 0f;
                }
                lookIdle = 0;
                return;
            }
            glanceDown = 0f;
            if (delta.sqrMagnitude > 0.0004f) lookIdle = 0;
            else lookIdle += Time.deltaTime;
            lookYaw = Mathf.Clamp(lookYaw + delta.x, -135f, 135f);
            lookPitch = Mathf.Clamp(lookPitch - delta.y, -50f, 32f);
            if (lookIdle > 2.2f && Mathf.Abs(Sim.Speed) > 13f)
            {
                float back = 1f - Mathf.Exp(-Time.deltaTime * 3f);
                lookYaw = Mathf.Lerp(lookYaw, 0, back); lookPitch = Mathf.Lerp(lookPitch, 0, back);
            }
        }

        // ---- the body on its springs (5b.1)
        // A soft family sedan: about 5.5 degrees of lean per g of cornering, 3 of nose dive per g of braking and 2 of squat
        // per g of throttle, on springs that bounce about 1.3 times a second and are lightly damped, so the body leans in,
        // overshoots a touch and settles, and rocks back when the car stops. The tires stay on the road.
        public const float RollPerG = 5.5f, DivePerG = 3.2f, SquatPerG = 2f;
        /// <summary>How much of the road's push shows in the body: the pavement moves millimetres, the eye wants a little more.</summary>
        public static float RoadBody = 2.5f;
        [NonSerialized] public static bool OldBody;
        float rollVel, pitchVel, heave, heaveVel; Vector3 modelBase; bool modelBaseSet;
        int shownBumps; float rearBumpAt;
        public float BodyRoll => roll; public float BodyPitch => pitch;

        void UpdateBody()
        {
            float dt = Time.deltaTime; if (dt <= 0f) return;
            if (OldBody) // the motion before 5b.1, for before-and-after pictures
            {
                float ease = 1f - Mathf.Exp(-dt * 8f); heave = 0f;
                roll = Mathf.Lerp(roll, Mathf.Clamp(Sim.LateralAccel * 0.3f, -3f, 3f), ease);
                pitch = Mathf.Lerp(pitch, Mathf.Clamp(-Sim.LongAccel * 0.16f, -1.6f, 2f), ease);
                return;
            }
            // Each car its own: a pickup leans and bounces more on softer springs, a muscle car sits firmer and squats more.
            var c = Sim.Car;
            float rollPerG = c.rollPerG > 0f ? c.rollPerG : RollPerG, dive = c.divePerG > 0f ? c.divePerG : DivePerG;
            float squat = c.squatPerG > 0f ? c.squatPerG : SquatPerG, hz = c.rideHz > 0f ? c.rideHz : 1.3f;
            float rollTo = Sim.IsBike ? 0f : Mathf.Clamp(Sim.LateralAccel / 9.81f * rollPerG, -9f, 9f); // a bike leans instead (7.5)
            float decel = -Sim.LongAccel / 9.81f;
            float pitchTo = Mathf.Clamp(decel * (decel > 0f ? dive : squat), -3f, 5f);
            // Riding over something low (a fallen bike): the front wheels jolt the nose up, then the rear a wheelbase later.
            if (Sim.RunOverBumps != shownBumps)
            {
                shownBumps = Sim.RunOverBumps; heaveVel += .9f; pitchVel -= 14f;
                rearBumpAt = Time.time + Sim.Car.wheelbase / Mathf.Max(2f, Mathf.Abs(Sim.Speed));
            }
            if (rearBumpAt > 0f && Time.time >= rearBumpAt) { rearBumpAt = 0f; heaveVel += .7f; pitchVel += 12f; }
            int n = Mathf.CeilToInt(dt * 120f); float h = dt / n;
            for (int i = 0; i < n; i++)
            {
                Spring(ref roll, ref rollVel, rollTo, hz, .35f, h);
                Spring(ref pitch, ref pitchVel, pitchTo, hz + .1f, .35f, h);
                Spring(ref heave, ref heaveVel, 0f, hz + .2f, .35f, h);
            }
        }

        static void Spring(ref float x, ref float v, float target, float hz, float zeta, float h)
        {
            float w = 2f * Mathf.PI * hz;
            v += (w * w * (target - x) - 2f * zeta * w * v) * h;
            x += v * h;
        }

        /// <summary>Applies wheel, steering-wheel and body motion. Also used for test renders.</summary>
        public void ApplyVisuals(float steer)
        {
            float ratio = Mathf.Clamp01(Mathf.Abs(Sim.Speed) / Sim.TopSpeed);
            float front = steer * Mathf.Lerp(32f, 9f, ratio);
            var steerRot = Quaternion.Euler(0, front, 0);
            if (fl) fl.localRotation = wheelRest[0] * steerRot;
            if (fr) fr.localRotation = wheelRest[1] * steerRot;
            var spin = Quaternion.Euler(wheelSpin, 0, 0);
            if (flSpin) flSpin.localRotation = spinRest[0] * spin;
            if (frSpin) frSpin.localRotation = spinRest[1] * spin;
            if (rlSpin) rlSpin.localRotation = spinRest[2] * spin;
            if (rrSpin) rrSpin.localRotation = spinRest[3] * spin;
            if (steeringPivot) steeringPivot.localRotation = steeringRest * Quaternion.AngleAxis(steer * 140f, steeringLocalAxis);
            RigVisuals();
            // Only the body leans; tires stay planted on the road.
            if (model)
            {
                if (!modelBaseSet) { modelBase = model.localPosition; modelBaseSet = true; }
                // The road's own push (7.2) rides on top of the lean and dive: the body on its four springs over the pavement.
                model.localRotation = Quaternion.Euler(pitch - Sim.RoadPitch * RoadBody, 0, roll - Sim.RoadRoll * RoadBody);
                model.localPosition = modelBase + Vector3.up * (heave + Sim.RoadHeave * RoadBody);
            }
        }

        public void SetTestView(float steer, float yaw, float pitchLook)
        {
            lookYaw = yaw; lookPitch = pitchLook;
            ApplyVisuals(steer);
            SnapCamera();
        }

        // The grass sits below the pavement, so a car off the road has to settle down onto it.
        float GroundDrop(float s, float lateral)
        {
            float half = Path.HalfWidth(s);
            float southCenter = -(2f * half + RoutePath.MedianGap);
            float north = lateral > 0 ? lateral - (half + 3.05f) : -lateral - (half + 1.3f);
            float south = lateral > southCenter ? (lateral - southCenter) - (half + 3.05f) : (southCenter - lateral) - (half + 1.3f);
            float beyond = Mathf.Min(north, south);
            return 0.25f * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(beyond / 0.8f));
        }

        void Pose(float s, float lateral, float theta)
        {
            var road = Sim.Current ?? Path;
            var spot = road.Point(s, lateral);
            // Off the pavement the car settles onto the grass, a little below the road beside it. Where the road is raised
            // (embankments, bridges) there's no grass at road level to settle onto, only walls, so it stays up. This used to
            // drop to a fixed height near sea level, which sank the car through raised road near ramps (creator, 2026-11-20).
            if (Sim.Current == null && spot.y < .6f) spot.y -= GroundDrop(s, lateral);
            if (Sim.Current != null) spot = road.Point(s, lateral);
            // Up a ramp or in the air (6.6): the whole car rises and pitches with the flight.
            spot.y += Sim.Air;
            transform.position = spot;
            var tan = road.Tangent(s);
            transform.rotation = Quaternion.LookRotation(tan, Vector3.up) * Quaternion.Euler(Sim.AirPitch, theta * Mathf.Rad2Deg, 0);
        }

        void LateUpdate()
        {
            if (chaseCamera == null) return;
            float yaw = transform.eulerAngles.y;
            if (dollPelvis == null) camYaw = Mathf.LerpAngle(camYaw, yaw, 1f - Mathf.Exp(-Time.deltaTime * 7f)); // held while the rider tumbles
            if (InMenu) return; // the menu points the camera
            if (OnFoot) { Shop.See(chaseCamera); return; } // out of the car (10.8)
            ApplyCamera();
            float ratio = Mathf.Clamp01(Sim.Speed / Sim.TopSpeed);
            float fov = Cockpit ? BaseFov + 4f * ratio + (IsBike ? 8f : 0f) : BaseFov - 4f + 8f * ratio * ratio; // a helmet sees more around it than a windshield frames // the chase view: 54 at rest, widening to 62 at top speed
            fovSmooth = Mathf.Lerp(fovSmooth, fov, 1f - Mathf.Exp(-Time.deltaTime * 4f));
            float g = Mathf.SmoothStep(0f, 1f, Glance);
            chaseCamera.fieldOfView = lookingBack ? BaseFov : RushFov(Mathf.Lerp(fovSmooth, glanceFov, g) * LeanIn);
            RoadFeel();
            if (shake > 0.01f) { chaseCamera.transform.position += UnityEngine.Random.insideUnitSphere * 0.22f * shake * shake; chaseCamera.transform.rotation *= Quaternion.Euler(UnityEngine.Random.insideUnitSphere * 2.5f * shake); }
            if (rumbleShake > 0.01f) chaseCamera.transform.position += UnityEngine.Random.insideUnitSphere * 0.022f * rumbleShake;
            Rush.Apply(chaseCamera); // the Cannonballer's speed (M10); nothing for anyone else
        }

        public void SetCockpit(bool on)
        {
            Cockpit = on;
            if (on) { lookYaw = 0; lookPitch = 0; mouseSettle = 0.3f; }
            if (chaseCamera != null) chaseCamera.nearClipPlane = on ? 0.04f : 0.3f;
            EnsureCabinLight();
            // The mouse steers the view in both cameras now (cockpit look, chase orbit), so it's captured in both.
            orbitYaw = orbitYawTarget = 0f; orbitPitch = orbitPitchTarget = 0f; mouseSettle = 0.3f;
            if (Application.isPlaying) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
            SnapCamera();
        }

        // Created once up front: first use of a new light type otherwise causes a visible freeze.
        void EnsureCabinLight()
        {
            if (cabinLight != null) return;
            var go = new GameObject("CabinLight", typeof(Light));
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(-0.1f, 0.82f, 0.45f);
            cabinLight = go.GetComponent<Light>();
            cabinLight.type = LightType.Point; cabinLight.range = 1.7f; cabinLight.intensity = 0.4f;
            cabinLight.color = new Color(1f, .95f, .86f); cabinLight.shadows = LightShadows.None;
        }

        void ApplyCamera()
        {
            if (Haul != null && Haul.LookDown(chaseCamera)) return; // out of the cab to look (10.5d)
            if (TopView > 0f)
            {
                chaseCamera.transform.position = transform.position - transform.forward * TopView * .9f + Vector3.up * TopView;
                chaseCamera.transform.rotation = Quaternion.LookRotation(transform.position + transform.forward * TopView * .25f - chaseCamera.transform.position);
                return;
            }
            if (FrontView)
            {
                chaseCamera.transform.position = transform.position + transform.forward * 7.2f + transform.right * 2.6f + Vector3.up * 1.5f;
                chaseCamera.transform.rotation = Quaternion.LookRotation(transform.position + transform.forward * 1.2f + Vector3.up * 0.65f - chaseCamera.transform.position);
                return;
            }
            if (lookingBack && !OwnNeck)
            {
                // From over the hood, back over the roof at whatever is coming.
                var from = Cockpit ? transform.TransformPoint(0f, 1.9f, 1.4f) : transform.TransformPoint(0f, cameraUp, cameraBack * .85f);
                chaseCamera.transform.position = from;
                chaseCamera.transform.rotation = Quaternion.LookRotation(transform.TransformPoint(0f, 1.05f, -14f) - from, Vector3.up);
                return;
            }
            if (Cockpit && IsBike && doll == null)
            {
                // From the helmet (7.5): the head leans with the bike about the tires' line, and hangs off with the rider; the
                // eyes tilt about 60% as far as the bike (riders hold their heads nearer level).
                var leanQ = Quaternion.Euler(0f, 0f, -leanShown);
                var eyeAt = leanQ * (cockpitEye + Vector3.right * riderHang * .14f + new Vector3(Mathf.Sin(lookYaw * Mathf.Deg2Rad) * .08f, 0f, 0f));
                var helmet = transform.TransformPoint(eyeAt + Vector3.up * heave);
                var eyes = transform.rotation * Quaternion.Euler(0f, 0f, -leanShown * .6f) * Quaternion.Euler(13f - lookPitch + EyesDown * 26f + GazePitch, lookYaw + EyesDown * 7f + GazeYaw, 0f); // eyes a little down the road, as riders scan
                RushView(ref helmet, ref eyes); chaseCamera.transform.SetPositionAndRotation(helmet, eyes);
                return;
            }
            if (Cockpit && doll == null) // a thrown rider is watched from the chase camera
            {
                // The head rides the body as it leans and dives; the eyes hold on to the horizon a little.
                var body = Quaternion.Euler(pitch, 0, roll);
                var head = transform.TransformPoint(body * (cockpitEye + new Vector3(Mathf.Sin(lookYaw * Mathf.Deg2Rad) * 0.1f, 0, SeatForward) + ReachLean) + Vector3.up * (heave + Sim.CabinHeave * RoadBody));
                var rot = transform.rotation * Quaternion.Slerp(Quaternion.identity, body, .6f) * Quaternion.Euler(1.5f - lookPitch + EyesDown * 30f + GazePitch, lookYaw + EyesDown * 11f + GazeYaw, 0);
                if (Glance > 0f && mirrorParts != null && mirrorParts[glanceMirror] != null)
                {
                    var mirror = mirrorParts[glanceMirror].bounds.center;
                    // Lean a little toward the mirror, and ease the eyes from one mirror to the next.
                    float g = Mathf.SmoothStep(0f, 1f, Glance);
                    head += (mirror - head) * .1f * g;
                    var toMirror = transform.InverseTransformDirection(mirror - head);
                    float dist = toMirror.magnitude;
                    glanceDir = Glance < .02f ? toMirror.normalized : Vector3.Slerp(glanceDir, toMirror.normalized, 1f - Mathf.Exp(-Time.deltaTime * 9f));
                    // Zoom so the mirror fills most of the width of the screen.
                    float hfov = 2f * Mathf.Atan(mirrorHalfWidth[glanceMirror] / .72f / dist) * Mathf.Rad2Deg;
                    float want = Mathf.Clamp(Camera.HorizontalToVerticalFieldOfView(hfov, chaseCamera.aspect), 8f, 45f);
                    glanceFov = Glance < .02f ? want : Mathf.Lerp(glanceFov, want, 1f - Mathf.Exp(-Time.deltaTime * 9f));
                    rot = Quaternion.Slerp(rot, transform.rotation * Quaternion.LookRotation(glanceDir, Vector3.up), g);
                }
                RushView(ref head, ref rot);
                chaseCamera.transform.position = head;
                chaseCamera.transform.rotation = rot;
                return;
            }
            // Behind the car, swung around it by the mouse (orbit), as in GTA: the camera rides a sphere around a point at the
            // roof, always looking at that point, so the car stays at the same place on screen however you swing, a little
            // below the middle so the road ahead shows. Straight behind it frames the car exactly as before; it can climb to
            // about 30 degrees above the car (it used to reach 57, a drone's view) and dip a little below the roof.
            var followed = dollPelvis != null ? dollPelvis.position - Vector3.up * .35f : transform.position; // a thrown rider, or the vehicle
            var pivot = followed + Vector3.up * pivotHeight;
            float back = cameraBack + 0.9f * Mathf.Clamp01(Sim.Speed / Sim.TopSpeed);
            back = InFrontOfTheDock(back);
            float radius = Mathf.Sqrt(back * back + (cameraUp - pivotHeight) * (cameraUp - pivotHeight));
            float restPitch = Mathf.Atan2(cameraUp - pivotHeight, back) * Mathf.Rad2Deg;
            float p = Mathf.Clamp(restPitch + orbitPitch, -6f, 30f) * Mathf.Deg2Rad;
            var dir = Quaternion.Euler(0, camYaw + orbitYaw, 0) * Vector3.forward;
            var pos = pivot - dir * radius * Mathf.Cos(p) + Vector3.up * radius * Mathf.Sin(p);
            pos.y = Mathf.Max(pos.y, followed.y + 0.45f);
            chaseCamera.transform.position = pos;
            // Aim at the roof point, then tilt up a little (the same tilt that put the car where it sits straight behind).
            float lift = restPitch - Mathf.Atan2(cameraUp - 1.05f, back + 12f) * Mathf.Rad2Deg;
            chaseCamera.transform.rotation = Quaternion.LookRotation(pivot - pos) * Quaternion.Euler(-lift, 0f, 0f);
            // The camera sways a little with the body's lean, so the weight is felt, not just seen.
            if (IsBike && dollPelvis == null) chaseCamera.transform.rotation *= Quaternion.Euler(0f, 0f, -leanShown * .35f); // the camera leans with the bike (7.5), not once you're off it
            else if (!OldBody) chaseCamera.transform.rotation *= Quaternion.Euler(0f, 0f, roll * .2f);
        }

        // ---- speed feel (5b.4): the road through the camera, never shake for its own sake
        public static bool RoadShake = true;
        float lastSpeed, accelSmooth, thump;

        /// <summary>
        /// A fine tremor that grows with speed (tires on a real road surface), a soft thump at pavement joints and
        /// patches that comes faster the faster you go, and the camera dropping back under hard acceleration and
        /// closing in under braking, as a body squats and dives. F3 turns the tremor off.
        /// </summary>
        void RoadFeel()
        {
            if (Time.deltaTime <= 0f) return;
            float v = Mathf.Abs(Sim.Speed), mph = v * DriveSim.MetersPerSecondToMph;
            float accel = (v - lastSpeed) / Time.deltaTime; lastSpeed = v;
            accelSmooth = Mathf.Lerp(accelSmooth, Mathf.Clamp(accel, -9f, 6f), 1f - Mathf.Exp(-Time.deltaTime * 3f));
            if (!Cockpit && TopView <= 0f && !FrontView && !lookingBack)
                chaseCamera.transform.position -= chaseCamera.transform.forward * accelSmooth * .07f;
            if (!RoadShake || v < 1f) return;
            // Joints, cracks and patch edges (7.2): the real ones under the tires, felt when the wheels are jolted.
            if (Sim.RoadJolt > 8f) thump = Mathf.Max(thump, Mathf.Clamp01((Sim.RoadJolt - 6f) / 45f));
            thump = Mathf.MoveTowards(thump, 0f, Time.deltaTime * 9f);
            float k = Mathf.Clamp01((mph - 20f) / 120f); k *= k;
            float t = Time.time * (6f + mph * .12f);
            float tremor = (Mathf.PerlinNoise(t, .3f) - .5f) * .03f * k + (Mathf.PerlinNoise(t * 2.3f, 7.1f) - .5f) * .012f * k;
            float bump = Mathf.Sin(thump * Mathf.PI * 3f) * thump * .025f;
            float scale = Cockpit ? .6f : 1f;
            chaseCamera.transform.position += Vector3.up * ((tremor + bump) * scale + (Cockpit ? 0f : Sim.CabinHeave * RoadBody * .5f));
            // Past about 120 mph the view starts to hum sideways too, as the car gets light.
            float hum = Mathf.Clamp01((mph - 115f) / 50f);
            if (hum > 0f) chaseCamera.transform.rotation *= Quaternion.Euler(0f, 0f, (Mathf.PerlinNoise(t * 1.7f, 3.3f) - .5f) * 1.2f * hum * scale);
        }

        float orbitYaw, orbitPitch, orbitIdle, orbitYawTarget, orbitPitchTarget, orbitYawVel, orbitPitchVel, returnYawVel, returnPitchVel;

        /// <summary>For tests: swings the chase camera as if the mouse had moved, then lets it return as a player's would.</summary>
        public void TestOrbit(float yaw, float pitchDeg) { orbitYaw = orbitYawTarget = yaw; orbitPitch = orbitPitchTarget = pitchDeg; orbitIdle = 0f; }
        public float OrbitYaw => orbitYaw;

        /// <summary>
        /// Mouse or right stick swings the chase camera around the car. Left alone while driving, it eases back
        /// behind after a moment; parked, it stays where it was left.
        /// </summary>
        void UpdateOrbit(Gamepad pad)
        {
            var mouse = Mouse.current;
            mouseSettle -= Time.unscaledDeltaTime;
            Vector2 delta = mouse != null && mouseSettle <= 0 && !MouseTaken && Cursor.lockState == CursorLockMode.Locked ? mouse.delta.ReadValue() * 0.12f : Vector2.zero;
            if (pad != null) delta += pad.rightStick.ReadValue() * 160f * Time.deltaTime;
            if (delta.sqrMagnitude > 0.0004f) orbitIdle = 0f; else orbitIdle += Time.deltaTime;
            // The mouse moves where the camera is headed; the camera glides there (about a tenth of a second), so a hand's
            // small jitters and uneven frames don't shake the view, and it has a little weight, as in GTA.
            orbitYawTarget = Mathf.Repeat(orbitYawTarget + delta.x + 180f, 360f) - 180f;
            orbitPitchTarget = Mathf.Clamp(orbitPitchTarget - delta.y * .5f, -13f, 23f); // the view's 30 degree cap, measured from where it rests
            // Left alone while driving, it eases back behind the car: a slow start and a soft landing.
            if (orbitIdle > 1.4f && Mathf.Abs(Sim.Speed) > 3f)
            {
                orbitYawTarget = Mathf.SmoothDampAngle(orbitYawTarget, 0f, ref returnYawVel, .55f);
                orbitPitchTarget = Mathf.SmoothDamp(orbitPitchTarget, 0f, ref returnPitchVel, .55f);
            }
            else { returnYawVel = returnPitchVel = 0f; }
            orbitYaw = Mathf.SmoothDampAngle(orbitYaw, orbitYawTarget, ref orbitYawVel, .06f);
            orbitPitch = Mathf.SmoothDamp(orbitPitch, orbitPitchTarget, ref orbitPitchVel, .06f);
        }

        /// <summary>The driver's eyes off the road (7b.3): 0 up, 1 on the phone.</summary>
        float EyesDown => Life == null ? 0f : Life.LooksUp ? Life.EyesDown * -.45f : Life.EyesDown;

        /// <summary>Backed up to a dock there's a warehouse where the camera would be: it stays this side of the wall, over the trailer.</summary>
        float InFrontOfTheDock(float back)
        {
            var site = Haul != null && Haul.On ? Path.Sites.Find(x => !x.IsStation && Sim.Current == x.Lot) : null; if (site == null) return back;
            var dir = Quaternion.Euler(0f, camYaw + orbitYaw, 0f) * Vector3.forward; site.ToLot(transform.position, out float s0, out float lat0); site.ToLot(transform.position - dir * back, out float s1, out float lat1);
            float t = 1f; foreach (var b in site.Boxes)
            {
                if (b.Height < 6f) continue; const float Off = .8f; // the building, not the parked trailers
                float a0 = 0f, a1 = 1f; bool Cut(float p, float q, float lo, float hi) { float d = q - p; if (Mathf.Abs(d) < 1e-4f) return p > lo && p < hi; float u = (lo - p) / d, w = (hi - p) / d; if (u > w) (u, w) = (w, u); a0 = Mathf.Max(a0, u); a1 = Mathf.Min(a1, w); return a0 < a1; }
                if (Cut(s0, s1, b.S - b.HalfS - Off, b.S + b.HalfS + Off) && Cut(lat0, lat1, b.Lat - b.HalfLat - Off, b.Lat + b.HalfLat + Off)) t = Mathf.Min(t, a0);
            }
            return Mathf.Max(8f, back * t);
        }

        public void SnapCamera()
        {
            if (chaseCamera == null) return;
            camYaw = transform.eulerAngles.y;
            ApplyCamera();
        }
    }
}
