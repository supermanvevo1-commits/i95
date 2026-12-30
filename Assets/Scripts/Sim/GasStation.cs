using System;
using SurviveI95.World;
using UnityEngine;

namespace SurviveI95.Sim
{
    /// <summary>
    /// A gas station's till and tanks (10.5d). Every driver can stop here. The less fuel is left in its underground tanks, the
    /// more it charges; a tanker load fills them and brings the price down, for whoever stops next, on any run.
    /// </summary>
    public class GasStation
    {
        /// <summary>Florida's averages: regular $3.31 (AAA, 14 Dec 2026; 3.27 a week later), diesel $5.00 (23 Dec 2026).</summary>
        public const float Regular = 3.31f, DieselPrice = 5.00f, Capacity = 12000f, Opening = 4200f, Reserve = 600f;
        public float Stock { get; private set; } = Opening;

        public GasStation() { }
        public GasStation(float stock, float markup = 0f) { Stock = Mathf.Clamp(stock, Reserve, Capacity); Markup = markup; }
        /// <summary>What this station asks over the average: dear by the airport and downtown, cheaper where another one is close.</summary>
        public readonly float Markup;
        /// <summary>Paying at the counter in cash is cheaper by this much a gallon.</summary>
        public const float CashOff = .10f;

        /// <summary>Dollars a gallon: the state average with the tanks half full or better, up to 60 cents more as they run dry.</summary>
        public float Price(bool diesel)
        {
            float low = Mathf.Clamp01((Capacity * .5f - Stock) / (Capacity * .5f - Reserve));
            return Mathf.Round(((diesel ? DieselPrice : Regular) + Markup + .6f * low - .08f * Mathf.InverseLerp(Capacity * .5f, Capacity, Stock)) * 100f) / 100f - .001f;
        }

        /// <summary>What each kind costs here: plus and premium over regular by what Florida stations add, E85 under it (it takes you less far).</summary>
        public float Price(Fuel f) => f == Fuel.Diesel ? Price(true) : Price(false) + (f == Fuel.Plus ? .45f : f == Fuel.Premium ? .85f : f == Fuel.E85 ? -.60f : 0f);

        public void Deliver(float gallons) => Stock = Mathf.Min(Capacity, Stock + gallons);
        /// <summary>A day's customers between runs (a busy station sells a few thousand gallons a day; this is one evening).</summary>
        public void Sell(float gallons) => Stock = Mathf.Max(Reserve, Stock - gallons);

        /// <summary>Gallons a second at the pump. Real pumps give at most 10 a minute (a federal rule) and truck pumps several
        /// times that; both run eight times as fast here.</summary>
        public static float Flow(bool diesel) => diesel ? 5f : 1.33f;

        /// <summary>The bay the car is stopped at, or null: anywhere beside a pump, facing either way.</summary>
        public static LotBay PumpAt(DriveSim car)
        {
            if (!car.InLot || !car.Site.IsStation || Mathf.Abs(car.Speed) > .15f) return null;
            LotBay best = null; float off = 99f;
            foreach (var b in car.Site.Bays)
            {
                if (b.Kind != BayKind.Pump) continue; var f = car.FitTo(b); if (!f.Good) continue;
                // A truck needs the high diesel pump, a car the others.
                if (b.Diesel != (car.Car.engine == "diesel" && car.Rig != null)) continue;
                float d = Mathf.Abs(f.Gap) + Mathf.Abs(f.Side); if (d < off) { off = d; best = b; }
            }
            return best;
        }
    }
}
