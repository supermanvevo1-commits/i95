using System;
using System.Collections.Generic;
using UnityEngine;

namespace SurviveI95.Sim
{
    public enum OfficerKind { Book, Kind, Lazy, Crooked }
    public enum StopVerdict { None, Warning, Ticket, CourtDate, Arrest }

    /// <summary>What a traffic stop came to (8.5).</summary>
    public class StopResult
    {
        public StopVerdict Verdict;
        /// <summary>The tickets written, and what they add up to. A cash "fine" that never saw a receipt is separate.</summary>
        public readonly List<Charge> Tickets = new List<Charge>();
        public int Dollars, Points, Bribe;
        /// <summary>He wrote less than he clocked.</summary>
        public bool Reduced;
        /// <summary>You took his name and badge number; you gave him yours.</summary>
        public bool Reported, GaveNumber;
        /// <summary>How long it took on the game's clock.</summary>
        public float Minutes;
        public string Officer, Why;
        public Offense For;

        /// <summary>One line for the arrival card.</summary>
        public string Line
        {
            get
            {
                string what = Tickets.Count > 0 ? Tickets[0].What : Why;
                switch (Verdict)
                {
                    case StopVerdict.Warning: return Bribe > 0 ? $"${Bribe} cash to {Officer}, no receipt" : $"Let off with a warning by {Officer}";
                    case StopVerdict.Ticket: return $"{what}: ${Dollars}, {(Points == 0 ? "no points" : Points + " points")}" + (Tickets.Count > 1 ? $"  +{Tickets.Count - 1} more" : "");
                    case StopVerdict.CourtDate: return $"{Why}: a criminal court date";
                    case StopVerdict.Arrest: return $"{Why}: arrested";
                    default: return "";
                }
            }
        }
    }

    /// <summary>
    /// The talk at the window (8.5): the officer says something, you pick an answer, and what happens depends on who you are,
    /// who they are, and what you did. Plain C# with its own random numbers. The words are in Resources/Data/stops.json.
    /// Three beats: what you were doing, where you're going, then they run your license; a crooked officer adds a fourth.
    /// A warrant ends in handcuffs whatever you say, because an officer has no choice about it.
    /// </summary>
    public class StopTalk
    {
        [Serializable] public class Lines { public string on; public string[] say; }
        /// <summary>One thing you can say. who: only this driver has it ("" for everyone). The numbers are how each kind of officer takes it.</summary>
        [Serializable] public class Answer { public string beat, who, id, say; public float book, kind, lazy, crooked; }
        [Serializable] public class Script { public string[] officers; public Lines[] lines; public Answer[] answers; }

        static Script script;
        public static Script Words
        {
            get
            {
                if (script != null) return script;
                var asset = Resources.Load<TextAsset>("Data/stops");
                return script = asset == null ? new Script { officers = new[] { "Reyes" }, lines = new Lines[0], answers = new Answer[0] } : JsonUtility.FromJson<Script>(asset.text);
            }
        }

        // How often you meet each kind (judgment): most go by the book; a crooked one is rare.
        static readonly float[] KindOdds = { .5f, .25f, .2f, .05f };

        public readonly OfficerKind Kind;
        public readonly string Officer;
        public readonly Offense For;
        readonly DriverSheet who; readonly System.Random rng; readonly List<Offense> also; readonly float cash;
        /// <summary>How the officer feels about you, 0-1.</summary>
        public float Mood { get; private set; }
        /// <summary>What the officer is saying.</summary>
        public string Line { get; private set; }
        public readonly List<Answer> Answers = new List<Answer>();
        /// <summary>The officer is back in the car, running your license.</summary>
        public bool Checking { get; private set; }
        public bool Done => Result != null;
        public StopResult Result { get; private set; }
        string beat; bool wantsNumber, shaken; int ask;
        readonly bool fled;

        /// <summary>cash: what's in the wallet. knows: an officer you gave your number to put in a word.</summary>
        public StopTalk(DriverSheet driver, Offense cited, List<Offense> alsoSaw, System.Random random, float cash = 0f, bool knows = false, bool fled = false, OfficerKind? kind = null)
        {
            who = driver; For = cited; also = alsoSaw ?? new List<Offense>(); rng = random; this.cash = cash; this.fled = fled;
            Kind = kind ?? PickKind();
            Officer = "Trooper " + Words.officers[rng.Next(Words.officers.Length)];
            Mood = Kind == OfficerKind.Kind ? .6f : Kind == OfficerKind.Lazy ? .5f : Kind == OfficerKind.Crooked ? .4f : .42f;
            Mood += ((who != null ? who.police : .5f) - .5f) * .3f + (knows ? .25f : 0f);
            if (fled) { Finish(StopVerdict.Arrest, "Fleeing the police"); return; }
            Go("open", null); if (knows) Line = Say("knows") + " " + Line;
        }

        OfficerKind PickKind()
        {
            float r = (float)rng.NextDouble();
            for (int i = 0; i < KindOdds.Length; i++) { r -= KindOdds[i]; if (r <= 0f) return (OfficerKind)i; }
            return OfficerKind.Book;
        }

        static string Lower(OfficerKind k) => k.ToString().ToLowerInvariant();

        /// <summary>A line for the moment: this kind of officer's own, or anyone's.</summary>
        string Say(string on)
        {
            Lines pick = null;
            foreach (var l in Words.lines) if (l.on == on + "." + Lower(Kind)) pick = l; else if (l.on == on && pick == null) pick = l;
            if (pick == null || pick.say.Length == 0) return "";
            return pick.say[rng.Next(pick.say.Length)].Replace("{what}", Saw()).Replace("{cash}", ask.ToString());
        }

        /// <summary>What they stopped you for, as they'd say it.</summary>
        string Saw()
        {
            if (For.Kind != OffenseKind.Theft)
                switch (For.From)
                {
                    case Tip.Plane: return $"Our pilot timed you from the air: {For.Mph:0} in a {For.Limit:0}.";
                    case Tip.Reader: return "The plate reader lit up on you. You drove off on one of us.";
                    case Tip.Caller: return "We've had calls about a car like yours." + (For.Kind == OffenseKind.Speeding && For.Over < FloridaLaw.TicketOver ? " Driving like a maniac, they said." : " " + Seen());
                }
            return Seen();
        }
        string Seen()
        {
            switch (For.Kind)
            {
                case OffenseKind.Phone: return "I watched you read your phone for a good while there.";
                case OffenseKind.MoveOver: return "You went right past a stopped vehicle in the next lane. That's the Move Over law.";
                case OffenseKind.LeftLane: return "You were holding up the left lane with people stacked behind you.";
                case OffenseKind.Theft: return "A gas station clerk gave us this plate. Says you left without paying.";
                case OffenseKind.LaneSplit: return "You were riding between the lanes. That's not legal in Florida.";
                default: return $"I've got you at {For.Mph:0} in a {For.Limit:0}" + (For.Workers ? ", with a road crew out." : ".");
            }
        }

        void Go(string to, string before)
        {
            beat = to; Checking = to == "check"; Answers.Clear();
            string line = Say(to == "shake" ? wantsNumber ? "shake.number" : "shake.cash" : to);
            Line = string.IsNullOrEmpty(before) ? line : before + " " + line;
            foreach (var a in Words.answers)
            {
                bool here = a.beat == to || to == "shake" && a.beat == (wantsNumber ? "shake.number" : "shake.cash");
                if (here && (string.IsNullOrEmpty(a.who) || who != null && a.who == who.id)) Answers.Add(a);
            }
            // Your own answer first, and never more than four.
            Answers.Sort((a, b) => string.IsNullOrEmpty(a.who) == string.IsNullOrEmpty(b.who) ? Array.IndexOf(Words.answers, a) - Array.IndexOf(Words.answers, b) : string.IsNullOrEmpty(a.who) ? 1 : -1);
            if (Answers.Count > 4) Answers.RemoveRange(4, Answers.Count - 4);
        }

        /// <summary>You say it.</summary>
        public void Pick(int i)
        {
            if (Done || Checking || i < 0 || i >= Answers.Count) return;
            var a = Answers[i];
            float how = Kind == OfficerKind.Book ? a.book : Kind == OfficerKind.Kind ? a.kind : Kind == OfficerKind.Lazy ? a.lazy : a.crooked;
            Mood = Mathf.Clamp01(Mood + how);
            string reply = Say(how > .04f ? "good" : how < -.04f ? "bad" : "flat");
            if (beat == "open") Go("why", reply);
            else if (beat == "why") Go("check", reply);
            else if (beat == "shake") Shaken(a.id);
        }

        /// <summary>The license came back.</summary>
        public void CheckDone()
        {
            if (!Checking || Done) return;
            Checking = false;
            if (who != null && who.standing == "warrant") { Finish(StopVerdict.Arrest, "A warrant in Broward"); return; }
            if (Kind == OfficerKind.Crooked && !shaken)
            {
                shaken = true;
                int full = FloridaLaw.Of(For, Before).Dollars;
                ask = Mathf.Clamp(Mathf.RoundToInt(full * .4f / 20f) * 20, 40, 200);
                wantsNumber = cash < ask || rng.NextDouble() < .4;
                Go("shake", null); return;
            }
            Decide();
        }

        int Before => who != null ? who.phoneTickets : 0;

        /// <summary>Cash with no receipt, or your number. You can pay, refuse, record it, or make one up.</summary>
        void Shaken(string id)
        {
            switch (id)
            {
                case "pay": Finish(StopVerdict.Warning, null); Result.Bribe = ask; break;
                case "number": Finish(StopVerdict.Warning, null); Result.GaveNumber = true; break;
                // A made-up number works unless he tries it while he's standing there.
                case "fake": if (rng.NextDouble() < .7) Finish(StopVerdict.Warning, null); else { Write(false); Line = Say("caught"); } break;
                // A phone pointed at him mostly ends it. Some write the ticket anyway.
                case "record": if (rng.NextDouble() < .65) { Finish(StopVerdict.Warning, null); Line = Say("recorded"); } else Write(false); Result.Reported = true; break;
                default: Write(false); if (id == "report") Result.Reported = true; break;
            }
        }

        /// <summary>How bad it is, 0 for the little things.</summary>
        float Severity()
        {
            if (For.Kind == OffenseKind.Speeding) return (For.Over >= 30 ? .4f : For.Over >= 20 ? .22f : For.Over >= 15 ? .1f : 0f) + (For.Workers ? .2f : 0f);
            return For.Kind == OffenseKind.MoveOver ? .15f : For.Kind == OffenseKind.LaneSplit ? .1f : .05f;
        }

        void Decide()
        {
            float score = Mood - Severity() - (who != null && who.standing == "points" ? .05f : 0f) + ((float)rng.NextDouble() - .5f) * .4f;
            // Knowingly driving on a suspended license is a misdemeanor (s. 322.34(2)), and so is dangerous excessive speeding
            // (s. 316.1922): the officer can take you in, or hand you a date with a judge.
            if (who != null && who.standing == "suspended") { Finish(score > .55f ? StopVerdict.CourtDate : StopVerdict.Arrest, "Driving on a suspended license"); return; }
            if (FloridaLaw.Of(For, Before).Crime) { Finish(score > (For.Kind == OffenseKind.Theft ? .2f : .5f) ? StopVerdict.CourtDate : StopVerdict.Arrest, FloridaLaw.Of(For, Before).What); return; }
            if (For.Kind == OffenseKind.Speeding && For.Over < FloridaLaw.TicketOver) { Finish(StopVerdict.Warning, null); return; } // stopped on a call, and they saw nothing
            if (score > (Kind == OfficerKind.Lazy ? .55f : .62f)) { Finish(StopVerdict.Warning, null); return; }
            Write(score > .42f);
        }

        void Write(bool reduce)
        {
            var cited = For;
            // The usual favor: "I'll put you down for nine over." No points off for trying it with a crime.
            bool less = reduce && For.Kind == OffenseKind.Speeding && For.Over >= 10 && For.Over < FloridaLaw.CourtOver;
            if (less) cited = new Offense { Kind = OffenseKind.Speeding, Mph = For.Limit + 9f, Limit = For.Limit, WorkZone = For.WorkZone, Workers = For.Workers };
            var first = FloridaLaw.Of(cited, Before);
            if (first.Crime) { Finish(StopVerdict.CourtDate, first.What); return; }
            Finish(StopVerdict.Ticket, first.What);
            Result.Reduced = less; Result.Tickets.Add(first);
            // By the book, and you were rude: everything else they saw goes on a second one.
            if (Kind == OfficerKind.Book && Mood < .35f)
                foreach (var o in also) { var c = FloridaLaw.Of(o, Before); if (c.Crime || o.Kind == For.Kind || c.Dollars <= 0) continue; Result.Tickets.Add(c); break; }
            foreach (var c in Result.Tickets) { Result.Dollars += c.Dollars; Result.Points += c.Points; }
            if (less) Line = Say("reduced");
        }

        void Finish(StopVerdict verdict, string why)
        {
            Answers.Clear(); Checking = false; beat = "done";
            Result = new StopResult { Verdict = verdict, Officer = Officer, Why = why ?? "", For = For, Minutes = verdict == StopVerdict.Warning ? 7f : verdict == StopVerdict.Ticket ? 12f : 18f };
            Line = Say(fled ? "fled" : verdict == StopVerdict.Arrest && who != null && who.standing == "warrant" ? "warrant" : verdict.ToString().ToLowerInvariant());
        }
    }
}
