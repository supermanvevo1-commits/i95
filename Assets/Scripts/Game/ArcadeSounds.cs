using UnityEngine;

namespace SurviveI95.Game
{
    /// <summary>
    /// The menu's hits (7b.1), made here from noise and falling tones so there is nothing to license: a short "dsh" as the
    /// cursor moves, a heavy "DOOSH" when you choose, a thud for a closed road; and a few small sounds for the drivers.
    /// Each clip is made once, the first time it's asked for.
    /// </summary>
    public static class ArcadeSounds
    {
        const int Rate = 44100;
        static AudioClip move, pick, slam, back, no, buzz, lighter, count, chime;
        public static AudioClip Move => move != null ? move : move = Make("menu_move", .16f, (t, n) => Drum(t, 230f, 95f, 38f) * .75f + n * Mathf.Exp(-t * 55f) * .5f + Metal(t, 1450f) * Mathf.Exp(-t * 48f) * .22f);
        public static AudioClip Pick => pick != null ? pick : pick = Make("menu_pick", 1.1f, (t, n) => Drum(t, 170f, 38f, 7f) + n * Mathf.Exp(-t * 11f) * .55f + Metal(t, 620f) * Mathf.Exp(-t * 7f) * .2f + (t < .012f ? n : 0f));
        public static AudioClip Slam => slam != null ? slam : slam = Make("menu_slam", 2.4f, (t, n) => Drum(t, 120f, 29f, 2.6f) * 1.1f + n * Mathf.Exp(-t * 4.5f) * .5f + Metal(t, 310f) * Mathf.Exp(-t * 3f) * .22f + (t < .02f ? n : 0f));
        public static AudioClip Back => back != null ? back : back = Make("menu_back", .22f, (t, n) => Drum(t, 110f, 190f, 20f) * .6f + n * Mathf.Exp(-(.2f - t) * 30f) * .25f * (t < .2f ? 1f : 0f));
        public static AudioClip No => no != null ? no : no = Make("menu_no", .34f, (t, n) => Mathf.Sign(Mathf.Sin(t * 2f * Mathf.PI * 82f)) * .32f * (t % .17f < .11f ? 1f : 0f) + Drum(t, 90f, 60f, 18f) * .5f);
        public static AudioClip Count => count != null ? count : count = Make("menu_count", .5f, (t, n) => Drum(t, 95f, 45f, 10f) + n * Mathf.Exp(-t * 70f) * .3f);
        public static AudioClip Buzz => buzz != null ? buzz : buzz = Make("phone_buzz", 1.1f, (t, n) => (t % .55f < .34f ? 1f : 0f) * (Mathf.Sin(t * 2f * Mathf.PI * 158f) + .5f * Mathf.Sin(t * 2f * Mathf.PI * 316f) + n * .12f) * .4f);
        /// <summary>The phone's directions, and a message on the car's own screen: two soft notes going up.</summary>
        public static AudioClip Chime => chime != null ? chime : chime = Make("phone_chime", .9f, (t, n) => Mathf.Sin(t * 2f * Mathf.PI * 659f) * Mathf.Exp(-t * 7f) * Mathf.Clamp01(t * 200f) + (t > .16f ? Mathf.Sin((t - .16f) * 2f * Mathf.PI * 988f) * Mathf.Exp(-(t - .16f) * 5.5f) * Mathf.Clamp01((t - .16f) * 200f) : 0f));
        public static AudioClip Lighter => lighter != null ? lighter : lighter = Make("lighter", .7f, (t, n) => (t < .05f ? n * .8f : 0f) + (t > .16f && t < .2f ? n * .9f : 0f) + (t > .2f ? n * Mathf.Exp(-(t - .2f) * 7f) * .16f : 0f));

        // A drum: a tone falling from one pitch to another as it dies.
        static float Drum(float t, float from, float to, float decay)
        {
            float k = 22f, phase = to * t + (from - to) * (1f - Mathf.Exp(-k * t)) / k;
            return (float)System.Math.Tanh(1.7 * Mathf.Sin(2f * Mathf.PI * phase)) * Mathf.Exp(-t * decay);
        }

        static float Metal(float t, float f) => (Mathf.Sin(2f * Mathf.PI * f * t) + Mathf.Sin(2f * Mathf.PI * f * 1.483f * t) + Mathf.Sin(2f * Mathf.PI * f * 2.117f * t)) / 3f;

        static AudioClip Make(string name, float seconds, System.Func<float, float, float> f)
        {
            int n = (int)(seconds * Rate); var d = new float[n]; var rng = new System.Random(95); float low = 0f, peak = 0f;
            for (int i = 0; i < n; i++)
            {
                float noise = (float)rng.NextDouble() * 2f - 1f; low += (noise - low) * .55f; // a little dull, as a big hit is
                d[i] = f(i / (float)Rate, low) * Mathf.Clamp01((n - i) / 900f); peak = Mathf.Max(peak, Mathf.Abs(d[i]));
            }
            for (int i = 0; i < n; i++) d[i] *= .92f / Mathf.Max(.01f, peak);
            var c = AudioClip.Create(name, n, 1, Rate, false); c.SetData(d, 0); return c;
        }
    }
}
