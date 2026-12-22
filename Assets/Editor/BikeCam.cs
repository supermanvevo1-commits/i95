using SurviveI95.Game;
using SurviveI95.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace SurviveI95.EditorTools
{
    /// <summary>For clips (7.5): the game camera follows a traffic bike, and its rider too once they're thrown. The game's own
    /// camera code runs as always; this only moves the camera for the picture. Live bridge: bikecam id [m] [angle] [height], bikecam off.</summary>
    public static class BikeCam
    {
        static int id = -1; static float dist, angle, up; static Vector3 at; static bool fresh; static PlayerCar car;

        public static string Follow(PlayerCar player, int bike, float meters, float degrees, float height)
        {
            Off(); car = player; id = bike; dist = meters; angle = degrees; up = height; fresh = true;
            RenderPipelineManager.beginContextRendering += Place;
            return "following bike " + bike;
        }

        public static string Off() { RenderPipelineManager.beginContextRendering -= Place; id = -1; return "bike camera off"; }

        static void Place(ScriptableRenderContext context, System.Collections.Generic.List<Camera> cameras)
        {
            if (!Application.isPlaying || car == null) { Off(); return; }
            var cam = car.chaseCamera; if (cam == null || !cameras.Contains(cam)) return;
            var traffic = car.GetComponent<TrafficManager>(); var bike = traffic.Sim.Cars.Find(o => o.Id == id);
            var root = bike != null ? traffic.RootOf(bike) : null; if (root == null) return;
            var look = root.position + Vector3.up * .75f; float back = dist;
            var lies = bike.Wrecked ? traffic.Sim.RoadObjects.FindLast(o => o.Kind == RoadObjectKind.Rider && o.View is RiderDoll) : null;
            if (lies != null)
            {
                var hips = ((RiderDoll)lies.View).Pelvis.position; look = Vector3.Lerp(look, hips, Mathf.Clamp01(.4f + Vector3.Distance(hips, look) * .08f)); // the further apart, the more it is about the rider
            }
            var forward = car.Path.Tangent(bike.S); forward.y = 0f; forward.Normalize();
            var want = look - Quaternion.Euler(0f, -angle, 0f) * forward * back + Vector3.up * up;
            // Smoothed relative to the bike, so its speed adds no lag.
            var middle = lies != null ? look : root.position; var offset = want - middle; at = fresh ? offset : Vector3.Lerp(at, offset, 1f - Mathf.Exp(-4f * Time.deltaTime)); fresh = false;
            cam.transform.position = middle + at; cam.transform.LookAt(look);
        }
    }
}
