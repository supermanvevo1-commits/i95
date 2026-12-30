using System.Collections.Generic;
using SurviveI95.Sim;
using SurviveI95.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace SurviveI95.Game
{
    /// <summary>
    /// Draws the truck yards and the gas station (10.5d) as the player gets near, opens the exit road's wall at their driveways,
    /// lights them after dark, keeps the station's price sign right, and puts a blue GAS sign on the highway before its exit.
    /// Everything is built while the game runs, so the road doesn't need rebuilding.
    /// </summary>
    public partial class SiteView : MonoBehaviour
    {
        const float BuildWithin = 1600f, DropBeyond = 2600f;
        PlayerCar car; DayNight dayNight; Font font; readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
        class Built { public GameObject Root; public List<Light> Lights = new List<Light>(), Indoors = new List<Light>(); public StoreClerk Clerk; public CrowdView Crowd; public Material Brand, Neon, Truck; public List<Mesh> Parts = new List<Mesh>(); public List<Renderer> Near = new List<Renderer>(); public Dictionary<string, TextMesh> Keyed = new Dictionary<string, TextMesh>(); public Shelved Shelves; }
        /// <summary>A store's stock as it stands: every thing on the shelves, and the drawings they are part of.</summary>
        public class Shelved { public RouteSite Site; public Transform Root; public List<SiteGeo.Item> Stock; public Dictionary<string, Mesh> Drawn = new Dictionary<string, Mesh>(); }
        public Shelved ShelvesAt(RouteSite site) => site != null && built.TryGetValue(site, out var b) ? b.Shelves : null;
        public Material ShelfMaterial(RouteSite site, string sheet) => site != null ? MatFor(site, sheet) : mats["white"];
        /// <summary>What the register's screen says to you.</summary>
        public void Till(RouteSite site, string says) { if (site != null && built.TryGetValue(site, out var b) && b.Keyed.TryGetValue("till", out var t) && t.text != says) t.text = says; }
        readonly Dictionary<RouteSite, Built> built = new Dictionary<RouteSite, Built>(); bool cut; int cutTriangles;
        float next;

        void Start()
        {
            car = GetComponent<PlayerCar>(); font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var lit = Shader.Find("Universal Render Pipeline/Lit"); var sign = Shader.Find("SurviveI95/SignText"); if (sign != null) words = new Material(sign) { mainTexture = font.material.mainTexture };
            Material M(string name, Color c, float smooth = .2f, float metal = 0f, float glow = 0f)
            {
                var m = new Material(lit) { name = "Site_" + name }; m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal);
                if (glow > 0f) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", c * glow); }
                // The game's own surface: a little unevenness, and rain wets what's outside (the canopy keeps its own ground dry).
                if (SurfaceKit.Surface != null)
                {
                    bool ground = name == "asphalt" || name == "concrete" || name == "yellow" || name == "white", inside = name == "tile" || name == "ceiling" || name.StartsWith("goods");
                    m.shader = SurfaceKit.Surface; SurfaceKit.Grain(m, ground ? .1f : .006f, ground ? .5f : 1f, ground ? .1f : .05f, ground ? .1f : .04f); m.SetFloat("_Parallax", inside ? 0f : ground ? 1f : .4f); m.SetFloat("_DetailAlbedoMapScale", 0f);
                }
                return mats[name] = m;
            }
            M("asphalt", new Color(.225f, .222f, .215f), .1f); M("concrete", new Color(.55f, .54f, .51f), .15f); M("white", new Color(.85f, .85f, .82f)); M("yellow", new Color(.9f, .68f, .1f)); M("red", new Color(.75f, .1f, .08f));
            M("wall", new Color(.78f, .77f, .72f), .25f); M("trim", new Color(.16f, .27f, .42f), .3f); M("trailer", new Color(.88f, .89f, .9f), .45f); M("door", new Color(.62f, .64f, .66f), .35f); M("dooropen", new Color(.98f, .85f, .55f), .2f, 0f, .55f);
            M("dark", new Color(.05f, .05f, .055f), .25f); M("steel", new Color(.5f, .52f, .54f), .45f, .6f); M("green", new Color(.08f, .45f, .16f), .35f, 0f, .2f); M("brand", new Color(.05f, .38f, .2f), .5f, 0f, .12f); M("sign", new Color(.07f, .16f, .3f), .4f, 0f, .1f); M("wood", new Color(.55f, .4f, .24f));
            M("lamp", new Color(1f, .97f, .88f), .3f, 0f, .4f); M("glow", new Color(1f, .93f, .75f), .6f, 0f, .35f);
            // Inside the store (10.8): floor, ceiling, and packets in six colors.
            M("tile", new Color(.66f, .65f, .6f), .55f); M("ceiling", new Color(.82f, .82f, .8f), .1f, 0f, .12f);
            M("goods1", new Color(.78f, .12f, .1f), .4f); M("goods2", new Color(.93f, .7f, .08f), .4f); M("goods3", new Color(.1f, .35f, .7f), .4f); M("goods4", new Color(.13f, .5f, .22f), .4f); M("goods5", new Color(.88f, .87f, .82f), .4f); M("goods6", new Color(.75f, .33f, .08f), .4f);
            // Chain link from a few meters away is a grey haze, and the store's glass is barely there.
            // What dresses a station up: plants, painted pavement, lights in color, the animal on the roof and the picture on the wall.
            M("grass", new Color(.24f, .36f, .11f), .05f); M("mulch", new Color(.24f, .13f, .07f), .05f); M("leaf", new Color(.2f, .42f, .1f), .3f); M("leafdark", new Color(.09f, .26f, .08f), .3f); M("leafdry", new Color(.5f, .42f, .2f), .1f); M("trunk", new Color(.42f, .35f, .27f), .08f); M("flower", new Color(.88f, .1f, .42f), .2f); M("flower2", new Color(.98f, .55f, .1f), .2f); M("terracotta", new Color(.62f, .29f, .17f), .15f);
            M("patch", new Color(.17f, .17f, .172f), .1f); M("tar", new Color(.035f, .035f, .035f), .5f); M("bluepaint", new Color(.06f, .2f, .62f), .2f); M("rope", new Color(.68f, .57f, .38f), .1f); M("cream", new Color(.93f, .88f, .75f), .3f); M("tile2", new Color(.42f, .41f, .39f), .6f);
            M("neon", Color.white, .5f, 0f, 1f); M("neonpink", new Color(1f, .16f, .3f), .5f, 0f, 2f); M("bulb", new Color(1f, .82f, .5f), .5f, 0f, 1f); M("truckpaint", Color.white, .55f); M("slush1", new Color(.95f, .1f, .25f), .8f, 0f, .35f); M("slush2", new Color(.08f, .5f, .95f), .8f, 0f, .35f); M("slush3", new Color(.45f, .9f, .1f), .8f, 0f, .35f);
            M("gator", new Color(.2f, .4f, .13f), .55f); M("gatordark", new Color(.1f, .22f, .07f), .5f); M("gatorbelly", new Color(.82f, .78f, .5f), .5f); M("orange", new Color(.96f, .45f, .04f), .5f); M("pelican", new Color(.6f, .56f, .52f), .45f); M("pelicandark", new Color(.34f, .3f, .29f), .4f); M("flamingo", new Color(.98f, .42f, .52f), .5f); M("flamingodark", new Color(.88f, .22f, .38f), .5f);
            M("mural1", new Color(.27f, .13f, .42f)); M("mural2", new Color(.6f, .17f, .46f)); M("mural3", new Color(.92f, .32f, .38f)); M("mural4", new Color(.98f, .53f, .26f)); M("mural5", new Color(1f, .76f, .36f)); M("muralsun", new Color(1f, .9f, .55f)); M("muralsea", new Color(.08f, .3f, .45f));
            Clear(M("stain", new Color(.02f, .02f, .025f, .4f), .55f)); Clear(M("mesh", new Color(.6f, .62f, .64f, .2f), .3f, .4f)); Clear(M("glass", new Color(.55f, .68f, .7f, .13f), .92f));
        }

        static void Clear(Material link)
        {
            link.SetFloat("_Surface", 1f); link.SetFloat("_Blend", 0f); link.SetOverrideTag("RenderType", "Transparent"); link.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha); link.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha); link.SetInt("_ZWrite", 0); link.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); link.renderQueue = (int)RenderQueue.Transparent;
        }

        void Update()
        {
            if (car == null || car.Path == null) return;
            if (!cut) { cut = true; OpenWalls(); GasSigns(); ClearPlants(); }
            Raise(); foreach (var kv in built) if (kv.Key.Row.rough && kv.Value.Indoors.Count > 3 && car.OnFoot) { float n = Mathf.PerlinNoise(Time.time * 7f, 3f); kv.Value.Indoors[3].intensity = car.Night > .5f && n < .42f ? 8f * Mathf.Clamp01(n * 2f - .3f) : 8f; } // the tube nobody has replaced
            if (Time.unscaledTime < next) return; next = Time.unscaledTime + (car.OnFoot ? .1f : .5f);
            float at = car.Sim.RouteS; if (dayNight == null) dayNight = FindAnyObjectByType<DayNight>(); bool night = dayNight != null && dayNight.LampsOn > .5f;
            foreach (var site in car.Path.Sites)
            {
                float off = Mathf.Abs(site.Exit.divergeS + site.Row.at - at);
                if (off < BuildWithin && underway == null && !built.ContainsKey(site) && !failed.Contains(site)) { underway = site; raising = Build(site); break; } // one at a time
                if (built.TryGetValue(site, out var old) && (off > DropBeyond || old.Crowd != null && old.Crowd.Stale && (car.InMenu || off > 200f))) { foreach (var part in old.Parts) Destroy(part); foreach (var own in new[] { old.Brand, old.Neon, old.Truck }) if (own != null) Destroy(own); Destroy(old.Root); built.Remove(site); break; }
                if (!built.TryGetValue(site, out var b)) continue;
                foreach (var l in b.Lights) l.enabled = night && off < 500f; bool close = car.Sim.Site == site || car.Sim.CurrentJunction == site.Exit && car.Sim.Current != null; bool inside = close && car.OnFoot; for (int i = 0; i < b.Indoors.Count; i++) b.Indoors[i].enabled = inside || i % 2 == 0 && (close || night && off < 300f); /* from outside the front row does */
                foreach (var r in b.Near) r.enabled = close || off < 220f; if (b.Clerk != null && b.Clerk.gameObject.activeSelf != close) b.Clerk.gameObject.SetActive(close);
                if (site.IsStation && car.Shop != null) { Screens(site, b); var till = car.Shop.StationOf(site); Put(b, "regular", till.Price(false)); Put(b, "diesel", till.Price(true)); foreach (var bay in site.Bays) if (b.Keyed.TryGetValue("seal " + bay.Name, out var seal)) { bool open = car.Shop.Tampered(bay); string says = open ? "VOID VOID" : "SEALED"; if (seal.text != says) { seal.text = says; seal.color = open ? new Color(.75f, .05f, .05f) : new Color(.1f, .3f, .75f); } } }
            }
            Glows(night); Air(night); float glow = night ? 1f : .25f; foreach (var b in built.Values) { if (b.Brand != null) b.Brand.SetColor("_EmissionColor", b.Brand.GetColor("_BaseColor") * (night ? .9f : .12f)); if (b.Neon != null) b.Neon.SetColor("_EmissionColor", b.Neon.GetColor("_BaseColor") * (night ? 3.2f : .8f)); } mats["bulb"].SetColor("_EmissionColor", new Color(1f, .74f, .4f) * (night ? 5f : 1f)); mats["neonpink"].SetColor("_EmissionColor", new Color(1f, .12f, .25f) * (night ? 4f : 2f)); mats["lamp"].SetColor("_EmissionColor", new Color(1f, .95f, .82f) * (glow * 3f)); mats["glow"].SetColor("_EmissionColor", new Color(1f, .9f, .68f) * (glow * 1.3f));
        }

        // The pumps' own screens: yours counts what you're putting in, everybody else's what they are.
        void Screens(RouteSite site, Built b)
        {
            foreach (var bay in site.Bays)
            {
                if (!b.Keyed.TryGetValue("screen " + bay.Name, out var t)) continue; float gal = -1f, price = car.Shop.StationOf(site).Price(false); if (car.Shop.Here == site && car.Shop.Pump == bay && car.Shop.Gallons > 0f) { gal = car.Shop.Gallons; price = car.Shop.Dollars / Mathf.Max(.001f, gal); }
                else if (b.Crowd != null && b.Crowd.Crowd != null) foreach (var v in b.Crowd.Crowd.Cars) if (v.Pump == bay && v.Pumped > 0f) gal = v.Pumped; if (gal < 0f) continue;
                string s = System.FormattableString.Invariant($"${gal * price:0.00}\n{gal:0.000} GAL"); if (t.text != s) t.text = s;
            }
        }

        static void Put(Built b, string key, float price) { if (b.Keyed.TryGetValue(key, out var t)) { string s = price.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture); if (t.text != s) t.text = s; } }

        // A station is a third of a million corners. Its shapes are worked out on another thread and handed to the screen a few
        // milliseconds a frame, so coming up on one at speed doesn't make the picture hitch.
        IEnumerator<bool> raising; RouteSite underway; readonly HashSet<RouteSite> failed = new HashSet<RouteSite>(); float worst;
        void Raise()
        {
            if (raising == null) return; var t = System.Diagnostics.Stopwatch.StartNew(); bool more = true;
            while ((more = raising.MoveNext()) && raising.Current && t.Elapsed.TotalMilliseconds < 2.5) { }
            worst = Mathf.Max(worst, (float)t.Elapsed.TotalMilliseconds); if (!more) { raising = null; underway = null; }
        }

        /// <summary>Yields true when there's more to do right away, false when it's waiting for something.</summary>
        IEnumerator<bool> Build(RouteSite site)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew(); worst = 0f; _ = StoreVisit.Goods; // read here: the shapes are worked out on another thread
            var shapes = System.Threading.Tasks.Task.Run(() => { var g = new SiteGeo(site); if (site.IsStation) foreach (var kv in g.Parts) LayTexture(kv.Value, kv.Key == "tile"); if (site.IsStation) site.Bumps = g.Bumps(); return g; });
            var people = new List<ResourceRequest>(); if (site.Store != null) { people.Add(Resources.LoadAsync<GameObject>("People/clerk")); foreach (string id in CrowdView.Cast) people.Add(Resources.LoadAsync<GameObject>("People/" + id)); }
            while (!shapes.IsCompleted) yield return false; if (shapes.IsFaulted) { failed.Add(site); Debug.LogException(shapes.Exception.InnerException); yield break; }
            var geo = shapes.Result; long thought = clock.ElapsedMilliseconds; var b = new Built { Root = new GameObject("Site_" + site.Row.id) }; var root = b.Root.transform;
            root.SetPositionAndRotation(site.Origin, Quaternion.LookRotation(site.Along, Vector3.up)); int corners = 0;
            foreach (var kv in geo.Parts)
            {
                var g = new GameObject(kv.Key); g.transform.SetParent(root, false); var m = new Mesh { name = site.Row.id + "_" + kv.Key }; corners += kv.Value.V.Count;
                if (kv.Value.V.Count > 65000) m.indexFormat = IndexFormat.UInt32;
                m.SetVertices(kv.Value.V); m.SetNormals(kv.Value.N); m.SetTriangles(kv.Value.T, 0); m.RecalculateBounds(); b.Parts.Add(m); if (site.Store != null) { if (b.Shelves == null) b.Shelves = new Shelved { Site = site, Root = root, Stock = geo.Stock }; b.Shelves.Drawn[kv.Key] = m; if (kv.Key == "goods" || kv.Key == "wares" || kv.Key == "drinks" || kv.Key == "tickets") m.MarkDynamic(); }
                var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = kv.Key == "brand" ? BrandOf(site, b) : kv.Key == "neon" && site.IsStation ? NeonOf(site, b) : kv.Key == "truckpaint" ? TruckOf(site, b) : MatFor(site, kv.Key);
                if (kv.Value.U.Count > 0 && r.sharedMaterial.GetTexture("_BaseMap") != null) { m.SetUVs(0, kv.Value.U); m.SetTangents(kv.Value.Tan); } g.AddComponent<MeshFilter>().sharedMesh = m;
                if (NoShadow.Contains(kv.Key) || kv.Key == "mesh" || kv.Key == "glass" || kv.Key == "white" || kv.Key == "yellow" || kv.Key == "asphalt" || kv.Key == "stain" || kv.Key == "tar" || kv.Key == "patch" || kv.Key == "bulb") r.shadowCastingMode = ShadowCastingMode.Off;
                if (site.IsStation && Small.Contains(kv.Key)) b.Near.Add(r); yield return true;
            }
            foreach (var l in geo.Labels) { var t = Words(root, l.Text, l.At, l.Yaw, l.Size, l.Ink); if (l.Key != null) b.Keyed[l.Key] = t; yield return true; }
            void Lamp(string name, Vector3 at, float range, float power, Color color, float angle, float inner, List<Light> to)
            {
                var l = new GameObject(name).AddComponent<Light>(); l.transform.SetParent(root, false); l.transform.localPosition = at; l.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); l.type = angle > 0f ? LightType.Spot : LightType.Point; if (angle > 0f) { l.spotAngle = angle; l.innerSpotAngle = inner; }
                l.range = range; l.intensity = power; l.color = color; l.shadows = LightShadows.None; l.enabled = false; to.Add(l);
            }
            float lot = site.Row.style == "night" ? 30f : site.Row.style == "neon" ? 24f : 58f; foreach (var at in geo.Lamps) { Lamp("LotLight", at, at.y < 7f ? 15f : 28f, lot, new Color(1f, .93f, .8f), 130f, 60f, b.Lights); yield return true; }
            foreach (var a in geo.Shines) { Lamp("Shine", a.At, a.Range, a.Power, a.Color, a.Down ? 120f : 0f, 30f, b.Lights); yield return true; }
            foreach (var at in geo.Indoors) { Lamp("StoreLight", at + Vector3.up * .32f, 12f, 8f, new Color(1f, .97f, .9f), 178f, 150f, b.Indoors); yield return true; }
            while (people.Exists(p => !p.isDone)) yield return false;
            if (site.Store != null) { b.Clerk = new GameObject("Clerk").AddComponent<StoreClerk>(); b.Clerk.transform.SetParent(root, false); b.Clerk.Init(car, site); b.Clerk.gameObject.SetActive(false); yield return true; b.Crowd = new GameObject("Crowd").AddComponent<CrowdView>(); b.Crowd.transform.SetParent(root, false); b.Crowd.Init(car, site, b.Clerk, mats["dark"]); b.Clerk.Crowd = b.Crowd.Crowd; }
            built[site] = b; next = 0f; took = $"{site.Row.id} worked out in {thought} ms aside, up after {clock.ElapsedMilliseconds} ms, longest piece {worst:F1} ms, {corners} corners, {b.Lights.Count}+{b.Indoors.Count} lights";
        }

        static Color Hex(string s, Color or) => !string.IsNullOrEmpty(s) && ColorUtility.TryParseHtmlString("#" + s, out var c) ? c : or;
        /// <summary>The strips of light around the canopy and the roof: the brand's color, turned up.</summary>
        Material NeonOf(RouteSite site, Built b) { var c = Hex(site.Row.color, Color.green); float top = Mathf.Max(c.r, c.g, c.b, .01f); c = Color.Lerp(c / top, Color.white, .12f); c.a = 1f; b.Neon = new Material(mats["neon"]); b.Neon.SetColor("_BaseColor", c); b.Neon.SetColor("_EmissionColor", c * .8f); return b.Neon; }
        Material TruckOf(RouteSite site, Built b) { b.Truck = new Material(mats["truckpaint"]); b.Truck.SetColor("_BaseColor", Hex(site.Row.truckColor, Color.red)); return b.Truck; }
        /// <summary>The people at a station, while it's drawn; null otherwise.</summary>
        public CrowdView CrowdAt(RouteSite site) => site != null && built.TryGetValue(site, out var b) ? b.Crowd : null;

        Material BrandOf(RouteSite site, Built b)
        {
            if (string.IsNullOrEmpty(site.Row.color) || !ColorUtility.TryParseHtmlString("#" + site.Row.color, out var c)) return mats["brand"];
            b.Brand = new Material(mats["brand"]); b.Brand.SetColor("_BaseColor", c); b.Brand.SetColor("_EmissionColor", c * .12f); return b.Brand;
        }

        Material words; // hidden behind what's in front of it: the font's own material draws through walls
        TextMesh Words(Transform root, string text, Vector3 at, float yaw, float size, Color ink)
        {
            var g = new GameObject("words"); g.transform.SetParent(root, false); g.transform.localPosition = at; g.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var tm = g.AddComponent<TextMesh>(); tm.font = font; tm.text = text; tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center; tm.fontSize = 64; tm.characterSize = size; tm.color = ink; tm.fontStyle = FontStyle.Bold;
            g.GetComponent<MeshRenderer>().sharedMaterial = words != null ? words : font.material; return tm;
        }

        /// <summary>The exit road's concrete wall is one long mesh: takes out the pieces across each driveway, on a copy.</summary>
        void OpenWalls()
        {
            var exits = GameObject.Find("DrivableExits"); if (exits == null) return;
            foreach (var f in exits.GetComponentsInChildren<MeshFilter>())
            {
                if (f.name != "WallR" || f.sharedMesh == null) continue;
                if (!f.sharedMesh.isReadable) { Debug.LogWarning("SiteView: can't open the wall at the driveways, its mesh isn't readable"); return; }
                Mesh copy = null; Vector3[] v = null; var toWorld = f.transform.localToWorldMatrix; var box = f.GetComponent<Renderer>().bounds;
                foreach (var site in car.Path.Sites)
                {
                    var mid = site.World(site.Length / 2f, -site.Half); if (mid.x < box.min.x - 5f || mid.x > box.max.x + 5f || mid.z < box.min.z - 5f || mid.z > box.max.z + 5f) continue;
                    var from = copy != null ? copy : f.sharedMesh; if (v == null) v = from.vertices; int taken = 0; var keep = new List<int[]>();
                    for (int sub = 0; sub < from.subMeshCount; sub++)
                    {
                        var t = from.GetTriangles(sub); var left = new List<int>(t.Length);
                        for (int i = 0; i + 2 < t.Length; i += 3)
                        {
                            var w = toWorld.MultiplyPoint3x4((v[t[i]] + v[t[i + 1]] + v[t[i + 2]]) / 3f); bool gone = false;
                            if (site.Covers(w.x, w.z, 14f)) { site.ToExitRoad(w, out float rs, out float lat); gone = Mathf.Abs(lat - RouteSite.WallOut) < 1f && site.OpenAt(rs); }
                            if (gone) taken++; else { left.Add(t[i]); left.Add(t[i + 1]); left.Add(t[i + 2]); }
                        }
                        keep.Add(left.ToArray());
                    }
                    if (taken == 0) continue;
                    if (copy == null) { copy = Instantiate(f.sharedMesh); copy.name = "WallR_open"; }
                    for (int sub = 0; sub < keep.Count; sub++) copy.SetTriangles(keep[sub], sub);
                    cutTriangles += taken;
                }
                if (copy != null) f.sharedMesh = copy;
            }
        }

        /// <summary>Palms and trees the last road rebuild planted where a lot now stands: hidden. (A rebuild leaves the lots clear.)</summary>
        void ClearPlants()
        {
            var palms = GameObject.Find("Palms"); if (palms == null) return;
            foreach (Transform t in palms.transform) foreach (var site in car.Path.Sites) if (site.Covers(t.position.x, t.position.z, 1.5f)) { t.gameObject.SetActive(false); hidden++; break; }
        }
        int hidden;

        // Blue service signs, as on the real interstate: gas at the next exit.
        void GasSigns()
        {
            foreach (var site in car.Path.Sites)
            {
                if (!site.IsStation) continue; var road = car.Path; float s = site.Exit.divergeS - 700f; if (s < 50f) continue;
                var root = new GameObject("GasSign").transform; root.SetPositionAndRotation(road.Point(s, road.HalfWidth(s) + 5.2f), Quaternion.LookRotation(road.Tangent(s), Vector3.up));
                var blue = new Material(mats["sign"]); blue.SetColor("_BaseColor", new Color(.02f, .2f, .55f)); blue.SetColor("_EmissionColor", new Color(.02f, .2f, .55f) * .25f);
                void Part(Material m, Vector3 at, Vector3 size) { var c = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(c.GetComponent<Collider>()); c.transform.SetParent(root, false); c.transform.localPosition = at; c.transform.localScale = size; c.GetComponent<MeshRenderer>().sharedMaterial = m; }
                Part(mats["steel"], new Vector3(-1.2f, 1.6f, .12f), new Vector3(.12f, 3.6f, .12f)); Part(mats["steel"], new Vector3(1.2f, 1.6f, .12f), new Vector3(.12f, 3.6f, .12f)); Part(mats["white"], new Vector3(0f, 3.5f, .02f), new Vector3(3.9f, 2.5f, .06f)); Part(blue, new Vector3(0f, 3.5f, 0f), new Vector3(3.75f, 2.35f, .08f));
                Words(root, "GAS  ·  FOOD", new Vector3(0f, 4.25f, -.06f), 0f, .055f, Color.white); Words(root, site.Row.name, new Vector3(0f, 3.5f, -.06f), 0f, .07f * Mathf.Min(1f, 10f / site.Row.name.Length), new Color(1f, .9f, .3f)); Words(root, "NEXT EXIT", new Vector3(0f, 2.75f, -.06f), 0f, .055f, Color.white);
            }
        }

        public string Status() => $"built={built.Count} wall triangles opened={cutTriangles} plants hidden={hidden}; last built: {took}";
        string took = "none";
    }
}
