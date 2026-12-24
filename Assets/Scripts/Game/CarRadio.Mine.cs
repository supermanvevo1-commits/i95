using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

namespace SurviveI95.Game
{
    /// <summary>
    /// My Music: songs the player drops into Documents/Survive the I-95/My Music become a station of their own (MP3, OGG or WAV, folders inside
    /// it too). They are read from the disk as they play and never leave the computer. Each drive shuffles them. A file that can't be
    /// played is skipped. "Safe for streaming" hides the station, since nobody has cleared those songs for a video.
    /// </summary>
    public partial class CarRadio
    {
        readonly List<string> mine = new List<string>(); int mineAt; AudioSource own; UnityWebRequest asking; string mineTitle = "", mineArtist = ""; float mineResume; int mineBad; bool mineWasPaused;
        public bool HasMine => mine.Count > 0 && !StreamSafe;
        public int MineCount => mine.Count;
        public static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Survive the I-95", "My Music");
        static readonly Dictionary<string, AudioType> Kinds = new Dictionary<string, AudioType>(StringComparer.OrdinalIgnoreCase) { [".mp3"] = AudioType.MPEG, [".ogg"] = AudioType.OGGVORBIS, [".wav"] = AudioType.WAV };

        /// <summary>Looks in the folder, making it the first time so there is somewhere to drop songs.</summary>
        public void ReadFolder()
        {
            mine.Clear(); mineAt = 0;
            try
            {
                if (!Directory.Exists(Folder)) { Directory.CreateDirectory(Folder); return; }
                foreach (var f in Directory.EnumerateFiles(Folder, "*.*", SearchOption.AllDirectories)) if (Kinds.ContainsKey(Path.GetExtension(f))) { mine.Add(f); if (mine.Count >= 5000) break; }
            }
            catch (Exception e) { Debug.LogWarning("[Radio] can't read My Music: " + e.Message); }
            for (int i = mine.Count - 1; i > 0; i--) { int j = UnityEngine.Random.Range(0, i + 1); (mine[i], mine[j]) = (mine[j], mine[i]); }
        }

        /// <summary>"Artist - Title.mp3" gives both; anything else is all title.</summary>
        static (string artist, string title) Named(string file) { string n = Path.GetFileNameWithoutExtension(file).Replace('_', ' ').Trim(); int d = n.IndexOf(" - ", StringComparison.Ordinal); return d > 0 ? (n.Substring(0, d).Trim(), n.Substring(d + 3).Trim()) : ("", n); }

        void StepMine()
        {
            if (own == null) { own = decks[0].gameObject.AddComponent<AudioSource>(); own.playOnAwake = false; own.spatialBlend = 0f; own.dopplerLevel = 0f; own.priority = 40; }
            own.volume = gain * .8f; // people's own files are mastered louder than ours
            if (asking != null)
            {
                if (!asking.isDone) return; AudioClip clip = null; if (asking.result == UnityWebRequest.Result.Success) { try { clip = DownloadHandlerAudioClip.GetContent(asking); } catch (Exception) { } }
                asking.Dispose(); asking = null;
                if (clip == null || clip.length < 1f) { if (clip != null) Destroy(clip); Debug.LogWarning("[Radio] can't play " + mine[mineAt % mine.Count]); mineAt++; mineBad++; return; }
                mineBad = 0; own.clip = clip; own.time = Mathf.Min(mineResume, clip.length - .5f); mineResume = 0f; if (On) own.Play(); return;
            }
            if (own.clip != null)
            {
                if (AudioListener.pause || car.InMenu) { mineWasPaused = true; return; } if (!On) { if (own.isPlaying) own.Pause(); mineWasPaused = true; return; }
                if (own.isPlaying) { mineWasPaused = false; return; } if (mineWasPaused) { mineWasPaused = false; own.UnPause(); if (!own.isPlaying) own.Play(); return; }
                Drop(); mineAt++; Changed(); // the song ended: on to the next
            }
            if (!On || car.InMenu || mineBad >= mine.Count) return; // every file was bad: stay quiet rather than go round and round
            string file = mine[mineAt % mine.Count]; (mineArtist, mineTitle) = Named(file); asking = UnityWebRequestMultimedia.GetAudioClip(new Uri(file).AbsoluteUri, Kinds[Path.GetExtension(file)]); ((DownloadHandlerAudioClip)asking.downloadHandler).compressed = true; asking.SendWebRequest();
        }

        // Tuned away: remember the place, so it carries on from there.
        void StopMine() { if (asking != null) { asking.Dispose(); asking = null; } if (own != null && own.clip != null) { mineResume = own.time; Drop(); } }
        void Drop() { var c = own.clip; own.Stop(); own.clip = null; if (c != null) Destroy(c); }
    }
}
