using System;
using System.Collections.Generic;

namespace SurviveI95.Sim
{
    /// <summary>
    /// The game on the phone (M7e): a line of cars that grows as others join it, on a road that gets no wider. Turn left or
    /// right; don't run into the edge, the cones or your own traffic jam. Everything it does comes from Step and Turn, so the
    /// tests can play it.
    /// </summary>
    public class Tailback
    {
        public const int W = 13, H = 15;
        /// <summary>Where each car of the line is, the front one first, and what color each of them is.</summary>
        public readonly List<(int x, int y)> Line = new List<(int x, int y)>(); public readonly List<int> Colors = new List<int>();
        public readonly List<(int x, int y)> Cones = new List<(int x, int y)>();
        /// <summary>The one waiting to join: a car, or a truck that counts for two.</summary>
        public (int x, int y) Next { get; private set; } public bool Truck { get; private set; } public int NextColor { get; private set; }
        /// <summary>The way the front car points: 0 up, 1 right, 2 down, 3 left.</summary>
        public int Way { get; private set; }
        public int Score { get; private set; }
        public bool Over { get; private set; }
        /// <summary>It just grew, or just ended: for the sounds.</summary>
        public bool JustJoined { get; private set; } public bool JustOver { get; private set; }
        public const int ColorCount = 6;
        /// <summary>Seconds between moves: quicker as the line gets longer.</summary>
        public float Beat => Math.Max(.13f, .3f - Score * .0055f);
        readonly Random rng; readonly Queue<int> turns = new Queue<int>(); float wait; int grow, joined;
        static readonly int[] Dx = { 0, 1, 0, -1 }, Dy = { -1, 0, 1, 0 };

        public Tailback(int seed)
        {
            rng = new Random(seed); for (int i = 0; i < 3; i++) { Line.Add((W / 2, H - 4 + i)); Colors.Add(i % ColorCount); }
            wait = .9f; Place();
        }

        /// <summary>-1 left, 1 right. Two can wait their turn, so a quick left-left turns around in the next lane.</summary>
        public void Turn(int way) { if (!Over && turns.Count < 2) turns.Enqueue(way < 0 ? 3 : 1); }

        public void Step(float dt)
        {
            JustJoined = JustOver = false; if (Over) return; wait -= dt; if (wait > 0f) return; wait += Beat;
            if (turns.Count > 0) Way = (Way + turns.Dequeue()) % 4;
            var to = (x: Line[0].x + Dx[Way], y: Line[0].y + Dy[Way]);
            // The last car moves out of its place as the front one moves in, unless the line is growing.
            int end = Line.Count - (grow > 0 ? 0 : 1); bool hit = to.x < 0 || to.y < 0 || to.x >= W || to.y >= H || Cones.Contains(to); for (int i = 0; i < end && !hit; i++) hit = Line[i] == to;
            if (hit) { Over = JustOver = true; return; }
            Line.Insert(0, to); if (grow > 0) { grow--; Colors.Add(growColor); } else Line.RemoveAt(Line.Count - 1);
            if (to != Next) return;
            int by = Truck ? 2 : 1; grow += by; growColor = NextColor; Score += by; joined++; JustJoined = true; if (joined % 6 == 0) Cone(); Place();
        }
        int growColor;

        bool Free((int x, int y) at) => !Line.Contains(at) && !Cones.Contains(at) && at != Next;

        void Place()
        {
            for (int i = 0; i < 400; i++) { var at = (rng.Next(W), rng.Next(H)); if (!Free(at) || Boxed(at)) continue; Next = at; Truck = joined % 5 == 4; NextColor = rng.Next(ColorCount); return; }
            Over = JustOver = true; // no room left on the road at all
        }

        // A place with cones or edges on three sides can't be driven out of.
        bool Boxed((int x, int y) at) { int open = 0; for (int d = 0; d < 4; d++) { var n = (x: at.x + Dx[d], y: at.y + Dy[d]); if (n.x >= 0 && n.y >= 0 && n.x < W && n.y < H && !Cones.Contains(n)) open++; } return open < 2; }

        void Cone()
        {
            for (int i = 0; i < 200; i++)
            {
                var at = (x: 1 + rng.Next(W - 2), y: 1 + rng.Next(H - 2)); if (!Free(at) || Math.Abs(at.x - Line[0].x) + Math.Abs(at.y - Line[0].y) < 5) continue;
                bool near = false; foreach (var c in Cones) near |= Math.Abs(c.x - at.x) < 3 && Math.Abs(c.y - at.y) < 3; if (near) continue; // never a wall of them
                Cones.Add(at); return;
            }
        }
    }
}
