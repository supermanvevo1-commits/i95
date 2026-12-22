using System.Text;
using SurviveI95.Sim;
using SurviveI95.World;
using UnityEngine;

namespace SurviveI95.EditorTools
{
    /// <summary>
    /// What each playable person does to a drive (7b.3), without Play mode: the same smooth bot steers down the middle lane
    /// through each of them, so any difference is theirs. Lane keeping with the need at rest and at its worst, the stop from
    /// 60 mph, and what the need does over eight minutes when it's ignored and when it's fed.
    /// </summary>
    public static class DriverBench
    {
        const float Dt = 1f / 60f;

        public static string Run(string carId)
        {
            var path = RoutePath.Load("miami_ftl"); var sb = new StringBuilder();
            sb.AppendLine($"drivers in the {carId}: off-center = average / worst m from the lane's middle at 70 mph (a car has about 0.9 m each side)");
            var none = new DriverSheet { @short = "(nobody)", need = "none" };
            var all = DriverSheet.All(); all.Insert(0, none);
            foreach (var who in all)
            {
                var calm = Lane(path, carId, who, 60f, false, false); var worst = Lane(path, carId, who, 260f, true, false); var fed = Lane(path, carId, who, 260f, true, true);
                sb.AppendLine(System.FormattableString.Invariant($"{who.@short,-9} calm {calm.avg:F2}/{calm.max:F2}  ignored {worst.avg:F2}/{worst.max:F2} snaps {worst.snaps} top {worst.top:F0} mph  fed {fed.avg:F2}/{fed.max:F2} times {fed.fed} snaps {fed.snaps}  hands off 3 s: calm {Drift(path, carId, who, 0):F2} asking {Drift(path, carId, who, 1):F2} worst {Drift(path, carId, who, 2):F2} m  60-0 {Stop(path, carId, who):F0} ft (sheet says +{(who == none ? 0f : who.ExtraStopFeet):F0})  incidents/h {who.IncidentsPerHour:F1}"));
            }
            return sb.ToString();
        }

        static (float avg, float max, int snaps, int fed, float top) Lane(RoutePath path, string carId, DriverSheet who, float seconds, bool needs, bool feed)
        {
            var car = new DriveSim(CarHandling.Load(carId)); car.Reset(path, 42200f); car.Lateral = path.HalfWidth(car.S) - RoutePath.LaneWidth * 1.5f;
            var mind = new DriverMind(who, 7); var bot = new LaneBot { SpeedMph = 70f, TargetLaneFromRight = 1, Smooth = true };
            car.Speed = 70f / DriveSim.MetersPerSecondToMph; car.Gear = 'D';
            float sum = 0f, max = 0f, top = 0f; int n = 0;
            for (float t = 0f; t < seconds; t += Dt)
            {
                if (car.S > 43900f) { car.S = 42200f; } // the same straight stretch over again, still moving
                float mph = car.Speed * DriveSim.MetersPerSecondToMph; top = Mathf.Max(top, mph);
                bool honk = false;
                if (needs)
                {
                    if (feed && mind.Asking) { if (mind.ByKey) mind.Feed(); else if (who.need == "temper") honk = true; else bot.SpeedMph = 98f; }
                    if (feed && who.need == "thrill" && mind.Level <= 0f) bot.SpeedMph = 70f;
                    mind.Step(Dt, mph, 65f, honk, 0f);
                }
                car.Step(path, mind.Drive(bot.Think(path, car), car, Dt), Dt);
                float off = Mathf.Abs(car.Lateral - (path.HalfWidth(car.S) - RoutePath.LaneWidth * 1.5f));
                if (t > 5f) { sum += off; max = Mathf.Max(max, off); n++; }
            }
            return (sum / Mathf.Max(1, n), max, mind.Snaps, mind.Fed, top);
        }

        // Straight ahead with nobody correcting: how far each one drifts in three seconds, on average over 24 tries. What a
        // player feels as a car that needs minding. state 0 rested, 1 the need just asking, 2 in the middle of losing to it.
        static float Drift(RoutePath path, string carId, DriverSheet who, int state)
        {
            float sum = 0f; const int Tries = 24;
            for (int k = 0; k < Tries; k++)
            {
                var car = new DriveSim(CarHandling.Load(carId)); car.Reset(path, 42300f); car.Lateral = path.HalfWidth(car.S) - RoutePath.LaneWidth * 1.5f;
                car.Speed = 70f / DriveSim.MetersPerSecondToMph; car.Gear = 'D';
                var mind = new DriverMind(who, 100 + k);
                if (state > 0 && who.needEvery > 0f) for (float t = 0f; t < 900f; t += Dt) { mind.Step(Dt, 60f, 65f, false, 0f); if (state == 1 ? mind.Asking : mind.Busy > 0f || mind.Level >= DriverMind.SnapAt) break; }
                float from = car.Lateral;
                for (float t = 0f; t < 3f; t += Dt) { if (state > 0) mind.Step(Dt, 60f, 65f, false, 0f); car.Step(path, mind.Drive(new DriveInput { Throttle = .3f }, car, Dt), Dt); }
                sum += Mathf.Abs(car.Lateral - from);
            }
            return sum / Tries;
        }

        static float Stop(RoutePath path, string carId, DriverSheet who)
        {
            var car = new DriveSim(CarHandling.Load(carId)); car.Reset(path, 42200f); car.Speed = 60f / DriveSim.MetersPerSecondToMph; car.Gear = 'D';
            var mind = new DriverMind(who, 7); float from = car.S;
            for (int i = 0; i < 900 && car.Speed > .2f; i++) car.Step(path, mind.Drive(new DriveInput { Brake = 1f }, car, Dt), Dt);
            return (car.S - from) * 3.28084f;
        }
    }
}
