using System;
using System.Collections.Generic;
using SurviveI95.Sim;
using SurviveI95.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SurviveI95.Game
{
    /// <summary>
    /// When the car won't go on (9.5): the lights that warned you, a choice on the shoulder (what's in the trunk, *347 for the free
    /// Road Rangers, or a tow truck), the wait while the evening goes by, and the garage's bill. It costs money and clock, never the
    /// run: if you can't pay, somebody sends it, and you owe them. Not in a cannonball run or a truck job.
    /// </summary>
    public class Roadside : MonoBehaviour
    {
        public enum Stage { None, Choose, Waiting, Arrived, Garage }
        public class Option { public string What, Detail, Price; public Action Do; public bool Off; }
        public class Job { public string What; public float Price; public bool Must, On; public Action Do; public float Minutes; }
        PlayerCar car; TrafficManager traffic; string carWas = ""; float tripWas = -1f, nailAt = -1f, waitFrom, waitFor, waitMinutes, waitDone, arrivedAt; Action onArrive; TrafficCar helper; bool spare = true, told; readonly HashSet<string> said = new HashSet<string>(); AudioSource ping;
        public CarCare Care { get; private set; } public Stage Now { get; private set; } public readonly List<Option> Options = new List<Option>(); public readonly List<Job> Jobs = new List<Job>(); public RouteSite Shop { get; private set; }
        public string Waiting { get; private set; } = ""; public string Arriving { get; private set; } = "";
        /// <summary>How much of the wait is over, 0 to 1.</summary>
        public float WaitShare => waitFor > 0f ? Mathf.Clamp01((Time.time - waitFrom) / waitFor) : 0f;
        /// <summary>The engine has quit.</summary>
        public bool EngineDead => Care != null && Care.Dead != ""; public bool Busy => Now == Stage.Waiting || Now == Stage.Arrived || Now == Stage.Garage;
        /// <summary>Lent to you for the garage.</summary>
        public float Owed { get; private set; } public string OwedTo { get; private set; } = "";
        public readonly List<(string text, bool red)> Lights = new List<(string, bool)>();
        bool Off => car.InMenu || car.Haul != null && car.Haul.On || car.Cannon != null && car.Cannon.On || car.IsBike;

        public void Init(PlayerCar owner) { car = owner; }

        /// <summary>A new drive: how the last owner left it depends on whose car it is.</summary>
        void Begin()
        {
            string who = car.Life != null && car.Life.Who != null ? car.Life.Who.id : ""; float oil = who == "eddie" ? .26f : who == "tee" ? .5f : who == "walt" ? 1f : who == "nico" ? .6f : .85f; Care = new CarCare(car.Sim.Car, oil); carWas = car.VehicleId; Now = Stage.None; spare = true; told = false; said.Clear(); Owed = 0f; helper = null; car.Sim.Engine = 1f;
            // One drive in twelve picks up a nail somewhere. A game number: flats are rarer, and nobody would ever see one.
            nailAt = UnityEngine.Random.value < .083f ? UnityEngine.Random.Range(4000f, 32000f) : -1f;
        }

        void Update()
        {
            if (car.Trip == null || car.Sim == null) return; if (Care == null || carWas != car.VehicleId || car.Trip.Elapsed < tripWas - 1f) Begin(); tripWas = car.Trip.Elapsed; float dt = Time.deltaTime; if (dt <= 0f) return; if (traffic == null) traffic = GetComponent<TrafficManager>();
            if (car.InMenu) return; var sim = car.Sim; if (!Off || Care.Diesel > .02f || Care.Dead != "") Care.Step(dt, car.OnFoot || Busy ? 0f : car.LastInput.Throttle, sim.Speed, Off ? 0f : Mathf.Max(sim.FrontCrush, sim.Damage * .8f), 87f); sim.Engine = Care.Power; if (Off) { Lights.Clear(); return; }
            if (nailAt > 0f && sim.Current == null && sim.S > nailAt && sim.S < nailAt + 400f) { nailAt = -1f; sim.Puncture(150f); }
            int lit = Lights.Count; Lights.Clear(); Care.Lights(Lights, sim.Flat, sim.Leaking); if (Lights.Count > lit) Play(ArcadeSounds.Chime, .35f); Words(); Ping();

            bool stuck = Stuck != "", stopped = Mathf.Abs(sim.Speed) < .4f; if (Now == Stage.Choose && (!stuck || !stopped)) Now = Stage.None;
            if (Now == Stage.None && stuck && stopped && !car.OnFoot && !car.TalkingToOfficer) { Now = Stage.Choose; if (!told) { told = true; car.TestHazards(true); } }
            if (Now == Stage.Choose) Offer(); var k = Keyboard.current; int pick = testPick; testPick = -1; if (k != null && !car.PhoneHasButtons) { var keys = new[] { k.digit1Key, k.digit2Key, k.digit3Key, k.digit4Key, k.digit5Key, k.digit6Key }; for (int i = 0; i < keys.Length; i++) if (keys[i].wasPressedThisFrame) pick = i; }
            bool ok = testOk || k != null && (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame); testOk = false;
            switch (Now)
            {
                case Stage.Choose: if (pick >= 0 && pick < Options.Count && !Options[pick].Off) Options[pick].Do(); break;
                case Stage.Waiting:
                    float to = waitMinutes * WaitShare; car.Trip.Wait(to - waitDone); waitDone = to; if (WaitShare >= 1f) { Now = Stage.Arrived; arrivedAt = Time.time; Bring(); Play(ArcadeSounds.Chime, .4f); } break;
                case Stage.Arrived: if (Time.time - arrivedAt > 4.2f || ok && Time.time - arrivedAt > .6f) { Now = Stage.None; var a = onArrive; onArrive = null; a?.Invoke(); SendOff(); } break;
                case Stage.Garage: if (pick >= 0 && pick < Jobs.Count && !Jobs[pick].Must) { Jobs[pick].On = !Jobs[pick].On; Play(ArcadeSounds.Move, .3f); } if (ok) Pay(); break;
            }
        }
        int testPick = -1; bool testOk;

        /// <summary>Why it can't go on: "" while it can.</summary>
        public string Stuck => Care == null || Off ? "" : car.Sim.Disabled ? "wreck" : Care.Dead != "" ? Care.Dead : car.OutOfGas ? "gas" : car.Sim.Flat > .55f ? "flat" : "";
        public string Title => Stuck == "wreck" ? "IT'S NOT GOING ANYWHERE" : Stuck == "diesel" ? "THAT WAS DIESEL" : Stuck == "heat" ? "OVERHEATED" : Stuck == "oil" ? "THE ENGINE SEIZED" : Stuck == "gas" ? "OUT OF GAS" : "FLAT TIRE";

        float Money => car.Trip.Money; bool Late { get { float h = Mathf.Repeat(traffic != null && traffic.Sim != null ? traffic.Sim.DayMinutes : 940f, 1440f) / 60f; return h > 20.5f || h < 6.5f; } }
        bool Has(string id) => car.Trip.Trunk.Contains(id); void Use(string id) => car.Trip.Trunk.Remove(id);
        void Offer()
        {
            Options.Clear(); string why = Stuck; void Add(string what, string detail, string price, Action a, bool off = false) { if (Options.Count < 6) Options.Add(new Option { What = what, Detail = detail, Price = price, Do = a, Off = off }); }
            // What you brought.
            if (why == "heat") { foreach (var (id, name, by) in new[] { ("coolant", "Pour in the coolant", .8f), ("gallon", "Pour in the gallon of water", .55f), ("keyswater", "Pour in your bottle of water", .35f) }) if (Has(id)) { float b = by; string i = id; Add(name, "Once it cools", "15 min", () => Wait("Letting it cool", 15f, 4f, "", () => { Use(i); Care.TopUp(b); car.Flash("The needle is back where it belongs", 3f); })); break; } }
            if (why == "flat") { if (Has("flat")) Add("Tire sealant", "Limps you home", "5 min", () => Wait("Sealing the tire", 5f, 3f, "", () => { Use("flat"); car.Sim.FixTires(); car.Flash("It's holding air. Mostly", 3f); })); if (spare) Add("Change the wheel yourself", "The little spare, and trucks going by", Hands() + " min", () => Wait("Changing the wheel", Hands(), 5f, "", () => { spare = false; car.Sim.FixTires(); car.Flash("On the spare. It's holding", 3f); })); }
            if (why == "wreck" && Has("tape")) Add("Duct tape and zip ties", "It will roll", "20 min", () => Wait("Taping it together", 20f, 4f, "", () => { Use("tape"); car.Sim.Patch(.5f); car.Flash("Patched up. It'll hold.", 3f); }));
            // *347 from any cell: the state's own patrol, free, for the small things.
            float ranger = (Late ? 45f : 20f) + 8f * Mathf.PerlinNoise(car.Sim.S * .01f, 3f); if (why == "gas" || why == "flat" || why == "heat" && Care.Wear < .9f) Add("Call *347, the Road Rangers", why == "gas" ? "A gallon, enough for the next exit" : why == "flat" ? "They change it for you" : "Water, and a look under the hood", "Free, " + Mathf.RoundToInt(ranger) + " min", () => Wait("Waiting for the Road Rangers", ranger, 7f, "pickup", () => { if (why == "gas") car.Trip.Gift(1.2f); else if (why == "flat") { car.Sim.FixTires(); spare = false; } else Care.TopUp(.6f); car.Flash(why == "gas" ? "A gallon. Next exit, no heroics" : "Good to go. Get it looked at", 4f); }));
            var shop = Nearest(out float miles); float hook = Mathf.Round(125f + 4f * miles), tow = (Late ? 55f : 35f); Add("Call a tow truck", "To the garage at " + Nice(shop), "$" + hook.ToString("0") + ", " + tow.ToString("0") + " min", () => Wait("Waiting for the tow truck", tow, 8f, "rollback", () => { Charge(hook, "the tow"); Open(shop); }));
        }
        float Hands() => car.Life != null && car.Life.Who != null ? Mathf.Round(Mathf.Lerp(38f, 14f, car.Life.Who.hands)) : 20f;
        static string Nice(RouteSite s) => s == null ? "the next exit" : System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(s.Row.name.ToLowerInvariant());
        RouteSite Nearest(out float miles) { RouteSite best = null; float d = 1e9f, at = car.Sim.RouteS; foreach (var s in car.Path.Sites) if (s.IsStation) { float q = Mathf.Abs(s.Exit.divergeS - at); if (q < d) { d = q; best = s; } } miles = d / 1609f; return best; }

        void Wait(string what, float minutes, float seconds, string sends, Action then) { Now = Stage.Waiting; Waiting = what; waitMinutes = minutes; waitDone = 0f; waitFrom = Time.time; waitFor = seconds; sending = sends; onArrive = then; Arriving = sends == "rollback" ? Pick("\"This you? Yeah. This is you.\"", "\"Don't stand on that side. Everybody stands on that side.\"", "\"Third one tonight. You're the nicest so far.\"") : sends == "pickup" ? Pick("\"Road Rangers. No charge. Yes, really.\"", "\"Stay behind the rail while I do this.\"") : ""; }
        string sending = ""; static string Pick(params string[] l) => l[UnityEngine.Random.Range(0, l.Length)];
        void Bring() { if (sending == "") { arrivedAt = -99f; return; } if (traffic != null && traffic.Sim != null && car.Sim.Current == null) helper = traffic.Sim.SendHelp(sending, car.Sim.S + car.Sim.HalfLength + (sending == "rollback" ? 9f : 7f), car.Sim.Lateral); car.Trip.Speak(sending == "rollback" ? "Tow driver" : "Road Ranger", Arriving, 4f); }
        void SendOff() { if (helper != null) helper.PullOverLeft = 0f; helper = null; }

        // ---- the garage
        void Open(RouteSite shop)
        {
            Shop = shop; Jobs.Clear(); var sim = car.Sim; string why = Stuck; void Add(string what, float price, bool must, float minutes, Action a) => Jobs.Add(new Job { What = what, Price = Mathf.Round(price), Must = must, On = must, Minutes = minutes, Do = a });
            // Shop prices, from what Florida garages ask for the same work.
            if (Care.Diesel > .02f || Care.Ethanol > .3f && !Care.Flex) Add("Drain and flush the tank, new filter", 480f, true, 60f, () => { Care.Drain(); car.Trip.Drained(3f); });
            if (why == "oil" || Care.Wear > .85f) Add("Engine work", 1450f, true, 180f, () => Care.Rebuild()); if (Care.Coolant < .7f || why == "heat") Add("Hoses, coolant, thermostat", 265f, true, 45f, () => Care.Fill());
            if (sim.Flat > .05f || sim.Leaking || !spare) Add("New tire", 139f, sim.Flat > .05f || sim.Leaking, 25f, () => { car.Sim.FixTires(); spare = true; }); if (sim.Damage > .08f) Add(sim.Disabled ? "Straighten it enough to drive" : "Body work", sim.Disabled ? 780f : 120f + 900f * sim.Damage, sim.Disabled, 70f, () => car.Sim.Patch(1f));
            if (Care.Oil < .7f && why != "oil") Add("Oil change", 69f, false, 20f, () => Care.AddOil(1f)); if (car.OutOfGas) Add("Five gallons", 5f * car.Shop.StationOf(shop).Price(Fuel.Regular), true, 5f, () => car.Trip.Gift(5f)); Now = Stage.Garage;
        }
        public float Bill { get { float t = 0f; foreach (var j in Jobs) if (j.On) t += j.Price; return t; } }
        void Pay()
        {
            float bill = Bill, minutes = 10f; foreach (var j in Jobs) if (j.On) { j.Do(); minutes += j.Minutes; } Charge(bill, "the garage"); car.Trip.Wait(minutes * .5f); Now = Stage.None; told = false; car.TestHazards(false); Play(ArcadeSounds.Count, .5f); car.PlaceOnLot(Shop, null); car.Flash("Back on the road", 3f);
        }
        /// <summary>Takes the money, or finds it: whoever is waiting for you sends what's missing.</summary>
        void Charge(float dollars, string what)
        {
            float missing = Mathf.Ceil(dollars - Money); if (missing > 0f) { OwedTo = car.Trip.Task != null ? car.Trip.Task.who : "Jess"; Owed += missing; car.Trip.Earn(missing); string line = $"Sent you ${missing:0} for {what}. We are going to talk about this."; if (car.Phone != null && !car.IsBike) car.Phone.Alert(OwedTo, line); else car.Flash(OwedTo + ": " + line, 6f); }
            car.Trip.Earn(-dollars);
        }

        // ---- what you hear and are told, once each
        void Words()
        {
            void Once(string id, bool when, string line) { if (when && said.Add(id)) car.Flash(line, 5f); }
            Once("knock", Care.Knock > .35f, $"That rattle is the engine pinging. It wanted {Care.Needs}"); Once("lean", Care.Rough > .15f && Care.Ethanol > .22f && !Care.Flex, "It's stumbling. That was E85, and this isn't a flex-fuel car"); Once("diesel", Care.Diesel > .05f && Care.Rough > .15f, "White smoke, no power. That was the diesel handle"); Once("hot", Care.Temp > .92f && Care.Dead == "", "The needle's in the red. Ease off, or pull over and let it cool");
            Once("oil", Care.Oil < .2f, "The little red oil can. It wants a quart"); Once("tire", car.Sim.Leaking && car.Sim.Flat > .06f && car.Sim.Flat < .5f, "It's pulling to one side. One of the tires is going down"); Once("dead", Care.Dead != "", "The engine's quit. Get it to the shoulder while it rolls");
        }
        void Ping()
        {
            float want = Care.Knock * .22f + (Care.Dead == "" ? Care.Rough * .10f : 0f); if (ping == null) { if (want <= .01f) return; ping = gameObject.AddComponent<AudioSource>(); ping.loop = true; ping.spatialBlend = 0f; const int hz = 22050; var d = new float[hz]; var r = new System.Random(6); for (int q = 0; q < 26; q++) { int at = (int)(q * hz / 26f + r.Next(260)); float f = 2900f + r.Next(900), loud = .4f + .6f * (float)r.NextDouble(); for (int i = 0; i < 700; i++) d[(at + i) % hz] += Mathf.Sin(2f * Mathf.PI * f * i / hz) * Mathf.Exp(-i / 90f) * loud * .5f; } ping.clip = AudioClip.Create("Knock", hz, 1, hz, false); ping.clip.SetData(d, 0); ping.volume = 0f; ping.Play(); }
            ping.volume = Mathf.MoveTowards(ping.volume, car.OnFoot ? 0f : want, Time.deltaTime * .8f);
        }
        AudioSource bell; void Play(AudioClip c, float v) { if (bell == null) { bell = gameObject.AddComponent<AudioSource>(); bell.spatialBlend = 0f; bell.playOnAwake = false; } bell.PlayOneShot(c, v); }

        /// <summary>[set <coolant|oil|wear|temp|dead> <v> | pour <fuel> <gallons> | nail | pick <n> | ok]</summary>
        public string Test(string[] a)
        {
            float F(int i) => a.Length > i && float.TryParse(a[i], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v) ? v : 0f; string w = a.Length > 2 ? a[2] : ""; if (Care == null) return "not driving"; if (w == "set") Care.Set(a[3], F(4)); else if (w == "pour") Care.Pour((Fuel)Enum.Parse(typeof(Fuel), a[3], true), F(4), car.Trip.Gallons); else if (w == "nail") car.Sim.Puncture(F(3) > 0f ? F(3) : 150f); else if (w == "pick") testPick = (int)F(3) - 1; else if (w == "ok") testOk = true; else if (w == "again") Begin();
            string s = Care.Status() + $"\nstage={Now} stuck={(Stuck == "" ? "-" : Stuck)} lights=[{string.Join(", ", Lights.ConvertAll(l => l.text))}] flat={car.Sim.Flat:F2} owed={Owed:0} trunk=[{string.Join(", ", car.Trip.Trunk)}]"; if (Now == Stage.Choose) for (int i = 0; i < Options.Count; i++) s += $"\n {i + 1} {Options[i].What} | {Options[i].Detail} | {Options[i].Price}"; if (Now == Stage.Garage) for (int i = 0; i < Jobs.Count; i++) s += $"\n {i + 1} [{(Jobs[i].On ? "x" : " ")}] {Jobs[i].What} ${Jobs[i].Price:0}{(Jobs[i].Must ? " (must)" : "")}"; return s;
        }
    }
}
