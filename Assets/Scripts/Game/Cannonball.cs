using SurviveI95.Sim;
using SurviveI95.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SurviveI95.Game
{
    /// <summary>
    /// The Cannonballer in the running game (M10): Miami to Fort Lauderdale against a time. The rules are CannonRun's; this
    /// starts and ends it, keeps the best time, and says what the scanner hears. Its screen is Hud.Cannon.cs, its feel SpeedRush.cs.
    /// </summary>
    public class Cannonball : MonoBehaviour
    {
        PlayerCar car; const string Saved = "cannonRecord";
        public bool On { get; private set; } public CannonRun Run { get; private set; }
        /// <summary>Seconds since it ended, for the end card.</summary>
        public float EndedAt { get; private set; } public bool NewRecord { get; private set; }
        /// <summary>The speed you'd need to average from here to tie.</summary>
        public float NeedMph { get { float left = Run.Record.seconds - Run.Seconds; return left > 1f ? (Run.Length - Run.Meters) / left * DriveSim.MetersPerSecondToMph : 0f; } }

        void Awake() { car = GetComponent<PlayerCar>(); }

        /// <summary>The line is across the highway just before Broward Boulevard, so you take it flat out and not on a ramp.</summary>
        float FinishS { get { if (car.Path.File.exits != null) foreach (var e in car.Path.File.exits) if (e.@ref == "27") return e.s - 150f; return car.Path.Length - 1500f; } }

        /// <summary>At the start line at ten at night, alone, with a full tank.</summary>
        public void Begin()
        {
            On = true; NewRecord = false; EndedAt = 0f;
            Run = new CannonRun(car.startS, FinishS, JsonUtility.FromJson<CannonRecord>(PlayerPrefs.GetString(Saved, "{}")));
            car.Trip.Hold = true; car.Trip.Refuel(1f); DayNight.StartShift = 22f * 60f - (15f * 60f + 40f);
            car.Hud.DestinationName = "THE LINE"; car.Hud.DestinationExit = null; car.Hud.DestinationS = Run.Finish;
            car.Rush.Begin();
        }

        public void End() { if (!On) return; On = false; Run = null; car.Rush.End(); }

        public void Again() { car.Trip.Begin(); car.Place(car.startS); Begin(); }

        void FixedUpdate() { if (On && !car.InMenu) Run.Step(car.Sim.RouteS, car.Sim.Speed, Time.fixedDeltaTime); }

        void Update()
        {
            if (!On || car.InMenu) return;
            if (car.Trip.Busted) Run.Bust();
            if (!Run.Over) return;
            if (EndedAt <= 0f)
            {
                EndedAt = Time.time; NewRecord = Run.Beaten;
                if (NewRecord) { PlayerPrefs.SetString(Saved, JsonUtility.ToJson(Run.AsRecord("YOUR BEST"))); PlayerPrefs.Save(); }
            }
            var k = Keyboard.current; var pad = Gamepad.current;
            if (k != null && (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame) || pad != null && pad.selectButton.wasPressedThisFrame) Again();
        }

        // ---------------------------------------------------------------- the scanner

        /// <summary>What it hears: a line, and how close (0 nothing, 1 on top of you).</summary>
        public (string line, float near) Scanner()
        {
            var sim = car.Traffic != null ? car.Traffic.Sim : null; if (sim == null) return ("", 0f);
            if (sim.Stop == StopPhase.Fleeing || sim.Stop == StopPhase.PullOver && sim.StopUnit != null && sim.StopUnit.Lights) return ("BEHIND YOU", 1f);
            const float Reach = 2400f; float best = Reach, s = car.Sim.RouteS; string line = "";
            void Hear(string who, float at) { float d = at - s, a = Mathf.Abs(d); if (a >= best || d < -600f) return; best = a; line = who + "  " + (a < 160f ? "RIGHT HERE" : (a / 1609.34f).ToString("0.0") + (d > 0f ? " MI AHEAD" : " MI BACK")); }
            foreach (var u in sim.Police) if (u.State != PoliceState.Stopped) Hear("TROOPER", u.Car.S);
            if (sim.Plane != null) Hear("PLANE", sim.Plane.Section);
            if (line == "" && sim.LookingFrom != Tip.None) return ("SOMEONE CALLED YOU IN", .3f);
            return (line, line == "" ? 0f : 1f - best / Reach);
        }

        public string Status() => !On ? "no run" : System.FormattableString.Invariant($"run {CannonRun.Time(Run.Seconds)} at {Run.Meters:F0} of {Run.Length:F0} m, gap {CannonRun.Gap(Run.Behind)}, record {CannonRun.Time(Run.Record.seconds)} ({Run.Record.who}), top {Run.TopMph:F0}, near misses {Run.NearMisses}, rolling={Run.Rolling} done={Run.Done} busted={Run.Busted} jumped={Run.Jumped} scanner=\"{Scanner().line}\"");
    }
}
