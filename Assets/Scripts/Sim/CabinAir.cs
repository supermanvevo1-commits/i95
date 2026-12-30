using System;

namespace SurviveI95.Sim
{
    /// <summary>
    /// How hot it is inside the car (2026-12-28). A closed car in the Florida sun settles some 25 degrees over the air outside, less when
    /// moving; the air conditioning pulls it down in a minute or two, faster and further the higher the fan. Past 86 the driver suffers:
    /// slippery hands and a slow foot, never much. Degrees Fahrenheit. Plain C#, tested by Bench.
    /// </summary>
    public class CabinAir
    {
        public const int Most = 3;
        /// <summary>The fan: 0 off, up to 3.</summary>
        public int Fan;
        public float Temp { get; private set; } = 78f;
        /// <summary>How much the heat gets to the driver: 0 up to 86 degrees, 1 at 104.</summary>
        public float Heat => Math.Max(0f, Math.Min(1f, (Temp - 86f) / 18f));
        /// <summary>Gallons an hour the compressor costs, about what a real one does.</summary>
        public float Gph => Fan == 0 ? 0f : .12f + .08f * Fan;

        /// <summary>South Florida: about 88 in mid-afternoon, 74 before dawn, cooler in the rain.</summary>
        public static float Outside(float minutes, float rain) => 81f + 7f * (float)Math.Cos((minutes - 900f) / 1440f * 2.0 * Math.PI) - 7f * rain;

        static readonly float[] Share = { 0f, .55f, .74f, .9f }, Pace = { 260f, 85f, 60f, 42f };
        /// <summary>Where it would settle. Sun is 0 at night or under a storm, 1 in full daylight; speed in m/s.</summary>
        public static float Settles(int fan, float outside, float sun, float speed) { float shut = outside + 25f * sun * (1f - .35f * Math.Min(1f, Math.Abs(speed) / 25f)); return fan == 0 ? shut : Math.Max(67f, shut + (60f - shut) * Share[fan]); }

        /// <summary>You get into a car that has stood outside for a while.</summary>
        public void Park(float outside, float sun) => Temp = outside + 9f * sun;
        public void Step(float dt, float outside, float sun, float speed) { Temp += (Settles(Fan, outside, sun, speed) - Temp) * (1f - (float)Math.Exp(-dt / Pace[Fan])); }

        public static string Bench()
        {
            int bad = 0; var said = new System.Text.StringBuilder(); void Check(bool ok, string what) { if (!ok) { bad++; said.Append("\n  WRONG: ").Append(what); } }
            float day = Outside(940f, 0f), night = Outside(180f, 0f); Check(day > 86f && day < 90f, "afternoon " + day); Check(night > 72f && night < 76f, "night " + night); Check(Outside(940f, 1f) < day, "rain cools");
            float Run(int fan, float o, float sun, float seconds, out float heat) { var a = new CabinAir { Fan = fan }; a.Park(o, sun); for (float t = 0f; t < seconds; t += .1f) a.Step(.1f, o, sun, 27f); heat = a.Heat; return a.Temp; }
            float off = Run(0, day, 1f, 900f, out float hot), one = Run(1, day, 1f, 300f, out float h1), two = Run(2, day, 1f, 300f, out _), three = Run(3, day, 1f, 300f, out _), dark = Run(0, night, 0f, 900f, out float hn);
            Check(off > 98f && hot > .6f, "off in the sun " + off); Check(h1 <= 0f, "one is enough to drive in " + one); Check(off > one && one > two && two >= three, "each step is cooler"); Check(three >= 66f, "never an icebox"); Check(hn <= 0f, "no heat at night " + dark);
            Check(Run(3, day, 1f, 60f, out _) < 86f, "three cools it within a minute");
            var fast = new CabinAir { Fan = 2 }; fast.Park(day, 1f); fast.Step(1000f, day, 1f, 0f); Check(!float.IsNaN(fast.Temp) && fast.Temp > 60f && fast.Temp < 100f, "a long frame");
            return FormattableString.Invariant($"cabin air: {bad} wrong. 3:40 PM {day:0} out; after a while inside: off {off:0}, one {one:0}, two {two:0}, three {three:0}; at 3 AM off {dark:0}") + said;
        }
    }
}
