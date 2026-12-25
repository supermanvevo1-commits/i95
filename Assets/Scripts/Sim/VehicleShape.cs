using SurviveI95.Data;
using UnityEngine;

namespace SurviveI95.Sim
{
    /// <summary>
    /// How high a vehicle's top is along its length (6.6), shared by the physics and the models, so what you see is what you
    /// drive onto. x is meters from the rear bumper. Ramp surfaces (a landscaper's trailer gate hanging down, its bed, a
    /// rollback's tilted bed) can be driven up; everything else is a wall to a car below its height and a roof to one above.
    /// </summary>
    public static class VehicleShape
    {
        // A landscaper's pickup and open utility trailer, gate down (12.2 m): gate 1.5 m from the road to the 0.6 m bed (18°),
        // bed, a riding mower strapped at the front of it, the tongue, then the pickup: bed rails, cab, hood.
        public const float GateLength = 1.5f, GateLow = .12f, BedHeight = .6f, MowerFrom = 4f, MowerTo = 5.2f, MowerTop = 1.15f, TongueTo = 6.4f;
        // A rollback tow truck driving with its bed tilted (9.6 m): the bed from the road at the back to 2.9 m at 6.6 m,
        // over the cab (2.6 m tall) and the hood.
        public const float RollbackBed = 6.6f, RollbackLow = .15f, RollbackHigh = 2.9f, RollbackCab = 2.6f;

        public static bool IsRamp(VehicleDefinition d) => d.id == "landscape_trailer" || d.id == "rollback";

        /// <summary>Height of the top at x, the slope there (rise per meter), and whether a car can drive onto it.</summary>
        public static float Top(VehicleDefinition d, float x, out float slope, out bool drivable)
        {
            slope = 0f; drivable = false;
            if (x < 0f || x > d.lengthM) return 0f;
            switch (d.id)
            {
                case "landscape_trailer":
                    if (x < GateLength) { slope = (BedHeight - GateLow) / GateLength; drivable = true; return GateLow + slope * x; }
                    if (x < MowerFrom) { drivable = true; return BedHeight; }
                    if (x < MowerTo) return MowerTop;
                    if (x < TongueTo) { drivable = true; return .55f; }
                    float px = x - TongueTo; // the pickup, 5.8 m
                    return px < 5.8f * .4f ? 1.16f : px < 5.8f * .73f ? 1.88f : 1.05f;
                case "rollback":
                    if (x < RollbackBed) { slope = (RollbackHigh - RollbackLow) / RollbackBed; drivable = true; return RollbackLow + slope * x; }
                    return x < d.lengthM - .3f ? RollbackCab : 1.6f;
            }
            return Height(d);
        }

        /// <summary>The roof of an ordinary vehicle.</summary>
        public static float Height(VehicleDefinition d)
        {
            switch (d.id)
            {
                case "semi": case "tanker_gasoline": case "tanker_diesel": return 4f;
                case "box_truck": return 3.6f;
                case "motorhome": return 3.4f;
                case "coach_bus": return 3.55f;
                case "school_bus": return 3.15f;
                case "fifth_wheel": return 3.7f;
                case "delivery_van": return 2.45f;
                case "lifted_pickup": return 2.3f;
                case "suv": case "minivan": case "pickup": case "suv_boat": return 1.85f;
            }
            return d.category == "motorcycle" ? 1.2f : 1.45f;
        }
    }
}
