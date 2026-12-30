using System.Collections.Generic;
using SurviveI95.Sim;
using SurviveI95.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SurviveI95.Game
{
    /// <summary>
    /// Stopping for gas (10.5d), for every driver: Enter to get out, then hold F at the pump to fill up yourself, or walk in
    /// (10.8, GasStop.Foot.cs). Each station's own tanks carry over from run to run, so a
    /// tanker you delivered makes gas cheaper there the next time anyone stops. A card in the pump is easy, but some pumps
    /// have a skimmer in them; paying at the counter is safe and a little cheaper.
    /// </summary>
    public partial class GasStop : MonoBehaviour
    {
        PlayerCar car; AudioSource pumpSound; readonly Dictionary<RouteSite, GasStation> stations = new Dictionary<RouteSite, GasStation>();
        /// <summary>The station you're at, or the last one.</summary>
        public GasStation Station { get; private set; } = new GasStation();
        /// <summary>The station the car is stopped at, or null, and the pump beside it.</summary>
        public RouteSite Here { get; private set; } public LotBay Pump { get; private set; }
        public bool Pumping { get; private set; }
        /// <summary>This stop's gas so far.</summary>
        public float Gallons { get; private set; } public float Dollars { get; private set; }
        /// <summary>When gas last ran: the nozzle stays in a moment after.</summary>
        public float PumpedAt { get; private set; } = -99f;
        /// <summary>Tests: the nozzle held down.</summary>
        [System.NonSerialized] public bool TestPump;

        static string Key(RouteSite site) => site.Row.id == "ives_gas" ? "gatorGasStock" : "gasStock_" + site.Row.id;
        void Awake() { car = GetComponent<PlayerCar>(); gameObject.AddComponent<StoreSound>(); Shelf = gameObject.AddComponent<ShelfView>(); Scratch = gameObject.AddComponent<ScratchView>(); Wild = gameObject.AddComponent<Wildlife>(); Trouble = gameObject.AddComponent<Scuffle>(); Body = gameObject.AddComponent<WalkBody>(); Body.DoorSound = shut => Play(shut ? DoorThud : DoorClick, shut ? .7f : .5f); }
        /// <summary>Whoever is looking for a fight, or a dollar.</summary>
        public Scuffle Trouble { get; private set; }
        /// <summary>The clerk has something to say to the whole store.</summary>
        public void Shout(string on) => Clerk(on);
        /// <summary>The animals round here.</summary>
        public Wildlife Wild { get; private set; }
        /// <summary>Your own body, out of the car.</summary>
        public WalkBody Body { get; private set; }
        /// <summary>What you point at, carry and lay on the counter in the store.</summary>
        public ShelfView Shelf { get; private set; }
        public GasStation StationOf(RouteSite site)
        {
            if (!stations.TryGetValue(site, out var s)) stations[site] = s = new GasStation(PlayerPrefs.GetFloat(Key(site), GasStation.Opening), site.Row.markup);
            return s;
        }
        public void Save() { foreach (var kv in stations) PlayerPrefs.SetFloat(Key(kv.Key), kv.Value.Stock); }

        /// <summary>A new run: the evening's customers have been through, and maybe somebody with a skimmer.</summary>
        public void NewDay()
        {
            StopWalking(); banned.Clear(); skimmed = null; bankAt = -1f;
            if (car.Path == null) return; var pumps = new List<LotBay>();
            foreach (var site in car.Path.Sites) if (site.IsStation) { StationOf(site).Sell(900f); foreach (var b in site.Bays) if (b.Kind == BayKind.Pump && !b.Diesel) pumps.Add(b); }
            // On a third of runs, one pump on one side of one island somewhere. A game number: real ones are rarer still.
            if (pumps.Count > 0 && Random.value < .34f) skimmed = pumps[Random.Range(0, pumps.Count)];
            Save();
        }

        // ---- the skimmer: a reader somebody hid in the pump copies your card
        LotBay skimmed; float bankAt = -1f;
        /// <summary>The seal on this pump's card reader has been broken.</summary>
        public bool Tampered(LotBay pump) => pump != null && pump == skimmed;
        void Bank()
        {
            if (bankAt < 0f || Time.time < bankAt || car.Trip == null || car.Trip.Arrived || car.OnFoot) return; bankAt = -1f;
            float took = Mathf.Round(Mathf.Min(car.Trip.Money * .6f, Random.Range(140f, 320f))); if (took < 5f) return;
            car.Trip.Earn(-took); string line = $"Did you just spend ${took:0} at an electronics store in Hialeah? We've locked your card. Refunds take ten days.";
            if (car.Phone != null && !car.IsBike) car.Phone.Alert("Your bank", line); else car.Flash("Your bank: " + line, 7f);
        }

        /// <summary>The button you've pressed on the pump, and which ones this pump has. The diesel handle is right there beside them, as it is.</summary>
        public Fuel Grade { get; private set; } = Fuel.Regular;
        public List<Fuel> Grades { get { var l = new List<Fuel>(); if (Pump == null || Pump.Diesel) return l; l.Add(Fuel.Regular); l.Add(Fuel.Plus); l.Add(Fuel.Premium); if (Here != null && Here.Row.e85) l.Add(Fuel.E85); l.Add(Fuel.Diesel); return l; } }
        /// <summary>What you pay a gallon: less at the counter than with a card at the pump.</summary>
        public float Price => Station.Price(Pump != null && Pump.Diesel ? Fuel.Diesel : Grade) - (Visit != null && Visit.GasInside ? GasStation.CashOff : 0f);

        void Update()
        {
            var sim = car.Sim; bool stopped = Mathf.Abs(sim.Speed) < .3f && !sim.Disabled && !sim.Down;
            var site = sim.Site != null && sim.Site.IsStation && stopped && !car.InMenu ? sim.Site : null;
            if (site != Here) { if (Here != null && site == null) StopWalking(); Here = site; Gallons = Dollars = 0f; Grade = Fuel.Regular; Visit = site != null ? new StoreVisit(site.Row.shelf) : null; ringing = false; if (site != null) Station = StationOf(site); }
            Pump = Here != null ? GasStation.PumpAt(sim) : null;
            if (Time.timeScale > 0f && !car.InMenu) Bank();
            if (Here == null || Time.timeScale <= 0f) { Pumping = false; Sound(false); return; }
            var k = Keyboard.current; var pad = Gamepad.current; if (car.PhoneHasButtons) pad = null;
            bool hold = TestPump || k != null && k.fKey.isPressed || pad != null && pad.buttonWest.isPressed;
            bool was = Pumping; Pumping = false;
            if (Pump != null && hold && (Me != null && !Me.Indoors || TestPump) && !banned.Contains(Here) && AtPump)
            {
                float g = GasStation.Flow(Pump.Diesel) * Time.deltaTime, before = car.Trip.Gallons; float price = Price;
                Pumping = car.Trip.Fill(g, price, Pump.Diesel ? Fuel.Diesel : Grade); g = car.Trip.Gallons - before; Gallons += g; if (!car.Trip.CompanyFuel) Dollars += g * price; Station.Sell(g); if (Gallons > .5f) Visit.Customer = true; PumpedAt = Time.time;
                if (Tampered(Pump) && !Visit.GasInside && !car.Trip.CompanyFuel && Gallons > .3f && bankAt < 0f) bankAt = Time.time + Random.Range(150f, 330f);
            }
            if (was && !Pumping) Save();
            Sound(Pumping);
            if (Me != null) { Walk(k, pad); return; }
            bool busy = car.Haul.On && (car.Haul.Ready || car.Haul.Run == null || car.Haul.Run.Now != HaulRun.Stage.Driving);
            bool enter = k != null && (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame) || pad != null && pad.leftShoulder.wasPressedThisFrame;
            if (enter && !busy && !car.TalkingToOfficer) { GetOut(); return; }
        }

        /// <summary>Something eaten, drunk, smoked or taped on, and what to say about it.</summary>
        string Use(string what, string name, float strength)
        {
            if (what == "water") what = "snack"; if (what == "tape") { car.Sim.Patch(.35f); return "Patched up. It'll hold."; }
            var mind = car.Life != null ? car.Life.Mind : null; bool right = mind != null && mind.Treat(what, strength);
            return name + (right ? strength >= 1f ? ". Exactly what was needed." : ". That helps." : what == "smokes" ? ". For somebody else, then." : ". Better.");
        }

        void Sound(bool on)
        {
            if (pumpSound == null)
            {
                if (!on) return;
                const int hz = 22050; var data = new float[hz]; var rng = new System.Random(4); float low = 0f;
                for (int i = 0; i < hz; i++) { low += ((float)rng.NextDouble() * 2f - 1f - low) * .12f; data[i] = .25f * low + .05f * Mathf.Sin(2f * Mathf.PI * 60f * i / hz) + .03f * Mathf.Sin(2f * Mathf.PI * 120f * i / hz); }
                var clip = AudioClip.Create("Pump", hz, 1, hz, false); clip.SetData(data, 0);
                pumpSound = gameObject.AddComponent<AudioSource>(); pumpSound.clip = clip; pumpSound.loop = true; pumpSound.spatialBlend = 0f; pumpSound.volume = .5f; pumpSound.playOnAwake = false;
            }
            if (on != pumpSound.isPlaying) { if (on) pumpSound.Play(); else pumpSound.Stop(); }
        }

        public string Status() => System.FormattableString.Invariant($"at={(Here != null ? Here.Row.id : "-")} pump={(Pump != null ? Pump.Name : "-")} price={Price:F2} stock={Station.Stock:F0} gal={Gallons:F2} dollars={Dollars:F2} tank={car.Trip.Gallons:F1}/{car.Trip.TankGal:F0} money={car.Trip.Money:F2} skimmer={(skimmed != null ? car.Path.Sites.Find(x => x.Bays.Contains(skimmed)).Row.id + " " + skimmed.Name : "none")} bank={(bankAt > 0f ? bankAt - Time.time : -1f):F0}");
    }
}
