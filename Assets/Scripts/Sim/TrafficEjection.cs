using UnityEngine;

namespace SurviveI95.Sim
{
    /// <summary>
    /// People without a seatbelt in a hard crash (7.6, asked by the creator on 2026-12-25: "like in GTA IV"). The car stops and
    /// they don't: out through the windshield at nearly the speed it had, over the hood, and down the road. From then on they're
    /// someone lying in the road, as a thrown motorcyclist is (7.5), so drivers brake and steer around them.
    /// Only a stop toward the nose does it. Hit from behind, the seat catches you.
    /// Real numbers: 91.2% of front-seat occupants buckle up (NHTSA, 2024), pickup drivers less, and 48% of those killed in cars
    /// that year weren't. GameShare makes going without more common than life, or you'd drive for days and never see it.
    /// </summary>
    public partial class TrafficSim
    {
        /// <summary>The share of front-seat occupants who don't buckle up in real life, and how many times that it is here.</summary>
        public const float RealShare = .09f; public static float GameShare = 2.5f;
        /// <summary>The change of speed (m/s) that throws somebody out: it differs by how they sit, 18 mph at the least, everyone by 27.</summary>
        public const float ThrowFrom = 8f, ThrowBy = 12f;
        /// <summary>How far behind the front bumper the windshield is (m).</summary>
        public const float WindshieldBack = 1.75f;
        /// <summary>For tests: everybody without a belt, everybody with one, or as they are.</summary>
        public static bool? TestBelts;
        public int DriversThrown;

        static float Dice(TrafficCar c, uint what) { unchecked { uint h = ((uint)c.Id + what * 7919u) * 2654435761u; h ^= h >> 15; h *= 2246822519u; h ^= h >> 13; return (h >> 8 & 0xffff) / 65536f; } }

        /// <summary>Does this driver wear a seatbelt? Settled by who they are, and the same whenever it's asked. Careless and
        /// aggressive drivers, and people in pickups, go without more often. Troopers always wear theirs.</summary>
        public static bool Belted(TrafficCar c)
        {
            if (c.Police != null) return true;
            if (TestBelts != null) return TestBelts.Value;
            float careless = Mathf.Clamp01(.5f * c.Traits.Aggression + .5f * (1f - c.Traits.Attention));
            float share = RealShare * GameShare * Mathf.Lerp(.35f, 2.1f, careless) * (c.Def.id.Contains("pickup") ? 1.6f : 1f) * (c.AgeBand == AgeBand.Senior || c.AgeBand == AgeBand.Elderly ? .6f : 1f);
            return Dice(c, 41u) >= Mathf.Min(share, .75f);
        }

        struct Out { public TrafficCar Car; public float Speed; }
        readonly System.Collections.Generic.List<Out> goingOut = new System.Collections.Generic.List<Out>();

        /// <summary>A crash just changed this car's speed along the road from one value to another. Whoever is unbelted in it may go out.</summary>
        void MaybeThrow(TrafficCar c, float before, float after)
        {
            if (c.Thrown || IsBike(c)) return;
            float stop = (before - after) * Mathf.Cos(c.Yaw); // toward the nose
            if (stop < Mathf.Lerp(ThrowFrom, ThrowBy, Dice(c, 43u)) || Belted(c)) return;
            c.Thrown = true; c.ThrownAt = Mathf.Abs(before); DriversThrown++;
            if (!c.Wrecked) Wreck(c, 0f); // nobody at the wheel now
            goingOut.Add(new Out { Car = c, Speed = after + (before - after) * .82f }); // the glass and the wheel take some of it
        }

        void ThrowDrivers()
        {
            foreach (var g in goingOut)
            {
                var c = g.Car; float cos = Mathf.Cos(c.Yaw), sin = Mathf.Sin(c.Yaw), ahead = c.Length / 2f - WindshieldBack; const float Seat = -.36f;
                var o = new RoadObject { Id = ++objectIds, Kind = RoadObjectKind.Rider, Rider = c, FromCar = true, Born = clock, Cause = c.Cause == CrashCause.None ? CrashCause.Debris : c.Cause,
                    S = c.S + cos * ahead - sin * Seat, Lateral = c.Lateral + sin * ahead + cos * Seat, Yaw = c.Yaw, PrevYaw = c.Yaw, SpeedS = g.Speed, SpeedLat = c.OffsetVelocity, Up = 1.1f, SpeedUp = Mathf.Clamp(1.6f + Mathf.Abs(g.Speed) * .05f, 1.8f, 3.2f) };
                o.PrevS = o.S; o.PrevLateral = o.Lateral;
                Size(o); RoadObjects.Add(o); Touching(o, c);
                float d = o.S - player.S;
                if (player.Present && d > -80f && d < 260f) { Notice?.Invoke($"No seatbelt: the driver of the {Describe(c.Def, c.Paint)} went through the windshield."); o.Announced = true; }
            }
            goingOut.Clear();
        }

        /// <summary>Their own vehicle, and whoever is touching it (they did the knocking), don't run them over in the same instant.</summary>
        void Touching(RoadObject o, TrafficCar own)
        {
            foreach (var x in Cars) if (x == own || Mathf.Abs(x.S - o.S) < (x.Length + o.Length) / 2f + 1f && Mathf.Abs(x.Lateral - o.Lateral) < (Span(x) + o.Width) / 2f + .3f) x.LastObject = o.Id;
            if (player.Present && Mathf.Abs(player.S - o.S) < player.HalfLength + o.Length / 2f + 1f && Mathf.Abs(player.Lateral - o.Lateral) < player.HalfWidth + o.Width / 2f + .3f) o.PlayerHit = true;
        }

        /// <summary>The player's own driver, thrown out of their car: in the road like anyone else, so drivers see them. The caller
        /// keeps the place up to date and takes it away again.</summary>
        public RoadObject AddPlayerBody(float s, float lateral)
        {
            var o = new RoadObject { Id = ++objectIds, Kind = RoadObjectKind.Rider, FromCar = true, Born = clock, Cause = CrashCause.Player, S = s, Lateral = lateral, PrevS = s, PrevLateral = lateral, Announced = true, PlayerHit = true, Held = true, Up = 1.1f };
            Size(o); RoadObjects.Add(o); Touching(o, null); return o;
        }
        public void RemoveBody(RoadObject o) { if (RoadObjects.Remove(o)) ObjectRemoved?.Invoke(o); }

        /// <summary>For tests: what share of the cars on the road has nobody buckled up in it.</summary>
        public string BeltReport()
        {
            int all = 0, off = 0; foreach (var c in Cars) if (!IsBike(c)) { all++; if (!Belted(c)) off++; }
            return $"{off} of {all} drivers near you wear no seatbelt; thrown out so far {DriversThrown}";
        }
    }
}
