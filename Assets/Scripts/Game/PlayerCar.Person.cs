using UnityEngine;

namespace SurviveI95.Game
{
    /// <summary>What the person in the seat (DriverBody, 7c) needs to know about the car: where the eyes, wheel and shifter are, and how the body has moved on its springs.</summary>
    public partial class PlayerCar
    {
        public DriverBody Driver { get; private set; }
        public Vector3 Eye => cockpitEye;
        public string VehicleId => Sim.Car.id;
        public PassengerBody Passenger { get; private set; }
        public BikeBody Rider { get; private set; }
        /// <summary>The bike under the living rider (BikeBody): the part that leans, the rider's place on it, how far they hang off, and whether a foot is down.</summary>
        public Transform BikeLean => bikeLean;
        public Transform BikeRider => bikeRider;
        public Transform BikeFront => bikeFront;
        public Quaternion BikeFrontRest => Quaternion.Inverse(bikeLean.rotation) * bikeFront.parent.rotation * bikeFrontRest;
        public float RiderHang => riderHang;
        public bool FootDown => footDown;
        public float Night => dayNight != null ? dayNight.Night : 0f;
        public Light CabinLight => cabinLight;
        public float LookYaw => lookYaw;
        public float LookPitch => lookPitch;

        /// <summary>The steering wheel's part, the way its face points (its own space), and its rotation when straight.</summary>
        public Transform SteeringPart(out Vector3 axis, out Quaternion rest)
        {
            if (rigSteering != null) { axis = Vector3.up; rest = rigSteeringBase; return rigSteering; }
            axis = steeringLocalAxis; rest = steeringRest; return steeringPivot;
        }

        /// <summary>The body's place on its springs, in car space.</summary>
        public void BodyPose(out Vector3 at, out Quaternion turn)
        {
            if (model != null && modelBaseSet) { turn = model.localRotation; at = model.localPosition - turn * modelBase; } else { turn = Quaternion.identity; at = Vector3.zero; }
        }
        /// <summary>From car space at rest to the world as the body now sits.</summary>
        public Matrix4x4 BodySpace { get { BodyPose(out var at, out var turn); return transform.localToWorldMatrix * Matrix4x4.TRS(at, turn, Vector3.one); } }

        /// <summary>The top of the shift lever in car space. Cars whose lever isn't a part of its own have it where the console is.</summary>
        public Vector3 ShifterKnob
        {
            get
            {
                if (Lever != null) { Lever.Fit(); if (Lever.Has) return Lever.Knob; }
                if (!IsRig && steeringPivot == sceneSteeringNow && shifter != null) { var b = new Bounds(); bool any = false; foreach (var r in shifter.GetComponentsInChildren<Renderer>()) { if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); } if (any) { var c = BodySpace.inverse.MultiplyPoint3x4(new Vector3(b.center.x, b.max.y, b.center.z)); return c; } }
                return cockpitEye + new Vector3(.37f, -.50f, .36f);
            }
        }
        /// <summary>The driver's seat is this much nearer the wheel than the car's own eye point, for someone with shorter arms (DriverBody): the view comes along.</summary>
        [System.NonSerialized] public float SeatForward; /* and leaning over to something past arm's reach */ [System.NonSerialized] public Vector3 ReachLean;
        /// <summary>The lever is on its way to another gear, or about to be.</summary>
        public bool LeverMoving { get; private set; }
        Transform sceneSteeringNow => sceneSaved ? sceneSteering : steeringPivot;
    }
}
