using SurviveI95.Data;
using UnityEngine;

namespace SurviveI95.Game
{
    /// <summary>
    /// Articulated vehicles (7.4): the towing vehicle and its trailer as two pieces that bend at the hitch, from real
    /// dimensions. A sleeper tractor and a 53 ft van trailer (16.2 m, the kingpin 0.9 m back from its front, the tandem near
    /// its back); a day cab and a 42 ft fuel tank; a crew-cab pickup and a fifth-wheel camper riding over its bed; an SUV and
    /// a boat on a ball hitch. Generic shapes, no makes. Distances below are meters back from the front bumper.
    /// </summary>
    public static partial class TrafficModels
    {
        public class RigShape
        {
            /// <summary>Front bumper to the hitch, and to the trailer's back (the whole length).</summary>
            public float HitchD, RearD;
        }

        public static RigShape RigShapeOf(string id)
        {
            switch (id)
            {
                case "semi": return new RigShape { HitchD = 6.5f, RearD = 21.75f };
                case "tanker_gasoline":
                case "tanker_diesel": return new RigShape { HitchD = 6.5f, RearD = 19.8f };
                case "fifth_wheel": return new RigShape { HitchD = 4.9f, RearD = 15.4f };
                case "suv_boat": return new RigShape { HitchD = 5.18f, RearD = 13.4f };
                default: return null;
            }
        }

        // The towing vehicle, z = zo + (HitchD - d): built about the hitch when zo is 0.
        static void BuildTow(B b, VehicleDefinition def, RigShape r, float zo, bool wheels)
        {
            float W = def.widthM, hw = W / 2f;
            float Z(float d) => zo + r.HitchD - d;
            switch (def.id)
            {
                case "semi":
                case "tanker_gasoline":
                case "tanker_diesel":
                {
                    bool sleeper = def.id == "semi";
                    // The cab over the steer axle, a sleeper box behind it on the long-haul tractor, the frame rails out to the
                    // drive tandem, the fifth wheel plate, side fuel tanks, the front bumper.
                    TruckCab(b, W, Z(3.0f), 3.0f, 3.2f);
                    if (sleeper) { b.Box(Paint, new Vector3(0, 2.15f, Z(3.75f)), new Vector3(W * .96f, 2.9f, 1.5f)); b.Box(Paint, new Vector3(0, 3.55f, Z(3.2f)), new Vector3(W * .9f, .5f, 2.4f)); }
                    b.Box(Dark, new Vector3(0, .78f, Z(4.4f)), new Vector3(W * .42f, .3f, 7.4f));
                    b.Box(Dark, new Vector3(0, 1.13f, Z(6.5f)), new Vector3(1.6f, .14f, 1.3f));
                    foreach (float s in new[] { -1f, 1f }) b.Cylinder(Trim, new Vector3(s * (hw - .35f), .75f, Z(sleeper ? 4.2f : 3.6f)), .32f, 1.5f, false, 10);
                    b.Box(Trim, new Vector3(0, .62f, Z(.1f)), new Vector3(W * .98f, .35f, .2f));
                    foreach (float s in new[] { -1f, 1f }) b.Box(Dark, new Vector3(s * (hw - .2f), 1.05f, Z(7.15f)), new Vector3(.4f, .5f, 1.9f)); // mud flaps and fenders over the drives
                    if (wheels) Wheels(b, .52f, hw - .26f, .5f, Z(1.0f), Z(6.15f), Z(7.45f));
                    return;
                }
                case "fifth_wheel":
                    Passenger(b, 5.8f, 2.05f, new Cab { H = 1.88f, Shoulder = 1.16f, RearBase = .4f, RearRoof = .42f, FrontRoof = .64f, FrontBase = .73f }, Z(2.9f));
                    b.Box(Dark, new Vector3(0, 1.12f, Z(4.9f)), new Vector3(1.1f, .2f, .9f)); // the hitch in the bed
                    if (wheels) Wheels(b, .4f, hw - .2f, .26f, Z(.95f), Z(5.0f));
                    return;
                case "suv_boat":
                    Passenger(b, 5f, 2f, new Cab { H = 1.82f, Shoulder = 1.1f, RearBase = .02f, RearRoof = .07f, FrontRoof = .62f, FrontBase = .74f }, Z(2.5f));
                    b.Box(Dark, new Vector3(0, .5f, Z(5.05f)), new Vector3(.12f, .1f, .3f)); // the ball mount
                    if (wheels) Wheels(b, .38f, hw - .14f, .24f, Z(.9f), Z(3.98f));
                    return;
            }
        }

        // The trailer, z = zo - (meters behind the hitch): built about the hitch when zo is 0.
        static void BuildTrailer(B b, VehicleDefinition def, RigShape r, float zo, bool wheels)
        {
            float W = def.widthM, hw = W / 2f, len = r.RearD - r.HitchD;
            float Z(float behind) => zo - behind;
            switch (def.id)
            {
                case "semi":
                {
                    // A 53 ft dry van: 2.6 m wide, 4.1 m tall, its floor at 1.25 m; landing gear, the tandem near the back,
                    // the underride guard.
                    float front = -.9f;
                    b.Box(Trim, new Vector3(0, 2.68f, Z((front + len) / 2f)), new Vector3(W, 2.85f, len - front));
                    b.Box(Dark, new Vector3(0, 1.12f, Z((front + len) / 2f)), new Vector3(W * .5f, .22f, len - front));
                    b.Box(Dark, new Vector3(0, .7f, Z(1.6f)), new Vector3(W * .7f, .9f, .2f));
                    b.Box(Dark, new Vector3(0, .55f, Z(len - .15f)), new Vector3(W * .92f, .14f, .12f));
                    RearPanel(b, W, 1.15f, Z(len));
                    if (wheels) Wheels(b, .52f, hw - .3f, .5f, Z(11.7f), Z(12.9f));
                    return;
                }
                case "tanker_gasoline":
                case "tanker_diesel":
                {
                    float front = -.9f;
                    b.Cylinder(Trim, new Vector3(0, 2.05f, Z((front + len) / 2f)), 1.15f, len - front - .2f, false, 16);
                    b.Box(Dark, new Vector3(0, 3.22f, Z((front + len) / 2f)), new Vector3(.5f, .08f, len - front - 1f)); // the walkway on top
                    b.Box(Dark, new Vector3(0, .95f, Z((front + len) / 2f)), new Vector3(W * .6f, .25f, len - front));
                    RearPanel(b, W, 1.15f, Z(len));
                    if (wheels) Wheels(b, .52f, hw - .3f, .5f, Z(10.2f), Z(11.4f));
                    return;
                }
                case "fifth_wheel":
                {
                    // The gooseneck reaches forward over the pickup's bed, the main body behind it; a band of windows.
                    float front = -2.5f;
                    b.Box(Trim, new Vector3(0, 2.75f, Z((front + .6f) / 2f)), new Vector3(W * .98f, 1.9f, .6f - front));
                    b.Box(Trim, new Vector3(0, 2.15f, Z((.6f + len) / 2f)), new Vector3(W, 3.1f, len - .6f));
                    b.Box(Glass, new Vector3(0, 2.6f, Z(len * .45f)), new Vector3(W + .03f, .5f, len * .4f));
                    b.Box(Dark, new Vector3(0, .62f, Z((.6f + len) / 2f)), new Vector3(W * .6f, .25f, len - .6f));
                    RearPanel(b, W, .95f, Z(len));
                    if (wheels) Wheels(b, .4f, hw - .28f, .3f, Z(7.7f), Z(8.7f));
                    return;
                }
                case "suv_boat":
                {
                    // A runabout on a bunk trailer: the tongue, the hull (bow forward), the axle near the stern.
                    b.Box(Dark, new Vector3(0, .5f, Z(1.4f)), new Vector3(.14f, .12f, 2.8f));
                    b.Box(Dark, new Vector3(0, .5f, Z(len * .55f)), new Vector3(W * .7f, .1f, len * .75f));
                    b.Loft(Trim, R(Z(len - .1f), W * .36f, .8f, 1.65f, W * .46f), R(Z(len * .4f), W * .32f, .75f, 1.72f, W * .46f), R(Z(1.2f), .12f, 1.2f, 1.82f, .25f));
                    RearPanel(b, W * .8f, .75f, Z(len));
                    if (wheels) Wheels(b, .36f, hw - .2f, .24f, Z(6.2f));
                    return;
                }
            }
        }

        static Set CreateRig(VehicleDefinition d, RigShape r)
        {
            float L = d.lengthM, hitchZ = L / 2f - r.HitchD;
            var near = new B(); BuildTow(near, d, r, hitchZ, true);
            var far = new B(); BuildTow(far, d, r, hitchZ, false); BuildTrailer(far, d, r, hitchZ, false);
            var trailer = new B(); BuildTrailer(trailer, d, r, 0f, true);
            float x = d.widthM * .42f, y = LampHeight(d), f = FrontLampHeight(d);
            float back = -(r.RearD - r.HitchD) - .03f, front = L / 2f + .04f;
            return new Set
            {
                Near = near.Done(d.id + "_tow"), Far = far.Done(d.id + "_far"), Trailer = trailer.Done(d.id + "_trailer"), HitchZ = hitchZ,
                SignalLeft = Lamp(d, (-x, f, front, .2f, .1f)), SignalRight = Lamp(d, (x, f, front, .2f, .1f)),
                HighBeam = Lamp(d, (-x * .82f, f, front, .42f, .18f), (x * .82f, f, front, .42f, .18f)),
                Brake = Lamp(d, (0f, -10f, 0f, .01f, .01f)), // no brake lamps on the tractor: they're on the trailer
                TrailerBrake = Lamp(d, (-x * .78f, y, back, .34f, .15f), (x * .78f, y, back, .34f, .15f)),
                TrailerSignalLeft = Lamp(d, (-x, y, back, .2f, .13f)), TrailerSignalRight = Lamp(d, (x, y, back, .2f, .13f))
            };
        }

        /// <summary>The player's rig (7.4): the towing vehicle built about its center of gravity (the hitch hitchBehindCg meters
        /// behind it) and the trailer about the hitch, plus its brake lamps.</summary>
        public static (Mesh tow, Mesh trailer, Mesh brake) PlayerRig(VehicleDefinition d, float hitchBehindCg)
        {
            var r = RigShapeOf(d.id); if (r == null) return (null, null, null);
            var tow = new B(); BuildTow(tow, d, r, -hitchBehindCg, true);
            var trailer = new B(); BuildTrailer(trailer, d, r, 0f, true);
            float x = d.widthM * .42f, y = LampHeight(d), back = -(r.RearD - r.HitchD) - .03f;
            return (tow.Done(d.id + "_playertow"), trailer.Done(d.id + "_playertrailer"), Lamp(d, (-x * .78f, y, back, .34f, .15f), (x * .78f, y, back, .34f, .15f)));
        }

        /// <summary>Materials in the traffic models' order (paint, glass, dark, trim, head, tail), for the player's rig.</summary>
        public static Material[] Materials(Color paint)
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            Material M(Color c, float smooth, float metal = 0f) { var m = new Material(lit) { enableInstancing = true }; m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal); return m; }
            // The glass is see-through, so the driver can look out of the cab (the traffic models' glass is solid dark slabs).
            var glass = M(new Color(.05f, .07f, .09f, .22f), .9f);
            glass.SetFloat("_Surface", 1f); glass.SetFloat("_Blend", 0f); glass.SetOverrideTag("RenderType", "Transparent");
            glass.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha); glass.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            glass.SetInt("_ZWrite", 0); glass.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); glass.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            return new[] { M(paint, .62f, .1f), glass, M(new Color(.035f, .035f, .04f), .2f), M(new Color(.72f, .73f, .74f), .55f, .2f), M(new Color(.85f, .86f, .8f), .8f), M(new Color(.3f, .015f, .02f), .7f) };
        }
    }
}
