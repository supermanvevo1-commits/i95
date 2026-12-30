using System.Collections.Generic;
using UnityEngine;

namespace SurviveI95.Sim
{
    /// <summary>What comes out of a pump.</summary>
    public enum Fuel { Regular, Plus, Premium, E85, Diesel }

    /// <summary>
    /// What's under the hood (9.5): what is really in the tank, the coolant, the oil and the wear, what they do to how the car pulls,
    /// which lights come on before it's too late, and what finally stops it. Nothing here fails without a cause: the wrong gas, a
    /// hit to the front, oil nobody checked, a nail. Plain C#; the game's side is Game/Roadside.cs.
    /// Gas, from how engines behave: too little octane in one built for premium knocks under load, so its computer pulls the timing
    /// back and it loses power; more than it asks for does nothing. A lot of ethanol in a car that isn't flex-fuel runs lean and
    /// stumbles. Diesel in a gasoline engine smokes, loses power, and stalls it within a mile or two.
    /// </summary>
    public class CarCare
    {
        public static int OctaneOf(Fuel f) => f == Fuel.Plus ? 89 : f == Fuel.Premium ? 93 : f == Fuel.E85 ? 103 : f == Fuel.Diesel ? 25 : 87;
        public static string NameOf(Fuel f) => f == Fuel.Plus ? "Plus 89" : f == Fuel.Premium ? "Premium 93" : f == Fuel.E85 ? "E85 flex fuel" : f == Fuel.Diesel ? "Diesel" : "Regular 87";

        readonly CarHandling car; readonly bool dieselCar;
        /// <summary>What this car asks for, and whether it takes E85.</summary>
        public int Needs => car.octane > 0f ? Mathf.RoundToInt(car.octane) : 87; public bool Flex => car.flex > 0f;
        /// <summary>The mix in the tank.</summary>
        public float Octane { get; private set; } public float Ethanol { get; private set; } public float Diesel { get; private set; }
        /// <summary>Full is 1. The temperature needle: .5 is normal, 1 the red line.</summary>
        public float Coolant = 1f, Oil = .85f, Wear, Temp = .3f;
        /// <summary>"" while it runs; else why the engine quit: "diesel", "heat", "oil".</summary>
        public string Dead { get; private set; } = "";
        /// <summary>How much of its power the engine has, and how rough it runs (0-1).</summary>
        public float Power { get; private set; } = 1f; public float Rough { get; private set; } public float Knock { get; private set; }
        float badRun, hotFor, clock;

        public CarCare(CarHandling sheet, float oil = .85f) { car = sheet; dieselCar = sheet.engine == "diesel"; Oil = oil; Octane = Mathf.Max(87, Needs); }

        /// <summary>Gas goes in on top of what was there.</summary>
        public void Pour(Fuel f, float gallons, float before)
        {
            if (gallons <= 0f || dieselCar) return; float k = gallons / Mathf.Max(.001f, before + gallons); Octane = Mathf.Lerp(Octane, OctaneOf(f), k); Ethanol = Mathf.Lerp(Ethanol, f == Fuel.E85 ? .75f : .1f, k); Diesel = Mathf.Lerp(Diesel, f == Fuel.Diesel ? 1f : 0f, k);
        }
        /// <summary>A bottle of octane booster: a couple of points on a tank.</summary>
        public void Boost() => Octane += 2.5f;
        /// <summary>E85 holds about a quarter less energy, so more of it burns.</summary>
        public float Thirst => 1f + .33f * Mathf.Max(0f, Ethanol - .1f);

        float Short => Mathf.Clamp01((Needs - Octane) / 6f); float Lean => Flex ? 0f : Mathf.InverseLerp(.22f, .6f, Ethanol); float Foul => Mathf.InverseLerp(.02f, .25f, Diesel);

        /// <summary>throttle 0-1, speed m/s, hit: how far the front is pushed in or how badly the car is hurt (0-1).</summary>
        public void Step(float dt, float throttle, float speed, float hit, float outsideF)
        {
            clock += dt; bool runs = Dead == ""; float load = runs ? .25f + .75f * throttle : 0f;
            // A broken front leaks: a bad one in a few minutes, a dented one in half an hour.
            float leak = Mathf.InverseLerp(.25f, .9f, hit); Coolant = Mathf.Max(0f, Coolant - leak * leak * dt / 200f);
            float want = !runs ? .1f : .5f + .06f * throttle + Mathf.Clamp01((outsideF - 85f) / 60f) * .1f + 1.05f * Mathf.Pow(1f - Coolant, 1.4f) * (.45f + .75f * load) - .05f * Mathf.Clamp01(speed / 25f);
            Temp = Mathf.MoveTowards(Temp, want, dt * (want > Temp ? .012f : .009f));
            Oil = Mathf.Max(0f, Oil - dt * (.00003f + .00010f * Wear) * (runs ? 1f : 0f)); Knock = runs ? Short * Mathf.InverseLerp(.45f, .95f, throttle) * (1f - Foul) : 0f;
            Wear = Mathf.Clamp01(Wear + dt * (Knock / 9000f + (Oil < .15f && runs ? load / 260f : 0f) + (Temp > 1f ? .006f : 0f)));
            if (runs && Diesel > .02f && !dieselCar) badRun += dt * Foul * (.4f + load); float choke = Mathf.Clamp01(badRun / 50f) * Mathf.Clamp01(Foul * 2f);
            Rough = runs ? Mathf.Clamp01(Lean * .8f + choke + (Temp > 1f ? .4f : 0f) + Mathf.InverseLerp(.7f, 1f, Wear) * .5f) : 0f;
            float stumble = Rough > .02f ? Rough * .5f * Mathf.Clamp01(Mathf.PerlinNoise(clock * 2.3f, 7f) * 2.4f - .9f) : 0f;
            Power = runs ? Mathf.Clamp01((1f - .14f * Short * Mathf.InverseLerp(.3f, .8f, throttle)) * (1f - .28f * Lean) * (1f - .75f * choke) * (1f - .4f * Mathf.InverseLerp(.95f, 1.1f, Temp)) * (1f - .3f * Mathf.InverseLerp(.6f, 1f, Wear)) - stumble) : 0f;
            hotFor = Temp > 1.08f ? hotFor + dt : 0f; if (!runs) return; if (badRun > 60f && Diesel > .05f) Dead = "diesel"; else if (hotFor > 14f) { Dead = "heat"; Wear = Mathf.Min(1f, Wear + .3f); } else if (Wear >= 1f) Dead = "oil";
        }

        /// <summary>The lights on the dash, worst first.</summary>
        public void Lights(List<(string text, bool red)> on, float flat, bool leaking)
        {
            if (Temp > .92f) on.Add(("TEMP", true)); if (Oil < .2f) on.Add(("OIL", true)); if (flat > .05f || leaking) on.Add(("TIRE", false)); if (Dead != "" || Rough > .12f || Lean > .1f || Foul > .1f || Knock > .5f && Short > .6f) on.Add(("CHECK ENGINE", false));
        }

        // ---- putting it right
        public void Drain() { Octane = Mathf.Max(87, Needs); Ethanol = .1f; Diesel = 0f; badRun = 0f; if (Dead == "diesel") Dead = ""; }
        public void Fill() { Coolant = 1f; if (Dead == "heat") Dead = ""; Temp = Mathf.Min(Temp, .6f); }
        /// <summary>Topped up on the shoulder: enough to go on, if it has cooled.</summary>
        public void TopUp(float by) { Coolant = Mathf.Min(1f, Coolant + by); Temp = Mathf.Min(Temp, .62f); if (Dead == "heat" && Coolant > .3f) Dead = ""; }
        public void AddOil(float by) => Oil = Mathf.Min(1f, Oil + by);
        public void Rebuild() { Wear = .1f; Oil = 1f; Dead = ""; }
        /// <summary>Tests: straight to a state.</summary>
        public void Set(string what, float v) { if (what == "coolant") Coolant = v; else if (what == "oil") Oil = v; else if (what == "wear") Wear = v; else if (what == "temp") Temp = v; else if (what == "dead") Dead = v > 0f ? "heat" : ""; }
        public string Status() => System.FormattableString.Invariant($"wants {Needs}{(Flex ? " flex" : "")} has {Octane:F1} ethanol {Ethanol:P0} diesel {Diesel:P0} | power {Power:F2} rough {Rough:F2} knock {Knock:F2} | temp {Temp:F2} coolant {Coolant:F2} oil {Oil:F2} wear {Wear:F2} dead={(Dead == "" ? "no" : Dead)}");

        /// <summary>For tests, no Play mode: minutes of highway on each mistake.</summary>
        public static string Bench()
        {
            var sb = new System.Text.StringBuilder(); int bad = 0; void Check(string what, bool ok, string saw) { if (!ok) bad++; sb.Append((ok ? "ok   " : "FAIL ") + what + ": " + saw + "\n"); }
            CarCare Run(string id, Fuel f, float share, float minutes, float throttle, float hit, float oil, out float least, out float diedAt)
            {
                var c = new CarCare(CarHandling.Load(id), oil); c.Pour(f, share * 10f, (1f - share) * 10f + .0001f); least = 1f; diedAt = -1f; for (float t = 0f; t < minutes * 60f; t += .1f) { c.Step(.1f, throttle * (.6f + .4f * Mathf.Sin(t * .2f)), 28f, hit, 87f); if (t > 30f) least = Mathf.Min(least, c.Power); if (c.Dead != "" && diedAt < 0f) diedAt = t; } return c;
            }
            string S(float v) => v.ToString("F2", System.Globalization.CultureInfo.InvariantCulture); CarCare k; float p, d;
            k = Run("sedan", Fuel.Regular, .9f, 60f, .5f, 0f, .85f, out p, out d); Check("an hour on the right gas: nothing happens", d < 0f && p > .99f && k.Temp < .7f && k.Wear < .02f, "power " + S(p) + " temp " + S(k.Temp) + " wear " + S(k.Wear));
            k = Run("sedan", Fuel.Premium, .9f, 30f, .9f, 0f, .85f, out p, out d); Check("premium in a car that wants 87: no gain, no harm", p > .99f, "power " + S(p));
            k = Run("muscle", Fuel.Regular, .95f, 30f, 1f, 0f, .85f, out p, out d); Check("87 in a car that wants 93: down a tenth or so, still running", d < 0f && p > .8f && p < .92f, "power " + S(p) + " wear " + S(k.Wear));
            k = Run("sedan", Fuel.E85, .8f, 20f, .6f, 0f, .85f, out p, out d); Check("E85 in an ordinary car: stumbles, doesn't die", d < 0f && p < .75f, "least power " + S(p));
            k = Run("pickup", Fuel.E85, .9f, 20f, .6f, 0f, .85f, out p, out d); Check("E85 in a flex-fuel truck: fine, thirstier", p > .99f && k.Thirst > 1.15f, "power " + S(p) + " thirst " + S(k.Thirst));
            k = Run("sedan", Fuel.Diesel, .5f, 10f, .5f, 0f, .85f, out p, out d); Check("diesel in a gas car: dead within a couple of miles", d > 40f && d < 240f, "after " + S(d) + " s");
            k = Run("sedan", Fuel.Regular, .5f, 30f, .5f, .7f, .85f, out p, out d); Check("a smashed front: overheats in minutes", d > 180f && d < 1500f && k.Dead == "heat", "after " + S(d) + " s, " + k.Dead);
            k = Run("sedan", Fuel.Regular, .5f, 30f, .5f, .2f, .85f, out p, out d); Check("a dent: no harm", d < 0f, "temp " + S(k.Temp));
            k = Run("sedan", Fuel.Regular, .5f, 40f, .6f, 0f, .05f, out p, out d); Check("no oil: it seizes before long", d > 240f && k.Dead == "oil", "after " + S(d) + " s");
            return sb + (bad == 0 ? "all good" : bad + " FAILED");
        }
    }
}
