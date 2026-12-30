using System.Collections.Generic;
using System.Text;
using SurviveI95.Game;
using UnityEngine;

namespace SurviveI95.EditorTools
{
    /// <summary>
    /// Measures a car's interior from the driver's eye (x right, y up, z ahead, meters), for placing knobs, levers and hands on models
    /// that came without them. `cabinprobe down x0 x1 z0 z1 step` prints how high the first surface is under each point;
    /// `cabinprobe ahead x0 x1 y0 y1 step` how far ahead the dashboard is.
    /// </summary>
    public static class CabinProbe
    {
        /// <summary>A picture from a point in the car toward another, both from the driver's eye: cabinshot name x y z tx ty tz [fov].</summary>
        public static string Shot(PlayerCar car, string name, Vector3 from, Vector3 to, float fov)
        {
            var c = Camera.main; var t = c.transform; var p0 = t.position; var r0 = t.rotation; float f0 = c.fieldOfView, n0 = c.nearClipPlane; var m = car.IsRig ? car.RigBody.localToWorldMatrix : car.BodySpace; var a = m.MultiplyPoint3x4(car.Eye + from); var b = m.MultiplyPoint3x4(car.Eye + to);
            t.position = a; t.rotation = Quaternion.LookRotation(b - a, car.transform.up); c.fieldOfView = fov; c.nearClipPlane = .02f; var rt = new RenderTexture(1280, 720, 24); var was = c.targetTexture; c.targetTexture = rt; c.Render(); c.targetTexture = was; RenderTexture.active = rt; var x = new Texture2D(1280, 720, TextureFormat.RGB24, false); x.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); RenderTexture.active = null;
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(System.IO.Path.GetFullPath(".livebridge"), "shots", name + ".png"), x.EncodeToPNG()); Object.Destroy(x); rt.Release(); t.SetPositionAndRotation(p0, r0); c.fieldOfView = f0; c.nearClipPlane = n0; return "cabinshot " + name;
        }

        public static string Run(PlayerCar car, string way, float a0, float a1, float b0, float b1, float step)
        {
            var root = car.IsRig ? car.RigBody : car.BodyRoot; var made = new List<GameObject>(); const int Layer = 30; float Dist = 2.5f;
            foreach (var f in root.GetComponentsInChildren<MeshFilter>())
            {
                var r = f.GetComponent<MeshRenderer>(); if (f.sharedMesh == null || r == null || !r.enabled || r.sharedMaterial != null && r.sharedMaterial.renderQueue > 2900) continue; if (f.GetComponentInParent<Person>() != null) continue;
                var g = new GameObject("probe") { layer = Layer }; g.transform.SetPositionAndRotation(f.transform.position, f.transform.rotation); g.transform.localScale = f.transform.lossyScale; var c = g.AddComponent<MeshCollider>(); c.sharedMesh = f.sharedMesh; g.name = f.name; made.Add(g);
            }
            Physics.SyncTransforms(); var m = car.IsRig ? car.RigBody.localToWorldMatrix : car.BodySpace; var sb = new StringBuilder(); bool down = way == "down"; bool was = Physics.queriesHitBackfaces; Physics.queriesHitBackfaces = true; var names = new HashSet<string>();
            sb.Append(down ? "z\\x " : "y\\x "); for (float a = a0; a <= a1 + 1e-4f; a += step) sb.Append($"{a,6:F2}"); sb.Append('\n');
            for (float b = b1; b >= b0 - 1e-4f; b -= step)
            {
                sb.Append($"{b,5:F2}"); for (float a = a0; a <= a1 + 1e-4f; a += step)
                {
                    var from = car.Eye + (down ? new Vector3(a, -.22f, b) : new Vector3(a, b, .12f)); var o = m.MultiplyPoint3x4(from); var d = m.MultiplyVector(down ? Vector3.down : Vector3.forward).normalized;
                    if (Physics.Raycast(o, d, out var hit, Dist, 1 << Layer)) { sb.Append($"{(down ? -.22f - hit.distance : .12f + hit.distance),6:F2}"); names.Add(hit.collider.name); } else sb.Append("     -");
                }
                sb.Append('\n');
            }
            Physics.queriesHitBackfaces = was; foreach (var g in made) Object.DestroyImmediate(g); return sb + string.Join(", ", names);
        }
    }
}
