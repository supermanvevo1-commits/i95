using System.Collections.Generic;
using System.Linq;
using SurviveI95.World;
using UnityEngine;

namespace SurviveI95.Game
{
    /// <summary>
    /// A motorcycle rider thrown off the bike (7.5), the player's or one in traffic: a copy of the figure where it sat, each
    /// segment a body with its mass, joined at the neck, shoulders, elbows, hips and knees. They slide and tumble on the road
    /// (leathers on asphalt hold about 0.6 g). The road isn't a physics surface, so a floor follows the rider at the road's
    /// height, with the median wall and the guardrail on either side.
    /// </summary>
    public class RiderDoll
    {
        public GameObject Root { get; private set; }
        /// <summary>The hips, for the camera, the traffic simulation and tests.</summary>
        public Rigidbody Pelvis { get; private set; }
        public bool Asleep => Pelvis == null || Pelvis.IsSleeping();

        Transform ground; BoxCollider floor, median, rail;
        readonly List<Rigidbody> bodies = new List<Rigidbody>();
        readonly List<Collider> skins = new List<Collider>();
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

        /// <summary>Throws a copy of the figure from where it is, at this speed and spin (world space).</summary>
        public static RiderDoll Throw(GameObject figure, Vector3 at, Quaternion facing, Vector3 velocity, Vector3 spin)
        {
            var d = new RiderDoll { Root = Object.Instantiate(figure, at, facing) };
            d.Root.name = "RiderThrown"; d.Root.SetActive(true);
            if (skin == null) skin = new PhysicsMaterial("RiderOnRoad") { dynamicFriction = .6f, staticFriction = .75f, bounciness = .05f, frictionCombine = PhysicsMaterialCombine.Average, bounceCombine = PhysicsMaterialCombine.Minimum };
            var parts = d.Root.GetComponentsInChildren<Transform>(true);
            foreach (var p in parts) if (p.name.StartsWith("Stop_")) p.gameObject.SetActive(false); else if (p.name.StartsWith("Rider_")) p.gameObject.SetActive(true);
            var named = new Dictionary<string, Rigidbody>();
            foreach (var (part, parent, kg) in Segments)
            {
                var t = parts.FirstOrDefault(x => x.name == part); if (t == null) continue;
                var rb = t.gameObject.AddComponent<Rigidbody>();
                rb.mass = kg; rb.interpolation = RigidbodyInterpolation.Interpolate; rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                rb.solverIterations = 12; rb.angularDamping = .3f; rb.linearDamping = .02f;
                rb.linearVelocity = velocity; rb.angularVelocity = spin;
                d.FitCollider(t, part == "Rider_Head");
                named[part] = rb; d.bodies.Add(rb);
                if (parent != null && named.TryGetValue(parent, out var up))
                {
                    var j = t.gameObject.AddComponent<CharacterJoint>();
                    j.connectedBody = up; j.anchor = Vector3.zero; j.autoConfigureConnectedAnchor = true; j.enableProjection = true;
                    var mf = t.GetComponentInChildren<MeshFilter>();
                    var along = mf != null ? t.InverseTransformPoint(mf.transform.TransformPoint(mf.sharedMesh.bounds.center)).normalized : Vector3.down;
                    j.axis = along; j.swingAxis = Mathf.Abs(Vector3.Dot(along, Vector3.right)) < .9f ? Vector3.right : Vector3.up;
                    bool limb = part.Contains("Forearm") || part.Contains("Shin"), neck = part == "Rider_Head";
                    j.lowTwistLimit = new SoftJointLimit { limit = -20f }; j.highTwistLimit = new SoftJointLimit { limit = 20f };
                    j.swing1Limit = new SoftJointLimit { limit = limb ? 110f : neck ? 40f : 70f };
                    j.swing2Limit = new SoftJointLimit { limit = limb ? 12f : neck ? 35f : 45f };
                }
            }
            named.TryGetValue("Rider_Pelvis", out var hips); d.Pelvis = hips;
            d.ground = new GameObject("RiderGround").transform;
            d.floor = d.ground.gameObject.AddComponent<BoxCollider>(); d.floor.size = new Vector3(80f, 2f, 80f); d.floor.material = skin;
            BoxCollider Wall(string name) { var w = new GameObject(name).AddComponent<BoxCollider>(); w.transform.SetParent(d.ground, false); w.size = new Vector3(1f, 2.6f, 80f); w.material = skin; return w; }
            d.median = Wall("Median"); d.rail = Wall("Guardrail");
            // Every rider has their own floor at the height of their own stretch of road: nobody trips on someone else's.
            alive.RemoveAll(o => o.Root == null);
            foreach (var o in alive) { d.Ignore(o); o.Ignore(d); }
            alive.Add(d);
            return d;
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
                var cc = t.gameObject.AddComponent<CapsuleCollider>(); cc.direction = axis; cc.center = centre; cc.height = size[axis]; cc.radius = other * .9f; c = cc;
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
            var tan = road.Tangent(s); tan.y = 0f;
            ground.SetPositionAndRotation(new Vector3(Pelvis.position.x, road.Center(s).y - 1f, Pelvis.position.z), Quaternion.LookRotation(tan.normalized, Vector3.up));
            // The median wall and the guardrail line, where they stop cars too. Ramps have neither here.
            median.enabled = rail.enabled = !road.IsRamp;
            median.transform.localPosition = new Vector3(-road.HalfWidth(s) - RoutePath.BarrierLeft - .5f - lat, 1.3f, 0f);
            rail.transform.localPosition = new Vector3(road.HalfWidth(s) + RoutePath.BarrierRight + .5f - lat, 1.3f, 0f);
        }

        /// <summary>Something hit the rider: they move at about this speed now.</summary>
        public void Kick(Vector3 velocity)
        {
            foreach (var b in bodies) if (b != null) { b.WakeUp(); b.linearVelocity = Vector3.Lerp(b.linearVelocity, velocity, .8f); }
        }

        public void Remove()
        {
            alive.Remove(this);
            if (Root != null) Object.Destroy(Root);
            if (ground != null) Object.Destroy(ground.gameObject);
            Root = null; Pelvis = null; ground = null;
        }
    }
}
