using System;
using System.Collections.Generic;
using SurviveI95.World;
using UnityEngine;

namespace SurviveI95.Sim
{
    /// <summary>
    /// One stop at a gas station's store on foot (10.8): what's in your basket, what the clerk has rung up, what you've paid for,
    /// the restroom key, and what happens if you walk out without paying. Things to eat and drink work once you're back in the
    /// car; the rest goes in the trunk (Trip.Trunk), for an errand or a breakdown.
    /// Everything for sale is in Data/goods.json, written by Tools/art/goods_list.py.
    /// </summary>
    public class StoreVisit
    {
        /// <summary>What: how it works on the driver (DriverMind.Treat), or "tape", "ticket", "keep" and so on (goods_list.py). Strength: 1 is a proper
        /// meal or a real coffee. Section: the shelf it stands on. Sheet, cell, shape and size: how it looks. Age: they card you for it.</summary>
        [Serializable] public class Good
        {
            public string id, name, does, what, section, sheet, shape; public float price, strength, w, h, d; public int cell, age;
            public string Name => name; public string Does => does; public string What => what; public float Price => price; public float Strength => strength;
            /// <summary>Handed to you with a number key; everything else you take off a shelf yourself.</summary>
            public bool Asked => section == "coffee" || section == "hot" || section == "truck" || section == "counter";
            public bool Eaten => what == "coffee" || what == "snack" || what == "smokes" || what == "water";
        }
        [Serializable] class File { public Good[] goods; }
        static Good[] goods;
        /// <summary>Read once, on the main thread, before anything else asks.</summary>
        public static Good[] Goods { get { if (goods == null) { var f = Resources.Load<TextAsset>("Data/goods"); goods = f != null ? JsonUtility.FromJson<File>(f.text).goods : new Good[0]; } return goods; } }
        public static int IndexOf(string id) => Array.FindIndex(Goods, g => g.id == id);
        /// <summary>Goods on one kind of shelf, by their place in Goods.</summary>
        public static List<int> In(string section) { var l = new List<int>(); for (int i = 0; i < Goods.Length; i++) if (Goods[i].section == section) l.Add(i); return l; }
        /// <summary>What you ask for at one place in the store, in the order the number keys pick them.</summary>
        public static List<int> On(SpotKind spot) => spot == SpotKind.Coffee ? In("coffee") : spot == SpotKind.HotFood ? In("hot") : spot == SpotKind.Truck ? In("truck") : spot == SpotKind.Counter ? In("counter") : new List<int>();

        /// <summary>What this store asks, against an ordinary one: 1.5 is a tourist trap.</summary>
        public readonly float Dear;
        public StoreVisit(float dear = 1f) { Dear = dear <= 0f ? 1f : dear; }
        /// <summary>A shelf price here, ending in 9 as they do. A lottery ticket is what's printed on it.</summary>
        public static float PriceAt(int good, float dear) { var g = Goods[good]; if (g.what == "ticket" || Mathf.Approximately(dear, 1f) || dear <= 0f) return g.price; return Mathf.Max(.49f, Mathf.Round(g.price * dear * 10f) / 10f - .01f); }
        public float PriceOf(int good) => PriceAt(good, Goods[good].section == "truck" ? 1f : Dear);

        /// <summary>In your basket; on the counter; rung up; and in the bag (paid for, or walked out with).</summary>
        public readonly List<int> Hands = new List<int>(), Mat = new List<int>(), Rung = new List<int>(), Bag = new List<int>();
        public const int CanCarry = 12;
        /// <summary>You've spent something here, so you get the restroom key.</summary>
        public bool Customer;
        /// <summary>They've seen your ID.</summary>
        public bool Carded;
        /// <summary>Paying for gas at the counter instead of putting a card in the pump.</summary>
        public bool GasInside;
        public float Spent { get; private set; } public float Stolen { get; private set; }

        float Sum(List<int> l) { float t = 0f; foreach (int i in l) t += PriceOf(i); return t; }
        /// <summary>What's in the basket and on the counter, and what's rung up so far.</summary>
        public float Total => Sum(Hands) + Sum(Mat) + Sum(Rung); public float RungUp => Sum(Rung);
        public bool Take(int good) { if (Hands.Count + Mat.Count + Rung.Count >= CanCarry || good < 0 || good >= Goods.Length) return false; Hands.Add(good); return true; }
        /// <summary>Puts the last thing you picked up back.</summary>
        public bool PutBack(out int good)
        {
            var from = Hands.Count > 0 ? Hands : Mat.Count > 0 ? Mat : Rung; good = -1; if (from.Count == 0) return false; good = from[from.Count - 1]; from.RemoveAt(from.Count - 1); return true;
        }

        /// <summary>The next thing out of the basket and onto the counter; and the next one the clerk has put over the scanner.</summary>
        public int Put() { if (Hands.Count == 0) return -1; int g = Hands[0]; Hands.RemoveAt(0); Mat.Add(g); return g; }
        public int Ring() { if (Mat.Count == 0) return -1; int g = Mat[0]; Mat.RemoveAt(0); Rung.Add(g); return g; }
        /// <summary>You walked away from the counter: back in the basket.</summary>
        public void Unring() { Hands.InsertRange(0, Mat); Mat.Clear(); Hands.InsertRange(0, Rung); Rung.Clear(); }

        /// <summary>At the food truck you pay first. False if there isn't the money.</summary>
        public bool PayAtTruck(int good, float money) { float p = PriceOf(good); if (p > money + .001f) return false; Bag.Add(good); Spent += p; return true; }

        /// <summary>Pays for what's rung up. False if there isn't the money.</summary>
        public bool Pay(float money, out float cost)
        {
            cost = RungUp; if (Rung.Count == 0 || cost > money + .001f) return false;
            Bag.AddRange(Rung); Rung.Clear(); Spent += cost; Customer = true; return true;
        }

        /// <summary>Out of the door with things you haven't paid for. Returns what they were worth.</summary>
        public float WalkOut() { Unring(); float worth = Total; if (Hands.Count == 0) return 0f; Bag.AddRange(Hands); Hands.Clear(); Stolen += worth; return worth; }
    }

    /// <summary>
    /// Something you were asked to pick up on the way (2026-12-30): a text not long after you leave, a short list, and money back at the
    /// door with a little on top if you brought all of it. Data/errands.json.
    /// </summary>
    [Serializable] public class Errand
    {
        public string id, who, ask, thanks, sorry; public string[] drivers, items; public float tip;
        [NonSerialized] public bool Told; [NonSerialized] public int Outcome; // 1 brought it all, -1 didn't
        [Serializable] class File { public Errand[] errands; }
        public static Errand For(string driver, System.Random dice)
        {
            var f = Resources.Load<TextAsset>("Data/errands"); if (f == null) return null; var fit = new List<Errand>(); foreach (var e in JsonUtility.FromJson<File>(f.text).errands) if (Array.IndexOf(e.drivers, driver) >= 0) fit.Add(e);
            return fit.Count == 0 ? null : fit[dice.Next(fit.Count)];
        }
        /// <summary>How many of the list are in these (ids).</summary>
        public int Have(IEnumerable<string> trunk) { var left = new List<string>(trunk); int n = 0; foreach (var i in items) if (left.Remove(i)) n++; return n; }
        public float Worth { get { float t = 0f; foreach (var i in items) { int g = StoreVisit.IndexOf(i); if (g >= 0) t += StoreVisit.Goods[g].price; } return t; } }
        public string List { get { var l = new List<string>(); foreach (var i in items) { int g = StoreVisit.IndexOf(i); if (g >= 0) l.Add(StoreVisit.Goods[g].name); } return string.Join(", ", l); } }
    }
}
