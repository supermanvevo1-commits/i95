using System.Collections.Generic;
using SurviveI95.Sim;
using SurviveI95.World;
using UnityEngine;

namespace SurviveI95.Game
{
    /// <summary>
    /// Who else lives at a gas station (2026-12-30): a stray by the dumpsters that comes round if you go slowly, or at once if you've a
    /// tin of cat food; iguanas on the grass that watch you with one eye and leave all at once; ibis working the lawn. Now and then an
    /// alligator crosses the lot as if it had the right of way. Once in a great while, late, at the edge of the light, a panther: there
    /// are only a couple of hundred left. The first sight of each kind is remembered.
    /// </summary>
    public class Wildlife : MonoBehaviour
    {
        class Beast { public Critter C; public float S, Lat, Yaw, Speed, Walked, Wait, Trust, Height; public Vector2 Goal; public bool Going, Fled, Fed, Bold; public LotBox Home; public float FlyFor; }
        PlayerCar car; SiteView sites; RouteSite at; readonly List<Beast> beasts = new List<Beast>(); Transform root; Beast near; float petUntil = -9f, check; AudioSource voice; static AudioClip purr, meow;
        /// <summary>What you can do with the cat right now, for the HUD: "" for nothing.</summary>
        public string Offer { get; private set; } = ""; public bool Petting => Time.time < petUntil;
        void Awake() { car = GetComponent<PlayerCar>(); }

        static bool Chance(float p) => Random.value < p;
        void Settle(RouteSite site, string only = "")
        {
            Clear(); at = site; if (site == null) return; root = new GameObject("Wildlife").transform; root.SetPositionAndRotation(site.Origin, Quaternion.LookRotation(site.Along, Vector3.up)); bool dark = car.Night > .5f; var beds = site.Boxes.FindAll(b => b.Kind == "bed" && b.HalfS * b.HalfLat > 2f); if (only == "none") return;
            LotBox Bed() => beds.Count > 0 ? beds[Random.Range(0, beds.Count)] : null; bool Want(string k, bool usual) => only != "" ? only == k || only == "all" : usual;
            if (Want("cat", Chance(dark ? .85f : .65f))) { var d = site.Boxes.Find(b => b.Kind == "dumpsters"); float s = d != null ? d.S + Random.Range(-1.5f, 4.5f) : 24f, lat = d != null ? d.Lat - d.HalfLat - Random.Range(.7f, 2.4f) : site.Half - 6f; Add(Critter.Kind.Cat, Random.Range(0, 1000), s, lat, null); }
            if (Want("iguana", !dark && Chance(.8f))) { int n = Random.Range(1, 4); for (int i = 0; i < n; i++) { var b = Bed(); if (b != null) Add(Critter.Kind.Iguana, Random.Range(0, 1000), b.S + Random.Range(-.7f, .7f) * b.HalfS, b.Lat + Random.Range(-.7f, .7f) * b.HalfLat, b); } }
            if (Want("ibis", !dark && Chance(.6f))) { var b = Bed(); int n = Random.Range(3, 7); if (b != null) for (int i = 0; i < n; i++) Add(Critter.Kind.Ibis, Random.Range(0, 1000), b.S + Random.Range(-.9f, .9f) * b.HalfS, b.Lat + Random.Range(-.9f, .9f) * b.HalfLat, b); }
            if (Want("gator", Chance(.05f))) { var g = Add(Critter.Kind.Gator, 0, 5f, -site.Half + 9f, null); g.Bold = true; g.Goal = new Vector2(site.Length - 5f, -site.Half + 7f); g.Going = true; g.Yaw = 0f; }
            if (Want("panther", dark && Chance(.02f))) { var p = Add(Critter.Kind.Panther, 0, 3f, site.Half - 16f, null); p.Yaw = 90f; p.Wait = 6f; }
        }
        Beast Add(Critter.Kind k, int look, float s, float lat, LotBox home) { var b = new Beast { C = new Critter(k, look, root), S = s, Lat = lat, Yaw = Random.Range(0f, 360f), Home = home, Wait = Random.Range(.5f, 5f) }; b.C.Sit = k == Critter.Kind.Cat ? 1f : 0f; beasts.Add(b); return b; }
        void Clear() { foreach (var b in beasts) b.C.Destroy(); beasts.Clear(); if (root != null) Destroy(root.gameObject); near = null; Offer = ""; }

        void Update()
        {
            if (car.Path == null || Time.deltaTime <= 0f) return; if (sites == null) sites = GetComponent<SiteView>(); check -= Time.deltaTime;
            if (check <= 0f) { check = 1f; RouteSite want = null; foreach (var s in car.Path.Sites) if (s.IsStation && (car.Sim.Site == s || car.Sim.Current != null && car.Sim.CurrentJunction == s.Exit) && sites.ShelvesAt(s) != null) want = s; if (want != at) Settle(want); }
            if (at == null) return; float dt = Mathf.Min(Time.deltaTime, .05f); var me = car.Shop != null ? car.Shop.Me : null; bool foot = me != null; car.Sim.DoorAt(0, out float cs, out float cl); float ms = foot ? me.S : cs, ml = foot ? me.Lat : cl, fast = foot ? me.Speed : car.Sim.InLot ? Mathf.Abs(car.Sim.Speed) : 0f; near = null; float nearest = 1.7f;
            for (int i = beasts.Count - 1; i >= 0; i--)
            {
                var b = beasts[i]; float ds = b.S - ms, dl = b.Lat - ml, d = Mathf.Sqrt(ds * ds + dl * dl); Think(b, d, ds, dl, fast, foot, ms, ml, dt); Move(b, dt); if (b.C.What == Critter.Kind.Cat && foot && !me.Indoors && d < nearest && !b.Fled) { nearest = d; near = b; }
                if (d < 16f && (foot || d < 11f)) Seen(b.C.What); if (b.Height > 14f || b.Fled && (b.S < -1.5f || b.S > at.Length + 1.5f || Mathf.Abs(b.Lat) > at.Half + 1.5f)) { b.C.Destroy(); beasts.RemoveAt(i); if (near == b) near = null; }
            }
            Offer = near == null || Petting ? "" : !near.Fed && (Has("cattin") || Has("catfood")) ? "Open the cat food" : near.Trust > .35f ? "Pet the cat" : "";
        }
        bool Has(string id) => car.Trip.Trunk.Contains(id) || car.Shop.Visit != null && car.Shop.Visit.Bag.Exists(i => StoreVisit.Goods[i].id == id);

        void Think(Beast b, float d, float ds, float dl, float fast, bool foot, float ms, float ml, float dt)
        {
            var c = b.C; float toYou = Mathf.Atan2(-dl, -ds) * Mathf.Rad2Deg; float scare = c.What == Critter.Kind.Cat ? (b.Trust > .5f || b.Fed ? .5f : fast > 2.4f ? 5f : fast > .3f ? 1.5f : .8f) : c.What == Critter.Kind.Iguana ? (fast > .3f ? 3.6f : 2f) : c.What == Critter.Kind.Ibis ? (fast > 2.4f ? 6f : fast > .3f ? 2.6f : 1.4f) : c.What == Critter.Kind.Panther ? 13f : 0f; if (!foot && fast > 1f) scare += 2f;
            if (!b.Fled && !b.Bold && d < scare)
            {
                c.Fear = 1f; c.Sit = 0f; c.Bob = 0f; if (c.What == Critter.Kind.Ibis) { foreach (var o in beasts) if (o.C.What == Critter.Kind.Ibis && !o.Fled && (o.S - b.S) * (o.S - b.S) + (o.Lat - b.Lat) * (o.Lat - b.Lat) < 60f) { o.Fled = true; o.C.Fear = 1f; o.Yaw = toYou + 180f + Random.Range(-40f, 40f); o.C.Bob = 0f; } return; } // one goes, they all go
                b.Fled = c.What != Critter.Kind.Cat; b.Going = true; float away = (toYou + 180f + Random.Range(-35f, 35f)) * Mathf.Deg2Rad; b.Goal = new Vector2(b.S + Mathf.Cos(away) * (b.Fled ? 60f : 8f), b.Lat + Mathf.Sin(away) * (b.Fled ? 60f : 8f)); b.Trust = 0f; return;
            }
            if (b.Fled) { if (c.What == Critter.Kind.Ibis) { b.Speed = Mathf.MoveTowards(b.Speed, 6.5f, dt * 6f); b.Height += dt * 2.6f; float a = b.Yaw * Mathf.Deg2Rad; b.S += Mathf.Cos(a) * b.Speed * dt; b.Lat += Mathf.Sin(a) * b.Speed * dt; } return; }
            if (!b.Going) c.Fear = Mathf.MoveTowards(c.Fear, 0f, dt * .5f);
            if (c.What == Critter.Kind.Cat)
            {
                // Patience is all it wants: stand near it and do nothing.
                if (foot && d < 4.5f && fast < .6f) b.Trust = Mathf.Min(1f, b.Trust + dt * (b.Fed ? .6f : .13f)); else b.Trust = Mathf.Max(0f, b.Trust - dt * .02f); c.Look = d < 9f ? Mathf.Clamp(Mathf.DeltaAngle(b.Yaw, toYou), -75f, 75f) : 25f * Mathf.Sin(Time.time * .4f); c.Up = d < 4f ? 22f : 0f;
                if (Petting && near == b || b == petted && Petting) { c.Bob = .15f; c.Up = 30f; return; } c.Bob = 0f; if (b.Trust > .5f && d > 1.1f && d < 7f && !b.Going) { b.Goal = new Vector2(ms + ds / Mathf.Max(d, .1f) * .75f, ml + dl / Mathf.Max(d, .1f) * .75f); b.Going = true; c.Sit = 0f; }
            }
            else if (c.What == Critter.Kind.Iguana) { c.Bob = Mathf.Repeat(Time.time * .17f + b.S, 1f) < .22f || d < 5f && Mathf.Repeat(Time.time * .5f, 1f) < .5f ? 1f : 0f; c.Look = Mathf.Clamp(Mathf.DeltaAngle(b.Yaw, toYou), -50f, 50f) * (d < 9f ? .8f : 0f); }
            else if (c.What == Critter.Kind.Ibis) c.Bob = !b.Going && Mathf.Repeat(Time.time * .23f + b.Lat * .37f, 1f) < .6f ? 1f : 0f;
            else if (c.What == Critter.Kind.Panther) { c.Look = Mathf.Clamp(Mathf.DeltaAngle(b.Yaw, toYou), -70f, 70f); }
            else { c.Look = Mathf.Clamp(Mathf.DeltaAngle(b.Yaw, toYou), -35f, 35f) * (d < 7f ? 1f : 0f); if (d < 3.2f) { b.Going = false; c.Up = 16f; } else b.Going = true; return; }
            if (b.Going) return; b.Wait -= dt; if (b.Wait > 0f) return; b.Wait = c.What == Critter.Kind.Cat ? Random.Range(6f, 18f) : c.What == Critter.Kind.Ibis ? Random.Range(1.5f, 6f) : Random.Range(8f, 25f); b.Going = true; c.Sit = 0f;
            if (b.Home != null) b.Goal = new Vector2(b.Home.S + Random.Range(-.8f, .8f) * b.Home.HalfS, b.Home.Lat + Random.Range(-.8f, .8f) * b.Home.HalfLat); else b.Goal = new Vector2(b.S + Random.Range(-4f, 4f), b.Lat + Random.Range(-3f, 3f));
        }

        void Move(Beast b, float dt)
        {
            var c = b.C; if (!(b.Fled && c.What == Critter.Kind.Ibis))
            {
                float pace = 0f; if (b.Going) { float gs = b.Goal.x - b.S, gl = b.Goal.y - b.Lat, g = Mathf.Sqrt(gs * gs + gl * gl); bool run = c.Fear > .4f; pace = c.What == Critter.Kind.Cat ? run ? 5.5f : .75f : c.What == Critter.Kind.Iguana ? run ? 4.6f : .22f : c.What == Critter.Kind.Ibis ? .42f : c.What == Critter.Kind.Gator ? .62f : run ? 8f : 1.1f; if (g < .25f) { b.Going = false; if (c.What == Critter.Kind.Cat) { c.Fear = 0f; c.Sit = Random.value < .7f ? 1f : 0f; } } else b.Yaw = Mathf.MoveTowardsAngle(b.Yaw, Mathf.Atan2(gl, gs) * Mathf.Rad2Deg, dt * (run ? 520f : 130f)); }
                b.Speed = Mathf.MoveTowards(b.Speed, b.Going ? pace : 0f, dt * (c.Fear > .4f ? 14f : 1.6f)); float a = b.Yaw * Mathf.Deg2Rad, ns = b.S + Mathf.Cos(a) * b.Speed * dt, nl = b.Lat + Mathf.Sin(a) * b.Speed * dt; bool low = c.What != Critter.Kind.Panther && c.What != Critter.Kind.Gator; // small things go under and through
                if (b.Speed > 0f && !b.Fled && (at.Store.Inside(ns, nl) || OnFoot.Solid(at, ns, nl, low ? .08f : .5f))) { b.Going = false; b.Speed = 0f; if (c.Fear > .4f) { b.Yaw += 95f; b.Goal = new Vector2(b.S + Mathf.Cos(b.Yaw * Mathf.Deg2Rad) * 7f, b.Lat + Mathf.Sin(b.Yaw * Mathf.Deg2Rad) * 7f); b.Going = true; } } else { b.S = ns; b.Lat = nl; } b.Walked += b.Speed * dt;
            }
            c.Speed = b.Speed; c.Walked = b.Walked; float bed = 0f; foreach (var x in at.Boxes) if (x.Kind == "bed" && Mathf.Abs(b.S - x.S) < x.HalfS && Mathf.Abs(b.Lat - x.Lat) < x.HalfLat) bed = .145f; ground = Mathf.Lerp(b.Height > 0f ? ground : bed, bed, 1f); c.Root.transform.localPosition = new Vector3(b.Lat + at.Half, at.GroundY(Mathf.Clamp(b.S, 0f, at.Length)) - at.Origin.y + .047f + bed + b.Height, b.S); c.Root.transform.localRotation = Quaternion.Euler(0f, b.Yaw, 0f); c.Pose(dt);
        }
        float ground; Beast petted;

        /// <summary>E by the cat: opens a tin, or a hand down for it. True if there was a cat to do it with.</summary>
        public bool Do()
        {
            if (Offer == "" || near == null) return false; petted = near;
            if (Offer.StartsWith("Open")) { string id = Has("cattin") ? "cattin" : "catfood"; if (!car.Trip.Trunk.Remove(id)) { var bag = car.Shop.Visit.Bag; bag.RemoveAt(bag.FindIndex(i => StoreVisit.Goods[i].id == id)); } near.Fed = true; near.Trust = 1f; Voice(Meow, .5f); car.Flash("You have a friend now", 3f); return true; }
            petUntil = Time.time + 3.4f; Voice(Purr, .55f); near.C.Sit = 0f; var mind = car.Life != null ? car.Life.Mind : null; if (mind != null) mind.Treat("snack", .6f); car.Flash("It leans into your hand. Your shoulders come down an inch", 3.5f); return true;
        }
        /// <summary>Where your hand goes: the cat's back, in the world, or null.</summary>
        public Vector3? Under => Petting && petted != null && petted.C.Root != null ? petted.C.Root.transform.TransformPoint(new Vector3(0f, .30f, .02f + .08f * Mathf.Sin(Time.time * 3.2f))) : (Vector3?)null;

        void Seen(Critter.Kind k)
        {
            string key = "seen_" + k; if (PlayerPrefs.GetInt(key, 0) == 1) return; PlayerPrefs.SetInt(key, 1); car.Flash(k == Critter.Kind.Panther ? "FLORIDA PANTHER  ·  there are about two hundred left" : k == Critter.Kind.Gator ? "ALLIGATOR  ·  it has the right of way" : k == Critter.Kind.Iguana ? "GREEN IGUANA  ·  not from here, not leaving" : k == Critter.Kind.Ibis ? "WHITE IBIS  ·  locals" : "STRAY CAT  ·  go slowly", 5f);
        }
        void Voice(AudioClip c, float v) { if (voice == null) { voice = gameObject.AddComponent<AudioSource>(); voice.spatialBlend = 0f; voice.playOnAwake = false; } voice.PlayOneShot(c, v); }
        static AudioClip Purr { get { if (purr != null) return purr; const int hz = 22050; int n = hz * 3; var d = new float[n]; var r = new System.Random(4); float a = 0f; for (int i = 0; i < n; i++) { float t = i / (float)hz, breath = .55f + .45f * Mathf.Sin(t * 2f * Mathf.PI * .75f), pulse = Mathf.Pow(Mathf.Abs(Mathf.Sin(t * Mathf.PI * (24f + 2f * breath))), 3f); a += ((float)r.NextDouble() * 2f - 1f - a) * .14f; d[i] = a * pulse * breath * 1.6f * Mathf.Clamp01(t * 4f) * Mathf.Clamp01((3f - t) * 3f); } purr = AudioClip.Create("Purr", n, 1, hz, false); purr.SetData(d, 0); return purr; } }
        static AudioClip Meow { get { if (meow != null) return meow; const int hz = 22050; int n = (int)(hz * .62f); var d = new float[n]; float ph = 0f; for (int i = 0; i < n; i++) { float k = i / (float)n, f = Mathf.Lerp(560f, 760f, Mathf.Sin(k * Mathf.PI)) - 120f * k; ph += f / hz; float form = .25f + .75f * Mathf.Sin(k * Mathf.PI); float s = 0f; for (int h = 1; h < 9; h++) s += Mathf.Sin(ph * 2f * Mathf.PI * h) / h * Mathf.Exp(-Mathf.Abs(h - 1f - 4f * form) * .55f); d[i] = s * .30f * Mathf.Pow(Mathf.Sin(k * Mathf.PI), .6f); } meow = AudioClip.Create("Meow", n, 1, hz, false); meow.SetData(d, 0); return meow; } }

        /// <summary>[all|cat|iguana|ibis|gator|panther|none] sets who's here; shot <kind> <name> takes a picture of one; forget: never seen any.</summary>
        public string Test(string[] a)
        {
            string w = a.Length > 2 ? a[2] : ""; if (w == "forget") foreach (Critter.Kind k in System.Enum.GetValues(typeof(Critter.Kind))) PlayerPrefs.DeleteKey("seen_" + k); else if (w == "trust") { foreach (var b in beasts) b.Trust = 1f; } else if (w != "" && w != "shot") { if (at == null) return "not at a station"; Settle(at, w); }
            var s = $"at {(at != null ? at.Row.id : "-")} offer={Offer}:"; foreach (var b in beasts) s += System.FormattableString.Invariant($" {b.C.What}({b.S:F1},{b.Lat:F1} trust {b.Trust:F1}{(b.Fled ? " fled" : "")})"); return s;
        }
        public Transform First(string kind) { var b = beasts.Find(x => x.C.What.ToString().ToLowerInvariant() == kind); return b?.C.Root.transform; }
    }
}
