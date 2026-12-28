using System;
using System.Text;
using SurviveI95.Game;
using SurviveI95.Sim;
using UnityEngine;

namespace SurviveI95.EditorTools
{
    /// <summary>
    /// The Cannonballer's rules (M10), checked without Play mode: the clock, the pace against the record, the finish, and that
    /// the speed feel grows with speed, comes only from causes, and never runs away. Live bridge: `cannonbench`. Every line must say ok.
    /// </summary>
    public static class CannonBench
    {
        static StringBuilder report; static int run, failed;
        static void Check(string name, bool ok, string got) { run++; if (!ok) failed++; report.Append(ok ? "ok    " : "FAIL  ").Append(name).Append("  (").Append(got).Append(")\n"); }
        static string S(FormattableString s) => FormattableString.Invariant(s);
        const float Dt = 1f / 60f, Mph = DriveSim.MetersPerSecondToMph;

        /// <summary>The worst the view does over some seconds at a steady speed: turn (degrees), move (cm), and the shake on what's looked at (% of the view).</summary>
        static (float turn, float move, float look, SpeedFeel feel) Hold(float mph, float seconds, float look = 0f, bool chased = false, float fps = 60f, float load = .6f)
        {
            var f = new SpeedFeel(); float turn = 0f, move = 0f, eye = 0f; int n = (int)(seconds * fps);
            for (int i = 0; i < n; i++)
            {
                f.Step(new FeelInput { Mph = mph, Rpm = .3f + mph / 400f, Load = load, Gear = 6, Look = look, Side = 1f, Chased = chased }, 1f / fps);
                if (i < fps) continue; turn = Mathf.Max(turn, f.Turn.magnitude); move = Mathf.Max(move, f.Move.magnitude * 100f); eye = Mathf.Max(eye, f.LookShake.magnitude * 100f);
            }
            return (turn, move, eye, f);
        }

        public static string Run()
        {
            report = new StringBuilder(); run = failed = 0;
            // ---- the run
            var r = new CannonRun(300f, 40300f, null); float len = r.Length;
            Check("the first record fits the road", r.Record.Fits(len), S($"{CannonRun.Time(r.Record.seconds)} for {len / 1609.34f:F1} mi, {len / r.Record.seconds * Mph:F0} mph average"));
            for (int i = 0; i < 600; i++) r.Step(300f, 0f, Dt); Check("the clock waits for you to move", r.Seconds == 0f && !r.Rolling, S($"{r.Seconds:F1} s after 10 s standing"));
            float s = 300f, v = 120f / Mph, worst = 0f; int steps = 0; double far = 300.0; while (!r.Done && steps++ < 200000) { far += v * (double)Dt; r.Step((float)far, v, Dt); }
            Check("it ends at the line", r.Done && Mathf.Abs(r.Seconds - len / v) < .05f, S($"{r.Seconds:F2} s, by hand {len / v:F2}"));
            Check("a split every kilometer", r.Splits.Count == r.Record.splits.Count && Mathf.Abs(r.Splits[9] - 10000f / v) < .05f, S($"{r.Splits.Count} splits, the tenth {r.Splits[9]:F2}"));
            Check("faster than the record is a record", r.Beaten == r.Seconds < r.Record.seconds, S($"{CannonRun.Gap(r.Seconds - r.Record.seconds)}"));
            var mine = JsonUtility.FromJson<CannonRecord>(JsonUtility.ToJson(r.AsRecord("YOUR BEST"))); var again = new CannonRun(300f, 40300f, mine); s = 300f;
            far = 300.0; while (!again.Done) { far += v * (double)Dt; again.Step((float)far, v, Dt); worst = Mathf.Max(worst, Mathf.Abs(again.Behind)); }
            Check("the same run against itself is level all the way", again.Record.who == "YOUR BEST" && worst < .1f, S($"worst gap {worst:F3} s"));
            var stop = new CannonRun(300f, 40300f, mine); s = 300f; for (int i = 0; i < 3600; i++) { s += v * Dt; stop.Step(s, v, Dt); } float gap = stop.Behind; for (int i = 0; i < 1200; i++) stop.Step(s, 0f, Dt);
            Check("standing still costs what it takes", Mathf.Abs(stop.Behind - gap - 20f) < .1f, S($"20 s stopped cost {stop.Behind - gap:F1} s"));
            stop.Step(s + 5000f, v, Dt); Check("being set down up the road doesn't count", stop.Jumped, "jumped"); stop.Bust(); float at = stop.Seconds; stop.Step(s, v, Dt); Check("an arrest ends it", stop.Over && !stop.Beaten && stop.Seconds == at, "busted");
            Check("a record for another road is thrown out", new CannonRun(300f, 30300f, mine).Record.who == "THE RECORD", "length changed");
            // ---- the feel
            float[] mphs = { 60f, 90f, 120f, 150f }; var h = new (float turn, float move, float look, SpeedFeel feel)[4]; for (int i = 0; i < 4; i++) h[i] = Hold(mphs[i], 12f);
            var e = new (float turn, float move, float look, SpeedFeel feel)[4]; for (int i = 0; i < 4; i++) e[i] = Hold(mphs[i], 12f, 1f);
            for (int i = 0; i < 4; i++) report.Append(S($"      {mphs[i]:F0} mph: view {h[i].turn:F2} deg {h[i].move:F1} cm, on a mirror {e[i].look:F2}% of the view, wider by {h[i].feel.Fov:F1} deg, tunnel {h[i].feel.Tunnel:F2}, others hushed {h[i].feel.Hush:F2}, heart in a mirror {e[i].feel.Bpm:F0}\n"));
            Check("each step up in speed is felt more", h[0].turn < h[1].turn && h[1].turn < h[2].turn && h[2].turn < h[3].turn, S($"{h[0].turn:F2} {h[1].turn:F2} {h[2].turn:F2} {h[3].turn:F2} deg"));
            Check("nothing on a mirror at 60", e[0].look < .01f, S($"{e[0].look:F3}%")); Check("a mirror shakes more the faster you go", e[1].look < e[2].look && e[2].look < e[3].look, S($"{e[1].look:F2} {e[2].look:F2} {e[3].look:F2}%"));
            Check("a mirror can still be read at 150", e[3].look < 4f, S($"{e[3].look:F2}% of the view"));
            Check("looking longer is worse", Hold(150f, 1.2f, 1f).feel.Strain < Hold(150f, 4f, 1f).feel.Strain, S($"{Hold(150f, 1.2f, 1f).feel.Strain:F2} then {Hold(150f, 4f, 1f).feel.Strain:F2}"));
            var still = Hold(0f, 6f, 0f, false, 60f, 0f); Check("standing at idle hardly stirs", still.turn < .02f && still.move < .1f, S($"{still.turn:F3} deg {still.move:F2} cm"));
            var slow = Hold(150f, 12f, 1f, false, 25f); Check("the same at 25 frames a second", slow.turn < h[3].turn * 2.2f && slow.look < 4.5f, S($"{slow.turn:F2} deg, {slow.look:F2}%"));
            Check("a trooper behind you is a pounding heart", Hold(80f, 10f, 0f, true).feel.Bpm > 120f && Hold(80f, 10f).feel.Heart < .05f, S($"{Hold(80f, 10f, 0f, true).feel.Bpm:F0} bpm against {Hold(80f, 10f).feel.Bpm:F0}"));
            // Causes: a gear, the turbo, a miss.
            FeelInput On(float mph, int gear, float load, float accel, bool turbo = true) => new FeelInput { Mph = mph, Rpm = .6f, Load = load, Gear = gear, LongAccel = accel, Turbo = turbo };
            var g = new SpeedFeel(); for (int i = 0; i < 120; i++) g.Step(On(90f, 4, 1f, 2f), Dt); g.Shifted = false; float nod = 0f, before = 0f; for (int i = 0; i < 30; i++) { g.Step(On(90f, 4, 1f, 2f), Dt); before = Mathf.Max(before, Mathf.Abs(g.Turn.x)); } for (int i = 0; i < 30; i++) { g.Step(On(90f, 5, 1f, 2f), Dt); nod = Mathf.Max(nod, Mathf.Abs(g.Turn.x)); }
            Check("a gear change kicks once", g.Shifted && nod > before * 2f, S($"nod {nod:F2} deg against {before:F2}"));
            var b = new SpeedFeel(); for (int i = 0; i < 120; i++) b.Step(On(80f, 4, .2f, 0f), Dt); float back = 0f; bool hit = false; for (int i = 0; i < 40; i++) { b.Step(On(80f, 4, 1f, 2.6f), Dt); back = Mathf.Min(back, b.Move.z); hit |= b.TurboHit; } Check("the push shoves you back", hit && back < -.02f, S($"{back * 100f:F1} cm")); for (int i = 0; i < 60; i++) b.Step(On(80f, 4, 1f, 2.6f), Dt); b.Step(On(80f, 4, 0f, 0f), Dt); Check("lifting off lets the boost go", b.BlewOff, S($"boost was {b.Boost:F2}"));
            var na = new SpeedFeel(); for (int i = 0; i < 200; i++) na.Step(On(80f, 4, 1f, 2f, false), Dt); na.Step(On(80f, 4, 0f, 0f, false), Dt); Check("no turbo, no whistle", na.Boost == 0f && !na.BlewOff, S($"{na.Boost:F2}"));
            var m = new SpeedFeel(); for (int i = 0; i < 60; i++) m.Step(On(100f, 6, .5f, 0f), Dt); m.Miss(1f, 1f); float jolt = 0f, late = 0f; for (int i = 0; i < 120; i++) { m.Step(On(100f, 6, .5f, 0f), Dt); if (i < 30) jolt = Mathf.Max(jolt, Mathf.Abs(m.Turn.z)); if (i > 90) late = Mathf.Max(late, Mathf.Abs(m.Turn.z)); } Check("a near miss jolts and is gone in a second and a half", jolt > .8f && late < jolt * .25f, S($"{jolt:F2} deg, then {late:F2}"));
            // The comedown: earned, once, and it ends.
            var c = new SpeedFeel(); for (int i = 0; i < 600; i++) c.Step(On(140f, 6, .6f, 0f), Dt); for (int i = 0; i < 180; i++) c.Step(new FeelInput { Stopped = true, Gear = 1 }, Dt); float deep = c.Comedown; for (int i = 0; i < 1200; i++) c.Step(new FeelInput { Stopped = true, Gear = 1 }, Dt);
            var calm = new SpeedFeel(); for (int i = 0; i < 600; i++) calm.Step(On(65f, 6, .4f, 0f), Dt); for (int i = 0; i < 180; i++) calm.Step(new FeelInput { Stopped = true, Gear = 1 }, Dt); Check("the comedown: silence after a fast run, and only then", deep > .95f && c.Comedown < .01f && calm.Comedown == 0f, S($"{deep:F2}, then {c.Comedown:F2}; after 65 mph {calm.Comedown:F2}"));
            return $"{run - failed} of {run} ok\n" + report;
        }

        public static string Command(string[] a, PlayerCar car)
        {
            string what = a.Length > 2 ? a[2] : "status"; if (what == "record") { PlayerPrefs.DeleteKey("cannonRecord"); return "the first record is back"; }
            if (car == null) return "ERROR not in Play mode";
            switch (what)
            {
                case "start": car.Haul.End(); car.Trip.Hold = true; car.Trip.Begin(); car.UseCar(a.Length > 3 ? a[3] : "sport_sedan"); car.Place(car.startS); car.Cannon.Begin(); car.Hud.SkipTitle = true; car.SetCockpit(true); break;
                case "end": car.Cannon.End(); break;
                case "pilot": // <mph> [times faster than life]: a robot runs the whole road about a lane and a half from its right edge, easing off for the bends
                {
                    float top = float.Parse(a[3], System.Globalization.CultureInfo.InvariantCulture); var bot = new LaneBot { Smooth = true, EdgeOffset = -5.5f }; Time.timeScale = a.Length > 4 ? float.Parse(a[4], System.Globalization.CultureInfo.InvariantCulture) : 1f;
                    car.Traffic.Sim.Clear(); float at = float.NaN;
                    PlayerCar.AutoDriver = (p, c) =>
                    {
                        // Where lanes come and go it drifts over early and gently, as a driver does.
                        float s = c.S, want = float.MaxValue; for (float d = 0f; d <= 240f; d += 30f) want = Mathf.Min(want, p.HalfWidth(s + d)); want -= 5.5f;
                        at = float.IsNaN(at) ? c.Lateral : Mathf.MoveTowards(at, want, 1.3f * Time.fixedDeltaTime); bot.EdgeOffset = at - p.HalfWidth(s);
                        float bend = 1e-5f; for (float d = 0f; d < 260f; d += 20f) bend = Mathf.Max(bend, Mathf.Abs(p.Curvature(c.S + d))); bot.SpeedMph = Mathf.Min(top, Mathf.Sqrt(4.2f / bend) * Mph); return bot.Think(p, c);
                    };
                    break;
                }
                case "speed": car.Sim.Speed = float.Parse(a[3], System.Globalization.CultureInfo.InvariantCulture) / Mph; car.Sim.Gear = 'D'; break; // at that speed now, for tests
                case "side": car.Sim.Lateral += float.Parse(a[3], System.Globalization.CultureInfo.InvariantCulture); break; // over this many meters now
                case "dial": car.TestDial = a[3] == "on"; break;
                case "feel": car.Rush.TestMph = float.Parse(a[3], System.Globalization.CultureInfo.InvariantCulture); break;
                case "miss": car.Rush.Feel.Miss(float.Parse(a[3], System.Globalization.CultureInfo.InvariantCulture), 1f); break;
            }
            return car.Cannon.Status() + "\n" + car.Rush.Status();
        }
    }
}
