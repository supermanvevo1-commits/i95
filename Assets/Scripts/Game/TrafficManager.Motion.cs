using SurviveI95.Sim;
using SurviveI95.World;
using UnityEngine;

namespace SurviveI95.Game
{
    /// <summary>
    /// Traffic that moves like cars, not like models sliding along (7.2; reworked 2026-12-25). The wheels stay on the
    /// pavement and the body rides on them: it bounces over the road, dips its nose for the brakes, leans out of a lane
    /// change, and its driver's hands are never quite still. Every kind moves by its own sheet, and no two cars of a kind
    /// alike: some have worn-out shocks and keep bobbing, some sag under what's in the trunk. A trailer rides on its own
    /// springs, its front carried by the truck. The math is Sim/BodySprings.
    /// </summary>
    public partial class TrafficManager
    {
        /// <summary>Off = traffic sits rigid on the road, as before 7.2 (for before-and-after comparisons).</summary>
        public static bool BodyMotion = true;

        BodySprings.Kind SpringsOf(TrafficCar c)
        {
            var h = SheetOf(c.Def.id);
            float Or(float x, float or) => x > 0f ? x : or;
            bool heavy = c.Def.category == "freight" || c.Def.category == "recreation" && c.Def.id != "suv_boat";
            var k = new BodySprings.Kind
            {
                RollPerG = Or(h?.rollPerG ?? 0f, PlayerCar.RollPerG), DivePerG = Or(h?.divePerG ?? 0f, PlayerCar.DivePerG), SquatPerG = Or(h?.squatPerG ?? 0f, PlayerCar.SquatPerG),
                Hz = Or(h?.rideHz ?? 0f, 1.3f), Wheelbase = Or(h?.wheelbase ?? 0f, Mathf.Max(2.5f, c.Length * .6f)), Track = Mathf.Max(1.4f, c.Width * .85f)
            };
            // Soft, tall vehicles have further to go on their springs than low, stiff ones, and less to stop them.
            float soft = Mathf.InverseLerp(4.5f, 8.5f, k.RollPerG);
            k.Travel = heavy ? .09f : Mathf.Lerp(.055f, .11f, soft); k.Damping = heavy ? .24f : Mathf.Lerp(.34f, .2f, soft); k.Float = heavy ? 1.1f : Mathf.Lerp(.85f, 1.6f, soft);
            if (c.Police != null) return k; // looked after, unlike some
            int luck = Pick(c, 5) % 100;
            if (luck < 13) { k.Damping *= .5f; k.Hz *= .92f; }                              // shocks long gone: it bobs on and on
            else if (luck < 24 && !heavy) { k.Sag = 1.1f * 2.8f / k.Wheelbase; k.Hz *= .9f; } // loaded up: tail down, nose up
            else if (luck < 30 && !heavy) { k.Hz *= 1.25f; k.RollPerG *= .7f; k.Travel *= .75f; } // lowered on stiff springs: it jitters instead
            return k;
        }

        /// <summary>The driver's hands: the car wanders a few centimeters and its nose with it. Drawn only, too little to matter in a crash.</summary>
        void Hands(TrafficCar c, float facing, ref Vector3 pos, ref Quaternion rot)
        {
            float busy = Mathf.Clamp01(c.Speed / 15f) * (c.EyesDown ? 1.6f : 1.5f - Mathf.Clamp01(c.Traits.Attention)) * (c.Def.category == "freight" ? .7f : 1f);
            if (busy <= 0f) return;
            BodySprings.Hands(Sim.Clock, c.Phase, busy, out float off, out float rate);
            // Southbound cars point straight down the road in the simulation: their own drift turns the nose here.
            float turn = rate * 2.5f + (facing < 0f ? -Mathf.Clamp((c.Lateral - c.PrevLateral) / Time.fixedDeltaTime, -2f, 2f) : 0f);
            pos += rot * Vector3.right * off; rot *= Quaternion.Euler(0f, Mathf.Atan2(turn, Mathf.Max(8f, c.Speed)) * Mathf.Rad2Deg, 0f);
        }

        /// <summary>Works out the body's lean, dip and bounce for this frame and tilts the frame it's drawn in.</summary>
        void Lean(TrafficCar c, View v, RoutePath road, float s, float lat, float facing, float distance, ref Vector3 pos, ref Quaternion rot)
        {
            float dt = Time.deltaTime; var k = SpringsOf(c);
            if (dt > 0f)
            {
                // Sideways: the push of a lane change (how fast the sideways speed changes) and of the curve.
                float latVel = (c.Lateral - c.PrevLateral) / Time.fixedDeltaTime;
                // A jump sideways in one step isn't driving (a car placed, or its lane renumbered where one is added): skip it.
                if (Mathf.Abs(latVel) > 7f) latVel = v.LatVel;
                if (v.Fresh) { v.LatVel = Mathf.Abs(latVel) < 2f ? latVel : 0f; v.Fresh = false; } // just placed: no history yet
                float before = v.LatVel; v.LatVel = Mathf.Lerp(v.LatVel, latVel, 1f - Mathf.Exp(-dt * 6f));
                float ay = (v.LatVel - before) / dt + road.Curvature(s) * c.Speed * c.Speed;
                float grip = c.Def.category == "freight" || c.Def.category == "recreation" ? 4f : 8f; // no more than the tires hold
                if (Mathf.Abs(ay) > 2.5f && BigLean.Length < 1500) BigLean += System.FormattableString.Invariant($"{c.Def.id}#{c.Id} ay={ay:F1} latVel={latVel:F2} smooth={v.LatVel:F2} v={c.Speed:F0} change={c.ChangeTime:F1}/{c.ChangeDuration:F1}; ");
                ay = v.Push = BodySprings.Build(v.Push, Mathf.Clamp(ay, -grip, grip) * facing, dt); // a southbound car faces the other way: the road's right is its left
                float half = k.Wheelbase * .5f * facing;
                Under(road, s + half, lat, facing, k.Track, distance, out float front, out float across);
                Under(road, s - half, lat, facing, k.Track, distance, out float rear, out float acrossRear);
                v.Body.Step(k, ay, c.Accel, front, rear, (across + acrossRear) * .5f, dt);
                if (v.TrailerRoot != null)
                {
                    // The trailer leans after the truck, further, and takes the bumps where its own wheels are.
                    float axle = TrailerAxle(v), at = s + facing * (v.Set.HitchZ - axle);
                    v.TowPush = Mathf.Lerp(v.TowPush, ay, 1f - Mathf.Exp(-dt / .4f));
                    var t = k; t.RollPerG *= 1.15f; t.Track = Mathf.Max(1.6f, k.Track); t.Wheelbase = Mathf.Max(3f, axle); t.Sag = 0f;
                    Under(road, at, lat, facing, t.Track, distance, out float under, out float lean);
                    v.TowBody.Step(t, v.TowPush, 0f, under, under, lean, dt);
                }
                bodyPeaks.TryGetValue(c.Def.id, out var pk);
                bodyPeaks[c.Def.id] = new Vector4(Mathf.Max(pk.x, Mathf.Abs(v.Body.Roll)), Mathf.Max(pk.y, v.Body.Pitch), Mathf.Max(pk.z, -v.Body.Pitch), Mathf.Max(pk.w, Mathf.Abs(v.Body.Heave)));
            }
            rot *= Quaternion.Euler(v.Body.Pitch, 0f, v.Body.Roll); pos += Vector3.up * v.Body.Heave;
        }

        /// <summary>The pavement under an axle: its height, and how much higher the right wheel stands than the left. Close by it's
        /// also the very pavement you ride: the dip at a bridge end, a pier joint.</summary>
        static void Under(RoutePath road, float s, float lat, float facing, float track, float distance, out float height, out float across)
        {
            float right = BodySprings.Ground(s, lat + facing * track * .5f), left = BodySprings.Ground(s, lat - facing * track * .5f);
            height = (right + left) * .5f; across = right - left;
            if (distance < 90f) height += RoadSurface.Height(road, s, lat) * PlayerCar.RoadBody;
        }

        static float TrailerAxle(View v)
        {
            var axles = v.Set.Body?.TrailerAxles; if (axles == null || axles.Count == 0) return 6f;
            float z = 0f; foreach (var a in axles) z += a.At.z;
            return Mathf.Max(2f, -z / axles.Count);
        }

        /// <summary>Puts the wheels and the trailer where the road has them, whatever the body above is doing: the tilt the
        /// body was given is taken back out of them.</summary>
        void HoldToRoad(TrafficCar c, View v, bool moving)
        {
            if (v.Wheels == null && v.TrailerRoot == null) return;
            var tilt = moving ? Quaternion.Euler(v.Body.Pitch, 0f, v.Body.Roll) : Quaternion.identity;
            var back = Quaternion.Inverse(tilt); float lift = moving ? v.Body.Heave : 0f;
            var towTilt = Quaternion.identity; float towLift = 0f;
            if (v.TrailerRoot != null)
            {
                var swing = Quaternion.Euler(0f, v.SwingAngle, 0f); var hitch = new Vector3(0f, 0f, v.Set.HitchZ);
                if (moving)
                {
                    towLift = lift + (tilt * hitch).y; // its front rides on the truck
                    float pitch = Mathf.Atan2(v.TowBody.Heave - towLift, TrailerAxle(v)) * Mathf.Rad2Deg; // and its back on its own wheels
                    towTilt = Quaternion.Euler(pitch, 0f, v.TowBody.Roll);
                }
                v.TrailerRoot.localPosition = back * (hitch + Vector3.up * (towLift - lift)); v.TrailerRoot.localRotation = back * swing * towTilt;
            }
            if (v.Wheels == null || !v.Close) return;
            var towBack = Quaternion.Inverse(towTilt);
            foreach (var w in v.Wheels)
            {
                bool tow = w.at.parent == v.TrailerRoot && v.TrailerRoot != null; var undo = tow ? towBack : back;
                w.at.localPosition = undo * (w.home - Vector3.up * (tow ? towLift : lift));
                w.at.localRotation = undo * Quaternion.Euler(Mathf.Repeat(v.Rolled / w.radius * Mathf.Rad2Deg, 360f), 0f, 0f);
            }
        }

        /// <summary>For tests: the largest lean, pitch and bounce each nearby kind has shown since the last call.</summary>
        public static string BigLean = "";
        public string BodySpread()
        {
            if (BigLean.Length > 0) { var b = BigLean; BigLean = ""; return b; }
            var sb = new System.Text.StringBuilder();
            foreach (var kv in bodyPeaks) sb.Append(System.FormattableString.Invariant($"{kv.Key}: roll {kv.Value.x:F1} dive {kv.Value.y:F1} squat {kv.Value.z:F1} bounce {kv.Value.w * 100f:F1} cm | "));
            bodyPeaks.Clear();
            return sb.Length == 0 ? "no vehicles near" : sb.ToString();
        }
        readonly System.Collections.Generic.Dictionary<string, Vector4> bodyPeaks = new System.Collections.Generic.Dictionary<string, Vector4>();
    }
}
