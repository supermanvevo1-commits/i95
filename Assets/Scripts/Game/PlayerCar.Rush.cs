using UnityEngine;
using UnityEngine.InputSystem;

namespace SurviveI95.Game
{
    /// <summary>What a Cannonball run (M10) needs from the car: the look over the shoulder through the back window, the look down
    /// at the speedometer, and how far the driver's eyes are off the road.</summary>
    public partial class PlayerCar
    {
        public Cannonball Cannon { get; private set; } public SpeedRush Rush { get; private set; } public MirrorRig Mirrors => mirrors;
        void AddRush() { Rush = gameObject.AddComponent<SpeedRush>(); Cannon = gameObject.AddComponent<Cannonball>(); }
        bool Rushing => Cannon != null && Cannon.On;

        /// <summary>Holds the look at the speedometer, for tests.</summary>
        [System.NonSerialized] public bool TestDial;
        /// <summary>0 eyes up, 1 on the speedometer. In the car the eyes go to the real one; from outside the dial comes up on screen.</summary>
        public float DialLook { get; private set; }
        /// <summary>0 facing forward, 1 turned round to the back window.</summary>
        public float ShoulderLook { get; private set; }
        /// <summary>Looking back from the driver's seat with your own neck, rather than through the camera over the hood.</summary>
        bool OwnNeck => Rushing && Cockpit && !IsBike && !IsRig;
        bool dialFlick;

        /// <summary>How far the eyes are off the road, 0-1: a mirror, the back window, a side window, the speedometer, the phone or radio.</summary>
        public float LookAway => Mathf.Max(Mathf.Max(Glance, DialLook), Mathf.Max(Mathf.Max(ShoulderLook, lookingBack && !OwnNeck ? 1f : 0f), Mathf.Max(Cockpit ? Mathf.Clamp01((Mathf.Abs(lookYaw) - 25f) / 45f) : 0f, eyesOff)));
        /// <summary>Which way the head is turned, -1 left to 1 right.</summary>
        public float LookSide => ShoulderLook > .05f ? 1f : Glance > .05f ? glanceMirror == 0 ? -1f : glanceMirror == 2 ? 1f : .5f : DialLook > .05f ? 0f : Mathf.Clamp(lookYaw / 60f, -1f, 1f);

        // Tab, or a flick down while on a mirror: the speedometer.
        void UpdateRushLooks(Keyboard k, float flickDown)
        {
            if (Cockpit && (Rushing || dialNumber != null || bodyFor == "sport_sedan")) Speedometer(out _, out _); // keeps the number on the dash running (the sport sedan's was painted on at zero, for every driver)
            if (!glancing) dialFlick = false; else if (Rushing && flickDown > 7f) dialFlick = true;
            bool want = Rushing && !lookingBack && (TestDial || dialFlick || k != null && k.tabKey.isPressed); if (want) glancing = false;
            // The faster you go, the faster the eyes snap there and back.
            DialLook = Mathf.MoveTowards(DialLook, want ? 1f : 0f, Time.deltaTime / Mathf.Lerp(.32f, .18f, Rush.Feel.Build));
            ShoulderLook = Mathf.MoveTowards(ShoulderLook, lookingBack && OwnNeck ? 1f : 0f, Time.deltaTime / Mathf.Lerp(.42f, .26f, Rush.Feel.Build));
        }

        /// <summary>The middle of the speedometer in the world, and its half width (m); false when this car has none to look at.</summary>
        bool Speedometer(out Vector3 at, out float half)
        {
            Transform needle = null;
            if (IsRig) { foreach (var (p, g) in rigNeedles) if (g == "Speed") needle = p; } else if (bodyFor != "") { foreach (var (p, g) in IsBike ? bikeNeedles : bodyNeedles) if (g == "Speed") needle = p; } else needle = speedNeedle;
            at = needle != null ? needle.position : Vector3.zero; half = .075f; if (needle == null) return false;
            FaceTheDial(needle); if (dialMiddle != null) { half = Vector3.Distance(at, dialMiddle.position) * .95f; at = Vector3.Lerp(at, dialMiddle.position, .62f); return true; }
            var r = needle.parent != null ? needle.parent.GetComponent<Renderer>() : null; if (r != null) half = Mathf.Clamp(r.bounds.extents.magnitude * .75f, .04f, .12f); return true;
        }

        // ---- numbers on the dials: the downloaded cars' faces have marks and a needle but nothing to read (the family sedan's has its own)
        Transform dialMiddle; TextMesh dialNumber; Transform dialFor; int dialShown = -1;

        /// <summary>Writes the figures on this needle's face once, and keeps the big number going while someone looks.</summary>
        void FaceTheDial(Transform needle)
        {
            if (needle == speedNeedle || speedText == null || needle.parent == null) return;
            if (dialFor != needle)
            {
                dialFor = needle; dialMiddle = null; dialNumber = null; dialShown = -1; var face = needle.parent; var mf = face.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null) return;
                float unit = Mathf.Max(1e-4f, Mathf.Abs(face.lossyScale.x)), r = mf.sharedMesh.bounds.extents.x * unit;
                TextMesh Write(string text, Vector3 local, float height)
                {
                    var t = Instantiate(speedText.gameObject, face).GetComponent<TextMesh>(); t.name = "DialFigure"; t.gameObject.SetActive(true); t.text = text; t.anchor = TextAnchor.MiddleCenter;
                    t.transform.localPosition = local / unit; t.transform.localRotation = Quaternion.LookRotation(Vector3.down, Vector3.forward); t.transform.localScale = speedText.transform.localScale * (height / .022f / unit); return t;
                }
                float high = IsBike ? .012f : .004f; Transform tach = null; foreach (var (p, g) in bodyNeedles) if (g == "Tach") tach = p;
                if (bodyFor == "sport_sedan" && tach != null)
                {
                    // Its speed is a number in the middle of the screen, painted on at zero: the live one goes over it.
                    var mid = face.InverseTransformPoint((tach.position + needle.position) / 2f) * unit; mid.y = .014f; mid.z += r * .55f; dialNumber = Write("0", mid + new Vector3(0f, .001f, 0f), .017f); dialMiddle = dialNumber.transform;
                    var plate = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(plate.GetComponent<Collider>()); plate.name = "DialPlate"; plate.transform.SetParent(face, false); plate.transform.localPosition = mid / unit; plate.transform.localRotation = Quaternion.LookRotation(Vector3.down, Vector3.forward); plate.transform.localScale = new Vector3(.03f, .019f, 1f) / unit;
                    var ink = new Material(Shader.Find("Universal Render Pipeline/Unlit")); ink.SetColor("_BaseColor", new Color(.004f, .005f, .007f)); var pr = plate.GetComponent<MeshRenderer>(); pr.sharedMaterial = ink; pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                else
                {
                    // Behind the pickup's wheel only the top of the dial shows, so its number sits between the two dials.
                    if (bodyFor == "pickup" && tach != null) { var mid = face.InverseTransformPoint((tach.position + needle.position) / 2f) * unit; mid.y = .034f; mid.z += r * .95f; dialNumber = Write("0", mid, r * .5f); dialMiddle = dialNumber.transform; }
                    for (int v = 0; v <= 160; v += 40) { float a = (-135f + 270f * v / 160f) * Mathf.Deg2Rad; Write(v.ToString(), new Vector3(Mathf.Sin(a) * r * .56f, high, Mathf.Cos(a) * r * .56f), r * .2f); }
                    if (dialNumber == null) dialNumber = Write("0", new Vector3(0f, high, -r * .52f), r * .3f);
                }
            }
            int mph = Mathf.RoundToInt(Mathf.Abs(Sim.Speed) * Sim_Mph); if (dialNumber != null && mph != dialShown) { dialShown = mph; dialNumber.text = mph.ToString(); }
        }
        const float Sim_Mph = SurviveI95.Sim.DriveSim.MetersPerSecondToMph;

        /// <summary>Turns the driver's own view to the back window or down to the speedometer, over where the eyes were.</summary>
        void RushView(ref Vector3 head, ref Quaternion look)
        {
            if (ShoulderLook > 0f)
            {
                // Round over the right shoulder, the body twisting in toward the middle of the car to see past the headrest.
                float k = Mathf.SmoothStep(0f, 1f, ShoulderLook); head = Vector3.Lerp(head, transform.TransformPoint(cockpitEye + new Vector3(-cockpitEye.x * .75f, .02f, -.06f)), k);
                look *= Quaternion.Euler(-look.eulerAngles.x * k * .5f + 5f * k, 171f * k, 0f);
            }
            if (DialLook > 0f && Speedometer(out var at, out _)) { float k = Mathf.SmoothStep(0f, 1f, DialLook); head += (at - head) * (.12f * k); look = Quaternion.Slerp(look, Quaternion.LookRotation(at - head, transform.up), k); }
        }

        /// <summary>The view's height in degrees once the eyes are on the dial.</summary>
        float RushFov(float fov)
        {
            if (DialLook > 0f && Cockpit && Speedometer(out var at, out float half)) return Mathf.Lerp(fov, Mathf.Clamp(2f * Mathf.Atan(half * 1.5f / Vector3.Distance(chaseCamera.transform.position, at)) * Mathf.Rad2Deg, 12f, 32f), Mathf.SmoothStep(0f, 1f, DialLook));
            return fov;
        }
    }
}
