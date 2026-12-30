using SurviveI95.Sim;
using UnityEngine;

namespace SurviveI95.Game
{
    /// <summary>
    /// How somebody at a gas station holds themselves (10.8): walking with their weight on real footsteps, waiting in line, looking
    /// over a shelf, holding a nozzle, on their phone, smoking, eating. Worked out every frame for whoever's body it is, like
    /// everything Person does. In the person's own space: x to their right, z ahead.
    /// </summary>
    public class Bystander
    {
        readonly Person p; readonly Person.Hand[] held = new Person.Hand[2]; bool begun; float yaw, pitch, walk, phase, seed; GameObject phone, smoke, cup, bag;
        public Bystander(Person person, float seed) { p = person; this.seed = seed; }
        readonly bool[] busyHand = new bool[2]; static readonly Person.Grip Soft = new Person.Grip(22f, 27f, 32f, 36f, 12f, 14f);
        /// <summary>Down on their haunches (0-1).</summary>
        public float Crouch;
        /// <summary>Somebody else decides what a hand does (0 left): given what it would do, says what it does.</summary>
        public System.Func<int, Person.Hand, Person.Hand> Hands;

        /// <summary>One frame. look: degrees to their right of straight ahead that whatever they're watching is; down: degrees below their eyes.</summary>
        public void Pose(Act act, float speed, float walked, float look, float down, bool hasCup, bool hasBag, bool talking, float t, float dt)
        {
            t += seed * 7.3f; float leg = p.LegLength, k = leg / .8f; walk = Mathf.MoveTowards(walk, Mathf.Clamp01(speed / .9f), dt * 4f); float w = walk;
            bool reads = act == Act.Phone && w < .4f; if (reads) { look = 3f + 4f * Mathf.Sin(t * .31f); down = 32f; if (Mathf.Repeat(t, 17f) > 14f) { look = 30f * Mathf.Sin(seed * 9f); down = 2f; } }
            if (act == Act.Browse) { look = 16f * Mathf.Sin(t * .7f); down = 12f + 14f * Mathf.Sin(t * .43f + 1f); }
            if (act == Act.Pump && Mathf.Repeat(t, 9f) > 5.5f) { look = 48f; down = -2f; } // the numbers going up
            if (act == Act.Eat) { look = 14f * Mathf.Sin(t * .4f); down = Mathf.Repeat(t, 5.5f) < 1.6f ? 14f : 4f; }
            yaw = Mathf.Lerp(yaw, Mathf.Clamp(look, -68f, 68f), 1f - Mathf.Exp(-dt * 4.5f)); pitch = Mathf.Lerp(pitch, down, 1f - Mathf.Exp(-dt * 4.5f));

            // The stride: each foot is on the ground a little over half the time, and while it is it doesn't slide.
            float stride = (1.16f + .16f * Mathf.Clamp(speed, 0f, 4f)) * k; phase = walked / stride; float step = Mathf.Cos(phase * 4f * Mathf.PI), swing = Mathf.Cos(phase * 2f * Mathf.PI);
            float sway = Mathf.Sin(t * .42f), breathe = Mathf.Sin(t * 1.5f), still = 1f - w; float hipX = .026f * sway * still + .024f * Mathf.Sin(phase * 2f * Mathf.PI) * w;
            float hipY = leg + p.AnkleHeight - Mathf.Lerp(.020f + .006f * Mathf.Abs(sway), .046f + .014f * step, w) * k; float lean = act == Act.Eat && w < .3f ? 9f : act == Act.Serve ? 7f : act == Act.Dodge ? -6f : 2f + 2.5f * w;
            hipY = Mathf.Lerp(hipY, leg * .42f + p.AnkleHeight, Crouch); lean += 34f * Crouch; p.Torso(new Vector3(hipX, hipY, -.16f * Crouch), false, Quaternion.Euler(1.5f * w, 5.5f * swing * w, 2.4f * sway * still + 1.6f * Mathf.Sin(phase * 2f * Mathf.PI) * w), Quaternion.Euler(lean + breathe * .5f + (reads ? 4f : 0f), -8.5f * swing * w + yaw * .16f * still, -2f * sway * still - 1.8f * Mathf.Sin(phase * 2f * Mathf.PI + .3f) * w), Quaternion.Euler(pitch, yaw + (talking ? Mathf.Sin(t * 2.3f) * 3f : 0f), 1.2f * sway * still));
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? -1f : 1f, f = Mathf.Repeat(phase + i * .5f, 1f), z, y, toe; const float Down = .6f;
                if (f < Down) { float q = f / Down; z = stride * Mathf.Lerp(.25f, .25f - Down, q); float up = Mathf.Clamp01((q - .62f) / .38f); y = .085f * up * up; z += .05f * up * up; toe = q < .16f ? Mathf.Lerp(15f, 0f, q / .16f) : -44f * up * up; }
                else { float q = (f - Down) / (1f - Down); z = stride * Mathf.Lerp(.25f - Down, .25f, Mathf.SmoothStep(0f, 1f, q)) + .05f * (1f - q); y = Mathf.Lerp(.085f, .012f, q) + .055f * Mathf.Sin(Mathf.PI * Mathf.Min(1f, q * 1.25f)); toe = Mathf.Lerp(-44f, 15f, Mathf.Min(1f, q * 1.35f)); }
                var stand = new Vector3(.115f * s, p.AnkleHeight, i == 0 ? .04f : -.03f); var go = new Vector3(.075f * s, p.AnkleHeight + y * k, z); float turn = Mathf.Lerp(.24f, .1f, w) * s, tilt = toe * w * Mathf.Deg2Rad;
                p.Leg(i, Vector3.Lerp(stand, go, w), new Vector3(.1f * s, 0f, 1f), new Vector3(turn * Mathf.Cos(tilt), Mathf.Sin(tilt), Mathf.Cos(tilt)), new Vector3(0f, Mathf.Cos(tilt), -Mathf.Sin(tilt)));
            }
            p.LookAt(Quaternion.Euler(pitch * .85f, yaw, 0f) * Vector3.forward); var eyes = p.Eyes;

            for (int i = 0; i < 2; i++)
            {
                // Arms swing against the legs from the shoulder, the elbow giving a little more on the way forward.
                float s = i == 0 ? -1f : 1f, a = -Mathf.Cos((phase + i * .5f) * 2f * Mathf.PI - .25f) * 19f * w * (speed > 2.5f ? 1.7f : 1f) + 3f + 2f * w, bend = Mathf.Lerp(.965f + .006f * Mathf.Sin(t * .9f + i), (speed > 2.5f ? .80f : .945f) - .075f * Mathf.Max(0f, a) / 24f, w); bool carries = i == 0 && hasBag || i == 1 && hasCup; if (carries) a *= .35f; var chest = p.Shoulder(i); float r = a * Mathf.Deg2Rad;
                var hang = p.Reach(chest + new Vector3((.030f - .035f * Mathf.Max(0f, a) / 24f * w) * s, -Mathf.Cos(r) * p.ArmLength * bend, Mathf.Sin(r) * p.ArmLength * bend + .055f), new Vector3(-.05f * s, -Mathf.Cos(r), Mathf.Sin(r) + .22f), new Vector3(-s, 0f, -.35f), Soft); /* close to the leg, the palm turned a little back */ var h = hang; float q;
                if (i == 1 && hasCup) h = p.Reach(chest + new Vector3(-.03f, -.36f + .01f * step * w, .30f), new Vector3(-.75f, .1f, .65f), new Vector3(-.5f, 0f, -.6f), Person.Grip.Cup, .035f);
                if (i == 0 && hasBag) h.Grip = Person.Grip.Fist;
                if (w < .6f)
                    switch (act)
                    {
                        case Act.Phone: if (i == 1) h = p.Reach(eyes + new Vector3(.05f, -.31f, .28f), new Vector3(-.35f, .85f, .35f), new Vector3(-.35f, .1f, -1f), Person.Grip.Phone); break;
                        case Act.Pump: if (i == 1) h = p.Reach(new Vector3(.12f, .93f * k, .42f), new Vector3(-.2f, -.1f, 1f), new Vector3(-.4f, -1f, 0f), Person.Grip.Loose, .03f); break;
                        case Act.Pay: if (i == 1 && !hasCup) h = p.Reach(new Vector3(.17f, 1.09f, .44f), new Vector3(-.2f, -.1f, 1f), Vector3.down, Person.Grip.Relaxed, .02f, .6f); break;
                        case Act.Serve: q = Mathf.Repeat(t * .9f, 6f) < 3f ? Mathf.Sin(t * 5.2f) * .05f : 0f; h = p.Reach(new Vector3(.21f * s + q, 1.0f, .40f + q * s), new Vector3(.25f * -s, -.12f, 1f), Vector3.down, Person.Grip.Relaxed, .02f, .6f); break;
                        case Act.Browse: q = i == 1 && !hasCup ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Mathf.Sin(t * .8f) * 2.2f - .5f)) : 0f; h = Person.Hand.Lerp(hang, p.Reach(new Vector3(.12f, 1.22f + .12f * Mathf.Sin(t * .23f), .52f), new Vector3(-.1f, .15f, 1f), new Vector3(-.9f, -.2f, 0f), Person.Grip.Cup), q); break;
                        case Act.Smoke: q = i == 1 ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Mathf.Sin(t * .75f) * 3f - 1.1f)) : 0f; h = i == 0 ? hang : Person.Hand.Lerp(p.Reach(chest + new Vector3(.12f, -.42f, .2f), new Vector3(-.25f, -.15f, 1f), new Vector3(-.8f, -.3f, 0f), Person.Grip.Peace), p.Reach(p.Mouth + new Vector3(.035f, -.01f, .035f), new Vector3(-.55f, .75f, .1f), new Vector3(-.2f, 0f, -1f), Person.Grip.Peace, .02f, 1.45f), q); break;
                        case Act.Eat: q = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Mathf.Sin(t * 1.14f) * 2.4f - .6f)); h = i == 0 ? p.Reach(new Vector3(-.2f, 1.02f, .42f), new Vector3(.3f, -.1f, 1f), Vector3.down, Person.Grip.Relaxed, .02f, .6f) : Person.Hand.Lerp(p.Reach(new Vector3(.18f, 1.08f, .4f), new Vector3(-.5f, .1f, .8f), new Vector3(-.6f, 0f, -.5f), Person.Grip.Cup), p.Reach(p.Mouth + new Vector3(.03f, -.05f, .09f), new Vector3(-.7f, .5f, .1f), new Vector3(-.1f, .2f, -1f), Person.Grip.Cup), q); break;
                        case Act.Dodge: h = p.Reach(chest + new Vector3(.12f * s, -.08f, .42f), new Vector3(0f, 1f, .25f), new Vector3(0f, -.1f, 1f), Person.Grip.Flat); break;
                    }
                if (talking && i == 1 && !hasCup && act != Act.Pump && act != Act.Phone) { float beat = Mathf.Sin(t * 3.1f) * .5f + Mathf.Sin(t * 5.3f) * .3f; h = p.Reach(chest + new Vector3(.03f, -.30f + .05f * beat, .32f), new Vector3(-.2f, .15f + .15f * beat, 1f), new Vector3(-.6f, .7f, 0f), Person.Grip.Relaxed); }
                busyHand[i] = false; if (Hands != null) { var was = h; h = Hands(i, h); busyHand[i] = (h.Wrist - was.Wrist).sqrMagnitude > .0004f; }
                // A hand takes a moment to get anywhere; while walking it keeps up with the arm's swing.
                held[i] = begun ? Person.Hand.Lerp(held[i], h, 1f - Mathf.Exp(-dt * (Hands != null ? 26f : Mathf.Lerp(7f, 30f, w)))) : h; bool idle = act == Act.Walk || act == Act.Stand || w > .6f; p.Arm(i, held[i], idle && !(Hands != null && busyHand[i]) ? new Vector3(.10f * s, -.25f, -1f) : new Vector3(.42f * s, -1f, -.55f)); /* the elbow points behind, not out to the side */
            }
            begun = true; p.Talking = talking; p.Mood = act == Act.Dodge ? -.8f : talking ? .35f : .05f; p.Expression(t, dt);
            Things(reads, act == Act.Smoke && w < .4f, hasCup, hasBag, act == Act.Eat && w < .3f);
        }

        void Things(bool reads, bool smokes, bool hasCup, bool hasBag, bool eats)
        {
            var R = held[1]; var L = held[0]; var palm = R.Wrist + R.Fingers * (p.PalmLength * 1.1f) + R.Palm * .045f;
            if (Show(ref phone, "phone", reads)) { phone.transform.localPosition = p.WristNow(1) + new Vector3(-.03f, .1f, .015f); phone.transform.localRotation = Quaternion.Euler(28f, 0f, 0f); }
            if (Show(ref smoke, "smoke", smokes)) { smoke.transform.localPosition = R.Wrist + R.Fingers * (p.PalmLength * 1.72f) + R.Palm * .006f; smoke.transform.localRotation = Quaternion.FromToRotation(Vector3.up, (Vector3.forward - R.Palm * .4f).normalized); }
            if (Show(ref cup, "cup", hasCup && !smokes && !reads)) { cup.transform.localPosition = palm; cup.transform.localRotation = Quaternion.identity; }
            if (Show(ref bag, "bag", hasBag || eats)) { bag.transform.localPosition = eats ? palm : L.Wrist + new Vector3(0f, -.26f, .02f); bag.transform.localRotation = Quaternion.Euler(0f, 12f, 0f); bag.transform.localScale = eats ? new Vector3(.075f, .06f, .13f) : new Vector3(.17f, .26f, .11f); }
        }

        bool Show(ref GameObject g, string what, bool on)
        {
            if (on && g == null) { g = what == "bag" ? Paper(p.transform) : Person.Thing(what, p.transform); } if (g != null && g.activeSelf != on) g.SetActive(on); return on;
        }

        static Material paper;
        static GameObject Paper(Transform on)
        {
            if (paper == null) { paper = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "PaperBag" }; paper.SetColor("_BaseColor", new Color(.55f, .4f, .25f)); paper.SetFloat("_Smoothness", .08f); }
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.Destroy(g.GetComponent<Collider>()); g.name = "bag"; g.transform.SetParent(on, false); g.GetComponent<MeshRenderer>().sharedMaterial = paper; return g;
        }
    }
}
