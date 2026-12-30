using System;
using System.Collections.Generic;

namespace SurviveI95.Sim
{
    /// <summary>
    /// A scratch-off ticket (2026-12-30): six spots, three alike wins that amount. What it pays was settled when it was printed, as on
    /// a real one: about one in four wins, most of those only their money back, and over a roll of them you get about two thirds of what
    /// you spent (Florida's pay out roughly 65 to 80 cents on the dollar, the dear ones more).
    /// </summary>
    public class ScratchCard
    {
        /// <summary>What a win is worth, in ticket prices, and how often.</summary>
        static readonly (int times, double odds)[] Wins = { (1000, .000025), (100, .0006), (20, .0045), (10, .011), (4, .032), (2, .072), (1, .13) };
        public readonly int Good, Price, Pays; public readonly int[] Spots = new int[6];
        public bool Done;
        public ScratchCard(int good, int price, Random dice)
        {
            Good = good; Price = price; double roll = dice.NextDouble(), at = 0; foreach (var (times, odds) in Wins) { at += odds; if (roll < at) { Pays = times * price; break; } }
            // Three of what it pays; everything else at most twice, because nearly is what sells the next one.
            var pool = new List<int>(); foreach (var (times, _) in Wins) if (times * price != Pays) { pool.Add(times * price); pool.Add(times * price); }
            var face = new List<int>(); if (Pays > 0) for (int i = 0; i < 3; i++) face.Add(Pays); else { int tease = pool[dice.Next(4)]; face.Add(tease); face.Add(tease); pool.RemoveAll(q => q == tease); }
            while (face.Count < 6) { int k = dice.Next(pool.Count); face.Add(pool[k]); pool.RemoveAt(k); }
            for (int i = 0; i < 6; i++) { int k = dice.Next(face.Count); Spots[i] = face[k]; face.RemoveAt(k); }
        }
        /// <summary>For the bench: what a dollar brings back, and how often a card wins at all.</summary>
        public static string Bench(int cards = 200000)
        {
            var dice = new Random(5); double back = 0; int won = 0, wrong = 0; for (int i = 0; i < cards; i++) { var c = new ScratchCard(0, 5, dice); back += c.Pays / 5.0; if (c.Pays > 0) won++; int most = 0, of = 0; foreach (int a in c.Spots) { int n = 0; foreach (int b in c.Spots) if (a == b) n++; if (n > most) { most = n; of = a; } } if ((most >= 3) != (c.Pays > 0) || most >= 3 && of != c.Pays) wrong++; }
            return FormattableString.Invariant($"{cards} cards: {back / cards:F3} back on the dollar, one in {(double)cards / won:F2} wins, {wrong} printed wrong");
        }
    }
}
