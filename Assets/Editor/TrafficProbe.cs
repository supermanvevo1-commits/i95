using System;
using System.Collections.Generic;
using System.Linq;
using SurviveI95.Game;
using UnityEditor;
using UnityEngine;

namespace SurviveI95.EditorTools
{
    /// <summary>Numbers for how traffic moves and sounds. "gfx sway id" writes down a vehicle's lean every frame, "gfx sway" says how it went:
    /// how far, how fast the lean changed, and how often it changed its mind. "gfx hear" is what's coming out of the speakers and which songs are on.</summary>
    public static class TrafficProbe
    {
        static readonly List<(float t, float roll, float push)> log = new List<(float, float, float)>(); static PlayerCar car; static int id; static string who = "";

        public static string Sway(PlayerCar player, string[] a)
        {
            if (a.Length > 3) { car = player; id = int.Parse(a[3]); log.Clear(); EditorApplication.update -= Note; EditorApplication.update += Note; var c = car.GetComponent<TrafficManager>().Sim.Cars.Find(o => o.Id == id); who = c == null ? "nobody" : c.Def.id; return "watching " + who; }
            EditorApplication.update -= Note; if (log.Count < 10) return "nothing written down"; float fastest = 0f, jump = 0f; int turns = 0; float dir = 0f, turnAt = log[0].roll;
            for (int i = 1; i < log.Count; i++)
            {
                float dt = log[i].t - log[i - 1].t; if (dt <= 0f) continue; float rate = (log[i].roll - log[i - 1].roll) / dt; fastest = Mathf.Max(fastest, Mathf.Abs(rate)); jump = Mathf.Max(jump, Mathf.Abs(log[i].push - log[i - 1].push) / dt);
                if (Mathf.Abs(log[i].roll - turnAt) > .25f) { float now = Mathf.Sign(log[i].roll - turnAt); if (dir != 0f && now != dir) turns++; dir = now; turnAt = log[i].roll; }
            }
            var line = string.Join(" ", Enumerable.Range(0, 16).Select(k => log[Mathf.Min(log.Count - 1, k * log.Count / 16)].roll.ToString("F1")));
            return FormattableString.Invariant($"{who}: {log.Count} frames, {log[log.Count - 1].t - log[0].t:F1} s, lean {log.Min(x => x.roll):F1} to {log.Max(x => x.roll):F1} deg, fastest {fastest:F0} deg/s, push {log.Min(x => x.push):F1} to {log.Max(x => x.push):F1} m/s2, quickest build {jump:F0} m/s3, changed direction {turns} times; lean over time: {line}");
        }

        static void Note()
        {
            if (!EditorApplication.isPlaying || car == null) { EditorApplication.update -= Note; return; } var c = car.GetComponent<TrafficManager>().Sim.Cars.Find(o => o.Id == id); if (c == null || c.View == null || Time.deltaTime <= 0f || log.Count > 0 && log[log.Count - 1].t == Time.time) return;
            var body = c.View.GetType().GetField("Body").GetValue(c.View); var push = c.View.GetType().GetField("Push"); log.Add((Time.time, (float)body.GetType().GetProperty("Roll").GetValue(body), push != null ? (float)push.GetValue(c.View) : 0f)); if (log.Count > 3000) log.RemoveAt(0);
        }

        class Worst { public float Build, Rate, Lean, Push, WasPush, WasRoll, At = -1f; public string Who; }
        static readonly Dictionary<object, Worst> worst = new Dictionary<object, Worst>();
        /// <summary>The same for everybody at once: who had the most sudden sideways push since "gfx sway all on".</summary>
        public static string All(PlayerCar player, bool start)
        {
            EditorApplication.update -= NoteAll; if (start) { car = player; worst.Clear(); EditorApplication.update += NoteAll; return "watching everybody"; }
            return $"{worst.Count} vehicles; " + string.Join(" | ", worst.Values.OrderByDescending(w => w.Push).Take(9).Select(w => FormattableString.Invariant($"{w.Who} push {w.Push:F1} m/s2 built at {w.Build:F0} m/s3, lean {w.Lean:F1} deg at most {w.Rate:F0} deg/s")));
        }
        static void NoteAll()
        {
            if (!EditorApplication.isPlaying || car == null) { EditorApplication.update -= NoteAll; return; } if (Time.deltaTime <= 0f) return;
            foreach (var c in car.GetComponent<TrafficManager>().Sim.Cars)
            {
                if (c.View == null || c.Wrecked || Mathf.Abs(c.S - car.Sim.S) > 120f) continue; if (!worst.TryGetValue(c, out var w)) worst[c] = w = new Worst { Who = c.Def.id + "#" + c.Id }; if (w.At == Time.time) continue; var body = c.View.GetType().GetField("Body").GetValue(c.View); float roll = (float)body.GetType().GetProperty("Roll").GetValue(body), push = (float)c.View.GetType().GetField("Push").GetValue(c.View), dt = Time.time - w.At;
                if (w.At > 0f && dt < .1f && dt > 0f) { w.Build = Mathf.Max(w.Build, Mathf.Abs(push - w.WasPush) / dt); w.Rate = Mathf.Max(w.Rate, Mathf.Abs(roll - w.WasRoll) / dt); w.Lean = Mathf.Max(w.Lean, Mathf.Abs(roll)); w.Push = Mathf.Max(w.Push, Mathf.Abs(push)); } w.At = Time.time; w.WasPush = push; w.WasRoll = roll;
            }
        }

        static readonly float[] heard = new float[8192];
        public static string Hear()
        {
            double sum = 0; for (int ch = 0; ch < 2; ch++) { AudioListener.GetOutputData(heard, ch); foreach (float x in heard) sum += x * x; } double db = 10 * Math.Log10(sum / (2 * heard.Length) + 1e-12);
            var songs = UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include).Where(s => s.clip != null && (s.clip.name.StartsWith("merengue") || s.clip.name.StartsWith("bachata") || s.clip.name.StartsWith("dembow")));
            return FormattableString.Invariant($"out {db:F1} dB, time {(Time.timeScale > 0f ? "running" : "stopped")}, listener {(AudioListener.pause ? "paused" : "on")} {AudioListener.volume:F2}; ") + string.Join(" | ", songs.Select(s => FormattableString.Invariant($"{s.clip.name} {(s.isPlaying ? "playing" : "still")} at {s.time:F1} s vol {s.volume:F2} pitch {s.pitch:F2}")));
        }
    }
}
