using UnityEngine;

namespace SurviveI95.Game
{
    /// <summary>
    /// The song a scenario opens with (the creator, 2026-12-25: "Life Is Real" for the road trip). It plays once through the car's own
    /// speakers when you set off, in place of the station; changing the station ends it, and when it's over the radio carries on. Its
    /// quiet first minute and a quarter is the ramp and the merge, and the beat comes in at 1:18, out on the highway. The file is in
    /// ThirdParty/Music, out of the repository: it's somebody's released record, so it needs a license before the game is sold, and
    /// "Safe for streaming" leaves it out.
    /// </summary>
    public partial class CarRadio
    {
        AudioSource first; ResourceRequest firstLoading; string firstTitle = "", firstArtist = ""; bool firstBegun, firstHeld;
        /// <summary>The opening song has the speakers.</summary>
        public bool Opening => firstTitle != "";
        public float OpeningAt => first != null && first.clip != null ? first.time : 0f;

        public void Open(string file, string title, string artist)
        {
            CloseOpening(); if (string.IsNullOrEmpty(file) || StreamSafe) return; firstTitle = title; firstArtist = artist; firstBegun = false; On = true; /* the trip opens with it even if the radio was left off last time; slash still turns it off */ firstLoading = Resources.LoadAsync<AudioClip>("Music/" + file); Quiet(); Changed();
        }

        public void CloseOpening()
        {
            if (!Opening) return; firstTitle = firstArtist = ""; firstLoading = null; if (first != null) { var c = first.clip; first.Stop(); first.clip = null; if (c != null) Resources.UnloadAsset(c); } Changed();
        }

        void StepOpening()
        {
            if (!Opening) return; if (car.InMenu && Time.timeScale > 0f && firstBegun) { CloseOpening(); return; } // back at the title
            if (first == null) { first = decks[0].gameObject.AddComponent<AudioSource>(); first.playOnAwake = false; first.spatialBlend = 0f; first.dopplerLevel = 0f; first.priority = 20; }
            if (firstLoading != null) { if (!firstLoading.isDone) return; first.clip = firstLoading.asset as AudioClip; firstLoading = null; if (first.clip == null) { CloseOpening(); return; } }
            first.volume = Mathf.Clamp01(gain * 1.8f); /* well over the road: at .85 the tires and the engine buried the beat */ if (AudioListener.pause || car.InMenu) return;
            if (!On) { if (first.isPlaying) { first.Pause(); firstHeld = true; } return; }
            if (!firstBegun) { if (wake < .05f || Mathf.Abs(car.Sim.Speed) < .5f) return; firstBegun = true; firstHeld = false; first.Play(); return; } // once the title song has faded and you pull away
            if (firstHeld) { firstHeld = false; first.UnPause(); return; } if (!first.isPlaying) CloseOpening();
        }
    }
}
