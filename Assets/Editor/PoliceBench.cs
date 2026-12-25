using System.Collections.Generic;
using System.Text;
using SurviveI95.Data;
using SurviveI95.Sim;
using SurviveI95.World;
using UnityEngine;

namespace SurviveI95.EditorTools
{
    /// <summary>
    /// Troopers (8.2 to 8.6), checked without Play mode: being noticed, pulled over, talking your way through it, running, and
    /// traffic around it all, on the real test road. Live bridge: `policebench`. Every line must say ok.
    /// </summary>
    public static class PoliceBench
    {
        const float Dt = 1f / 60f, Mph = DriveSim.MetersPerSecondToMph;
        const float Open = 42600f; // posted 65, no exits

        static StringBuilder report; static int failed, run;
        static void Check(string name, bool ok, string got = "")
        {
            run++; if (!ok) failed++;
            report.Append(ok ? "ok    " : "FAIL  ").Append(name).Append(ok ? "" : "  -> " + got).Append('\n');
        }

        class Scene
        {
            public readonly RoutePath Path; public readonly TrafficSim Sim; public readonly DriveSim Car;
            public readonly List<string> Notices = new List<string>(); public StopResult Result;
            readonly LaneBot bot = new LaneBot { Smooth = true };
            public Scene(float s, int traffic = 0, int seed = 5, string who = null, float mph = 65f)
            {
                Path = RoutePath.Load("miami_ftl");
                Sim = new TrafficSim(Path, GameData.LoadVehicles(), GameData.LoadStateTraffic().chapters.Find(c => c.id == "florida"), seed)
                { Target = traffic, IncidentsPerHour = 0f, MowingPerHour = 0f, TowsPerHour = 0f, PolicePerHour = 0f, OncomingTarget = 0, WorkersOverride = false, Notice = Notices.Add };
                Sim.StopOver = r => Result = r;
                if (who != null) { Sim.PlayerSheet = DriverSheet.All().Find(d => d.id == who); Sim.PlayerCash = Sim.PlayerSheet.wallet; }
                Car = new DriveSim(CarHandling.All().Find(c => c.id == "sedan")); Car.Reset(Path, s);
                Drive(12f, mph, 1); // up to speed
            }
            public Scene Drive(float seconds, float mph, int lane, float? shoulder = null, System.Func<bool> until = null)
            {
                bot.TargetLaneFromRight = lane; bot.SpeedMph = mph; bot.EdgeOffset = shoulder;
                for (int i = 0; i < seconds * 60f && !(until != null && until()); i++)
                {
                    var input = bot.Think(Path, Car);
                    if (mph <= 0f) { input.Throttle = 0f; input.Brake = Car.Speed > .5f ? .45f : 0f; input.Handbrake = Car.Speed < .5f; if (Car.Speed < .5f) input.Steer = 0f; } // the brake held at a stop is reverse
                    Car.Step(Path, input, Dt); Sim.Step(Dt, Car); Sim.HitPlayer(Car);
                }
                return this;
            }
            /// <summary>Nobody beside you in the right lane, or about to be. A blind lane change clips someone, and that's your fault.</summary>
            bool RightIsClear()
            {
                float at = Path.HalfWidth(Car.S) - RoutePath.LaneWidth * .5f;
                foreach (var c in Sim.Cars) { float d = c.S - Car.S, reach = Car.HalfLength + c.Length / 2f + 5f; if (Mathf.Abs(c.Lateral - at) < 2.2f && d < reach && d > -reach - Mathf.Max(0f, c.Speed - Car.Speed) * 4f) return false; }
                return true;
            }
            /// <summary>Pulls over as you should: right, slowing, onto the shoulder, stop.</summary>
            public Scene PullOver()
            {
                Drive(60f, 55f, 1, until: () => Sim.StopUnit != null && Sim.StopUnit.Lights);
                Sim.PlayerSignal = 1; Drive(20f, 48f, 1, until: RightIsClear); Drive(5f, 45f, 0); Drive(5f, 25f, 0, 1.6f); Drive(8f, 0f, 0, 1.6f); Sim.PlayerSignal = 0;
                return Drive(60f, 0f, 0, 1.6f, () => Sim.Stop == StopPhase.Talking || Sim.Stop == StopPhase.None);
            }
            /// <summary>Answers everything with the given answer number until it's over.</summary>
            public Scene TalkItOut(int answer = 0)
            {
                for (int n = 0; n < 8 && Result == null; n++) { Sim.AnswerOfficer(Mathf.Min(answer, Sim.Talk == null ? 0 : Mathf.Max(0, Sim.Talk.Answers.Count - 1))); Drive(12f, 0f, 0, 1.6f, () => Result != null || Sim.Talk != null && Sim.Talk.Answers.Count > 0); }
                return this;
            }
            public string Got() => Sim.PoliceSpread() + (Result != null ? " result: " + Result.Line : "") + System.FormattableString.Invariant($" | you {Car.Speed * Mph:F0} mph s={Car.S:F0} lat={Car.Lateral - Path.HalfWidth(Car.S):F1} impacts={Car.ImpactCount} notices: {string.Join(" / ", Notices)}");
        }

        public static string Run()
        {
            report = new StringBuilder(); failed = run = 0;
            Words(); Talks(); Noticed(); Stops(); Running(); Road();
            report.Append(failed == 0 ? $"all {run} ok" : $"{failed} of {run} FAILED");
            return report.ToString();
        }

        static Offense Fast(float over, float limit = 55f) => new Offense { Kind = over >= 50 ? OffenseKind.DangerousSpeed : OffenseKind.Speeding, Mph = limit + over, Limit = limit };

        // ---------------------------------------------------------------- the talk

        static void Words()
        {
            var w = StopTalk.Words;
            Check("officers have names", w.officers.Length >= 8);
            foreach (var d in DriverSheet.All())
                Check($"{d.@short} has answers of their own", System.Array.FindAll(w.answers, a => a.who == d.id).Length >= 2);
            foreach (OfficerKind k in System.Enum.GetValues(typeof(OfficerKind)))
            {
                bool all = true; string missing = "";
                foreach (var on in new[] { "open", "why", "check", "good", "bad", "flat", "warning", "ticket", "courtdate", "arrest", "warrant", "fled" })
                    if (!System.Array.Exists(w.lines, l => l.on == on || l.on == on + "." + k.ToString().ToLowerInvariant())) { all = false; missing += on + " "; }
                Check($"a {k} officer has something to say every time", all, missing);
            }
            foreach (var l in w.lines) foreach (var s in l.say) if (s.Length > 125) Check("line fits: " + s, false, s.Length + " letters");
            foreach (var a in w.answers) if (a.say.Length > 64) Check("answer fits: " + a.say, false, a.say.Length + " letters");
        }

        /// <summary>Plays a stop to its end many times and counts how it came out.</summary>
        static Dictionary<StopVerdict, int> Play(string who, Offense what, OfficerKind? kind, int pick, int times, List<StopResult> all = null)
        {
            var sheet = who == null ? null : DriverSheet.All().Find(d => d.id == who); var got = new Dictionary<StopVerdict, int>();
            foreach (StopVerdict v in System.Enum.GetValues(typeof(StopVerdict))) got[v] = 0;
            for (int n = 0; n < times; n++)
            {
                var t = new StopTalk(sheet, what, null, new System.Random(n * 31 + 7), sheet != null ? sheet.wallet : 100f, kind: kind);
                for (int g = 0; g < 10 && !t.Done; g++) { if (t.Checking) t.CheckDone(); else t.Pick(pick < 0 ? t.Answers.Count - 1 : Mathf.Min(pick, t.Answers.Count - 1)); }
                got[t.Done ? t.Result.Verdict : StopVerdict.None]++; if (t.Done) all?.Add(t.Result);
            }
            return got;
        }
        static string Show(Dictionary<StopVerdict, int> d) { var sb = new StringBuilder(); foreach (var k in d) if (k.Value > 0) sb.Append($"{k.Key}={k.Value} "); return sb.ToString(); }

        static void Talks()
        {
            foreach (var d in DriverSheet.All()) foreach (int over in new[] { 12, 24, 36, 55 })
            { var g = Play(d.id, Fast(over), null, 0, 100); Check($"{d.@short} at {over} over always comes to an end", g[StopVerdict.None] == 0, Show(g)); }
            var eddie = Play("eddie", Fast(12), null, 0, 200); Check("Eddie's warrant always means handcuffs", eddie[StopVerdict.Arrest] == 200, Show(eddie));
            var nico = Play("nico", Fast(12), OfficerKind.Book, 0, 300); Check("Nico's suspended license is never just a ticket", nico[StopVerdict.Ticket] + nico[StopVerdict.Warning] == 0 && nico[StopVerdict.Arrest] > nico[StopVerdict.CourtDate], Show(nico));
            var crime = Play(null, Fast(55), OfficerKind.Kind, 1, 300); Check("50 over is never just a ticket", crime[StopVerdict.Ticket] == 0 && crime[StopVerdict.CourtDate] > 0 && crime[StopVerdict.Arrest] > 0, Show(crime));
            var nice = Play(null, Fast(14), OfficerKind.Book, 0, 400); var rude = Play(null, Fast(14), OfficerKind.Book, 2, 400);
            Check("owning up beats arguing", nice[StopVerdict.Warning] > rude[StopVerdict.Warning], $"nice {Show(nice)} rude {Show(rude)}");
            var kind = Play(null, Fast(14), OfficerKind.Kind, 0, 400); Check("a kind officer lets more go", kind[StopVerdict.Warning] > nice[StopVerdict.Warning], $"kind {Show(kind)} book {Show(nice)}");
            var walt = Play("walt", Fast(14), null, 0, 400); var tee = Play("tee", Fast(14), null, 0, 400); Check("Walt gets off more than Tee", walt[StopVerdict.Warning] > tee[StopVerdict.Warning], $"walt {Show(walt)} tee {Show(tee)}");
            var all = Play(null, Fast(14), null, 1, 1000); float let = all[StopVerdict.Warning] / 1000f; Check("an ordinary 14 over is a ticket more often than not", let > .1f && let < .5f, Show(all));
            var fast = Play(null, Fast(34), null, 0, 500); Check("34 over is seldom let go", fast[StopVerdict.Warning] < 100, Show(fast));

            var list = new List<StopResult>(); Play(null, Fast(14), OfficerKind.Kind, 1, 400, list);
            Check("some tickets are written down to nine over", list.Exists(r => r.Reduced && r.Dollars == 144 && r.Points == 3), "none");
            foreach (var r in list) if (r.Verdict == StopVerdict.Ticket && r.Dollars != (r.Reduced ? 144 : 219)) { Check("ticket prices match the law", false, r.Line); break; }

            // The crooked one.
            foreach (var (id, test) in new (string, System.Func<StopResult, bool>)[] {
                ("pay", r => r.Verdict == StopVerdict.Warning && r.Bribe >= 40 && r.Dollars == 0), ("refuse", r => r.Verdict == StopVerdict.Ticket && r.Bribe == 0 && !r.Reduced),
                ("number", r => r.GaveNumber && r.Verdict == StopVerdict.Warning), ("record", r => r.Reported), ("report", r => r.Reported && r.Verdict == StopVerdict.Ticket), ("fake", r => !r.GaveNumber) })
            {
                int seen = 0; bool ok = true; string bad = "";
                for (int n = 0; n < 60; n++)
                {
                    var t = new StopTalk(null, Fast(24), null, new System.Random(n), 300f, kind: OfficerKind.Crooked);
                    t.Pick(0); t.Pick(0); t.CheckDone();
                    int i = t.Answers.FindIndex(a => a.id == id); if (i < 0) continue;
                    t.Pick(i); seen++; if (!t.Done || !test(t.Result)) { ok = false; bad = t.Done ? t.Result.Line : "not done"; }
                }
                Check($"a crooked officer: {id}", seen > 5 && ok, $"seen {seen} {bad}");
            }
            int crooked = 0; for (int n = 0; n < 4000; n++) if (new StopTalk(null, Fast(14), null, new System.Random(n * 977)).Kind == OfficerKind.Crooked) crooked++;
            Check("a crooked officer is rare", crooked > 100 && crooked < 320, crooked + " of 4000");
        }

        // ---------------------------------------------------------------- being noticed

        /// <summary>Drives past a parked trooper at this speed, over several tries.</summary>
        static int StoppedOutOf(int tries, float mph, float slowTo = 0f)
        {
            int n = 0;
            for (int seed = 1; seed <= tries; seed++)
            {
                var s = new Scene(Open, seed: seed, mph: mph); s.Sim.BringTrooper(PoliceState.Hiding, s.Car.S + 500f);
                if (slowTo > 0f) { var u = s.Sim.Police[0]; s.Drive(40f, mph, 1, until: () => s.Car.S > u.Car.S - 330f); s.Drive(40f, slowTo, 1, until: () => s.Car.S > u.Car.S + 60f); }
                else s.Drive(30f, mph, 1, until: () => s.Sim.Stop != StopPhase.None);
                if (s.Sim.Stop != StopPhase.None) n++;
            }
            return n;
        }

        static void Noticed()
        {
            int five = StoppedOutOf(12, 70), twelve = StoppedOutOf(24, 77), far = StoppedOutOf(12, 92);
            Check("5 over goes by", five == 0, five + " of 12 stopped"); Check("12 over sometimes", twelve >= 1 && twelve <= 13, twelve + " of 24 stopped"); Check("27 over nearly always", far >= 9, far + " of 12 stopped");
            int spotted = StoppedOutOf(12, 85, 64); Check("slowing down in time works", spotted == 0, spotted + " of 12 stopped");
        }

        // ---------------------------------------------------------------- the stop

        static void Stops()
        {
            var s = new Scene(Open, who: "ray", mph: 85); s.Sim.CallIn("a"); s.Sim.CallIn("b"); string how = s.Sim.PullPlayerOver(); s.PullOver();
            Check("a stop gets to the talk", s.Sim.Stop == StopPhase.Talking, how + " " + s.Got());
            float gap = s.Car.S - s.Car.HalfLength - s.Sim.StopUnit.Car.S - s.Sim.StopUnit.Car.Length / 2f;
            Check("the trooper parks a couple of car lengths behind", gap > 3f && gap < 14f, gap.ToString("F1") + " m " + s.Got());
            Check("nobody was hit", s.Car.ImpactCount == 0, s.Got());
            s.TalkItOut(); Check("the talk ends", s.Result != null && s.Result.Verdict != StopVerdict.None, s.Got());
            Check("nobody is still looking for you", s.Sim.LookingFrom == Tip.None, s.Got());
            Check("what you did is settled", !s.Sim.PlayerOffenses.Exists(o => !o.Cited), s.Got());
            s.Drive(4f, 30f, 0, 1.6f); s.Drive(25f, 60f, 0); var u = s.Sim.Police.Count > 0 ? s.Sim.Police[0] : null;
            Check("you both drive on", s.Sim.Stop == StopPhase.None && !s.Sim.Wanted && (u == null || !u.Lights && !u.Parked), s.Got());
            s.Drive(25f, 60f, 1); Check("the trooper gets back into traffic", s.Sim.Police.Count == 0 || s.Sim.Police[0].Car.Offset < 1f && s.Sim.Police[0].Car.Speed > 20f, s.Got());

            var busy = 0; string bad = ""; int hits = 0, wrecks = 0;
            for (int seed = 1; seed <= 8; seed++)
            {
                var t = new Scene(Open - 1200f, 60, seed, "ray", 62f); t.Drive(5f, 62f, 1); string got = t.Sim.PullPlayerOver(); t.PullOver();
                if (t.Sim.Stop == StopPhase.Talking) busy++; else bad += $"\n seed {seed}: {got} {t.Got()}";
                hits += t.Car.ImpactCount; wrecks += t.Sim.UnprovokedCrashes;
            }
            Check("it works in traffic too", busy >= 7, busy + " of 8" + bad); Check("without a crash", wrecks == 0, $"unprovoked {wrecks}, you were hit {hits}");

            // A wreck on the shoulder between you: the trooper can't get any closer, and walks from there.
            var held = new Scene(Open, mph: 60); held.Sim.PullPlayerOver(); held.Drive(60f, 55f, 1, until: () => held.Sim.StopUnit.Lights); held.Drive(5f, 45f, 0);
            held.Drive(5f, 25f, 0, 1.6f); held.Drive(20f, 25f, 0, 1.6f, () => held.Sim.StopUnit.Car.Offset > 2.4f);
            var jam = held.Sim.Create(GameData.LoadVehicles().vehicles.Find(v => v.id == "sedan"), DriverKind.Normal, held.Sim.StopUnit.Car.S + 16f, 0, 0f); held.Sim.ParkOnShoulder(jam); held.Drive(3f, 30f, 0, 1.6f);
            held.Drive(90f, 0f, 0, 1.6f, () => held.Sim.Stop == StopPhase.Talking);
            Check("a wreck between you doesn't leave you waiting forever", held.Sim.Stop == StopPhase.Talking || held.Sim.Stop == StopPhase.None, held.Got());

            var lane = new Scene(Open, mph: 65); lane.Sim.PullPlayerOver(); lane.Drive(60f, 60f, 1, until: () => lane.Sim.StopUnit.Lights); lane.Drive(25f, 0f, 1);
            Check("stopped in a lane, they tell you to move", lane.Sim.Stop == StopPhase.PullOver && lane.Notices.Exists(n => n.Contains("Move to the right shoulder")), lane.Got());
        }

        static void Running()
        {
            var s = new Scene(Open - 3000f, mph: 70); s.Sim.PullPlayerOver(); s.Drive(90f, 70f, 1, until: () => s.Sim.Stop == StopPhase.Fleeing);
            Check("driving on becomes fleeing", s.Sim.Stop == StopPhase.Fleeing && s.Sim.Wanted, s.Got());
            s.Drive(6f, 70f, 1); s.Drive(40f, 0f, 1, until: () => s.Result != null);
            Check("giving up after running is an arrest", s.Result != null && s.Result.Verdict == StopVerdict.Arrest && s.Result.Why == "Fleeing the police", s.Got());

            var off = new Scene(Open, who: "tee"); off.Sim.PullPlayerOver(); off.PullOver(); off.Drive(5f, 60f, 0);
            Check("driving off mid-talk is fleeing", off.Sim.Stop == StopPhase.Fleeing, off.Got());

            var lost = new Scene(Open - 4000f, mph: 70); lost.Sim.PullPlayerOver(); lost.Drive(90f, 70f, 1, until: () => lost.Sim.Stop == StopPhase.Fleeing);
            if (lost.Sim.StopUnit != null) lost.Sim.ForceWreck(lost.Sim.StopUnit.Car, 2f); lost.Drive(2f, 70f, 1);
            Check("losing them leaves you wanted", lost.Sim.Stop == StopPhase.None && lost.Sim.Wanted && lost.Sim.Escapes == 1, lost.Got());
            lost.Drive(60f, 60f, 1); lost.Sim.Clear(); lost.Drive(1f, 60f, 1); for (float a = 300f; a < 1000f && lost.Sim.Police.Count == 0; a += 100f) lost.Sim.BringTrooper(PoliceState.Hiding, lost.Car.S + a); lost.Sim.Police[0].Reader = true; lost.Drive(60f, 60f, 1, until: () => lost.Sim.Stop != StopPhase.None);
            Check("the next trooper knows the plate", lost.Sim.Stop == StopPhase.PullOver, lost.Got());
            lost.Sim.ClearPolice(); Check("a new trip starts clean", !lost.Sim.Wanted && lost.Sim.Stop == StopPhase.None);
        }

        // ---------------------------------------------------------------- everyone else

        static void Road()
        {
            // Traffic going by a parked trooper, against the same road without one.
            float Over(bool trooper, out int slowed)
            {
                float sum = 0f; int n = 0; slowed = 0;
                for (int seed = 1; seed <= 3; seed++)
                {
                    var s = new Scene(Open - 1500f, 70, seed, mph: 58f); if (trooper) s.Sim.BringTrooper(PoliceState.Hiding, s.Car.S + 700f);
                    float at = s.Car.S + 900f;
                    for (int k = 0; k < 40; k++) { s.Drive(1f, 58f, 0); foreach (var c in s.Sim.Cars) if (c.Police == null && Mathf.Abs(c.S - at) < 250f && c.Speed > 5f) { sum += c.Speed * Mph - s.Path.LimitMph(c.S); n++; } }
                    slowed += s.Sim.SlowedForPolice;
                }
                return sum / Mathf.Max(1, n);
            }
            float without = Over(false, out _), with = Over(true, out int braked);
            Check("drivers slow down near a trooper", with < without - 2f && braked > 5, System.FormattableString.Invariant($"{without:F1} over without, {with:F1} with; {braked} slowed"));

            var staged = new Scene(Open - 800f, mph: 60); string got = staged.Sim.BringTrooper(PoliceState.Stopped, staged.Car.S + 600f); float where = staged.Sim.Police.Count > 0 ? staged.Sim.Police[0].Car.S : 0f;
            staged.Drive(40f, 62f, 0, until: () => staged.Car.S > where + 60f);
            Check("somebody else's stop on the shoulder", staged.Sim.Police.Count == 1 && staged.Sim.Police[0].Lights && staged.Sim.Police[0].Target.Speed < .3f, got + " " + staged.Got());
            Check("Move Over covers it", staged.Sim.PlayerOffenses.Exists(o => o.Kind == OffenseKind.MoveOver), staged.Got());
        }
    }
}
