using SurviveI95.World;
using UnityEngine;

namespace SurviveI95.Game
{
    /// <summary>
    /// The person at the register (10.8), one of the game's posed people: hands on the counter, eyes on whoever comes in,
    /// talking with a hand when they have something to say, and reading their phone when nobody's there. A model named
    /// People/clerk is used when there is one; until then somebody from the cast fills in, never the person you're driving as.
    /// </summary>
    [DefaultExecutionOrder(42)]
    public class StoreClerk : MonoBehaviour
    {
        PlayerCar car; RouteSite site; Person person; bool tried; float yaw, headYaw, headPitch, talk, phoneUp; GameObject phone;
        static readonly string[] Cast = { "walt", "carla", "eddie", "ray", "nico", "tee" };

        public void Init(PlayerCar owner, RouteSite at) { car = owner; site = at; }

        void Make()
        {
            tried = true; person = Person.Make("clerk", transform); int from = site.Row.id.Length;
            for (int i = 0; person == null && i < Cast.Length; i++) { string id = Cast[(from + i) % Cast.Length]; if (car.Life != null && car.Life.Who != null && car.Life.Who.id == id) continue; person = Person.Make(id, transform); }
            if (person == null) return; // the models live on the creator's PC only
            var p = site.Store; person.transform.localPosition = new Vector3(p.ClerkLat + site.Half, site.GroundY(p.ClerkS) - site.Origin.y + .075f, p.ClerkS); yaw = 180f; // facing the door side, along the lot
        }

        void LateUpdate()
        {
            if (!tried) Make(); if (person == null || Time.deltaTime <= 0f) return; float t = Time.time, dt = Time.deltaTime; var shop = car.Shop; var me = shop.Me;
            // Where whoever came in is, from here: the body turns some of the way, the head the rest.
            bool company = me != null && me.Indoors, talking = t < shop.ClerkUntil && shop.Here == site; float want = 180f, look = 0f, down = 4f;
            if (company) { float a = Mathf.Atan2(me.Lat - site.Store.ClerkLat, me.S - site.Store.ClerkS) * Mathf.Rad2Deg; float off = Mathf.DeltaAngle(180f, a); want = 180f + Mathf.Clamp(off * .55f, -50f, 50f); look = Mathf.Clamp(Mathf.DeltaAngle(yaw, a), -62f, 62f); down = 1f; }
            yaw = Mathf.LerpAngle(yaw, want, 1f - Mathf.Exp(-dt * 2.2f)); person.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            phoneUp = Mathf.MoveTowards(phoneUp, company || talking ? 0f : 1f, dt / .6f); float up = Mathf.SmoothStep(0f, 1f, phoneUp); if (up > .5f) { down = 30f; look = 4f; }
            headYaw = Mathf.Lerp(headYaw, look, 1f - Mathf.Exp(-dt * 4.5f)); headPitch = Mathf.Lerp(headPitch, down, 1f - Mathf.Exp(-dt * 4.5f)); talk = Mathf.MoveTowards(talk, talking ? 1f : 0f, dt / .35f);
            // Weight moves from one leg to the other, slowly; nobody stands still for a shift.
            float sway = Mathf.Sin(t * .42f + site.Row.id.Length), breathe = Mathf.Sin(t * 1.5f); var hips = new Vector3(.028f * sway, person.LegLength + person.AnkleHeight - .022f - .006f * Mathf.Abs(sway), 0f);
            person.Torso(hips, false, Quaternion.Euler(0f, 0f, 2.6f * sway), Quaternion.Euler(4f + breathe * .5f + up * 3f, headYaw * .18f, -2.2f * sway), Quaternion.Euler(headPitch, headYaw + (talking ? Mathf.Sin(t * 2.3f) * 3f : 0f), 1.4f * sway));
            for (int i = 0; i < 2; i++) { float s = i == 0 ? -1f : 1f; person.Leg(i, new Vector3(.115f * s, person.AnkleHeight, i == 0 ? .035f : -.03f), new Vector3(.12f * s, 0f, 1f), new Vector3(.24f * s, 0f, 1f), Vector3.up); }
            person.LookAt(Quaternion.Euler(headPitch * .8f, headYaw, 0f) * Vector3.forward);
            var eyes = person.Eyes;
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? -1f : 1f; var chest = person.Shoulder(i);
                // One hand resting on the counter, one hanging; the phone in the right when it's quiet.
                var hang = person.Reach(chest + new Vector3(.055f * s, -person.ArmLength * .985f, .05f), new Vector3(0f, -1f, .12f), new Vector3(-s, 0f, .1f), Person.Grip.Relaxed);
                var rest = i == 0 ? person.Reach(new Vector3(-.23f, 1.085f, .40f), new Vector3(.25f, -.12f, 1f), Vector3.down, Person.Grip.Relaxed, .02f, .6f) : hang;
                float beat = Mathf.Sin(t * 3.1f) * .5f + Mathf.Sin(t * 5.3f + 1f) * .3f; var say = person.Reach(chest + new Vector3(.02f * s, -.30f + .05f * beat, .33f), new Vector3(-.2f * s, .15f + .15f * beat, 1f), new Vector3(-.6f * s, .7f, 0f), Person.Grip.Relaxed);
                var hold = person.Reach(eyes + new Vector3(.05f, -.31f, .27f), new Vector3(-.35f, .85f, .35f), new Vector3(-.35f, .1f, -1f), Person.Grip.Phone);
                var h = i == 0 ? rest : Person.Hand.Lerp(Person.Hand.Lerp(rest, say, Mathf.SmoothStep(0f, 1f, talk)), hold, up); person.Arm(i, h, new Vector3(.45f * s, -1f, -.5f));
            }
            bool reading = up > .3f; if (reading && phone == null) phone = Person.Thing("phone", person.transform); if (phone != null) { if (phone.activeSelf != reading) phone.SetActive(reading); phone.transform.localPosition = person.WristNow(1) + new Vector3(-.03f, .1f, .015f); phone.transform.localRotation = Quaternion.Euler(28f, 0f, 0f); }
            person.Talking = talking; person.Mood = shop.Banned ? -.7f : talking ? .4f : company ? .25f : .05f; person.Expression(t, dt);
        }
    }
}
