using UnityEngine;

namespace SurviveI95.Sim
{
    /// <summary>
    /// Rush hour (6.5): how much traffic there is follows the clock, by direction. Miami's morning rush pours south into
    /// downtown and the evening one north out to Broward, so northbound is heaviest from about 4 to 6:30 PM and southbound
    /// from about 6:30 to 9 AM; each direction gets a smaller reverse-peak bump. At the peak, demand on I-95 here meets the
    /// road's capacity (about 2,000 cars an hour a lane), and it jams: the traffic beyond the window ahead crawls in
    /// stop-and-go waves (a few minutes apart, as real freeway waves are), and the waves run back through the cars around the
    /// player. Cars come into the window at the speed of the traffic they join.
    /// </summary>
    public partial class TrafficSim
    {
        /// <summary>The time of day, minutes after midnight. Set by the game from the clock.</summary>
        public float DayMinutes = 15f * 60f + 40f;
        /// <summary>The window's car count at an ordinary midday hour; 0 leaves Target as set (tests).</summary>
        public int BaseTarget;
        /// <summary>For tests: a traffic level to use in place of the clock's (0 means use the clock).</summary>
        public float LevelOverride;
        /// <summary>How jammed it is: 0 flowing, 1 the full peak.</summary>
        public float Jam { get; private set; }
        public float Level { get; private set; } = 1f;

        // Traffic through the day, as a multiple of midday, every half hour from midnight. Shaped like an urban freeway's
        // weekday counts: a deep night trough, the peaks of the commute, a busy afternoon.
        static readonly float[] North =
        {
            .3f, .25f, .2f, .17f, .15f, .13f, .12f, .14f, .2f, .3f, .45f, .65f,          // 0:00-5:30
            .9f, 1.15f, 1.4f, 1.5f, 1.5f, 1.4f, 1.2f, 1.05f, 1f, 1f, 1f, 1f,              // 6:00-11:30
            1.05f, 1.05f, 1.05f, 1.1f, 1.15f, 1.3f, 1.5f, 2.1f, 3.5f, 6f, 6.5f, 6.5f,     // 12:00-17:30
            6.5f, 5.5f, 3.5f, 1.8f, 1.4f, 1.1f, .9f, .8f, .65f, .55f, .45f, .35f          // 18:00-23:30
        };
        static readonly float[] South =
        {
            .3f, .25f, .2f, .17f, .15f, .13f, .12f, .15f, .25f, .45f, .8f, 1.6f,
            3.5f, 6f, 6.5f, 6.5f, 6.5f, 5.5f, 3f, 1.6f, 1.1f, 1f, 1f, 1f,
            1.05f, 1.05f, 1.05f, 1.1f, 1.15f, 1.25f, 1.3f, 1.4f, 1.5f, 1.6f, 1.6f, 1.6f,
            1.5f, 1.4f, 1.2f, 1.1f, 1f, .9f, .8f, .7f, .6f, .5f, .45f, .35f
        };

        static float LevelAt(float[] table, float minutes)
        {
            float h = Mathf.Repeat(minutes, 1440f) / 30f;
            int i = Mathf.FloorToInt(h);
            return Mathf.Lerp(table[i % 48], table[(i + 1) % 48], h - i);
        }

        /// <summary>How jammed a level is: past about three times midday the road is at capacity; six is the full peak.</summary>
        static float JamFor(float level) => Mathf.InverseLerp(3f, 6f, level);
        public float SouthJam { get; private set; }

        void StepRush()
        {
            if (BaseTarget <= 0) { Level = 1f; Jam = LevelOverride > 0f ? JamFor(LevelOverride) : 0f; return; }
            Level = LevelOverride > 0f ? LevelOverride : LevelAt(North, DayMinutes);
            float south = LevelOverride > 0f ? LevelOverride : LevelAt(South, DayMinutes);
            Jam = JamFor(Level); SouthJam = JamFor(south);
            Target = Mathf.RoundToInt(BaseTarget * Level);
            OncomingTarget = Mathf.RoundToInt(BaseTarget * .85f * south);
        }

        /// <summary>
        /// The traffic past the edge of the window ahead, in a jam: crawling, in waves that come every couple of minutes
        /// (real freeway stop-and-go waves run back at 10-12 mph, 2-6 minutes apart). Each lane a little out of step.
        /// Returns the gap to it and its speed, or infinity when the road ahead flows.
        /// </summary>
        float JamAhead(TrafficCar c, out float speed)
        {
            speed = 0f;
            if (Jam <= 0f || float.IsNaN(lastAnchor)) return float.PositiveInfinity;
            float edge = lastAnchor + Ahead + 25f, d = edge - c.S - c.Length / 2f;
            if (d > 260f) return float.PositiveInfinity;
            speed = JamSpeed(Jam, c.Lane);
            return Mathf.Max(0f, d);
        }

        float JamSpeed(float jam, int lane)
        {
            float free = MphToMs(65f), slow = MphToMs(12f);
            float base_ = Mathf.Lerp(free, slow, jam);
            // A full stop at the bottom of each wave at the worst of it.
            float wave = Mathf.Sin((clock / 150f + lane * .13f) * Mathf.PI * 2f) + .35f * Mathf.Sin((clock / 47f + lane * .29f) * Mathf.PI * 2f);
            return Mathf.Max(0f, base_ + wave * base_ * 1.1f * jam);
        }

        /// <summary>A new car comes in at the speed of the traffic it joins: no faster than the car ahead in its lane (or the
        /// jam beyond the window), and slow enough to keep its following distance. False if the car behind couldn't stop.</summary>
        bool MatchSpeed(TrafficCar c)
        {
            float v = c.Desired;
            TrafficCar ahead = null, behind = null;
            foreach (var o in Cars)
            {
                if (o == c || o.Lane != c.Lane) continue;
                if (o.S > c.S && (ahead == null || o.S < ahead.S)) ahead = o;
                if (o.S < c.S && (behind == null || o.S > behind.S)) behind = o;
            }
            if (ahead != null && ahead.S - c.S < 250f)
            {
                float gap = ahead.S - c.S - (ahead.Length + c.Length) / 2f;
                v = Mathf.Min(v, ahead.Speed + 1.5f, Mathf.Max(0f, (gap - 3f) / 1.3f));
            }
            else if (Jam > 0f && lastAnchor + Ahead - c.S < 300f) v = Mathf.Min(v, JamSpeed(Jam, c.Lane));
            c.Speed = v;
            if (behind != null && behind.S > c.S - 200f)
            {
                float gap = c.S - behind.S - (behind.Length + c.Length) / 2f, closing = behind.Speed - v;
                if (gap < 6f + behind.Speed * .8f + (closing > 0f ? closing * closing / 6f : 0f)) return false;
            }
            return true;
        }

        /// <summary>After filling the window at once: everyone at a speed that fits the car ahead, front to back.</summary>
        void SettleSpeeds()
        {
            for (int i = Cars.Count - 1; i >= 0; i--)
            {
                var c = Cars[i];
                TrafficCar ahead = null;
                for (int j = i + 1; j < Cars.Count; j++) if (Cars[j].Lane == c.Lane) { ahead = Cars[j]; break; }
                float v = c.Desired;
                if (ahead != null && ahead.S - c.S < 250f) v = Mathf.Min(v, ahead.Speed + 1f, Mathf.Max(0f, (ahead.S - c.S - (ahead.Length + c.Length) / 2f - 3f) / 1.4f));
                else if (Jam > 0f && lastAnchor + Ahead - c.S < 300f) v = Mathf.Min(v, JamSpeed(Jam, c.Lane));
                c.Speed = v;
            }
        }

        /// <summary>
        /// Stopped in a queue, a driver takes a moment to see the car ahead move off: about a second for an alert one, two or
        /// more for one who isn't, far longer with a phone in hand (the classic queue at a green light). That lost second is what
        /// lets a stop-and-go wave grow as it runs back through a jam.
        /// </summary>
        float SlowStart(TrafficCar c, float a, float dt)
        {
            if (c.Speed > 1.5f) { c.StartWait = -1f; return a; }
            if (a <= .2f) { c.StartWait = -1f; return a; } // still nothing to go for
            if (c.StartWait < 0f) c.StartWait = Mathf.Lerp(2f, .8f, c.Traits.Attention) + (c.EyesDown ? 2f : c.OnPhone ? .8f : 0f) + CR(-.2f, .3f);
            c.StartWait -= dt;
            return c.StartWait > 0f ? Mathf.Min(a, 0f) : a;
        }

        /// <summary>How close a new car may appear to another: far apart on an open road, nose to tail in a jam.</summary>
        float SpawnClearance => Mathf.Lerp(45f, 8f, Jam);

        /// <summary>For tests: the clock, the level, the jam and what traffic is doing.</summary>
        public string RushSpread(float anchor)
        {
            int n = 0, stopped = 0; float sp = 0f, lo = 999f, hi = 0f;
            foreach (var c in Cars) { if (Mathf.Abs(c.S - anchor) > 600f) continue; n++; sp += c.Speed; if (c.Speed < 2f) stopped++; lo = Mathf.Min(lo, c.Speed); hi = Mathf.Max(hi, c.Speed); }
            int h = Mathf.FloorToInt(DayMinutes / 60f) % 24, m = Mathf.FloorToInt(DayMinutes % 60f);
            return System.FormattableString.Invariant($"clock={h}:{m:00} level={Level:F2} jam={Jam:F2} target={Target} cars={Cars.Count} southTarget={OncomingTarget} south={Oncoming.Count} near: {n} cars avg {sp / Mathf.Max(1, n) * 2.237f:F0} mph (range {lo * 2.237f:F0}-{hi * 2.237f:F0}), stopped {stopped}");
        }
    }
}
