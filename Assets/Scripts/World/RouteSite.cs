using System;
using System.Collections.Generic;
using UnityEngine;

namespace SurviveI95.World
{
    /// <summary>markup: dollars a gallon over the state average, for a station. color: its brand's, as hex. mascot: the statue on its
    /// roof. truck, dish and truckColor: the food truck on its lot. style: how a station is built (Game/SiteGeo.Styles.cs): night, travel,
    /// neon or deco. shelf: what the store asks against an ordinary one (1.5 is half again as much).</summary>
    [Serializable] public class SiteRow { public string id, kind, name, street, color, mascot, truck, dish, truckColor, style; public float nearS, at, length, depth, markup, shelf; public bool e85, rough; }
    [Serializable] public class SiteFile { public SiteRow[] sites; }

    /// <summary>Something solid on a lot: a box square to the lot. Low ones (an island, a wheel stop) stand under a trailer's floor
    /// but still stop its wheels, so they count too. Height is only for drawing.
    /// Heading (radians) is for cars; everything else is square to the lot.
    public class LotBox { public float S, Lat, HalfS, HalfLat, Height, Heading; public string Kind; }

    public enum BayKind
    {
        /// <summary>Drive in forward, stop on the marks, leave it for the yard's own driver.</summary>
        PullThrough,
        /// <summary>A door straight behind you once you've pulled past it.</summary>
        Straight,
        /// <summary>A door at 90 degrees to the yard, between two parked trailers: the alley dock.</summary>
        Alley,
        /// <summary>Beside a pump.</summary>
        Pump,
        /// <summary>Over a gas station's underground tanks, where a tanker drops its load.</summary>
        FuelDrop
    }

    /// <summary>
    /// A place to stop on a lot. For a door, S and Lat are the middle of the door at the dock's face and Heading is the way the
    /// truck points when it's backed in (radians, 0 along the lot's length, + right). For the rest, S and Lat are the middle
    /// of the marked box.
    /// </summary>
    public class LotBay { public string Name; public BayKind Kind; public float S, Lat, Heading; public bool Diesel; }

    /// <summary>
    /// A lot beside an exit road (10.5d): a truck yard or a gas station. It is a flat rectangle with its own straight
    /// "road" down the middle, so the driving works there exactly as on the highway, but with room to turn around and back up:
    /// distance runs along the exit road, the offset runs away from it (the exit road is on the lot's left). Two openings in
    /// the exit road's wall lead in and out. Beyond the lot the world ends at its fence.
    /// </summary>
    public class RouteSite
    {
        public const float Lane = RoutePath.LaneWidth, GateWidth = 36f, GateInset = 6f, WallOut = RoutePath.ExitHalf + RoutePath.ExitWallGap;
        public SiteRow Row; public RouteJunction Exit; public RoutePath Lot;
        public float Length, Depth;
        public float Half => Depth / 2f;
        public bool IsStation => Row.kind == "station";
        /// <summary>The lot's corner by the exit road where it begins, and its directions along and away from the road.</summary>
        public Vector3 Origin, Along, Away;
        public readonly List<LotBox> Boxes = new List<LotBox>();
        public readonly List<LotBay> Bays = new List<LotBay>();
        /// <summary>Customers' cars, solid wherever they are right now (10.8).</summary>
        public readonly List<LotBox> Movers = new List<LotBox>();
        /// <summary>Everything drawn here that a person would bump into, once it has been drawn (Game/SiteGeo.Solid.cs). Null until then: the boxes alone.</summary>
        public WalkMask Bumps;
        /// <summary>The store you can walk into (10.8), at a gas station.</summary>
        public StorePlan Store { get; private set; }
        public float InFrom => GateInset; public float InTo => GateInset + GateWidth;
        public float OutFrom => Length - GateInset - GateWidth; public float OutTo => Length - GateInset;
        public bool GateAt(float lotS) => lotS >= InFrom && lotS <= InTo || lotS >= OutFrom && lotS <= OutTo;

        /// <summary>A world point in the lot's own terms: distance along it and offset from its middle.</summary>
        public void ToLot(Vector3 world, out float s, out float lat)
        {
            var d = world - Origin; s = d.x * Along.x + d.z * Along.z; lat = d.x * Away.x + d.z * Away.z - Half;
        }

        public Vector3 World(float s, float lat, float up = 0f) => Origin + Along * s + Away * (lat + Half) + Vector3.up * (GroundY(s) - Origin.y + up);
        public float GroundY(float s) => Lot.Center(Mathf.Clamp(s, 0f, Lot.Length)).y;

        /// <summary>The nearest point on the exit road to a world point: distance along it and offset right of its middle.</summary>
        public void ToExitRoad(Vector3 world, out float s, out float lat)
        {
            var road = Exit.road; float best = float.MaxValue; s = 0f;
            float from = Mathf.Max(0f, Row.at - 60f), to = Mathf.Min(road.Length, Row.at + Length + 60f);
            for (float q = from; q <= to; q += 4f) { var c = road.Center(q); float d = (c.x - world.x) * (c.x - world.x) + (c.z - world.z) * (c.z - world.z); if (d < best) { best = d; s = q; } }
            for (int i = 0; i < 3; i++) { var c = road.Center(s); var t = road.Tangent(s); s = Mathf.Clamp(s + (world.x - c.x) * t.x + (world.z - c.z) * t.z, 0f, road.Length); }
            var at = road.Center(s); var r = road.Right(s); lat = (world.x - at.x) * r.x + (world.z - at.z) * r.z;
        }

        /// <summary>Is the exit road's right-hand wall open here, at one of the lot's driveways?</summary>
        public bool OpenAt(float exitS)
        {
            if (exitS < Row.at - 10f || exitS > Row.at + Length + 10f) return false;
            ToLot(Exit.road.Point(exitS, WallOut), out float s, out _); return GateAt(s);
        }

        /// <summary>Is a world point on this lot, or within margin of it?</summary>
        public bool Covers(float x, float z, float margin = 0f)
        {
            ToLot(new Vector3(x, 0f, z), out float s, out float lat);
            return s > -margin && s < Length + margin && Mathf.Abs(lat) < Half + margin;
        }

        public static RouteSite Place(SiteRow row, RouteJunction exit)
        {
            var road = exit.road; var site = new RouteSite { Row = row, Exit = exit, Length = row.length, Depth = row.depth };
            var a = road.Center(row.at); var b = road.Center(row.at + row.length);
            var t = new Vector3(b.x - a.x, 0f, b.z - a.z).normalized; var r = new Vector3(t.z, 0f, -t.x);
            // Far enough out that the exit road, which bends a little, never crosses the lot's edge.
            float out_ = 0f;
            for (float q = row.at - 25f; q <= row.at + row.length + 25f; q += 5f)
            {
                var c = road.Center(q) - a; float s = c.x * t.x + c.z * t.z;
                if (s > -25f && s < row.length + 25f) out_ = Mathf.Max(out_, c.x * r.x + c.z * r.z);
            }
            site.Along = t; site.Away = r; site.Origin = a + r * (out_ + WallOut + .6f);
            // The lot's own straight road. Its height follows the exit road beside it, so there's no step at the driveways.
            int n = Mathf.RoundToInt(row.length / RoutePath.Step);
            var file = new RouteFile { id = row.id, points = new RoutePoint[n + 1], exits = new RouteExit[0], overpasses = new RouteOverpass[0] };
            for (int i = 0; i <= n; i++)
            {
                float s = i * RoutePath.Step; var p = site.Origin + t * s + r * site.Half;
                // The last point sits a hair past the end, so rounding never drops the final five meters.
                file.points[i] = new RoutePoint { x = p.x, y = road.Center(row.at + s).y, z = p.z, s = i == n ? s + .01f : s, lanes = row.depth / RoutePath.LaneWidth };
            }
            file.length = row.length;
            site.Lot = new RoutePath(file, 1, 1, true) { Site = site };
            if (site.IsStation) site.LayStation(); else site.LayYard();
            site.LayFence();
            return site;
        }

        void Box(string kind, float s0, float s1, float lat0, float lat1, float height) =>
            Boxes.Add(new LotBox { Kind = kind, S = (s0 + s1) / 2f, HalfS = (s1 - s0) / 2f, Lat = (lat0 + lat1) / 2f, HalfLat = (lat1 - lat0) / 2f, Height = height });

        void LayFence()
        {
            const float T = .15f;
            Box("fence", -T, T, -Half, Half, 2.4f); Box("fence", Length - T, Length + T, -Half, Half, 2.4f); Box("fence", 0f, Length, Half - T, Half + T, 2.4f);
            // Along the exit road the fence stops at the two driveways.
            Box("fence", 0f, InFrom, -Half - T, -Half + T, 2.4f); Box("fence", InTo, OutFrom, -Half - T, -Half + T, 2.4f); Box("fence", OutTo, Length, -Half - T, -Half + T, 2.4f);
        }

        // ---------------------------------------------------------------- a truck yard
        /// <summary>The warehouse's face: doors look out across the yard from here.</summary>
        public float DockFace => Half - 22f;
        public const float DoorPitch = 4.3f, WingFace = 13f, TrailerLong = 16.15f, TrailerWide = 2.6f;
        /// <summary>Doors along the main dock, by their middle.</summary>
        public readonly List<float> Doors = new List<float>();
        /// <summary>Doors with a parked trailer in them.</summary>
        public readonly List<float> Parked = new List<float>();

        /// <summary>
        /// The main dock runs down the far side, its doors facing the exit road across about 70 m of open yard (real yards
        /// leave at least 36 m in front of a dock for a 53 ft trailer), and a short wing across the near end has one door that
        /// lines up with a truck pulling straight ahead. Trucks that loop around the yard come back with the main dock on the
        /// driver's side, the side drivers back toward because they can see it.
        /// </summary>
        void LayYard()
        {
            Box("warehouse", 26f, Length - 3f, DockFace, Half - 1f, 9f);
            Box("warehouse", 1f, WingFace, -22f, DockFace, 7.5f);
            float middle = 70f;
            for (int i = -8; i <= 9; i++) { float s = middle + i * DoorPitch; if (s > 31f && s < Length - 8f) Doors.Add(s); }
            foreach (float s in Doors)
            {
                int i = Mathf.RoundToInt((s - middle) / DoorPitch);
                // The open door has an empty one on each side, then parked trailers.
                if (Mathf.Abs(i) < 2 || i == 4 || i == -5 || i == 7) continue;
                Parked.Add(s); Box("trailer", s - TrailerWide / 2f, s + TrailerWide / 2f, DockFace - TrailerLong - .2f, DockFace - .2f, 4.1f);
            }
            Bays.Add(new LotBay { Name = "DROP LANE", Kind = BayKind.PullThrough, S = 62f, Lat = -Half + 13f });
            Bays.Add(new LotBay { Name = "DOOR 1", Kind = BayKind.Straight, S = WingFace, Lat = -14f });
            Bays.Add(new LotBay { Name = "DOOR " + (2 + Doors.IndexOf(middle)), Kind = BayKind.Alley, S = middle, Lat = DockFace, Heading = -Mathf.PI / 2f });
            foreach (float s in new[] { InTo + 3f, OutFrom - 3f }) Box("pole", s - .35f, s + .35f, -Half + 1.2f, -Half + 1.9f, 11f);
        }

        // ---------------------------------------------------------------- a gas station
        public const float StoreFrom = 30f, StoreTo = 66f, IslandHalf = .6f;
        public static readonly float[] CarIslands = { -1.5f, 6.5f }, PumpAt = { 42f, 54f };
        public const float TruckIsland = -11.5f;
        /// <summary>Where this station's car pumps stand along the lot: a travel center has a third row. And the canopy's columns.</summary>
        public float[] Pumps => Row.style == "travel" ? TravelPumps : PumpAt; static readonly float[] TravelPumps = { 42f, 54f, 66f };
        public float[] Columns => Row.style == "travel" ? new[] { 39.9f, 48f, 60f, 68.1f } : Row.style == "night" ? new[] { 39.9f, 56.1f } : new[] { 39.9f, 48f, 56.1f };
        /// <summary>The far end of the pump islands.</summary>
        public float PumpEnd => Pumps[Pumps.Length - 1] + 3f;

        /// <summary>
        /// The store at the back, two islands of car pumps under a canopy, a high diesel island for trucks nearer the road,
        /// and beside the driveway the fill caps of the underground tanks, where the tanker stops.
        /// </summary>
        void LayStation()
        {
            Box("store", StoreFrom, StoreTo, Half - 13f, Half - 1f, 5f); Store = new StorePlan(this);
            foreach (float lat in CarIslands)
            {
                Box("island", Pumps[0] - 3f, PumpEnd, lat - IslandHalf, lat + IslandHalf, .15f); foreach (float s in Columns) Box("column", s - .46f, s + .46f, lat - .46f, lat + .46f, 5f);
                foreach (float s in Pumps) foreach (int side in new[] { -1, 1 })
                    Bays.Add(new LotBay { Name = "PUMP " + (Bays.Count + 1), Kind = BayKind.Pump, S = s, Lat = lat + side * (IslandHalf + 1.7f) });
            }
            Box("island", 44f, 52f, TruckIsland - IslandHalf, TruckIsland + IslandHalf, .15f);
            Bays.Add(new LotBay { Name = "TRUCK DIESEL", Kind = BayKind.Pump, S = 48f, Lat = TruckIsland - IslandHalf - 2.1f, Diesel = true });
            Bays.Add(new LotBay { Name = "TANK FILL", Kind = BayKind.FuelDrop, S = 50f, Lat = -Half + 7f });
            foreach (float s in new[] { InTo + 3f, OutFrom - 3f }) Box("pole", s - .35f, s + .35f, -Half + 1f, -Half + 1.7f, 9f);
            // What makes it a place (10.8): a food truck with tables, parking by the store, the dumpsters, and the planted edges.
            Box("foodtruck", 4.6f, 11.8f, Half - 6.6f, Half - 4.2f, 3f); TruckS = 8.9f; TruckLat = Half - 6.6f;
            TruckSpot = new StoreSpot { Kind = SpotKind.Truck, Name = Row.truck, S = TruckS, Lat = TruckLat - .75f, Reach = 1.7f, FaceS = TruckS, FaceLat = TruckLat };
            foreach (var t in new[] { new Vector2(5f, Half - 10.6f), new Vector2(13.2f, Half - 11.2f) }) { Tables.Add(t); Box("table", t.x - .75f, t.x + .75f, t.y - .55f, t.y + .55f, 1f); }
            foreach (float s in new[] { 3.6f, 14.6f }) Box("bulbpole", s - .1f, s + .1f, Half - 13.8f, Half - 13.6f, 3.6f);
            Box("dumpsters", 17.5f, 22.5f, Half - 3.4f, Half - .4f, 1.9f); Box("air", 26.6f, 27.4f, Half - 2.4f, Half - 1.5f, 1.8f);
            Box("ice", 52.5f, 54.5f, Half - 14.15f, Half - 13.25f, 1.9f); Box("propane", 58f, 60.4f, Half - 14.1f, Half - 13.3f, 1.8f);
            for (float s = 70.2f; s < Length - 16f; s += 3f) Stalls.Add(s);
            // Beds of grass with palms in them. A trunk stops you; the bed is a curb, so it stops a car.
            // An island of palms between the way in and the pumps, and one between the pumps and the way out, on the deeper lots.
            if (Depth > 50f && Pumps.Length < 3) foreach (float s in new[] { 66.2f }) Bed(s, s + 2.4f, -2f, Half - 15.5f, 2);
            // The far end was empty pavement: a car wash there, its vacuums beside it, and an island of palms where you turn in.
            Box("carwash", Length - 14.4f, Length - 5.4f, -8.5f, 4.5f, 4f); Box("vacuums", Length - 18.6f, Length - 17.8f, -6.5f, 2.5f, 2.4f); Bed(4.6f, 9.4f, -7.5f, Half - 17.5f, 2);
            Bed(.4f, 3f, -Half + .4f, Half - .4f, 4); Bed(Length - 3f, Length - .4f, -Half + .4f, Half - .4f, 4); Bed(InTo + 1.2f, OutFrom - 1.2f, -Half + .4f, -Half + 2.7f, 2); Bed(Length - 13f, Length - 3.4f, Half - 9f, Half - .6f, 3);
        }

        /// <summary>The food truck's window (where you stand is on the road side of it), its tables, and the parking stalls beside the store.</summary>
        public float TruckS, TruckLat; public StoreSpot TruckSpot { get; private set; } public readonly List<Vector2> Tables = new List<Vector2>(); public readonly List<float> Stalls = new List<float>();
        public float StallLat => Half - 4.2f;
        public readonly List<Vector2> Palms = new List<Vector2>();
        void Bed(float s0, float s1, float lat0, float lat1, int palms)
        {
            Box("bed", s0, s1, lat0, lat1, .16f); bool along = s1 - s0 > lat1 - lat0; bool wide = Mathf.Min(s1 - s0, lat1 - lat0) > 5f;
            for (int i = 0; i < palms; i++)
            {
                float k = (i + .5f) / palms, jog = wide ? (i % 2 == 0 ? .3f : .7f) : .5f; float s = Mathf.Lerp(s0, s1, along ? k : jog), lat = Mathf.Lerp(lat0, lat1, along ? jog : k);
                bool pole = false; foreach (var b in Boxes) pole |= b.Kind == "pole" && Mathf.Abs(b.S - s) < 3.2f && Mathf.Abs(b.Lat - lat) < 2.5f; if (pole) continue; Palms.Add(new Vector2(s, lat)); Box("palm", s - .16f, s + .16f, lat - .16f, lat + .16f, 7f);
            }
        }
    }
}
