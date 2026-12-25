using System.Collections.Generic;
using System.Linq;
using SurviveI95.Game;
using UnityEngine;
using UnityEngine.Rendering;

namespace SurviveI95.EditorTools
{
    /// <summary>For pictures of the gas stations: holds the game camera at a spot on the nearest lot, so "screen" takes it with bloom,
    /// mist and the wet ground's mirror. In the lot's own terms: across from the exit road, height, along. "gfx site lat y s  toLat toY toS", "gfx site off".</summary>
    public static class SiteCam
    {
        static Vector3 from, to; static PlayerCar car;

        public static string Hold(PlayerCar player, float[] v)
        {
            Off(); car = player; var p = car.transform.position; var site = car.Path.Sites.Where(x => x.IsStation).OrderBy(x => (x.World(x.Length / 2f, 0f) - p).sqrMagnitude).First();
            Vector3 At(float lat, float y, float s) { var w = site.World(s, lat); w.y = site.GroundY(s) + y; return w; }
            from = At(v[0], v[1], v[2]); to = At(v[3], v[4], v[5]); RenderPipelineManager.beginContextRendering += Place; return $"camera held at {site.Row.id}, {Vector3.Distance(from, p):F0} m from the car";
        }

        public static string Off() { RenderPipelineManager.beginContextRendering -= Place; return "camera back with the car"; }

        static void Place(ScriptableRenderContext context, List<Camera> cameras)
        {
            // For every camera that draws: the wet ground's mirror goes first and needs to know where the picture is taken from.
            if (!Application.isPlaying || car == null) { Off(); return; } var cam = car.chaseCamera; if (cam != null) cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(to - from));
        }
    }
}
