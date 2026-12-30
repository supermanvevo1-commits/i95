using System.Linq;
using SurviveI95.Sim;
using UnityEngine;

namespace SurviveI95.Game
{
    /// <summary>
    /// The player on a motorcycle as a living body (7c.6): hands on the bars as they turn, throttle rolled, fingers out to the
    /// brake and clutch, a boot tapping the shifter, a foot down at a stop, head level and looking through the turn. A tucked
    /// racer on the sport bike, an upright one on the cruiser who rides one-handed when the road is easy. When the bike goes
    /// down physics takes over (RiderDoll) and this same body goes with it.
    /// </summary>
    [DefaultExecutionOrder(42)]
    public class BikeBody : MonoBehaviour
    {
        PlayerCar car; Person person; Transform on; Transform[] grips = new Transform[2], pegs = new Transform[2]; Transform stop; bool sport; Vector3 hip;
        float lean, foot, brake, clutch, throttle, yaw, pitch, easyAt, restUntil, rest, tap, lookAt, lookYaw, holding; int gear; GameObject phone;
        public Person Who => person;
        public bool Riding => person != null && person.gameObject.activeSelf;
        public void Init(PlayerCar owner) { car = owner; }

        void Make()
        {
            var rider = car.IsBike ? car.BikeRider : null; if (rider == on && (on == null || person != null)) return; if (rider == null && on == null && person == null) return;
            if (person != null) Destroy(person.gameObject); person = null; phone = null; holding = 0f; on = rider; if (on == null || car.BikeLean == null) return;
            var parts = car.BikeLean.GetComponentsInChildren<Transform>(true); Transform Part(string n) => parts.FirstOrDefault(t => t.name == n);
            grips[0] = Part("Grip_L"); grips[1] = Part("Grip_R"); pegs[0] = Part("Peg_L"); pegs[1] = Part("Peg_R"); stop = Part("StopFoot"); if (grips[0] == null || pegs[0] == null) return;
            sport = car.VehicleId == "motorcycle_sport"; person = Person.Make(sport ? "rider_sport" : "rider_cruiser", car.BikeLean); if (person == null) return;
            hip = car.BikeLean.InverseTransformPoint(on.position) - Vector3.right * car.RiderHang * .14f; person.OwnLight(false); easyAt = Time.time + 6f;
        }

        void LateUpdate()
        {
            Make(); if (person == null) return;
            // Thrown: the body stays, carried by the physics one, which isn't drawn.
            var fall = car.Thrown; if (fall != null && !car.InMenu && fall.Pelvis != null)
            {
                if (fall != falling) { falling = fall; fall.Unseen(); if (!person.gameObject.activeSelf) person.gameObject.SetActive(true); person.HideHead(false); person.StartFollowing(fall); holding = 0f; if (phone != null) phone.SetActive(false); }
                person.Follow(fall); return;
            }
            falling = null;
            bool riding = !car.Sim.Down && car.ThrownRider == null && !car.InMenu, off = car.OnFoot && !car.Sim.Down && car.ThrownRider == null; if (off) riding = false; /* you got off: nobody on it */ if (person.gameObject.activeSelf != riding) person.gameObject.SetActive(riding);
            foreach (var r in on.GetComponentsInChildren<Renderer>(true)) { bool seen = !riding && !off; if (r.enabled != seen) r.enabled = seen; } if (!riding || Time.deltaTime <= 0f) return;
            float dt = Time.deltaTime, t = Time.time, mph = Mathf.Abs(car.Sim.Speed) * DriveSim.MetersPerSecondToMph; var input = car.LastInput; float Ease(float rate) => 1f - Mathf.Exp(-dt * rate);
            person.HideHead(car.Cockpit && !car.LookingBack); lean = car.LeanShown; bool still = car.FootDown;
            throttle = Mathf.Lerp(throttle, input.Throttle, Ease(9f)); brake = Mathf.Lerp(brake, input.Brake > .03f ? 1f : 0f, Ease(14f)); clutch = Mathf.Lerp(clutch, still ? 1f : 0f, Ease(8f)); foot = Mathf.MoveTowards(foot, still ? 1f : 0f, dt / .32f);
            // A shift: the clutch in, the left toe up or down.
            int now = Gear(mph); if (now != gear) { gear = now; if (!still) tap = 1f; } tap = Mathf.MoveTowards(tap, 0f, dt / .34f); float shift = Mathf.Sin(tap * Mathf.PI);

            // One hand off when the road is easy: the cruiser rider rests it on the thigh, the racer on the tank.
            bool easy = mph > 25f && mph < 82f && Mathf.Abs(lean) < 7f && brake < .1f && Mathf.Abs(car.Sim.Steer) < .12f; if (!easy) { restUntil = 0f; easyAt = Mathf.Max(easyAt, t + 5f); } else if (t > easyAt) { restUntil = t + Random.Range(5f, sport ? 8f : 18f); easyAt = restUntil + Random.Range(12f, 40f); }
            rest = Mathf.MoveTowards(rest, t < restUntil ? 1f : 0f, dt / (easy ? .5f : .22f));

            // Stopped, a foot down: the right hand comes off the throttle and holds the phone up (M7e).
            holding = Mathf.MoveTowards(holding, car.HandBy == "phone" ? 1f : 0f, dt / .38f);

            // ---- trunk: forward over the tank or upright, down behind the screen with speed, off the inside in a turn
            float tuck = sport ? Mathf.Lerp(33f, 50f, Mathf.InverseLerp(45f, 110f, mph)) : Mathf.Lerp(2f, 9f, Mathf.InverseLerp(40f, 90f, mph)); if (still) tuck = sport ? 20f : 1f; tuckNow = Mathf.Lerp(tuckNow, tuck, Ease(3f));
            float dive = Mathf.Clamp(-car.Sim.LongAccel * .7f, -5f, 6f), hang = car.RiderHang, breathe = Mathf.Sin(t * 1.6f) * .5f, buffet = Mathf.InverseLerp(50f, 110f, mph) * (Mathf.PerlinNoise(t * 9f, 1f) - .5f) * 1.6f;
            if (t > lookAt) { lookAt = t + Random.Range(3f, 9f); lookYaw = Random.value < .55f ? 0f : (Random.value < .5f ? -38f : 38f); if (lookYaw != 0f) lookAt = t + .8f; }
            float wantYaw = Mathf.Clamp(lean * 1.0f, -38f, 38f) + (Mathf.Abs(lean) < 8f ? lookYaw : 0f), wantPitch = still ? 6f : 0f; if (Mathf.Abs(car.LookYaw) > 6f) { wantYaw = car.LookYaw; wantPitch = -car.LookPitch; }
            if (car.EyesOff > .05f) { wantYaw = Mathf.Lerp(wantYaw, car.EyesOffYaw * .7f, car.EyesOff); wantPitch = Mathf.Lerp(wantPitch, car.EyesOffPitch * .7f, car.EyesOff); }
            yaw = Mathf.Lerp(yaw, Mathf.Clamp(wantYaw, -75f, 75f), Ease(7f)); pitch = Mathf.Lerp(pitch, wantPitch, Ease(7f)); float level = lean * .45f; // the eyes stay nearer level than the bike
            bool inside = car.Cockpit && !car.LookingBack; // seen from their own eyes, the body hangs from the camera's place rather than the seat
            person.Torso((inside ? car.Eye : hip) + new Vector3(hang * .14f, 0f, 0f), inside, Quaternion.Euler(tuckNow * .55f, 0f, -hang * 6f), Quaternion.Euler(tuckNow * 1.1f + dive + breathe, hang * 8f, -hang * 14f + rest * -2f), Quaternion.Euler(pitch + tuckNow * .10f + buffet, yaw, level));

            // ---- legs: boots on the pegs, the inside knee out, the left one down when stopped
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? -1f : 1f; var peg = At(pegs[i]); var ankle = peg + (sport ? new Vector3(0f, .10f, -.12f) : new Vector3(0f, .05f, -.11f)); var toes = new Vector3(s * .12f, sport ? -.28f : .30f, 1f); if (i == 0) toes.y += shift * .22f; if (i == 1) toes.y -= brake * .16f; // the rear brake is under the right toe
                var top = new Vector3(0f, 1f, -toes.y); float open = Mathf.Max(0f, hang * s); var knee = new Vector3(s * ((sport ? .75f : .25f) + open * 1.6f), .6f, 1f);
                if (i == 0 && stop != null && foot > 0f) { float k = Mathf.SmoothStep(0f, 1f, foot); var down = At(stop); ankle = Vector3.Lerp(ankle, down, k) + new Vector3(-.07f, .03f, 0f) * Mathf.Sin(k * Mathf.PI); toes = Vector3.Slerp(toes.normalized, new Vector3(-.12f, 0f, 1f), k); top = Vector3.Slerp(top.normalized, Vector3.up, k); knee = Vector3.Lerp(knee, new Vector3(-.25f, 0f, 1f), k); }
                person.Leg(i, ankle, knee, toes, top);
            }
            // ---- hands: they go with the bars; the right rolls the throttle
            var frontTurn = car.BikeFront != null ? Quaternion.Inverse(car.BikeLean.rotation) * car.BikeFront.rotation * restTurn() : Quaternion.identity;
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? -1f : 1f; float roll = i == 1 ? -26f * throttle + 6f : 0f; var spin = frontTurn * Quaternion.Euler(roll, 0f, 0f); var g = new Person.Grip(60f, 62f, 64f, 64f, 30f, 28f);
                float lever = i == 1 ? brake : Mathf.Max(clutch, shift); g.Index = Mathf.Lerp(g.Index, 34f, lever); g.Middle = Mathf.Lerp(g.Middle, 38f, lever); if (sport && i == 1 && lever < .1f) g.Index = 40f; // one finger always near the brake
                var h = person.Reach(At(grips[i]), spin * new Vector3(-s * .06f, .30f, .95f), spin * new Vector3(0f, -.93f, .37f), g, .034f);
                if (i == 0 && rest > 0f) { float k = Mathf.SmoothStep(0f, 1f, rest); var knee = person.Bone("calf_l"); var thigh = Vector3.Lerp(person.Hips, person.transform.InverseTransformPoint(knee.position), sport ? .55f : .7f) + new Vector3(-.02f, .10f, 0f); var idle = person.Reach(thigh, new Vector3(.1f, -.25f, 1f), new Vector3(.25f, -1f, -.2f), Person.Grip.Relaxed, .02f, .7f); h = Person.Hand.Lerp(h, idle, k); h.Wrist += new Vector3(-.05f, .05f, -.02f) * Mathf.Sin(k * Mathf.PI); }
                var elbow = new Vector3(s * (sport ? .8f : .7f), -1f, -.2f);
                if (i == 1 && holding > 0f) { float k = Mathf.SmoothStep(0f, 1f, holding); h = Person.Hand.Lerp(h, PhoneView.Grasp(person, (inside ? car.Eye : person.Eyes) + new Vector3(.10f, -.225f, .345f)), k); h.Wrist += new Vector3(.02f, .02f, -.05f) * Mathf.Sin(k * Mathf.PI); elbow = Vector3.Lerp(elbow, new Vector3(.42f, -1f, -.45f), k); right = h; }
                person.Arm(i, h, elbow);
            }
            bool shown = holding > .3f; if (shown && phone == null) phone = Person.Thing("phone", person.transform); if (phone != null && phone.activeSelf != shown) phone.SetActive(shown); if (shown && car.Phone != null) car.Phone.View.Lay(phone, person, right);
            person.LookAt(Quaternion.Euler(pitch, yaw, 0f) * Vector3.forward);
        }
        float tuckNow; RiderDoll falling; Person.Hand right;
        Quaternion frontRest; bool haveRest; Transform restOf;
        // The front end's turn alone, without the way it was built.
        Quaternion restTurn() { if (!haveRest || restOf != car.BikeFront) { restOf = car.BikeFront; haveRest = true; frontRest = Quaternion.Inverse(car.BikeFrontRest); } return frontRest; }
        Vector3 At(Transform t) => person.transform.InverseTransformPoint(t.position);
        static int Gear(float mph) => mph < 18f ? 1 : mph < 32f ? 2 : mph < 46f ? 3 : mph < 60f ? 4 : mph < 74f ? 5 : 6;

        public string Status()
        {
            if (person == null) return "nobody on a bike"; string miss = "";
            for (int i = 0; i < 2; i++) miss += System.FormattableString.Invariant($"{(person.WristNow(i) - At(grips[i])).magnitude * 100f:F0} cm ");
            return System.FormattableString.Invariant($"rider {person.Id}: riding={Riding} wrists from grips {miss}lean {lean:F0} hang {car.RiderHang:F2} foot down {foot:F1} one hand off {rest:F1} phone in hand {holding:F1} tuck {tuckNow:F0}; ") + person.Describe();
        }
    }
}
