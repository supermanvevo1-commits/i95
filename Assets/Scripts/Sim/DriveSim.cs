using System;
using System.Collections.Generic;
using SurviveI95.World;
using UnityEngine;

namespace SurviveI95.Sim
{
    /// <summary>Throttle and brake are 0..1 so controllers get analog control; keyboards send 0 or 1.</summary>
    public struct DriveInput { public float Throttle, Brake, Steer; public bool Handbrake; }

    [Serializable]
    public class CarHandling
    {
        public string id;
        public float topMph, accel, brake, gripG, wheelbase, steerIn, steerOut, mass, frontWeight;
        /// <summary>Height of the center of gravity, m (0 = a sedan's 0.55).</summary>
        public float cgHeight;
        /// <summary>Stability control, 0 (none, as on an old muscle car) to 1 (a modern car). Catches the tail when it steps out.</summary>
        public float stability;
        /// <summary>What you'd read about the car: its class, and the real figures its numbers were tuned to.</summary>
        public string name, basis;
        /// <summary>The body on its springs: degrees of lean per g of cornering, nose dive per g of braking, squat per g of
        /// throttle, and how many times a second the springs bounce (0 = the family sedan's 5.5, 3.2, 2 and 1.3).</summary>
        public float rollPerG, divePerG, squatPerG, rideHz;
        /// <summary>The engine you hear: "i4" or "v8", its redline, and the gearbox as mph per 1,000 RPM in each gear.</summary>
        public string engine;
        public float redline;
        public float[] gears;
        /// <summary>The speed the engine could reach without a governor (0 = topMph), and how late its pull fades on the way
        /// there (0 = 2.4; lower fades sooner). A governed truck still pulls hard right up to its limit.</summary>
        public float freeMph, pull;
        /// <summary>Fuel: tank size in US gallons and the EPA city and highway ratings.</summary>
        public float tankGal, mpgCity, mpgHwy;
        /// <summary>The octane it asks for (0 = 87), and 1 if it is flex-fuel: takes E85.</summary>
        public float octane, flex;
        /// <summary>The real figures the sheet is tuned to (7.1): 0-60 mph in seconds and 60-0 mph in feet; and (7.3) the 50-70 mph
        /// pass in seconds, floored from a steady 50 with the gearbox kicking down, as road testers time it (0 = not tuned to one).</summary>
        public float test060, test600, test5070;
        /// <summary>
        /// What sets a car apart from others of its class (7.3); each left out (empty or 0) is the family sedan's.
        /// drive: the wheels the engine turns, "fwd", "rwd" or "awd" (empty: none modelled, the engine just pushes).
        /// tire: "allseason" (soft, gives way gradually), "summer" (stiffer and sharper, lets go more suddenly), "allterrain"
        /// (tall and knobby, vague) or "truck". steerRatio: steering-wheel degrees per road-wheel degree (15.5).
        /// rideDamping: how firmly the dampers stop the bounce, a share of critical (0.3). rearGrip: the rear tires' grip
        /// against the front's, the balance the makers tune (1.08: safe understeer). throttleLag: seconds from the pedal
        /// to full pull (a gearbox kicking down, a turbo spooling). engineLoud: how loud the engine is, inside and out (1).
        /// </summary>
        public string drive, tire;
        public float steerRatio, rideDamping, rearGrip, throttleLag, engineLoud;
        /// <summary>
        /// The engine as power (7.3): power at the wheels per kg of car (W/kg; 0 = the older straight-line pull that fades
        /// to the top speed), with accel as the most grip and torque give at low speed; and the drag area (Cd times frontal
        /// area, m²) for the air. throttleLag is then the moment an automatic takes to kick down when floored at speed.
        /// </summary>
        public float power, dragArea;
        /// <summary>
        /// Heavy vehicles (7.4): the tires' rolling resistance (share of weight, 0 = a car's 0.012; truck tires about 0.0065),
        /// how long air brakes take to build to full pressure (s; about 0.45 by the federal rule), and the sideways
        /// acceleration that tips the vehicle over (g; a loaded van trailer about 0.35-0.4, a tanker less).
        /// </summary>
        public float rolling, brakeLag, rolloverG;
        /// <summary>
        /// A trailer (7.4), part of the vehicle's mass: its mass (kg), hitch to the middle of its axles (m), the share of its
        /// weight on the hitch, where the hitch is against the towing vehicle's rear axle (m, + ahead as a semi's fifth wheel,
        /// - behind as a ball hitch), its body's length and width (m) and its tires. frontWeight is then the towing vehicle's own.
        /// </summary>
        public float trailerMass, trailerAxle, hitchShare, hitchAhead, trailerLength, trailerWidth;
        public string trailerTire;
        /// <summary>The trailer body's length ahead of the hitch (a semi's 0.9 m, a fifth wheel's over the bed 2.5 m), and the
        /// towing vehicle's own body: its length and width and its front bumper to the front axle (m; 0 = a sedan's box).</summary>
        public float trailerFront, bodyLength, bodyWidth, bodyFront;
        /// <summary>Motorcycles (7.5): the lean (degrees) where the pegs, floorboards or pipes touch the road (0 = not a bike;
        /// a sport bike about 52, a cruiser about 31), and how quickly a rider can roll it over in a hurry (degrees a second).</summary>
        public float maxLean, leanRate;
        /// <summary>1 when the engine has a turbo: you hear it and feel it arrive on a Cannonball run (M10). It changes nothing about the pull, which is already in the figures.</summary>
        public float turbo;

        /// <summary>A sheet of its own to change: a truck with another load on (10.5d).</summary>
        public CarHandling Copy() => (CarHandling)MemberwiseClone();

        /// <summary>Every vehicle's sheet, for the stats bench.</summary>
        public static List<CarHandling> All()
        {
            var asset = Resources.Load<TextAsset>("Data/car_handling");
            return asset == null ? new List<CarHandling>() : JsonUtility.FromJson<Table>(asset.text).cars;
        }

        [Serializable] class Table { public List<CarHandling> cars = new List<CarHandling>(); }

        public static CarHandling Load(string id)
        {
            var asset = Resources.Load<TextAsset>("Data/car_handling");
            if (asset == null) throw new InvalidOperationException("Missing Data/car_handling");
            var car = JsonUtility.FromJson<Table>(asset.text).cars.Find(c => c.id == id);
            if (car == null) throw new InvalidOperationException("Unknown handling profile: " + id);
            return car;
        }
    }

    /// <summary>
    /// Fixed-step two-axle tire model in road coordinates. Nothing limits the driver: too much steering
    /// overloads the tires, and the car pushes wide, slides or spins. No scene objects, so it can run on a server.
    /// </summary>
    public partial class DriveSim
    {
        public const float MetersPerSecondToMph = 2.23694f;
        const float G = 9.81f, RightShoulder = 3.05f, LeftShoulder = 1.3f, WorldEdge = 640f;
        const float MaxWheelAngle = 0.6f, SteerSpeedRef = 13f;
        /// <summary>A highway tractor's front wheels turn further than a car's, about 48 degrees, which is how it gets around a
        /// yard (10.5d). Only at a crawl: from 15 mph it's the same steering as before.</summary>
        float WheelLock => Rig != null && TrailerModel && Car.mass > 15000f ? Mathf.Lerp(.84f, MaxWheelAngle, (Mathf.Abs(Speed) - 3f) / 3.7f) : MaxWheelAngle;
        const int Substeps = 4;

        public CarHandling Car { get; private set; }
        /// <summary>Distance along road, offset right of center, heading relative to road (radians, + = right).</summary>
        public float S, Lateral, Theta;
        /// <summary>Speed is forward velocity in the car's frame; SideSpeed is its sideways velocity.</summary>
        public float Speed, SideSpeed, YawRate, Steer, LateralAccel, LongAccel;
        /// <summary>Share of the car's weight moved onto the front tires by braking (+) or off them by throttle (-).</summary>
        public float LoadShift;
        /// <summary>Off only for comparisons in the steering bench.</summary>
        public static bool WeightTransfer = true;
        public bool OffRoad, HitWall, Sliding, OnRumble;
        /// <summary>Automatic transmission selector: P, R, N or D.</summary>
        /// <summary>Most recent solid hit: closing speed in m/s and what was struck.</summary>
        public float LastImpact; public string LastHitKind = "";
        /// <summary>0 is undamaged, 1 is disabled. FrontCrush is how far the nose has been pushed in, in meters.</summary>
        public float Damage, FrontCrush;
        public int ImpactCount, RepairCount;
        public bool Disabled => Damage >= 1f;
        float pullDirection = 1f;
        bool wallContact, sideContact;
        /// <summary>The exit road the car is on, or null when on the main highway.</summary>
        public RoutePath Current; public RouteJunction CurrentJunction;
        public int RoadSwitches;
        public char Gear = 'P';
        public float Beta => Mathf.Atan2(SideSpeed, Mathf.Max(1f, Mathf.Abs(Speed)));

        public DriveSim(CarHandling car) { Car = car; Character(); }
        /// <summary>Swaps the car under the driver (the F5 test key): position and speed carry on.</summary>
        public void ChangeCar(CarHandling car) { Car = car; Character(); }

        // ---------------------------------------------------------------- what sets one car apart from another of its class (7.3)
        /// <summary>Off = the engine just pushes, whichever wheels it turns (for before-and-after comparisons).</summary>
        public static bool DriveModel = true;
        /// <summary>The family sedan's steering ratio, the one the steering law was tuned on.</summary>
        public const float BaseRatio = 15.5f;
        float tireB = 13f, tireC = 1.45f, peakSlip, steerGain = 1f, rearGrip = 1.08f, rideDamping = .3f, throttleNow;
        int driven; // 0 = not modelled, 1 = front wheels, 2 = rear, 3 = all
        float escNow, escLast; // how hard stability control worked this step and the last (0-1)
        float driveLatF = 1f, driveLatR = 1f;
        /// <summary>How hard the driven tires are spinning (0-1): a launch or a floored corner with traction control off or in its sport setting.</summary>
        public float WheelSpin;
        /// <summary>Traction control holding the engine back this step (0-1): the light on the dash that flickers.</summary>
        public float TractionCut;
        /// <summary>The front wheels' angle on the road (radians, + right), and each axle's slip angle, for the benches.</summary>
        public float WheelAngle, FrontSlip, RearSlip;
        /// <summary>The throttle as the engine has it after its lag (0-1), and the sideways grip the drive leaves each axle (1 = all of it).</summary>
        public float EngineThrottle => throttleNow;
        public float DriveGripFront => driveLatF;
        public float DriveGripRear => driveLatR;

        void Character()
        {
            switch (Car.tire)
            {
                // The curve's stiffness (how quickly the force builds with slip) and shape (how much it falls past its peak).
                // Summer tires: firm tread blocks, a peak near 5-6 degrees of slip and a sharper fall; all-season: softer, more
                // sipes, a peak near 8 degrees and a wide plateau; off-road and truck tires: tall and squirmy.
                case "summer": tireB = 16f; tireC = 1.6f; break;
                case "allterrain": tireB = 11f; tireC = 1.4f; break;
                // Truck tires: stiff sidewalls but a heavy load each; they corner at about 0.15 of their load per degree of
                // slip (real tires: 0.1-0.2), peaking near 12 degrees.
                case "truck": tireB = 7f; tireC = 1.6f; break;
                default: tireB = 13f; tireC = 1.45f; break;
            }
            peakSlip = Mathf.Tan(Mathf.PI / (2f * tireC)) / tireB;
            steerGain = Car.steerRatio > 0f ? BaseRatio / Car.steerRatio : 1f;
            rearGrip = Car.rearGrip > 0f ? Car.rearGrip : 1.08f;
            rideDamping = Car.rideDamping > 0f ? Car.rideDamping : .3f;
            driven = Car.drive == "fwd" ? 1 : Car.drive == "rwd" ? 2 : Car.drive == "awd" ? 3 : 0;
            Rig = Trailer.From(Car);
        }

        // ---------------------------------------------------------------- heavy vehicles and trailers (7.4)
        /// <summary>The trailer, when the vehicle tows one (a semi's): it and the truck push on each other through the hitch.</summary>
        public Trailer Rig { get; private set; }
        /// <summary>Off = no trailer physics (the whole rig as one rigid body), for comparisons.</summary>
        public static bool TrailerModel = true;
        float brakeNow, rollTimer;
        /// <summary>The air brakes' pressure as a share of what the pedal asks (0-1).</summary>
        public float BrakeApplied => brakeNow;
        /// <summary>How close the vehicle is to tipping over (1 = the wheels lift), and set once it has rolled.</summary>
        public float RollRisk; public bool RolledOver; public int Rollovers;
        /// <summary>Set when a rig's trailer swings past about 60 degrees against the tractor (a jackknife).</summary>
        public bool Jackknifed;

        /// <summary>
        /// A tall, heavy vehicle tips over long before its tires let go: past its rollover threshold (the sideways
        /// acceleration where the inside wheels lift: a loaded van trailer about 0.35-0.4 g, a tanker less, the sloshing
        /// load) the wheels come up, and held there for a moment the load goes over. The trailer feels a swerve harder than
        /// the tractor does, so it's usually the trailer that goes. RollRisk is how close it is (1 = wheels lifting).
        /// </summary>
        void StepRollover(float dt)
        {
            if (Rig != null && TrailerModel && Mathf.Abs(Rig.Angle) > 1.05f && Mathf.Abs(Speed) > 4f && !Jackknifed) { Jackknifed = true; TakeDamage(.35f, Mathf.Abs(Speed), 0f); LastHitKind = "jackknife"; }
            if (Car.rolloverG <= 0f || flying) { RollRisk = 0f; return; }
            float ay = Mathf.Abs(LateralAccel);
            if (Rig != null && TrailerModel) ay = Mathf.Max(ay, Mathf.Abs(Rig.LateralAccel));
            ay = TippingPull(ay);
            RollRisk = ay / (Car.rolloverG * G);
            if (RolledOver) return;
            rollTimer = RollRisk > 1f ? rollTimer + dt : Mathf.Max(0f, rollTimer - dt * 2f);
            if (rollTimer > .35f) { RolledOver = true; Rollovers++; TakeDamage(1f, Mathf.Abs(Speed), 0f); LastHitKind = "rollover"; }
        }

        /// <summary>The towing vehicle's own mass (kg): all of it for a car, the tractor alone for a rig.</summary>
        public float TowMass => Rig != null && TrailerModel ? Car.mass - Rig.Mass : Car.mass;

        /// <summary>The weight on each of the towing vehicle's axles as a share of the whole vehicle's mass (a rig's trailer
        /// carries the rest on its own axles), with the weight moved forward by braking or back by throttle.</summary>
        void AxleShares(out float front, out float rear)
        {
            if (Rig == null || !TrailerModel) { front = Car.frontWeight + LoadShift; rear = 1f - front; return; }
            float m1 = TowMass, k = Rig.Mass * Rig.HitchShare, L = Car.wheelbase;
            float onFront = m1 * Car.frontWeight + k * Mathf.Clamp(Car.hitchAhead / L, -.5f, 1f), onRear = m1 * (1f - Car.frontWeight) + k * (1f - Mathf.Clamp(Car.hitchAhead / L, -.5f, 1f));
            float tow = onFront + onRear, share = tow / Car.mass;
            float f = Mathf.Clamp(onFront / tow + LoadShift, .1f, .9f);
            front = f * share; rear = (1f - f) * share;
        }

        /// <summary>
        /// The engine's push, as far as the driven tires can pass it to the road (7.3). Each driven axle can push about its
        /// load times its grip (a little more along the way it rolls than sideways), less what the cornering already takes
        /// from it: the friction circle. Traction control, part of stability control, cuts the engine to keep the driven tires
        /// inside it; without it (or in a sport setting) they spin, and a spinning tire holds little sideways. So a front-drive
        /// car floored in a corner pushes wide, and a rear-drive one swings its tail.
        /// </summary>
        float Traction(float want, float grip)
        {
            driveLatF = driveLatR = 1f; WheelSpin = TractionCut = 0f;
            if (driven == 0 || want <= 0f || flying || !DriveModel) return want;
            AxleShares(out float front, out float rearShare);
            front = Mathf.Clamp(front, .05f, .8f);
            float capF = grip * BrakeGrip * front, capR = grip * BrakeGrip * rearShare * rearGrip;
            const float SplitF = .4f; // all-wheel drive sends a little more to the rear
            float traction = driven == 1 ? capF : driven == 2 ? capR : Mathf.Min(capF / SplitF, capR / (1f - SplitF));
            // How much of the driven tires' grip the turn is taking, from their own slip angles (in a swerve the wheel leads
            // the car, and the front tires feel it the moment the wheel turns; real traction control reacts to a tire starting
            // to spin within a few hundredths of a second, so the steering always comes first), or the car's cornering if more.
            float UseOf(float slip) => Mathf.Abs(slip) >= peakSlip ? 1f : Mathf.Sin(tireC * Mathf.Atan(tireB * Mathf.Abs(slip)));
            float axle = driven == 1 ? UseOf(FrontSlip) : driven == 2 ? UseOf(RearSlip) : Mathf.Max(UseOf(FrontSlip), UseOf(RearSlip));
            // Crawling, the tires simply roll where they point (the slip angles mean nothing yet): pulling away with the wheel
            // turned is fine.
            axle *= Mathf.Clamp01((Mathf.Abs(Speed) - 3f) / 5f);
            float lat = Mathf.Clamp01(Mathf.Max(Mathf.Abs(LateralAccel) / Mathf.Max(1f, grip), axle));
            // What traction control leaves: the driven tires keep more sideways grip than the turn is using, with room to spare
            // for a swerve (catching a swerve takes more from the rear tires than holding a steady turn does).
            // A sport setting (stability under 1) lets part of the excess through.
            float keep = Mathf.Min(1f, lat * 1.08f + .1f), tc = traction * Mathf.Sqrt(1f - keep * keep);
            // When stability control was catching a slide a moment ago, it also takes the engine's power away.
            tc *= 1f - escLast;
            float sent = Mathf.Lerp(want, Mathf.Min(want, tc), Mathf.Clamp01(Car.stability)), got = sent;
            TractionCut = Mathf.Clamp01((want - sent) / Mathf.Max(.5f, want) * 2f);
            if (sent > traction)
            {
                WheelSpin = Mathf.Clamp01((sent - traction) / traction * 2f);
                got = traction * (1f - .15f * WheelSpin); // a spinning tire pushes less than one at its peak
            }
            // Sideways grip left on each driven axle by how much of it the push along the road is using.
            float Side(float push, float cap)
            {
                float use = Mathf.Clamp01(push / Mathf.Max(.1f, cap));
                return Mathf.Lerp(Mathf.Max(.15f, Mathf.Sqrt(1f - use * use)), .15f, WheelSpin);
            }
            if (driven == 1) driveLatF = Side(got, capF);
            else if (driven == 2) driveLatR = Side(got, capR);
            else { driveLatF = Side(got * SplitF, capF); driveLatR = Side(got * (1f - SplitF), capR); }
            return got;
        }
        /// <summary>Tires grip harder along the way they roll than sideways: braking reaches about 15% past the cornering limit.</summary>
        public const float BrakeGrip = 1.15f;
        public float TopSpeed => Car.topMph / MetersPerSecondToMph * (1f - 0.45f * Damage);

        public void Reset(RoutePath path, float s)
        {
            S = s; Lateral = path.HalfWidth(s) - RoutePath.LaneWidth / 2f;
            Current = null; CurrentJunction = null;
            Theta = Speed = SideSpeed = YawRate = Steer = LateralAccel = LongAccel = LoadShift = 0;
            brakeNow = rollTimer = RollRisk = 0f; RolledOver = Jackknifed = false; Rig?.Reset();
            HeldStill = false; throttleNow = kickWait = WheelSpin = TractionCut = WheelAngle = FrontSlip = RearSlip = escNow = escLast = 0f; driveLatF = driveLatR = 1f;
            Air = AirSpeed = AirPitch = groundH = groundRise = groundPitch = 0f; flying = false;
            Gear = 'P';
            ResetRoad(); ResetBike(); ResetLoad();
            ResetTires(); Damage = FrontCrush = 0f; crashDecel = crashTurn = stunned = 0f; pinS = float.PositiveInfinity; wallContact = sideContact = false;
            Ejected = false; RepairCount++;
        }

        /// <summary>The brake that brought you to a stop is still down.</summary>
        public bool HeldStill { get; private set; }

        void TakeDamage(float amount, float impact, float pull)
        {
            Damage = Mathf.Clamp01(Damage + amount);
            LastImpact = impact; ImpactCount++;
            if (Mathf.Abs(pull) > 0.05f) pullDirection = Mathf.Sign(pull);
        }

        /// <summary>Applies contact with another vehicle. Separation and velocity change are along the road and across it.</summary>
        public void ApplyVehicleHit(float sepS, float sepLat, float dvS, float dvLat, float damage, float crush, float yawKick, float impact, float pull)
        {
            S += sepS; Lateral += sepLat;
            float c = Mathf.Cos(Theta), s = Mathf.Sin(Theta);
            float along = Speed * c - SideSpeed * s + dvS, across = Speed * s + SideSpeed * c + dvLat;
            MaybeEject(-(dvS * c + dvLat * s), along - dvS, across - dvLat);
            Speed = along * c + across * s;
            SideSpeed = -along * s + across * c;
            YawRate += yawKick;
            LastHitKind = "vehicle";
            if (IsBike && !Down)
            {
                // A bike can't shrug off a shove: a sideways push of more than a walking pace, or a hard knock along the road,
                // takes it out from under the rider; a lighter one rocks it, and the rider has to catch the lean.
                float side = Mathf.Abs(dvLat), knock = Mathf.Abs(dvS);
                if (impact > 3f && (side > 1.2f || knock > 2.5f || Mathf.Abs(yawKick) > .5f)) { Fall("vehicle", dvLat != 0f ? -dvLat : pull); }
                else LeanRate -= dvLat * .8f;
                YawRate -= yawKick * .5f; // the shove turned it less than the push alone (the rider holds the bars)
            }
            if (damage <= 0f) return;
            TakeDamage(damage, impact, pull);
            FrontCrush = Mathf.Min(0.55f, FrontCrush + crush);
            // Only a real smash takes the controls away for a moment (a 25 mph change); a knock doesn't.
            if (impact > 11f) stunned = 0.4f;
        }

        /// <summary>Counts the times the car rode over something low (a fallen motorcycle): the body jolts front, then rear.</summary>
        public int RunOverBumps;

        // ---------------------------------------------------------------- off the ground (6.6)

        /// <summary>Height of the car above the road (m), its vertical speed (m/s, + up), and the nose angle (degrees, - up).</summary>
        public float Air, AirSpeed, AirPitch;
        /// <summary>Seconds in the air on the last flight, the highest it got, and how hard it came down (m/s).</summary>
        public float LastAirTime, LastAirHeight, LastLanding;
        public int Landings;
        float groundH, groundRise, groundPitch, airTime, airPeak;
        bool flying;
        public bool Flying => flying;

        /// <summary>What's under the car this step: the surface height, how fast it rises under the car (a ramp moving under
        /// it), and its slope in degrees. The road is 0, 0, 0; traffic sets a ramp or a roof.</summary>
        public void SetGround(float height, float rise, float slopeDeg) { groundH = height; groundRise = rise; groundPitch = slopeDeg; }

        /// <summary>
        /// Up a ramp the car rises with the surface; when the surface stops rising faster than the car, the car leaves it and
        /// flies, the tires doing nothing until it lands. The nose follows the flight, slowly. A landing harder than about
        /// 3.5 m/s (a drop of two feet) does damage, more if it comes down nose first; past 7 m/s it knocks the wind out of
        /// the driver for a moment.
        /// </summary>
        void StepVertical(float dt)
        {
            if (!flying && Air <= groundH + .02f && AirSpeed <= groundRise + .4f)
            {
                Air = groundH; AirSpeed = groundRise;
                AirPitch = Mathf.MoveTowards(AirPitch, -groundPitch, 90f * dt);
                return;
            }
            if (!flying) { flying = true; airTime = 0f; airPeak = Air; }
            airTime += dt;
            AirSpeed -= G * dt;
            Air += AirSpeed * dt;
            airPeak = Mathf.Max(airPeak, Air);
            AirPitch = Mathf.MoveTowards(AirPitch, -Mathf.Atan2(AirSpeed, Mathf.Max(5f, Mathf.Abs(Speed))) * Mathf.Rad2Deg * .6f, 22f * dt);
            if (Air > groundH) return;
            // Down.
            float impact = groundRise - AirSpeed, noseDown = Mathf.Max(0f, AirPitch + groundPitch);
            Air = groundH; AirSpeed = groundRise; flying = false;
            Landings++; LastLanding = impact; LastAirTime = airTime; LastAirHeight = airPeak;
            if (impact > 3.5f)
            {
                float hurt = .5f * Mathf.Pow((impact - 3f) / 9f, 2f) * (1f + noseDown / 20f);
                TakeDamage(hurt, impact, 0f);
                if (noseDown > 12f) FrontCrush = Mathf.Min(.55f, FrontCrush + noseDown * .006f);
                Speed *= Mathf.Lerp(1f, .8f, Mathf.InverseLerp(3.5f, 12f, impact));
                if (impact > 7f) stunned = Mathf.Max(stunned, .5f);
            }
            RunOverBumps++; // the body slams onto its springs
        }

        public void Step(RoutePath path, DriveInput input, float dt)
        {
            lastDt = dt;
            var mainRoad = path;
            if (Current != null) path = Current;
            if (IsBike && Down)
            {
                // On its side the bike only slides (7.5); the walls and what's lying in the road still stop it.
                StepFallen(path, dt); ApplyLimits(path); CheckJunctions(mainRoad); Ceiling(Current ?? mainRoad);
                return;
            }
            if (stunned > 0f) { stunned -= dt; input.Throttle = 0f; input.Brake = 0f; }
            if (RolledOver) { input.Throttle = 0f; input.Brake = 0f; input.Steer = 0f; } // on its side: the wheels touch nothing
            // In the air the wheels touch nothing: no throttle, no brakes, no steering grip (6.6).
            if (flying) { input.Throttle = 0f; input.Brake = 0f; input.Handbrake = false; }
            if (Disabled) input.Throttle = 0f;
            if (Ejected) { input.Throttle = input.Brake = input.Steer = 0f; input.Handbrake = false; } // nobody at the wheel (7.6)
            StepTires(ref input, dt); // spiked tires (8.7)
            // Bent suspension pulls the car to one side.
            if (Mathf.Abs(Speed) > 2f) input.Steer = Mathf.Clamp(input.Steer + pullDirection * Damage * 0.07f, -1f, 1f);
            float half = path.HalfWidth(S);
            OffRoad = Lateral > half + RightShoulder || Lateral < -half - LeftShoulder;
            float edge = Mathf.Abs(Lateral) - half + 0.9f;
            OnRumble = !OffRoad && !InLot && edge > 0.4f && edge < 2.1f && (Lateral < 0f || path.IsRamp || path.RightRumble(S));
            float mu = flying ? .01f : Car.gripG * (OffRoad ? 0.5f : 1f) * (1f - 0.2f * Damage) * FlatGrip;
            float before = Speed, sBefore = S, latBefore = Lateral; var poseBefore = PoseNow();
            int impactsBefore = ImpactCount;

            // A leaned bike's tires are busy cornering (7.5). A gentle squeeze gets what the turn leaves (the friction circle);
            // a hard grab takes more than that, as hands do (no cornering ABS), and the turn loses what the brake takes.
            float along = IsBike ? Mathf.Lerp(Mathf.Sqrt(Mathf.Max(.04f, 1f - Mathf.Pow(Mathf.Min(1f, Mathf.Abs(LateralAccel) / Mathf.Max(.1f, mu * G)), 2f))), 1f, .45f * Mathf.Clamp01(input.Brake)) : 1f;
            UpdateSpeed(input, mu * G * along, dt);
            StepSurge(before, dt);
            if (Speed < -0.25f) Gear = 'R';
            else if (input.Throttle > 0.02f && Speed > -0.25f) Gear = 'D';

            float wanted = Mathf.Clamp(input.Steer, -1f, 1f);
            bool returning = Mathf.Abs(wanted) < Mathf.Abs(Steer) || wanted * Steer < 0;
            Steer = Mathf.MoveTowards(Steer, wanted, (returning ? Car.steerOut : Car.steerIn) * dt);

            float h = dt / Substeps;
            escNow = 0f;
            for (int i = 0; i < Substeps && !Down; i++) { if (IsBike) IntegrateBike(path, input, mu, h); else Integrate(path, input, mu, h); }
            escLast = escNow;

            LongAccel = (Speed - before) / dt;
            // Weight transfer: braking loads the front tires and unloads the rear, throttle the other way, by
            // acceleration x CG height / wheelbase, as the springs settle (about a tenth of a second).
            float cg = Car.cgHeight > 0f ? Car.cgHeight : 0.55f;
            float shiftTo = !WeightTransfer ? 0f : Mathf.Clamp(-LongAccel * cg / (G * Car.wheelbase), -0.12f, 0.14f);
            LoadShift = Mathf.Lerp(LoadShift, shiftTo, 1f - Mathf.Exp(-dt / 0.12f));
            Sliding = Mathf.Abs(Speed) > 6f && Mathf.Abs(Beta) > 0.07f;
            StepRollover(dt);
            StepRoad(path, sBefore, latBefore, dt);
            ApplyLimits(path);
            if (Current == null || !InLot) CheckJunctions(mainRoad);
            CheckLots();
            StepLotSolids(poseBefore);
            StepVertical(dt);
            Ceiling(Current ?? mainRoad);
            // A bike that hits a wall or something in the road harder than a nudge goes down (7.5).
            if (IsBike && !Down && ImpactCount != impactsBefore && LastImpact > 2.5f) Fall(LastHitKind, -Lateral);
        }

        // ---------------------------------------------------------------- the road under the tires (7.2)
        /// <summary>Off = the road is a flat sheet again (for before-and-after comparisons).</summary>
        public static bool RoadInput = true;
        /// <summary>The body's motion on its springs from the road alone, against the wheels: heave (m, up), pitch (degrees,
        /// nose up +) and roll (degrees, right side down +). The cornering and braking lean stays with the springs in PlayerCar;
        /// this adds the road on top. CabinHeave is the body's height over flat ground (the dip at a bridge end included), for
        /// the driver's eyes.</summary>
        public float RoadHeave, RoadPitch, RoadRoll, CabinHeave;
        /// <summary>The hardest the tires were jolted up or down in the last step (m/s², front wheels), for the thump you
        /// feel and hear at a joint; and the load on each axle against resting (1 = resting, 0.7 = 30% light).</summary>
        public float RoadJolt, FrontLoad = 1f, RearLoad = 1f;
        /// <summary>Joints and patch edges felt as a thump (a jolt past ThumpJolt; a sealed crack, about 10-20 m/s², is only a tick).</summary>
        public int Thumps;
        public static float ThumpJolt = 22f;
        const float Track = 1.6f, UnsprungRatio = .12f, WheelHopHz = 11f;
        readonly float[] zs = new float[4], vs = new float[4], zu = new float[4], vu = new float[4], zr = new float[4];
        float roadGripF = 1f, roadGripR = 1f, roadSide; bool roadStarted, jolted;

        void ResetRoad()
        {
            for (int i = 0; i < 4; i++) zs[i] = vs[i] = zu[i] = vu[i] = 0f;
            roadStarted = false; RoadHeave = RoadPitch = RoadRoll = RoadJolt = roadSide = 0f; roadGripF = roadGripR = FrontLoad = RearLoad = 1f;
        }

        /// <summary>
        /// Each corner of the car is a quarter car: the body on its spring and damper, the wheel on its tire. The tire follows
        /// the pavement under it (RoadSurface: the cracks and patches you see, the joints over the piers, the dips at the bridge
        /// ends, the long swells), the body follows the wheel through the suspension, softly. What it does to the drive is real
        /// but small: a tire that bounces light grips less (load x grip, with a little load sensitivity), so a patch edge in the
        /// middle of a hard turn can let the car step out, and a road that leans under you pushes the car a little sideways.
        /// Sampled every 5 cm of travel, so a crack is never skipped at speed.
        /// </summary>
        void StepRoad(RoutePath path, float s0, float lat0, float dt)
        {
            if (!RoadInput || flying || OffRoad)
            {
                // Off the pavement the off-road model does the work; settle back to flat.
                for (int i = 0; i < 4; i++) { zs[i] *= .9f; vs[i] *= .9f; zu[i] *= .9f; vu[i] *= .9f; }
                roadGripF = roadGripR = FrontLoad = RearLoad = 1f; roadSide = 0f; RoadJolt = 0f; for (int i = 0; i < 4; i++) zr[i] *= .9f; Summarize(); return;
            }
            float a = Car.wheelbase * (1f - Car.frontWeight), b = Car.wheelbase * Car.frontWeight;
            float ws = 2f * Mathf.PI * (Car.rideHz > 0f ? Car.rideHz : 1.3f), ks = ws * ws, cs = 2f * rideDamping * ws;
            float wt = 2f * Mathf.PI * WheelHopHz, kt = UnsprungRatio * wt * wt;
            float ds = S - s0; if (Mathf.Abs(ds) > 20f) { s0 = S; lat0 = Lateral; ds = 0f; } // a jump or a reset
            int n = Mathf.Clamp(Mathf.CeilToInt(Mathf.Abs(ds) / .05f), 2, 40);
            float h = dt / n, cos = Mathf.Cos(Theta), sin = Mathf.Sin(Theta), jolt = 0f;
            bool lanes = Current == null; float loadF = 0f, loadR = 0f;
            for (int k = 1; k <= n; k++)
            {
                float f = k / (float)n, s = Mathf.Lerp(s0, S, f), lat = Mathf.Lerp(lat0, Lateral, f);
                for (int c = 0; c < 4; c++)
                {
                    float x = c < 2 ? a : -b, y = (c & 1) == 0 ? -Track / 2f : Track / 2f;
                    zr[c] = RoadSurface.Height(path, s + x * cos - y * sin, lat + x * sin + y * cos, lanes);
                }
                if (!roadStarted) { for (int c = 0; c < 4; c++) zs[c] = zu[c] = zr[c]; roadStarted = true; }
                for (int c = 0; c < 4; c++)
                {
                    float fs = ks * (zu[c] - zs[c]) + cs * (vu[c] - vs[c]);
                    float ft = kt * (zr[c] - zu[c]);
                    float au = (Mathf.Max(ft, -(1f + UnsprungRatio) * G) - fs) / UnsprungRatio; // a tire can only push, never pull
                    vs[c] += fs * h; vu[c] += au * h;
                    zs[c] += vs[c] * h; zu[c] += vu[c] * h;
                    float load = 1f + ft / ((1f + UnsprungRatio) * G);
                    if (c < 2) { loadF += load; jolt = Mathf.Max(jolt, Mathf.Abs(au)); } else loadR += load;
                }
            }
            FrontLoad = Mathf.Max(0f, loadF / (2f * n)); RearLoad = Mathf.Max(0f, loadR / (2f * n));
            // Grip follows load, a little less than in proportion (tire load sensitivity): 30% light loses about 27%.
            roadGripF = Mathf.Clamp(Mathf.Pow(FrontLoad, .9f), .2f, 1.2f); roadGripR = Mathf.Clamp(Mathf.Pow(RearLoad, .9f), .2f, 1.2f);
            // The pavement's sideways lean under the car, left wheels against right (right lower = pushes right).
            float lean = ((zr[0] + zr[2]) - (zr[1] + zr[3])) / (2f * Track);
            roadSide = G * lean;
            RoadJolt = jolt;
            if (jolt > ThumpJolt && !jolted) Thumps++;
            jolted = jolt > ThumpJolt * .6f;
            Summarize();
        }

        void Summarize()
        {
            float a = Car.wheelbase * (1f - Car.frontWeight), b = Car.wheelbase * Car.frontWeight;
            // Against the wheels (what you see from outside), and over flat ground (what the driver's eyes ride).
            float f = (zs[0] + zs[1] - zr[0] - zr[1]) / 2f, r = (zs[2] + zs[3] - zr[2] - zr[3]) / 2f, l = (zs[0] + zs[2] - zr[0] - zr[2]) / 2f, rt = (zs[1] + zs[3] - zr[1] - zr[3]) / 2f;
            RoadHeave = (f * b + r * a) / (a + b);
            RoadPitch = Mathf.Atan2(f - r, a + b) * Mathf.Rad2Deg;
            RoadRoll = Mathf.Atan2(l - rt, Track) * Mathf.Rad2Deg;
            CabinHeave = ((zs[0] + zs[1]) * b + (zs[2] + zs[3]) * a) / (2f * (a + b));
        }

        /// <summary>An overpass over the road leaves at least 16 ft (the interstate standard, about 5 m) under its deck: a car
        /// flying higher than that under one hits it and drops.</summary>
        void Ceiling(RoutePath path)
        {
            if (!flying || Air + 1.4f < 4.9f || path.File.overpasses == null) return;
            foreach (var o in path.File.overpasses)
            {
                if (Mathf.Abs(o.s - S) > 9f) continue;
                Air = 4.9f - 1.4f; // the roof against the deck
                if (AirSpeed > 0f) { TakeDamage(.04f + AirSpeed * .02f, AirSpeed, 0f); AirSpeed = -AirSpeed * .2f; }
                Speed *= .97f;
                LastHitKind = "overpass";
                return;
            }
        }

        /// <summary>The share of full power the engine makes in the gear it's cruising in, before the gearbox kicks down (in top gear at
        /// 50 mph it turns about 1,200-1,800 RPM, where it makes about a quarter of its power).</summary>
        const float CruiseGearShare = .25f;
        /// <summary>How hard the engine holds the car back off the gas in gear (m/s²), and the tires' rolling resistance (share of weight).</summary>
        const float EngineBraking = .25f, RollingResistance = .012f;
        float kickWait;

        /// <summary>What slows the car on a level road, in m/s²: with a drag area (7.3), the tires rolling and the air (half the air's
        /// density times the drag area times the speed squared, over the mass); without one, the old all-in-one figure.</summary>
        public float Resistance(float speed)
        {
            if (Car.dragArea <= 0f) return 0.35f + 0.00042f * speed * speed;
            return (Car.rolling > 0f ? Car.rolling : RollingResistance) * G + .6f * Car.dragArea * speed * speed / Car.mass;
        }

        /// <summary>How much of its power the engine has: the gas in it, the heat, the wear (CarCare). 1 in every bench.</summary>
        [System.NonSerialized] public float Engine = 1f;
        void UpdateSpeed(DriveInput input, float grip, float dt)
        {
            float top = OffRoad ? Mathf.Min(TopSpeed, 22f) : TopSpeed;
            float free = (Car.freeMph > 0f ? Car.freeMph : Car.topMph) / MetersPerSecondToMph * (1f - 0.45f * Damage);
            float ratio = Mathf.Clamp01(Mathf.Abs(Speed) / free), pull = Car.pull > 0f ? Car.pull : 2.4f;
            bool powered = Car.power > 0f;
            float drag = Resistance(Speed) + FlatDrag + (OffRoad ? 3f + Mathf.Abs(Speed) * 0.1f : 0f);
            bool throttle = input.Throttle > 0.02f, brake = input.Brake > 0.02f;
            // The engine answers the pedal at once from a crawl, and letting off is at once. Floored at speed, an automatic
            // first pulls in the gear it's cruising in (about a quarter of its power) and kicks down a gear or two after a moment
            // (throttleLag): the pause before the shove, longer in a family car than in a sport sedan.
            float wantThrottle = Mathf.Clamp01(input.Throttle);
            if (wantThrottle <= throttleNow || Car.throttleLag <= 0f) { throttleNow = wantThrottle; kickWait = 0f; }
            else
            {
                float ceiling = wantThrottle;
                // In town the gearbox is already in a low gear: the pause grows from nothing at 16 mph to all of it at 40.
                float pause = Car.throttleLag * Mathf.Clamp01((Mathf.Abs(Speed) - 7f) / 11f);
                if (pause > 0f) { kickWait += dt; if (kickWait < pause) ceiling = Mathf.Min(wantThrottle, Mathf.Max(throttleNow, CruiseGearShare)); }
                throttleNow = Mathf.MoveTowards(throttleNow, ceiling, dt / .15f);
            }
            // Air brakes (7.4) take a moment to build pressure after the pedal goes down (the federal rule allows 0.45 s to
            // full) and a little to let it out; hydraulic brakes are as good as instant.
            float wantBrake = Mathf.Clamp01(input.Brake);
            brakeNow = Car.brakeLag > 0f ? Mathf.MoveTowards(brakeNow, wantBrake, dt / (wantBrake > brakeNow ? Car.brakeLag : .3f)) : wantBrake;
            WheelSpin = TractionCut = 0f; driveLatF = driveLatR = 1f;
            // The press that stopped you keeps you stopped, as it does in a real car: let go and press again to back up.
            if (!brake) HeldStill = false; else if (Speed > .25f) HeldStill = true;
            if (Mathf.Abs(Speed) < 0.08f && !throttle && !brake) { Speed = 0; return; }
            if (HeldStill && Mathf.Abs(Speed) <= .25f) { Speed = 0f; return; }

            // Off the gas in gear, the engine holds the car back a little too.
            float coast = drag + (powered && Gear == 'D' ? EngineBraking : 0f);
            float a = -Mathf.Sign(Speed) * coast;
            if (RolledOver) { float slide = Mathf.Sign(Speed) * 6f * dt; Speed = Mathf.Abs(slide) >= Mathf.Abs(Speed) ? 0f : Speed - slide; return; } // grinding along on its side, about 0.6 g
            // A rig crawling with no pedal down stops: in its low gears the diesel holds it, forward or back (10.5d).
            if (Articulated && !throttle && !brake && Mathf.Abs(Speed) < RigReverseTop) a -= Mathf.Sign(Speed) * .9f;
            if (brake && Speed > 0.25f) a = -Mathf.Min(Car.brake, grip * BrakeGrip) * brakeNow - coast;
            else if (HeldStill) a = Mathf.Min(Car.brake, grip * BrakeGrip) * brakeNow + coast; // knocked backward with the brake still down
            else if (brake && Articulated) a = Speed > -RigReverseTop * input.Brake ? -RigReversePull : 0f; // a truck backs up at a walk
            else if (brake) a = Speed > -11f ? -4.5f * input.Brake : 0f; // reverse, on a press that starts from a stop
            else if (throttle && Speed < -0.25f) a = Mathf.Min(Car.brake, grip * BrakeGrip) * input.Throttle;
            else if (throttle && Speed < top && powered)
            {
                // Grip and torque set the pull at low speed; above that the engine's power does (pull = power / speed), and the
                // air and the tires take their share all the way.
                float pullNow = Mathf.Min(Car.accel, Car.power / Mathf.Max(1f, Mathf.Abs(Speed)));
                a = Traction(pullNow * Engine * (1f - 0.4f * Damage) * throttleNow, grip) - drag - EngineBraking * (1f - throttleNow);
            }
            else if (throttle && Speed < top) a = Traction(Car.accel * Engine * (1f - 0.4f * Damage) * throttleNow * (1f - Mathf.Pow(ratio, pull)), grip) - drag * (1f - throttleNow) - FlatDrag * throttleNow;
            else if (Speed > top) a = -14f;
            if (input.Handbrake) a -= Mathf.Sign(Speed) * 5f;

            float next = Speed + a * dt;
            if ((!throttle && !brake || input.Handbrake) && Mathf.Sign(next) != Mathf.Sign(Speed)) next = 0;
            Speed = next;
        }

        /// <summary>
        /// The steering input that asks for a given cornering force at the current speed.
        /// Used to make a keyboard key (all or nothing) ask for a turn the tires can hold, instead of full lock.
        /// </summary>
        public float SteerFor(float lateralAccel)
        {
            float v = Mathf.Max(1f, Mathf.Abs(Speed));
            float delta = lateralAccel * Car.wheelbase / (v * v);
            float shaped = delta * (1f + (v * v) / (SteerSpeedRef * SteerSpeedRef)) / (WheelLock * steerGain);
            return Mathf.Clamp01(Mathf.Pow(Mathf.Clamp01(shaped), 1f / 1.35f));
        }

        /// <summary>How much of the full turn a key asks for the instant it's pressed, and the seconds of holding it takes to reach all of it.</summary>
        public static float KeyTap = 0.2f, KeyBuild = 0.6f;
        /// <summary>Stability control: rear slip (radians) where it steps in, the range over which it reaches full strength, its strength (rad/s²) and the speed it costs.</summary>
        public static float EscSlip = 0.09f, EscRange = 0.1f, EscYaw = 4f, EscDrag = 0.4f;
        /// <summary>The slip angle (radians) where this car's tires give their most grip. Steering past it turns the car less, not more.</summary>
        public float PeakSlip => peakSlip;

        /// <summary>
        /// Keyboard steering, 0..1, by how long the key has been held. A key is all or nothing, so time stands in for
        /// how far a hand would turn the wheel: a tap is a nudge, and a held key builds in about half a second to the
        /// hardest turn the front tires can make at this speed. It never asks for more than that, because more steering
        /// past the tires' peak only makes the car push wide.
        /// </summary>
        public float KeySteer(float held)
        {
            // A bike's key asks for a lean (7.5): a tap a little, held for about half a second the most the rider would use.
            if (IsBike) return Mathf.Lerp(KeyTap, 1f, Mathf.SmoothStep(0f, 1f, held / KeyBuild));
            float v = Mathf.Max(1f, Mathf.Abs(Speed));
            // A car's key goes to its tires' limit. A rig's (7.4) asks for the turn it can take without tipping: the geometry,
            // plus the front tires' slip at that load less the rear's (they slip about as much), no more.
            float share = GripAccel / Mathf.Max(.1f, Car.gripG * G);
            float limit = GripAccel * Car.wheelbase / (v * v) + (Car.rolloverG > 0f ? Mathf.Max(0f, SlipFor(share) - SlipFor(share / rearGrip)) : SlipFor(share));
            float shaped = limit * (1f + (v * v) / (SteerSpeedRef * SteerSpeedRef)) / (WheelLock * steerGain);
            float full = Mathf.Pow(Mathf.Clamp01(shaped), 1f / 1.35f);
            float build = Mathf.Lerp(KeyTap, 1f, Mathf.SmoothStep(0f, 1f, held / KeyBuild));
            return Mathf.Max(full * build, .12f);
        }

        /// <summary>The front tires' slip angle (rad) for a share of their grip: the peak for all of it. A rig whose limit is
        /// tipping over (7.4) asks its tires for far less than their grip, at a much smaller angle.</summary>
        public float SlipFor(float share) => share >= .999f ? peakSlip : Mathf.Tan(Mathf.Asin(Mathf.Clamp01(share)) / tireC) / tireB;

        /// <summary>Most cornering force the tires give on dry pavement, in m/s².</summary>
        public float GripAccel => (Car.rolloverG > 0f ? Mathf.Min(Car.gripG, Car.rolloverG * .65f) : Car.gripG) * G;

        float Tire(float slip, float peak, float b) => -peak * Mathf.Sin(tireC * Mathf.Atan(b * slip));

        readonly float[,] hitchA = new float[4, 4]; readonly float[] hitchB = new float[4], hitchX = new float[4];

        /// <summary>
        /// The tractor and its trailer, pushing on each other through the hitch, solved together each step: the tractor's
        /// sideways and turning acceleration, the trailer's turning acceleration and the sideways force in the hitch, from the
        /// tires on both and the trailer's mass swinging about the hitch. fyFront and fyRear are the tractor's axle forces (N),
        /// escYaw the stability control's turning help (rad/s²). Out: the tractor's sideways velocity rate (as DriveSim adds
        /// it), its yaw acceleration and its sideways acceleration.
        /// </summary>
        void Hitch(Trailer rig, float a, float b, float m1, float i1, float fyFront, float fyRear, float escYaw, float lateralShare, float blend, float h,
            out float sideDot, out float yawAcc, out float sideAccel)
        {
            float m2 = rig.Mass, i2 = rig.Inertia, c = rig.HitchToCg, e = rig.CgToAxle, hb = b - Car.hitchAhead;
            float th = rig.Angle, cs = Mathf.Cos(th), sn = Mathf.Sin(th);
            // The hitch's velocity, turned into the trailer's frame; the trailer's axle tires from there.
            float hx = Speed, hy = SideSpeed - hb * YawRate;
            float tvx = hx * cs + hy * sn, tvy = -hx * sn + hy * cs;
            float ft = rig.TireForce(tvx, tvy, rig.Peak(lateralShare));
            // Along the trailer: towed when the engine pulls; under braking its own brakes stop it (no push either way).
            float fhx = brakeNow > .05f ? 0f : m2 * Mathf.Max(0f, LongAccel);
            float ahx = LongAccel + hb * YawRate * YawRate - SideSpeed * YawRate;
            var A = hitchA; var B = hitchB;
            A[0, 0] = m1; A[0, 1] = 0f; A[0, 2] = 0f; A[0, 3] = cs;
            A[1, 0] = 0f; A[1, 1] = i1; A[1, 2] = 0f; A[1, 3] = -hb * cs;
            A[2, 0] = m2 * cs; A[2, 1] = -m2 * hb * cs; A[2, 2] = -m2 * c; A[2, 3] = -1f;
            A[3, 0] = 0f; A[3, 1] = 0f; A[3, 2] = i2; A[3, 3] = -c;
            B[0] = fyFront + fyRear - m1 * Speed * YawRate - sn * fhx + m1 * roadSide;
            B[1] = a * fyFront - b * fyRear + hb * sn * fhx + i1 * escYaw;
            B[2] = ft - m2 * cs * Speed * YawRate + m2 * sn * ahx;
            B[3] = -e * ft - rig.HitchDamping * (rig.YawRate - YawRate);
            Trailer.Solve4(A, B, hitchX);
            sideDot = hitchX[0]; yawAcc = hitchX[1];
            sideAccel = sideDot + Speed * YawRate - roadSide;
            float p = hitchX[3];
            // The trailer's own turn, and below a walking pace simply following the hitch the way its wheels roll.
            float kinematic = tvy / Mathf.Max(1f, rig.HitchToAxle);
            rig.YawRate = Mathf.Lerp(kinematic, rig.YawRate + hitchX[2] * h, blend);
            rig.LateralAccel = blend * (p + ft) / m2;
        }

        void Integrate(RoutePath path, DriveInput input, float mu, float h)
        {
            float v = Mathf.Abs(Speed);
            // Road-wheel angle available from the input shrinks with speed like a person's hands do, but never to a safe limit.
            float shaped = Mathf.Sign(Steer) * Mathf.Pow(Mathf.Abs(Steer), 1.35f);
            // A quicker steering ratio turns the wheels further for the same turn of the hands, up to the same full lock.
            float delta = Mathf.Clamp(shaped * steerGain, -1f, 1f) * WheelLock / (1f + (v * v) / (SteerSpeedRef * SteerSpeedRef));
            WheelAngle = delta;

            float L = Car.wheelbase, a = L * (1f - Car.frontWeight), b = L * Car.frontWeight;
            // Resistance to turning grows with the car's length: about its mass times the distances from the center of
            // gravity to each axle (a long pickup is slow to rotate, and slow to stop rotating). A rig's tractor turns its own
            // mass; the trailer's comes through the hitch.
            var rig = TrailerModel ? Rig : null;
            float m1 = TowMass, inertia = m1 * a * b * 0.9f;
            float kinematicYaw = Speed / L * Mathf.Tan(delta);
            float blend = Mathf.Clamp01((Speed - 3f) / 5f);

            float brakeUse = Speed > 0.25f ? brakeNow : 0f;
            float lateralShare = Mathf.Sqrt(1f - 0.6f * brakeUse * brakeUse);
            AxleShares(out float front, out float rearShare);
            float frontPeak = mu * G * Car.mass * front * lateralShare * roadGripF * driveLatF;
            float rearPeak = mu * rearGrip * G * Car.mass * rearShare * lateralShare * (input.Handbrake ? 0.3f : 1f) * roadGripR * driveLatR;

            float vx = Mathf.Max(3f, Speed);
            float slipF = Mathf.Atan2(SideSpeed + a * YawRate, vx) - delta;
            float slipR = Mathf.Atan2(SideSpeed - b * YawRate, vx);
            // A tire pushing the car along loses most of its peak sideways grip, but much less of its stiffness at small angles
            // (the combined-slip curves of a real tire): steady at a cruise, it lets go sooner at the limit.
            float fyF = Tire(slipF, frontPeak, tireB / Mathf.Sqrt(driveLatF)), fyR = Tire(slipR, rearPeak, tireB / Mathf.Sqrt(driveLatR));
            FrontSlip = slipF; RearSlip = slipR;

            float sideAccel = (fyF * Mathf.Cos(delta) + fyR) / m1;
            float yawAccel = (a * fyF * Mathf.Cos(delta) - b * fyR) / inertia;

            // Stability control, standard on US cars since 2012: when the rear starts to let go, it brakes one front wheel
            // to pull the car straight, which costs a little speed. The handbrake overrides it, and a crash is too much for it.
            float over = Mathf.Abs(slipR) - EscSlip;
            if (over > 0f && Car.stability > 0f && !input.Handbrake && stunned <= 0f && v > 8f && !flying)
            {
                escNow = Mathf.Max(escNow, Mathf.Min(1f, over / EscRange));
                float help = Mathf.Min(1f, over / EscRange) * EscYaw * Car.stability * (1f - Damage);
                yawAccel += Mathf.Sign(slipR) * help;
                Speed -= Mathf.Sign(Speed) * help * EscDrag * h;
            }

            float sideDot = sideAccel - Speed * YawRate + roadSide;
            if (rig != null) Hitch(rig, a, b, m1, inertia, fyF * Mathf.Cos(delta), fyR, yawAccel - (a * fyF * Mathf.Cos(delta) - b * fyR) / inertia, lateralShare, blend, h, out sideDot, out yawAccel, out sideAccel);
            float dynYaw = YawRate + yawAccel * h;
            float dynSide = SideSpeed + sideDot * h;
            YawRate = Mathf.Lerp(kinematicYaw, dynYaw, blend);
            // Crawling, a rig turns about its drive axle, not its middle: it matters when backing up (10.5d).
            SideSpeed = Mathf.Lerp(rig != null ? b * YawRate : 0f, dynSide, blend);
            Speed += blend * (-fyF * Mathf.Sin(delta) / Car.mass + YawRate * SideSpeed) * h;
            if (rig != null) rig.Angle = Mathf.Clamp(rig.Angle + (rig.YawRate - YawRate) * h, -1.6f, 1.6f);
            LateralAccel = blend * sideAccel + (1f - blend) * YawRate * Speed;

            float k = path.Curvature(S);
            float cos = Mathf.Cos(Theta), sin = Mathf.Sin(Theta);
            float sDot = (Speed * cos - SideSpeed * sin) / Mathf.Max(0.3f, 1f - k * Lateral);
            S += sDot * h;
            Lateral += (Speed * sin + SideSpeed * cos) * h;
            Theta = Mathf.Repeat(Theta + (YawRate - k * sDot) * h + Mathf.PI, Mathf.PI * 2f) - Mathf.PI;
        }

        public const float CarHalfLength = 2.3f, CarHalfWidth = 0.9f;
        /// <summary>The towing vehicle's body as a box (7.4): half its length and width, and how far its middle sits behind the
        /// point the car is driven by (its center of gravity). A car's is the sedan's box.</summary>
        public float HalfLength => Car.bodyLength > 0f ? Car.bodyLength / 2f : CarHalfLength;
        public float HalfWidth => Car.bodyWidth > 0f ? Car.bodyWidth / 2f : CarHalfWidth;
        public float BodyBehind => Car.bodyLength > 0f ? Car.bodyLength / 2f - (Car.bodyFront + Car.wheelbase * (1f - Car.frontWeight)) : 0f;
        /// <summary>Where the hitch sits behind the center of gravity (m), along the towing vehicle.</summary>
        public float HitchBehind => Car.wheelbase * Car.frontWeight - Car.hitchAhead;

        /// <summary>The trailer's body (7.4) in road terms: its middle (distance along, offset right), its heading against the
        /// road (rad) and half its length and width. False without one.</summary>
        public bool TrailerBox(out float s, out float lat, out float heading, out float halfLength, out float halfWidth)
        {
            s = lat = heading = halfLength = halfWidth = 0f;
            if (Rig == null || !TrailerModel) return false;
            float hb = HitchBehind, c = Mathf.Cos(Theta), sn = Mathf.Sin(Theta);
            float hs = S - hb * c, hl = Lateral - hb * sn;
            heading = Theta + Rig.Angle;
            float behind = (Rig.BodyLength - 2f * Car.trailerFront) / 2f; // the body's middle behind the hitch
            s = hs - behind * Mathf.Cos(heading); lat = hl - behind * Mathf.Sin(heading);
            halfLength = Rig.BodyLength / 2f; halfWidth = Rig.Width / 2f;
            return true;
        }
        readonly HashSet<int> broken = new HashSet<int>();
        float crashDecel, crashTurn, stunned, lastDt = 1f / 60f, pinS = float.PositiveInfinity;
        public int BrokenCount; public float LastBrokenS, LastBrokenLat;

        // How far the front of the car crushes against each kind of object, per unit of the base distance.
        static float CrushFactor(string kind) => kind == "tree" ? 1.25f : kind == "pole" ? 1.1f : 1f;

        void HitObstacles(RoutePath path, float dt)
        {
            if (crashDecel > 0f)
            {
                Speed = Mathf.MoveTowards(Speed, 0f, crashDecel * dt);
                Theta += crashTurn * dt;
                if (Speed <= 0f) { crashDecel = 0f; crashTurn = 0f; }
            }
            var items = path.Obstacles;
            int lo = 0, hi = items.Length;
            while (lo < hi) { int mid = (lo + hi) / 2; if (items[mid].s < S - 8f - path.MaxObstacleHalfS) lo = mid + 1; else hi = mid; }
            bool touching = false;
            for (int i = lo; i < items.Length && items[i].s < S + 8f + path.MaxObstacleHalfS; i++)
            {
                if (broken.Contains(i)) continue;
                var o = items[i];
                float ds = S - o.s, dl = Lateral - o.lat;
                float overS = HalfLength + o.halfS - Mathf.Abs(ds), overL = HalfWidth + o.halfLat - Mathf.Abs(dl);
                if (overS <= 0 || overL <= 0) continue;
                HitWall = true; LastHitKind = o.kind;

                if (o.kind == "post" && Mathf.Abs(Speed) > 2f)
                {
                    // Light sign posts shear off; the car loses a little speed and carries on.
                    for (int j = lo; j < items.Length && items[j].s < S + 8f; j++)
                        if (Mathf.Abs(items[j].s - o.s) < 0.01f) broken.Add(j);
                    TakeDamage(0.03f, Mathf.Abs(Speed), 0f);
                    Speed *= 0.88f;
                    BrokenCount++; LastBrokenS = o.s; LastBrokenLat = o.lat;
                    continue;
                }

                touching = true;
                if (overS < overL && ds < 0)
                {
                    if (float.IsPositiveInfinity(pinS))
                    {
                        float v = Mathf.Max(0f, Speed * Mathf.Cos(Theta));
                        float crush = Mathf.Clamp(0.25f + v * 0.026f, 0.25f, 1.1f) * CrushFactor(o.kind);
                        pinS = S + crush;
                        if (v > 2f)
                        {
                            float severity = o.kind == "pier" ? 1f : o.kind == "pole" ? 0.8f : 0.85f;
                            TakeDamage(Mathf.Pow(v / 31f, 2f) * 0.7f * severity, v, -dl);
                            FrontCrush = Mathf.Min(0.55f, FrontCrush + crush * 0.55f);
                            MaybeEject(v, v, SideSpeed * Mathf.Cos(Theta) + Speed * Mathf.Sin(Theta));
                            crashDecel = v * v / (2f * crush);
                            // Off-center hits swing the car around the object.
                            float offset = Mathf.Clamp(-dl / (HalfWidth + o.halfLat), -1f, 1f);
                            crashTurn = offset * Mathf.Min(v, 30f) * 0.075f / Mathf.Max(0.05f, crush / v);
                            crashTurn = Mathf.Clamp(crashTurn, -9f, 9f);
                            stunned = v > 7f ? 0.8f : 0.2f;
                        }
                    }
                    if (crashDecel <= 0f && Speed > 0f) Speed = 0f;
                    S = Mathf.Min(S, pinS);
                }
                else if (overS < overL)
                {
                    S += overS; if (Speed < 0f) Speed = 0f;
                }
                else
                {
                    // Side contact scrapes along the object; only motion into it is removed, so the car is not straightened.
                    float toward = SideSpeed * Mathf.Cos(Theta) + Speed * Mathf.Sin(Theta);
                    Lateral += Mathf.Sign(dl) * overL;
                    if (toward * dl < 0f)
                    {
                        if (!sideContact && Mathf.Abs(toward) > 2f) TakeDamage(0.2f * Mathf.Pow(Mathf.Abs(toward) / 15f, 2f), Mathf.Abs(toward), -dl);
                        sideContact = true;
                        SideSpeed = 0f; Speed *= 0.985f;
                    }
                }
            }
            if (!touching) { pinS = float.PositiveInfinity; sideContact = false; }
        }

        void CheckJunctions(RoutePath main)
        {
            if (Current == null)
            {
                if (Speed < 1f || Lateral <= main.HalfWidth(S) + 0.6f) return;
                foreach (var j in main.Junctions)
                    if (S > j.divergeS && S < j.divergeS + RoutePath.GateLength)
                    {
                        var world = main.Point(S, Lateral); var forward = Rotate(main.Tangent(S), Theta);
                        float bestS = 0, bestD = float.MaxValue;
                        for (float q = 0; q < Mathf.Min(j.road.Length, 200f); q += 2f)
                        {
                            float d = (j.road.Center(q) - world).sqrMagnitude;
                            if (d < bestD) { bestD = d; bestS = q; }
                        }
                        // Only a car actually on the exit lane joins it; anywhere else it stays on the highway.
                        float onRamp = Vector3.Dot(world - j.road.Center(bestS), j.road.Right(bestS));
                        if (Mathf.Abs(onRamp) > j.road.HalfWidth(bestS) + 0.3f) return;
                        Current = j.road; CurrentJunction = j; S = bestS;
                        Lateral = onRamp;
                        Theta = HeadingFrom(j.road.Tangent(bestS), forward);
                        RoadSwitches++;
                        return;
                    }
                return;
            }
            bool atEnd = S >= Current.Length - 3f;
            bool inOpening = S < RoutePath.ExitOpen || S > Current.Length - RoutePath.ExitOpen;
            bool inTaper = S < RoutePath.ExitTaper || S > Current.Length - RoutePath.ExitTaper;
            if (atEnd || (inOpening && Lateral < -Current.HalfWidth(S) - 0.4f) || (inTaper && Lateral > Current.HalfWidth(S) + 0.4f))
            {
                // Hand back at the exact same world position, so joining the highway has no jump.
                var forward = Rotate(Current.Tangent(S), Theta);
                var world = Current.Point(S, Lateral);
                var j = CurrentJunction;
                float mainS = atEnd ? j.mergeS : S < RoutePath.ExitOpen ? j.divergeS + S : j.mergeS - (Current.Length - S);
                S = mainS; Lateral = Vector3.Dot(world - main.Center(S), main.Right(S));
                Theta = HeadingFrom(main.Tangent(S), forward);
                Current = null; CurrentJunction = null; RoadSwitches++;
            }
        }

        static Vector3 Rotate(Vector3 tangent, float theta) => Quaternion.AngleAxis(theta * Mathf.Rad2Deg, Vector3.up) * tangent;
        static float HeadingFrom(Vector3 tangent, Vector3 forward) => Vector3.SignedAngle(new Vector3(tangent.x, 0, tangent.z), new Vector3(forward.x, 0, forward.z), Vector3.up) * Mathf.Deg2Rad;

        void ApplyLimits(RoutePath path)
        {
            bool wasHit = HitWall;
            HitWall = false;
            float half = path.HalfWidth(S);
            if (!wasHit) wallContact = false;
            if (InLot) return; // its fences and buildings are StepLotSolids' (10.5d)
            if (path.IsRamp)
            {
                float wall = half + 0.6f;
                bool driveway = Lateral > 0f && CurrentJunction?.site != null && CurrentJunction.site.OpenAt(S);
                if (Mathf.Abs(Lateral) > wall && !driveway)
                {
                    float into = Mathf.Abs(Speed * Mathf.Sin(Theta) + SideSpeed * Mathf.Cos(Theta));
                    if (!wallContact) { if (into > 1f) TakeDamage(0.5f * Mathf.Pow(into / 20f, 2f), into, Lateral); Speed = Mathf.MoveTowards(Speed, 0f, into * 0.6f); }
                    wallContact = true;
                    Lateral = Mathf.Clamp(Lateral, -wall, wall);
                    Speed = Mathf.MoveTowards(Speed, 0f, 2f * lastDt);
                    Theta *= 0.82f; YawRate *= 0.3f; SideSpeed = 0f; HitWall = true; LastHitKind = "barrier";
                }
                if (S < 3f) { S = 3f; Speed = Mathf.Max(0, Speed); }
                return;
            }
            {
                // The concrete median runs the whole road; the right-hand barrier only exists on structures.
                float right = path.HasBarrier(S) && !path.InGate(S) ? half + RoutePath.BarrierRight - 1.2f : path.HasSoundWall(S) ? half + RoutePath.SoundWallOffset - 1.2f : float.PositiveInfinity, left = -half - RoutePath.BarrierLeft + 1.2f;
                // Only a car actually at the barrier hits it; one already beyond it stays where it is.
                float? wallAt = null;
                foreach (var j in path.Junctions)
                {
                    if (S <= j.divergeS + RoutePath.ExitTaper || S >= j.mergeS - RoutePath.ExitTaper) continue;
                    bool leftWall = S > j.divergeS + RoutePath.ExitOpen && S < j.mergeS - RoutePath.ExitOpen;
                    float c = half + RoutePath.ExitOffset(S - j.divergeS), span = RoutePath.ExitHalf + RoutePath.ExitWallGap, near = c - span, far = c + span;
                    if (leftWall && Lateral > near - 1.1f && Lateral < near + 1.5f) wallAt = near - 1.1f;
                    else if (Lateral < far + 1.1f && Lateral > far - 1.5f) wallAt = far + 1.1f;
                    break;
                }
                if (wallAt != null || (Lateral > right && Lateral < right + 4f) || (Lateral < left && Lateral > left - 2f))
                {
                    Lateral = wallAt ?? Mathf.Clamp(Lateral, left, right);
                    float into = Mathf.Abs(Speed * Mathf.Sin(Theta) + SideSpeed * Mathf.Cos(Theta));
                    if (!wallContact)
                    {
                        if (into > 1f) TakeDamage(0.5f * Mathf.Pow(into / 20f, 2f), into, Lateral);
                        MaybeEject(into * .6f, Speed * Mathf.Cos(Theta), 0f); // over the wall, or along it
                        Speed = Mathf.MoveTowards(Speed, 0f, into * 0.6f);
                    }
                    wallContact = true;
                    Speed = Mathf.MoveTowards(Speed, 0f, 2f * lastDt); // rubbing friction while in contact
                    Theta *= 0.82f; YawRate *= 0.3f; SideSpeed = 0f; HitWall = true;
                    LastHitKind = "barrier";
                }
            }
            HitObstacles(path, lastDt);
            Lateral = Mathf.Clamp(Lateral, -WorldEdge, WorldEdge);
            if (S < 5f) { S = 5f; Speed = Mathf.Max(0, Speed); }
            if (S > path.Length - 60f) Reset(path, 150f);
        }
    }

    /// <summary>Tap-style keyboard driver used by automated tests. Only produces -1, 0 or +1 steering, like a person on WASD.</summary>
    public class LaneBot
    {
        public int TargetLaneFromRight;
        public float SpeedMph = 200f;
        /// <summary>When set, heads for the shoulder past this distance to take an exit.</summary>
        public float ExitAtS = -1f;
        /// <summary>When set, holds this far right of the lane edge instead of a lane (tests: rumble strip, shoulder, grass).</summary>
        public float? EdgeOffset;
        /// <summary>Proportional steering and pedal (live clips). Off for the benches, which keep the keyboard-like bot.</summary>
        public bool Smooth;
        public int Steps; public float SteerMove, PedalMove, YawJerkSq, AccJerkSq, ErrSum; float lastSteer, lastPedal, lastYaw, lastAcc;

        public DriveInput Think(RoutePath path, DriveSim car)
        {
            if (car.Current != null) path = car.Current;
            float half = path.HalfWidth(car.S);
            float target = path.IsRamp ? 0f : half - RoutePath.LaneWidth * (TargetLaneFromRight + 0.5f);
            if (!path.IsRamp && ExitAtS > 0f && car.S > ExitAtS) target = half + 2.2f;
            if (!path.IsRamp && EdgeOffset.HasValue) target = half + EdgeOffset.Value;
            float aim = Mathf.Clamp((target - car.Lateral) * 0.055f, -0.09f, 0.09f);
            float look = path.Curvature(car.S + car.Speed * 0.4f);
            float err = aim - car.Theta - car.Beta - car.YawRate * 0.3f + look * car.Speed * 0.22f;
            float mph = car.Speed * DriveSim.MetersPerSecondToMph;
            DriveInput result;
            if (car.IsBike)
            {
                // A rider (7.5) steers by the lean: the turn wanted from how far off the lane they are and how fast they're
                // drifting, plus the road's own curve, then the lean that gives that turn (tan lean = g's), as a share of
                // the most they'd use.
                float v = Mathf.Max(3f, car.Speed), drift = car.Speed * Mathf.Sin(car.Theta) + car.SideSpeed * Mathf.Cos(car.Theta);
                float laneMoves = path.IsRamp || EdgeOffset.HasValue || ExitAtS > 0f ? 0f : path.HalfWidth(car.S + v) - half; // a lane added or dropped slides the lane over
                float ayWant = Mathf.Clamp(.5f * (target - car.Lateral) - 1.5f * (drift - laneMoves), -3f, 3f) + path.Curvature(car.S + v * .3f) * v * v;
                float leanWant = Mathf.Atan(ayWant / 9.81f);
                float steerB = Mathf.Clamp(leanWant / Mathf.Max(.05f, car.LeanLimit(car.Car.gripG)), -1f, 1f);
                result = new DriveInput { Steer = steerB, Throttle = Mathf.Clamp01((SpeedMph - mph) * .25f + .3f), Brake = mph > SpeedMph + 3f ? Mathf.Clamp01((mph - SpeedMph - 3f) * .2f) : 0f };
            }
            else if (Smooth)
            {
                // Smooth hands for clips (the creator saw the bang-bang bot as jitter): the wheel turned in proportion to
                // the error, never past what the tires take at this speed, and the pedal eased by how far off the speed is.
                float steerS = Mathf.Clamp(err / 0.05f, -1f, 1f) * car.KeySteer(10f);
                result = new DriveInput { Throttle = Mathf.Clamp01((SpeedMph - mph) * 0.25f + 0.25f), Brake = mph > SpeedMph + 3f ? Mathf.Clamp01((mph - SpeedMph - 3f) * 0.2f) : 0f, Steer = steerS };
            }
            else
            {
                float steer = Mathf.Abs(err) < 0.004f ? 0f : Mathf.Sign(err);
                // A rig (7.4) is steered within what it can take without tipping, as its driver (and the keys) would.
                if (car.Car.rolloverG > 0f) steer *= car.KeySteer(10f);
                result = new DriveInput { Throttle = mph < SpeedMph ? 1f : 0f, Brake = mph > SpeedMph + 3f ? 1f : 0f, Steer = steer };
            }
            // How busy the hands are, for the live `drivestats` check.
            float pedal = result.Throttle - result.Brake, yawStep = car.YawRate - lastYaw, accStep = car.LongAccel - lastAcc;
            if (Steps > 0) { SteerMove += Mathf.Abs(result.Steer - lastSteer); PedalMove += Mathf.Abs(pedal - lastPedal); YawJerkSq += yawStep * yawStep; AccJerkSq += accStep * accStep; }
            Steps++; ErrSum += Mathf.Abs(target - car.Lateral);
            lastSteer = result.Steer; lastPedal = pedal; lastYaw = car.YawRate; lastAcc = car.LongAccel;
            return result;
        }
    }
}
