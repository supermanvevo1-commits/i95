using SurviveI95.Sim;
using UnityEngine;

namespace SurviveI95.Game
{
    /// <summary>
    /// The person beside you (7c.4): the trip's partner in the passenger seat. They talk with their hands when they have a
    /// line, look at whoever is talking, text, watch the road or the window, and grab hold when the driving scares them.
    /// </summary>
    [DefaultExecutionOrder(41)]
    public class PassengerBody : MonoBehaviour
    {
        PlayerCar car; Person person; string made = ""; string doing = "ride", was = "ride"; float changed, until, headYaw, headPitch, scare, chestLean; GameObject phone;
        readonly Person.Hand[] shown = new Person.Hand[2], from = new Person.Hand[2]; int tapped;
        /// <summary>Tests: what they're doing (ride, text, talk, window, door, brace, sleep), or empty for their own mind.</summary>
        public static string Test = "";
        public Person Who => person;
        public void Init(PlayerCar owner) { car = owner; Test = ""; }

        void LateUpdate()
        {
            bool aboard = !car.InMenu && !car.IsBike && car.Trip != null && car.Trip.Plan != null && !car.Trip.Hold;
            string key = aboard ? car.VehicleId : "";
            if (key != made)
            {
                made = key; if (person != null) { Destroy(person.gameObject); person = null; phone = null; }
                if (aboard) { person = Person.Make(car.Trip.Plan.partner.ToLowerInvariant(), car.transform); if (person != null) { person.transform.localScale = Vector3.one * Mathf.Clamp(.735f / person.EyeOverHips, .93f, 1.07f); person.OwnLight(true); changed = -9f; } }
            }
            if (person == null || Time.deltaTime <= 0f) return;
            float dt = Time.deltaTime, t = Time.time, mph = Mathf.Abs(car.Sim.Speed) * DriveSim.MetersPerSecondToMph; var sim = car.Sim;
            car.BodyPose(out var at, out var turn); person.transform.localPosition = at; person.transform.localRotation = turn;

            // ---- what they're doing
            float fright = Mathf.Max(sim.LongAccel < -5.5f ? 1f : 0f, Mathf.Abs(sim.LateralAccel) > 5.5f && mph > 25f ? 1f : 0f, mph > 100f ? .8f : 0f, sim.HitWall || sim.Sliding ? 1f : 0f);
            scare = fright > .5f ? 1f : Mathf.MoveTowards(scare, 0f, dt / 1.6f);
            bool talking = t < car.Trip.LineUntil && car.Trip.Speaker == car.Trip.Plan.partner, spokenTo = t < car.Trip.LineUntil && !talking;
            string want = doing;
            if (Test != "") want = Test;
            else if (scare > .05f) want = "brace";
            else if (talking) want = "talk";
            else if (doing == "brace" || doing == "talk" || t > until) { float r = Random.value; want = r < .34f ? "text" : r < .56f ? "window" : r < .78f ? "ride" : "door"; until = t + Random.Range(12f, 40f); }
            if (want != doing) { was = doing; doing = want; changed = t; for (int i = 0; i < 2; i++) from[i] = shown[i]; }

            // ---- where they look (yaw: left is the driver)
            float yaw = 0f, pitch = 3f;
            switch (doing)
            {
                case "talk": { bool glance = Mathf.Repeat(t, 4.2f) < 2.6f; yaw = glance ? -58f : -6f; pitch = 2f; break; }
                case "text": yaw = 3f; pitch = Mathf.Repeat(t, 9f) < 7.6f ? 34f : 3f; break;
                case "window": yaw = 62f + 8f * Mathf.Sin(t * .5f); pitch = 1f; break;
                case "door": yaw = 26f * Mathf.Sin(t * .31f); break;
                case "brace": yaw = Mathf.Clamp(sim.Steer * 40f, -25f, 25f); pitch = 0f; break;
                case "sleep": yaw = 24f; pitch = 24f; break;
                default: yaw = 14f * Mathf.Sin(t * .37f) + (Mathf.PerlinNoise(t * .25f, 4f) > .72f ? 40f : 0f); break;
            }
            if (spokenTo && doing != "brace") { yaw = -55f; pitch = 2f; }
            headYaw = Mathf.Lerp(headYaw, yaw * .78f, 1f - Mathf.Exp(-dt * 6f)); headPitch = Mathf.Lerp(headPitch, pitch * .75f, 1f - Mathf.Exp(-dt * 6f)); chestLean = Mathf.Lerp(chestLean, Mathf.Clamp(-sim.LongAccel * .8f, -4f, 9f), 1f - Mathf.Exp(-dt * 5f));

            var eye = car.Eye; eye.x = -eye.x; eye.z -= .07f; eye.y -= .015f; // the other seat, a notch further back
            float roll = Mathf.Clamp(-sim.LateralAccel * .7f, -6f, 6f), breathe = Mathf.Sin(t * 1.4f + 1f) * .4f;
            person.Torso(eye2(eye), true, Quaternion.Euler(-25f, 0f, 0f), Quaternion.Euler(-17f + breathe + chestLean * .5f, headYaw * .15f, roll), Quaternion.Euler(headPitch, headYaw, roll * .4f + (doing == "sleep" ? -9f : 0f)));
            person.Glow.transform.localPosition = person.Eyes + new Vector3(-.3f, .12f, .6f); person.Glow.intensity = Mathf.Lerp(.42f, .05f, car.Night);
            // Feet on the floor, one a little further out.
            var hips = person.Hips; float floor = eye.y - .885f + person.AnkleHeight * .9f; for (int i = 0; i < 2; i++) { float s = i == 0 ? -1f : 1f; person.Leg(i, new Vector3(eye.x + .11f * s, floor + .02f, hips.z + (i == 0 ? .66f : .72f)), new Vector3(.16f * s, 1f, .2f), new Vector3(.12f * s, .12f, 1f), Vector3.up); }
            person.LookAt(Quaternion.Euler(pitch, yaw, 0f) * Vector3.forward);

            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - changed) / (doing == "brace" ? .16f : .5f)));
            for (int i = 0; i < 2; i++) { var to = Hand(i, eye, t); var h = k >= 1f ? to : Person.Hand.Lerp(from[i], to, k); shown[i] = h; person.Arm(i, h, new Vector3(i == 0 ? -.5f : .5f, -1f, -.4f)); }
            bool texting = doing == "text"; if (texting && phone == null) phone = Person.Thing("phone", person.transform); if (phone != null) { if (phone.activeSelf != texting) phone.SetActive(texting); if (texting) { var mid = (shown[0].Wrist + shown[1].Wrist) / 2f + (shown[0].Fingers + shown[1].Fingers) * .5f * person.PalmLength * 1.0f + shown[1].Palm * .03f; phone.transform.localPosition = mid; phone.transform.localRotation = Quaternion.LookRotation(mid - person.Eyes, Vector3.up); } }
            person.Talking = talking; person.Lids = doing == "sleep" ? 1f : 0f; person.Mood = scare > .3f ? -.9f : talking ? .45f : doing == "text" ? .2f : .1f; person.Face("wide", scare); person.Expression(t, dt);
        }

        Vector3 eye2(Vector3 p) => person.transform.InverseTransformPoint(car.BodySpace.MultiplyPoint3x4(p));
        Person.Hand Hand(int side, Vector3 eye, float t)
        {
            float s = side == 0 ? -1f : 1f; var e = eye2(eye); var hip = person.Hips; var lap = person.Reach(hip + new Vector3(.085f * s, .115f, .28f), new Vector3(-.3f * s, -.08f, 1f), new Vector3(-.1f * s, -1f, -.1f), Person.Grip.Relaxed, .015f, .6f);
            switch (doing)
            {
                case "text": // both thumbs
                { float tap = Mathf.Max(0f, Mathf.Sin(t * 17f + side * 2f)) * (Mathf.PerlinNoise(t * .9f, 6f) > .42f ? 1f : 0f); var g = Person.Grip.Phone; g.Thumb = 10f + 22f * tap; g.Oppose = 48f; return person.Reach(e + new Vector3(.028f * s, -.33f, .30f), new Vector3(-.42f * s, .75f, .5f), new Vector3(-.45f * s, .3f, -.85f), g, .02f, .95f); }
                case "talk":
                {
                    // The hands keep time with the words: wide, together, one counting off, one pointing up the road.
                    int beat = Mathf.FloorToInt(t / 1.3f); float u = Mathf.SmoothStep(0f, 1f, Mathf.Repeat(t, 1.3f) / .45f); Vector3 A = Spot(beat - 1, s), B = Spot(beat, s); var p = Vector3.Lerp(A, B, u) + new Vector3(0f, Mathf.Sin(t * 9f) * .008f, 0f);
                    if (side == 0 && beat % 5 < 2) return lap; bool point = beat % 7 == 3 && side == 1; return person.Reach(e + p, new Vector3(-.35f * s, .4f + .15f * Mathf.Sin(t * 3f), 1f), new Vector3(-.75f * s, point ? -.6f : .65f, -.2f), point ? Person.Grip.Point : Person.Grip.Relaxed);
                }
                case "brace": return side == 1 ? person.Reach(e + new Vector3(.24f, .10f, .17f), new Vector3(-.25f, .95f, .25f), new Vector3(.8f, .1f, .5f), Person.Grip.Fist, .02f, .9f) : person.Reach(e + new Vector3(-.1f, -.30f, .56f), new Vector3(.1f, .75f, .6f), new Vector3(0f, -.35f, 1f), Person.Grip.Flat, .02f, .6f); // the handle over the door, and the dashboard
                case "door": case "window": return side == 1 ? person.Reach(e + new Vector3(.25f, -.41f, .20f), new Vector3(-.25f, -.1f, 1f), new Vector3(-.15f, -1f, 0f), Person.Grip.Relaxed) : lap;
                default: return lap;
            }
        }
        static Vector3 Spot(int beat, float s) { float h = Mathf.Repeat(beat * .618f, 1f), w = Mathf.Repeat(beat * .381f + .2f, 1f); return new Vector3((.07f + .15f * w) * s, -.36f + .13f * h, .33f + .06f * w); }

        public string Status() => person == null ? "nobody in the passenger seat" : $"passenger {person.Id}: {doing} (was {was}), scare {scare:F1}";
    }
}
