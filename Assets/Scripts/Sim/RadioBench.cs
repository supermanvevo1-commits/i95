using System;
using System.Collections.Generic;
using System.Text;

namespace SurviveI95.Sim
{
    /// <summary>
    /// Listens to every station through many drives in a moment, without sound, and counts what a listener would complain about: silence,
    /// two things at once, a song coming back within a trip, a line heard twice, a report about something that wasn't there. All must be 0.
    /// </summary>
    public static class RadioBench
    {
        /// <summary>A made-up drive to test with: 65 mph north from Miami at 3:40 PM, three work zones, a rush, and on some drives a tanker fire and a wreck.</summary>
        public static RadioFacts Road(float t, int seed, out bool fire)
        {
            fire = seed % 3 == 0; var road = new RadioFacts { S = 300f + t * 29f, Minutes = 940f + t / 60f, Place = s => "near mile " + (int)(s / 1609f) };
            road.Jam = Math.Max(0f, Math.Min(1f, (road.Minutes - 950f) / 60f)); road.SouthJam = .1f; road.Evening = road.Minutes > 1080f && road.Minutes < 1100f; road.Broward = road.S > 25300f && road.S < 42000f;
            foreach (float z in new[] { 8000f, 21000f, 33500f, 60000f, 110000f }) road.Zones.Add(new RadioZone { Start = z, End = z + 1000f, Left = z < 30000f, LimitMph = 55f });
            float lit = 420f + seed * 37 % 600; if (fire && t > lit && t < lit + 1100f) { float age = t - lit; road.Fires.Add(new RadioFire { Id = 1, S = 300f + lit * 29f + 900f, Gasoline = true, Closed = age > 160f && age < 1000f, Out = age > 500f, LanesOpen = age > 800f ? 2 : age > 700f ? 1 : 0 }); }
            if (seed % 2 == 0 && t > 700f) road.Crashes.Add(new RadioCrash { Id = 1, At = 700f, S = 300f + 700f * 29f, Vehicle = "a silver sedan", Others = seed % 4 });
            return road;
        }

        public static string Run(RadioFile file, int drives, float minutes, float tripMinutes = 32f)
        {
            int gaps = 0, overlaps = 0, songBack = 0, twice = 0, false_ = 0, missedFire = 0, fires = 0, crashes = 0, crashHeard = 0; float worstFire = 0f, soonest = 1e9f; var talk = new Dictionary<string, float>(); var longest = new Dictionary<string, float>(); var filler = new Dictionary<string, float>(); long aired = 0;
            for (int d = 0; d < drives; d++)
            {
                var sim = new RadioSim(file, d + 1); int tuned = d % sim.Stations.Count; sim.Tuned = tuned; var lastSong = new Dictionary<string, float>(); var said = new HashSet<string>(); var was = new RadioItem[sim.Stations.Count]; string lineWas = ""; float fireFrom = -1f; bool fireSaid = false, crashSaid = false; float talkFor = 0f; const float dt = .25f;
                for (float t = 0f; t < minutes * 60f; t += dt)
                {
                    // Halfway through, the listener goes round the dial, as people do.
                    if (d % 2 == 1 && t > 600f) sim.Tuned = tuned = ((int)(t / 200f) + d) % sim.Stations.Count;
                    var road = Road(t, d + 1, out bool fire); sim.Step(dt, road);
                    for (int i = 0; i < sim.Stations.Count; i++)
                    {
                        var s = sim.Stations[i]; string id = s.Def.id;
                        if (s.Now == null || s.At < 0f || s.At >= s.Now.Length || s.Now.Spoken && s.Now.Lines.Count == 0) gaps++;
                        if (s.Now.Spoken && s.Now.Lines.Count > 0 && s.Line == null) gaps++;
                        if (s.Over != null && s.Now.Spoken) overlaps++;
                        if (s.Now != was[i])
                        {
                            was[i] = s.Now; aired++;
                            if (s.Now.Song != null && !s.Def.talkShow) { string key = id + s.Now.Song.id; if (lastSong.TryGetValue(key, out float before)) { soonest = Math.Min(soonest, t - before); if (t < tripMinutes * 60f) songBack++; } lastSong[key] = t; }
                        }
                        if (s.Now.Spoken && t < tripMinutes * 60f) { talk.TryGetValue(id, out float n); talk[id] = n + dt; }
                    }
                    var on = sim.Stations[tuned]; var line = on.Line; string now = line == null ? "" : on.Def.id + line.Id + line.Text;
                    if (now != lineWas) { lineWas = now; if (line != null) { if (!said.Add(line.Text) && line.Text.Length > 32) twice++; // hello, caller, is everyone's
                        if (line.Id.StartsWith("zone") && !Ahead(road, line.Id)) false_++; if (line.Id.StartsWith("fire")) { if (road.Fires.Count == 0) false_++; fireSaid = true; if (fireFrom >= 0f) { worstFire = Math.Max(worstFire, t - fireFrom); fireFrom = -1f; } } if (line.Id.StartsWith("crash")) { crashSaid = true; if (t < 700f + 180f || t > 700f + RadioNews.CrashForget + 60f) false_++; } } }
                    if (road.Fires.Count > 0 && !fireSaid && fireFrom < 0f) fireFrom = t;
                    talkFor = line != null ? talkFor + dt : 0f; longest.TryGetValue(on.Def.id, out float l); longest[on.Def.id] = Math.Max(l, talkFor);
                }
                if ((d + 1) % 3 == 0 && !sim.Stations[d % sim.Stations.Count].Def.nonstop) /* a station with no news can't mention it */ { fires++; if (!fireSaid) missedFire++; } if ((d + 1) % 2 == 0) { crashes++; if (crashSaid) crashHeard++; }
            }
            var sb = new StringBuilder($"{drives} drives of {minutes:0} min, {aired} things aired: silence {gaps}, two at once {overlaps}, songs back within a {tripMinutes:0} min trip {songBack} (soonest {soonest / 60f:0.0} min), lines heard twice {twice}, false reports {false_}; ");
            sb.Append($"tanker fires never mentioned {missedFire} of {fires} (longest wait {worstFire:0} s); own wreck on the news in {crashHeard} of {crashes}. Talk on a trip:");
            foreach (var t in talk) sb.Append($" {t.Key} {t.Value / (drives * tripMinutes * 60f) * 100f:0}% (longest {(longest.TryGetValue(t.Key, out float l) ? l : 0f):0} s)"); return sb.ToString();
        }

        static bool Ahead(RadioFacts road, string id) { int n = id[4] - '0'; return n < road.Zones.Count && road.Zones[n].End > road.S - 1500f; }
    }
}
