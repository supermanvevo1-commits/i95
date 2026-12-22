using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace SurviveI95.Game
{
    /// <summary>
    /// A motorcycle model made ready for traffic (7.5): the player's own bike and rider (Resources/Bikes/&lt;id&gt;), whose
    /// three dozen parts and two dozen materials would cost far too much for every bike on the road. The parts that move
    /// together are joined (body, front end, each wheel, the rider), and all the plain colors go into one small palette
    /// picture, so a bike is five pieces with one material. A bike's paint and its rider's gear are a palette of their own.
    /// </summary>
    public class BikeKit
    {
        public Mesh Body, Front, WheelF, WheelR, Rider, RiderStopped;
        /// <summary>The lit lamps: each lens a hair larger than the lens itself, drawn over it.</summary>
        public Mesh SignalLeft, SignalRight, Brake, Head;
        public Vector3 FrontAt, WheelFAt, WheelRAt, SteerAxis = Vector3.up; public float RadiusF = .32f, RadiusR = .32f;
        /// <summary>The rider in pieces, for the ragdoll. Inactive: copied when someone is thrown.</summary>
        public GameObject Figure;
        public bool Sport;

        const int Side = 8;
        readonly Dictionary<string, int> slots = new Dictionary<string, int>();
        readonly Color[] colors = new Color[Side * Side], gloss = new Color[Side * Side];
        Texture2D glossMap;
        readonly Dictionary<int, Material[]> looks = new Dictionary<int, Material[]>();

        /// <summary>What riders wear: jacket or suit, trousers, helmet. Sport riders in leathers or a jacket and jeans;
        /// cruiser riders in black or brown leather, or denim.</summary>
        static readonly (Color suit, Color pants, Color helmet)[] SportGear =
        {
            (C(.05f, .07f, .16f), C(.05f, .07f, .16f), C(.8f, .8f, .82f)), (C(.03f, .03f, .035f), C(.06f, .08f, .15f), C(.03f, .03f, .035f)),
            (C(.35f, .03f, .03f), C(.03f, .03f, .035f), C(.5f, .04f, .04f)), (C(.5f, .5f, .52f), C(.05f, .06f, .1f), C(.75f, .62f, .08f)),
        };
        static readonly (Color suit, Color pants, Color helmet)[] CruiserGear =
        {
            (C(.10f, .055f, .03f), C(.05f, .07f, .12f), C(.02f, .02f, .02f)), (C(.025f, .025f, .028f), C(.06f, .09f, .17f), C(.02f, .02f, .02f)),
            (C(.03f, .03f, .032f), C(.03f, .03f, .035f), C(.45f, .46f, .48f)), (C(.09f, .13f, .22f), C(.05f, .07f, .12f), C(.3f, .03f, .03f)),
        };
        static Color C(float r, float g, float b) => new Color(r, g, b).gamma; // written in linear light, as the models' own colors are (Tools/blender/rider.py)

        /// <summary>Reads the model, or null when there isn't one (the simple traffic shape stands in).</summary>
        public static BikeKit Load(string id, Transform keep)
        {
            var prefab = Resources.Load<GameObject>("Bikes/" + id);
            if (prefab == null) return null;
            var inst = Object.Instantiate(prefab); inst.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            try
            {
                var k = new BikeKit { Sport = id == "motorcycle_sport" };
                var parts = inst.GetComponentsInChildren<Transform>(true);
                Transform Part(string n) => parts.FirstOrDefault(t => t.name == n);
                Vector3 At(string n) => Part(n) is Transform t && t != null ? t.position : Vector3.zero;
                var all = inst.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null && f.GetComponent<MeshRenderer>() != null).ToList();
                bool In(MeshFilter f, System.Func<string, bool> name) { for (var t = f.transform; t != null; t = t.parent) if (name(t.name)) return true; return false; }
                List<MeshFilter> Of(System.Func<string, bool> name) => all.Where(f => In(f, name)).ToList();

                var wf = Of(n => n == "Wheel_F"); var wr = Of(n => n == "Wheel_R"); var rider = Of(n => n == "Rider");
                var front = Of(n => n == "Front").Except(wf).ToList();
                var body = all.Except(wf).Except(wr).Except(rider).Except(front).ToList();
                Vector3 hub = At("Wheel_F"); k.FrontAt = At("Front"); k.WheelFAt = hub - k.FrontAt; k.WheelRAt = At("Wheel_R");
                if (Part("SteerAxis") is Transform axis && axis != null) k.SteerAxis = axis.up;
                k.Body = k.Join(body, Vector3.zero, id); k.Front = k.Join(front, k.FrontAt, id + "_front");
                k.WheelF = k.Join(wf, hub, id + "_wheelF"); k.WheelR = k.Join(wr, k.WheelRAt, id + "_wheelR");
                k.RadiusF = Mathf.Clamp(k.WheelF.bounds.extents.y, .2f, .4f); k.RadiusR = Mathf.Clamp(k.WheelR.bounds.extents.y, .2f, .4f);

                bool Stop(MeshFilter f) => In(f, n => n.StartsWith("Stop_"));
                bool RidingLeg(MeshFilter f) => In(f, n => n == "Rider_Thigh_L" || n == "Rider_Shin_L");
                k.Rider = k.Join(rider.Where(f => !Stop(f)).ToList(), Vector3.zero, id + "_rider");
                k.RiderStopped = rider.Any(Stop) ? k.Join(rider.Where(f => !RidingLeg(f)).ToList(), Vector3.zero, id + "_riderStopped") : k.Rider;

                k.SignalLeft = k.Lens(all.Where(f => In(f, n => n.StartsWith("Lamp_Signal")) && Mid(f).x < 0f), id + "_signalL", 0f);
                k.SignalRight = k.Lens(all.Where(f => In(f, n => n.StartsWith("Lamp_Signal")) && Mid(f).x >= 0f), id + "_signalR", 0f);
                k.Brake = k.Lens(Of(n => n.StartsWith("Lamp_Tail")), id + "_brake", -.004f);
                k.Head = k.Lens(Of(n => n.StartsWith("Lamp_Head")), id + "_head", .008f);

                k.Figure = new GameObject("Figure_" + id); k.Figure.transform.SetParent(keep, false);
                foreach (var t in parts.Where(t => t.name.StartsWith("Rider_")))
                {
                    var own = rider.Where(f => In(f, n => n == t.name)).ToList(); if (own.Count == 0) continue;
                    var g = new GameObject(t.name, typeof(MeshFilter), typeof(MeshRenderer)); g.transform.SetParent(k.Figure.transform, false);
                    g.transform.localPosition = t.position;
                    g.GetComponent<MeshFilter>().sharedMesh = k.Join(own, t.position, id + "_" + t.name);
                }
                k.Figure.SetActive(false);

                k.glossMap = new Texture2D(Side, Side, TextureFormat.RGBA32, false, true) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = id + "_gloss" };
                k.glossMap.SetPixels(k.gloss); k.glossMap.Apply();
                return k;
            }
            finally { Object.Destroy(inst); }
        }

        static Vector3 Mid(MeshFilter f) => f.transform.TransformPoint(f.sharedMesh.bounds.center);

        /// <summary>Joins the parts into one mesh about the pivot, each corner pointing at its material's square in the palette.</summary>
        Mesh Join(List<MeshFilter> parts, Vector3 pivot, string name)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            foreach (var f in parts)
            {
                var m = f.sharedMesh; var mats = f.GetComponent<MeshRenderer>().sharedMaterials; var to = f.transform.localToWorldMatrix;
                var mv = m.vertices; var mn = m.normals; if (mn.Length != mv.Length) mn = null;
                for (int sub = 0; sub < m.subMeshCount; sub++)
                {
                    int slot = Slot(mats[Mathf.Min(sub, mats.Length - 1)]);
                    var at = new Vector2((slot % Side + .5f) / Side, (slot / Side + .5f) / Side);
                    var seen = new Dictionary<int, int>();
                    foreach (int i in m.GetTriangles(sub))
                    {
                        if (!seen.TryGetValue(i, out int k))
                        {
                            seen[i] = k = v.Count;
                            v.Add(to.MultiplyPoint3x4(mv[i]) - pivot); n.Add(mn != null ? to.MultiplyVector(mn[i]).normalized : Vector3.up); uv.Add(at);
                        }
                        tris.Add(k);
                    }
                }
            }
            var mesh = new Mesh { name = name, indexFormat = v.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.SetTriangles(tris, 0); mesh.RecalculateBounds();
            return mesh;
        }

        Mesh Lens(IEnumerable<MeshFilter> parts, string name, float forward)
        {
            var v = new List<Vector3>(); var tris = new List<int>();
            foreach (var f in parts)
            {
                int at = v.Count; var mid = Mid(f);
                foreach (var p in f.sharedMesh.vertices) { var w = f.transform.TransformPoint(p); v.Add(w + (w - mid) * .06f + (w - mid).normalized * .004f + Vector3.forward * forward); } // a flat lens has to stand proud of the one under it
                foreach (int i in f.sharedMesh.triangles) tris.Add(at + i);
            }
            var mesh = new Mesh { name = name }; mesh.SetVertices(v); mesh.SetTriangles(tris, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }

        int Slot(Material m)
        {
            string key = m != null ? m.name.Replace(" (Instance)", "") : "none";
            if (slots.TryGetValue(key, out int i)) return i;
            i = slots[key] = Mathf.Min(slots.Count, Side * Side - 1);
            float Get(string a, string b, float or) => m == null ? or : m.HasProperty(a) ? m.GetFloat(a) : m.HasProperty(b) ? m.GetFloat(b) : or;
            var c = m == null ? Color.gray : m.HasProperty("baseColorFactor") ? m.GetColor("baseColorFactor") : m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.gray;
            c.a = 1f; colors[i] = c;
            float smooth = m != null && m.HasProperty("roughnessFactor") ? 1f - m.GetFloat("roughnessFactor") : Get("_Smoothness", "_Glossiness", .4f);
            float metal = Get("metallicFactor", "_Metallic", 0f);
            gloss[i] = new Color(metal, metal, metal, smooth);
            return i;
        }

        /// <summary>For tests: how many of the palette's squares are in use.</summary>
        public int Slots => slots.Count;

        /// <summary>The bike in this paint with a rider in this gear (kept: the same bike and rider share a material).</summary>
        public Material[] Look(int paintIndex, Color paint, int gear)
        {
            var wear = Sport ? SportGear : CruiserGear; gear = Mathf.Abs(gear) % wear.Length;
            int key = paintIndex * 16 + gear;
            if (looks.TryGetValue(key, out var made)) return made;
            var px = (Color[])colors.Clone();
            foreach (var s in slots)
            {
                if (s.Key == "Paint") px[s.Value] = paint;
                else if (s.Key.StartsWith("RiderSuit")) px[s.Value] = wear[gear].suit;
                else if (s.Key.StartsWith("RiderPants")) px[s.Value] = wear[gear].pants;
                else if (s.Key.StartsWith("Helmet")) px[s.Value] = wear[gear].helmet;
            }
            var tex = new Texture2D(Side, Side, TextureFormat.RGBA32, false, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "BikePalette" };
            tex.SetPixels(px); tex.Apply();
            // The saved material keeps the shader's gloss-map version in a finished build (Unity drops the ones no asset uses).
            var basis = Resources.Load<Material>("Bikes/BikePalette");
            var mat = basis != null ? new Material(basis) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.SetTexture("_BaseMap", tex); mat.SetColor("_BaseColor", Color.white);
            mat.SetTexture("_MetallicGlossMap", glossMap); mat.EnableKeyword("_METALLICSPECGLOSSMAP"); mat.SetFloat("_Smoothness", 1f);
            return looks[key] = new[] { mat };
        }
    }
}
