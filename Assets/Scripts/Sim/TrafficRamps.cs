using UnityEngine;

namespace SurviveI95.Sim
{
    /// <summary>
    /// Ramps on the road (6.6): a landscaper's trailer with its gate hanging down, a rollback tow truck driving with its bed
    /// tilted. Lined up with one and faster than it, the player drives up the ramp, rising as fast as the ramp slides under
    /// the car, and flies off the top; with too little speed they come down on the bed or hit what's at the front of it. In
    /// the air the player clears traffic below; a roof is something to land on. Rare (about one vehicle in 200 tows a
    /// trailer with its gate down, fewer rollbacks drive tilted), and a trooper who saw it would care: the ticket comes with
    /// police (M8).
    /// </summary>
    public partial class TrafficSim
    {
        public int Launches;
        TrafficCar launchedFrom; float launchAt = -99f;
        float groundNow, riseNow, slopeNow; TrafficCar rideOn;

        /// <summary>
        /// Instead of the usual push between bodies: is the player riding this vehicle's ramp, over it in the air, or on its
        /// roof? Sets the ground under the player. Returns false for an ordinary hit, true when it's been dealt with here.
        /// </summary>
        bool RideOrClear(TrafficCar c, DriveSim car, float dl)
        {
            if (c.Wrecked) return false;
            float xr = player.S - (c.S - c.Length / 2f); // the player's middle, from this vehicle's rear bumper
            // The car climbs on its front wheels and leaves the ramp when they do (about 1.35 m ahead of the middle).
            float topC = VehicleShape.Top(c.Def, xr + car.Car.wheelbase * .5f, out float slope, out bool drivable);
            float topF = VehicleShape.Top(c.Def, xr + player.HalfLength * .85f, out _, out bool frontDrivable);
            float h = car.Air;
            bool aligned = Mathf.Abs(dl) < c.Width / 2f - .4f;
            // Whatever happens at the nose, the bed under the wheels holds the car up.
            if (aligned && drivable && h >= topC - .35f && topC >= groundNow) { groundNow = topC; riseNow = slope * Mathf.Max(0f, player.SpeedS - c.Speed); slopeNow = Mathf.Atan(slope) * Mathf.Rad2Deg; rideOn = c; }
            // Something standing up in front of the nose (the mower, the cab): a crash, unless the car is already above it.
            if (topF > h + .35f && !(frontDrivable && aligned))
            {
                if (!aligned && !VehicleShape.IsRamp(c.Def)) return false; // an ordinary hit, the usual way
                WallHit(c, car, dl);
                return true;
            }
            if (aligned && drivable && h >= topC - .35f)
            {
                // On the ramp or the bed: the surface rises under the car as fast as the car climbs it.
                if (topC >= groundNow) { groundNow = topC; riseNow = slope * Mathf.Max(0f, player.SpeedS - c.Speed); slopeNow = Mathf.Atan(slope) * Mathf.Rad2Deg; rideOn = c; }
                return true;
            }
            // Past either end of it there's nothing under the wheels, so on the ground that's a hit, not a flight over it: without
            // this, anyone running into the back half of your car went straight through (found with the PIT, 8.7).
            if (h >= topC - .05f && (topC > .05f || h > .3f)) { if (topC > groundNow) { groundNow = topC; riseNow = 0f; slopeNow = 0f; } return true; } // over it, or on its roof
            return false;
        }

        /// <summary>Into something on the vehicle (the mower on the trailer, the back of a cab): the closing speed comes out of the
        /// player's car, shared by the masses, with damage like any hit.</summary>
        void WallHit(TrafficCar c, DriveSim car, float dl)
        {
            float closing = player.SpeedS - c.Speed;
            if (closing <= .05f) return;
            float mp = car.Car.mass, mc = c.Mass;
            bool fresh = clock - c.LastPlayerHit > .45f;
            float dv = closing * (fresh ? 1.15f : 1f) * mc / (mp + mc);
            c.Speed += closing * (fresh ? 1.15f : 1f) * mp / (mp + mc);
            float damage = fresh ? .75f * Mathf.Pow(dv / 26f, 2f) : 0f;
            car.ApplyVehicleHit(-.1f, 0f, -dv, 0f, damage, fresh ? Mathf.Min(.5f, dv * .022f) : 0f, 0f, fresh ? closing : 0f, -dl);
            if (!fresh || closing < 1f) return;
            c.LastPlayerHit = clock; c.Involved = true; CrashesWithPlayer++;
            if (c.Cause == CrashCause.None) SetCause(c, CrashCause.Player, float.PositiveInfinity);
            Grudge(c, Grievance.Hit, .3f + closing * .025f);
        }

        /// <summary>After all contacts: tell the car what's under it, and notice a launch and its landing.</summary>
        void SetPlayerGround(DriveSim car)
        {
            car.SetGround(groundNow, riseNow, slopeNow);
            if (rideOn != null && VehicleShape.IsRamp(rideOn.Def)) { launchedFrom = rideOn; launchAt = clock; }
            if (car.Flying && launchedFrom != null && clock - launchAt < .3f && !wasFlying && car.AirSpeed > 2f && clock - launchNoticeAt > 4f)
            {
                Launches++; launchNoticeAt = clock;
                Notice?.Invoke($"Airborne off the {Describe(launchedFrom.Def, launchedFrom.Paint)}! A trooper who saw that would pull you over.");
            }
            if (wasFlying && !car.Flying && car.LastAirTime > .5f)
                Notice?.Invoke(System.FormattableString.Invariant($"{car.LastAirTime:F1} s in the air, {car.LastAirHeight * 3.28f:F0} ft up.{(car.LastLanding > 7f ? " That landing hurt." : "")}"));
            wasFlying = car.Flying;
            groundNow = riseNow = slopeNow = 0f; rideOn = null;
        }
        bool wasFlying; float launchNoticeAt = -99f;

        /// <summary>For tests: puts a ramp vehicle in a lane ahead of the player, holding a steady speed.</summary>
        public TrafficCar PlaceRamp(string id, float s, int lane, float speed)
        {
            var def = pool.Find(v => v.id == id);
            if (def == null) return null;
            var c = Create(def, DriverKind.Truck, s, lane, speed);
            c.Desired = speed; c.HoldDesired = true; c.StayInLane = true;
            return c;
        }
    }
}
