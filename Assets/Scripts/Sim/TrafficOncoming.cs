using System;
using System.Collections.Generic;
using SurviveI95.Data;
using UnityEngine;

namespace SurviveI95.Sim
{
    /// <summary>
    /// Southbound traffic across the median (6.2b). Lighter than ours: each car keeps its lane and follows the one ahead
    /// (the same following model, simpler drivers), and none of them can reach the player over the median wall. They exist so
    /// the other side of I-95 isn't empty, and so a crash on our side slows them too: drivers on the far side slow to look
    /// (rubbernecking cuts the other direction's flow by roughly an eighth, Masinick and Teng 2004).
    /// They use TrafficCar so they're drawn and heard like ours; Yaw = pi turns them around.
    /// </summary>
    public partial class TrafficSim
    {
        public readonly List<TrafficCar> Oncoming = new List<TrafficCar>();
        public Action<TrafficCar> OncomingRemoved;
        /// <summary>How many southbound cars to keep around the player. Afternoon flow both ways is about even on this stretch.</summary>
        public int OncomingTarget = -1;
        readonly System.Random oncomingRng;
        float OR(float a, float b) => a + (float)oncomingRng.NextDouble() * (b - a);
        // They come toward the player, so they appear far ahead and leave behind.
        const float OncomingAhead = 1300f, OncomingBehind = 450f;
        public int OncomingSpawned, OncomingLooked;

        /// <summary>Lateral of a southbound lane, counted from their right (the outer edge, west of the median).</summary>
        public float SouthLane(float s, int lane) => -(2f * path.HalfWidth(s) + World.RoutePath.MedianGap) - path.HalfWidth(s) + World.RoutePath.LaneWidth * (lane + .5f);

        VehicleDefinition PickOncomingVehicle(float s)
        {
            float total = 0f;
            for (int i = 0; i < pool.Count; i++) total += weights[i] * VehicleFactor(pool[i], s);
            float r = OR(0f, total);
            for (int i = 0; i < pool.Count; i++) { r -= weights[i] * VehicleFactor(pool[i], s); if (r <= 0f) return pool[i]; }
            return pool[pool.Count - 1];
        }

        TrafficCar SpawnOncoming(float s)
        {
            var def = PickOncomingVehicle(s);
            bool truck = def.category == "freight" || def.category == "recreation";
            int lanes = LaneCount(s);
            int lane = truck ? oncomingRng.Next(0, Mathf.Min(2, lanes)) : Mathf.Min(lanes - 1, (int)(Mathf.Pow(OR(0f, 1f), 1.2f) * lanes));
            float lat = SouthLane(s, lane);
            foreach (var o in Oncoming) if (Mathf.Abs(o.S - s) < Mathf.Lerp(45f, 8f, SouthJam) && Mathf.Abs(o.Lateral - lat) < 2f) return null;
            // Faster toward the median, as on our side; trucks a little under the limit.
            float habit = truck ? OR(-6f, 2f) : OR(-3f, 9f) + lane * 1.5f;
            var c = new TrafficCar
            {
                Id = 1000000 + ++OncomingSpawned, Def = def, Kind = truck ? DriverKind.Truck : DriverKind.Normal, S = s, Lane = lane, Lateral = lat,
                Length = def.lengthM, Width = def.widthM, Mass = MassOf(def), Paint = oncomingRng.Next(0, 1000), Yaw = Mathf.PI, PrevYaw = Mathf.PI,
                SpeedHabit = habit, PendingLane = -1, Phase = OR(0f, 6.28f),
                Traits = new DriverTraits { Attention = OR(.5f, 1f), Aggression = OR(.1f, .7f), LaneDiscipline = .8f }
            };
            c.NoLights = (c.Paint * 31 + c.Id * 17) % 1000 < 12; c.Sheet = SheetFor(def.id);
            c.Desired = CruiseAt(def, habit, s); c.Speed = Mathf.Min(c.Desired, SouthJamSpeed(lane, s));
            c.PrevS = s; c.PrevLateral = lat;
            Oncoming.Add(c);
            return c;
        }

        void StepOncoming(float dt, float anchor)
        {
            if (OncomingTarget < 0) OncomingTarget = Mathf.RoundToInt(Target * .85f);
            for (int k = Oncoming.Count - 1; k >= 0; k--)
            {
                var c = Oncoming[k];
                float d = c.S - anchor;
                if (d < -OncomingBehind || d > OncomingAhead + 200f || c.S < RouteStart || Mathf.Abs(d) > 4000f) { Oncoming.RemoveAt(k); OncomingRemoved?.Invoke(c); }
            }
            // A jump (place, a new run) clears them with ours; then fill the whole window at once.
            if (Oncoming.Count == 0)
                for (int tries = 0; tries < OncomingTarget * 6 && Oncoming.Count < OncomingTarget; tries++)
                {
                    float s = anchor + OR(-OncomingBehind * .8f, OncomingAhead);
                    if (s > RouteStart && s < path.Length - RouteMargin) SpawnOncoming(s);
                }
            else if (tick % 12 == 0 && Oncoming.Count < OncomingTarget)
            {
                float s = anchor + OR(OncomingAhead * .75f, OncomingAhead);
                if (s < path.Length - RouteMargin) SpawnOncoming(s);
            }

            // Ahead of a southbound car is lower s. Sorting by s, the leader is the nearest lower one in the same lane.
            Oncoming.Sort((a, b) => a.S.CompareTo(b.S));
            for (int i = 0; i < Oncoming.Count; i++)
            {
                var c = Oncoming[i];
                c.PrevS = c.S; c.PrevLateral = c.Lateral; c.PrevYaw = c.Yaw;
                float gap = float.PositiveInfinity, leadV = 0f;
                for (int j = i - 1; j >= 0; j--)
                {
                    var o = Oncoming[j];
                    float g = c.S - o.S - (c.Length + o.Length) / 2f;
                    if (g > 200f) break;
                    if (o.Lane == c.Lane) { gap = g; leadV = o.Speed; break; }
                }
                int lanes = LaneCount(c.S);
                if (c.Lane >= lanes) c.Lane = lanes - 1; // a lane that ends: slide over (they rarely end where cars are)
                c.Desired = Mathf.Min(CruiseAt(c.Def, c.SpeedHabit, c.S), SouthJamSpeed(c.Lane, c.S)); // their own rush hour (6.5)
                // A crash scene on our side, ahead of them: everyone over there slows to look.
                c.Rubberneck = 0f;
                foreach (var sc in scenes)
                {
                    float d = c.S - sc.S; // positive while it's still ahead of them
                    if (d < -25f || d > 220f) continue;
                    c.Rubberneck = Mathf.Max(c.Rubberneck, sc.Weight * (d < 50f ? 1f : 1f - (d - 50f) / 170f));
                }
                if (c.Rubberneck > 0f) c.Desired *= Mathf.Lerp(1f, .78f + .17f * ((c.Id * 7919 % 100) / 100f), c.Rubberneck);
                float a = Idm(c.Speed, c.Desired, c.Kind == DriverKind.Truck ? .7f : 1.6f + c.Traits.Aggression, 2.6f, c.Kind == DriverKind.Truck ? 2.1f : 1.7f - .7f * c.Traits.Aggression, 3f, gap, leadV);
                c.Accel = Mathf.Clamp(a, -7.5f, 3f);
                c.Braking = c.Accel < -1.1f;
                c.Speed = Mathf.Max(0f, c.Speed + c.Accel * dt);
                c.S -= c.Speed * dt;
                float want = SouthLane(c.S, c.Lane) + Mathf.Sin(clock * .5f + c.Phase) * (1f - c.Traits.Attention) * .3f;
                c.Lateral = Mathf.MoveTowards(c.Lateral, want, 1.2f * dt);
                c.Yaw = Mathf.PI;
            }
        }

        /// <summary>In their rush hour, the speed the southbound jam allows here: waves that run back up their road (toward higher s)
        /// at about 5 m/s, a few minutes apart.</summary>
        float SouthJamSpeed(int lane, float s)
        {
            if (SouthJam <= 0f) return float.PositiveInfinity;
            float free = MphToMs(65f), slow = MphToMs(15f), base_ = Mathf.Lerp(free, slow, SouthJam);
            float phase = (clock - s / 5f) / 150f + lane * .13f;
            float wave = Mathf.Sin(phase * Mathf.PI * 2f) + .35f * Mathf.Sin(phase * 3.2f * Mathf.PI * 2f);
            return Mathf.Max(0f, base_ + wave * base_ * .85f * SouthJam);
        }

        /// <summary>For tests: how many southbound cars to keep; 0 empties that side now.</summary>
        public void SetOncoming(int n)
        {
            OncomingTarget = n;
            if (n > 0) return;
            foreach (var o in Oncoming) OncomingRemoved?.Invoke(o);
            Oncoming.Clear();
        }

        /// <summary>For tests: southbound cars near a point, and how much they slowed.</summary>
        public string OncomingSpread(float at)
        {
            int n = 0, near = 0, looking = 0; float sp = 0f, spNear = 0f, spFar = 0f; int far = 0;
            foreach (var c in Oncoming)
            {
                n++; sp += c.Speed;
                if (c.Rubberneck > .3f) looking++;
                if (Mathf.Abs(c.S - at) < 60f) { near++; spNear += c.Speed; }
                else if (c.S - at > 400f) { far++; spFar += c.Speed; }
            }
            return System.FormattableString.Invariant($"southbound={n} looking={looking} avgMph={sp / Mathf.Max(1, n) * 2.237f:F1} within60m={near} mph={spNear / Mathf.Max(1, near) * 2.237f:F1} farAhead={far} mph={spFar / Mathf.Max(1, far) * 2.237f:F1}");
        }
    }
}
