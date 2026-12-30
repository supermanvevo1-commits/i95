using System.Collections.Generic;
using System.Linq;
using SurviveI95.Sim;
using UnityEngine;

namespace SurviveI95.Game
{
    /// <summary>
    /// The person in the driver's seat (7c.2-7c.5), seen from outside and, from the neck down, from behind their own eyes. Decides
    /// what the hands do (hold the wheel their own way, shift, signal, honk, answer whatever this driver needs), what the feet do
    /// (the pedals as really pressed) and where they look; Person works out the joints. It only shows what's happening: nothing
    /// here steers.
    /// </summary>
    [DefaultExecutionOrder(40)]
    public class DriverBody : MonoBehaviour
    {
        /// <summary>Ways to hold a wheel: where each hand is on the rim (degrees, 0 at 3 o'clock, counterclockwise; null is off the wheel) and how much it wraps from the front.</summary>
        class Hold { public string Name; public float? L, R; public float Wrap = 32f; public Person.Grip Grip = Person.Grip.Rim; public string OffL = "lap", OffR = "lap"; }
        static readonly Dictionary<string, Hold> Holds = new[]
        {
            new Hold { Name = "nine-three", L = 178f, R = 2f },
            new Hold { Name = "ten-two", L = 146f, R = 34f },
            new Hold { Name = "eight-four", L = 202f, R = -22f, Wrap = 26f, Grip = Person.Grip.Loose },
            new Hold { Name = "over the top", L = 118f, R = null, Wrap = 22f, Grip = new Person.Grip(40f, 42f, 45f, 49f, 14f, 22f), OffR = "shifter" }, // one hand draped over twelve o'clock
            new Hold { Name = "under", L = 222f, R = null, Wrap = -8f, Grip = Person.Grip.Loose, OffR = "lap" }, // one hand, palm up, at the bottom
            new Hold { Name = "two under", L = 218f, R = -38f, Wrap = -8f, Grip = Person.Grip.Loose },
            new Hold { Name = "right on top", L = null, R = 84f, Wrap = 12f, Grip = new Person.Grip(40f, 42f, 45f, 49f, 14f, 22f), OffL = "door" },
            new Hold { Name = "left at ten", L = 150f, R = null, OffR = "shifter" },
            new Hold { Name = "right at two", L = null, R = 28f, OffL = "door" },
        }.ToDictionary(h => h.Name);
        // How each of them drives when nothing's going on: their favorites first.
        static readonly Dictionary<string, string[]> Habits = new Dictionary<string, string[]>
        {
            ["ray"] = new[] { "over the top", "two under", "left at ten", "eight-four" }, ["tee"] = new[] { "ten-two", "left at ten", "eight-four" }, ["nico"] = new[] { "over the top", "right on top", "under", "left at ten" },
            ["walt"] = new[] { "ten-two" }, ["carla"] = new[] { "nine-three", "left at ten", "ten-two" }, ["newdriver"] = new[] { "left at ten", "over the top", "nine-three", "right at two" }, ["newdriver2"] = new[] { "right on top", "left at ten", "ten-two", "over the top" }, ["eddie"] = new[] { "two under", "eight-four", "right on top" }, ["roxy"] = new[] { "left at ten", "right at two", "over the top", "nine-three" },
        };

        PlayerCar car; Person person; Hold hold = Holds["ten-two"]; float holdUntil, scale = 1f; string made = "";
        Transform wheel; Vector3 hub, axis, wheelUp; float rim = .19f, tube = .015f; // in the wheel part's own space, at rest
        readonly string[] doing = { "wheel", "wheel" }; readonly float[] since = { 9f, 9f }, slip = new float[2]; readonly Person.Hand[] from = new Person.Hand[2], shown = new Person.Hand[2];
        float gas, brake, foot, headYaw, headPitch, eyeYaw, glanceUntil, glanceAt = 6f, glanceYaw, glancePitch, gestureAt = 14f, gestureUntil, signalAt = -9f, leverAt = -99f, headroll, breathe; int signalWas; string gearWas = "", gesture = "";
        GameObject phone, cup, smoke;
        /// <summary>Tests: a way to hold the wheel by name, and what a hand is doing.</summary>
        public static string TestHold = "", TestHand = "", TestBody = "";
        public Person Who => person; RiderDoll falling;
        /// <summary>How finger and thumb meet round a knob. Set from tests while looking for it.</summary>
        public static Person.Grip Knobbing = new Person.Grip(44f, 50f, 60f, 66f, 42.5f, 40f); 
        int knobHeld = -1; float knobFrom, rollWas, regrip; bool learn; Vector3 tipsAt; readonly Vector3[] tipsOff = new Vector3[2];
        // Hands differ, so where the fingertips really are is measured on this person and the wrist moved until they meet the knob (kept in the hand's own terms: along the fingers, out of the palm, across).
        static Vector3 Across(Person.Hand h) => Vector3.Cross(h.Fingers, h.Palm).normalized;
        Person.Hand Tips(Person.Hand h, bool point) { var o = tipsOff[point ? 1 : 0]; h.Wrist += h.Fingers * o.x + h.Palm * o.y + Across(h) * o.z; return h; }
        void LearnTips(Person.Hand h)
        {
            if (!learn || (person.WristNow(1) - h.Wrist).magnitude > .006f) return; bool point = car.Dash.KnobRadius(knobHeldKind) <= 0f; var tip = point ? person.Tip(1, "index") : (person.Tip(1, "index") + person.Tip(1, "thumb")) / 2f; var off = (tipsAt - tip) * .3f;
            int i = point ? 1 : 0; tipsOff[i] = Vector3.ClampMagnitude(tipsOff[i] + new Vector3(Vector3.Dot(off, h.Fingers), Vector3.Dot(off, h.Palm), Vector3.Dot(off, Across(h))), .14f);
        }
        int knobHeldKind;

        public void Init(PlayerCar owner) { car = owner; }

        void Make()
        {
            string want = TestBody != "" && !car.IsBike ? TestBody : car.IsBike || car.InMenu && car.Life.Who == null ? "" : car.Life.Who != null ? car.Life.Who.id : "nico";
            string key = want == "" ? "" : want + "/" + car.VehicleId; if (key == made) { if (wheel == null && person != null) Measure(); return; }
            made = key; falling = null; if (person != null) { Destroy(person.gameObject); person = null; phone = cup = smoke = null; }
            tipsOff[1] = Vector3.zero; tipsOff[0] = new Vector3(.070f, -.037f, .028f); if (want == "") { car.SeatForward = 0f; car.ReachLean = Vector3.zero; return; }
            person = Person.Make(want, car.transform); if (person == null) return;
            // Everyone's seat is set so their eyes are at the car's own eye point, and people differ a little less sitting than standing.
            scale = Mathf.Clamp(.735f / person.EyeOverHips, .93f, 1.07f); person.transform.localScale = Vector3.one * scale;
            scoot = 0f; upright = 0f; holdUntil = 0f; Measure(); for (int i = 0; i < 2; i++) { doing[i] = "wheel"; since[i] = 9f; slip[i] = 0f; }
            gearWas = car.Sim.Gear.ToString();
            // The cabin's fill light is for the dashboard: inches from the hands it would bleach them, so it lights the car and not the person.
            foreach (var r in car.GetComponentsInChildren<Renderer>(true)) if (!r.transform.IsChildOf(person.transform)) r.renderingLayerMask |= 1u << 7;
            if (car.CabinLight != null) { var more = car.CabinLight.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalLightData>(); if (more == null) more = car.CabinLight.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalLightData>(); more.renderingLayers = 1u << 7; }
            person.OwnLight(true);
        }

        /// <summary>The steering wheel's rim from the part itself: its middle, the way it faces, and its radius.</summary>
        void Measure()
        {
            wheel = car.SteeringPart(out axis, out var rest); if (wheel == null) return;
            var points = new List<Vector3>();
            foreach (var f in wheel.GetComponentsInChildren<MeshFilter>())
            {
                if (f.sharedMesh == null) continue; var m = wheel.worldToLocalMatrix * f.transform.localToWorldMatrix;
                if (f.sharedMesh.isReadable) foreach (var v in f.sharedMesh.vertices) points.Add(m.MultiplyPoint3x4(v));
                else { var b = f.sharedMesh.bounds; for (int i = 0; i < 8; i++) points.Add(m.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1)))); }
            }
            axis = axis.normalized; var up = car.transform.TransformDirection(Vector3.up); wheelUp = Quaternion.Inverse(rest) * wheel.localRotation * (Quaternion.Inverse(wheel.rotation) * up); /* as if it were straight now */ wheelUp = (wheelUp - axis * Vector3.Dot(wheelUp, axis)).normalized;
            var right = Vector3.Cross(axis, wheelUp); float x0 = 9f, x1 = -9f, y1 = -9f; float unit = wheel.lossyScale.x;
            foreach (var p in points) { float x = Vector3.Dot(p, right), y = Vector3.Dot(p, wheelUp); x0 = Mathf.Min(x0, x); x1 = Mathf.Max(x1, x); y1 = Mathf.Max(y1, y); }
            rim = (x1 - x0) / 2f; float cx = (x0 + x1) / 2f, cy = y1 - rim, plane = 0f; int n = 0; tube = .015f / unit;
            foreach (var p in points) { float x = Vector3.Dot(p, right) - cx, y = Vector3.Dot(p, wheelUp) - cy; if (x * x + y * y > rim * rim * .9f) { plane += Vector3.Dot(p, axis); n++; } }
            hub = right * cx + wheelUp * cy + axis * (n > 0 ? plane / n : 0f); rim -= tube;
        }

        // ---------------------------------------------------------------- where hands go (all in the person's root space)
        Vector3 In(Vector3 world) => person.transform.InverseTransformPoint(world);
        Vector3 Dir(Vector3 world) => person.transform.InverseTransformDirection(world);
        Vector3 Car(Vector3 p) => person.transform.InverseTransformPoint(Body(p));
        Vector3 Body(Vector3 p) => car.BodySpace.MultiplyPoint3x4(p);

        Person.Hand Make(Vector3 grab, Vector3 fingers, Vector3 palm, Person.Grip g, float depth = .021f, float along = .88f) => person.Reach(grab, fingers, palm, g, depth, along);

        /// <summary>A hand on the rim at an angle that turns with the wheel. Slip moves it along the rim as it lets go and takes hold again.</summary>
        Person.Hand OnRim(int side, float angle, float wrap, Person.Grip g)
        {
            var A = wheel.TransformDirection(axis); var U = wheel.TransformDirection(wheelUp); var R = Vector3.Cross(A, U); // R: the driver's right, seen from the seat
            float a = angle * Mathf.Deg2Rad, unit = wheel.lossyScale.x; var e = R * Mathf.Cos(a) + U * Mathf.Sin(a); var t = -R * Mathf.Sin(a) + U * Mathf.Cos(a); var at = wheel.TransformPoint(hub) + e * rim * unit;
            var palm = -e * Mathf.Cos(wrap * Mathf.Deg2Rad) - A * Mathf.Sin(wrap * Mathf.Deg2Rad); var thumb = side == 0 ? -t : t; var fingers = side == 0 ? Vector3.Cross(palm, thumb) : Vector3.Cross(thumb, palm);
            return Make(In(at), Dir(fingers), Dir(palm), g, (tube * unit + .013f) / scale, .98f); // the rim lies at the roots of the fingers, so they have their length to close around it
        }

        float WheelTurn()
        {
            var U = wheel.TransformDirection(wheelUp); var A = wheel.TransformDirection(axis); var up = car.transform.up; up -= A * Vector3.Dot(up, A); return -Vector3.SignedAngle(up, U, A);
        }

        Person.Hand Target(int side)
        {
            float s = side == 0 ? -1f : 1f; var eye = car.Eye; string what = doing[side];
            switch (what)
            {
                case "wheel": { float a = (side == 0 ? hold.L : hold.R) ?? (side == 0 ? 178f : 2f); return OnRim(side, a + slip[side], hold.Wrap, hold.Grip); }
                case "shifter": // the palm over the knob and the fingers down its far side, going with it from gear to gear
                {
                    var top = car.ShifterKnob; bool semi = car.IsRig; return Make(Car(top + new Vector3(0f, .004f, 0f)), new Vector3(-.10f, -.42f, 1f), new Vector3(-.10f, -1f, -.38f), semi ? new Person.Grip(52f, 55f, 57f, 58f, 24f, 34f) : new Person.Grip(50f, 54f, 57f, 60f, 26f, 34f), .016f, .92f);
                }
                case "radio": case "climate": // finger and thumb round the knob, turning with it; where the station has no knob it is a tap on the glass
                {
                    var d = car.Dash; int knob = what == "climate" ? DashScreen.Fan : car.Radio != null && car.Radio.HandOnVolume ? DashScreen.Volume : DashScreen.Tune; knobHeldKind = knob; bool open = what == "radio" && car.Radio != null && car.Radio.ListOpen; var into = d.KnobInto(knob); learn = !open; tipsAt = Car(d.KnobAt(knob) + into * (d.KnobRadius(knob) <= 0f ? 0f : .007f));
                    if (d.KnobRadius(knob) <= 0f) return Tips(Make(Car(d.KnobAt(knob) - into * (open ? .03f : .004f)), new Vector3(-.10f, -.05f, 1f), new Vector3(-.45f, -1f, -.1f), Person.Grip.Point, .004f, 1.95f), true);
                    // The wrist goes as far as wrists go, then the fingers open, come back and take hold again.
                    float now = d.KnobTurned(knob); if (knob != knobHeld || since[1] < .30f) { knobHeld = knob; knobFrom = now; regrip = 0f; } if (regrip <= 0f && Mathf.Abs(now - knobFrom) > 48f) { regrip = 1f; rollWas = Mathf.Clamp(now - knobFrom, -56f, 56f); }
                    float roll = now - knobFrom, loose = 0f; if (regrip > 0f) { regrip = Mathf.Max(0f, regrip - Time.deltaTime / .20f); loose = Mathf.Sin(regrip * Mathf.PI); float back = -Mathf.Sign(rollWas) * 24f; roll = Mathf.Lerp(back, rollWas, Mathf.SmoothStep(0f, 1f, regrip)); if (regrip <= 0f) knobFrom = now - back; }
                    var turn = Quaternion.AngleAxis(-Mathf.Clamp(roll, -58f, 58f), into); var at = Car(d.KnobAt(knob) + into * .006f - into * (open ? .02f : .012f * loose)); var pinch = Person.Grip.Lerp(Knobbing, Person.Grip.Relaxed, loose * .45f);
                    learn = regrip <= 0f && since[1] > .5f; return Tips(Make(at, turn * (into + new Vector3(-.16f, .10f, 0f)), turn * new Vector3(-.80f, -.62f, -.05f), pinch, .030f, 1.62f), false);
                }
                case "door": return Make(Car(eye + new Vector3(-.27f, -.42f, .24f)), new Vector3(.25f, -.12f, 1f), new Vector3(.2f, -1f, 0f), Person.Grip.Relaxed);
                case "horn": { var A = wheel.TransformDirection(axis); return Make(In(wheel.TransformPoint(hub) + A * .004f - car.transform.up * .02f), Dir(car.transform.up * .9f - A * .35f + car.transform.right * -s * .35f), Dir(-A), Person.Grip.Flat, .022f, .55f); }
                case "stalk": { var A = wheel.TransformDirection(axis); return Make(In(wheel.TransformPoint(hub) + car.transform.right * -.155f - A * .055f + car.transform.up * (.035f + (car.Signal < 0 ? -.03f : car.Signal > 0 ? .03f : 0f))), Dir(car.transform.right * .55f - A), Dir(car.transform.right + car.transform.up * -.45f), new Person.Grip(12f, 34f, 46f, 52f, 16f, 20f), .015f, 1.45f); }
                case "phone": return PhoneView.Grasp(person, Car(eye + new Vector3(.10f, -.225f, .345f)));
                case "cup": { float k = Sip(); var lap = Car(eye + new Vector3(.17f, -.40f, .30f)); var mouth = person.Mouth + new Vector3(.02f, -.075f, .10f); return Make(Vector3.Lerp(lap, mouth, k), Vector3.Lerp(new Vector3(-.55f, .1f, .8f), new Vector3(-.75f, .15f, .35f), k), new Vector3(-.75f, 0f, -.55f), Person.Grip.Cup, .038f, .85f); }
                case "smoke": { float k = Sip(); var away = Car(eye + new Vector3(.20f, -.30f, .28f)); var mouth = person.Mouth + new Vector3(.035f, -.02f, .055f); return Make(Vector3.Lerp(away, mouth, k), Vector3.Lerp(new Vector3(-.4f, .7f, .6f), new Vector3(-.75f, .75f, -.05f), k), new Vector3(-.45f, 0f, -.8f), new Person.Grip(14f, 16f, 46f, 52f, 18f, 24f), .008f, 1.7f); }
                case "visor": return Make(Car(eye + new Vector3(.03f, .13f, .27f)), new Vector3(-.3f, .8f, .5f), new Vector3(-.2f, -.3f, 1f), Person.Grip.Loose, .01f, 1.6f);
                case "hair": { float w = Mathf.Sin(Time.time * 3f) * .02f; return Make(person.Eyes + new Vector3(.098f * s, .035f + w, -.03f), new Vector3(-.25f * s, .85f, -.5f), new Vector3(-s, -.15f, -.1f), Person.Grip.Relaxed, .015f, 1.4f); }
                case "chin": return Make(person.Eyes + new Vector3(.045f * s, -.118f, .035f), new Vector3(-.55f * s, .75f, .1f), new Vector3(-.4f * s, .35f, -.75f), Person.Grip.Loose, .02f, 1.1f);
                case "wave": { float w = Mathf.Sin(Time.time * 9f); return Make(Car(eye + new Vector3(.24f * s, -.16f + .02f * w, .36f)), new Vector3(.12f * s + .14f * w, .9f, .35f), new Vector3(-.2f * s, -.2f, 1f), Person.Grip.Relaxed); }
                case "fist": { float w = Mathf.Abs(Mathf.Sin(Time.time * 8f)); return Make(Car(eye + new Vector3(.2f * s, -.22f + .05f * w, .34f)), new Vector3(-.2f * s, .75f, .6f), new Vector3(-.9f * s, .1f, .2f), Person.Grip.Fist); }
                case "talk": { float t = Time.time; return Make(Car(eye + new Vector3((.2f + .05f * Mathf.Sin(t * 2.3f)) * s, -.33f + .05f * Mathf.Sin(t * 3.7f), .36f)), new Vector3(-.3f * s, .35f + .2f * Mathf.Sin(t * 2.9f), 1f), new Vector3(-.6f * s, .75f, -.1f), Person.Grip.Relaxed); }
                case "finger": { float up = Mathf.Sin(Time.time * 7f) * .006f; return Make(Car(eye + new Vector3(.15f * s, -.17f + up, .43f)), new Vector3(-.05f * s, 1f, .10f), new Vector3(-.12f * s, .1f, -1f), Person.Grip.Finger, .02f, .8f); } // the back of the hand to whoever it's for
                case "thumbsup": { float up = Mathf.Max(0f, .06f - car.SayingFor * .4f); return Make(Car(eye + new Vector3(.14f * s, -.20f - up, .43f)), new Vector3(-1f * s, -.04f, .34f), new Vector3(-.34f * s, 0f, -1f), Person.Grip.ThumbUp, .02f, .8f); }
                case "peace": return Make(Car(eye + new Vector3(.17f * s, -.15f, .42f)), new Vector3(.06f * s, 1f, .06f), new Vector3(-.15f * s, 0f, 1f), Person.Grip.Peace, .02f, .8f);
                case "mano": { float b = Mathf.Sin(Time.time * 11f); return Make(Car(eye + new Vector3(.13f * s, -.19f + .022f * b, .38f - .012f * b)), new Vector3(-.12f * s, 1f, -.10f + .12f * b), new Vector3(-.25f * s, .1f, -1f), Person.Grip.Purse, .02f, .9f); } // the fingertips together, rocking: "but what do you want?"
                case "facepalm": { float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(car.SayingFor / .35f)); bool own = car.Cockpit && !car.LookingBack; return Make((own ? Car(eye + new Vector3(.02f * s, .085f, .15f)) : person.Eyes + new Vector3(.012f * s, .018f, .050f + .05f * (1f - k))), new Vector3(-.62f * s, .78f, -.05f), new Vector3(-.05f * s, -.12f, -1f), Person.Grip.Relaxed, .018f, 1.05f); }
                case "kiss": // from the lips, and off it goes
                {
                    float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((car.SayingFor - .55f) / .30f)); var lips = person.Mouth + new Vector3(.012f * s, -.012f, .022f); var away = Car(eye + new Vector3(.10f * s, -.17f, .47f)); bool own = car.Cockpit && !car.LookingBack; if (own) lips = Car(eye + new Vector3(.05f * s, -.13f, .20f));
                    return Make(Vector3.Lerp(lips, away, k), Vector3.Lerp(new Vector3(-.75f * s, .62f, .1f), new Vector3(-.10f * s, .35f, 1f), k), Vector3.Lerp(new Vector3(-.10f * s, .1f, -1f), new Vector3(-.15f * s, 1f, -.30f), k), Person.Grip.Lerp(Person.Grip.Pinch, Person.Grip.Flat, k), .012f, Mathf.Lerp(1.65f, .9f, k));
                }
                case "cuckoo": { float a = Time.time * 9f; bool own = car.Cockpit && !car.LookingBack; var at = own ? Car(eye + new Vector3(.17f * s, -.05f, .30f)) : person.Eyes + new Vector3(.094f * s, .030f, .020f); return Make(at + new Vector3(0f, Mathf.Sin(a), Mathf.Cos(a)) * .022f, new Vector3(-.80f * s, .55f, -.10f), new Vector3(-.45f * s, -.60f, -.55f), Person.Grip.Point, .01f, 1.75f); }
                case "loser": { bool own = car.Cockpit && !car.LookingBack; return Make(own ? Car(eye + new Vector3(.06f * s, .0f, .34f)) : person.Eyes + new Vector3(.012f * s, .022f, .072f), new Vector3(-.04f * s, 1f, -.22f), new Vector3(0f, .05f, 1f), Person.Grip.Loser, .012f, .45f); }
                case "umbrella": // the fist swings up as the other hand lands in the crook of the arm
                {
                    var elbow = Raised(out var up); var back = Vector3.Cross(up, Vector3.right).normalized;
                    return new Person.Hand { Wrist = elbow + up * person.ArmLength * .47f, Fingers = up, Palm = back.z > 0f ? -back : back, Grip = Person.Grip.Fist };
                }
                case "crook": { var e = Raised(out var wr); var sho = (person.Shoulder(1) - e).normalized; var into = (wr + sho).normalized; float off = Mathf.Lerp(.15f, .078f, Mathf.Clamp01(Umbrella() * 3f)); return Make(e + into * off + sho * .035f, new Vector3(1f, .10f, .25f), -into, Person.Grip.Relaxed, .02f, .75f); }
                default: // resting on the thigh
                { var hip = person.Hips; return Make(hip + new Vector3((.095f + .02f) * s, .115f, .27f), new Vector3(-.18f * s, -.1f, 1f), new Vector3(-.12f * s, -1f, -.1f), Person.Grip.Relaxed, .015f, .6f); }
            }
        }

        /// <summary>The arm of the Italian gesture: where its elbow is, held out in front, and which way its forearm points.</summary>
        Vector3 Raised(out Vector3 up) { float a = Mathf.Lerp(8f, 74f, Umbrella()) * Mathf.Deg2Rad; up = new Vector3(-.12f, Mathf.Sin(a), Mathf.Cos(a)).normalized; return person.Shoulder(1) + new Vector3(-.24f, -.62f, .80f).normalized * person.ArmLength * .50f; }
        // Down for the wind-up, then up all at once with a little bounce.
        float Umbrella() { float t = car.SayingFor - .30f; return t <= 0f ? 0f : t < .13f ? t / .13f : 1f - .10f * Mathf.Exp(-(t - .13f) * 9f) * Mathf.Sin((t - .13f) * 34f); }

        // The cup and the cigarette go up to the mouth and back, a few times while they last.
        float Sip() { float t = Mathf.Repeat(Time.time - busySince - .7f, 3.4f); return busySince < 0f || Time.time - busySince < .7f ? 0f : Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / .5f)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 1.7f) / .5f))); }
        float busySince = -1f;

        void Send(int side, string what)
        {
            if (doing[side] == what) return; from[side] = shown[side]; doing[side] = what; since[side] = 0f; slip[side] = 0f;
        }

        // ---------------------------------------------------------------- each frame
        void LateUpdate()
        {
            Make(); if (person == null) return;
            // Through the windshield (7.6): the body goes with the ragdoll, as a fallen motorcyclist's does.
            var fall = car.IsBike ? null : car.Thrown; if (fall != null && !car.InMenu && fall.Pelvis != null)
            {
                if (fall != falling) { falling = fall; person.gameObject.SetActive(true); ThrownBody.Wear(person, fall, car.Traffic.SeatedFigure); foreach (var thing in new[] { phone, cup, smoke }) if (thing != null) thing.SetActive(false); }
                person.Follow(fall); return;
            }
            if (falling != null) { falling = null; person.Face("open", 0f); for (int i = 0; i < 2; i++) { doing[i] = "wheel"; since[i] = 9f; slip[i] = 0f; } }
            bool see = (!car.InMenu || car.Life.Who != null) && !car.OnFoot; if (person.gameObject.activeSelf != see) person.gameObject.SetActive(see); if (!see || wheel == null) return;
            float dt = Time.deltaTime, t = Time.time; if (dt <= 0f) return; var sim = car.Sim; float mph = Mathf.Abs(sim.Speed) * DriveSim.MetersPerSecondToMph; var life = car.Life; var mind = life.Mind;
            person.HideHead(car.Cockpit && !car.LookingBack);
            car.BodyPose(out var bodyAt, out var bodyTurn); person.transform.localPosition = bodyAt; person.transform.localRotation = bodyTurn;

            // ---- how the wheel is held. Trouble puts both hands on it; calm driving goes back to this driver's own ways.
            float turn = WheelTurn(), work = Mathf.Abs(sim.Steer) + Mathf.Abs(sim.LateralAccel) * .06f; bool tense = work > .34f || sim.LongAccel < -5f || mind != null && mind.Shock > .25f || mph > 92f || sim.OnRumble;
            var ways = Habits.TryGetValue(person.Id, out var hw) ? hw : Habits["nico"];
            if (TestHold != "" && Holds.ContainsKey(TestHold)) hold = Holds[TestHold];
            else if (tense) { if (hold.L == null || hold.R == null) { hold = Holds["nine-three"]; } holdUntil = t + 4f; }
            else if (t > holdUntil) { hold = Holds[Random.value < .5f ? ways[0] : ways[Random.Range(0, ways.Length)]]; holdUntil = t + Random.Range(16f, 48f); }

            // ---- what each hand is up to, most pressing last
            string L = hold.L != null ? "wheel" : hold.OffL, R = hold.R != null ? "wheel" : hold.OffR;
            string gear = (car.LeverOverride ?? car.Sim.Gear).ToString(); if (gear != gearWas) { gearWas = gear; leverAt = t; } if (car.LeverMoving) leverAt = Mathf.Max(leverAt, t - .4f); if (gear == "P" || t - leverAt < .9f) { R = "shifter"; if (L != "wheel") L = "wheel"; }
            // Little things people do with a free hand.
            if (t > gestureAt && !tense) { gestureAt = t + Random.Range(18f, 45f); gestureUntil = t + Random.Range(1.6f, 3.2f); gesture = person.Id == "roxy" || person.Id == "carla" || person.Id == "tee" ? (Random.value < .6f ? "hair" : "chin") : "chin"; }
            if (t < gestureUntil && !tense && !(car.Cockpit && !car.LookingBack) /* through their own eyes a hand at the chin is a hand in the way */ && (R != "wheel" || L == "wheel")) R = gesture;
            bool speaking = car.Trip != null && life.Who != null && t < car.Trip.LineUntil && car.Trip.Speaker == life.Who.@short; if (speaking && !tense && R != "wheel") R = "talk";
            if ((car.HandBy == "radio" || car.HandBy == "climate") && !tense && (R != "shifter" || !car.LeverMoving)) R = car.HandBy; // the knob; trouble, the horn and their own needs come first
            if (car.Signal != signalWas) { signalWas = car.Signal; signalAt = t; } if (t - signalAt < .75f) L = "stalk";
            bool busy = mind != null && mind.Busy > 0f;
            if (busy) { if (busySince < 0f) busySince = t; } else busySince = -1f;
            if (busy)
            {
                switch (life.Who.need) { case "tired": if (!mind.EyesShut) R = "cup"; break; case "smoke": R = "smoke"; break; case "mirror": R = t - busySince < 1f ? "visor" : "hair"; break; case "temper": R = PlayerCar.Rude && ((int)(busySince * 10f) & 1) == 0 ? "finger" : "fist"; break; }
                if (L != "wheel") L = "wheel";
            }
            if (car.HandBy == "phone") { R = "phone"; if (L != "wheel") L = "wheel"; }
            if (car.Honking) { if (R == "wheel" || R == "shifter" || R == "lap") R = "horn"; else L = "horn"; }
            if (mind != null && mind.EyesShut) { L = "wheel"; if (R != "wheel") R = "lap"; }
            if (car.Saying == "finger") R = "finger"; else if (car.Saying == "umbrella") { R = "umbrella"; L = "crook"; } else if (car.Saying != "") R = car.Saying;
            if (TestHand != "") R = TestHand;
            Send(0, L); Send(1, R);
            Props(R);

            // ---- the trunk: eyes at the car's eye point, leaning a little with the turn and the pedals
            breathe = Mathf.Sin(t * 1.5f) * .6f; float side = Mathf.Clamp(-sim.LateralAccel * .5f, -4f, 4f), dive = Mathf.Clamp(-sim.LongAccel * .5f, -3f, 4f);
            headroll = Mathf.Lerp(headroll, side, 1f - Mathf.Exp(-dt * 5f)); Look(t, dt, mph, tense);
            // Nobody drives with locked arms: whoever has to reach sits up from the seat back first, then has the seat nearer (below). A long reach to one side takes the shoulders and the back with it.
            for (int i = 0; i < 2; i++) { float w = Mathf.Clamp01((person.ReachOf(i, shown[i].Wrist) - .80f) / .22f) * (doing[i] == "wheel" ? .5f : 1f); give[i] = Mathf.Lerp(give[i], w, 1f - Mathf.Exp(-dt * 4f)); }
            // Whatever is past the end of the arm is leaned to, from the hips: the head goes along, and comes back with the hand.
            bool reaching = doing[1] == "climate" || doing[1] == "radio" || doing[1] == "shifter"; float beyond = reaching ? (person.ReachOf(1, shown[1].Wrist) - .955f) * person.ArmLength : -.1f; stretch = Mathf.Clamp(stretch + Mathf.Clamp(beyond * 9f, -.45f, .60f) * dt, 0f, .32f);
            bow = Mathf.Lerp(bow, car.Saying == "facepalm" ? 15f : 0f, 1f - Mathf.Exp(-dt * 8f)); float both = give[1] - give[0], wheelLean = Mathf.Clamp(turn * .05f, -5f, 5f); sway = Mathf.Lerp(sway, Mathf.PerlinNoise(t * .13f, 3f) - .5f, 1f - Mathf.Exp(-dt));
            var pelvis = Quaternion.Euler(Mathf.Lerp(-24f, -15f, upright), -both * 3f, 0f); float poise = tense ? 0f : person.Poise; ease = Mathf.Lerp(ease, poise, 1f - Mathf.Exp(-dt * 2f)); var chest = Quaternion.Euler(Mathf.Lerp(-15f, -4f, upright) - 3f * ease + breathe * .4f + dive * .4f + 4f * Mathf.Max(give[0], give[1]), headYaw * .16f - both * 13f - stretch * 45f + wheelLean + sway * 2f, headroll * .6f - both * 6f + sway * 1.5f); var head = Quaternion.Euler(headPitch + 1f - 3f * ease + bow, headYaw, headroll * .4f - both * 1.5f + 2f * ease * Mathf.Sin(t * .23f));
            person.Torso(person.transform.InverseTransformPoint(car.BodySpace.MultiplyPoint3x4(car.Eye)) + Vector3.forward * scoot + Leaning, true, pelvis, chest, head);

            person.Glow.transform.localPosition = person.Eyes + new Vector3(.12f, .34f, .52f); person.Glow.intensity = Mathf.Lerp(.42f, .05f, car.Night); // up by the visor: any nearer the wheel it bleaches the hands
            Feet(dt);
            for (int i = 0; i < 2; i++)
            {
                if (doing[i] == "wheel")
                {
                    // The hand goes around with the wheel as far as the arm will, then lets go and takes hold again further back.
                    float home = (i == 0 ? hold.L : hold.R) ?? 0f, reach = slip[i] + turn; // slip is along the rim, which has turned
                    if (Mathf.Abs(reach) > 62f && since[i] > .3f) { from[i] = shown[i]; since[i] = 0f; slip[i] = -turn - Mathf.Sign(reach) * 18f; }
                    else if (Mathf.Abs(turn) < 6f && Mathf.Abs(slip[i]) > 8f && since[i] > .6f) { from[i] = shown[i]; since[i] = 0f; slip[i] = 0f; }
                }
                since[i] += dt; float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(since[i] / (tense || doing[i] == "umbrella" || doing[i] == "crook" ? .2f : car.Saying != "" && doing[i] == car.Saying ? .26f : .38f))); var to = Target(i); var h = k >= 1f ? to : Person.Hand.Lerp(from[i], to, k);
                if (k < 1f) { h.Wrist += new Vector3(0f, .02f, -.045f) * Mathf.Sin(k * Mathf.PI); h.Grip = Person.Grip.Lerp(h.Grip, Person.Grip.Relaxed, Mathf.Sin(k * Mathf.PI) * .8f); } // off the rim, not through it
                if (doing[i] == "wheel" && !tense && mph < 1f && i == 1) h.Grip.Index += Mathf.Max(0f, Mathf.Sin(t * 14f)) * -16f * (Mathf.PerlinNoise(t * .4f, 2f) > .55f ? 1f : 0f); // drumming at a stop
                shown[i] = h; person.Arm(i, h, new Vector3(i == 0 ? -.42f : .42f, -1f, doing[i] == "wheel" ? -.1f : doing[i] == "umbrella" ? 1.4f : -.45f)); if (i == 1 && k >= 1f && (doing[1] == "radio" || doing[1] == "climate")) LearnTips(h);
            }

            // Someone with shorter arms has the seat further forward: found from how bent the arms are, so there is always some slack in the elbows.
            float shy = 0f; for (int i = 0; i < 2; i++) if (doing[i] == "wheel" && since[i] > .5f) shy = Mathf.Max(shy, person.ReachOf(i, shown[i].Wrist));
            if (doing[0] == "wheel" || doing[1] == "wheel") 
            {
                float off = shy <= 0f || Mathf.Abs(turn) > 20f ? 0f : shy > .86f ? shy - .86f : shy < .80f ? shy - .80f : 0f; // 1 is a straight arm; about .83 is an elbow at 110 degrees
                if (off > 0f && upright < 1f || off < 0f && scoot <= 0f) upright = Mathf.Clamp01(upright + off * dt * 14f); else scoot = Mathf.Clamp(scoot + off * dt * (off > 0f ? 2.5f : .6f), 0f, .24f);
            }
            car.SeatForward = scoot; car.ReachLean = Leaning * .65f;
            person.Lids = Mathf.Max(life.EyesShut, .14f * ease); person.Mood = mind != null && mind.Shock > .3f ? -.6f : life.Who != null && life.Who.need == "temper" && mind.Level > .7f ? -.8f : car.Saying == "finger" || car.Saying == "umbrella" || car.Saying == "mano" || car.Saying == "facepalm" ? -.45f : car.Saying != "" && car.Saying != "cuckoo" ? .75f : .12f + .26f * ease; person.Talking = speaking; person.Expression(t, dt);
        }

        void Look(float t, float dt, float mph, bool tense)
        {
            // Mirrors now and then, the shoulder before a lane change, and wherever the player looks.
            if (t > glanceAt) { bool rear = Random.value < .5f; glanceYaw = rear ? 24f : Random.value < .6f ? -34f : 42f; glancePitch = rear ? -9f : 6f; glanceUntil = t + Random.Range(.5f, .95f); glanceAt = t + Random.Range(4f, 11f); }
            float yaw = 0f, pitch = 2f; if (t < glanceUntil && !tense) { yaw = glanceYaw; pitch = glancePitch; }
            if (t - signalAt < 1.3f && car.Signal != 0) { yaw = car.Signal < 0 ? -52f : 56f; pitch = 4f; }
            yaw += Mathf.Clamp(car.Sim.Steer * 30f, -18f, 18f);
            if (car.Glance > .1f || Mathf.Abs(car.LookYaw) > 6f) { yaw = car.LookYaw; pitch = -car.LookPitch; }
            if (car.Life.EyesDown > .05f) { float k = car.Life.EyesDown; yaw = Mathf.Lerp(yaw, 14f, k); pitch = Mathf.Lerp(pitch, car.Life.LooksUp ? -14f : 30f, k); }
            if (car.EyesOff > .05f) { float k = car.EyesOff; yaw = Mathf.Lerp(yaw, car.EyesOffYaw, k); pitch = Mathf.Lerp(pitch, car.EyesOffPitch, k); } // the radio, or the phone
            if (car.Life.EyesShut > .3f) { pitch = 26f; yaw = 6f; }
            headYaw = Mathf.Lerp(headYaw, Mathf.Clamp(yaw * .72f, -70f, 70f), 1f - Mathf.Exp(-dt * 9f)); headPitch = Mathf.Lerp(headPitch, pitch * .7f, 1f - Mathf.Exp(-dt * (car.Life.EyesShut > .3f ? 1.5f : 9f))); eyeYaw = yaw;
            lookPitch = pitch;
        }
        Vector3 Leaning => new Vector3(.30f, -.12f, 1f) * stretch;
        float stretch, lookPitch, scoot, bow, ease, upright, sway; readonly float[] give = new float[2];

        void Feet(float dt)
        {
            var input = car.LastInput; bool stopped = Mathf.Abs(car.Sim.Speed) < .3f; float wantBrake = Mathf.Max(input.Brake, stopped && input.Throttle < .02f ? .35f : 0f);
            gas = Mathf.Lerp(gas, input.Throttle, 1f - Mathf.Exp(-dt * 12f)); brake = Mathf.Lerp(brake, wantBrake, 1f - Mathf.Exp(-dt * 14f));
            foot = Mathf.MoveTowards(foot, wantBrake > .03f && input.Throttle < .02f ? 1f : 0f, dt / .16f); // the right foot crosses from one pedal to the other
            var eye = Car(car.Eye); var hip = person.Hips; float floor = -.885f, ahead = .80f; float cross = Mathf.Sin(foot * Mathf.PI) * .02f, press = Mathf.Lerp(gas, brake, foot);
            var right = new Vector3(eye.x + Mathf.Lerp(.17f, .055f, foot), eye.y + floor + .115f + cross, hip.z + ahead - .02f + press * .02f); float tilt = Mathf.Lerp(50f, 24f, press); // toes up on the pedal, down as it's pressed
            Vector3 Toes(float deg, float outward) => Quaternion.Euler(-deg, outward, 0f) * Vector3.forward; Vector3 Top(float deg, float outward) => Quaternion.Euler(-deg, outward, 0f) * Vector3.up;
            person.Leg(1, right, new Vector3(.12f, 1f, .2f), Toes(tilt, 5f), Top(tilt, 5f));
            person.Leg(0, new Vector3(eye.x - .15f, eye.y + floor + .12f, hip.z + ahead - .05f), new Vector3(-.2f, 1f, .2f), Toes(38f, -8f), Top(38f, -8f)); // the dead pedal
            person.LookAt(Quaternion.Euler(lookPitch, eyeYaw, 0f) * Vector3.forward);
        }

        // ---------------------------------------------------------------- things in the hand
        void Props(string right)
        {
            Show(ref phone, "phone", right); Show(ref cup, "cup", right); Show(ref smoke, "smoke", right); if (right != "phone" && right != "cup" && right != "smoke") return;
            var h = shown[1]; var hold = h.Wrist + h.Fingers * person.PalmLength * (right == "smoke" ? 1.72f : .85f) + h.Palm * (right == "cup" ? .045f : .006f);
            if (right == "phone") { if (car.Phone != null) car.Phone.View.Lay(phone, person, h); }
            else if (right == "cup") { cup.transform.localPosition = hold; float k = Sip(); cup.transform.localRotation = Quaternion.Euler(-34f * k, 0f, 0f); }
            else { smoke.transform.localPosition = hold; smoke.transform.localRotation = Quaternion.FromToRotation(Vector3.up, (-h.Palm * -1f + Vector3.forward * .4f).normalized); }
        }
        void Show(ref GameObject g, string what, string right) { bool on = right == what; if (on && g == null) g = Person.Thing(what, person.transform); if (g != null && g.activeSelf != on) g.SetActive(on); }

        public string Status()
        {
            if (person == null || wheel == null) return "nobody in the seat (" + made + ")";
            float miss0 = (person.WristNow(0) - shown[0].Wrist).magnitude * scale, miss1 = (person.WristNow(1) - shown[1].Wrist).magnitude * scale;
            return System.FormattableString.Invariant($"hold={hold.Name} left={doing[0]} right={doing[1]} short of the mark by {miss0 * 100f:F1}/{miss1 * 100f:F1} cm; elbows {person.Elbow(0):F0}/{person.Elbow(1):F0} deg, seat {scoot * 100f:F0} cm nearer, upright {upright:F2}; rim {rim * wheel.lossyScale.x:F3} m turned {WheelTurn():F0}; scale {scale:F2}; fingertips {((person.Tip(1, "index") + person.Tip(1, "thumb")) / 2f - tipsAt) * 100f:F1} cm off, {(person.Tip(1, "index") - person.Tip(1, "thumb")).magnitude * 100f:F1} apart, leaning {stretch * 100f:F0}, moved {tipsOff[0] * 100f:F1}, learning {learn}; ") + person.Describe();
        }
    }
}
