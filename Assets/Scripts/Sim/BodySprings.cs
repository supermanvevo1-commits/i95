using UnityEngine;

namespace SurviveI95.Sim
{
    /// <summary>
    /// How a vehicle's body moves on its wheels: it leans out of a lane change, dips its nose under braking and squats as
    /// it pulls away, and rides up and down over the pavement, all on springs, so it overshoots a touch and settles.
    /// Seen from another car real motion is small, so it's shown larger than life (<see cref="Show"/>), but never further
    /// than the wheels have room to travel. Plain math with no scene objects; drawn by Game/TrafficManager.Motion.cs.
    /// </summary>
    public class BodySprings
    {
        /// <summary>How many times larger than life the lean, dive and bounce are drawn.</summary>
        public static float Show = 1.7f;

        /// <summary>What a vehicle is like: its sheet's figures (degrees per g, bounces a second), its size, its shocks,
        /// and how much of the road gets through to the body (Float).</summary>
        public struct Kind
        {
            public float RollPerG, DivePerG, SquatPerG, Hz, Damping, Wheelbase, Track, Travel, Sag, Float;
        }

        float roll, rollV, pitch, pitchV, heave, heaveV;
        /// <summary>Degrees, leaning left positive (a push to the right leans a body left).</summary>
        public float Roll { get; private set; }
        /// <summary>Degrees, nose down positive.</summary>
        public float Pitch { get; private set; }
        /// <summary>Meters above where it sits at rest.</summary>
        public float Heave { get; private set; }

        public void Reset() { roll = rollV = pitch = pitchV = heave = heaveV = 0f; Roll = Pitch = Heave = 0f; }

        /// <summary>One frame. ay and ax are the push to the vehicle's right and forward (m/s²); front and rear the pavement's
        /// height under each axle, across how much higher it is under the right wheels than the left (m).</summary>
        public void Step(in Kind k, float ay, float ax, float front, float rear, float across, float dt)
        {
            if (dt <= 0f) return;
            float g = Show / 9.81f, rollTo = Mathf.Clamp(ay * g * k.RollPerG, -12f, 12f) + Mathf.Atan2(across * k.Float, k.Track) * Mathf.Rad2Deg;
            float pitchTo = Mathf.Clamp(-ax * g * (ax < 0f ? k.DivePerG : k.SquatPerG), -4f, 8f) - Mathf.Atan2((front - rear) * k.Float, k.Wheelbase) * Mathf.Rad2Deg - k.Sag;
            float heaveTo = (front + rear) * .5f * k.Float;
            int n = Mathf.Clamp(Mathf.CeilToInt(dt * 120f), 1, 12); float h = Mathf.Min(dt, .1f) / n;
            for (int i = 0; i < n; i++)
            {
                Spring(ref roll, ref rollV, rollTo, k.Hz, k.Damping, h);
                Spring(ref pitch, ref pitchV, pitchTo, k.Hz + .1f, k.Damping, h);
                Spring(ref heave, ref heaveV, heaveTo, k.Hz + .2f, k.Damping, h);
            }
            Heave = Soft(heave, k.Travel * .7f);
            Pitch = Soft(pitch, Mathf.Atan2(k.Travel, k.Wheelbase * .5f) * Mathf.Rad2Deg);
            Roll = Soft(roll, Mathf.Atan2(k.Travel, k.Track * .5f) * Mathf.Rad2Deg);
        }

        /// <summary>A push builds up as the tires take it, over about a third of a second, never at once: a driver who flicks
        /// the wheel gets a quick lean, not a twitch. Give it the last push and where it's heading; it returns the next.</summary>
        public static float Build(float push, float to, float dt)
        {
            float next = Mathf.Lerp(push, to, 1f - Mathf.Exp(-dt / .16f)), most = 14f * dt; // m/s² more each second
            return push + Mathf.Clamp(next - push, -most, most);
        }

        /// <summary>Follows x closely while it's small and levels off at the limit, as a spring does toward its bump stop.</summary>
        static float Soft(float x, float limit) => limit * (float)System.Math.Tanh(x / limit);

        static void Spring(ref float x, ref float vel, float target, float hz, float damping, float h)
        {
            float w = 2f * Mathf.PI * hz;
            vel += (w * w * (target - x) - 2f * damping * w * vel) * h;
            x += vel * h;
        }

        // ---------------------------------------------------------------- the pavement, as far as it shows in a body

        /// <summary>Old Florida asphalt the way it moves cars (m): long swells, shorter waves, and every so often a sunken
        /// patch or a hump in one lane. The same place bounces every car that crosses it. The player's own car rides
        /// <see cref="World.RoadSurface"/>; this only adds what shows from outside.</summary>
        public static float Ground(float s, float lat)
        {
            float h = .03f * Wave(s / 14f, lat / 6f, 1) + .02f * Wave(s / 7.5f, lat / 2.4f, 2) + .008f * Wave(s / 3.6f, lat / 1.4f, 3);
            int cell = Mathf.FloorToInt(s / 60f), lane = Mathf.FloorToInt(lat / 3.66f);
            float pick = Hash(cell, lane, 4);
            if (pick < .45f)
            {
                float length = 5f + 6f * Hash(cell, lane, 5), at = (s / 60f - cell) * 60f - (2f + Hash(cell, lane, 6) * (56f - length));
                if (at > 0f && at < length)
                {
                    float deep = Mathf.Lerp(.02f, .05f, Hash(cell, lane, 7)) * (pick < .3f ? -1f : 1f), side = (lat / 3.66f - lane) * 2f - 1f; // deeper on one side
                    h += deep * Mathf.Sin(Mathf.PI * at / length) * (1f + .7f * side * (Hash(cell, lane, 8) * 2f - 1f));
                }
            }
            return h;
        }

        /// <summary>Smooth random hills between -1 and 1, one to a unit.</summary>
        static float Wave(float x, float y, int seed)
        {
            int i = Mathf.FloorToInt(x), j = Mathf.FloorToInt(y); float u = x - i, v = y - j; u = u * u * (3f - 2f * u); v = v * v * (3f - 2f * v);
            return Mathf.Lerp(Mathf.Lerp(Hash(i, j, seed), Hash(i + 1, j, seed), u), Mathf.Lerp(Hash(i, j + 1, seed), Hash(i + 1, j + 1, seed), u), v) * 2f - 1f;
        }

        static float Hash(int i, int j, int seed)
        {
            unchecked
            {
                uint h = (uint)i * 374761393u + (uint)j * 668265263u + (uint)seed * 2246822519u;
                h = (h ^ h >> 13) * 1274126177u; h ^= h >> 16;
                return (h & 0xffffff) / 16777215f;
            }
        }

        /// <summary>The small corrections every driver makes at the wheel: how far off its line a car is now (m), and how fast
        /// that's changing (m/s). Busier hands move it more.</summary>
        public static void Hands(float clock, float phase, float busy, out float off, out float rate)
        {
            float a = clock * 1.45f + phase * 3.1f, b = clock * 2.6f + phase * 7.7f;
            off = busy * (.055f * Mathf.Sin(a) + .02f * Mathf.Sin(b));
            rate = busy * (.055f * 1.45f * Mathf.Cos(a) + .02f * 2.6f * Mathf.Cos(b));
        }
    }
}
