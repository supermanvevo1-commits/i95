using SurviveI95.Sim;
using UnityEngine;

namespace SurviveI95.Game
{
    /// <summary>
    /// What the Cannonballer hears (M10): wind that takes over as everything else goes quiet, the turbo's whistle and its sigh
    /// when you lift, the slam of air off something you just missed, and your own heart and breath. At a gas station after a
    /// fast run the whole world drops away and only those two are left. All made here; no recordings.
    /// </summary>
    public class RushSound : MonoBehaviour
    {
        PlayerCar car; SpeedRush rush; GameAudio game; AudioSource wind, whistle, breath, hits; AudioClip beatClip, slamClip, bigSlam, sigh, shift; bool ducked, eared; float side;
        const int Rate = 48000;

        public void Init(PlayerCar owner, SpeedRush from)
        {
            car = owner; rush = from; game = GetComponent<GameAudio>();
            wind = Loop(Noise("rush_wind", 6f, 900f, 260f, .35f)); breath = Loop(MakeBreath()); whistle = Loop(MakeWhistle());
            hits = gameObject.AddComponent<AudioSource>(); hits.playOnAwake = false; hits.spatialBlend = 0f; breath.ignoreListenerVolume = true;
            heart = gameObject.AddComponent<AudioSource>(); heart.playOnAwake = false; heart.spatialBlend = 0f; heart.ignoreListenerVolume = true;
            beatClip = Make("heart", .5f, (t, n) => Thud(t, 62f, 26f) + .7f * Thud(t - .17f, 74f, 32f));
            slamClip = Make("air_slam", .55f, (t, n) => n * Mathf.Exp(-t * 11f) * Mathf.Clamp01(t * 90f) + .8f * Thud(t, 58f, 13f));
            bigSlam = Make("air_slam_big", .95f, (t, n) => n * Mathf.Exp(-t * 5.5f) * Mathf.Clamp01(t * 45f) * (1f + .4f * Mathf.Sin(t * 2f * Mathf.PI * 17f)) + 1.1f * Thud(t, 41f, 7f));
            sigh = Make("blow_off", .5f, (t, n) => n * Mathf.Exp(-t * 8f) * (1f + .7f * Mathf.Sin(t * 2f * Mathf.PI * 31f)) * Mathf.Clamp01(t * 200f));
            shift = Make("gear_in", .16f, (t, n) => Thud(t, 88f, 34f) + n * Mathf.Exp(-t * 90f) * .4f);
        }
        AudioSource heart;

        static float Thud(float t, float hz, float decay) => t < 0f ? 0f : Mathf.Sin(2f * Mathf.PI * hz * t) * Mathf.Exp(-t * decay) * Mathf.Clamp01(t * 400f);

        AudioSource Loop(AudioClip c) { var a = gameObject.AddComponent<AudioSource>(); a.clip = c; a.loop = true; a.playOnAwake = false; a.spatialBlend = 0f; a.volume = 0f; a.Play(); return a; }

        static AudioClip Make(string name, float seconds, System.Func<float, float, float> f)
        {
            int n = (int)(seconds * Rate); var d = new float[n]; var r = new System.Random(95); float low = 0f, peak = 0f;
            for (int i = 0; i < n; i++) { low += (((float)r.NextDouble() * 2f - 1f) - low) * .22f; d[i] = f(i / (float)Rate, low * 1.6f) * Mathf.Clamp01((n - i) / 1200f); peak = Mathf.Max(peak, Mathf.Abs(d[i])); }
            for (int i = 0; i < n; i++) d[i] *= .9f / Mathf.Max(.01f, peak); var c = AudioClip.Create(name, n, 1, Rate, false); c.SetData(d, 0); return c;
        }

        /// <summary>Wind: noise through a band whose middle wanders, gusting; the end is folded over the start so it loops without a seam.</summary>
        static AudioClip Noise(string name, float seconds, float middle, float wander, float gust)
        {
            int n = (int)(seconds * Rate), x = Rate / 2; var raw = new float[n + x]; var r = new System.Random(17); float bp = 0f, low = 0f, peak = 0f;
            for (int i = 0; i < raw.Length; i++)
            {
                float t = i / (float)Rate, w = 2f * Mathf.Sin(Mathf.PI * (middle + wander * (Mathf.PerlinNoise(t * 1.3f, 2f) - .5f) * 2f) / Rate), q = 1.1f;
                low += w * bp; float high = (float)(r.NextDouble() * 2.0 - 1.0) - low - q * bp; bp += w * high; raw[i] = (bp + low * .8f) * (1f + gust * (Mathf.PerlinNoise(t * 5f, 8f) - .5f) * 2f);
            }
            var d = new float[n]; for (int i = 0; i < n; i++) { float k = i / (float)x; d[i] = i < x ? raw[i] * Mathf.Sin(k * Mathf.PI / 2f) + raw[n + i] * Mathf.Cos(k * Mathf.PI / 2f) : raw[i]; peak = Mathf.Max(peak, Mathf.Abs(d[i])); }
            for (int i = 0; i < n; i++) d[i] *= .85f / peak; var c = AudioClip.Create(name, n, 1, Rate, false); c.SetData(d, 0); return c;
        }

        /// <summary>One breath in and out, three seconds; played faster when it's worse.</summary>
        static AudioClip MakeBreath()
        {
            int n = Rate * 3; var d = new float[n]; var r = new System.Random(29); float bp = 0f, low = 0f, peak = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate; bool into = t < 1.2f; float e = into ? Mathf.Sin(Mathf.PI * t / 1.2f) * .7f : t < 2.7f ? Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Pow((t - 1.2f) / 1.5f, .7f)), 1.3f) : 0f;
                float w = 2f * Mathf.Sin(Mathf.PI * (into ? 1500f : 850f) / Rate); low += w * bp; float high = (float)(r.NextDouble() * 2.0 - 1.0) - low - .8f * bp; bp += w * high; d[i] = bp * e; peak = Mathf.Max(peak, Mathf.Abs(d[i]));
            }
            for (int i = 0; i < n; i++) d[i] *= .8f / peak; var c = AudioClip.Create("breath", n, 1, Rate, false); c.SetData(d, 0); return c;
        }

        /// <summary>A turbo: a thin tone with a little air in it. Two whole seconds of whole-number tones, so it loops.</summary>
        static AudioClip MakeWhistle()
        {
            int n = Rate * 2; var d = new float[n]; var r = new System.Random(41); float air = 0f;
            for (int i = 0; i < n; i++) { float t = i / (float)Rate; air += (((float)r.NextDouble() * 2f - 1f) - air) * .4f; d[i] = .5f * Mathf.Sin(2f * Mathf.PI * 2600f * t + .6f * Mathf.Sin(2f * Mathf.PI * 6f * t)) + .16f * Mathf.Sin(2f * Mathf.PI * 3900f * t) + air * .12f; }
            var c = AudioClip.Create("turbo", n, 1, Rate, false); c.SetData(d, 0); return c;
        }

        /// <summary>The air off a near miss, from its side.</summary>
        public void Slam(float from, float force, bool big) { hits.panStereo = from * .7f; hits.pitch = big ? .95f : 1.12f; hits.PlayOneShot(big ? bigSlam : slamClip, .35f + .6f * force); }

        void Update()
        {
            if (rush == null || !rush.On) return; float dt = Time.unscaledDeltaTime; if (car.InMenu || Time.timeScale <= 0f) return;
            var f = rush.Feel; float mph = Mathf.Abs(car.Sim.Speed) * DriveSim.MetersPerSecondToMph, inside = car.Cockpit ? .8f : 1f;
            // Turn your head and the wind changes ears.
            side = Mathf.Lerp(side, car.LookAway * car.LookSide, 1f - Mathf.Exp(-dt * 9f));
            wind.volume = Mathf.MoveTowards(wind.volume, Mathf.Clamp01(.62f * Mathf.Pow(f.Build, 1.4f) * inside + .25f * f.Strain), dt * 1.5f); wind.pitch = .75f + .45f * f.Build + .12f * f.Strain; wind.panStereo = -side * .55f;
            float spin = f.Boost * f.Boost; whistle.volume = spin * .085f * inside; whistle.pitch = .55f + .75f * f.Boost;
            heart.volume = 1f; breath.volume = Mathf.MoveTowards(breath.volume, Mathf.Clamp01((f.Breath - .25f) / .75f) * .3f, dt); breath.pitch = .85f + .75f * f.Breath;
            if (f.Beat) { f.Beat = false; if (f.Heart > .22f) heart.PlayOneShot(beatClip, Mathf.Clamp01((f.Heart - .15f) * 1.1f)); }
            if (f.Shifted) { f.Shifted = false; hits.panStereo = 0f; hits.pitch = 1f; hits.PlayOneShot(shift, .55f); }
            if (f.BlewOff) { f.BlewOff = false; hits.panStereo = 0f; hits.pitch = 1f; hits.PlayOneShot(sigh, .4f); }
            f.TurboHit = false;
            // Everybody else goes quiet, the radio too.
            if (game == null) game = GetComponent<GameAudio>(); if (game != null) game.Others = Mathf.Lerp(1f, .2f, f.Hush);
            bool duck = ducked ? f.Hush > .3f : f.Hush > .6f; if (duck != ducked) { ducked = duck; car.Radio?.Duck("rush", duck); }
            // The comedown takes the whole world down but the two sounds that are you.
            if (f.Comedown > 0f || eared) { AudioListener.volume = Mathf.Lerp(1f, .03f, Mathf.SmoothStep(0f, 1f, f.Comedown)); eared = f.Comedown > 0f; }
        }

        /// <summary>The run is over: give everything back.</summary>
        public void Quiet()
        {
            foreach (var a in new[] { wind, whistle, breath }) a.volume = 0f; hits.Stop(); heart.Stop(); if (game != null) game.Others = 1f;
            if (ducked) { ducked = false; car.Radio?.Duck("rush", false); } if (eared) { eared = false; AudioListener.volume = 1f; }
        }
    }
}
