using System.Text;
using SurviveI95.Sim;
using SurviveI95.World;
using UnityEngine;

namespace SurviveI95.EditorTools
{
    /// <summary>
    /// How each motorcycle rides (7.5), without Play mode: the lean a held key settles at and how quickly, whether the lean
    /// matches the turn (tan lean = cornering g, the balance every leaned bike obeys), countersteering at turn-in, a flick
    /// from one lean to the other, grabbing the brake mid-corner, riding onto grass leaned over, a shove from a car, and
    /// 0-60 and 60-0. Live bridge: `bikebench [bike|all]`.
    /// </summary>
    public static class BikeBench
    {
        const float Dt = 1f / 60f, G = 9.81f, Mph = DriveSim.MetersPerSecondToMph;
        public static readonly string[] Bikes = { "motorcycle_sport", "motorcycle_cruiser" };

        static DriveSim Start(RoutePath path, CarHandling car, float mph)
        {
            var d = new DriveSim(car); d.Reset(path, 12000f); d.Lateral = 0f; d.Speed = mph / Mph; d.Gear = 'D';
            return d;
        }

        static void Wrap(RoutePath path, DriveSim d)
        {
            float hw = path.HalfWidth(d.S) - .5f;
            d.Lateral = Mathf.Repeat(d.Lateral + hw, hw * 2f) - hw;
        }

        static float Hold(DriveSim d, float mph) => Mathf.Clamp01((mph / Mph - d.Speed) * 1.5f + .2f);
        static float Deg(float rad) => rad * Mathf.Rad2Deg;

        /// <summary>A held key at a speed, step by step: lean, cap, needed, along accel, road grip.</summary>
        public static string Trace(string id, float mph)
        {
            var path = RoutePath.Load(FloridaSliceBuilder.RouteId);
            var car = CarHandling.Load(id); var d = Start(path, car, mph); float held = 0f; var sb = new StringBuilder();
            for (int i = 0; i < 120 && !d.Down; i++)
            {
                held += Dt; d.Step(path, new DriveInput { Steer = d.KeySteer(held), Throttle = Hold(d, mph) }, Dt); Wrap(path, d);
                if (i % 4 == 0 || d.Down) sb.AppendLine(FormattableString($"{i * Dt:F2} lean {Deg(d.Lean):F1} want {Deg(d.LeanWanted):F1} rate {Deg(d.LeanRate):F0} cap {d.BikeCap:F2} need {d.BikeNeeded:F2} ay {d.LateralAccel:F2} long {d.LongAccel:F2} v {d.Speed:F1} load {d.FrontLoad:F2}/{d.RearLoad:F2} scrape {d.Scrape:F2}"));
            }
            sb.AppendLine(d.Down ? "DOWN " + d.FallCause : "up");
            return sb.ToString();
        }

        public static string Run(string which)
        {
            var path = RoutePath.Load(FloridaSliceBuilder.RouteId);
            var sb = new StringBuilder();
            foreach (var id in which == "all" || string.IsNullOrEmpty(which) ? Bikes : new[] { which })
                sb.AppendLine(Measure(path, CarHandling.Load(id)));
            return sb.ToString();
        }

        static string Measure(RoutePath path, CarHandling car)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"{car.name} (clearance {car.maxLean:F0} deg, grip {car.gripG:F2} g, flick {car.leanRate:F0} deg/s):");
            DriveSmokeTest.Measure(path, car, out float t60, out float ft60, out _, out _);
            sb.AppendLine($"  0-60 {t60:F1} s (real {car.test060:F1}), 60-0 {ft60:F0} ft (real {car.test600:F0})");

            // A key held at 40 mph: the lean it settles at, how long to 90% of it, the turn it makes, and the balance.
            foreach (float mph in new[] { 25f, 40f, 60f })
            {
                var d = Start(path, car, mph); float held = 0f, t90 = -1f, top = 0f; bool fell = false; float scrape = 0f;
                var lean = new float[240];
                for (int i = 0; i < 240; i++)
                {
                    held += Dt;
                    d.Step(path, new DriveInput { Steer = d.KeySteer(held), Throttle = Hold(d, mph) }, Dt); Wrap(path, d);
                    lean[i] = d.Lean; top = Mathf.Max(top, d.Lean); scrape = Mathf.Max(scrape, d.Scrape);
                    if (d.Down) { fell = true; break; }
                }
                if (fell) { sb.AppendLine($"  key held at {mph:F0} mph: FELL ({d.FallCause})"); continue; }
                float final = lean[239];
                for (int i = 0; i < 240; i++) if (lean[i] >= .9f * final) { t90 = (i + 1) * Dt; break; }
                float g = d.LateralAccel / G, balance = Deg(Mathf.Atan(g)) - Deg(final);
                float radius = d.Speed * d.Speed / Mathf.Max(.1f, Mathf.Abs(d.LateralAccel));
                sb.AppendLine(FormattableString($"  key held at {mph:F0} mph: leans {Deg(final):F1} deg (peak {Deg(top):F1}) in {t90:F2} s, {g:F2} g, a {radius:F0} m turn; lean against the turn {balance:+0.0;-0.0} deg; scrape {scrape:F2}"));
            }

            // Countersteering: from upright at 40 mph, asking for a lean to the right. Which way do the bars turn first, and
            // how far does the bike drift left before it turns right?
            {
                var d = Start(path, car, 40f); float firstBar = 0f, lat0 = d.Lateral, outward = 0f;
                for (int i = 0; i < 90; i++)
                {
                    d.Step(path, new DriveInput { Steer = .6f, Throttle = Hold(d, 40f) }, Dt);
                    if (firstBar == 0f && Mathf.Abs(d.WheelAngle) > 1e-4f) firstBar = d.WheelAngle;
                    outward = Mathf.Min(outward, d.Lateral - lat0);
                }
                sb.AppendLine(FormattableString($"  turn-in right at 40 mph: the bars turn {(firstBar < 0f ? "LEFT" : "right")} first ({Deg(firstBar):F2} deg), the bike drifts {-outward * 100f:F0} cm left before turning right"));
            }

            // A flick at 50 mph: settled leaned left at 25 degrees, then the key the other way: the time from 20 left to 20 right
            // and the fastest roll.
            {
                var d = Start(path, car, 50f); float want = 25f * Mathf.Deg2Rad / Mathf.Max(.01f, d.LeanLimit(car.gripG)), t = 0f, from = -1f, to = -1f, rate = 0f;
                for (int i = 0; i < 180; i++) { d.Step(path, new DriveInput { Steer = -want, Throttle = Hold(d, 50f) }, Dt); Wrap(path, d); }
                for (int i = 0; i < 180 && to < 0f; i++)
                {
                    t += Dt; d.Step(path, new DriveInput { Steer = want, Throttle = Hold(d, 50f) }, Dt); Wrap(path, d);
                    rate = Mathf.Max(rate, Deg(d.LeanRate));
                    if (from < 0f && d.Lean > -20f * Mathf.Deg2Rad) from = t;
                    if (to < 0f && d.Lean > 20f * Mathf.Deg2Rad) to = t;
                }
                sb.AppendLine(FormattableString($"  flick at 50 mph, 20 deg left to 20 right: {(to - from):F2} s, fastest roll {rate:F0} deg/s{(d.Down ? " FELL" : "")}"));
            }

            // Leaned all the way at 40 mph, then the brake grabbed (full) or squeezed (40%): down, or sat up and ran wide?
            foreach (float squeeze in new[] { .4f, 1f })
            {
                var d = Start(path, car, 40f); float held = 0f;
                for (int i = 0; i < 150; i++) { held += Dt; d.Step(path, new DriveInput { Steer = d.KeySteer(held), Throttle = Hold(d, 40f) }, Dt); Wrap(path, d); }
                float leanBefore = d.Lean, minLean = d.Lean, stopT = -1f;
                for (int i = 0; i < 300 && !d.Down; i++)
                {
                    d.Step(path, new DriveInput { Steer = 1f, Brake = squeeze }, Dt); Wrap(path, d);
                    minLean = Mathf.Min(minLean, d.Lean);
                    if (stopT < 0f && d.Speed < .5f) { stopT = (i + 1) * Dt; break; }
                }
                sb.AppendLine(FormattableString($"  brake {squeeze * 100f:F0}% leaned over at 40 mph: {(d.Down ? "DOWN (" + d.FallCause + ")" : $"stays up, sits up from {Deg(leanBefore):F0} to {Deg(minLean):F0} deg, stopped in {stopT:F1} s")}"));
            }

            // Leaned all the way at 40 mph, then onto grass (half the grip).
            {
                var d = Start(path, car, 40f); float held = 0f;
                for (int i = 0; i < 150; i++) { held += Dt; d.Step(path, new DriveInput { Steer = d.KeySteer(held), Throttle = Hold(d, 40f) }, Dt); Wrap(path, d); }
                float t = 0f;
                for (int i = 0; i < 120 && !d.Down; i++)
                {
                    d.Theta = 0f; d.Lateral = path.HalfWidth(d.S) + 6f; // held on the grass verge
                    d.Step(path, new DriveInput { Steer = 1f, Throttle = Hold(d, 40f) }, Dt); t += Dt;
                }
                sb.AppendLine(FormattableString($"  leaned over at 40 mph onto grass: {(d.Down ? $"DOWN after {t:F2} s ({d.FallCause})" : "stays up (asked less of the grass)")}"));
            }

            // Shoves from the side at 50 mph, as a car changing lanes into it would give.
            foreach (float dv in new[] { .6f, 1.5f, 3f })
            {
                var d = Start(path, car, 50f);
                d.ApplyVehicleHit(0f, 0f, 0f, dv, .02f, 0f, 0f, dv * 2f + 1f, -1f);
                float worst = 0f;
                for (int i = 0; i < 120 && !d.Down; i++) { d.Step(path, new DriveInput { Throttle = Hold(d, 50f) }, Dt); Wrap(path, d); worst = Mathf.Max(worst, Mathf.Abs(d.Lean)); }
                sb.AppendLine(FormattableString($"  shoved sideways {dv:F1} m/s at 50 mph: {(d.Down ? "DOWN" : $"caught it, rocked to {Deg(worst):F0} deg")}"));
            }

            // Down at 60 mph: how far the bike slides.
            {
                var d = Start(path, car, 60f); d.Fall("test", 1f); float s0 = d.S, t = 0f;
                for (int i = 0; i < 900 && d.Speed > .1f; i++) { d.Step(path, new DriveInput(), Dt); t += Dt; }
                sb.AppendLine(FormattableString($"  down at 60 mph: slides {d.S - s0:F0} m in {t:F1} s, lying at {Deg(d.Lean):F0} deg"));
            }
            return sb.ToString();
        }

        static string FormattableString(System.FormattableString f) => System.FormattableString.Invariant(f);
    }
}
