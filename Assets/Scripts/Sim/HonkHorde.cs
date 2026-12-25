using System;
using System.Collections.Generic;

namespace SurviveI95.Sim
{
    /// <summary>
    /// The other game on the phone (M7e, the creator's idea): the kind you only ever see in ads. Your crowd of cars runs up a
    /// road and takes one of two gates, again and again; a gate you honk at gets better while you're lined up with it; at the
    /// end a truck with a number on it, and either yours is bigger or it isn't. Coins buy a bigger start, and there are ads,
    /// for things nobody should buy. Everything comes from Step and Press, so the tests can play it.
    /// </summary>
    public class HonkHorde
    {
        public enum Kind { Nothing, Add, Times, Half, Rivals, Cones, Coins }
        public enum Stage { Run, Fight, Won, Lost, Ad }
        /// <summary>One side of a row.</summary>
        public class Thing { public Kind Is; public int N, From; public bool Good => Is == Kind.Times || Is == Kind.Coins || Is == Kind.Add && N >= 0; }
        public class Row { public float At; public Thing Left, Right; public bool Done; public int Took; }
        /// <summary>What an ad says: the name, the promise, the small print.</summary>
        public static readonly string[][] Ads =
        {
            new[] { "GATOR GARY'S", "Hold a gator! Keep the photo!", "Gary keeps the finger count" }, new[] { "HURT? HONK!", "Attorney Rex Bumpers. He's in your car right now", "He is not in your car" }, new[] { "FIREWORKS OUTLET", "Buy 1 get 11 free", "Open during hurricanes" },
            new[] { "MATTRESS CANYON", "Closing sale! Year 19!", "We are never closing" }, new[] { "BUBBA'S SWAMP TOURS", "See it all in 9 minutes", "Life vests are a suggestion" }, new[] { "BIG ORANGE", "It's an orange. It's big. Exit 0", "No refunds on the orange" },
            new[] { "DR. TAN", "Tan now, ask questions later", "Not that kind of doctor" }, new[] { "CONDO TIME", "Own 1/52 of a balcony", "The balcony faces I-95" }, new[] { "HONK HORDE", "You're playing it. Play it more", "98% of people can't stop" }
        };

        // ---- kept between games
        public int Level { get; private set; }
        /// <summary>Cars bought for the start, and the coins to buy more.</summary>
        public int Extra { get; private set; } public int Coins { get; private set; }
        public int Price => 20 + Extra * 15;

        // ---- this run
        public Stage Now { get; private set; }
        public int Count { get; private set; }
        /// <summary>The number on the truck, now and at first.</summary>
        public int Boss { get; private set; } public int BossWas { get; private set; }
        /// <summary>How far up the road, where the truck stands, and where you are across it: -1 the left edge, 1 the right.</summary>
        public float S { get; private set; } public float End { get; private set; } public float X { get; private set; } public int Side { get; private set; }
        public readonly List<Row> Rows = new List<Row>();
        public int Earned { get; private set; } public bool Doubled { get; private set; }
        /// <summary>The ad that is on, and seconds until it may be closed.</summary>
        public string[] Ad => Ads[ad]; public float AdLeft { get; private set; }
        /// <summary>For the pictures: seconds in this stage, and the last change in the crowd and how long ago it was.</summary>
        public float For { get; private set; } public int Last { get; private set; } public float LastFor { get; private set; } = 9f;
        public bool JustGrew { get; private set; } public bool JustHit { get; private set; } public bool JustWon { get; private set; }
        /// <summary>Level, coins or cars are different now: keep them.</summary>
        public bool JustChanged { get; private set; }
        public bool Playing => Now == Stage.Run || Now == Stage.Fight;
        /// <summary>A game has ended and nothing is running.</summary>
        public bool Between => Now == Stage.Won || Now == Stage.Lost;

        public const float Gap = 13f, Ahead = 12f; public float Speed => Math.Min(9.5f, 6.4f + Level * .18f);
        readonly Random rng; int ad, games, gift, prize; float honk, drain; bool sticks; Stage after;

        public HonkHorde(int seed, int level, int extra, int coins) { rng = new Random(seed); Level = Math.Max(1, level); Extra = extra; Coins = coins; ad = rng.Next(Ads.Length); Begin(); }

        // ---------------------------------------------------------------- a level

        void Begin()
        {
            Now = Stage.Run; For = 0f; S = 0f; X = 0f; Side = 0; Rows.Clear(); Earned = 0; Doubled = false; honk = 0f; LastFor = 9f; Count = 3 + Extra + gift; gift = 0;
            int rows = 7 + Math.Min(4, Level / 3), n = 3 + Level * 5 / 4, best = n; for (int i = 0; i < rows; i++) { var r = Make(i, best); r.At = 15f + i * Gap; Rows.Add(r); best = Math.Max(1, Math.Max(After(best, r.Left), After(best, r.Right)) + Honks(best, r)); }
            // The truck is a share of what the best driver would bring: a bit over half at first, nearly all of it later. Then it takes cars you've bought.
            End = 15f + rows * Gap + 3f; Boss = BossWas = Math.Max(4, (int)(best * Math.Min(1.08f, .66f + Level * .045f)));
        }

        /// <summary>What a crowd of n is after this.</summary>
        public static int After(int n, Thing t)
        {
            switch (t.Is) { case Kind.Add: return Math.Max(0, n + t.N); case Kind.Times: return Math.Min(999, n * t.N); case Kind.Half: return n / 2; case Kind.Rivals: return Math.Max(0, n - t.N); case Kind.Cones: return n - Math.Max(1, n / 4); default: return n; }
        }

        // What honking at the better gate adds, for someone who lines up early.
        static int Honks(int n, Row r) { var t = After(n, r.Left) >= After(n, r.Right) ? r.Left : r.Right; return t.Is == Kind.Add ? 3 + Math.Abs(t.N) / 5 : 0; }

        Row Make(int i, int best)
        {
            int k = i == 0 ? 0 : rng.Next(100), some = Math.Max(3, best / 2); Thing a, b;
            if (k < 34) { int by = rng.Next(5) == 0 ? 3 : 2; a = T(Kind.Times, by); b = T(Kind.Add, Math.Max(3, (int)(best * (by - 1) * (.55f + .9f * Roll())))); } // which is more depends on how many you are
            else if (k < 52) { a = T(Kind.Add, Round(some * (.6f + Roll()))); b = T(Kind.Add, -Math.Max(2, best / 5)); }
            else if (k < 66) { a = T(Kind.Rivals, Math.Max(1, best / 6)); b = T(Kind.Rivals, Math.Max(2, best / 3)); }
            else if (k < 78) { a = T(Kind.Coins, 5 + rng.Next(6)); b = T(Kind.Add, Round(some * .7f)); }
            else if (k < 89) { a = T(Kind.Add, -Math.Max(2, best / 8)); b = T(Kind.Half, 2); } // honk hard enough and the red one turns blue
            else { a = T(Kind.Nothing, 0); b = T(rng.Next(2) == 0 ? Kind.Cones : Kind.Rivals, Math.Max(2, best / 4)); }
            return rng.Next(2) == 0 ? new Row { Left = a, Right = b } : new Row { Left = b, Right = a };
        }
        static Thing T(Kind k, int n) => new Thing { Is = k, N = n, From = n };
        static int Round(float n) => n < 10f ? Math.Max(2, (int)n) : (int)(n / 5f) * 5;
        float Roll() => (float)rng.NextDouble();

        // ---------------------------------------------------------------- each step

        public void Step(float dt)
        {
            JustGrew = JustHit = JustWon = JustChanged = false; For += dt; LastFor += dt;
            if (Now == Stage.Ad) { AdLeft = Math.Max(0f, AdLeft - dt); if (AdLeft < 1f && sticks) { sticks = false; AdLeft = 2.9f; } return; } // that last second is a long one
            if (Now == Stage.Fight) { Fight(dt); return; } if (Now != Stage.Run) return;
            float to = Side * .5f; X += Math.Sign(to - X) * Math.Min(Math.Abs(to - X), dt * 3.4f); S += Speed * dt;
            Row next = null; foreach (var r in Rows) if (!r.Done) { next = r; break; }
            if (next != null && S >= next.At) { Take(next); return; }
            if (next != null && next.At - S < Ahead && Math.Abs(X) > .3f) { var t = X < 0f ? next.Left : next.Right; if (t.Is == Kind.Add && (honk += dt) > .17f) { honk = 0f; if (t.N - t.From < 4 + Math.Abs(t.From) / 3) t.N += Math.Max(1, Math.Abs(t.From) / 14); } }
            if (next == null && S >= End) { Now = Stage.Fight; For = drain = 0f; }
        }

        void Take(Row r)
        {
            r.Done = true; r.Took = X < 0f ? -1 : 1; var t = X < 0f ? r.Left : r.Right; int was = Count; Count = After(Count, t); if (t.Is == Kind.Coins) { Earned += t.N; JustGrew = true; }
            if (Count != was) { Last = Count - was; LastFor = 0f; JustGrew |= Count > was; JustHit = Count < was; } if (Count > 0) return; Count = 0; Lose();
        }

        // Both numbers run down together until one of them is gone.
        void Fight(float dt)
        {
            if (For < .35f) return; drain += dt * Math.Max(8f, Math.Max(BossWas, Count + (BossWas - Boss)) / 1.5f); int n = Math.Min((int)drain, Math.Min(Count, Boss)); if (n < 1) return; drain -= n; Count -= n; Boss -= n;
            if (Boss <= 0 && Count > 0) { games++; prize = 8 + Level * 2 + Math.Min(40, Count / 3); Earned += prize; Coins += Earned; Level++; JustWon = JustChanged = true; Now = Stage.Won; For = 0f; }
            else if (Count <= 0) Lose();
        }
        void Lose() { games++; Coins += Earned; JustChanged = JustHit = true; Now = Stage.Lost; For = 0f; }

        // ---------------------------------------------------------------- the buttons

        readonly List<string> buttons = new List<string>(); string why = "";
        /// <summary>What 1, 2 and 3 say.</summary>
        public List<string> Buttons
        {
            get
            {
                buttons.Clear(); if (Playing) { buttons.Add("Left"); buttons.Add("Right"); return buttons; } if (Now == Stage.Ad) { if (AdLeft <= 0f) buttons.Add("Close the ad"); return buttons; }
                buttons.Add(Now == Stage.Won ? "Level " + Level : "Try again"); buttons.Add(Now == Stage.Won ? Doubled ? "" : "Watch an ad: coins x2" : "Watch an ad: start with +5"); if (buttons[1] == "") buttons.RemoveAt(1); if (Coins >= Price) buttons.Add($"One more car: {Price} coins"); return buttons;
            }
        }

        public void Press(int n)
        {
            var b = Buttons; if (n < 1 || n > b.Count) return; JustChanged = false; if (Playing) { Side = n == 1 ? -1 : 1; return; }
            if (Now == Stage.Ad) { Closed(); return; } string it = b[n - 1];
            if (it.StartsWith("One more")) { Coins -= Price; Extra++; JustChanged = true; } else if (it.StartsWith("Watch")) Show(Now == Stage.Won ? "double" : "gift", Now);
            else if (games % 3 == 0 && why != "seen") Show("", Stage.Run); // every third game there's one whether you want it or not
            else { why = ""; Begin(); }
        }

        void Show(string what, Stage back) { why = what; after = back; ad = (ad + 1 + rng.Next(Ads.Length - 1)) % Ads.Length; AdLeft = 5f; sticks = rng.Next(4) == 0; Now = Stage.Ad; For = 0f; }
        void Closed()
        {
            if (why == "double") { Coins += Earned; Earned *= 2; Doubled = JustChanged = true; Now = after; why = "seen"; } else { if (why == "gift") gift = 5; why = ""; Begin(); }
        }
    }
}
