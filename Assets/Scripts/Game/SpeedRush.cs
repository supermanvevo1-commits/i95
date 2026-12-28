using System.Collections.Generic;
using SurviveI95.Sim;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SurviveI95.Game
{
    /// <summary>
    /// The Cannonballer's speed (M10): gives SpeedFeel what the car is doing, finds the near misses, and puts the result into
    /// the camera, the mirrors, the picture and the sound (RushSound). Only while a Cannonball run is on; every other driver's
    /// view is untouched. F3 (road feel off) stops all the shaking and leaves the rest.
    /// </summary>
    public class SpeedRush : MonoBehaviour
    {
        PlayerCar car; GameAudio engine; RushSound sound; Volume volume; Vignette tunnel; ChromaticAberration split; MotionBlur streaks; float restVignette;
        public SpeedFeel Feel { get; private set; } = new SpeedFeel();
        public bool On { get; private set; }
        /// <summary>The last near miss: how close (m) and how hard (0-1).</summary>
        public float MissGap { get; private set; } public float MissForce { get; private set; }
        /// <summary>Tests: a speed to feel, whatever the car does.</summary>
        [System.NonSerialized] public float TestMph;
        readonly Dictionary<int, float> ahead = new Dictionary<int, float>(); readonly List<int> gone = new List<int>(); readonly HashSet<int> seen = new HashSet<int>();

        void Awake() { car = GetComponent<PlayerCar>(); }

        public void Begin()
        {
            On = true; Feel = new SpeedFeel(); ahead.Clear(); TestMph = 0f; if (engine == null) engine = GetComponent<GameAudio>();
            if (sound == null) { sound = gameObject.AddComponent<RushSound>(); sound.Init(car, this); }
            if (volume == null)
            {
                var look = FindAnyObjectByType<Volume>(); if (look != null && look.profile != null && look.profile.TryGet(out Vignette v)) restVignette = v.intensity.value;
                var p = ScriptableObject.CreateInstance<VolumeProfile>(); tunnel = p.Add<Vignette>(); split = p.Add<ChromaticAberration>(); streaks = p.Add<MotionBlur>();
                // Against the car, not the road: what moves with you (the cabin, the hood) stays sharp and the world streaks past it.
                streaks.mode.Override(MotionBlurMode.CameraAndObjects); streaks.quality.Override(MotionBlurQuality.Medium); streaks.clamp.Override(.06f);
                tunnel.smoothness.Override(.55f);
                volume = new GameObject("RushLook").AddComponent<Volume>(); volume.isGlobal = true; volume.priority = 40f; volume.profile = p;
            }
            volume.enabled = true;
        }

        public void End() { On = false; Feel = new SpeedFeel(); if (volume != null) volume.enabled = false; if (sound != null) sound.Quiet(); if (car.Mirrors != null) car.Mirrors.Shake = Vector2.zero; }

        void Update()
        {
            if (!On || car.InMenu || Time.deltaTime <= 0f) return;
            var s = car.Sim; var law = car.Traffic != null ? car.Traffic.Sim : null; float redline = s.Car.redline > 0f ? s.Car.redline : 6300f;
            var f = new FeelInput
            {
                Mph = TestMph > 0f ? TestMph : Mathf.Abs(s.Speed) * DriveSim.MetersPerSecondToMph, Rpm = engine != null ? Mathf.Clamp01(engine.Rpm / redline) : .3f, Gear = engine != null ? engine.Gear : 1,
                Load = s.Disabled ? 0f : s.Car.power > 0f ? s.EngineThrottle : car.LastInput.Throttle, LongAccel = s.LongAccel, Jolt = s.RoadJolt, Turbo = s.Car.turbo > 0f,
                Look = car.LookAway, Side = car.LookSide, Stopped = (s.InLot || car.OnFoot) && Mathf.Abs(s.Speed) < 2f,
                Chased = law != null && law.StopUnit != null && law.StopUnit.Lights && (law.Stop == StopPhase.PullOver || law.Stop == StopPhase.Fleeing && law.Chase != null && !law.Chase.Dropped),
            };
            Feel.Step(f, Time.deltaTime);
            if (law != null && !car.Cannon.Run.Over) Misses(law);
            tunnel.intensity.Override(Mathf.Max(restVignette, Mathf.Lerp(restVignette, .4f, Feel.Tunnel * (1f - .5f * car.LookAway)))); split.intensity.Override(.35f * Feel.Build * Feel.Build); streaks.intensity.Override(.85f * Feel.Build * (1f - .8f * car.LookAway)); // what you're looking at has to be readable
        }

        // Something you go past with less than about four feet between you, a good deal faster than it: its air hits the car as you draw level with its back end.
        void Misses(TrafficSim sim)
        {
            var me = car.Sim; if (me.Current != null) { ahead.Clear(); return; }
            float width = me.Car.bodyWidth > 0f ? me.Car.bodyWidth : 1.85f; seen.Clear();
            foreach (var c in sim.Cars)
            {
                float d = c.S - c.Length / 2f - me.S - DriveSim.CarHalfLength; if (d > 80f || d < -12f) continue;
                seen.Add(c.Id); bool had = ahead.TryGetValue(c.Id, out float was); ahead[c.Id] = d;
                if (!had || was <= 0f || d > 0f || was - d > 20f) continue;
                float gap = Mathf.Abs(c.Lateral - me.Lateral) - (c.Width + width) / 2f, rel = me.Speed - c.Speed; if (gap < 0f || gap > 1.3f || rel < 9f || me.Speed < 31f) continue;
                bool big = c.Length > 7.5f; MissGap = gap; MissForce = Mathf.Clamp01((1.1f - .6f * gap) * Mathf.Lerp(.35f, 1f, (rel - 9f) / 22f) * (big ? 1.25f : .75f));
                float side = Mathf.Sign(c.Lateral - me.Lateral); Feel.Miss(side, MissForce); sound.Slam(side, MissForce, big); car.Cannon.Run.NearMisses++;
            }
            gone.Clear(); foreach (var id in ahead.Keys) if (!seen.Contains(id)) gone.Add(id); foreach (var id in gone) ahead.Remove(id);
        }

        /// <summary>The last word on the camera each frame, after the car has placed it.</summary>
        public void Apply(Camera cam)
        {
            if (!On || Time.deltaTime <= 0f) return;
            var mirrors = car.Mirrors;
            // How far the eyes are into a mirror or a gauge: there the zoom is the view, and the shake is a share of it.
            float away = car.LookAway, fov = cam.fieldOfView; bool zoomed = car.Glance > 0f || car.DialLook > 0f && car.Cockpit;
            if (!zoomed) cam.fieldOfView = Mathf.Min(100f, fov + Feel.Fov);
            if (!car.Cockpit && !car.LookingBack) cam.transform.position += Vector3.down * (.3f * Feel.Build); // lower, nearer the road
            if (!PlayerCar.RoadShake) { if (mirrors != null) mirrors.Shake = Vector2.zero; return; }
            float body = car.Cockpit ? 1f : 1.5f, turn = Mathf.Lerp(1f, .3f, zoomed ? away : 0f);
            cam.transform.position += cam.transform.rotation * (Feel.Move * body);
            var shake = Feel.LookShake * cam.fieldOfView;
            cam.transform.rotation *= Quaternion.Euler(Feel.Turn.x * turn + shake.y, Feel.Turn.y * turn + shake.x, Feel.Turn.z * turn);
            // The glass itself shivers in the wind, so the picture in it does too.
            if (mirrors != null) mirrors.Shake = Feel.LookShake * 22f + new Vector2(Feel.Turn.z, Feel.Turn.x) * (.5f * Feel.Build);
        }

        public string Status() => System.FormattableString.Invariant($"on={On} build={Feel.Build:F2} strain={Feel.Strain:F2} looked={Feel.LookedFor:F1}s boost={Feel.Boost:F2} tunnel={Feel.Tunnel:F2} heart={Feel.Heart:F2} bpm={Feel.Bpm:F0} hush={Feel.Hush:F2} comedown={Feel.Comedown:F2} turn=({Feel.Turn.x:F2},{Feel.Turn.y:F2},{Feel.Turn.z:F2}) fov+{Feel.Fov:F1} lookshake=({Feel.LookShake.x * 100f:F2}%,{Feel.LookShake.y * 100f:F2}%) away={car.LookAway:F2} dial={car.DialLook:F2} lastmiss={MissGap:F2}m/{MissForce:F2} ear={AudioListener.volume:F2}");
    }
}
