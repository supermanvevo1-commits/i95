using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace SurviveI95.Sim
{
    /// <summary>The people in the phone (M7e): when they write, how they take your answers, and what you promised them.</summary>
    public partial class Phone
    {
        readonly List<PhoneFriend> friends = new List<PhoneFriend>(); public IReadOnlyList<PhoneFriend> Friends => friends;
        readonly HashSet<string> sent = new HashSet<string>(); readonly Dictionary<string, (int reply, float at)> answered = new Dictionary<string, (int, float)>(); readonly Dictionary<string, float> came = new Dictionary<string, float>();
        readonly List<(float at, PhoneFriend who, string text, PhoneMessage from)> outbox = new List<(float, PhoneFriend, string, PhoneMessage)>();
        readonly List<PhonePromise> promises = new List<PhonePromise>(); public IReadOnlyList<PhonePromise> Promises => promises;
        PhoneFriend chat; public PhoneFriend Chat => chat;
        PhoneReply typing; float typed; bool roughType; readonly StringBuilder letters = new StringBuilder();
        float lastBuzz = -99f, nextChatter = 70f; bool gossiped;
        /// <summary>Whose message came last.</summary>
        public PhoneFriend LastFrom { get; private set; }
        public int Kept { get; private set; }
        public int Broken { get; private set; }
        public int Messages { get; private set; }
        public int Unread { get { int n = 0; foreach (var f in friends) n += f.Unread; return n; } }
        /// <summary>What is on the line being typed, and the whole of it.</summary>
        public string TypedSoFar => typing == null ? "" : letters.ToString();
        public bool IsTyping => typing != null;
        public float TypingLeft => typing == null ? 0f : Mathf.Max(0f, (typing.say.Length - typed) / Speed);
        float Speed => Rules.Typing * Mathf.Max(.2f, Book.typing <= 0f ? 1f : Book.typing);
        float TypeSeconds(string say) => Mathf.Max(1f, say.Length / Speed);

        PhoneFriend Friend(string id) => friends.Find(f => f.Def.id == id);
        List<PhoneFriend> Recent() => friends.Where(f => f.Log.Count > 0).OrderByDescending(f => f.LastAt).Take(Most).ToList();
        PhoneFriend LastUnread() => friends.Where(f => f.Unread > 0).OrderByDescending(f => f.LastAt).FirstOrDefault();
        public List<PhoneFriend> Inbox => Recent();
        void Open(PhoneFriend f) { fresh = false; chat = f; On = Page.Chat; readFor = 0f; }
        string Line(string[] from) => from == null || from.Length == 0 ? "" : from[rng.Next(from.Length)];

        string Fill(string s, PhoneFriend to = null, string said = null) => (s ?? "").Replace("{eta}", Mathf.Max(1, Mathf.RoundToInt(world.MinutesLeft)).ToString()).Replace("{miles}", Mathf.Max(1, Mathf.RoundToInt(world.MilesLeft)).ToString()).Replace("{place}", string.IsNullOrEmpty(world.Place) ? "Miami" : world.Place).Replace("{due}", world.Due ?? "").Replace("{said}", said ?? "").Replace("{mph}", Mathf.RoundToInt(world.Mph).ToString());

        // ---------------------------------------------------------------- when people write

        /// <summary>Minutes of story: the clock, or how far you've come at an ordinary pace, whichever is further, so a fast driver hears it all too.</summary>
        float StoryMinutes => Mathf.Max(Clock / 60f, world.MilesDriven / 62f * 60f);

        bool Due(PhoneMessage m)
        {
            if (sent.Contains(m.id) || m.chatter) return false; var f = Friend(m.from); if (f == null || f.Gone) return false;
            if (!string.IsNullOrEmpty(m.needs) && !Met(m.needs)) return false;
            if (!string.IsNullOrEmpty(m.after)) return came.TryGetValue(m.after, out var at) && Clock - at >= Mathf.Max(5f, m.delay);
            if (!string.IsNullOrEmpty(m.on)) return events.TryGetValue(m.on, out var ev) && Clock - ev >= m.delay && Clock - ev < m.delay + 150f;
            if (m.left > 0f) return world.MilesLeft <= m.left; if (m.at > 0f) return world.RouteS >= m.at; return m.minute > 0f && StoryMinutes >= m.minute;
        }

        /// <summary>"id:2" the second answer was given; "id:none" two minutes have gone by with none; "id:any" any answer. A "!" in front turns it around.</summary>
        bool Met(string needs)
        {
            foreach (var part in needs.Split(','))
            {
                bool not = part.StartsWith("!"); var p = (not ? part.Substring(1) : part).Split(':'); bool was = answered.TryGetValue(p[0], out var a);
                bool met = p.Length < 2 || p[1] == "any" ? was : p[1] == "none" ? !was && came.TryGetValue(p[0], out var at) && Clock - at > 120f : was && int.TryParse(p[1], out int n) && a.reply == n - 1;
                if (met == not) return false;
            }
            return true;
        }

        void People(float dt)
        {
            Outcomes(dt);
            // Nobody writes in the first minute, right after a crash, during a call, or on top of the last one.
            if (Clock < 45f || Clock - lastBuzz < (EyesDown && On == Page.Chat && outbox.Exists(o => o.who == chat) ? 2.5f : Lingering ? 7f : 20f) || Clock - crashAt < 25f || InCall || Ringing) return;
            for (int i = 0; i < outbox.Count; i++) if (outbox[i].at <= Clock && !(outbox[i].from != null && Asks(outbox[i].who))) { var o = outbox[i]; outbox.RemoveAt(i); if (o.who.Gone && o.from == null && o.text != null && !o.who.Def.enough.Contains(o.text)) return; Arrive(o.who, o.text, o.from); return; }
            foreach (var m in messages) if (Due(m)) { sent.Add(m.id); came[m.id] = Clock; var f = Friend(m.from); if (m.call) Ring(f, m); else Arrive(f, Fill(m.say), m); return; }
            // Family chatter fills the quiet stretches, sooner when you're stuck and have the time.
            if (Clock < nextChatter && jamFor < 25f || HoldingTalk || came.Count == 0 && Clock < 200f && jamFor < 25f) return; // nobody opens a trip with small talk
            mayWrite.Clear();
            // Anyone may be next; what each of them has to say comes in its own order.
            foreach (var m in messages) if (m.chatter && !sent.Contains(m.id) && !Friend(m.from).Gone && !Asks(Friend(m.from)) && !mayWrite.Exists(o => o.from == m.from) && (string.IsNullOrEmpty(m.needs) || Met(m.needs)) && (chatty || jamFor >= 25f)) mayWrite.Add(m);
            if (mayWrite.Count == 0) return; var next = (Lingering ? mayWrite.Find(m => m.from == chat.Def.id) : null) ?? mayWrite[rng.Next(mayWrite.Count)]; sent.Add(next.id); came[next.id] = Clock; nextChatter = Clock + Mathf.Lerp(45f, 95f, Roll()); Arrive(Friend(next.from), Fill(next.say), next);
        }
        readonly List<PhoneMessage> mayWrite = new List<PhoneMessage>(), messages = new List<PhoneMessage>(), talks = new List<PhoneMessage>(); readonly HashSet<string> talked = new HashSet<string>(); bool chatty;
        /// <summary>In the middle of a conversation, looking at it: nobody else starts one.</summary>
        bool HoldingTalk => EyesDown && On == Page.Chat && chat != null && (typing != null || HasReplies(chat) || outbox.Exists(o => o.who == chat));
        /// <summary>They've asked something that matters and are waiting: small talk can wait too.</summary>
        static bool Asks(PhoneFriend f) => f.Open != null && !f.Open.From.chatter;
        /// <summary>Standing still, still looking at someone's page: they think of something else to say.</summary>
        bool Lingering => EyesDown && On == Page.Chat && chat != null && jamFor >= 25f;
        /// <summary>They're typing: the three dots.</summary>
        public bool WritingBack(PhoneFriend f) => f != null && outbox.Exists(o => o.who == f && o.at - Clock < 4f && !string.IsNullOrEmpty(o.text));

        /// <summary>This driver's own people, and a few of the strangers who have everyone's number.</summary>
        void Gather(int seed)
        {
            messages.AddRange(Book.messages); if (Book.talks != null) talks.AddRange(Book.talks); chatty = Book.messages.Any(m => m.chatter); if (Book.strangers == null) return;
            var pick = new System.Random(seed * 31 + 7); foreach (var s in Book.strangers.OrderBy(_ => pick.Next()).Take(3).ToList()) { foreach (var c in s.contacts) friends.Add(new PhoneFriend { Def = c, Feel = c.feel }); messages.AddRange(s.messages); if (s.talks != null) talks.AddRange(s.talks); }
        }

        void Later(PhoneFriend f, string text, float seconds) { if (!string.IsNullOrEmpty(text)) outbox.Add((Clock + seconds, f, text, null)); }

        void Arrive(PhoneFriend f, string text, PhoneMessage m)
        {
            // They write again and you never answered the last one: that's an answer too.
            if (f.Open != null && f.Open.From != null && m != null && !m.chatter && !f.Open.From.chatter && !f.Open.From.quiet && HasReplies(f)) { f.Ignored++; Warm(f, -.17f); if (f.Gone) return; }
            var e = new PhoneEntry { Text = text, At = Clock, From = m, Photo = m != null && m.photo }; f.Log.Add(e); f.LastAt = Clock; f.Unread++; Messages++; lastBuzz = Clock; LastFrom = f;
            if (m != null && (m.replies != null && m.replies.Length > 0 || m.quiet)) { f.Open = e; }
            if (MessagesQuiet) return;
            JustBuzzed = true; if (Where == Spot.Passenger) { samAt = Mathf.Max(samAt, Clock + 3f); return; }
            if (EyesDown && !OwnLook && On == Page.Chat && chat == f) return; // you're watching it come in
            bool group = !string.IsNullOrEmpty(f.Def.group) && f.Def.noCalls;
            if (Rules.ReadAloud && !e.Photo && !group) { Say(f.Def.name, text); Seen(f, e, true); if (HasReplies(f)) Ask(f); }
            else if (DashReads) { if (e.Photo) Tell(f.Def.name + " sent a photo"); else if (!group) { asked = f; askedUntil = Clock + 15f; answering = false; Tell(f.Def.name + " wrote.  1  HEAR IT", 15f); } }
        }

        // ---------------------------------------------------------------- reading

        float readFor;
        void Reading(float dt)
        {
            if (Eyes != Look.Phone || On != Page.Chat || chat == null || typing != null) return;
            var next = chat.Log.Find(e => !e.Mine && !e.Read); if (next == null) return;
            readFor += dt; if (readFor < Mathf.Max(.6f, next.Text.Length / 21f)) return; // about 250 words a minute
            readFor = 0f; Seen(chat, next, false); JustRead = true;
        }

        void Seen(PhoneFriend f, PhoneEntry e, bool heard) { if (e.Read) return; e.Read = true; e.Heard = heard; e.ReadAt = Clock; f.Unread = Mathf.Max(0, f.Unread - 1); }

        // ---------------------------------------------------------------- answering

        bool HasReplies(PhoneFriend f) => f != null && f.Open != null && f.Open.From.replies != null && f.Open.From.replies.Length > 0;

        void ChatChoices()
        {
            if (chat == null) return;
            if (HasReplies(chat) && chat.Open.Read) foreach (var r in chat.Open.From.replies.Take(Most)) { string say = Fill(r.say); choices.Add(C(say, TypeSeconds(say))); }
            else { foreach (var o in Openers(chat)) { string say = Fill(o.say); choices.Add(C(say, TypeSeconds(say))); } if (!chat.Def.noCalls) choices.Add(C("Call " + chat.Def.name)); }
        }

        void ChatChoose(int n)
        {
            if (HasReplies(chat) && chat.Open.Read) { var r = chat.Open.From.replies[n - 1]; typing = new PhoneReply { say = Fill(r.say), wrong = r.wrong, promise = r.promise, then = r.then, go = r.go, cost = r.cost, feel = r.feel, value = r.value }; typedFor = chat; typedAs = n - 1; typed = 0f; opening = null; letters.Clear(); return; }
            var first = Openers(chat); if (n <= first.Count) { opening = first[n - 1]; typing = new PhoneReply { say = Fill(opening.say) }; typedFor = chat; typedAs = 0; typed = 0f; letters.Clear(); }
            else if (!chat.Def.noCalls) Dial(chat);
        }
        PhoneFriend typedFor; int typedAs;

        // Letters appear only while your eyes are on them.
        void Letters(float dt)
        {
            if (typing == null || Eyes != Look.Phone || OwnLook) return;
            float seconds = TypeSeconds(typing.say); typed += typing.say.Length / seconds * dt;
            while (letters.Length < Mathf.Min(typing.say.Length, (int)typed))
            {
                char c = typing.say[letters.Length]; float slip = (Book.typos ? .035f : 0f) + Rules.Typos * Mathf.Clamp01(world.Rough);
                letters.Append(char.IsLetter(c) && Roll() < slip ? Near(c) : c);
            }
            if (typed < typing.say.Length) return;
            var r = typing; typing = null; if (opening != null) { var o = opening; opening = null; Opened(typedFor, o, letters.ToString()); return; }
            Answer(typedFor, typedAs, r, letters.ToString(), false);
        }

        static readonly string[] Rows = { "qwertyuiop", "asdfghjkl", "zxcvbnm" };
        char Near(char c)
        {
            char low = char.ToLowerInvariant(c); foreach (var row in Rows) { int i = row.IndexOf(low); if (i < 0) continue; int j = i == 0 ? 1 : i == row.Length - 1 ? i - 1 : i + (Roll() < .5f ? -1 : 1); return char.IsUpper(c) ? char.ToUpperInvariant(row[j]) : row[j]; }
            return c;
        }

        void Answer(PhoneFriend f, int which, PhoneReply r, string text, bool spoken)
        {
            var to = f.Open; if (to == null) return; float took = Clock - to.At; f.Open = null; f.Answered++;
            f.Log.Add(new PhoneEntry { Text = text, Mine = true, Read = true, At = Clock, Meant = text == r.say ? null : r.say }); f.LastAt = Clock; JustSent = true; answered[to.From.id] = (which, Clock);
            float feel = r.feel; if (to.From.chatter) feel *= feel > 0f ? .4f : 1f; else if (took < 75f && r.feel > .04f) feel += .08f; // small talk is nice, but it isn't what counts
            if (r.Curt && !f.Def.easy) { f.Curt++; if (f.Curt > 1) { feel -= .18f; if (f.Curt == 2) Later(f, Line(f.Def.curt), 14f); } }
            if (to.From.quiet) { feel -= .25f; if (Moving) Later(f, Line(f.Def.texting), 10f); } // she said not to
            Warm(f, feel);
            if (!string.IsNullOrEmpty(r.promise)) Promise(f, r);
            if (r.cost > 0f) { Spent += r.cost; JustPaid = r.cost; Tell("You paid $" + r.cost.ToString(r.cost % 1f > 0f ? "0.00" : "0", System.Globalization.CultureInfo.InvariantCulture)); }
            // Watching for it, it comes in seconds; otherwise when they get to it.
            float soon = Eyes == Look.Phone ? 2.5f + 2.5f * Roll() : 8f + 8f * Roll(); bool back = !string.IsNullOrEmpty(r.then); if (back) Later(f, Fill(r.then), soon);
            if (!LeadTo(r.go, back ? soon + 5f : soon) && !back && r.feel > 0f && !r.Curt) f.Log[f.Log.Count - 1].Liked = true;
        }
        /// <summary>Dollars that went out through the phone, all together and on this step.</summary>
        public float Spent { get; private set; } public float JustPaid { get; private set; }

        // Where an answer leads: the next thing said, by them or by someone they told. Once a trip, however many ways lead there.
        bool LeadTo(string id, float after)
        {
            if (string.IsNullOrEmpty(id) || talked.Contains(id)) return false; var t = talks.Find(x => x.id == id); var f = t == null ? null : Friend(t.from); if (f == null || f.Gone) return false; talked.Add(id);
            outbox.Add((Clock + after, f, Fill(t.say), new PhoneMessage { id = t.id, from = t.from, say = t.say, replies = t.replies, photo = t.photo, chatter = true })); return true;
        }

        void Warm(PhoneFriend f, float by)
        {
            bool was = f.Gone; f.Feel = Mathf.Clamp(f.Feel + by, -1f, 1f); if (was || f.Feel > -.7f) return;
            f.Gone = true; outbox.RemoveAll(o => o.who == f); Later(f, Line(f.Def.enough), 9f); // the last thing they say
        }

        // ---------------------------------------------------------------- answering out loud, through the car

        PhoneFriend asked; float askedUntil; bool answering;
        void Ask(PhoneFriend f) { asked = f; answering = true; askedUntil = Mathf.Max(Clock, sayUntil) + 14f; }

        void SpokenChoices()
        {
            if (asked == null || Clock > askedUntil) return;
            if (!answering) { choices.Add(C("Hear it")); return; }
            if (DashReads && HasReplies(asked)) foreach (var r in asked.Open.From.replies.Take(Most)) choices.Add(C(Fill(r.say)));
        }

        void SpokenChoose(int n)
        {
            if (!answering) { ReadOut(asked); return; }
            var f = asked; var r = f.Open.From.replies[n - 1]; string meant = Fill(r.say), text = meant; asked = null; Say(DriverName, meant);
            if (!string.IsNullOrEmpty(r.wrong) && Roll() < Rules.Misheard) { text = Fill(r.wrong); Tell("Sent: “" + text + "”", 6f); } else Tell("Sent", 2f);
            bool wrong = text != meant; Answer(f, n - 1, new PhoneReply { say = meant, promise = wrong ? null : r.promise, then = wrong ? "what" : r.then, go = wrong ? null : r.go, cost = wrong ? 0f : r.cost, value = r.value, feel = wrong ? Mathf.Min(0f, r.feel) - .05f : r.feel }, text, true);
        }

        /// <summary>The car reads someone's messages out loud. Everyone in it hears.</summary>
        void ReadOut(PhoneFriend f)
        {
            bool any = false; foreach (var e in f.Log) if (!e.Mine && !e.Read) { any = true; Say(f.Def.name, e.Photo ? "sent a photo" : e.Text); Seen(f, e, true); }
            if (!any) { var last = f.Log.FindLast(e => !e.Mine); if (last != null) Say(f.Def.name, last.Photo ? "sent a photo" : last.Text); }
            if (HasReplies(f)) Ask(f); else asked = null;
        }

        // Whoever has the phone reads it out and answers in their own words.
        void SamHasIt()
        {
            if (Clock < samAt || InCall || Ringing) return; var f = LastUnread(); if (f == null) return;
            foreach (var e in f.Log) if (!e.Mine && !e.Read) { Say(PartnerName, $"{f.Def.name} says: {(e.Photo ? "it's a photo" : "“" + e.Text + "”")}"); Seen(f, e, true); }
            samAt = Clock + 16f; if (!HasReplies(f)) return;
            var to = f.Open; f.Open = null; answered[to.From.id] = (-1, Clock); f.Log.Add(new PhoneEntry { Text = f.MetSam ? "still " + PartnerName + ". still driving. all good" : "this is " + PartnerName + ", they're driving", Mine = true, Read = true, BySam = true, At = Clock }); f.LastAt = Clock;
            if (!f.MetSam) { f.MetSam = true; Later(f, Line(f.Def.sam), 12f); }
        }

        // ---------------------------------------------------------------- what comes of it

        void Outcomes(float dt)
        {
            foreach (var f in friends)
            {
                var e = f.Open; if (e == null || f.Gone) continue; bool chatter = e.From.chatter;
                if (e.From.quiet)
                {
                    // Told not to answer: saying nothing for two minutes is the right thing.
                    if (Clock - e.At > 120f) { f.Open = null; if (e.Read) Warm(f, .15f); }
                }
                else if (chatter) { if (Clock - e.At > 150f) f.Open = null; }
                else if (e.Read && Clock - e.ReadAt > 120f && !(typing != null && typedFor == f)) { f.Open = null; f.Ignored++; Warm(f, -.3f); if (!f.Gone) Later(f, Line(f.Def.ignored), 2f); Gossip(f); }
                else if (!e.Read && Clock - e.At > 210f && !f.Worried) { f.Worried = true; Later(f, Line(f.Def.worried), 1f); }
                else if (!e.Read && Clock - e.At > 420f) { f.Open = null; f.Ignored++; Warm(f, -.22f); Gossip(f); }
            }
            for (int i = promises.Count - 1; i >= 0; i--) Check(promises[i], dt);
        }

        // People in the same family tell each other.
        void Gossip(PhoneFriend about)
        {
            if (gossiped || string.IsNullOrEmpty(about.Def.group) || about.Def.noCalls) return;
            foreach (var f in friends) if (f != about && !f.Gone && f.Def.group == about.Def.group && !f.Def.noCalls) { gossiped = true; Warm(f, -.08f); Later(f, Line(f.Def.gossip).Replace("{who}", about.Def.name), 35f); return; }
        }

        void Promise(PhoneFriend f, PhoneReply r)
        {
            var p = new PhonePromise { To = f, Kind = r.promise, Said = r.say, MadeAt = Clock, Value = r.value };
            switch (r.promise)
            {
                case "near": if (world.MilesLeft > r.value) Caught(f, r.say, 40f); return; // "close": is it true?
                case "stopped": if (Moving) Caught(f, r.say, 15f); return;
                case "arrive": p.By = Clock + (r.value > 0f ? r.value : world.MinutesLeft) * 60f + 180f; break;
                case "slow": p.By = Clock + Mathf.Max(3f, r.value) * 60f; break;
                case "call": p.By = Clock + 60f * 60f; break;
                default: return;
            }
            promises.RemoveAll(o => o.To == f && o.Kind == p.Kind); promises.Add(p);
        }

        // A lie comes out if they can see where you are, and now and then anyway.
        void Caught(PhoneFriend f, string said, float after) { if (!f.Def.sees && Roll() > .35f) return; Warm(f, -.4f); Broken++; f.Lied++; if (!f.Gone) Later(f, Fill(Line(f.Def.caught), f, said), after); }

        void Check(PhonePromise p, float dt)
        {
            bool broke = false, kept = false;
            if (p.Kind == "slow") { p.Over = world.LimitMph > 0f && world.Mph > world.LimitMph + 10f ? p.Over + dt : 0f; if (p.Over > 4f) { promises.Remove(p); Caught(p.To, p.Said, 12f); return; } kept = Clock > p.By; }
            else if (p.Kind == "call")
            {
                if (p.Value > 0f && p.Over <= 0f) { if (world.RouteS >= p.Value) { p.Over = 1f; p.By = Clock + 240f; } }
                if (p.To.CalledAt > p.MadeAt && (p.Value <= 0f || p.Over > 0f)) kept = true; else broke = Clock > p.By;
            }
            else broke = Clock > p.By;
            if (broke) Settle(p, false); else if (kept) Settle(p, true);
        }

        void Settle(PhonePromise p, bool kept)
        {
            promises.Remove(p); if (kept) { Kept++; Warm(p.To, .3f); if (p.Kind != "arrive") Later(p.To, Line(p.To.Def.kept), 6f); }
            else { Broken++; p.To.Lied++; Warm(p.To, -.5f); if (!p.To.Gone) Later(p.To, Fill(Line(p.To.Def.broke), p.To, p.Said), 3f); }
        }

        // ---------------------------------------------------------------- how it ended

        /// <summary>The trip is over: what was promised is settled, and one line comes from whoever mattered most.</summary>
        public string Arrive(float minutesLate, out string from)
        {
            LookUp(); if (Where == Spot.Hand) Where = Spot.Mount; typing = null; HangUp();
            for (int i = promises.Count - 1; i >= 0; i--) if (promises[i].Kind == "arrive") Settle(promises[i], Clock <= promises[i].By); else promises.RemoveAt(i);
            outbox.Clear(); from = ""; if (friends.Count == 0 || Book.endings.Length == 0) return "";
            string when = minutesLate <= 2f ? "intime" : "late";
            foreach (var f in friends.OrderByDescending(f => f.Def.weight * (.6f + Mathf.Abs(f.Feel) + (f.Lied > 0 ? 2.5f : 0f))))
            {
                string feel = f.Feel < 0f || f.Feel < f.Def.feel - .1f ? "bad" : "good"; // how you left it, against how you found it
                if (f.Lied > 0) foreach (var e in Book.endings) if (e.with == f.Def.id && e.feel == "lied") { from = f.Def.name; return e.say; }
                foreach (var e in Book.endings) if (e.with == f.Def.id && (string.IsNullOrEmpty(e.when) || e.when == when) && (string.IsNullOrEmpty(e.feel) || e.feel == feel)) { from = f.Def.name; return e.say; }
            }
            return "";
        }

        public string People()
        {
            var sb = new StringBuilder(); foreach (var f in friends) sb.AppendLine(FormattableString.Invariant($"  {f.Def.name}: {f.Mood} ({f.Feel:+0.00;-0.00;0.00}) lines={f.Log.Count} unread={f.Unread} answered={f.Answered} ignored={f.Ignored}{(f.Open != null ? " waiting" : "")}{(f.Gone ? " GONE" : "")}"));
            sb.Append($"  promises open={promises.Count} kept={Kept} broken={Broken}"); return sb.ToString();
        }
    }
}
