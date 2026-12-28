using System.Collections.Generic;
using SurviveI95.Sim;
using SurviveI95.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace SurviveI95.Game
{
    /// <summary>
    /// Motorcycles in traffic (7.5): they wear the player's own bike models, lean by the turn they're really making (in a
    /// steady turn tan(lean) = cornering g, as the player's bike does), roll into it no faster than that kind of bike flicks
    /// over, and put a foot down when traffic stops. When one goes down the rider is thrown, and slides and tumbles as the
    /// player's does; the simulation knows where the rider lies, so drivers behind brake and steer around them.
    /// </summary>
    public partial class TrafficManager
    {
        class BikeParts
        {
            public BikeKit Kit; public Transform Front, WheelF, WheelR, Rider; public MeshFilter RiderMesh;
            public readonly List<MeshRenderer> Pieces = new List<MeshRenderer>();
            public float Lean, LeanRate, LatVel, Ay, Hang, SpinF, SpinR, Heave, Peak, Side1, Side2, Side3, Seen; public int Samples; public bool Fresh = true, Stopped;
        }

        readonly Dictionary<string, BikeKit> kits = new Dictionary<string, BikeKit>();
        const float RiderNear = 130f, RiderFar = 175f; const int MostRiders = 6;

        /// <summary>The traffic set for a bike with its own model: that body and its lenses up close, the simple shape far off.</summary>
        TrafficModels.Set BikeSet(string id, TrafficModels.Set simple)
        {
            var kit = BikeKit.Load(id, root);
            if (kit == null) return simple;
            kits[id] = kit;
            return new TrafficModels.Set { Near = kit.Body, Far = simple.Far, SignalLeft = kit.SignalLeft, SignalRight = kit.SignalRight, Brake = kit.Brake, HighBeam = kit.Head };
        }

        void MakeBike(View v, string id)
        {
            if (!kits.TryGetValue(id, out var kit)) return;
            var b = v.Bike = new BikeParts { Kit = kit };
            Transform Piece(string name, Mesh mesh, Transform parent, Vector3 at)
            {
                var g = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)); g.transform.SetParent(parent, false); g.transform.localPosition = at;
                g.GetComponent<MeshFilter>().sharedMesh = mesh; b.Pieces.Add(g.GetComponent<MeshRenderer>());
                return g.transform;
            }
            b.Front = Piece("Front", kit.Front, v.Root.transform, kit.FrontAt);
            b.WheelF = Piece("WheelF", kit.WheelF, b.Front, kit.WheelFAt);
            b.WheelR = Piece("WheelR", kit.WheelR, v.Root.transform, kit.WheelRAt);
            b.Rider = Piece("Rider", kit.Rider, v.Root.transform, Vector3.zero);
            b.RiderMesh = b.Rider.GetComponent<MeshFilter>();
        }

        Material[] BikeLook(BikeKit kit, TrafficCar c) => kit.Look(c.PaintIndex % Paints.Length, Paints[c.PaintIndex % Paints.Length], c.Id * 7 + 3);

        void DressBike(View v, TrafficCar c)
        {
            var b = v.Bike; var look = BikeLook(b.Kit, c);
            v.Renderer.sharedMaterials = look; foreach (var r in b.Pieces) r.sharedMaterials = look;
            b.Lean = b.LeanRate = b.LatVel = b.Ay = b.Hang = b.Heave = b.Peak = b.Side1 = b.Side2 = b.Side3 = 0f; b.Samples = 0; b.Seen = -1f; b.Fresh = true; b.Stopped = false;
            b.RiderMesh.sharedMesh = b.Kit.Rider; b.Rider.gameObject.SetActive(c.DownAt < 0f);
            b.Front.localRotation = Quaternion.identity;
        }

        /// <summary>The bike's lean, its front end, wheels and rider this frame. The rotation given already holds a wobble or a fall.</summary>
        void RideBike(TrafficCar c, View v, RoutePath road, float s, float lat, float distance, ref Vector3 pos, ref Quaternion rot)
        {
            var b = v.Bike; float dt = Mathf.Min(Time.deltaTime, .05f);
            if (c.DownAt >= 0f)
            {
                float t = Sim.Clock - c.DownAt, fall = Mathf.Clamp01(t / .55f);
                rot *= Quaternion.Euler(0f, 0f, -b.Lean * (1f - fall)); // it falls from the lean it had
                pos += Vector3.up * Mathf.Sin(82f * fall * fall * Mathf.Deg2Rad) * .16f; // it lies on its fairing or tank, not on the tires' line
                // The simulation throws the rider on its next step; until then they're still on the bike.
                bool on = t < .034f; if (b.Rider.gameObject.activeSelf != on) b.Rider.gameObject.SetActive(on);
                return;
            }
            var h = SheetOf(c.Def.id); float wheelbase = h != null && h.wheelbase > 0f ? h.wheelbase : 1.5f;
            float facing = Mathf.Cos(c.Yaw) < 0f ? -1f : 1f; // a southbound bike faces the other way: the road's right is its left
            if (dt > 0f)
            {
                // The turn it's making: how its sideways speed changes, and the curve of the road.
                // The simulation now and then moves a vehicle a few centimetres sideways in one step (a lane that widens or is
                // renumbered, a car just placed). That isn't riding, so the middle one of the last three steps counts.
                if (b.Seen != Sim.Clock) { b.Seen = Sim.Clock; b.Side3 = b.Side2; b.Side2 = b.Side1; b.Side1 = (c.Lateral - c.PrevLateral) / Time.fixedDeltaTime; b.Samples++; }
                float latVel = Mathf.Max(Mathf.Min(b.Side1, b.Side2), Mathf.Min(Mathf.Max(b.Side1, b.Side2), b.Side3));
                if (b.Samples < 4) b.LatVel = latVel; // just come into sight: only the road's curve counts until there's a history
                const float Follow = 10f;
                b.Ay = (Follow * (latVel - b.LatVel) + road.Curvature(s) * c.Speed * c.Speed) * facing;
                b.LatVel = Mathf.Lerp(b.LatVel, latVel, 1f - Mathf.Exp(-dt * Follow));

                // As the player's bike: about 85% of the grip at most, or where its boards touch down.
                float most = Mathf.Min(h != null && h.maxLean > 0f ? h.maxLean : 45f, Mathf.Atan((h != null ? h.gripG : .9f) * .85f) * Mathf.Rad2Deg);
                float riding = Mathf.Clamp01((c.Speed - .8f) / 2.5f);
                float want = Mathf.Clamp(Mathf.Atan(b.Ay / 9.81f) * Mathf.Rad2Deg, -most, most) * riding - 3.2f * (1f - riding); // stopped, it rests on the left foot
                if (b.Fresh) { b.Lean = want; b.LeanRate = 0f; b.Fresh = false; }
                float w = b.Kit.Sport ? 11f : 7.5f, fastest = h != null && h.leanRate > 0f ? h.leanRate : 60f;
                for (int i = 0; i < 4; i++)
                {
                    float step = dt / 4f;
                    b.LeanRate = Mathf.Clamp(b.LeanRate + (w * w * (want - b.Lean) - 2f * w * b.LeanRate) * step, -fastest, fastest);
                    b.Lean += b.LeanRate * step;
                }
                if (Mathf.Abs(b.Lean) > Mathf.Abs(b.Peak)) b.Peak = b.Lean;
                if (Mathf.Abs(b.Ay) > 4f && BigBikeLean.Length < 3000) BigBikeLean += System.FormattableString.Invariant($"{(b.Kit.Sport ? "sport" : "cruiser")}#{c.Id} ay={b.Ay:F1} latVel={latVel:F2} smooth={b.LatVel:F2} v={c.Speed:F0} lane={c.Lane} change={c.ChangeTime:F1}/{c.ChangeDuration:F1} offset={c.Offset:F2}/{c.OffsetVelocity:F1} curve={road.Curvature(s) * c.Speed * c.Speed:F1}; ");

                b.SpinF = Mathf.Repeat(b.SpinF + c.Speed / b.Kit.RadiusF * Mathf.Rad2Deg * dt, 360f);
                b.SpinR = Mathf.Repeat(b.SpinR + c.Speed / b.Kit.RadiusR * Mathf.Rad2Deg * dt, 360f);
                float hang = b.Kit.Sport ? Mathf.Clamp01((Mathf.Abs(b.Lean) - 15f) / 20f) * Mathf.Sign(b.Lean) : 0f;
                b.Hang = Mathf.Lerp(b.Hang, hang, 1f - Mathf.Exp(-dt * 6f));
                float bump = distance < 90f && c.Speed > 1f ? (RoadSurface.Height(road, s + wheelbase * .5f, lat) + RoadSurface.Height(road, s - wheelbase * .5f, lat)) * .5f * PlayerCar.RoadBody : 0f;
                b.Heave = Mathf.Lerp(b.Heave, bump, 1f - Mathf.Exp(-dt * 14f));
            }
            rot *= Quaternion.Euler(0f, 0f, -b.Lean);
            pos += Vector3.up * b.Heave;
            float steer = Mathf.Clamp(Mathf.Atan(wheelbase * b.Ay / Mathf.Max(9f, c.Speed * c.Speed)) * Mathf.Rad2Deg, -25f, 25f);
            b.Front.localRotation = Quaternion.AngleAxis(steer, b.Kit.SteerAxis);
            b.WheelF.localRotation = Quaternion.Euler(b.SpinF, 0f, 0f); b.WheelR.localRotation = Quaternion.Euler(b.SpinR, 0f, 0f);
            b.Rider.localPosition = Vector3.right * b.Hang * .14f; b.Rider.localRotation = Quaternion.Euler(0f, 0f, -b.Hang * 9f);
            bool stopped = b.Stopped ? c.Speed < 2.2f : c.Speed < 1.4f; // a little apart, so a creeping jam doesn't make the foot flicker
            if (stopped != b.Stopped) { b.Stopped = stopped; b.RiderMesh.sharedMesh = stopped ? b.Kit.RiderStopped : b.Kit.Rider; }
            if (!b.Rider.gameObject.activeSelf) b.Rider.gameObject.SetActive(true);
        }

        // ---------------------------------------------------------------- riders thrown off

        int ridersOut;

        /// <summary>A rider on the road becomes a ragdoll once they're near enough to see: thrown from the bike as it goes down,
        /// or dropped where they lie when the player comes up on it later.</summary>
        void UpdateRider(RoadObject o, RoutePath road, float playerS)
        {
            float d = Mathf.Abs(o.S - playerS); var doll = o.View as RiderDoll;
            if (doll != null) { if (d > RiderFar) { doll.Remove(); o.View = null; ridersOut--; } return; }
            if (o.FromCar && o.Rider != null && d <= RiderNear && ridersOut < MostRiders)
            {
                doll = ThrowDriver(o, road); if (doll == null) return;
                doll.Root.transform.SetParent(root, true); doll.FollowGround(road, o.S); o.View = doll; o.Moved = false; ridersOut++; return;
            }
            if (d > RiderNear || ridersOut >= MostRiders || o.Rider == null || !kits.TryGetValue(o.Rider.Def.id, out var kit)) return;
            Vector3 fwd = road.Tangent(o.S), right = road.Right(o.S), at; Quaternion facing; Vector3 vel, spin;
            if (o.SpeedS > 2f && o.Rider.View is View v && v.Bike != null)
            {
                // Off the bike as it goes: up a little and over the side, rolling the way it fell.
                at = v.Bike.Rider.position; facing = v.Bike.Rider.rotation;
                float side = o.Rider.DownSide;
                vel = fwd * o.SpeedS + right * o.SpeedLat + Vector3.up * 1.5f; spin = -fwd * side * 2.4f + right * Mathf.Clamp(o.SpeedS * .14f, 1f, 4f);
            }
            else
            {
                facing = Quaternion.LookRotation(fwd, Vector3.up) * Quaternion.Euler(0f, o.Yaw * Mathf.Rad2Deg, o.Id % 2 == 0 ? 80f : -80f);
                at = road.Point(o.S, o.Lateral) + Vector3.up * .45f - facing * new Vector3(0f, .8f, 0f);
                vel = fwd * o.SpeedS; spin = Vector3.zero;
            }
            doll = RiderDoll.Throw(kit.Figure, at, facing, vel, spin, o.Rider.DownSide);
            doll.Root.transform.SetParent(root, true);
            var look = BikeLook(kit, o.Rider); foreach (var r in doll.Root.GetComponentsInChildren<MeshRenderer>(true)) r.sharedMaterials = look;
            doll.FollowGround(road, o.S);
            o.View = doll; o.Moved = false; ridersOut++;
        }

        /// <summary>The simulation and the ragdolls agree on where each rider is: hit by a car, the ragdoll is pushed; otherwise
        /// the ragdoll's slide is the one that counts, so drivers steer around the person you see.</summary>
        void SyncRiders()
        {
            RoutePath road = player.Path;
            foreach (var o in Sim.RoadObjects)
            {
                if (!(o.View is RiderDoll doll) || doll.Pelvis == null) continue;
                if (o.Moved) { o.Moved = false; if (o.FromCar) o.Up = 0f; doll.Kick(road.Tangent(o.S) * o.SpeedS + road.Right(o.S) * o.SpeedLat + Vector3.up * 1f); }
                if (doll.Asleep) { o.S = o.PrevS; o.Lateral = o.PrevLateral; o.SpeedS = o.SpeedLat = 0f; continue; }
                doll.FollowGround(road, o.S);
                doll.OnRoad(road, o.S, out float s, out float lat);
                var vel = doll.Pelvis.linearVelocity;
                if (o.FromCar) Carry(o, doll, s, lat);
                o.S = s; o.Lateral = lat; o.SpeedS = Vector3.Dot(vel, road.Tangent(s)); o.SpeedLat = Vector3.Dot(vel, road.Right(s));
            }
        }

        /// <summary>For tests: what bikes were doing when they cornered at over 0.4 g.</summary>
        public static string BigBikeLean = "";

        /// <summary>For tests: each traffic bike near the player, its lean against the turn it's making, and the riders thrown.</summary>
        public string BikeReport()
        {
            var sb = new System.Text.StringBuilder();
            foreach (var list in new[] { Sim.Cars, Sim.Oncoming })
                foreach (var c in list)
                    if (c.View is View v && v.Bike != null)
                    {
                        var b = v.Bike;
                        sb.Append(System.FormattableString.Invariant($"[{c.Def.id}#{c.Id} d={c.S - player.Sim.S:F0} {c.Speed * DriveSim.MetersPerSecondToMph:F0}mph lean={b.Lean:F1} turn={Mathf.Atan(b.Ay / 9.81f) * Mathf.Rad2Deg:F1} peak={b.Peak:F1} foot={(b.Stopped ? "down" : "up")}{(c.DownAt >= 0f ? " DOWN" : "")} rider={(b.Rider.gameObject.activeSelf ? "on" : "off")}] "));
                        b.Peak = 0f;
                    }
            foreach (var o in Sim.RoadObjects)
                if (o.Kind == RoadObjectKind.Rider)
                {
                    var p = o.View as RiderDoll;
                    sb.Append(System.FormattableString.Invariant($"(rider of #{o.Rider?.Id} d={o.S - player.Sim.S:F0} lat={o.Lateral:F1} {o.SpeedS * DriveSim.MetersPerSecondToMph:F0}mph, {(o.Rider != null ? o.S - o.Rider.S : 0f):F1} m from the bike{(p == null ? ", not drawn" : p.Pelvis == null ? ", gone" : System.FormattableString.Invariant($", hips {p.Pelvis.position.y - player.Path.Center(o.S).y:F2} m up{(p.Asleep ? ", still" : "")}"))}) "));
                }
            return sb.Length == 0 ? "no bikes near" : sb.ToString();
        }
    }
}
