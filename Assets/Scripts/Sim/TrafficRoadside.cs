using System.Collections.Generic;
using SurviveI95.World;
using UnityEngine;

namespace SurviveI95.Sim
{
    public enum RoadsideKind { Mowing, Tow }

    /// <summary>A crew working on the right shoulder (6.6, placed after the creator's note): what's there and where.</summary>
    public class RoadsideScene
    {
        public RoadsideKind Kind;
        public float S;
        public TrafficCar Truck;
        internal bool Announced;
        public readonly List<RoadObject> Objects = new List<RoadObject>();
    }

    /// <summary>
    /// Where ramps really are on a Florida interstate (6.6, reworked 2026-12-05 after the creator: "placing a random ramp in
    /// the road doesn't make sense"). Not driving in traffic, but parked on the right shoulder at work:
    /// - A mowing crew. Highway contractors mow the right of way all year (more often in the wet growing season, April to
    ///   October). Their pickup and open trailer park on the shoulder with the gate down to unload, behind a MOWING AHEAD sign
    ///   and a few cones, while a tractor mows the grass beside the road. Daytime only.
    /// - A tow truck loading a disabled car. A rollback parks on the shoulder and tilts its bed to the ground, with cones behind
    ///   it, to winch up a car that broke down or ran off into the grass. Any time of day.
    /// Each is set ahead of the player, out of sight, on a straight stretch of shoulder away from exits, bridges and work
    /// zones. To launch off one, the player has to pull onto the shoulder, line up, go through the cones, and hit it fast:
    /// a choice, not an accident. Traffic moves over for them (Florida's Move Over law).
    /// </summary>
    public partial class TrafficSim
    {
        public readonly List<RoadsideScene> Roadside = new List<RoadsideScene>();
        /// <summary>How often a crew turns up on the stretch ahead, per hour: mowing in the day (half as often in winter),
        /// tow trucks loading any time (breakdowns on I-95 here are an everyday thing).</summary>
        public float MowingPerHour = .7f, TowsPerHour = .8f;
        float roadsideNext = 30f;
        public int MowingScenes, TowScenes;

        void StepRoadside(float dt, float anchor)
        {
            for (int k = Roadside.Count - 1; k >= 0; k--)
            {
                var sc = Roadside[k];
                if (sc.S < anchor - Behind + 100f) { EndRoadside(sc); Roadside.RemoveAt(k); continue; }
                // The mower works its way along the grass.
                foreach (var o in sc.Objects) if (o.Kind == RoadObjectKind.Tractor) { o.PrevS = o.S; o.S += .9f * dt; }
                if (!sc.Announced && player.Present && sc.S - player.S < 450f && sc.S > player.S)
                {
                    sc.Announced = true;
                    Notice?.Invoke(sc.Kind == RoadsideKind.Mowing ? "A mowing crew is working on the right shoulder ahead, trailer gate down." : "A tow truck is loading a car on the right shoulder ahead, bed tilted down.");
                }
            }
            roadsideNext -= dt;
            if (roadsideNext > 0f) return;
            float hour = Mathf.Repeat(DayMinutes, 1440f) / 60f;
            bool day = hour > 7.5f && hour < 16.5f;
            float mow = day ? MowingPerHour * (Season == Season.Winter ? .5f : 1f) : 0f, tow = TowsPerHour;
            float total = mow + tow;
            roadsideNext = total > 0f ? -Mathf.Log(1f - (float)crashRng.NextDouble() * .999f) * 3600f / total : 600f;
            if (total <= 0f) return;
            StartRoadside(crashRng.NextDouble() * total < mow ? RoadsideKind.Mowing : RoadsideKind.Tow, anchor + CR(700f, 1150f));
        }

        /// <summary>Is the right shoulder here a sensible place to work: straight-ish, no exit or ramp, no bridge, no work zone,
        /// no other crew?</summary>
        bool GoodShoulder(float s)
        {
            if (s < 500f || s > path.Length - 800f) return false;
            for (float t = s - 350f; t <= s + 80f; t += 25f)
            {
                if (path.IsBridge(t) || path.InGate(t) || Mathf.Abs(path.Curvature(t)) > 1f / 900f) return false;
                if (Mathf.FloorToInt(path.Lanes(t) + .2f) != Mathf.FloorToInt(path.Lanes(s) + .2f)) return false;
            }
            foreach (var j in path.Junctions) if (Mathf.Abs(j.divergeS - s) < 450f || Mathf.Abs(j.mergeS - s) < 450f) return false;
            if (path.File.exits != null) foreach (var e in path.File.exits) if (e.s > s - 400f && e.s < s + 700f) return false;
            foreach (var z in path.WorkZones) if (s > z.Start - 700f && s < z.End + 300f) return false;
            foreach (var r in Roadside) if (Mathf.Abs(r.S - s) < 600f) return false;
            foreach (var f in Fires) if (Mathf.Abs(f.S - s) < 800f) return false;
            return true;
        }

        /// <summary>Sets up a crew on the shoulder at about s (searching ahead for a good spot). Returns what it did.</summary>
        public string StartRoadside(RoadsideKind kind, float s)
        {
            float at = -1f;
            for (float t = s; t < s + 600f; t += 40f) if (GoodShoulder(t)) { at = t; break; }
            if (at < 0f) return "no good shoulder near " + s.ToString("F0");
            var def = pool.Find(v => v.id == (kind == RoadsideKind.Mowing ? "landscape_trailer" : "rollback"));
            if (def == null) return "no vehicle for it";
            float hw = path.HalfWidth(at);
            // Parked on the shoulder, hazards on: the pull-over rules keep it there (and make traffic move over for it).
            var truck = Create(def, DriverKind.Truck, at, 0, 0f);
            truck.PullingOver = true; truck.PullOverLeft = float.PositiveInfinity; truck.ShoulderOffset = truck.Offset = 3.3f;
            truck.Lateral = LaneCenter(at, 0) + 3.3f; truck.PrevLateral = truck.Lateral; truck.Desired = 0f; truck.HoldDesired = true; truck.StayInLane = true; truck.PhoneShare = 0f;
            var sc = new RoadsideScene { Kind = kind, S = at, Truck = truck };
            float rear = at - def.lengthM / 2f, shoulderMid = truck.Lateral;
            RoadObject Put(RoadObjectKind k, float ps, float lat, string text = null, int dir = 0)
            {
                var o = new RoadObject { Id = ++objectIds, Kind = k, Cause = CrashCause.WorkZone, S = ps, Lateral = lat, PrevS = ps, PrevLateral = lat, Text = text, Dir = dir, Announced = true };
                Size(o); RoadObjects.Add(o); sc.Objects.Add(o); return o;
            }
            // Cones (drums here) closing the shoulder behind the work: the MUTCD's shoulder taper, short.
            for (int i = 0; i < 3; i++) Put(RoadObjectKind.Drum, rear - 45f + i * 14f, hw + 2.6f - i * .8f);
            if (kind == RoadsideKind.Mowing)
            {
                Put(RoadObjectKind.Sign, at - 320f, hw + 4.4f, "MOWING\nAHEAD", 1); // on the grass, clear of a car on the shoulder
                Put(RoadObjectKind.Tractor, at + 35f, hw + 7.5f);
                MowingScenes++;
            }
            else
            {
                // The car it came for: broken down or run off into the grass beside the bed.
                Put(RoadObjectKind.DisabledCar, rear + 2f, hw + 6.5f);
                TowScenes++;
            }
            Roadside.Add(sc);
            return System.FormattableString.Invariant($"{kind} at {at:F0} ({at - lastAnchor:F0} m ahead), ramp foot at {rear:F0}, lateral {shoulderMid:F1}");
        }

        /// <summary>Somebody you called has come (9.5): parked on the shoulder in front of you, lights on, until PullOverLeft lets it go.</summary>
        public TrafficCar SendHelp(string vehicle, float s, float lateral)
        {
            var def = pool.Find(v => v.id == vehicle); if (def == null || s > path.Length - 200f) return null; float at = s + def.lengthM * .5f, shoulder = Mathf.Max(3.1f, lateral - LaneCenter(at, 0)); foreach (var c in Cars) if (Mathf.Abs(c.S - at) < def.lengthM && Mathf.Abs(c.Lateral - LaneCenter(at, 0) - shoulder) < 1.6f) return null;
            var truck = Create(def, DriverKind.Truck, at, 0, 0f); truck.PullingOver = true; truck.PullOverLeft = float.PositiveInfinity; truck.ShoulderOffset = truck.Offset = shoulder; truck.Lateral = truck.PrevLateral = LaneCenter(at, 0) + shoulder; truck.Desired = 0f; truck.HoldDesired = true; truck.StayInLane = true; truck.PhoneShare = 0f; return truck;
        }

        void EndRoadside(RoadsideScene sc)
        {
            foreach (var o in sc.Objects) if (RoadObjects.Remove(o)) ObjectRemoved?.Invoke(o);
        }

        /// <summary>For tests: the crews out on the shoulder, and where.</summary>
        public string RoadsideSpread(float at)
        {
            var sb = new System.Text.StringBuilder(System.FormattableString.Invariant($"mowing={MowingScenes} tows={TowScenes} next in {roadsideNext:F0} s | "));
            foreach (var r in Roadside) sb.Append(System.FormattableString.Invariant($"[{r.Kind} d={r.S - at:F0} truck #{r.Truck.Id} lateral {r.Truck.Lateral:F1} speed {r.Truck.Speed:F1}] "));
            return sb.ToString();
        }
    }
}
