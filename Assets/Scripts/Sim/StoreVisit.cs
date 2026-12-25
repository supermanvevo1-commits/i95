using System.Collections.Generic;
using SurviveI95.World;

namespace SurviveI95.Sim
{
    /// <summary>
    /// One stop at a gas station's store on foot (10.8): what you've picked up, what you've paid for, the restroom key, and
    /// what happens if you walk out without paying. Nothing works until you're back in the car, where you eat and drink it.
    /// </summary>
    public class StoreVisit
    {
        public struct Good { public string Name, Does, What; public float Price, Strength; public SpotKind At; }
        /// <summary>What: how it works on the driver (DriverMind.Treat), or "tape" or "ticket". Strength: 1 is a proper meal or a real coffee.</summary>
        public static readonly Good[] Goods =
        {
            new Good { At = SpotKind.Coffee, Name = "Coffee", What = "coffee", Strength = 1f, Price = 2.49f, Does = "Keeps a tired driver up" },
            new Good { At = SpotKind.Coffee, Name = "Cafecito", What = "coffee", Strength = 1.3f, Price = 1.75f, Does = "Small, sweet and very strong" },
            new Good { At = SpotKind.HotFood, Name = "Hot dog and chips", What = "snack", Strength = 1f, Price = 6.49f, Does = "A meal, more or less" },
            new Good { At = SpotKind.HotFood, Name = "Cuban sandwich", What = "snack", Strength = 1.4f, Price = 9.49f, Does = "Pressed. Worth the stop" },
            new Good { At = SpotKind.Cooler, Name = "Energy drink", What = "coffee", Strength = 1.2f, Price = 3.99f, Does = "Awake, for better or worse" },
            new Good { At = SpotKind.Cooler, Name = "Cold soda", What = "snack", Strength = .5f, Price = 2.79f, Does = "Takes the edge off" },
            new Good { At = SpotKind.Cooler, Name = "Water", What = "snack", Strength = .3f, Price = 2.29f, Does = "It's Florida. Drink some" },
            new Good { At = SpotKind.Snacks, Name = "Bag of chips", What = "snack", Strength = .5f, Price = 2.99f, Does = "Something to do with your hands" },
            new Good { At = SpotKind.Snacks, Name = "Candy bar", What = "snack", Strength = .35f, Price = 2.19f, Does = "Better than nothing" },
            new Good { At = SpotKind.Auto, Name = "Duct tape and zip ties", What = "tape", Strength = 1f, Price = 24.99f, Does = "Patches the worst of the damage" },
            new Good { At = SpotKind.Counter, Name = "Cigarettes", What = "smokes", Strength = 1f, Price = 9.99f, Does = "Stops the shakes, for now" },
            new Good { At = SpotKind.Counter, Name = "Scratch-off ticket", What = "ticket", Strength = 1f, Price = 5f, Does = "One in four wins something" },
            new Good { At = SpotKind.Truck, Name = "Food truck plate", What = "snack", Strength = 1.6f, Price = 8.50f, Does = "Made while you wait" },
            new Good { At = SpotKind.Truck, Name = "Cold drink", What = "snack", Strength = .5f, Price = 2f, Does = "Out of the ice chest" }
        };

        /// <summary>Goods at one place in the store, by their place in Goods, in the order the number keys pick them.</summary>
        public static List<int> On(SpotKind spot) { var l = new List<int>(); for (int i = 0; i < Goods.Length; i++) if (Goods[i].At == spot) l.Add(i); return l; }

        /// <summary>In your hands, and in the bag (paid for, or walked out with).</summary>
        public readonly List<int> Hands = new List<int>(), Bag = new List<int>();
        public const int CanCarry = 6;
        /// <summary>You've spent something here, so you get the restroom key.</summary>
        public bool Customer;
        /// <summary>Paying for gas at the counter instead of putting a card in the pump.</summary>
        public bool GasInside;
        public float Spent { get; private set; } public float Stolen { get; private set; }

        public float Total { get { float t = 0f; foreach (int i in Hands) t += Goods[i].Price; return t; } }
        public bool Take(int good) { if (Hands.Count >= CanCarry || good < 0 || good >= Goods.Length) return false; Hands.Add(good); return true; }
        /// <summary>Puts the last thing you picked up back.</summary>
        public bool PutBack(out string name) { name = ""; if (Hands.Count == 0) return false; name = Goods[Hands[Hands.Count - 1]].Name; Hands.RemoveAt(Hands.Count - 1); return true; }

        /// <summary>At the food truck you pay first. False if there isn't the money.</summary>
        public bool PayAtTruck(int good, float money) { if (Goods[good].Price > money + .001f) return false; Bag.Add(good); Spent += Goods[good].Price; return true; }

        /// <summary>Pays for what's in your hands. False if there isn't the money.</summary>
        public bool Pay(float money, out float cost)
        {
            cost = Total; if (Hands.Count == 0 || cost > money + .001f) return false;
            Bag.AddRange(Hands); Hands.Clear(); Spent += cost; Customer = true; return true;
        }

        /// <summary>Out of the door with things you haven't paid for. Returns what they were worth.</summary>
        public float WalkOut() { float worth = Total; if (Hands.Count == 0) return 0f; Bag.AddRange(Hands); Hands.Clear(); Stolen += worth; return worth; }

        /// <summary>What a $5 ticket pays. Game numbers shaped like a real one: about one in four wins, most of those just get
        /// their money back or a little more, and over time it pays out well under what it takes in.</summary>
        public static int Scratch(double roll)
        {
            int[] pays = { 500, 100, 50, 20, 10, 5 }; double[] odds = { .0004, .003, .012, .035, .08, .12 }; double at = 0;
            for (int i = 0; i < pays.Length; i++) { at += odds[i]; if (roll < at) return pays[i]; }
            return 0;
        }
    }
}
