using System;
using System.Collections.Generic;

namespace SurviveI95.Sim
{
    /// <summary>A lane closed for road work, a burning tanker, a wreck you were in: what the hosts may talk about, because it is really there.</summary>
    public struct RadioZone { public float Start, End, LimitMph; public bool Left; }
    public struct RadioFire { public int Id; public float S; public bool Gasoline, Closed, Out; public int LanesOpen; }
    public struct RadioCrash { public int Id; public float At, S; public string Vehicle; public int Others; public bool Wall; }

    /// <summary>The road as it is right now, handed to the news desk by the game. Distances are meters along the route, northbound.</summary>
    public class RadioFacts
    {
        public float S, Minutes, Jam, SouthJam;
        /// <summary>The sun has just gone down, or you've just crossed into Broward.</summary>
        public bool Evening, Broward;
        public readonly List<RadioZone> Zones = new List<RadioZone>(); public readonly List<RadioFire> Fires = new List<RadioFire>(); public readonly List<RadioCrash> Crashes = new List<RadioCrash>();
        /// <summary>What people call that part of the road: near exit 14, Miami Gardens Drive.</summary>
        public Func<float, string> Place;
        internal string Near(float s) => Place?.Invoke(s) ?? "";
        public bool Is(string moment) => moment == "evening" ? Evening : moment == "broward" ? Broward : moment == "rush" && Jam > .35f;
    }

    /// <summary>One report: its lines, and the name of this wording of it, so it is never read twice.</summary>
    public class RadioReport { public string Id; public string[] Say; }

    /// <summary>
    /// The news desk (M7d.1): turns what is really on the road into traffic reports. It never makes anything up, because a driver who
    /// slows down for road work that isn't there stops listening. A wreck you were in comes out three to six minutes later, as if
    /// somebody had to call it in. Ordinary wrecks miles ahead can't be reported: the game hasn't put cars there yet.
    /// </summary>
    public class RadioNews
    {
        readonly int seed; readonly Dictionary<int, float> crashReady = new Dictionary<int, float>(); readonly Dictionary<int, string> fireStage = new Dictionary<int, string>(); readonly Dictionary<int, float> fireSeen = new Dictionary<int, float>(); float clock;
        /// <summary>Goes up when there is something new worth hearing at the next break.</summary>
        public int Fresh { get; private set; }
        public RadioNews(int seed) { this.seed = seed; }

        public const float ZoneAhead = 16000f, CrashForget = 1200f;

        static string Stage(RadioFire f) => f.Out && !f.Closed ? "open" : f.LanesOpen > 0 ? "lanes" + f.LanesOpen : f.Out ? "out" : "burning";

        public void Step(float now, RadioFacts road)
        {
            clock = now; if (road == null) return;
            foreach (var c in road.Crashes) if (!crashReady.ContainsKey(c.Id)) crashReady[c.Id] = c.At + 180f + 180f * (float)new Random(seed ^ c.Id * 7919).NextDouble();
            foreach (var c in road.Crashes) if (crashReady[c.Id] <= now && !announced.Contains(c.Id)) { announced.Add(c.Id); Fresh++; }
            foreach (var f in road.Fires) { string stage = Stage(f); if (fireStage.TryGetValue(f.Id, out var was) && was == stage) continue; if (was == null) fireSeen[f.Id] = now; fireStage[f.Id] = stage; Fresh++; }
        }
        readonly HashSet<int> announced = new HashSet<int>();

        /// <summary>News that can't wait for the song to end: a tanker burning on your road, not yet behind you. (Tornadoes and evacuations join it in M11.)</summary>
        public RadioReport Big(RadioFacts road, Func<string, bool> used)
        {
            if (road == null) return null;
            foreach (var f in road.Fires)
            {
                if (f.Out || f.S < road.S - 200f || used("fire" + f.Id + ".break")) continue; string at = road.Near(f.S), what = f.Gasoline ? "gasoline" : "diesel";
                return new RadioReport { Id = "fire" + f.Id + ".break", Say = new[] { $"We're breaking in with this. A {what} tanker is on fire on ninety-five northbound, {at}.", "If you're coming up on smoke, slow down now and leave the car ahead of you some room. Stay out of the shoulder; the fire engines need it." } };
            }
            return null;
        }

        /// <summary>The road as it stands this minute: the most useful things first, each in words not used before on this drive.</summary>
        public List<RadioReport> Traffic(RadioFacts road, int most, Func<string, bool> used)
        {
            var list = new List<RadioReport>(); if (road == null) return list;
            void Say(string id, params string[][] ways)
            {
                if (list.Count >= most) return; int start = Math.Abs((id.GetHashCodeStable() ^ seed) % ways.Length);
                for (int i = 0; i < ways.Length; i++) { int w = (start + i) % ways.Length; if (used(id + "." + w)) continue; list.Add(new RadioReport { Id = id + "." + w, Say = ways[w] }); return; }
            }
            foreach (var f in road.Fires)
            {
                string at = road.Near(f.S), stage = Stage(f); if (f.S < road.S - 3000f) continue;
                if (stage == "burning") { if (clock - fireSeen[f.Id] > 150f) Say($"fire{f.Id}.burn", new[] { $"That tanker's still burning on ninety-five northbound, {at}. " + (f.Closed ? "Troopers have the road closed." : "Troopers are on the way.") }, new[] { $"No change on the tanker fire {at}. If you can see it, you're close enough." }); } // not on the heels of the bulletin
                else if (stage == "out") Say($"fire{f.Id}.out", new[] { $"The tanker fire {at} is out. The road's still closed while they foam it down and clear it." }, new[] { $"They've knocked down that tanker fire {at}. Next comes the tow truck, and the tow truck is slow." });
                else if (stage == "open") Say($"fire{f.Id}.open", new[] { $"Ninety-five northbound is open again {at}. The tanker's gone. Thank a firefighter." });
                else Say($"fire{f.Id}.lanes{f.LanesOpen}", new[] { $"At the tanker fire {at}, they've got " + (f.LanesOpen == 1 ? "one lane" : f.LanesOpen == 2 ? "two lanes" : f.LanesOpen == 3 ? "three lanes" : "more lanes") + " open now. Take turns, please." });
            }
            foreach (var c in road.Crashes)
            {
                if (!crashReady.TryGetValue(c.Id, out float ready) || clock < ready || clock > c.At + CrashForget || used($"crash{c.Id}.0") || used($"crash{c.Id}.1")) continue; string at = road.Near(c.S);
                string with = c.Others <= 0 ? "" : c.Others == 1 ? " and one other car" : c.Others == 2 ? " and two others" : c.Others == 3 ? " and three others" : " and a good many others";
                if (c.Others <= 0) Say($"crash{c.Id}", new[] { $"A caller reports {c.Vehicle} " + (c.Wall ? "into the wall" : "in a crash by itself") + $" on ninety-five northbound, {at}. Nobody else involved. It found the only thing there to hit." }, new[] { $"We had one {at}: {c.Vehicle}, all on its own. If that was you, we hope you're all right, and we'd slow down a little." });
                else Say($"crash{c.Id}", new[] { $"Crash on ninety-five northbound, {at}: {c.Vehicle}{with}. The caller used some words I can't." }, new[] { $"We're getting word of a wreck {at}. That's {c.Vehicle}{with}. If you were behind it, that's what that was." });
            }
            int next = -1; for (int i = 0; i < road.Zones.Count; i++) { var z = road.Zones[i]; if (z.End < road.S || z.Start - road.S > ZoneAhead) continue; if (next < 0 || z.Start < road.Zones[next].Start) next = i; }
            if (next >= 0)
            {
                var z = road.Zones[next]; string side = z.Left ? "left" : "right", other = z.Left ? "right" : "left", at = road.Near(z.Start), limit = Number(z.LimitMph);
                Say("zone" + next, new[] { $"Road work northbound {at}: the {side} lane's closed. The limit drops to {limit} through there, and they mean it." }, new[] { $"Heading north, get out of the {side} lane before you reach the work zone {at}. It ends whether you're ready or not." },
                    new[] { $"Orange drums on the {side} side northbound, {at}. Move {other} early, and it costs you nothing. Move {other} late, and you'll meet people." }, new[] { $"That {side} lane closure is still up northbound {at}. {char.ToUpper(limit[0]) + limit.Substring(1)} through the work zone. There are folks out there on foot." });
            }
            if (road.Jam > .6f) Say("jam", new[] { "Ninety-five northbound is at a crawl. Stop and go, and then stop again." }, new[] { "Northbound, that's the evening rush at full strength. When it moves, don't believe it. It'll stop again." }, new[] { "Northbound is packed solid. Changing lanes won't help you. The lane you leave is the one that moves." });
            else if (road.Jam > .2f) Say("slow", new[] { "Ninety-five northbound is filling up. It's moving, but it's thinking about it." }, new[] { "Northbound's getting heavy. Leave yourself some room; the brake lights are coming in waves." });
            else Say("clear", new[] { "Ninety-five northbound is... clear. For now. Nobody touch anything." }, new[] { "Northbound's moving at the limit, and well past it. Ease off a little. The road's not going anywhere." });
            if (road.SouthJam > .5f) Say("southjam", new[] { "Southbound into Miami, it's jammed. If you're going north, enjoy the view of it, and keep your eyes front." });
            else Say("southclear", new[] { "Southbound into Miami is moving fine." });
            return list;
        }

        static string Number(float mph) { switch ((int)Math.Round(mph / 5f) * 5) { case 45: return "forty-five"; case 50: return "fifty"; case 55: return "fifty-five"; case 60: return "sixty"; case 65: return "sixty-five"; default: return ((int)mph).ToString(); } }
    }

    static class RadioWords
    {
        /// <summary>The same number for the same word on every computer (the built-in one changes from run to run).</summary>
        public static int GetHashCodeStable(this string s) { unchecked { int h = 17; foreach (char c in s) h = h * 31 + c; return h & 0x7fffffff; } }
    }
}
