using UnityEngine;

namespace SurviveI95.Sim
{
    /// <summary>
    /// Who screams in a crash (7.6). The creator's rule, 2026-12-25, after hearing people gasp, shout and groan their way through
    /// one: "only as soon as you crash should you hear the scream, and it should be like an agonizing one". So nobody makes a
    /// sound before a crash or after it, a bump gets nothing, and one crash gets one scream: from whoever had it worst.
    /// </summary>
    public static class Fright
    {
        /// <summary>The change of speed (m/s) that hurts enough to scream, about 16 mph; less if the car is thrown into a spin.</summary>
        public const float Hurts = 7f, HurtsSpinning = 4.5f, Spinning = 1.2f;
        /// <summary>A crash this near an earlier scream, in seconds and meters, is the same crash.</summary>
        public const float SameCrash = 3f, SamePlace = 45f;

        public static bool Screams(float hard, float spin, bool thrown) => thrown || Mathf.Abs(hard) >= Hurts || Mathf.Abs(hard) >= HurtsSpinning && Mathf.Abs(spin) >= Spinning;

        /// <summary>How bad it was, to choose between the people in one crash: thrown out is worse than anything inside a car.</summary>
        public static float Worst(float hard, float spin, bool thrown) => Mathf.Abs(hard) + Mathf.Abs(spin) * 2f + (thrown ? 100f : 0f);
    }

    /// <summary>Deals the recordings like cards: every one is heard once before any comes back, and never the same one twice in a row.</summary>
    public class Deck
    {
        readonly System.Random dice; int[] cards = new int[0]; int at, last = -1;
        public Deck(int seed) { dice = new System.Random(seed); }
        public int Next(int count)
        {
            if (count <= 0) return -1;
            if (cards.Length != count || at >= count)
            {
                cards = new int[count]; for (int i = 0; i < count; i++) cards[i] = i; for (int i = count - 1; i > 0; i--) { int j = dice.Next(i + 1); (cards[i], cards[j]) = (cards[j], cards[i]); }
                if (count > 1 && cards[0] == last) (cards[0], cards[count - 1]) = (cards[count - 1], cards[0]); at = 0;
            }
            return last = cards[at++];
        }
    }
}
