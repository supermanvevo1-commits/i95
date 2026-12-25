using UnityEngine;

namespace SurviveI95.Sim
{
    public enum OffenseKind { Speeding, DangerousSpeed, MoveOver, Phone, LeftLane, LaneSplit, Theft }

    /// <summary>One thing a driver did that Florida law has a price for (8.1).</summary>
    public class Offense
    {
        public OffenseKind Kind;
        /// <summary>The traffic car that did it, or 0 for the player.</summary>
        public int CarId;
        /// <summary>Where on the road, when (sim seconds), and for how long.</summary>
        public float S, At, Seconds;
        /// <summary>The speed held and the posted limit there.</summary>
        public float Mph, Limit;
        /// <summary>Lane splitting: how much faster than the cars on each side, mph.</summary>
        public float FasterBy;
        public bool WorkZone, Workers;
        /// <summary>How they knew, if not by seeing it themselves (8.4).</summary>
        public Tip From;
        /// <summary>Already dealt with at a stop (8.5).</summary>
        public bool Cited;
        /// <summary>Whole mph over the limit, as a radar shows it.</summary>
        public int Over => Mathf.FloorToInt(Mph - Limit + .05f);
    }

    /// <summary>What it costs: the total to pay (for a crime, the most the fine can be), points, and whether it means court.</summary>
    /// Days: the longest jail term for a crime, 30 if not given.
    public struct Charge { public string What; public int Dollars, Points, Days; public bool Court, Crime; }

    /// <summary>
    /// Florida's prices (8.1). Base fines are in s. 318.18 and points in s. 322.27; the totals here are what Miami-Dade's clerk
    /// charges with court costs in, and Broward uses them too until a current Broward list is found. Fines double in a work
    /// zone only while workers are there. 50 over is a crime (s. 316.1922), and so is 100 mph when it threatens others.
    /// </summary>
    public static class FloridaLaw
    {
        const int CourtCosts = 119, NonMoving = 129, Moving = 179, MoveOverTotal = 149;
        public const int TicketOver = 6, CourtOver = 30, CrimeOver = 50, CrimeMph = 100;

        /// <summary>One line for the arrival card: the worst thing they did, what it would cost, and how many more there were.</summary>
        public static string Summary(System.Collections.Generic.IList<Offense> did, int phoneTicketsBefore, out float dollars)
        {
            dollars = 0f;
            Charge worst = default; bool any = false; int cited = 0;
            foreach (var o in did)
            {
                if (o.Cited) { cited++; continue; }
                var c = Of(o, phoneTicketsBefore);
                if (!any || c.Crime && !worst.Crime || c.Crime == worst.Crime && c.Dollars > worst.Dollars) { worst = c; any = true; }
            }
            if (!any) return "Nothing to write you up for";
            dollars = worst.Dollars;
            string points = worst.Points == 0 ? "no points" : worst.Points + " points";
            string line = worst.What + (worst.Crime ? $": a crime, up to ${worst.Dollars} and {(worst.Days > 0 ? worst.Days : 30)} days in jail" : worst.Court ? $": court, about ${worst.Dollars} and {points}" : $": ${worst.Dollars}, {points}");
            return did.Count - cited > 1 ? $"{line}  +{did.Count - cited - 1} more" : line;
        }

        static int BaseFine(int over) => over >= 30 ? 250 : over >= 20 ? 175 : over >= 15 ? 150 : over >= 10 ? 100 : 25;

        /// <summary>phoneTicketsBefore: convictions for texting in the last five years; the first one is cheap and carries no points.</summary>
        public static Charge Of(Offense o, int phoneTicketsBefore = 0)
        {
            switch (o.Kind)
            {
                case OffenseKind.Speeding:
                    if (o.Over < TicketOver) return new Charge { What = "a warning" };
                    return new Charge
                    {
                        What = $"{o.Mph:0} in a {o.Limit:0}" + (o.Workers ? " by road workers" : ""),
                        Dollars = BaseFine(o.Over) * (o.Workers ? 2 : 1) + CourtCosts, Points = o.Over > 15 ? 4 : 3, Court = o.Over >= CourtOver
                    };
                case OffenseKind.DangerousSpeed: return new Charge { What = $"{o.Mph:0} in a {o.Limit:0}", Dollars = 500, Court = true, Crime = true };
                case OffenseKind.MoveOver: return new Charge { What = "Not moving over", Dollars = MoveOverTotal, Points = 3 };
                case OffenseKind.Phone:
                    bool dear = o.Workers || phoneTicketsBefore > 0;
                    return new Charge { What = "Texting", Dollars = dear ? Moving : NonMoving, Points = dear ? 3 : 0 };
                case OffenseKind.LeftLane: return new Charge { What = "Blocking the left lane", Dollars = Moving, Points = 3 };
                // Under $100 is petit theft, a second-degree misdemeanor: up to 60 days and $500 (ss. 812.014, 775.082, 775.083).
                case OffenseKind.Theft: return new Charge { What = "Shoplifting", Dollars = 500, Days = 60, Court = true, Crime = true };
                default: return new Charge { What = "Lane splitting", Dollars = Moving, Points = 3 };
            }
        }
    }
}
