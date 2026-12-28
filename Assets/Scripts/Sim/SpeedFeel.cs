using UnityEngine;

namespace SurviveI95.Sim
{
    /// <summary>What the car, the road and the driver's eyes are doing this frame.</summary>
    public struct FeelInput
    {
        public float Mph, Rpm, Load, LongAccel, Jolt; // Rpm and Load 0-1
        public int Gear; public bool Turbo, Chased, Stopped; // Stopped: standing at a gas station
        /// <summary>Eyes off the road (a mirror, the back window, the speedometer), 0-1.</summary>
        public float Look;
        /// <summary>Which way the head is turned: -1 left, 1 right.</summary>
        public float Side;
    }

    /// <summary>
    /// How speed feels to the Cannonballer (M10): numbers for the camera, the picture and the sound, with no scene objects.
    /// Every shake has a cause: the engine's revs, a gear going in, the turbo's push, a jolt from the pavement, the air off
    /// something you just missed. All of it grows with speed: nothing to speak of under 70, calm at 90, tense at 120, everything
    /// at 150. Looking away from the road at that speed is worse the faster you go and the longer you look.
    /// </summary>
    public class SpeedFeel
    {
        // ---- for the camera: meters and degrees, in the camera's own axes
        public Vector3 Move, Turn;
        /// <summary>Degrees wider.</summary>
        public float Fov;
        /// <summary>The shake while looking at something, as a share of the view's height: a zoomed-in mirror shakes as much on screen as the whole road does.</summary>
        public Vector2 LookShake;
        // ---- for the picture and the sound, 0-1
        public float Build, Strain, Boost, Tunnel, Heart, Breath, Hush, Comedown;
        /// <summary>Heartbeats a minute.</summary>
        public float Bpm = 70f;
        /// <summary>The needle's shiver, mph.</summary>
        public float Needle;
        // ---- things that just happened, for their sounds; read and cleared by whoever plays them
        public bool Shifted, TurboHit, BlewOff, Beat;
        public float LookedFor { get; private set; }

        float t, engine, road, beat, lookAt, accelSlow, lastHit = -9f, lastOff = -9f, lastBoost, hot, quietFor, fear; int gear; bool looking, landed;
        Vector3 at, atV, turn, turnV; float wide, wideV;

        /// <summary>How much of it there is at a speed.</summary>
        public static float At(float mph) => mph < 70f ? 0f : mph < 90f ? Mathf.Lerp(0f, .12f, (mph - 70f) / 20f) : mph < 120f ? Mathf.Lerp(.12f, .5f, (mph - 90f) / 30f) : mph < 150f ? Mathf.Lerp(.5f, 1f, (mph - 120f) / 30f) : 1f;

        // Smooth noise about -1 to 1; the phase is carried along, so a changing speed never makes it jump.
        static float N(float phase, float row) => Mathf.Clamp((Mathf.PerlinNoise(phase, row) - .5f) * 2.6f, -1f, 1f);
        static void Spring(ref float x, ref float v, float hz, float zeta, float h) { float w = 2f * Mathf.PI * hz; v += (-w * w * x - 2f * zeta * w * v) * h; x += v * h; }

        /// <summary>The air off something you just missed: side -1 on your left, 1 on your right; force 0-1.</summary>
        public void Miss(float side, float force)
        {
            force = Mathf.Clamp01(force); atV.x -= side * .55f * force; turnV.z += side * 42f * force; turnV.y -= side * 20f * force; turnV.x -= 12f * force;
            fear = Mathf.Max(fear, .35f + .45f * force);
        }

        public void Step(in FeelInput f, float dt)
        {
            if (dt <= 0f) return; dt = Mathf.Min(dt, .05f); t += dt;
            float up = At(f.Mph); Build = Mathf.MoveTowards(Build, up, dt / (up > Build ? .25f : .6f));

            // ---- the turbo: it needs revs and a foot down, and it takes a moment
            float want = f.Turbo ? f.Load * Mathf.Clamp01((f.Rpm - .2f) / .3f) : 0f;
            Boost = Mathf.MoveTowards(Boost, want, dt / (want > Boost ? .5f : .1f));
            if (lastBoost > .55f && f.Load < .15f && t - lastOff > .6f) { BlewOff = true; lastOff = t; lastBoost = 0f; }
            lastBoost = f.Load < .15f ? Mathf.MoveTowards(lastBoost, 0f, dt * 6f) : Mathf.Max(Boost, lastBoost - dt);
            // The shove is the car's own push arriving, felt where it really arrives.
            accelSlow = Mathf.Lerp(accelSlow, f.LongAccel, 1f - Mathf.Exp(-dt * 3.5f)); float jump = f.LongAccel - accelSlow;
            if (f.Mph > 35f && f.Load > .6f && jump > .9f && t - lastHit > 1.6f) { lastHit = t; TurboHit = f.Turbo; float k = Mathf.Clamp01(jump / 2.2f) * (f.Turbo ? 1f : .55f); atV.z -= .75f * k; turnV.x -= 22f * k; wideV += 34f * k; }
            // A gear going in: the pull lets go for a moment and the head nods.
            if (f.Gear != gear) { if (gear > 0 && f.Mph > 15f && f.Load > .3f) { bool higher = f.Gear > gear; float k = .35f + .65f * f.Rpm; atV.z += (higher ? .42f : -.3f) * k; turnV.x += (higher ? 17f : -12f) * k; Shifted = true; } gear = f.Gear; }
            if (f.Jolt > 8f) { float k = Mathf.Clamp01((f.Jolt - 6f) / 40f) * (.2f + .8f * Build); atV.y += .3f * k * dt * 60f * .5f; turnV.x += 5f * k * dt * 60f * .5f; }

            int n = Mathf.CeilToInt(dt * 240f); float h = dt / n;
            for (int i = 0; i < n; i++)
            {
                Spring(ref at.x, ref atV.x, 2.6f, .42f, h); Spring(ref at.y, ref atV.y, 5f, .4f, h); Spring(ref at.z, ref atV.z, 2.4f, .5f, h);
                Spring(ref turn.x, ref turnV.x, 3.2f, .42f, h); Spring(ref turn.y, ref turnV.y, 2.8f, .45f, h); Spring(ref turn.z, ref turnV.z, 2.6f, .4f, h); Spring(ref wide, ref wideV, 1.1f, .7f, h);
            }

            // ---- the engine in your chest, and the road and the air under it
            engine += dt * (13f + 13f * f.Rpm); road += dt * (7f + 9f * Build);
            float rev = f.Rpm * f.Rpm * (.3f + .7f * f.Load) * (.25f + .75f * Mathf.Clamp01(f.Mph / 90f)), air = Mathf.Pow(Build, 1.3f);
            Turn = turn + new Vector3(N(engine, .3f) * .075f * rev + N(road, 5.1f) * .2f * air, N(road, 9.7f) * .1f * air, N(engine, 3.9f) * .05f * rev + N(road, 13.3f) * .3f * air);
            Move = at + new Vector3(N(road, 17.1f) * .006f * air, N(engine, 21.7f) * .0018f * rev + N(road, 25.9f) * .011f * air, -Mathf.Clamp(f.LongAccel, -8f, 8f) * .006f * (.3f + .7f * Build));
            Fov = 7f * Build + wide;

            // ---- eyes off the road: it starts with a snap of the head and gets worse for as long as you look
            bool look = f.Look > .15f;
            if (look != looking) { looking = look; turnV.y += (look ? 1f : -1f) * f.Side * 26f * Build; turnV.x += (look ? 9f : -14f) * Build; }
            LookedFor = look ? LookedFor + dt : 0f;
            Strain = Mathf.MoveTowards(Strain, Mathf.Clamp01(f.Look) * Build * Mathf.Lerp(.55f, 1f, LookedFor / 1.8f), dt / .2f);
            lookAt += dt * (8f + 8f * Build); LookShake = new Vector2(N(lookAt, 31.3f), N(lookAt * 1.17f, 37.7f)) * (.021f * Strain);
            Needle = (N(engine * 1.1f, 41.9f) * .8f + N(road, 43.1f) * .5f) * (.25f * rev + 2.6f * air);

            // ---- the body
            fear = Mathf.MoveTowards(fear, 0f, dt / 5f);
            float scared = Mathf.Max(f.Chased ? .75f + .25f * Build : 0f, Mathf.Max(fear * (.3f + .7f * Build), Strain * .8f));
            hot = f.Mph > 100f ? Mathf.MoveTowards(hot, 1f, dt / 6f) : Mathf.MoveTowards(hot, 0f, dt / 150f);
            // The comedown: stand at a gas station after a run like that and the world goes away for a while.
            if (!f.Stopped) { landed = false; quietFor = 0f; }
            else if (!landed && hot > .5f) { landed = true; quietFor = 9f; hot = 0f; }
            quietFor = Mathf.Max(0f, quietFor - dt); Comedown = Mathf.MoveTowards(Comedown, quietFor > 0f ? 1f : 0f, dt / (quietFor > 0f ? .7f : 5f));
            float body = Mathf.Max(scared, Comedown * Mathf.Lerp(.35f, .8f, quietFor / 9f));
            Heart = Mathf.MoveTowards(Heart, body, dt / (body > Heart ? .5f : 3f)); Breath = Mathf.MoveTowards(Breath, body, dt / (body > Breath ? 1.2f : 4f));
            Bpm = Mathf.Lerp(Bpm, 72f + 78f * Heart, 1f - Mathf.Exp(-dt * .8f)); beat += dt * Bpm / 60f; if (beat >= 1f) { beat -= 1f; Beat = true; }

            Tunnel = Mathf.Clamp01(.75f * Build * Build + .3f * Strain + .12f * Heart * Mathf.Exp(-beat * 5f));
            Hush = Mathf.Clamp01((Build - .55f) / .45f);
        }
    }
}
