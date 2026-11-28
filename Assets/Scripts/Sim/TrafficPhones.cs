using UnityEngine;

namespace SurviveI95.Sim
{
    /// <summary>
    /// Drivers on their phone (6.1). At any daylight moment about 3.0% of US drivers are visibly handling a phone, 7.7% of
    /// those 16-24 (NHTSA NOPUS 2023). Most drivers never touch it on a given trip; a few keep picking it up. Texting is
    /// glances: down at the screen for one to three seconds (longer for novices; SHRP2 ties the risk to glances over two),
    /// up at the road for a moment, down again. While looking down a driver holds the pedal where it was, doesn't see the
    /// car ahead slow until it's close (they brake late and hard), lets the car drift toward a line and checks no mirrors.
    /// Between glances they still react slower and drive a little under their usual speed. A horn nearby snaps them out of it.
    /// Crashes they cause come with the accident system (6.2); until then they only drift toward room and the last-moment
    /// brake still catches them.
    /// </summary>
    public partial class TrafficSim
    {
        readonly System.Random phoneRng;
        float PhoneRand(float a, float b) => a + (float)phoneRng.NextDouble() * (b - a);
        public int PhoneSnaps, PhoneSightings, PhoneStretches;
        float phoneNoticeAt = -99f;
        // Seconds sampled per age band: on the phone, and all.
        readonly float[] phoneTime = new float[5], phoneAll = new float[5];
        float phoneExpect;

        /// <summary>Share of time on the phone for this kind of driver, from NOPUS by age. Truckers are under a federal handheld
        /// ban and use it far less; nobody texts on a motorcycle.</summary>
        static float PhoneMoment(TrafficCar c)
        {
            if (c.Def.category == "motorcycle") return 0f;
            // 16-24 from NOPUS; the rest solved so the whole road comes to about 3%.
            float m = c.AgeBand <= AgeBand.Young ? .077f : c.AgeBand == AgeBand.Adult ? .029f : c.AgeBand == AgeBand.Senior ? .012f : .005f;
            return c.Kind == DriverKind.Truck || c.Def.category == "freight" ? m * .4f : m;
        }

        /// <summary>Is this driver one who uses the phone at the wheel, and how much? Drawn from its own random stream, so the rest
        /// of the traffic is the same as without phones.</summary>
        void PickPhone(TrafficCar c)
        {
            float moment = PhoneMoment(c);
            float users = c.AgeBand <= AgeBand.Young ? .5f : c.AgeBand == AgeBand.Adult ? .3f : c.AgeBand == AgeBand.Senior ? .15f : .08f;
            c.PhoneShare = 0f;
            if (moment <= 0f || phoneRng.NextDouble() >= users) return;
            c.PhoneShare = Mathf.Min(.4f, moment / users);
            // Start somewhere in the cycle: already texting as often as they would be at a random moment.
            if (phoneRng.NextDouble() < c.PhoneShare) StartPhone(c, PhoneRand(3f, 30f));
            else c.PhoneNext = NextPhone(c);
        }

        // A stretch of texting lasts 10-40 s (25 on average); the gap before the next one keeps the share right.
        float NextPhone(TrafficCar c) => -Mathf.Log(1f - (float)phoneRng.NextDouble() * .999f) * 25f * (1f - c.PhoneShare) / Mathf.Max(.001f, c.PhoneShare);

        void StartPhone(TrafficCar c, float seconds)
        {
            c.PhoneLeft = seconds; c.EyesDown = false; c.PhoneGlance = PhoneRand(.3f, 1f);
            c.PhoneSlow = PhoneRand(.9f, .97f); PhoneStretches++;
            if (c.PendingLane >= 0) CancelSignal(c);
        }

        /// <summary>For tests: puts this driver on the phone for that long.</summary>
        public void ForcePhone(TrafficCar c, float seconds, float lookDown = 0f)
        {
            StartPhone(c, seconds); c.PhoneGlance = .1f;
            // Or: looking down right now, for exactly this long, holding a straight course.
            if (lookDown > 0f) { c.EyesDown = true; c.PhoneGlance = lookDown; c.PhoneHold = true; c.PhoneDriftTarget = c.PhoneDrift; c.PhoneDriftRate = 0f; }
        }

        /// <summary>Phone timers and glances, the drift while looking down, and the horn snapping them out of it.</summary>
        void StepPhone(TrafficCar c, int i, float dt, bool near)
        {
            int band = (int)c.AgeBand;
            phoneAll[band] += dt; phoneExpect += PhoneMoment(c) * dt; if (c.OnPhone) phoneTime[band] += dt;
            bool busy = c.Wrecked || c.PullingOver || c.Racing || (c.Regular != null && c.Regular.Level >= 2);
            if (!c.OnPhone)
            {
                c.EyesDown = false;
                // Snapped out by a horn, they yank it back into the lane; otherwise they ease back.
                c.PhoneDrift = Mathf.MoveTowards(c.PhoneDrift, 0f, (c.PhoneJerk ? 2.6f : 1.2f) * dt);
                if (c.PhoneDrift == 0f) c.PhoneJerk = false;
                if (c.PhoneShare <= 0f || busy) return;
                c.PhoneNext -= dt;
                if (c.PhoneNext <= 0f) StartPhone(c, PhoneRand(10f, 40f));
                return;
            }
            c.PhoneLeft -= dt;
            if (busy) c.PhoneLeft = 0f; // a crash, a race or a grudge has their full attention
            if (c.PhoneLeft <= 0f) { c.PhoneLeft = 0f; c.EyesDown = false; c.PhoneNext = NextPhone(c); return; }

            // A horn close by gets through, after the moment it takes to register. A tap is enough.
            // A car horn is about 110 dB at 2 m, still plainly heard through closed windows 70 m away.
            if (near && PlayerHorn && Mathf.Abs(player.S - c.S) < 70f)
            {
                c.PhoneHeard += dt;
                if (c.PhoneHeard > Mathf.Lerp(.7f, .25f, c.Traits.Attention))
                {
                    c.PhoneLeft = 0f; c.EyesDown = false; c.PhoneHeard = 0f; PhoneSnaps++;
                    c.PhoneNext = PhoneRand(40f, 120f) + NextPhone(c) * .5f; // sheepish for a while
                    c.StartledLeft = Mathf.Max(c.StartledLeft, .45f); // the flinch: a stab at the brake
                    c.PhoneJerk = true;
                    Notice?.Invoke($"The {Describe(c.Def, c.Paint)}{PlateNote(c.PlateState)} looks up from the phone.");
                    return;
                }
            }
            else c.PhoneHeard = 0f;

            c.PhoneGlance -= dt;
            if (c.PhoneGlance <= 0f)
            {
                c.EyesDown = !c.EyesDown;
                if (c.EyesDown)
                {
                    // Down: mostly short glances, now and then a long one; novices look down longer.
                    float u = (float)phoneRng.NextDouble();
                    c.PhoneGlance = (.8f + u * u * 2.4f) * Mathf.Lerp(1.25f, .9f, c.Skill);
                    c.PhoneHold = true; // the pedal stays where it was (set in Think)
                    int dir = phoneRng.NextDouble() < .5 ? 1 : -1; // +1 toward the left line
                    int side = c.Lane + dir;
                    bool room = true;
                    if (side >= 0 && side < LaneCount(c.S))
                    {
                        Scan(i, LaneCenter(c.S, side), c.Width, out float g, out _, out float bg, out _, out _);
                        room = g > 20f && bg > 20f;
                    }
                    // Lateral is positive toward the right side of the road; drift slowly, toward the line if there's room.
                    c.PhoneDriftTarget = c.PhoneDrift - dir * PhoneRand(.25f, room ? 1f : .35f);
                    c.PhoneDriftTarget = Mathf.Clamp(c.PhoneDriftTarget, -1.05f, 1.05f);
                    c.PhoneDriftRate = PhoneRand(.15f, .35f);
                }
                else c.PhoneGlance = PhoneRand(.5f, 1.5f); // a quick look up: eyes are off the road about two-thirds of the time (VTTI: 4.6 s of every 6)
            }

            if (c.EyesDown)
            {
                // Someone alongside on the drift side: a glimpse of them in the corner of the eye holds the car off the line
                // (sideswipes come with 6.2).
                float target = c.PhoneDriftTarget;
                if (Mathf.Abs(target) > .35f)
                {
                    int side = c.Lane + (target < 0f ? 1 : -1);
                    if (side >= 0 && side < LaneCount(c.S))
                    {
                        Scan(i, LaneCenter(c.S, side), c.Width, out float g, out _, out float bg, out _, out _);
                        if (g < 6f || bg < 6f) target = Mathf.Sign(target) * .35f;
                    }
                }
                c.PhoneDrift = Mathf.MoveTowards(c.PhoneDrift, target, c.PhoneDriftRate * dt);
                // The player close by watching them wander: worth a line, now and then.
                if (near && !c.PhoneSeen && Mathf.Abs(c.PhoneDrift) > .5f && Mathf.Abs(player.S - c.S) < 60f && clock - phoneNoticeAt > 25f)
                {
                    c.PhoneSeen = true; phoneNoticeAt = clock; PhoneSightings++;
                    Notice?.Invoke($"The {Describe(c.Def, c.Paint)}{PlateNote(c.PlateState)} is drifting. The driver's on their phone.");
                }
            }
            else c.PhoneDrift = Mathf.MoveTowards(c.PhoneDrift, 0f, 1.1f * dt); // looks up and puts it back in the lane
        }

        public int PhoneScares;

        /// <summary>Looked up to brake lights far too close: the phone goes down for a while.</summary>
        void PhoneScare(TrafficCar c)
        {
            c.PhoneLeft = 0f; c.EyesDown = false; c.PhoneHold = false; PhoneScares++;
            c.PhoneNext = PhoneRand(30f, 90f) + NextPhone(c) * .5f;
        }

        /// <summary>The pedal while looking down: held where it was, never more than an open road would get.</summary>
        float PhoneAccel(TrafficCar c, float a)
        {
            if (!c.EyesDown) { c.PhoneHold = false; return a; }
            if (c.PhoneHold) { c.PhoneHeldAccel = a; c.PhoneHold = false; }
            return Mathf.Min(c.PhoneHeldAccel, AccelFor(c, float.PositiveInfinity, 0f));
        }

        /// <summary>For tests: drivers on the phone now, and the share of time on it per age band.</summary>
        public string PhoneSpread()
        {
            int now = 0, down = 0, users = 0;
            foreach (var c in Cars) { if (c.OnPhone) now++; if (c.EyesDown) down++; if (c.PhoneShare > 0f) users++; }
            float on = 0f, all = 0f;
            var sb = new System.Text.StringBuilder();
            for (int b = 0; b < 5; b++)
            {
                on += phoneTime[b]; all += phoneAll[b];
                sb.Append(System.FormattableString.Invariant($"{(AgeBand)b}={100f * phoneTime[b] / Mathf.Max(.01f, phoneAll[b]):F1}% "));
            }
            return System.FormattableString.Invariant($"onPhone={now}/{Cars.Count} eyesDown={down} users={users} share={100f * on / Mathf.Max(.01f, all):F2}% expected={100f * phoneExpect / Mathf.Max(.01f, all):F2}% stretches={PhoneStretches} snaps={PhoneSnaps} scares={PhoneScares} sightings={PhoneSightings} | {sb}");
        }
    }
}
