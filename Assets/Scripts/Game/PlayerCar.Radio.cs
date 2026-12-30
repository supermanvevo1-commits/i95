using System.Collections.Generic;
using SurviveI95.Sim;
using UnityEngine;

namespace SurviveI95.Game
{
    /// <summary>
    /// What the radio and the phone share in the car (M7d, M7e): the screen in the dashboard, the driver's eyes when they leave the
    /// road, and the one free hand. Looking away and driving one-handed cost what they cost for the driver's own bad habits (DriverMind).
    /// </summary>
    public partial class PlayerCar
    {
        /// <summary>The screen in the middle of the dashboard.</summary>
        public DashScreen Dash { get; private set; }
        /// <summary>What leans on the springs in a rig: the tractor.</summary>
        public Transform RigBody => rigBody;

        /// <summary>The car radio: stations, sound and keys (M7d).</summary>
        public CarRadio Radio { get; private set; }
        /// <summary>The mouse is choosing a station, so it doesn't turn the head.</summary>
        bool MouseTaken => Radio != null && Radio.ListOpen;

        void AddDash() { Dash = gameObject.AddComponent<DashScreen>(); Dash.Init(this); Radio = gameObject.AddComponent<CarRadio>(); Radio.Init(this); Climate = gameObject.AddComponent<CabinClimate>(); Climate.Init(this); Lever = gameObject.AddComponent<ShiftLever>(); Lever.Init(this); Trouble = gameObject.AddComponent<Roadside>(); Trouble.Init(this); }
        /// <summary>What's wrong with the car, and getting it put right (9.5).</summary>
        public Roadside Trouble { get; private set; }
        /// <summary>The shift lever, in cars whose model has none of its own.</summary>
        public ShiftLever Lever { get; private set; }
        /// <summary>The air conditioning.</summary>
        public CabinClimate Climate { get; private set; }

        /// <summary>From the driver's seat, looking down at the radio: the mouse wheel is on the volume knob instead of the cruise control.</summary>
        public bool AtKnob => Knobbed() == DashScreen.Volume;
        /// <summary>Looking at the air conditioning's knob: the mouse wheel is on that one.</summary>
        public bool AtFan => Knobbed() == DashScreen.Fan;
        /// <summary>The knob the driver is looking at, or -1.</summary>
        int Knobbed()
        {
            if (!Cockpit || InMenu || OnFoot || Glance > .3f || LookingBack || Dash == null || Radio == null || Sim.IsBike || chaseCamera == null) return -1; var eye = chaseCamera.transform;
            float Off(Vector3 at) => Vector3.Angle(eye.forward, Dash.InWorld(at) - eye.position); float volume = Mathf.Min(Off(Dash.VolumeKnob) - 2f, Off(Dash.ScreenAt)), fan = Off(Dash.FanKnob);
            return fan < 9f && fan < volume ? DashScreen.Fan : volume < 9f ? DashScreen.Volume : -1;
        }
        /// <summary>A turn of the mouse wheel goes to the volume when the station wheel is open or the driver is looking at the knob, and to the fan when they look at that. True if it did.</summary>
        public bool ScrollKnob(int notches)
        {
            if (Radio == null) return false; if (!Radio.ListOpen && AtFan && Climate != null && Climate.Has) { Climate.Turn(notches > 0 ? 1 : -1); lookIdle = 0f; return true; }
            if (!Radio.ListOpen && !AtKnob) return false; Radio.Louder(notches); lookIdle = 0f; return true;
        }

        // ---- the eyes
        readonly Dictionary<string, (float amount, Vector3 at)> looks = new Dictionary<string, (float, Vector3)>();
        float eyesOff, eyesYaw, eyesPitch;
        /// <summary>How far the driver's eyes are off the road for the radio or the phone: 0 up, 1 all the way.</summary>
        public float EyesOff => eyesOff;
        /// <summary>Where they are looking then, in degrees from straight ahead: right, and down.</summary>
        public float EyesOffYaw => eyesYaw;
        public float EyesOffPitch => eyesPitch;

        /// <summary>
        /// Someone wants the driver's eyes on a point in the car (car space), this much: 0 lets go. The one who wants it most wins. Say it once
        /// when it changes; the eyes glide there and back by themselves in about a quarter of a second.
        /// </summary>
        public void LookDown(string who, float amount, Vector3 at) { if (amount <= 0f) looks.Remove(who); else looks[who] = (Mathf.Clamp01(amount), at); }

        void UpdateEyes()
        {
            float amount = 0f; Vector3 at = default; foreach (var l in looks.Values) if (l.amount > amount) { amount = l.amount; at = l.at; }
            if (InMenu || Sim.Down) amount = 0f;
            if (amount > 0f)
            {
                var way = at - cockpitEye; float yaw = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg, down = Mathf.Atan2(-way.y, new Vector2(way.x, way.z).magnitude) * Mathf.Rad2Deg; float ease = eyesOff < .05f ? 1f : 1f - Mathf.Exp(-Time.deltaTime * 12f);
                eyesYaw = Mathf.Lerp(eyesYaw, yaw, ease); eyesPitch = Mathf.Lerp(eyesPitch, down, ease);
            }
            eyesOff = Mathf.MoveTowards(eyesOff, amount, Time.deltaTime / .22f);
        }

        /// <summary>The camera's share of it: the head turns most of the way and the eyes do the rest, so the road stays at the edge of the view.</summary>
        float GazeYaw => eyesYaw * .62f * Mathf.SmoothStep(0f, 1f, eyesOff);
        float GazePitch => eyesPitch * .72f * Mathf.SmoothStep(0f, 1f, eyesOff);

        // ---- the free hand
        /// <summary>Who has the driver's right hand: "phone", "radio", "climate", or nobody.</summary>
        public string HandBy { get; private set; } = "";
        static int HandRank(string who) => who == "phone" ? 2 : who == "" ? 0 : 1;
        /// <summary>Asks for the right hand. The phone takes it from the knobs, never the other way round; the radio and the air conditioning take turns.</summary>
        public bool TakeHand(string who) { if (HandBy != who && HandRank(HandBy) > HandRank(who)) return false; HandBy = who; return true; }
        public void FreeHand(string who) { if (HandBy == who) HandBy = ""; }

        /// <summary>One hand on the wheel and eyes in the cabin let the car wander, a little and a little more, the same as the driver's own habits do.</summary>
        DriveInput Distracted(DriveInput input)
        {
            float w = Mathf.Max(HandBy != "" ? .025f : 0f, .05f * eyesOff); if (w <= 0f || InMenu) return input;
            float slow = (Mathf.PerlinNoise(Time.fixedTime * .33f, 17.3f) - .5f) * 2f, speed = Mathf.Clamp01(Mathf.Abs(Sim.Speed) / 12f);
            input.Steer = Mathf.Clamp(input.Steer + slow * w * speed * Sim.KeySteer(10f) * (Sim.IsBike ? .5f : 1f), -1f, 1f); return input;
        }
    }
}
