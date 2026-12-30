using System.Collections.Generic;
using SurviveI95.Sim;
using SurviveI95.World;
using UnityEngine;

namespace SurviveI95.Game
{
    /// <summary>
    /// The rougher side of a gas station (2026-12-30): two strangers in the back of the store who start with words and end with fists,
    /// and whoever is by the door at night asking for a dollar, who sees everything. You can stay out of it, leave, or step in; how
    /// that goes is up to who you are (Weigh): how big, how steady, how old, how loud. Strangers only, never anyone with a name, and
    /// nobody is badly hurt. Kept so that other places can use it: the tire story is meant for Jacksonville.
    /// </summary>
    public class Scuffle : MonoBehaviour
    {
        public enum Stage { None, Words, Shove, Fists, Apart, Leaving }
        class Guy { public Person P; public Bystander Walk; public float S, Lat, Yaw, Hurt, Swing = 9f, Push, Back, Walked, Speed, Seed; public int Hand; public bool Landed, Gone; }
        PlayerCar car; readonly Guy[] two = new Guy[2]; Guy beggar; RouteSite at; float s0, lat0, turn, since, startAt = -1f, nextLine, nextSwing, clerkAt; int said; bool done, given, steppedIn; AudioSource voice; static AudioClip thump, crash; List<string> talk;
        public Stage Now { get; private set; } public string Offer { get; private set; } = "";
        void Awake() { car = GetComponent<PlayerCar>(); }

        static readonly string[][] Quarrels =
        {
            new[] { "0You cut me.", "1I was getting my wallet.", "0The wallet was in YOUR HAND.", "1Then I was getting it out of my hand.", "0Say that again." },
            new[] { "0That was the last one.", "1There's a whole shelf of them.", "0Not the BLUE.", "1You're going to fight me over a slush.", "0I'm going to fight you over the blue." },
            new[] { "0You're the one in the white truck.", "1Everybody's in a white truck.", "0Everybody didn't cut across three lanes at exit six.", "1...I had to get over.", "0Oh, you HAD to." },
            new[] { "0You owe my cousin forty dollars.", "1I paid your cousin.", "0Which cousin?", "1The tall one.", "0They're ALL TALL." },
        };

        /// <summary>
        /// Whether people listen when this driver steps in, 0 to 1: a big, steady person mostly; a short temper frightens people too;
        /// and nobody wants to be seen swinging around a man of seventy-one.
        /// </summary>
        public static float Weigh(DriverSheet who) { if (who == null) return .5f; float w = .55f * who.size + .3f * who.nerve; if (who.need == "temper") w += .22f; if (who.age >= 65) w += .38f; return Mathf.Clamp01(w); }

        void Update()
        {
            var shop = car.Shop; var here = shop != null ? shop.Here : null; if (here != at) { Clear(); at = here; if (at != null) Plan(); } if (at == null || Time.deltaTime <= 0f) return; var me = shop.Me; Offer = ""; float dt = Mathf.Min(Time.deltaTime, .05f);
            if (Now == Stage.None && !done && startAt > 0f && me != null && me.Indoors) { startAt -= dt; if (startAt <= 0f) Begin(); }
            if (Now != Stage.None) Go(me, dt); Beggar(me, dt);
        }

        void Plan()
        {
            bool dark = car.Night > .5f, rough = at.Row.rough; done = given = steppedIn = false; startAt = Random.value < (rough ? dark ? .45f : .12f : dark ? .08f : .015f) ? Random.Range(8f, 22f) : -1f; if (dark && (rough || Random.value < .2f)) beggar = Make(Random.Range(0, 6), at.Store.DoorS - 3.6f, at.Store.FrontLat - .75f, -65f);
        }
        void Clear() { foreach (var g in two) if (g != null && g.P != null) Destroy(g.P.gameObject); two[0] = two[1] = null; if (beggar != null && beggar.P != null) Destroy(beggar.P.gameObject); beggar = null; Now = Stage.None; startAt = -1f; Offer = ""; }
        void OnDestroy() => Clear();

        Guy Make(int model, float s, float lat, float yaw)
        {
            var root = new GameObject("Stranger"); var p = Person.Make("traffic_" + model, root.transform); if (p == null) { Destroy(root); return null; } p.transform.SetParent(null, true); Destroy(root); return new Guy { P = p, Walk = new Bystander(p, model * 1.9f + 2f), S = s, Lat = lat, Yaw = yaw, Seed = model * 3.1f };
        }
        float Floor(float s, float lat) => at.Store.Inside(s, lat) ? .075f : .1f;
        void Stand(Guy g) => g.P.transform.SetPositionAndRotation(at.World(g.S, g.Lat, Floor(g.S, g.Lat)), Quaternion.LookRotation(at.Along, Vector3.up) * Quaternion.Euler(0f, g.Yaw, 0f));

        void Begin()
        {
            startAt = -1f; done = true; s0 = at.Store.DoorS + 7f; lat0 = at.Store.FrontLat + 8.4f; turn = Random.Range(-30f, 30f); int[] whom = { 0, 1, 3 }; int a = Random.Range(0, 3), b = whom[(a + Random.Range(1, 3)) % 3]; a = whom[a]; two[0] = Make(a, s0 - .62f, lat0, 0f); two[1] = Make(b, s0 + .62f, lat0, 180f); if (two[0] == null || two[1] == null) { Clear(); return; }
            talk = new List<string>(Quarrels[Random.Range(0, Quarrels.Length)]); said = 0; since = 0f; nextLine = .4f; clerkAt = -1f; Now = Stage.Words;
        }
        void To(Stage s) { Now = s; since = 0f; }

        void Go(OnFoot me, float dt)
        {
            since += dt; float far = me != null ? Mathf.Sqrt((me.S - s0) * (me.S - s0) + (me.Lat - lat0) * (me.Lat - lat0)) : 99f; bool near = me != null && me.Indoors && far < 3.4f; if (near && !steppedIn && Now <= Stage.Fists) Offer = Now == Stage.Words ? "Talk them down" : "Step in between";
            // They circle, and what lands sends the other one back a step.
            turn += dt * (Now == Stage.Fists ? 26f * Mathf.Sin(since * .7f + 1f) : 0f); float r = turn * Mathf.Deg2Rad, gap = Now == Stage.Words ? Mathf.Lerp(.95f, .52f, Mathf.Clamp01(since / 9f)) : .50f; var along = new Vector2(Mathf.Cos(r), Mathf.Sin(r));
            switch (Now)
            {
                case Stage.Words:
                    if (since > nextLine && said < talk.Count) { string l = talk[said++]; car.Trip.Speak(l[0] == '0' ? "By the slush" : "The other one", l.Substring(1), 2.5f); nextLine = since + 2.2f + l.Length * .012f; two[l[0] - '0'].Push = 1f; two[1 - (l[0] - '0')].Push = 0f; }
                    if (said >= talk.Count && since > nextLine) { To(Stage.Shove); Hit(two[1], .9f, .5f); two[0].Swing = 0f; two[0].Hand = 2; Play(Thump, .5f); } break;
                case Stage.Shove: if (since > 1f) { To(Stage.Fists); nextSwing = .1f; clerkAt = 1.6f; } break;
                case Stage.Fists:
                    if (clerkAt > 0f && since > clerkAt) { clerkAt = -1f; car.Shop.Shout("fight"); }
                    if (since > nextSwing) { int i = Random.value < .5f ? 0 : 1; if (two[i].Swing > .8f && two[i].Hurt < .4f) { two[i].Swing = 0f; two[i].Hand = Random.value < .6f ? 1 : 0; two[i].Landed = false; } nextSwing = since + Random.Range(.45f, 1.15f); }
                    for (int i = 0; i < 2; i++) if (!two[i].Landed && two[i].Swing > .20f && two[i].Hand < 2) { two[i].Landed = true; if (Random.value < .55f) { Hit(two[1 - i], Random.Range(.55f, 1f), .3f); Play(Thump, .55f); if (Random.value < .22f) Play(Crash, .4f); } }
                    if (since > 15f) { car.Shop.Shout("fightover"); To(Stage.Apart); } break;
                case Stage.Apart: gap = Mathf.Lerp(.5f, 1.3f, since / 1.4f); if (since > 2.6f) { To(Stage.Leaving); if (!steppedIn) car.Trip.Speak("The other one", "You all saw that. You all SAW that.", 3f); } break;
                case Stage.Leaving: Leave(dt); if (two[0].Gone && two[1].Gone) { foreach (var g in two) Destroy(g.P.gameObject); two[0] = two[1] = null; Now = Stage.None; } return;
            }
            for (int i = 0; i < 2; i++)
            {
                var g = two[i]; float side = i == 0 ? -1f : 1f; g.Swing += dt; g.Hurt = Mathf.MoveTowards(g.Hurt, 0f, dt * 1.5f); g.Back = Mathf.MoveTowards(g.Back, 0f, dt * .45f); float want = gap + g.Back; float ns = s0 + along.x * side * want, nl = lat0 + along.y * side * want; if (OnFoot.Solid(at, ns, nl, .2f)) { ns = g.S; nl = g.Lat; } float ds = ns - g.S, dl = nl - g.Lat; g.Speed = Mathf.Sqrt(ds * ds + dl * dl) / Mathf.Max(dt, .001f); g.Walked += Mathf.Min(.1f, g.Speed * dt); g.S = Mathf.Lerp(g.S, ns, 1f - Mathf.Exp(-dt * 9f)); g.Lat = Mathf.Lerp(g.Lat, nl, 1f - Mathf.Exp(-dt * 9f));
            }
            for (int i = 0; i < 2; i++) { var g = two[i]; var o = two[1 - i]; g.Yaw = Mathf.MoveTowardsAngle(g.Yaw, Mathf.Atan2(o.Lat - g.Lat, o.S - g.S) * Mathf.Rad2Deg, dt * 300f); Stand(g); } for (int i = 0; i < 2; i++) Pose(two[i], two[1 - i], dt);
        }
        void Hit(Guy g, float how, float back) { g.Hurt = how; g.Back = Mathf.Min(.8f, g.Back + back); }

        // Feet apart and never still, fists up, the whole shoulder behind a swing; what lands turns the head and bends the back.
        void Pose(Guy g, Guy o, float dt)
        {
            var p = g.P; float t = Time.time + g.Seed, leg = p.LegLength, k = leg / .8f; bool words = Now == Stage.Words, apart = Now == Stage.Apart; float up = words || apart ? 0f : 1f, step = Mathf.Sin(g.Walked * 9f), hop = up * .012f * Mathf.Abs(Mathf.Sin(t * 5f)), hurt = Mathf.SmoothStep(0f, 1f, g.Hurt); float sw = g.Swing < .5f ? Mathf.Sin(Mathf.Clamp01(g.Swing / .42f) * Mathf.PI) : 0f; float twist = g.Hand == 2 ? 0f : (g.Hand == 1 ? -1f : 1f) * sw * 34f; bool mine = words && g.Push > .5f;
            p.Torso(new Vector3(.012f * Mathf.Sin(t * 1.3f), leg + p.AnkleHeight - (.035f + .05f * up) * k + hop, .05f * sw - .10f * hurt), false, Quaternion.Euler(2f, 14f * up + twist * .35f, 0f), Quaternion.Euler(7f + 8f * up + (mine ? 7f : 0f) + 14f * sw * (g.Hand == 2 ? 1f : .6f) - 30f * hurt, 18f * up + twist, (g.Seed % 2f > 1f ? 9f : -9f) * hurt), Quaternion.Euler((mine ? 6f : 2f) + 5f * up - 24f * hurt, 12f * hurt * (g.Seed % 2f > 1f ? 1f : -1f) + (mine ? 4f * Mathf.Sin(t * 7f) : 0f), 0f));
            for (int i = 0; i < 2; i++) { float s = i == 0 ? -1f : 1f, fore = up * (i == 0 ? .19f : -.21f); var foot = new Vector3((.105f + .03f * up) * s, p.AnkleHeight + Mathf.Clamp01(g.Speed) * .05f * Mathf.Max(0f, step * s), fore + .05f * step * s * Mathf.Clamp01(g.Speed) - .06f * hurt); p.Leg(i, foot, new Vector3(.12f * s, 0f, 1f), new Vector3(.25f * s, 0f, 1f), Vector3.up); }
            var them = p.transform.InverseTransformPoint(o.P.transform.TransformPoint(Now == Stage.Shove || g.Hand == 2 ? new Vector3(0f, o.P.LegLength + .52f, .10f) : o.P.Eyes + new Vector3(0f, -.06f, .02f))); p.LookAt((them - p.Eyes).normalized);
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? -1f : 1f; var sh = p.Shoulder(i); Person.Hand h; var guard = p.Reach(sh + new Vector3(-.07f * s, -.10f + .025f * Mathf.Sin(t * 4f + i), .27f), new Vector3(-.25f * s, .75f, .5f), new Vector3(-.75f * s, 0f, -.45f), Person.Grip.Fist); var hang = p.Reach(sh + new Vector3(.07f * s, -p.ArmLength * .96f, .06f), new Vector3(0f, -1f, .2f), new Vector3(-s, 0f, .1f), Person.Grip.Relaxed);
                if (words) { float beat = Mathf.Sin(t * 6.1f + i * 2f) * .5f + Mathf.Sin(t * 9.7f) * .25f; h = !mine ? (i == 0 ? hang : p.Reach(sh + new Vector3(.05f, -.42f, .22f), new Vector3(-.6f, .1f, .8f), new Vector3(-.3f, .9f, 0f), Person.Grip.Relaxed)) : i == 1 ? p.Reach(sh + new Vector3(-.06f, -.06f + .05f * beat, .46f), new Vector3(-.05f, .05f, 1f), new Vector3(-.4f, -.9f, 0f), Person.Grip.Point) : p.Reach(sh + new Vector3(-.10f, -.28f + .05f * beat, .30f), new Vector3(.2f, .3f, 1f), new Vector3(.6f, .7f, 0f), Person.Grip.Relaxed); }
                else if (apart) h = p.Reach(sh + new Vector3(.10f * s, -.16f, .30f), new Vector3(0f, 1f, .3f), new Vector3(0f, 0f, 1f), Person.Grip.Flat);
                else { h = guard; if (sw > 0f && (g.Hand == 2 || g.Hand == i)) { var aim = them; if ((aim - sh).magnitude > p.ArmLength * 1.12f) aim = sh + (aim - sh).normalized * p.ArmLength * 1.12f; var way = (aim - sh).normalized; h = Person.Hand.Lerp(guard, g.Hand == 2 ? p.Reach(aim + new Vector3(.12f * s, 0f, 0f), Vector3.up + way * .3f, way, Person.Grip.Flat) : p.Reach(aim, way, Vector3.down, Person.Grip.Fist, .01f, 1.1f), sw); } }
                p.Arm(i, h, new Vector3(.55f * s, -1f, words ? -.4f : -.2f));
            }
            p.Talking = mine; p.Mood = -.85f; p.Expression(Time.time, dt);
        }

        // One goes out the front, the other a moment behind, neither looking at anybody.
        void Leave(float dt)
        {
            var plan = at.Store; for (int i = 0; i < 2; i++)
            {
                var g = two[i]; if (g.Gone) continue; if (i == 1 && since < 2.5f) { Stand(g); g.Walk.Pose(Act.Stand, 0f, g.Walked, 0f, 6f, false, false, false, Time.time, dt); continue; }
                Vector2 to = plan.Inside(g.S, g.Lat) && g.Lat > plan.FrontLat + 2.2f ? new Vector2(plan.DoorS + 2.9f, plan.FrontLat + 2f) : g.Lat > plan.FrontLat - .6f ? new Vector2(plan.DoorS, plan.FrontLat - .8f) : new Vector2(plan.DoorS - 24f - i * 6f, plan.FrontLat - 1.3f - i); var d = to - new Vector2(g.S, g.Lat); float pace = i == 0 ? 2.6f : 1.9f; g.Yaw = Mathf.MoveTowardsAngle(g.Yaw, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg, dt * 380f); float a = g.Yaw * Mathf.Deg2Rad; g.S += Mathf.Cos(a) * pace * dt; g.Lat += Mathf.Sin(a) * pace * dt; g.Walked += pace * dt; Stand(g); g.Walk.Pose(Act.Walk, pace, g.Walked, 0f, 8f, false, false, false, Time.time, dt); if (g.S < plan.DoorS - 22f || since > 30f) { g.Gone = true; g.P.gameObject.SetActive(false); }
            }
        }

        // ---- by the door
        void Beggar(OnFoot me, float dt)
        {
            if (beggar == null) return; Stand(beggar); float d = me == null ? 99f : Mathf.Sqrt((me.S - beggar.S) * (me.S - beggar.S) + (me.Lat - beggar.Lat) * (me.Lat - beggar.Lat)); float look = me != null && d < 7f ? Mathf.DeltaAngle(beggar.Yaw, Mathf.Atan2(me.Lat - beggar.Lat, me.S - beggar.S) * Mathf.Rad2Deg) : 0f; beggar.Walk.Pose(Act.Smoke, 0f, 0f, look, 3f, false, false, d < 3f && Time.time < car.Trip.LineUntil && car.Trip.Speaker == "By the door", Time.time, dt);
            if (me != null && !me.Indoors && d < 1.9f && !given) { if (Offer == "") Offer = "Give them a dollar"; if (said != 99) { said = 99; car.Trip.Speak("By the door", "Hey. You got a dollar?", 3f); } }
        }

        /// <summary>Where these people are, so nobody walks through them.</summary>
        public void Standing(List<Vector2> into) { foreach (var g in two) if (g != null && !g.Gone) into.Add(new Vector2(g.S, g.Lat)); if (beggar != null) into.Add(new Vector2(beggar.S, beggar.Lat)); }

        /// <summary>E, for whatever Offer says. True if it was ours.</summary>
        public bool Do()
        {
            if (Offer == "") return false; var who = car.Life != null ? car.Life.Who : null;
            if (Offer.StartsWith("Give")) { if (car.Trip.Money < 1f) { car.Trip.Speak("By the door", "It's all right. Me too.", 3f); given = true; return true; } given = true; car.Trip.Earn(-1f); var bad = at.Bays.Find(b => car.Shop.Tampered(b)); car.Trip.Speak("By the door", bad != null ? $"Not {bad.Name.ToLowerInvariant()}. Somebody was in there with a screwdriver." : Pick("Appreciate you. Lock your doors, even for a minute.", "Pay inside. I'm out here all night, I see who opens those pumps.", "Bless you. If they start yelling in there, go round the other aisle."), 5f); return true; }
            steppedIn = true; bool words = Now == Stage.Words; float w = Weigh(who) + (words ? .22f : 0f) + Random.Range(-.16f, .16f); string name = who != null ? who.@short : "You";
            if (w > .55f)
            {
                car.Trip.Speak(name, who != null && who.age >= 65 ? "Gentlemen. That's enough of that." : who != null && who.need == "temper" ? "HEY. Both of you. NOW." : who != null && who.size > .8f ? "We done?" : words ? "Fellas. It's a gas station. Come on." : "Hey! Hey. Break it up.", 3f); foreach (var g in two) g.Swing = 9f; To(Stage.Apart); reward = true; Invoke(nameof(Thanks), 3.4f);
            }
            else { car.Trip.Speak(words ? "By the slush" : name, words ? "Who asked you?" : "Ow. OW.", 2.5f); if (words) { said = talk.Count; nextLine = since + 1.6f; } else { Play(Thump, .8f); var mind = car.Life != null ? car.Life.Mind : null; if (mind != null) mind.Scare(1f); car.Flash("Somebody's elbow finds you. Your hands won't be steady for a while", 4f); } }
            return true;
        }
        bool reward; void Thanks() { if (!reward || car.Shop.Visit == null) return; reward = false; car.Shop.Shout("fightthanks"); int c = StoreVisit.IndexOf("coffee"); if (c >= 0) car.Shop.Visit.Bag.Add(c); car.Shop.Visit.Customer = true; }
        static string Pick(params string[] l) => l[Random.Range(0, l.Length)];

        void Play(AudioClip c, float v) { if (voice == null) { voice = gameObject.AddComponent<AudioSource>(); voice.spatialBlend = 0f; voice.playOnAwake = false; voice.bypassListenerEffects = true; } float far = car.Shop.Me != null ? Mathf.Clamp01(1.25f - Mathf.Abs(car.Shop.Me.S - s0) / 22f) : .2f; voice.pitch = Random.Range(.9f, 1.12f); voice.PlayOneShot(c, v * far); }
        static AudioClip Thump { get { if (thump != null) return thump; const int hz = 22050, n = 3600; var d = new float[n]; var r = new System.Random(12); float a = 0f; for (int i = 0; i < n; i++) { float t = i / (float)hz; a += ((float)r.NextDouble() * 2f - 1f - a) * .3f; d[i] = (Mathf.Sin(2f * Mathf.PI * (120f - 260f * t) * t) * Mathf.Exp(-t * 38f) * .9f + a * Mathf.Exp(-t * 95f) * 1.4f) * Mathf.Clamp01(t * 2500f); } thump = AudioClip.Create("Thump", n, 1, hz, false); thump.SetData(d, 0); return thump; } }
        static AudioClip Crash { get { if (crash != null) return crash; const int hz = 22050, n = 19000; var d = new float[n]; var r = new System.Random(15); for (int q = 0; q < 34; q++) { int o = (int)(r.NextDouble() * r.NextDouble() * 13000); float f = 500f + 2600f * (float)r.NextDouble(), l = .12f + .2f * (float)r.NextDouble(); for (int i = 0; i < 2200 && o + i < n; i++) { float t = i / (float)hz; d[o + i] += (Mathf.Sin(2f * Mathf.PI * f * t) * .5f + ((float)r.NextDouble() * 2f - 1f) * .6f) * Mathf.Exp(-t * 55f) * l; } } crash = AudioClip.Create("Cans", n, 1, hz, false); crash.SetData(d, 0); return crash; } }

        /// <summary>[start | fists | beggar | e]</summary>
        public string Test(string w)
        {
            if (at == null) return "not stopped at a station"; if (w == "start" || w == "fists") { Now = Stage.None; foreach (var g in two) if (g != null && g.P != null) Destroy(g.P.gameObject); Begin(); steppedIn = false; if (w == "fists" && Now == Stage.Words) { said = talk.Count; nextLine = 0f; } } else if (w == "beggar") { if (beggar == null) beggar = Make(2, at.Store.DoorS - 3.6f, at.Store.FrontLat - .75f, -65f); given = false; said = 0; } else if (w == "e") Do();
            var who = car.Life != null ? car.Life.Who : null; return $"{Now} since {since:F1} offer=\"{Offer}\" weight {Weigh(who):F2} coming in {startAt:F0} beggar {beggar != null}";
        }
    }
}
