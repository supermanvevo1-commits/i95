using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SurviveI95.Game
{
    /// <summary>
    /// The weather: Florida showers that build in under a minute, pour for a few and move on, leaving wet roads and puddles that dry
    /// slowly, and now and then a foggy early morning. Everything that shows it reads the numbers here: the surfaces (wet film,
    /// puddles, ripples), the falling rain, the mirror picture, the sky and sun (DayNight), and the fog. F9 steps through rain,
    /// fog, clear and back to the day's own weather. How the car grips in the wet is not part of this yet.
    /// </summary>
    public class Weather : MonoBehaviour
    {
        /// <summary>Rain falling now, how wet the ground is, how full the puddles are: each 0 to 1.</summary>
        public static float Rain { get; private set; }
        public static float Wet { get; private set; }
        public static float Puddles { get; private set; }
        /// <summary>A gas station close by whose lot is damp after dark (SiteView sets it), so its lights mirror in the ground without rain.</summary>
        public static float Damp;
        /// <summary>For tests and F9: how hard it rains, or null for the day's own weather. Setting the ground wet at once skips the wait.</summary>
        public static float? TestRain;
        public static bool SoakNow;
        /// <summary>Showers in the day's own weather (a setting; off keeps it dry).</summary>
        public static bool Showers = true;

        static readonly int WeatherId = Shader.PropertyToID("_I95Weather");
        // About one drive in three meets a shower; a March day in Miami has rain on about a quarter of days, but a dry game would never show it.
        const float ShowerChance = .35f, FogChance = .3f;
        float nextShower, showerLength, showerHard, showerFrom = -1f, clock, thick; bool foggy; int pick;
        PlayerCar car; DayNight day; RainMirror mirror; RainFall fall;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            Rain = Wet = Puddles = Damp = 0f; TestRain = null; SoakNow = false; Shader.SetGlobalVector(WeatherId, Vector4.zero);
            if (FindAnyObjectByType<PlayerCar>() == null || FindAnyObjectByType<Weather>() != null) return;
            new GameObject("Weather").AddComponent<Weather>();
        }

        void Start()
        {
            car = FindAnyObjectByType<PlayerCar>(); day = FindAnyObjectByType<DayNight>(); mirror = gameObject.AddComponent<RainMirror>(); fall = gameObject.AddComponent<RainFall>();
            nextShower = UnityEngine.Random.value < ShowerChance ? UnityEngine.Random.Range(120f, 700f) : UnityEngine.Random.Range(1500f, 3000f); foggy = UnityEngine.Random.value < FogChance;
        }

        void OnDestroy() { Shader.SetGlobalVector(WeatherId, Vector4.zero); Rain = Wet = Puddles = 0f; }

        void Update()
        {
            float dt = Time.deltaTime; bool menu = car != null && car.InMenu;
            var k = Keyboard.current; if (k != null && k.f9Key.wasPressedThisFrame && !menu) Step();
            if (!menu) clock += dt;
            float want = TestRain ?? (Showers && !menu ? OwnRain() : 0f);
            Rain = Mathf.MoveTowards(Rain, want, dt / (want > Rain ? 25f : 40f)); if (SoakNow) Rain = want;
            // The road is wet within a minute of real rain and takes several to dry; puddles fill and empty more slowly.
            float wetTo = Rain > .02f ? Mathf.Clamp01(.45f + Rain) : 0f; Wet = Mathf.MoveTowards(Wet, wetTo, dt / (wetTo > Wet ? 35f : 240f));
            float fullTo = Mathf.InverseLerp(.15f, .9f, Rain); Puddles = Mathf.MoveTowards(Puddles, Mathf.Max(fullTo, 0f), dt / (fullTo > Puddles ? 80f : 330f));
            if (SoakNow) { Wet = wetTo; Puddles = fullTo; SoakNow = false; }
            // A foggy dawn burns off as the sun climbs.
            float el = day != null ? day.SunElevation : 40f; bool dawn = day != null && Mathf.Repeat(day.Minutes / 60f, 24f) < 11f;
            VolumetricFog.Bank = Mathf.MoveTowards(VolumetricFog.Bank, Mathf.Max(thick, foggy && dawn ? .55f * Mathf.InverseLerp(22f, 9f, el) : 0f), dt / 12f);
            Shader.SetGlobalVector(WeatherId, new Vector4(Wet, Puddles, Rain, Mathf.Repeat(Time.time, 3600f)));
        }

        float OwnRain()
        {
            if (showerFrom < 0f && clock > nextShower) { showerFrom = clock; showerLength = UnityEngine.Random.Range(110f, 260f); showerHard = UnityEngine.Random.Range(.45f, 1f); }
            if (showerFrom < 0f) return 0f;
            if (clock > showerFrom + showerLength) { showerFrom = -1f; nextShower = clock + UnityEngine.Random.Range(420f, 1500f); return 0f; }
            // It comes in waves.
            return showerHard * (.8f + .2f * Mathf.Sin((clock - showerFrom) * .11f));
        }

        void Step()
        {
            pick = (pick + 1) % 4; thick = pick == 2 ? .6f : 0f; TestRain = pick == 0 ? (float?)null : pick == 1 ? .85f : 0f; if (pick == 1) SoakNow = false;
            if (car != null) car.Flash(new[] { "Weather: the day's own", "Weather: rain on the way", "Weather: fog rolling in", "Weather: clear" }[pick], 2.5f);
        }

        public string Status() => FormattableString.Invariant($"rain={Rain:F2} wet={Wet:F2} puddles={Puddles:F2} next shower in {Mathf.Max(0f, nextShower - clock):F0} s; {(mirror != null ? mirror.State : "")}; {(fall != null ? fall.State : "")}");
    }
}
