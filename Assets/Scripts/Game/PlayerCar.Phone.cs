using System;
using SurviveI95.Sim;
using UnityEngine;

namespace SurviveI95.Game
{
    /// <summary>What the phone (M7e) needs from the car: itself, the buttons it borrows while you're choosing, and how far the view leans in to the dashboard.</summary>
    public partial class PlayerCar
    {
        public PhoneLife Phone { get; private set; }
        void AddPhone() { Phone = gameObject.AddComponent<PhoneLife>(); Phone.Init(this); }

        /// <summary>The gamepad's d-pad, X and B, and the wheel's signal, high beam and hazard buttons are choosing on the phone, not working the car.</summary>
        public bool PhoneHasButtons => Phone != null && Phone.HasButtons;

        /// <summary>The number keys are the phone's right now, so not a truck load's or the counter's.</summary>
        public bool PhoneTakesNumbers => Phone != null && Phone.TakesNumbers;
        /// <summary>A trooper is at the window and waiting: the number keys are what you say to them (8.4).</summary>
        public bool TalkingToOfficer => Answering;

        /// <summary>Something else has the number keys, so they aren't gestures: a trooper, the phone, a gas station's counter, or a truck job's board and docks.</summary>
        bool NumbersTaken => Answering || PhoneTakesNumbers || Shop != null && Shop.Here != null || Haul != null && Haul.On && (Haul.AtDrop || Haul.Run != null && Haul.Run.Now == HaulRun.Stage.Board);

        /// <summary>Leaning in to read the car's own screen: it's small from the driver's seat.</summary>
        float LeanIn => Phone == null ? 1f : Mathf.Lerp(1f, .58f, Mathf.SmoothStep(0f, 1f, Phone.Lean));
    }
}
