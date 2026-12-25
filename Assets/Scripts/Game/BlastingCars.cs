using System.Collections.Generic;
using SurviveI95.Sim;
using UnityEngine;

namespace SurviveI95.Game
{
    /// <summary>
    /// Every so often a car goes by with its music up far too loud: dembow, merengue or bachata, as anyone who has driven
    /// in Miami knows. First you hear only the bass through its bodywork, a long way off; as it comes near the tune opens
    /// up, and as it passes the pitch falls and it fades away behind. Mostly it's a lifted pickup. The tracks are our own
    /// (Tools/make_blasters.py, Resources/CarMusic). Works without the recordings GameAudio needs.
    /// </summary>
    public class BlastingCars : MonoBehaviour
    {
        /// <summary>Off for before-and-after comparisons and quiet recordings.</summary>
        public static bool On = true;
        /// <summary>Seconds of quiet between one and the next, about.</summary>
        public static float GapFrom = 35f, GapTo = 95f;
        const int AtOnce = 2;
        const float Reach = 340f, SoundSpeed = 343f;

        static readonly string[] Tracks = { "dembow_1", "merengue_1", "bachata_1", "dembow_2", "merengue_2", "bachata_2" };
        /// <summary>Who does this: how much likelier than a sedan. Work vehicles, taxis, buses and bikes never do.</summary>
        static readonly Dictionary<string, float> Likely = new Dictionary<string, float> { { "lifted_pickup", 7f }, { "pickup", 2.5f }, { "coupe", 3f }, { "convertible", 3f }, { "suv", 1.6f }, { "hatchback", 1.6f }, { "luxury", 1.2f }, { "sedan", 1f }, { "station_wagon", .4f }, { "minivan", .4f } };

        class Blaster { public TrafficCar Car; public AudioSource Sound; public AudioLowPassFilter Walls; public float Level, Near, Age; public string Track; public bool WindowsUp, Leaving; }
        readonly List<Blaster> blasting = new List<Blaster>();
        readonly List<string> bag = new List<string>();
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        PlayerCar car; TrafficManager traffic; float nextAt, lookAt; int played;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var car = FindAnyObjectByType<PlayerCar>();
            if (car == null || car.GetComponent<BlastingCars>() != null) return;
            if (Resources.Load<AudioClip>("CarMusic/" + Tracks[0]) == null) { Debug.LogWarning("[Audio] no car music (run python3 Tools/make_blasters.py)"); return; }
            car.gameObject.AddComponent<BlastingCars>();
        }

        void Start() { car = GetComponent<PlayerCar>(); nextAt = Time.time + Random.Range(12f, 25f); } // the first one soon, so nobody misses it

        void OnDestroy() { foreach (var b in blasting) if (b.Sound != null) Destroy(b.Sound.gameObject); }

        // ---------------------------------------------------------------- what reaches you (plain numbers, so they can be checked)

        /// <summary>How loud at this distance (m), 0 to 1. Gentler than the open air's, so a car closing at 130 mph is heard coming.</summary>
        public static float Loudness(float d) => Mathf.Pow(11f / Mathf.Max(11f, d), .85f) * Mathf.Clamp01((Reach - d) / 120f);

        /// <summary>The highest note that gets out (Hz): next to you everything, far off only the bass, through steel and glass.</summary>
        public static float Opening(float d, bool windowsUp, bool insideCar)
        {
            float open = Mathf.Lerp(Mathf.Log(windowsUp ? 1500f : 11000f), Mathf.Log(260f), Mathf.Pow(Mathf.InverseLerp(8f, 190f, d), .6f));
            return Mathf.Exp(open) * (insideCar ? .6f : 1f);
        }

        /// <summary>The Doppler shift: opening is how fast the distance grows (m/s, negative while it closes).</summary>
        public static float Pitch(float opening) => Mathf.Clamp(SoundSpeed / (SoundSpeed + opening), .72f, 1.35f);

        // ---------------------------------------------------------------- every frame

        void Update()
        {
            if (traffic == null) traffic = GetComponent<TrafficManager>();
            if (traffic == null || traffic.Sim == null || car.Path == null || car.Sim == null) return;
            if (Time.timeScale <= 0f) return; // paused: the sound stops where it is and carries on after
            bool quiet = !On || car.InMenu;
            if (!quiet && Time.time >= nextAt && Time.time >= lookAt && blasting.Count < AtOnce) { lookAt = Time.time + .5f; var c = Pick(); if (c != null) Begin(c, null); }
            var ear = Camera.main != null ? Camera.main.transform : transform; var mine = transform.forward * car.Sim.Speed;
            for (int i = blasting.Count - 1; i >= 0; i--)
            {
                var b = blasting[i]; var c = b.Car;
                bool gone = !(Here(traffic.Sim.Cars, c) || Here(traffic.Sim.Oncoming, c));
                if (gone || c.Wrecked || quiet) b.Leaving = true;
                Where(c, out var at, out var ahead);
                if (!gone) b.Sound.transform.position = at + Vector3.up;
                var to = b.Sound.transform.position - ear.position; float d = Mathf.Max(1f, to.magnitude), opening = gone ? 0f : Vector3.Dot(ahead * c.Speed - mine, to / d);
                // Stuck beside it in traffic, a minute is enough: the driver gets a call and turns it down.
                b.Age += Time.deltaTime; if (d < 40f) b.Near += Time.deltaTime; if (b.Near > 60f || b.Age > 150f) b.Leaving = true;
                b.Level = Mathf.MoveTowards(b.Level, b.Leaving ? 0f : 1f, Time.deltaTime / (b.Leaving ? 1.2f : .8f));
                if (b.Leaving && b.Level <= 0f || opening > 0f && d > Reach) { Destroy(b.Sound.gameObject); blasting.RemoveAt(i); nextAt = Mathf.Max(nextAt, Time.time + (On ? Random.Range(GapFrom, GapTo) : 1f)); continue; }
                b.Sound.volume = Loudness(d) * b.Level * (car.Cockpit ? .75f : .95f);
                b.Sound.pitch = Pitch(opening);
                b.Walls.cutoffFrequency = Opening(d, b.WindowsUp, car.Cockpit);
                b.Sound.spread = Mathf.Lerp(90f, 10f, d / 40f); // beside you it's a whole car wide
            }
        }

        static bool Here(IReadOnlyList<TrafficCar> list, TrafficCar c) { for (int i = 0; i < list.Count; i++) if (list[i] == c) return true; return false; }

        void Where(TrafficCar c, out Vector3 at, out Vector3 ahead)
        {
            float t = Mathf.Clamp01((Time.time - Time.fixedTime) / Time.fixedDeltaTime), s = Mathf.Lerp(c.PrevS, c.S, t);
            at = car.Path.Point(s, Mathf.Lerp(c.PrevLateral, c.Lateral, t)); ahead = car.Path.Tangent(s) * (Mathf.Cos(c.Yaw) < 0f ? -1f : 1f);
        }

        /// <summary>Someone who is about to go by: coming the other way, or on our side and closing.</summary>
        TrafficCar Pick(string kind = null, float within = 330f)
        {
            float mine = car.Sim.Speed, s0 = car.Sim.RouteS, total = 0f; TrafficCar best = null;
            for (int side = 0; side < 2; side++) foreach (var c in side == 0 ? traffic.Sim.Cars : traffic.Sim.Oncoming)
            {
                if (c.Wrecked || c.Police != null || !Likely.TryGetValue(c.Def.id, out float w) || kind != null && c.Def.id != kind || blasting.Exists(x => x.Car == c)) continue;
                float ds = c.S - s0, v = side == 0 ? c.Speed : -c.Speed, closing = -Mathf.Sign(ds) * (v - mine), d = Mathf.Abs(ds);
                if (d > within || d < 90f || closing < 2.5f || d / closing > 45f) continue; // far enough off to be heard coming
                if (side == 0) w *= 2.5f; // on our side it lasts, so it's worth more
                total += w; if (Random.value * total < w) best = c;
            }
            return best;
        }

        string Begin(TrafficCar c, string track)
        {
            if (track == null) { if (bag.Count == 0) { bag.AddRange(Tracks); if (played == 0) bag.RemoveAt(5); } int i = played == 0 ? 0 : Random.Range(0, bag.Count); track = bag[i]; bag.RemoveAt(i); }
            if (!clips.TryGetValue(track, out var clip)) clips[track] = clip = Resources.Load<AudioClip>("CarMusic/" + track);
            if (clip == null) return "no track " + track;
            played++;
            var go = new GameObject("CarMusic " + track); Where(c, out var at, out _); go.transform.position = at + Vector3.up;
            var s = go.AddComponent<AudioSource>(); s.clip = clip; s.loop = true; s.playOnAwake = false; s.volume = 0f; s.priority = 60;
            // Loudness and Doppler are worked out here, smoothly; Unity only places it left and right.
            s.spatialBlend = 1f; s.dopplerLevel = 0f; s.rolloffMode = AudioRolloffMode.Linear; s.minDistance = 5000f; s.maxDistance = 6000f;
            s.time = Random.value * clip.length * .95f;
            var b = new Blaster { Car = c, Track = track, Sound = s, Walls = go.AddComponent<AudioLowPassFilter>(), WindowsUp = Random.value < .25f };
            b.Walls.cutoffFrequency = 260f; s.Play(); blasting.Add(b);
            return $"{track} from a {c.Def.id} #{c.Id}";
        }

        /// <summary>For tests: blast [track or style|status|off|on] [vehicle kind].</summary>
        public string Command(string what, string kind)
        {
            if (what == "off" || what == "on") { On = what == "on"; nextAt = Time.time; return "car music " + what; }
            if (what != "status" && what != "")
            {
                string track = System.Array.Find(Tracks, t => t.StartsWith(what)); if (track == null && what != "any") return "no such music; there's " + string.Join(", ", Tracks);
                var c = Pick(kind); return c == null ? "nobody" + (kind != null ? " in a " + kind : "") + " is about to pass; try again in a moment" : Begin(c, track);
            }
            var sb = new System.Text.StringBuilder($"{played} so far, next in {Mathf.Max(0f, nextAt - Time.time):F0} s");
            foreach (var b in blasting) sb.Append(System.FormattableString.Invariant($" | {b.Track} {b.Car.Def.id}#{b.Car.Id} {Vector3.Distance(b.Sound.transform.position, transform.position):F0} m ds={b.Car.S - car.Sim.RouteS:F0} vol {b.Sound.volume:F2} pitch {b.Sound.pitch:F2} up to {b.Walls.cutoffFrequency:F0} Hz"));
            return sb.ToString();
        }
    }
}
