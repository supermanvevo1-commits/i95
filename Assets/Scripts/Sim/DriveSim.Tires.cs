using UnityEngine;

namespace SurviveI95.Sim
{
    /// <summary>
    /// Tires after a spike strip (8.7). The spikes are hollow quills: they stay in the tire and let the air out over about 20
    /// seconds instead of bursting it, so the driver keeps some control. On the rims the car still rolls, at 30 mph or so,
    /// wandering, with much less grip.
    /// </summary>
    public partial class DriveSim
    {
        /// <summary>How flat the tires are: 0 fine, 1 on the rims.</summary>
        public float Flat { get; private set; }
        /// <summary>Air is going out.</summary>
        public bool Leaking { get; private set; }
        const float LeakSeconds = 20f, RimSpeed = 14f;

        public void Puncture(float seconds = LeakSeconds) { if (IsBike) return; Leaking = true; leakOver = seconds; } float leakOver = LeakSeconds;
        /// <summary>A wheel changed, or the hole sealed.</summary>
        public void FixTires() => ResetTires();

        void StepTires(ref DriveInput input, float dt)
        {
            if (Leaking) Flat = Mathf.MoveTowards(Flat, 1f, dt / leakOver);
            if (Flat <= 0f || Mathf.Abs(Speed) < 2f) return;
            // The wheels wander and tug, never the same way for long.
            input.Steer = Mathf.Clamp(input.Steer + Flat * .06f * Mathf.Sin(S * .045f) + Flat * .04f * Mathf.Sin(S * .11f + 1f), -1f, 1f);
        }

        float FlatGrip => 1f - .4f * Flat;
        /// <summary>Flat rubber drags: the faster you push it, the harder it holds you back.</summary>
        float FlatDrag => Flat * (.6f + 3.2f * Mathf.Max(0f, Mathf.Abs(Speed) - RimSpeed) / RimSpeed);
        void ResetTires() { Flat = 0f; Leaking = false; }
    }
}
