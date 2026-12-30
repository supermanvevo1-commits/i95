using System.Collections.Generic;
using SurviveI95.Data;
using SurviveI95.World;
using UnityEngine;

namespace SurviveI95.Sim
{
    /// <summary>What somebody at a station is doing with their body right now.</summary>
    public enum Act { Stand, Walk, Pump, Browse, Pay, Phone, Smoke, Eat, Serve, Dodge }

    /// <summary>A customer's car: a box on the lot that follows a line in, waits, and follows another one out.</summary>
    public class CustomerCar
    {
        public struct At { public float S, Lat, Y, Heading; }
        public VehicleDefinition Def; public int Paint; public LotBox Box; public float Y, Speed; public LotBay Pump; public int Stall = -1;
        /// <summary>Its gas is running: a hose goes from the pump to it.</summary>
        public bool Filling; public float Pumped;
        /// <summary>Whoever works here came in it: it stays put.</summary>
        public bool Staff; public bool Braking, Reversing;
        public List<At> Line; public float Along, Waited;
    }

    /// <summary>Somebody at a gas station. Same terms as the lot; Yaw in degrees as for OnFoot.</summary>
    public class Customer
    {
        /// <summary>Which body: a place in the list of people the game has models for.</summary>
        public int Body; public float S, Lat, Up, Yaw, Speed, Walked; public Act Doing; public bool InCar; public CustomerCar Car;
        /// <summary>In their hands on the way out.</summary>
        public bool Cup, Bag;
        /// <summary>What they're looking at, when it isn't straight ahead.</summary>
        public bool Looks; public float LookS, LookLat;
        public float TalkUntil; public bool Resident;
        internal IEnumerator<int> Life; internal List<Vector2> Way; internal int Next; internal float Stuck, ToS, ToLat, SideStep; internal Act Before; internal float DodgeS, DodgeLat, DodgeLeft;
    }

    /// <summary>
    /// The other people at a gas station (10.8). Cars pull in off the exit road, stop at a pump or in a parking stall; whoever
    /// drove gets out, fills up, goes in for something, stands in line, pays and drives off. A few people are simply there:
    /// somebody on their phone by the ice, somebody eating at the food truck. One car moves at a time, so they never lock
    /// each other in; they brake for you, and people get out of your way. Plain C#: the view draws whatever this says.
    /// </summary>
    public class StationCrowd
    {
        public readonly RouteSite Site; public readonly List<Customer> People = new List<Customer>(); public readonly List<CustomerCar> Cars = new List<CustomerCar>();
        /// <summary>In line at the counter, first in line first.</summary>
        public readonly List<Customer> Line = new List<Customer>();
        /// <summary>Whoever the clerk is ringing up, or null.</summary>
        public Customer Serving { get; private set; }
        /// <summary>How many bodies there are to go around, and how busy it is (1 a weekday afternoon, .4 late at night).</summary>
        public int Bodies; public float Busy = 1f; public int MaxCars = 4;
        /// <summary>Tells the game: somebody jumped out of the way ("dodge"), was hit ("bumped") or is tired of waiting for you to move ("honk").</summary>
        public System.Action<Customer, string> Happened;
        /// <summary>Counts, for tests: people who came, were served, and left.</summary>
        public int Came, Served, Left;
        public float Clock { get; private set; }

        readonly System.Random rng; readonly List<VehicleDefinition> kinds = new List<VehicleDefinition>(); readonly HashSet<int> bodiesOut = new HashSet<int>();
        CustomerCar moving; float dt, nextCar = 4f, yelled = -99f; int bumps; DriveSim car; OnFoot me; bool[] solid; int gridS, gridLat; const float Cell = .25f, Body = .2f;

        public StationCrowd(RouteSite site, VehicleCatalog catalog, int seed)
        {
            Site = site; rng = new System.Random(seed); site.Movers.Clear();
            foreach (string id in new[] { "sedan", "sedan", "hatchback", "suv", "suv", "pickup", "minivan", "coupe", "station_wagon", "luxury", "taxi", "delivery_van", "lifted_pickup" }) { var d = catalog.vehicles.Find(v => v.id == id); if (d != null) kinds.Add(d); }
            gridS = Mathf.CeilToInt(site.Length / Cell) + 1; gridLat = Mathf.CeilToInt(site.Depth / Cell) + 1; solid = new bool[gridS * gridLat];
            for (int i = 0; i < gridS; i++) for (int j = 0; j < gridLat; j++) solid[i * gridLat + j] = OnFoot.Solid(site, i * Cell, j * Cell - site.Half, Body);
        }

        float Rand(float a, float b) => a + (b - a) * (float)rng.NextDouble();

        /// <summary>What's always here: the staff's cars, somebody at the food truck's window, by the ice, and at a table. As many people as there are bodies left for.</summary>
        public void Settle()
        {
            for (int i = Mathf.Max(1, Site.Stalls.Count - 2); i < Site.Stalls.Count; i++)
            {
                var def = kinds[rng.Next(kinds.Count)]; var v = new CustomerCar { Def = def, Paint = rng.Next(12), Stall = i, Staff = true, Y = Ground(Site.Stalls[i], Site.StallLat), Box = new LotBox { Kind = "customer", S = Site.Stalls[i] + Rand(-.12f, .12f), Lat = Site.StallLat + Rand(-.3f, .1f), Heading = Mathf.PI / 2f + Rand(-.03f, .03f), HalfS = def.lengthM / 2f, HalfLat = def.widthM / 2f, Height = 1.5f } }; Cars.Add(v); Site.Movers.Add(v.Box);
            }
            if (Bodies >= 3) Stay(Site.Store.DoorS + 8.6f, Site.Store.FrontLat - .5f, 268f, Lounge);
            if (Bodies >= 5) Stay(Site.TruckS, Site.TruckLat + .62f, 270f, Vend);
            if (Bodies >= 6) Stay(Site.Tables[0].x - .2f, Site.Tables[0].y - 1.05f, 90f, Eater);
        }
        void Stay(float s, float lat, float yaw, System.Func<Customer, IEnumerator<int>> life) { var c = NewPerson(); if (c == null) return; c.S = s; c.Lat = lat; c.Yaw = yaw; c.Resident = true; c.Life = life(c); }

        Customer NewPerson()
        {
            var free = new List<int>(); for (int i = 0; i < Bodies; i++) if (!bodiesOut.Contains(i)) free.Add(i); if (free.Count == 0) return null;
            var c = new Customer { Body = free[rng.Next(free.Count)] }; bodiesOut.Add(c.Body); People.Add(c); return c;
        }

        /// <summary>One moment. car and me may be null: nobody's here to see it.</summary>
        public void Step(float step, DriveSim player, OnFoot onFoot)
        {
            dt = step; Clock += dt; car = player != null && player.Site == Site || player != null && player.CurrentJunction == Site.Exit && player.Current != null ? player : null; me = onFoot != null && onFoot.Site == Site ? onFoot : null;
            if (car != null) { if (car.LotHits > bumps && car.LotHitKind == "customer") { var hit = Nearest(car); if (hit != null) Say(hit, "bumped", true); } bumps = car.LotHits; }
            nextCar -= dt * Busy; if (nextCar <= 0f && Cars.FindAll(v => !v.Staff).Count < MaxCars && moving == null) { nextCar = Rand(14f, 38f); Arrive(); }
            for (int i = People.Count - 1; i >= 0; i--)
            {
                var c = People[i]; c.Speed = 0f; if (Dodging(c)) continue;
                if (c.Life == null || !c.Life.MoveNext()) { People.RemoveAt(i); bodiesOut.Remove(c.Body); if (c.Car != null) { Cars.Remove(c.Car); Site.Movers.Remove(c.Car.Box); if (moving == c.Car) moving = null; } Left++; }
            }
            Serving = Line.Count > 0 && Line[0].Doing == Act.Pay ? Line[0] : null;
        }

        /// <summary>Who's close enough to talk to from here, facing this way (degrees): the nearest, or null.</summary>
        public Customer Near(float s, float lat, float yaw)
        {
            Customer best = null; float near = 1.75f; foreach (var c in People) { if (c.InCar || c.Up > 0f) continue; float ds = c.S - s, dl = c.Lat - lat, d = Mathf.Sqrt(ds * ds + dl * dl); if (d < near && Mathf.Abs(Mathf.DeltaAngle(yaw, Mathf.Atan2(dl, ds) * Mathf.Rad2Deg)) < 48f) { near = d; best = c; } } return best;
        }

        Customer Nearest(DriveSim to) { Customer best = null; float near = 1e9f; foreach (var c in People) { if (c.Car == null) continue; float d = to.ToCar(c.Car.Box.S, c.Car.Box.Lat); if (d < near) { near = d; best = c; } } return best; }
        void Say(Customer c, string what, bool always = false) { if (!always && Clock - yelled < 6f) return; yelled = Clock; c.TalkUntil = Clock + 2.4f; Happened?.Invoke(c, what); }

        // ---------------------------------------------------------------- lives

        void Arrive()
        {
            // A front pump nobody's at, and whose lane isn't blocked; or a stall.
            LotBay pump = null; int stall = -1; var pumps = Site.Bays.FindAll(b => b.Kind == BayKind.Pump && !b.Diesel && b.S > RouteSite.PumpAt[0] + 1f && !Taken(b)); int atPumps = Cars.FindAll(c => c.Pump != null).Count;
            var stalls = new List<int>(); for (int i = 0; i < Site.Stalls.Count; i++) { bool used = car != null && car.InTheWay(Site, new LotBox { S = Site.Stalls[i], Lat = Site.StallLat, HalfS = 1.3f, HalfLat = 2.8f }); foreach (var o in Cars) used |= o.Stall == i; if (!used && i != 0) stalls.Add(i); } // the first is the accessible one
            if (pumps.Count > 0 && atPumps < (Site.Pumps.Length > 2 ? 5 : 2) && (stalls.Count == 0 || rng.NextDouble() < .6)) pump = pumps[rng.Next(pumps.Count)]; else if (stalls.Count > 0) stall = stalls[rng.Next(stalls.Count)]; else return;
            var who = NewPerson(); if (who == null) return; Came++;
            var def = kinds[rng.Next(kinds.Count)]; var v = new CustomerCar { Def = def, Paint = rng.Next(12), Pump = pump, Stall = stall, Box = new LotBox { Kind = "customer", HalfS = def.lengthM / 2f, HalfLat = def.widthM / 2f, Height = 1.5f } };
            who.Car = v; who.InCar = true; moving = v; Cars.Add(v); v.Line = pump != null ? In(pump) : InStall(stall); v.Along = 0f; v.Speed = 9f; Put(v); Site.Movers.Add(v.Box); who.Life = pump != null ? FuelStop(who) : Shopping(who);
        }

        bool Taken(LotBay b)
        {
            foreach (var c in Cars) if (c.Pump == b) return true; if (car == null) return false;
            return car.InTheWay(Site, new LotBox { S = b.S - 7f, HalfS = 15f, Lat = b.Lat, HalfLat = 1.5f });
        }

        IEnumerator<int> FuelStop(Customer c)
        {
            var v = c.Car; while (Drive(v, c)) yield return 0; moving = moving == v ? null : moving; for (float t = Rand(1.5f, 3f); t > 0f; t -= dt) yield return 0;
            // Around to the pump's side of the car, and the nozzle in.
            GetOut(c); float isle = v.Pump.Lat > 2.5f ? RouteSite.CarIslands[1] : RouteSite.CarIslands[0], side = Mathf.Sign(isle - v.Box.Lat), fillS = v.Box.S - v.Box.HalfS * .62f, gap = (v.Box.Lat + side * v.Box.HalfLat + isle - side * RouteSite.IslandHalf) / 2f;
            Go(c, fillS + .35f, gap); while (Walk(c)) yield return 0;
            c.Doing = Act.Pump; v.Filling = true; Look(c, fillS, v.Box.Lat); bool inside = rng.NextDouble() < .65; float fill = Rand(16f, 34f);
            for (float t = fill; t > 0f; t -= dt) { Face(c, fillS, v.Box.Lat); v.Pumped += dt * GasStation.Flow(false) * .4f; yield return 0; }
            v.Filling = false; c.Looks = false; if (inside) { var shop = Shop(c); while (shop.MoveNext()) yield return 0; }
            var home = Home(c); while (home.MoveNext()) yield return 0;
        }

        IEnumerator<int> Shopping(Customer c)
        {
            while (Drive(c.Car, c)) yield return 0; moving = moving == c.Car ? null : moving; for (float t = Rand(1f, 3f); t > 0f; t -= dt) yield return 0;
            GetOut(c); var shop = Shop(c); while (shop.MoveNext()) yield return 0;
            var home = Home(c); while (home.MoveNext()) yield return 0;
        }

        /// <summary>In through the door, to one or two places, into line, paid, and out with it.</summary>
        IEnumerator<int> Shop(Customer c)
        {
            var store = Site.Store; var want = new List<SpotKind> { SpotKind.Coffee, SpotKind.HotFood, SpotKind.Cooler, SpotKind.Snacks, SpotKind.Cooler, SpotKind.Auto }; int n = rng.NextDouble() < .6 ? 1 : 2;
            for (; n > 0; n--)
            {
                var kind = want[rng.Next(want.Count)]; want.RemoveAll(k => k == kind); var spot = store.Spots.Find(p => p.Kind == kind); bool wide = kind == SpotKind.Cooler || kind == SpotKind.Snacks; float along = 0f;
                for (int tries = 0; tries < 6; tries++) { along = wide ? Rand(-4.6f, 4.6f) : Rand(-.8f, .8f); bool near = false; foreach (var o in People) near |= o != c && Mathf.Abs(o.S - spot.S - along) < 1f && Mathf.Abs(o.Lat - spot.Lat) < 1f; if (!near) break; }
                bool coffee = kind == SpotKind.Coffee; Go(c, spot.S + (coffee ? .1f : along), spot.Lat + (coffee ? along : 0f)); while (Walk(c)) yield return 0;
                float fs = coffee ? spot.FaceS : c.S, fl = coffee ? c.Lat : spot.FaceLat; c.Doing = Act.Browse; Look(c, fs, fl); for (float t = Rand(4f, 11f); t > 0f; t -= dt) { Face(c, fs, fl); yield return 0; }
                c.Looks = false; if (coffee) c.Cup = true; else c.Bag = true;
            }
            Line.Add(c); float paid = Rand(5f, 9f);
            while (paid > 0f)
            {
                // Up a place whenever the line moves; at the front, the clerk rings them up.
                int place = Line.IndexOf(c); LinePlace(place, out float s, out float lat); if (Mathf.Abs(c.S - s) + Mathf.Abs(c.Lat - lat) > .45f) { Go(c, s, lat); while (Walk(c)) yield return 0; continue; }
                Face(c, store.ClerkS, store.ClerkLat); if (place == 0) { c.Doing = Act.Pay; Look(c, store.ClerkS, store.ClerkLat); paid -= dt; } else c.Doing = Act.Stand; yield return 0;
            }
            Line.Remove(c); Served++; c.Looks = false; c.Bag |= !c.Cup;
        }

        /// <summary>Where the nth person in line stands: along the counter's front, then back toward the shelves, clear of the door.</summary>
        public void LinePlace(int n, out float s, out float lat) { s = Site.Store.DoorS + 4.05f - n * 1.05f; lat = Site.Store.FrontLat + (n == 0 ? 2.15f : 2.15f + Mathf.Min(n, 3) * .75f); }

        IEnumerator<int> Home(Customer c)
        {
            var v = c.Car; Door(v, out float s, out float lat); Go(c, s, lat); while (Walk(c)) yield return 0;
            c.InCar = true; c.Doing = Act.Stand; for (float t = Rand(2.5f, 6f); t > 0f; t -= dt) yield return 0;
            while (moving != null && moving != v) yield return 0; moving = v; bool pump = v.Pump != null;
            if (!pump) { v.Line = OutStall(v.Stall); v.Along = 0f; v.Reversing = true; while (Drive(v, c)) yield return 0; v.Reversing = false; for (float t = .8f; t > 0f; t -= dt) yield return 0; }
            v.Line = Out(v.Box.S, v.Box.Lat, v.Box.Heading); v.Along = 0f; v.Pump = null; v.Stall = -1; while (Drive(v, c)) yield return 0;
        }

        // The ones who are just here.
        IEnumerator<int> Lounge(Customer c) { float s = c.S, lat = c.Lat; while (true) { c.Doing = Act.Phone; for (float t = Rand(18f, 40f); t > 0f; t -= dt) yield return 0; c.Doing = Act.Smoke; for (float t = Rand(12f, 25f); t > 0f; t -= dt) yield return 0; if (rng.NextDouble() < .4) { Go(c, s - Rand(3f, 6.5f), lat - Rand(.6f, 1f)); while (Walk(c)) yield return 0; c.Doing = Act.Stand; for (float t = Rand(4f, 9f); t > 0f; t -= dt) yield return 0; Go(c, s, lat); while (Walk(c)) yield return 0; while (Turn(c, 268f)) yield return 0; } } }
        IEnumerator<int> Vend(Customer c) { c.Up = .62f; while (true) { c.Doing = Act.Serve; yield return 0; } }
        IEnumerator<int> Eater(Customer c) { while (true) { c.Doing = Act.Eat; for (float t = Rand(20f, 45f); t > 0f; t -= dt) yield return 0; c.Doing = Act.Phone; for (float t = Rand(8f, 16f); t > 0f; t -= dt) yield return 0; } }

        void Look(Customer c, float s, float lat) { c.Looks = true; c.LookS = s; c.LookLat = lat; }
        void Face(Customer c, float s, float lat) => Turn(c, Mathf.Atan2(lat - c.Lat, s - c.S) * Mathf.Rad2Deg);
        bool Turn(Customer c, float yaw) { float off = Mathf.DeltaAngle(c.Yaw, yaw); c.Yaw = Mathf.Repeat(c.Yaw + Mathf.Clamp(off, -260f * dt, 260f * dt), 360f); return Mathf.Abs(off) > 3f; }

        // ---------------------------------------------------------------- walking

        static void Door(CustomerCar v, out float s, out float lat)
        {
            float c = Mathf.Cos(v.Box.Heading), n = Mathf.Sin(v.Box.Heading), across = -(v.Box.HalfLat + .42f), along = .3f; s = v.Box.S + along * c - across * n; lat = v.Box.Lat + along * n + across * c;
        }
        void GetOut(Customer c) { Door(c.Car, out c.S, out c.Lat); c.Yaw = Mathf.Repeat(c.Car.Box.Heading * Mathf.Rad2Deg - 90f, 360f); c.InCar = false; c.Doing = Act.Stand; }

        void Go(Customer c, float s, float lat) { c.ToS = s; c.ToLat = lat; c.Way = Find(c.S, c.Lat, s, lat); c.Next = 0; c.Stuck = 0f; }

        /// <summary>One step along the way. False when they're there, or when there's no way (then they're simply there: nobody waits forever).</summary>
        bool Walk(Customer c)
        {
            if (c.Way == null || c.Next >= c.Way.Count) { c.Doing = Act.Stand; if (c.Way == null) { c.S = c.ToS; c.Lat = c.ToLat; } return false; }
            var to = c.Way[c.Next]; float ds = to.x - c.S, dl = to.y - c.Lat, d = Mathf.Sqrt(ds * ds + dl * dl); bool last = c.Next == c.Way.Count - 1;
            if (d < (last ? .08f : c.Stuck > 1f ? .1f : .3f)) { c.Next++; return true; }
            ds /= d; dl /= d; float pace = 1.25f + .25f * ((c.Body * 7 % 5) / 4f), push = 0f;
            // Around other people: to the side of whoever's ahead, slower the closer.
            void Around(float s, float lat) { float rs = s - c.S, rl = lat - c.Lat, r = Mathf.Sqrt(rs * rs + rl * rl); if (r > 1.15f || r < .01f || rs * ds + rl * dl < 0f) return; push += (rs * -dl + rl * ds > 0f ? -1f : 1f) * (1.15f - r) * 1.6f; pace = Mathf.Min(pace, .35f + r * .9f); }
            foreach (var o in People) if (o != c && !o.InCar) Around(o.S, o.Lat); if (me != null) Around(me.S, me.Lat);
            // Not in front of a moving car.
            if (moving != null && moving.Speed > .4f && moving != c.Car && Ahead(moving, c.S + ds * .9f, c.Lat + dl * .9f, 6f) && !Ahead(moving, c.S, c.Lat, 6f)) { c.Doing = Act.Stand; return true; }
            c.SideStep = Mathf.Lerp(c.SideStep, Mathf.Clamp(push, -1f, 1f), 1f - Mathf.Exp(-dt * 6f)); float vs = ds * pace - dl * c.SideStep, vl = dl * pace + ds * c.SideStep, s0 = c.S, l0 = c.Lat;
            if (Free(c.S + vs * dt, c.Lat)) c.S += vs * dt; if (Free(c.S, c.Lat + vl * dt)) c.Lat += vl * dt;
            float moved = Mathf.Sqrt((c.S - s0) * (c.S - s0) + (c.Lat - l0) * (c.Lat - l0)); c.Walked += moved; c.Speed = dt > 0f ? moved / dt : 0f; c.Doing = c.Speed > .15f ? Act.Walk : Act.Stand; Turn(c, Mathf.Atan2(vl, vs) * Mathf.Rad2Deg);
            c.Stuck = c.Speed < .25f ? c.Stuck + dt : 0f; if (c.Stuck > 1.6f) { if (c.Stuck > 14f || d < .5f) { c.S = to.x; c.Lat = to.y; c.Next++; c.Stuck = 0f; } else if (Mathf.Repeat(c.Stuck, 2f) < dt) { float was = c.Stuck; slow = true; Go(c, c.ToS, c.ToLat); slow = false; c.Stuck = was + dt; } }
            return true;
        }

        bool Free(float s, float lat)
        {
            int i = Mathf.RoundToInt(s / Cell), j = Mathf.RoundToInt((lat + Site.Half) / Cell); if (i < 0 || j < 0 || i >= gridS || j >= gridLat || solid[i * gridLat + j]) return false; return !InCars(s, lat);
        }
        static readonly LotBox point = new LotBox { HalfS = Body, HalfLat = Body };
        bool InCars(float s, float lat)
        {
            foreach (var v in Cars) if (OnFoot.InBox(v.Box, s, lat, Body)) return true; if (car == null) return false; point.S = s; point.Lat = lat; return car.InTheWay(Site, point);
        }

        // The shortest way over a quarter-meter grid, then pulled straight.
        bool slow; // caught on a corner: cell by cell instead of straight lines
        readonly Dictionary<int, float> cost = new Dictionary<int, float>(); readonly Dictionary<int, int> from = new Dictionary<int, int>(); readonly List<(float f, int n)> heap = new List<(float, int)>();
        List<Vector2> Find(float s0, float l0, float s1, float l1)
        {
            int I(float s) => Mathf.Clamp(Mathf.RoundToInt(s / Cell), 0, gridS - 1); int J(float l) => Mathf.Clamp(Mathf.RoundToInt((l + Site.Half) / Cell), 0, gridLat - 1);
            Vector2 P(int n) => new Vector2(n / gridLat * Cell, n % gridLat * Cell - Site.Half); int a = Clear(I(s0), J(l0)), b = Clear(I(s1), J(l1)); var goal = P(b); cost.Clear(); from.Clear(); heap.Clear(); cost[a] = 0f; Push(0f, a); int seen = 0;
            while (heap.Count > 0 && seen++ < 60000)
            {
                int n = Pop(); if (n == b) { var way = new List<Vector2>(); for (int k = n; k != a; k = from[k]) way.Add(P(k)); way.Reverse(); if (slow) way.Insert(0, P(a)); way.Add(Free(s1, l1) ? new Vector2(s1, l1) : goal); return slow ? way : Straighten(new Vector2(s0, l0), way); }
                int i = n / gridLat, j = n % gridLat; float g = cost[n];
                for (int di = -1; di <= 1; di++) for (int dj = -1; dj <= 1; dj++)
                {
                    if (di == 0 && dj == 0) continue; int x = i + di, y = j + dj; if (x < 0 || y < 0 || x >= gridS || y >= gridLat) continue; int m = x * gridLat + y; if (solid[m]) continue;
                    if (di != 0 && dj != 0 && (solid[i * gridLat + y] || solid[x * gridLat + j])) continue; float step = di != 0 && dj != 0 ? 1.414f : 1f, t = g + step; if (cost.TryGetValue(m, out float was) && was <= t) continue; var p = P(m); if (InCars(p.x, p.y)) continue;
                    cost[m] = t; from[m] = n; float hs = (p.x - goal.x) / Cell, hl = (p.y - goal.y) / Cell; Push(t + Mathf.Sqrt(hs * hs + hl * hl), m);
                }
            }
            return null;
        }
        int Clear(int i, int j) { for (int r = 0; r < 12; r++) for (int di = -r; di <= r; di++) for (int dj = -r; dj <= r; dj++) { if (Mathf.Max(Mathf.Abs(di), Mathf.Abs(dj)) != r) continue; int x = i + di, y = j + dj; if (x >= 0 && y >= 0 && x < gridS && y < gridLat && Free(x * Cell, y * Cell - Site.Half)) return x * gridLat + y; } return i * gridLat + j; }
        List<Vector2> Straighten(Vector2 at, List<Vector2> way)
        {
            var o = new List<Vector2>(); int i = 0;
            while (i < way.Count) { int far = i; for (int k = Mathf.Min(way.Count - 1, i + 60); k > i; k--) if (Sees(at, way[k])) { far = k; break; } o.Add(way[far]); at = way[far]; i = far + 1; }
            return o;
        }
        bool Sees(Vector2 a, Vector2 b) { float d = Vector2.Distance(a, b); int n = Mathf.CeilToInt(d / .12f); for (int i = 1; i <= n; i++) { var p = a + (b - a) * (i / (float)n); if (!Free(p.x, p.y)) return false; } return true; }
        void Push(float f, int n) { heap.Add((f, n)); int i = heap.Count - 1; while (i > 0) { int p = (i - 1) / 2; if (heap[p].f <= heap[i].f) break; var t = heap[p]; heap[p] = heap[i]; heap[i] = t; i = p; } }
        int Pop() { int n = heap[0].n; heap[0] = heap[heap.Count - 1]; heap.RemoveAt(heap.Count - 1); int i = 0; while (true) { int l = 2 * i + 1, r = l + 1, m = i; if (l < heap.Count && heap[l].f < heap[m].f) m = l; if (r < heap.Count && heap[r].f < heap[m].f) m = r; if (m == i) break; var t = heap[m]; heap[m] = heap[i]; heap[i] = t; i = m; } return n; }

        /// <summary>Your car coming at somebody on the lot: they jump clear, and have something to say about it.</summary>
        bool Dodging(Customer c)
        {
            if (c.InCar || c.Up > 0f) return false;
            if (c.DodgeLeft > 0f)
            {
                c.DodgeLeft -= dt; float s = c.S + c.DodgeS * 3.8f * dt, lat = c.Lat + c.DodgeLat * 3.8f * dt; if (Free(s, c.Lat)) c.S = s; if (Free(c.S, lat)) c.Lat = lat; c.Walked += 3.8f * dt; c.Speed = 3.8f; c.Doing = Act.Dodge; if (car != null) Face(c, car.S, car.Lateral);
                if (c.DodgeLeft <= 0f) { c.Doing = Act.Stand; if (c.Way != null && c.Next < c.Way.Count) Go(c, c.ToS, c.ToLat); } return true;
            }
            if (car == null || car.Site != Site || Mathf.Abs(car.Speed) < 1f) return false;
            float h = car.Theta + (car.Speed < 0f ? Mathf.PI : 0f), co = Mathf.Cos(h), si = Mathf.Sin(h), ds = c.S - car.S, dl = c.Lat - car.Lateral, ahead = ds * co + dl * si, side = -ds * si + dl * co, v = Mathf.Abs(car.Speed);
            if (ahead < 0f || ahead > 3f + v * 1.1f || Mathf.Abs(side) > 1.6f) return false; float way = side >= 0f ? 1f : -1f; c.DodgeS = -si * way; c.DodgeLat = co * way; c.DodgeLeft = .75f; Say(c, "dodge"); return true;
        }

        // ---------------------------------------------------------------- driving

        const float RoadIn = 85f, RoadOut = 130f;
        Vector2 OnRoad(float q, float lat) { var road = Site.Exit.road; Site.ToLot(road.Point(Mathf.Clamp(q, 1f, road.Length - 1f), lat), out float s, out float l); return new Vector2(s, l); }
        List<Vector2> RoadTo(float from, float to) { var l = new List<Vector2>(); for (float q = from; q < to; q += 8f) l.Add(OnRoad(q, 0f)); return l; }

        List<CustomerCar.At> In(LotBay pump) { var p = RoadTo(Site.Row.at - RoadIn, Site.Row.at + 3f); p.Add(new Vector2(20f, -Site.Half + 1.5f)); p.Add(new Vector2(24.5f, pump.Lat)); p.Add(new Vector2(pump.S, pump.Lat)); return Curve(p, false, 0f); }
        List<CustomerCar.At> InStall(int i) { var p = RoadTo(Site.Row.at - RoadIn, Site.Row.at + 3f); float s = Site.Stalls[i], aisle = Aisle; p.Add(new Vector2(19f, -Site.Half + 1.5f)); p.Add(new Vector2(24f, aisle)); p.Add(new Vector2(s, aisle)); p.Add(new Vector2(s, Site.StallLat)); return Curve(p, false, 0f); }
        /// <summary>The way through between the truck pump and the car pumps.</summary>
        float Aisle => RouteSite.TruckIsland + 3.6f;
        List<CustomerCar.At> OutStall(int i) { float s = Site.Stalls[i], back = Site.StallLat - 13f; return Curve(new List<Vector2> { new Vector2(s, Site.StallLat), new Vector2(s, back), new Vector2(s + 8.5f, back) }, true, 0f); }
        List<CustomerCar.At> Out(float s, float lat, float heading)
        {
            float x = Mathf.Max(Mathf.Max(Site.OutFrom + 9f, Site.PumpEnd + 3.5f), s - 14f); bool left = Mathf.Cos(heading) > 0f; if (left) x = Mathf.Max(x, s + 12f); var p = new List<Vector2> { new Vector2(s, lat), new Vector2(x, lat), new Vector2(x + 3f, -Site.Half + 1.5f) };
            float q = Site.Row.at + x + 18f; p.AddRange(RoadTo(q, Mathf.Min(Site.Exit.road.Length - 4f, Site.Row.at + Site.Length + RoadOut))); return Curve(p, false, heading);
        }

        /// <summary>A line to drive through these points with the corners rounded, half a meter at a time.</summary>
        List<CustomerCar.At> Curve(List<Vector2> p, bool reverse, float heading)
        {
            var raw = new List<Vector2> { p[0] };
            for (int i = 1; i < p.Count - 1; i++)
            {
                float d0 = Vector2.Distance(p[i - 1], p[i]), d1 = Vector2.Distance(p[i], p[i + 1]), r = Mathf.Min(7.5f, Mathf.Min(d0, d1) * .5f); var a = p[i] + (p[i - 1] - p[i]) * (r / d0); var b = p[i] + (p[i + 1] - p[i]) * (r / d1);
                for (int k = 0; k <= 8; k++) { float t = k / 8f; raw.Add(a * ((1f - t) * (1f - t)) + p[i] * (2f * t * (1f - t)) + b * (t * t)); }
            }
            raw.Add(p[p.Count - 1]); var o = new List<CustomerCar.At>(); float need = 0f; float h = heading;
            for (int i = 0; i + 1 < raw.Count; i++)
            {
                float d = Vector2.Distance(raw[i], raw[i + 1]); if (d < 1e-4f) continue;
                for (; need < d; need += .5f) { var q = raw[i] + (raw[i + 1] - raw[i]) * (need / d); h = Mathf.Atan2(raw[i + 1].y - raw[i].y, raw[i + 1].x - raw[i].x) + (reverse ? Mathf.PI : 0f); o.Add(new CustomerCar.At { S = q.x, Lat = q.y, Y = Ground(q.x, q.y), Heading = h }); }
                need -= d;
            }
            var end = raw[raw.Count - 1]; o.Add(new CustomerCar.At { S = end.x, Lat = end.y, Y = Ground(end.x, end.y), Heading = h }); return Axles(o, reverse);
        }
        /// <summary>
        /// A car turns with both its axles on the line, not by spinning about its middle: at every point it lies along the straight line
        /// between where its front and its back wheels are. Its nose comes round evenly, and its tail follows through the corner.
        /// </summary>
        static List<CustomerCar.At> Axles(List<CustomerCar.At> o, bool reverse)
        {
            const float Half = 1.4f; int n = o.Count; if (n < 4) return o; Vector2 P(float i) { if (i <= 0f) { var d = Dir(o[0], reverse); return new Vector2(o[0].S, o[0].Lat) + d * (i * .5f); } if (i >= n - 1) { var d = Dir(o[n - 1], reverse); return new Vector2(o[n - 1].S, o[n - 1].Lat) + d * ((i - n + 1) * .5f); } int k = (int)i; float t = i - k; return Vector2.Lerp(new Vector2(o[k].S, o[k].Lat), new Vector2(o[k + 1].S, o[k + 1].Lat), t); }
            var r = new List<CustomerCar.At>(n); for (int i = 0; i < n; i++) { var a = P(i - Half / .5f); var b = P(i + Half / .5f); var m = (a + b) * .5f; var at = o[i]; var d = b - a; if (d.sqrMagnitude > .01f) at.Heading = Mathf.Atan2(d.y, d.x) + (reverse ? Mathf.PI : 0f); at.S = m.x; at.Lat = m.y; r.Add(at); }
            // And hands on a wheel don't jump either: the turn builds and eases.
            for (int pass = 0; pass < 3; pass++) for (int i = 1; i + 1 < n; i++) { var at = r[i]; at.Heading = Mathf.LerpAngle(at.Heading * Mathf.Rad2Deg, Mathf.LerpAngle(r[i - 1].Heading * Mathf.Rad2Deg, r[i + 1].Heading * Mathf.Rad2Deg, .5f), .5f) * Mathf.Deg2Rad; at.Y = Mathf.Lerp(at.Y, (r[i - 1].Y + r[i + 1].Y) * .5f, .5f); r[i] = at; } return r;
        }
        static Vector2 Dir(CustomerCar.At a, bool reverse) { float h = a.Heading + (reverse ? Mathf.PI : 0f); return new Vector2(Mathf.Cos(h), Mathf.Sin(h)); }
        /// <summary>For tests: the biggest change of heading over half a meter on this line, and the biggest change of that.</summary>
        public static Vector2 Jerk(List<CustomerCar.At> l) { float a = 0f, b = 0f, was = 0f; for (int i = 1; i < l.Count; i++) { float d = Mathf.DeltaAngle(l[i - 1].Heading * Mathf.Rad2Deg, l[i].Heading * Mathf.Rad2Deg); a = Mathf.Max(a, Mathf.Abs(d)); if (i > 1) b = Mathf.Max(b, Mathf.Abs(d - was)); was = d; } return new Vector2(a, b); }
        public string Turns() { string s = ""; foreach (var bay in Site.Bays) if (bay.Kind == BayKind.Pump && !bay.Diesel) { var j = Jerk(In(bay)); s += System.FormattableString.Invariant($"{bay.Name} in {j.x:F1}/{j.y:F1} "); } for (int i = 0; i < Site.Stalls.Count; i += 2) { var j = Jerk(OutStall(i)); s += System.FormattableString.Invariant($"stall {i} back {j.x:F1}/{j.y:F1} "); } return s; }
        float Ground(float s, float lat) { if (lat > -Site.Half && s > 0f && s < Site.Length) return Site.GroundY(s) + .045f; Site.ToExitRoad(Site.World(s, lat), out float q, out _); return Site.Exit.road.Center(q).y + .05f; }

        void Put(CustomerCar v)
        {
            float x = Mathf.Clamp(v.Along / .5f, 0f, v.Line.Count - 1.001f); int i = Mathf.Max(0, (int)x); float t = x - i; var a = v.Line[i]; var b = v.Line[Mathf.Min(v.Line.Count - 1, i + 1)];
            v.Box.S = Mathf.Lerp(a.S, b.S, t); v.Box.Lat = Mathf.Lerp(a.Lat, b.Lat, t); v.Y = Mathf.Lerp(a.Y, b.Y, t); v.Box.Heading = Mathf.LerpAngle(a.Heading * Mathf.Rad2Deg, b.Heading * Mathf.Rad2Deg, t) * Mathf.Deg2Rad;
        }

        readonly LotBox feeler = new LotBox();
        /// <summary>Is a point in the way of this car within so many meters?</summary>
        bool Ahead(CustomerCar v, float s, float lat, float far) { for (float d = 0f; d <= far; d += 1f) { var a = v.Line[Mathf.Min(v.Line.Count - 1, (int)((v.Along + d) / .5f))]; feeler.S = a.S; feeler.Lat = a.Lat; feeler.Heading = a.Heading; feeler.HalfS = v.Box.HalfS + .3f; feeler.HalfLat = v.Box.HalfLat + .25f; if (OnFoot.InBox(feeler, s, lat, .15f)) return true; } return false; }

        /// <summary>One step along its line. False at the end of it. It slows for corners, people, other cars and you.</summary>
        bool Drive(CustomerCar v, Customer who)
        {
            float total = (v.Line.Count - 1) * .5f, left = total - v.Along; if (left < .03f) { v.Speed = 0f; v.Along = total; Put(v); v.Braking = false; return false; }
            bool exit = v.Line[v.Line.Count - 1].Lat < -Site.Half; float want = v.Reversing ? 1.5f : v.Box.Lat < -Site.Half - 1f ? 11f : 4.6f; if (!exit || v.Reversing) want = Mathf.Min(want, Mathf.Sqrt(2f * 1.3f * Mathf.Max(0f, left - .02f)) + .12f);
            for (float d = 0f; d < 14f; d += 1f) { int i = Mathf.Min(v.Line.Count - 1, (int)((v.Along + d) / .5f)), j = Mathf.Min(v.Line.Count - 1, i + 4); float bend = Mathf.Abs(Mathf.DeltaAngle(v.Line[i].Heading * Mathf.Rad2Deg, v.Line[j].Heading * Mathf.Rad2Deg)); if (bend > 2f) { float ok = Mathf.Max(2.6f, 12f - bend * .55f); want = Mathf.Min(want, Mathf.Sqrt(ok * ok + 2f * 1.6f * d)); } }
            // Somebody or something in the way: stop short of it.
            bool blocked = false, byYou = false; float look = 2.2f + v.Speed * v.Speed / 5f;
            for (float d = .5f; d <= look && !blocked; d += .5f)
            {
                var a = v.Line[Mathf.Min(v.Line.Count - 1, (int)((v.Along + d) / .5f))]; feeler.S = a.S; feeler.Lat = a.Lat; feeler.Heading = a.Heading; feeler.HalfS = v.Box.HalfS + .2f; feeler.HalfLat = v.Box.HalfLat + .15f;
                if (car != null && car.InTheWay(Site, feeler, true)) blocked = byYou = true;
                foreach (var o in People) if (!o.InCar && o.Up == 0f && OnFoot.InBox(feeler, o.S, o.Lat, .25f)) blocked = true; if (me != null && OnFoot.InBox(feeler, me.S, me.Lat, .3f)) blocked = byYou = true;
            }
            if (blocked) { want = 0f; v.Waited += dt; if (byYou && v.Waited > 7f) { v.Waited = -12f; Say(who, "honk", true); } } else v.Waited = Mathf.Max(0f, v.Waited - dt);
            v.Braking = want < v.Speed - .3f || v.Speed < .1f; v.Speed = Mathf.MoveTowards(v.Speed, want, dt * (want < v.Speed ? 4.5f : 1.7f)); v.Along = Mathf.Min(total, v.Along + v.Speed * dt); Put(v); return true;
        }

        public string Status() { string s = System.FormattableString.Invariant($"{Site.Row.id}: {People.Count} people, {Cars.Count} cars, line {Line.Count}, came {Came} served {Served} left {Left};"); foreach (var c in People) s += System.FormattableString.Invariant($" [{c.Body} {(c.InCar ? "driving" : c.Doing.ToString())} {c.S - Site.Store.DoorS:F0},{c.Lat - Site.Store.FrontLat:F0}]"); foreach (var v in Cars) if (v.Line != null) s += System.FormattableString.Invariant($" <{(v.Def != null ? v.Def.id : "staff")} {(v.Pump != null ? v.Pump.Name : "stall " + v.Stall)} at {v.Box.S:F0},{v.Box.Lat:F0} {v.Along:F0}/{(v.Line.Count - 1) * .5f:F0} m {v.Speed:F1} m/s waited {v.Waited:F0}{(v == moving ? " moving" : "")}>"); return s; }
    }
}
