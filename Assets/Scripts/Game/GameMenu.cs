using System.Collections.Generic;
using SurviveI95.Sim;
using SurviveI95.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SurviveI95.Game
{
    /// <summary>
    /// The arcade front end (7b): the title over live traffic with the song blaring, then mode, scenario, driver and garage,
    /// then the road; and the pause menu. The rules came from measuring arcade cabinets: moving the cursor swaps the picture
    /// and hits a sound in the same frame; choosing blows the screen white, then slams the next page in. Drawing is in
    /// GameMenu.Draw.cs. Test commands start on the road instead (LiveBridge "play"; "play menu" starts here).
    /// </summary>
    [DefaultExecutionOrder(200)]
    public partial class GameMenu : MonoBehaviour
    {
        public enum Page { Title, Mode, Scenario, Driver, Garage, Go, Off, Pause, Style }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Application.isBatchMode) return;
            var car = FindAnyObjectByType<PlayerCar>(); if (car == null || car.chaseCamera == null) return;
            bool skip = false;
#if UNITY_EDITOR
            skip = UnityEditor.SessionState.GetBool("SurviveI95.SkipMenu", false); UnityEditor.SessionState.SetBool("SurviveI95.SkipMenu", false);
#endif
            var m = new GameObject("GameMenu").AddComponent<GameMenu>(); m.car = car; m.Setup(skip);
        }

        PlayerCar car; Camera cam; TrafficManager traffic; MenuStage stage; PeopleStudio studio; AudioSource music, hits;
        List<DriverSheet> drivers; Volume punchVolume; ChromaticAberration split; LensDistortion warp;
        public Page Now { get; private set; } = Page.Off;
        Page next; bool changing;
        float pageAt, chosenAt = -99f, movedAt = -99f, slamAt = -99f, deniedAt = -99f, punch, openedAt;
        int mode, scenario, driver, vehicle, paint, row, pauseItem;
        /// <summary>Full flashes and shaking, or a gentle version for people they bother.</summary>
        bool Soft => PlayerPrefs.GetInt("softFlashes", 0) == 1;
        static float T => Time.unscaledTime;
        const float WhiteAt = .09f, WhiteHold = .2f, WhiteGone = .55f;

        static readonly string[] Vehicles = { "sedan", "sport_sedan", "muscle", "pickup", "motorcycle_sport", "motorcycle_cruiser" };
        static readonly (string exit, string name, string line, string when)[] Scenarios =
        {
            ("27", "ROAD TRIP", "Dinner in Fort Lauderdale. Someone is waiting.", null),
            ("0", "JUST DRIVING", "No clock. No plan. Only the road.", null),
            ("41", "FAMILY", "Two kids, one baby, no patience.", "M10"),
            ("50", "TRUCKER", "Eighty thousand pounds and a deadline.", null),
            ("66", "SMUGGLER", "Don't speed. Don't get noticed. Don't stop.", "M10"),
            ("87", "MEDICAL COURIER", "It has to get there before it dies.", "M10"),
            ("95", "CANNONBALLER", "Miami to Fort Lauderdale. One time to beat.", null),
        };

        bool Trucking => scenario == 3;
        bool Cannoning => scenario == 6; bool cannonGarage; // the Cannonballer keeps a car of their own in the garage
        public DriverSheet Driver => drivers[driver];

        void Setup(bool skip)
        {
            cam = car.chaseCamera; traffic = car.GetComponent<TrafficManager>(); drivers = DriverSheet.All();
            driver = Mathf.Clamp(PlayerPrefs.GetInt("menuDriver", 0), 0, Mathf.Max(0, drivers.Count - 1));
            vehicle = Mathf.Clamp(PlayerPrefs.GetInt("menuVehicle", 2), 0, Vehicles.Length - 1); paint = Mathf.Clamp(PlayerPrefs.GetInt("menuPaint", 0), 0, CarPaint.Colors.Length - 1);
            if (PlayerPrefs.HasKey("menuVehicle")) lastDriver = driver;
            hits = gameObject.AddComponent<AudioSource>(); hits.spatialBlend = 0f; hits.playOnAwake = false; hits.ignoreListenerVolume = true; hits.ignoreListenerPause = true;
            LoadArt();
            if (skip || drivers.Count == 0) { Now = Page.Off; return; }
            music = gameObject.AddComponent<AudioSource>(); music.clip = Resources.Load<AudioClip>("Music/title"); music.loop = true; music.spatialBlend = 0f; music.ignoreListenerVolume = true; music.ignoreListenerPause = true;
            // The picture splits and bulges for a moment on a hit.
            var profile = ScriptableObject.CreateInstance<VolumeProfile>(); split = profile.Add<ChromaticAberration>(); warp = profile.Add<LensDistortion>();
            split.intensity.Override(0f); warp.intensity.Override(0f);
            punchVolume = gameObject.AddComponent<Volume>(); punchVolume.isGlobal = true; punchVolume.priority = 50f; punchVolume.profile = profile;
            stage = new GameObject("MenuStage").AddComponent<MenuStage>(); stage.Build(car); studio = new GameObject("PeopleStudio").AddComponent<PeopleStudio>(); studio.Build(); BuildPolice();
            OpenTitle();
        }

        void OpenTitle()
        {
            Time.timeScale = 1f; AudioListener.pause = false; AudioListener.volume = .3f;
            car.Haul?.End(); car.Cannon?.End();
            car.InMenu = true; car.Hud.enabled = false; car.Life.Begin(null); car.SetCockpit(false);
            car.UseCar(Vehicles[vehicle]); car.SetPaint(CarPaint.Colors[paint].color);
            openedAt = T; slamAt = -99f; SetPage(Page.Title); loud = quiet = 0f;
            DayNight.TestMinutes = 19f * 60f + 12f;
            StartAttract(); cutAt = -99f; shot = -1;
            if (music.clip != null) { music.Stop(); music.volume = .8f; music.time = 0f; music.Play(); }
            StopAllCoroutines(); StartCoroutine(GetReady());
        }

        // The garage's models, one a frame or so, behind the title's black opening.
        System.Collections.IEnumerator GetReady()
        {
            yield return null; yield return null;
            DayNight.TestMinutes = 19f * 60f + 12f; // DayNight clears it as it starts
            foreach (var s in new[] { ArcadeSounds.Move, ArcadeSounds.Pick, ArcadeSounds.Slam, ArcadeSounds.Back, ArcadeSounds.No, ArcadeSounds.Count }) if (s == null) yield return null;
            foreach (var v in Vehicles) { yield return null; stage.Prepare(v); }
            foreach (var d in drivers) { yield return null; studio.Prepare(d.id); }
        }

        // ---------------------------------------------------------------- pages

        void SetPage(Page p)
        {
            Now = p; pageAt = T; row = 0; changing = false; spots.Clear();
            bool garage = p == Page.Garage;
            if (stage != null) { stage.Open(garage); if (garage) ShowVehicle(); studio.Open(p == Page.Driver); }
            if (p == Page.Title || p == Page.Mode || p == Page.Scenario || p == Page.Driver) cutAt = -99f;
        }

        void ShowVehicle()
        {
            var c = CarPaint.Colors[paint].color;
            var mood = c.HasValue && c.Value.maxColorComponent > .12f ? c.Value : Moods[vehicle];
            Color.RGBToHSV(mood, out float h, out float s, out float v); stage.Show(Vehicles[vehicle], c, Color.HSVToRGB(h, Mathf.Min(s, .85f), .42f));
        }
        static readonly Color[] Moods = { new Color(.1f, .5f, .6f), new Color(.5f, .1f, .55f), new Color(.1f, .25f, .9f), new Color(.9f, .3f, .05f), new Color(.1f, .8f, .5f), new Color(.8f, .08f, .1f) };

        void Hit(AudioClip c, float volume, float force) { hits.PlayOneShot(c, volume); punch = Mathf.Max(punch, force); if (music != null) duck = Mathf.Max(duck, force * .55f); }
        float duck;

        void Choose(Page to)
        {
            if (changing || T - chosenAt < .45f) return; // never more than about two full flashes a second
            changing = true; next = to; chosenAt = T; Hit(to == Page.Go ? ArcadeSounds.Slam : ArcadeSounds.Pick, 1f, 1f);
        }

        void Denied() { deniedAt = T; Hit(ArcadeSounds.No, .8f, .25f); }
        void Moved() { movedAt = T; Hit(ArcadeSounds.Move, .85f, .32f); }

        static int Wrap(int i, int n) => ((i % n) + n) % n;

        void Move(int dx, int dy)
        {
            if (changing) return;
            switch (Now)
            {
                case Page.Mode: if (dy != 0) { mode = Wrap(mode + dy, 6); Moved(); } else if (dx != 0 && mode == 2) { UseStyle(Wrap(How.Current + dx, How.Count)); Moved(); } else if (dx != 0 && mode == 3) ToggleSoft(); else if (dx != 0 && mode == 4) ToggleRude(); break;
                case Page.Scenario: if (dx != 0) { scenario = Mathf.Clamp(scenario + dx, 0, Scenarios.Length - 1); Moved(); } break;
                case Page.Driver: if (dx != 0) { driver = Wrap(driver + dx, drivers.Count); Moved(); } break;
                case Page.Garage:
                    if (dy != 0) { row = 1 - row; Moved(); }
                    else if (dx != 0) { if (row == 0) vehicle = Wrap(vehicle + dx, Vehicles.Length); else paint = Wrap(paint + dx, CarPaint.Colors.Length); ShowVehicle(); Moved(); }
                    break;
                case Page.Pause: if (dy != 0) { pauseItem = Wrap(pauseItem + dy, 8); Moved(); } else if (dx != 0 && pauseItem > 3) RadioSetting(dx); break;
                case Page.Style: MoveStyle(dx, dy); break;
            }
        }

        void ToggleRude() { PlayerCar.Rude = !PlayerCar.Rude; Moved(); }
        /// <summary>The small settings on the pause page: the radio's three (M7d: whose words are shown, whether the player's own songs are on the dial, and how loud it is) and the graphics.</summary>
        void RadioSetting(int d) { if (pauseItem == 7) { var r = car.Radio; if (r != null) { if (!r.On) r.Power(true); r.SetVolume(Mathf.Round(r.Volume * 30f + 2f * d) / 30f); } } else if (pauseItem == 6) GfxQuality.Level += d; else if (pauseItem == 4) CarRadio.Captions = Wrap(CarRadio.Captions + d, 3); else CarRadio.StreamSafe = !CarRadio.StreamSafe; Moved(); }
        void ToggleSoft() { PlayerPrefs.SetInt("softFlashes", Soft ? 0 : 1); Moved(); }

        void Pick()
        {
            if (changing) return;
            switch (Now)
            {
                case Page.Title: if (slamAt < 0f) SlamLogo(); else Choose(Page.Mode); break; // the first press brings the logo in early
                case Page.Mode:
                    if (mode == 0) Choose(Page.Scenario); else if (mode == 1) Denied(); else if (mode == 2) OpenStyle(false); else if (mode == 3) ToggleSoft(); else if (mode == 4) ToggleRude(); else Quit();
                    break;
                case Page.Scenario: if (Scenarios[scenario].when != null) Denied(); else Choose(Page.Driver); break;
                case Page.Driver:
                    PlayerPrefs.SetInt("menuDriver", driver);
                    // Their own car to start with, until you've picked another in the garage.
                    if (Cannoning != cannonGarage) { cannonGarage = Cannoning; vehicle = Mathf.Clamp(PlayerPrefs.GetInt(Cannoning ? "cannonVehicle" : "menuVehicle", Cannoning ? 1 : vehicle), 0, Vehicles.Length - 1); if (Cannoning) lastDriver = driver; }
                    if (lastDriver != driver && !Cannoning) { vehicle = Mathf.Max(0, System.Array.IndexOf(Vehicles, Driver.car)); lastDriver = driver; }
                    Choose(Trucking ? Page.Go : Page.Garage); break; // the company's truck: nothing to pick
                case Page.Garage: PlayerPrefs.SetInt(Cannoning ? "cannonVehicle" : "menuVehicle", vehicle); PlayerPrefs.SetInt("menuPaint", paint); Choose(Page.Go); break;
                case Page.Pause: if (pauseItem == 0) Resume(); else if (pauseItem == 1) OpenStyle(true); else if (pauseItem > 3) RadioSetting(1); else { Time.timeScale = 1f; AudioListener.pause = false; Choose(pauseItem == 2 ? Page.Go : Page.Title); } break;
                case Page.Style: PickStyle(); break;
            }
        }
        int lastDriver = -1;

        void Back()
        {
            if (changing) return;
            if (Now == Page.Pause) { Resume(); return; }
            if (Now == Page.Style) { CloseStyle(); return; }
            if (Now == Page.Mode || Now == Page.Scenario || Now == Page.Driver || Now == Page.Garage) { Hit(ArcadeSounds.Back, .8f, .3f); SetPage(Now - 1); }
        }

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // ---------------------------------------------------------------- the road

        // Behind the white: the picked car, driver and color at the start line, traffic refilled around it.
        void StartRun()
        {
            PlayerCar.AutoDriver = null; DayNight.TestMinutes = null; DayNight.StartShift = 0f;
            AudioListener.pause = false; Time.timeScale = 1f;
            car.Haul.End(); car.Cannon.End(); car.Shop.NewDay();
            car.UseCar(Vehicles[vehicle]); car.SetPaint(CarPaint.Colors[paint].color);
            car.SetCockpit(false); car.Place(car.startS);
            car.Life.Begin(Driver); car.Trip.Hold = scenario == 1 || Trucking || Cannoning; car.Trip.Begin();
            if (car.Radio != null) { if (scenario == 0) car.Radio.Open("life_is_real", "Life Is Real", "Dj Johnny By"); else car.Radio.CloseOpening(); } // the road trip's song
            if (Trucking) car.Haul.Begin(); // the yard, the truck and the load board (10.5d)
            if (Cannoning) { car.Cannon.Begin(); car.SetCockpit(true); } // ten at night, a clock, and from the driver's seat (M10)
            car.Hud.SkipTitle = true; car.Hud.enabled = true;
            if (music == null) return;
            fadeFrom = music.volume;
        }
        float fadeFrom;

        void Pause()
        {
            Now = Page.Pause; pageAt = T; pauseItem = 0; car.InMenu = true; Time.timeScale = 0f; AudioListener.pause = true; hits.PlayOneShot(ArcadeSounds.Pick, .8f); punch = .5f;
        }

        void Resume() { Now = Page.Off; car.InMenu = false; Time.timeScale = 1f; AudioListener.pause = false; Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }

        void OnDestroy() { Time.timeScale = 1f; AudioListener.pause = false; AudioListener.volume = 1f; }

        /// <summary>How loud the title song still is: the car's radio waits for it to fade.</summary>
        public float SongVolume => music != null && music.isPlaying ? music.volume : 0f;

        void SlamLogo() { slamAt = T; Hit(ArcadeSounds.Slam, .9f, 1f); chosenAt = T - WhiteAt; }

        // ---------------------------------------------------------------- each frame

        float stickX, stickY; bool gasDown;

        void Update()
        {
            var k = Keyboard.current; var pad = Gamepad.current;
            if (Now == Page.Off)
            {
                if (music != null && music.isPlaying)
                {
                    // The song carries you onto the road, then the road takes over.
                    music.volume = Mathf.MoveTowards(music.volume, 0f, fadeFrom * Time.unscaledDeltaTime / 9f); if (music.volume <= 0f) music.Stop();
                }
                if ((k != null && k.escapeKey.wasPressedThisFrame) || (pad != null && pad.startButton.wasPressedThisFrame)) Pause();
                return;
            }
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            Listen();
            if (changing && T - chosenAt >= WhiteAt)
            {
                var to = next; if (to == Page.Title) OpenTitle(); else SetPage(to);
                punch = 1f;
                if (to == Page.Go) StartRun();
            }
            if (Now == Page.Go) { if (T - pageAt > GoLength) { Now = Page.Off; car.InMenu = false; Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; AudioListener.volume = 1f; } else AudioListener.volume = Mathf.Lerp(.3f, 1f, (T - pageAt) / GoLength); return; }

            int dx = 0, dy = 0; bool pick = false, back = false; if (Naming(k)) return;
            if (Now == Page.Style && (k != null && k.rKey.wasPressedThisFrame || pad != null && pad.buttonWest.wasPressedThisFrame)) PutBack();
            if (k != null)
            {
                if (k.leftArrowKey.wasPressedThisFrame || k.aKey.wasPressedThisFrame) dx--; if (k.rightArrowKey.wasPressedThisFrame || k.dKey.wasPressedThisFrame) dx++;
                if (k.upArrowKey.wasPressedThisFrame || k.wKey.wasPressedThisFrame) dy--; if (k.downArrowKey.wasPressedThisFrame || k.sKey.wasPressedThisFrame) dy++;
                pick = k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame || (Now == Page.Title && k.anyKey.wasPressedThisFrame && !k.escapeKey.wasPressedThisFrame);
                back = k.escapeKey.wasPressedThisFrame || k.backspaceKey.wasPressedThisFrame;
            }
            if (pad != null)
            {
                var d = pad.dpad.ReadValue() + pad.leftStick.ReadValue(); float x = Mathf.Abs(d.x) > .55f ? Mathf.Sign(d.x) : 0f, y = Mathf.Abs(d.y) > .55f ? Mathf.Sign(d.y) : 0f;
                if (x != stickX) { stickX = x; dx += (int)x; } if (y != stickY) { stickY = y; dy -= (int)y; }
                pick |= pad.buttonSouth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame; back |= pad.buttonEast.wasPressedThisFrame;
            }
            if (Wheel.Ready && Wheel.Step < 0)
            {
                // As on a cabinet: turn the wheel to select, press the gas to choose.
                float x = Mathf.Abs(Wheel.Steer) > .3f ? Mathf.Sign(Wheel.Steer) : 0f; if (pad == null && x != stickX) { stickX = x; dx += (int)x; }
                bool gas = Wheel.Gas > .5f; if (gas && !gasDown) pick = true; gasDown = gas;
            }
            var mouse = Mouse.current;
            if (mouse != null)
            {
                var at = mouse.position.ReadValue(); at.y = Screen.height - at.y; bool click = mouse.leftButton.wasPressedThisFrame, moved = mouse.delta.ReadValue().sqrMagnitude > .5f;
                if (click && Now == Page.Title) pick = true;
                else if (click || moved) foreach (var (r, act) in spots) if (r.Contains(at)) { act(click); break; }
            }
            if (dx != 0 || dy != 0) Move(Mathf.Clamp(dx, -1, 1), Mathf.Clamp(dy, -1, 1));
            if (pick) Pick(); else if (back) Back();
        }

        readonly List<(Rect, System.Action<bool>)> spots = new List<(Rect, System.Action<bool>)>();

        // ---------------------------------------------------------------- listening to the song

        readonly float[] spectrum = new float[512], lastSpectrum = new float[512], wave = new float[512];
        float flux, fluxMean, beatAt = -99f, loud, quiet; bool bigBeat;

        /// <summary>Finds the song's hits as it plays: a jump in the sound's spectrum well above its recent average. Any song works.</summary>
        void Listen()
        {
            bigBeat = false; duck = Mathf.MoveTowards(duck, 0f, Time.unscaledDeltaTime * 1.6f); punch = Mathf.MoveTowards(punch, 0f, Time.unscaledDeltaTime * 3.4f);
            if (split != null) { float p = Soft ? 0f : punch * punch; split.intensity.Override(p); warp.intensity.Override(-.45f * p); punchVolume.weight = p > .001f ? 1f : 0f; }
            if (music == null || !music.isPlaying) { if (Now == Page.Title && slamAt < 0f && T - openedAt > 3f) SlamLogo(); return; }
            if (Now != Page.Off && Now != Page.Go) music.volume = .8f * (1f - duck);
            music.GetSpectrumData(spectrum, 0, FFTWindow.BlackmanHarris); music.GetOutputData(wave, 0);
            float f = 0f, e = 0f; for (int i = 1; i < 400; i++) { float v = Mathf.Sqrt(spectrum[i]); f += Mathf.Max(0f, v - lastSpectrum[i]); lastSpectrum[i] = v; }
            foreach (var w in wave) e += w * w; e = Mathf.Sqrt(e / wave.Length) / Mathf.Max(.05f, music.volume);
            loud = Mathf.Lerp(loud, e, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 2.5f)); if (music.time < 4f) quiet = Mathf.Max(quiet, loud);
            fluxMean = Mathf.Lerp(fluxMean, f, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 1.2f)); flux = f;
            if (f > fluxMean * 1.55f + .02f && T - beatAt > .2f) { beatAt = T; bigBeat = f > fluxMean * 1.9f; }
            // The logo comes in when the song does: well past how loud it opened, or after nine seconds whatever it does.
            if (Now == Page.Title && slamAt < 0f && music.time > 4f && (loud > quiet * 1.45f || music.time > 9f)) SlamLogo();
        }

        float Beat => Mathf.Exp(-(T - beatAt) * 7f);

        // ---------------------------------------------------------------- the pictures behind: live traffic

        LaneBot bot; float cutAt; int shot = -1; Vector3 fixedSpot; float shotSide;

        void StartAttract()
        {
            float s = car.startS + 900f; car.Place(s); bot = new LaneBot { SpeedMph = 63f, TargetLaneFromRight = 1, Smooth = true };
            car.Sim.Lateral = car.Path.HalfWidth(s) - RoutePath.LaneWidth * 1.5f; car.Sim.Speed = 27f; car.Sim.Gear = 'D';
            PlayerCar.AutoDriver = (p, c) =>
            {
                // A careful driver: keeps the lane and its distance.
                var input = bot.Think(p, c); float gap = float.MaxValue, lead = 0f;
                if (traffic.Sim != null) foreach (var o in traffic.Sim.Cars)
                {
                    float d = o.S - c.S - o.Length / 2f - DriveSim.CarHalfLength;
                    if (d > -3f && d < gap && Mathf.Abs(o.Lateral - c.Lateral) < o.Width / 2f + 1.3f) { gap = d; lead = o.Speed; }
                }
                float safe = 8f + c.Speed * 1.4f + Mathf.Max(0f, c.Speed - lead) * 2.2f;
                if (gap < safe) { input.Throttle = 0f; input.Brake = gap < safe * .7f ? 1f : .35f; }
                return input;
            };
        }

        void LateUpdate()
        {
            PoliceLights();
            if (Now == Page.Off || Now == Page.Pause || Now == Page.Style && stylePaused) return;
            if (Now == Page.Go) { car.SnapCamera(); cam.fieldOfView = car.BaseFov - 4f; return; }
            if (Now == Page.Driver) studio.Frame(Driver.id, Time.unscaledDeltaTime, T - movedAt < 1.6f && T - movedAt > .15f);
            if (Now == Page.Garage) { stage.Frame(cam, Time.unscaledDeltaTime); return; }
            // A new shot on a hit of the song once this one has had its time, sooner while the title builds.
            float held = T - cutAt, least = Now == Page.Title ? (slamAt < 0f ? .7f : 2.2f) : 5f;
            if (shot < 0 || cutAt < 0f || (held > least && (bigBeat || held > least * 2.2f))) Cut();
            var t = car.transform; float sway = held;
            Vector3 at, to; float fov = 48f;
            switch (shot)
            {
                case 0: at = t.TransformPoint(shotSide * 1.9f, .55f, 6.2f - sway * .35f); to = t.TransformPoint(0f, .8f, -2f); fov = 52f; break; // low, ahead, looking back at the nose
                case 1: at = t.TransformPoint(shotSide * 3.1f, .5f, -.6f + sway * .5f); to = t.TransformPoint(0f, .65f, .9f + sway * .3f); fov = 58f; break; // beside the wheels
                case 2: at = fixedSpot; to = t.position + Vector3.up * .8f; fov = Mathf.Lerp(40f, 17f, Mathf.Clamp01((Vector3.Distance(at, t.position) - 12f) / 90f)); break; // the roadside, as it comes past
                case 3: at = t.TransformPoint(shotSide * 5f, 15f - sway * .5f, -20f); to = t.TransformPoint(0f, 0f, 26f); fov = 50f; break; // from a gantry
                case 4: at = t.TransformPoint(shotSide * 1.2f, 1.1f, -5.4f + sway * .25f); to = t.TransformPoint(shotSide * -.5f, .9f, 20f); fov = 62f; break; // close behind
                default: at = t.TransformPoint(shotSide * 9f, 2.4f, 13f); to = t.TransformPoint(0f, .7f, 0f); fov = 26f; break; // long, from ahead across the lanes
            }
            if (cam.nearClipPlane < .2f) cam.nearClipPlane = .3f;
            cam.transform.SetPositionAndRotation(at, Quaternion.LookRotation(to - at)); cam.fieldOfView = fov - (Soft ? 0f : 2.2f * Beat + 7f * punch * punch);
            if (!Soft && punch > .01f) cam.transform.rotation *= Quaternion.Euler(Random.insideUnitSphere * 1.6f * punch * punch);
        }

        void Cut()
        {
            int was = shot; while (shot == was) shot = Random.Range(0, 6);
            cutAt = T; shotSide = Random.value < .5f ? -1f : 1f;
            // Out of road, or wrecked: start the stretch over behind the cut.
            if (car.Sim.S > car.startS + 14000f || car.Sim.Disabled || car.Sim.Down || car.Sim.Speed < 3f && T - openedAt > 6f) StartAttract();
            if (shot == 2) { float s = car.Sim.S + 62f; fixedSpot = car.Path.Point(s, car.Path.HalfWidth(s) + 2.3f) + Vector3.up * .8f; }
        }

        // ---------------------------------------------------------------- tests

        public void TestKey(string key)
        {
            if (key.StartsWith("song") && float.TryParse(key.Substring(4), out float to)) { if (music != null && music.clip != null) music.time = to; return; }
            switch (key) { case "left": Move(-1, 0); break; case "right": Move(1, 0); break; case "up": Move(0, -1); break; case "down": Move(0, 1); break; case "pick": Pick(); break; case "back": Back(); break; case "pause": if (Now == Page.Off) Pause(); break; case "soft": ToggleSoft(); break; case "reset": PutBack(); break; case "style": if (Now == Page.Mode || Now == Page.Pause) OpenStyle(Now == Page.Pause); break; case "forget": foreach (var p in new[] { "menuDriver", "menuVehicle", "menuPaint", "cannonVehicle", "softFlashes", "playstyle" }) PlayerPrefs.DeleteKey(p); How.Load(""); PlayerPrefs.Save(); break; default: if (float.TryParse(key, out float m)) DayNight.TestMinutes = m; break; }
        }

        public string Status() => System.FormattableString.Invariant($"page={Now} for {T - pageAt:F1}s logo={(slamAt > 0f ? (slamAt - openedAt).ToString("F1") + "s" : "not yet")} mode={mode} scenario={Scenarios[scenario].name} driver={(drivers.Count > 0 ? Driver.id : "-")} vehicle={Vehicles[vehicle]} paint={CarPaint.Colors[paint].name} row={row} soft={Soft} playstyle={How.Name(How.Current)}{(Now == Page.Style ? $" line {styleRow} tab {tab}" : "")} shot={shot} red={red:F2} blue={blue:F2} music={(music != null && music.isPlaying ? $"{music.time:F1}s vol {music.volume:F2} loud {loud:F3}/{quiet:F3}" : "off")} car s={car.Sim.S:F0} {car.Sim.Speed * 2.237f:F0} mph traffic={(traffic.Sim != null ? traffic.Sim.Cars.Count : 0)}") + (Now == Page.Garage ? "\n" + stage.Lowest() : "");
    }
}
