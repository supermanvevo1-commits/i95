using System.IO;
using UnityEditor;
using UnityEditor.Recorder;
using UnityEditor.Recorder.Encoder;
using UnityEditor.Recorder.Input;
using UnityEngine;

namespace SurviveI95.EditorTools
{
    /// <summary>
    /// Records short clips of the game view, with sound, for the creator to watch on the phone (Unity Recorder, MP4).
    /// Live bridge: `record <name> <seconds>` in Play mode; the file lands in .livebridge/clips/<name>.mp4 when it's done.
    /// Tools/clip.ps1 then makes a small copy that's quick to send.
    /// </summary>
    public static class ClipRecorder
    {
        static RecorderController controller;
        static double stopAt;
        public static string LastFile = "", State = "idle";

        public static string Start(string name, float seconds)
        {
            if (!EditorApplication.isPlaying) return "ERROR not in play mode";
            if (controller != null && controller.IsRecording()) return "ERROR already recording " + LastFile;
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".livebridge", "clips"));
            Directory.CreateDirectory(dir);
            var settings = ScriptableObject.CreateInstance<RecorderControllerSettings>();
            var movie = ScriptableObject.CreateInstance<MovieRecorderSettings>();
            movie.name = name; movie.Enabled = true;
            movie.EncoderSettings = new CoreEncoderSettings { Codec = CoreEncoderSettings.OutputCodec.MP4, EncodingQuality = CoreEncoderSettings.VideoEncodingQuality.Medium };
            movie.ImageInputSettings = new GameViewInputSettings { OutputWidth = 1280, OutputHeight = 720 };
            movie.AudioInputSettings.PreserveAudio = true;
            movie.OutputFile = Path.Combine(dir, name);
            settings.AddRecorderSettings(movie);
            settings.SetRecordModeToManual();
            settings.FrameRate = 30f;
            controller = new RecorderController(settings);
            controller.PrepareRecording();
            controller.StartRecording();
            LastFile = movie.OutputFile + ".mp4"; State = "recording";
            stopAt = EditorApplication.timeSinceStartup + seconds;
            EditorApplication.update -= Tick; EditorApplication.update += Tick;
            return $"recording {seconds:F0} s to {LastFile}";
        }

        static void Tick()
        {
            bool stop = controller == null || !EditorApplication.isPlaying || EditorApplication.timeSinceStartup >= stopAt;
            if (!stop) return;
            EditorApplication.update -= Tick;
            if (controller != null && controller.IsRecording()) controller.StopRecording();
            State = "done";
        }
    }
}
