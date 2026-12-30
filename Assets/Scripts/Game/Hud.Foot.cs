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
            if (shop.Trouble.Offer != "") { title = shop.Trouble.Offer.StartsWith("Give") ? "BY THE DOOR" : "A FIGHT"; rows.Add(("E", shop.Trouble.Offer, shop.Trouble.Offer.StartsWith("Give") ? "$1.00" : "")); }
            else if (shop.Shelf.AimedGood >= 0)
            {
                var g = StoreVisit.Goods[shop.Shelf.AimedGood]; title = g.Name.ToUpper(); rows.Add(("E", g.Does, "$" + visit.PriceOf(shop.Shelf.AimedGood).ToString("0.00"))); if (g.age > 0) under = "They'll want to see some ID"; if (car.Trip.Wants(g.id)) under = car.Trip.Task.who + " asked for this";
            }
            else if (shop.Spot != null && (StoreVisit.On(shop.Spot.Kind).Count > 0 || shop.Spot.Kind == SpotKind.Restroom))
            {
                title = shop.Spot.Name; int n = 1;
                if (shop.Spot.Kind == SpotKind.Restroom) { rows.Add(("E", "Go in", "")); under = visit.Customer ? "" : "The key is for customers"; }
                foreach (int i in StoreVisit.On(shop.Spot.Kind)) { var g = StoreVisit.Goods[i]; rows.Add(((n++).ToString(), (g.id == "plate" ? shop.Here.Row.dish : g.Name) + "  ·  " + g.Does, "$" + visit.PriceOf(i).ToString("0.00"))); }
                if (shop.Spot.Kind == SpotKind.Counter)
                {
                    if (shop.Pump != null && !car.Trip.CompanyFuel) rows.Add((n.ToString(), visit.GasInside ? "Gas: paying here" : "Pay for gas here  ·  10¢ a gallon less", "$" + (shop.Station.Price(shop.Pump.Diesel) - GasStation.CashOff).ToString("0.000")));
                    if (shop.Ringing || visit.Rung.Count > 0) rows.Clear(); rows.Add(shop.Ringing ? ("", "Ringing you up", "$" + visit.RungUp.ToString("0.00")) : visit.Hands.Count + visit.Mat.Count > 0 ? ("E", "Put it all on the counter", "$" + visit.Total.ToString("0.00")) : visit.Rung.Count > 0 ? ("E", "Pay", "$" + visit.RungUp.ToString("0.00")) : ("E", "Talk", ""));
                }
            }
            else if (shop.Wild.Offer != "") { title = "A CAT"; rows.Add(("E", shop.Wild.Offer, "")); }
            else if (shop.Talker != null && !(shop.Pump != null && shop.AtPump && shop.ByCar)) { title = shop.TalkerName.ToUpper(); rows.Add(("E", "Talk", "")); }
            else if (shop.ByCar && !shop.Me.Indoors)
            {
                title = car.Sim.IsBike ? "YOUR BIKE" : "YOUR CAR"; rows.Add(("ENTER", car.Sim.IsBike ? "Get on" : "Get in", ""));
            }
            if (shop.Pump != null && shop.AtPump && !shop.Me.Indoors)
            {
                bool company = car.Trip.CompanyFuel, full = car.Trip.FuelFraction > .998f; title = shop.Pump.Name;
                rows.Insert(0, ("F", shop.Banned ? "The pump is off" : full ? "Full" : shop.Pumping ? "Filling up" : visit.GasInside || company ? "Hold to fill up" : "Hold to fill up with your card", company ? $"{shop.Gallons:0.0} gal" : $"{shop.Gallons:0.0} gal  ${shop.Dollars:0.00}"));
                if (!shop.Pumping) { var care = car.Trouble != null ? car.Trouble.Care : null; int n = 1; foreach (var f in shop.Grades) { string note = f == SurviveI95.Sim.Fuel.Diesel ? "  ·  green handle, trucks" : f == SurviveI95.Sim.Fuel.E85 ? "  ·  yellow handle, flex-fuel cars only" : care != null && SurviveI95.Sim.CarCare.OctaneOf(f) == (care.Needs > 89 ? 93 : 87) ? "  ·  what this car asks for" : ""; rows.Insert(n, (n.ToString(), (f == shop.Grade ? "●  " : "○  ") + SurviveI95.Sim.CarCare.NameOf(f) + note, "$" + (shop.Station.Price(f) - (visit.GasInside ? GasStation.CashOff : 0f)).ToString("0.000"))); n++; } }
                if (!company && !shop.Pump.Diesel) under = shop.Tampered(shop.Pump) ? "The seal on the card reader says VOID. Somebody has been in there." : "The seal on the card reader is whole";
            }
            if (rows.Count > 0 && !shop.Body.Busy && !shop.Scratch.Open)
            {
                float w = 620f * s, h = (54f + rows.Count * 32f + (under != "" ? 28f : 0f)) * s; bool till = shop.Shelf.AimedGood < 0 && shop.Spot != null && shop.Spot.Kind == SpotKind.Counter; if (till) w = 560f * s; var r = new Rect(till ? Screen.width - w - 34f * s : (Screen.width - w) / 2f, Screen.height - h - (till ? 60f : 178f) * s, w, h); Panel(r, new Color(.05f, .06f, .07f, .82f), 12f * s); // at the counter it stands aside, so you see the clerk
                var left = new GUIStyle(small) { alignment = TextAnchor.MiddleLeft }; var right = new GUIStyle(small) { alignment = TextAnchor.MiddleRight }; float y = r.y + 10f * s;
                Text(new Rect(r.x, y, w, 26f * s), Spaced(title), small, Accent, false); y += 32f * s;
                foreach (var (key, what, price) in rows) { Text(new Rect(r.x + 20f * s, y, 70f * s, 30f * s), key, left, LimitAmber, false); Text(new Rect(r.x + (key.Length > 1 ? 96f : 56f) * s, y, w - 200f * s, 30f * s), what, left, Ink, false); Text(new Rect(r.x + 20f * s, y, w - 40f * s, 30f * s), price, right, CruiseGreen, false); y += 32f * s; }
                if (under != "") Text(new Rect(r.x, y, w, 24f * s), under, tiny, under.Contains("VOID") ? Accent : Dim, false);
            }

            // What you're holding, and what it comes to.
            if (shop.Scratch.Open) return; if (visit.Hands.Count + visit.Bag.Count + visit.Rung.Count + visit.Mat.Count > 0)
            {
                int n = visit.Hands.Count + visit.Bag.Count + visit.Rung.Count + visit.Mat.Count; bool unpaid = visit.Hands.Count + visit.Rung.Count + visit.Mat.Count > 0; float w = 330f * s, h = (52f + n * 26f + 30f) * s; var r = new Rect(34f * s, 96f * s, w, h); Panel(r, new Color(.05f, .06f, .07f, .8f), 12f * s);
                var left = new GUIStyle(small) { alignment = TextAnchor.MiddleLeft }; var right = new GUIStyle(small) { alignment = TextAnchor.MiddleRight }; float y = r.y + 10f * s, x = r.x + 18f * s, iw = w - 36f * s;
                Text(new Rect(x, y, iw, 24f * s), unpaid ? "NOT PAID YET" : "IN THE BAG", left, unpaid ? LimitAmber : CruiseGreen, false); y += 30f * s;
                foreach (var (list, ink) in new[] { (visit.Rung, CruiseGreen), (visit.Mat, Ink), (visit.Hands, Ink) }) foreach (int i in list) { Text(new Rect(x, y, iw, 24f * s), StoreVisit.Goods[i].Name, left, ink, false); Text(new Rect(x, y, iw, 24f * s), "$" + visit.PriceOf(i).ToString("0.00"), right, ink, false); y += 26f * s; }
                foreach (int i in visit.Bag) { Text(new Rect(x, y, iw, 24f * s), StoreVisit.Goods[i].Name, left, Dim, false); y += 26f * s; }
                Text(new Rect(x, y + 4f * s, iw, 24f * s), unpaid ? "Backspace puts one back" : "For the car", new GUIStyle(tiny) { alignment = TextAnchor.MiddleLeft }, Dim, false); if (unpaid) Text(new Rect(x, y + 4f * s, iw, 24f * s), "$" + visit.Total.ToString("0.00"), right, CruiseGreen, false);
            }
            // What you were asked to pick up, ticked off as you find it.
            var task = car.Trip.Task; if (task != null && task.Told && task.Outcome == 0 && shop.Me.Indoors)
            {
                var have = new List<string>(car.Trip.Trunk); foreach (var l in new[] { visit.Hands, visit.Mat, visit.Rung, visit.Bag }) foreach (int i in l) have.Add(StoreVisit.Goods[i].id); float w = 300f * s, h = (52f + task.items.Length * 28f + 8f) * s; var r = new Rect(Screen.width - w - 34f * s, 96f * s, w, h); Panel(r, new Color(.05f, .06f, .07f, .8f), 12f * s); var left = new GUIStyle(small) { alignment = TextAnchor.MiddleLeft }; float y = r.y + 10f * s, x = r.x + 18f * s;
                Text(new Rect(x, y, w, 24f * s), "FOR " + task.who.ToUpper(), left, SubtitleName, false); y += 32f * s; foreach (var id in task.items) { int g = StoreVisit.IndexOf(id); bool got = have.Remove(id); Text(new Rect(x, y, 26f * s, 24f * s), got ? "✓" : "○", left, got ? CruiseGreen : Dim, false); Text(new Rect(x + 28f * s, y, w - 50f * s, 24f * s), g >= 0 ? StoreVisit.Goods[g].Name : id, left, got ? Dim : Ink, false); y += 28f * s; }
            }
            if (car.Trip.Hold) Text(new Rect(0, 18f * s, Screen.width, 30f * s), "$" + car.Trip.Money.ToString("0.00"), small, CruiseGreen); // no trip strip in a truck job or free drive
        }
    }
}
