using System;
using System.Text;
using SurviveI95.Sim;
using SurviveI95.World;
using UnityEngine;

namespace SurviveI95.EditorTools
{
    /// <summary>
    /// Heavy vehicles and trailers (7.4), measured without Play mode the way truck engineers test them: the launch and the
    /// stop (with the air brakes' lag), how far the trailer cuts inside a tight turn against the geometry, the "rearward
    /// amplification" in a quick lane change (the trailer's peak sideways acceleration against the tractor's, SAE J2179
    /// style: one sine of steering at about 0.4 Hz and 0.15 g, 55 mph), how well the trailer's sway dies out after a nudge
    /// at each speed (and where it stops dying out: the critical speed), what a held key or a keyboard lane change does to
    /// a rig whose real limit is tipping over. Live bridge: `heavybench [vehicle]`.
    /// </summary>
    public static class HeavyBench
    {
        const float Dt = 1f / 60f, G = 9.81f, Mph = DriveSim.MetersPerSecondToMph;

        static DriveSim Start(RoutePath path, CarHandling car, float mph, float s = 12000f)
        {
            var d = new DriveSim(car); d.Reset(path, s); d.Lateral = 0f; d.Speed = mph / Mph; d.Gear = 'D';
            return d;
        }
        static void Wrap(RoutePath path, DriveSim d) { float hw = path.HalfWidth(d.S) - .5f; d.Lateral = Mathf.Repeat(d.Lateral + hw, hw * 2f) - hw; }
        static float Hold(DriveSim d, float mph) => Mathf.Clamp01((mph / Mph - d.Speed) * 1.5f + .3f);

        public static string Run(string id)
        {
            var path = RoutePath.Load(FloridaSliceBuilder.RouteId);
            var sb = new StringBuilder();
            foreach (var cid in id == "all" ? new[] { "semi", "tanker_gasoline", "box_truck", "fifth_wheel", "suv_boat" } : new[] { id })
            {
                var car = CarHandling.Load(cid);
                sb.AppendLine(Line(path, car));
            }
            if (id == "all" || id == "suv_boat") sb.AppendLine(Snaking(path));
            return sb.ToString();
        }

        /// <summary>The section for VEHICLES.md.</summary>
        public static string Table(RoutePath path)
        {
            var sb = new StringBuilder();
            sb.AppendLine("## Trucks and trailers (7.4)");
            sb.AppendLine();
            sb.AppendLine("Measured on the heavy bench (`heavybench`). Air brakes take about 0.45 s to build pressure (the federal rule). A tight turn: how far inside the trailer's wheels run against the tractor's back wheels, and the trailer's angle against the geometry of wheels that roll without sliding. Rearward amplification: in a quick lane change (one sine of steering, 0.4 Hz, 0.15 g, 55 mph), the trailer's peak sideways acceleration against the tractor's (studies give about 1.0-1.5 for single trailers, 1.6-2.2 for doubles); traffic's trailer (pulled one way by the truck) is checked against the full two-way physics on the same lane change. Sway: how quickly the trailer's swing dies out after a nudge (the damping ratio; 1 = it doesn't swing at all, 0 = it never stops). A held key: the most of the rollover threshold a keyboard turn reaches.");
            sb.AppendLine();
            foreach (var cid in new[] { "semi", "tanker_gasoline", "box_truck", "fifth_wheel", "suv_boat" }) sb.AppendLine("- " + Line(path, CarHandling.Load(cid)));
            sb.AppendLine("- " + Snaking(path));
            return sb.ToString();
        }

        static string Line(RoutePath path, CarHandling car)
        {
            var sb = new StringBuilder();
            float t60 = DriveSmokeTest.T60(path, car);
            var b = Start(path, car, 60f, 300f); b.Lateral = path.HalfWidth(b.S) - RoutePath.LaneWidth * 1.5f;
            float s0 = b.S, lagT = -1f, t = 0f;
            while (b.Speed > .25f && t < 30f) { b.Step(path, new DriveInput { Brake = 1f }, Dt); t += Dt; b.Theta = b.SideSpeed = b.YawRate = 0f; if (lagT < 0f && b.BrakeApplied > .95f) lagT = t; }
            float ft60 = (b.S - s0) * 3.281f;
            sb.Append(FormattableString.Invariant($"{car.id}: 0-60 {t60:F1} s (real {car.test060}), 60-0 {ft60:F0} ft (real {car.test600}), brakes full after {Mathf.Max(0f, lagT):F2} s"));
            var probe = new DriveSim(car);
            if (probe.Rig != null)
            {
                var rig = probe.Rig;
                // A tight turn at 20 mph: the trailer's angle against the geometry (a trailer whose wheels roll without sliding
                // points along the chord from the hitch circle: sin(angle) = hitch-to-axle / hitch radius; its tires slip a
                // little, so it runs a little wider), and how far inside it runs.
                var d = Start(path, car, 20f);
                float steer = d.SteerFor(.15f * G);
                for (int i = 0; i < 1500; i++) { d.Step(path, new DriveInput { Steer = steer, Throttle = Hold(d, 20f) }, Dt); Wrap(path, d); }
                float r = Mathf.Abs(d.YawRate) > 1e-3f ? d.Speed / Mathf.Abs(d.YawRate) : 0f; // the tractor's center
                float bRear = car.wheelbase * car.frontWeight, rRear = Mathf.Sqrt(Mathf.Max(1f, r * r - bRear * bRear));
                float rHitch = Mathf.Sqrt(rRear * rRear + car.hitchAhead * car.hitchAhead);
                float geo = Mathf.Asin(Mathf.Clamp(rig.HitchToAxle / rHitch, -1f, 1f)) * Mathf.Rad2Deg;
                float rAxle = Mathf.Sqrt(Mathf.Max(0f, rHitch * rHitch - rig.HitchToAxle * rig.HitchToAxle));
                sb.Append(FormattableString.Invariant($"; tight turn (tractor rear axle radius {rRear:F1} m): trailer angle {Mathf.Abs(d.Rig.Angle) * Mathf.Rad2Deg:F1} deg (geometry {geo:F1}), cuts {rRear - rAxle:F1} m inside"));

                // Rearward amplification: one sine of steering at 0.4 Hz, sized for about 0.15 g at the tractor, 55 mph.
                float amp = Find(a => PeakTractorG(path, car, a), .15f);
                Sine(path, car, amp, out float tractorG, out float trailerG, out float angle, out bool rolled);
                sb.Append(FormattableString.Invariant($"; lane change at 55 mph: tractor {tractorG:F2} g, trailer {trailerG:F2} g, rearward amplification {trailerG / Mathf.Max(.01f, tractorG):F2}, trailer swung {angle:F1} deg{(rolled ? ", ROLLED" : "")}"));
                // Traffic's one-way trailer (the truck pulls it, nothing pushes back) on the same lane change: it must swing alike.
                sb.Append(FormattableString.Invariant($" (traffic's trailer: {TowedSwing(path, car, amp):F1} deg)"));

                // Sway: a short nudge of the wheel, then hands steady: how fast the trailer's swing dies out (damping ratio
                // from successive peaks) at each speed.
                sb.Append("; sway damping");
                foreach (float mph in new[] { 45f, 55f, 65f, 75f })
                {
                    if (mph > car.topMph + 2f) continue;
                    float z = Damping(path, car, mph, out float hz);
                    sb.Append(FormattableString.Invariant($" {mph:F0}mph:{(float.IsNaN(z) ? (hz == -1f ? "JACKKNIFED" : hz == -2f ? "ROLLED" : "GROWING") : z >= .999f ? "no swing" : z.ToString("F2") + "@" + hz.ToString("F2") + "Hz")}"));
                }
            }
            if (car.rolloverG > 0f)
            {
                // A key held into a turn at 55 mph for three seconds: the keyboard asks for no more than the rig can take.
                var d = Start(path, car, 55f); float held = 0f, risk = 0f;
                for (int i = 0; i < 180; i++) { held += Dt; d.Step(path, new DriveInput { Steer = d.KeySteer(held), Throttle = Hold(d, 55f) }, Dt); Wrap(path, d); risk = Mathf.Max(risk, d.RollRisk); }
                sb.Append(FormattableString.Invariant($"; key held at 55: closest to tipping {risk * 100f:F0}%{(d.RolledOver ? " ROLLED" : "")}"));
                // The wheel thrown over and held at 55 mph: past its threshold it goes over.
                d = Start(path, car, 55f); float tRoll = -1f;
                for (int i = 0; i < 240 && tRoll < 0f; i++) { d.Step(path, new DriveInput { Steer = .7f, Throttle = Hold(d, 55f) }, Dt); Wrap(path, d); if (d.RolledOver) tRoll = i * Dt; }
                sb.Append(FormattableString.Invariant($"; wheel thrown over at 55: {(tRoll >= 0f ? $"rolled after {tRoll:F1} s" : "stayed up")}"));
            }
            var dodge = SteerBench.BestDodge(path, car.id, "new", 55f);
            sb.Append(FormattableString.Invariant($"; keyboard lane change at 55: {(dodge.time > 0f ? dodge.time.ToString("F2") + " s, lead " + dodge.lead.ToString("F2") : "none clean")}"));
            return sb.ToString();
        }

        /// <summary>The same sine lane change with traffic's trailer: towed one way from the tractor's motion.</summary>
        static float TowedSwing(RoutePath path, CarHandling car, float amp)
        {
            var d = Start(path, car, 55f); var towed = Trailer.From(car); float hb = d.HitchBehind, prevYaw = 0f, peak = 0f;
            const float Hz = .4f;
            for (int i = 0; i < 360; i++)
            {
                float t = i * Dt, steer = t < 1f / Hz ? amp * Mathf.Sin(2f * Mathf.PI * Hz * t) : 0f;
                d.Step(path, new DriveInput { Steer = steer, Throttle = Hold(d, 55f) }, Dt); Wrap(path, d);
                float yawAcc = (d.YawRate - prevYaw) / Dt; prevYaw = d.YawRate;
                float hx = d.Speed, hy = d.SideSpeed - hb * d.YawRate, ahx = d.LongAccel, ahy = d.LateralAccel - hb * yawAcc;
                float cs = Mathf.Cos(towed.Angle), sn = Mathf.Sin(towed.Angle);
                towed.StepTowed(hx * cs + hy * sn, -hx * sn + hy * cs, -ahx * sn + ahy * cs, d.YawRate, Dt);
                towed.Angle += (towed.YawRate - d.YawRate) * Dt;
                peak = Mathf.Max(peak, Mathf.Abs(towed.Angle) * Mathf.Rad2Deg);
            }
            return peak;
        }

        static float PeakTractorG(RoutePath path, CarHandling car, float amp) { Sine(path, car, amp, out float g, out _, out _, out _); return g; }

        /// <summary>The amplitude giving a target value, by bisection on a quantity that grows with it.</summary>
        static float Find(Func<float, float> f, float target)
        {
            float lo = .001f, hi = 1f;
            for (int k = 0; k < 18; k++) { float m = (lo + hi) / 2f; if (f(m) > target) hi = m; else lo = m; }
            return (lo + hi) / 2f;
        }

        static void Sine(RoutePath path, CarHandling car, float amp, out float tractorG, out float trailerG, out float angle, out bool rolled)
        {
            var d = Start(path, car, 55f); tractorG = trailerG = angle = 0f;
            const float Hz = .4f;
            for (int i = 0; i < 360; i++)
            {
                float t = i * Dt, steer = t < 1f / Hz ? amp * Mathf.Sin(2f * Mathf.PI * Hz * t) : 0f;
                d.Step(path, new DriveInput { Steer = steer, Throttle = Hold(d, 55f) }, Dt); Wrap(path, d);
                tractorG = Mathf.Max(tractorG, Mathf.Abs(d.LateralAccel) / G);
                if (d.Rig != null) { trailerG = Mathf.Max(trailerG, Mathf.Abs(d.Rig.LateralAccel) / G); angle = Mathf.Max(angle, Mathf.Abs(d.Rig.Angle) * Mathf.Rad2Deg); }
            }
            rolled = d.RolledOver;
        }

        /// <summary>A quarter-second nudge of the wheel, then the wheel held straight: the damping ratio of the trailer's swing
        /// (from the logarithmic decrement of its successive peaks) and its frequency. NaN when it doesn't die out.</summary>
        static float Damping(RoutePath path, CarHandling car, float mph, out float hz)
        {
            bool road = DriveSim.RoadInput; DriveSim.RoadInput = false; // the pavement's ripples would hide a swing that has died out
            try { return DampingOn(path, car, mph, out hz); } finally { DriveSim.RoadInput = road; }
        }

        static float DampingOn(RoutePath path, CarHandling car, float mph, out float hz)
        {
            var d = Start(path, car, mph); hz = 0f;
            var peaks = new System.Collections.Generic.List<(float t, float a)>();
            float prev = 0f, prev2 = 0f;
            for (int i = 0; i < 900; i++)
            {
                float t = i * Dt;
                d.Step(path, new DriveInput { Steer = t < .25f ? .12f : 0f, Throttle = Hold(d, mph) }, Dt); Wrap(path, d);
                float a = d.Rig.Angle;
                if (i > 2 && Mathf.Abs(prev) > Mathf.Abs(prev2) && Mathf.Abs(prev) >= Mathf.Abs(a) && Mathf.Abs(prev) > 1e-4f && t > .4f) peaks.Add((t - Dt, prev));
                prev2 = prev; prev = a;
                if (d.Jackknifed || d.RolledOver) { hz = d.Jackknifed ? -1f : -2f; return float.NaN; }
            }
            // Successive peaks of the same sign, a full swing apart, while the swing is still a real one (a twentieth of the first).
            float first = peaks.Count > 0 ? Mathf.Abs(peaks[0].a) : 0f;
            peaks.RemoveAll(p => Mathf.Abs(p.a) < first * .05f);
            float sum = 0f; int n = 0; float period = 0f;
            for (int k = 0; k + 2 < peaks.Count && k < 8; k++)
            {
                if (Mathf.Sign(peaks[k].a) != Mathf.Sign(peaks[k + 2].a)) continue;
                float ratio = Mathf.Abs(peaks[k].a / peaks[k + 2].a);
                if (ratio <= 1f) return float.NaN; // growing
                sum += Mathf.Log(ratio); n++; period += peaks[k + 2].t - peaks[k].t;
            }
            if (n == 0) { hz = 0f; return 1f; } // no swing back at all: settled straight
            float delta = sum / n; hz = n / period;
            return delta / Mathf.Sqrt(4f * Mathf.PI * Mathf.PI + delta * delta);
        }

        /// <summary>The sway nudge, step by step (live bridge: `heavytrace vehicle mph`).</summary>
        public static string Trace(string id, float mph)
        {
            var path = RoutePath.Load(FloridaSliceBuilder.RouteId); var car = CarHandling.Load(id);
            var d = Start(path, car, mph); var sb = new StringBuilder();
            for (int i = 0; i < 600; i++)
            {
                float t = i * Dt;
                d.Step(path, new DriveInput { Steer = t < .25f ? .12f : 0f, Throttle = Hold(d, mph) }, Dt); Wrap(path, d);
                if (i % 6 == 0) sb.AppendLine(FormattableString.Invariant($"t{t:F1} mph{d.Speed * Mph:F1} steer{d.Steer:F3} yaw{d.YawRate:F4} side{d.SideSpeed:F3} ang{d.Rig.Angle * Mathf.Rad2Deg:F3} tyaw{d.Rig.YawRate:F4} slipT{d.Rig.Slip * Mathf.Rad2Deg:F2} slipF{d.FrontSlip * Mathf.Rad2Deg:F2} slipR{d.RearSlip * Mathf.Rad2Deg:F2} ay{d.LateralAccel / G:F3} tay{d.Rig.LateralAccel / G:F3}"));
            }
            return sb.ToString();
        }

        /// <summary>The boat trailer with less and less weight on its ball: where its swing stops dying out.</summary>
        static string Snaking(RoutePath path)
        {
            var sb = new StringBuilder("suv_boat by tongue weight (sway damping at 55/65/75/85 mph):");
            foreach (float share in new[] { .12f, .08f, .04f, .01f })
            {
                var car = CarHandling.Load("suv_boat"); car.hitchShare = share;
                sb.Append(FormattableString.Invariant($" {share * 100f:F0}%:"));
                foreach (float mph in new[] { 55f, 65f, 75f, 85f })
                {
                    float z = Damping(path, car, mph, out _);
                    sb.Append(float.IsNaN(z) ? "unstable/" : z.ToString("F2", System.Globalization.CultureInfo.InvariantCulture) + "/");
                }
            }
            return sb.ToString();
        }
    }
}
