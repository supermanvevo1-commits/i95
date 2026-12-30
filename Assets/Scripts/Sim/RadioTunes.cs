using System;

namespace SurviveI95.Sim
{
    /// <summary>
    /// Stand-in voices until real people have recorded them (M7d): it mumbles a host's line in time with the words, the way grown-ups
    /// talk in cartoons. It used to make up tunes for the songs as well; the creator hated them, so that is gone (2026-12-30) and
    /// must not come back. Plain math, safe to run away from the main thread.
    /// </summary>
    public static class RadioTunes
    {
        const float Tau = 6.2831853f;

        /// <summary>Brings it to one loudness, with the peaks rounded off instead of clipped. Loudness is the root mean square: .2 is -14 dB.</summary>
        static float[] Level(float[] x, float loud)
        {
            double sum = 0; foreach (float v in x) sum += v * v; float g = loud / (float)Math.Sqrt(Math.Max(1e-9, sum / x.Length)); for (int turn = 0; turn < 3; turn++) { double s = 0; foreach (float v in x) { float y = (float)Math.Tanh(v * g * 1.05f); s += y * y; } g *= loud / (float)Math.Sqrt(Math.Max(1e-9, s / x.Length)); }
            for (int i = 0; i < x.Length; i++) x[i] = .96f * (float)Math.Tanh(x[i] * g * 1.05f); return x;
        }

        // ---------------------------------------------------------------- a voice with no words in it
        static readonly float[][] Vowels = { new[] { 730f, 1190f, 2500f }, new[] { 530f, 1840f, 2480f }, new[] { 300f, 2230f, 3000f }, new[] { 480f, 850f, 2450f }, new[] { 330f, 900f, 2300f } }; // a e i o u

        /// <summary>Someone saying this line without the words: a hum through a mouth that opens where the vowels are, up at a question.</summary>
        public static float[] Mumble(string who, string text, float seconds, int rate)
        {
            float pitch = who == "HAL" ? 104f : who == "BEV" ? 188f : who == "MARISOL" ? 214f : who == "DEX" ? 122f : who == "LORNA" ? 158f : who == "AD" ? 136f : 170f, size = who == "HAL" || who == "DEX" ? .94f : who == "BEV" || who == "MARISOL" || who == "LORNA" ? 1.13f : 1.03f;
            var x = new float[Math.Max(rate / 4, (int)(seconds * rate))]; var dice = new Random(text.GetHashCodeStable()); int n = text.Length; float end = seconds - .3f; double ph = 0; float hiss = 0f; bool asks = text.TrimEnd().EndsWith("?"); float[] a1 = new float[3], a2 = new float[3], now = { 500f, 1500f, 2500f }; float open = 0f, f0 = pitch, last = 0f;
            for (int i = 0; i < x.Length; i++)
            {
                float t = i / (float)rate, k = t / Math.Max(.1f, end); int at = Math.Min(n - 1, (int)(k * n)); char ch = k >= 1f ? ' ' : char.ToLowerInvariant(text[at]); int v = "aeiou".IndexOf(ch == 'y' ? 'i' : ch == 'á' ? 'a' : ch == 'é' ? 'e' : ch == 'í' ? 'i' : ch == 'ó' ? 'o' : ch == 'ú' ? 'u' : ch);
                float want = k >= 1f || ch == ' ' && at > 0 && ".?!,:".IndexOf(text[at - 1]) >= 0 || ".?!".IndexOf(ch) >= 0 ? 0f : v >= 0 ? 1f : ch == ' ' ? .25f : "sfhtkpcxz".IndexOf(ch) >= 0 ? .06f : .42f; open += (want - open) * .0035f * 32000f / rate; if (v >= 0) for (int f = 0; f < 3; f++) now[f] += (Vowels[v][f] * size - now[f]) * .0016f * 32000f / rate;
                float tune = pitch * (1.1f - .2f * Math.Min(1f, k)) * (1f + .07f * (float)Math.Sin(t * 7.3) + .05f * (float)Math.Sin(t * 3.1 + who.Length)); if (asks && k > .8f) tune *= 1f + (k - .8f) * 1.6f; f0 += (tune - f0) * .001f; ph += f0 / rate; float p = (float)(ph % 1.0), buzz = p < .6f ? (float)Math.Sin(Math.PI * p / .6f) : -.55f * (float)Math.Sin(Math.PI * (p - .6f) / .4f);
                float noise = (float)dice.NextDouble() * 2f - 1f; hiss += ("sfhtkpcxz".IndexOf(ch) >= 0 && k < 1f ? .05f : 0f) * .01f + (0f - hiss) * .01f; float source = buzz * open + noise * .005f * open, y = 0f;
                for (int f = 0; f < 3; f++) { float band = f == 0 ? 80f : f == 1 ? 110f : 170f, r = (float)Math.Exp(-Math.PI * band / rate), c = 2f * r * (float)Math.Cos(Tau * now[f] / rate), o = source * (1f - r) * (f == 0 ? 1f : f == 1 ? .8f : .4f) + c * a1[f] - r * r * a2[f]; a2[f] = a1[f]; a1[f] = o; y += o; }
                x[i] = y - .97f * last + noise * hiss * .5f; last = y; // the lips let the high part out
            }
            return Level(x, .16f);
        }
    }
}
