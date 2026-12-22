using System.Collections.Generic;
using UnityEngine;

namespace SurviveI95.Game
{
    /// <summary>
    /// The garage (7b.4): a turntable in a dark room far under the map, lit from three sides, with a wall behind that takes
    /// the vehicle's color. The models are the ones you drive, made ready while the title plays so moving the cursor swaps
    /// them within a frame.
    /// </summary>
    public class MenuStage : MonoBehaviour
    {
        static readonly Vector3 At = new Vector3(0f, -900f, 0f);
        readonly Dictionary<string, GameObject> shown = new Dictionary<string, GameObject>();
        Transform table; Material wall, ring; Light key, rim, fill; Color wallNow, wallTo; float turn, kick; string current = "";
        PlayerCar car;
        public Transform Table => table;

        public void Build(PlayerCar owner)
        {
            car = owner; transform.position = At;
            var lit = Shader.Find("Universal Render Pipeline/Lit"); var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            var floor = Solid(PrimitiveType.Cylinder, "Floor", new Vector3(0f, -.06f, 0f), new Vector3(60f, .05f, 60f), new Material(lit)); floor.SetColor("_BaseColor", new Color(.018f, .02f, .024f)); floor.SetFloat("_Smoothness", .2f);
            table = new GameObject("Table").transform; table.SetParent(transform, false);
            var disc = Solid(PrimitiveType.Cylinder, "Disc", new Vector3(0f, -.03f, 0f), new Vector3(7.2f, .03f, 7.2f), new Material(lit)); disc.SetColor("_BaseColor", new Color(.05f, .052f, .06f)); disc.SetFloat("_Smoothness", .5f); disc.SetFloat("_Metallic", .4f);
            ring = Solid(PrimitiveType.Cylinder, "Ring", new Vector3(0f, -.045f, 0f), new Vector3(7.5f, .03f, 7.5f), new Material(unlit));
            // The wall: a gradient, bright at the floor line and gone by the top.
            wall = Solid(PrimitiveType.Quad, "Wall", new Vector3(0f, 7.4f, 16f), new Vector3(70f, 15f, 1f), new Material(unlit)); wall.SetTexture("_BaseMap", Gradient());
            foreach (var r in GetComponentsInChildren<MeshRenderer>()) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; if (r.name == "Wall") wallR = r.transform; }
            key = Spot("Key", new Vector3(-4.5f, 6.5f, -5.5f), 210f, 62f, new Color(1f, .96f, .9f), true);
            fill = Spot("Fill", new Vector3(6.5f, 3.6f, -4.5f), 80f, 70f, new Color(.75f, .85f, 1f), false);
            rim = Spot("Rim", new Vector3(2.5f, 5.5f, 6.5f), 190f, 70f, Color.white, false);
            gameObject.SetActive(false);
        }
        Transform wallR;

        Material Solid(PrimitiveType kind, string name, Vector3 pos, Vector3 size, Material m)
        {
            var g = GameObject.CreatePrimitive(kind); g.name = name; Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(transform, false); g.transform.localPosition = pos; g.transform.localScale = size;
            g.GetComponent<MeshRenderer>().sharedMaterial = m; return m;
        }

        Light Spot(string name, Vector3 at, float power, float angle, Color c, bool shadow)
        {
            var l = new GameObject(name).AddComponent<Light>(); l.transform.SetParent(transform, false); l.transform.localPosition = at;
            l.transform.localRotation = Quaternion.LookRotation(new Vector3(0f, .5f, 0f) - at); l.type = LightType.Spot; l.range = 26f; l.spotAngle = angle; l.innerSpotAngle = angle * .5f;
            l.intensity = power; l.color = c; l.shadows = shadow ? LightShadows.Soft : LightShadows.None; return l;
        }

        static Texture2D Gradient()
        {
            var t = new Texture2D(4, 128, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 128; y++) for (int x = 0; x < 4; x++) { float k = y / 127f, v = Mathf.Pow(1f - k, 2.2f) * .95f + .02f; t.SetPixel(x, y, new Color(v, v, v, 1f)); }
            t.Apply(); return t;
        }

        /// <summary>Makes one vehicle's display copy ahead of time (it stays hidden).</summary>
        public void Prepare(string id)
        {
            if (shown.ContainsKey(id)) return;
            GameObject g = null;
            var prefab = Resources.Load<GameObject>("Cars/" + id) ?? Resources.Load<GameObject>("Bikes/" + id);
            if (prefab != null) { g = Instantiate(prefab, table); }
            else if (id == "sedan") g = car.CopyFamilySedan(table);
            if (g == null) { g = new GameObject(id + " (no model)"); g.transform.SetParent(table, false); }
            g.name = "Show_" + id; g.transform.localPosition = Vector3.zero; g.transform.localRotation = Quaternion.identity;
            foreach (var t in g.GetComponentsInChildren<Transform>(true)) if (t.name.StartsWith("Stop_Thigh") || t.name.StartsWith("Stop_Shin")) t.gameObject.SetActive(false); // the leg for red lights
            foreach (var c in g.GetComponentsInChildren<Camera>(true)) Destroy(c.gameObject);
            // In the middle of the table, wheels on it.
            bool any = false; var b = new Bounds();
            foreach (var r in g.GetComponentsInChildren<Renderer>()) { if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); }
            if (any && id == "sedan") b.min = new Vector3(b.min.x, WheelBottom(g, b.min.y), b.min.z); // its seats' boxes reach lower than its tires
            if (any) g.transform.position -= new Vector3(b.center.x - table.position.x, b.min.y - table.position.y, b.center.z - table.position.z);
            g.SetActive(false); shown[id] = g;
        }

        /// <summary>Tests: the lowest parts of the model on show, metres above the table.</summary>
        public string Lowest()
        {
            var l = new List<(float, string)>(); foreach (var r in shown[current].GetComponentsInChildren<Renderer>()) l.Add((r.bounds.min.y - table.position.y, r.name));
            l.Sort((a, b) => a.Item1.CompareTo(b.Item1)); var sb = new System.Text.StringBuilder(current + ": "); for (int i = 0; i < Mathf.Min(8, l.Count); i++) sb.Append(System.FormattableString.Invariant($"{l[i].Item2} {l[i].Item1:F2}, ")); return sb.ToString();
        }

        public void Show(string id, Color? paint, Color mood)
        {
            Prepare(id);
            if (id != current) { if (shown.TryGetValue(current, out var old)) old.SetActive(false); shown[id].SetActive(true); current = id; kick = 1f; }
            CarPaint.Apply(shown[id].transform, paint);
            wallTo = mood;
        }

        // The lowest point of the wheels themselves, vertex by vertex where the mesh allows it.
        float WheelBottom(GameObject g, float otherwise)
        {
            float low = float.MaxValue;
            for (int i = 1; i < g.transform.childCount; i++) // the first child is the body
                foreach (var f in g.transform.GetChild(i).GetComponentsInChildren<MeshFilter>())
                {
                    if (f.sharedMesh == null) continue;
                    if (f.sharedMesh.isReadable) foreach (var v in f.sharedMesh.vertices) low = Mathf.Min(low, f.transform.TransformPoint(v).y);
                    else low = Mathf.Min(low, f.GetComponent<Renderer>().bounds.min.y);
                }
            return low < float.MaxValue ? low : otherwise;
        }

        public void Open(bool on) { gameObject.SetActive(on); if (on) { turn = 205f; wallNow = wallTo; } }

        /// <summary>Turns the table and points the camera. Called by the menu each frame.</summary>
        public void Frame(Camera cam, float dt)
        {
            kick = Mathf.MoveTowards(kick, 0f, dt * 4.5f); turn += dt * (16f + 260f * kick * kick); // a new pick spins in
            table.localRotation = Quaternion.Euler(0f, turn, 0f);
            wallNow = Color.Lerp(wallNow, wallTo, 1f - Mathf.Exp(-dt * 14f));
            wall.SetColor("_BaseColor", wallNow); ring.SetColor("_BaseColor", Color.Lerp(wallNow, Color.white, .35f) * 1.5f); rim.color = Color.Lerp(wallNow, Color.white, .45f);
            bool bike = current.StartsWith("motorcycle"); float back = bike ? 4.9f : current == "pickup" ? 9.8f : 8.6f, up = bike ? 1.35f : 1.9f, aim = bike ? .72f : .78f;
            // The vehicle sits left of the middle: the figures are on the right.
            cam.transform.position = At + new Vector3(back * .19f, up, -back); cam.transform.rotation = Quaternion.LookRotation(At + new Vector3(back * .19f, aim, 0f) - cam.transform.position);
            cam.fieldOfView = 36f - 3f * kick; cam.nearClipPlane = .3f;
            wallR.rotation = Quaternion.LookRotation(Vector3.forward);
        }
    }
}
