using System.Collections.Generic;
using SurviveI95.Sim;
using SurviveI95.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace SurviveI95.Game
{
    /// <summary>
    /// Draws 95 Express (6.4): the white flexible poles on the line between the express and regular lanes (white, as the
    /// MUTCD has markers match the line they stand on; one every 20 ft), which fold over when driven through and spring back;
    /// a toll gantry over the express lanes past each way in; and a sign before each way in with the toll right now.
    /// Poles are drawn in batches (hundreds are in view), not as scene objects.
    /// </summary>
    public class ExpressView : MonoBehaviour
    {
        const float PoleGap = 6.1f, Behind = 120f, Ahead = 650f;
        PlayerCar player;
        TrafficManager traffic;
        Mesh cylinder, cube;
        Material white, band, baseMat, steel, panel, readers;
        Font font;
        readonly List<Matrix4x4> poles = new List<Matrix4x4>(), bands = new List<Matrix4x4>(), bases = new List<Matrix4x4>();
        readonly Dictionary<float, GameObject> built = new Dictionary<float, GameObject>();
        readonly Dictionary<float, TextMesh> prices = new Dictionary<float, TextMesh>();

        void Start()
        {
            player = GetComponent<PlayerCar>(); traffic = GetComponent<TrafficManager>();
            var c = GameObject.CreatePrimitive(PrimitiveType.Cylinder); cylinder = c.GetComponent<MeshFilter>().sharedMesh; Destroy(c);
            var b = GameObject.CreatePrimitive(PrimitiveType.Cube); cube = b.GetComponent<MeshFilter>().sharedMesh; Destroy(b);
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            Material M(Color col, float smooth, float metal = 0f) { var m = new Material(lit) { enableInstancing = true }; m.SetColor("_BaseColor", col); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal); return m; }
            white = M(new Color(.9f, .9f, .88f), .45f); band = M(new Color(.72f, .74f, .76f), .85f, .3f); baseMat = M(new Color(.08f, .08f, .08f), .2f);
            steel = M(new Color(.55f, .56f, .57f), .45f, .6f); panel = M(new Color(.02f, .02f, .025f), .3f); readers = M(new Color(.25f, .26f, .28f), .4f, .4f);
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        void Update()
        {
            if (traffic == null || traffic.Sim == null) return;
            var sim = traffic.Sim; var road = player.Path;
            if (road.Express.Count == 0) return;
            float ps = player.Sim.Current == null ? player.Sim.S : player.Sim.CurrentJunction.divergeS + player.Sim.S;
            DrawPoles(sim, road, ps);
            UpdateStructures(sim, road, ps);
        }

        void DrawPoles(TrafficSim sim, RoutePath road, float ps)
        {
            poles.Clear(); bands.Clear(); bases.Clear();
            for (float s = Mathf.Floor((ps - Behind) / PoleGap) * PoleGap; s < ps + Ahead; s += PoleGap)
            {
                if (s < 0f || s > road.Length || !sim.PolesAt(s)) continue;
                var at = road.Point(s, sim.PoleLine(s));
                var along = Quaternion.LookRotation(road.Tangent(s), Vector3.up);
                // Driven through lately: folded flat toward where the car went, then springing back with a wobble.
                float tilt = 0f, side = 0f;
                foreach (var h in sim.PoleHits)
                {
                    if (Mathf.Abs(h.x - s) > 4f) continue;
                    float age = sim.Clock - h.y;
                    float k = age < .12f ? age / .12f : Mathf.Exp(-(age - .12f) * 2.2f) * Mathf.Cos((age - .12f) * 7f);
                    if (Mathf.Abs(k) > Mathf.Abs(tilt) / 80f) { tilt = 80f * k; side = h.z; }
                }
                var bend = along * Quaternion.Euler(tilt * .8f, 0f, -side * tilt * .5f);
                var foot = Matrix4x4.TRS(at, bend, Vector3.one);
                poles.Add(foot * Matrix4x4.TRS(new Vector3(0f, .46f, 0f), Quaternion.identity, new Vector3(.075f, .46f, .075f)));
                bands.Add(foot * Matrix4x4.TRS(new Vector3(0f, .66f, 0f), Quaternion.identity, new Vector3(.08f, .035f, .08f)));
                bands.Add(foot * Matrix4x4.TRS(new Vector3(0f, .8f, 0f), Quaternion.identity, new Vector3(.08f, .035f, .08f)));
                bases.Add(Matrix4x4.TRS(at + Vector3.up * .015f, along, new Vector3(.24f, .03f, .24f)));
            }
            if (poles.Count > 0) Graphics.DrawMeshInstanced(cylinder, 0, white, poles, null, ShadowCastingMode.On);
            if (bands.Count > 0) Graphics.DrawMeshInstanced(cylinder, 0, band, bands, null, ShadowCastingMode.Off);
            if (bases.Count > 0) Graphics.DrawMeshInstanced(cube, 0, baseMat, bases, null, ShadowCastingMode.Off);
        }

        // Gantries and price signs as scene objects, built when they come within reach and dropped once well behind.
        void UpdateStructures(TrafficSim sim, RoutePath road, float ps)
        {
            var want = new HashSet<float>();
            foreach (var run in road.Express)
            {
                foreach (var g in run.Gantries) if (g > ps - 200f && g < ps + 1500f) { want.Add(g); if (!built.ContainsKey(g)) built[g] = Gantry(sim, road, g); }
                for (int k = 0; k < run.Gaps.Count - 1; k++)
                {
                    float s = run.Gaps[k].x - 350f;
                    if (s < run.From - 400f || s <= ps - 200f || s >= ps + 1500f) continue;
                    float key = -s; // signs keyed apart from gantries
                    want.Add(key);
                    if (!built.ContainsKey(key)) built[key] = PriceSign(sim, road, s, key);
                }
            }
            var drop = new List<float>();
            foreach (var kv in built) if (!want.Contains(kv.Key)) drop.Add(kv.Key);
            foreach (var k in drop) { Destroy(built[k]); built.Remove(k); prices.Remove(k); }
            string price = System.FormattableString.Invariant($"${sim.Toll:0.00}");
            foreach (var t in prices.Values) if (t.text != price) t.text = price;
        }

        GameObject Part(Transform parent, Mesh mesh, Material m, Vector3 at, Vector3 size)
        {
            var g = new GameObject("part");
            g.transform.SetParent(parent, false); g.transform.localPosition = at; g.transform.localScale = size;
            g.AddComponent<MeshFilter>().sharedMesh = mesh; g.AddComponent<MeshRenderer>().sharedMaterial = m;
            return g;
        }

        /// <summary>A steel beam over the two express lanes on a post in the median, with a reader over each lane.</summary>
        GameObject Gantry(TrafficSim sim, RoutePath road, float s)
        {
            var root = new GameObject("ExpressGantry").transform;
            root.SetPositionAndRotation(road.Point(s, 0f), Quaternion.LookRotation(road.Tangent(s), Vector3.up));
            float hw = road.HalfWidth(s), left = -hw - 1.5f, right = sim.PoleLine(s) + .6f;
            Part(root, cylinder, steel, new Vector3(left, 2.9f, 0f), new Vector3(.45f, 2.9f, .45f));
            Part(root, cube, steel, new Vector3((left + right) / 2f, 5.9f, 0f), new Vector3(right - left + .4f, .45f, .6f));
            Part(root, cube, steel, new Vector3((left + right) / 2f, 5.45f, 0f), new Vector3(right - left, .12f, .3f));
            for (int k = 0; k < 2; k++)
            {
                float x = -hw + RoutePath.LaneWidth * (k + .5f);
                Part(root, cube, readers, new Vector3(x, 5.25f, -.1f), new Vector3(.5f, .3f, .35f));
            }
            return root.gameObject;
        }

        /// <summary>On the median side before each way in: "95 EXPRESS" and the toll right now, in amber, like the real signs.</summary>
        GameObject PriceSign(TrafficSim sim, RoutePath road, float s, float key)
        {
            var root = new GameObject("ExpressPrice").transform;
            root.SetPositionAndRotation(road.Point(s, -road.HalfWidth(s) - 1.6f), Quaternion.LookRotation(road.Tangent(s), Vector3.up));
            Part(root, cylinder, steel, new Vector3(0f, 1.9f, .15f), new Vector3(.18f, 1.9f, .18f));
            Part(root, cube, panel, new Vector3(0f, 4.1f, 0f), new Vector3(3.2f, 2f, .15f));
            TextMesh Line(string text, float y, float size, Color c)
            {
                var g = new GameObject("text"); g.transform.SetParent(root, false); g.transform.localPosition = new Vector3(0f, y, -.09f);
                var tm = g.AddComponent<TextMesh>(); tm.font = font; tm.text = text; tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center;
                tm.fontSize = 64; tm.characterSize = size; tm.color = c; tm.fontStyle = FontStyle.Bold;
                g.GetComponent<MeshRenderer>().sharedMaterial = font.material;
                return tm;
            }
            Line("95 EXPRESS", 4.7f, .045f, new Color(.95f, .95f, .95f));
            Line("TOLL", 4.15f, .032f, new Color(1f, .7f, .1f));
            prices[key] = Line("$0.50", 3.55f, .07f, new Color(1f, .7f, .1f));
            return root.gameObject;
        }
    }
}
