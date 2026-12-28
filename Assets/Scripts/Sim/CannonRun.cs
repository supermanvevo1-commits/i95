using System;
using System.Collections.Generic;
using UnityEngine;

namespace SurviveI95.Sim
{
    /// <summary>The time to beat, written down every kilometer, so your pace is against the same place on the road.</summary>
    [Serializable] public class CannonRecord
    {
        public string who = "THE RECORD"; public float seconds, topMph; public List<float> splits = new List<float>();

        /// <summary>The first record is a game number, not a real one: away from a standstill at 0.3 g or so, then a steady 113 mph.</summary>
        public static CannonRecord First(float length)
        {
            const float Pace = 50.5f, Pull = 3.2f; // m/s, m/s²
            var r = new CannonRecord { topMph = 138f }; float lost = Pace / Pull / 2f;
            for (float d = CannonRun.Split; d < length; d += CannonRun.Split) r.splits.Add(lost + d / Pace);
            r.seconds = lost + length / Pace; return r;
        }

        /// <summary>The record's time after this many meters.</summary>
        public float At(float meters, float length)
        {
            if (meters <= 0f) return 0f; if (meters >= length) return seconds;
            int i = (int)(meters / CannonRun.Split); float from = i == 0 ? 0f : splits[Mathf.Min(i, splits.Count) - 1];
            bool last = i >= splits.Count; float to = last ? seconds : splits[i], start = i * CannonRun.Split, span = last ? length - start : CannonRun.Split;
            return Mathf.Lerp(from, to, (meters - start) / Mathf.Max(1f, span));
        }
        public bool Fits(float length) => seconds > 1f && splits != null && splits.Count == Mathf.CeilToInt(length / CannonRun.Split) - 1;
    }

    /// <summary>
    /// A Cannonballer's run (M10): from a standstill in Miami to a line across the highway in Fort Lauderdale, one clock, and
    /// the pace against the time to beat. The clock starts when the car first moves and stops for nothing: gas, troopers and
    /// wrecks all cost what they take. No scene objects.
    /// </summary>
    public class CannonRun
    {
        public const float Split = 1000f;
        public readonly float Start, Finish; public readonly CannonRecord Record;
        public float Length => Finish - Start;
        public bool Rolling { get; private set; } public bool Done { get; private set; } public bool Busted { get; private set; }
        public float Seconds => (float)clock; public float TopMph { get; private set; } public float Meters { get; private set; }
        public int NearMisses;
        /// <summary>The car was set down somewhere else on the way (a test, or the start again): the time doesn't count.</summary>
        public bool Jumped { get; private set; }
        public readonly List<float> Splits = new List<float>();
        float lastS; double clock; // in double: sixtieths added up in single precision lose half a second over a run

        public CannonRun(float start, float finish, CannonRecord record) { Start = lastS = start; Finish = finish; Record = record != null && record.Fits(finish - start) ? record : CannonRecord.First(finish - start); }

        public bool Over => Done || Busted;
        /// <summary>Seconds behind the record at this place on the road; under zero is ahead of it.</summary>
        public float Behind => Rolling ? Seconds - Record.At(Meters, Length) : 0f;
        public bool Beaten => Done && !Jumped && Seconds < Record.seconds;
        public float AverageMph => Seconds > .1f ? Meters / Seconds * DriveSim.MetersPerSecondToMph : 0f;

        public void Step(float routeS, float speed, float dt)
        {
            if (Over) return;
            float mph = Mathf.Abs(speed) * DriveSim.MetersPerSecondToMph;
            if (!Rolling) { if (mph < 1f) { lastS = routeS; return; } Rolling = true; }
            // An exit road is a little longer or shorter than the highway beside it, so small steps in place are fine.
            if (Mathf.Abs(routeS - lastS) > 150f) Jumped = true;
            lastS = routeS; TopMph = Mathf.Max(TopMph, mph);
            float before = Meters, at = Mathf.Max(Meters, Mathf.Min(Length, routeS - Start)), from = Seconds; clock += dt;
            while (Splits.Count < Record.splits.Count && at >= (Splits.Count + 1) * Split) Splits.Add(from + dt * Mathf.Clamp01(((Splits.Count + 1) * Split - before) / Mathf.Max(.001f, at - before)));
            Meters = at; if (at >= Length) { Done = true; clock += dt * (Mathf.Clamp01((Length - before) / Mathf.Max(.001f, routeS - Start - before)) - 1f); }
        }

        public void Bust() { if (!Done) Busted = true; }

        public CannonRecord AsRecord(string who) => new CannonRecord { who = who, seconds = Seconds, topMph = TopMph, splits = new List<float>(Splits) };

        public static string Time(float s) { int t = Mathf.FloorToInt(Mathf.Max(0f, s) * 10f); return $"{t / 600}:{t / 10 % 60:00}.{t % 10}"; }
        /// <summary>"-4.2" or "+1:05.0".</summary>
        public static string Gap(float s) { float a = Mathf.Abs(s); return (s < 0f ? "-" : "+") + (a < 60f ? a.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) : Time(a)); }
    }
}
