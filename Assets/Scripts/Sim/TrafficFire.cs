using System.Collections.Generic;
using SurviveI95.World;
using UnityEngine;

namespace SurviveI95.Sim
{
    /// <summary>A tanker fire (6.7) and where its response has got to.</summary>
    public class TankerFire
    {
        public float S, Lateral, Radius, MaxRadius, Age;
        /// <summary>How far the pool has spread; the foam beats the burning part back from it.</summary>
        public float Spread = 3f;
        public bool Gasoline, Out;
        public string Stage = "burning";
        /// <summary>How many lanes are open again (counted from the side away from the wreck).</summary>
        public int LanesOpen;
        public bool Closed;
        public int Burned, Hurt;
        internal bool troopers, engines, ambulance, cleanup, cleared;
        internal float nextOpen;
        public float ClosureS => S - MaxRadius - 70f;
        public float ClosureEnd => S + MaxRadius + 40f;
    }

    /// <summary>
    /// Tanker fires (6.7). South Florida's gasoline comes in by ship to Port Everglades and leaves by truck, so tankers are
    /// common on I-95 here; very rarely one crashes and burns (a jackknife, a car under its side, or the player). A gasoline
    /// tanker carries about 8,500 gallons: the burning pool spreads across the lanes in seconds, anything in it is wrecked and
    /// its people hurt, and a black column of smoke rises high enough to be seen for miles. The response comes in the order it
    /// really does: troopers close the road, fire engines knock the fire down with foam, ambulances treat the hurt, a tow truck
    /// and a hazmat crew clear the wreck, and the lanes reopen one at a time, the one farthest from the wreck first. A real
    /// closure lasts hours (the 2023 tanker fire under I-95 in Philadelphia brought the road down and closed it for 12 days);
    /// here the timeline runs at a third of real time so a run isn't stopped for an evening.
    /// </summary>
    public partial class TrafficSim
    {
        public readonly List<TankerFire> Fires = new List<TankerFire>();
        public int TankerFires;
        /// <summary>Real minutes per game minute on the response timeline.</summary>
        public const float FireTimeScale = 3f;
        // The response, in real minutes after the fire starts: troopers about 8, the first engines about 10 (Miami-Dade Fire
        // Rescue's typical response), ambulances about 11; foam knocks a gasoline fire down in about 15 more; the tow and hazmat
        // crew at about 30; lanes reopen from about 35, one every 5 minutes; the last with the wreck gone at about 55.
        const float TroopersAt = 8f, EnginesAt = 10f, AmbulanceAt = 11f, KnockdownTook = 15f, CleanupAt = 30f, ReopenAt = 35f, ReopenEvery = 5f, ClearedAt = 55f;
        static float Game(float realMinutes) => realMinutes * 60f / FireTimeScale;

        /// <summary>A tanker that crashed may rupture and burn: gasoline far more readily than diesel.</summary>
        void MaybeIgnite(TrafficCar c, float speedAtCrash)
        {
            if (c.Def == null || !c.Def.fuelHazard || speedAtCrash < 12f) return;
            foreach (var f in Fires) if (Mathf.Abs(f.S - c.S) < 300f) return;
            if (Chance(c.Def.id == "tanker_gasoline" ? .3f : .12f)) Ignite(c);
        }

        public TankerFire Ignite(TrafficCar tanker)
        {
            bool gas = tanker.Def.id != "tanker_diesel";
            var f = new TankerFire { S = tanker.S, Lateral = tanker.Lateral, Gasoline = gas, MaxRadius = gas ? 22f : 14f, Radius = 3f };
            Fires.Add(f); TankerFires++;
            if (!tanker.Wrecked) Wreck(tanker, Chance(.5f) ? 1.2f : -1.2f);
            SetCause(tanker, CrashCause.TankerFire, float.PositiveInfinity);
            if (player.Present && Mathf.Abs(f.S - player.S) < 2500f)
                Notice?.Invoke(f.S > player.S ? $"A {(gas ? "gasoline" : "diesel")} tanker is on fire ahead!" : $"A {(gas ? "gasoline" : "diesel")} tanker is on fire behind you!");
            return f;
        }

        /// <summary>The player's own tanker, over on its side with fuel in it (10.5d): the same fire, and the same answer to it.</summary>
        public TankerFire IgnitePlayer(float s, float lateral)
        {
            var f = new TankerFire { S = s, Lateral = lateral, Gasoline = true, MaxRadius = 22f, Radius = 3f };
            Fires.Add(f); TankerFires++; Notice?.Invoke("Your tanker is on fire! Troopers and fire engines are on the way."); return f;
        }

        /// <summary>Is the road shut by a fire between here and there?</summary>
        public bool ClosedBetween(float from, float to)
        {
            foreach (var f in Fires) if (f.Closed && f.LanesOpen == 0 && f.S > from && f.S < to) return true;
            return false;
        }

        /// <summary>A tanker jackknifes and burns: the rarest incident on the schedule.</summary>
        string StartTankerFire(float lo, float hi)
        {
            foreach (var c in Cars)
                if (c.S >= lo && c.S <= hi && c.Def.fuelHazard && !c.Wrecked && c.Speed > 12f)
                {
                    c.Speed *= .8f;
                    Ignite(c);
                    return $"{c.Def.id}#{c.Id} jackknifes and burns at {c.S:F0}";
                }
            return "no tanker around";
        }

        void StepFires(float dt, float anchor)
        {
            for (int k = Fires.Count - 1; k >= 0; k--)
            {
                var f = Fires[k];
                f.Age += dt;
                if (f.S < anchor - Behind - 600f || f.S > anchor + Ahead + 3000f) { RemoveResponders(f); Fires.RemoveAt(k); continue; }
                // The pool spreads across the lanes in seconds; foam beats it back.
                float knock = f.engines ? Mathf.Clamp01((f.Age - Game(EnginesAt + 1f)) / Game(KnockdownTook)) : 0f;
                if (!f.Out) { f.Spread = Mathf.Min(f.MaxRadius, f.Spread + 1.5f * dt); f.Radius = f.Spread * (1f - knock); }
                if (knock >= 1f && !f.Out) { f.Out = true; f.Radius = 0f; f.Stage = "out"; }
                Burn(f);
                if (!f.troopers && f.Age > Game(TroopersAt))
                {
                    f.troopers = true; f.Closed = true; f.Stage = "road closed";
                    int lanes = LaneCount(f.ClosureS);
                    for (int l = 0; l < lanes; l++) Responder(RoadObjectKind.Trooper, f.ClosureS + (l % 2) * 6f, LaneCenter(f.ClosureS, l), .5f * ((l & 1) == 0 ? 1f : -1f));
                    FireNotice(f, "Troopers are closing the road ahead of the fire.");
                }
                if (!f.engines && f.Age > Game(EnginesAt))
                {
                    f.engines = true; f.Stage = "fighting the fire";
                    Responder(RoadObjectKind.FireEngine, f.S - f.MaxRadius - 22f, f.Lateral + 3f, 0f);
                    Responder(RoadObjectKind.FireEngine, f.S - f.MaxRadius - 22f, f.Lateral - 3f, 0f);
                    FireNotice(f, "Fire engines are on the scene, laying down foam.");
                }
                if (!f.ambulance && f.Age > Game(AmbulanceAt))
                {
                    f.ambulance = true;
                    Responder(RoadObjectKind.Ambulance, f.S - f.MaxRadius - 45f, path.HalfWidth(f.S) + 1.6f, 0f);
                    if (f.Hurt > 0) FireNotice(f, $"Ambulances are treating {f.Hurt} {(f.Hurt == 1 ? "person" : "people")} hurt in the fire.");
                }
                if (!f.cleanup && f.Age > Game(CleanupAt))
                {
                    f.cleanup = true; f.Stage = "clearing the wreck";
                    Responder(RoadObjectKind.TowTruck, f.S + 25f, f.Lateral, 0f);
                    Responder(RoadObjectKind.Hazmat, f.S - 12f, path.HalfWidth(f.S) + 1.5f, 0f);
                    FireNotice(f, "A tow truck and a hazmat crew are clearing the wreck.");
                    f.nextOpen = f.Age + Game(ReopenAt - CleanupAt);
                }
                if (f.cleanup && f.Closed && f.Age > f.nextOpen && f.LanesOpen < LaneCount(f.S))
                {
                    f.LanesOpen++; f.nextOpen = f.Age + Game(ReopenEvery);
                    f.Stage = $"{f.LanesOpen} lane{(f.LanesOpen == 1 ? "" : "s")} open";
                    FireNotice(f, f.LanesOpen == 1 ? "One lane is open again past the fire." : $"{f.LanesOpen} lanes are open again past the fire.");
                }
                if (!f.cleared && f.Age > Game(ClearedAt))
                {
                    f.cleared = true; f.Closed = false; f.Stage = "cleared";
                    RemoveResponders(f);
                    foreach (var c in Cars) if (c.Wrecked && Mathf.Abs(c.S - f.S) < f.MaxRadius + 10f) c.S = -1e6f; // towed away; the window drops them
                    FireNotice(f, "The road is open again.");
                }
            }
        }

        void FireNotice(TankerFire f, string line)
        {
            if (player.Present && Mathf.Abs(f.S - player.S) < 3000f) Notice?.Invoke(line);
        }

        /// <summary>Anything in the burning pool: traffic wrecked and its people hurt; the player's car scorched.</summary>
        void Burn(TankerFire f)
        {
            if (f.Out || f.Radius < .5f) return;
            foreach (var c in Cars)
            {
                if (c.Involved && c.Cause == CrashCause.TankerFire) continue;
                float ds = c.S - f.S, dl = c.Lateral - f.Lateral;
                if (ds * ds + dl * dl > f.Radius * f.Radius) continue;
                if (!c.Wrecked) Wreck(c, Chance(.5f) ? .6f : -.6f);
                SetCause(c, CrashCause.TankerFire, float.PositiveInfinity);
                c.Involved = true; f.Burned++; f.Hurt += IsBike(c) ? 1 : crashRng.Next(1, 3);
                CountSingle(c, "fire");
            }
        }

        float fireNoticeAt = -99f;
        /// <summary>The player in the flames: heat through the car, every second it stays.</summary>
        void PlayerInFire(DriveSim car)
        {
            foreach (var f in Fires)
            {
                if (f.Out) continue;
                float ds = player.S - f.S, dl = player.Lateral - f.Lateral;
                if (ds * ds + dl * dl > f.Radius * f.Radius || car.Air > 3f) continue;
                car.ApplyVehicleHit(0f, 0f, 0f, 0f, .06f * lastDt, 0f, 0f, 0f, 0f);
                if (clock - fireNoticeAt > 3f) { fireNoticeAt = clock; Notice?.Invoke("You're driving through the fire! Get out of it!"); }
            }
        }

        /// <summary>The burning pool ahead: everyone stops short of it (a driver doesn't drive into flames).</summary>
        float FireAhead(TrafficCar c)
        {
            float best = float.PositiveInfinity;
            foreach (var f in Fires)
            {
                if (f.Out || f.Radius < .5f) continue;
                float d = f.S - f.Radius - c.S - c.Length / 2f - 6f;
                if (d < -f.Radius || d > 400f || Mathf.Abs(c.Lateral - f.Lateral) > f.Radius + 2f) continue;
                best = Mathf.Min(best, Mathf.Max(0f, d));
            }
            return best;
        }

        /// <summary>The road closed at the troopers' cars: a lane that isn't open yet ends there. Lanes reopen from the side
        /// away from the wreck.</summary>
        float FireLaneEnd(float s, int lane, float distance)
        {
            foreach (var f in Fires)
            {
                if (!f.Closed || s > f.ClosureEnd || f.ClosureS - s > distance) continue;
                if (LaneOpenAt(f, lane)) continue;
                return Mathf.Max(s, f.ClosureS + 5f);
            }
            return float.PositiveInfinity;
        }

        bool LaneOpenAt(TankerFire f, int lane)
        {
            if (f.LanesOpen <= 0) return false;
            int lanes = LaneCount(f.S);
            // Farthest from the wreck first: count from the side away from it.
            bool fromLeft = f.Lateral > 0f; // the wreck on the right: open the left lanes first
            int rank = fromLeft ? lanes - 1 - lane : lane;
            return rank < f.LanesOpen;
        }

        /// <summary>Which way to merge out of a closed lane at a fire: toward the open ones.</summary>
        int FireMergeDir(TrafficCar c)
        {
            foreach (var f in Fires)
                if (f.Closed && c.S < f.ClosureEnd && f.ClosureS - c.S < LaneEndLook && f.LanesOpen > 0)
                    return f.Lateral > 0f ? 1 : -1; // open lanes are on the far side from the wreck
            return 0;
        }

        void Responder(RoadObjectKind kind, float s, float lat, float yaw)
        {
            var o = new RoadObject { Id = ++objectIds, Kind = kind, Cause = CrashCause.TankerFire, S = s, Lateral = lat, PrevS = s, PrevLateral = lat, Yaw = yaw, PrevYaw = yaw, Announced = true };
            Size(o); RoadObjects.Add(o);
        }

        void RemoveResponders(TankerFire f)
        {
            for (int k = RoadObjects.Count - 1; k >= 0; k--)
            {
                var o = RoadObjects[k];
                if (o.Kind < RoadObjectKind.Trooper || Mathf.Abs(o.S - f.S) > 300f) continue;
                RoadObjects.RemoveAt(k); ObjectRemoved?.Invoke(o);
            }
        }

        /// <summary>For tests: sets the nearest tanker ahead on fire, or brings one in to burn.</summary>
        public string ForceTankerFire(float s)
        {
            TrafficCar best = null;
            foreach (var c in Cars) if (c.Def.fuelHazard && !c.Wrecked && c.S > s - 100f && (best == null || Mathf.Abs(c.S - s) < Mathf.Abs(best.S - s))) best = c;
            if (best == null || Mathf.Abs(best.S - s) > 600f)
            {
                var def = pool.Find(v => v.id == "tanker_gasoline");
                if (def == null) return "no tanker in the mix";
                best = Create(def, DriverKind.Truck, s, 0, MphToMs(50f));
            }
            var f = Ignite(best);
            return System.FormattableString.Invariant($"fire at {f.S:F0} lateral {f.Lateral:F1}");
        }

        /// <summary>For tests: each fire, how far along its response is.</summary>
        public string FireSpread(float at)
        {
            if (Fires.Count == 0) return "no fires";
            var sb = new System.Text.StringBuilder();
            foreach (var f in Fires) sb.Append(System.FormattableString.Invariant($"[{(f.Gasoline ? "gasoline" : "diesel")} d={f.S - at:F0} radius={f.Radius:F1} age={f.Age / 60f:F1} game min ({f.Age * FireTimeScale / 60f:F0} real) stage={f.Stage} lanesOpen={f.LanesOpen} burned={f.Burned} hurt={f.Hurt}] "));
            return sb.ToString();
        }
    }
}
