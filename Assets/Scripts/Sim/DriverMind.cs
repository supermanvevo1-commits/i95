using System;
using System.Collections.Generic;
using UnityEngine;

namespace SurviveI95.Sim
{
    /// <summary>One of the people the player can drive as (7b.3). Resources/Data/characters.json explains each field.</summary>
    [Serializable]
    public class DriverSheet
    {
        public string id, name, @short, job, from, tag, reason, standing, stop, need, needName, car;
        public int age;
        /// <summary>Texting tickets in the last five years: the next one costs more and carries points (8.1).</summary>
        public int phoneTickets;
        public string[] record, pros, cons, ask, fed, snap, texts;
        public float hands = 1f, reflexes = 1f, nerve = 1f, luck = .5f, police = .5f, needEvery, wallet, lateMin, startFuel = .7f;
        /// <summary>How big they are next to other people, 0 to 1: who gets listened to in a doorway (Game/Scuffle.cs).</summary>
        public float size = .55f;

        [Serializable] class Table { public List<DriverSheet> characters = new List<DriverSheet>(); }
        public static List<DriverSheet> All()
        {
            var asset = Resources.Load<TextAsset>("Data/characters");
            return asset == null ? new List<DriverSheet>() : JsonUtility.FromJson<Table>(asset.text).characters;
        }

        /// <summary>Seconds the foot takes to press the brake most of the way: a fit young driver almost none, an older one about a fifth.</summary>
        public float FootDelay => Mathf.Lerp(.28f, .015f, reflexes);
        /// <summary>What that costs in a stop from 60 mph, in feet (the car keeps its 88 ft/s for that long).</summary>
        public float ExtraStopFeet => 88f * FootDelay;
        /// <summary>Incidents per hour on the road around this driver: 2 is ordinary, luck moves it from about half to half again.</summary>
        public float IncidentsPerHour => 2f * Mathf.Lerp(1.6f, .5f, luck);
    }

    /// <summary>
    /// What a person does between the player's hands and the car (7b.3): how steadily they hold the wheel, how fast the
    /// foot moves, how long a scare stays in their hands, and a need that builds while they drive. Feeding it costs a few
    /// seconds of attention; ignored, it wins: the driver looks at the phone, nods off, floors it or leans on the horn on
    /// their own. Plain C#, a fixed step and its own random numbers, like the rest of the sim.
    /// </summary>
    public class DriverMind
    {
        public readonly DriverSheet Who;
        readonly System.Random rng;
        /// <summary>The need: 0 content, 1 asking for it, SnapAt they do it without you.</summary>
        public float Level { get; private set; }
        public const float SnapAt = 1.5f;
        /// <summary>Seconds left of doing it (looking at the phone, lighting up, pouring), and whether it was the player's choice.</summary>
        public float Busy { get; private set; }
        public bool OnTheirOwn { get; private set; }
        /// <summary>Share of the way through what they're doing, 0-1.</summary>
        public float BusyShare => busyLength > 0f ? 1f - Busy / busyLength : 0f;
        /// <summary>Hands still shaking after a scare, 1 fresh to 0 gone.</summary>
        public float Shock { get; private set; }
        /// <summary>Eyes off the road (the phone, the lighter), and eyes shut (nodding off).</summary>
        public bool EyesDown => Busy > 0f && (Who.need == "mirror" || (Who.need == "smoke" && BusyShare < .3f) || (Who.need == "tired" && !OnTheirOwn && BusyShare < .35f));
        public bool EyesShut => Busy > 0f && Who.need == "tired" && OnTheirOwn;
        public bool Horn => Busy > 0f && Who.need == "temper" && OnTheirOwn;
        /// <summary>True on the step it happens: the need starts asking, is fed, or wins.</summary>
        public bool JustAsked { get; private set; }
        public bool JustFed { get; private set; }
        public bool JustSnapped { get; private set; }
        public int Snaps, Fed;
        public bool Asking => Level >= 1f && Busy <= 0f;
        /// <summary>Fed with a key (the phone, coffee, a smoke); speed and the horn are fed by driving.</summary>
        public bool ByKey => Who.need == "phone" || Who.need == "mirror" || Who.need == "tired" || Who.need == "smoke";

        float busyLength, brake, steer, clock, fastFor, hornFor, seed, holdOff;

        public DriverMind(DriverSheet who, int seedIn = 1) { Who = who; rng = new System.Random(seedIn); seed = (float)rng.NextDouble() * 100f; }

        void Start(float seconds, bool own) { Busy = busyLength = seconds; OnTheirOwn = own; }

        /// <summary>The player gives them what they want.</summary>
        public bool Feed()
        {
            if (!ByKey || Busy > 0f || Level < .35f) return false;
            if (Who.need == "phone") { Level = 0f; JustFed = true; Fed++; return true; } // a message read: the phone itself has the eyes and the hand (M7e)
            Start(Who.need == "mirror" ? 3.2f : Who.need == "smoke" ? 6f : 4f, false);
            return true;
        }

        // ---- a stop at a gas station (10.5d)
        float restedFor, restedBy = 1f;
        /// <summary>How much slower the need builds for a while after a real stop.</summary>
        float Rested => restedFor > 0f ? restedBy : 1f;

        /// <summary>Something from the counter: "coffee", "snack" or "smokes". The right thing for this person settles them for
        /// good while; anything to eat or drink, and standing still for a minute, takes the edge off. True if it was the right thing.</summary>
        public bool Treat(string what, float strength = 1f)
        {
            bool right = what == "coffee" ? Who.need == "tired" : what == "smokes" ? Who.need == "smoke" : Who.need == "temper" || Who.need == "thrill" || Who.need == "phone" || Who.need == "mirror";
            if (what == "smokes" && !right) return false; // no use to someone who doesn't
            Shock = 0f; Busy = 0f; Level = right && strength >= 1f ? 0f : Mathf.Max(0f, Level - (right ? 1f : .5f) * strength); restedFor = Mathf.Max(restedFor, (right ? 600f : 180f) * strength); restedBy = right ? 2.2f : 1.4f; if (right) Fed++;
            return right;
        }

        // ---- the phone (M7e)
        /// <summary>How hard the phone pulls at someone who can't leave it alone: 1, or half with messages silent.</summary>
        public float Pull = 1f;
        /// <summary>Extra seconds for the foot to reach the brake: half a mind on a call.</summary>
        public float ExtraLag;
        /// <summary>A hot car (CabinAir), 0 to 1: the hands slip a little and the foot is slower.</summary>
        public float Hot;
        /// <summary>Talking to someone keeps a tired driver awake, and winds up an angry one.</summary>
        public bool OnCall;
        /// <summary>A message has come in: harder to leave it alone.</summary>
        public void Tempt(float by) { if (Busy <= 0f) Level = Mathf.Min(SnapAt - .05f, Level + by); }

        /// <summary>Tests: sets the need.</summary>
        public void TestLevel(float level) => Level = Mathf.Clamp(level, 0f, SnapAt - .001f);

        /// <summary>Something frightened them: a hit or a hard stop (0-1).</summary>
        public void Scare(float how) => Shock = Mathf.Max(Shock, Mathf.Clamp01(how));

        /// <summary>One fixed step: the need builds, is fed or wins. night 0-1 makes a tired driver tire faster.</summary>
        public void Step(float dt, float mph, float limitMph, bool honking, float night)
        {
            JustAsked = JustFed = JustSnapped = false; clock += dt; holdOff -= dt;
            Shock = Mathf.MoveTowards(Shock, 0f, dt / Mathf.Lerp(22f, 3f, Who.nerve));
            if (string.IsNullOrEmpty(Who.need) || Who.need == "none" || Who.needEvery <= 0f) return;
            if (Busy > 0f)
            {
                Busy = Mathf.Max(0f, Busy - dt);
                if (Busy > 0f) return;
                // Done on their own, it only takes the edge off; given to them, it's out of their system.
                Level = OnTheirOwn ? .55f : 0f;
                if (!OnTheirOwn) { JustFed = true; Fed++; }
                return;
            }
            bool moving = mph > 15f; // nobody gets bored or dozes off at a standstill
            float was = Level, rate = 1f / (Who.needEvery * Rested); restedFor -= dt;
            switch (Who.need)
            {
                case "phone": rate *= Pull; break;
                case "tired": rate *= Mathf.Lerp(1f, 1.7f, night) * (OnCall ? .3f : 1f); if (!moving) rate = 0f; break;
                case "thrill":
                    bool fast = mph > Mathf.Max(limitMph, 40f) + 25f || mph > 100f;
                    fastFor = fast ? fastFor + dt : 0f;
                    if (fast && Level > .35f)
                    {
                        // Six seconds of it and it's out of their system; meanwhile it stops building.
                        if (fastFor > 6f) { Level = 0f; JustFed = true; Fed++; return; }
                        rate = 0f;
                    }
                    else if (fast) rate = -.1f;
                    else if (!moving) rate = 0f;
                    else if (limitMph > 0f && mph < limitMph - 8f) rate *= 1.6f;
                    break;
                case "temper":
                    // Slow traffic winds them up; an open road at speed lets it go.
                    if (OnCall) rate *= 1.5f; rate *= !moving ? 1.3f : limitMph > 0f && mph < limitMph - 5f ? 1.8f : .6f;
                    hornFor = honking ? hornFor + dt : 0f;
                    if (hornFor > .8f && Level > .35f) { hornFor = 0f; Level = 0f; JustFed = true; Fed++; return; }
                    break;
            }
            Level = Mathf.Clamp(Level + rate * dt, 0f, SnapAt);
            if (was < 1f && Level >= 1f) JustAsked = true;
            // A smoker doesn't do it without you: the shakes just stay.
            if (Level >= SnapAt && Who.need != "smoke" && moving)
            {
                JustSnapped = true; Snaps++;
                if (Who.need == "phone") { Level = .55f; return; } // the look itself is the phone's
                Start(Who.need == "mirror" ? 1.9f : Who.need == "tired" ? 1.15f : Who.need == "thrill" ? 3.5f : 2.2f, true);
            }
        }

        /// <summary>How much the wheel wanders, as a share of the most this car would be steered at this speed.</summary>
        public float Wander
        {
            get
            {
                float w = Mathf.Lerp(.11f, 0f, Who.hands) + .06f * Shock + .035f * Hot;
                if (Who.need == "smoke") w += .055f * Mathf.InverseLerp(1f, SnapAt, Level);
                if (Who.need == "tired") w += .045f * Mathf.InverseLerp(.9f, SnapAt, Level);
                if (EyesShut) w += .07f; else if (EyesDown) w += .05f; else if (Busy > 0f && ByKey) w += .025f; // one hand on the wheel
                return w;
            }
        }

        /// <summary>What reaches the car of what the player asked for.</summary>
        public DriveInput Drive(DriveInput input, DriveSim car, float dt)
        {
            // The foot: it takes a moment to get all the way down, none to come off.
            brake = input.Brake <= brake ? input.Brake : Mathf.Lerp(brake, input.Brake, 1f - Mathf.Exp(-dt / Mathf.Max(.005f, Who.FootDelay + ExtraLag + .05f * Hot)));
            input.Brake = brake;
            // The hands: a little lag, and the wheel wandering slowly (about once every three seconds; shaking is quicker).
            float lag = Mathf.Lerp(.09f, .008f, Who.hands);
            steer = Mathf.Lerp(steer, EyesShut ? 0f : input.Steer, 1f - Mathf.Exp(-dt / lag));
            float speed = Mathf.Clamp01(Mathf.Abs(car.Speed) / 12f);
            float slow = (Mathf.PerlinNoise(clock * .33f, seed) - .5f) * 2f, quick = (Mathf.PerlinNoise(clock * 2.6f, seed + 31f) - .5f) * 2f;
            float shaky = Mathf.Clamp01(Shock + (Who.need == "smoke" ? Mathf.InverseLerp(1f, SnapAt, Level) : 0f));
            input.Steer = Mathf.Clamp(steer + Mathf.Lerp(slow, .6f * slow + .8f * quick, shaky) * Wander * speed * car.KeySteer(10f) * (car.IsBike ? .5f : 1f), -1f, 1f);
            if (EyesShut) { input.Throttle *= .6f; input.Brake = 0f; }
            // A heavy foot when they're bored; when it wins, it's to the floor, unless you're on the brake.
            if (Who.need == "thrill" && input.Brake < .05f && Mathf.Abs(car.Speed) > 6f)
            {
                if (Busy > 0f && OnTheirOwn) input.Throttle = 1f;
                else if (Level > 1f && car.Speed * DriveSim.MetersPerSecondToMph < 95f) input.Throttle = Mathf.Max(input.Throttle, .22f + .5f * Mathf.InverseLerp(1f, SnapAt, Level));
            }
            return input;
        }
    }
}
