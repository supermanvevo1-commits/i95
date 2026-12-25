using SurviveI95.Sim;
using UnityEngine;

namespace SurviveI95.Game
{
    /// <summary>A traffic stop on screen (8.5): the lights in your mirror, what the trooper says, and what you can answer.</summary>
    public partial class Hud
    {
        static readonly Color PoliceRed = new Color(1f, .1f, .08f), PoliceBlue = new Color(.15f, .35f, 1f);

        void DrawStop()
        {
            var traffic = car.Traffic; var sim = traffic != null ? traffic.Sim : null;
            if (sim == null || sim.Stop == StopPhase.None || car.Trip != null && car.Trip.Arrived) return;
            if (sim.Stop == StopPhase.Fleeing) { DrawChase(sim); return; } // 8.7
            if (sim.StopUnit == null && sim.Talk == null) return;
            float s = scale, W = Screen.width, H = Screen.height;

            if (sim.Stop == StopPhase.PullOver)
            {
                if (!sim.StopUnit.Lights) return; // you don't know yet
                // The mirrors flash: red on one side of the screen, blue on the other, soft.
                bool left = Mathf.Repeat(Time.time * 1.7f, 1f) < .5f; float pulse = .1f + .1f * Mathf.Abs(Mathf.Sin(Time.time * 21f));
                var keep = GUI.color; GUI.color = left ? new Color(PoliceRed.r, PoliceRed.g, PoliceRed.b, pulse) : new Color(PoliceBlue.r, PoliceBlue.g, PoliceBlue.b, pulse);
                GUI.DrawTexture(new Rect(left ? -W * .2f : W * .8f, 0f, W * .4f, H), soft); GUI.color = keep;
                string say = "PULL OVER  ·  RIGHT SHOULDER, THEN STOP";
                float w = label.CalcSize(new GUIContent(say)).x + 56f * s; var r = new Rect((W - w) / 2f, H * .235f, w, 46f * s);
                Panel(r, ChipColor, 10f * s);
                Fill(new Rect(r.x + 10f * s, r.y + 9f * s, 5f * s, r.height - 18f * s), left ? PoliceRed : PoliceBlue);
                Text(r, say, label, Ink);
                return;
            }
            if (sim.Stop == StopPhase.Walking) { Text(new Rect(0f, H - 210f * s, W, 34f * s), "THE TROOPER IS WALKING UP", small, Dim); return; }
            var talk = sim.Talk; if (talk == null || sim.Stop == StopPhase.Over && sim.StopFor > 9f) return;

            float pw = Mathf.Min(860f * s, W * .8f), pad = 26f * s, row = 38f * s;
            var line = new GUIStyle(label) { wordWrap = true, alignment = TextAnchor.UpperLeft };
            float lh = line.CalcHeight(new GUIContent(talk.Line), pw - pad * 2f);
            bool waiting = talk.Checking; int n = waiting || talk.Done ? 0 : talk.Answers.Count;
            string foot = waiting ? "RUNNING YOUR LICENSE" + new string('.', 1 + (int)Mathf.Repeat(Time.time * 1.6f, 3f)) : talk.Done ? Outcome(talk.Result) : "";
            float ph = 54f * s + lh + (n > 0 ? 16f * s + n * row : 0f) + (foot != "" ? 44f * s : 0f) + 18f * s;
            var p = new Rect((W - pw) / 2f, H - 150f * s - ph, pw, ph);
            Panel(p, new Color(.05f, .06f, .07f, .88f), 14f * s);
            var name = new GUIStyle(small) { alignment = TextAnchor.MiddleLeft };
            Text(new Rect(p.x + pad, p.y + 14f * s, pw, 26f * s), talk.Officer.ToUpper(), name, SubtitleName, false);
            Text(new Rect(p.x + pad, p.y + 48f * s, pw - pad * 2f, lh + 4f * s), talk.Line, line, Ink, false);
            float y = p.y + 64f * s + lh; bool padHeld = UnityEngine.InputSystem.Gamepad.current != null;
            for (int i = 0; i < n; i++, y += row)
            {
                var key = new Rect(p.x + pad, y + 3f * s, 30f * s, 30f * s);
                Panel(key, new Color(1f, 1f, 1f, .12f), 6f * s); Text(key, padHeld ? PadKeys[i] : (i + 1).ToString(), small, Accent, false);
                Text(new Rect(p.x + pad + 44f * s, y, pw - pad * 2f - 44f * s, 36f * s), talk.Answers[i].say, name, Ink, false);
            }
            if (foot != "") Text(new Rect(p.x + pad, y, pw - pad * 2f, 36f * s), foot, name, waiting ? Dim : talk.Result.Verdict == StopVerdict.Warning ? CruiseGreen : talk.Result.Verdict == StopVerdict.Ticket ? LimitAmber : PoliceRed, false);
        }

        static readonly string[] PadKeys = { "▲", "▶", "▼", "◀" };

        static string Outcome(StopResult r)
        {
            string end = r.Reported ? "  ·  YOU HAVE THE BADGE NUMBER" : "";
            switch (r.Verdict)
            {
                case StopVerdict.Warning: return (r.Bribe > 0 ? $"${r.Bribe} CASH, NO RECEIPT" : r.GaveNumber ? "NO TICKET. THEY HAVE YOUR NUMBER" : "WARNING") + end;
                case StopVerdict.Ticket: return $"TICKET  ·  ${r.Dollars}  ·  {(r.Points == 0 ? "NO POINTS" : r.Points + " POINTS")}" + (r.Tickets.Count > 1 ? $"  ·  {r.Tickets.Count} CITATIONS" : "") + end;
                case StopVerdict.CourtDate: return "CRIMINAL COURT DATE" + end;
                default: return "UNDER ARREST";
            }
        }
    }
}
