using System.Collections.Generic;
using System.Text;
using SurviveI95.Data;
using SurviveI95.Sim;
using SurviveI95.World;
using UnityEngine;

namespace SurviveI95.EditorTools
{
    /// <summary>
    /// Chases (8.7, 8.7b, 8.8), checked without Play mode on the real test road: backup, the PIT, spike strips, boxing in, the
    /// roadblock, the helicopter, and every way it ends. Live bridge: `chasebench`. Every line must say ok.
    /// </summary>
    public static class ChaseBench
    {
        const float Dt = 1f / 60f, Mph = DriveSim.MetersPerSecondToMph, Open = 36500f;
        static StringBuilder report; static int failed, run;
        static void Check(string name, bool ok, string got = "") { run++; if (!ok) failed++; report.Append(ok ? "ok    " : "FAIL  ").Append(name).Append(ok ? "" : "  -> " + got).Append('\n'); }

        class Scene
        {
            public readonly RoutePath Path; public readonly TrafficSim Sim; public readonly DriveSim Car; public readonly List<string> Notices = new List<string>();
            public StopResult Result; public Pursuit Ended; public float MostTurned; public int MostUnits;
            readonly LaneBot bot = new LaneBot { Smooth = true };
            public Scene(string car = "sedan", float s = Open, int traffic = 0, int seed = 5, float mph = 65f, int lane = 1)
            {
                Path = RoutePath.Load("miami_ftl");
                Sim = new TrafficSim(Path, GameData.LoadVehicles(), GameData.LoadStateTraffic().chapters.Find(c => c.id == "florida"), seed)
                { Target = traffic, IncidentsPerHour = 0f, MowingPerHour = 0f, TowsPerHour = 0f, PolicePerHour = 0f, OncomingTarget = 0, WorkersOverride = false, Notice = Notices.Add,
                  ChaseHelicopter = false, ChaseStrips = false, ChasePit = false, ChaseBackup = false };
                Sim.StopOver = r => Result = r; Sim.ChaseOver = p => Ended = p;
                Car = new DriveSim(CarHandling.All().Find(c => c.id == car)); Car.Reset(Path, s); Drive(14f, mph, lane);
            }
            /// <summary>Straight into a chase, one trooper behind.</summary>
            public Scene Flee(float mph, int lane = 1, float at = 0f) { string got = Sim.PullPlayerOver(); Drive(90f, mph, lane, () => Sim.Stop == StopPhase.Fleeing); if (Sim.Chase == null) throw new System.Exception($"no chase: {got} {Sim.PoliceSpread()} {string.Join(" / ", Notices)}"); return at > Car.S ? Drive(120f, mph, lane, () => Car.S > at) : this; }
            public Scene Drive(float seconds, float mph, int lane, System.Func<bool> until = null)
            {
                bot.TargetLaneFromRight = lane; bot.SpeedMph = mph;
                for (int i = 0; i < seconds * 60f && !(until != null && until()); i++)
                {
                    var input = bot.Think(Path, Car);
                    if (mph <= 0f) { input.Throttle = 0f; input.Brake = Car.Speed > .5f ? .45f : 0f; input.Handbrake = Car.Speed < .5f; }
                    Car.Step(Path, input, Dt); Sim.Step(Dt, Car); Sim.HitPlayer(Car);
                    MostTurned = Mathf.Max(MostTurned, Mathf.Abs(Car.Theta)); int n = 0; foreach (var u in Sim.Police) if (u.AfterPlayer && u.Role != PursuitRole.Strip && u.Role != PursuitRole.Block) n++; MostUnits = Mathf.Max(MostUnits, n);
                }
                return this;
            }
            public string Got() => Sim.ChaseSpread() + (Result != null ? " result: " + Result.Line : "") + System.FormattableString.Invariant($" | {Sim.Stop} {Car.Speed * Mph:F0} mph s={Car.S:F0} turned={MostTurned:F2} hits={Car.ImpactCount} damage={Car.Damage:F2} flat={Car.Flat:F1} last={Sim.LastHit}");
        }

        public static string Run(string only = "")
        {
            report = new StringBuilder(); failed = run = 0;
            foreach (var part in new (string name, System.Action go)[] { ("backup", Backup), ("pit", Pit), ("spikes", Spikes), ("box", Box), ("roadblock", Roadblock), ("helicopter", Helicopter), ("rules", Rules), ("end", RoadEnd), ("traffic", Traffic) })
                if (only == "" || only == part.name) try { part.go(); } catch (System.Exception e) { Check(part.name + " runs", false, e.Message + e.StackTrace); }
            report.Append(failed == 0 ? $"all {run} ok" : $"{failed} of {run} FAILED"); return report.ToString();
        }

        static void Backup()
        {
            var s = new Scene(s: 30500f, mph: 70f).Flee(80f); s.Sim.ChaseBackup = true; s.Drive(70f, 80f, 1);
            Check("two backups join, and never a third", s.MostUnits == 3, s.MostUnits + " at once " + s.Got());
            Check("they keep up at 80", s.Sim.Stop == StopPhase.Fleeing && s.Sim.StopUnit != null && Mathf.Abs(s.Car.S - s.Sim.StopUnit.Car.S) < 40f, s.Got());
            Check("nobody rams you for driving straight", s.Car.ImpactCount == 0, s.Got());
            s.Drive(20f, 0f, 1, () => s.Result != null);
            Check("stopping ends it in handcuffs", s.Result != null && s.Result.Verdict == StopVerdict.Arrest && s.Ended != null && s.Ended.Caught, s.Got());
            Check("the charge says fleeing", s.Result != null && s.Result.Line.Contains("Fleeing"), s.Got());
            // A jam between you and them: the troopers can't drive up, so they get out and walk.
            var jam = new Scene(mph: 60f).Flee(60f); jam.Drive(70f, 0f, 1, () => { foreach (var u in jam.Sim.Police) if (u.AfterPlayer) { u.Car.S = Mathf.Min(u.Car.S, jam.Car.S - 75f); u.Car.Speed = 0f; } return jam.Result != null; });
            Check("wrecked in a jam, they come on foot", jam.Ended != null && jam.Ended.Caught, jam.Got());
        }

        static void Pit()
        {
            int tries = 0, spun = 0, over = 0; string bad = "";
            for (int seed = 1; seed <= 6; seed++)
            {
                var s = new Scene(seed: seed, mph: 48f).Flee(48f); s.Sim.ChasePit = true;
                s.Drive(45f, 48f, 1, () => s.Sim.Chase.Pits > 0); if (s.Sim.Chase.Pits > 0) tries++;
                s.Drive(4f, 48f, 1); if (s.MostTurned > 1.2f) spun++; else bad += "\n  " + s.Got(); if (s.Car.RolledOver) over++;
            }
            Check("they try a PIT when there's room", tries == 6, tries + " of 6" + bad); Check("at 48 mph it turns a sedan around, mostly", spun >= 4, spun + " of 6" + bad); Check("without rolling it", over == 0);
            var truck = new Scene("semi", mph: 55f).Flee(55f); truck.Sim.ChasePit = true; truck.Drive(40f, 55f, 1); Check("never on a truck", truck.Sim.Chase.Pits == 0, truck.Got());
            var pickup = new Scene("pickup", mph: 55f).Flee(55f); pickup.Sim.ChasePit = true; pickup.Drive(40f, 55f, 1); Check("or a pickup", pickup.Sim.Chase.Pits == 0, pickup.Got());
        }

        static void Spikes()
        {
            var s = new Scene(s: 30500f, mph: 70f).Flee(75f); s.Sim.ChaseStrips = true; s.Drive(110f, 75f, 1, () => s.Car.Leaking || s.Sim.Stop != StopPhase.Fleeing);
            Check("a strip in your lane gets you", s.Car.Leaking && s.Sim.Chase.Spiked, s.Got());
            s.Drive(5f, 75f, 1); float early = s.Car.Speed * Mph; s.Drive(35f, 75f, 1, () => s.Result != null);
            Check("the air goes slowly", early > 60f, early.ToString("F0") + " mph after 5 s"); Check("then you're on the rims", s.Car.Flat > .95f && s.Car.Speed * Mph < 48f, s.Got());
            // Whatever you drive, floored on the rims it's a crawl.
            string quick = ""; foreach (var kind in CarHandling.All())
            {
                var c = new DriveSim(kind); if (c.IsBike) continue; c.Reset(s.Path, Open); c.Puncture(); var hands = new LaneBot { Smooth = true, TargetLaneFromRight = 1, SpeedMph = 130f };
                for (int i = 0; i < 60 * 60; i++) c.Step(s.Path, hands.Think(s.Path, c), Dt);
                if (c.Speed * Mph > 60f) quick += $" {kind.id} {c.Speed * Mph:F0}";
            }
            Check("nothing outruns them on the rims", quick == "", quick);
            var d = new Scene(s: 30500f, mph: 70f, lane: 2).Flee(75f); d.Sim.ChaseStrips = true;
            d.Drive(110f, 75f, 1, () => d.Sim.SpikeStrips.Count > 0 && d.Sim.SpikeStrips[0].Laid > .1f || d.Car.Leaking);
            bool ahead = d.Sim.SpikeStrips.Count > 0 && !d.Car.Leaking; d.Drive(5f, 75f, 3); Check("you see it in time to go around", ahead && !d.Car.Leaking && d.Notices.Contains("You missed the spikes."), d.Got());
            var bike = new Scene("motorcycle_sport", mph: 70f).Flee(75f); bike.Sim.ChaseStrips = true; bike.Drive(20f, 75f, 1);
            Check("no spikes for a motorcycle, and they let it go", bike.Sim.Chase.Strips == 0 && bike.Ended != null && !bike.Ended.Caught && bike.Sim.Wanted, bike.Got());
        }

        static void Box()
        {
            var s = new Scene("pickup", s: 30500f, mph: 60f).Flee(62f); s.Sim.ChaseBackup = true; s.Drive(120f, 62f, 1, () => s.Result != null);
            Check("a pickup gets boxed in and stopped", s.Result != null && s.Result.Verdict == StopVerdict.Arrest, s.Got()); Check("gently", s.Car.Damage < .15f, s.Got());
        }

        static void Roadblock()
        {
            var s = new Scene(s: 16900f, mph: 65f).Flee(70f, 1, 18000f); bool up = false; for (float t = 600f; t < 1600f && !up; t += 40f) up = s.Sim.PlaceRoadblock(s.Car.S + t);
            int cars = s.Sim.Police.FindAll(u => u.Role == PursuitRole.Block).Count; Check("a roadblock leaves the right lane open", up && cars == s.Sim.LaneCount(s.Sim.RoadblockS) - 1, cars + " cruisers " + s.Got());
            float at = s.Sim.RoadblockS; s.Drive(40f, 60f, 0, () => s.Car.S > at + 40f); Check("you can squeeze by on the right", s.Car.S > at && s.Car.ImpactCount == 0, s.Got());
            Check("and it packs up behind you", float.IsNaN(s.Sim.RoadblockS) && !s.Sim.Police.Exists(u => u.Role == PursuitRole.Block), s.Got());
            var hit = new Scene(s: 16900f, mph: 65f).Flee(70f, 1, 18000f); up = false; for (float t = 600f; t < 1600f && !up; t += 40f) up = hit.Sim.PlaceRoadblock(hit.Car.S + t);
            hit.Drive(40f, 70f, 2, () => hit.Result != null); Check("driving into it ends the chase", hit.Car.Damage > .15f, hit.Got());
            // Most of this road has the 95 Express lanes on the left: there one of those stays open too, or nobody in them could get out.
            int room = 0, tries = 0; string none = ""; for (float at_ = 2000f; at_ < 46000f; at_ += 1000f) { var q = new Scene(s: at_ - 900f, mph: 60f); bool got = false; for (float t = 750f; t < 1700f && !got; t += 25f) got = q.Sim.PlaceRoadblock(q.Car.S + t); tries++; if (got) room++; else none += $" {at_:F0}"; }
            Check("there's room for one along most of the road", room >= tries * .7f, $"{room} of {tries}, none near{none}");
            var ex = new Scene(s: 29000f, mph: 65f).Flee(70f); up = false; for (float t = 600f; t < 1900f && !up; t += 40f) up = ex.Sim.PlaceRoadblock(ex.Car.S + t);
            at = ex.Sim.RoadblockS; ex.Drive(60f, 60f, 0, () => ex.Car.S > at + 40f); Check("by the express lanes you can squeeze by on the right too", up && ex.Car.S > at && ex.Car.ImpactCount == 0, ex.Got());
            int wrecks = 0, passed = 0, inside = 0; string bad = "";
            for (int seed = 1; seed <= 8; seed++)
            {
                var path = RoutePath.Load("miami_ftl"); float here = seed > 4 ? 30800f : 18100f; up = false;
                var sim = new TrafficSim(path, GameData.LoadVehicles(), GameData.LoadStateTraffic().chapters.Find(c => c.id == "florida"), seed) { Target = 60, IncidentsPerHour = 0f, MowingPerHour = 0f, TowsPerHour = 0f, PolicePerHour = 0f, OncomingTarget = 0, WorkersOverride = false };
                for (int i = 0; i < 100 * 60; i++)
                {
                    if (!up && i > 600 && i % 30 == 0) for (float q = 760f; q < 1150f && !up; q += 25f) up = sim.PlaceRoadblock(here + q);
                    sim.Step(Dt, null, here, 0f);
                    if (up) foreach (var c in sim.Cars) if (c.Police == null && c.PrevS < sim.RoadblockS && c.S >= sim.RoadblockS) { passed++; if (seed > 4 && c.Lane >= sim.FirstExpressLane(c.S)) inside++; }
                }
                if (!up) bad += $" seed {seed} no room"; wrecks += sim.TrafficCrashes; if (sim.TrafficCrashes > 0) bad += $" seed {seed}: {string.Join(" ", sim.CrashLog)}";
            }
            Check("traffic merges past a roadblock without crashing", wrecks == 0 && passed > 20 && inside > 3, $"{wrecks} crashes, {passed} passed, {inside} of them in the express lanes {bad}");
        }

        static void Helicopter()
        {
            var s = new Scene(s: 28500f, mph: 70f).Flee(75f); s.Sim.BringHelicopter(true); s.Drive(25f, 75f, 1);
            Check("the helicopter finds you", s.Sim.HeliTracks && Mathf.Abs(s.Sim.Heli.S - s.Car.S) < 250f, s.Got());
            s.Drive(20f, 100f, 1); Check("with it overhead the cars drop back, dark", s.Sim.Chase.Dropped && s.Sim.StopUnit != null && !s.Sim.StopUnit.Lights, s.Got());
            s.Drive(12f, 45f, 1); Check("and move in when you slow down", !s.Sim.Chase.Dropped && s.Sim.StopUnit.Lights, s.Got());

            // Alone under a bridge, with the troopers gone.
            RouteOverpass bridge = null; foreach (var o in s.Path.File.overpasses) if (o.s > 30000f && o.s < 45000f) { bridge = o; break; }
            var u = new Scene(s: bridge.s - 3000f, mph: 70f).Flee(80f); u.Sim.BringHelicopter(true); u.Drive(8f, 80f, 1, () => u.Sim.HeliTracks);
            u.Sim.ForceWreck(u.Sim.StopUnit.Car, 2f); u.Drive(1f, 80f, 1); Check("losing the cars isn't enough", u.Sim.Stop == StopPhase.Fleeing, u.Got());
            u.Drive(90f, 70f, 0, () => u.Car.S > bridge.s - 95f); u.Drive(25f, 0f, 0, () => u.Car.Speed < .5f); for (int k = 0; k < 40 && Mathf.Abs(u.Car.S - bridge.s) > 6f; k++) u.Drive(.5f, u.Car.S < bridge.s ? 9f : 0f, 0); u.Drive(25f, 0f, 0, () => u.Ended != null);
            Check("sitting under a bridge shakes it", u.Ended != null && !u.Ended.Caught && u.Sim.Wanted, $"bridge {bridge.s:F0} " + u.Got());

            var open = new Scene(s: 40500f, mph: 70f).Flee(80f); open.Sim.BringHelicopter(true); open.Drive(8f, 80f, 1, () => open.Sim.HeliTracks); open.Sim.ForceWreck(open.Sim.StopUnit.Car, 2f); open.Drive(30f, 85f, 1);
            Check("in the open it stays on you", open.Sim.Stop == StopPhase.Fleeing && open.Sim.Heli.Sight > .9f, open.Got());
        }

        static void Rules()
        {
            var fast = new Scene("sport_sedan", s: 30500f, mph: 70f).Flee(75f, 2); fast.Drive(45f, 155f, 2); if (fast.Sim.StopUnit != null) fast.Sim.StopUnit.Car.S -= 280f; fast.Drive(45f, 155f, 2, () => fast.Ended != null); // a lead that takes minutes, handed over
            Check("fast enough, you lose one car", fast.Ended != null && !fast.Ended.Caught && fast.Sim.Wanted && fast.Sim.Escapes == 1, fast.Got());
            Check("the top speed is on record", fast.Ended != null && fast.Ended.TopMph > 125f && fast.Ended.Line.Contains("got away"), fast.Got());
            fast.Sim.ClearPolice(); Check("a new trip starts clean", fast.Sim.Chase == null && !fast.Sim.Wanted && fast.Sim.Heli == null);
        }

        /// <summary>The built road stops near s 47500 and you start over at the south end. A chase lasts until there.</summary>
        static void RoadEnd()
        {
            var s = new Scene(s: 45900f, mph: 70f).Flee(80f); s.Drive(60f, 80f, 1, () => s.Car.S > s.Path.Length - 70f || s.Ended != null);
            Check("the troopers stay with you to the end of the road", s.Ended == null && s.Sim.Stop == StopPhase.Fleeing && s.Sim.StopUnit != null && s.Car.S - s.Sim.StopUnit.Car.S < 150f, s.Got());
            s.Drive(5f, 80f, 1); Check("and then you're told why it's over", s.Ended != null && s.Sim.Stop == StopPhase.None && s.Notices.Exists(n => n.Contains("road ends")), s.Got() + string.Join(" / ", s.Notices));
        }

        /// <summary>The whole thing in traffic: nobody else crashes for no reason, and the troopers keep up.</summary>
        static void Traffic()
        {
            int caught = 0, unprovoked = 0; float behind = 0f; string bad = "";
            for (int seed = 1; seed <= 4; seed++)
            {
                var s = new Scene(s: 30500f, traffic: 55, seed: seed, mph: 60f).Flee(65f); s.Sim.ChaseBackup = s.Sim.ChaseStrips = s.Sim.ChaseHelicopter = true;
                s.Drive(70f, 65f, 1, () => s.Result != null || s.Ended != null); if (s.Result != null) caught++;
                behind += s.Sim.StopUnit != null ? Mathf.Abs(s.Car.S - s.Sim.StopUnit.Car.S) : 400f; unprovoked += s.Sim.UnprovokedCrashes; bad += "\n  " + s.Got() + " " + s.Sim.CrashSpread();
            }
            Check("in traffic the troopers stay with you", behind / 4f < 120f, (behind / 4f).ToString("F0") + " m " + bad); Check("no crash without a cause", unprovoked == 0, unprovoked + bad);
        }
    }
}
