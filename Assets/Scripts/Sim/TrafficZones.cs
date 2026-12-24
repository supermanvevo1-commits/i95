using System.Collections.Generic;
using SurviveI95.World;
using UnityEngine;

namespace SurviveI95.Sim
{
    /// <summary>
    /// Work zones (6.3): the closed lane behaves like a lane that ends at the taper, so drivers merge out of it (to the side
    /// with lanes left) and nobody moves into it. The drums, the arrow board and the signs are road objects: drivers steer
    /// clear of them, and anyone can hit them and send them flying. The lower limit comes from RoutePath.LimitMph.
    /// </summary>
    public partial class TrafficSim
    {
        readonly Dictionary<WorkZone, List<RoadObject>> zoneDevices = new Dictionary<WorkZone, List<RoadObject>>();
        readonly Dictionary<WorkZone, int> zonePlaced = new Dictionary<WorkZone, int>();
        public int ZoneMerges;

        /// <summary>Where a closed lane ends (the middle of the taper), if a work zone closes this lane within that distance.</summary>
        float ZoneLaneEnd(float s, int lane, float distance)
        {
            foreach (var z in path.WorkZones)
            {
                if (s > z.End + 75f || z.Start - s > distance) continue; // closed until past the last drum of the taper back out
                if (lane != z.ClosedLane(LaneCount(z.Start))) continue;
                // The lane counts as ending just past the first drum: someone who couldn't get over waits before the taper
                // (the lane-end stop is 30 m short of this), not among the drums.
                return Mathf.Max(s, z.Start + 25f);
            }
            return float.PositiveInfinity;
        }

        /// <summary>Which way to merge out of an ending lane: left only out of a closed right lane.</summary>
        int MergeDir(TrafficCar c)
        {
            int fire = FireMergeDir(c); if (fire != 0) return fire; // toward the lanes open past a fire (6.7)
            if (c.Lane != 0) return -1;
            foreach (var z in path.WorkZones) if (z.Side < 0 && c.S < z.End && z.Start - c.S < LaneEndLook) return 1;
            return -1;
        }

        /// <summary>
        /// Letting someone merge: a car just ahead in the next lane, signaling into this one where its lane ends, gets room. Most
        /// drivers ease off for it (the zipper); the most aggressive don't. Returns the most this driver will accelerate.
        /// </summary>
        float LetIn(TrafficCar c, int i)
        {
            if (c.Traits.Aggression > .75f || c.Wrecked) return float.PositiveInfinity;
            for (int j = i + 1; j < Cars.Count; j++)
            {
                var o = Cars[j];
                float d = o.S - c.S;
                if (d > 30f) break;
                if (o.PendingLane != c.Lane || Mathf.Abs(o.Lane - c.Lane) != 1 || d < c.Length * .5f) continue;
                if (float.IsInfinity(LaneEnd(o.S, o.Lane, 300f))) continue;
                return o.Speed < c.Speed ? -1.5f : 0f;
            }
            return float.PositiveInfinity;
        }

        /// <summary>For tests: where this lane ends within 900 m.</summary>
        public float TestLaneEnd(float s, int lane) => LaneEnd(s, lane, LaneEndLook);

        public static bool IsZoneDevice(RoadObjectKind k) => k == RoadObjectKind.Drum || k == RoadObjectKind.ArrowBoard || k == RoadObjectKind.Sign || k >= RoadObjectKind.Trooper;

        /// <summary>The zone's devices, laid out once: signs from 1,500 ft out, drums S ft apart in the taper and 2S along the
        /// closed lane (S = the posted mph), the arrow board in the closed lane at the end of the taper.</summary>
        List<RoadObject> LayOut(WorkZone z)
        {
            var list = new List<RoadObject>();
            int lanes = LaneCount(z.Start), closed = z.ClosedLane(lanes);
            float posted = path.LimitMph(z.Start - 600f), slow = z.LimitMph(posted);
            int dirIn = z.Side > 0 ? 1 : -1; // from the closed lane toward the open ones, in lateral (+ is right)
            RoadObject Device(RoadObjectKind k, float s, float lat, string text = null)
            {
                var o = new RoadObject { Kind = k, Cause = CrashCause.WorkZone, S = s, Lateral = lat, Dir = dirIn, Text = text };
                Size(o); list.Add(o); return o;
            }
            float hw = path.HalfWidth(z.Start);
            float signLat = z.Side > 0 ? -hw - 1.75f : hw + 3.45f; // on the side of the closure: median shoulder or right shoulder
            string which = z.Side > 0 ? "LEFT" : "RIGHT";
            Device(RoadObjectKind.Sign, z.Start - 460f, hw + 3.45f, "ROAD\nWORK\nAHEAD");
            Device(RoadObjectKind.Sign, z.Start - 300f, signLat, $"{which}\nLANE\nCLOSED\nAHEAD");
            Device(RoadObjectKind.Sign, z.Start - 230f, hw + 3.45f, "SPEEDING\nFINES\nDOUBLED\nWHEN\nWORKERS\nPRESENT").Dir = 0; // the law only doubles them where a sign says so (8.1)
            Device(RoadObjectKind.Sign, z.LimitFrom, hw + 3.45f, $"WORK ZONE\nSPEED\nLIMIT\n{slow:F0}").Dir = 0; // a white limit sign, not a diamond
            Device(RoadObjectKind.Sign, z.End + 150f, hw + 3.45f, "END\nROAD WORK").Dir = 0;
            float taperGap = posted * .3048f, alongGap = 2f * taperGap;
            for (float d = 0f; d <= WorkZone.Taper; d += taperGap)
            {
                float s = z.Start + d, center = LaneCenter(s, closed);
                float outer = center - dirIn * (RoutePath.LaneWidth / 2f - .4f), inner = center + dirIn * (RoutePath.LaneWidth / 2f - .45f);
                Device(RoadObjectKind.Drum, s, Mathf.Lerp(outer, inner, d / WorkZone.Taper));
            }
            Device(RoadObjectKind.ArrowBoard, z.TaperEnd - 15f, LaneCenter(z.TaperEnd, closed) - dirIn * .3f);
            for (float s = z.TaperEnd + alongGap; s <= z.End; s += alongGap)
                Device(RoadObjectKind.Drum, s, LaneCenter(s, closed) + dirIn * (RoutePath.LaneWidth / 2f - .45f));
            // The far end: a short taper back out.
            for (float d = taperGap; d < 60f; d += taperGap)
                Device(RoadObjectKind.Drum, z.End + d, LaneCenter(z.End, closed) + dirIn * (RoutePath.LaneWidth / 2f - .45f) - dirIn * (RoutePath.LaneWidth - .85f) * d / 60f);
            list.Sort((a, b) => a.S.CompareTo(b.S));
            return list;
        }

        /// <summary>Puts each zone's devices on the road as they come into the window around the player.</summary>
        void StepZones(float anchor)
        {
            foreach (var z in path.WorkZones)
            {
                if (z.Start - 500f > anchor + Ahead || z.End + 250f < anchor - Behind) { zonePlaced[z] = 0; continue; }
                if (!zoneDevices.TryGetValue(z, out var list)) zoneDevices[z] = list = LayOut(z);
                zonePlaced.TryGetValue(z, out int n);
                while (n < list.Count && list[n].S < anchor + Ahead)
                {
                    var t = list[n++];
                    if (t.S < anchor - Behind) continue;
                    var o = new RoadObject { Id = ++objectIds, Kind = t.Kind, Cause = t.Cause, S = t.S, Lateral = t.Lateral, PrevS = t.S, PrevLateral = t.Lateral, Dir = t.Dir, Text = t.Text, Announced = true };
                    Size(o); RoadObjects.Add(o);
                }
                zonePlaced[z] = n;
            }
        }

        /// <summary>A jump (place, a new run): everything on the road goes, and the zones lay themselves out again.</summary>
        void ClearObjects()
        {
            foreach (var o in RoadObjects) ObjectRemoved?.Invoke(o);
            RoadObjects.Clear(); thrown.Clear();
            zonePlaced.Clear();
            Fires.Clear();
            Roadside.Clear();
        }

        /// <summary>For tests: the work zones on this road, and how traffic is moving through the nearest one.</summary>
        public string ZoneSpread(float at)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var z in path.WorkZones) sb.Append(System.FormattableString.Invariant($"[{(z.Side > 0 ? "left" : "right")} lane closed {z.Start:F0}-{z.End:F0} limit {z.LimitMph(path.LimitMph(z.Start - 600f)):F0}] "));
            WorkZone near = null; foreach (var z in path.WorkZones) if (near == null || Mathf.Abs(z.Start - at) < Mathf.Abs(near.Start - at)) near = z;
            if (near != null)
            {
                int inClosed = 0, n = 0, queued = 0, devices = 0, moved = 0; float sp = 0f;
                int closed = near.ClosedLane(LaneCount(near.Start));
                foreach (var c in Cars)
                {
                    if (c.S > near.TaperEnd && c.S < near.End) { n++; sp += c.Speed; if (c.Lane == closed && !c.Changing) inClosed++; }
                    if (c.S > near.Start - 400f && c.S < near.TaperEnd && c.Speed < 4f) queued++;
                }
                foreach (var o in RoadObjects) if (IsZoneDevice(o.Kind)) { devices++; if (o.SpeedS > 0f || o.Moved) moved++; }
                sb.Append(System.FormattableString.Invariant($"| inside: {n} cars at {sp / Mathf.Max(1, n) * 2.237f:F0} mph, in the closed lane {inClosed}, stopped before the taper {queued}, devices {devices} (knocked {moved})"));
            }
            return sb.ToString();
        }
    }
}
