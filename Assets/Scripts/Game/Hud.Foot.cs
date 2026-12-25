using System.Collections.Generic;
using SurviveI95.Sim;
using SurviveI95.World;
using UnityEngine;

namespace SurviveI95.Game
{
    /// <summary>On foot at a gas station (10.8): what's in reach and its keys, what's in your hands, and the pump.</summary>
    public partial class Hud
    {
        void DrawFoot()
        {
            var shop = car.Shop; var visit = shop.Visit; if (visit == null || shop.Me == null) return; float s = scale;
            if (shop.Away > 0f) { var keep = GUI.color; GUI.color = new Color(0f, 0f, 0f, .96f); GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), white); GUI.color = keep; Progress("RESTROOM", 1f - shop.Away / GasStop.RestroomTime, s); return; }
            Panel(new Rect(Screen.width / 2f - 2f * s, Screen.height / 2f - 2f * s, 4f * s, 4f * s), new Color(1f, 1f, 1f, .55f), 2f * s);

            // What you can do right here.
            var rows = new List<(string key, string what, string price)>(); string title = "", under = "";
            if (shop.Spot != null)
            {
                title = shop.Spot.Name; int n = 1;
                if (shop.Spot.Kind == SpotKind.Restroom) { rows.Add(("E", "Go in", "")); under = visit.Customer ? "" : "The key is for customers"; }
                foreach (int i in StoreVisit.On(shop.Spot.Kind)) { var g = StoreVisit.Goods[i]; rows.Add(((n++).ToString(), (g.What == "snack" && g.At == SpotKind.Truck && g.Price > 5f ? shop.Here.Row.dish : g.Name) + "  ·  " + g.Does, "$" + g.Price.ToString("0.00"))); }
                if (shop.Spot.Kind == SpotKind.Counter)
                {
                    if (shop.Pump != null && !car.Trip.CompanyFuel) rows.Add((n.ToString(), visit.GasInside ? "Gas: paying here" : "Pay for gas here  ·  10¢ a gallon less", "$" + (shop.Station.Price(shop.Pump.Diesel) - GasStation.CashOff).ToString("0.000")));
                    rows.Add(("E", visit.Hands.Count > 0 ? "Pay" : "Talk", visit.Hands.Count > 0 ? "$" + visit.Total.ToString("0.00") : ""));
                }
            }
            else if (shop.Talker != null && !(shop.Pump != null && shop.AtPump && shop.ByCar)) { title = shop.TalkerName.ToUpper(); rows.Add(("E", "Talk", "")); }
            else if (shop.ByCar && !shop.Me.Indoors)
            {
                title = car.Sim.IsBike ? "YOUR BIKE" : "YOUR CAR"; rows.Add(("ENTER", car.Sim.IsBike ? "Get on" : "Get in", ""));
            }
            if (shop.Pump != null && shop.AtPump && !shop.Me.Indoors)
            {
                bool company = car.Trip.CompanyFuel, full = car.Trip.FuelFraction > .998f; title = shop.Pump.Name;
                rows.Insert(0, ("F", shop.Banned ? "The pump is off" : full ? "Full" : shop.Pumping ? "Filling up" : visit.GasInside || company ? "Hold to fill up" : "Hold to fill up with your card", company ? $"{shop.Gallons:0.0} gal" : $"{shop.Gallons:0.0} gal  ${shop.Dollars:0.00}"));
                if (!company && !shop.Pump.Diesel) under = shop.Tampered(shop.Pump) ? "The seal on the card reader says VOID. Somebody has been in there." : "The seal on the card reader is whole";
            }
            if (rows.Count > 0)
            {
                float w = 620f * s, h = (54f + rows.Count * 32f + (under != "" ? 28f : 0f)) * s; var r = new Rect((Screen.width - w) / 2f, Screen.height - h - 178f * s, w, h); Panel(r, new Color(.05f, .06f, .07f, .82f), 12f * s);
                var left = new GUIStyle(small) { alignment = TextAnchor.MiddleLeft }; var right = new GUIStyle(small) { alignment = TextAnchor.MiddleRight }; float y = r.y + 10f * s;
                Text(new Rect(r.x, y, w, 26f * s), Spaced(title), small, Accent, false); y += 32f * s;
                foreach (var (key, what, price) in rows) { Text(new Rect(r.x + 20f * s, y, 70f * s, 30f * s), key, left, LimitAmber, false); Text(new Rect(r.x + (key.Length > 1 ? 96f : 56f) * s, y, w - 200f * s, 30f * s), what, left, Ink, false); Text(new Rect(r.x + 20f * s, y, w - 40f * s, 30f * s), price, right, CruiseGreen, false); y += 32f * s; }
                if (under != "") Text(new Rect(r.x, y, w, 24f * s), under, tiny, under.Contains("VOID") ? Accent : Dim, false);
            }

            // What you're holding, and what it comes to.
            if (visit.Hands.Count + visit.Bag.Count > 0)
            {
                int n = visit.Hands.Count + visit.Bag.Count; float w = 330f * s, h = (52f + n * 26f + 30f) * s; var r = new Rect(34f * s, 96f * s, w, h); Panel(r, new Color(.05f, .06f, .07f, .8f), 12f * s);
                var left = new GUIStyle(small) { alignment = TextAnchor.MiddleLeft }; var right = new GUIStyle(small) { alignment = TextAnchor.MiddleRight }; float y = r.y + 10f * s, x = r.x + 18f * s, iw = w - 36f * s;
                Text(new Rect(x, y, iw, 24f * s), visit.Hands.Count > 0 ? "NOT PAID YET" : "IN THE BAG", left, visit.Hands.Count > 0 ? LimitAmber : CruiseGreen, false); y += 30f * s;
                foreach (int i in visit.Hands) { Text(new Rect(x, y, iw, 24f * s), StoreVisit.Goods[i].Name, left, Ink, false); Text(new Rect(x, y, iw, 24f * s), "$" + StoreVisit.Goods[i].Price.ToString("0.00"), right, Ink, false); y += 26f * s; }
                foreach (int i in visit.Bag) { Text(new Rect(x, y, iw, 24f * s), StoreVisit.Goods[i].Name, left, Dim, false); y += 26f * s; }
                Text(new Rect(x, y + 4f * s, iw, 24f * s), visit.Hands.Count > 0 ? "Backspace puts one back" : "For the car", new GUIStyle(tiny) { alignment = TextAnchor.MiddleLeft }, Dim, false); if (visit.Hands.Count > 0) Text(new Rect(x, y + 4f * s, iw, 24f * s), "$" + visit.Total.ToString("0.00"), right, CruiseGreen, false);
            }
            if (car.Trip.Hold) Text(new Rect(0, 18f * s, Screen.width, 30f * s), "$" + car.Trip.Money.ToString("0.00"), small, CruiseGreen); // no trip strip in a truck job or free drive
        }
    }
}
