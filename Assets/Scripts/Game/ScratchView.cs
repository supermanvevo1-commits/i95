using System.Collections.Generic;
using SurviveI95.Sim;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SurviveI95.Game
{
    /// <summary>
    /// Scratching a ticket (2026-12-30): T takes one out, the mouse moves a quarter over it, and the silver comes off where it has
    /// been. With a controller the right stick does it. Three alike wins; the clerk, or your wallet, sorts it out from there.
    /// </summary>
    public class ScratchView : MonoBehaviour
    {
        PlayerCar car; ScratchCard card; Texture2D silver; Texture2D[] faces; Texture2D coin; Color32[] left; Vector2 at = new Vector2(.5f, .5f), was; readonly float[] bare = new float[6]; float shown, doneAt = -1f; AudioSource rub; static readonly System.Random dice = new System.Random();
        /// <summary>Bought and not scratched yet.</summary>
        public readonly List<ScratchCard> Cards = new List<ScratchCard>();
        public bool Open => card != null; public ScratchCard Card => card;
        const int W = 160, H = 200; // the silver, in dots
        void Awake() { car = GetComponent<PlayerCar>(); }
        public void Add(int good) => Cards.Add(new ScratchCard(good, Mathf.RoundToInt(StoreVisit.Goods[good].price), dice));

        /// <summary>The six spots on the ticket's face, as shares of it.</summary>
        static Rect Spot(int i) => new Rect(.085f + (i % 3) * .285f, .43f + (i / 3) * .20f, .26f, .175f);

        public void Take()
        {
            if (Open || Cards.Count == 0) return; card = Cards[0]; Cards.RemoveAt(0); doneAt = -1f; shown = 0f; if (silver == null) { silver = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp }; left = new Color32[W * H]; } var r = new System.Random(card.Good);
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
            {
                float u = (x + .5f) / W, v = 1f - (y + .5f) / H; bool on = false; for (int i = 0; i < 6; i++) { var s = Spot(i); float dx = (u - s.center.x) / (s.width * .5f), dy = (v - s.center.y) / (s.height * .5f); on |= Mathf.Pow(Mathf.Abs(dx), 5f) + Mathf.Pow(Mathf.Abs(dy), 5f) < 1f; }
                byte g = (byte)(168 + r.Next(18) + (((x + y) / 5) % 2 == 0 ? 10 : 0)); left[y * W + x] = new Color32(g, g, (byte)(g + 6), (byte)(on ? 255 : 0));
            }
            silver.SetPixels32(left); silver.Apply(false); for (int i = 0; i < 6; i++) bare[i] = 0f; at = was = new Vector2(.5f, .85f);
        }
        /// <summary>Put away as it is; a card half scratched is finished for you.</summary>
        public void Close() { if (card == null) return; if (!card.Done) Settle(); card = null; if (rub != null) rub.Stop(); }

        /// <summary>Back behind the wheel with tickets left: done without the ceremony. What they paid.</summary>
        public int AllOfThem() { int won = 0; foreach (var c in Cards) won += c.Pays; Cards.Clear(); if (won > 0) car.Trip.Earn(won); return won; }

        void Settle() { card.Done = true; doneAt = Time.unscaledTime; if (card.Pays > 0) { car.Trip.Earn(card.Pays); GetSource().PlayOneShot(card.Pays >= card.Price * 10 ? ArcadeSounds.Chime : ArcadeSounds.Count, .6f); } }
        AudioSource GetSource() { if (rub == null) { rub = gameObject.AddComponent<AudioSource>(); rub.spatialBlend = 0f; rub.playOnAwake = false; rub.bypassListenerEffects = true; rub.loop = true; const int hz = 22050; var d = new float[hz / 2]; var r = new System.Random(9); float a = 0f; for (int i = 0; i < d.Length; i++) { float w = (float)r.NextDouble() * 2f - 1f; a += (w - a) * .7f; d[i] = (w - a) * .5f * (.6f + .4f * Mathf.Sin(i * 2f * Mathf.PI * 4f / d.Length)); } var c = AudioClip.Create("Scratch", d.Length, 1, hz, false); c.SetData(d, 0); rub.clip = c; } return rub; }

        void Update()
        {
            if (card == null || Time.timeScale <= 0f) return; shown = Mathf.MoveTowards(shown, 1f, Time.unscaledDeltaTime / .22f); var k = Keyboard.current; var pad = Gamepad.current; Vector2 move = Vector2.zero; if (Mouse.current != null) move = Mouse.current.delta.ReadValue() * .0011f; if (pad != null) move += pad.rightStick.ReadValue() * (Time.unscaledDeltaTime * 1.3f);
            Move(move); if (k != null && k.tKey.wasPressedThisFrame || pad != null && pad.buttonNorth.wasPressedThisFrame) { if (card.Done) { card = null; if (Cards.Count > 0) Take(); } else All(); } if (k != null && (k.eKey.wasPressedThisFrame || k.backspaceKey.wasPressedThisFrame) || pad != null && pad.buttonEast.wasPressedThisFrame) Close();
        }
        void All() { for (int i = 0; i < 6; i++) if (bare[i] < .5f) { var s = Spot(i); for (float y = 0f; y <= 1f; y += .22f) { was = new Vector2(s.xMin, s.yMin + s.height * y); at = new Vector2(s.xMax, s.yMin + s.height * y); Rub(); } } silver.SetPixels32(left); silver.Apply(false); Check(); }
        /// <summary>The coin, moved this far (shares of the ticket's height).</summary>
        public void Move(Vector2 by)
        {
            if (card == null) return; was = at; at = new Vector2(Mathf.Clamp(at.x + by.x * 1.3f, .02f, .98f), Mathf.Clamp(at.y - by.y, .02f, .98f)); bool took = (at - was).sqrMagnitude > 1e-7f && Rub(); if (took) { silver.SetPixels32(left); silver.Apply(false); Check(); }
            var s = GetSource(); s.volume = Mathf.MoveTowards(s.volume, took ? .35f : 0f, Time.unscaledDeltaTime * 4f); if (took && !s.isPlaying) s.Play(); else if (s.volume <= 0f && s.isPlaying) s.Stop();
        }
        // The coin's edge takes off a ragged strip between where it was and where it is.
        bool Rub()
        {
            bool any = false; float len = Vector2.Distance(was, at); int steps = Mathf.Max(1, Mathf.CeilToInt(len / .012f)); const float R = .046f;
            for (int q = 0; q <= steps; q++)
            {
                var c = Vector2.Lerp(was, at, q / (float)steps); int x0 = Mathf.Max(0, (int)((c.x - R * 1.25f) * W)), x1 = Mathf.Min(W - 1, (int)((c.x + R * 1.25f) * W)), y0 = Mathf.Max(0, (int)((1f - c.y - R) * H)), y1 = Mathf.Min(H - 1, (int)((1f - c.y + R) * H));
                for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) { int i = y * W + x; if (left[i].a == 0) continue; float dx = ((x + .5f) / W - c.x) / 1.25f, dy = 1f - (y + .5f) / H - c.y; if (dx * dx + dy * dy < R * R * (.72f + .5f * Mathf.PerlinNoise(x * .45f, y * .45f))) { left[i].a = 0; any = true; } }
            }
            return any;
        }
        void Check()
        {
            bool all = true; for (int i = 0; i < 6; i++) { var s = Spot(i); int n = 0, gone = 0; for (float v = .15f; v < .9f; v += .1f) for (float u = .15f; u < .9f; u += .1f) { n++; if (left[(int)((1f - (s.yMin + s.height * v)) * H) * W + (int)((s.xMin + s.width * u) * W)].a == 0) gone++; } bare[i] = gone / (float)n; all &= bare[i] > .55f; } if (all && !card.Done) Settle();
        }

        /// <summary>Drawn by the HUD, over everything.</summary>
        public void Draw(float s, Font bold, Texture2D white)
        {
            if (card == null) return; float k = Mathf.SmoothStep(0f, 1f, shown), h = 640f * s, w = h * .72f; var r = new Rect(Screen.width * .5f - w * .5f, Screen.height * .5f - h * .5f + (1f - k) * 120f * s, w, h); var keep = GUI.color; GUI.color = new Color(0f, 0f, 0f, .62f * k); GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), white); GUI.color = new Color(1f, 1f, 1f, k);
            var sheet = Resources.Load<Texture2D>("Sites/tickets_c"); if (sheet != null) GUI.DrawTextureWithTexCoords(r, sheet, SiteGeo.Picture(StoreVisit.Goods[card.Good])); var ink = new GUIStyle(GUI.skin.label) { font = bold, alignment = TextAnchor.MiddleCenter, fontSize = Mathf.RoundToInt(34f * s) };
            for (int i = 0; i < 6; i++) { var q = Spot(i); var b = new Rect(r.x + q.x * w, r.y + q.y * h, q.width * w, q.height * h); GUI.color = new Color(.97f, .95f, .88f, k); GUI.DrawTexture(b, white); bool hit = card.Done && card.Pays > 0 && card.Spots[i] == card.Pays; if (hit) { GUI.color = new Color(1f, .84f, .2f, k * (.6f + .4f * Mathf.Sin(Time.unscaledTime * 9f))); GUI.DrawTexture(b, white); } GUI.color = new Color(1f, 1f, 1f, k); ink.normal.textColor = hit ? new Color(.65f, .05f, .05f) : new Color(.12f, .12f, .16f); GUI.Label(b, card.Spots[i] >= 1000 ? "$" + (card.Spots[i] / 1000f).ToString("0.#") + "K" : "$" + card.Spots[i], ink); }
            GUI.DrawTexture(r, silver); if (coin == null) coin = MakeCoin(); float c = 84f * s; GUI.DrawTexture(new Rect(r.x + at.x * w - c * .5f, r.y + at.y * h - c * .5f, c, c), coin);
            string says = card.Done ? card.Pays > 0 ? $"${card.Pays:#,0}!" : "Nothing" : "MATCH 3 TO WIN"; ink.fontSize = Mathf.RoundToInt((card.Done ? 58f : 26f) * s); ink.normal.textColor = card.Done && card.Pays > 0 ? new Color(1f, .85f, .25f) : Color.white; GUI.Label(new Rect(0f, r.yMax + 8f * s, Screen.width, 70f * s), says, ink); ink.fontSize = Mathf.RoundToInt(18f * s); ink.normal.textColor = new Color(.8f, .82f, .85f); GUI.Label(new Rect(0f, r.yMax + 72f * s, Screen.width, 28f * s), card.Done ? Cards.Count > 0 ? $"T  next ticket ({Cards.Count})  ·  E  done" : "E  done" : "Move the mouse to scratch  ·  T  all at once", ink); GUI.color = keep;
        }
        static Texture2D MakeCoin()
        {
            const int n = 96; var t = new Texture2D(n, n, TextureFormat.RGBA32, true); for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { float dx = (x + .5f) / n * 2f - 1f, dy = (y + .5f) / n * 2f - 1f, r = Mathf.Sqrt(dx * dx + dy * dy), a = Mathf.Atan2(dy, dx); float g = .70f + .14f * (dy - dx) * .5f + (r > .84f ? .12f * Mathf.Sign(Mathf.Sin(a * 60f)) : 0f) + (r > .78f && r < .84f ? -.18f : 0f); float head = new Vector2(dx + .05f, (dy - .1f) * .8f).magnitude; if (head < .38f) g += .08f + .10f * (dx + dy); if (Mathf.Abs(head - .38f) < .025f) g -= .16f; t.SetPixel(x, y, new Color(g, g, g * 1.02f, Mathf.Clamp01((1f - r) * 40f))); } t.Apply(); return t;
        }
        public string Status() => card == null ? $"no card out, {Cards.Count} waiting" : $"scratching {StoreVisit.Goods[card.Good].id}: {string.Join(" ", card.Spots)} pays {card.Pays} done {card.Done} bare {string.Join(" ", System.Array.ConvertAll(bare, b => b.ToString("0.0")))}";
    }
}
