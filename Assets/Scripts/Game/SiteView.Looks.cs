using System.Collections.Generic;
using SurviveI95.World;
using UnityEngine;

namespace SurviveI95.Game
{
    /// <summary>
    /// What the four kinds of gas station are made of: painted textures with bumps and shine (Resources/Sites, made by
    /// Tools/art/site_textures.py), lit signs, glowing edges, and which of them come up after dark. A key that isn't here falls
    /// back to the plain materials every site shares.
    /// </summary>
    public partial class SiteView
    {
        readonly Dictionary<string, Material> own = new Dictionary<string, Material>();
        struct Lit { public Material M; public Color C; public float Day, Night; }
        readonly List<Lit> lits = new List<Lit>(); float litFor = -1f;
        /// <summary>Things only worth drawing from close by: what's on the shelves.</summary>
        static readonly HashSet<string> Small = new HashSet<string> { "goods", "wares", "tickets", "screen", "drinks", "tags", "raillight", "coldwall", "sausage", "lining", "tile", "ceiling", "counter", "tube" };
        static readonly HashSet<string> NoShadow = new HashSet<string> { "goods", "wares", "tickets", "screen", "drinks", "tags", "raillight", "coldwall", "sausage", "signs", "neonsign", "posters", "edge", "tube", "lamp", "coolamp", "glow", "ceiling" };

        static Color C(float r, float g, float b) => new Color(r, g, b);

        Material MatFor(RouteSite site, string key)
        {
            if (!site.IsStation) return mats[key]; string id = site.Row.id + "/" + key; if (own.TryGetValue(id, out var m)) return m;
            m = Make(site, string.IsNullOrEmpty(site.Row.style) ? "deco" : site.Row.style, key); if (m == null) return mats[key]; m.name = "Site_" + id; litFor = -1f; return own[id] = m;
        }

        Material Make(RouteSite site, string style, string key)
        {
            bool night = style == "night", travel = style == "travel", neon = style == "neon"; T By<T>(T a, T b, T c, T d) => night ? a : travel ? b : neon ? c : d;
            float wet = By(1.85f, 1f, 1.6f, 1f); var brand = Hex(site.Row.color, Color.green);
            Material Plain(Color c, float smooth = .3f, float metal = 0f, float takes = .4f)
            {
                var m = new Material(mats["white"]); m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal); m.SetFloat("_Parallax", takes); if (SurfaceKit.Surface != null) SurfaceKit.Grain(m, .006f, 1f, .05f, .04f); return m;
            }
            Material Tex(string tex, float meters, Color tint, float takes = .4f, float bump = 1f, float shine = 0f)
            {
                var m = Plain(tint, shine, 1f, takes); if (SurfaceKit.Surface != null) SurfaceKit.Grain(m, 0f, 1f, .04f, .03f); var size = Vector2.one / meters;
                void Put(string prop, string end) { var t = Resources.Load<Texture2D>("Sites/" + tex + end); m.SetTexture(prop, t); m.SetTextureScale(prop, size); }
                Put("_BaseMap", "_c"); Put("_BumpMap", "_n"); Put("_MetallicGlossMap", "_r"); m.SetFloat("_BumpScale", bump); foreach (string k in new[] { "_NORMALMAP", "_METALLICSPECGLOSSMAP", "_GLTF_MR" }) m.EnableKeyword(k); return m;
            }
            // Its own light, in its own colors where it has a picture.
            Material Glow(Material m, Color c, float day, float dark) { m.EnableKeyword("_EMISSION"); if (m.GetTexture("_BaseMap") != null) { m.SetTexture("_EmissionMap", m.GetTexture("_BaseMap")); m.SetTextureScale("_EmissionMap", m.GetTextureScale("_BaseMap")); } lits.Add(new Lit { M = m, C = c, Day = day, Night = dark }); m.SetColor("_EmissionColor", c * day); return m; }
            Material Cutout(string tex, float day, float dark, bool soft)
            {
                var m = Plain(Color.white, .5f, 0f, .2f); m.SetTexture("_BaseMap", Resources.Load<Texture2D>("Sites/" + tex + "_c")); Glow(m, Color.white, day, dark);
                if (soft) Clear(m); else { m.EnableKeyword("_ALPHATEST_ON"); m.SetFloat("_AlphaClip", 1f); m.SetFloat("_Cutoff", .5f); m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest; } return m;
            }
            switch (key)
            {
                // The ground. Over 1 is a lot that never quite dries after dark.
                case "asphalt": return Tex("lot_asphalt", 4f, By(C(.72f, .74f, .8f), C(1f, .98f, .94f), C(.62f, .62f, .66f), C(1.05f, 1.03f, 1f)), wet);
                case "patch": return Tex("lot_asphalt", 3.1f, C(.68f, .68f, .7f), wet, .8f);
                case "concrete": return Tex("lot_concrete", 4f, By(C(.44f, .43f, .42f), C(.86f, .85f, .83f), C(.36f, .36f, .38f), C(.9f, .9f, .88f)), wet);
                case "tar": case "yellow": case "white": case "bluepaint": { var m = new Material(mats[key]); m.SetFloat("_Parallax", wet); return m; }
                case "roof": return Tex("lot_asphalt", 3f, C(.8f, .78f, .74f), 1f);
                // The walls.
                case "front": return night ? Tex("brick", 1.8f, C(.82f, .74f, .7f)) : travel ? Tex("stucco", 3f, C(.72f, .60f, .47f)) : neon ? Tex("panel", 2.4f, C(.13f, .13f, .14f)) : Tex("stucco", 3f, C(.98f, .97f, .93f));
                case "wall": return night ? Tex("brick", 1.8f, C(.82f, .74f, .7f)) : travel ? Tex("stucco", 3f, C(.72f, .60f, .47f)) : neon ? Tex("block", 1.6f, C(.52f, .53f, .56f)) : Tex("stucco", 3f, C(.70f, .90f, .88f));
                case "stone": return Tex("stone", 2f, Color.white); case "wall2": return Plain(C(.85f, .84f, .8f), .3f); case "ribdark": return Tex("ribs", 1.2f, C(.12f, .12f, .13f)); case "awning": return Tex("ribs", 1.2f, C(.05f, .30f, .15f)); case "rust": return Tex("block", 2.6f, C(.34f, .16f, .075f));
                case "trimlight": return travel ? Tex("stucco", 3f, C(.95f, .88f, .76f)) : Plain(C(.92f, .92f, .89f), .45f); case "trimdark": return Tex("panel", 2.4f, C(.23f, .15f, .10f)); case "coping": return Plain(By(C(.05f, .048f, .045f), C(.10f, .075f, .055f), C(.025f, .025f, .028f), C(.03f, .055f, .09f)), .55f, .2f); case "mullion": return Plain(By(C(.07f, .06f, .05f), C(.13f, .09f, .06f), C(.03f, .03f, .035f), C(.8f, .82f, .82f)), .6f, .4f);
                // Canopies.
                case "fascia": return Tex("panel", 2.4f, By(C(.46f, .40f, .30f), C(.86f, .72f, .54f), C(.3f, .3f, .3f), C(.97f, .97f, .95f))); case "soffit": return night ? Tex("ribs", 1.2f, C(.62f, .60f, .56f)) : neon ? Tex("ribs", 1.2f, C(.14f, .14f, .15f)) : Tex("panel", 2.4f, C(.93f, .92f, .89f));
                case "fasciaglow": return Glow(Plain(C(.45f, .008f, .008f), .55f), C(1f, .008f, .012f), .16f, .6f); case "edge": return Glow(Plain(By(C(1f, .74f, .05f), C(1f, .9f, .7f), C(1f, .2f, .08f), C(.3f, .8f, 1f)), .4f), By(C(1f, .62f, .02f), C(1f, .82f, .5f), C(1f, .13f, .035f), C(.09f, .62f, 1f)), .5f, By(4.6f, 1.4f, 5f, 2.8f));
                case "column": return night ? Tex("steel", .9f, C(.28f, .28f, .29f)) : neon ? Tex("steel", .9f, C(.16f, .165f, .19f)) : Plain(C(.94f, .94f, .92f), .55f); case "colnavy": return Plain(C(.03f, .035f, .075f), .55f); case "colgray": return Tex("panel", 2.4f, C(.46f, .47f, .5f)); case "beam": return Tex("steel", .9f, C(.52f, .53f, .56f)); case "steel": return Tex("steel", .6f, C(.86f, .87f, .9f));
                case "pumpbody": return Plain(By(C(.80f, .78f, .72f), C(.86f, .85f, .82f), C(.055f, .055f, .06f), C(.66f, .86f, .87f)), .55f); case "pumphead": return night ? Plain(C(.05f, .05f, .052f), .6f) : Glow(Plain(brand * .8f, .55f), brand, .06f, .45f);
                // Lights.
                case "coolamp": return Glow(Plain(C(.8f, .92f, 1f), .3f), C(.72f, .9f, 1f), .2f, 9f); case "tube": return Glow(Plain(Color.white, .3f), C(1f, .98f, .92f), 5f, 5f); case "coldwall": return Glow(Plain(C(.9f, .93f, .95f), .3f, 0f, 0f), C(.86f, .95f, 1f), .8f, .8f);
                // Pictures.
                case "signs": return Cutout("signs", .35f, 1.7f, false); case "neonsign": return Cutout("neon", 1.6f, 5f, true);
                case "posters": return Glow(Tex("posters", 1f, Color.white, .1f), Color.white, .12f, .3f); case "goods": return Tex("goods", 1f, C(.92f, .92f, .92f), 0f, .32f); case "wares": return Tex("wares", 1f, C(.92f, .92f, .92f), 0f, .3f); case "tickets": return Tex("tickets", 1f, Color.white, 0f, .2f); case "screen": return Plain(C(.02f, .035f, .04f), .75f); case "drinks": return Glow(Tex("drinks", 1f, Color.white, 0f), Color.white, .3f, .3f);
                // Inside.
                case "tile": return style == "deco" ? Tex("terrazzo", 1.5f, Color.white, 0f) : Tex("plank", 2.4f, By(C(.95f, .92f, .88f), Color.white, C(.62f, .60f, .6f), Color.white), 0f); case "ceiling": return Glow(Tex("ceiling", 1.22f, Color.white, 0f), Color.white, .2f, .2f); case "lining": return Plain(By(C(.80f, .77f, .69f), C(.84f, .80f, .72f), C(.6f, .6f, .62f), C(.80f, .88f, .86f)), .3f, 0f, 0f); case "counter": return Tex("terrazzo", 1.5f, C(.42f, .40f, .38f), 0f);
                case "counterside": return Tex(night || travel ? "plank" : "panel", 1.6f, night ? C(.55f, .42f, .32f) : travel ? C(.62f, .5f, .4f) : brand * .75f, 0f); case "brandin": return Plain(brand * (neon ? .75f : .8f), .45f, 0f, 0f);
                case "raillight": return Plain(C(.86f, .86f, .84f), .5f, 0f, 0f); case "tags": return Plain(C(.98f, .92f, .55f), .3f, 0f, 0f); case "sausage": return Plain(C(.42f, .13f, .06f), .75f, 0f, 0f);
                default: return null;
            }
        }

        void Glows(bool night)
        {
            float want = night ? 1f : 0f; if (litFor == want) return; litFor = want; foreach (var l in lits) if (l.M != null) l.M.SetColor("_EmissionColor", l.C * (night ? l.Night : l.Day));
        }

        /// <summary>Where a texture lies on corners that didn't bring a picture of their own: in meters, by which way they face.</summary>
        static void LayTexture(SiteGeo.Part p, bool turned)
        {
            p.Pad();
            for (int i = 0; i < p.V.Count; i++)
            {
                if (p.Tan[i].w != 0f) continue; var n = p.N[i]; var v = p.V[i]; float x = Mathf.Abs(n.x), y = Mathf.Abs(n.y), z = Mathf.Abs(n.z); Vector3 t, b; Vector2 uv;
                if (y >= x && y >= z) { if (turned) { uv = new Vector2(v.z, v.x); t = Vector3.forward; b = Vector3.right; } else { uv = new Vector2(v.x, v.z); t = Vector3.right; b = Vector3.forward; } }
                else if (x >= z) { uv = new Vector2(v.z, v.y); t = Vector3.forward; b = Vector3.up; } else { uv = new Vector2(v.x, v.y); t = Vector3.right; b = Vector3.up; }
                p.U[i] = uv; p.Tan[i] = new Vector4(t.x, t.y, t.z, Vector3.Dot(Vector3.Cross(n, t), b) < 0f ? -1f : 1f);
            }
        }

        /// <summary>Mist and a wet lot around some stations at night (only while you're near one).</summary>
        void Air(bool night)
        {
            float mist = 0f, damp = 0f; if (night) foreach (var kv in built)
            {
                var site = kv.Key; if (!site.IsStation) continue; var c = site.World(site.Length / 2f, 0f); var from = car.OnFoot && Camera.main != null ? Camera.main.transform.position : car.transform.position; float d = new Vector2(c.x - from.x, c.z - from.z).magnitude, near = Mathf.InverseLerp(170f, 70f, d);
                mist = Mathf.Max(mist, near * (site.Row.style == "night" ? .35f : site.Row.style == "neon" ? .16f : .05f)); damp = Mathf.Max(damp, near * (site.Row.style == "night" ? .85f : site.Row.style == "neon" ? .6f : 0f));
            }
            VolumetricFog.Here = Mathf.MoveTowards(VolumetricFog.Here, mist, .06f); Weather.Damp = Mathf.MoveTowards(Weather.Damp, damp, .12f);
        }
    }
}
