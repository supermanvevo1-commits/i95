using UnityEngine;

namespace SurviveI95.Sim
{
    /// <summary>
    /// A trailer on its hitch (7.4): a rigid body pinned at the hitch, riding on its own axle (a semi's tandem, a camper's or
    /// a boat trailer's axles) at the back. The hitch drags its front where the towing vehicle goes; its tires keep its back
    /// from sliding sideways. That alone gives the real behavior: on a curve the trailer cuts inside (off-tracking); in a
    /// lane change it lags, then swings past and settles (a quick swerve shakes the trailer harder than the tractor: the
    /// "rearward amplification" behind most trailer rollovers); and a trailer with too little weight on its hitch, too far
    /// back on its axle, snakes more the faster it goes until, past a critical speed, it won't settle at all.
    ///
    /// Conventions as in DriveSim: x forward, y to the right, yaw rate positive turning right. Angle is the trailer's heading
    /// against the towing vehicle's (positive: the trailer points to the right of it). No scene objects, so it runs on a server.
    /// For the player the trailer and the truck push on each other through the hitch (DriveSim solves both together); for
    /// traffic the truck drives the trailer one way (StepTowed).
    /// </summary>
    public class Trailer
    {
        /// <summary>Mass (kg), hitch to the middle of its axles (m), the share of its weight on the hitch (a semi's kingpin
        /// about 0.45, a camper's ball about 0.12), its body's length and width (m), its tires' grip (g) and the lateral
        /// acceleration that tips it over (g).</summary>
        public float Mass, HitchToAxle, HitchShare, BodyLength, Width, Grip, RolloverG;
        public float TireB = 7f, TireC = 1.6f; // truck tires (DriveSim's "truck")
        /// <summary>The hitch's own friction against swinging (N·m per rad/s): a fifth wheel's greased plate, a ball's little.</summary>
        public float HitchDamping;

        /// <summary>Hitch to the trailer's center of mass: where it must sit for that share of its weight to rest on the hitch.</summary>
        public float HitchToCg => HitchToAxle * (1f - HitchShare);
        public float CgToAxle => HitchToAxle - HitchToCg;
        /// <summary>Resistance to turning about its own center (a box of its size, evenly loaded).</summary>
        public float Inertia => Mass * (BodyLength * BodyLength + Width * Width) / 12f;
        public float HitchInertia => Inertia + Mass * HitchToCg * HitchToCg;
        /// <summary>Weight on the trailer's own axles (kg).</summary>
        public float AxleMass => Mass * (1f - HitchShare);

        /// <summary>Heading against the towing vehicle (rad), its own yaw rate (rad/s), the sideways acceleration at its center
        /// (m/s², + right), its axle's slip angle (rad) and sideways tire force (N).</summary>
        public float Angle, YawRate, LateralAccel, Slip, AxleForce;

        public static Trailer From(CarHandling c)
        {
            if (c == null || c.trailerMass <= 0f) return null;
            var t = new Trailer
            {
                Mass = c.trailerMass, HitchToAxle = c.trailerAxle > 0f ? c.trailerAxle : 4f, HitchShare = c.hitchShare > 0f ? c.hitchShare : .12f,
                BodyLength = c.trailerLength > 0f ? c.trailerLength : 6f, Width = c.trailerWidth > 0f ? c.trailerWidth : 2.4f,
                Grip = c.gripG, RolloverG = c.rolloverG > 0f ? c.rolloverG : .6f
            };
            // Truck and trailer tires: tall, stiff sidewalls under a heavy load; a light trailer's small tires much the same shape.
            if (c.trailerTire == "allseason") { t.TireB = 13f; t.TireC = 1.45f; }
            t.HitchDamping = c.hitchAhead >= 0f ? .02f * t.HitchInertia : .004f * t.HitchInertia;
            return t;
        }

        public void Reset() { Angle = YawRate = LateralAccel = Slip = AxleForce = 0f; }

        /// <summary>The sideways force on the axle (N, + right) from the hitch's velocity in the trailer's frame, at its own yaw rate.</summary>
        public float TireForce(float hitchVx, float hitchVy, float peak)
        {
            float vy = hitchVy - HitchToAxle * YawRate;
            Slip = Mathf.Atan2(vy, Mathf.Max(1f, Mathf.Abs(hitchVx)));
            return AxleForce = -peak * Mathf.Sin(TireC * Mathf.Atan(TireB * Slip));
        }

        public float Peak(float lateralShare = 1f) => Grip * 9.81f * AxleMass * lateralShare;

        /// <summary>
        /// One way, for traffic: the hitch moves as the truck goes (its velocity and acceleration given in the trailer's own
        /// frame) and the trailer follows, swinging about the hitch. towYawRate is the truck's, for the hitch's friction.
        /// Below a walking pace it simply follows the hitch the way a trailer's wheels roll. Returns its new yaw rate.
        /// </summary>
        public float StepTowed(float hitchVx, float hitchVy, float hitchAy, float towYawRate, float dt)
        {
            float speed = Mathf.Abs(hitchVx);
            float kinematic = hitchVy / Mathf.Max(1f, HitchToAxle);
            if (speed < 1.5f) { YawRate = kinematic; LateralAccel = 0f; return YawRate; }
            int n = Mathf.Clamp(Mathf.CeilToInt(dt / .004f), 1, 12); float h = dt / n;
            for (int i = 0; i < n; i++)
            {
                float ft = TireForce(hitchVx, hitchVy, Peak());
                // About the hitch: the hitch's sideways acceleration swings the trailer's mass, the axle's tires hold its back.
                float yawAcc = (Mass * HitchToCg * hitchAy - HitchToAxle * ft - HitchDamping * (YawRate - towYawRate)) / HitchInertia;
                float dyn = YawRate + yawAcc * h;
                YawRate = Mathf.Lerp(kinematic, dyn, Mathf.Clamp01((speed - 1.5f) / 3f));
                LateralAccel = hitchAy - HitchToCg * yawAcc; // at its center: the hitch's push, less the swing
            }
            return YawRate;
        }

        /// <summary>
        /// Solves a 4x4 linear system in place (Gaussian elimination with partial pivoting): a * x = b. For the truck and
        /// trailer pushing on each other through the hitch (DriveSim).
        /// </summary>
        public static void Solve4(float[,] a, float[] b, float[] x)
        {
            const int N = 4;
            for (int col = 0; col < N; col++)
            {
                int pivot = col; float best = Mathf.Abs(a[col, col]);
                for (int r = col + 1; r < N; r++) if (Mathf.Abs(a[r, col]) > best) { best = Mathf.Abs(a[r, col]); pivot = r; }
                if (pivot != col)
                {
                    for (int k = 0; k < N; k++) { float tmp = a[col, k]; a[col, k] = a[pivot, k]; a[pivot, k] = tmp; }
                    float tb = b[col]; b[col] = b[pivot]; b[pivot] = tb;
                }
                float d = a[col, col]; if (Mathf.Abs(d) < 1e-9f) d = 1e-9f;
                for (int r = col + 1; r < N; r++)
                {
                    float f = a[r, col] / d; if (f == 0f) continue;
                    for (int k = col; k < N; k++) a[r, k] -= f * a[col, k];
                    b[r] -= f * b[col];
                }
            }
            for (int r = N - 1; r >= 0; r--)
            {
                float s = b[r];
                for (int k = r + 1; k < N; k++) s -= a[r, k] * x[k];
                x[r] = s / (Mathf.Abs(a[r, r]) < 1e-9f ? 1e-9f : a[r, r]);
            }
        }
    }
}
