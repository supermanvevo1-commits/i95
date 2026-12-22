using System.Linq;
using SurviveI95.Data;
using UnityEngine;

namespace SurviveI95.Game
{
    /// <summary>
    /// The player's motorcycle (7.5): its body leaning about the line where the tires touch the road, the front end
    /// turning about the steering head, the wheels spinning, and the rider on top (hanging off the inside on a sport bike).
    /// The model comes from Resources/Bikes/&lt;id&gt; when there is one (parts named Lean, Front, Wheel_F, Wheel_R, Rider,
    /// RiderEye, Mirror_L/R, Lamp_*), or else the simple traffic shape stands in. The chase camera rides low and close and
    /// leans with the bike; from the helmet the horizon tilts with it, a little less than the bike does (riders hold their
    /// heads nearer level).
    /// </summary>
    public partial class PlayerCar
    {
        Transform bikeRoot, bikeLean, bikeFront, bikeWheelF, bikeWheelR, bikeRider; Renderer[] bikeHead;
        Quaternion bikeFrontRest, bikeWheelFRest, bikeWheelRRest, bikeRiderRest; Vector3 bikeRiderBase, bikeSteerAxis = Vector3.up;
        string bikeFor = ""; CarLamps bikeLamps;
        float prevLean, leanShown, bikeWheelRadius = .32f, riderHang;
        /// <summary>The bike's lean as drawn this frame (degrees, + right), for the camera and tests.</summary>
        public float LeanShown => leanShown;
        public bool IsBike => bikeRoot != null;

        /// <summary>Puts on the current vehicle's bike body if it's a bike, or takes it off. Call before UpdateCarBody.</summary>
        void UpdateBike()
        {
            if (!Application.isPlaying) return;
            string want = Sim.IsBike ? Sim.Car.id : "";
            if (want == bikeFor) return;
            bikeFor = want;
            if (bikeRoot != null) { Destroy(bikeRoot.gameObject); bikeRoot = null; }
            DropDoll();
            bikeLean = bikeFront = bikeWheelF = bikeWheelR = bikeRider = null; bikeLamps = null;
            if (want == "") return;
            if (!cameraSaved) { carCameraBack = cameraBack; carCameraUp = cameraUp; cameraSaved = true; }

            bikeRoot = new GameObject("BikeBody").transform; bikeRoot.SetParent(transform, false);
            // The sim drives the bike by its centre of gravity; the model is built about the middle of its length.
            float mid = -Sim.BodyBehind;
            bikeLean = new GameObject("Lean").transform; bikeLean.SetParent(bikeRoot, false); // leans about the tires' line on the road
            var prefab = Resources.Load<GameObject>("Bikes/" + want);
            if (prefab != null)
            {
                var inst = Instantiate(prefab, bikeLean); inst.name = "Model_" + want;
                inst.transform.localPosition = Vector3.zero; inst.transform.localRotation = Quaternion.identity;
                var all = inst.GetComponentsInChildren<Transform>(true);
                Transform Part(string n) => all.FirstOrDefault(t => t.name == n);
                bikeFront = Part("Front"); bikeWheelF = Part("Wheel_F"); bikeWheelR = Part("Wheel_R"); bikeRider = Part("Rider");
                var headPart = Part("Rider_Head"); bikeHead = headPart != null ? headPart.GetComponentsInChildren<Renderer>(true) : new Renderer[0];
                var axis = Part("SteerAxis");
                if (bikeFront != null && axis != null) bikeSteerAxis = bikeFront.InverseTransformDirection(axis.up);
                var eye = Part("RiderEye");
                cockpitEye = eye != null ? transform.InverseTransformPoint(eye.position) : new Vector3(0f, 1.45f, -.15f);
                bikeLamps = new CarLamps(transform, inst.transform);
                var head = Part("Lamp_Head");
                if (head != null) { var r = head.GetComponent<Renderer>(); var hc = transform.InverseTransformPoint(r.bounds.center); headBeamAt = new Vector3(.04f, hc.y, transform.InverseTransformPoint(r.bounds.max).z); }
                if (bikeWheelF != null) bikeWheelRadius = Mathf.Clamp(bikeWheelF.GetComponentsInChildren<Renderer>(true).Select(r => r.bounds.extents.y).DefaultIfEmpty(.32f).Max(), .2f, .4f);
            }
            else
            {
                // The traffic shape: body, rider block and helmet, lamps, two wheels.
                var def = GameData.LoadVehicles().vehicles.Find(v => v.id == want);
                var set = TrafficModels.Create(def);
                var body = new GameObject("Model_" + want).transform; body.SetParent(bikeLean, false); body.localPosition = new Vector3(0f, 0f, mid);
                body.gameObject.AddComponent<MeshFilter>().sharedMesh = set.Near;
                body.gameObject.AddComponent<MeshRenderer>().sharedMaterials = TrafficModels.Materials(want == "motorcycle_sport" ? new Color(.05f, .12f, .45f) : new Color(.08f, .08f, .08f));
                cockpitEye = new Vector3(0f, 1.62f, mid + (want == "motorcycle_sport" ? .3f : -.02f));
            }
            if (bikeFront != null) bikeFrontRest = bikeFront.localRotation;
            if (bikeWheelF != null) bikeWheelFRest = bikeWheelF.localRotation;
            if (bikeWheelR != null) bikeWheelRRest = bikeWheelR.localRotation;
            if (bikeRider != null) { bikeRiderRest = bikeRider.localRotation; bikeRiderBase = bikeRider.localPosition; }
            eyeMeasured = true;
            if (bikeLamps != null) lamps = bikeLamps; // also when one bike follows another (the body code sees no change then)
            // The chase view of a bike: close behind and low, about the rider's shoulders (the creator's reference video).
            cameraBack = 3.9f; cameraUp = 1.75f; pivotHeight = 1.15f;
            leanShown = prevLean = Sim.Lean * Mathf.Rad2Deg;
        }

        /// <summary>The lean, the front end, the wheels and the rider, between physics steps as smoothly as the rest.</summary>
        void BikeVisuals(float t)
        {
            if (bikeLean == null) return;
            leanShown = Mathf.LerpAngle(prevLean, Sim.Lean * Mathf.Rad2Deg, t);
            // Down, the bike lies on its side: the side of its fairing or tank on the road rather than the tires' line.
            float lift = Sim.Down ? Mathf.Abs(Mathf.Sin(leanShown * Mathf.Deg2Rad)) * .16f : 0f;
            bikeLean.localPosition = Vector3.up * lift;
            bikeLean.localRotation = Quaternion.Euler(Sim.Down ? 0f : pitch * .6f, 0f, -leanShown);
            if (bikeFront != null) bikeFront.localRotation = bikeFrontRest * Quaternion.AngleAxis(Sim.WheelAngle * Mathf.Rad2Deg, bikeSteerAxis);
            var spin = Quaternion.Euler(wheelSpin * (.32f / bikeWheelRadius), 0f, 0f);
            if (bikeWheelF != null) bikeWheelF.localRotation = bikeWheelFRest * spin;
            if (bikeWheelR != null) bikeWheelR.localRotation = bikeWheelRRest * spin;
            if (bikeRider != null)
            {
                // A sport rider hangs off the inside past about 15 degrees, as racers and quick street riders do; a cruiser
                // rider sits upright on the bike. The rider leaves the bike when it goes down.
                bool sport = Sim.Car.maxLean > 45f;
                float want = sport && !Sim.Down ? Mathf.Clamp((Mathf.Abs(leanShown) - 15f) / 20f, 0f, 1f) * Mathf.Sign(leanShown) : 0f;
                riderHang = Mathf.Lerp(riderHang, want, 1f - Mathf.Exp(-Time.deltaTime * 6f));
                bikeRider.localPosition = bikeRiderBase + Vector3.right * riderHang * .14f;
                bikeRider.localRotation = bikeRiderRest * Quaternion.Euler(0f, 0f, -riderHang * 9f);
            }
            // From the helmet the rider's own head is out of the picture (the camera is inside it).
            if (bikeHead != null) foreach (var r in bikeHead) if (r != null) r.enabled = !Cockpit;
            // The rider leaves the bike when it goes down, and is back on it after a reset.
            if (Sim.Down && doll == null) ThrowRider();
            else if (!Sim.Down && doll != null) DropDoll();
        }

        // ---- the rider thrown (7.5): the figure's own segments as a ragdoll
        GameObject doll; Rigidbody dollPelvis; Transform dollGround; static PhysicsMaterial riderSkin;
        /// <summary>The thrown rider's hips, for the camera and tests (null while riding).</summary>
        public Rigidbody ThrownRider => dollPelvis;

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

        /// <summary>
        /// Throws the rider off the bike as a ragdoll: a copy of the figure where it sat, each segment a body with its
        /// mass, joined at the neck, shoulders, elbows, hips and knees, moving at the bike's speed when it fell. They slide
        /// and tumble on the road (leathers on asphalt hold about 0.6 g). The road isn't a physics surface, so a floor
        /// follows the rider at the road's height.
        /// </summary>
        void ThrowRider()
        {
            if (bikeRider == null) return;
            doll = Instantiate(bikeRider.gameObject, bikeRider.position, bikeRider.rotation);
            doll.name = "RiderThrown"; doll.SetActive(true);
            bikeRider.gameObject.SetActive(false);
            if (riderSkin == null) riderSkin = new PhysicsMaterial("RiderOnRoad") { dynamicFriction = .6f, staticFriction = .75f, bounciness = .05f, frictionCombine = PhysicsMaterialCombine.Average, bounceCombine = PhysicsMaterialCombine.Minimum };
            var road = Sim.Current ?? Path;
            var vel = road.Tangent(Sim.S) * Sim.RiderSpeedS + road.Right(Sim.S) * Sim.RiderSpeedLat;
            // A low-side drops the rider onto the road; a hit from a car or a wall throws them up a little and rolls them.
            bool hit = Sim.FallCause == "vehicle" || Sim.FallCause == "barrier" || Sim.FallCause.StartsWith("fall: vehicle");
            var parts = doll.GetComponentsInChildren<Transform>(true);
            var bodies = new System.Collections.Generic.Dictionary<string, Rigidbody>();
            foreach (var (part, parent, kg) in Segments)
            {
                var t = parts.FirstOrDefault(x => x.name == part); if (t == null) continue;
                var rb = t.gameObject.AddComponent<Rigidbody>();
                rb.mass = kg; rb.interpolation = RigidbodyInterpolation.Interpolate; rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                rb.solverIterations = 12; rb.angularDamping = .3f; rb.linearDamping = .02f;
                rb.linearVelocity = vel + Vector3.up * (hit ? 2.2f : .6f) + road.Right(Sim.S) * (Sim.DownSide * (hit ? 1.2f : .4f));
                rb.angularVelocity = road.Tangent(Sim.S) * (-Sim.DownSide * (hit ? 4f : 2f));
                FitCollider(t, part == "Rider_Head");
                bodies[part] = rb;
                if (parent != null && bodies.TryGetValue(parent, out var up))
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
            bodies.TryGetValue("Rider_Pelvis", out dollPelvis);
            dollGround = new GameObject("RiderGround").transform;
            var box = dollGround.gameObject.AddComponent<BoxCollider>(); box.size = new Vector3(80f, 2f, 80f); box.material = riderSkin;
            FollowGround();
            Flash($"You went down ({FallWords(Sim.FallCause)}). R gets you back on the bike.", 5f);
        }

        static string FallWords(string cause) => cause.Replace("fall: ", "") switch
        {
            "lost grip" => "the tires lost their grip", "hard parts" => "leaned until the frame touched", "vehicle" => "hit by a vehicle",
            "barrier" => "hit the barrier", "test" => "a test", var c => c
        };

        void FitCollider(Transform t, bool head)
        {
            var mf = t.GetComponent<MeshFilter>() ?? t.GetComponentInChildren<MeshFilter>();
            if (mf == null) { t.gameObject.AddComponent<SphereCollider>().radius = .1f; return; }
            var b = mf.sharedMesh.bounds; var size = Vector3.Scale(b.size, mf.transform.lossyScale);
            var centre = t.InverseTransformPoint(mf.transform.TransformPoint(b.center));
            Collider c;
            if (head) { var sc = t.gameObject.AddComponent<SphereCollider>(); sc.center = centre; sc.radius = Mathf.Min(size.x, size.y, size.z) * .5f; c = sc; }
            else
            {
                int axis = size.x >= size.y && size.x >= size.z ? 0 : size.y >= size.z ? 1 : 2;
                float other = axis == 0 ? (size.y + size.z) * .25f : axis == 1 ? (size.x + size.z) * .25f : (size.x + size.y) * .25f;
                var cc = t.gameObject.AddComponent<CapsuleCollider>(); cc.direction = axis; cc.center = centre; cc.height = size[axis]; cc.radius = other * .9f; c = cc;
            }
            c.material = riderSkin;
        }

        /// <summary>Keeps the floor under the thrown rider at the road's height there (called every physics step).</summary>
        void FollowGround()
        {
            if (dollGround == null || dollPelvis == null) return;
            var road = Sim.Current ?? Path; var p = dollPelvis.position;
            var c0 = road.Center(Sim.S);
            float s = Mathf.Clamp(Sim.S + Vector3.Dot(p - c0, road.Tangent(Sim.S)), 1f, road.Length - 1f);
            var tan = road.Tangent(s); tan.y = 0f;
            dollGround.SetPositionAndRotation(new Vector3(p.x, road.Center(s).y - 1f, p.z), Quaternion.LookRotation(tan.normalized, Vector3.up));
        }

        void DropDoll()
        {
            if (doll != null) Destroy(doll);
            if (dollGround != null) Destroy(dollGround.gameObject);
            doll = null; dollPelvis = null; dollGround = null;
            if (bikeRider != null) bikeRider.gameObject.SetActive(true);
        }
    }
}
