using System.IO;
using SurviveI95.Game;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace SurviveI95.EditorTools
{
    /// <summary>A fall as a sheet of pictures (test command "fallstrip"): the bike goes down and a camera of its own travels beside the rider.</summary>
    public static class FallStrip
    {
        const int W = 480, H = 360, Across = 5, Down = 4; static PlayerCar car; static Camera cam; static RenderTexture rt; static Texture2D sheet; static int n; static float from, every; static string path; static Vector3 last, along; public static string State = "idle";
        public static string Go(PlayerCar who, string file, string cause, float side, float step)
        {
            if (!who.IsBike) return "not on a motorcycle"; End();
            car = who; path = file; every = step; n = 0; along = car.transform.forward; along.y = 0f; along.Normalize(); last = car.transform.position;
            cam = new GameObject("FallStrip").AddComponent<Camera>(); cam.CopyFrom(Camera.main); cam.enabled = false; cam.fieldOfView = 38f; cam.nearClipPlane = .1f; rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32); sheet = new Texture2D(W * Across, H * Down, TextureFormat.RGB24, false);
            car.Sim.Fall(cause, side); from = Time.time; State = "filming"; EditorApplication.update += Step; return "filming";
        }
        static void Step()
        {
            if (!Application.isPlaying || cam == null) { End(); return; }
            if (Time.time < from + n * every) return;
            var hips = car.ThrownRider; last = hips != null ? hips.transform.position : car.transform.position + Vector3.up * .7f;
            var right = Vector3.Cross(Vector3.up, along); cam.transform.position = last + right * 3.4f - along * 1.9f + Vector3.up * .75f; cam.transform.LookAt(last);
            RenderPipeline.SubmitRenderRequest(cam, new RenderPipeline.StandardRequest { destination = rt });
            var was = RenderTexture.active; RenderTexture.active = rt; sheet.ReadPixels(new Rect(0, 0, W, H), n % Across * W, (Down - 1 - n / Across) * H); RenderTexture.active = was;
            if (++n < Across * Down) return;
            sheet.Apply(); File.WriteAllBytes(path, sheet.EncodeToPNG()); State = "done " + path; End();
        }
        static void End() { EditorApplication.update -= Step; if (cam != null) Object.Destroy(cam.gameObject); if (rt != null) rt.Release(); if (sheet != null) Object.Destroy(sheet); cam = null; rt = null; sheet = null; }
    }
}
