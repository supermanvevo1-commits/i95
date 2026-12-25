using SurviveI95.Sim;
using UnityEngine;

namespace SurviveI95.Game
{
    /// <summary>A chase on screen (8.7): how many are after you and how close, whether the helicopter has you, what the police radio
    /// says, and the banner while you look through the helicopter's camera.</summary>
    public partial class Hud
    {
        ChaseView chaseView;

        void DrawChase(TrafficSim sim)
        {
            var p = sim.Chase; if (p == null) return;
            if (chaseView == null) chaseView = car.GetComponent<ChaseView>();
            float s = scale, W = Screen.width, H = Screen.height; bool watching = chaseView != null && chaseView.Watching;
            int cars = 0; float near = 9999f;
            foreach (var u in sim.Police) if (u.AfterPlayer && u.State == PoliceState.Chase && u.Role != PursuitRole.Strip && u.Role != PursuitRole.Block) { cars++; near = Mathf.Min(near, Mathf.Abs(u.Car.S - car.Sim.S)); }
            bool left = Mathf.Repeat(Time.time * 1.7f, 1f) < .5f, dark = p.Dropped || cars == 0;
            if (!dark && near < 120f && !watching)
            {
                var keep = GUI.color; float pulse = (.1f + .1f * Mathf.Abs(Mathf.Sin(Time.time * 21f))) * Mathf.Clamp01(1.3f - near / 120f);
                var c = left ? PoliceRed : PoliceBlue; GUI.color = new Color(c.r, c.g, c.b, pulse);
                GUI.DrawTexture(new Rect(left ? -W * .2f : W * .8f, 0f, W * .4f, H), soft); GUI.color = keep;
            }
            string who = cars == 0 ? "NO TROOPERS IN SIGHT" : p.Dropped ? "THEY'VE DROPPED BACK" : cars == 1 ? "1 TROOPER" : cars + " TROOPERS";
            if (cars > 0 && !p.Dropped) who += near < 400f ? $"  ·  {near * 3.28f:0} FT" : "  ·  FAR BACK";
            bool air = sim.Heli != null && sim.Heli.Here && !sim.Heli.Leaving;
            string sky = air ? sim.Heli.Covered ? "HELICOPTER IS LOSING YOU" : "HELICOPTER HAS YOU  ·  HOLD K FOR ITS VIEW" : "";
            string say = car.Sim.Leaking ? car.Sim.Flat > .95f ? "ON THE RIMS" : $"TIRES GOING FLAT  ·  {100f - car.Sim.Flat * 100f:0}%" : "";
            float w = Mathf.Max(label.CalcSize(new GUIContent(who)).x, small.CalcSize(new GUIContent(sky)).x, small.CalcSize(new GUIContent(say)).x) + 60f * s, h = (46f + (sky != "" ? 34f : 0f) + (say != "" ? 28f : 0f)) * s;
            var r = new Rect((W - w) / 2f, H * .235f, w, h); Panel(r, ChipColor, 10f * s);
            Fill(new Rect(r.x + 10f * s, r.y + 9f * s, 5f * s, r.height - 18f * s), dark ? Dim : left ? PoliceRed : PoliceBlue);
            float y = r.y; Text(new Rect(r.x, y, w, 46f * s), who, label, Ink); y += 42f * s;
            if (sky != "")
            {
                Text(new Rect(r.x, y, w, 24f * s), sky, small, sim.Heli.Covered ? CruiseGreen : LimitAmber); y += 25f * s;
                // How well it sees you.
                Fill(new Rect(r.x + 30f * s, y, w - 60f * s, 3f * s), new Color(1f, 1f, 1f, .15f)); Fill(new Rect(r.x + 30f * s, y, (w - 60f * s) * sim.Heli.Sight, 3f * s), sim.Heli.Covered ? CruiseGreen : LimitAmber); y += 7f * s;
            }
            if (say != "") Text(new Rect(r.x, y, w, 24f * s), say, small, PoliceRed);
            float age = sim.Clock - p.RadioAt;
            if (p.Radio != "" && age < 6f) Text(new Rect(0f, r.yMax + 8f * s, W, 28f * s), "RADIO  " + p.Radio, small, new Color(Ink.r, Ink.g, Ink.b, Mathf.Clamp01(6f - age)));
            if (watching)
            {
                Fill(new Rect(0f, 0f, W, 54f * s), new Color(0f, 0f, 0f, .75f)); Fill(new Rect(0f, H - 54f * s, W, 54f * s), new Color(0f, 0f, 0f, .75f));
                var st = new GUIStyle(small) { alignment = TextAnchor.MiddleLeft };
                Text(new Rect(30f * s, 0f, W, 54f * s), "POLICE AIR UNIT  ·  LIVE", st, Mathf.Repeat(Time.time, 1f) < .6f ? PoliceRed : Ink, false);
                Text(new Rect(30f * s, H - 54f * s, W, 54f * s), $"{Mathf.Abs(car.Sim.Speed) * DriveSim.MetersPerSecondToMph:0} MPH  ·  {(int)p.Seconds / 60}:{(int)p.Seconds % 60:00}", st, Ink, false);
                float cx = W / 2f, cy = H / 2f, a = 26f * s; var line = new Color(1f, 1f, 1f, .5f);
                Fill(new Rect(cx - a * 2f, cy - 1f, a, 2f), line); Fill(new Rect(cx + a, cy - 1f, a, 2f), line); Fill(new Rect(cx - 1f, cy - a * 2f, 2f, a), line); Fill(new Rect(cx - 1f, cy + a, 2f, a), line);
            }
        }
    }
}
