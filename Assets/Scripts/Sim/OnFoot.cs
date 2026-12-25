using SurviveI95.World;
using UnityEngine;

namespace SurviveI95.Sim
{
    /// <summary>
    /// The player out of the car at a gas station (10.8): walking the lot and the store, stopped by walls, shelves, pumps and
    /// the car itself. Same terms as the lot: S along it, Lat away from the exit road. Plain C#.
    /// </summary>
    public class OnFoot
    {
        /// <summary>An ordinary walk, and hurrying (m/s).</summary>
        public const float Walk = 1.7f, Hurry = 3.6f, Radius = .27f;
        public readonly RouteSite Site; public float S, Lat;
        /// <summary>Degrees: 0 looks along the lot, 90 away from the exit road. Pitch: + looks up.</summary>
        public float Yaw, Pitch;
        /// <summary>Meters walked, for the bob of the head and the footsteps.</summary>
        public float Walked { get; private set; } public float Speed { get; private set; }
        float vs, vl; static readonly LotBox me = new LotBox { HalfS = Radius, HalfLat = Radius };

        public OnFoot(RouteSite site, float s, float lat, float yaw) { Site = site; S = s; Lat = lat; Yaw = yaw; }
        public bool Indoors => Site.Store != null && Site.Store.Inside(S, Lat);

        /// <summary>Steps out beside the car: the driver's side if the door has room, or whichever side does. Null if none has.</summary>
        public static OnFoot GetOut(DriveSim car)
        {
            if (!car.InLot || car.Site.Store == null || Mathf.Abs(car.Speed) > .3f) return null;
            for (int i = 0; i < 4; i++)
            {
                car.DoorAt(i, out float s, out float lat);
                if (!Blocked(car.Site, car, s, lat)) return new OnFoot(car.Site, s, lat, car.Theta * Mathf.Rad2Deg);
            }
            return null;
        }

        public static bool Blocked(RouteSite site, DriveSim car, float s, float lat)
        {
            if (s < .6f || s > site.Length - .6f || lat < -site.Half + .6f || lat > site.Half - .6f) return true; // not out on the road
            foreach (var b in site.Movers) if (InBox(b, s, lat, Radius)) return true;
            if (Solid(site, s, lat, Radius)) return true;
            return car != null && car.InTheWay(site, Set(s, lat));
        }
        /// <summary>Something here that never moves: a wall, a shelf, a pump, the lot's edge.</summary>
        public static bool Solid(RouteSite site, float s, float lat, float radius)
        {
            if (s < .6f || s > site.Length - .6f || lat < -site.Half + .6f || lat > site.Half - .6f) return true;
            foreach (var b in site.Boxes) if (b.Kind != "store" && b.Kind != "fence" && b.Kind != "bed" && Hits(b, s, lat, radius)) return true;
            if (site.Store != null) foreach (var b in site.Store.Solids) if (Hits(b, s, lat, radius)) return true; return false;
        }
        /// <summary>Within radius of a box that may stand at an angle (a parked car).</summary>
        public static bool InBox(LotBox b, float s, float lat, float radius)
        {
            float ds = s - b.S, dl = lat - b.Lat, c = Mathf.Cos(b.Heading), n = Mathf.Sin(b.Heading); return Mathf.Abs(ds * c + dl * n) < b.HalfS + radius && Mathf.Abs(-ds * n + dl * c) < b.HalfLat + radius;
        }
        static LotBox Set(float s, float lat) { me.S = s; me.Lat = lat; return me; }
        static bool Hits(LotBox b, float s, float lat, float radius) => Mathf.Abs(s - b.S) < b.HalfS + radius && Mathf.Abs(lat - b.Lat) < b.HalfLat + radius;

        /// <summary>One step: ahead and right are -1 to 1. Slides along whatever is in the way.</summary>
        public void Step(float dt, float ahead, float right, bool hurry, DriveSim car)
        {
            float a = Yaw * Mathf.Deg2Rad, c = Mathf.Cos(a), n = Mathf.Sin(a), len = Mathf.Sqrt(ahead * ahead + right * right); if (len > 1f) { ahead /= len; right /= len; }
            float top = hurry ? Hurry : Walk, ease = 1f - Mathf.Exp(-dt * 10f);
            vs = Mathf.Lerp(vs, (ahead * c - right * n) * top, ease); vl = Mathf.Lerp(vl, (ahead * n + right * c) * top, ease);
            float s0 = S, l0 = Lat;
            if (!Blocked(Site, car, S + vs * dt, Lat)) S += vs * dt; else vs = 0f;
            if (!Blocked(Site, car, S, Lat + vl * dt)) Lat += vl * dt; else vl = 0f;
            float moved = Mathf.Sqrt((S - s0) * (S - s0) + (Lat - l0) * (Lat - l0)); Walked += moved; Speed = dt > 0f ? moved / dt : 0f;
        }
    }
}
