using SurviveI95.Sim;
using SurviveI95.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SurviveI95.Game
{
    /// <summary>
    /// Stopping for gas (10.5d), for every driver: hold F beside a pump to fill up, 1-4 for something from the counter while
    /// you're stopped on the lot. The station's own tanks carry over from run to run, so a tanker you delivered makes gas
    /// cheaper the next time anyone stops.
    /// </summary>
    public class GasStop : MonoBehaviour
    {
        PlayerCar car; AudioSource pumpSound;
        public GasStation Station { get; private set; }
        /// <summary>The station the car is stopped at, or null, and the pump beside it.</summary>
        public RouteSite Here { get; private set; } public LotBay Pump { get; private set; }
        public bool Pumping { get; private set; }
        /// <summary>This stop's gas so far.</summary>
        public float Gallons { get; private set; } public float Dollars { get; private set; }
        public string Buying { get; private set; } public float BuyLeft { get; private set; }
        /// <summary>Tests: the nozzle held down.</summary>
        [System.NonSerialized] public bool TestPump;
        const string Key = "gatorGasStock"; int buying = -1;

        void Awake() { car = GetComponent<PlayerCar>(); Station = new GasStation(PlayerPrefs.GetFloat(Key, GasStation.Opening)); }
        public void Save() { PlayerPrefs.SetFloat(Key, Station.Stock); }
        /// <summary>A new run: the evening's customers have been through.</summary>
        public void NewDay() { Station.Sell(900f); Save(); }

        public float Price => Station.Price(Pump != null && Pump.Diesel);

        void Update()
        {
            var sim = car.Sim; bool stopped = Mathf.Abs(sim.Speed) < .3f && !sim.Disabled && !sim.Down;
            var site = sim.Site != null && sim.Site.IsStation && stopped && !car.InMenu ? sim.Site : null;
            if (site != Here) { Here = site; Gallons = Dollars = 0f; if (site == null && buying >= 0) { buying = -1; Buying = null; } }
            Pump = Here != null ? GasStation.PumpAt(sim) : null;
            if (Here == null || Time.timeScale <= 0f) { Pumping = false; Sound(false); return; }
            var k = Keyboard.current; var pad = Gamepad.current; if (car.PhoneHasButtons) pad = null;
            bool hold = TestPump || k != null && k.fKey.isPressed || pad != null && pad.buttonWest.isPressed;
            bool was = Pumping; Pumping = false;
            if (Pump != null && hold && buying < 0)
            {
                float g = GasStation.Flow(Pump.Diesel) * Time.deltaTime, before = car.Trip.Gallons; float price = Price;
                Pumping = car.Trip.Fill(g, price); g = car.Trip.Gallons - before; Gallons += g; if (!car.Trip.CompanyFuel) Dollars += g * price; Station.Sell(g);
            }
            if (was && !Pumping) Save();
            Sound(Pumping);
            // The counter: it takes a moment to walk in and back.
            if (buying >= 0) { BuyLeft -= Time.deltaTime; if (BuyLeft <= 0f) Bought(); return; }
            if (k == null || car.PhoneTakesNumbers) return;
            // With a load to drop here, the number keys are still the counter's; there's only one place to put the hose.
            int d = k.digit1Key.wasPressedThisFrame ? 0 : k.digit2Key.wasPressedThisFrame ? 1 : k.digit3Key.wasPressedThisFrame ? 2 : k.digit4Key.wasPressedThisFrame ? 3 : -1;
            if (d >= 0 && !(car.Haul.On && car.Haul.Run.Now == HaulRun.Stage.Board)) Buy(d);
        }

        public void Buy(int i)
        {
            if (Here == null || buying >= 0 || i < 0 || i >= GasStation.Shelf.Length) return; var it = GasStation.Shelf[i];
            if (car.Trip.Money < it.Price) { car.Flash("Not enough money for that", 2f); return; }
            buying = i; Buying = it.Name; BuyLeft = 5f; car.Held = true;
        }

        void Bought()
        {
            var it = GasStation.Shelf[buying]; buying = -1; Buying = null; car.Held = false; car.Trip.Earn(-it.Price);
            if (it.Id == "tape") { car.Sim.Patch(.35f); car.Flash("Patched up. It'll hold.", 2.5f); return; }
            var mind = car.Life != null ? car.Life.Mind : null; bool right = mind != null && mind.Treat(it.Id);
            car.Flash(it.Name + (right ? ". Exactly what was needed." : it.Id == "smokes" ? ". For somebody else, then." : ". Better."), 2.5f);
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

        public string Status() => System.FormattableString.Invariant($"at={(Here != null ? Here.Row.id : "-")} pump={(Pump != null ? Pump.Name : "-")} price={Price:F2} stock={Station.Stock:F0} gal={Gallons:F2} dollars={Dollars:F2} buying={Buying} tank={car.Trip.Gallons:F1}/{car.Trip.TankGal:F0} money={car.Trip.Money:F2}");
    }
}
