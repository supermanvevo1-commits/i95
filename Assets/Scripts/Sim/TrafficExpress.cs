using System;
using System.Collections.Generic;
using SurviveI95.World;
using UnityEngine;

namespace SurviveI95.Sim
{
    /// <summary>
    /// 95 Express (6.4): the two left lanes are toll lanes behind a line of flexible poles. Drivers cross the line only at the
    /// gaps; at each one a driver in the regular lanes decides whether the time saved is worth the toll, and one in the express
    /// lanes whether it's time to get out. The toll rises as the regular lanes slow, from $0.50 to $10.50 (FDOT's range on
    /// 95 Express), and a gantry past each way in bills the plate. Now and then an aggressive driver cuts through the poles,
    /// as Miami drivers famously do. The player pays the posted toll at each gantry they pass in the express lanes.
    /// </summary>
    public partial class TrafficSim
    {
        public const float TollMin = .5f, TollMax = 10.5f;
        /// <summary>The toll posted right now.</summary>
        public float Toll = TollMin;
        public int PoleCrossings, PoleCuts, PoleSlips, ExpressEntries, ExpressExits;
        /// <summary>For tests: crossings of the pole line that weren't a deliberate cut (a swerve, a crash).</summary>
        public readonly List<string> SlipLog = new List<string>();
        public float PlayerTolls;
        /// <summary>The player passed a gantry in the express lanes: the amount billed.</summary>
        public Action<float> TollCharged;
        /// <summary>Where someone went through the pole line lately (s, sim time, which way: +1 out to the right), so the
        /// poles there can bend over and spring back.</summary>
        public readonly List<Vector3> PoleHits = new List<Vector3>();
        float tollTimer, playerPrevS = float.NaN, gpSpeed = -1f, expSpeed = -1f, poleNoticeAt = -99f, cutNoticeAt = -99f;
        bool playerPrevIn, poleBump;
        public float Congestion { get; private set; }

        public ExpressRun RunAt(float s)
        {
            foreach (var r in path.Express) if (s >= r.From && s <= r.To) return r;
            return null;
        }

        /// <summary>The lowest-numbered express lane here (lanes count from the right).</summary>
        public int FirstExpressLane(float s) => LaneCount(s) - 2;

        /// <summary>Lateral of the pole line, between the express lanes and the regular ones.</summary>
        public float PoleLine(float s) => path.HalfWidth(s) - RoutePath.LaneWidth * FirstExpressLane(s);

        public bool PolesAt(float s) { var r = RunAt(s); return r != null && !r.InGap(s); }

        bool InExpress(TrafficCar c) => RunAt(c.S) != null && c.Lane >= FirstExpressLane(c.S);

        /// <summary>May this car change to that lane? Not across the poles (unless it's cutting through), and across a gap only
        /// if it means to: in to pay, or out to leave.</summary>
        bool ExpressAllows(TrafficCar c, int to)
        {
            if (PlayerChaser(c)) return true; // after you, the poles don't stop them (8.7)
            var run = RunAt(c.S);
            if (run == null) return true;
            int first = FirstExpressLane(c.S);
            bool fromIn = c.Lane >= first, toIn = to >= first;
            if (fromIn == toIn) return true;
            float reach = Mathf.Min(c.S + c.Speed * 3.5f, run.To);
            if (!run.InGap(c.S) || !run.InGap(reach)) return c.CutPoles;
            return toIn ? c.WantsIn : c.WantsOut;
        }

        /// <summary>
        /// How likely this driver is to pay: more when the regular lanes crawl and the toll is low, more for hurried and
        /// well-off drivers. Most drivers stay out when traffic flows (the express lanes run light off-peak).
        /// </summary>
        float UseChance(TrafficCar c)
        {
            float p = .1f + .6f * Congestion + .2f * c.Traits.Aggression - Toll / 16f;
            string prof = c.Profile != null ? c.Profile.id : "";
            if (prof == "luxury" || prof == "sporty" || prof == "work") p += .1f;
            if (prof == "snowbird" || prof == "leisure") p -= .08f;
            return Mathf.Clamp(p, .02f, .85f);
        }

        /// <summary>Per driver, each step: decide at each gap whether to get in or out, head for it, or (rarely) cut through.</summary>
        void ExpressPlan(TrafficCar c, int i, float dt)
        {
            var run = RunAt(c.S);
            if (run == null) { c.WantsIn = c.WantsOut = c.CutPoles = false; return; }
            if (c.Kind == DriverKind.Truck || c.Wrecked || c.PullingOver) return; // trucks with three or more axles aren't allowed in
            int first = FirstExpressLane(c.S);
            bool inside = c.Lane >= first;
            // The gap this driver is in or about to reach.
            Vector2 gap = Vector2.zero; bool found = false;
            foreach (var g in run.Gaps) if (g.y > c.S && g.x - c.S < 600f) { gap = g; found = true; break; }
            if (found && c.GapDecided != gap.x)
            {
                c.GapDecided = gap.x;
                bool lastGap = run.To - gap.y < 50f;
                if (inside) c.WantsOut = lastGap || c.S > c.ExpressUntil;
                else
                {
                    c.WantsIn = !lastGap && Chance(UseChance(c));
                    if (c.WantsIn) c.ExpressUntil = c.S + CR(4000f, 16000f);
                }
            }
            if (run.InGap(c.S) && c.WantLane < 0)
            {
                if (!inside && c.WantsIn) { c.WantLane = first; c.Hurry = run.InGap(c.S + 250f) == false; }
                else if (inside && c.WantsOut) { c.WantLane = first - 1; c.Hurry = run.InGap(c.S + 250f) == false; }
            }
            // A cutter: stuck behind slower traffic beside open express lanes, an aggressive driver goes through the poles.
            if (!inside && !c.CutPoles && c.Lane == first - 1 && !run.InGap(c.S) && (c.Kind == DriverKind.Weaver || c.Kind == DriverKind.Tailgater)
                && c.Traits.Aggression > .8f && c.Speed < c.Desired - 4f && Chance(.002f * dt))
            { c.CutPoles = true; c.WantLane = first; }
            if (c.CutPoles && c.WantLane < 0) c.WantLane = first;
        }

        /// <summary>After a lane change: counts entries, exits and cuts through the poles.</summary>
        void ExpressCrossed(TrafficCar c, int from, int to)
        {
            var run = RunAt(c.S);
            if (run == null) return;
            int first = FirstExpressLane(c.S);
            bool fromIn = from >= first, toIn = to >= first;
            if (fromIn == toIn) return;
            // Where a lane is added or dropped the lane numbers shift under the cars: not a crossing anyone made.
            if (LaneCount(c.S - 80f) != LaneCount(c.S) || LaneCount(c.S + 80f) != LaneCount(c.S)) { c.CutPoles = false; return; }
            if (!run.InGap(c.S) || c.CutPoles)
            {
                if (c.CutPoles) PoleCuts++; else { PoleSlips++; if (SlipLog.Count < 8) SlipLog.Add(System.FormattableString.Invariant($"{c.Def.id} {c.Kind} {from}->{to} s={c.S:F0} hurry={c.Hurry} evaded={clock - c.EvadedAt < 1f} pull={c.PullingOver} want={c.WantLane} lanes={LaneCount(c.S)}")); }
                c.CutPoles = false; c.ExpressUntil = c.S + CR(3000f, 9000f);
                PoleHits.Add(new Vector3(c.S + c.Speed * 1.5f, clock, toIn ? -1f : 1f));
                if (player.Present && Mathf.Abs(c.S - player.S) < 160f && clock - cutNoticeAt > 20f)
                {
                    cutNoticeAt = clock;
                    Notice?.Invoke($"The {Describe(c.Def, c.Paint)}{PlateNote(c.PlateState)} just cut through the Express poles.");
                }
            }
            if (toIn) { ExpressEntries++; c.WantsIn = false; } else { ExpressExits++; c.WantsOut = false; }
        }

        /// <summary>The toll follows the traffic: every minute it moves (at most a dollar at a time) toward a price set by how
        /// much the regular lanes have slowed, and goes up a little more if the express lanes themselves drop under 45 mph
        /// (the speed FDOT prices to keep).</summary>
        void StepExpress(float dt, float anchor)
        {
            for (int k = PoleHits.Count - 1; k >= 0; k--) if (clock - PoleHits[k].y > 6f) PoleHits.RemoveAt(k);
            if (path.Express.Count == 0) return;
            tollTimer -= dt;
            if (tollTimer <= 0f)
            {
                tollTimer = 60f;
                float gp = 0f, gpWant = 0f, ex = 0f; int ng = 0, ne = 0;
                foreach (var c in Cars)
                {
                    if (c.Wrecked || Mathf.Abs(c.S - anchor) > 900f || RunAt(c.S) == null) continue;
                    if (c.Lane >= FirstExpressLane(c.S)) { ex += c.Speed; ne++; }
                    else { gp += c.Speed; gpWant += Mathf.Max(1f, c.Desired); ng++; }
                }
                gpSpeed = ng > 0 ? gp / ng : -1f; expSpeed = ne > 0 ? ex / ne : -1f;
                Congestion = ng > 0 ? Mathf.Clamp01((1f - gp / gpWant) / .5f) : 0f;
                float target = TollMin + (TollMax - TollMin) * Mathf.Pow(Congestion, 1.4f);
                if (ne > 2 && expSpeed < MphToMs(45f)) target += 1f;
                target = Mathf.Clamp(Mathf.Round(target * 4f) / 4f, TollMin, TollMax);
                Toll = Mathf.Clamp(Mathf.Round(Mathf.MoveTowards(Toll, target, 1f) * 4f) / 4f, TollMin, TollMax);
            }
            if (!player.Present) { playerPrevS = float.NaN; return; }
            var run = RunAt(player.S);
            bool isIn = run != null && player.Lateral < PoleLine(player.S);
            if (run != null && !float.IsNaN(playerPrevS) && Mathf.Abs(player.S - playerPrevS) < 50f)
            {
                // Through the poles: they fold over and spring back up; a thump through the car.
                if (isIn != playerPrevIn && !run.InGap(player.S))
                {
                    PoleCrossings++; poleBump = true;
                    PoleHits.Add(new Vector3(player.S, clock, isIn ? -1f : 1f));
                    if (clock - poleNoticeAt > 8f) { poleNoticeAt = clock; Notice?.Invoke("You cut through the 95 Express poles. That's a moving violation in Florida; a trooper would write you up."); }
                }
                foreach (var g in run.Gantries)
                    if (playerPrevS < g && player.S >= g && isIn)
                    {
                        PlayerTolls += Toll;
                        TollCharged?.Invoke(Toll);
                        Notice?.Invoke(System.FormattableString.Invariant($"95 Express toll: ${Toll:0.00}, billed to your plate."));
                    }
            }
            playerPrevS = player.S; playerPrevIn = isIn;
        }

        /// <summary>The thump of going through the poles, delivered with the other contacts.</summary>
        void PoleBump(DriveSim car) { if (poleBump) { poleBump = false; car.RunOverBumps++; } }

        /// <summary>For tests: the toll, the speeds in and out of the express lanes, and who is using them.</summary>
        public string ExpressSpread()
        {
            int inside = 0, outside = 0;
            foreach (var c in Cars) if (RunAt(c.S) != null) { if (c.Lane >= FirstExpressLane(c.S)) inside++; else outside++; }
            var sb = new System.Text.StringBuilder();
            foreach (var r in path.Express) sb.Append(System.FormattableString.Invariant($"[{r.From:F0}-{r.To:F0} gaps {r.Gaps.Count} gantries {r.Gantries.Count}] "));
            return System.FormattableString.Invariant($"toll=${Toll:0.00} congestion={Congestion:F2} regularMph={gpSpeed * 2.237f:F0} expressMph={expSpeed * 2.237f:F0} carsIn={inside} carsOut={outside} entries={ExpressEntries} exits={ExpressExits} cuts={PoleCuts} slips={PoleSlips} {string.Join("; ", SlipLog)} playerCrossings={PoleCrossings} playerTolls=${PlayerTolls:0.00} | {sb}");
        }
    }
}
