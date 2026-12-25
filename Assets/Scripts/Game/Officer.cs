using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace SurviveI95.Game
{
    /// <summary>
    /// The trooper on foot (8.4): one of the game's posed people in the patrol's tan, with a campaign hat, a duty belt, a badge
    /// and a notepad put on here. He walks with real steps, leans down to your window, and talks when he has something to say.
    /// </summary>
    public class Officer : MonoBehaviour
    {
        Person person; Transform pad; float phase, walk, lean, headYaw, headPitch, talk, talkUntil; string said = ""; Vector3 was; bool placed;
        static Material felt, leather, gold, paper;

        public static Officer Make()
        {
            var o = new GameObject("Officer").AddComponent<Officer>(); o.person = Person.Make("trooper", o.transform);
            if (o.person != null) o.Dress(); return o;
        }

        /// <summary>He starts from here: no steps for the way he didn't walk.</summary>
        public void Appear() { placed = false; phase = walk = lean = talk = 0f; }

        /// <summary>Once a frame, after he's been moved. look is what he's looking at, in the world; words is what he's saying, or said last.</summary>
        public void Step(bool atWindow, Vector3 look, string words, float mood)
        {
            float dt = Time.deltaTime, t = Time.time; if (person == null || dt <= 0f) return;
            float moved = placed ? Vector3.ProjectOnPlane(transform.position - was, Vector3.up).magnitude : 0f; was = transform.position; placed = true; float speed = moved / dt;
            walk = Mathf.MoveTowards(walk, speed > .25f ? 1f : 0f, dt / .25f); float stride = Mathf.Lerp(1.15f, 1.9f, Mathf.InverseLerp(.8f, 3.5f, speed)); phase = Mathf.Repeat(phase + moved / stride, 1f);
            if (words != said) { said = words; talkUntil = t + Mathf.Clamp((words ?? "").Length * .055f, 0f, 7f); }
            bool talking = t < talkUntil && walk < .5f; talk = Mathf.MoveTowards(talk, talking ? 1f : 0f, dt / .3f);
            lean = Mathf.MoveTowards(lean, atWindow && walk < .3f ? 1f : 0f, dt / .7f); float down = Mathf.SmoothStep(0f, 1f, lean), w = Mathf.SmoothStep(0f, 1f, walk), sway = Mathf.Sin(t * .5f) * (1f - w);

            // The body: a small rise over each planted foot, and from the hips down to the window when he's there.
            float turn = Mathf.Sin(phase * 2f * Mathf.PI), bob = Mathf.Cos(phase * 4f * Mathf.PI);
            var hips = new Vector3(.02f * sway, person.LegLength + person.AnkleHeight - .02f - w * (.035f - .014f * bob) - .075f * down, -.27f * down);
            var chest = Quaternion.Euler(3f + 52f * down + Mathf.Sin(t * 1.4f) * .5f, w * turn * 5f, -1.5f * sway);
            var aim = transform.InverseTransformPoint(look) - person.Eyes; float wantYaw = Mathf.Clamp(Mathf.Atan2(aim.x, aim.z) * Mathf.Rad2Deg, -60f, 60f), wantPitch = Mathf.Clamp(-Mathf.Atan2(aim.y, new Vector2(aim.x, aim.z).magnitude) * Mathf.Rad2Deg, -20f, 42f);
            float ease = 1f - Mathf.Exp(-dt * 5f); headYaw = Mathf.Lerp(headYaw, wantYaw * (1f - w), ease); headPitch = Mathf.Lerp(headPitch, Mathf.Lerp(wantPitch, 3f, w), ease);
            person.Torso(hips, false, Quaternion.Euler(33f * down, -w * turn * 5f, 1.8f * sway), chest, Quaternion.Euler(headPitch * .85f, headYaw * .85f + talk * Mathf.Sin(t * 2.6f) * 3f, 0f));

            float reach = stride * .29f;
            for (int i = 0; i < 2; i++)
            {
                // A foot is on the ground a bit more than half the time, going straight back under him, then swings through.
                float side = i == 0 ? -1f : 1f, u = Mathf.Repeat(phase + .5f * i, 1f), z, up = 0f, tip;
                if (u < .58f) { float k = u / .58f; z = Mathf.Lerp(reach, -reach, k); tip = k < .15f ? Mathf.Lerp(18f, 0f, k / .15f) : k > .7f ? Mathf.Lerp(0f, -32f, (k - .7f) / .3f) : 0f; up = tip < 0f ? -tip / 32f * .07f : 0f; }
                else { float k = (u - .58f) / .42f; z = Mathf.Lerp(-reach, reach, Mathf.SmoothStep(0f, 1f, k)); tip = Mathf.Lerp(-32f, 18f, k); up = .07f * (1f - k) + .06f * Mathf.Sin(k * Mathf.PI); }
                var foot = new Vector3(Mathf.Lerp(.13f, .085f, w) * side, person.AnkleHeight + up * w, Mathf.Lerp(i == 0 ? .05f : -.04f, z, w)); float r = tip * w * Mathf.Deg2Rad;
                person.Leg(i, foot, new Vector3(.1f * side, 0f, 1f), new Vector3(.16f * side * Mathf.Cos(r), Mathf.Sin(r), Mathf.Cos(r)), new Vector3(0f, Mathf.Cos(r), -Mathf.Sin(r)));
            }
            person.LookAt(Quaternion.Euler(headPitch, headYaw, 0f) * Vector3.forward);
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f, swing = (i == 0 ? -1f : 1f) * Mathf.Cos(phase * 2f * Mathf.PI) * .20f; var from = person.Shoulder(i);
                var stroll = person.Reach(from + new Vector3(.07f * side, -person.ArmLength * .95f, .05f + swing), new Vector3(0f, -1f, .25f + swing), new Vector3(-side, 0f, .1f), Person.Grip.Relaxed);
                // At rest: the pad in the left hand in front of him, the right writing on it, or open while he talks.
                var hold = i == 0 ? person.Reach(from + new Vector3(.13f, -.36f - .06f * down, .27f - .10f * down), new Vector3(.55f, .15f, .8f), new Vector3(.1f, 1f, -.3f), Person.Grip.Loose)
                    : Person.Hand.Lerp(person.Reach(from + new Vector3(-.20f + .012f * Mathf.Sin(t * 5f), -.31f - .06f * down, .29f - .10f * down), new Vector3(-.7f, -.25f, .6f), new Vector3(-.4f, -.8f, 0f), Person.Grip.Loose),
                        person.Reach(from + new Vector3(.03f, -.33f + .03f * Mathf.Sin(t * 3f), .33f), new Vector3(-.15f, .2f, 1f), new Vector3(-.7f, .6f, 0f), Person.Grip.Relaxed), Mathf.SmoothStep(0f, 1f, talk));
                person.Arm(i, Person.Hand.Lerp(hold, stroll, i == 0 ? w * .35f : w), new Vector3(.5f * side, -1f, -.6f));
            }
            var way = transform.InverseTransformDirection(person.HandWay(0)); pad.localPosition = person.WristNow(0) + way * .10f + Vector3.up * .035f; pad.localRotation = Quaternion.LookRotation(way, Vector3.up) * Quaternion.Euler(-12f, 0f, 0f);
            person.Talking = talking; person.Mood = Mathf.Clamp((mood - .5f) * 1.6f, -.8f, .6f); person.Expression(t, dt);
        }

        // ---------------------------------------------------------------- the uniform's hard parts, fitted to him as he was built

        void Dress()
        {
            Material Lit(Color c, float smooth, float metal = 0f) { var m = new Material(Shader.Find("Universal Render Pipeline/Lit")); m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal); return m; }
            if (felt == null) { felt = Lit(new Color(.13f, .095f, .06f), .12f); leather = Lit(new Color(.02f, .02f, .022f), .5f); gold = Lit(new Color(.85f, .65f, .2f), .7f, .85f); paper = Lit(new Color(.86f, .84f, .76f), .1f); }
            var body = new List<Vector3>(); var baked = new Mesh();
            foreach (var r in person.GetComponentsInChildren<SkinnedMeshRenderer>(true)) { r.BakeMesh(baked, true); var to = person.transform.worldToLocalMatrix * r.transform.localToWorldMatrix; foreach (var v in baked.vertices) body.Add(to.MultiplyPoint3x4(v)); }
            Destroy(baked);
            var eyes = person.Eyes;
            // The hat sits level, just above the brows, around the head as it is there.
            float brow = eyes.y + .052f; var head = body.Where(v => Mathf.Abs(v.y - brow) < .012f && Mathf.Abs(v.x) < .14f).ToList(); float x0 = head.Min(v => v.x), x1 = head.Max(v => v.x), z0 = head.Min(v => v.z), z1 = head.Max(v => v.z);
            Hang(Hat((x1 - x0) / 2f + .004f, (z1 - z0) / 2f + .004f), "head", new Vector3((x0 + x1) / 2f, brow, (z0 + z1) / 2f), felt, leather);
            // The belt goes around where the shirt ends.
            float waist = person.Hips.y + .055f; var ring = body.Where(v => Mathf.Abs(v.y - waist) < .035f && Mathf.Abs(v.x) < .26f).ToList(); var mid = new Vector3(0f, waist, ring.Average(v => v.z));
            Hang(Belt(ring, mid), "pelvis", mid, leather);
            Box("pelvis", Surface(ring, mid, 90f) + new Vector3(0f, 0f, .012f), new Vector3(.055f, .045f, .012f), gold);
            Box("pelvis", Surface(ring, mid, 0f) + new Vector3(.022f, -.07f, 0f), new Vector3(.045f, .19f, .075f), leather); Box("pelvis", Surface(ring, mid, 180f) + new Vector3(-.018f, -.01f, .02f), new Vector3(.04f, .11f, .06f), leather); Box("pelvis", Surface(ring, mid, 135f) + new Vector3(0f, 0f, .015f), new Vector3(.05f, .08f, .035f), leather);
            var breast = new Vector2(-.095f, person.Shoulder(0).y - .10f); var at = body.Where(v => (new Vector2(v.x, v.y) - breast).magnitude < .02f).ToList();
            if (at.Count > 0) { var b = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(b.GetComponent<Collider>()); b.GetComponent<MeshRenderer>().sharedMaterial = gold; b.transform.SetParent(person.transform, false); b.transform.localPosition = new Vector3(breast.x, breast.y, at.Max(v => v.z) + .002f); b.transform.localScale = new Vector3(.05f, .062f, .014f); b.transform.SetParent(person.Bone("spine_03"), true); }
            pad = new GameObject("Pad").transform; pad.SetParent(person.transform, false); Put(pad, new Vector3(0f, 0f, 0f), new Vector3(.10f, .010f, .16f), leather); Put(pad, new Vector3(0f, .007f, -.002f), new Vector3(.09f, .005f, .145f), paper);
        }

        static Vector3 Surface(List<Vector3> ring, Vector3 mid, float degrees)
        {
            var d = new Vector3(Mathf.Cos(degrees * Mathf.Deg2Rad), 0f, Mathf.Sin(degrees * Mathf.Deg2Rad)); float far = .1f;
            foreach (var v in ring) { var q = v - mid; q.y = 0f; if (Vector3.Angle(q, d) < 9f) far = Mathf.Max(far, q.magnitude); }
            return mid + d * far;
        }

        GameObject Put(Transform on, Vector3 at, Vector3 size, Material m) { var g = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(g.GetComponent<Collider>()); g.transform.SetParent(on, false); g.transform.localPosition = at; g.transform.localScale = size; g.GetComponent<MeshRenderer>().sharedMaterial = m; return g; }
        void Box(string bone, Vector3 at, Vector3 size, Material m) => Put(person.transform, at, size, m).transform.SetParent(person.Bone(bone), true);
        void Hang(Mesh mesh, string bone, Vector3 at, params Material[] m)
        {
            var g = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer)); g.GetComponent<MeshFilter>().sharedMesh = mesh; g.GetComponent<MeshRenderer>().sharedMaterials = m;
            g.transform.SetParent(person.transform, false); g.transform.localPosition = at; g.transform.SetParent(person.Bone(bone), true);
        }

        /// <summary>A campaign hat for a head this wide and long: a flat stiff brim a little turned up at the edge, a tall crown pinched on four sides, a leather band.</summary>
        static Mesh Hat(float rx, float rz)
        {
            const int N = 48; float thick = .005f;
            // Out along the underside of the brim, around its edge, back in on top, and up the crown. x: how far out from the head (m), y: up.
            var line = new (float o, float y, float pinch)[] { (-.002f, -.004f, 0f), (.04f, -.006f, 0f), (.088f, .001f, 0f), (.092f, .004f, 0f), (.088f, .001f + thick * 1.4f, 0f), (.04f, -.006f + thick, 0f), (.004f, .002f, 0f), (.004f, .026f, 0f), (.001f, .028f, 0f), (-.004f, .06f, .10f), (-.014f, .092f, .30f), (-.028f, .112f, .46f), (-.050f, .121f, .50f), (-.078f, .120f, .3f) };
            var v = new List<Vector3>(); var skin = new List<int>(); var band = new List<int>();
            foreach (var (o, y, pinch) in line)
                for (int i = 0; i < N; i++)
                {
                    float a = i * 2f * Mathf.PI / N, dent = Mathf.Pow(Mathf.Abs(Mathf.Cos(2f * a + Mathf.PI / 2f)), 3f), k = 1f - pinch * .45f * dent; // four dents, on the diagonals
                    v.Add(new Vector3(Mathf.Cos(a) * Mathf.Max(.004f, rx + o) * k, y - pinch * .018f * dent, Mathf.Sin(a) * Mathf.Max(.004f, rz + o) * k));
                }
            for (int j = 0; j + 1 < line.Length; j++)
                for (int i = 0; i < N; i++) { int a = j * N + i, b = j * N + (i + 1) % N; (j == 6 ? band : skin).AddRange(new[] { a, a + N, b, b, a + N, b + N }); }
            int top = v.Count; v.Add(new Vector3(0f, .117f, 0f)); int last = (line.Length - 1) * N; for (int i = 0; i < N; i++) skin.AddRange(new[] { last + i, top, last + (i + 1) % N });
            var m = new Mesh { name = "Hat", subMeshCount = 2 }; m.SetVertices(v); m.SetTriangles(skin, 0); m.SetTriangles(band, 1); m.RecalculateNormals(); m.RecalculateBounds(); return m;
        }

        /// <summary>A stiff band that follows the body at that height.</summary>
        static Mesh Belt(List<Vector3> ring, Vector3 mid)
        {
            const int N = 40; var far = new float[N]; for (int i = 0; i < N; i++) { var p = Surface(ring, mid, i * 360f / N) - mid; far[i] = p.magnitude; }
            var v = new List<Vector3>(); var tri = new List<int>(); var line = new[] { (-.004f, -.027f), (.011f, -.027f), (.013f, 0f), (.011f, .027f), (-.004f, .027f) };
            foreach (var (o, y) in line) for (int i = 0; i < N; i++) { float r = (far[(i + N - 1) % N] + far[i] * 2f + far[(i + 1) % N]) / 4f + o, a = i * 2f * Mathf.PI / N; v.Add(new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r)); }
            for (int j = 0; j + 1 < line.Length; j++) for (int i = 0; i < N; i++) { int a = j * N + i, b = j * N + (i + 1) % N; tri.AddRange(new[] { a, a + N, b, b, a + N, b + N }); }
            var m = new Mesh { name = "Belt" }; m.SetVertices(v); m.SetTriangles(tri, 0); m.RecalculateNormals(); m.RecalculateBounds(); return m;
        }
    }
}
