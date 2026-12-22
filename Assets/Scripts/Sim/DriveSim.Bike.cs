using UnityEngine;
using SurviveI95.World;

namespace SurviveI95.Sim
{
    /// <summary>
    /// Motorcycles (7.5). A bike turns by leaning, and it stays up only by balancing: bike and rider are a mass on top of
    /// two thin tires, so gravity tips a leaned bike further over and only the turn (the sideways pull of the tires) holds
    /// it up. In a steady turn the two cancel, tan(lean) = cornering g. The rider's hands steer to bring the lean they want:
    /// to roll into a right turn they first steer a touch left (countersteering), which throws the wheels out from under
    /// the bike and lets it fall right; to stand it up they turn harder into the curve. Nothing here is scripted: the turn
    /// is what holds the bike up, so when the tires can't give it (too much lean for the grip, the brakes grabbed
    /// mid-corner, sand or grass) the bike falls into the turn and slides away (a low-side). Past the lean where the pegs,
    /// floorboards or pipes touch, they scrape; past that the hard parts lever the tires off the road.
    /// </summary>
    public partial class DriveSim
    {
        /// <summary>A two-wheeler: its sheet gives the lean where something touches the road.</summary>
        public bool IsBike => Car.maxLean > 0f;
        /// <summary>The lean (rad, + = leaning right), how fast it's changing (rad/s), and the lean the rider is asking for.</summary>
        public float Lean, LeanRate, LeanWanted;
        /// <summary>How hard a peg, floorboard or pipe is dragging on the road (0 = clear, 1 = at the hard parts).</summary>
        public float Scrape;
        /// <summary>Down: the bike on its side and sliding, from the moment it fell. DownSide is the side it lies on (+1 right),
        /// FallCause what put it there, and FallSpeed how fast it was going (m/s). The rider leaves the bike at the fall.</summary>
        public bool Down; public float DownSide, DownTime, FallSpeed; public string FallCause = ""; public int Falls;
        /// <summary>The rider's own velocity at the fall, along the road and across it (m/s): what they're thrown with.</summary>
        public float RiderSpeedS, RiderSpeedLat;
        float overGrip, bikeSlide;
        /// <summary>The cornering grip the tires had left on the last step (m/s²), and what holding the lean needed: for tests.</summary>
        public float BikeCap, BikeNeeded;

        /// <summary>A bike's balance comes with speed: below about 2 m/s (a walking pace) the rider's feet hold it up and the
        /// bars steer it directly; it rides on its lean from about 5 m/s.</summary>
        float BikeRide => Mathf.Clamp01((Mathf.Abs(Speed) - 2f) / 3f);

        /// <summary>The most lean a rider asks for: about 85% of the tires' grip, as a quick street rider uses (the rest is the
        /// margin for a bump or a patch of sand), or the clearance, whichever comes first.</summary>
        public float LeanLimit(float mu) => Mathf.Min(Car.maxLean * Mathf.Deg2Rad, Mathf.Atan(mu * .85f));

        /// <summary>The bike's centre of gravity with its rider (m).</summary>
        float BikeCg => Car.cgHeight > 0f ? Car.cgHeight : .6f;

        void ResetBike()
        {
            Lean = LeanRate = LeanWanted = Scrape = overGrip = bikeSlide = 0f;
            Down = false; DownSide = DownTime = FallSpeed = RiderSpeedS = RiderSpeedLat = 0f; FallCause = "";
        }

        /// <summary>The bike goes down: it lies over on the side it fell to and slides; the rider leaves it with its speed.</summary>
        public void Fall(string cause, float side)
        {
            if (Down || !IsBike) return;
            Down = true; Falls++; FallCause = cause; DownTime = 0f; FallSpeed = Mathf.Abs(Speed);
            DownSide = side != 0f ? Mathf.Sign(side) : (Lean >= 0f ? 1f : -1f);
            float c = Mathf.Cos(Theta), s = Mathf.Sin(Theta);
            RiderSpeedS = Speed * c - SideSpeed * s; RiderSpeedLat = Speed * s + SideSpeed * c;
            // The bike itself takes a beating however it went down; a hard hit or a fast slide wrecks it.
            TakeDamage(Mathf.Clamp(.35f + FallSpeed / 40f, .35f, 1f), FallSpeed, DownSide);
            LastHitKind = "fall: " + cause;
        }

        void IntegrateBike(RoutePath path, DriveInput input, float mu, float h)
        {
            float v = Speed, va = Mathf.Abs(v), L = Car.wheelbase, hcg = BikeCg, ride = BikeRide;
            float clearance = Car.maxLean * Mathf.Deg2Rad;

            // The grip the tires have left for cornering once braking or the engine takes its share (the friction circle).
            float along = Mathf.Clamp01(Mathf.Abs(LongAccel) / Mathf.Max(.1f, mu * G * BrakeGrip));
            float cap = mu * G * Mathf.Sqrt(1f - along * along) * Mathf.Min(roadGripF, roadGripR);

            // The rider: the lean the bars ask for (keys and stick give a share of the most they'd use), rolled in no faster
            // than this bike flicks over. Braking hard sits the bike up (the brake pulls the front tire's contact patch,
            // which is off to the side when leaned, and steers the bike upright), so it runs wide rather than turning tighter.
            float brakeUp = 1f - .5f * Mathf.Clamp01(brakeNow * Car.brake / Mathf.Max(1f, mu * G));
            LeanWanted = Mathf.Clamp(Steer, -1f, 1f) * LeanLimit(mu) * ride * brakeUp;
            float rateMax = (Car.leanRate > 0f ? Car.leanRate : 60f) * Mathf.Deg2Rad;
            float err = LeanWanted - Lean, rateAbs = Mathf.Min(rateMax, Mathf.Abs(err) * 7f);
            if (Mathf.Abs(LeanWanted) > Mathf.Abs(Lean) && err * LeanWanted > 0f)
            {
                // Rolling in, the rider eases the roll in time to stop at the lean they want: at that lean the tires have
                // little to spare beyond holding it up, and stopping the roll takes that spare.
                float phi = Mathf.Abs(LeanWanted);
                float spare = Mathf.Max(.3f, (cap * Mathf.Cos(phi) - G * Mathf.Sin(phi)) / hcg);
                rateAbs = Mathf.Min(rateAbs, Mathf.Sqrt(2f * spare * .6f * Mathf.Abs(err)));
            }
            float rateWant = Mathf.Sign(err) * rateAbs;
            float rollAccWant = (rateWant - LeanRate) * 14f;
            // The turn that rolls it that way: from the balance of a leaned mass, h·φ'' = g·sin φ − a·cos φ.
            float ayWant = (G * Mathf.Sin(Lean) - hcg * rollAccWant) / Mathf.Cos(Lean);
            // The tires build their force over a short roll (their relaxation length, about a quarter metre) and can't
            // give more than their grip. Asking for more than that, they slide and the bike starts to fall.
            // A rider who wants to roll faster than the grip allows simply rolls slower; the tires let go only when they can't
            // even hold the lean the bike is at (the turn it needs just to stay up is more than they have), for longer than a
            // bump lasts.
            float ay = Mathf.Clamp(ayWant, -cap, cap);
            float needed = G * Mathf.Tan(Mathf.Min(Mathf.Abs(Lean), 1.4f));
            BikeCap = cap; BikeNeeded = needed;
            overGrip = needed > cap * 1.02f ? overGrip + h : Mathf.Max(0f, overGrip - h * 2f);
            if (overGrip > .08f) ay = Mathf.Sign(Lean) * cap * .8f; // sliding: a tire past its peak holds less
            float follow = 1f - Mathf.Exp(-h * Mathf.Max(va, 1f) / .25f);
            float ayNow = Mathf.Lerp(LateralAccel, ay, follow);

            // The lean itself: gravity against the turn.
            float rollAcc = (G * Mathf.Sin(Lean) - ayNow * Mathf.Cos(Lean)) / hcg;
            // Past the clearance something touches and holds it up, stiffly; that's the scrape.
            float past = Mathf.Abs(Lean) - clearance;
            Scrape = past > 0f ? Mathf.Clamp01(past / (6f * Mathf.Deg2Rad)) : 0f;
            // Only while the tires grip: a peg on the road doesn't hold up a bike that's sliding out from under it.
            if (past > 0f && overGrip < .05f) rollAcc -= Mathf.Sign(Lean) * (past * 600f + Mathf.Max(0f, LeanRate * Mathf.Sign(Lean)) * 30f);
            if (ride < 1f)
            {
                // At a crawl the feet and the bars hold it: the lean just eases back to upright.
                rollAcc = Mathf.Lerp(-Lean * 60f - LeanRate * 15f, rollAcc, ride);
            }
            LeanRate += rollAcc * h;
            Lean += LeanRate * h;
            if (past > 8f * Mathf.Deg2Rad) { Fall(overGrip > .08f ? "lost grip" : "hard parts", Lean); return; } // the frame levers the tires off
            if (Mathf.Abs(Lean) > 65f * Mathf.Deg2Rad) { Fall(overGrip > 0f ? "lost grip" : "fell", Lean); return; }

            // Where it goes: riding, the turn is the tires' pull; at a crawl the bars steer it directly.
            float barLock = Steer * MaxWheelAngle;
            float kinematicYaw = v / L * Mathf.Tan(barLock);
            float ridingYaw = ayNow / Mathf.Max(1f, v);
            YawRate = Mathf.Lerp(kinematicYaw, ridingYaw, ride);
            LateralAccel = Mathf.Lerp(YawRate * v, ayNow, ride);
            // The front wheel's angle, for the bars you see: the geometry of the turn (countersteer shows in it).
            WheelAngle = Mathf.Lerp(barLock, Mathf.Atan(L * ayWant / Mathf.Max(4f, v * v)), ride);
            FrontSlip = RearSlip = 0f;
            // A tire that's sliding lets the bike drift outward a little before it goes down.
            float drift = overGrip > .05f ? -Mathf.Sign(ayWant) * Mathf.Min(3f, (Mathf.Abs(ayWant) - cap) * .3f) : 0f;
            bikeSlide = Mathf.MoveTowards(bikeSlide, drift, h * 8f);
            SideSpeed = bikeSlide;

            float k = path.Curvature(S);
            float cos = Mathf.Cos(Theta), sin = Mathf.Sin(Theta);
            float sDot = (Speed * cos - SideSpeed * sin) / Mathf.Max(0.3f, 1f - k * Lateral);
            S += sDot * h;
            Lateral += (Speed * sin + SideSpeed * cos) * h;
            Theta = Mathf.Repeat(Theta + (YawRate - k * sDot) * h + Mathf.PI, Mathf.PI * 2f) - Mathf.PI;
        }

        /// <summary>
        /// The bike down: on its side it slides, about half a g of grinding on asphalt (more on grass), turning slowly as it
        /// goes, and lies over the rest of the way. The engine cuts out (the tip-over switch every modern bike has).
        /// </summary>
        void StepFallen(RoutePath path, float dt)
        {
            DownTime += dt;
            // Falling the rest of the way onto its side, like a pole tipping over, then lying there.
            float target = DownSide * 85f * Mathf.Deg2Rad;
            if (Mathf.Abs(Lean) < Mathf.Abs(target)) { LeanRate += G * Mathf.Sin(Mathf.Max(.15f, Mathf.Abs(Lean))) / BikeCg * DownSide * dt; Lean += LeanRate * dt; }
            if (Mathf.Abs(Lean) >= Mathf.Abs(target)) { Lean = target; LeanRate = 0f; }
            float half = path.HalfWidth(S);
            OffRoad = Lateral > half + RightShoulder || Lateral < -half - LeftShoulder;
            float decel = (OffRoad ? 6.5f : 4.9f) * dt;
            float v = Mathf.Sqrt(Speed * Speed + SideSpeed * SideSpeed);
            float scale = v > decel ? (v - decel) / v : 0f;
            Speed *= scale; SideSpeed *= scale;
            YawRate = Mathf.MoveTowards(YawRate, 0f, .8f * dt);
            LateralAccel = 0f; LongAccel = -decel / dt * (v > 0f ? 1f : 0f); Steer = 0f; WheelAngle = 0f; Scrape = v > .5f ? 1f : 0f;
            float k = path.Curvature(S);
            float cos = Mathf.Cos(Theta), sin = Mathf.Sin(Theta);
            float sDot = (Speed * cos - SideSpeed * sin) / Mathf.Max(0.3f, 1f - k * Lateral);
            S += sDot * dt;
            Lateral += (Speed * sin + SideSpeed * cos) * dt;
            Theta = Mathf.Repeat(Theta + (YawRate - k * sDot) * dt + Mathf.PI, Mathf.PI * 2f) - Mathf.PI;
        }
    }
}
