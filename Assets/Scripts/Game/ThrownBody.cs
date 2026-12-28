using System.Collections.Generic;
using SurviveI95.Sim;
using SurviveI95.World;
using UnityEngine;

namespace SurviveI95.Game
{
    /// <summary>
    /// Somebody thrown through a windshield (7.6): the ragdoll that carries a fallen motorcyclist (RiderDoll), unseen, with a
    /// person's real body following it. Here are the pieces the player's driver and traffic's share: how the body starts out
    /// sitting, the glass, and the solid shapes of cars, poles and piers for it to land on.
    /// </summary>
    public static class ThrownBody
    {
        /// <summary>Sits a person the way the ragdoll's figure sits, so arms and legs go on from where they were. Only the angles matter: Follow sets the place.</summary>
        public static void SitAs(Person p, GameObject figure)
        {
            Vector3 At(string n) { var t = figure.transform.Find(n); return t != null ? t.localPosition : Vector3.zero; }
            Vector3 End(string n, float length) { var t = figure.transform.Find(n); var f = t != null ? t.GetComponent<MeshFilter>() : null; return At(n) + (f != null ? f.sharedMesh.bounds.center.normalized : Vector3.down) * length; }
            var hips = (At("Rider_Thigh_L") + At("Rider_Thigh_R")) / 2f; var neck = (At("Rider_UpperArm_L") + At("Rider_UpperArm_R")) / 2f - hips; float lean = Mathf.Atan2(neck.z, neck.y) * Mathf.Rad2Deg;
            p.Torso(hips, false, Quaternion.Euler(lean * .6f, 0f, 0f), Quaternion.Euler(lean, 0f, 0f), Quaternion.identity);
            for (int i = 0; i < 2; i++)
            {
                string q = i == 0 ? "_L" : "_R"; float s = i == 0 ? -1f : 1f;
                var knee = At("Rider_Shin" + q); var ankle = End("Rider_Shin" + q, .40f); p.Leg(i, ankle, knee - (hips + ankle) / 2f, new Vector3(s * .1f, -.2f, 1f), new Vector3(0f, 1f, .2f));
                var elbow = At("Rider_Forearm" + q); var wrist = End("Rider_Forearm" + q, .26f); var along = (wrist - elbow).normalized;
                p.Arm(i, new Person.Hand { Wrist = wrist, Fingers = along, Palm = Vector3.Cross(along, Vector3.right * s).normalized * s, Grip = Person.Grip.Relaxed }, elbow - (At("Rider_UpperArm" + q) + wrist) / 2f);
            }
        }

        /// <summary>Puts a person over a ragdoll just thrown: from now on Person.Follow carries them.</summary>
        public static void Wear(Person p, RiderDoll doll, GameObject figure)
        {
            p.transform.SetPositionAndRotation(doll.Root.transform.position, doll.Root.transform.rotation); SitAs(p, figure);
            doll.Unseen(); p.HideHead(false); p.StartFollowing(doll); p.Face("blink_l", 1f); p.Face("blink_r", 1f); p.Face("open", .35f);
        }

        /// <summary>Where the ragdoll's root goes so that its hips are here.</summary>
        public static Vector3 RootFor(GameObject figure, Vector3 hips, Quaternion facing) { var t = figure.transform.Find("Rider_Pelvis"); return hips - facing * (t != null ? t.localPosition : Vector3.up * .8f); }

        /// <summary>They go out head first, bent forward by the stop.</summary>
        public static readonly Quaternion HeadFirst = Quaternion.Euler(48f, 0f, 0f);
        /// <summary>Head over heels, more the faster they went.</summary>
        public static Vector3 Tumble(Vector3 right, Vector3 forward, float speed, float side) => right * Mathf.Clamp(speed * .17f, 1.5f, 5f) + forward * side * .9f;

        // ---------------------------------------------------------------- glass
        static Material bits, cracked;

        /// <summary>The windshield's pieces, flying on with the body.</summary>
        public static void Burst(Vector3 at, Vector3 velocity, Quaternion facing)
        {
            if (bits == null) { bits = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "GlassBits" }; bits.SetColor("_BaseColor", new Color(.72f, .82f, .82f)); bits.SetFloat("_Smoothness", .95f); }
            var g = new GameObject("GlassBurst"); g.transform.SetPositionAndRotation(at, facing); var ps = g.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = false; main.simulationSpace = ParticleSystemSimulationSpace.World; main.startLifetime = new ParticleSystem.MinMaxCurve(.7f, 1.6f); main.startSize = new ParticleSystem.MinMaxCurve(.008f, .034f); main.gravityModifier = 1f; main.maxParticles = 260; main.startRotation3D = true;
            var em = ps.emission; em.enabled = false; var sh = ps.shape; sh.enabled = false;
            var r = g.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Mesh; r.mesh = Bit(); r.sharedMaterial = bits; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
            for (int i = 0; i < 220; i++)
            {
                var from = facing * new Vector3(Random.Range(-.5f, .5f), Random.Range(-.2f, .25f), Random.Range(-.15f, .15f));
                ps.Emit(new ParticleSystem.EmitParams { position = at + from, velocity = velocity * Random.Range(.55f, 1.02f) + from * 3f + Random.insideUnitSphere * 2.2f, rotation3D = Random.insideUnitSphere * 180f, angularVelocity3D = Random.insideUnitSphere * 700f }, 1);
            }
            Object.Destroy(g, 2.5f);
        }

        static Mesh bit;
        static Mesh Bit()
        {
            if (bit != null) return bit; bit = new Mesh { name = "GlassBit" };
            var a = new Vector3(-.5f, -.12f, -.4f); var b = new Vector3(.5f, -.12f, -.2f); var c = new Vector3(0f, -.12f, .5f); var up = Vector3.up * .24f;
            bit.vertices = new[] { a, b, c, a + up, b + up, c + up }; bit.triangles = new[] { 0, 1, 2, 3, 5, 4, 0, 3, 1, 1, 3, 4, 1, 4, 2, 2, 4, 5, 2, 5, 0, 0, 5, 3 }; bit.RecalculateNormals(); return bit;
        }

        /// <summary>What's left of the windshield: laminated glass gone white with cracks running out from the hole. The hole's
        /// middle is the picture's middle, and the picture is 1.7 m wide.</summary>
        public const float CrackSize = 1.7f;
        public static Material Cracked()
        {
            if (cracked != null) return cracked;
            const int N = 512; var px = new Color[N * N]; var dice = new System.Random(5); float R(float a, float b) => a + (float)dice.NextDouble() * (b - a);
            var w = new float[N * N]; void Dot(float x, float y, float v) { int i = (int)x, j = (int)y; if (i >= 0 && j >= 0 && i < N && j < N) w[j * N + i] = Mathf.Max(w[j * N + i], v); }
            for (int k = 0; k < 46; k++) // cracks running out, wandering a little and forking
            {
                float a = k / 46f * Mathf.PI * 2f + R(-.05f, .05f), reach = R(.32f, .72f) * N, turn = 0f; for (float d = .15f * N; d < reach; d += .5f) { turn = Mathf.Clamp(turn + R(-.004f, .004f), -.12f, .12f); float v = Mathf.Lerp(.95f, .3f, d / reach), x = N / 2f + Mathf.Cos(a + turn) * d, y = N / 2f + Mathf.Sin(a + turn) * d; Dot(x, y, v); Dot(x + 1f, y, v * .6f); }
            }
            for (int ring = 0; ring < 9; ring++) // and the rings between them, in short straight pieces
            {
                float d = (.2f + ring * .032f + R(-.008f, .008f)) * N; for (int k = 0; k < 46; k++) { if (dice.NextDouble() < ring * .08f) continue; float a0 = k / 46f * Mathf.PI * 2f, a1 = (k + 1) / 46f * Mathf.PI * 2f, d0 = d + R(-5f, 5f), d1 = d + R(-5f, 5f); for (float t = 0f; t < 1f; t += .02f) { var p = Vector2.Lerp(new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * d0, new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * d1, t); Dot(N / 2f + p.x, N / 2f + p.y, .7f); } }
            }
            for (int j = 0; j < N; j++) for (int i = 0; i < N; i++)
            {
                float d = Mathf.Sqrt((i - N / 2f) * (i - N / 2f) + (j - N / 2f) * (j - N / 2f)) / N, white = Mathf.Max(w[j * N + i], Mathf.Clamp01((.34f - d) / .16f) * R(.25f, .75f)); // crushed white near the hole
                px[j * N + i] = Color.Lerp(new Color(.03f, .045f, .05f, .5f), new Color(.80f, .86f, .86f, .95f), white);
            }
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = "CrackedGlass", wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 }; tex.SetPixels(px); tex.Apply();
            cracked = new Material(TrafficBody.ClearGlass()) { name = "CrackedGlass" }; cracked.SetTexture("_BaseMap", tex); cracked.SetColor("_BaseColor", Color.white); cracked.SetFloat("_Smoothness", .6f); cracked.SetFloat("_Cull", 0f); return cracked;
        }

        /// <summary>The ragged edge of the hole, as a share of its size, by the angle round it.</summary>
        public static float Ragged(float angle) => 1f + .16f * Mathf.Sin(angle * 3f + 1f) + .12f * Mathf.Sin(angle * 7f + 2.4f) + .07f * Mathf.Sin(angle * 13f);

        // ---------------------------------------------------------------- what a body can land on
        class Solid { public GameObject G; public Rigidbody Body; public BoxCollider Low; public MeshCollider Cab; public object Of; public bool Fresh, Seen; }
        static readonly List<Solid> solids = new List<Solid>(); static readonly List<RiderDoll> known = new List<RiderDoll>();
        const float Reach = 24f;

        /// <summary>Vehicles near somebody thrown from a car become solid to them: a body to the windows, and a cabin. Called every physics step.</summary>
        public static void Solids(IReadOnlyList<RiderDoll> dolls, PlayerCar player, TrafficSim traffic, Transform root)
        {
            solids.RemoveAll(s => s.G == null); foreach (var s in solids) s.Seen = false; bool changed = known.Count != dolls.Count; for (int i = 0; i < dolls.Count && !changed; i++) changed = known[i] != dolls[i];
            var road = player.Path;
            if (dolls.Count > 0)
            {
                bool Near(Vector3 at, float half) { foreach (var d in dolls) if (d.Pelvis != null && !d.Asleep && (d.Pelvis.position - at).sqrMagnitude < (Reach + half) * (Reach + half)) return true; return false; }
                foreach (var c in traffic.Cars)
                {
                    var at = road.Point(c.S, c.Lateral); if (!Near(at, c.Length / 2f)) continue; float high = VehicleShape.Height(c.Def); bool bike = c.Def.category == "motorcycle";
                    bool box = high > 2.4f; float belt = c.Def.id == "convertible" ? high * .66f : high * .64f, back = c.Def.id.Contains("pickup") ? -c.Length * .16f : c.Def.id == "suv" || c.Def.id == "minivan" || c.Def.id == "hatchback" || c.Def.id == "station_wagon" ? -c.Length * .44f : -c.Length * .3f;
                    changed |= Put(c, at, Quaternion.LookRotation(road.Tangent(c.S), Vector3.up) * Quaternion.Euler(0f, c.Yaw * Mathf.Rad2Deg, 0f), c.Length, c.Width, box ? high : bike ? .9f : belt, box || bike || c.Def.id == "convertible" ? 0f : high, c.Length * .1f, back, root);
                }
                var sim = player.Sim; if (!sim.IsBike && Near(player.transform.position, 3f)) changed |= Put(player, player.transform.position, player.transform.rotation, sim.HalfLength * 2f, sim.HalfWidth * 2f, sim.Rig != null ? 3f : .95f, sim.Rig != null ? 0f : 1.45f, .4f, -1.4f, root);
            }
            foreach (var s in solids) if (!s.Seen && s.G.activeSelf) { s.G.SetActive(false); s.Of = null; }
            if (!changed) return;
            known.Clear(); known.AddRange(dolls);
            foreach (var s in solids) if (s.G.activeSelf) RiderDoll.Meet(s.Low, s.Cab, s.Of);
        }

        static Mesh cabin; static PhysicsMaterial paint;
        /// <summary>A car's cabin, one unit each way: sloped glass ahead and behind and a rounded-off roof, so a body goes over it instead of stopping on it.</summary>
        static Mesh Cabin()
        {
            if (cabin != null) return cabin; paint = new PhysicsMaterial("CarPaint") { dynamicFriction = .12f, staticFriction = .12f, bounciness = .05f, frictionCombine = PhysicsMaterialCombine.Minimum }; cabin = new Mesh { name = "CabinSolid" };
            var v = new List<Vector3>(); foreach (var (y, z, x) in new[] { (0f, .5f, .5f), (.82f, .24f, .4f), (1f, .04f, .3f), (.96f, -.16f, .32f), (.8f, -.28f, .4f), (0f, -.5f, .5f) }) { v.Add(new Vector3(-x, y, z)); v.Add(new Vector3(x, y, z)); }
            var t = new List<int>(); for (int i = 0; i < 6; i++) { int a = i * 2, b = (i + 1) % 6 * 2; t.AddRange(new[] { a, a + 1, b, a + 1, b + 1, b }); } for (int i = 1; i < 5; i++) t.AddRange(new[] { 0, i * 2, i * 2 + 2, 1, i * 2 + 3, i * 2 + 1 });
            cabin.SetVertices(v); cabin.SetTriangles(t, 0); cabin.RecalculateBounds(); return cabin;
        }

        static bool Put(object of, Vector3 at, Quaternion turn, float length, float width, float belt, float roof, float front, float back, Transform root)
        {
            var s = solids.Find(x => x.Of == of); bool fresh = s == null;
            if (fresh)
            {
                s = solids.Find(x => x.Of == null);
                if (s == null) { s = new Solid { G = new GameObject("CarSolid") }; s.G.transform.SetParent(root, false); s.Body = s.G.AddComponent<Rigidbody>(); s.Body.isKinematic = true; s.Low = s.G.AddComponent<BoxCollider>(); var top = new GameObject("Cab"); top.transform.SetParent(s.G.transform, false); s.Cab = top.AddComponent<MeshCollider>(); s.Cab.convex = true; s.Cab.sharedMesh = Cabin(); s.Low.sharedMaterial = s.Cab.sharedMaterial = paint; solids.Add(s); }
                s.Of = of; const float Under = .4f; // whoever lies in the road goes under it, and the simulation says what that does
                s.Low.center = new Vector3(0f, (Under + belt) / 2f, 0f); s.Low.size = new Vector3(width * .94f, belt - Under, length * .97f);
                s.Cab.enabled = roof > 0f; if (roof > 0f) { s.Cab.transform.localPosition = new Vector3(0f, belt, (front + back) / 2f); s.Cab.transform.localScale = new Vector3(width * .8f, roof - belt, front - back + .9f); }
                s.G.transform.SetPositionAndRotation(at, turn); s.G.SetActive(true); s.Body.position = at; s.Body.rotation = turn;
            }
            else { s.Body.MovePosition(at); s.Body.MoveRotation(turn); }
            s.Seen = true; return fresh;
        }

        /// <summary>Poles, trees and bridge piers around here, for somebody thrown at them. They go when the body does.</summary>
        public static void Standing(RoutePath road, float s, Transform root)
        {
            foreach (var o in road.Obstacles)
            {
                if (o.s < s - 30f || o.s > s + 90f || o.kind == "post" || Mathf.Abs(o.lat) > 60f) continue;
                var g = new GameObject("Standing_" + o.kind); g.transform.SetPositionAndRotation(road.Point(o.s, o.lat), Quaternion.LookRotation(road.Tangent(Mathf.Clamp(o.s, 1f, road.Length - 1f)), Vector3.up)); g.transform.SetParent(root, true);
                var b = g.AddComponent<BoxCollider>(); b.size = new Vector3(o.halfLat * 2f, 6f, o.halfS * 2f); b.center = Vector3.up * 2.5f;
            }
        }
    }
}
