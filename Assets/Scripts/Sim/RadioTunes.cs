using System;

namespace SurviveI95.Sim
{
    /// <summary>
    /// Stand-in sound until there are real songs and voices (M7d): it plays each unlicensed song on its list as a tune made up on the spot, in the
    /// right style and speed, the same every time; and it mumbles a host's line in time with the words, the way grown-ups talk in
    /// cartoons. Nothing is sampled or copied, so nothing needs a license. Plain math, safe to run away from the main thread.
    /// </summary>
    public sealed class RadioTunes
    {
        const float Tau = 6.2831853f;
        readonly int rate; readonly float[] mix; readonly Random dice; readonly float beat, step; readonly int bars; readonly float[] noise;
        int key; int[][] chords;

        /// <summary>A tune that loops without a seam, about 40 seconds long, at one loudness (-14 dB) whatever the style.</summary>
        public static float[] Song(RadioSong song, int rate) { var t = new RadioTunes(song, rate); t.Play(song.style); return Level(t.mix, .2f); }

        RadioTunes(RadioSong song, int rate)
        {
            this.rate = rate; dice = new Random((song.id + song.title).GetHashCodeStable()); float bpm = song.bpm > 40f ? song.bpm : 110f; beat = 60f / bpm; step = beat / 4f; bars = bpm > 150f ? 32 : 16;
            mix = new float[(int)(bars * 4 * beat * rate)]; noise = new float[1 << 15]; var n = new Random(5); for (int i = 0; i < noise.Length; i++) noise[i] = (float)n.NextDouble() * 2f - 1f; key = 40 + dice.Next(8);
        }

        static float Hz(float note) => 440f * (float)Math.Pow(2.0, (note - 69f) / 12.0);

        // ---- one note of each instrument, laid into the loop (it wraps around the end)
        void Lay(float at, float length, Func<float, float> wave) { int from = (int)(at * rate), n = (int)(length * rate); for (int i = 0; i < n; i++) { int k = (from + i) % mix.Length; if (k < 0) k += mix.Length; mix[k] += wave(i / (float)rate); } }
        static float Fade(float t, float length, float attack = .004f) => Math.Min(1f, t / attack) * Math.Min(1f, Math.Max(0f, (length - t) / .012f));
        float Hiss(float t, int skip) => noise[((int)(t * rate) * 7 + skip) & (noise.Length - 1)];

        void Kick(float at, float v = 1f, float deep = 48f, float ring = .22f) => Lay(at, ring * 2f, t => v * .95f * (float)(Math.Sin(Tau * (deep * t + 2.6 * (1 - Math.Exp(-t * 34)))) * Math.Exp(-t / ring * 1.6)) * Fade(t, ring * 2f, .001f));
        void Snare(float at, float v = 1f, float tone = 190f) { int o = dice.Next(9999); float low = 0f; Lay(at, .22f, t => { float h = Hiss(t, o); low += (h - low) * .5f; return v * .8f * ((h - low * .6f) * (float)Math.Exp(-t * 19) + .7f * (float)(Math.Sin(Tau * tone * t) * Math.Exp(-t * 28))) * Fade(t, .22f, .001f); }); }
        void Hat(float at, float v = 1f, float ring = .035f) { int o = dice.Next(9999); float was = 0f, soft = 0f; Lay(at, ring * 5f, t => { float h = Hiss(t, o), hp = h - was; was = h; soft += (hp - soft) * .55f; return v * .17f * soft * (float)Math.Exp(-t / ring); }); }
        void Knock(float at, float hz, float v, float ring = .07f) => Lay(at, ring * 5f, t => v * .5f * (float)(Math.Sin(Tau * hz * t * (1 + .15 * Math.Exp(-t * 60))) * Math.Exp(-t / ring)) * Fade(t, ring * 5f, .001f)); // congas, rim, clave
        void Bell(float at, float v) => Lay(at, .2f, t => v * .26f * (Math.Sign(Math.Sin(Tau * 562 * t)) + Math.Sign(Math.Sin(Tau * 845 * t))) * (float)Math.Exp(-t * 22)); // cowbell

        void Bass(float at, float note, float length, float v, float bite = .3f) { float hz = Hz(note), low = 0f; Lay(at, length, t => { float p = hz * t % 1f, saw = 2f * p - 1f; low += (saw - low) * (.03f + .12f * bite * (float)Math.Exp(-t * 7)); return v * .5f * (low * 1.5f + .8f * (float)Math.Sin(Tau * hz * t)) * Fade(t, length, .006f); }); }
        void Sub(float at, float note, float length, float v, float slide = 0f) { float hz = Hz(note); double ph = 0; Lay(at, length, t => { ph += hz * Math.Pow(2, slide / 12f * t / length) / rate; return v * .75f * (float)Math.Tanh(1.7 * Math.Sin(Tau * ph)) * (float)Math.Exp(-t / length * 1.1f) * Fade(t, length, .004f); }); }
        void Pluck(float at, float note, float length, float v, float bright = .35f)
        {
            // A plucked string: a burst of noise going round a loop that dulls it each time.
            int n = Math.Max(2, (int)Math.Round(rate / Hz(note) - .5f)); var line = new float[n]; int o = dice.Next(9999); for (int i = 0; i < n; i++) line[i] = noise[(o + i) & (noise.Length - 1)]; for (int pass = 0; pass < 2; pass++) for (int i = 0; i < n; i++) line[i] = line[i] * bright + line[(i + 1) % n] * (1f - bright); int k = 0;
            Lay(at, length, t => { float x = line[k], y = line[(k + 1) % n]; line[k] = (x + y) * .4985f; k = (k + 1) % n; return v * .5f * x * Fade(t, length, .001f); });
        }
        void Keys(float at, float note, float length, float v) { float hz = Hz(note); Lay(at, length, t => v * .24f * (float)(Math.Sin(Tau * hz * t + 2.6 * Math.Exp(-t * 4) * Math.Sin(Tau * hz * 2 * t)) * Math.Exp(-t * 1.9)) * Fade(t, length, .003f)); } // electric piano
        void Piano(float at, float note, float length, float v) { float hz = Hz(note); Lay(at, length, t => { double s = 0; for (int h = 1; h < 6; h++) s += Math.Sin(Tau * hz * h * t * (1 + .0004 * h * h)) * Math.Exp(-t * (2.5 + h * 1.6)) / h; return v * .2f * (float)s * Fade(t, length, .002f); }); }
        void Pad(float at, float note, float length, float v, float open = .12f) { float a = Hz(note), b = Hz(note + .09f), c = Hz(note - .08f), low = 0f, low2 = 0f; Lay(at, length, t => { float s = a * t % 1f + b * t % 1f + c * t % 1f - 1.5f; low += (s - low) * open; low2 += (low - low2) * open; return v * .22f * low2 * Math.Min(1f, t / .03f) * Fade(t, length); }); }
        void Lead(float at, float note, float length, float v, float open = .25f) { float hz = Hz(note), low = 0f; double ph = 0; Lay(at, length, t => { ph += hz * (1 + .006 * Math.Min(1, t * 4) * Math.Sin(Tau * 5.4 * t)) / rate; float s = (float)(ph % 1.0) < .38f ? 1f : -.6f; low += (s - low) * open; return v * .2f * low * Fade(t, length, .012f); }); }
        void Horn(float at, float note, float length, float v) { float hz = Hz(note), low = 0f; Lay(at, length, t => { float s = 2f * (hz * t % 1f) - 1f + (2f * (hz * 1.006f * t % 1f) - 1f); low += (s - low) * (.06f + .26f * Math.Min(1f, t * 14f)); return v * .11f * low * Fade(t, length, .018f); }); }
        /// <summary>A distorted guitar: root, fifth and octave pushed hard, then the fizz taken off as a speaker cabinet does. Damp is a palm on the strings.</summary>
        void Guitar(float at, float note, float length, float v, bool damp = false, bool single = false)
        {
            float a = Hz(note), b = Hz(note + 7), c = Hz(note + 12), l1 = 0f, l2 = 0f, hp = 0f, was = 0f; float die = damp ? 16f : 1.1f;
            Lay(at, length, t => { float s = 2f * (a * t % 1f) - 1f; if (!single) s += .9f * (2f * (b * t % 1f) - 1f) + .6f * (2f * (c * 1.001f * t % 1f) - 1f); else s += .35f * (2f * (a * 1.004f * (1f + .004f * (float)Math.Sin(Tau * 5.6f * t)) * t % 1f) - 1f); s *= (float)Math.Exp(-t * die); s = (float)Math.Tanh(s * (damp ? 5.5 : 4)); l1 += (s - l1) * .55f; l2 += (l1 - l2) * .6f; hp = .985f * (hp + l2 - was); was = l2; return v * .21f * hp * Fade(t, length, .003f); });
        }

        // ---- writing a tune
        static readonly int[] MinorScale = { 0, 3, 5, 7, 10 }, MajorScale = { 0, 2, 4, 7, 9 };
        int[] Pick(params int[][] of) => of[dice.Next(of.Length)];
        static int[] Triad(int root, bool minor) => new[] { root, root + (minor ? 3 : 4), root + 7 };
        /// <summary>Four chords, two bars or one each: roots above the key, negative for a minor one (0 minor is -12).</summary>
        void Harmony(params int[] roots) { chords = new int[roots.Length][]; for (int i = 0; i < roots.Length; i++) { bool minor = roots[i] < 0; int r = minor ? (roots[i] == -12 ? 0 : -roots[i]) : roots[i]; chords[i] = Triad(r > 7 ? r - 12 : r, minor); } }
        int[] Chord(int bar) => chords[bar % chords.Length];
        float At(int bar, float sixteenth) => (bar * 16 + sixteenth) * step;
        bool Second(int bar) => bar % 16 >= 8;

        /// <summary>A phrase of a melody: rhythm and shape drawn once, then sung again over each chord with a different ending.</summary>
        void Melody(int[] scale, float top, int from, int to, Action<float, float, float> play, int density)
        {
            var hits = new int[density]; for (int i = 0; i < density; i++) hits[i] = dice.Next(16) * 2; Array.Sort(hits); var shape = new int[density]; int at = dice.Next(scale.Length); for (int i = 0; i < density; i++) { at = Math.Max(0, Math.Min(9, at + dice.Next(-2, 3))); shape[i] = at; }
            for (int bar = from; bar < to; bar += 2)
                for (int i = 0; i < density; i++)
                {
                    if (i > 0 && hits[i] == hits[i - 1]) continue; int next = 32; for (int j = i + 1; j < density; j++) if (hits[j] > hits[i]) { next = hits[j]; break; }
                    int d = shape[i] + (bar % 8 >= 4 && i >= density - 2 ? dice.Next(-2, 3) : 0); d = Math.Max(0, Math.Min(9, d)); float note = key + top + scale[d % 5] + 12 * (d / 5); if (i == density - 1) { var c = Chord(bar + 1); note = key + top + c[dice.Next(3)]; }
                    play(At(bar, hits[i]), note, Math.Min(6, next - hits[i]) * step * .92f);
                }
        }

        void Play(string style)
        {
            switch (style)
            {
                case "reggaeton": Reggaeton(); break; case "salsa": Salsa(); break; case "latinpop": LatinPop(); break; case "hiphop": HipHop(); break; case "bass": MiamiBass(); break; case "club": Club(); break; case "metal": Metal(); break; case "hold": Hold(); break; default: Rock(); break;
            }
        }

        void Reggaeton()
        {
            Harmony(Pick(new[] { -12, 8, 3, 10 }, new[] { -12, -5, 8, 10 }, new[] { -12, 10, 8, 7 }));
            for (int b = 0; b < bars; b++)
            {
                for (int q = 0; q < 16; q += 4) Kick(At(b, q)); foreach (int h in new[] { 3, 6, 11, 14 }) Snare(At(b, h), h == 6 || h == 14 ? .8f : .55f, 240f); for (int h = 0; h < 16; h += 2) Hat(At(b, h), .5f);
                var c = Chord(b); foreach (int h in new[] { 0, 3, 6, 8, 11, 14 }) Bass(At(b, h), key - 12 + c[0], step * 2f, .75f, .2f); int[] arp = { 0, 1, 2, 1, 2, 0, 1, 2 }; if (b % 16 >= 2) for (int i = 0; i < 8; i++) Pluck(At(b, i * 2 + (i % 3 == 2 ? 1 : 0)), key + 12 + c[arp[i]], step * 4f, .75f, .6f); if (Second(b)) foreach (int n in c) Pad(At(b, 0), key + 12 + n, beat * 4f, .8f);
            }
            Melody(MinorScale, 24f, 4, bars, (t, n, l) => Lead(t, n, l, .95f, .16f), 9);
        }

        void Salsa()
        {
            Harmony(Pick(new[] { -12, 5, 7, 5 }, new[] { -12, 10, 8, 7 }, new[] { -12, -5, 7, -12 }));
            for (int b = 0; b < bars; b++)
            {
                var c = Chord(b / 2); bool two = b % 2 == 0; foreach (int h in two ? new[] { 4, 8 } : new[] { 0, 6, 12 }) Knock(At(b, h), 2450f, .5f, .03f); foreach (int h in new[] { 0, 4, 8, 12 }) Bell(At(b, h), h % 8 == 0 ? .8f : .45f);
                foreach (int h in new[] { 0, 2, 4, 6, 8, 10, 12, 14 }) Knock(At(b, h), h >= 12 ? 205f : h == 4 ? 420f : 300f, h == 4 || h >= 12 ? .75f : .22f, h >= 12 ? .12f : .05f); var up = Chord((b + 1) / 2); Bass(At(b, 6), key - 5 + c[0] + 0, step * 5f, .85f, .5f); Bass(At(b, 12), key - 12 + up[0], step * 7f, .95f, .5f); // it leans ahead of the beat, on to the next chord
                foreach (int h in two ? new[] { 0, 4, 6, 10, 14 } : new[] { 2, 6, 10, 14 }) { int n = c[(h / 2 + b) % 3]; Piano(At(b, h), key + 12 + n, step * 3f, .85f); Piano(At(b, h), key + 24 + n, step * 3f, .75f); }
                if (Second(b) && b % 4 >= 2) foreach (int h in b % 2 == 0 ? new[] { 0, 6 } : new[] { 2, 8, 12 }) foreach (int n in c) Horn(At(b, h), key + 24 + n, step * (h == 12 ? 4f : 2.2f), .8f); for (int h = 0; h < 16; h += 2) Hat(At(b, h), .22f);
            }
            Melody(MinorScale, 24f, 4, bars, (t, n, l) => Horn(t, n, l, 1.1f), 8);
        }

        void LatinPop()
        {
            Harmony(Pick(new[] { 0, 7, -9, 5 }, new[] { -9, 5, 0, 7 }, new[] { 0, -4, 5, 7 }));
            for (int b = 0; b < bars; b++)
            {
                for (int q = 0; q < 16; q += 4) Kick(At(b, q), .8f); Snare(At(b, 4), .5f); Snare(At(b, 12), .55f); for (int h = 2; h < 16; h += 4) Hat(At(b, h), .8f, .05f); for (int h = 0; h < 16; h++) Hat(At(b, h), .18f, .02f);
                var c = Chord(b); foreach (int h in new[] { 0, 3, 6, 8, 11, 14 }) for (int i = 0; i < 3; i++) Pluck(At(b, h) + i * .012f, key + 12 + c[i], step * 3f, .55f, .7f); Bass(At(b, 0), key - 12 + c[0], step * 3f, .8f); Bass(At(b, 6), key - 12 + c[0], step * 2f, .7f); Bass(At(b, 8), key - 12 + c[2] - 12 + 12, step * 3f, .7f); Bass(At(b, 14), key - 12 + c[0], step * 2f, .6f);
                if (Second(b)) foreach (int n in c) Pad(At(b, 0), key + 12 + n, beat * 4f, 1f, .2f);
            }
            Melody(MajorScale, 24f, 2, bars, (t, n, l) => { Lead(t, n, l, .85f, .2f); Keys(t, n, l * 1.6f, .7f); }, 10);
        }

        void HipHop()
        {
            Harmony(Pick(new[] { -12, 8, -5, 7 }, new[] { -12, -5, -12, 3 }, new[] { -12, 3, 8, -7 })); float lag = step * .28f;
            for (int b = 0; b < bars; b++)
            {
                Kick(At(b, 0), 1f, 46f, .26f); Kick(At(b, 7) + lag, .7f, 46f, .2f); Kick(At(b, 10), .9f, 46f, .24f); if (b % 4 == 3) Kick(At(b, 13) + lag, .6f); Snare(At(b, 4), 1f, 180f); Snare(At(b, 12), 1f, 180f); for (int h = 0; h < 16; h += 2) Hat(At(b, h) + (h % 4 == 2 ? lag : 0f), h % 4 == 0 ? .7f : .45f); if (b % 2 == 1) Hat(At(b, 14), .7f, .12f);
                var c = Chord(b); foreach (int n in c) { Keys(At(b, 0), key + 12 + n, beat * 1.9f, .9f); Keys(At(b, 10) + lag, key + 12 + n, beat * 1.3f, .6f); } Keys(At(b, 0), key + 22 + c[0], beat * 1.9f, .5f); Sub(At(b, 0), key - 12 + c[0], beat * 1.6f, .7f); Sub(At(b, 10), key - 12 + c[0], beat * 1.2f, .6f);
            }
            Melody(MinorScale, 24f, 8, bars, (t, n, l) => Keys(t, n, l * 2f, 1.1f), 6); Melody(MinorScale, 12f, 0, bars, (t, n, l) => Pluck(t, n, l * 1.5f, .5f, .4f), 5);
        }

        void MiamiBass()
        {
            Harmony(Pick(new[] { -12, -12, 3, -12 }, new[] { -12, -12, 10, 8 }));
            for (int b = 0; b < bars; b++)
            {
                var c = Chord(b); foreach (int h in new[] { 0, 6, 10 }) { Kick(At(b, h), 1f, 44f, .3f); } Sub(At(b, 0), key - 12 + c[0], step * 6f, .95f); Sub(At(b, 6), key - 12 + c[0], step * 4f, .85f); Sub(At(b, 10), key - 12 + c[0] + 3, step * 6f, .9f, b % 4 == 3 ? -9f : -3f);
                Snare(At(b, 4), .9f, 210f); Snare(At(b, 12), .95f, 210f); if (b % 4 == 3) foreach (int h in new[] { 13, 14, 15 }) Snare(At(b, h), .5f, 260f); for (int h = 0; h < 16; h++) Hat(At(b, h), h % 4 == 2 ? .85f : .4f, h % 4 == 2 ? .06f : .022f); if (b % 16 >= 4) foreach (int h in new[] { 0, 3, 6, 8, 11, 14 }) Bell(At(b, h), 1.2f);
            }
            Melody(MinorScale, 24f, 4, bars, (t, n, l) => Lead(t, n, l * .5f, 1.9f, .5f), 11);
        }

        void Club()
        {
            Harmony(Pick(new[] { -12, 8, 3, 10 }, new[] { -12, -5, 8, 7 }));
            for (int b = 0; b < bars; b++)
            {
                bool drop = b % 16 < 14; for (int q = 0; q < 16; q += 4) { if (drop) Kick(At(b, q), 1f, 50f, .2f); Hat(At(b, q + 2), 1f, .07f); } if (b % 16 >= 4) { Snare(At(b, 4), .55f, 230f); Snare(At(b, 12), .55f, 230f); } for (int h = 0; h < 16; h++) Hat(At(b, h), .22f, .02f);
                var c = Chord(b); for (int h = 2; h < 16; h += 4) Bass(At(b, h), key - 12 + c[0], step * 1.8f, .95f, .8f); foreach (int h in new[] { 0, 3, 6, 10, 13 }) foreach (int n in c) Pad(At(b, h), key + 12 + n, step * 2f, 1.35f, Second(b) ? .4f : .16f);
                if (Second(b)) for (int i = 0; i < 16; i++) Pluck(At(b, i), key + 24 + c[i * 2 % 3] + (i % 5 == 4 ? 12 : 0), step * 2f, .4f, .7f);
            }
            Melody(MinorScale, 24f, 8, bars, (t, n, l) => Lead(t, n, l, 1.3f, .35f), 7);
        }

        void Rock()
        {
            Harmony(Pick(new[] { 0, 7, 5, 5 }, new[] { 0, 10, 5, 0 }, new[] { -9, 5, 0, 7 }, new[] { 0, 5, 7, 5 })); key = 40 + dice.Next(5);
            for (int b = 0; b < bars; b++)
            {
                bool full = Second(b); Kick(At(b, 0)); Kick(At(b, 8), .9f); if (b % 2 == 1) Kick(At(b, 10), .8f); if (full) Kick(At(b, 6), .7f); Snare(At(b, 4), 1.1f, 175f); Snare(At(b, 12), 1.1f, 175f); for (int h = 0; h < 16; h += 2) Hat(At(b, h), full ? .8f : .6f, full ? .11f : .04f);
                if (b % 8 == 7) foreach (int h in new[] { 13, 14, 15 }) Knock(At(b, h), 260f - 50f * (h - 13), 1f, .14f); if (b % 8 == 0) Hat(At(b, 0), 1.4f, .5f); var c = Chord(b);
                if (full) { Guitar(At(b, 0), key + c[0], beat * 1.9f, 1f); Guitar(At(b, 8), key + c[0], beat * 1.4f, 1f); Guitar(At(b, 14), key + c[0], beat * .5f, .9f); } else for (int h = 0; h < 16; h += 2) Guitar(At(b, h), key + c[0], step * 1.9f, h % 8 == 0 ? 1f : .8f, h % 8 != 0); for (int h = 0; h < 16; h += 2) Bass(At(b, h), key - 12 + c[0] + (h == 14 ? 2 : 0), step * 1.8f, .7f, .6f);
            }
            Melody(chords[0][1] == 3 ? MinorScale : MajorScale, 24f, 8, bars, (t, n, l) => Guitar(t, n, l, .95f, false, true), 9);
        }

        void Metal()
        {
            Harmony(Pick(new[] { -12, 1, -12, 3 }, new[] { -12, 8, 6, 1 }, new[] { -12, -12, 3, 1 })); key = 38;
            var riff = new bool[16]; for (int i = 0; i < 16; i++) riff[i] = i % 4 == 0 || dice.NextDouble() < .62;
            for (int b = 0; b < bars; b++)
            {
                bool wide = Second(b); var c = Chord(b); for (int h = 0; h < 16; h++) { if (wide || riff[h]) Kick(At(b, h), .62f, 55f, .1f); if (!wide && riff[h]) Guitar(At(b, h), key + c[0], step * .95f, 1f, true); } if (wide) { Guitar(At(b, 0), key + c[0], beat * 2.9f, 1f); Guitar(At(b, 12), key + c[0] + 1, beat * .95f, .95f); }
                Snare(At(b, 4), 1.1f, 200f); Snare(At(b, 12), 1.1f, 200f); for (int h = 0; h < 16; h += 4) Hat(At(b, h), .9f, .12f); if (b % 8 == 0) Hat(At(b, 0), 1.5f, .6f); for (int h = 0; h < 16; h += 2) Bass(At(b, h), key - 12 + c[0] + 12, step * 1.6f, .55f, .9f);
            }
            Melody(MinorScale, 36f, 8, 16, (t, n, l) => { for (float d = 0f; d < l; d += step) Guitar(t + d, n, step * .9f, .7f, false, true); }, 6); if (bars > 16) Melody(MinorScale, 36f, 24, 32, (t, n, l) => Guitar(t, n, l, .85f, false, true), 13);
        }

        void Hold()
        {
            Harmony(Pick(new[] { 0, -9, -2, 7 }, new[] { 0, -4, 5, 7 })); key = 45 + dice.Next(5);
            for (int b = 0; b < bars; b++)
            {
                var c = Chord(b); foreach (int h in new[] { 0, 3, 6, 10, 12 }) Knock(At(b, h), 1500f, .22f, .02f); for (int h = 0; h < 16; h += 2) Hat(At(b, h), .25f, .03f); Kick(At(b, 0), .45f); Kick(At(b, 8), .4f); Bass(At(b, 0), key - 12 + c[0], step * 5f, .6f, .1f); Bass(At(b, 6), key - 12 + c[2], step * 2f, .5f, .1f); Bass(At(b, 8), key - 12 + c[2], step * 6f, .55f, .1f);
                foreach (int h in new[] { 0, 6, 12 }) foreach (int n in c) Keys(At(b, h), key + 12 + n, beat * 1.2f, .55f);
            }
            Melody(MajorScale, 24f, 0, bars, (t, n, l) => { Keys(t, n + 12, l * 2f, 1.2f); }, 9);
        }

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
