using System.Collections.Generic;
using UnityEngine;

namespace SurviveI95.Game
{
    /// <summary>
    /// One look of a traffic vehicle (7.8), read from Resources/Traffic/&lt;id&gt;_&lt;letter&gt;: our own models, made by
    /// Tools/blender/build_traffic.py. Each comes in three grades: near (see-through glass, a cabin with a driver, wheels
    /// that turn), mid and far. Every plain color of every vehicle sits in one small shared palette picture, so a car is
    /// three draws: its paint, its glass and everything else.
    /// </summary>
    public class TrafficBody
    {
        public const int Paint = 0, Glass = 1, Rest = 2;
        public class Axle { public Mesh Mesh; public Vector3 At; public float Radius; }

        /// <summary>Parts in the order paint, glass, rest. Far has the glass in with the rest (two parts) and the trailer in line.</summary>
        public Mesh Near, Mid, Far, Trailer, TrailerMid;
        public readonly List<Axle> Axles = new List<Axle>(), TrailerAxles = new List<Axle>();

        const int Side = 8;
        static readonly Dictionary<string, int> slots = new Dictionary<string, int>();
        static readonly Color[] colors = new Color[Side * Side], gloss = new Color[Side * Side];
        static Material[] people;

        /// <summary>Drivers: skin, hair and shirt (written in linear light, as the models' own colors are).</summary>
        static readonly (Color skin, Color hair, Color shirt)[] Looks =
        {
            (C(.50f, .29f, .19f), C(.030f, .018f, .011f), C(.09f, .14f, .26f)), (C(.17f, .085f, .05f), C(.008f, .007f, .006f), C(.55f, .55f, .54f)),
            (C(.58f, .36f, .26f), C(.34f, .22f, .10f), C(.33f, .035f, .03f)), (C(.32f, .175f, .10f), C(.012f, .009f, .008f), C(.035f, .035f, .04f)),
            (C(.56f, .35f, .25f), C(.38f, .37f, .36f), C(.16f, .24f, .17f)), (C(.085f, .042f, .027f), C(.006f, .005f, .005f), C(.60f, .33f, .05f)),
        };
        static Color C(float r, float g, float b) => new Color(r, g, b).gamma;
        public static int PeopleCount => Looks.Length;

        static readonly Dictionary<string, TrafficModels.Set> loaded = new Dictionary<string, TrafficModels.Set>();

        /// <summary>Reads one look into a traffic set, or null when there's no such model.</summary>
        public static TrafficModels.Set Load(string look)
        {
            if (loaded.TryGetValue(look, out var kept) && kept.Near != null) return kept;
            var prefab = Resources.Load<GameObject>("Traffic/" + look);
            if (prefab == null) return null;
            var parts = new Dictionary<string, Transform>();
            foreach (var t in prefab.GetComponentsInChildren<Transform>(true)) parts[t.name] = t;
            Mesh Whole(string name, bool two = false) => parts.TryGetValue(name, out var t) ? Join(t, look + "_" + name, two) : null;
            var b = new TrafficBody { Near = Whole("Near"), Mid = Whole("Mid"), Far = Whole("Far", true), Trailer = Whole("Trailer"), TrailerMid = Whole("TrailerMid") };
            if (b.Near == null || b.Mid == null || b.Far == null) return null;
            void Wheels(string name, List<Axle> to)
            {
                for (int i = 0; parts.TryGetValue(name + i, out var t); i++)
                {
                    var mesh = Join(t, look + "_" + name + i, true);
                    if (mesh != null) to.Add(new Axle { Mesh = mesh, At = t.localPosition, Radius = Mathf.Clamp(mesh.bounds.extents.y, .2f, .7f) });
                }
            }
            Wheels("Wheels_", b.Axles); Wheels("TWheels_", b.TrailerAxles);
            var set = new TrafficModels.Set { Body = b, Near = b.Near, Far = b.Far, SignalLeft = Lens(parts, "SignalL", look), SignalRight = Lens(parts, "SignalR", look), Brake = Lens(parts, "Brake", look), HighBeam = Lens(parts, "High", look) };
            if (b.Trailer != null)
            {
                set.HitchZ = parts.TryGetValue("Hitch", out var hitch) ? hitch.localPosition.z : 0f;
                set.Trailer = b.Trailer; set.TrailerBrake = Lens(parts, "TBrake", look);
                set.TrailerSignalLeft = Lens(parts, "TSignalL", look); set.TrailerSignalRight = Lens(parts, "TSignalR", look);
                set.Brake = Moved(set.TrailerBrake, set.HitchZ); // far off, the trailer's lamps are drawn with the whole vehicle
            }
            return loaded[look] = set;
        }

        static readonly Dictionary<string, Mesh> empties = new Dictionary<string, Mesh>();
        /// <summary>The full model with nobody in it, for a parked car.</summary>
        static Mesh Empty(string look, bool open = false)
        {
            if (!open && empties.TryGetValue(look, out var m) && m != null) return m;
            foreach (var t in Resources.Load<GameObject>("Traffic/" + look).GetComponentsInChildren<Transform>(true)) if (t.name == "Near") return open ? Join(t, look + "_Open", false, true, true) : empties[look] = Join(t, look + "_Empty", false, true);
            return null;
        }

        static readonly Dictionary<string, Mesh> brokens = new Dictionary<string, Mesh>();
        /// <summary>The full model after its driver went through the windshield (7.6): nobody in it, a hole on the driver's side, and
        /// the glass round the hole in a fourth part, for the cracks. A convertible's or a truck's too.</summary>
        public static Mesh Broken(string look)
        {
            if (brokens.TryGetValue(look, out var kept) && kept != null) return kept;
            var whole = Empty(look, true); if (whole == null) return null;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); whole.GetVertices(v); whole.GetNormals(n); whole.GetUVs(0, uv);
            var glass = whole.GetTriangles(Glass); var keep = new List<int>(); var pane = new List<int>(); var box = new Bounds(); bool any = false;
            for (int i = 0; i < glass.Length; i += 3)
            {
                Vector3 a = v[glass[i]], b = v[glass[i + 1]], c = v[glass[i + 2]], face = Vector3.Cross(b - a, c - a).normalized;
                bool front = Mathf.Abs(face.z) > .22f && Mathf.Abs(face.x) < .62f && (a.z + b.z + c.z) / 3f > whole.bounds.center.z * .5f; // the side windows face sideways, the back one is behind
                (front ? pane : keep).AddRange(new[] { glass[i], glass[i + 1], glass[i + 2] }); if (front) foreach (var p in new[] { a, b, c }) { if (!any) { box = new Bounds(p, Vector3.zero); any = true; } else box.Encapsulate(p); }
            }
            var mid = new Vector3(Mathf.Max(-.37f, box.min.x * .55f), Mathf.Lerp(box.min.y, box.max.y, .52f), box.center.z); float slope = box.size.magnitude > 0f ? Mathf.Sqrt(box.size.y * box.size.y + Mathf.Min(box.size.z, 1.2f) * Mathf.Min(box.size.z, 1.2f)) / Mathf.Max(.05f, box.size.y) : 1f;
            Vector2 On(Vector3 p) => new Vector2(p.x - mid.x, (p.y - mid.y) * slope); // flat on the glass, from the hole's middle
            var cracked = new List<int>();
            void Lay(Vector3 a, Vector3 b, Vector3 c, Vector3 na, Vector3 nb, Vector3 nc, int deep)
            {
                bool In(Vector3 p) { var q = On(p); return q.magnitude < .33f * ThrownBody.Ragged(Mathf.Atan2(q.y, q.x)); }
                int inside = (In(a) ? 1 : 0) + (In(b) ? 1 : 0) + (In(c) ? 1 : 0); if (inside == 3) return;
                if (deep > 0 && (inside > 0 || On((a + b + c) / 3f).magnitude < .55f)) { Vector3 ab = (a + b) / 2f, bc = (b + c) / 2f, ca = (c + a) / 2f, nab = (na + nb).normalized, nbc = (nb + nc).normalized, nca = (nc + na).normalized; Lay(a, ab, ca, na, nab, nca, deep - 1); Lay(ab, b, bc, nab, nb, nbc, deep - 1); Lay(ca, bc, c, nca, nbc, nc, deep - 1); Lay(ab, bc, ca, nab, nbc, nca, deep - 1); return; }
                if (inside > 1) return; foreach (var (p, q) in new[] { (a, na), (b, nb), (c, nc) }) { cracked.Add(v.Count); v.Add(p); n.Add(q); uv.Add(On(p) / ThrownBody.CrackSize + Vector2.one * .5f); }
            }
            for (int i = 0; i < pane.Count; i += 3) Lay(v[pane[i]], v[pane[i + 1]], v[pane[i + 2]], n[pane[i]], n[pane[i + 1]], n[pane[i + 2]], 2);
            var mesh = new Mesh { name = look + "_Broken", indexFormat = v.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.subMeshCount = 4; mesh.SetTriangles(whole.GetTriangles(Paint), Paint); mesh.SetTriangles(keep, Glass); mesh.SetTriangles(whole.GetTriangles(Rest), Rest); mesh.SetTriangles(cracked, 3);
            mesh.RecalculateBounds(); mesh.UploadMeshData(true); Object.Destroy(whole); return brokens[look] = mesh;
        }

        static Mesh Join(Transform part, string name, bool two, bool empty = false, bool open = false)
        {
            var filter = part.GetComponent<MeshFilter>(); var shown = part.GetComponent<MeshRenderer>();
            if (filter == null || shown == null || filter.sharedMesh == null) return null;
            var m = filter.sharedMesh; var mats = shown.sharedMaterials; var mv = m.vertices; var mn = m.normals;
            var v = new List<Vector3>(mv.Length); var n = new List<Vector3>(mv.Length); var uv = new List<Vector2>(mv.Length);
            var tris = new[] { new List<int>(), new List<int>(), new List<int>() }; var to = new int[mv.Length];
            for (int sub = 0; sub < m.subMeshCount; sub++)
            {
                var mat = mats[Mathf.Min(sub, mats.Length - 1)]; string kind = NameOf(mat); int slot = Slot(mat);
                if (empty && (kind == "Skin" || kind == "Hair" || kind == "Shirt")) continue;
                var list = tris[kind == "Paint" ? Paint : kind == "Glass" && !two ? Glass : Rest];
                var at = new Vector2((slot % Side + .5f) / Side, (slot / Side + .5f) / Side);
                for (int i = 0; i < to.Length; i++) to[i] = -1;
                foreach (int i in m.GetTriangles(sub))
                {
                    if (to[i] < 0) { to[i] = v.Count; v.Add(mv[i]); n.Add(mn.Length == mv.Length ? mn[i] : Vector3.up); uv.Add(at); }
                    list.Add(to[i]);
                }
            }
            if (v.Count == 0) return null;
            var mesh = new Mesh { name = name, indexFormat = v.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv);
            if (two) { mesh.subMeshCount = 2; mesh.SetTriangles(tris[Paint], 0); mesh.SetTriangles(tris[Rest], 1); }
            else { mesh.subMeshCount = 3; for (int i = 0; i < 3; i++) mesh.SetTriangles(tris[i], i); }
            mesh.RecalculateBounds(); if (!open) mesh.UploadMeshData(true); // open: still to be worked on
            return mesh;
        }

        /// <summary>A lit lamp: the model holds it a hair proud of the lens it lights. Null when the vehicle has none there.</summary>
        static Mesh Lens(Dictionary<string, Transform> parts, string name, string look)
        {
            if (!parts.TryGetValue(name, out var t)) return null;
            var f = t.GetComponent<MeshFilter>(); if (f == null || f.sharedMesh == null || f.sharedMesh.vertexCount == 0) return null;
            var m = f.sharedMesh; var mesh = new Mesh { name = look + "_" + name };
            var all = new List<int>(); for (int i = 0; i < m.subMeshCount; i++) all.AddRange(m.GetTriangles(i));
            mesh.SetVertices(new List<Vector3>(m.vertices)); mesh.SetNormals(new List<Vector3>(m.normals)); mesh.SetTriangles(all, 0); mesh.RecalculateBounds();
            return mesh;
        }

        static Mesh Moved(Mesh m, float z)
        {
            if (m == null) return null;
            var at = m.vertices; for (int i = 0; i < at.Length; i++) at[i].z += z;
            var mesh = new Mesh { name = m.name + "_far" }; mesh.SetVertices(new List<Vector3>(at)); mesh.SetNormals(new List<Vector3>(m.normals)); mesh.SetTriangles(m.GetTriangles(0), 0); mesh.RecalculateBounds();
            return mesh;
        }

        static string NameOf(Material m) => m != null ? m.name.Replace(" (Instance)", "") : "none";

        static int Slot(Material m)
        {
            string key = NameOf(m);
            if (slots.TryGetValue(key, out int i)) return i;
            i = slots[key] = Mathf.Min(slots.Count, Side * Side - 1); people = null; // the palette picture needs this color too
            float Get(string a, string b, float or) => m == null ? or : m.HasProperty(a) ? m.GetFloat(a) : m.HasProperty(b) ? m.GetFloat(b) : or;
            var c = m == null ? Color.gray : m.HasProperty("baseColorFactor") ? m.GetColor("baseColorFactor") : m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.gray;
            float smooth = m != null && m.HasProperty("roughnessFactor") ? 1f - m.GetFloat("roughnessFactor") : Get("_Smoothness", "_Glossiness", .4f), metal = Get("metallicFactor", "_Metallic", 0f);
            if (key == "Glass") { c = new Color(.05f, .07f, .09f); smooth = .9f; metal = 0f; } // far off, glass is as dark as the old traffic's
            c.a = 1f; colors[i] = c; gloss[i] = new Color(metal, metal, metal, smooth);
            return i;
        }

        /// <summary>Everything but paint and glass, with this driver at the wheel. Asked for after every look is loaded.</summary>
        public static Material Palette(int who)
        {
            if (people == null || people[0] == null)
            {
                people = new Material[Looks.Length];
                var glossMap = new Texture2D(Side, Side, TextureFormat.RGBA32, false, true) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "TrafficGloss" };
                glossMap.SetPixels(gloss); glossMap.Apply();
                var basis = Resources.Load<Material>("Bikes/BikePalette"); // saved with the gloss-map version of the shader (see BikeKit)
                for (int p = 0; p < people.Length; p++)
                {
                    var px = (Color[])colors.Clone();
                    if (slots.TryGetValue("Skin", out int s)) px[s] = Looks[p].skin;
                    if (slots.TryGetValue("Hair", out s)) px[s] = Looks[p].hair;
                    if (slots.TryGetValue("Shirt", out s)) px[s] = Looks[p].shirt;
                    var tex = new Texture2D(Side, Side, TextureFormat.RGBA32, false, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "TrafficPalette" };
                    tex.SetPixels(px); tex.Apply();
                    var mat = basis != null ? new Material(basis) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
                    mat.name = "TrafficPalette" + p; mat.enableInstancing = true;
                    mat.SetTexture("_BaseMap", tex); mat.SetColor("_BaseColor", Color.white);
                    mat.SetTexture("_MetallicGlossMap", glossMap); mat.EnableKeyword("_METALLICSPECGLOSSMAP"); mat.SetFloat("_Smoothness", 1f);
                    if (SurfaceKit.Surface != null) { mat.shader = SurfaceKit.Surface; SurfaceKit.Style(mat, SurfaceKit.Kind.Plain); }
                    people[p] = mat;
                }
            }
            return people[Mathf.Abs(who) % people.Length];
        }

        static Material seeThrough;
        /// <summary>Car glass you can see in through.</summary>
        public static Material ClearGlass()
        {
            if (seeThrough != null) return seeThrough;
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "TrafficGlass", enableInstancing = true };
            m.SetColor("_BaseColor", new Color(.03f, .045f, .05f, .55f)); m.SetFloat("_Smoothness", .93f); m.SetFloat("_Metallic", 0f);
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f); m.SetOverrideTag("RenderType", "Transparent");
            m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha); m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha); m.SetInt("_ZWrite", 0);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            m.SetShaderPassEnabled("DepthOnly", false); m.SetShaderPassEnabled("DepthNormals", false); m.SetShaderPassEnabled("ShadowCaster", false);
            return seeThrough = m;
        }

        /// <summary>One complete standing vehicle (a parked car, a customer at a pump): model, glass, driver and wheels, with
        /// the simpler model further off. Its middle on the ground is the origin, z is forward. Any shape number will do; the
        /// wheels are children named Wheels, to turn about x. A kind without a model gets the simple shape.</summary>
        public static GameObject Vehicle(SurviveI95.Data.VehicleDefinition def, Color paint, int shape, bool driver = true)
        {
            shape = Mathf.Abs(shape); var root = new GameObject(def.id);
            GameObject Piece(string name, Mesh mesh, Material[] mats, Transform parent, Vector3 at)
            {
                var g = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)); g.transform.SetParent(parent, false); g.transform.localPosition = at;
                g.GetComponent<MeshFilter>().sharedMesh = mesh; g.GetComponent<MeshRenderer>().sharedMaterials = mats; return g;
            }
            int count = 0; while (count < 26 && Load(def.id + "_" + (char)('a' + count)) != null) count++;
            var basic = TrafficModels.Materials(paint);
            if (count == 0)
            {
                var simple = TrafficModels.Create(def); Piece("Body", simple.Near, basic, root.transform, Vector3.zero);
                if (simple.Trailer != null) Piece("Trailer", simple.Trailer, basic, root.transform, new Vector3(0f, 0f, simple.HitchZ));
                return root;
            }
            string look = def.id + "_" + (char)('a' + shape % count); var set = Load(look); var b = set.Body; var rest = Palette(shape / count);
            var near = new[] { basic[0], ClearGlass(), rest }; var two = new[] { basic[0], rest };
            var close = new GameObject("Near").transform; close.SetParent(root.transform, false);
            Piece("Body", driver ? b.Near : Empty(look), near, close, Vector3.zero);
            foreach (var a in b.Axles) Piece("Wheels", a.Mesh, two, close, a.At);
            if (b.Trailer != null)
            {
                var tr = Piece("Trailer", b.Trailer, near, close, new Vector3(0f, 0f, set.HitchZ)).transform;
                foreach (var a in b.TrailerAxles) Piece("Wheels", a.Mesh, two, tr, a.At);
            }
            var far = Piece("Far", b.Far, two, root.transform, Vector3.zero);
            var lod = root.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(.06f, close.GetComponentsInChildren<Renderer>()), new LOD(.004f, new Renderer[] { far.GetComponent<MeshRenderer>() }) });
            lod.RecalculateBounds();
            return root;
        }
    }
}
