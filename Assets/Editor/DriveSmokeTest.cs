using SurviveI95.Sim;
using SurviveI95.World;
using UnityEditor;
using UnityEngine;

namespace SurviveI95.EditorTools
{
    /// <summary>Measured driving benchmarks, runnable without opening a scene.</summary>
    public static class DriveSmokeTest
    {
        const float Dt = 1f / 60f, Mph = DriveSim.MetersPerSecondToMph;

        static readonly System.Text.StringBuilder log = new System.Text.StringBuilder();
        static void Log(string line) { Debug.Log(line); log.AppendLine(line); }

        /// <summary>Runs the bench for each car and writes the results to a file too.</summary>
        public static void Run(string file = null)
        {
            log.Clear();
            var path = RoutePath.Load(FloridaSliceBuilder.RouteId);
            foreach (var id in SurviveI95.Game.PlayerCar.CarIds) Bench(path, id); // every car F5 steps through, the semi too (7.4)
            if (file != null) System.IO.File.WriteAllText(file, log.ToString());
        }

        // ---------------------------------------------------------------- the stats sheet (7.1)

        /// <summary>0-60 time (s, or -1 if it never gets there in two minutes), 60-0 distance (ft), the top speed it settles at
        /// (mph), and the steadiest cornering it holds at 45 mph with the wheel held over (g).</summary>
        internal static void Measure(RoutePath path, CarHandling car, out float t60, out float ft60, out float top, out float corner)
        {
            var s = new DriveSim(car); s.Reset(path, 300f);
            float t = 0f; t60 = -1f;
            while (t < 150f) { s.Step(path, new DriveInput { Throttle = 1f }, Dt); t += Dt; s.Lateral = path.HalfWidth(s.S) - RoutePath.LaneWidth * 1.5f; s.Theta = s.SideSpeed = s.YawRate = 0f; if (t60 < 0f && s.Speed * Mph >= 60f) t60 = t; if (t60 > 0f && t > t60 + 60f) break; if (s.S > path.Length - 500f) s.S = 300f; }
            top = s.Speed * Mph;
            s = new DriveSim(car); s.Reset(path, 300f); s.Speed = 60f / Mph;
            float start = s.S; while (s.Speed > .25f) { s.Step(path, new DriveInput { Brake = 1f }, Dt); s.Theta = s.SideSpeed = s.YawRate = 0f; }
            ft60 = (s.S - start) * 3.281f;
            var q = new DriveSim(car); q.Reset(path, 2000f); q.Lateral = 0; q.Speed = 45f / Mph;
            corner = 0f;
            for (int i = 0; i < 150; i++) { q.Step(path, new DriveInput { Steer = q.SteerFor(car.gripG * 9.81f * 1.05f), Throttle = .4f }, Dt); if (i > 60) corner = Mathf.Max(corner, Mathf.Abs(q.LateralAccel) / 9.81f); }
        }

        /// <summary>Floored from a stop, held in its lane: seconds to 60 mph (-1 if it never gets there in two minutes).</summary>
        internal static float T60(RoutePath path, CarHandling car)
        {
            var s = new DriveSim(car); s.Reset(path, 300f); float t = 0f;
            while (t < 120f)
            {
                s.Step(path, new DriveInput { Throttle = 1f }, Dt); t += Dt;
                s.Lateral = path.HalfWidth(s.S) - RoutePath.LaneWidth * 1.5f; s.Theta = s.SideSpeed = s.YawRate = 0f;
                if (s.Speed * Mph >= 60f) return t;
            }
            return -1f;
        }

        /// <summary>The 50-70 mph pass (7.3): floored from a steady 50, the gearbox and engine taking their moment to answer.</summary>
        internal static float Pass5070(RoutePath path, CarHandling car)
        {
            var s = new DriveSim(car); s.Reset(path, 300f); s.Speed = 50f / Mph; s.Gear = 'D'; float t = 0f;
            while (s.Speed * Mph < 70f && t < 60f)
            {
                s.Step(path, new DriveInput { Throttle = 1f }, Dt); t += Dt;
                s.Lateral = path.HalfWidth(s.S) - RoutePath.LaneWidth * 1.5f; s.Theta = s.SideSpeed = s.YawRate = 0f;
            }
            return t;
        }

        static float F60(RoutePath path, CarHandling car)
        {
            var s = new DriveSim(car); s.Reset(path, 300f); s.Speed = 60f / Mph;
            float start = s.S; while (s.Speed > .25f) { s.Step(path, new DriveInput { Brake = 1f }, Dt); s.Theta = s.SideSpeed = s.YawRate = 0f; }
            return (s.S - start) * 3.281f;
        }

        /// <summary>The engine searched until 0-60 comes out right: its power at the wheels if it has one (7.3), else its
        /// straight-line pull (accel). With a 50-70 target too, the kickdown pause (throttleLag) is then searched for that.</summary>
        static void TuneEngine(RoutePath path, CarHandling car)
        {
            if (car.power > 0f)
            {
                float lo = 20f, hi = 500f;
                for (int k = 0; k < 20; k++) { car.power = (lo + hi) / 2f; float a = T60(path, car); if (a < 0f || a > car.test060) lo = car.power; else hi = car.power; }
                car.power = Mathf.Round((lo + hi) / 2f);
            }
            else
            {
                float lo = .2f, hi = 14f;
                for (int k = 0; k < 18; k++) { car.accel = (lo + hi) / 2f; float a = T60(path, car); if (a < 0f || a > car.test060) lo = car.accel; else hi = car.accel; }
                car.accel = Mathf.Round((lo + hi) / 2f * 100f) / 100f;
            }
            if (car.test5070 > 0f)
            {
                float lo = 0f, hi = 4f;
                for (int k = 0; k < 16; k++) { car.throttleLag = (lo + hi) / 2f; if (Pass5070(path, car) > car.test5070) hi = car.throttleLag; else lo = car.throttleLag; }
                car.throttleLag = Mathf.Round((lo + hi) / 2f * 100f) / 100f;
            }
        }

        /// <summary>
        /// Every vehicle's sheet measured against the real figures it's based on. With tune on, the engine (accel) and the
        /// brakes are searched until 0-60 and 60-0 come out right (the brakes can't stop shorter than the tires allow), and the
        /// tuned numbers are listed for the data file. Writes Docs/VEHICLES.md for the creator.
        /// </summary>
        public static string Sheet(bool tune, string mdFile)
        {
            var path = RoutePath.Load(FloridaSliceBuilder.RouteId);
            var md = new System.Text.StringBuilder();
            md.AppendLine("# Vehicle stats (7.1)");
            md.AppendLine();
            md.AppendLine("Every vehicle in the game, measured on the drive bench (`statsheet` in the live bridge) against the real figures its numbers are tuned to. Class figures from US road tests and federal rules; the vehicles are fictional, no real makes. Traffic drives by these from 7.6. Tire grip is the real skidpad figure each car is set to (the grip each car actually holds is measured in the second table), and motorcycles corner properly once they lean (7.5).");
            md.AppendLine();
            md.AppendLine("| Vehicle | Weight | Wheelbase | 0-60 mph (real) | 50-70 mph pass (real) | 60-0 mph (real) | Top speed | Tire grip (skidpad) | Fuel |");
            md.AppendLine("|---|---|---|---|---|---|---|---|---|");
            var tuned = new System.Text.StringBuilder(); var worst = new System.Text.StringBuilder();
            foreach (var car in CarHandling.All())
            {
                if (tune && car.test060 > 0f)
                {
                    bool was = DriveSim.RoadInput; DriveSim.RoadInput = false; // the road's ripples don't change a launch; much quicker without
                    TuneEngine(path, car);
                    float lo = 1f, hi = 14f;
                    for (int k = 0; k < 16; k++) { car.brake = (lo + hi) / 2f; if (F60(path, car) > car.test600) lo = car.brake; else hi = car.brake; }
                    car.brake = Mathf.Round((lo + hi) / 2f * 100f) / 100f;
                    DriveSim.RoadInput = was;
                    tuned.Append(System.FormattableString.Invariant($"{car.id}: {(car.power > 0f ? $"power {car.power} ({car.power * car.mass / 745.7f:F0} hp at the wheels)" : $"accel {car.accel}")} brake {car.brake}{(car.test5070 > 0f ? $" kickdown {car.throttleLag}" : "")}; "));
                }
                Measure(path, car, out float t60, out float ft60, out float top, out float corner);
                float off60 = car.test060 > 0f && t60 > 0f ? Mathf.Abs(t60 - car.test060) / car.test060 : 0f, offB = car.test600 > 0f ? Mathf.Abs(ft60 - car.test600) / car.test600 : 0f;
                float p57 = Pass5070(path, car), offP = car.test5070 > 0f ? Mathf.Abs(p57 - car.test5070) / car.test5070 : 0f;
                if (off60 > .05f || offB > .05f || offP > .05f) worst.Append(System.FormattableString.Invariant($"{car.id} 0-60 {t60:F1}/{car.test060} 60-0 {ft60:F0}/{car.test600}{(car.test5070 > 0f ? $" 50-70 {p57:F1}/{car.test5070}" : "")}; "));
                md.AppendLine(System.FormattableString.Invariant($"| {car.name} | {car.mass * 2.2046f:N0} lb ({car.mass:F0} kg) | {car.wheelbase:F2} m | {t60:F1} s ({car.test060} s) | {p57:F1} s{(car.test5070 > 0f ? $" ({car.test5070} s)" : "")} | {ft60:F0} ft ({car.test600} ft) | {top:F0} mph | {car.gripG:F2} g | {car.tankGal:F0} gal, {car.mpgCity:F0}/{car.mpgHwy:F0} mpg |"));
            }
            md.AppendLine();
            foreach (var car in CarHandling.All()) md.AppendLine($"- **{car.name}**: {car.basis}");
            md.AppendLine();
            md.Append(FeelBench.Table(path));
            md.AppendLine();
            md.Append(HeavyBench.Table(path));
            if (mdFile != null) System.IO.File.WriteAllText(mdFile, md.ToString());
            return (tune ? "tuned: " + tuned + "\n" : "") + "more than 5% off: " + (worst.Length == 0 ? "none" : worst.ToString());
        }
        static void Bench(RoutePath path, string id)
        {
            var car = CarHandling.Load(id);
            var s = new DriveSim(car); s.Reset(path, 300f);
            float t = 0, t60 = -1, t100 = -1;
            // Held straight in its lane (as a test track would be): this measures the engine, not the steering.
            while (t < 40f) { s.Step(path, new DriveInput { Throttle = 1f }, Dt); t += Dt; s.Lateral = path.HalfWidth(s.S) - RoutePath.LaneWidth * 1.5f; s.Theta = s.SideSpeed = s.YawRate = 0f; float m = s.Speed * Mph; if (t60 < 0 && m >= 60) t60 = t; if (t100 < 0 && m >= 100) t100 = t; }
            float reached = s.Speed * Mph;

            s = new DriveSim(car); s.Reset(path, 300f); s.Speed = 60 / Mph;
            float start = s.S; while (s.Speed > 0.25f) { s.Step(path, new DriveInput { Brake = 1f }, Dt); s.Theta = s.SideSpeed = s.YawRate = 0f; }
            float brakeFt = (s.S - start) * 3.281f;

            // Lane change at 70 mph with tap steering.
            s = new DriveSim(car); s.Reset(path, 2000f); s.Speed = 70 / Mph;
            var bot = new LaneBot { SpeedMph = 70, TargetLaneFromRight = 1 };
            float settle = -1; t = 0; float over = 0; float target = 0;
            while (t < 12f)
            {
                s.Step(path, bot.Think(path, s), Dt); t += Dt;
                target = path.HalfWidth(s.S) - RoutePath.LaneWidth * 1.5f;
                over = Mathf.Max(over, target - s.Lateral);
                if (Mathf.Abs(target - s.Lateral) < 0.3f && settle < 0) settle = t;
                if (Mathf.Abs(target - s.Lateral) > 0.6f) settle = -1;
            }

            // Whole route at full throttle on a keyboard-style bot.
            s = new DriveSim(car); s.Reset(path, 300f);
            bot = new LaneBot { SpeedMph = 100f }; // a keyboard bot can genuinely lose it flat-out, as a person can
            float rms = 0, maxErr = 0, maxLat = 0; int n = 0, swaps = 0, last = 0, walls = 0, off = 0; t = 0;
            float limit = path.Length / 35f; // enough time for the whole road at well under the 100 mph it aims for
            while (s.S < path.Length - 80f && t < limit)
            {
                var input = bot.Think(path, s);
                int sign = (int)input.Steer; if (sign != 0 && sign != last) { swaps++; last = sign; }
                s.Step(path, input, Dt); t += Dt; n++;
                float err = path.HalfWidth(s.S) - RoutePath.LaneWidth / 2f - s.Lateral;
                if (t > 12f) { rms += err * err; maxErr = Mathf.Max(maxErr, Mathf.Abs(err)); }
                maxLat = Mathf.Max(maxLat, Mathf.Abs(s.LateralAccel));
                if (s.HitWall) walls++; if (s.OffRoad) off++;
            }
            // Steering response across the speed range: full key held for one second.
            var sweep = new System.Text.StringBuilder();
            foreach (float m in new[] { 15f, 30f, 45f, 60f, 75f, 90f, 120f })
            {
                var q = new DriveSim(car); q.Reset(path, 2000f); q.Lateral = 0; q.Speed = m / Mph;
                float peakG = 0;
                for (int i = 0; i < 60; i++) { q.Step(path, new DriveInput { Steer = 1f }, Dt); peakG = Mathf.Max(peakG, Mathf.Abs(q.LateralAccel) / 9.81f); }
                sweep.Append($" {m:F0}mph:{q.Theta * Mathf.Rad2Deg:F0}deg/{peakG:F2}g/slip{q.Beta * Mathf.Rad2Deg:F0}");
            }
            Log($"[DriveTest] {id} 1s full steer:{sweep}");

            // Handbrake turn at 60 mph must rotate the car, shed speed and recover.
            s = new DriveSim(car); s.Reset(path, 2000f); s.Lateral = 0; s.Speed = 60 / Mph;
            float peakBeta = 0;
            for (int i = 0; i < 60; i++) { s.Step(path, new DriveInput { Steer = -1, Handbrake = true }, Dt); peakBeta = Mathf.Max(peakBeta, Mathf.Abs(s.Beta)); }
            float exitMph = s.Speed * Mph;
            for (int i = 0; i < 180; i++) s.Step(path, new DriveInput(), Dt);
            float settledBeta = Mathf.Abs(s.Beta);

            Log($"[DriveTest] {id}: handbrake peak slip {peakBeta * Mathf.Rad2Deg:F0} deg, exit {exitMph:F0} mph, slip after 3s {settledBeta * Mathf.Rad2Deg:F1} deg");
            Log($"[DriveTest] {id}: 0-60 {t60:F1}s, 0-100 {t100:F1}s, 40s speed {reached:F0} mph, 60-0 {brakeFt:F0} ft, lane change settle {settle:F1}s; " +
                      $"route {t:F0}s, lane error rms {Mathf.Sqrt(rms / n):F2} m max {maxErr:F2} m, steer flips/min {swaps / (t / 60f):F0}, max lateral {maxLat / 9.81f:F2} g, wall ticks {walls}, offroad ticks {off}");
            if (t >= limit || walls > 0 || off > 0) { Debug.LogError("[DriveTest] FAILED " + id); if (Application.isBatchMode) EditorApplication.Exit(1); }
        }
    }
}
