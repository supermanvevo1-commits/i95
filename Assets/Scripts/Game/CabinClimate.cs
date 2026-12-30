using SurviveI95.Sim;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SurviveI95.Game
{
    /// <summary>
    /// The air conditioning (2026-12-28, a first simple one): I turns the fan up, U down, four settings with off. It is heard inside the
    /// car, costs a little gas, and keeps the cabin (Sim/CabinAir) from getting hot enough to bother the driver. The setting is
    /// remembered. A motorcycle has none.
    /// </summary>
    public class CabinClimate : MonoBehaviour
    {
        PlayerCar car; AudioSource fan; TrafficManager traffic; float tripWas = -1f, hotFor; bool told; string carWas = "";
        public readonly CabinAir Air = new CabinAir();
        public bool Has => !car.Sim.IsBike;
        /// <summary>For the dashboard and the HUD: "AC 2  74°".</summary>
        public string Label => (Air.Fan == 0 ? "AC OFF" : "AC " + Air.Fan) + "  " + Mathf.RoundToInt(Air.Temp) + "°";
        public float ChangedAt { get; private set; } = -99f;

        public void Init(PlayerCar owner) { car = owner; Air.Fan = Mathf.Clamp(PlayerPrefs.GetInt("acFan", 1), 0, CabinAir.Most); fan = new GameObject("FanSound").AddComponent<AudioSource>(); fan.transform.SetParent(transform, false); fan.clip = Hum(); fan.loop = true; fan.playOnAwake = false; fan.spatialBlend = 0f; fan.volume = 0f; }

        public void Turn(int step) { if (!Has) return; Set(Air.Fan + step); }
        public void Set(int to) { Air.Fan = Mathf.Clamp(to, 0, CabinAir.Most); PlayerPrefs.SetInt("acFan", Air.Fan); ChangedAt = Time.unscaledTime; car.Dash?.Dirty(); if (car.TakeHand("climate")) { if (Time.time > handUntil) turnAt = Time.time + .34f; handUntil = Time.time + 1.5f; } }
        // The right hand goes to the fan knob and turns it, if the phone hasn't got it; the knob itself turns once the hand is there.
        float handUntil = -1f, turnAt = -1f;

        float Outside => CabinAir.Outside(traffic != null && traffic.Sim != null ? traffic.Sim.DayMinutes : 940f, Weather.Rain);
        float Sun => (1f - car.Night) * (1f - .8f * Weather.Rain);

        void Update()
        {
            if (traffic == null) traffic = GetComponent<TrafficManager>(); float dt = Time.deltaTime; bool driving = !car.InMenu && Time.timeScale > 0f && !car.OnFoot;
            float trip = car.Trip != null ? car.Trip.Elapsed : 0f; if (tripWas < 0f || trip < tripWas - 1f || carWas != car.VehicleId) { Air.Park(Outside, Sun); told = false; hotFor = 0f; carWas = car.VehicleId; } tripWas = trip;
            if (Time.time > handUntil) car.FreeHand("climate"); if (car.Dash != null && Time.time >= turnAt) car.Dash.TurnFan(Air.Fan / (float)CabinAir.Most);
            var k = Keyboard.current; if (driving && k != null) { if (k.iKey.wasPressedThisFrame) Turn(1); if (k.uKey.wasPressedThisFrame) Turn(-1); }
            if (driving && Has) Air.Step(dt, Outside, Sun, car.Sim.Speed); float heat = Has ? Air.Heat : 0f; if (car.Life != null && car.Life.Mind != null) car.Life.Mind.Hot = heat;
            // Said once a drive, when it has been hot for a while with the air off.
            hotFor = driving && heat > .25f && Air.Fan == 0 ? hotFor + dt : 0f; if (hotFor > 12f && !told) { told = true; car.Flash("It's " + Mathf.RoundToInt(Air.Temp) + "° in here  ·  I  turns on the AC", 4f); }
            float want = Has && car.Cockpit && !car.InMenu && !car.OnFoot && !car.Sim.Disabled ? Air.Fan * .055f : 0f; fan.volume = Mathf.MoveTowards(fan.volume, want, Time.unscaledDeltaTime * .25f); fan.pitch = Mathf.MoveTowards(fan.pitch, .8f + .13f * Air.Fan, Time.unscaledDeltaTime * .5f);
            if (fan.volume > 0f && !fan.isPlaying) fan.Play(); else if (fan.volume <= 0f && fan.isPlaying) fan.Stop();
        }

        public string Status() => System.FormattableString.Invariant($"fan {Air.Fan} inside {Air.Temp:F1} outside {Outside:F1} sun {Sun:F2} heat {Air.Heat:F2} heard {fan.volume:F2} has {Has}");
        /// <summary>For tests: this much later.</summary>
        public void Later(float seconds) { for (float t = 0f; t < seconds; t += .5f) Air.Step(.5f, Outside, Sun, car.Sim.Speed); }

        /// <summary>Air through vents: soft noise with the motor's low hum under it, four seconds that loop without a seam.</summary>
        static AudioClip Hum()
        {
            const int rate = 44100, n = rate * 4, x = rate / 4; var raw = new float[n + x]; var r = new System.Random(7); float a = 0f, b = 0f; for (int i = 0; i < raw.Length; i++) { a += ((float)(r.NextDouble() * 2.0 - 1.0) - a) * .16f; b += (a - b) * .02f; raw[i] = a - b; }
            var d = new float[n]; float peak = 0f; for (int i = 0; i < n; i++) { float k = i / (float)x, t = i / (float)rate; d[i] = (i < x ? raw[i] * Mathf.Sin(k * Mathf.PI / 2f) + raw[n + i] * Mathf.Cos(k * Mathf.PI / 2f) : raw[i]) + .035f * Mathf.Sin(2f * Mathf.PI * 118f * t) + .018f * Mathf.Sin(2f * Mathf.PI * 236f * t); peak = Mathf.Max(peak, Mathf.Abs(d[i])); }
            for (int i = 0; i < n; i++) d[i] *= .8f / peak; var c = AudioClip.Create("ac_fan", n, 1, rate, false); c.SetData(d, 0); return c;
        }
    }
}
