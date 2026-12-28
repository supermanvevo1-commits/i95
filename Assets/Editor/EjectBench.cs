using System.Text;
using SurviveI95.Data;
using SurviveI95.Sim;
using SurviveI95.World;
using UnityEngine;

namespace SurviveI95.EditorTools
{
    /// <summary>The seatbelt's rules without rendering (7.6): who gets thrown out, at what speed, and who never does. Bridge: ejectbench.</summary>
    public static class EjectBench
    {
        const float Dt = 1f / 60f, Mph = DriveSim.MetersPerSecondToMph, Start = 42300f;

        public static string Run()
        {
            var sb = new StringBuilder(); int bad = 0; var path = RoutePath.Load("miami_ftl"); var was = TrafficSim.TestBelts;
            void Check(string what, bool ok, string saw) { if (!ok) bad++; sb.AppendLine($"{(ok ? "ok  " : "BAD ")} {what}: {saw}"); }
            try
            {
                foreach (var belts in new[] { false, true })
                {
                    TrafficSim.TestBelts = belts; string who = belts ? "belted" : "unbelted";
                    // One car into the back of a standing one, at these speeds.
                    foreach (float mph in new[] { 12f, 25f, 60f })
                    {
                        var (hitter, stood, body) = Pair(path, mph, 0f); bool out_ = !belts && mph > 50f;
                        Check($"traffic, {who}, {mph:F0} mph into a stopped car", hitter.Thrown == out_ && !stood.Thrown, $"driver {(hitter.Thrown ? "thrown" : "stays")}, the one in front {(stood.Thrown ? "thrown" : "stays")}{(body == null ? "" : $", landed {body.S - stood.S:F0} m past the car in front")}");
                    }
                    foreach (float mph in new[] { 15f, 70f })
                    {
                        var car = Player(path, belts, mph, 0f, out var other); bool out_ = !belts && mph > 50f;
                        Check($"you, {who}, {mph:F0} mph into a stopped car", car.Ejected == out_ && !other.Thrown, $"{(car.Ejected ? $"out at {car.EjectSpeedS * Mph:F0} mph" : "stay in")}");
                    }
                    { var car = Player(path, belts, 0f, 70f, out var other); Check($"you standing, {who}, hit from behind at 70", !car.Ejected && other.Thrown == !belts, $"you {(car.Ejected ? "out" : "stay in")}, the one who hit you {(other.Thrown ? "thrown" : "stays")}"); }
                }
                foreach (var into in new[] { "semi", "box_truck", "pickup", "minivan" }) { var car = Player(path, false, 70f, 0f, out _, into); Check($"you, unbelted, 70 mph into a stopped {into}", car.Ejected, car.Ejected ? $"out at {car.EjectSpeedS * Mph:F0} mph" : "stay in"); }
                { var car = Player(path, false, 0f, 0f, out _); car.Belted = false; car.Speed = 25f; car.Theta = 1.2f; car.Lateral = path.HalfWidth(car.S) - 1f; for (int i = 0; i < 120; i++) car.Step(path, new DriveInput(), Dt); Check("you, unbelted, 56 mph nose first into the wall", car.Ejected, $"{(car.Ejected ? "out" : "stay in")}, hit {car.LastHitKind} at {car.LastImpact * Mph:F0} mph"); }
                { var car = Player(path, false, 70f, 0f, out _); car.Reset(path, Start); Check("R puts you back in", !car.Ejected && !car.Belted, "back in, belt as you left it"); }
                { var bike = new DriveSim(CarHandling.Load("motorcycle_sport")); bike.Reset(path, Start); bike.Belted = false; bike.Speed = 30f; bike.ApplyVehicleHit(0f, 0f, -20f, 0f, .4f, 0f, 0f, 25f, 0f); Check("a motorcycle falls its own way", !bike.Ejected && bike.Down, "down, not ejected"); }

                // One scream, only for a crash that hurts (the creator's rule).
                Check("scream: a parking tap, an 8 mph bump and a 14 mph knock", !Fright.Screams(1f, 0f, false) && !Fright.Screams(3.6f, .4f, false) && !Fright.Screams(6.2f, .5f, false), "nobody");
                Check("scream: a 20 mph stop, a hard spin, thrown out", Fright.Screams(9f, 0f, false) && Fright.Screams(5f, 2f, false) && Fright.Screams(0f, 0f, true), "yes");
                Check("scream: the one thrown out is heard over the one who stayed in", Fright.Worst(9f, 0f, true) > Fright.Worst(25f, 3f, false), "yes");
                { bool fine = true; for (int size = 2; size < 30; size++) { var deck = new Deck(size); int before = -1; for (int r = 0; r < 6; r++) { var heard = new System.Collections.Generic.HashSet<int>(); for (int i = 0; i < size; i++) { int c = deck.Next(size); if (c == before) fine = false; before = c; heard.Add(c); } if (heard.Count != size) fine = false; } } Check("scream: all are heard before any comes back, never twice in a row", fine, fine ? "yes" : "no"); }

                // Who goes without, over a few thousand drivers.
                TrafficSim.TestBelts = null; var chapter = GameData.LoadStateTraffic().chapters.Find(c => c.id == "florida"); int n = 0, off = 0, pn = 0, poff = 0;
                for (int seed = 1; seed <= 30; seed++)
                {
                    var sim = new TrafficSim(path, GameData.LoadVehicles(), chapter, seed) { Target = 110 }; var car = new DriveSim(CarHandling.Load("sedan")); car.Reset(path, Start); for (int i = 0; i < 4; i++) sim.Step(Dt, car);
                    foreach (var c in sim.Cars) { if (c.Def.category == "motorcycle") continue; bool b = TrafficSim.Belted(c); n++; if (!b) off++; if (c.Def.id.Contains("pickup")) { pn++; if (!b) poff++; } }
                }
                float share = off / (float)n, pick = poff / (float)Mathf.Max(1, pn); Check("share without a belt", share > .15f && share < .32f && pick > share, $"{share * 100f:F0}% of {n} drivers, {pick * 100f:F0}% in pickups (real life about 9%)");
            }
            finally { TrafficSim.TestBelts = was; }
            sb.Append(bad == 0 ? "all good" : bad + " BAD"); return sb.ToString();
        }

        static TrafficSim Empty(RoutePath path, DriveSim car)
        {
            var sim = new TrafficSim(path, GameData.LoadVehicles(), GameData.LoadStateTraffic().chapters.Find(c => c.id == "florida"), 7) { Target = 0, IncidentsPerHour = 0f }; sim.Clear(); sim.Step(Dt, car); return sim;
        }
        static TrafficCar Put(TrafficSim sim, float s, float mph, string id = "sedan")
        {
            var c = sim.Create(GameData.LoadVehicles().vehicles.Find(v => v.id == id), DriverKind.Normal, s, 1, mph / Mph); c.Desired = c.Speed; c.HoldDesired = true; c.StayInLane = true; c.Traits = new DriverTraits { Attention = .2f, Aggression = .1f, LaneDiscipline = .9f }; c.Temper = 0; return c;
        }

        static (TrafficCar hitter, TrafficCar stood, RoadObject body) Pair(RoutePath path, float mph, float ahead)
        {
            var car = new DriveSim(CarHandling.Load("sedan")); car.Reset(path, Start - 150f); var sim = Empty(path, car); var stood = Put(sim, Start, ahead); var hitter = Put(sim, Start - 4.9f, mph); RoadObject body = null;
            for (int i = 0; i < 480; i++) { sim.Step(Dt, car); if (sim.RoadObjects.Find(o => o.FromCar) is RoadObject b) body = b; }
            return (hitter, stood, body);
        }

        static DriveSim Player(RoutePath path, bool belted, float mph, float otherMph, out TrafficCar other, string id = "sedan")
        {
            var car = new DriveSim(CarHandling.Load("sedan")); car.Reset(path, Start); car.Belted = belted; var sim = Empty(path, car); float gap = (GameData.LoadVehicles().vehicles.Find(v => v.id == id).lengthM - 4.8f) / 2f + 5.6f; other = Put(sim, Start + (mph >= otherMph ? gap : -gap), otherMph, id); car.Lateral = other.Lateral; car.Speed = mph / Mph; sim.Step(Dt, car);
            for (int i = 0; i < 240; i++) { sim.Step(Dt, car); car.Step(path, new DriveInput(), Dt); sim.HitPlayer(car); }
            return car;
        }
    }
}
