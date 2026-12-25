using System.Collections.Generic;

namespace SurviveI95.World
{
    /// <summary>A place in a store where you can do something on foot (10.8).</summary>
    public enum SpotKind { Coffee, HotFood, Cooler, Snacks, Auto, Counter, Restroom, Truck }

    /// <summary>S and Lat: where you stand for it. FaceS and FaceLat: the middle of the thing itself.</summary>
    public class StoreSpot { public SpotKind Kind; public string Name; public float S, Lat, Reach, FaceS, FaceLat; }

    /// <summary>
    /// The inside of a gas station's store (10.8): 36 by 12 meters, about 4,600 sq ft, laid out the way they usually are. The
    /// counter is just inside the door so the clerk can see it, coffee and hot food are where you pass them, and the
    /// coolers are along the back wall so you walk past everything else for a drink. The walls and shelves here are what
    /// you bump into and what's drawn. u runs along the store from its door, v from its glass front to the back.
    /// </summary>
    public class StorePlan
    {
        public const float Long = 36f, Deep = 12f, DoorHalf = 1.1f, Wall = .2f, Ceiling = 3.4f;
        public readonly RouteSite Site; public readonly float DoorS, FrontLat;
        public readonly List<LotBox> Solids = new List<LotBox>();
        public readonly List<StoreSpot> Spots = new List<StoreSpot>();
        /// <summary>Where the clerk stands, facing the door side.</summary>
        public float ClerkS, ClerkLat;

        public StorePlan(RouteSite site)
        {
            Site = site; DoorS = (RouteSite.StoreFrom + RouteSite.StoreTo) / 2f; FrontLat = site.Half - Deep - 1f; const float E = Long / 2f;
            // The shell, with the door in the middle of the front.
            Add("front", -E, -DoorHalf, 0f, Wall, 5f); Add("front", DoorHalf, E, 0f, Wall, 5f); Add("wall", -E, E, Deep - Wall, Deep, 5f); Add("wall", -E, -E + Wall, 0f, Deep, 5f); Add("wall", E - Wall, E, 0f, Deep, 5f);
            // Three rows of shelves with room to pass between them, and the coolers behind.
            foreach (float v in new[] { 3.2f, 5.7f, 8.2f }) Add("shelf", -14.5f, -3.2f, v - .45f, v + .45f, 1.6f);
            Add("cooler", -17.4f, -1.2f, 11.05f, Deep - Wall, 2.5f);
            Add("coffee", -E + Wall, -E + .85f, 1.6f, 6.6f, .95f);
            Add("hot", .2f, 4.2f, 11.1f, Deep - Wall, .95f);
            Add("auto", 6f, 10.6f, 11.25f, Deep - Wall, 1.9f);
            // The counter: its front faces the door, and a gate closes the side.
            Add("counter", 4.6f, 5.3f, 1.1f, 5.6f, 1.05f); Add("counter", 5.3f, 9.6f, 4.9f, 5.6f, 1.05f); Add("counter", 4.6f, 9.6f, Wall, 1.1f, 1.05f); Add("smokes", 9.6f, 10f, Wall, 5.6f, 2.3f);
            // Cases of soda stacked in the open, a cash machine and an arcade cabinet by the restroom.
            Add("stack", .9f, 2.1f, 6.3f, 7.3f, 1.3f); Add("atm", 12.6f, 13.4f, .35f, 1.05f, 1.7f); Add("arcade", 16.75f, 17.6f, 3f, 3.8f, 1.85f); Add("freezer", 14.2f, 16.2f, .4f, 1.1f, .95f);
            Add("restroom", 12f, E - Wall, 7.4f, Deep - Wall, 3.4f);
            ClerkS = DoorS + 6.35f; ClerkLat = FrontLat + 3.3f;
            Spot(SpotKind.Coffee, "COFFEE", -16.6f, 4.1f, 2.6f, -17.4f, 4.1f); Spot(SpotKind.HotFood, "HOT FOOD", 2.2f, 10.5f, 2f, 2.2f, 11.4f); Spot(SpotKind.Cooler, "COLD DRINKS", -9f, 10.4f, 6.5f, -9f, 11.4f);
            Spot(SpotKind.Snacks, "SNACKS", -9f, 4.45f, 5.4f, -9f, 5.7f); Spot(SpotKind.Auto, "CAR STUFF", 8.3f, 10.6f, 2.4f, 8.3f, 11.5f); Spot(SpotKind.Counter, "COUNTER", 4f, 3.3f, 1.9f, 5f, 3.3f); Spot(SpotKind.Restroom, "RESTROOM", 14.9f, 6.8f, 1.6f, 14.9f, 7.4f);
        }

        void Add(string kind, float u0, float u1, float v0, float v1, float height) =>
            Solids.Add(new LotBox { Kind = kind, S = DoorS + (u0 + u1) / 2f, HalfS = (u1 - u0) / 2f, Lat = FrontLat + (v0 + v1) / 2f, HalfLat = (v1 - v0) / 2f, Height = height });
        void Spot(SpotKind kind, string name, float u, float v, float reach, float fu, float fv) =>
            Spots.Add(new StoreSpot { Kind = kind, Name = name, S = DoorS + u, Lat = FrontLat + v, Reach = reach, FaceS = DoorS + fu, FaceLat = FrontLat + fv });

        public bool Inside(float s, float lat) => lat > FrontLat + .1f && lat < FrontLat + Deep && s > DoorS - Long / 2f && s < DoorS + Long / 2f;

        /// <summary>What's within reach of someone standing here: the nearest spot, or null. The coolers and shelves are long, so
        /// they reach a long way along the store but only an arm's length across it.</summary>
        public StoreSpot At(float s, float lat)
        {
            StoreSpot best = null; float near = 99f;
            foreach (var p in Spots)
            {
                bool longways = p.Kind == SpotKind.Cooler || p.Kind == SpotKind.Snacks; float ds = System.Math.Abs(s - p.S), dl = System.Math.Abs(lat - p.Lat), reach = longways ? .75f : p.Reach;
                if (p.Kind == SpotKind.Snacks) dl = System.Math.Min(dl, System.Math.Abs(lat - (p.Lat + 2.5f))); // both aisles between the shelves
                if (longways ? ds > p.Reach || dl > reach : ds * ds + dl * dl > reach * reach) continue;
                float d = longways ? dl : (float)System.Math.Sqrt(ds * ds + dl * dl); if (d < near) { near = d; best = p; }
            }
            return best;
        }
    }
}
