using SurviveI95.Sim;
using SurviveI95.World;
using UnityEngine;

namespace SurviveI95.Game
{
    /// <summary>Truck jobs and the gas station on screen (10.5d): the job strip along the top, the load board, the lining-up
    /// guide at a door, the pay slip, and the pump and counter.</summary>
    public partial class Hud
    {
        static string Dollars(float d) => (d < 0f ? "-$" : "$") + Mathf.Abs(d).ToString("0");

        void DrawHaul()
        {
            var haul = car.Haul; var shop = car.Shop; float s = scale;
            if (haul != null && haul.On && haul.Run != null)
            {
                var run = haul.Run; Strip(run, s);
                switch (run.Now)
                {
                    case HaulRun.Stage.Board: DrawBoard(run, haul.PadRow, s); return;
                    case HaulRun.Stage.Driving:
                        if (haul.AtDrop) DrawDocking(haul, run, s);
                        else if (haul.Missed) Foot("PRESS R TO GO AROUND AND TRY THE EXIT AGAIN  (12 MINUTES)", Accent, s);
                        break;
                    case HaulRun.Stage.Unloading: Progress(run.Job.rig == "tank" && run.Job.tons > 0f ? "HOSE ON  ·  EMPTYING THE TANK" : "DOORS OPEN  ·  STAY PUT", run.Unloaded, s); break;
                    case HaulRun.Stage.Paid: DrawSlip(run, "PAID", "ENTER  ·  NEXT LOAD", CruiseGreen, s); return;
                    case HaulRun.Stage.Lost: DrawSlip(run, "LOAD LOST", "R  ·  START OVER FROM MIAMI", Accent, s); return;
                }
            }
            if (shop != null && shop.Here != null) DrawShop(shop, s);
        }

        // CLOCK · DUE · what's on, where it's going · how the load is · money.
        void Strip(HaulRun run, float s)
        {
            bool job = run.Job != null && run.Now != HaulRun.Stage.Board; float start = 6f * 60f; // the shift starts at 6 in the morning
            string clock = ClockOf(start + run.Clock), due = job ? "DUE " + ClockOf(start + run.Due) : "ON THE CLOCK", what = job ? $"{run.Job.cargo.ToUpper()}  ·  EXIT {ExitNumber(run.To)}, {run.To.Row.name}" : run.At.Row.name;
            string load = job && run.Job.rig == "van" ? $"LOAD {run.Condition * 100f:0}%" : "", money = "$" + car.Trip.Money.ToString("0");
            float W(string t) => t == "" ? 0f : small.CalcSize(new GUIContent(t)).x; float gap = 22f * s, pad = 16f * s, w = pad * 2f + W(clock) + W(due) + W(what) + W(money) + gap * 3f + (load == "" ? 0f : W(load) + gap), h = 36f * s;
            var r = new Rect((Screen.width - w) / 2f, 14f * s, w, h); Panel(r, ChipColor, 9f * s); float x = r.x + pad;
            void Put(string t, Color c) { if (t == "") return; Text(new Rect(x, r.y, W(t), h), t, small, c); x += W(t) + gap; }
            Put(clock, Ink); Put(due, job && run.Clock > run.Due ? Accent : Dim); Put(what, Ink); Put(load, run.Condition > .9f ? CruiseGreen : run.Condition > .6f ? LimitAmber : Accent); Put(money, CruiseGreen);
        }

        static string ClockOf(float m) { int t = Mathf.FloorToInt(m) % 1440, h = t / 60; return $"{(h % 12 == 0 ? 12 : h % 12)}:{t % 60:00} {(h < 12 ? "AM" : "PM")}"; }
        string ExitNumber(RouteSite site)
        {
            string best = ""; float off = 500f;
            if (car.Path.File.exits != null) foreach (var e in car.Path.File.exits) { float d = Mathf.Abs(e.s - site.Exit.divergeS); if (d < off && !string.IsNullOrEmpty(e.@ref)) { off = d; best = e.@ref; } }
            return best;
        }

        void Foot(string text, Color c, float s) => Text(new Rect(0, Screen.height - 104f * s, Screen.width, 36f * s), text, label, c);

        void DrawBoard(HaulRun run, int padRow, float s)
        {
            var jobs = run.Board(); float w = 860f * s, rowH = 98f * s, h = 128f * s + jobs.Count * rowH; var r = new Rect((Screen.width - w) / 2f, (Screen.height - h) / 2f, w, h);
            Panel(r, new Color(.05f, .06f, .07f, .9f), 14f * s);
            Text(new Rect(r.x, r.y + 18f * s, w, 30f * s), Spaced("LOAD BOARD"), small, Accent, false);
            var left = new GUIStyle(label) { alignment = TextAnchor.MiddleLeft }; var sub = new GUIStyle(tiny) { alignment = TextAnchor.MiddleLeft }; var right = new GUIStyle(label) { alignment = TextAnchor.MiddleRight }; var subR = new GUIStyle(tiny) { alignment = TextAnchor.MiddleRight };
            for (int i = 0; i < jobs.Count; i++)
            {
                var j = jobs[i]; var to = run.Find(j.to); float y = r.y + 62f * s + i * rowH;
                Panel(new Rect(r.x + 20f * s, y, w - 40f * s, rowH - 10f * s), new Color(1f, 1f, 1f, i == padRow ? .16f : .06f), 8f * s);
                Text(new Rect(r.x + 36f * s, y, 40f * s, rowH - 10f * s), (i + 1).ToString(), left, Accent, false);
                float x = r.x + 80f * s, tw = w - 320f * s;
                Text(new Rect(x, y + 8f * s, tw, 30f * s), j.cargo, left, Ink, false);
                Text(new Rect(x, y + 36f * s, tw, 20f * s), $"Exit {ExitNumber(to)}, {Nice(to.Row.name)}  ·  {run.MilesOf(j):0} miles  ·  {run.MinutesFor(j):0} min  ·  " + (j.tons > 0f ? $"{j.tons * 2204.6f / 1000f:0},000 lb" : "empty"), sub, Dim, false);
                Text(new Rect(x, y + 58f * s, tw + 180f * s, 20f * s), j.note, sub, j.rig == "tank" && j.tons > 0f ? LimitAmber : Dim, false);
                Text(new Rect(r.xMax - 240f * s, y + 8f * s, 204f * s, 30f * s), Dollars(run.PayOf(j)), right, CruiseGreen, false);
                Text(new Rect(r.xMax - 240f * s, y + 36f * s, 204f * s, 20f * s), to.IsStation || j.tons <= 0f ? "drop it off" : "up to +$90 for the door", subR, Dim, false);
            }
            Text(new Rect(r.x, r.yMax - 52f * s, w, 30f * s), "PRESS THE NUMBER TO TAKE THE LOAD", tiny, Dim, false);
        }

        static string Nice(string caps) { var c = caps.ToLower().ToCharArray(); for (int i = 0; i < c.Length; i++) if (i == 0 || c[i - 1] == ' ') c[i] = char.ToUpper(c[i]); return new string(c); }

        // Lining up: which door, a picture of the trailer against it from above, and the three things that have to be green.
        void DrawDocking(Haul haul, HaulRun run, float s)
        {
            var fit = haul.Fit; var choices = run.Choices(); float w = 460f * s, h = 330f * s; var r = new Rect(Screen.width - w - 34f * s, 96f * s, w, h); Panel(r, new Color(.05f, .06f, .07f, .82f), 12f * s);
            var left = new GUIStyle(tiny) { alignment = TextAnchor.MiddleLeft }; float x = r.x + 18f * s, y = r.y + 14f * s;
            for (int i = 0; i < choices.Count; i++)
            {
                var b = choices[i]; bool on = b == run.Bay; string how = b.Kind == BayKind.Alley ? "back in around the corner  +$90" : b.Kind == BayKind.Straight ? "back in straight  +$40" : b.Kind == BayKind.FuelDrop ? "stop over the fill caps" : "drive through, no backing";
                if (on) Panel(new Rect(x - 6f * s, y, w - 24f * s, 26f * s), new Color(Accent.r, Accent.g, Accent.b, .3f), 5f * s);
                Text(new Rect(x, y, w, 26f * s), (choices.Count > 1 ? (i + 1) + "  " : "") + b.Name + "  ·  " + how, left, on ? Ink : Dim, false); y += 28f * s;
            }
            bool door = run.Bay.Kind == BayKind.Straight || run.Bay.Kind == BayKind.Alley; y += 8f * s;
            var pic = new Rect(x, y, 160f * s, r.yMax - y - 16f * s); Panel(pic, new Color(1f, 1f, 1f, .05f), 6f * s);
            float k = 13f * s, cx = pic.x + pic.width / 2f; var keep = GUI.color;
            Color tint = haul.Ready ? CruiseGreen : Ink;
            float gx = pic.x + pic.width / 2f, top = pic.y + 16f * s, reach = pic.width / 2f - 6f * s;
            if (door)
            {
                // The dock at the top, its door, and the trailer's back coming at it. Truck's right is the picture's left: it's facing you.
                GUI.color = Dim; GUI.DrawTexture(new Rect(pic.x, pic.y, pic.width, top - pic.y), white); GUI.color = LimitAmber; GUI.DrawTexture(new Rect(gx - 1.35f * k, top - 5f * s, 2.7f * k, 5f * s), white); GUI.color = keep;
                var at = new Vector2(gx - Mathf.Clamp(fit.Side * k, -reach, reach), Mathf.Min(top + Mathf.Max(0f, fit.Gap) * k, pic.yMax - 12f * s)); Rotated(white, new Rect(at.x - 1.3f * k, at.y, 2.6f * k, Mathf.Min(16f * k, pic.yMax - at.y - 4f * s)), at, fit.Angle, new Color(tint.r, tint.g, tint.b, .85f));
            }
            else
            {
                float mid = pic.y + pic.height / 2f, kk = k * .6f; GUI.color = LimitAmber; GUI.DrawTexture(new Rect(gx - 1.8f * kk, mid - 10.5f * kk, 3.6f * kk, 1.5f), white); GUI.DrawTexture(new Rect(gx - 1.8f * kk, mid + 10f * kk, 3.6f * kk, 1.5f), white); GUI.color = keep;
                var at = new Vector2(gx + Mathf.Clamp(fit.Side * kk, -reach, reach), mid - Mathf.Clamp(fit.Gap * kk, -pic.height * .4f, pic.height * .4f)); Rotated(white, new Rect(at.x - 1.3f * kk, at.y - 9.5f * kk, 2.6f * kk, 19f * kk), at, fit.Angle, new Color(tint.r, tint.g, tint.b, .85f));
            }
            float tx = pic.xMax + 16f * s, ty = y + 2f * s; float ft = 3.281f;
            void Row(string name, string value, bool ok) { Text(new Rect(tx, ty, 110f * s, 26f * s), name, left, Dim, false); Text(new Rect(tx + 112f * s, ty, 180f * s, 26f * s), (ok ? "●  " : "○  ") + value, left, ok ? CruiseGreen : LimitAmber, false); ty += 30f * s; }
            if (door)
            {
                Row("TO THE DOCK", $"{Mathf.Max(0f, fit.Gap) * ft:0.0} ft", fit.Gap < .5f);
                Row("SIDEWAYS", Mathf.Abs(fit.Side) < .1f ? "centered" : $"{Mathf.Abs(fit.Side) * ft:0.0} ft to {(fit.Side > 0f ? "your right" : "your left")}", Mathf.Abs(fit.Side) < .35f);
                Row("SQUARE", Mathf.Abs(fit.Angle) < 1f ? "square" : $"{Mathf.Abs(fit.Angle):0}° off", Mathf.Abs(fit.Angle) < 3f);
            }
            else
            {
                Row("ON THE MARKS", Mathf.Abs(fit.Gap) < 2f ? "right there" : $"{Mathf.Abs(fit.Gap) * ft:0} ft {(fit.Gap < 0f ? "to go" : "too far")}", Mathf.Abs(fit.Gap) < 2f);
                Row("SIDEWAYS", Mathf.Abs(fit.Side) < .3f ? "centered" : $"{Mathf.Abs(fit.Side) * ft:0} ft to {(fit.Side > 0f ? "your right" : "your left")}", Mathf.Abs(fit.Side) < .9f);
                Row("STRAIGHT", Mathf.Abs(fit.Angle) < 2f ? "straight" : $"{Mathf.Abs(fit.Angle):0}° off", Mathf.Abs(fit.Angle) < 6f);
            }
            Text(new Rect(tx, ty + 4f * s, 260f * s, 22f * s), haul.Above ? "B  back in the cab" : "B  look from above", left, Dim, false);
            if (haul.Ready) Foot(run.Bay.Kind == BayKind.FuelDrop ? "ENTER  ·  HOOK UP THE HOSE" : "ENTER  ·  OPEN THE DOORS", CruiseGreen, s);
            else if (car.Sim.TrailerPinned) Foot("THE TRAILER IS FOLDED ALL THE WAY  ·  PULL FORWARD", Accent, s);
            else if (door && car.Sim.Speed < -.2f) Foot("STEER LEFT TO SWING THE TRAILER RIGHT", Dim, s);
        }

        void Progress(string what, float share, float s)
        {
            float w = 420f * s; var r = new Rect((Screen.width - w) / 2f, Screen.height - 150f * s, w, 62f * s); Panel(r, ChipColor, 9f * s);
            Text(new Rect(r.x, r.y + 6f * s, w, 26f * s), what, small, Ink); var keep = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, .15f); GUI.DrawTexture(new Rect(r.x + 20f * s, r.y + 40f * s, w - 40f * s, 8f * s), white); GUI.color = CruiseGreen; GUI.DrawTexture(new Rect(r.x + 20f * s, r.y + 40f * s, (w - 40f * s) * Mathf.Clamp01(share), 8f * s), white); GUI.color = keep;
        }

        void DrawSlip(HaulRun run, string title, string foot, Color tint, float s)
        {
            float w = 640f * s, h = (190f + run.Slip.Count * 34f) * s; var r = new Rect((Screen.width - w) / 2f, (Screen.height - h) / 2f, w, h); Panel(r, new Color(.05f, .06f, .07f, .9f), 14f * s);
            Text(new Rect(r.x, r.y + 18f * s, w, 26f * s), Spaced(title), small, tint, false);
            Text(new Rect(r.x, r.y + 44f * s, w, 60f * s), Dollars(run.Total), new GUIStyle(big) { fontSize = Mathf.RoundToInt(48 * s) }, Ink, false);
            var key = new GUIStyle(tiny) { alignment = TextAnchor.MiddleLeft }; var val = new GUIStyle(tiny) { alignment = TextAnchor.MiddleRight, font = car.hudFontBold }; float y = r.y + 116f * s;
            foreach (var l in run.Slip) { Text(new Rect(r.x + 36f * s, y, w - 72f * s, 32f * s), l.What, key, Dim, false); Text(new Rect(r.x + 36f * s, y, w - 72f * s, 32f * s), Dollars(l.Dollars), val, l.Dollars < 0f ? Accent : Ink, false); y += 34f * s; }
            Text(new Rect(r.x, r.yMax - 46f * s, w, 30f * s), foot, tiny, Dim, false);
        }

        void DrawShop(GasStop shop, float s)
        {
            if (shop.Buying != null) { Progress("INSIDE, PAYING FOR: " + shop.Buying.ToUpper(), 1f - shop.BuyLeft / 5f, s); return; }
            var shelf = GasStation.Shelf; float w = 420f * s, h = (76f + shelf.Length * 46f + 84f) * s; var r = new Rect(34f * s, 96f * s, w, h); Panel(r, new Color(.05f, .06f, .07f, .86f), 12f * s);
            var left = new GUIStyle(tiny) { alignment = TextAnchor.MiddleLeft }; var name = new GUIStyle(small) { alignment = TextAnchor.MiddleLeft }; var right = new GUIStyle(small) { alignment = TextAnchor.MiddleRight };
            float x = r.x + 20f * s, iw = w - 40f * s, y = r.y + 14f * s; Text(new Rect(r.x, y, w, 24f * s), Spaced(shop.Here.Row.name), small, Accent, false); y += 34f * s;
            bool company = car.Trip.CompanyFuel;
            if (shop.Pump != null)
            {
                bool full = car.Trip.FuelFraction > .998f;
                Text(new Rect(x, y, iw, 26f * s), full ? "FULL" : shop.Pumping ? "FILLING UP" : "HOLD F TO FILL UP", name, full ? CruiseGreen : Ink, false);
                Text(new Rect(x, y, iw, 26f * s), company ? $"{shop.Gallons:0.0} gal  ·  company card" : $"{shop.Gallons:0.0} gal   ${shop.Dollars:0.00}", right, CruiseGreen, false);
                Text(new Rect(x, y + 26f * s, iw, 20f * s), $"${shop.Price:0.000} a gallon" + (shop.Station.Stock < GasStation.Capacity * .4f ? "  ·  their tanks are low" : ""), left, Dim, false);
            }
            else Text(new Rect(x, y, iw, 26f * s), car.Sim.Rig != null ? "TRUCK DIESEL IS THE ISLAND BY THE ROAD" : "PULL UP BESIDE A PUMP FOR GAS", left, Dim, false);
            y += 60f * s;
            for (int i = 0; i < shelf.Length; i++, y += 46f * s)
            {
                bool can = car.Trip.Money >= shelf[i].Price; Text(new Rect(x, y, iw, 24f * s), (i + 1) + "   " + shelf[i].Name, name, can ? Ink : Dim, false);
                Text(new Rect(x, y, iw, 24f * s), "$" + shelf[i].Price.ToString("0.00"), right, can ? Ink : Dim, false); Text(new Rect(x + 28f * s, y + 21f * s, iw, 20f * s), shelf[i].Does, left, Dim, false);
            }
            Text(new Rect(x, y + 6f * s, iw, 24f * s), "Money  $" + car.Trip.Money.ToString("0.00"), left, CruiseGreen, false);
        }
    }
}
