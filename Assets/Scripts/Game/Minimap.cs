using System.Collections.Generic;
using SurviveI95.World;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SurviveI95.Game
{
    /// <summary>
    /// The minimap's picture: real streets from OpenStreetMap, the exit ramps and I-95 itself, built once as one flat mesh
    /// far below the world on its own layer, and filmed from above by a small camera that turns with the car (heading up,
    /// like a phone's navigation app) and zooms out as you speed up. The HUD draws the picture and the markers on top.
    /// </summary>
    public class Minimap
    {
        public const int Layer = 31;
        const float Floor = -4000f, Size = 1024; // sharp enough for the expanded map (M)
        // Map widths are wider than the real roads so a side street still reads at highway zoom.
        static readonly Color Ground = new Color(.115f, .13f, .145f), Street = new Color(.25f, .275f, .3f), Avenue = new Color(.34f, .365f, .39f);
        static readonly Color Ramp = new Color(.62f, .65f, .68f), Highway = new Color(.47f, .5f, .53f), Casing = new Color(.03f, .1f, .2f), Route = new Color(.24f, .56f, 1f);

        public RenderTexture Texture { get; }
        /// <summary>Half the map's height in meters, and which way is up on it (degrees from north).</summary>
        public float Radius { get; private set; } = 260f;
        public float Yaw { get; private set; }
        /// <summary>The world point at the middle of the map. The car sits below it, so more road ahead shows.</summary>
        public Vector3 Center { get; private set; }
        public const float Ahead = .35f;

        readonly Camera cam;
        bool placed;

        public Minimap(PlayerCar car)
        {
            Texture = new RenderTexture((int)Size, (int)Size, 16, RenderTextureFormat.ARGB32) { name = "Minimap", antiAliasing = 4 };
            var go = new GameObject("MinimapCamera", typeof(Camera));
            cam = go.GetComponent<Camera>();
            cam.orthographic = true; cam.targetTexture = Texture; cam.cullingMask = 1 << Layer; cam.depth = -20;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Ground;
            cam.nearClipPlane = 1f; cam.farClipPlane = 60f; cam.allowHDR = false; cam.allowMSAA = true;
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderShadows = false; data.renderPostProcessing = false; data.requiresDepthTexture = false; data.requiresColorTexture = false;
            foreach (var other in Camera.allCameras) if (other != cam) other.cullingMask &= ~(1 << Layer);
            if (car.chaseCamera != null) car.chaseCamera.cullingMask &= ~(1 << Layer);
            Build(car);
        }

        [System.Serializable] class Row { public float w; public float[] p; }
        [System.Serializable] class MapFile { public Row[] roads; }

        class Lines
        {
            public readonly List<Vector3> v = new List<Vector3>(); public readonly List<Color> c = new List<Color>(); public readonly List<int> t = new List<int>();
            // A thick line with round joins: a quad per segment and a disc at every point.
            public void Add(IList<Vector2> pts, float width, float y, Color col)
            {
                float h = width / 2f;
                for (int i = 0; i + 1 < pts.Count; i++)
                {
                    var a = pts[i]; var b = pts[i + 1]; var d = b - a; if (d.sqrMagnitude < .01f) continue;
                    var n = new Vector2(-d.y, d.x).normalized * h; int k = v.Count;
                    v.Add(V(a - n, y)); v.Add(V(a + n, y)); v.Add(V(b - n, y)); v.Add(V(b + n, y));
                    for (int j = 0; j < 4; j++) c.Add(col);
                    t.AddRange(new[] { k, k + 1, k + 2, k + 2, k + 1, k + 3 });
                }
                foreach (var p in pts) Disc(p, h, y, col);
            }
            void Disc(Vector2 p, float r, float y, Color col)
            {
                const int Sides = 8; int k = v.Count;
                v.Add(V(p, y)); c.Add(col);
                for (int i = 0; i < Sides; i++) { float a = i * Mathf.PI * 2f / Sides; v.Add(V(p + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r, y)); c.Add(col); }
                for (int i = 0; i < Sides; i++) t.AddRange(new[] { k, k + 1 + i, k + 1 + (i + 1) % Sides });
            }
            static Vector3 V(Vector2 p, float y) => new Vector3(p.x, Floor + y, p.y);
        }

        static List<Vector2> Sample(RoutePath road, float step)
        {
            var pts = new List<Vector2>();
            for (float s = 0f; ; s += step)
            {
                var p = road.Center(Mathf.Min(s, road.Length)); pts.Add(new Vector2(p.x, p.z));
                if (s >= road.Length) break;
            }
            return pts;
        }

        void Build(PlayerCar car)
        {
            var lines = new Lines();
            var asset = Resources.Load<TextAsset>("Data/Routes/" + car.routeId + "_map");
            if (asset != null)
                foreach (var r in JsonUtility.FromJson<MapFile>(asset.text).roads)
                {
                    var pts = new List<Vector2>();
                    for (int i = 0; i + 1 < r.p.Length; i += 2) pts.Add(new Vector2(r.p[i], r.p[i + 1]));
                    bool big = r.w >= 12f; // primary and secondary roads
                    lines.Add(pts, big ? 17f : r.w >= 10f ? 12f : 9f, big ? .2f : 0f, big ? Avenue : Street);
                }
            var road = car.Path;
            foreach (var j in road.Junctions) lines.Add(Sample(j.road, 8f), 13f, .4f, Ramp);
            // The highway itself in gray; the way you're going is drawn over it in blue as you drive (DrawRoute).
            lines.Add(Sample(road, 12f), 26f, .6f, Highway);

            var mesh = new Mesh { name = "Minimap", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(lines.v);
            var linear = new List<Color>(lines.c.Count); foreach (var col in lines.c) linear.Add(col.linear);
            mesh.SetColors(linear); mesh.SetTriangles(lines.t, 0); mesh.RecalculateBounds();
            var go = new GameObject("MinimapMesh") { layer = Layer };
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = new Material(Shader.Find("Hidden/SurviveI95/MinimapFlat"));
            mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false;
            var way = new GameObject("MinimapRoute") { layer = Layer };
            routeMesh = new Mesh { name = "MinimapRoute", indexFormat = IndexFormat.UInt32 }; routeMesh.MarkDynamic(); way.AddComponent<MeshFilter>().sharedMesh = routeMesh;
            var wr = way.AddComponent<MeshRenderer>(); wr.sharedMaterial = mr.sharedMaterial; wr.shadowCastingMode = ShadowCastingMode.Off; wr.receiveShadows = false;
        }

        Mesh routeMesh; readonly Lines way = new Lines(); readonly List<Vector2> wayPts = new List<Vector2>(); readonly List<Color> wayColors = new List<Color>();
        Vector3 routeFrom = Vector3.positiveInfinity; RoutePath routeOn; RouteJunction routeTo;
        const float Drawn = 5200f; // farther than the big map can see
        /// <summary>How many meters of route are drawn, and where the blue line starts (tests).</summary>
        public float RouteDrawn { get; private set; }
        public Vector2 RouteStart => wayPts.Count > 0 ? wayPts[0] : Vector2.zero;

        /// <summary>
        /// The blue line: from the car, along the road or ramp it's really on, back onto the highway if that ramp isn't the
        /// one it wants, and up the destination's ramp. Drawn again every few meters, so nothing is left behind the car.
        /// </summary>
        public void DrawRoute(PlayerCar car, RouteJunction exit, float endS)
        {
            var at = car.transform.position; var sim = car.Sim;
            if (routeOn == sim.Current && routeTo == exit && (at - routeFrom).sqrMagnitude < 9f) return;
            routeFrom = at; routeOn = sim.Current; routeTo = exit; wayPts.Clear(); RouteDrawn = 0f;
            var road = car.Path; float s = sim.S; bool there = false;
            wayPts.Add(new Vector2(at.x, at.z));
            if (sim.Current != null) { there = sim.CurrentJunction == exit; Along(sim.Current, s + 14f, there ? Mathf.Min(sim.Current.Length, Mathf.Max(s, RampStop)) : sim.Current.Length); s = sim.CurrentJunction.mergeS - 14f; }
            if (!there)
            {
                Along(road, s + 14f, endS);
                if (exit != null && endS > s) Along(exit.road, 0f, Mathf.Min(RampStop, exit.road.Length));
            }
            way.v.Clear(); way.c.Clear(); way.t.Clear(); wayColors.Clear();
            if (wayPts.Count > 1) { way.Add(wayPts, 36f, .8f, Casing); way.Add(wayPts, 24f, 1f, Route); }
            foreach (var c in way.c) wayColors.Add(c.linear);
            routeMesh.Clear(); routeMesh.SetVertices(way.v); routeMesh.SetColors(wayColors); routeMesh.SetTriangles(way.t, 0); routeMesh.RecalculateBounds();
        }
        /// <summary>How far up its ramp the destination is.</summary>
        public const float RampStop = 300f;

        void Along(RoutePath road, float from, float to)
        {
            for (float s = from; s <= to && RouteDrawn < Drawn; s += 12f) { var p = road.Center(s); wayPts.Add(new Vector2(p.x, p.z)); RouteDrawn += 12f; }
        }

        /// <summary>Follows the car: heading up, smoothed so a bump doesn't shake the map, zooming out with speed.</summary>
        /// <summary>How far out the map looks: 1 for the corner map, larger for the expanded one (M).</summary>
        public float ZoomScale = 1f;

        public void Follow(Transform car, float speed, float dt)
        {
            var f = car.forward; f.y = 0f;
            if (f.sqrMagnitude < 1e-4f) return;
            float heading = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
            float zoom = Mathf.Lerp(230f, 470f, Mathf.InverseLerp(12f, 42f, Mathf.Abs(speed))) * ZoomScale;
            if (!placed) { Yaw = heading; Radius = zoom; placed = true; }
            Yaw = Mathf.LerpAngle(Yaw, heading, 1f - Mathf.Exp(-dt * 5f));
            Radius = Mathf.Lerp(Radius, zoom, 1f - Mathf.Exp(-dt * (ZoomScale > 1f || Radius > zoom * 1.5f ? 6f : 1.2f))); // opening or closing the big map is quick
            var rot = Quaternion.Euler(0f, Yaw, 0f);
            Center = new Vector3(car.position.x, 0f, car.position.z) + rot * Vector3.forward * (Radius * Ahead);
            cam.orthographicSize = Radius;
            cam.transform.SetPositionAndRotation(new Vector3(Center.x, Floor + 30f, Center.z), Quaternion.Euler(90f, Yaw, 0f));
        }

        /// <summary>Where a world point falls on the map, from -1 to 1 across and down (y grows downward, as on screen).</summary>
        public Vector2 ToMap(Vector3 world)
        {
            var local = Quaternion.Euler(0f, -Yaw, 0f) * new Vector3(world.x - Center.x, 0f, world.z - Center.z);
            return new Vector2(local.x, -local.z) / Radius;
        }

        public void SetActive(bool on) { if (cam.enabled != on) cam.enabled = on; }
    }
}
