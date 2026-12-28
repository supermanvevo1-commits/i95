using UnityEngine;

namespace SurviveI95.Sim
{
    /// <summary>
    /// The player's seatbelt (7.6). Without it, a hard enough stop toward the nose puts the driver through the windshield, and the
    /// car rolls on with nobody in it until it's recovered. Belted, they stay in the seat.
    /// </summary>
    public partial class DriveSim
    {
        /// <summary>Buckled up. On by default, so the benches crash as they always have; a drive in the game starts without it.</summary>
        public bool Belted = true;
        /// <summary>The driver is out of the car, and how fast they left it along the road and across it (m/s).</summary>
        public bool Ejected; public float EjectSpeedS, EjectSpeedLat; public int Ejections;
        /// <summary>The change of speed that does it (m/s): about 20 mph, between what throws the first and the last of the others (TrafficEjection).</summary>
        public const float EjectAt = 9f;

        /// <summary>stop: how much speed the crash takes off along the car's nose; along and across: how it was moving on the road before.</summary>
        void MaybeEject(float stop, float along, float across)
        {
            if (Belted || Ejected || IsBike || stop < EjectAt) return;
            Ejected = true; Ejections++; EjectSpeedS = along * .85f; EjectSpeedLat = across * .85f;
        }
    }
}
