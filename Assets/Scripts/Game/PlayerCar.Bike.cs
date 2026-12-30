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
        float prevLean, leanShown, bikeWheelRadius = .32f, riderHang, footLean; GameObject[] rideLeg, stopLeg; bool footDown;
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
            DropDoll(); bikeNeedles.Clear();
            bikeLean = bikeFront = bikeWheelF = bikeWheelR = bikeRider = null; bikeLamps = null; rideLeg = stopLeg = null; footDown = false;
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
                // At a stop the left foot goes down: a second left leg stands in for the riding one.
                rideLeg = new[] { "Rider_Thigh_L", "Rider_Shin_L" }.Select(Part).Where(p => p != null).Select(p => p.gameObject).ToArray();
                stopLeg = new[] { "Stop_Thigh_L", "Stop_Shin_L" }.Select(Part).Where(p => p != null).Select(p => p.gameObject).ToArray();
                footDown = false; footLean = 0f; foreach (var g in stopLeg) g.SetActive(false);
                var headPart = Part("Rider_Head"); bikeHead = headPart != null ? headPart.GetComponentsInChildren<Renderer>(true) : new Renderer[0];
                var axis = Part("SteerAxis");
                if (bikeFront != null && axis != null) bikeSteerAxis = bikeFront.InverseTransformDirection(axis.up);
                foreach (var t in all.Where(t => t.name.StartsWith("Gauge_") && t.GetComponent<MeshFilter>() != null)) bikeNeedles.Add((Needle(t, NeedleMaterial), t.name.Substring(6)));
                var eye = Part("RiderEye");
                cockpitEye = eye != null ? transform.InverseTransformPoint(eye.position) : new Vector3(0f, 1.45f, -.15f);
                if (want == "motorcycle_sport") cockpitEye += new Vector3(0f, -.07f, -.15f); // tucked back behind the screen, so the clocks and mirrors are in view (7c.6)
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
            SaveScene(); // before the lamps change hands, or the bike's would be kept as the sedan's and used after the bike is gone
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
            float slow = Mathf.Abs(Sim.Speed); bool foot = !Sim.Down && (footDown ? slow < 2.2f : slow < 1.4f);
            if (foot != footDown && stopLeg != null && stopLeg.Length == 2) { footDown = foot; foreach (var g in stopLeg) g.SetActive(foot); foreach (var g in rideLeg) g.SetActive(!foot); }
            footLean = Mathf.Lerp(footLean, footDown ? -3.2f : 0f, 1f - Mathf.Exp(-Time.deltaTime * 6f)); // it rests on that foot
            bikeLean.localRotation = Quaternion.Euler(Sim.Down ? 0f : pitch * .6f, 0f, -leanShown - footLean);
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
            if (bikeHead != null && !OnFoot && !(Rider != null && Rider.Riding)) foreach (var r in bikeHead) if (r != null) r.enabled = !Cockpit;
            // The rider leaves the bike when it goes down, and is back on it after a reset.
            if (Sim.Down && doll == null) ThrowRider();
            else if (!Sim.Down && doll != null) DropDoll();
        }

        // ---- the rider thrown (7.5): the figure's own segments as a ragdoll (RiderDoll, shared with traffic's riders)
        RiderDoll thrown; public RiderDoll Thrown => thrown; GameObject doll => thrown?.Root; Rigidbody dollPelvis => thrown?.Pelvis;
        /// <summary>The thrown rider's hips, for the camera and tests (null while riding).</summary>
        public Rigidbody ThrownRider => dollPelvis;

        /// <summary>Throws the rider off the bike at the bike's speed when it fell.</summary>
        void ThrowRider()
        {
            if (bikeRider == null) return;
            var road = Sim.Current ?? Path;
            // A low-side drops the rider onto the road; a hit from a car or a wall throws them up a little and rolls them.
            bool hit = Sim.FallCause == "vehicle" || Sim.FallCause == "barrier" || Sim.FallCause.StartsWith("fall: vehicle");
            var vel = road.Tangent(Sim.S) * Sim.RiderSpeedS + road.Right(Sim.S) * Sim.RiderSpeedLat;
            vel += Vector3.up * (hit ? 1.9f : 0f) + road.Right(Sim.S) * (Sim.DownSide * (hit ? 1.2f : .3f));
            // Knocked off, they go over the bars and to the side; sliding out, they only roll down with the bike.
            var spin = road.Tangent(Sim.S) * (-Sim.DownSide * (hit ? 2.5f : 1.6f)) + road.Right(Sim.S) * (hit ? Mathf.Clamp(Sim.FallSpeed * .16f, 1f, 4.5f) : 0f);
            thrown = RiderDoll.Throw(bikeRider.gameObject, bikeRider.position, bikeRider.rotation, vel, spin, Sim.DownSide, hit);
            bikeRider.gameObject.SetActive(false);
            FollowGround();
            Flash($"You went down ({FallWords(Sim.FallCause)}). R gets you back on the bike.", 5f);
        }

        static string FallWords(string cause) => cause.Replace("fall: ", "") switch
        {
            "lost grip" => "the tires lost their grip", "hard parts" => "leaned until the frame touched", "vehicle" => "hit by a vehicle",
            "barrier" => "hit the barrier", "test" => "a test", var c => c
        };

        /// <summary>Keeps the floor under the thrown rider at the road's height there (called every physics step).</summary>
        void FollowGround() => thrown?.FollowGround(Sim.Current ?? Path, Sim.S);

        void DropDoll()
        {
            thrown?.Remove(); thrown = null;
            if (bikeRider != null) bikeRider.gameObject.SetActive(true);
        }
    }
}
