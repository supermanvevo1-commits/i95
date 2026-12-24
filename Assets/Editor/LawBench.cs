using System;
using System.Text;
using SurviveI95.Data;
using SurviveI95.Sim;
using SurviveI95.World;
using UnityEngine;

namespace SurviveI95.EditorTools
{
    /// <summary>
    /// Florida's traffic rules (8.1), checked without Play mode: a car is driven past scripted traffic on the real test road,
    /// and each situation must give the right offense, or none. Live bridge: `lawbench`. Every line must say ok.
    /// </summary>
    public static class LawBench
    {
        const float Dt = 1f / 60f, Mph = DriveSim.MetersPerSecondToMph;
        // Clear of exits and work zones: posted 55, 60 and 65, and a stretch just before the limit drops from 60 to 55.
        const float In55 = 3000f, In60 = 12000f, In65 = 42400f, DropTo55 = 17550f;

        static StringBuilder report; static int failed, run;

        static void Check(string name, bool ok, string got)
        {
            run++; if (!ok) failed++;
            report.Append(ok ? "ok    " : "FAIL  ").Append(name).Append(ok ? "" : "  -> " + got).Append('\n');
        }

        /// <summary>One car and an empty road to put others on.</summary>
        class Scene
        {
            public readonly RoutePath Path; public readonly TrafficSim Sim; public readonly DriveSim Car; readonly VehicleCatalog defs;
            public Scene(float s, string car = "sedan")
            {
                Path = RoutePath.Load("miami_ftl"); defs = GameData.LoadVehicles();
                var chapter = GameData.LoadStateTraffic().chapters.Find(c => c.id == "florida");
                Sim = new TrafficSim(Path, defs, chapter, 5) { Target = 0, IncidentsPerHour = 0f, MowingPerHour = 0f, TowsPerHour = 0f, PolicePerHour = 0f, OncomingTarget = 0, WorkersOverride = false };
                Car = new DriveSim(CarHandling.All().Find(c => c.id == car)); Car.Reset(Path, s);
                Sim.Step(Dt, Car); // the first step clears the window, so cars go in after it
            }
            public float Lane(int lane) => Sim.LaneCenter(Car.S, lane);
            public TrafficCar Add(float ahead, int lane, float mph, float wants = -1f, string id = "sedan")
            {
                var c = Sim.Create(defs.vehicles.Find(v => v.id == id), DriverKind.Normal, Car.S + ahead, lane, mph / Mph, TrafficSim.FindProfile("everyday"));
                c.Desired = (wants < 0f ? mph : wants) / Mph; c.HoldDesired = true; c.StayInLane = true; c.PhoneShare = 0f; c.Skill = .8f;
                c.Traits = new DriverTraits { Attention = .8f, Aggression = .3f, LaneDiscipline = .8f };
                return c;
            }
            /// <summary>A car stopped on the shoulder with its hazards on.</summary>
            public TrafficCar Shoulder(float ahead)
            {
                var c = Add(ahead, 0, 0f); Sim.ParkOnShoulder(c);
                return c;
            }
            /// <summary>Drives at a speed in a lane, or wherever `lateral` says.</summary>
            public Scene Drive(float seconds, float mph, int lane, Func<float, float> lateral = null)
            {
                for (int i = 0; i < Mathf.RoundToInt(seconds / Dt); i++)
                {
                    Car.Speed = mph / Mph; Car.S += Car.Speed * Dt; Car.Lateral = lateral != null ? lateral(i * Dt) : Lane(lane);
                    Sim.Step(Dt, Car);
                }
                return this;
            }
            public int Count(OffenseKind k) { int n = 0; foreach (var o in Sim.PlayerOffenses) if (o.Kind == k) n++; return n; }
            public Offense First(OffenseKind k) => Sim.PlayerOffenses.Find(o => o.Kind == k);
            public string Got()
            {
                var sb = new StringBuilder(Sim.PlayerOffenses.Count + " offenses:");
                foreach (var o in Sim.PlayerOffenses) sb.Append(FormattableString.Invariant($" [{o.Kind} {o.Mph:F0} in {o.Limit:F0}, {o.Seconds:F0} s, zone={o.WorkZone} workers={o.Workers}]"));
                return sb.ToString();
            }
        }

        static void Expect(string name, Scene s, OffenseKind k, int count = 1) => Check(name, s.Count(k) == count && (count > 0 || s.Sim.PlayerOffenses.Count == 0), s.Got());

        public static string Run()
        {
            report = new StringBuilder(); failed = run = 0;
            Prices(); Speeds(); FastSpeeds(); Zones(); MoveOvers(); Phones(); LeftLanes(); LaneSplits(); Traffic();
            report.Append(failed == 0 ? $"all {run} ok" : $"{failed} of {run} FAILED");
            return report.ToString();
        }

        static void Price(string name, Offense o, int dollars, int points, bool court = false, bool crime = false, int before = 0)
        {
            var c = FloridaLaw.Of(o, before);
            Check("price: " + name, c.Dollars == dollars && c.Points == points && c.Court == court && c.Crime == crime, $"${c.Dollars} {c.Points} points court={c.Court} crime={c.Crime}");
        }
        static Offense Speeding(float over, bool workers = false) => new Offense { Kind = OffenseKind.Speeding, Mph = 55f + over, Limit = 55f, WorkZone = workers, Workers = workers };

        static void Prices()
        {
            Price("5 over is a warning", Speeding(5), 0, 0);
            Price("6 over", Speeding(6), 144, 3); Price("9 over", Speeding(9), 144, 3);
            Price("10 over", Speeding(10), 219, 3); Price("15 over", Speeding(15), 269, 3); Price("16 over", Speeding(16), 269, 4);
            Price("20 over", Speeding(20), 294, 4); Price("29 over", Speeding(29), 294, 4);
            Price("30 over means court", Speeding(30), 369, 4, true);
            Price("6 over by workers", Speeding(6, true), 169, 3); Price("10 over by workers", Speeding(10, true), 319, 3);
            Price("15 over by workers", Speeding(15, true), 419, 3); Price("20 over by workers", Speeding(20, true), 469, 4);
            Price("30 over by workers", Speeding(30, true), 619, 4, true);
            Price("a work zone with nobody in it", new Offense { Kind = OffenseKind.Speeding, Mph = 65, Limit = 55, WorkZone = true }, 219, 3);
            Price("dangerous speeding", new Offense { Kind = OffenseKind.DangerousSpeed, Mph = 110, Limit = 55 }, 500, 0, true, true);
            Price("move over", new Offense { Kind = OffenseKind.MoveOver }, 149, 3);
            Price("first text", new Offense { Kind = OffenseKind.Phone }, 129, 0);
            Price("another text", new Offense { Kind = OffenseKind.Phone }, 179, 3, before: 1);
            Price("first text by workers", new Offense { Kind = OffenseKind.Phone, WorkZone = true, Workers = true }, 179, 3);
            Price("left lane", new Offense { Kind = OffenseKind.LeftLane }, 179, 3);
            Price("lane splitting", new Offense { Kind = OffenseKind.LaneSplit }, 179, 3);
            void Card(string name, string text, float dollars, int before, params Offense[] did)
            { string got = FloridaLaw.Summary(did, before, out float d); Check("card: " + name, got == text && d == dollars, $"{got} (${d})"); }
            var text = new Offense { Kind = OffenseKind.Phone };
            Card("nothing", "Nothing to write you up for", 0, 0);
            Card("a ticket", "78 in a 55: $294, 4 points", 294, 0, Speeding(23));
            Card("court", "90 in a 55: court, about $369 and 4 points", 369, 0, Speeding(35));
            Card("a crime", "110 in a 55: a crime, up to $500 and 30 days in jail", 500, 0, new Offense { Kind = OffenseKind.DangerousSpeed, Mph = 110, Limit = 55 });
            Card("the worst of several", "78 in a 55: $294, 4 points  +2 more", 294, 0, text, Speeding(23), Speeding(7));
            Card("a first text", "Texting: $129, no points", 129, 0, text);
            Card("a text with tickets behind you", "Texting: $179, 3 points", 179, 2, text);
        }

        static void Speeds()
        {
            foreach (var (at, limit) in new[] { (In55, 55f), (In60, 60f), (In65, 65f) })
            {
                Expect($"5 over in a {limit:0}", new Scene(at).Drive(10, limit + 5, 1), OffenseKind.Speeding, 0);
                foreach (int over in new[] { 6, 10, 15, 16, 20, 30 })
                {
                    var s = new Scene(at).Drive(10, limit + over, 1); var o = s.First(OffenseKind.Speeding);
                    Check($"{over} over in a {limit:0}", s.Sim.PlayerOffenses.Count == 1 && o != null && o.Over == over && o.Limit == limit, s.Got());
                }
            }
            Expect("a 2 second spike", new Scene(In55).Drive(5, 55, 1).Drive(2, 80, 1).Drive(5, 55, 1), OffenseKind.Speeding, 0);
            var spike = new Scene(In55).Drive(8, 63, 1).Drive(1, 90, 1).Drive(8, 63, 1);
            Check("a spike while speeding doesn't raise the ticket", spike.Count(OffenseKind.Speeding) == 1 && spike.First(OffenseKind.Speeding).Over == 8, spike.Got());
            var two = new Scene(In55).Drive(8, 70, 1).Drive(15, 55, 1).Drive(8, 70, 1);
            Expect("speeding twice is two offenses", two, OffenseKind.Speeding, 2);
            var worst = new Scene(In55).Drive(8, 65, 1).Drive(8, 80, 1).Drive(8, 65, 1);
            Check("one stretch is one offense, at its worst", worst.Count(OffenseKind.Speeding) == 1 && worst.First(OffenseKind.Speeding).Over == 25, worst.Got());
            // 60 to 55 at 60 mph: legal before, and slowing within 150 m after the sign.
            Expect("the limit drops and you slow for it", new Scene(DropTo55 - 300f).Drive((300f + 150f) / (62f / Mph), 62, 1).Drive(10, 55, 1), OffenseKind.Speeding, 0);
            Expect("the limit drops and you don't", new Scene(DropTo55 - 300f).Drive(30, 62, 1), OffenseKind.Speeding);
            var cleared = new Scene(In55).Drive(8, 70, 1); cleared.Sim.ClearPlayerOffenses(); cleared.Drive(3, 55, 1);
            Expect("a new trip starts clean", cleared, OffenseKind.Speeding, 0);
        }

        static void FastSpeeds()
        {
            Expect("50 over on an empty road is a crime", new Scene(In55).Drive(8, 105, 1), OffenseKind.DangerousSpeed);
            var empty = new Scene(In65).Drive(8, 101, 1);
            Check("100+ on an empty road is a ticket and court", empty.Sim.PlayerOffenses.Count == 1 && empty.First(OffenseKind.Speeding) != null && FloridaLaw.Of(empty.First(OffenseKind.Speeding)).Court, empty.Got());
            var near = new Scene(In65); near.Add(100, 0, 101); near.Drive(8, 101, 1);
            Check("100+ near another car is a crime", near.Sim.PlayerOffenses.Count == 1 && near.Count(OffenseKind.DangerousSpeed) == 1, near.Got());
            var far = new Scene(In65); far.Add(250, 0, 101); far.Drive(8, 101, 1);
            Check("100+ with a car 250 m ahead is only a ticket", far.Count(OffenseKind.DangerousSpeed) == 0 && far.Count(OffenseKind.Speeding) == 1, far.Got());
            var slow = new Scene(In65); slow.Add(100, 0, 99); slow.Drive(8, 99, 1);
            Check("99 near another car isn't a crime", slow.Count(OffenseKind.DangerousSpeed) == 0 && slow.Count(OffenseKind.Speeding) == 1, slow.Got());
        }

        static void Zones()
        {
            var path = RoutePath.Load("miami_ftl");
            foreach (var z in path.WorkZones)
                foreach (bool workers in new[] { false, true })
                {
                    float limit = path.LimitMph(z.Start + 400f);
                    var s = new Scene(z.Start + 300f); s.Sim.WorkersOverride = workers; s.Drive(10, limit + 12, 1);
                    var o = s.First(OffenseKind.Speeding);
                    Check($"12 over in the zone at {z.Start:0}, {(workers ? "workers there" : "nobody there")}", o != null && o.WorkZone && o.Workers == workers && o.Over == 12 && FloridaLaw.Of(o).Dollars == (workers ? 319 : 219), s.Got());
                }
            Check("workers by day", TrafficSim.WorkersAt(11 * 60) && !TrafficSim.WorkersAt(17 * 60), "");
            Check("workers by night", TrafficSim.WorkersAt(23 * 60) && TrafficSim.WorkersAt(2 * 60) && !TrafficSim.WorkersAt(6 * 60), "");
            var sign = new Scene(path.WorkZones[0].Start - 600f).Drive(1, 40, 1);
            Check("the zone says fines double", sign.Sim.RoadObjects.Exists(r => r.Text != null && r.Text.Contains("DOUBLED")), "no sign");
        }

        static void MoveOvers()
        {
            Scene Past(float mph, int lane, float ahead = 300f, Action<Scene> put = null)
            { var s = new Scene(In65); if (put != null) put(s); else s.Shoulder(ahead); return s.Drive((ahead + 60f) / (mph / Mph), mph, lane); }
            Expect("passing a stopped car in the next lane", Past(62, 0), OffenseKind.MoveOver);
            Expect("moved over a lane", Past(62, 1), OffenseKind.MoveOver, 0);
            Expect("slowed to 20 under", Past(45, 0), OffenseKind.MoveOver, 0);
            Expect("slowed, but only to 10 under", Past(55, 0), OffenseKind.MoveOver);
            Expect("no time to react", Past(62, 0, 80f), OffenseKind.MoveOver, 0);
            Expect("a tow truck at work", Past(62, 0, 500f, s => s.Sim.StartRoadside(RoadsideKind.Tow, s.Car.S + 300f)).Drive(12, 62, 0), OffenseKind.MoveOver);
            Expect("a mowing crew behind cones and signs", Past(62, 0, 500f, s => s.Sim.StartRoadside(RoadsideKind.Mowing, s.Car.S + 300f)).Drive(12, 62, 0), OffenseKind.MoveOver, 0);
            Expect("a wreck in a lane", Past(62, 0, 300f, s => { var c = s.Add(300f, 2, 0f); c.Wrecked = true; c.Hazards = true; }), OffenseKind.MoveOver, 0);
        }

        static void Phones()
        {
            var s = new Scene(In55).Drive(2, 50, 1); s.Sim.PlayerPhone = true; s.Drive(3, 50, 1); s.Sim.PlayerPhone = false; s.Drive(5, 50, 1);
            Expect("reading a text", s, OffenseKind.Phone);
            s = new Scene(In55); s.Sim.PlayerPhone = true; s.Drive(5, 0, 1); s.Sim.PlayerPhone = false; s.Drive(2, 0, 1);
            Expect("reading a text at a standstill", s, OffenseKind.Phone, 0);
            s = new Scene(In55); for (int i = 0; i < 2; i++) { s.Sim.PlayerPhone = true; s.Drive(2, 50, 1); s.Sim.PlayerPhone = false; s.Drive(20, 50, 1); }
            Expect("reading two texts", s, OffenseKind.Phone, 2);
            var z = RoutePath.Load("miami_ftl").WorkZones[0];
            s = new Scene(z.Start + 300f); s.Sim.WorkersOverride = true; s.Sim.PlayerPhone = true; s.Drive(3, 45, 1);
            Check("a text beside workers", s.Count(OffenseKind.Phone) == 1 && s.First(OffenseKind.Phone).Workers, s.Got());
        }

        static void LeftLanes()
        {
            // In65 has no toll lanes to confuse things; Express is checked on its own.
            Scene Hold(float seconds, float mph, Action<Scene> put, int right = 0) { var s = new Scene(Open()); put(s); return s.Drive(seconds, mph, Left(s) - right); }
            Expect("holding up a faster driver", Hold(20, 60, s => s.Add(-35, Left(s), 60, 75)), OffenseKind.LeftLane);
            Expect("nobody behind", Hold(20, 60, s => { }), OffenseKind.LeftLane, 0);
            Expect("the driver behind is content", Hold(20, 60, s => s.Add(-35, Left(s), 60, 60)), OffenseKind.LeftLane, 0);
            Expect("only for 6 seconds", Hold(6, 60, s => s.Add(-35, Left(s), 60, 75)), OffenseKind.LeftLane, 0);
            Expect("one lane over from the left", Hold(20, 60, s => s.Add(-35, Left(s) - 1, 60, 75), 1), OffenseKind.LeftLane, 0);
            Expect("passing slower cars", Hold(20, 60, s => { s.Add(-35, Left(s), 60, 75); for (int i = 0; i < 6; i++) s.Add(5 + i * 35, Left(s) - 1, 55); }), OffenseKind.LeftLane, 0);
            Expect("no gap to move into", Hold(20, 60, s => { s.Add(-35, Left(s), 60, 75); s.Add(0, Left(s) - 1, 60); }), OffenseKind.LeftLane, 0);
            Expect("in a jam", Hold(20, 15, s => s.Add(-12, Left(s), 15, 65)), OffenseKind.LeftLane, 0);
            var path = RoutePath.Load("miami_ftl"); var run = path.Express[0]; float at = -1f;
            for (float t = run.From + 300f; t < run.To - 900f && at < 0f; t += 50f) { bool ok = true; for (float d = -100f; d < 700f; d += 20f) if (run.InGap(t + d) || Mathf.FloorToInt(path.Lanes(t + d) + .2f) != Mathf.FloorToInt(path.Lanes(t) + .2f) || path.LimitMph(t + d) != path.LimitMph(t)) ok = false; if (ok) at = t; }
            var e = new Scene(at); int first = e.Sim.FirstExpressLane(at); e.Add(-35, first + 1, 50, 65); e.Drive(20, 50, first + 1);
            Expect("in the toll lanes", e, OffenseKind.LeftLane, 0);
            e = new Scene(at); e.Add(-35, first - 1, 50, 65); e.Drive(20, 50, first - 1);
            Expect("the leftmost regular lane beside the toll lanes", e, OffenseKind.LeftLane);
        }
        static int Left(Scene s) => s.Sim.LaneCount(s.Car.S) - 1;
        /// <summary>A stretch with no toll lanes and an even three lanes or more.</summary>
        static float Open()
        {
            var path = RoutePath.Load("miami_ftl");
            for (float t = 500f; t < path.Length - 2000f; t += 50f)
            {
                bool ok = path.LimitMph(t) >= 55f; int n = Mathf.FloorToInt(path.Lanes(t) + .2f);
                for (float d = -150f; d < 700f && ok; d += 20f)
                { if (n < 3 || Mathf.FloorToInt(path.Lanes(t + d) + .2f) != n) ok = false; foreach (var r in path.Express) if (t + d > r.From && t + d < r.To) ok = false; foreach (var z in path.WorkZones) if (t + d > z.Start - 1000f && t + d < z.End + 200f) ok = false; }
                if (ok) return t;
            }
            throw new InvalidOperationException("no open stretch");
        }

        static void LaneSplits()
        {
            Scene Line(string car, float seconds, float mph, bool left, bool right, Func<Scene, Func<float, float>> path = null)
            {
                var s = new Scene(In65, car);
                for (int i = 0; i < 8; i++) { if (left) s.Add(2 + i * 9, 2, 20); if (right) s.Add(4 + i * 9, 1, 20); }
                float line = s.Sim.LaneCenter(s.Car.S, 1) - RoutePath.LaneWidth / 2f;
                return s.Drive(seconds, mph, 1, path != null ? path(s) : t => line);
            }
            var split = Line("motorcycle_sport", 5, 40, true, true);
            Expect("riding between two rows of cars", split, OffenseKind.LaneSplit);
            Check("  how much faster than them", split.Count(OffenseKind.LaneSplit) == 1 && split.First(OffenseKind.LaneSplit).FasterBy >= 19f && split.First(OffenseKind.LaneSplit).FasterBy <= 40f, split.Got() + " by " + split.First(OffenseKind.LaneSplit)?.FasterBy); // the rows spread out a little below 20
            Expect("riding the line alone", Line("motorcycle_sport", 5, 40, false, false), OffenseKind.LaneSplit, 0);
            Expect("cars on one side only", Line("motorcycle_sport", 5, 40, false, true), OffenseKind.LaneSplit, 0);
            Expect("staying in the lane beside cars", Line("motorcycle_sport", 5, 20, true, false, s => t => s.Lane(1)), OffenseKind.LaneSplit, 0);
            Expect("an ordinary lane change", Line("motorcycle_sport", 6, 60, false, false, s => t => Mathf.Lerp(s.Lane(1), s.Lane(2), t / 3f)), OffenseKind.LaneSplit, 0);
            Expect("a car on the line isn't lane splitting", Line("sedan", 3, 20, false, false), OffenseKind.LaneSplit, 0);
        }

        static void Traffic()
        {
            var s = new Scene(In65); s.Add(60, 1, 90); s.Drive(10, 60, 0);
            Check("traffic speeds too", s.Sim.TrafficOffenses[(int)OffenseKind.Speeding] == 1 && s.Sim.PlayerOffenses.Count == 0, "counted " + s.Sim.TrafficOffenses[0]);
            s = new Scene(In65); s.Sim.ForcePhone(s.Add(60, 1, 60), 20f); s.Drive(10, 60, 0);
            Check("traffic texts too", s.Sim.TrafficOffenses[(int)OffenseKind.Phone] == 1, "counted " + s.Sim.TrafficOffenses[(int)OffenseKind.Phone]);
            s = new Scene(In65); s.Shoulder(400); var c = s.Add(60, 0, 62); s.Drive(15, 60, 2);
            Check("traffic must move over too", s.Sim.TrafficOffenses[(int)OffenseKind.MoveOver] == 1, "counted " + s.Sim.TrafficOffenses[(int)OffenseKind.MoveOver]);
        }
    }
}
