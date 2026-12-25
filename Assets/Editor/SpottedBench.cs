using System.Collections.Generic;
using System.Text;
using SurviveI95.Data;
using SurviveI95.Sim;
using SurviveI95.World;
using UnityEngine;

namespace SurviveI95.EditorTools
{
    /// <summary>
    /// Every way the police find you besides a trooper watching the road (rest of 8.2 and 8.4), on the real road, no Play mode:
    /// troopers behind the ends of the sound walls, plate readers, the speed plane, other drivers calling, the school camera.
    /// </summary>
    public static class SpottedBench
    {
        const float Dt = 1f / 60f, Mph = DriveSim.MetersPerSecondToMph;
        static StringBuilder report; static int failed, run;
        static void Check(string what, bool ok, string got = "") { run++; if (!ok) failed++; report.Append(ok ? "ok   " : "FAIL ").Append(what).Append(ok && got == "" ? "" : ": " + got).Append('\n'); }

        class Scene
        {
            public RoutePath Path = RoutePath.Load("miami_ftl"); public TrafficSim Sim; public DriveSim Car; public List<string> Notices = new List<string>(); public int Billed;
            readonly LaneBot bot = new LaneBot { Smooth = true };
            public Scene(float s, int traffic = 0, int seed = 5, float mph = 60f, float minutes = 940f)
            {
                Sim = new TrafficSim(Path, GameData.LoadVehicles(), GameData.LoadStateTraffic().chapters.Find(c => c.id == "florida"), seed)
                { Target = traffic, IncidentsPerHour = 0f, MowingPerHour = 0f, TowsPerHour = 0f, PolicePerHour = 0f, OncomingTarget = 0, WorkersOverride = false, Notice = Notices.Add, DayMinutes = minutes };
                Sim.CameraTicket = d => Billed += d;
                Car = new DriveSim(CarHandling.All().Find(c => c.id == "sedan")); Car.Reset(Path, s); Drive(12f, mph);
            }
            public Scene Drive(float seconds, float mph, System.Func<bool> until = null, int lane = 1, float? shoulder = null)
            {
                for (int i = 0; i < seconds * 60f && !(until != null && until()); i++)
                {
                    bot.TargetLaneFromRight = lane; bot.SpeedMph = mph; bot.EdgeOffset = shoulder;
                    var input = bot.Think(Path, Car); Car.Step(Path, input, Dt); Sim.Step(Dt, Car); Sim.HitPlayer(Car);
                }
                return this;
            }
            /// <summary>Put on an exit road at this distance, rolling along it at this speed.</summary>
            public Scene OnExit(int exit, float from, float to, float mph)
            {
                var j = Path.Junctions[exit]; Car.Current = j.road; Car.CurrentJunction = j; Car.S = from; Car.Lateral = 0f; Car.Theta = 0f;
                for (int i = 0; i < 6000 && Car.S < to; i++) { Car.Current = j.road; Car.CurrentJunction = j; Car.S += mph / Mph * Dt; Car.Speed = mph / Mph; Sim.Step(Dt, Car); }
                return this;
            }
            public string Got() => Sim.PoliceSpread() + "\n" + Sim.SpottedSpread() + System.FormattableString.Invariant($" | you s={Car.S:F0} {Car.Speed * Mph:F0} mph | {string.Join(" / ", Notices)}");
        }

        public static string Run()
        {
            report = new StringBuilder(); failed = run = 0;
            Hidden(); Readers(); Plane(); Calls(); School();
            report.Append(failed == 0 ? $"all {run} ok" : $"{failed} of {run} FAILED");
            return report.ToString();
        }

        // ---------------------------------------------------------------- hidden

        static void Hidden()
        {
            var s = new Scene(3000f); var spots = s.Sim.HidingPlaces;
            Check("there are a few places to hide", spots.Count >= 3, spots.Count + ": " + string.Join(" ", spots.ConvertAll(x => x.ToString("F0"))));
            string bad = "";
            foreach (float at in spots)
            {
                float hw = s.Path.HalfWidth(at);
                if (!s.Path.HasSoundWall(at - 15f) || s.Path.HasSoundWall(at)) bad += $" {at:F0} no wall to hide behind";
                for (float t = at - 3f; t <= at + 60f; t += 3f) if (s.Path.HasBarrier(t) || s.Path.IsBridge(t)) { bad += $" {at:F0} barrier"; break; }
                foreach (var o in s.Path.Obstacles) if (o.s > at - 3.5f && o.s < at + 45f && Mathf.Abs(o.lat - hw - 8f) < o.halfLat + 2.5f && o.halfS < 20f) { bad += $" {at:F0} {o.kind}"; break; }
            }
            Check("a car fits in every one, and can get out", bad == "", bad);
            int out_ = 0, caught = 0, braked = 0, hits = 0; string why = "";
            foreach (float at in spots)
            {
                var h = new Scene(at - 900f, mph: 88f); h.Sim.BringTrooper(PoliceState.Hiding, at, true); if (h.Sim.Police.Count == 0) { why += $" {at:F0} not placed"; continue; }
                var u = h.Sim.Police[0]; if (!u.Tucked || Mathf.Abs(u.Car.S - at) > 1f) why += $" {at:F0} not tucked";
                h.Drive(60f, 92f, () => h.Sim.Stop != StopPhase.None || h.Car.S > at + 300f); if (h.Sim.Stop == StopPhase.None) continue; caught++;
                h.Drive(60f, 70f, () => h.Sim.StopUnit == null || h.Sim.StopUnit.Lights && h.Sim.StopUnit.Car.Offset < .5f && h.Sim.StopUnit.Car.S > at + 100f); if (h.Sim.StopUnit != null && h.Sim.StopUnit.Lights && h.Sim.StopUnit.Car.Offset < 1f) out_++; else why += $"\n{at:F0} {h.Got()}";
                hits += h.Car.ImpactCount;
            }
            Check("27 over past them is a stop, nearly always", caught >= spots.Count * .7f, $"{caught} of {spots.Count}{why}");
            Check("they get out from the grass and behind you", out_ == caught && hits == 0, $"{out_} of {caught}, hits {hits}{why}");
            // On the open shoulder, slowing 250 m out saves you. Here you can't see them by then, but if you guessed, it still does.
            foreach (float at in spots) { var h = new Scene(at - 900f, mph: 85f); h.Sim.BringTrooper(PoliceState.Hiding, at, true); h.Drive(60f, 85f, () => h.Car.S > at - 250f); h.Drive(30f, 60f, () => h.Car.S > at + 200f); if (h.Sim.Stop != StopPhase.None) braked++; }
            Check("already slow when you go by, nothing happens", braked == 0, braked + " stopped");
            string left = "";
            int Slowed(bool tuck)
            {
                int n = 0; for (int seed = 1; seed <= 12; seed++)
                {
                    var t = new Scene(spots[0] - 1200f, 70, seed, 58f); t.Sim.BringTrooper(PoliceState.Hiding, spots[0], tuck); if (t.Sim.Police.Count == 0) continue; var u = t.Sim.Police[0];
                    for (int k = 0; k < 40 * 60; k++) { t.Drive(Dt, 58f, null, 0); if (u.State != PoliceState.Hiding || tuck && !u.Tucked) { left += $" seed {seed} {(tuck ? "hidden" : "open")}: {u.State} at {k / 60} s"; break; } /* gone after somebody, lights on: everyone sees that */ foreach (var c in t.Sim.Cars) if (c.Police == null && c.S < u.Car.S - 70f && c.S > u.Car.S - 75f && t.Sim.SawPolice(c)) n++; }
                }
                return n;
            }
            int openly = Slowed(false), hidden = Slowed(true); Check("drivers don't see it until they're there", hidden == 0 && openly > 5, $"open shoulder {openly}, hidden {hidden}, left its spot:{(left == "" ? " never" : left)}");
        }

        // ---------------------------------------------------------------- plate readers

        static void Readers()
        {
            Scene Pass(bool reader, bool wanted, int seed)
            {
                var s = new Scene(33000f, 0, seed, 60f); if (wanted) s.Sim.MarkWanted();
                for (float a = 500f; a < 1000f && s.Sim.Police.Count == 0; a += 100f) s.Sim.BringTrooper(PoliceState.Hiding, s.Car.S + a); var u = s.Sim.Police[0]; u.Reader = reader;
                s.Drive(60f, 60f, () => s.Sim.Stop != StopPhase.None || s.Car.S > u.Car.S + 500f); return s;
            }
            int hit = 0, eye = 0, clean = 0; float after = 99f; string got = "";
            for (int seed = 1; seed <= 12; seed++)
            {
                var a = Pass(true, true, seed); if (a.Sim.Stop != StopPhase.None) { hit++; after = Mathf.Min(after, a.Car.S - a.Sim.StopUnit.Car.S); } else got += a.Got();
                if (Pass(false, true, seed).Sim.Stop != StopPhase.None) eye++; if (Pass(true, false, seed).Sim.Stop != StopPhase.None) clean++;
            }
            Check("a reader always finds a wanted plate", hit == 12, hit + " of 12 " + got); Check("they check it before they move", after > 90f, after.ToString("F0") + " m past");
            Check("without one they sometimes know the car", eye > 0 && eye < 10, eye + " of 12"); Check("a reader does nothing to a clean plate", clean == 0, clean + " of 12");
            // On city streets by an exit: the state only cleared them off its own roads.
            var c = new Scene(5000f); var spot = c.Sim.CityReaders[0]; c.Sim.PolicePerHour = .001f;
            c.OnExit(spot.Exit, spot.S - 60f, spot.S + 30f, 35f); Check("the street reader ignores a clean plate", c.Sim.LookingFrom == Tip.None && c.Notices.Count == 0, c.Got());
            c.Sim.MarkWanted(); c.OnExit(spot.Exit, spot.S - 60f, spot.S + 30f, 35f); Check("and reports a wanted one", c.Sim.LookingFrom == Tip.Reader && c.Notices.Exists(n => n.Contains("plate")), c.Got());
            c.Car.Reset(c.Path, c.Path.Junctions[spot.Exit].mergeS + 100f); c.Drive(180f, 60f, () => c.Sim.Stop != StopPhase.None);
            Check("back on the highway, they come for you", c.Sim.Stop == StopPhase.PullOver, c.Got());
        }

        // ---------------------------------------------------------------- the plane

        static void Plane()
        {
            var r = new Scene(3000f); var at = r.Sim.AirSections; string bad = "";
            Check("the marked quarter miles are there", at.Count >= 2 && at.Count <= 4, string.Join(" ", at.ConvertAll(x => x.ToString("F0"))));
            foreach (float a in at) for (float t = a; t <= a + TrafficSim.AirLength; t += 10f) if (r.Path.IsBridge(t)) bad += a; Check("on open road", bad == "", bad);
            foreach (float a in at)
            {
                // Fast between the lines, then slow and innocent: the average is what counts, and a trooper is waiting.
                var s = new Scene(a - 900f, mph: 80f); s.Sim.LaunchPlane(a); s.Drive(60f, 90f, () => s.Car.S > a + TrafficSim.AirLength + 5f); s.Drive(90f, 62f, () => s.Sim.Stop != StopPhase.None);
                Check($"timed from the air at {a:F0}", s.Sim.Stop == StopPhase.PullOver && s.Sim.StopUnit.Clocked.From == Tip.Plane && Mathf.Abs(s.Sim.StopUnit.Clocked.Mph - 89f) < 4f, s.Sim.StopUnit?.Clocked?.Mph.ToString("F0") + "\n" + s.Got());
            }
            var slow = new Scene(at[0] - 900f, mph: 62f); slow.Sim.LaunchPlane(at[0]); slow.Drive(60f, slow.Path.LimitMph(at[0]) + 3f, () => slow.Car.S > at[0] + 1800f); Check("3 over gets nothing", slow.Sim.Stop == StopPhase.None && slow.Sim.LookingFrom == Tip.None, slow.Got());
            var dab = new Scene(at[0] - 900f, mph: 88f); dab.Sim.LaunchPlane(at[0]); dab.Drive(60f, 88f, () => dab.Car.S > at[0] - 170f); dab.Drive(60f, 56f, () => dab.Car.S > at[0] + TrafficSim.AirLength + 5f); dab.Drive(20f, 85f); Check("only the marked stretch counts", dab.Sim.Stop == StopPhase.None, dab.Got());
            int Up(float minutes) { int n = 0; for (int seed = 1; seed <= 60; seed++) { var s = new Scene(at[0] - 2000f, 0, seed, 60f, minutes); s.Sim.PolicePerHour = .001f; s.Drive(20f, 60f, () => s.Sim.Plane != null); if (s.Sim.Plane != null) n++; } return n; }
            var over_ = SpeedPlane.Offset(0f, out _); Check("low and close enough to see", over_.y >= 304f && over_.y <= 320f && over_.magnitude < 520f, over_.magnitude.ToString("F0") + " m off");
            int rush = Up(16.5f * 60f), noon = Up(12f * 60f), night = Up(23f * 60f); Check("mostly in the rush, never at night", rush > noon && rush >= 9 && rush <= 30 && night == 0, $"of 60: rush {rush}, noon {noon}, night {night}");
        }

        // ---------------------------------------------------------------- other drivers calling

        static void Calls()
        {
            (float calls, int hits) PerTen(float over)
            {
                float n = 0f; int hits = 0; for (int seed = 1; seed <= 6; seed++)
                {
                    var s = new Scene(30000f + seed * 400f, 60, seed, 60f); s.Sim.PolicePerHour = .001f; s.Sim.CallsAnswered = false; // down the shoulder, so it's only the passing they mind
                    for (int k = 0; k < 100; k++) s.Drive(1f, s.Path.LimitMph(s.Car.S) + over, null, 0, 1.6f); n += s.Sim.CallsMade; hits += s.Car.ImpactCount;
                }
                return (n, hits);
            }
            var five = PerTen(8f); var fast = PerTen(45f); Check("nobody calls about 8 over", five.calls == 0, $"{five.calls} calls in 10 minutes, hits {five.hits}"); Check("45 over past people gets calls", fast.calls >= 2 && fast.calls <= 40, $"{fast.calls} calls in 10 minutes, hits {fast.hits}");

            Scene Called(float then, int seed, int calls = 2)
            {
                var s = new Scene(28500f + 2000f, 0, seed, 62f); s.Sim.PolicePerHour = .001f; for (int k = 0; k < calls; k++) s.Sim.CallIn("white sedan");
                s.Drive(260f, then, () => s.Sim.Stop != StopPhase.None || s.Car.S > 45500f || s.Sim.TimesLookedAt > 0 && s.Sim.LookingFrom == Tip.None); return s;
            }
            int came = 0, stops = 0, let = 0; string got = ""; float soonest = 999f;
            for (int seed = 1; seed <= 8; seed++)
            {
                var wild = Called(82f, seed); if (wild.Sim.Stop != StopPhase.None && wild.Sim.StopUnit.Clocked.From == Tip.Caller) { stops++; soonest = Mathf.Min(soonest, wild.Sim.Clock - 12f); } else got += "\nwild " + wild.Got();
                var calm = Called(57f, seed); if (calm.Sim.TimesLookedAt > 0) came++; else got += "\ncalm " + calm.Got(); if (calm.Sim.Stop == StopPhase.None) let++; else got += "\nstopped " + calm.Sim.StopUnit.Clocked.Kind + calm.Sim.StopUnit.Clocked.Over + calm.Got();
            }
            Check("a trooper comes looking, and still speeding is a stop", stops >= 7, stops + " of 8" + got); Check("it takes them a minute or more", soonest > 55f, soonest.ToString("F0") + " s");
            Check("driving nicely while they watch gets you off", came >= 7 && let == 8, $"{came} came, {let} let go of 8" + got);
            int one = 0; for (int seed = 1; seed <= 20; seed++) { var s = new Scene(30000f, 0, seed, 62f); s.Sim.PolicePerHour = .001f; s.Sim.CallIn("white sedan"); if (s.Sim.LookingFrom != Tip.None) one++; }
            Check("one call isn't always answered", one > 4 && one < 17, one + " of 20");
            var gone = new Scene(30000f, 0, 1, 62f); gone.Sim.PolicePerHour = .001f; gone.Sim.CallIn("a"); gone.Sim.CallIn("b"); gone.Sim.ClearPolice(); Check("a new trip starts clean", gone.Sim.LookingFrom == Tip.None && gone.Sim.CallsMade == 0);
            var talk = new StopTalk(null, new Offense { Kind = OffenseKind.Speeding, Mph = 64f, Limit = 65f, From = Tip.Caller }, null, new System.Random(3), 100f, kind: OfficerKind.Book);
            Check("the officer says they had calls", talk.Line.Contains("call"), talk.Line); talk.Pick(2); talk.Pick(2); talk.CheckDone(); Check("nothing seen is only a warning", talk.Result != null && talk.Result.Verdict == StopVerdict.Warning, talk.Result?.Line);
            foreach (Tip t in System.Enum.GetValues(typeof(Tip))) { var l = new StopTalk(null, new Offense { Kind = OffenseKind.Speeding, Mph = 104f, Limit = 65f, From = t }, null, new System.Random(3), 100f, kind: OfficerKind.Lazy).Line; Check($"what they say fits ({t})", l.Length <= 190, l); }
        }

        // ---------------------------------------------------------------- the school

        static void School()
        {
            int exit = -1; var p = RoutePath.Load("miami_ftl"); for (int i = 0; i < p.Junctions.Count; i++) if (p.Junctions[i].road.School != null) exit = i;
            Check("one exit street has a school beside it", exit >= 0); if (exit < 0) return; var z = p.Junctions[exit].road.School;
            int Bill(float mph, float hour) { var s = new Scene(p.Junctions[exit].divergeS - 1500f, minutes: hour * 60f); s.OnExit(exit, z.From - 80f, z.To + 40f, mph); return s.Billed; }
            Check("31 in the zone while it flashes is $100", Bill(31f, 15.8f) == 100, Bill(31f, 15.8f).ToString()); Check("30 is not", Bill(29.9f, 15.8f) == 0); Check("nor 40 at noon or at night", Bill(40f, 12f) == 0 && Bill(40f, 22f) == 0);
            var one = new Scene(p.Junctions[exit].divergeS - 1500f, minutes: 950f); one.OnExit(exit, z.From - 80f, z.To + 40f, 45f); Check("the mail, not a trooper", one.Sim.Stop == StopPhase.None && one.Sim.PlayerOffenses.Count == 0 && one.Notices.Exists(n => n.Contains("$100")), one.Got());
        }
    }
}
