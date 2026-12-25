using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using SurviveI95.Sim;
using UnityEngine;

namespace SurviveI95.EditorTools
{
    /// <summary>
    /// The phone (M7e) without Play mode: whole trips' worth of messages answered kindly, coldly, dishonestly or not at all,
    /// to see that nobody repeats themselves, that people react as they should, and that the three ways end differently;
    /// and a list of single checks (typing, dropping, promises, presets).
    /// </summary>
    public static class PhoneBench
    {
        const float Dt = 1f / 60f, ExitS = 41142f, StartS = 300f, County = 25300f;
        static string Read(string name) => Resources.Load<TextAsset>("Data/" + name).text;
        static PhoneWorld Road(float mph = 62f) => new PhoneWorld { Mph = mph, LimitMph = 60f, WaitMinutes = -1f, RouteS = StartS, MilesLeft = 25f, MinutesLeft = 25f, ToExit = 40000f, Exit = "Exit 27", Place = "Miami", Due = "4:12 PM", DashScreen = true, Passenger = true };

        /// <summary>One trip: how is kind, cold, liar, silent or calls; style the preset's name.</summary>
        public static string Trip(string driver, string how, string style = "medium", float mph = 62f, bool log = true, int seed = 3)
        {
            var sb = new StringBuilder(); var p = Drive(driver, how, style, mph, log ? sb : null, seed, out string end); sb.AppendLine(end); if (log) sb.AppendLine(p.Status()); return sb.ToString();
        }

        static Phone Drive(string driver, string how, string style, float mph, StringBuilder log, int seed, out string end)
        {
            var styles = new Playstyles(Read("playstyles")); styles.Pick(styles.Presets.FindIndex(x => x.id == style)); var rules = PhoneRules.From(styles);
            var p = new Phone(driver, PhoneBook.For(driver), rules, seed); var w = Road(mph); float s = StartS, t = 0f, wait = 0f, look = 0f; bool county = false, late = false; float due = 32f * 60f; int said = 0;
            void Note(string line) => log?.AppendLine(FormattableString.Invariant($"{(int)t / 60,3}:{(int)t % 60:00} {line}"));
            string Pick(List<Phone.Choice> c) => string.Join(" | ", c.Select(x => x.Text));
            while (s < ExitS && t < 3600f)
            {
                t += Dt; w.Mph = mph + 3f * Mathf.Sin(t * .11f); if (how == "liar") w.Mph += t < 600f ? 14f : -13f; /* fast while it's fun, then stuck: what was said stops being true */ s += w.Mph / 2.23694f * Dt;
                w.RouteS = s; w.MilesLeft = (ExitS - s) / 1609.34f; w.MilesDriven = (s - StartS) / 1609.34f; w.MinutesLeft = w.MilesLeft / Mathf.Max(20f, mph) * 60f; w.MinutesLate = t / 60f + w.MinutesLeft - 32f; w.ToExit = ExitS - s; w.Place = s < 8000f ? "Miami" : s < 21000f ? "Opa-locka" : s < 29000f ? "Ives Dairy" : "Hollywood";
                if (!county && s > County) { county = true; p.Event("county"); }
                if (!late && t > due) { late = true; p.Event("late"); }
                p.Step(Dt, w); wait -= Dt; look -= Dt;
                foreach (var f in p.Friends) { int n = f.Log.Count; for (int i = (int)(f.LastAt * 0f); i < n; i++) { var e = f.Log[i]; if (e.SentAt > 0f) continue; e.SentAt = 1f; said++; Note(e.Mine ? $"      {(e.BySam ? "Sam" : "me")} to {f.Def.name}: {e.Text}{(e.Meant != null ? "   (meant: " + e.Meant + ")" : "")}" : $"{f.Def.name}: {(e.Photo ? "[photo] " : "")}{e.Text}"); } }
                while (p.Spoken.Count > 0) { var l = p.Spoken.Dequeue(); Note($"      “{l.who}: {l.line}”"); }
                if (how == "silent" || wait > 0f) continue;
                // Whoever is driving: a look when it buzzes, two seconds at a time, the answer their way.
                if (p.Ringing) { if (p.Eyes == Phone.Look.Road) p.Tap(); p.Choose(how == "cold" ? 2 : 1); p.LookUp(); wait = 1f; continue; }
                if (p.InCall) { if (p.Eyes != Phone.Look.Road) p.LookUp(); if (p.Choices().Count > 0) { p.Choose(how == "cold" ? p.Choices().Count : 1); wait = 2f; } continue; }
                if (p.IsTyping) { if (p.Eyes == Phone.Look.Phone) { if (look < 0f) { p.LookUp(); look = 1.5f; } } else if (look < 0f) { p.Tap(); look = 2f; } continue; }
                if (p.Eyes == Phone.Look.Phone)
                {
                    var c = p.On == Phone.Page.Chat && p.Chat.Unread == 0 ? p.Choices() : null; if (c == null) { if (p.On != Phone.Page.Chat) p.LookUp(); continue; }
                    bool answer = p.Chat.Open != null && c.Count > 0 && !c[0].Text.StartsWith("Call");
                    if (!answer) { p.LookUp(); wait = 1f; continue; }
                    if (p.Chat.Open.From.quiet && how == "kind") { p.LookUp(); wait = 125f; continue; }
                    // The worst thing to say is what's sent coldly; a liar says whatever sounds best.
                    var r = p.Chat.Open.From.replies; int n = 0; for (int i = 1; i < r.Length; i++) if (how == "cold" ? r[i].feel < r[n].feel : how == "liar" ? (r[i].promise != null && r[i].promise != "") && string.IsNullOrEmpty(r[n].promise) || r[i].feel > r[n].feel && string.IsNullOrEmpty(r[n].promise) : r[i].feel > r[n].feel) n = i;
                    p.Choose(n + 1); look = 2f; continue;
                }
                if (p.Unread > 0) { p.Tap(); look = 2f; wait = .3f; }
            }
            string line = p.Arrive(w.MinutesLate, out var from); end = $"{driver} {how} ({style}, {mph:0} mph): {t / 60f:F1} min, {p.Messages} messages, {p.CallsTaken} calls taken, {p.CallsMissed} missed, kept {p.Kept}, broken {p.Broken}. {p.Ticket(out _)}. {from}: \"{line}\""; return p;
        }

        /// <summary>Every driver, every way.</summary>
        public static string All()
        {
            var sb = new StringBuilder(); foreach (var b in PhoneBook.Parse(Read("phone"))) foreach (var how in new[] { "kind", "cold", "liar", "silent" }) sb.Append(Trip(b.driver, how, "medium", 62f, false)); return sb.ToString();
        }

        // ---------------------------------------------------------------- single checks
        static int failed; static StringBuilder report;
        static void Must(bool ok, string what) { if (!ok) failed++; report.AppendLine((ok ? "ok    " : "FAIL  ") + what); }
        static void Run(Phone p, PhoneWorld w, float seconds) { for (float t = 0f; t < seconds; t += Dt) p.Step(Dt, w); }
        static Phone Make(string driver = "tee", Action<PhoneRules> change = null) { var r = new PhoneRules(); change?.Invoke(r); return new Phone(driver, PhoneBook.For(driver), r, 5); }
        static bool Until(Phone p, PhoneWorld w, Func<bool> done, float max) { for (float t = 0f; t < max; t += Dt) { p.Step(Dt, w); if (done()) return true; } return false; }

        /// <summary>A driver who's careful at Tailback: toward the next car, never into a pocket smaller than the line. The score.</summary>
        public static int PlayTailback(int seed, int upTo = 60)
        {
            var g = new Tailback(seed); int steps = 0;
            int Room((int x, int y) from) { if (Bad(from)) return 0; var seen = new HashSet<(int, int)> { from }; var q = new Queue<(int x, int y)>(); q.Enqueue(from); while (q.Count > 0) { var c = q.Dequeue(); foreach (var n in new[] { (c.x + 1, c.y), (c.x - 1, c.y), (c.x, c.y + 1), (c.x, c.y - 1) }) if (!Bad(n) && seen.Add(n)) q.Enqueue(n); } return seen.Count; }
            bool Bad((int x, int y) c) => c.x < 0 || c.y < 0 || c.x >= Tailback.W || c.y >= Tailback.H || g.Cones.Contains(c) || g.Line.IndexOf(c) is var i && i >= 0 && i < g.Line.Count - 1;
            var front = (0, 0);
            while (!g.Over && g.Score < upTo && steps++ < 400000)
            {
                if (g.Line[0] != front || steps == 1)
                {
                    front = g.Line[0]; int best = 0; float good = float.MinValue; foreach (int turn in new[] { 0, -1, 1 }) { int way = (g.Way + turn + 4) % 4; var to = (x: front.Item1 + (way == 1 ? 1 : way == 3 ? -1 : 0), y: front.Item2 + (way == 2 ? 1 : way == 0 ? -1 : 0)); int room = Room(to); float v = room == 0 ? -9999f : (room < g.Line.Count ? -500f + room : 0f) - Math.Abs(to.x - g.Next.x) - Math.Abs(to.y - g.Next.y); if (v > good) { good = v; best = turn; } }
                    if (best != 0) g.Turn(best);
                }
                g.Step(Dt);
            }
            return g.Score;
        }

        /// <summary>So many games of Honk Horde in a row by someone who picks the better gate (0; 3: most of the time), either one (1) or the worse one (2), buying cars as the coins come. The level they get to.</summary>
        public static int PlayHorde(int seed, int level, int how, int games)
        {
            var g = new HonkHorde(seed, level, 0, 0); var luck = new System.Random(seed); int played = 0; HonkHorde.Row last = null;
            for (int i = 0; i < 600000 && played < games; i++)
            {
                g.Step(Dt); if (g.JustWon || g.Now == HonkHorde.Stage.Lost && g.JustChanged) played++;
                if (g.Playing) { var r = g.Rows.Find(x => !x.Done); if (r == null || r == last) continue; last = r; float Worth(HonkHorde.Thing t) => HonkHorde.After(g.Count, t) + (t.Is == HonkHorde.Kind.Coins ? .5f : 0f); bool best = how == 0 || how == 3 && luck.Next(100) < 85, left = how == 1 ? luck.Next(2) == 0 : Worth(r.Left) >= Worth(r.Right) == best; g.Press(left ? 1 : 2); }
                else if (g.Buttons.Count > 0) { int buy = g.Buttons.FindIndex(b => b.StartsWith("One more")); g.Press(buy >= 0 && how != 2 ? buy + 1 : 1); }
            }
            return g.Level;
        }

        /// <summary>Every message, talk and opener: five answers, every way out leads somewhere, every talk can be reached, nothing named twice.</summary>
        static void Paths()
        {
            var books = PhoneBook.Parse(Read("phone")); int texts = 0, answers = 0, meet = 0, longest = 0; var wrong = new List<string>();
            foreach (var b in books.Concat(books[0].strangers))
            {
                string name = string.IsNullOrEmpty(b.driver) ? b.contacts[0].id : b.driver; var talks = b.talks.ToDictionary(t => t.id); var ways = new Dictionary<string, int>(); if (b.messages.Concat(b.talks).GroupBy(m => m.id).Any(g => g.Count() > 1)) wrong.Add(name + " names something twice");
                void Five(string of, PhoneReply[] r) { texts++; answers += r.Length; if (r.Length != 5 || r.Select(x => x.say).Distinct().Count() != 5) wrong.Add($"{name} {of}: {r.Length} answers"); foreach (var x in r) if (!string.IsNullOrEmpty(x.go)) { ways[x.go] = ways.TryGetValue(x.go, out int n) ? n + 1 : 1; if (!talks.ContainsKey(x.go)) wrong.Add($"{name} {of} leads to {x.go}, which isn't there"); } }
                foreach (var m in b.messages.Concat(b.talks)) { if (!b.contacts.Any(c => c.id == m.from)) wrong.Add($"{name} {m.id}: from nobody"); if (!m.call && m.replies != null && m.replies.Length > 0) Five(m.id, m.replies); } if (b.openers != null) foreach (var o in b.openers) Five(o.say, o.replies);
                foreach (var t in b.talks) if (!ways.ContainsKey(t.id)) wrong.Add($"{name}: nothing leads to {t.id}"); meet += ways.Count(x => x.Value > 1);
                // How long one conversation can get: never the same thing twice.
                int Deep(string id, HashSet<string> seen) { if (!seen.Add(id)) return 0; int best = 0; foreach (var r in talks[id].replies) if (!string.IsNullOrEmpty(r.go)) best = Mathf.Max(best, Deep(r.go, seen)); seen.Remove(id); return best + 1; } foreach (var t in b.talks) longest = Mathf.Max(longest, Deep(t.id, new HashSet<string>()));
            }
            Must(wrong.Count == 0, $"{texts} texts with five answers each, {answers} answers; {meet} talks are reached from more than one of them; the longest conversation is {longest + 1} texts" + (wrong.Count > 0 ? ": " + string.Join("; ", wrong) : ""));
            // One of them played: an answer, what it leads to, and five more; the way there closes behind you.
            var still = Road(0f); still.Holdup = "Crash"; still.Gap = 3f; var p = Make("nico"); Run(p, still, 46f); p.TestMessage("n1"); p.Tap(); Until(p, still, () => p.Chat != null && p.Chat.Unread == 0 && p.Choices().Count == 5, 20f); var with = p.Chat; int asked = 0; var said = new List<string>();
            int Way(PhoneReply r) { var t = string.IsNullOrEmpty(r.go) ? null : p.Book.talks.FirstOrDefault(x => x.id == r.go && x.from == with.Def.id && !said.Contains(x.say)); return t == null ? 0 : 1 + t.replies.Count(x => !string.IsNullOrEmpty(x.go)); }
            while (asked < 12 && p.Chat == with && Until(p, still, () => p.On == Phone.Page.Chat && with.Open != null && with.Open.Read && p.Choices().Count == 5, 40f)) { said.Add(with.Open.Text); asked++; var rs = with.Open.From.replies; int n = Array.IndexOf(rs, rs.OrderByDescending(Way).First()); p.Choose(n + 1); float sent = 0f; Until(p, still, () => p.JustSent, 20f); sent = p.Clock; Until(p, still, () => with.Open != null, 30f); if (asked == 1) Must(p.Clock - sent < 14f, $"watching for it, the answer is back in {p.Clock - sent:F0} s"); }
            Must(asked >= 4 && said.Distinct().Count() == said.Count, $"a conversation with {with.Def.name}, {asked} texts long: {string.Join(" / ", said)}");
            // Paying a scam costs money
            Phone s = null; PhoneFriend toll = null; for (int i = 1; i < 60 && toll == null; i++) { s = new Phone("nico", PhoneBook.For("nico"), new PhoneRules(), i); toll = s.Friends.FirstOrDefault(f => f.Def.id == "toll"); } Run(s, still, 46f); s.TestMessage("toll1"); s.Tap(); Until(s, still, () => s.Chat == toll && toll.Unread == 0, 20f); s.Choose(1); float paid = 0f; Until(s, still, () => { paid = Mathf.Max(paid, s.JustPaid); return s.JustSent; }, 20f); Must(paid > 6.9f && paid < 7.1f && s.Spent == paid, "the toll scam takes $6.99. " + s.Toast);
            Must(s.Friends.Count(f => f.Def.weight == 0f && f.Def.noCalls && f.Def.unknown) == 3 && Enumerable.Range(1, 20).Select(i => string.Join(",", new Phone("nico", PhoneBook.For("nico"), new PhoneRules(), i).Friends.Select(f => f.Def.id))).Distinct().Count() > 10, "three strangers a trip, not the same three every time");
        }

        // A jam that moves a car length at a time: a level of Honk Horde gets played over the stops, and waits in between.
        static void Creep(PhoneWorld still)
        {
            var p = Make("nico"); var roll = still; roll.Mph = 8f; Run(p, still, 3f); p.Tap(); foreach (var x in p.Friends) x.Unread = 0; for (int i = 0; i < 3 && p.On != Phone.Page.Home; i++) p.Back(); int at = p.Choices().FindIndex(c => c.Text == "Kill time"); p.Choose(at + 1); at = p.Choices().FindIndex(c => c.Text == "Honk Horde"); if (at >= 0) p.Choose(at + 1);
            Must(at >= 0 && p.On == Phone.Page.Horde && p.Horde.Playing, "three seconds after stopping: Kill time, Honk Horde, and it runs"); var h = p.Horde; int stops = 0; bool waited = true; while (!h.Between && stops < 30) { Run(p, still, 3f); stops++; if (h.Between) break; float s = h.S; Run(p, roll, 2f); waited &= h.S == s && p.Choices().Count == 0; } Must(h.Between && waited && stops > 2, $"in a jam that creeps, one level takes {stops} stops and waits while you roll: {h.Now}");
            // On a motorcycle: only stopped, and away it goes when you ride off
            var bike = still; bike.Bike = true; bike.Passenger = false; bike.DashScreen = false; var go = bike; go.Mph = 25f; var b = Make("nico"); Run(b, go, 1f); b.Tap(); Must(!b.InHand, "riding: " + b.Toast); Run(b, bike, 3f); b.Tap(); Must(b.InHand && b.EyesDown && b.Choices().Count > 0, "stopped, it's in the rider's hand"); Run(b, go, .2f); Must(!b.InHand && !b.EyesDown && b.Where == Phone.Spot.Mount, "riding off: " + b.Toast);
        }

        static void Stuck(PhoneWorld w)
        {
            var still = w; still.Mph = 0f; still.Holdup = "Crash 0.6 mi ahead"; still.WaitMinutes = 6f; still.Gap = 3f; still.Holding = true; var quiz = RoadQuestion.Load();
            Must(quiz.Count >= 20 && quiz.All(q => q.a.Length == 3 && q.a.Distinct().Count() == 3 && q.fact.Length > 10), $"{quiz.Count} road questions, three different answers each");
            var p = Make("nico"); p.Quiz = quiz; p.Step(Dt, w); p.Tap(); p.Back(); Must(p.Choices().Count == 4, "driving: nothing to kill time with"); Run(p, still, 2.5f); Must(p.Choices().Count == 5, "just stopped: it's there"); Creep(still); p.LookUp(); Run(p, w, 7f); Run(p, still, 14f); p.Tap(); Must(p.On == Phone.Page.Stuck && p.Choices().Count == 5, "stopped 12 s: the phone opens on what there is to do: " + string.Join(", ", p.Choices().Select(c => c.Text)));
            p.Back(); Must(p.On == Phone.Page.Home && p.Choices().Count == 5, "and it's on the home page as 5"); p.Choose(5);
            // Why, and the bet
            p.Choose(1); Must(p.On == Phone.Page.Holdup && p.Why == still.Holdup && p.Choices().Count == 4, $"the holdup: {p.Why}. {p.Wait}"); p.Choose(2); Must(p.Bet.StartsWith("You said 2 to 5") && p.Choices().Count == 0, p.Bet); p.Back(); Must(p.On == Phone.Page.Stuck, "0 goes back to the list");
            // Writing first
            p.Choose(2); Must(p.On == Phone.Page.Who && p.Choices().Count >= 2, "who to write to: " + string.Join(", ", p.Choices().Select(c => c.Text))); p.Choose(1); var f = p.Chat; int had = f.Log.Count; string say = p.Choices()[0].Text; float felt = f.Feel; p.Choose(1); Until(p, still, () => p.JustSent, 20f); Must(f.Log.Count == had + 1 && f.Log.Last().Mine && f.Feel > felt, $"you wrote {f.Def.name} first: “{say}”"); Must(Until(p, still, () => f.Log.Last() is var e && !e.Mine && e.From != null, 90f) && Until(p, still, () => p.Choices().Count == 5, 12f), $"back came “{f.Log.Last().Text}”, with five answers"); Must(p.SecondsTexting == 0f, "standing still, none of it counts as texting and driving");
            // The game
            p.Back(); p.Back(); p.LookUp(); Run(p, still, 1f); foreach (var x in p.Friends) x.Unread = 0; p.Tap(); if (p.On != Phone.Page.Stuck) { p.Back(); if (p.On == Phone.Page.Messages) p.Back(); p.Choose(5); }
            int at = p.Choices().FindIndex(c => c.Text == "Tailback"); p.Choose(at + 1); Must(p.On == Phone.Page.Tailback && p.Game != null && p.Choices().Count == 2, "Tailback: 1 left, 2 right"); var g = p.Game; var front = g.Line[0]; Run(p, still, 1.5f); Must(g.Line[0].y < front.y && g.Line[0].x == front.x, "it drives up the road"); p.Choose(1); Run(p, still, .4f); Must(g.Line[0].x < front.x, "1 turned it left");
            front = g.Line[0]; p.LookUp(); Run(p, still, 1f); Must(g.Line[0] == front, "eyes up, it waits"); p.Tap(); Must(p.On == Phone.Page.Tailback, "and it's still there"); Run(p, w, 1f); Must(p.Choices().Count == 0 && (g.Line[0] == front || g.Line[0].x == front.x - 1), "moving, it waits too"); Until(p, still, () => g.Over, 20f); Must(g.Over && p.Choices()[0].Text == "Again", "into the edge: it's over, 1 again");
            var scores = Enumerable.Range(1, 12).Select(i => PlayTailback(i, 200)).OrderBy(x => x).ToList(); Must(scores[0] >= 8 && scores[6] >= 25 && scores.Last() < 200, "twelve careful games: " + string.Join(", ", scores));
            // The other game: someone who can count, someone who can't, and someone who only watches ads
            p.Back(); at = p.Choices().FindIndex(c => c.Text == "Honk Horde"); p.Choose(at + 1); Must(p.On == Phone.Page.Horde && p.Horde.Playing && p.Choices().Count == 2, "Honk Horde: 1 left, 2 right"); var h = p.Horde; p.Choose(1); Run(p, still, .6f); Must(h.X < -.4f && h.S > 2f, "1 goes to the left gate"); float s0 = h.S; p.LookUp(); Run(p, still, 1f); Must(h.S == s0, "eyes up, it waits"); p.Tap(); Until(p, still, () => h.Between, 60f); Must(h.Between && p.Records.hordeLevel == h.Level && p.Records.hordeCoins == h.Coins, $"played to the end: {h.Now}, {h.Coins} coins kept"); p.Choose(2); Must(h.Now == HonkHorde.Stage.Ad && p.Choices().Count == 0, $"an ad for {h.Ad[0]}, and no way out of it"); Until(p, still, () => p.Choices().Count == 1, 12f); p.Choose(1); Must(p.Choices().Count >= 1 && h.Now != HonkHorde.Stage.Ad, "closed at last");
            var good = Enumerable.Range(1, 30).Select(i => PlayHorde(i, 1, 0, 14)).ToList(); var bad = Enumerable.Range(1, 30).Select(i => PlayHorde(i, 1, 2, 14)).ToList(); var any = Enumerable.Range(1, 30).Select(i => PlayHorde(i, 1, 1, 14)).ToList(); var most = Enumerable.Range(1, 30).Select(i => PlayHorde(i, 1, 3, 14)).ToList(); report.AppendLine($"      fourteen games of Honk Horde get a careful player to level {good.Average():F1}, one who's right six times in seven to {most.Average():F1}, a coin flip to {any.Average():F1}, the wrong gate every time to {bad.Average():F1}"); Must(good.Average() > most.Average() && most.Average() > any.Average() + 1f && any.Average() > bad.Average() && bad.Average() < 2f, "choosing well is what wins it");
            // The quiz
            p.Back(); at = p.Choices().FindIndex(c => c.Text == "Road quiz"); p.Choose(at + 1); Must(p.Question != null && p.Choices().Count == 3, "a question: " + p.Question?.q); p.Choose(p.Choices().FindIndex(c => c.Text == p.Question.a[0]) + 1); Must(p.Answered == 1 && p.Records.quizRight == 1 && p.Streak == 1, "right: " + p.Question.fact); var asked = new HashSet<string> { p.Question.q }; while (asked.Count < quiz.Count) { p.Choose(1); if (!asked.Add(p.Question.q)) break; p.Choose(1); } Must(asked.Count == quiz.Count, "every question once before any comes back");
            // Off again
            var go = still; go.Gap = 30f; p.Spoken.Clear(); Run(p, go, 3f); Must(p.HoldingUp && p.Spoken.Any(x => x.who == "Sam"), "the car ahead goes and you're looking down: Sam says " + (p.Spoken.Count > 0 ? p.Spoken.Last().line : "nothing")); Run(p, w, 9f); Must(p.Records.bets == 1 && p.Bet == "", "rolling: " + p.Toast); p.LookUp(); Run(p, w, 8f); p.Tap(); Must(!p.Choices().Any(c => c.Text == "Kill time") && p.On != Phone.Page.Quiz && p.On != Phone.Page.Tailback, "driving again, the phone is just a phone");
            // Everybody has something for it
            foreach (var b in PhoneBook.Parse(Read("phone"))) { bool Known(string id) => b.contacts.Any(c => c.id == id); Must(b.openers.Length >= 2 && b.rivals.Length > 0 && b.messages.Any(m => m.on == "jam") && b.openers.All(o => Known(o.to) && o.back != "" && o.replies.Length == 5) && b.rivals.All(r => Known(r.who)), $"{b.driver}: {b.openers.Length} things to write first, {b.rivals.Length} scores to beat, one message about the jam"); }
        }

        public static string Check()
        {
            failed = 0; report = new StringBuilder(); var w = Road();
            // Eyes and hand
            var p = Make(); p.Step(Dt, w); p.Tap(); Must(p.EyesDown && p.InHand && p.On == Phone.Page.Map, "M looks down, phone in hand, opens on the map when nobody has written");
            Run(p, w, 20f); Must(p.EyesDown && p.LongestLook > 19f, "nothing brings your eyes up for you"); p.Tap(); Must(!p.EyesDown && p.Where == Phone.Spot.Hand, "M looks up, phone still in hand"); Run(p, w, 6.2f); Must(p.Where == Phone.Spot.Mount, "it goes back to the mount by itself after 6 s");
            p.Tap(); p.Hold(); Must(!p.EyesDown && p.Where == Phone.Spot.Mount, "holding M puts it away at once"); p.Hold(); Must(p.EyesAside && !p.EyesDown, "holding M with it on the mount turns to the dashboard"); p.LookUp();
            // The map
            p.Tap(); p.Choose(1); Must(p.StopNext, "map 1: stop at the next exit"); p.Choose(2); Must(!p.UseExpress, "map 2: avoid tolls"); p.Choose(3); Must(!p.Directions, "map 3: directions off"); p.Choose(4); Must(p.WholeTrip, "map 4: zoom out"); p.Back(); Must(p.On == Phone.Page.Home, "0 goes back to the home page"); p.Choose(4); p.Choose(1); Must(p.MessagesQuiet, "quiet page: messages silent"); p.LookUp();
            // Directions
            foreach (var (rule, want) in new[] { (PhoneRules.Guide.ThreeTimes, 3), (PhoneRules.Guide.EarlyAndOften, 6), (PhoneRules.Guide.OffAtFirst, 0) })
            {
                p = Make("none", r => r.Directions = rule); var d = w; d.NoPlan = true; int told = 0; string last = ""; for (float m = 9000f; m > -50f; m -= 28f * Dt) { d.ToExit = m; p.Step(Dt, d); if (p.JustChimed) { told++; last += p.Toast + " / "; } }
                Must(told == want, $"directions {rule}: {told} times. {last}");
            }
            // Dropped
            p = Make(); p.Step(Dt, w); p.Tap(); var hard = w; hard.BrakeG = .7f; Run(p, hard, .5f); Must(p.Where == Phone.Spot.Hand, "medium: a 0.7 g stop keeps it in the hand"); hard.BrakeG = .9f; Run(p, hard, .1f); Must(p.Where == Phone.Spot.Floor && p.Drops == 1, "medium: a 0.9 g stop throws it on the floor");
            p.Tap(); Must(p.Eyes == Phone.Look.Floor, "reaching for it takes your eyes down"); Run(p, w, 3.6f); Must(p.Where == Phone.Spot.Hand && p.Eyes == Phone.Look.Road, "3.5 s later it's back in the hand"); hard.BrakeG = .9f; p.Step(Dt, hard); p.Tap(); var bend = w; bend.SideG = .3f; Run(p, bend, .2f); Must(p.Where == Phone.Spot.Floor && p.Eyes == Phone.Look.Road, "in a bend it slides away");
            p = Make("tee", r => r.DropG = 99f); p.Step(Dt, w); p.Tap(); hard.BrakeG = 1.1f; Run(p, hard, .5f); Must(p.Where == Phone.Spot.Hand, "easy: it never falls");
            // Typing
            foreach (var driver in new[] { "tee", "walt" }) { p = Make(driver); Until(p, w, () => p.Unread > 0, 600f); p.Tap(); Until(p, w, () => p.Chat != null && p.Chat.Unread == 0, 20f); var c = p.Choices(); float want = c[0].Seconds; p.Choose(1); float t0 = p.Clock; Until(p, w, () => p.JustSent, 60f); Must(Mathf.Abs(p.Clock - t0 - want) < .1f, $"{driver} types “{c[0].Text}” in the {want:F1} s it said"); }
            p = Make(); Until(p, w, () => p.Unread > 0, 200f); p.Tap(); Run(p, w, 2f); p.Choose(1); Run(p, w, .8f); string half = p.TypedSoFar; p.LookUp(); Run(p, w, 3f); Must(half.Length > 0 && p.TypedSoFar == half && p.IsTyping, $"typing stops while your eyes are up (“{half}”)"); Run(p, w, 4f); Must(!p.IsTyping, "putting the phone back throws the half-typed line away");
            // Left on read, and never opened
            bool Waits(PhoneFriend f) => f.Unread == 1 && f.Open != null && !f.Open.From.chatter && !f.Open.From.quiet;
            p = Make("ray"); Until(p, w, () => p.LastFrom != null && Waits(p.LastFrom), 600f); var who = p.LastFrom; float felt = who.Feel; p.Tap(); Run(p, w, 5f); p.LookUp(); Run(p, w, 125f); Must(who.Feel < felt - .2f && who.Ignored == 1, $"read and not answered: {who.Def.name} goes from {felt:F2} to {who.Feel:F2}");
            p = Make("eddie"); Until(p, w, () => p.LastFrom != null && Waits(p.LastFrom), 600f); who = p.LastFrom; felt = who.Feel; Run(p, w, 230f); Must(who.Worried && who.Feel > felt - .05f, "never opened: worried first"); 
            // The right answer is none
            foreach (bool answer in new[] { false, true }) { p = Make(); PhoneFriend mom = p.Friends.First(f => f.Def.id == "mom"); Until(p, w, () => mom.Open != null && mom.Open.From.quiet, 900f); felt = mom.Feel; Until(p, w, () => { if (p.Eyes == Phone.Look.Road && !p.Ringing) p.Tap(); return p.On == Phone.Page.Chat && p.Chat == mom && mom.Unread == 0; }, 60f); if (answer) { p.Choose(2); Until(p, w, () => p.JustSent, 10f); } p.LookUp(); Run(p, w, 125f); Must(answer ? mom.Feel < felt - .1f : mom.Feel > felt, $"“do NOT text me”: {(answer ? "texting back" : "saying nothing")} moves Mom by {mom.Feel - felt:+0.00;-0.00}"); }
            // Lies: Mom can see the phone
            p = Make(); PhoneFriend m2 = p.Friends.First(f => f.Def.id == "mom"); Until(p, w, () => m2.Open != null, 300f); p.Tap(); Run(p, w, 2f); p.Choose(3); Until(p, w, () => p.JustSent, 10f); p.LookUp(); Must(p.Broken == 1 && Until(p, w, () => m2.Log.Any(e => !e.Mine && e.Text.Contains("close!!")), 90f), "“close!!” from 25 miles away: she quotes you back");
            // The floor is not a message; a passenger
            p = Make(); p.Step(Dt, w); p.Pass(); Must(p.Where == Phone.Spot.Passenger, "Sam takes the phone"); p.Choose(4); Must(p.WholeTrip, "the map still answers, for free"); Until(p, w, () => p.Friends.Any(f => f.MetSam), 300f); Must(p.Friends.Any(f => f.MetSam) && p.SecondsTexting == 0f, "Sam answers in Sam's own words, no seconds lost");
            // Bikes
            p = Make(); var bike = w; bike.Bike = true; bike.DashScreen = false; p.Step(Dt, bike); p.Tap(); Must(!p.EyesDown, "not on a moving motorcycle"); bike.Mph = 0f; p.Step(Dt, bike); p.Tap(); Must(p.EyesDown, "stopped is fine");
            // The car's screen
            p = Make(); Until(p, w, () => p.Unread > 0, 200f); Must(p.Choices().Count == 1 && p.Choices()[0].Text == "Hear it", "on the car's screen a message says only who it is; 1 hears it"); p.Choose(1); Must(p.Spoken.Count > 0 && p.Choices().Count == 5, "then it's read out and five answers can be spoken, eyes up"); p.Choose(1); Must(p.Friends.Any(f => f.Answered == 1) && p.SecondsTexting == 0f, "answered without a look");
            int wrong = 0; for (int i = 0; i < 400; i++) { var q = new Phone("walt", PhoneBook.For("walt"), new PhoneRules(), i); Until(q, new PhoneWorld { Mph = 60f, LimitMph = 60f, MilesDriven = 9f, MilesLeft = 20f, MinutesLeft = 20f, DashScreen = true }, () => q.Unread > 0, 60f); q.Choose(1); q.Choose(1); if (q.Friends[0].Log.Any(e => e.Meant != null)) wrong++; } Must(wrong > 30 && wrong < 72, $"spoken replies misheard {wrong} times in 400 (about 1 in 8)");
            p = Make("tee", r => r.Dashboard = PhoneRules.Dash.MapAndCalls); Until(p, w, () => p.Unread > 0, 200f); Must(p.Choices().Count == 0, "hard: messages stay on the phone");
            // Calls
            p = Make("ray"); Until(p, w, () => p.Ringing, 900f); Must(p.Ringing && p.Choices().Count == 2, "it rings; with the car's screen it's answered on the wheel"); p.Choose(1); Must(p.InCall && p.Eyes == Phone.Look.Road, "a call with eyes up"); int turns = 0; Until(p, w, () => { if (p.InCall && p.Choices().Count > 0) { turns++; p.Choose(1); } return !p.InCall; }, 200f); Must(turns == 4 && !p.InCall, $"a whole call: {turns} answers, then it ends");
            p = Make("eddie"); Until(p, w, () => p.Ringing, 900f); Until(p, w, () => !p.Ringing, 30f); Must(p.CallsMissed == 1 && p.CallList.Any(f => f.VoicemailNew), "missed: the voicemail about the warrant is waiting"); p.Tap(); Must(p.On == Phone.Page.Calls && p.Choices()[0].Text.StartsWith("Voicemail"), "the phone opens on it"); p.Choose(1); Must(p.Heard.Contains("broward"), "played: now he knows");
            // Her own looks
            p = Make(); Until(p, w, () => p.Unread > 0, 200f); p.LookByThemselves(1.9f); Must(p.OwnLook && p.EyesDown, "Tee looks by herself"); p.Choose(1); Must(!p.IsTyping, "that look isn't yours to use"); Run(p, w, 2f); Must(!p.EyesDown && p.Where == Phone.Spot.Mount && p.Friends.Any(f => f.Open != null && f.Open.Read), "and leaves someone on read");
            // The same trip three ways
            foreach (var b in PhoneBook.Parse(Read("phone")))
            {
                var ends = new HashSet<string>(); foreach (var how in new[] { "kind", "cold", "liar", "silent" }) { var q = Drive(b.driver, how, "medium", 62f, null, 3, out var end); ends.Add(end.Substring(end.IndexOf(": \""))); foreach (var f in q.Friends) { var own = f.Log.Where(e => !e.Mine && e.From != null).ToList(); if (own.Select(e => e.From.id).Distinct().Count() != own.Count) Must(false, b.driver + ": a message came twice"); } if (how == "kind" && q.Friends.Any(f => f.Gone)) Must(false, b.driver + ": someone gave up on a kind driver"); }
                Must(ends.Count >= (b.driver == "tee" ? 3 : 2), $"{b.driver}: kind, cold, lying and silent end {ends.Count} different ways");
            }
            // Standing in traffic
            Stuck(w); Paths();
            // Presets
            var st = new Playstyles(Read("playstyles")); Must(st.Name(st.Current) == "Medium" && st.Count == 3, "starts on medium"); st.Pick(2); Must(st.Change("corner", 2) && st.Custom != null && st.Custom.name == "Custom, from Hard" && st.OptionName("corner") == "Always", "changing hard makes “Custom, from Hard”"); Must(st.Differs("corner") && !st.Differs("drop") && st.OptionName("typing").StartsWith("Slow"), "the rest stays as hard has it");
            st.Rename("Mine"); string kept = st.Save(); var again = new Playstyles(Read("playstyles")); again.Load(kept); Must(again.Custom != null && again.Custom.name == "Mine" && again.OptionName("corner") == "Always", "saved and loaded"); again.Reset(null); Must(again.Option("corner") == 0, "all put back"); again.Delete(); Must(again.Name(again.Current) == "Hard" && again.Count == 3, "deleted: back on hard"); again.Load("{broken"); Must(again.Name(again.Current) == "Medium", "a damaged save is no save");
            for (int i = 0; i < 3; i++) { again.Pick(0); again.Change("read", 1); } again.Pick(0); Must(again.Customs.Count == 3 && !again.Change("read", 1) && again.Name(0) == "Easy" && again.Option("read") == 1, "room for three, and easy itself never changes");
            report.Insert(0, failed == 0 ? "phone: all checks pass\n" : $"phone: {failed} CHECKS FAIL\n"); return report.ToString();
        }
    }
}
