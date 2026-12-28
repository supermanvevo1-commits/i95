using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using SurviveI95.Sim;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace SurviveI95.EditorTools
{
    /// <summary>
    /// Keeps out of the finished game anything on the radio nobody has permission for (M7d): a recording without its whole license
    /// written down in radio.json, an audio file no station lists, and the temporary computer voices used while building. A development
    /// build only warns. Live bridge: `radiocheck`.
    /// </summary>
    public class RadioCheck : IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;
        static readonly string[] Sounds = { ".mp3", ".ogg", ".wav", ".aif", ".aiff", ".flac" };

        /// <summary>What must not ship, one line each; and how much is still a stand-in.</summary>
        public static List<string> Problems(out int madeUp, out int recorded)
        {
            var bad = new List<string>(); madeUp = recorded = 0; var file = JsonUtility.FromJson<RadioFile>(File.ReadAllText("Assets/Resources/Data/radio.json")); const string own = "Assets/ThirdParty/Radio/Resources/Radio/my_stations.json"; var all = File.Exists(own) ? file.stations.Concat(JsonUtility.FromJson<RadioFile>(File.ReadAllText(own)).stations) : file.stations; /* the creator's own songs, which nobody has cleared */ var songs = all.SelectMany(s => s.songs).ToDictionary(s => s.id); var found = new HashSet<string>();
            foreach (var f in AssetDatabase.GetAllAssetPaths().Where(p => p.Contains("/Resources/Radio/") && Sounds.Contains(Path.GetExtension(p).ToLowerInvariant())))
            {
                string n = Path.GetFileNameWithoutExtension(f); if (f.Contains("/Voices/")) { if (n.StartsWith("temp_")) bad.Add("temporary computer voice: " + f); continue; }
                if (!songs.TryGetValue(n, out var song)) bad.Add("no station lists this recording: " + f); else { found.Add(n); if (song.license == null || !song.license.Complete) bad.Add("license not complete: " + song.artist + ", " + song.title + " (" + f + ")"); }
            }
            foreach (var s in songs.Values) { if (found.Contains(s.id)) recorded++; else if (s.placeholder) madeUp++; else bad.Add("listed as a real song, but there is no recording: " + s.id + " " + s.title); }
            return bad;
        }

        public static string Report()
        {
            var bad = Problems(out int madeUp, out int recorded); var sb = new StringBuilder($"{recorded} recorded songs, {madeUp} made up by the game, {bad.Count} that must not ship"); foreach (var b in bad.Take(30)) sb.Append("\n  ").Append(b); if (bad.Count > 30) sb.Append($"\n  and {bad.Count - 30} more"); return sb.ToString();
        }

        public void OnPreprocessBuild(BuildReport report)
        {
            var bad = Problems(out int madeUp, out _); if (madeUp > 0) Debug.LogWarning($"[RadioCheck] {madeUp} songs are still made up by the game");
            if (bad.Count == 0) return; if ((report.summary.options & BuildOptions.Development) != 0) { Debug.LogWarning("[RadioCheck] " + Report()); return; } throw new BuildFailedException("[RadioCheck] " + Report());
        }
    }
}
