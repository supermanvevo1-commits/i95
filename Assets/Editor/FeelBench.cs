using System;
using System.Collections.Generic;
using System.Text;
using SurviveI95.Sim;
using SurviveI95.World;
using UnityEngine;

namespace SurviveI95.EditorTools
{
    /// <summary>
    /// How each car drives, measured the way road testers and vehicle engineers measure it (7.3), without Play mode, so two
    /// cars of the same class can be told apart by numbers before anyone drives them: launch, the 50-70 mph pass, braking,
    /// grip held on a circle, how quickly the car answers a turn of the wheel (a step steer, as in ISO 7401) and how much it
    /// understeers, what the throttle does in a turn (a front-drive car pushes wide, a rear-drive one swings its tail), lifting
    /// off in a turn, how it behaves past the limit, a keyboard lane change, and the ride. Live bridge: `feelbench [car|cars]`.
    /// </summary>
    public static class FeelBench
    {
        const float Dt = 1f / 60f, G = 9.81f, Mph = DriveSim.MetersPerSecondToMph;
        /// <summary>The player's cars, in the order F5 steps through them.</summary>
        public static readonly string[] Player = { "sedan", "sport_sedan", "muscle", "pickup" };
        /// <summary>Every car (not truck or motorcycle), for the table in VEHICLES.md.</summary>
        public static readonly string[] Cars = { "sedan", "sport_sedan", "muscle", "pickup", "coupe", "hatchback", "convertible", "station_wagon", "luxury", "suv", "minivan", "taxi", "lifted_pickup" };

        public struct Feel
        {
            public string id, name; public float t60, ft60, pass, spin, skid, response, overshoot, understeer, powerCurve, powerSlip, powerCut, liftTuck, pastHeld, pastSlip, dodge, ride; public bool dodgeOk, tailFirst;
        }

        static DriveSim Start(RoutePath path, CarHandling car, float mph, float s = 12000f)
        {
            var d = new DriveSim(car); d.Reset(path, s); d.Lateral = 0f; d.Speed = mph / Mph; d.Gear = 'D';
            return d;
        }

        /// <summary>Keeps a car that's going round in circles on the painted lanes.</summary>
        static void Wrap(RoutePath path, DriveSim d)
        {
            float hw = path.HalfWidth(d.S) - .5f;
            d.Lateral = Mathf.Repeat(d.Lateral + hw, hw * 2f) - hw;
        }

        static float Hold(DriveSim d, float mph) => Mathf.Clamp01((mph / Mph - d.Speed) * 1.5f + .2f);

        public static Feel Measure(RoutePath path, CarHandling car)
        {
            var f = new Feel { id = car.id, name = car.name };
            DriveSmokeTest.Measure(path, car, out f.t60, out f.ft60, out _, out _);

            // The 50-70 mph pass, floored from a steady 50 (road testers' "passing" figure); and the most the tires spun on a launch.
            f.pass = DriveSmokeTest.Pass5070(path, car);
            var d = Start(path, car, 0f, 300f);
            d.Lateral = path.HalfWidth(d.S) - RoutePath.LaneWidth * 1.5f;
            for (int i = 0; i < 180; i++) { d.Step(path, new DriveInput { Throttle = 1f }, Dt); d.Theta = d.SideSpeed = d.YawRate = 0f; f.spin = Mathf.Max(f.spin, d.WheelSpin); }

            // Grip held on a circle at 45 mph: the wheel held at several angles around the limit, the most cornering any of them
            // holds over the last second of three (a skidpad test).
            float sum = 0f; int n = 0;
            foreach (float more in new[] { 1f, 1.2f, 1.4f, 1.65f, 1.9f, 2.2f })
            {
                d = Start(path, car, 45f); sum = 0f; n = 0;
                for (int i = 0; i < 180; i++)
                {
                    d.Step(path, new DriveInput { Steer = Mathf.Min(1f, d.SteerFor(car.gripG * G) * more), Throttle = Hold(d, 45f) }, Dt); Wrap(path, d);
                    if (i >= 120) { sum += Mathf.Abs(d.LateralAccel) / G; n++; }
                }
                f.skid = Mathf.Max(f.skid, sum / n);
            }

            // Step steer at 60 mph to a 0.4 g turn: time from the turn of the wheel to 90% of the steady yaw rate, the overshoot,
            // and the understeer (degrees of extra front-wheel angle per g of cornering beyond what the geometry needs).
            d = Start(path, car, 60f); float steer = d.SteerFor(.4f * G); var yaw = new List<float>();
            for (int i = 0; i < 240; i++) { d.Step(path, new DriveInput { Steer = steer, Throttle = Hold(d, 60f) }, Dt); Wrap(path, d); yaw.Add(Mathf.Abs(d.YawRate)); }
            float ss = 0f; for (int i = 200; i < 240; i++) ss += yaw[i] / 40f;
            f.response = -1f; float peak = 0f;
            for (int i = 0; i < yaw.Count; i++) { if (f.response < 0f && yaw[i] >= .9f * ss) f.response = (i + 1) * Dt; peak = Mathf.Max(peak, yaw[i]); }
            f.overshoot = ss > 0f ? peak / ss - 1f : 0f;
            float ay = Mathf.Abs(d.LateralAccel) / G, v = Mathf.Max(1f, d.Speed);
            float geometry = car.wheelbase * ss / v; // L / R, with R = v / yaw rate
            f.understeer = ay > .05f ? (Mathf.Abs(d.WheelAngle) - geometry) * Mathf.Rad2Deg / ay : 0f;

            // Floored in a steady 0.6 g turn at 40 mph: how much tighter (+) or wider (-) the turn gets over the next 1.5 s (a
            // front-drive car's nose pushes wide, a rear-drive car's tail swings the nose in), the most the car slides, and how
            // much of the engine's push traction control held back.
            d = Start(path, car, 40f); steer = d.SteerFor(.6f * G);
            for (int i = 0; i < 150; i++) { d.Step(path, new DriveInput { Steer = steer, Throttle = Hold(d, 40f) }, Dt); Wrap(path, d); }
            float k0 = d.YawRate / Mathf.Max(1f, d.Speed), ks = 0f, cut = 0f;
            for (int i = 0; i < 90; i++)
            {
                d.Step(path, new DriveInput { Steer = steer, Throttle = 1f }, Dt); Wrap(path, d);
                if (i >= 30) ks += d.YawRate / Mathf.Max(1f, d.Speed) / 60f;
                cut += d.TractionCut / 90f;
                f.powerSlip = Mathf.Max(f.powerSlip, Mathf.Abs(d.Beta) * Mathf.Rad2Deg);
            }
            f.powerCurve = ks / k0 - 1f; f.powerCut = cut;

            // Lifting off the throttle in a 0.7 g turn at 50 mph: the nose tucks in as the weight comes forward.
            d = Start(path, car, 50f); steer = d.SteerFor(.7f * G);
            for (int i = 0; i < 150; i++) { d.Step(path, new DriveInput { Steer = steer, Throttle = Hold(d, 50f) }, Dt); Wrap(path, d); }
            k0 = d.YawRate / Mathf.Max(1f, d.Speed); float kMax = k0;
            for (int i = 0; i < 60; i++) { d.Step(path, new DriveInput { Steer = steer }, Dt); Wrap(path, d); kMax = Mathf.Max(kMax, d.YawRate / Mathf.Max(1f, d.Speed)); }
            f.liftTuck = kMax / k0 - 1f;

            // Past the limit: the wheel turned half again as far as the tires can use, at 50 mph, for two seconds. A tire that
            // falls off sharply past its peak holds less, and the car slides further (stability control on, as it comes).
            d = Start(path, car, 50f); steer = Mathf.Min(1f, d.SteerFor(car.gripG * G) * 2.5f); sum = 0f; n = 0;
            float nose = 0f, tail = 0f;
            for (int i = 0; i < 120; i++)
            {
                d.Step(path, new DriveInput { Steer = steer, Throttle = Hold(d, 50f) }, Dt); Wrap(path, d);
                f.pastSlip = Mathf.Max(f.pastSlip, Mathf.Abs(d.Beta) * Mathf.Rad2Deg);
                nose = Mathf.Max(nose, Mathf.Abs(d.FrontSlip)); tail = Mathf.Max(tail, Mathf.Abs(d.RearSlip));
                if (i >= 60) { sum += Mathf.Abs(d.LateralAccel) / G; n++; }
            }
            f.pastHeld = sum / n; f.tailFirst = tail > nose;

            // A keyboard lane change at 60 mph (the steering bench's quickest clean dodge).
            var dodge = SteerBench.BestDodge(path, car.id, "new", 60f);
            f.dodge = dodge.time; f.dodgeOk = dodge.time > 0f;

            f.ride = RoadBench.RideRms(path, car, 70f, 6000f, out _);
            return f;
        }

        public static string Line(Feel f) => FormattableString.Invariant(
            $"{f.id}: 0-60 {f.t60:F1} s, 50-70 {f.pass:F1} s, launch spin {f.spin:F2}, 60-0 {f.ft60:F0} ft, grip {f.skid:F2} g, answers the wheel in {f.response:F2} s (overshoot {f.overshoot * 100f:F0}%), understeer {f.understeer:F1} deg/g, floored in a turn: path {f.powerCurve * 100f:+0;-0}% slide {f.powerSlip:F1} deg traction control {f.powerCut * 100f:F0}%, lift-off tuck {f.liftTuck * 100f:+0;-0}%, past the limit {f.pastHeld:F2} g slide {f.pastSlip:F0} deg {(f.tailFirst ? "tail" : "nose")} first, dodge {(f.dodgeOk ? f.dodge.ToString("F2") + " s" : "none clean")}, ride {f.ride:F2} m/s2");

        public static string Run(string which)
        {
            var path = RoutePath.Load(FloridaSliceBuilder.RouteId);
            var ids = which == "cars" ? Cars : which == "player" || string.IsNullOrEmpty(which) ? Player : new[] { which };
            var sb = new StringBuilder();
            foreach (var id in ids) sb.AppendLine(Line(Measure(path, CarHandling.Load(id))));
            return sb.ToString();
        }

        /// <summary>The table for VEHICLES.md.</summary>
        public static string Table(RoutePath path)
        {
            var sb = new StringBuilder();
            sb.AppendLine("## How they drive (7.3)");
            sb.AppendLine();
            sb.AppendLine("What sets cars of one class apart, measured on the feel bench (`feelbench cars`): which wheels drive, the tires, the steering ratio, the dampers, the balance, and how quickly the engine answers. \"Answers the wheel\" is the time from turning the wheel to 90% of the turn at 60 mph; understeer is how many degrees of extra front-wheel angle each g of cornering takes (more = safer and lazier). \"Floored in a turn\" is the change in the turn's tightness with the throttle floored in a 0.6 g turn at 40 mph: minus pushes wide (front drive), plus swings the tail (rear drive). \"Past the limit\" holds the wheel half again past what the tires can use: the grip held, how far it slides, and which end lets go first.");
            sb.AppendLine();
            sb.AppendLine("| Vehicle | Drive, tires, steering | 0-60 / 50-70 mph | Grip | Answers the wheel | Understeer | Floored in a turn | Lift-off | Past the limit | Lane change (keys, 60 mph) | Ride at 70 |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|");
            foreach (var id in Cars)
            {
                var car = CarHandling.Load(id); var f = Measure(path, car);
                string drive = (car.drive ?? "").ToUpperInvariant(), tire = string.IsNullOrEmpty(car.tire) ? "all-season" : car.tire == "allseason" ? "all-season" : car.tire == "allterrain" ? "all-terrain" : car.tire;
                string ratio = car.steerRatio > 0f ? car.steerRatio.ToString("F1", System.Globalization.CultureInfo.InvariantCulture) + ":1 steering" : "standard steering";
                sb.AppendLine(FormattableString.Invariant($"| {car.name} | {drive}, {tire}, {ratio} | {f.t60:F1} / {f.pass:F1} s | {f.skid:F2} g | {f.response:F2} s | {f.understeer:F1} deg/g | {f.powerCurve * 100f:+0;-0}%, slides {f.powerSlip:F1} deg, traction control {f.powerCut * 100f:F0}% | {f.liftTuck * 100f:+0;-0}% | {f.pastHeld:F2} g, slides {f.pastSlip:F0} deg, {(f.tailFirst ? "tail" : "nose")} first | {(f.dodgeOk ? f.dodge.ToString("F2") + " s" : "none clean")} | {f.ride:F2} m/s2 |"));
            }
            return sb.ToString();
        }
    }
}
