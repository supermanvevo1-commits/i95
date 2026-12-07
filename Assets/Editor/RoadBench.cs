using System.Text;
using SurviveI95.Sim;
using SurviveI95.World;
using UnityEngine;

namespace SurviveI95.EditorTools
{
    /// <summary>
    /// The road under the tires (7.2), measured without Play mode: how rough the pavement is (IRI, the standard measure),
    /// how often you feel something, how far the body moves, how light the tires get, and whether a bump in a hard turn
    /// changes anything. Live bridge: `roadbench [mph] [car]`.
    /// </summary>
    public static class RoadBench
    {
        const float Dt = 1f / 60f, Mph = DriveSim.MetersPerSecondToMph;

        public static string Run(float mph, string carId)
        {
            var path = RoutePath.Load(FloridaSliceBuilder.RouteId);
            var sb = new StringBuilder();
            sb.AppendLine($"road surface: {RoadSurface.Patches.Count} patches and {RoadSurface.Cracks.Count} sealed cracks per 150 m tile, {RoadSurface.PierJointCount(path)} pier joints, {RoadSurface.DeckEndCount(path)} bridge ends, road {path.Length / 1000f:F1} km; bridge ends at s {string.Join(" ", RoadSurface.DeckEnds(path).ConvertAll(x => x.ToString("F0")))}");
            // IRI in each lane's right wheel track, in 2 km blocks (FHWA: under 1.5 m/km good, over 2.7 poor).
            for (int lane = 0; lane < 3; lane++)
            {
                float lo = 99f, hi = 0f, sum = 0f; int n = 0;
                for (float s = 1000f; s + 2000f < path.Length - 500f; s += 2000f)
                {
                    float lat = -path.HalfWidth(s) + RoutePath.LaneWidth * (lane + .5f) + .8f;
                    float iri = RoadSurface.Iri(path, s, s + 2000f, lat);
                    lo = Mathf.Min(lo, iri); hi = Mathf.Max(hi, iri); sum += iri; n++;
                }
                sb.AppendLine($"IRI lane {lane + 1}: {sum / n:F2} m/km ({lo:F2}-{hi:F2} over {n} blocks of 2 km)");
            }
            foreach (var id in carId == "all" ? FeelBench.Player : new[] { carId })
            {
                var car = CarHandling.Load(id);
                sb.AppendLine(Ride(path, car, mph));
                sb.AppendLine(Corner(path, car, true) + " | flat road: " + Corner(path, car, false));
            }
            sb.Append(BridgeEnd(path, CarHandling.Load(carId == "all" ? "sedan" : carId), mph));
            return sb.ToString();
        }

        /// <summary>Held in the middle lane at a steady speed for 20 km: what you feel and how much the body moves.</summary>
        static string Ride(RoutePath path, CarHandling car, float mph)
        {
            var d = new DriveSim(car); d.Reset(path, 1000f); d.Speed = mph / Mph;
            var bins = new int[6]; float peak = 0f;
            float start = d.S, maxHeave = 0f, maxPitch = 0f, maxRoll = 0f, minLoad = 9f, maxLoad = 0f, sq = 0f, hv0 = 0f, hv1 = 0f; int n = 0;
            while (d.S < start + 20000f && d.S < path.Length - 600f)
            {
                d.Step(path, new DriveInput { Throttle = d.Speed * Mph < mph ? .5f : 0f }, Dt);
                d.Lateral = -path.HalfWidth(d.S) + RoutePath.LaneWidth * 1.5f; d.Theta = d.SideSpeed = d.YawRate = 0f;
                if (d.RoadJolt > 4f) peak = Mathf.Max(peak, d.RoadJolt);
                else if (peak > 0f) { bins[Mathf.Min(5, (int)(peak / 10f))]++; peak = 0f; }
                maxHeave = Mathf.Max(maxHeave, Mathf.Abs(d.RoadHeave)); maxPitch = Mathf.Max(maxPitch, Mathf.Abs(d.RoadPitch)); maxRoll = Mathf.Max(maxRoll, Mathf.Abs(d.RoadRoll));
                minLoad = Mathf.Min(minLoad, Mathf.Min(d.FrontLoad, d.RearLoad)); maxLoad = Mathf.Max(maxLoad, Mathf.Max(d.FrontLoad, d.RearLoad));
                // The body's up-and-down acceleration, from its height three steps running.
                float acc = (d.CabinHeave - 2f * hv1 + hv0) / (Dt * Dt); hv0 = hv1; hv1 = d.CabinHeave;
                if (n > 2) sq += acc * acc; n++;
            }
            float km = (d.S - start) / 1000f;
            return FormattableString($"{car.id} at {mph:F0} mph, {km:F1} km: {d.Thumps / km:F1} thumps per km; body moves up to {maxHeave * 100f:F1} cm, nose {maxPitch:F2} deg, sides {maxRoll:F2} deg; tires {minLoad * 100f:F0}-{maxLoad * 100f:F0}% of their resting load; ride {Mathf.Sqrt(sq / Mathf.Max(1, n - 3)):F2} m/s2 rms; jolts per km by strength 4-10/10-20/20-30/30-40/40-50/50+: {bins[0] / km:F1} {bins[1] / km:F1} {bins[2] / km:F1} {bins[3] / km:F1} {bins[4] / km:F1} {bins[5] / km:F1}");
        }

        /// <summary>The ride alone, for the feel bench: the body's up-and-down acceleration (m/s² rms) over a stretch held in the middle lane.</summary>
        public static float RideRms(RoutePath path, CarHandling car, float mph, float meters, out float thumpsPerKm)
        {
            var d = new DriveSim(car); d.Reset(path, 1000f); d.Speed = mph / Mph;
            float start = d.S, sq = 0f, hv0 = 0f, hv1 = 0f; int n = 0;
            while (d.S < start + meters && d.S < path.Length - 600f)
            {
                d.Step(path, new DriveInput { Throttle = d.Speed * Mph < mph ? .5f : 0f }, Dt);
                d.Lateral = -path.HalfWidth(d.S) + RoutePath.LaneWidth * 1.5f; d.Theta = d.SideSpeed = d.YawRate = 0f;
                float acc = (d.CabinHeave - 2f * hv1 + hv0) / (Dt * Dt); hv0 = hv1; hv1 = d.CabinHeave;
                if (n > 2) sq += acc * acc; n++;
            }
            thumpsPerKm = d.Thumps / Mathf.Max(.1f, (d.S - start) / 1000f);
            return Mathf.Sqrt(sq / Mathf.Max(1, n - 3));
        }

        /// <summary>A hard turn (about 90% of the tires' grip, 50 mph) held for three seconds, at 60 spots along the road:
        /// how often the rear steps out past where stability control steps in, and the most the car slides.</summary>
        public static float Demand = 1.05f;
        static string Corner(RoutePath path, CarHandling car, bool road)
        {
            bool was = DriveSim.RoadInput; DriveSim.RoadInput = road;
            int out_ = 0; float maxBeta = 0f, sumG = 0f; int n = 0;
            for (int k = 0; k < 60; k++)
            {
                var d = new DriveSim(car); d.Reset(path, 2000f + k * 311f); d.Lateral = -path.HalfWidth(d.S) + 2f; d.Speed = 50f / Mph;
                bool stepped = false;
                for (int i = 0; i < 180; i++)
                {
                    d.Step(path, new DriveInput { Steer = d.SteerFor(car.gripG * 9.81f * Demand), Throttle = .35f }, Dt);
                    // Kept on the painted lanes (the turn would carry it off the road in three seconds).
                    d.Lateral = Mathf.Repeat(d.Lateral + path.HalfWidth(d.S), path.HalfWidth(d.S) * 2f) - path.HalfWidth(d.S);
                    if (i > 60) { maxBeta = Mathf.Max(maxBeta, Mathf.Abs(d.Beta)); sumG += Mathf.Abs(d.LateralAccel) / 9.81f; n++; if (Mathf.Abs(d.Beta) > DriveSim.EscSlip) stepped = true; }
                }
                if (stepped) out_++;
            }
            DriveSim.RoadInput = was;
            return FormattableString($"{car.id} hard turn: {sumG / n:F3} g held, slid up to {maxBeta * Mathf.Rad2Deg:F1} deg, rear stepped out in {out_} of 60");
        }

        /// <summary>Over the first bridge end on the road at speed: the dip and the joint.</summary>
        static string BridgeEnd(RoutePath path, CarHandling car, float mph)
        {
            float end = RoadSurface.DeckEnds(path).Find(x => x > 600f);
            if (end <= 0f) return "no bridge end found";
            var d = new DriveSim(car); d.Reset(path, end - 120f); d.Speed = mph / Mph;
            float minH = 0f, maxH = 0f, maxP = 0f, jolt = 0f, minLoad = 9f; int t0 = d.Thumps;
            while (d.S < end + 60f)
            {
                d.Step(path, new DriveInput { Throttle = .4f }, Dt);
                d.Lateral = -path.HalfWidth(d.S) + RoutePath.LaneWidth * 1.5f; d.Theta = d.SideSpeed = d.YawRate = 0f;
                if (d.S > end - 30f) { minH = Mathf.Min(minH, d.CabinHeave); maxH = Mathf.Max(maxH, d.CabinHeave); maxP = Mathf.Max(maxP, Mathf.Abs(d.RoadPitch)); jolt = Mathf.Max(jolt, d.RoadJolt); minLoad = Mathf.Min(minLoad, Mathf.Min(d.FrontLoad, d.RearLoad)); }
            }
            return FormattableString($"bridge end at s {end:F0}, {car.id} at {mph:F0} mph: body {minH * 100f:F1} to {maxH * 100f:F1} cm, nose {maxP:F2} deg, jolt {jolt:F0} m/s2, tires down to {minLoad * 100f:F0}% load, {d.Thumps - t0} thumps");
        }

        static string FormattableString(System.FormattableString f) => System.FormattableString.Invariant(f);
    }
}
