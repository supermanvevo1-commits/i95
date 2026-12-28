using System.IO;
using SurviveI95.Game;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace SurviveI95.EditorTools
{
    /// <summary>Waits for somebody to be thrown from a car, then films it as a sheet of 20 pictures from a camera of its own that
    /// goes along beside them (7.6). angle: 0 from behind, 90 from the right, 180 from ahead. Bridge: ejectfilm.</summary>
    public static class EjectFilm
    {
        const int W = 640, H = 400, Across = 4, Down = 5; static PlayerCar car; static Camera cam; static RenderTexture rt; static Texture2D sheet; static int n; static float from, every, angle, far, up; static string path; static Vector3 along; static RiderDoll who, before; public static string State = "idle";
        public static string Go(PlayerCar player, string file, float step, float degrees, float meters, float height)
        {
            End(); car = player; path = file; every = step; angle = degrees; far = meters; up = height; n = 0; who = null; before = car.Traffic.LastThrown;
            cam = new GameObject("EjectFilm").AddComponent<Camera>(); cam.CopyFrom(Camera.main); cam.enabled = false; cam.fieldOfView = 46f; cam.nearClipPlane = .1f; rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32); sheet = new Texture2D(W * Across, H * Down, TextureFormat.RGB24, false);
            State = "waiting"; RenderPipelineManager.endContextRendering += Frame; return State;
        }
        static void Frame(ScriptableRenderContext c, System.Collections.Generic.List<Camera> cams) { if (car == null || !cams.Contains(car.chaseCamera)) return; EditorApplication.delayCall -= Step; EditorApplication.delayCall += Step; }
        static void Step()
        {
            if (!Application.isPlaying || cam == null) { End(); return; }
            if (who == null) { var last = car.Traffic.LastThrown; if (last == null || last == before || last.Root == null) return; who = last; from = Time.time; along = who.Pelvis.linearVelocity; along.y = 0f; along.Normalize(); State = "filming"; }
            if (Time.time < from + n * every) return; if (who.Pelvis == null) { State = "lost them after " + n; End(); return; }
            var at = who.Pelvis.transform.position; cam.transform.position = at - Quaternion.Euler(0f, -angle, 0f) * along * far + Vector3.up * up; cam.transform.LookAt(at + Vector3.up * .15f);
            RenderPipeline.SubmitRenderRequest(cam, new RenderPipeline.StandardRequest { destination = rt });
            var was = RenderTexture.active; RenderTexture.active = rt; sheet.ReadPixels(new Rect(0, 0, W, H), n % Across * W, (Down - 1 - n / Across) * H); RenderTexture.active = was;
            if (++n < Across * Down) return;
            sheet.Apply(); File.WriteAllBytes(path, sheet.EncodeToPNG()); State = "done " + path; End();
        }
        static void End() { RenderPipelineManager.endContextRendering -= Frame; if (cam != null) Object.Destroy(cam.gameObject); if (rt != null) rt.Release(); if (sheet != null) Object.Destroy(sheet); cam = null; rt = null; sheet = null; }
    }
}
