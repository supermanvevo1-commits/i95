using SurviveI95.Sim;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SurviveI95.Game
{
    /// <summary>
    /// The person behind the wheel (7b.3) in the running game: DriverMind does the thinking, this gives it the player's keys
    /// (T, or left bumper + B, to let them have what they want), scares it with crashes, moves the eyes, plays the phone's
    /// buzz, and says their lines. Drawn by Hud.Driver.cs. No driver picked means nothing changes.
    /// </summary>
    public class DriverLife : MonoBehaviour
    {
        PlayerCar car; DayNight dayNight; TrafficManager traffic; AudioSource voice;
        public DriverSheet Who { get; private set; }
        public DriverMind Mind { get; private set; }
        /// <summary>Tests: put this person's hands on the bots too.</summary>
        public static bool OnBots;
        public float EyesDown { get; private set; }
        public float EyesShut { get; private set; }
        /// <summary>The visor mirror is up, not down.</summary>
        public bool LooksUp => Who != null && Who.need == "mirror";
        /// <summary>Reading a text, whether you let them or not. Coffee, a smoke or the mirror don't count.</summary>
        public bool OnPhone => Mind != null && Mind.Busy > 0f && Who.need == "phone";
        public bool Horn => Mind != null && Mind.Horn;
        /// <summary>The message on the phone: who it's from, and what it says.</summary>
        public string TextFrom { get; private set; } = "";
        public string TextSays { get; private set; } = "";
        public float AskedAt { get; private set; } = -99f;
        int texts, impacts, line; float calmed;

        public void Init(PlayerCar owner) { car = owner; OnBots = false; }

        /// <summary>Puts this person in the car (null: nobody in particular). Their wallet and tank come with the trip's start.</summary>
        public void Begin(DriverSheet who)
        {
            Who = who; Mind = who == null ? null : new DriverMind(who, Random.Range(1, 100000));
            EyesDown = EyesShut = 0f; texts = 0; AskedAt = -99f; impacts = car.Sim.ImpactCount;
            if (traffic == null) traffic = GetComponent<TrafficManager>();
            if (traffic != null && traffic.Sim != null) traffic.Sim.IncidentsPerHour = who == null ? 2f : who.IncidentsPerHour; // luck
        }

        public DriveInput Drive(DriveInput input, bool bot)
        {
            if (Mind == null || car.InMenu) return input;
            float dt = Time.fixedDeltaTime;
            if (car.Sim.ImpactCount != impacts) { impacts = car.Sim.ImpactCount; if (car.Sim.LastImpact > 2f) Mind.Scare(car.Sim.LastImpact / 12f); }
            else if (car.Sim.LongAccel < -7.5f && car.Sim.Speed > 12f) Mind.Scare(.35f);
            bool idle = car.Trip != null && car.Trip.Arrived || car.Sim.Disabled || car.Sim.Down;
            if (!idle) Mind.Step(dt, Mathf.Abs(car.Sim.Speed) * DriveSim.MetersPerSecondToMph, car.LimitMph, car.Honking && !Horn, dayNight != null ? dayNight.Night : 0f);
            if (Mind.JustAsked) Asked();
            if (Mind.JustFed) Say(Who.fed);
            if (Mind.JustSnapped) { Say(Who.snap); if (Who.need == "phone") NextText(); if (Who.need == "phone") Play(ArcadeSounds.Buzz, .5f); }
            return bot && !OnBots ? input : Mind.Drive(input, car.Sim, dt);
        }

        void Asked()
        {
            AskedAt = Time.time; Say(Who.ask);
            if (Who.need == "phone") { NextText(); Play(ArcadeSounds.Buzz, .5f); }
        }

        void NextText()
        {
            if (Who.texts == null || Who.texts.Length == 0) return;
            var t = Who.texts[texts++ % Who.texts.Length].Split('|'); TextFrom = t[0]; TextSays = t.Length > 1 ? t[1] : "";
        }

        void Say(string[] from)
        {
            if (from == null || from.Length == 0 || car.Trip == null) return;
            car.Trip.Speak(Who.@short, from[line++ % from.Length]);
        }

        void Play(AudioClip clip, float volume)
        {
            if (voice == null) { voice = gameObject.AddComponent<AudioSource>(); voice.spatialBlend = 0f; voice.playOnAwake = false; }
            voice.PlayOneShot(clip, volume);
        }

        /// <summary>The player lets them have it. The phone can be picked up any time; so can the coffee and the cigarette once they'd want it.</summary>
        public bool Feed()
        {
            if (Mind == null || !Mind.Feed()) return false;
            if (Who.need == "phone" && TextSays == "") NextText();
            if (Who.need == "smoke") Play(ArcadeSounds.Lighter, .5f);
            return true;
        }

        void Update()
        {
            if (dayNight == null) dayNight = FindAnyObjectByType<DayNight>();
            if (Mind == null) { EyesDown = EyesShut = 0f; return; }
            var k = Keyboard.current; var pad = Gamepad.current;
            if (!car.InMenu && Time.timeScale > 0f && ((k != null && k.tKey.wasPressedThisFrame) || (pad != null && pad.leftShoulder.isPressed && pad.buttonEast.wasPressedThisFrame))) Feed();
            EyesDown = Mathf.MoveTowards(EyesDown, Mind.EyesDown ? 1f : 0f, Time.deltaTime / .22f);
            EyesShut = Mathf.MoveTowards(EyesShut, Mind.EyesShut ? 1f : 0f, Time.deltaTime / (Mind.EyesShut ? .35f : .12f)); // slowly shut, wide open at once
        }

        /// <summary>One line about how they behaved, for the arrival card.</summary>
        public string Summary
        {
            get
            {
                if (Mind == null) return "";
                int n = Mind.Snaps; string times = n == 1 ? "once" : n == 2 ? "twice" : n + " times";
                switch (Who.need)
                {
                    case "phone": return n == 0 ? $"Kept off the phone, except the {Mind.Fed} you allowed" : $"Looked at the phone {times} without asking";
                    case "mirror": return n == 0 ? "Arrived looking perfect, and on purpose" : $"Watched the mirror instead of the road {times}";
                    case "tired": return n == 0 ? "Stayed awake the whole way" : $"Nodded off {times}";
                    case "thrill": return n == 0 ? "Behaved, somehow" : $"Floored it {times} without asking";
                    case "temper": return n == 0 ? "Kept it together" : $"Lost it at traffic {times}";
                    case "smoke": return Mind.Fed == 0 ? "Made it without a cigarette" : $"Smoked {Mind.Fed}. Still quitting";
                    default: return "Exactly as expected";
                }
            }
        }

        public void TestNeed(float level) => Mind?.TestLevel(level);
        public string Status() => Mind == null ? "nobody in particular" :
            System.FormattableString.Invariant($"{Who.@short}: {Who.need} {Mind.Level:F2} busy={Mind.Busy:F1} own={Mind.OnTheirOwn} eyes down={EyesDown:F1} shut={EyesShut:F1} shock={Mind.Shock:F2} wander={Mind.Wander:F3} snaps={Mind.Snaps} fed={Mind.Fed} incidents/h={(traffic != null && traffic.Sim != null ? traffic.Sim.IncidentsPerHour : -1f):F2}");
    }
}
