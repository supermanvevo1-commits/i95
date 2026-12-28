using System.Collections.Generic;
using SurviveI95.Sim;
using UnityEngine;

namespace SurviveI95.Game
{
    /// <summary>
    /// One agonized scream the moment a bad crash happens (7.6; the rule is Sim/Fright.cs). Everyone hurt in the same instant is a
    /// candidate and the worst off is heard: whoever went through the windshield, you, your passenger, or the driver who hit
    /// hardest. It comes from where they are and goes with them down the road, muffled if they're shut in a car. Recordings:
    /// Resources/Sound/voice_f_agony_1, voice_m_agony_1 and on (Tools/cut_sounds.js); without them, silence.
    /// </summary>
    [DefaultExecutionOrder(45)]
    public class Screams : MonoBehaviour
    {
        const float Reach = 150f, Wait = .07f; // a breath to see who had it worst
        struct Hurt { public object Who; public string Name; public bool Woman, Thrown, Own, Open; public Transform At; public float Worst; }
        PlayerCar car; TrafficManager traffic; AudioClip[] women, men; readonly Deck womenDeck = new Deck(System.Environment.TickCount), menDeck = new Deck(System.Environment.TickCount + 7);
        readonly List<Hurt> now = new List<Hurt>(); float decideAt = -1f, lastAt = -99f; Vector3 lastPlace; readonly HashSet<TrafficCar> seen = new HashSet<TrafficCar>(); int impacts; bool gone; float speedWas;
        class Voice { public AudioSource Src; public AudioLowPassFilter Low; public Hurt Of; } readonly List<Voice> voices = new List<Voice>();
        /// <summary>For tests: off keeps everyone quiet; every scream is written down.</summary>
        public static bool On = true; public readonly List<string> Said = new List<string>();
        static readonly HashSet<string> Women = new HashSet<string> { "tee", "carla", "roxy", "sam", "newdriver", "newdriver2" };

        public void Init(PlayerCar owner) { car = owner; impacts = car.Sim.ImpactCount; women = Load("voice_f_agony_"); men = Load("voice_m_agony_"); }
        static AudioClip[] Load(string name) { var all = new List<AudioClip>(); for (int i = 1; i < 60; i++) { var c = Resources.Load<AudioClip>("Sound/" + name + i); if (c == null) break; all.Add(c); } return all.ToArray(); }

        void Update()
        {
            if (car == null || car.Sim == null || (traffic = car.Traffic) == null || traffic.Sim == null) return; if (car.InMenu || !On) { impacts = car.Sim.ImpactCount; if (Time.timeScale > 0f) foreach (var v in voices) if (v.Src != null) v.Src.Stop(); Tidy(); return; }
            Mine(); Theirs(); if (decideAt >= 0f && Time.time >= decideAt) Decide();
            foreach (var v in voices) if (v.Src != null) Carry(v); Tidy();
        }

        void Mine()
        {
            var s = car.Sim; bool out_ = s.Ejected || s.Down; string id = car.Life != null && car.Life.Who != null ? car.Life.Who.id : car.Driver != null && car.Driver.Who != null ? car.Driver.Who.Id : ""; bool woman = !car.IsBike && Women.Contains(id);
            if (out_ && !gone) Add(new Hurt { Who = this, Name = "you", Woman = woman, Thrown = true, Own = true, Open = true, At = transform, Worst = Fright.Worst(s.IsBike ? s.FallSpeed : s.EjectSpeedS, 0f, true) + 1f }); gone = out_;
            if (s.ImpactCount != impacts)
            {
                impacts = s.ImpactCount; float hard = Mathf.Min(s.LastImpact, Mathf.Abs(speedWas - s.Speed) + Mathf.Abs(s.SideSpeed)); // a scrape at speed isn't a stop
                if (!out_ && Fright.Screams(hard, s.YawRate, false))
                {
                    var beside = car.Passenger != null ? car.Passenger.Who : null; bool two = beside != null && beside.gameObject.activeInHierarchy && !car.IsBike && Random.value < .5f; // either of you
                    Add(new Hurt { Who = two ? (object)beside : this, Name = two ? "your passenger" : "you", Woman = two ? Women.Contains(beside.Id) : woman, Own = true, Open = car.IsBike, At = transform, Worst = Fright.Worst(hard, s.YawRate, false) + 3f });
                }
            }
            speedWas = Mathf.Lerp(s.Speed, speedWas, Mathf.Exp(-Time.deltaTime * 8f)); // the speed of a moment ago
        }

        void Theirs()
        {
            foreach (var c in traffic.Sim.Cars)
            {
                if (!c.Wrecked || seen.Contains(c)) continue; seen.Add(c); var at = traffic.RootOf(c); if (at == null || !Near(at.position)) continue; bool bike = c.Def.category == "motorcycle", out_ = c.Thrown || bike;
                if (Fright.Screams(c.LastPush, c.YawRate, out_)) Add(new Hurt { Who = c, Name = c.Def.id + "#" + c.Id, Woman = !bike && traffic.WomanDriving(c), Thrown = out_, Open = out_, At = at, Worst = Fright.Worst(c.LastPush, c.YawRate, out_) });
            }
            if (seen.Count > 200) seen.RemoveWhere(c => !traffic.Sim.Cars.Contains(c));
        }

        bool Near(Vector3 p) => car.chaseCamera != null && (p - car.chaseCamera.transform.position).sqrMagnitude < Reach * Reach;
        void Add(Hurt h) { now.Add(h); if (decideAt < 0f) decideAt = Time.time + Wait; }

        void Decide()
        {
            decideAt = -1f; var h = now[0]; foreach (var o in now) if (o.Worst > h.Worst) h = o; now.Clear(); if (h.At == null) return; var place = h.At.position;
            if (Time.time - lastAt < Fright.SameCrash && (place - lastPlace).magnitude < Fright.SamePlace && !(h.Own && h.Thrown)) return; // that crash has been heard
            lastAt = Time.time; lastPlace = place; var set = h.Woman ? women : men; int n = (h.Woman ? womenDeck : menDeck).Next(set.Length);
            Said.Add(System.FormattableString.Invariant($"{Time.time:F1}s {h.Name} ({(h.Woman ? "woman" : "man")}{(h.Thrown ? ", thrown out" : "")}) scream {n + 1} of {set.Length}, {(car.chaseCamera != null ? (place - car.chaseCamera.transform.position).magnitude : 0f):F0} m off")); if (Said.Count > 60) Said.RemoveAt(0); if (n < 0) return;
            var g = new GameObject("Scream"); var v = new Voice { Src = g.AddComponent<AudioSource>(), Low = g.AddComponent<AudioLowPassFilter>(), Of = h }; voices.Add(v);
            v.Src.playOnAwake = false; v.Src.clip = set[n]; v.Src.spatialBlend = h.Own ? .4f : 1f; v.Src.rolloffMode = AudioRolloffMode.Logarithmic; v.Src.minDistance = h.Open ? 20f : 12f; v.Src.maxDistance = Reach * 2f; v.Src.dopplerLevel = 0f; v.Src.volume = 1f; Carry(v); v.Src.Play(); // as recorded: no change of pitch, which is what sounds fake
        }

        void Carry(Voice v)
        {
            var h = v.Of; var at = h.At != null ? h.At.position + Vector3.up : v.Src.transform.position;
            if (h.Thrown) { var d = h.Own ? car.Thrown : traffic.BodyOf(h.Who as TrafficCar); if (d != null && d.Pelvis != null) at = d.Pelvis.position; }
            v.Src.transform.position = at; float far = car.chaseCamera != null ? (at - car.chaseCamera.transform.position).magnitude : 0f; v.Low.cutoffFrequency = Mathf.Min(h.Open || h.Own && car.Cockpit ? 22000f : h.Own ? 6500f : 3200f, Mathf.Lerp(22000f, 3500f, far / Reach));
        }

        void Tidy() { for (int i = voices.Count - 1; i >= 0; i--) if (voices[i].Src == null || !voices[i].Src.isPlaying && !AudioListener.pause) { if (voices[i].Src != null) Destroy(voices[i].Src.gameObject); voices.RemoveAt(i); } }
        void OnDestroy() { foreach (var v in voices) if (v.Src != null) Destroy(v.Src.gameObject); }
    }
}
