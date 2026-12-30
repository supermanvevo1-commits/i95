using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace SurviveI95.Game
{
    /// <summary>
    /// Each car's own body with its interior (7.4b): a model made by Tools/blender/prep_cars.py, in
    /// Resources/Cars/&lt;id&gt;, worn in place of the scene's family sedan. Its parts are named for the game: the wheels turn
    /// and steer, the steering wheel turns about its column, needles sweep the dials, the mirrors show live pictures, the
    /// lamps light, the paint panels crumple, and the driver's eyes are where the model says. Back on the family sedan,
    /// the scene's own parts come back as they were, dents and all.
    /// </summary>
    public partial class PlayerCar
    {
        string bodyFor = "";
        CarDoor sceneDoor, ownDoor, rigDoor;
        /// <summary>The driver's door of whatever is on now, or null (a motorcycle).</summary>
        public CarDoor Door { get { var d = IsBike ? null : IsRig ? rigDoor : bodyFor != "" ? ownDoor : sceneDoor; return d != null && d.Pivot != null ? d : null; } }
        readonly List<GameObject> bodyParts = new List<GameObject>();
        readonly List<(Transform pivot, string gauge)> bodyNeedles = new List<(Transform, string)>();
        readonly List<(Transform pivot, string gauge)> bikeNeedles = new List<(Transform, string)>(); // the motorcycle's clocks (7c.7)
        Material needleMaterial;
        Material NeedleMaterial { get { if (needleMaterial == null) { needleMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit")); needleMaterial.SetColor("_BaseColor", new Color(1f, .3f, .05f)); } return needleMaterial; } }

        // The scene's family sedan, kept to put back.
        bool sceneSaved;
        Transform sceneModel, sceneSteering;
        Transform[] sceneWheels, sceneSpins;
        CarLamps sceneLamps;
        Renderer[] sceneMirrorParts; float[] sceneMirrorHalf;
        readonly List<(Mesh mesh, Vector3[] rest, Matrix4x4 toModel, Matrix4x4 fromModel)> sceneCrumple = new List<(Mesh, Vector3[], Matrix4x4, Matrix4x4)>();

        // How this body's parts sit at rest and move.
        Quaternion steeringRest = Quaternion.identity;
        Vector3 steeringLocalAxis = SteeringAxis;
        readonly Quaternion[] wheelRest = { Quaternion.identity, Quaternion.identity, Quaternion.identity, Quaternion.identity };
        readonly Quaternion[] spinRest = { Quaternion.identity, Quaternion.identity, Quaternion.identity, Quaternion.identity };
        float wheelRadius = WheelRadius, crumpleStart = 1.15f, crumpleNose = 2.35f;
        Vector3 headBeamAt = new Vector3(.62f, .72f, 2.25f);

        /// <summary>The body that leans on the springs: the scene's family sedan, or the car's own model.</summary>
        public Transform BodyRoot => model;
        /// <summary>For tests: which body is on and what was found on it.</summary>
        public string BodyState => bodyFor == ""
            ? (IsRig ? "the rig's own model" : "the scene's family sedan")
            : $"{bodyFor}: wheels {new[] { fl, fr, rl, rr }.Count(w => w != null)} (radius {wheelRadius:F2} m), steering wheel {(steeringPivot != null ? "yes" : "no")}, " +
              $"needles {bodyNeedles.Count}, mirrors {mirrorParts.Count(m => m != null)}, lamps {lamps?.LampCount ?? 0}, crumpling parts {crumple.Count} (zone {crumpleStart:F2}-{crumpleNose:F2} m), " +
              $"eye ({cockpitEye.x:F2}, {cockpitEye.y:F2}, {cockpitEye.z:F2}), camera pivot {pivotHeight:F2} m";

        /// <summary>Puts on the current car's own body if it has one, or gives the scene's family sedan back. A rig's
        /// tractor and trailer are UpdateRig's; call that first (it shows or hides whichever body is on).</summary>
        void UpdateCarBody()
        {
            if (!Application.isPlaying) return;
            string want = Sim.IsBike ? "#bike" : Sim.Rig == null && Resources.Load<GameObject>("Cars/" + Sim.Car.id) != null ? Sim.Car.id : "";
            if (want == bodyFor) return;
            bodyFor = want;
            SaveScene();
            foreach (var p in bodyParts) if (p != null) Destroy(p);
            bodyParts.Clear(); bodyNeedles.Clear();
            bool own = want != "" && !Sim.IsBike, rig = Sim.Rig != null || Sim.IsBike; // a rig or a bike wears its own body (7.4, 7.5)
            if (sceneModel != null) sceneModel.gameObject.SetActive(!own && !rig);
            foreach (var w in sceneWheels) if (w != null) w.gameObject.SetActive(!own && !rig);
            if (mirrors != null) mirrors.SetActive(!own && !Sim.IsBike); // the family sedan's mirror cameras
            if (headBeams != null) { foreach (var l in headBeams) if (l != null) Destroy(l.gameObject); headBeams = null; }
            modelBaseSet = false;
            if (!cameraSaved) { carCameraBack = cameraBack; carCameraUp = cameraUp; cameraSaved = true; }
            if (own) BuildCarBody(Resources.Load<GameObject>("Cars/" + want));
            else RestoreScene(rig);
            if (Sim.IsBike) { mirrorParts = new Renderer[3]; mirrorHalfWidth = new[] { .1f, .1f, .1f }; if (bikeLamps != null) lamps = bikeLamps; } // the bike's own lamps (7.5)
        }

        void SaveScene()
        {
            if (sceneSaved) return;
            sceneSaved = true;
            sceneModel = model; sceneSteering = steeringPivot;
            sceneWheels = new[] { fl, fr, rl, rr }; sceneSpins = new[] { flSpin, frSpin, rlSpin, rrSpin };
            sceneLamps = lamps; sceneMirrorParts = mirrorParts; sceneMirrorHalf = mirrorHalfWidth;
            sceneCrumple.AddRange(crumple);
        }

        /// <summary>A still copy of the scene's family sedan, for the garage (7b.4): the body and its four wheels.</summary>
        public GameObject CopyFamilySedan(Transform parent)
        {
            SaveScene();
            var g = new GameObject("Sedan"); g.transform.SetParent(parent, false);
            var parts = new List<Transform> { sceneModel }; parts.AddRange(sceneWheels);
            foreach (var p in parts)
            {
                if (p == null) continue;
                var c = Instantiate(p.gameObject, g.transform); c.name = p.name; c.SetActive(true);
                c.transform.localPosition = transform.InverseTransformPoint(p.position); c.transform.localRotation = Quaternion.Inverse(transform.rotation) * p.rotation;
            }
            return g;
        }

        void RestoreScene(bool rig)
        {
            model = sceneModel; steeringPivot = sceneSteering;
            fl = sceneWheels[0]; fr = sceneWheels[1]; rl = sceneWheels[2]; rr = sceneWheels[3];
            flSpin = sceneSpins[0]; frSpin = sceneSpins[1]; rlSpin = sceneSpins[2]; rrSpin = sceneSpins[3];
            lamps = sceneLamps; mirrorParts = sceneMirrorParts; mirrorHalfWidth = sceneMirrorHalf;
            crumple.Clear(); crumple.AddRange(sceneCrumple); appliedCrush = -1f; // dents as the car has them now
            steeringRest = Quaternion.identity; steeringLocalAxis = SteeringAxis;
            for (int i = 0; i < 4; i++) { wheelRest[i] = Quaternion.identity; spinRest[i] = Quaternion.identity; }
            wheelRadius = WheelRadius; crumpleStart = 1.15f; crumpleNose = 2.35f; headBeamAt = new Vector3(.62f, .72f, 2.25f);
            if (rig) return; // the rig keeps its own camera and eyes
            cameraBack = carCameraBack; cameraUp = carCameraUp; pivotHeight = PivotHeight;
            eyeMeasured = false; MeasureEye();
        }

        void BuildCarBody(GameObject prefab)
        {
            var root = new GameObject("CarBody").transform;
            root.SetParent(transform, false);
            bodyParts.Add(root.gameObject);
            var inst = Instantiate(prefab, root); inst.name = "Model_" + bodyFor; SurfaceKit.DressCar(inst.transform);
            inst.transform.localPosition = Vector3.zero; inst.transform.localRotation = Quaternion.identity;
            model = root;

            var all = inst.GetComponentsInChildren<Transform>(true);
            Transform Part(string name) => all.FirstOrDefault(t => t.name == name);

            // The wheels ride on the road, not on the springs: out of the leaning body, onto the car.
            var q = new[] { "FL", "FR", "RL", "RR" };
            var nodes = new Transform[4]; var spins = new Transform[4];
            for (int i = 0; i < 4; i++)
            {
                var w = Part("Wheel_" + q[i]);
                if (w == null) continue;
                w.SetParent(transform, true); bodyParts.Add(w.gameObject);
                nodes[i] = w; wheelRest[i] = w.localRotation;
                spins[i] = w.Cast<Transform>().FirstOrDefault(c => c.name.StartsWith("Spin"));
                spinRest[i] = spins[i] != null ? spins[i].localRotation : Quaternion.identity;
            }
            fl = nodes[0]; fr = nodes[1]; rl = nodes[2]; rr = nodes[3];
            flSpin = spins[0]; frSpin = spins[1]; rlSpin = spins[2]; rrSpin = spins[3];
            var tire = flSpin != null ? flSpin.GetComponentsInChildren<Renderer>(true).Select(r => r.bounds.extents.y).DefaultIfEmpty(WheelRadius).Max() : WheelRadius;
            wheelRadius = Mathf.Clamp(tire, .25f, .55f);

            // The steering wheel turns about its column: its own up axis.
            steeringPivot = Part("SteeringWheel");
            if (steeringPivot != null) { steeringRest = steeringPivot.localRotation; steeringLocalAxis = Vector3.up; }

            // Needles on the dials (they turn about the face's normal, from 12 o'clock).
            foreach (var t in all.Where(t => t.name.StartsWith("Gauge_") && t.GetComponent<MeshFilter>() != null))
                bodyNeedles.Add((Needle(t, NeedleMaterial), t.name.Substring(6)));

            // Where the driver's eyes are.
            var eye = Part("DriverEye");
            if (eye != null) { cockpitEye = transform.InverseTransformPoint(eye.position); eyeMeasured = true; }

            // The body's size, in car space, for the camera, the crumple zone and the rear mirror's camera.
            var renderers = inst.GetComponentsInChildren<Renderer>(true);
            var lo = Vector3.positiveInfinity; var hi = Vector3.negativeInfinity;
            foreach (var r in renderers)
            {
                var b = r.bounds;
                foreach (var c in new[] { b.min, b.max }) { var lc = transform.InverseTransformPoint(c); lo = Vector3.Min(lo, lc); hi = Vector3.Max(hi, lc); }
            }

            // Live mirrors: the door mirrors look back along the sides from the glass, the one inside from just behind the
            // car (as the family sedan's does), so it doesn't film the cabin.
            Renderer Glass(string n) { var t = Part(n); return t != null ? t.GetComponent<Renderer>() : null; }
            Renderer mL = Glass("Mirror_L"), mRear = Glass("Mirror_Rear"), mR = Glass("Mirror_R");
            if (mirrors != null)
            {
                if (mL != null) mirrors.AddMirror(mL, root, 512, 512, 12f, 34f);
                if (mR != null) mirrors.AddMirror(mR, root, 512, 512, -12f, 34f);
                if (mRear != null) mirrors.AddMirrorAt(mRear, root, new Vector3(0f, hi.y * .75f, lo.z - .13f), 1024, 384, 0f, 34f, .2f);
            }
            mirrorParts = new[] { mL, mRear, mR };
            mirrorHalfWidth = mirrorParts.Select(m =>
            {
                if (m == null) return .12f;
                var mf = m.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null) return .12f;
                var e = Vector3.Scale(mf.sharedMesh.bounds.extents, m.transform.lossyScale);
                return Mathf.Max(Mathf.Abs(e.x), Mathf.Abs(e.y), Mathf.Abs(e.z));
            }).ToArray();

            // The headlight beams from this car's headlamps.
            var head = Glass("Lamp_Head");
            if (head != null)
            {
                var hc = transform.InverseTransformPoint(head.bounds.center); var he = head.bounds.extents;
                headBeamAt = new Vector3(Mathf.Max(.3f, he.x * .65f), hc.y, transform.InverseTransformPoint(head.bounds.max).z);
            }
            lamps = new CarLamps(transform, root);

            // The front 1.2 m crumples in a crash: the paint, and with it the grille, bumper, lamps and whatever else is
            // there (these models carry those as parts of their own, so the paint alone would leave them standing). The
            // cabin is behind the zone.
            crumple.Clear(); ownDoor = CarDoor.Cut(this, root, bodyFor);
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!r.enabled || !(r.name == "Body" || r.name.Contains("_body_") || r.name.StartsWith("Lamp_"))) continue;
                var filter = r.GetComponent<MeshFilter>();
                if (filter == null || filter.sharedMesh == null || !filter.sharedMesh.isReadable) continue;
                var m = filter.mesh; var toModel = model.worldToLocalMatrix * r.transform.localToWorldMatrix;
                crumple.Add((m, m.vertices, toModel, toModel.inverse));
            }
            crumpleNose = hi.z; crumpleStart = hi.z - 1.2f; appliedCrush = -1f;

            // The chase camera circles a point at the roof, farther back for a longer, taller vehicle.
            float height = hi.y, length = hi.z - lo.z;
            pivotHeight = Mathf.Max(PivotHeight, height * .88f);
            cameraBack = carCameraBack * Mathf.Max(1f, length / 4.63f);
            cameraUp = carCameraUp + (pivotHeight - PivotHeight);
        }

        /// <summary>This body's needles: speed to 160 mph, the engine to 8,000 rpm, round 270 degrees.</summary>
        void BodyGauges(float mph, float tach)
        {
            foreach (var (pivot, gauge) in IsBike ? bikeNeedles : bodyNeedles)
            {
                if (pivot == null) continue;
                float v = gauge == "Speed" ? mph / 160f : gauge == "Tach" ? tach : gauge == "Fuel" ? (Trip != null ? Trip.FuelFraction : .7f) : .5f;
                pivot.localRotation = Quaternion.AngleAxis(-135f + 270f * Mathf.Clamp01(v), Vector3.up);
            }
        }
    }
}
