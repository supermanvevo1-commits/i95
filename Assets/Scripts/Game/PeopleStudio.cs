using System.Collections.Generic;
using UnityEngine;

namespace SurviveI95.Game
{
    /// <summary>
    /// Where the driver page gets its people (7c.1): a small photo studio far under the map. The one being chosen stands there
    /// alive, filmed with nothing behind them so the page's own color shows through; everyone else gets a still for the strip.
    /// </summary>
    public class PeopleStudio : MonoBehaviour
    {
        static readonly Vector3 At = new Vector3(0f, -960f, 0f);
        readonly Dictionary<string, Person> people = new Dictionary<string, Person>(); readonly Dictionary<string, Texture2D> stills = new Dictionary<string, Texture2D>();
        Camera cam; RenderTexture film; Light key, fill, rim; string now = ""; float since, sway; Dictionary<string, GameObject> things = new Dictionary<string, GameObject>();
        public RenderTexture Film => film;
        public Texture Still(string id) => stills.TryGetValue(id, out var t) ? t : null;

        public void Build()
        {
            transform.position = At; // Filmed at twice the size with no multisampling: with it, strands of hair come out half see-through and the page shows in them.
            film = new RenderTexture(1824, 2280, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1, name = "DriverFilm", useMipMap = true, autoGenerateMips = true, filterMode = FilterMode.Trilinear };
            cam = new GameObject("StudioCamera").AddComponent<Camera>(); cam.transform.SetParent(transform, false); cam.enabled = false; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.clear; cam.nearClipPlane = .1f; cam.farClipPlane = 12f; cam.allowHDR = false; cam.targetTexture = film;
            var more = cam.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>(); more.renderPostProcessing = false; more.renderShadows = true;
            key = Lamp("Key", new Vector3(-1.5f, 2.5f, 2.3f), 12.5f, new Color(1f, .95f, .88f), true); fill = Lamp("Fill", new Vector3(2.0f, 1.5f, 2.0f), 3.2f, new Color(.8f, .88f, 1f), false); rim = Lamp("Rim", new Vector3(1.2f, 2.3f, -1.9f), 15f, Color.white, false);
            gameObject.SetActive(false);
        }

        Light Lamp(string name, Vector3 at, float power, Color c, bool shadow)
        {
            var l = new GameObject(name).AddComponent<Light>(); l.transform.SetParent(transform, false); l.transform.localPosition = at; l.transform.localRotation = Quaternion.LookRotation(new Vector3(0f, 1.3f, 0f) - at);
            l.type = LightType.Spot; l.spotAngle = 60f; l.innerSpotAngle = 30f; l.range = 8f; l.intensity = power; l.color = c; l.shadows = shadow ? LightShadows.Soft : LightShadows.None; return l;
        }

        /// <summary>Makes one person ahead of time and takes their picture.</summary>
        public void Prepare(string id)
        {
            if (people.ContainsKey(id)) return; var p = Person.Make(id, transform); people[id] = p; if (p == null) return;
            bool was = gameObject.activeSelf; gameObject.SetActive(true); foreach (var o in people.Values) if (o != null) o.gameObject.SetActive(o == p);
            Pose(p, 0f, 0f); var eyes = p.Eyes; cam.transform.localPosition = eyes + new Vector3(.16f, .02f, .92f); cam.transform.localRotation = Quaternion.LookRotation(eyes + new Vector3(0f, -.035f, 0f) - cam.transform.localPosition); cam.fieldOfView = 24f;
            var rt = RenderTexture.GetTemporary(688, 808, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default, 1); cam.targetTexture = rt; cam.Render(); var active = RenderTexture.active; RenderTexture.active = rt;
            var t = new Texture2D(688, 808, TextureFormat.RGBA32, true); t.ReadPixels(new Rect(0, 0, 688, 808), 0, 0); t.Apply(); RenderTexture.active = active; RenderTexture.ReleaseTemporary(rt); cam.targetTexture = film; stills[id] = t;
            p.gameObject.SetActive(id == now); if (people.TryGetValue(now, out var back) && back != null) back.gameObject.SetActive(true); gameObject.SetActive(was);
        }

        public void Open(bool on) { if (gameObject.activeSelf != on) gameObject.SetActive(on); }

        /// <summary>The page is up: this person, this frame.</summary>
        public void Frame(string id, float dt, bool talking)
        {
            Prepare(id); if (id != now) { if (people.TryGetValue(now, out var old) && old != null) old.gameObject.SetActive(false); foreach (var g in things.Values) if (g != null) g.SetActive(false); now = id; since = 0f; }
            var p = people[id]; if (p == null) return; if (!p.gameObject.activeSelf) p.gameObject.SetActive(true); since += dt; sway += dt; p.Talking = talking; Pose(p, sway, dt);
            var eyes = p.Eyes; float kick = Mathf.Pow(1f - Mathf.Clamp01(since / .16f), 2f); cam.transform.localPosition = new Vector3(.22f, eyes.y - .08f, 2.5f - .5f * kick); cam.transform.localRotation = Quaternion.LookRotation(new Vector3(0f, eyes.y - .30f, 0f) - cam.transform.localPosition); cam.fieldOfView = 27f; cam.Render();
        }

        /// <summary>Tests: one person standing as they do on the driver page, whole, from an angle around them (0 the front), as a picture.</summary>
        public Texture2D Whole(string id, string set, float around, float t)
        {
            Prepare(id); foreach (var o in people.Values) if (o != null) o.gameObject.SetActive(false); var p = people[id]; gameObject.SetActive(true); p.gameObject.SetActive(true); if (set != "" && p.Clothes != null) p.Clothes.Wear(set);
            for (int i = 0; i < 12; i++) Pose(p, t, .05f); float mid = p.Eyes.y * .54f; var from = Quaternion.Euler(0f, around, 0f) * new Vector3(0f, .12f, 5.4f); cam.transform.localPosition = new Vector3(0f, mid, 0f) + from; cam.transform.localRotation = Quaternion.LookRotation(-from + Vector3.up * .02f); cam.fieldOfView = 19.5f; cam.backgroundColor = new Color(.42f, .45f, .50f);
            var rt = new RenderTexture(560, 1000, 24) { antiAliasing = 4 }; cam.targetTexture = rt; cam.Render(); var was = RenderTexture.active; RenderTexture.active = rt; var tx = new Texture2D(560, 1000, TextureFormat.RGB24, false); tx.ReadPixels(new Rect(0, 0, 560, 1000), 0, 0); tx.Apply(); RenderTexture.active = was; cam.targetTexture = film; cam.backgroundColor = Color.clear; rt.Release(); return tx;
        }

        // Everyone stands their own way.
        void Pose(Person p, float t, float dt)
        {
            float b = Mathf.Sin(t * 1.5f), slow = Mathf.Sin(t * .55f); float lean = p.Id == "roxy" || p.Id == "carla" || p.Id == "newdriver" ? 5f : p.Id == "nico" ? -4f : p.Id == "walt" ? 0f : 2f, stoop = p.Id == "walt" ? 6f : p.Id == "eddie" ? 7f : p.Id == "ray" ? 3f : -1f - 2.5f * p.Poise;
            var hips = new Vector3(lean * .010f + slow * .008f, p.LegLength + p.AnkleHeight - .016f, 0f); float yaw = 10f + slow * 4f;
            p.Torso(hips, false, Quaternion.Euler(0f, yaw, lean * .8f), Quaternion.Euler(stoop + b * .5f, yaw * .8f, -lean * .7f), Quaternion.Euler(stoop * .3f + (p.Id == "nico" ? -4f : 0f), yaw * .3f + Mathf.Sin(t * .8f) * 4f, lean * .5f + slow * 1.5f));
            // The weight is on one leg, under the hips; the other is easy, its knee a little bent and its foot turned out. The poised ones stand narrower.
            float apart = Mathf.Lerp(.125f, .085f, p.Poise), way = lean < 0f ? -1f : 1f;
            for (int i = 0; i < 2; i++) { float s = i == 0 ? -1f : 1f; bool holds = s == way; p.Leg(i, new Vector3((holds ? apart * .80f : apart * 1.35f) * s, p.AnkleHeight, holds ? -.035f : .085f), new Vector3((holds ? .05f : .30f) * s, 0f, 1f), new Vector3((holds ? .14f : .42f) * s, 0f, 1f), Vector3.up); }
            var chest = (p.Shoulder(0) + p.Shoulder(1)) / 2f; var hip = p.Hips; float w = (p.Shoulder(1) - p.Shoulder(0)).magnitude / 2f;
            Person.Hand Hang(int i) { float s = i == 0 ? -1f : 1f; return p.Reach(hip + new Vector3((w + .075f) * s, -.10f, .06f + .01f * slow), new Vector3(-.05f * s, -1f, .15f), new Vector3(-s, 0f, -.15f), Person.Grip.Relaxed); }
            Person.Hand OnHip(int i) { float s = i == 0 ? -1f : 1f; return p.Reach(hip + new Vector3(.155f * s, .13f, .045f), new Vector3(-.75f * s, -.45f, .45f), new Vector3(-.75f * s, .1f, -.65f), Person.Grip.Relaxed, .02f, .9f); }
            Person.Hand Folded(int i) { float s = i == 0 ? -1f : 1f; return p.Reach(chest + new Vector3(-.12f * s, i == 0 ? -.235f : -.20f, i == 0 ? .235f : .185f), new Vector3(-1f * s, .18f, i == 0 ? -.15f : .1f), new Vector3(.05f * s, .1f, -1f), Person.Grip.Loose, .03f, .7f); }
            Person.Hand L = Hang(0), R = Hang(1); string thing = "";
            switch (p.Id)
            {
                case "ray": L = Folded(0); R = Folded(1); break;
                case "tee": L = OnHip(0); thing = "phone"; R = p.Reach(chest + new Vector3(.17f, -.10f + .006f * b, .30f), new Vector3(-1f, .25f, .1f), new Vector3(-.2f, .3f, -.9f), Person.Grip.Phone, .012f, .9f); break;
                case "nico": { float up = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Mathf.Sin(t * .9f) * 3f)); L = Hang(0); var point = p.Reach(chest + new Vector3(.13f, -.07f, .40f), new Vector3(-.12f, .12f, 1f), new Vector3(-.85f, -.3f, 0f), Person.Grip.Point); R = Person.Hand.Lerp(OnHip(1), point, up); break; }
                case "walt": L = p.Reach(hip + new Vector3(.02f, .10f, .185f), new Vector3(1f, -.25f, -.05f), new Vector3(-.1f, .15f, -1f), Person.Grip.Loose, .03f, .8f); R = p.Reach(hip + new Vector3(-.02f, .115f, .215f), new Vector3(-1f, -.25f, -.05f), new Vector3(0f, .15f, -1f), Person.Grip.Loose, .03f, .8f); break;
                case "newdriver": case "carla": L = Hang(0); R = OnHip(1); break;
                case "eddie": { thing = "smoke"; float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Mathf.Sin(t * .75f) * 4f - 1.6f)); R = p.Reach(Vector3.Lerp(chest + new Vector3(.24f, -.20f, .20f), p.Mouth + new Vector3(.035f, -.02f, .055f), k), Vector3.Lerp(new Vector3(-.35f, .8f, .45f), new Vector3(-.75f, .75f, -.05f), k), new Vector3(-.5f, 0f, -.8f), new Person.Grip(14f, 16f, 46f, 52f, 18f, 24f), .008f, 1.7f); break; }
                case "roxy": { L = OnHip(0); float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Mathf.Sin(t * .8f + 1.2f) * 3f)); var hair = p.Reach(p.Eyes + new Vector3(.115f, -.03f + .02f * b, -.02f), new Vector3(-.2f, .9f, -.35f), new Vector3(-1f, -.1f, -.1f), Person.Grip.Relaxed, .015f, 1.3f); R = Person.Hand.Lerp(Hang(1), hair, k); break; }
            }
            p.Arm(0, L, L.Wrist.y < hip.y + .02f ? new Vector3(-.35f, -.1f, -1f) : new Vector3(-1f, -.35f, -.5f)); p.Arm(1, R, R.Wrist.y < hip.y + .02f ? new Vector3(.35f, -.1f, -1f) : new Vector3(1f, -.35f, -.5f));
            if (thing != "")
            {
                if (!things.TryGetValue(p.Id, out var g) || g == null) things[p.Id] = g = Person.Thing(thing, p.transform); if (!g.activeSelf) g.SetActive(true); var thumb = Vector3.Cross(R.Palm, R.Fingers);
                if (thing == "phone") { g.transform.localPosition = R.Wrist + R.Fingers * p.PalmLength * 1.12f + R.Palm * .024f + thumb * .022f; g.transform.localRotation = Quaternion.LookRotation(-R.Palm, thumb); }
                else { g.transform.localPosition = R.Wrist + R.Fingers * p.PalmLength * 1.72f + R.Palm * .006f; g.transform.localRotation = Quaternion.FromToRotation(Vector3.up, (R.Palm + Vector3.forward * .4f).normalized); }
            }
            bool reading = p.Id == "tee" && Mathf.Repeat(t, 7f) > 4.6f; p.LookAt(transform.InverseTransformDirection(cam.transform.position - p.transform.TransformPoint(p.Eyes)) + (reading ? new Vector3(-.1f, -1.1f, 0f) : Vector3.zero));
            p.Lids = .12f * p.Poise; p.Mood = p.Id == "carla" ? .38f : p.Id == "newdriver" ? .5f : p.Id == "walt" || p.Id == "roxy" ? .6f : p.Id == "nico" ? .5f : .15f; p.Expression(t, dt);
        }
    }
}
