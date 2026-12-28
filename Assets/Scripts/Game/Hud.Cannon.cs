using SurviveI95.Sim;
using UnityEngine;

namespace SurviveI95.Game
{
    /// <summary>
    /// The Cannonballer's screen (M10): the clock, the pace against the record, gas and the scanner, and nothing else. There's
    /// no speed on it. You look down for that, and at 140 looking down costs something.
    /// </summary>
    public partial class Hud
    {
        float dialUp; GUIStyle clockStyle;

        void DrawCannon()
        {
            var c = car.Cannon; var run = c.Run; var feel = car.Rush.Feel; float s = scale, W = Screen.width, H = Screen.height;
            if (clockStyle == null || clockStyle.fontSize != Mathf.RoundToInt(66f * s)) clockStyle = new GUIStyle(big) { fontSize = Mathf.RoundToInt(66f * s) };
            if (run.Over) { DrawCannonEnd(c, run); if (car.FlashText != null) Text(new Rect(0, H - 64f * s, W, 40f * s), car.FlashText, label, Ink); return; }
            // The words shiver with the car.
            var j = PlayerCar.RoadShake ? new Vector2(feel.Turn.z * 5f, feel.Turn.x * 7f) * s : Vector2.zero; j = Vector2.ClampMagnitude(j, 9f * s);

            Text(new Rect(j.x, 20f * s + j.y, W, 70f * s), CannonRun.Time(run.Seconds), clockStyle, Ink);
            if (run.Rolling) { float gap = run.Behind; Text(new Rect(j.x, 84f * s + j.y, W, 36f * s), CannonRun.Gap(gap), label, Mathf.Abs(gap) < .05f ? Dim : gap < 0f ? CruiseGreen : Accent); }
            else Text(new Rect(0f, 86f * s, W, 32f * s), run.Record.who + "  " + CannonRun.Time(run.Record.seconds) + "   ·   THE CLOCK STARTS WHEN YOU MOVE", small, Dim);
            if (!run.Rolling) Text(new Rect(0f, 122f * s, W, 26f * s), "HOLD  TAB  SPEEDOMETER     C  BEHIND YOU     RIGHT MOUSE  MIRRORS", tiny, Dim);

            // Gas, bottom left: a line that shortens.
            var trip = car.Trip; float f = trip != null ? trip.FuelFraction : 1f, m = 40f * s, by = H - 44f * s; bool low = f < .125f;
            var left = new GUIStyle(small) { alignment = TextAnchor.MiddleLeft }; var right = new GUIStyle(small) { alignment = TextAnchor.MiddleRight };
            Text(new Rect(m + j.x, by - 32f * s + j.y, 200f * s, 26f * s), "GAS", left, low ? FuelLow : Dim);
            Fill(new Rect(m + j.x, by + j.y, 190f * s, 4f * s), new Color(1f, 1f, 1f, .2f)); Fill(new Rect(m + j.x, by + j.y, 190f * s * f, 4f * s), low ? FuelLow : Ink);

            // The scanner, bottom right: five bars and a few words.
            var (line, near) = c.Scanner(); bool hot = near > .75f; int bars = near <= 0f ? 0 : 1 + Mathf.Min(4, (int)(near * 5f)); var tint = near <= 0f ? Dim : hot ? PoliceRed : LimitAmber;
            Text(new Rect(W - m - 620f * s + j.x, by - 32f * s + j.y, 620f * s, 26f * s), line == "" ? "SCANNER QUIET" : line, right, tint);
            bool blink = hot && Mathf.Repeat(Time.time * 5f, 1f) < .35f;
            for (int i = 0; i < 5; i++) Fill(new Rect(W - m - 190f * s + i * 39f * s + j.x, by + j.y, 34f * s, 4f * s), i < bars && !blink ? tint : new Color(1f, 1f, 1f, .2f));

            DrawBelt(m + j.x, by - 76f * s + j.y, false);

            // From outside the car there are no gauges: the look down brings the dial up instead.
            dialUp = car.Cockpit ? 0f : car.DialLook; if (dialUp > .01f) DrawBigDial(dialUp, feel);

            DrawCard(); DrawStop();
            if (car.Radio != null && car.Radio.ListOpen) DrawRadio();
            if (car.Phone != null && (car.Phone.Up > .01f || car.Phone.Asking)) DrawPhone();
            if (car.FlashText != null) Text(new Rect(0, H - 64f * s, W, 40f * s), car.FlashText, label, Ink);
            if (car.Sim.Disabled || car.Sim.Down || car.Sim.Ejected) Text(new Rect(0, H * .3f, W, 60f * s), car.Sim.IsBike ? "DOWN  ·  PRESS R TO GET BACK ON" : car.Sim.Ejected ? "THROWN FROM THE CAR  ·  PRESS R" : "CAR DISABLED  ·  PRESS R TO RECOVER", notice, Accent);
        }

        void DrawBigDial(float up, SpeedFeel feel)
        {
            float s = scale, k = Mathf.SmoothStep(0f, 1f, up), D = 430f * s; var shake = PlayerCar.RoadShake ? feel.LookShake * Screen.height * .8f : Vector2.zero;
            var c = new Vector2(Screen.width / 2f + shake.x, Screen.height - D * .47f * k + D * .6f * (1f - k) + shake.y); float R = D / 2f;
            GUI.DrawTexture(new Rect(c.x - R, c.y - R, D, D), dial);
            for (int mph = 0; mph <= DialMaxMph; mph += 20) { float a = AngleFor(mph) * Mathf.Deg2Rad; var p = c + new Vector2(Mathf.Sin(a), -Mathf.Cos(a)) * R * .66f; Text(new Rect(p.x - 30f * s, p.y - 14f * s, 60f * s, 28f * s), mph.ToString(), label, Ink, false); }
            float nw = 18f * s, nh = R * .9f, tail = nh * Tail / (1f - Tail); Rotated(needle, new Rect(c.x - nw / 2f, c.y - nh, nw, nh + tail), c, AngleFor(needleMph + (PlayerCar.RoadShake ? feel.Needle : 0f)), Color.white);
            GUI.DrawTexture(new Rect(c.x - 28f * s, c.y - 28f * s, 56f * s, 56f * s), hub);
            Text(new Rect(c.x - 100f * s, c.y + 26f * s, 200f * s, 60f * s), Mathf.RoundToInt(Mathf.Abs(car.Sim.Speed) * DriveSim.MetersPerSecondToMph).ToString(), big, Ink);
        }

        void DrawCannonEnd(Cannonball c, CannonRun run)
        {
            float s = scale, a = Mathf.Clamp01((Time.time - c.EndedAt) / .5f), w = 620f * s, h = 430f * s; if (c.EndedAt <= 0f) return;
            var r = new Rect((Screen.width - w) / 2f, (Screen.height - h) / 2f - 30f * s, w, h); Color A(Color x) => new Color(x.r, x.g, x.b, x.a * a);
            Panel(r, new Color(.05f, .06f, .07f, .88f * a), 14f * s);
            float gap = run.Seconds - run.Record.seconds;
            Text(new Rect(r.x, r.y + 22f * s, w, 22f * s), Spaced(run.Busted ? "ARRESTED" : c.NewRecord ? "NEW RECORD" : "FORT LAUDERDALE"), small, A(c.NewRecord ? CruiseGreen : Accent), false);
            Text(new Rect(r.x, r.y + 50f * s, w, 76f * s), run.Busted ? "County jail" : CannonRun.Time(run.Seconds), clockStyle, A(Ink), false);
            Text(new Rect(r.x, r.y + 128f * s, w, 34f * s), run.Busted ? $"{run.Meters / 1609.34f:0.0} miles in {CannonRun.Time(run.Seconds)}" : CannonRun.Gap(gap).Substring(1) + (gap < 0f ? "  AHEAD OF " : "  BEHIND ") + run.Record.who, label, A(!run.Busted && gap < 0f ? CruiseGreen : Accent), false);
            var rows = new[]
            {
                ("The time to beat", CannonRun.Time((c.NewRecord ? run.Seconds : run.Record.seconds)) + (c.NewRecord ? "  ·  yours now" : "")),
                ("Average", $"{run.AverageMph:0} mph over {run.Meters / 1609.34f:0.0} mi"), ("Top speed", $"{run.TopMph:0} mph"),
                ("Near misses", run.NearMisses == 0 ? "None" : run.NearMisses.ToString()),
                ("Police", car.Trip.Chases.Count > 0 ? car.Trip.ChaseLine : car.Trip.Stops.Count > 0 ? car.Trip.StopLine : "Never caught you"),
            };
            var key = new GUIStyle(tiny) { alignment = TextAnchor.MiddleLeft }; var val = new GUIStyle(tiny) { alignment = TextAnchor.MiddleRight, font = car.hudFontBold }; float y = r.y + 178f * s;
            foreach (var (k, v) in rows) { Fill(new Rect(r.x + 30f * s, y + 33f * s, w - 60f * s, 1f * s), new Color(1f, 1f, 1f, .07f * a)); Text(new Rect(r.x + 30f * s, y, w - 60f * s, 32f * s), k, key, A(Dim), false); Text(new Rect(r.x + 30f * s, y, w - 60f * s, 32f * s), v, val, A(Ink), false); y += 38f * s; }
            Text(new Rect(r.x, r.yMax - 46f * s, w, 30f * s), "ENTER  ·  RUN IT AGAIN", tiny, A(Dim), false);
        }
    }
}
