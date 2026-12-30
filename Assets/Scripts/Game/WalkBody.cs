using SurviveI95.Sim;
using SurviveI95.World;
using UnityEngine;

namespace SurviveI95.Game
{
    /// <summary>
    /// You, out of the car (2026-12-30): the driver's own body getting out, walking the lot and the store, the basket on the right
    /// arm, the left hand going to whatever you take. Seen over the shoulder, or with V through their eyes, where the arms are the
    /// same arms. Posed like everyone else at a station (Bystander); only the hands are told what to do here.
    /// </summary>
    public class WalkBody : MonoBehaviour
    {
        PlayerCar car; Person person; Bystander pose; string made = ""; bool calm; float camYaw, camPitch, yawRate, pitchRate; Vector3 camEye, eyeRate, eyeOn, onRate; float facing, turnRate; bool fresh = true, follow; float aside, lean, back = 1.5f, grabAt = -9f, near; Vector3 grabFrom; int grabGood = -1; bool grabbed; Vector3 leftNow; GameObject inHand;
        public const float OutTime = 2.5f, InTime = 2.3f, GrabTime = .52f;
        /// <summary>Over the shoulder, or through their eyes. Remembered.</summary>
        public static bool Behind { get => PlayerPrefs.GetInt("footBehind", 1) == 1; set => PlayerPrefs.SetInt("footBehind", value ? 1 : 0); }
        /// <summary>Getting out (0 to 1, then done) and getting in.</summary>
        public float Out { get; private set; } = 1f; public float In { get; private set; }
        public bool Busy => Out < 1f || In > 0f;
        public Person Who => person; OnFoot me => on ? car.Shop.Me : null; bool on; 
        /// <summary>Where the right hand is, for the basket: false when it isn't carrying one.</summary>
        public bool Carrying; public Vector3 BasketGrip { get; private set; } public float Facing { get; private set; }

        void Awake() { car = GetComponent<PlayerCar>(); }

        // ---------------------------------------------------------------- the car door
        Vector3 stand, filmFrom; float blend = 1f, approachAt = -1f; readonly System.Collections.Generic.List<Vector2> way = new System.Collections.Generic.List<Vector2>(); Vector3 camAt; Quaternion camTurn;
        /// <summary>Walking itself round to the driver's door.</summary>
        public bool Approaching => way.Count > 0;
        float Skin => -car.Sim.HalfWidth;
        /// <summary>Where someone stands who has just shut the door behind them: beside the car, a step back from the seat (the car's own space).</summary>
        Vector3 Beside => new Vector3(Skin - .42f, 0f, car.Eye.z - .62f);
        Vector2 Lot(Vector3 inCar) { car.Shop.Here.ToLot(car.transform.TransformPoint(inCar), out float s, out float lat); return new Vector2(s, lat); }

        public void Begin(OnFoot from)
        {
            fresh = true; calm = false; on = true; In = 0f; doorShut = false; back = 2.2f; blend = 1f; way.Clear(); approachAt = -1f; Make(); if (car.Door == null) { Out = 1f; return; } // off a motorcycle you just step
            stand = Beside; var at = Lot(stand); if (OnFoot.Blocked(from.Site, car.Sim, at.x, at.y)) { stand = car.transform.InverseTransformPoint(from.Site.World(from.S, from.Lat)); stand.y = 0f; if (stand.x > Skin - .2f) { Out = 1f; return; } } else { from.S = at.x; from.Lat = at.y; } // no room by the driver's door: out on the other side, without the show
            Out = 0f; Film();
        }
        /// <summary>To the driver's door, then in. False if that has already begun.</summary>
        public bool Leave()
        {
            if (In > 0f || Approaching || Busy) return false; doorShut = false; if (car.Door == null) { In = 1f; return true; } stand = Beside; float half = car.Sim.HalfLength + .45f, side = car.Sim.HalfWidth + .45f, mid = -car.Sim.BodyBehind; var here = car.transform.InverseTransformPoint(me.Site.World(me.S, me.Lat));
            if (here.x > Skin) { float end = here.z > mid ? mid + half : mid - half; if (here.x > -Skin - .1f) way.Add(Lot(new Vector3(side, 0f, end))); way.Add(Lot(new Vector3(-side, 0f, end))); } way.Add(Lot(stand)); approachAt = Time.time; return true;
        }
        /// <summary>While walking to the door: which way to turn and go. Starts getting in once there.</summary>
        public bool Approach(OnFoot foot, float dt, ref float ahead)
        {
            if (!Approaching) return false; var goal = way[0]; float ds = goal.x - foot.S, dl = goal.y - foot.Lat, d = Mathf.Sqrt(ds * ds + dl * dl); bool late = Time.time - approachAt > 5f;
            if (d < .22f || late) { if (way.Count > 1 && !late) { way.RemoveAt(0); return true; } way.Clear(); foot.S = Lot(stand).x; foot.Lat = Lot(stand).y; foot.Yaw = car.Sim.Theta * Mathf.Rad2Deg; foot.Pitch = -4f; In = .001f; Film(); DoorSound?.Invoke(false); ahead = 0f; return true; }
            float a = Mathf.Atan2(dl, ds) * Mathf.Rad2Deg; foot.Yaw = Mathf.MoveTowardsAngle(foot.Yaw, a, dt * 420f); ahead = Mathf.Abs(Mathf.DeltaAngle(foot.Yaw, a)) < 50f ? 1f : .2f; return true;
        }

        // The camera for it: the first place with a clear view of the door, from behind and to the side, as far as the pumps let it.
        void Film()
        {
            var site = car.Shop.Here; var look = new Vector3(Skin, 1.0f, car.Eye.z + .15f); blend = 0f; var pump = car.Shop.Pump != null; /* between the car and the island there is only a walkway: look along it */ Vector3[] tries = { pump ? new Vector3(Skin - .62f, 1.62f, car.Eye.z - 2.9f) : new Vector3(Skin - 2.3f, 1.75f, car.Eye.z - 2.7f), pump ? new Vector3(Skin - .62f, 1.6f, car.Eye.z + 3.3f) : new Vector3(Skin - 1.9f, 1.7f, car.Eye.z - 3.0f), new Vector3(Skin - 2.3f, 1.75f, car.Eye.z - 2.7f), new Vector3(Skin - 1.4f, 1.7f, car.Eye.z - 3.1f), new Vector3(Skin - 2.4f, 1.7f, car.Eye.z + 3.0f), new Vector3(Skin - .8f, 1.8f, car.Eye.z - 3.4f), new Vector3(Skin - 1.0f, 1.8f, car.Eye.z + 4f), new Vector3(.9f, 2.5f, car.Eye.z - 3.2f) }; float tall = car.Eye.y > 2f ? 1.7f : 1f; filmFrom = tries[tries.Length - 1];
            foreach (var t in tries) { var c = new Vector3(Skin + (t.x - Skin) * tall, t.y * (tall > 1f ? 1.25f : 1f), car.Eye.z + (t.z - car.Eye.z) * tall); bool clear = true; for (float k = 0f; k < .86f && clear; k += .06f) clear = !Walled(site, car.transform.TransformPoint(Vector3.Lerp(c, look, k)), true); if (clear) { filmFrom = c; break; } }
        }

        /// <summary>Tests: held at this point of getting out.</summary>
        public static float TestAt = -1f;
        static float S(float a, float b, float t) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - a) / (b - a)));
        static Vector3 Arc(Vector3 a, Vector3 b, float k, float up) => Vector3.Lerp(a, b, k) + Vector3.up * (up * Mathf.Sin(k * Mathf.PI));

        /// <summary>
        /// From the seat to standing beside the shut door, by t from 0 to 1; getting in is the same thing backwards. The door is pushed
        /// open, the body turns on the seat, one foot and then the other finds the ground, the head goes under the roof, a step back
        /// and the hand shuts the door. In the car's own space, which is the person's while it lasts.
        /// </summary>
        void Dance(float t, float dt)
        {
            var door = car.Door; door.Open = S(.03f, .20f, t) * (1f - S(.73f, .87f, t)); var E = car.Eye; float ankle = person.AnkleHeight, up = person.LegLength + ankle - .025f; float k1 = S(.13f, .36f, t), k2 = S(.36f, .58f, t), k3 = S(.60f, .78f, t);
            person.transform.SetPositionAndRotation(car.transform.position, car.transform.rotation);
            Vector3 seat = new Vector3(E.x, E.y - person.EyeOverHips * .97f, E.z - .17f), sill = new Vector3(Skin + .14f, seat.y + .015f, E.z - .06f), high = new Vector3(Skin - .36f, up, E.z - .05f), end = new Vector3(stand.x, up, stand.z);
            var hip = Vector3.Lerp(Vector3.Lerp(seat, sill, k1), new Vector3(high.x, Mathf.Lerp(sill.y, high.y, Mathf.Pow(k2, 1.35f)), high.z), k2); hip = Vector3.Lerp(hip, end, k3); hip.y -= .025f * Mathf.Sin(k3 * Mathf.PI);
            float yaw = Mathf.Lerp(Mathf.Lerp(Mathf.Lerp(0f, -80f, k1), -52f, k2), 0f, k3), bend = Mathf.Lerp(Mathf.Lerp(-12f, 20f, k1), 3f, k2) + 27f * Mathf.Sin(k2 * Mathf.PI); var turn = Quaternion.Euler(0f, yaw, 0f); var shutting = S(.64f, .74f, t) * (1f - S(.87f, .96f, t));
            person.Torso(hip, false, Quaternion.Euler(0f, yaw * .96f, 0f) * Quaternion.Euler(Mathf.Lerp(-18f, 0f, Mathf.Max(k1 * .6f, k2)), 0f, 0f), turn * Quaternion.Euler(bend, 14f * shutting, 0f), Quaternion.Euler(0f, yaw + Mathf.Lerp(-16f * S(.04f, .16f, t), 0f, k2) - 14f * shutting, 0f) * Quaternion.Euler(bend * .45f + 9f * k1 * (1f - k3) + 6f * shutting, 0f, 0f));
            // Feet: the left goes out first, the right follows it over the sill; then the step back.
            float floor = E.y - .765f; Vector3 pedalL = new Vector3(E.x - .15f, floor, seat.z + .75f), pedalR = new Vector3(E.x + .10f, floor, seat.z + .77f), outL = new Vector3(Skin - .44f, ankle, E.z + .20f), outR = new Vector3(Skin - .30f, ankle, E.z - .08f), endL = new Vector3(stand.x - .115f, ankle, stand.z + .04f), endR = new Vector3(stand.x + .115f, ankle, stand.z - .03f);
            float l1 = S(.17f, .33f, t), r1 = S(.28f, .45f, t), l2 = S(.61f, .70f, t), r2 = S(.68f, .78f, t); var L = Arc(Arc(pedalL, outL, l1, .17f), endL, l2, .07f); var R = Arc(Arc(pedalR, outR, r1, .22f), endR, r2, .07f); float fl = Mathf.Lerp(Mathf.Lerp(0f, -78f, l1), 0f, l2) - 8f, fr = Mathf.Lerp(Mathf.Lerp(0f, -70f, r1), 0f, r2) + 8f;
            void Foot(int i, Vector3 a, float way, float flat) { var q = Quaternion.Euler(-Mathf.Lerp(38f, 0f, flat), way, 0f); person.Leg(i, a, Quaternion.Euler(0f, (yaw + way) * .5f, 0f) * new Vector3(i == 0 ? -.12f : .12f, Mathf.Lerp(.9f, .1f, k2), 1f), q * Vector3.forward, q * Vector3.up); } Foot(0, L, fl, l1); Foot(1, R, fr, r1);
            person.LookAt(Quaternion.Euler(8f, yaw, 0f) * Vector3.forward);

            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? -1f : 1f; var sh = person.Shoulder(i); var hang = person.Reach(sh + turn * new Vector3(.06f * s, -person.ArmLength * .97f, .05f), turn * new Vector3(0f, -1f, .14f), turn * new Vector3(-s, 0f, .1f), Person.Grip.Relaxed); Person.Hand h;
                Person.Hand On(Vector3 at, Vector3 palm, Person.Grip g) { var w = at - sh; if (w.magnitude > person.ArmLength * 1.10f) at = sh + w.normalized * person.ArmLength * 1.10f; return person.Reach(at, w.normalized + Vector3.up * .25f, palm, g, .02f, .95f); }
                if (i == 0)
                {
                    // On the wheel, then the door's pull, pushing it away; last, the flat of the hand on its edge until it shuts.
                    var wheel = On(E + new Vector3(-.16f, -.33f, .47f), new Vector3(.3f, -.5f, .8f), Person.Grip.Rim); var pull = On(door.Inside(car.transform), new Vector3(-1f, 0f, .1f), Person.Grip.Loose); var edge = On(door.Edge(car.transform, 1.0f), new Vector3(.75f, 0f, .65f), Person.Grip.Flat);
                    h = Person.Hand.Lerp(wheel, pull, S(.0f, .05f, t)); h = Person.Hand.Lerp(h, On(hip + turn * new Vector3(-.24f, .06f, .34f), Vector3.down, Person.Grip.Relaxed), S(.20f, .30f, t)); h = Person.Hand.Lerp(h, hang, k2); h = Person.Hand.Lerp(h, edge, shutting);
                }
                else { var wheel = On(E + new Vector3(.16f, -.33f, .47f), new Vector3(-.3f, -.5f, .8f), Person.Grip.Rim); h = Person.Hand.Lerp(wheel, On(hip + turn * new Vector3(.27f, .02f, .05f), Vector3.down, Person.Grip.Flat), S(.10f, .24f, t)); h = Person.Hand.Lerp(h, On(new Vector3(Skin + .10f, E.y + .02f, E.z - .12f), Vector3.right, Person.Grip.Loose), S(.32f, .42f, t)); h = Person.Hand.Lerp(h, hang, S(.48f, .60f, t)); }
                person.Arm(i, h, turn * new Vector3(.42f * s, -1f, -.5f));
            }
            person.Mood = .1f; person.Expression(Time.time, dt);
        }

        public void End() { on = false; Out = 1f; In = 0f; way.Clear(); if (car.Door != null) car.Door.Open = 0f; Carrying = false; if (person != null) person.gameObject.SetActive(false); if (inHand != null) Destroy(inHand); grabGood = -1; }

        void Make()
        {
            string want = DriverBody.TestBody != "" ? DriverBody.TestBody : car.Life != null && car.Life.Who != null ? car.Life.Who.id : "nico"; if (want == made && person != null) { person.gameObject.SetActive(true); return; }
            if (person != null) Destroy(person.gameObject); made = want; var root = new GameObject("Walker"); person = Person.Make(want, root.transform); if (person == null) { Destroy(root); return; } person.transform.SetParent(null, true); Destroy(root); pose = new Bystander(person, 3.1f) { Hands = Hand };
        }
        void OnDestroy() { if (person != null) Destroy(person.gameObject); }

        /// <summary>The left hand goes and gets it. at: the thing's middle, in the world.</summary>
        public void Grab(Vector3 at, int good, Mesh shape, Material mat)
        {
            grabAt = Time.time; grabFrom = at; grabGood = good; grabbed = false; if (inHand != null) Destroy(inHand); if (shape == null) return; inHand = new GameObject("InHand"); inHand.AddComponent<MeshFilter>().sharedMesh = shape; inHand.AddComponent<MeshRenderer>().sharedMaterial = mat; inHand.SetActive(false);
        }
        /// <summary>Something out of the basket and onto the counter, there.</summary>
        public void Lay(Vector3 at) { layAt = Time.time; layTo = at; } float layAt = -9f; Vector3 layTo;
        /// <summary>Something near enough to reach for, or null: the free hand comes up toward it.</summary>
        public Vector3? Wants; bool doorShut; public System.Action<bool> DoorSound;

        void LateUpdate()
        {
            if (me == null || person == null || pose == null) return; float dt = Time.deltaTime; if (dt <= 0f) return; var shop = car.Shop; var site = shop.Here; if (site == null) return;
            if (TestAt >= 0f) Out = Mathf.Min(.999f, TestAt); else if (Out < 1f) Out = Mathf.Min(1f, Out + dt / OutTime); if (In > 0f) In = Mathf.Min(1f, In + dt / InTime); if (!doorShut && (Out > .86f && Out < 1f || In > .965f)) { doorShut = true; DoorSound?.Invoke(true); }
            if (Busy && car.Door != null) { person.HideHead(false); Facing = me.Yaw; Dance(In > 0f ? 1f - In : Out, dt); if (Out >= 1f && In <= 0f) { Out = 1f; car.Door.Open = 0f; } return; }
            // Over the shoulder the body goes the way it walks, not the way you look, and takes a moment to come round; standing, it lets you look about and only turns when you've looked well past its shoulder, or at something to take.
            bool own = !Behind; if (own || fresh) { facing = me.Yaw; turnRate = 0f; fresh = false; } else { bool atThing = Wants != null || shop.Ringing || aside > .5f || car.Shop.Wild.Petting; float to = facing; if (me.Speed > .25f) to = me.Heading; else if (atThing || Mathf.Abs(Mathf.DeltaAngle(facing, me.Yaw)) > 62f) follow = true; if (me.Speed <= .25f && follow) { to = me.Yaw; if (Mathf.Abs(Mathf.DeltaAngle(facing, me.Yaw)) < 6f && !atThing) follow = false; } facing = Mathf.SmoothDampAngle(facing, to, ref turnRate, me.Speed > .25f ? .14f : .22f, 420f, dt); }
            float face = facing; Facing = face; float up = me.Indoors ? .075f : me.Lat > site.Store.FrontLat - 2f && Mathf.Abs(me.S - site.Store.DoorS) < StorePlan.Long / 2f ? .1f : .045f;
            bool eyes = !Behind && !Busy; person.HideHead(eyes); float set = eyes ? .10f : 0f, a0 = me.Yaw * Mathf.Deg2Rad; var at = site.World(me.S - Mathf.Cos(a0) * set, me.Lat - Mathf.Sin(a0) * set, up); person.transform.SetPositionAndRotation(at, Quaternion.LookRotation(site.Along, Vector3.up) * Quaternion.Euler(0f, face, 0f));
            var act = shop.Pumping ? Act.Pump : shop.Ringing ? Act.Stand : Act.Walk; near = Mathf.Lerp(near, Wants != null && Time.time - grabAt > GrabTime ? 1f : 0f, 1f - Mathf.Exp(-dt * 6f)); if (Wants is Vector3 w) wanted = w;
            pose.Crouch = Mathf.Lerp(pose.Crouch, car.Shop.Wild.Petting ? 1f : 0f, 1f - Mathf.Exp(-dt * 6f)); float glance = eyes ? 0f : Mathf.Clamp(Mathf.DeltaAngle(facing, me.Yaw), -62f, 62f) * (me.Speed > .25f ? .5f : 1f); pose.Pose(act, Busy ? 0f : me.Speed, me.Walked, shop.Pumping ? 60f : glance, eyes ? 4f : -me.Pitch * .6f, false, shop.Visit != null && shop.Visit.Bag.Count > 0 && !Carrying, false, Time.time, dt);
            BasketGrip = person.transform.TransformPoint(person.WristNow(1) + new Vector3(0f, -.055f, .035f));
            if (inHand != null) { float t = Time.time - grabAt; if (t > GrabTime) { Destroy(inHand); inHand = null; grabGood = -1; } else if (t > GrabTime * .36f) { if (!inHand.activeSelf) inHand.SetActive(true); var g = StoreVisit.Goods[grabGood]; inHand.transform.SetPositionAndRotation(person.transform.TransformPoint(person.WristNow(0)) + person.HandWay(0) * .11f - Vector3.up * (g.h * .45f), Quaternion.LookRotation(person.transform.forward) * Quaternion.Euler(0f, -12f, 0f)); } }
        }
        Vector3 wanted;

        Person.Hand Hand(int side, Person.Hand was)
        {
            var eyes = person.Eyes; float pitch = me != null ? Mathf.Clamp(-me.Pitch, -20f, 40f) : 0f; bool own = !Behind && !Busy;
            if (side == 1 && car.Shop.Wild.Under is Vector3 fur) { var to = person.transform.InverseTransformPoint(fur); return person.Reach(to, new Vector3(-.1f, -.55f, 1f), Vector3.down, Person.Grip.Relaxed, .02f, .8f); }
            if (side == 1)
            {
                if (!Carrying) return was;
                // The basket's handle in a closed hand, the elbow bent so it rides clear of the leg; a little higher when it's your own eyes looking down at it.
                var hold = own ? eyes + new Vector3(.27f, -.335f, .37f) : person.Shoulder(1) + new Vector3(.10f, -.40f, .26f); return person.Reach(hold, new Vector3(-.10f, -.55f, .9f), new Vector3(-.75f, -.45f, -.2f), new Person.Grip(74f, 62f, 40f), .018f, .95f);
            }
            float t = (Time.time - grabAt) / GrabTime; var chest = person.Shoulder(0);
            if (t >= 0f && t < 1f)
            {
                // Out to the shelf, back, and down into the basket.
                var thing = person.transform.InverseTransformPoint(grabFrom); var way = (thing - chest).normalized; if ((thing - chest).magnitude > person.ArmLength * 1.12f) thing = chest + way * person.ArmLength * 1.12f; var basket = Carrying ? person.transform.InverseTransformPoint(BasketGrip) + new Vector3(-.05f, .02f, .04f) : chest + new Vector3(.18f, -.3f, .3f);
                float go = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / .36f)), home = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - .42f) / .58f)); var p = Vector3.Lerp(Vector3.Lerp(chest + new Vector3(-.02f, -.28f, .28f), thing, go), basket, home) + Vector3.up * (.08f * Mathf.Sin(home * Mathf.PI)); return person.Reach(p, Vector3.Lerp(way, new Vector3(.45f, -.35f, .8f), home), new Vector3(.9f, -.15f, .1f), Person.Grip.Cup, .035f, 1.15f);
            }
            float lay = (Time.time - layAt) / .26f; if (lay >= 0f && lay < 1.6f) { var to = person.transform.InverseTransformPoint(layTo) + Vector3.up * .10f; var way = (to - chest).normalized; if ((to - chest).magnitude > person.ArmLength * 1.05f) to = chest + way * person.ArmLength * 1.05f; return Person.Hand.Lerp(person.Reach(chest + new Vector3(.12f, -.36f, .26f), new Vector3(.3f, -.3f, .9f), new Vector3(.8f, -.4f, 0f), Person.Grip.Cup), person.Reach(to, way, new Vector3(.8f, -.5f, .1f), Person.Grip.Cup, .035f, 1.1f), Mathf.SmoothStep(0f, 1f, Mathf.Sin(Mathf.Clamp01(lay) * Mathf.PI * .5f))); }
            if (near > .02f) { var thing = person.transform.InverseTransformPoint(wanted); var way = (thing - chest).normalized; var p = chest + way * Mathf.Min((thing - chest).magnitude - .16f, person.ArmLength * .86f); return Person.Hand.Lerp(was, person.Reach(p, way + Vector3.up * .1f, new Vector3(.9f, -.25f, .1f), Person.Grip.Relaxed, .03f, 1.1f), Mathf.SmoothStep(0f, 1f, near) * .92f); }
            return was;
        }

        /// <summary>The camera behind the right shoulder, drawn in where a wall is in the way. eye: where the eyes are, look: the way they look.</summary>
        public void See(Camera cam, RouteSite site, Vector3 eye, Quaternion look, float dt)
        {
            // The view follows the hand on the mouse with a little weight to it, and the person with a little more: nothing it does is sudden.
            float ty = look.eulerAngles.y, tp = Mathf.DeltaAngle(0f, look.eulerAngles.x); if (!calm) { calm = true; camYaw = ty; camPitch = tp; camEye = eye; yawRate = pitchRate = 0f; eyeRate = Vector3.zero; } camYaw = Mathf.SmoothDampAngle(camYaw, ty, ref yawRate, .085f, 900f, dt); camPitch = Mathf.SmoothDampAngle(camPitch, tp, ref pitchRate, .085f, 900f, dt); if ((camEye - eye).sqrMagnitude > 4f) { camEye = eye; eyeRate = Vector3.zero; } camEye = Vector3.SmoothDamp(camEye, eye, ref eyeRate, .10f, 40f, dt); eye = camEye; look = Quaternion.Euler(camPitch, camYaw, 0f);
            lean = Mathf.Lerp(lean, Wants != null && me.Speed < .5f ? 1f : 0f, 1f - Mathf.Exp(-dt * 2.6f)); var store = site.Store; aside = Mathf.Lerp(aside, me.Indoors && Mathf.Abs(me.S - store.DoorS - 3.9f) < 1.0f && Mathf.Abs(me.Lat - store.FrontLat - 3.5f) < 1.3f && Mathf.Abs(Mathf.DeltaAngle(me.Yaw, 0f)) < 60f ? 1f : 0f, 1f - Mathf.Exp(-dt * 2.4f)); /* at the counter it steps aside, so the clerk is in the picture */ float want = me.Indoors ? Mathf.Lerp(Mathf.Lerp(1.45f, .85f, lean), 1.15f, aside) : 2.25f; var right = look * Vector3.right; var over = eye + right * (me.Indoors ? Mathf.Lerp(Mathf.Lerp(.44f, .52f, lean), .78f, aside) : .5f) + Vector3.up * .14f; var ahead = look * Vector3.forward; float clear = want;
            for (float d = .3f; d <= want + .01f; d += .15f) { var p = over - ahead * d; if (Walled(site, p)) { clear = Mathf.Max(.35f, d - .25f); break; } } back = Mathf.Lerp(back, clear, 1f - Mathf.Exp(-dt * (clear < back ? 9f : 2.2f)));
            // Over the shoulder the eyes and the camera see past each other: turned a little so what you'd take is in the middle.
            var from = over - ahead * back; if (Wants is Vector3 w) { if (lean < .05f) eyeOn = w; eyeOn = Vector3.SmoothDamp(eyeOn, w, ref onRate, .22f, 12f, dt); } if (lean > .01f && eyeOn != Vector3.zero) look = Quaternion.Slerp(look, Quaternion.LookRotation(eyeOn - from, Vector3.up), Mathf.SmoothStep(0f, 1f, lean) * .6f);
            Film(cam, from, look, dt);
        }
        /// <summary>The door's own camera while someone is getting in or out, easing back to where the view was (from, look).</summary>
        public void Film(Camera cam, Vector3 from, Quaternion look, float dt)
        {
            if (Busy && car.Door != null) { var c = car.transform.TransformPoint(filmFrom); var q = Quaternion.LookRotation(car.transform.TransformPoint(new Vector3(Skin * .9f, car.Eye.y > 2f ? 1.7f : .98f, car.Eye.z + .05f)) - c, Vector3.up); camAt = c; camTurn = q; blend = 0f; cam.transform.SetPositionAndRotation(c, q); return; }
            if (blend < 1f) { blend = Mathf.Min(1f, blend + dt / 1.1f); float k = Mathf.SmoothStep(0f, 1f, blend); from = Vector3.Lerp(camAt, from, k); look = Quaternion.Slerp(camTurn, look, k); } cam.transform.SetPositionAndRotation(from, look);
        }
        static bool Walled(RouteSite site, Vector3 p, bool pumps = false)
        {
            site.ToLot(p, out float s, out float lat); float y = p.y - site.Origin.y - (site.GroundY(s) - site.Origin.y); if (y < .25f) return true; bool In(LotBox b, float pad) => Mathf.Abs(s - b.S) < b.HalfS + pad && Mathf.Abs(lat - b.Lat) < b.HalfLat + pad;
            if (site.Store != null) { foreach (var b in site.Store.Solids) if (b.Height + .1f > y && In(b, .16f)) return true; if (site.Store.Inside(s, lat) && y > StorePlan.Ceiling - .15f) return true; }
            foreach (var b in site.Boxes) if (b.Kind != "store" && b.Kind != "bed" && b.Kind != "fence" && b.Kind != "palm" && b.Height > y && In(b, .12f)) return true; if (pumps && y < 2.1f) foreach (var b in site.Bays) if (b.Kind == BayKind.Pump) { float isle = b.Lat - (b.Diesel ? -2.7f : (b.Lat > (b.Lat > 2.5f ? RouteSite.CarIslands[1] : RouteSite.CarIslands[0]) ? 2.3f : -2.3f)); if (Mathf.Abs(s - b.S) < .75f && Mathf.Abs(lat - isle) < .5f) return true; } if (pumps) foreach (var b in site.Movers) if (y < 1.6f && OnFoot.InBox(b, s, lat, .2f)) return true; return false;
        }
    }
}
