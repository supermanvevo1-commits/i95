using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace SurviveI95.Game
{
    /// <summary>Something that can be shown on the dashboard's screen: the phone's map, directions, a message.</summary>
    public interface IDashPage
    {
        /// <summary>When two pages want the screen, the higher one has it.</summary>
        int Priority { get; }
        bool Wants { get; }
        void Draw(DashPaint p, Rect area);
    }

    /// <summary>What the radio draws: alone it has the whole screen; under a page it keeps a strip along the bottom; the list of stations covers everything while it's held open.</summary>
    public interface IDashRadio
    {
        bool ListOpen { get; }
        void DrawFull(DashPaint p, Rect area);
        void DrawStrip(DashPaint p, Rect area);
        void DrawList(DashPaint p, Rect area);
    }

    /// <summary>
    /// The screen in the middle of the dashboard (M7d), shared by the radio and the phone. Every car already has a dead one in its
    /// model, so a live picture is laid a hair in front of it; the knobs beside it turn. Bikes have none. A hard crash breaks it,
    /// and a repair mends it: the knobs still work the radio, but there is nothing to look at.
    /// </summary>
    public class DashScreen : MonoBehaviour
    {
        /// <summary>One turning knob: where it is from the driver's eye, how big, whether it's the volume or the air conditioning's fan, and which way its panel faces when that isn't the screen's way.</summary>
        class KnobSpot { public Vector3 At; public float Radius, Depth, Yaw; public bool Volume, Fan; public float Lean = -99f; }
        /// <summary>
        /// A car's screen, measured on its model from the driver's eye (x to the right, y up, z ahead, in metres), so it stays put if
        /// a model is moved. Lean is how far the face tips back, in degrees.
        /// </summary>
        class Spot { public Vector3 At; public float Lean, Wide, Tall; public int Across; public Vector2[] Glass; public KnobSpot[] Knobs = new KnobSpot[0]; }

        static readonly Dictionary<string, Spot> Spots = new Dictionary<string, Spot>
        {
            ["sport_sedan"] = new Spot { At = new Vector3(.3856f, -.3020f, .7440f), Lean = 18.3f, Wide = .212f, Tall = .116f, Across = 704, Glass = new[] { new Vector2(-.1435f, -.0635f), new Vector2(-.1140f, .0580f), new Vector2(-.1010f, .0725f), new Vector2(.1010f, .0725f), new Vector2(.1140f, .0580f), new Vector2(.1435f, -.0635f) }, Knobs = new[] { new KnobSpot { At = new Vector3(.2716f, -.4200f, .7120f), Radius = .015f, Depth = .016f, Volume = true }, new KnobSpot { At = new Vector3(.4996f, -.4200f, .7120f), Radius = .015f, Depth = .016f, Fan = true } } },
            ["muscle"] = new Spot { At = new Vector3(.3670f, -.3255f, .7385f), Lean = 16.8f, Wide = .150f, Tall = .084f, Across = 640, Knobs = new[] { new KnobSpot { At = new Vector3(.2695f, -.3950f, .6700f), Radius = .0145f, Depth = .016f, Volume = true }, new KnobSpot { At = new Vector3(.4645f, -.3950f, .6700f), Radius = .0145f, Depth = .016f }, new KnobSpot { At = new Vector3(.3670f, -.4300f, .6640f), Radius = .0165f, Depth = .016f, Fan = true } } },
            ["pickup"] = new Spot { At = new Vector3(.5160f, -.3780f, .7960f), Lean = 24.2f, Wide = .142f, Tall = .188f, Across = 560, Knobs = new[] { new KnobSpot { At = new Vector3(.3860f, -.5620f, .7320f), Radius = .0215f, Depth = .016f, Volume = true }, new KnobSpot { At = new Vector3(.6410f, -.5620f, .7280f), Radius = .0215f, Depth = .016f }, new KnobSpot { At = new Vector3(.5560f, -.5660f, .7290f), Radius = .0205f, Depth = .016f, Fan = true } } },
            ["semi"] = new Spot { At = new Vector3(.9240f, -.4500f, .7760f), Lean = 0f, Wide = .260f, Tall = .162f, Across = 704, Knobs = new[] { new KnobSpot { At = new Vector3(.4000f, -.5120f, .6440f), Radius = .017f, Depth = .020f, Volume = true, Yaw = -17f }, new KnobSpot { At = new Vector3(.5600f, -.5120f, .6940f), Radius = .017f, Depth = .020f, Yaw = -17f }, new KnobSpot { At = new Vector3(.4800f, -.5120f, .6690f), Radius = .017f, Depth = .020f, Fan = true, Yaw = -17f } } }, // on the panel by the wheel: the screen itself is past arm's reach
        };

        PlayerCar car; readonly List<IDashPage> pages = new List<IDashPage>(); string fittedFor; Transform holder; Material glow, black; readonly List<(Transform t, int kind)> knobs = new List<(Transform, int)>(); readonly Vector3[] knobAt = new Vector3[3], knobInto = new Vector3[3]; readonly float[] turned = new float[3], turnTo = new float[3], knobSize = new float[3]; float redrawAt; int impacts, repairs;

        /// <summary>The radio's part of the screen.</summary>
        public IDashRadio Radio;
        /// <summary>The picture itself, or null in a car without a screen.</summary>
        public DashPaint Paint { get; private set; }
        /// <summary>This car has a screen in its dashboard.</summary>
        public bool Has { get; private set; }
        /// <summary>Smashed in a crash: nothing to see until the car is repaired.</summary>
        public bool Broken { get; private set; }
        /// <summary>The middle of the screen in car space, for the eyes. Without a screen: about where a radio would be.</summary>
        public Vector3 ScreenAt { get; private set; }
        /// <summary>The volume and station knobs in car space, for the hand.</summary>
        public Vector3 VolumeKnob => knobAt[Volume];
        public Vector3 TuneKnob => knobAt[Tune];
        /// <summary>The air conditioning's fan knob.</summary>
        public Vector3 FanKnob => knobAt[Fan];
        /// <summary>Which knob, for the hand: where its face is, the way it is pressed (both in car space), how far it is turned now (degrees, clockwise as the driver sees it) and how wide it is.</summary>
        public const int Tune = 0, Volume = 1, Fan = 2;
        public Vector3 KnobAt(int kind) => knobAt[kind]; public Vector3 KnobInto(int kind) => knobInto[kind]; public float KnobTurned(int kind) => turned[kind]; public float KnobRadius(int kind) => knobSize[kind];
        /// <summary>A point in the car as it stands now, leaning with it.</summary>
        public Vector3 InWorld(Vector3 at) => car.IsRig && car.RigBody != null ? car.RigBody.TransformPoint(at) : car.BodySpace.MultiplyPoint3x4(at);
        /// <summary>The way the dashboard faces there, in car space.</summary>
        public Vector3 Facing { get; private set; } = Vector3.back;
        /// <summary>The page on the screen now, or null when the radio has it to itself.</summary>
        public IDashPage Showing { get; private set; }

        public void Init(PlayerCar owner) { car = owner; impacts = car.Sim.ImpactCount; repairs = car.Sim.RepairCount; DashPaint.Bold = car.hudFontBold; DashPaint.Medium = car.hudFontMedium; }
        public void Add(IDashPage page) { if (page != null && !pages.Contains(page)) { pages.Add(page); redrawAt = 0f; } }
        public void Remove(IDashPage page) { pages.Remove(page); redrawAt = 0f; }
        /// <summary>Something on it changed: draw it again on this frame rather than the next turn.</summary>
        public void Dirty() => redrawAt = 0f;
        /// <summary>For tests.</summary>
        public void Break(bool on) { Broken = on; redrawAt = 0f; }

        void Update()
        {
            if (car == null || car.Sim == null) return;
            Fit(); Wear(); if (!Has) { Showing = null; return; }
            var top = pages.Where(p => p.Wants).OrderByDescending(p => p.Priority).FirstOrDefault(); if (top != Showing) { Showing = top; redrawAt = 0f; }
            // Ten times a second is as smooth as these screens are, and nobody can read one from outside the car.
            if (Time.unscaledTime >= redrawAt) { redrawAt = Time.unscaledTime + (car.Cockpit ? .1f : .5f); Draw(); }
            float bright = Mathf.Lerp(1f, .5f, car.Night); glow.SetColor("_BaseColor", new Color(bright, bright, bright)); // dimmed after dark, as they do themselves
            float ease = 1f - Mathf.Exp(-Time.deltaTime * 14f); for (int i = 0; i < 3; i++) turned[i] = Mathf.Lerp(turned[i], turnTo[i], ease);
            foreach (var (t, kind) in knobs) if (t != null) t.localRotation = Quaternion.Euler(0f, 0f, -turned[kind]);
        }

        /// <summary>Where the knobs point: the volume from 0 to 1 over most of a turn, and the station knob a click per station.</summary>
        public void Turn(float volume, int clicks) { turnTo[Volume] = -135f + 270f * Mathf.Clamp01(volume); turnTo[Tune] = clicks * 30f; }
        /// <summary>The fan knob: off points down to the left, full down to the right.</summary>
        public void TurnFan(float share) => turnTo[Fan] = -120f + 240f * Mathf.Clamp01(share);

        void Wear()
        {
            var sim = car.Sim; if (sim.RepairCount != repairs) { repairs = sim.RepairCount; if (Broken) Break(false); }
            if (sim.ImpactCount != impacts) { impacts = sim.ImpactCount; if (!Broken && (sim.LastImpact > 20f || sim.Disabled)) Break(true); } // about 45 mph into something solid
        }

        // ---------------------------------------------------------------- fitting it to the car
        void Fit()
        {
            string want = car.Sim.IsBike ? "#bike" : car.VehicleId; if (want == fittedFor && (holder != null || !Has)) return;
            fittedFor = want; if (holder != null) Destroy(holder.gameObject); holder = null; knobs.Clear(); Paint?.Dispose(); Paint = null; Has = false; Broken = false; impacts = car.Sim.ImpactCount;
            ScreenAt = car.Eye + new Vector3(.38f, -.32f, .72f); Facing = Vector3.back; for (int i = 0; i < 3; i++) { knobInto[i] = Vector3.forward; knobSize[i] = .015f; } knobAt[Volume] = ScreenAt + new Vector3(-.09f, -.05f, -.02f); knobAt[Tune] = ScreenAt + new Vector3(.09f, -.05f, -.02f); knobAt[Fan] = ScreenAt + new Vector3(0f, -.13f, -.02f);
            if (car.Sim.IsBike) return;
            if (!Spots.TryGetValue(want, out var spot)) spot = FamilySedan(); if (spot == null) return;
            var lean = Quaternion.Euler(spot.Lean, 0f, 0f); Facing = lean * Vector3.back; for (int i = 0; i < 3; i++) knobInto[i] = -Facing; ScreenAt = car.Eye + spot.At; Has = true;
            holder = new GameObject("DashScreen").transform; Seat(holder, ScreenAt, lean);
            Paint = new DashPaint("DashScreen", spot.Across, Mathf.RoundToInt(spot.Across * spot.Tall / spot.Wide / 2f) * 2);
            if (glow == null) { var unlit = Shader.Find("Universal Render Pipeline/Unlit"); glow = new Material(unlit); black = new Material(unlit); black.SetColor("_BaseColor", new Color(.006f, .006f, .007f)); }
            glow.SetTexture("_BaseMap", Paint.Texture);
            float w = spot.Wide * .5f, h = spot.Tall * .5f;
            // The dark glass around the picture, where the model's own picture would show past the edges.
            Piece("Glass", spot.Glass ?? new[] { new Vector2(-w - .003f, -h - .003f), new Vector2(-w - .003f, h + .003f), new Vector2(w + .003f, h + .003f), new Vector2(w + .003f, -h - .003f) }, black, 0f, w, h);
            Piece("Picture", new[] { new Vector2(-w, -h), new Vector2(-w, h), new Vector2(w, h), new Vector2(w, -h) }, glow, -.0045f, w, h); // this far from the start of the map a point is only good to about 2 mm: any closer and the glass shows through the picture
            foreach (var k in spot.Knobs)
            {
                var at = car.Eye + k.At; int kind = k.Volume ? Volume : k.Fan ? Fan : Tune; var faces = Quaternion.Euler(k.Lean > -90f ? k.Lean : spot.Lean, k.Yaw, 0f); knobInto[kind] = faces * Vector3.forward; knobAt[kind] = at - knobInto[kind] * k.Depth; knobSize[kind] = k.Radius;
                Knob(at, faces, k, kind);
            }
            if (!spot.Knobs.Any(k => !k.Volume && !k.Fan)) { knobAt[Tune] = ScreenAt + new Vector3(-w * .6f, -h * .55f, 0f); knobSize[Tune] = 0f; } // no station knob: it is changed on the glass
            redrawAt = 0f;
        }

        /// <summary>The family sedan is part of the scene, so its screen is found by name and measured where it stands.</summary>
        Spot FamilySedan()
        {
            var body = car.BodyRoot; if (body == null) return null;
            var screen = body.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(f => f.name.StartsWith("corolla_e180_dashboard.001_screen") && f.sharedMesh != null); if (screen == null) return null;
            var toCar = car.BodySpace.inverse * screen.transform.localToWorldMatrix; var b = screen.sharedMesh.bounds; Vector3 lo = Vector3.positiveInfinity, hi = Vector3.negativeInfinity;
            for (int i = 0; i < 8; i++) { var p = toCar.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1))); lo = Vector3.Min(lo, p); hi = Vector3.Max(hi, p); }
            return new Spot { At = new Vector3((lo.x + hi.x) * .5f, (lo.y + hi.y) * .5f, lo.z - .005f) - car.Eye, Lean = 0f, Wide = hi.x - lo.x - .004f, Tall = hi.y - lo.y - .004f, Across = 640, Knobs = new[] { new KnobSpot { At = new Vector3(.3350f, -.3020f, .6810f), Radius = .0165f, Depth = .017f, Volume = true }, new KnobSpot { At = new Vector3(.5950f, -.3020f, .6810f), Radius = .0165f, Depth = .017f }, new KnobSpot { At = new Vector3(.3350f, -.4700f, .6900f), Radius = .0215f, Depth = .020f, Fan = true } } } /* over the ones in its dashboard, which are one piece with it and can't turn */;
        }

        /// <summary>Puts a part where it belongs in the car at rest, riding on whichever body leans.</summary>
        public void Seat(Transform t, Vector3 at, Quaternion turn)
        {
            var rig = car.IsRig ? car.RigBody : null;
            if (rig != null) { t.SetParent(rig, false); t.localPosition = at; t.localRotation = turn; return; }
            var m = car.BodySpace; t.position = m.MultiplyPoint3x4(at); t.rotation = m.rotation * turn; t.SetParent(car.BodyRoot, true);
        }

        void Piece(string what, Vector2[] shape, Material mat, float z, float w, float h)
        {
            var go = new GameObject(what); go.transform.SetParent(holder, false); var mesh = new Mesh { name = what };
            mesh.vertices = shape.Select(p => new Vector3(p.x, p.y, z)).ToArray(); mesh.uv = shape.Select(p => new Vector2(.5f + p.x / (2f * w), .5f + p.y / (2f * h))).ToArray();
            var tri = new List<int>(); for (int i = 1; i < shape.Length - 1; i++) { tri.Add(0); tri.Add(i); tri.Add(i + 1); } // clockwise as the driver sees it
            mesh.triangles = tri.ToArray(); mesh.RecalculateNormals(); mesh.RecalculateBounds(); go.AddComponent<MeshFilter>().sharedMesh = mesh; Lit(go.AddComponent<MeshRenderer>(), mat);
        }

        static void Lit(MeshRenderer r, Material mat) { r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.renderingLayerMask |= 1u << 7; } // the cabin's own light reaches it (DriverBody)

        static Material rubber, mark; static Mesh knobMesh;
        void Knob(Vector3 at, Quaternion lean, KnobSpot k, int kind)
        {
            if (rubber == null) { rubber = new Material(Shader.Find("Universal Render Pipeline/Lit")); rubber.SetColor("_BaseColor", new Color(.035f, .035f, .038f)); rubber.SetFloat("_Smoothness", .42f); mark = new Material(Shader.Find("Universal Render Pipeline/Unlit")); mark.SetColor("_BaseColor", new Color(.75f, .75f, .72f)); }
            if (knobMesh == null) knobMesh = MakeKnob();
            var seat = new GameObject("KnobSeat").transform; Seat(seat, at, lean); seat.SetParent(holder, true); var t = new GameObject(kind == Volume ? "VolumeKnob" : kind == Fan ? "FanKnob" : "StationKnob").transform; t.SetParent(seat, false); t.localScale = new Vector3(k.Radius, k.Radius, k.Depth);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = knobMesh; Lit(t.gameObject.AddComponent<MeshRenderer>(), rubber);
            var line = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(line.GetComponent<Collider>()); line.name = "Mark"; line.transform.SetParent(t, false); line.transform.localPosition = new Vector3(0f, .58f, -1.005f); line.transform.localScale = new Vector3(.1f, .5f, .02f); Lit(line.GetComponent<MeshRenderer>(), mark);
            knobs.Add((t, kind));
        }

        /// <summary>A round knob one unit in radius and depth, standing toward the driver (minus z), with grip ridges around it and a beveled edge.</summary>
        static Mesh MakeKnob()
        {
            const int n = 48; var v = new List<Vector3>(); var tri = new List<int>();
            float[] z = { 0f, -.88f, -1f }; for (int ring = 0; ring < 3; ring++) for (int i = 0; i < n; i++) { float a = i * Mathf.PI * 2f / n, r = ring == 2 ? .88f : (i & 1) == 0 ? 1f : .955f; v.Add(new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, z[ring])); }
            for (int ring = 0; ring < 2; ring++) for (int i = 0; i < n; i++) { int j = (i + 1) % n, a = ring * n + i, b = ring * n + j, c = a + n, d = b + n; tri.AddRange(new[] { a, c, b, b, c, d }); }
            int rim = v.Count; for (int i = 0; i < n; i++) v.Add(v[2 * n + i]); int mid = v.Count; v.Add(new Vector3(0f, 0f, -1f)); for (int i = 0; i < n; i++) tri.AddRange(new[] { mid, rim + (i + 1) % n, rim + i });
            var m = new Mesh { name = "Knob" }; m.SetVertices(v); m.SetTriangles(tri, 0); m.RecalculateNormals(); m.RecalculateBounds(); return m;
        }

        // ---------------------------------------------------------------- the picture
        public static readonly Color Paper = new Color(.043f, .051f, .063f), Ink = new Color(.95f, .96f, .97f), Soft = new Color(.62f, .67f, .72f), Strip = new Color(.082f, .094f, .114f);

        void Draw()
        {
            var p = Paint; var all = p.Area; p.Begin(Broken ? new Color(.012f, .013f, .015f) : Paper);
            if (Broken) Cracks(p);
            else if (Radio != null && Radio.ListOpen) Radio.DrawList(p, all);
            else if (Showing != null)
            {
                float strip = Radio == null ? 0f : Mathf.Round(Mathf.Min(all.width, all.height) * .2f); Showing.Draw(p, new Rect(0f, 0f, all.width, all.height - strip));
                if (Radio != null) { var r = new Rect(0f, all.height - strip, all.width, strip); p.Fill(r, Strip); Radio.DrawStrip(p, r); }
            }
            else Radio?.DrawFull(p, all);
            // The air conditioning, small: under the station's picture, or in the corner of the map.
            if (!Broken && car.Climate != null && !(Radio != null && Radio.ListOpen))
            {
                float u = Mathf.Min(all.width, all.height) / 360f; int size = Mathf.RoundToInt(26f * u); string said = car.Climate.Label; float w = p.Wide(said, size) + 24f * u, h = 38f * u; bool map = Showing != null, wide = all.width >= all.height;
                var r = map ? new Rect(12f * u, 12f * u, w, h) : wide ? new Rect(all.width - 24f * u - w, 228f * u, w, h) : new Rect(all.width - 20f * u - w, 26f * u, w, h);
                p.Fill(r, Strip, 9f * u); p.Label(new Rect(r.x + 12f * u, r.y, w, h), said, size, car.Climate.Air.Heat > 0f ? new Color(1f, .62f, .36f) : new Color(.62f, .86f, 1f));
            }
            p.End();
        }

        // The same cracks every time: out from where something hit it, joined by rings, with one corner of the picture still glowing.
        static void Cracks(DashPaint p)
        {
            var dice = new System.Random(95); float Roll(float a, float b) => a + (b - a) * (float)dice.NextDouble(); float size = Mathf.Max(p.Width, p.Tall); var hit = new Vector2(p.Width * .62f, p.Tall * .4f);
            p.Fill(new Rect(0f, p.Tall * .72f, p.Width * .3f, p.Tall * .28f), new Color(.05f, .09f, .13f)); for (int i = 0; i < 5; i++) p.Fill(new Rect(p.Width * Roll(.05f, .95f), 0f, 1.5f, p.Tall), new Color(.1f, .32f, .28f, .5f));
            var ends = new List<Vector2[]>();
            for (int i = 0; i < 11; i++) { float a = (i + Roll(-.3f, .3f)) * Mathf.PI * 2f / 11f; var at = hit; var path = new Vector2[5]; for (int j = 0; j < 5; j++) { a += Roll(-.22f, .22f); var next = at + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * size * Roll(.05f, .1f) * (1f + j * .7f); p.Line(at, next, 2.4f - j * .35f, new Color(.6f, .66f, .7f, .8f - j * .1f)); path[j] = at = next; } ends.Add(path); }
            for (int i = 0; i < ends.Count; i++) for (int j = 0; j < 3; j++) if (Roll(0f, 1f) < .7f) p.Line(ends[i][j], ends[(i + 1) % ends.Count][j], 1.4f, new Color(.55f, .6f, .65f, .55f));
        }

        void OnDestroy() { Paint?.Dispose(); }
    }
}
