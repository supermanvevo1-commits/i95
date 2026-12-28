using System.Collections.Generic;
using System.Linq;
using SurviveI95.World;
using UnityEngine;

namespace SurviveI95.Game
{
    /// <summary>
    /// A motorcycle rider thrown off the bike (7.5), the player's or one in traffic: a copy of the figure where it sat, each
    /// segment a body with its mass, joined at the neck, shoulders, elbows, hips and knees. They slide and tumble on the road
    /// (leathers on asphalt hold about 0.6 g). The road isn't a physics surface, so a floor lies under the rider at the road's
    /// height and slope, with the median wall and the guardrail on either side.
    /// They aren't limp: muscles (RiderDoll.Muscles.cs) brace, slide or tuck, and let go as they come to rest.
    /// </summary>
    public partial class RiderDoll
    {
        public GameObject Root { get; private set; }
        /// <summary>The hips, for the camera, the traffic simulation and tests.</summary>
        public Rigidbody Pelvis { get; private set; }
        public bool Asleep => Pelvis == null || Pelvis.IsSleeping();

        Transform ground; BoxCollider floor, median, rail;
        readonly List<Rigidbody> bodies = new List<Rigidbody>();
        readonly List<Collider> skins = new List<Collider>();
        readonly Dictionary<string, Rigidbody> named = new Dictionary<string, Rigidbody>();
        static PhysicsMaterial skin;
        static readonly List<RiderDoll> alive = new List<RiderDoll>();

        /// <summary>Each segment, the one it hangs from, and its mass with its share of the gear (kg; about 83 in all, a
        /// man of middle build in leathers and a helmet).</summary>
        static readonly (string part, string parent, float kg)[] Segments =
        {
            ("Rider_Pelvis", null, 12f), ("Rider_Torso", "Rider_Pelvis", 28f), ("Rider_Head", "Rider_Torso", 6f),
            ("Rider_UpperArm_L", "Rider_Torso", 2.5f), ("Rider_Forearm_L", "Rider_UpperArm_L", 2f),
            ("Rider_UpperArm_R", "Rider_Torso", 2.5f), ("Rider_Forearm_R", "Rider_UpperArm_R", 2f),
            ("Rider_Thigh_L", "Rider_Pelvis", 9f), ("Rider_Shin_L", "Rider_Thigh_L", 5f),
            ("Rider_Thigh_R", "Rider_Pelvis", 9f), ("Rider_Shin_R", "Rider_Thigh_R", 5f),
        };

        /// <summary>Throws a copy of the figure from where it is, at this speed and spin (world space). Side is the side they go
        /// down on (+1 their right); hard means knocked off rather than sliding down with the bike.</summary>
        public static RiderDoll Throw(GameObject figure, Vector3 at, Quaternion facing, Vector3 velocity, Vector3 spin, float side = 1f, bool hard = true)
        {
            var d = new RiderDoll { Root = Object.Instantiate(figure, at, facing), side = Mathf.Sign(side), hard = hard };
            d.Root.name = "RiderThrown"; d.Root.SetActive(true);
            if (skin == null) skin = new PhysicsMaterial("RiderOnRoad") { dynamicFriction = .62f, staticFriction = .8f, bounciness = 0f, frictionCombine = PhysicsMaterialCombine.Average, bounceCombine = PhysicsMaterialCombine.Minimum };
            var parts = d.Root.GetComponentsInChildren<Transform>(true);
            foreach (var p in parts) if (p.name.StartsWith("Stop_")) p.gameObject.SetActive(false); else if (p.name.StartsWith("Rider_")) p.gameObject.SetActive(true);
            foreach (var r in d.Root.GetComponentsInChildren<MeshRenderer>(true)) r.enabled = true; // unseen until now while the living rider sat there (BikeBody)
            var hipsAt = parts.FirstOrDefault(x => x.name == "Rider_Pelvis"); var about = hipsAt != null ? hipsAt.position : at;
            foreach (var (part, parent, kg) in Segments)
            {
                var t = parts.FirstOrDefault(x => x.name == part); if (t == null) continue;
                var rb = t.gameObject.AddComponent<Rigidbody>();
                rb.mass = kg; rb.interpolation = RigidbodyInterpolation.Interpolate; rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                rb.solverIterations = 16; rb.solverVelocityIterations = 6; rb.linearDamping = 0f; rb.angularDamping = hard ? .25f : 1.2f; rb.maxAngularVelocity = 25f; rb.maxDepenetrationVelocity = 2f;
                // The whole body turns as one at first, so each part starts with its own share of the spin.
                rb.linearVelocity = velocity + Vector3.Cross(spin, t.position - about); rb.angularVelocity = spin;
                d.FitCollider(t, part == "Rider_Head"); rb.inertiaTensor *= part.Contains("Arm") || part.Contains("arm") ? 3f : 1.8f; /* clothes, boots and gear swing slower, and the joints hold through a hard blow */ d.named[part] = rb; d.bodies.Add(rb);
            }
            d.named.TryGetValue("Rider_Pelvis", out var hips); d.Pelvis = hips; d.Join();
            d.ground = new GameObject("RiderGround").transform; var base_ = d.ground.gameObject.AddComponent<Rigidbody>(); base_.isKinematic = true;
            d.floor = d.ground.gameObject.AddComponent<BoxCollider>(); d.floor.size = new Vector3(90f, 2f, 90f); d.floor.center = Vector3.down; d.floor.material = skin;
            BoxCollider Wall(string name) { var w = new GameObject(name).AddComponent<BoxCollider>(); w.transform.SetParent(d.ground, false); w.size = new Vector3(1f, 2.6f, 90f); w.material = skin; return w; }
            d.median = Wall("Median"); d.rail = Wall("Guardrail");
            // Every rider has their own floor at the height of their own stretch of road: nobody trips on someone else's.
            alive.RemoveAll(o => o.Root == null);
            foreach (var o in alive) { d.Ignore(o); o.Ignore(d); }
            alive.Add(d);
            return d;
        }

        // ---- out of a car (7.6): vehicles are solid to them, all but their own while they leave it
        /// <summary>The real body drawn over this one, and what to do with it when the ragdoll goes.</summary>
        public Person Worn; public System.Action Gone; public bool Landed; object own; bool outOfCar;
        public Transform Ground => ground;
        public void Leave(object car) { own = car; outOfCar = true; }

        /// <summary>Says who a car's two boxes are solid to: everybody thrown out of another car. Fallen motorcyclists slide as they always have.</summary>
        public static void Meet(Collider low, Collider cab, object car)
        {
            foreach (var o in alive) { if (o.Root == null) continue; bool pass = !o.outOfCar || o.own == car; foreach (var s in o.skins) if (s != null) { Physics.IgnoreCollision(s, low, pass); if (cab.enabled) Physics.IgnoreCollision(s, cab, pass); } }
        }

        void Ignore(RiderDoll o)
        {
            foreach (var s in skins) { if (s == null || o.floor == null) continue; Physics.IgnoreCollision(s, o.floor); Physics.IgnoreCollision(s, o.median); Physics.IgnoreCollision(s, o.rail); }
        }

        void FitCollider(Transform t, bool head)
        {
            var mf = t.GetComponent<MeshFilter>(); if (mf == null) mf = t.GetComponentInChildren<MeshFilter>();
            Collider c;
            if (mf == null) { var none = t.gameObject.AddComponent<SphereCollider>(); none.radius = .1f; none.material = skin; skins.Add(none); return; }
            var b = mf.sharedMesh.bounds; var size = Vector3.Scale(b.size, mf.transform.lossyScale);
            var centre = t.InverseTransformPoint(mf.transform.TransformPoint(b.center));
            if (head) { var sc = t.gameObject.AddComponent<SphereCollider>(); sc.center = centre; sc.radius = Mathf.Min(size.x, size.y, size.z) * .5f; c = sc; }
            else
            {
                int axis = size.x >= size.y && size.x >= size.z ? 0 : size.y >= size.z ? 1 : 2;
                float other = axis == 0 ? (size.y + size.z) * .25f : axis == 1 ? (size.x + size.z) * .25f : (size.x + size.y) * .25f;
                var cc = t.gameObject.AddComponent<CapsuleCollider>(); cc.direction = axis; cc.center = centre; cc.height = size[axis]; bool trunk = t.name == "Rider_Pelvis" || t.name == "Rider_Torso"; float thin = axis == 0 ? Mathf.Min(size.y, size.z) : axis == 1 ? Mathf.Min(size.x, size.z) : Mathf.Min(size.x, size.y); cc.radius = trunk ? other * .85f : Mathf.Min(other * .8f, thin * .45f); c = cc;
            }
            c.material = skin; skins.Add(c);
        }

        /// <summary>Where the rider is along the road and across it, looking from somewhere near.</summary>
        public void OnRoad(RoutePath road, float near, out float s, out float lateral)
        {
            var p = Pelvis.position; s = near;
            for (int i = 0; i < 2; i++) s = Mathf.Clamp(s + Vector3.Dot(p - road.Center(s), road.Tangent(s)), 1f, road.Length - 1f);
            lateral = Vector3.Dot(p - road.Center(s), road.Right(s));
        }

        /// <summary>Keeps the floor under the rider at the road's height there, and the median wall where it stands (called every
        /// physics step).</summary>
        public void FollowGround(RoutePath road, float near)
        {
            if (ground == null || Pelvis == null) return;
            OnRoad(road, near, out float s, out float lat);
            // The floor stays put while they slide on it (one that moves along with them grips like ice) and is laid again further on.
            if (!laid || Mathf.Abs(s - laidS) > 14f)
            {
                laid = true; laidS = s; ground.SetPositionAndRotation(road.Center(s), Quaternion.LookRotation(road.Tangent(s), Vector3.up));
                var body = ground.GetComponent<Rigidbody>(); body.position = ground.position; body.rotation = ground.rotation;
                // The median wall and the guardrail line, where they stop cars too. Ramps have neither here.
                median.enabled = !road.IsRamp; rail.enabled = median.enabled && lat < road.HalfWidth(s) + RoutePath.BarrierRight; // whoever is already past the rail isn't held back by it
                median.transform.localPosition = new Vector3(-road.HalfWidth(s) - RoutePath.BarrierLeft - .5f, 1.3f, 0f);
                rail.transform.localPosition = new Vector3(road.HalfWidth(s) + RoutePath.BarrierRight + .5f, 1.3f, 0f);
            }
            Muscles(Time.fixedDeltaTime, Pelvis.position.y - road.Center(s).y);
        }

        bool laid; float laidS;

        /// <summary>Something hit the rider: they move at about this speed now.</summary>
        public void Kick(Vector3 velocity)
        {
            foreach (var b in bodies) if (b != null) { b.WakeUp(); b.linearVelocity = Vector3.Lerp(b.linearVelocity, velocity, .8f); }
            hard = true; since = 0f; still = 0f;
        }

        public void Remove()
        {
            alive.Remove(this);
            Gone?.Invoke(); Gone = null; Worn = null;
            if (Root != null) Object.Destroy(Root);
            if (ground != null) Object.Destroy(ground.gameObject);
            Root = null; Pelvis = null; ground = null;
        }
    }
}
