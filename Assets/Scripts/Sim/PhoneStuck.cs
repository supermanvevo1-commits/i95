using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace SurviveI95.Sim
{
    /// <summary>A question about the road, three answers (the first is right in the file; they're shuffled when asked), and why.</summary>
    [Serializable] public class RoadQuestion
    {
        public string q, fact; public string[] a;
        [Serializable] class Table { public List<RoadQuestion> questions = new List<RoadQuestion>(); }
        public static List<RoadQuestion> Load() { var t = Resources.Load<TextAsset>("Data/roadquiz"); return t == null ? new List<RoadQuestion>() : JsonUtility.FromJson<Table>(t.text).questions; }
    }

    /// <summary>What's kept between trips: best scores.</summary>
    [Serializable] public class PhoneRecords { public int tailback, quizRight, quizAsked, bets, betsWon, hordeLevel, hordeCoins, hordeCars, hordeBest; }

    /// <summary>
    /// Standing still (M7e, the creator's idea): what there is to do on the phone when the road has stopped. Find out why and
    /// bet on when it moves, write to somebody first, play Honk Horde or Tailback, or answer questions about the road. All of it only while
    /// the car stands; when the car ahead goes, whoever is with you says so, and whoever is behind you honks.
    /// </summary>
    public partial class Phone
    {
        float jamFor, rolling, betAt, gapFor; bool toldToGo; int bet = -1, theirBet = -1;
        public PhoneRecords Records = new PhoneRecords(); public List<RoadQuestion> Quiz = new List<RoadQuestion>();
        /// <summary>A best score or a count changed: keep it.</summary>
        public bool JustScored { get; private set; }
        /// <summary>The car ahead has gone and you haven't.</summary>
        public bool HoldingUp => gapFor > 0f;
        public float HoldingUpFor => gapFor;

        /// <summary>The road has stood still long enough to be bored.</summary>
        public bool Waiting => !Moving && jamFor > 12f;
        /// <summary>Really stopped, not just slow for a moment: the games open. (Waiting is when the phone suggests it.)</summary>
        public bool Halted => !Moving && jamFor > 2f;
        static bool Idle(Page p) => p == Page.Stuck || p == Page.Holdup || p == Page.Who || p == Page.Tailback || p == Page.Quiz || p == Page.Horde;

        void Standing(float dt)
        {
            JustScored = JustJoined = JustCrashed = JustRight = JustWrong = JustWon = false; jamFor = world.Mph < 4f ? Mathf.Min(60f, jamFor + dt) : Mathf.Max(0f, jamFor - dt * 2f);
            rolling = world.Mph > 15f ? rolling + dt : 0f; if (bet >= 0 && rolling > 6f) BetOver();
            // The car ahead moves off, and you don't.
            gapFor = !Moving && jamFor > 5f && world.Gap > 14f && world.Holding ? gapFor + dt : 0f;
            if (gapFor <= 0f) toldToGo = false;
            else if (gapFor > 2.2f && !toldToGo && EyesDown) { toldToGo = true; if (world.Passenger) Say(PartnerName, Go[rng.Next(Go.Length)]); }
            if (On == Page.Tailback && Eyes == Look.Phone && !OwnLook && !Moving && tailback != null) Play(dt);
            if (On == Page.Horde && Eyes == Look.Phone && !OwnLook && !Moving && horde != null) PlayHorde(dt);
        }
        static readonly string[] Go = { "They're moving.", "Hey. We're going.", "Green light. Metaphorically.", "That gap is for you." };

        // ---------------------------------------------------------------- the pages

        readonly List<Page> ways = new List<Page>();
        void StuckChoices()
        {
            ways.Clear(); if (Moving) return;
            ways.Add(Page.Holdup); choices.Add(C(bet >= 0 ? "Your bet" : "What's the holdup"));
            if (!world.NoPlan && Writable().Count > 0) { ways.Add(Page.Who); choices.Add(C("Text somebody")); }
            ways.Add(Page.Horde); choices.Add(C("Honk Horde")); ways.Add(Page.Tailback); choices.Add(C("Tailback")); if (Quiz.Count > 0) { ways.Add(Page.Quiz); choices.Add(C("Road quiz")); }
        }
        void StuckChoose(int n) { On = ways[n - 1]; if (On == Page.Tailback && (tailback == null || tailback.Over)) NewGame(); if (On == Page.Quiz && question == null) Ask(); if (On == Page.Horde && horde == null) NewHorde(); }

        /// <summary>For the tests: stood still long enough already; a page straight away; a message now, by its id.</summary>
        public void TestBored() => jamFor = 60f;
        public bool TestPage(string name) { if (!Enum.TryParse(name, true, out Page p)) return false; fresh = false; if (Eyes == Look.Road) PickUp(); On = p; if (p == Page.Tailback && tailback == null) NewGame(); if (p == Page.Quiz && question == null) Ask(); if (p == Page.Horde && horde == null) NewHorde(); if (p == Page.Chat && chat == null && friends.Count > 0) chat = friends[0]; return true; }
        public bool TestMessage(string id) { foreach (var m in messages) if (m.id == id) { sent.Add(id); came[id] = Clock; var f = Friend(m.from); if (m.call) Ring(f, m); else Arrive(f, Fill(m.say), m); return true; } return false; }

        // ---- why, and until when
        public static readonly string[] Bets = { "Under 2 minutes", "2 to 5", "5 to 15", "Over 15 minutes" }; static readonly float[] Until = { 2f, 5f, 15f, 9999f };
        /// <summary>What the map knows, as it would say it.</summary>
        public string Why => string.IsNullOrEmpty(world.Holdup) ? "Nobody seems to know" : world.Holdup;
        public string Wait => world.WaitMinutes < 0f ? "No guess how long" : world.WaitMinutes < 1.5f ? "About a minute" : $"About {Mathf.RoundToInt(world.WaitMinutes)} minutes, says the map";
        public string Bet => bet < 0 ? "" : "You said " + Bets[bet].ToLowerInvariant() + (theirBet >= 0 ? $". {PartnerName} said {Bets[theirBet].ToLowerInvariant()}" : "");
        void HoldupChoices() { if (bet < 0 && !Moving) foreach (var b in Bets) choices.Add(C(b)); }
        void PlaceBet(int n) { bet = n - 1; betAt = Clock; theirBet = world.Passenger ? (bet + 1 + rng.Next(3)) % 4 : -1; }
        void BetOver()
        {
            float took = (Clock - rolling - betAt) / 60f; int was = 0; while (took > Until[was]) was++;
            Records.bets++; if (was == bet) Records.betsWon++; JustScored = true; string time = took < 1f ? "less than a minute" : $"{Mathf.RoundToInt(took)} minute{(Mathf.RoundToInt(took) == 1 ? "" : "s")}";
            Tell($"Moving again after {time}. " + (was == bet ? theirBet >= 0 ? $"{PartnerName} owes you a dollar" : "You called it" : was == theirBet ? $"You owe {PartnerName} a dollar" : "Nobody called it"), 6f); bet = theirBet = -1;
        }

        // ---- writing to somebody first
        readonly HashSet<PhoneOpener> used = new HashSet<PhoneOpener>(); PhoneOpener opening;
        List<PhoneOpener> Openers(PhoneFriend f) => f == null || f.Gone || Book.openers == null || Moving || jamFor <= 5f ? new List<PhoneOpener>() : Book.openers.Where(o => o.to == f.Def.id && !used.Contains(o)).Take(2).ToList();
        List<PhoneFriend> Writable() => friends.Where(f => !f.Gone && (Openers(f).Count > 0 || HasReplies(f))).Take(Most).ToList();
        public List<PhoneFriend> WhoList => Writable();

        void Opened(PhoneFriend f, PhoneOpener o, string text)
        {
            used.Add(o); f.Log.Add(new PhoneEntry { Text = text, Mine = true, Read = true, At = Clock }); f.LastAt = Clock; JustSent = true; Warm(f, .08f); if (string.IsNullOrEmpty(o.back)) return;
            outbox.Add((Clock + 6f + 8f * Roll(), f, Fill(o.back), new PhoneMessage { id = "open:" + f.Def.id + used.Count, from = f.Def.id, say = o.back, replies = o.replies, chatter = true }));
        }

        // ---- the game
        Tailback tailback; public Tailback Game => tailback; bool newBest; public bool NewBest => newBest; readonly HashSet<string> beaten = new HashSet<string>();
        public bool JustJoined { get; private set; } public bool JustCrashed { get; private set; }
        void NewGame() { tailback = new Tailback(rng.Next()); newBest = false; }
        void Play(float dt)
        {
            tailback.Step(dt); JustJoined = tailback.JustJoined; JustCrashed = tailback.JustOver; if (!tailback.JustOver) return;
            if (tailback.Score > Records.tailback) { Records.tailback = tailback.Score; newBest = JustScored = true; }
            // They have scores of their own, and opinions about yours.
            if (!world.NoPlan && Book.rivals != null) foreach (var r in Book.rivals) { var f = Friend(r.who); if (f == null || f.Gone || tailback.Score <= r.best || !beaten.Add(r.who)) continue; Warm(f, .1f); Later(f, r.beaten, 7f); break; }
        }
        void GameChoices() { if (Moving || tailback == null) return; if (!tailback.Over) { choices.Add(C("Left")); choices.Add(C("Right")); return; } choices.Add(C("Again")); if (Unread > 0) choices.Add(C($"Messages ({Unread})")); }
        void GameChoose(int n) { if (!tailback.Over) tailback.Turn(n == 1 ? -1 : 1); else if (n == 1) NewGame(); else { var f = LastUnread(); if (f != null) Open(f); } }
        /// <summary>The names on the board: theirs and yours, the best first.</summary>
        public List<(string name, int score, bool you)> Board { get { var l = new List<(string, int, bool)> { (DriverName.ToUpperInvariant(), Records.tailback, true) }; if (Book.rivals != null) foreach (var r in Book.rivals) { var f = Friend(r.who); if (f != null) l.Add((f.Def.name, r.best, false)); } return l.OrderByDescending(x => x.Item2).ToList(); } }

        // ---- the other game
        HonkHorde horde; public HonkHorde Horde => horde; public bool JustWon { get; private set; }
        void NewHorde() => horde = new HonkHorde(rng.Next(), Mathf.Max(1, Records.hordeLevel), Mathf.Max(0, Records.hordeCars), Records.hordeCoins);
        void PlayHorde(float dt)
        {
            horde.Step(dt); JustJoined = horde.JustGrew; JustCrashed = horde.JustHit; JustWon = horde.JustWon; if (horde.JustChanged) KeepHorde();
        }
        void KeepHorde() { Records.hordeLevel = horde.Level; Records.hordeCars = horde.Extra; Records.hordeCoins = horde.Coins; Records.hordeBest = Mathf.Max(Records.hordeBest, horde.Count); JustScored = true; }
        void HordeChoices() { if (Moving || horde == null) return; foreach (var t in horde.Buttons) choices.Add(C(t)); if (horde.Between && Unread > 0) choices.Add(C($"Messages ({Unread})")); }
        void HordeChoose(int n) { if (n > horde.Buttons.Count) { if (!horde.Between) return; var f = LastUnread(); if (f != null) Open(f); return; } horde.Press(n); if (horde.JustChanged) KeepHorde(); }

        // ---- the quiz
        RoadQuestion question; readonly List<int> order = new List<int>(); readonly List<int> deck = new List<int>(); int picked = -1, streak;
        public RoadQuestion Question => question; public int Streak => streak;
        /// <summary>-1 not answered yet, 1 right, 0 wrong.</summary>
        public int Answered => picked < 0 ? -1 : order[picked] == 0 ? 1 : 0;
        public bool JustRight { get; private set; } public bool JustWrong { get; private set; }
        void Ask()
        {
            if (deck.Count == 0) deck.AddRange(Enumerable.Range(0, Quiz.Count).OrderBy(_ => rng.Next())); question = Quiz[deck[0]]; deck.RemoveAt(0); picked = -1;
            order.Clear(); order.AddRange(Enumerable.Range(0, question.a.Length).OrderBy(_ => rng.Next()));
        }
        void QuizChoices() { if (Moving || question == null) return; if (picked >= 0) choices.Add(C("Next")); else foreach (int i in order) choices.Add(C(question.a[i])); }
        void QuizChoose(int n)
        {
            if (picked >= 0) { Ask(); return; } picked = n - 1; bool right = Answered == 1; Records.quizAsked++; if (right) { Records.quizRight++; streak++; JustRight = true; } else { streak = 0; JustWrong = true; } JustScored = true;
        }
    }
}
