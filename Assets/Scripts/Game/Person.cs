using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace SurviveI95.Game
{
    /// <summary>
    /// A person with a skeleton (7c.1, built by Tools/blender/build_people.py), posed by calculation every frame rather than by
    /// recorded animation: tell it where the hips, hands, feet and eyes should be and it works out the joints. So the same
    /// people fit every car seat, handlebar and sidewalk. Left is the person's left.
    /// </summary>
    public class Person : MonoBehaviour
    {
        /// <summary>Where a hand is and how it's held, in the space of the person's root: the wrist, the way the fingers point, the way the palm faces, and how closed it is.</summary>
        public struct Hand
        {
            public Vector3 Wrist, Fingers, Palm; public Grip Grip;
            public static Hand Lerp(Hand a, Hand b, float t) => new Hand { Wrist = Vector3.Lerp(a.Wrist, b.Wrist, t), Fingers = Vector3.Slerp(a.Fingers, b.Fingers, t), Palm = Vector3.Slerp(a.Palm, b.Palm, t), Grip = Grip.Lerp(a.Grip, b.Grip, t) };
        }

        /// <summary>How far each finger is curled (degrees at each joint, first joint first) and where the thumb is.</summary>
        public struct Grip
        {
            public float Index, Middle, Ring, Little, Thumb, Oppose;
            public Grip(float all, float thumb, float oppose) { Index = Middle = Ring = Little = all; Thumb = thumb; Oppose = oppose; }
            public Grip(float i, float m, float r, float l, float thumb, float oppose) { Index = i; Middle = m; Ring = r; Little = l; Thumb = thumb; Oppose = oppose; }
            public static Grip Lerp(Grip a, Grip b, float t) => new Grip(Mathf.Lerp(a.Index, b.Index, t), Mathf.Lerp(a.Middle, b.Middle, t), Mathf.Lerp(a.Ring, b.Ring, t), Mathf.Lerp(a.Little, b.Little, t), Mathf.Lerp(a.Thumb, b.Thumb, t), Mathf.Lerp(a.Oppose, b.Oppose, t));
            public static readonly Grip Relaxed = new Grip(16f, 20f, 24f, 28f, 8f, 10f), Flat = new Grip(4f, 2f, 4f), Rim = new Grip(64f, 68f, 70f, 71f, 34f, 46f), Loose = new Grip(46f, 51f, 55f, 58f, 22f, 32f),
                Fist = new Grip(84f, 66f, 40f), Finger = new Grip(82f, 1f, 83f, 84f, 64f, 40f), Point = new Grip(4f, 78f, 80f, 82f, 58f, 34f), ThumbUp = new Grip(84f, -6f, -8f), Peace = new Grip(2f, 2f, 82f, 84f, 62f, 40f), Loser = new Grip(1f, 82f, 84f, 85f, -4f, -10f), Purse = new Grip(56f, 58f, 61f, 66f, 42f, 0f), Pinch = new Grip(36f, 44f, 52f, 58f, 22f, 40f), Cup = new Grip(40f, 42f, 44f, 46f, 12f, 42f), Phone = new Grip(3f, 4f, 6f, 9f, 20f, 46f);
        }

        class Joint { public Transform T; public Vector3 At; public Quaternion Rest, Local; public Vector3 LocalAt; }
        readonly Dictionary<string, Joint> joints = new Dictionary<string, Joint>();
        readonly List<(SkinnedMeshRenderer r, int shape, string name)> shapes = new List<(SkinnedMeshRenderer, int, string)>();
        readonly Dictionary<string, float> face = new Dictionary<string, float>();
        readonly List<Renderer> headOnly = new List<Renderer>(); SkinnedMeshRenderer skin; Material headSkin; int headSlot = -1; static Material nothing;
        static readonly string[] FingerNames = { "index", "middle", "ring", "pinky" };
        static readonly string[] Sides = { "l", "r" };
        readonly Vector3[] restFingers = new Vector3[2], restPalm = new Vector3[2];
        public string Id { get; private set; }
        /// <summary>How at ease they are in their own skin (0-1): chin up, chest open, lids easy, half a smile. The creator's direction for these women: owning who they are, at any age.</summary>
        public float Poise => Id == "newdriver" ? 1f : Id == "newdriver2" ? .8f : Id == "roxy" ? .9f : Id == "carla" ? .85f : Id == "tee" ? .8f : Id == "nico" ? .4f : 0f;
        /// <summary>What they wear, for people whose clothes come in sets (null for the others).</summary>
        public Outfit Clothes { get; private set; }
        /// <summary>Hip joint to eyes when standing straight, and the arm's whole length to the wrist (m).</summary>
        public float EyeOverHips { get; private set; }
        public float ArmLength { get; private set; }
        public float LegLength { get; private set; }
        public float PalmLength { get; private set; }

        public static Person Make(string id, Transform parent)
        {
            var prefab = Resources.Load<GameObject>("People/" + id); if (prefab == null) return null;
            var root = new GameObject("Person_" + id); root.transform.SetParent(parent, false);
            var g = Instantiate(prefab, root.transform); g.transform.localPosition = Vector3.zero; g.transform.localRotation = Quaternion.identity; SurfaceKit.DressPerson(g.transform);
            var p = root.AddComponent<Person>(); p.Id = id; p.Bind(); p.Clothes = Outfit.On(p); return p;
        }

        void Bind()
        {
            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (!joints.ContainsKey(t.name)) joints[t.name] = new Joint { T = t, At = transform.InverseTransformPoint(t.position), Rest = Quaternion.Inverse(transform.rotation) * t.rotation, Local = t.localRotation, LocalAt = t.localPosition };
            for (int s = 0; s < 2; s++)
            {
                // The hand as it hangs: fingers along f, the back of the thumb's side along t, the palm facing n.
                string q = Sides[s]; Vector3 w = At("hand_" + q), f = (At("middle_01_" + q) - w).normalized, t = At("index_01_" + q) - At("pinky_01_" + q); t = (t - f * Vector3.Dot(t, f)).normalized;
                restFingers[s] = f; restPalm[s] = s == 0 ? Vector3.Cross(t, f) : Vector3.Cross(f, t);
            }
            var eye = (At("eye_l") + At("eye_r")) / 2f; EyeOverHips = eye.y - At("thigh_l").y; PalmLength = (At("middle_01_l") - At("hand_l")).magnitude;
            ArmLength = (At("lowerarm_l") - At("upperarm_l")).magnitude + (At("hand_l") - At("lowerarm_l")).magnitude; LegLength = (At("calf_l") - At("thigh_l")).magnitude + (At("foot_l") - At("calf_l")).magnitude;
            foreach (var r in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                r.updateWhenOffscreen = true; r.quality = SkinQuality.Bone4;
                for (int i = 0; i < r.sharedMesh.blendShapeCount; i++) shapes.Add((r, i, r.sharedMesh.GetBlendShapeName(i)));
                int slot = System.Array.FindIndex(r.sharedMaterials, m => m != null && m.name.StartsWith("Skin_Head"));
                if (slot >= 0) { skin = r; headSlot = slot; headSkin = r.sharedMaterials[slot]; if (r.sharedMaterials.Length == 1) headOnly.Add(r); }
                else if (new[] { "Hair", "Brows", "Cap", "Eye", "Teeth", "Lashes", "Whiskers", "Glasses", "Metal", "Helmet", "Visor" }.Any(n => r.sharedMaterials.Any(m => m != null && m.name.StartsWith(n))) || r.name == "Body_Head" || r.name.StartsWith("Head_")) headOnly.Add(r);
            }
        }

        Vector3 At(string n) => joints.TryGetValue(n, out var j) ? j.At : Vector3.zero;
        public Transform Bone(string n) => joints.TryGetValue(n, out var j) ? j.T : null;
        public IEnumerable<Renderer> Skins => GetComponentsInChildren<Renderer>(true);

        /// <summary>From behind these eyes the head itself is out of the picture; the body, arms and hands stay.</summary>
        public void HideHead(bool hide)
        {
            foreach (var r in headOnly) r.enabled = !hide;
            if (skin == null || skin.sharedMaterials.Length < 2) return;
            if (nothing == null) { nothing = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = "Nothing" }; nothing.SetOverrideTag("RenderType", "Transparent"); nothing.SetFloat("_Surface", 1f); nothing.SetFloat("_ZWrite", 0f); nothing.SetFloat("_SrcBlend", 0f); nothing.SetFloat("_DstBlend", 1f); nothing.SetColor("_BaseColor", Color.clear); nothing.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); nothing.renderQueue = 3000; nothing.SetShaderPassEnabled("DepthOnly", false); nothing.SetShaderPassEnabled("DepthNormals", false); nothing.SetShaderPassEnabled("ShadowCaster", false); }
            var m = skin.sharedMaterials; var want = hide ? nothing : headSkin; if (m[headSlot] != want) { m[headSlot] = want; skin.sharedMaterials = m; }
        }

        // ---------------------------------------------------------------- posing, in this order each frame: Torso, Legs, Arms, Look, Face

        /// <summary>Turns a bone so that what lay along (dir, up) as built now lies along (toDir, toUp). All in the root's space.</summary>
        void Aim(Joint j, Vector3 dir, Vector3 up, Vector3 toDir, Vector3 toUp) => j.T.rotation = transform.rotation * Quaternion.LookRotation(toDir, toUp) * Quaternion.Inverse(Quaternion.LookRotation(dir, up)) * j.Rest;
        void Turn(string n, Quaternion q) { if (joints.TryGetValue(n, out var j)) j.T.rotation = transform.rotation * q * j.Rest; }
        Vector3 Now(string n) => transform.InverseTransformPoint(joints[n].T.position);

        /// <summary>
        /// Hips, back and neck: pelvis and chest turned as given (root space), the bones between sharing the difference. Then the
        /// whole body moves so its hips are at this point, or with byEyes its eyes.
        /// </summary>
        public void Torso(Vector3 at, bool byEyes, Quaternion pelvis, Quaternion chest, Quaternion head)
        {
            foreach (var j in joints.Values) if (j.T != transform) j.T.localRotation = j.Local;
            Turn("pelvis", pelvis); Turn("spine_01", Quaternion.Slerp(pelvis, chest, .35f)); Turn("spine_02", Quaternion.Slerp(pelvis, chest, .75f)); Turn("spine_03", chest);
            Turn("neck_01", Quaternion.Slerp(chest, head, .5f)); Turn("head", head);
            var hips = joints["pelvis"]; hips.T.localPosition = hips.LocalAt; var from = byEyes ? (Now("eye_l") + Now("eye_r")) / 2f : (Now("thigh_l") + Now("thigh_r")) / 2f;
            hips.T.position += transform.TransformVector(at - from);
        }

        public Vector3 Hips => (Now("thigh_l") + Now("thigh_r")) / 2f;
        public Vector3 Eyes => (Now("eye_l") + Now("eye_r")) / 2f;
        public Vector3 Shoulder(int side) => Now("upperarm_" + Sides[side]);
        public Vector3 Mouth => Eyes + joints["head"].T.rotation * Quaternion.Inverse(transform.rotation * joints["head"].Rest) * new Vector3(0f, -.068f, .012f);

        /// <summary>Two bones reaching from their root to a point, the middle joint bending toward pole.</summary>
        static Vector3 Bend(Vector3 a, ref Vector3 b, float l1, float l2, Vector3 pole)
        {
            var d = b - a; float dist = Mathf.Clamp(d.magnitude, Mathf.Abs(l1 - l2) + .01f, (l1 + l2) * .998f); var n = d.normalized; b = a + n * dist;
            float along = (l1 * l1 - l2 * l2 + dist * dist) / (2f * dist), up = Mathf.Sqrt(Mathf.Max(0f, l1 * l1 - along * along));
            pole -= n * Vector3.Dot(pole, n); if (pole.sqrMagnitude < 1e-6f) pole = Vector3.down; return a + n * along + pole.normalized * up;
        }

        /// <summary>How much of an arm's length a wrist there would take, from where the shoulder is now: 1 is a straight arm.</summary>
        public float ReachOf(int side, Vector3 wrist) => (wrist - Now("upperarm_" + Sides[side])).magnitude / ArmLength;
        /// <summary>The tip of a finger ("index", "thumb"...) as the hand is now, in the root's space.</summary>
        public Vector3 Tip(int side, string finger) { string q = Sides[side]; var b = Now(finger + "_03_" + q); return b + (b - Now(finger + "_02_" + q)).normalized * (finger == "thumb" ? .026f : .022f); }
        /// <summary>From a wrist toward its middle knuckle, in the world.</summary>
        public Vector3 HandWay(int side) => (joints["middle_01_" + Sides[side]].T.position - joints["hand_" + Sides[side]].T.position).normalized;
        /// <summary>The angle inside the elbow: 180 is a straight arm.</summary>
        public float Elbow(int side) { string q = Sides[side]; var e = Now("lowerarm_" + q); return Vector3.Angle(Now("upperarm_" + q) - e, Now("hand_" + q) - e); }

        /// <summary>An arm to a hand. side 0 is the left; elbow is the way the elbow points.</summary>
        public void Arm(int side, Hand h, Vector3 elbow)
        {
            string q = Sides[side]; Joint cl = joints["clavicle_" + q], up = joints["upperarm_" + q], lo = joints["lowerarm_" + q], ha = joints["hand_" + q];
            // The shoulder goes with a long reach.
            var sh = Now("upperarm_" + q); var reach = h.Wrist - sh; float far = Mathf.Clamp01((reach.magnitude / ArmLength - .8f) / .35f);
            if (far > 0f) { var c = Now("clavicle_" + q); var swing = Quaternion.FromToRotation(sh - c, Vector3.Lerp(sh - c, reach.normalized * (sh - c).magnitude, .32f * far)); cl.T.rotation = transform.rotation * swing * Quaternion.Inverse(transform.rotation) * cl.T.rotation; sh = Now("upperarm_" + q); }
            float l1 = (lo.At - up.At).magnitude, l2 = (ha.At - lo.At).magnitude; var wrist = h.Wrist; var el = Bend(sh, ref wrist, l1, l2, elbow);
            var back = Vector3.back; // built standing, the elbows point behind
            var d1 = (el - sh).normalized; var d2 = (wrist - el).normalized; var poleNow = el - (sh + wrist) / 2f; if (poleNow.sqrMagnitude < 1e-6f) poleNow = elbow;
            Aim(up, (lo.At - up.At).normalized, back, d1, poleNow);
            // The forearm turns with the hand, as the two bones in it do, so the wrist doesn't wring.
            var f = h.Fingers.normalized; var n = (h.Palm - f * Vector3.Dot(h.Palm, f)).normalized; var d2r = (ha.At - lo.At).normalized;
            var follow = Quaternion.LookRotation(d2, poleNow) * Quaternion.Inverse(Quaternion.LookRotation(d2r, back)); var nf = follow * restPalm[side];
            nf -= d2 * Vector3.Dot(nf, d2); var nw = n - d2 * Vector3.Dot(n, d2); float twist = nw.sqrMagnitude < .02f ? 0f : Vector3.SignedAngle(nf, nw, d2);
            // Hands turn in about 90 degrees and out about 80 from there; past that it would go the other way around.
            twist = Mathf.Clamp(twist, -150f, 150f); lo.T.rotation = transform.rotation * Quaternion.AngleAxis(twist * .62f, d2) * follow * lo.Rest;
            ha.T.rotation = transform.rotation * Quaternion.LookRotation(f, n) * Quaternion.Inverse(Quaternion.LookRotation(restFingers[side], restPalm[side])) * ha.Rest;
            // Fingers.
            var curl = transform.TransformDirection(Vector3.Cross(f, n)); var g = h.Grip; float[] c4 = { g.Index, g.Middle, g.Ring, g.Little };
            for (int i = 0; i < 4; i++) // a closing hand brings its fingers together
                if (joints.TryGetValue($"{FingerNames[i]}_01_{q}", out var b1) && joints.TryGetValue($"{FingerNames[i]}_02_{q}", out var b2))
                {
                    var nn = transform.TransformDirection(n); var fan = Vector3.ProjectOnPlane(b2.T.position - b1.T.position, nn); b1.T.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(fan, transform.TransformDirection(f), nn) * Mathf.Clamp01(c4[i] / 50f) * .85f, nn) * b1.T.rotation;
                }
            for (int i = 0; i < 4; i++)
                for (int k = 1; k <= 3; k++)
                    if (joints.TryGetValue($"{FingerNames[i]}_0{k}_{q}", out var b)) b.T.rotation = Quaternion.AngleAxis(c4[i] * (k == 1 ? .80f : k == 2 ? 1.16f : .42f) /* the last joint bends about half as far as the middle one, so a closed fist ends on the palm */, curl) * b.T.rotation;
            var across = transform.TransformDirection(side == 0 ? Vector3.Cross(f, n) : Vector3.Cross(n, f)) * -1f; // toward the thumb's side
            if (joints.TryGetValue("thumb_01_" + q, out var th)) th.T.rotation = Quaternion.AngleAxis(g.Oppose, Vector3.Cross(across, transform.TransformDirection(n))) * th.T.rotation;
            // In a fist the thumb folds down over the fingers instead of sticking out.
            float fold = Mathf.InverseLerp(44f, 62f, g.Thumb);
            bool out_ = g.Thumb < 0f, meet = g.Thumb > 41f && g.Thumb < 44f; if (out_ || meet) fold = 1f; // straight out to its side (a thumbs-up), or to meet the fingertips
            if (fold > 0f && joints.TryGetValue("thumb_01_" + q, out var t1) && joints.TryGetValue("thumb_02_" + q, out var t2) && joints.TryGetValue("thumb_03_" + q, out var t3))
            {
                Vector3 F = transform.TransformDirection(f), N = transform.TransformDirection(n), X = -across; // along the fingers, out of the palm, toward the thumb's side
                void Lay(Joint a, Joint b, Vector3 way) => a.T.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(b.T.position - a.T.position, way), fold) * a.T.rotation;
                if (out_) { Lay(t1, t2, X * .96f + F * .22f + N * .10f); Lay(t2, t3, X * 1f - F * .06f); }
                else if (meet) { Lay(t1, t2, F * .66f + N * .74f + X * .12f); Lay(t2, t3, F * .90f + N * .42f - X * .10f); }
                else {
                Lay(t1, t2, F * .58f + N * .76f + X * .22f); Lay(t2, t3, F * .22f + N * .12f - X * .95f);
                t3.T.rotation = Quaternion.AngleAxis(16f * fold * (side == 0 ? -1f : 1f), N) * t3.T.rotation; }
            }
            else for (int k = 2; k <= 3; k++) if (joints.TryGetValue($"thumb_0{k}_{q}", out var tb)) tb.T.rotation = Quaternion.AngleAxis(g.Thumb, curl) * tb.T.rotation;
        }

        /// <summary>A leg to an ankle: the knee points at pole, the toes along toes with the sole's back up.</summary>
        public void Leg(int side, Vector3 ankle, Vector3 knee, Vector3 toes, Vector3 top)
        {
            string q = Sides[side]; Joint th = joints["thigh_" + q], ca = joints["calf_" + q], fo = joints["foot_" + q]; var hip = Now("thigh_" + q);
            float l1 = (ca.At - th.At).magnitude, l2 = (fo.At - ca.At).magnitude; var kn = Bend(hip, ref ankle, l1, l2, knee); var pole = kn - (hip + ankle) / 2f; if (pole.sqrMagnitude < 1e-5f) pole = knee;
            Aim(th, (ca.At - th.At).normalized, Vector3.forward, (kn - hip).normalized, pole); Aim(ca, (fo.At - ca.At).normalized, Vector3.forward, (ankle - kn).normalized, pole);
            Aim(fo, Vector3.forward, Vector3.up, toes, top);
        }

        // ---------------------------------------------------------------- thrown: the bones go where a physics body's parts go
        static readonly (string bone, string part, string other, float share)[] Carried =
        {
            ("pelvis", "Rider_Pelvis", null, 0f), ("spine_01", "Rider_Pelvis", "Rider_Torso", .35f), ("spine_02", "Rider_Pelvis", "Rider_Torso", .75f), ("spine_03", "Rider_Torso", null, 0f), ("neck_01", "Rider_Torso", "Rider_Head", .5f), ("head", "Rider_Head", null, 0f),
            ("upperarm_l", "Rider_UpperArm_L", null, 0f), ("lowerarm_l", "Rider_Forearm_L", null, 0f), ("upperarm_r", "Rider_UpperArm_R", null, 0f), ("lowerarm_r", "Rider_Forearm_R", null, 0f),
            ("thigh_l", "Rider_Thigh_L", null, 0f), ("calf_l", "Rider_Shin_L", null, 0f), ("thigh_r", "Rider_Thigh_R", null, 0f), ("calf_r", "Rider_Shin_R", null, 0f),
        };
        readonly Dictionary<string, Quaternion> carriedFrom = new Dictionary<string, Quaternion>(), partFrom = new Dictionary<string, Quaternion>(); Vector3 hipsFrom;
        public void StartFollowing(RiderDoll d)
        {
            carriedFrom.Clear(); partFrom.Clear();
            // Against the figure as it was built, so a part that has already turned since the throw is not forgotten.
            var root = d.Root.transform.rotation; foreach (var c in Carried) { var j = joints[c.bone]; carriedFrom[c.bone] = Quaternion.Inverse(root) * j.T.rotation; if (d.Part(c.part) != null) partFrom[c.part] = Quaternion.Inverse(root) * d.StartOf(c.part); if (c.other != null && d.Part(c.other) != null) partFrom[c.other] = Quaternion.Inverse(root) * d.StartOf(c.other); }
            hipsFrom = Vector3.zero;
        }
        public void Follow(RiderDoll d)
        {
            Quaternion Now(string part) => d.Part(part).rotation * Quaternion.Inverse(partFrom[part]);
            foreach (var c in Carried) { if (d.Part(c.part) == null) continue; var q = Now(c.part); if (c.other != null) q = Quaternion.Slerp(q, Now(c.other), c.share); joints[c.bone].T.rotation = q * carriedFrom[c.bone]; }
            var mid = (joints["thigh_l"].T.position + joints["thigh_r"].T.position) / 2f; joints["pelvis"].T.position += d.Pelvis.transform.position - mid + hipsFrom;
        }

        /// <summary>The ankle's height over the sole as built (m).</summary>
        public float AnkleHeight => At("foot_l").y;

        /// <summary>Points the eyes at a direction (root space), as far as eyes go.</summary>
        public void LookAt(Vector3 dir)
        {
            var headNow = Quaternion.Inverse(transform.rotation) * joints["head"].T.rotation * Quaternion.Inverse(joints["head"].Rest); var local = Quaternion.Inverse(headNow) * dir.normalized;
            float yaw = Mathf.Clamp(Mathf.Atan2(local.x, Mathf.Max(.05f, local.z)) * Mathf.Rad2Deg, -32f, 32f), pitch = Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(local.y, -1f, 1f)) * Mathf.Rad2Deg, -20f, 24f); lookDown = Mathf.Max(0f, pitch) / 24f; // the lids follow the eyes down
            foreach (var q in Sides) Turn("eye_" + q, headNow * Quaternion.Euler(pitch, yaw, 0f));
        }

        // ---------------------------------------------------------------- the face
        float lookDown, blinkAt = 2f, blink, mood, talk;
        /// <summary>Lids held shut this far (0-1), a smile (or below zero a scowl), and whether they're talking.</summary>
        public float Lids, Mood; public bool Talking;
        public void Face(string shape, float v)
        {
            if (face.TryGetValue(shape, out float was) && Mathf.Abs(was - v) < .004f) return; face[shape] = v;
            foreach (var (r, i, n) in shapes) if (n == shape) r.SetBlendShapeWeight(i, v * (r.sharedMesh.GetBlendShapeFrameWeight(i, 0)));
        }
        public void Expression(float t, float dt)
        {
            if (t > blinkAt) { blink = 1f; blinkAt = t + Random.Range(1.6f, 5.5f) * (Random.value < .12f ? .08f : 1f); }
            blink = Mathf.MoveTowards(blink, 0f, dt / .16f); float lid = Mathf.Max(Lids, lookDown * .42f, Mathf.Sin(Mathf.Clamp01(blink) * Mathf.PI)); Face("blink_l", lid); Face("blink_r", lid);
            mood = Mathf.MoveTowards(mood, Mood, dt * 2.5f); Face("smile", Mathf.Max(0f, mood)); Face("frown", Mathf.Max(0f, -mood));
            float mouth = Talking ? Mathf.Clamp01(.28f + .55f * Mathf.PerlinNoise(t * 8.3f, 3f) * (Mathf.Sin(t * 21f) * .5f + .6f)) : 0f; talk = Mathf.Lerp(talk, mouth, 1f - Mathf.Exp(-dt * 24f));
            Face("open", talk * .6f); Face("pucker", Talking ? Mathf.Clamp01(Mathf.PerlinNoise(t * 4.1f, 9f) * 1.6f - .8f) : 0f); Face("brows", Talking ? Mathf.PerlinNoise(t * 1.7f, 5f) * .7f : 0f);
        }

        // ---------------------------------------------------------------- hands and what's in them
        /// <summary>A hand taking hold of something at a point: depth is how far the palm stays off it, along how far down the hand it sits (1 is the knuckles).</summary>
        public Hand Reach(Vector3 grab, Vector3 fingers, Vector3 palm, Grip g, float depth = .021f, float along = .88f)
        {
            fingers = fingers.normalized; palm = (palm - fingers * Vector3.Dot(palm, fingers)).normalized;
            return new Hand { Fingers = fingers, Palm = palm, Grip = g, Wrist = grab - fingers * PalmLength * along - palm * depth };
        }

        /// <summary>A soft light that falls on this person only: daylight off the road and the windshield, which the game's ambient light leaves out of a cabin.</summary>
        public Light Glow { get; private set; }
        public void OwnLight(bool on)
        {
            foreach (var r in Skins) r.renderingLayerMask |= 1u << 6;
            if (Glow != null) return;
            Glow = new GameObject("Glow").AddComponent<Light>(); Glow.transform.SetParent(transform, false); Glow.type = LightType.Point; Glow.range = 2.2f; Glow.color = new Color(1f, .97f, .92f); Glow.shadows = LightShadows.None;
            Glow.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalLightData>().renderingLayers = 1u << 6;
        }

        static Material Plain(Color c, float smooth, Color glow) { var m = new Material(Shader.Find("Universal Render Pipeline/Lit")); m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); if (glow != Color.black) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", glow); } return m; }
        static void Piece(Transform on, PrimitiveType kind, Vector3 at, Vector3 size, Quaternion turn, Material m) { var g = GameObject.CreatePrimitive(kind); Destroy(g.GetComponent<Collider>()); g.transform.SetParent(on, false); g.transform.localPosition = at; g.transform.localScale = size; g.transform.localRotation = turn; g.GetComponent<MeshRenderer>().sharedMaterial = m; }
        public static GameObject Thing(string what, Transform on)
        {
            var g = new GameObject(what); g.transform.SetParent(on, false);
            if (what == "phone") { Piece(g.transform, PrimitiveType.Cube, Vector3.zero, new Vector3(.072f, .150f, .0085f), Quaternion.identity, Plain(new Color(.02f, .02f, .025f), .8f, Color.black)); Piece(g.transform, PrimitiveType.Cube, new Vector3(0f, 0f, -.0085f), new Vector3(.066f, .143f, .0005f), Quaternion.identity, Plain(new Color(.1f, .12f, .15f), .9f, new Color(.55f, .75f, 1f) * .9f)); }
            else if (what == "cup") { Piece(g.transform, PrimitiveType.Cylinder, Vector3.zero, new Vector3(.074f, .055f, .074f), Quaternion.identity, Plain(new Color(.92f, .9f, .85f), .3f, Color.black)); Piece(g.transform, PrimitiveType.Cylinder, new Vector3(0f, .057f, 0f), new Vector3(.08f, .005f, .08f), Quaternion.identity, Plain(new Color(.12f, .1f, .1f), .5f, Color.black)); Piece(g.transform, PrimitiveType.Cylinder, Vector3.zero, new Vector3(.077f, .026f, .077f), Quaternion.identity, Plain(new Color(.45f, .3f, .18f), .1f, Color.black)); }
            else { Piece(g.transform, PrimitiveType.Cylinder, Vector3.zero, new Vector3(.0078f, .040f, .0078f), Quaternion.identity, Plain(new Color(.95f, .94f, .9f), .1f, Color.black)); Piece(g.transform, PrimitiveType.Cylinder, new Vector3(0f, .041f, 0f), new Vector3(.0076f, .002f, .0076f), Quaternion.identity, Plain(new Color(.3f, .08f, .02f), .1f, new Color(3f, .7f, .1f))); }
            return g;
        }

        /// <summary>For tests: where the parts are, in the root's space.</summary>
        public string Describe() => System.FormattableString.Invariant($"{Id}: eyes over hips {EyeOverHips:F2}, arm {ArmLength:F2}, leg {LegLength:F2}, palm {PalmLength:F3}, shapes {shapes.Count}, joints {joints.Count}; eyes {Eyes:F2} hips {Hips:F2} wrists {Now("hand_l"):F2} {Now("hand_r"):F2} ankles {Now("foot_l"):F2} {Now("foot_r"):F2}");
        public Vector3 WristNow(int side) => Now("hand_" + Sides[side]);
    }
}
