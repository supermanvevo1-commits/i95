using System.Collections.Generic;
using SurviveI95.Sim;
using SurviveI95.World;
using UnityEngine;

namespace SurviveI95.Game
{
    /// <summary>What a gas station store sounds like: a tune from the ceiling, fridges, tubes that buzz, and the highway going dull behind
    /// the door. Standing outside you hear a little of it through the glass. Room: Tools/make_store_room.py. Tunes: StoreMusic/tune_a and tune_b, real recordings only; without them the store has just its room. Nothing plays away from a store.</summary>
    public sealed class StoreSound : MonoBehaviour
    {
        PlayerCar car; AudioSource tune, room; AudioLowPassFilter glass, outside; float inside; RouteSite at; public static bool Music = true;
        const float TuneLevel = .30f, RoomLevel = .34f;

        void Awake() { car = GetComponent<PlayerCar>(); }

        AudioSource Make(Transform on, AudioClip clip) { var s = on.gameObject.AddComponent<AudioSource>(); s.clip = clip; s.loop = true; s.playOnAwake = false; s.spatialBlend = 0f; s.volume = 0f; s.bypassListenerEffects = true; return s; }

        void LateUpdate()
        {
            var shop = car.Shop; var me = shop != null ? shop.Me : null; var site = me != null && shop.Here != null && shop.Here.Store != null ? shop.Here : null; float dt = Time.deltaTime;
            if (site == null && tune == null) return;
            if (tune == null)
            {
                var t = new GameObject("Store sound").transform; t.SetParent(transform, false); tune = Make(t, null); room = Make(t, Resources.Load<AudioClip>("StoreMusic/room")); glass = t.gameObject.AddComponent<AudioLowPassFilter>(); room.Play();
            }
            if (site != null && site != at)
            {
                at = site; bool rough = site.Row.rough; bool second = site.Row.style == "travel" || site.Row.style == "deco"; tune.Stop(); tune.clip = Resources.Load<AudioClip>("StoreMusic/" + (second ? "tune_a" : "tune_b")) ?? Resources.Load<AudioClip>("StoreMusic/tune_a"); tune.pitch = rough ? .955f : 1f; // the sketchy one's player runs slow
                if (tune.clip != null) { tune.time = Mathf.Repeat(Time.time * 7f, tune.clip.length - 1f); tune.Play(); } // it was playing before you came
            }
            float want = 0f, near = 0f; if (site != null) { want = me.Indoors ? 1f : 0f; float ds = Mathf.Abs(me.S - site.Store.DoorS), dl = Mathf.Max(0f, site.Store.FrontLat - me.Lat), d = Mathf.Sqrt(ds * ds + dl * dl); near = me.Indoors ? 1f : Mathf.Clamp01(1f - (d - 1f) / 9f); }
            inside = Mathf.MoveTowards(inside, want, dt / .7f); float full = Mathf.SmoothStep(0f, 1f, inside), leak = near * near * .35f;
            tune.volume = Music ? Mathf.MoveTowards(tune.volume, TuneLevel * Mathf.Max(full, leak), dt * .5f) : 0f; room.volume = Mathf.MoveTowards(room.volume, RoomLevel * full, dt * .6f); glass.cutoffFrequency = Mathf.Lerp(900f, 16000f, full * full);
            // The road through the glass: only its low end gets in.
            if (outside == null && full > 0f) { var ear = FindAnyObjectByType<AudioListener>(); if (ear != null && !ear.TryGetComponent(out outside)) outside = ear.gameObject.AddComponent<AudioLowPassFilter>(); }
            if (outside != null) { outside.enabled = full > 0f; outside.cutoffFrequency = 16000f * Mathf.Pow(700f / 16000f, full); }
            if (site == null && tune.volume <= 0f && inside <= 0f) { tune.Stop(); at = null; }
        }

        void OnDestroy() { if (outside != null) Destroy(outside); }
        public string Status() => tune == null ? "no store yet" : System.FormattableString.Invariant($"{(tune.clip != null ? tune.clip.name : "-")} playing={tune.isPlaying} vol={tune.volume:F2} room={room.volume:F2} inside={inside:F2} road under {(outside != null && outside.enabled ? outside.cutoffFrequency : 22000f):F0} Hz");
    }
}
