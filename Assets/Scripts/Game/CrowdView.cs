using System.Collections.Generic;
using SurviveI95.Data;
using SurviveI95.Sim;
using SurviveI95.World;
using UnityEngine;

namespace SurviveI95.Game
{
    /// <summary>
    /// Draws a gas station's other people and their cars (10.8, StationCrowd). The people are the ones you could have been
    /// driving as, and never the one you are, nor whoever is riding with you: Walt gets coffee here too. They're made one at a
    /// time so arriving never hitches, and only move while you're close enough to see it.
    /// </summary>
    [DefaultExecutionOrder(41)]
    public class CrowdView : MonoBehaviour
    {
        /// <summary>Everybody who may turn up. Any of them can be missing: whoever has a model comes.</summary>
        public static readonly string[] Cast = { "walt", "carla", "eddie", "ray", "nico", "tee", "roxy", "sam" };
        const float MoveWithin = 420f, PeopleWithin = 130f;

        class Body { public string Id; public Person Person; public Bystander Pose; public bool Tried; }
        class Drawn { public GameObject Root, Brake; public LineRenderer Hose; public MeshFilter Body; public Mesh Driven, Vacant; public readonly List<(Transform t, float radius)> Wheels = new List<(Transform, float)>(); }
        public StationCrowd Crowd { get; private set; }
        PlayerCar car; RouteSite site; string clerk; readonly List<Body> bodies = new List<Body>(); readonly Dictionary<CustomerCar, Drawn> cars = new Dictionary<CustomerCar, Drawn>(); float warm = 160f; bool near; Material dark, red; LineRenderer mine;

        public void Init(PlayerCar owner, RouteSite at, StoreClerk behind, Material hose)
        {
            car = owner; site = at; dark = hose; clerk = behind.PersonId; string who = car.Life != null && car.Life.Who != null ? car.Life.Who.id : "", partner = car.Trip != null && car.Trip.Plan != null && car.Trip.Plan.partner != null ? car.Trip.Plan.partner.ToLowerInvariant() : "";
            foreach (string id in Cast) if (id != clerk && id != who && id != partner && Resources.Load<GameObject>("People/" + id) != null) bodies.Add(new Body { Id = id });
            Crowd = new StationCrowd(site, GameData.LoadVehicles(), site.Row.id.GetHashCode() ^ System.Environment.TickCount) { Bodies = bodies.Count, Happened = Heard }; Crowd.Settle();
        }

        /// <summary>Somebody here has become the driver or their passenger since: time to start over.</summary>
        public bool Stale { get { string who = car.Life != null && car.Life.Who != null ? car.Life.Who.id : ""; return who != "" && (who == clerk || bodies.Exists(b => b.Id == who)); } }

        void OnDestroy() { site?.Movers.Clear(); }

        void Heard(Customer c, string what)
        {
            if (car.Shop == null || car.Trip == null || car.InMenu) return; if (what == "honk") { var audio = car.GetComponent<GameAudio>(); if (audio != null && cars.TryGetValue(c.Car, out var d)) audio.Honk(d.Root.transform, false, false, c.GetHashCode()); return; } car.Shop.Customer(c, NameOf(c), what);
        }
        /// <summary>What to call them: people in this game have names.</summary>
        public string NameOf(Customer c) { var sheet = c.Body < bodies.Count ? DriverSheet.All().Find(d => d.id == bodies[c.Body].Id) : null; return sheet != null ? sheet.@short : "Customer"; }

        Vector3 Local(float s, float lat, float up) => new Vector3(lat + site.Half, site.GroundY(s) - site.Origin.y + up, s);
        Vector3 Place(float s, float lat, float up) => transform.TransformPoint(Local(s, lat, up));
        // The store's floor is a step up from the lot.
        float Floor(float s, float lat) => site.Store.Inside(s, lat) ? .075f : lat > site.Store.FrontLat - 2f && Mathf.Abs(s - site.Store.DoorS) < StorePlan.Long / 2f ? .1f : .045f;

        void LateUpdate()
        {
            if (Crowd == null || Time.deltaTime <= 0f) return; var cam = car.chaseCamera != null ? car.chaseCamera.transform.position : car.transform.position; float off = Vector3.Distance(cam, site.World(site.Length / 2f, 0f)); if (off > MoveWithin) return;
            // The day has been going on without you: a few seconds of it a frame until it has caught up.
            if (warm > 0f) { for (int i = 0; i < 20 && warm > 0f; i++, warm -= .1f) Crowd.Step(.1f, null, null); return; }
            Crowd.Busy = Mathf.Lerp(1f, .45f, car.Night); Crowd.Step(Mathf.Min(Time.deltaTime, .1f), car.InMenu ? null : car.Sim, car.Shop != null ? car.Shop.Me : null);
            Cars(); near = off < PeopleWithin; People();
        }

        void Cars()
        {
            foreach (var v in Crowd.Cars)
            {
                if (!cars.TryGetValue(v, out var d)) cars[v] = d = Make(v); d.Root.transform.localPosition = new Vector3(v.Box.Lat + site.Half, v.Y - site.Origin.y, v.Box.S); d.Root.transform.localRotation = Quaternion.Euler(0f, v.Box.Heading * Mathf.Rad2Deg, 0f);
                var seat = Crowd.People.Exists(c => c.Car == v && c.InCar) ? d.Driven : d.Vacant; if (d.Body != null && d.Body.sharedMesh != seat) d.Body.sharedMesh = seat; float roll = v.Speed * Time.deltaTime * (v.Reversing ? -1f : 1f); if (roll != 0f) foreach (var (t, radius) in d.Wheels) t.Rotate(roll / radius * Mathf.Rad2Deg, 0f, 0f, Space.Self);
                bool brake = v.Braking && v.Line != null && v.Speed + .1f > .05f && v.Along < (v.Line.Count - 1) * .5f - .05f; if (d.Brake != null && d.Brake.activeSelf != brake) d.Brake.SetActive(brake);
                if (v.Filling && v.Pump != null) { float side = PumpSide(v.Pump); if (d.Hose == null) d.Hose = NewHose(d.Root.transform.parent); d.Hose.gameObject.SetActive(true); Hang(d.Hose, PumpEnd(v.Pump), d.Root.transform.TransformPoint(new Vector3(-side * v.Box.HalfLat, .92f, -v.Box.HalfS * .62f))); } else if (d.Hose != null) d.Hose.gameObject.SetActive(false);
            }
            List<CustomerCar> gone = null; foreach (var kv in cars) if (!Crowd.Cars.Contains(kv.Key)) (gone ??= new List<CustomerCar>()).Add(kv.Key);
            if (gone != null) foreach (var v in gone) { Destroy(cars[v].Root); if (cars[v].Hose != null) Destroy(cars[v].Hose.gameObject); cars.Remove(v); }
            // Your own car, while you're filling it.
            var shop = car.Shop; bool filling = shop != null && shop.Here == site && shop.Pump != null && shop.Me != null && (shop.Pumping || shop.Gallons > 0f && shop.AtPump && !shop.Me.Indoors && Time.time - shop.PumpedAt < 1.2f);
            if (filling) { if (mine == null) mine = NewHose(transform); mine.gameObject.SetActive(true); Hang(mine, PumpEnd(shop.Pump), Filler(shop.Pump)); } else if (mine != null) mine.gameObject.SetActive(false);
        }

        /// <summary>Which way the car is from its pump: + when it stands farther from the road.</summary>
        static float PumpSide(LotBay pump) => pump.Diesel ? -1f : Mathf.Sign(pump.Lat - (pump.Lat > 2.5f ? RouteSite.CarIslands[1] : RouteSite.CarIslands[0]));
        Vector3 PumpEnd(LotBay pump) { float side = PumpSide(pump); return Place(pump.S - .38f, pump.Lat - side * (pump.Diesel ? 2.36f : 1.97f), 1.85f); }
        Vector3 Filler(LotBay pump)
        {
            var sim = car.Sim; float c = Mathf.Cos(sim.Theta), n = Mathf.Sin(sim.Theta), along = sim.IsBike ? .1f : -sim.HalfLength * .62f, best = 1e9f; along -= sim.BodyBehind; var at = Vector3.zero;
            foreach (float e in new[] { -1f, 1f }) { float across = sim.IsBike ? 0f : e * sim.HalfWidth, s = sim.S + along * c - across * n, lat = sim.Lateral + along * n + across * c, isle = pump.Lat - PumpSide(pump) * 2.3f, d = Mathf.Abs(lat - isle); if (d < best) { best = d; at = Place(s, lat, sim.Rig != null ? .8f : sim.IsBike ? .98f : .92f); } } return at;
        }

        LineRenderer NewHose(Transform on) { var l = new GameObject("Hose").AddComponent<LineRenderer>(); l.transform.SetParent(on, false); l.useWorldSpace = true; l.positionCount = 14; l.startWidth = l.endWidth = .036f; l.numCapVertices = 2; l.sharedMaterial = dark; return l; }
        static void Hang(LineRenderer l, Vector3 a, Vector3 b) { float sag = Mathf.Min(1.1f, .55f + .25f * Vector3.Distance(a, b)); for (int i = 0; i < 14; i++) { float k = i / 13f; var p = Vector3.Lerp(a, b, k) + Vector3.down * (sag * 4f * k * (1f - k) * (1f - .35f * k)); l.SetPosition(i, p); } }

        /// <summary>One customer's car: the traffic's own bodies (7.8), with somebody at the wheel only while they're really in it.</summary>
        Drawn Make(CustomerCar v)
        {
            var paint = v.Def.id == "taxi" ? new Color(.85f, .55f, .03f) : Colors[v.Paint % Colors.Length]; var d = new Drawn { Root = TrafficBody.Vehicle(v.Def, paint, v.Paint) }; d.Root.transform.SetParent(transform, false);
            var vacant = TrafficBody.Vehicle(v.Def, paint, v.Paint, false); MeshFilter Seats(GameObject g) { var t = g.transform.Find("Near/Body"); return t != null ? t.GetComponent<MeshFilter>() : null; }
            d.Body = Seats(d.Root); if (d.Body != null) { d.Driven = d.Body.sharedMesh; d.Vacant = Seats(vacant).sharedMesh; } Destroy(vacant); foreach (var t in d.Root.GetComponentsInChildren<Transform>()) if (t.name == "Wheels") d.Wheels.Add((t, Mathf.Max(.2f, t.GetComponent<MeshFilter>().sharedMesh.bounds.extents.y)));
            var brake = TrafficModels.Create(v.Def).Brake; string look = v.Def.id + "_" + (char)('a' + v.Paint % Mathf.Max(1, Looks(v.Def.id))); var set = TrafficBody.Load(look); if (set != null) brake = set.Brake; if (brake == null) return d;
            if (red == null) { red = new Material(Shader.Find("Universal Render Pipeline/Unlit")); red.SetColor("_BaseColor", CarLamps.Red); }
            d.Brake = new GameObject("Brake"); d.Brake.transform.SetParent(d.Root.transform, false); d.Brake.AddComponent<MeshFilter>().sharedMesh = brake; d.Brake.AddComponent<MeshRenderer>().sharedMaterial = red; return d;
        }
        static int Looks(string id) { int n = 0; while (n < 26 && TrafficBody.Load(id + "_" + (char)('a' + n)) != null) n++; return n; }
        static readonly Color[] Colors = { new Color(.82f, .83f, .84f), new Color(.5f, .52f, .54f), new Color(.28f, .29f, .31f), new Color(.04f, .04f, .045f), new Color(.42f, .05f, .05f), new Color(.08f, .15f, .36f), new Color(.05f, .09f, .2f), new Color(.46f, .42f, .34f), new Color(.1f, .22f, .17f), new Color(.68f, .69f, .71f), new Color(.05f, .33f, .36f), new Color(.6f, .27f, .05f) };

        void People()
        {
            foreach (var b in bodies) if (!b.Tried) { b.Tried = true; b.Person = Person.Make(b.Id, transform); if (b.Person != null) { b.Pose = new Bystander(b.Person, bodies.IndexOf(b) * 1.37f + 1f); b.Person.gameObject.SetActive(false); } break; } // one a frame
            for (int i = 0; i < bodies.Count; i++)
            {
                var b = bodies[i]; if (b.Person == null) continue; var c = Crowd.People.Find(x => x.Body == i); bool see = near && c != null && !c.InCar; if (b.Person.gameObject.activeSelf != see) b.Person.gameObject.SetActive(see); if (!see) continue;
                b.Person.transform.localPosition = Local(c.S, c.Lat, c.Up + Floor(c.S, c.Lat)); b.Person.transform.localRotation = Quaternion.Euler(0f, c.Yaw, 0f);
                // They look at what they're doing, unless you're close enough to be worth a glance.
                float look = 0f, down = 5f; if (c.Looks) look = Mathf.DeltaAngle(c.Yaw, Mathf.Atan2(c.LookLat - c.Lat, c.LookS - c.S) * Mathf.Rad2Deg); var me = car.Shop != null && car.Shop.Here == site ? car.Shop.Me : null;
                if (me != null) { float ds = me.S - c.S, dl = me.Lat - c.Lat, d = Mathf.Sqrt(ds * ds + dl * dl), a = Mathf.DeltaAngle(c.Yaw, Mathf.Atan2(dl, ds) * Mathf.Rad2Deg); if (d < 2.6f && Mathf.Abs(a) < 95f && (Crowd.Clock < c.TalkUntil || Mathf.Repeat(Crowd.Clock + i * 2.1f, 6f) < 2.2f)) { look = a; down = 1f; } }
                b.Pose.Pose(c.Doing, c.Speed, c.Walked, look, down, c.Cup, c.Bag, Crowd.Clock < c.TalkUntil, Time.time, Time.deltaTime);
            }
        }

        public string Status() => Crowd == null ? "no crowd" : $"{Crowd.Status()} bodies {bodies.Count} made {bodies.FindAll(b => b.Person != null).Count} warming {warm:F0}";
    }
}
