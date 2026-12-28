using System.Collections.Generic;
using UnityEngine;

namespace SurviveI95.Game
{
    /// <summary>
    /// The thrown rider's muscles: physics carries the body, and each joint pulls toward a pose with a person's strength. First
    /// the start: still gripping, an arm out to the side they fall on. Then, sliding down with the bike, long and flat with the
    /// arms in; knocked off, a tuck with the head behind the arms. The strength drains, and near rest they go slack and stay put.
    /// Knees and elbows are hinges that bend one way only.
    /// </summary>
    public partial class RiderDoll
    {
        class Muscle { public string Part; public ConfigurableJoint J; public Rigidbody Body, Up; public Quaternion Rel0, ToJoint; public Vector3 Dir0, Hinge; public float Flex0; public bool Bends; }
        readonly List<Muscle> muscles = new List<Muscle>(); readonly Dictionary<string, Quaternion> aim = new Dictionary<string, Quaternion>();
        float side = 1f, since, still; bool hard; Quaternion upright = Quaternion.identity;

        /// <summary>A pose, in the hips' own space (x their right, y up the back, z ahead): which way each part lies, and how far knees and elbows bend.</summary>
        struct Pose { public Vector3 Torso, Head, ThighL, ThighR, ArmL, ArmR; public float KneeL, KneeR, ElbowL, ElbowR; }
        static readonly Pose Slide = new Pose { Torso = new Vector3(0f, 1f, .12f), Head = new Vector3(0f, 1f, .42f), ThighL = new Vector3(-.2f, -1f, .28f), ThighR = new Vector3(.16f, -1f, .5f), KneeL = 22f, KneeR = 48f, ArmL = new Vector3(-.35f, -.6f, .7f), ArmR = new Vector3(.35f, -.6f, .7f), ElbowL = 105f, ElbowR = 95f };
        static readonly Pose Tuck = new Pose { Torso = new Vector3(0f, 1f, .5f), Head = new Vector3(0f, 1f, 1.1f), ThighL = new Vector3(-.2f, -.25f, 1f), ThighR = new Vector3(.2f, -.05f, 1f), KneeL = 95f, KneeR = 110f, ArmL = new Vector3(-.4f, .15f, 1f), ArmR = new Vector3(.4f, .3f, 1f), ElbowL = 115f, ElbowR = 125f };

        /// <summary>How a part was turned at the throw.</summary>
        public Quaternion StartOf(string part) => startOf[named[part]];

        void Join()
        {
            start = Root.transform.rotation; foreach (var b in bodies) startOf[b] = b.transform.rotation;
            Vector3 P(string n) => named.TryGetValue(n, out var b) ? b.position : Vector3.zero;
            var root = Quaternion.Inverse(Root.transform.rotation); Vector3 Local(Vector3 v) => (root * v).normalized;
            foreach (var (part, parent, _) in Segments)
            {
                if (parent == null || !named.TryGetValue(part, out var body) || !named.TryGetValue(parent, out var up)) continue;
                var c = body.GetComponent<Collider>(); var centre = c is CapsuleCollider cc ? body.transform.TransformPoint(cc.center) : c is SphereCollider sc ? body.transform.TransformPoint(sc.center) : body.position + Vector3.down * .2f;
                string next = part == "Rider_Torso" ? "Rider_Head" : part.Replace("UpperArm", "Forearm").Replace("Thigh", "Shin");
                var m = new Muscle { Part = part, Body = body, Up = up, Rel0 = Quaternion.Inverse(up.rotation) * body.rotation, Dir0 = Local((next != part && named.ContainsKey(next) ? P(next) : centre) - body.position) };
                m.Bends = part.Contains("Forearm") || part.Contains("Shin");
                Vector3 axis, second; float lo, hi, y, z;
                if (m.Bends)
                {
                    // A hinge across the two bones: turning about it by more bends the joint further.
                    var over = muscles.Find(o => o.Body == up).Dir0; m.Flex0 = Vector3.Angle(over, m.Dir0); m.Hinge = Vector3.Cross(over, m.Dir0);
                    if (m.Flex0 < 4f) m.Hinge = part.Contains("Shin") ? Vector3.right : Vector3.left; // straight: shins fold back, forearms forward
                    m.Hinge.Normalize(); axis = m.Hinge; second = Vector3.Cross(axis, m.Dir0).normalized; lo = 2f - m.Flex0; hi = 135f - m.Flex0; y = z = part.Contains("Shin") ? 6f : 14f;
                }
                else if (part.Contains("Thigh"))
                {
                    // The hip, from a little behind straight to the knee near the chest, and a little out and around.
                    axis = Vector3.left; second = Vector3.up; float ahead = Mathf.Atan2(m.Dir0.z, -m.Dir0.y) * Mathf.Rad2Deg; lo = -12f - ahead; hi = 125f - ahead; y = 28f; z = 38f;
                }
                else if (part.Contains("UpperArm")) { axis = m.Dir0; second = Mathf.Abs(axis.x) < .8f ? Vector3.right : Vector3.up; lo = -45f; hi = 45f; y = z = 95f; }
                else if (part == "Rider_Head") { axis = Vector3.right; second = Vector3.up; lo = -25f; hi = 45f; y = 45f; z = 28f; }
                else { axis = Vector3.right; second = Vector3.up; lo = -14f; hi = 50f; y = 24f; z = 22f; }
                Vector3.OrthoNormalize(ref axis, ref second); var world = Root.transform.rotation; var inBody = Quaternion.Inverse(body.rotation) * world;
                var j = body.gameObject.AddComponent<ConfigurableJoint>(); m.J = j;
                j.anchor = Vector3.zero; j.axis = inBody * axis; j.secondaryAxis = inBody * second; j.autoConfigureConnectedAnchor = true; j.connectedBody = up;
                j.xMotion = j.yMotion = j.zMotion = ConfigurableJointMotion.Locked; j.angularXMotion = j.angularYMotion = j.angularZMotion = ConfigurableJointMotion.Limited;
                j.lowAngularXLimit = new SoftJointLimit { limit = lo }; j.highAngularXLimit = new SoftJointLimit { limit = hi }; j.angularYLimit = new SoftJointLimit { limit = y }; j.angularZLimit = new SoftJointLimit { limit = z };
                j.enablePreprocessing = false; j.projectionMode = JointProjectionMode.PositionAndRotation; j.projectionDistance = .02f; j.projectionAngle = 8f; j.rotationDriveMode = RotationDriveMode.Slerp;
                var x = j.axis.normalized; var fwd = Vector3.Cross(j.axis, j.secondaryAxis).normalized; m.ToJoint = Quaternion.LookRotation(fwd, Vector3.Cross(fwd, x).normalized);
                muscles.Add(m);
            }
            // The figure is built already leaning over the bars: the hips lean with about half of what the back does.
            var back = muscles.Find(m => m.Part == "Rider_Torso"); if (back != null) upright = Quaternion.Euler(Mathf.Atan2(back.Dir0.z, back.Dir0.y) * Mathf.Rad2Deg * .55f, 0f, 0f);
        }

        /// <summary>Each joint's turn for a pose, then how hard it pulls there. Reach is how much of the first grab for the road is in it.</summary>
        void Pull(Pose p, float reach, float strength, float damping)
        {
            aim["Rider_Pelvis"] = Quaternion.identity;
            foreach (var m in muscles)
            {
                bool left = m.Part.EndsWith("_L"), falling = m.Part.EndsWith(side > 0f ? "_R" : "_L"); string parent = null; foreach (var g in Segments) if (g.part == m.Part) parent = g.parent;
                var over = aim[parent]; Quaternion q;
                if (m.Bends)
                {
                    float flex = m.Part.Contains("Shin") ? (left ? p.KneeL : p.KneeR) : left ? p.ElbowL : p.ElbowR;
                    flex = Mathf.Lerp(flex, falling && m.Part.Contains("Forearm") ? 24f : m.Flex0, reach); q = over * Quaternion.AngleAxis(flex - m.Flex0, m.Hinge);
                }
                else
                {
                    var to = m.Part == "Rider_Torso" ? p.Torso : m.Part == "Rider_Head" ? p.Head : m.Part.Contains("Thigh") ? (left ? p.ThighL : p.ThighR) : left ? p.ArmL : p.ArmR; to = upright * to.normalized;
                    var first = falling && m.Part.Contains("UpperArm") ? upright * new Vector3(side * .85f, -.25f, .55f).normalized : m.Dir0;
                    q = Quaternion.FromToRotation(m.Dir0, Vector3.Slerp(to, first, reach));
                }
                aim[m.Part] = q;
                // From turns in the figure's space to this joint's own: C carries a part's start.
                var c = Quaternion.Inverse(start) * startOf[m.Body]; var cp = Quaternion.Inverse(start) * startOf[m.Up]; var rel = Quaternion.Inverse(cp) * Quaternion.Inverse(over) * q * c;
                m.J.targetRotation = Quaternion.Inverse(m.ToJoint) * Quaternion.Inverse(rel) * m.Rel0 * m.ToJoint;
                float k = m.Part.Contains("Thigh") || m.Part == "Rider_Torso" ? 1f : m.Part == "Rider_Head" ? 1.2f : .85f;
                m.J.slerpDrive = new JointDrive { positionSpring = strength * strength * k, positionDamper = damping, maximumForce = 1e6f, useAcceleration = true };
            }
        }
        Quaternion start; readonly Dictionary<Rigidbody, Quaternion> startOf = new Dictionary<Rigidbody, Quaternion>();

        void Muscles(float dt, float height)
        {
            since += dt; float speed = Pelvis.linearVelocity.magnitude, fastest = 0f;
            foreach (var b in bodies) { fastest = Mathf.Max(fastest, b.linearVelocity.magnitude); if (height > .45f) b.AddForce(Vector3.down * 3.5f, ForceMode.Acceleration); } // a little heavier in the air than life: it reads as weight
            foreach (var m in muscles) if (m.Bends) { float flex = Flex(m); lowFlex = Mathf.Min(lowFlex, flex); highFlex = Mathf.Max(highFlex, flex); }
            if (speed < 1.2f && since > .8f)
            {
                // Coming to rest: slack, but not loose. Then they lie still.
                foreach (var m in muscles) m.J.slerpDrive = new JointDrive { positionSpring = 0f, positionDamper = 1.8f, maximumForce = 1e6f, useAcceleration = true };
                still = fastest < .35f || outOfCar && since > 4f && speed < .8f ? still + dt : 0f; /* wedged against a car, one part or another never quite stops: enough is enough */ if (still > .5f) foreach (var b in bodies) b.Sleep(); return;
            }
            // The first blows tumble them; then cloth on asphalt takes over and it becomes a slide. On the road they don't bounce back up.
            float settle = hard ? Mathf.SmoothStep(.3f, 3.5f, (since - .7f) / .9f) : Mathf.SmoothStep(1.5f, 4.5f, since / .5f), most = hard && since < .9f ? (outOfCar ? 3.4f : 2.2f) : .7f;
            foreach (var b in bodies) { bool trunk = b == Pelvis || b.name == "Rider_Torso"; b.angularDamping = trunk ? settle : settle * .4f; var v = b.linearVelocity; if (trunk && v.y > most) { v.y = most; b.linearVelocity = v; } }
            still = 0f; float grab = hard ? .22f : .38f, reach = 1f - Mathf.SmoothStep(0f, 1f, (since - grab) / .25f);
            float drain = Mathf.Clamp01((since - (hard ? 1.1f : 1.8f)) / 1.6f), power = Mathf.Lerp(Mathf.Lerp(hard ? 7.5f : 4.5f, 11f, reach), 2.5f, drain); // strength as the joint's own swing rate, rad/s; past the first grab, too little to hold a leg up
            Pull(hard ? Tuck : Slide, reach, power, 1.6f * power + 2f);
        }

        float lowFlex = 999f, highFlex = -999f;
        float Flex(Muscle m)
        {
            // How far a knee or elbow is bent now, less than zero if it has gone past straight.
            var turn = Quaternion.Inverse(startOf[m.Up]) * start; var now = m.Up.rotation * turn; var up0 = muscles.Find(o => o.Body == m.Up).Dir0; var a = now * up0; var b = m.Body.rotation * Quaternion.Inverse(startOf[m.Body]) * start * m.Dir0;
            return Vector3.SignedAngle(a, b, now * m.Hinge);
        }

        /// <summary>For tests: how long since the fall, how fast each way, and how far knees and elbows have bent.</summary>
        public string Report() => System.FormattableString.Invariant($"{(hard ? "knocked off" : "slid down")} {since:F2}s ago, {(Asleep ? "at rest" : Pelvis.linearVelocity.magnitude.ToString("F1") + " m/s")}, spin {Pelvis.angularVelocity.magnitude:F1} rad/s, hips {(Pelvis.position.y - ground.position.y):F2} m up, knees and elbows bent {lowFlex:F0} to {highFlex:F0} deg");

        /// <summary>Only the physics, for a rider whose real body is drawn over it (Person.Follow).</summary>
        public void Unseen() { foreach (var r in Root.GetComponentsInChildren<Renderer>(true)) r.enabled = false; }
        public Transform Part(string n) => named.TryGetValue(n, out var b) && b != null ? b.transform : null;
    }
}
