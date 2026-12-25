using System;
using System.Collections.Generic;
using UnityEngine;

namespace SurviveI95.Sim
{
    /// <summary>What the phone needs to know about the drive, each step.</summary>
    public struct PhoneWorld
    {
        public float Mph, LimitMph, BrakeG, SideG, Hit, Rough, RouteS, MilesLeft, MilesDriven, MinutesLeft, MinutesLate;
        /// <summary>Meters to the ramp being aimed for, and what its sign says (empty when there's none ahead).</summary>
        public float ToExit; public string Exit, Place, Due;
        /// <summary>In a standstill: what stopped it and the map's guess in minutes (below 0: none); how far the car ahead is, and whether someone waits behind you.</summary>
        public string Holdup; public float WaitMinutes, Gap; public bool Holding;
        public bool WorkZone, Passenger, Bike, DashScreen, Night, NoPlan;
    }

    /// <summary>
    /// The phone every driver has (M7e): where it is, whether your eyes are on it, what's on its screen, who has written and
    /// how they feel about how you answered. Looking down lasts exactly as long as you hold it there; letters are typed only
    /// while you look. What you promise is checked against the real drive. Plain C#, a fixed step and its own random numbers,
    /// like the rest of the sim, so a whole trip's messages can be run without the game (PhoneBench) and co-op can share it.
    /// PhoneChat.cs has the people, PhoneCalls.cs the calls.
    /// </summary>
    public partial class Phone
    {
        public enum Spot { Mount, Hand, Floor, Passenger }
        public enum Look { Road, Phone, Dash, Floor }
        public enum Page { Home, Map, Messages, Chat, Calls, Quiet, Call, Stuck, Holdup, Who, Tailback, Quiz, Horde }

        public readonly PhoneBook Book; public PhoneRules Rules; public readonly string Driver;
        readonly System.Random rng; PhoneWorld world;

        /// <summary>Seconds since the trip began, on the phone's own clock (it stops when the game does).</summary>
        public float Clock { get; private set; }
        public Spot Where { get; private set; }
        /// <summary>What the eyes are on.</summary>
        public Look Eyes { get; private set; }
        /// <summary>The driver looked by themselves (Tee), and will look up by themselves.</summary>
        public bool OwnLook { get; private set; }
        public Page On { get; private set; } = Page.Map;
        public bool EyesDown => Eyes == Look.Phone || Eyes == Look.Floor;
        public bool EyesAside => Eyes == Look.Dash;
        public bool InHand => Where == Spot.Hand || Eyes == Look.Floor;
        public bool MessagesQuiet { get; private set; }
        public bool CallsQuiet { get; private set; }
        public bool DashBroken;
        public bool Moving => world.Mph > 3f;
        /// <summary>Dark outside: the screen turns dark too.</summary>
        public bool Night => world.Night;
        /// <summary>When you're expected, and whether the open page has a message waiting for one of its answers.</summary>
        public string DueAt => world.Due ?? ""; public bool HasAnswers => HasReplies(chat);
        /// <summary>The car's screen is showing the phone.</summary>
        public bool OnDash => world.DashScreen && !DashBroken && Rules.Dashboard != PhoneRules.Dash.Off && (Where == Spot.Mount || Where == Spot.Passenger);
        bool DashReads => OnDash && Rules.Dashboard == PhoneRules.Dash.Everything;

        // ---- things that happened on this step, for sounds and pictures
        public bool JustBuzzed { get; private set; }
        public bool JustRang { get; private set; }
        public bool JustChimed { get; private set; }
        public bool JustDropped { get; private set; }
        public bool JustSent { get; private set; }
        public bool JustRead { get; private set; }
        public bool JustLookedDown { get; private set; }
        public bool JustPutBack { get; private set; }
        /// <summary>Said out loud (a call, or the car reading a message): who, what, for how long. The game shows it as a subtitle.</summary>
        public readonly Queue<(string who, string line, float seconds)> Spoken = new Queue<(string, string, float)>();
        /// <summary>Short words for the top of the screen: a direction, who wrote, what fell.</summary>
        public string Toast { get; private set; } = "";
        public float ToastUntil { get; private set; } = -1f;
        /// <summary>Someone is talking, on a call or through the car: the radio goes down.</summary>
        public bool Talking => InCall || Clock < sayUntil || Clock < chimeUntil;
        float sayUntil = -1f, chimeUntil = -1f;

        // ---- what it cost
        /// <summary>Seconds the driver's eyes were on the phone while moving: on messages, on the map, and either in a work zone.</summary>
        public float SecondsTexting { get; private set; }
        public float SecondsMap { get; private set; }
        public float SecondsInZone { get; private set; }
        public float LongestLook { get; private set; }
        /// <summary>How long the eyes have been down this time.</summary>
        public float DownFor { get; private set; }
        public int Looks { get; private set; }
        public int Drops { get; private set; }

        public Phone(string driver, PhoneBook book, PhoneRules rules, int seed = 1)
        {
            Driver = driver; Book = book; Rules = rules ?? new PhoneRules(); rng = new System.Random(seed); directions = Rules.Directions != PhoneRules.Guide.OffAtFirst;
            foreach (var c in book.contacts) friends.Add(new PhoneFriend { Def = c, Feel = c.feel }); Gather(seed);
        }

        float Roll() => (float)rng.NextDouble();
        void Say(string who, string line) { float s = Mathf.Max(2.2f, line.Length / 14f); Spoken.Enqueue((who, line, s)); sayUntil = Mathf.Max(Clock, sayUntil) + s; }
        /// <summary>Something the map says out of turn, with its chime.</summary>
        public void Direct(string text) { Tell(text, 5f); JustChimed = true; chimeUntil = Clock + 1.5f; }
        void Tell(string text, float seconds = 4f) { Toast = text; ToastUntil = Clock + seconds; }

        // ---------------------------------------------------------------- the driver's hand and eyes

        /// <summary>The button: eyes down to the phone, or back up. On a motorcycle only once stopped.</summary>
        public void Tap()
        {
            fresh = false;
            if (OwnLook) { OwnLook = false; if (Eyes == Look.Phone) return; } // she was already looking: now it's you
            if (Eyes != Look.Road) { LookUp(); return; }
            if (Where == Spot.Passenger) { Where = Spot.Hand; Tell(PartnerName + " hands it back"); }
            if (world.Bike && Moving) { Tell("Not on a motorcycle. Stop first"); return; }
            if (Where == Spot.Floor)
            {
                if (Mathf.Abs(world.SideG) > .2f) { Tell("It's sliding around. Straighten out first"); return; }
                Eyes = Look.Floor; reach = 0f; JustLookedDown = true; Looks++; return;
            }
            PickUp();
        }
        float reach;

        void PickUp()
        {
            Where = Spot.Hand; Eyes = Look.Phone; idle = 0f; Looks++; JustLookedDown = true;
            // It opens on whatever went off last.
            if (InCall || Ringing) On = Page.Call;
            else if (voicemailAt > upAt && (LastUnread() == null || LastUnread().LastAt < voicemailAt)) On = Page.Calls;
            else if (typing != null || Clock - upAt < 12f && On == Page.Chat && chat != null && (chat.Unread > 0 || HasReplies(chat))) { } // still in the middle of something
            else { var f = LastUnread(); if (f != null) Open(f); else if (Waiting) { if (!Idle(On) && !(On == Page.Chat && Clock - upAt < 12f)) On = Page.Stuck; } else if (Clock - upAt > 12f || Idle(On)) On = Page.Map; }
        }
        float upAt = -99f, idle;

        /// <summary>The button held: put away what's in your hand, or turn to the car's own screen.</summary>
        public void Hold()
        {
            fresh = false;
            if (Where == Spot.Hand) { PutBack(); return; }
            if (OnDash && Eyes == Look.Road) { Eyes = Look.Dash; Looks++; On = InCall || Ringing ? Page.Call : Page.Home; }
            else if (Eyes == Look.Dash) LookUp();
        }

        public void LookUp() { fresh = false; if (Eyes == Look.Road) return; if (Eyes == Look.Dash && On == Page.Home) On = Page.Map; Eyes = Look.Road; OwnLook = false; idle = 0f; upAt = Clock; }
        void PutBack() { LookUp(); Where = Spot.Mount; typing = null; JustPutBack = true; }

        /// <summary>To whoever is in the passenger seat, or back from them.</summary>
        public void Pass()
        {
            fresh = false; if (Where == Spot.Passenger) { Where = Spot.Mount; Tell("The phone is back on its mount"); return; }
            if (!world.Passenger || Where == Spot.Floor) return;
            LookUp(); Where = Spot.Passenger; samAt = Clock + 5f; On = Page.Map; Tell(PartnerName + " has the phone");
        }
        public string PartnerName = "Sam"; string named; public string DriverName { get => named ?? Driver; set => named = value; } float samAt;

        /// <summary>The driver looks whether you do or not (Tee, when her need wins).</summary>
        public void LookByThemselves(float seconds)
        {
            if (Eyes != Look.Road || Where == Spot.Floor || Where == Spot.Passenger) return;
            PickUp(); OwnLook = true; ownUntil = Clock + seconds;
        }
        float ownUntil;

        /// <summary>Something happened on the road: crash, late, missed, county, jam, lowfuel.</summary>
        public void Event(string what) { events[what] = Clock; if (what == "crash") { crashAt = Clock; CrashOnCall(); } }
        readonly Dictionary<string, float> events = new Dictionary<string, float>(); float crashAt = -99f;

        // ---------------------------------------------------------------- the map and its directions

        /// <summary>The map looks far out instead of just around the car.</summary>
        public bool WholeTrip { get; private set; }
        public bool Directions => directions; bool directions;
        public bool UseExpress { get; private set; } = true;
        /// <summary>Stop at the next exit first, then carry on.</summary>
        public bool StopNext { get; private set; }
        public void Stopped() => StopNext = false;
        float told = 99999f; string toldFor = "";
        static readonly float[] Three = { 3219f, 805f, 60f }, Often = { 4828f, 3219f, 1609f, 805f, 402f, 60f };

        void Guide()
        {
            string exit = world.Exit ?? ""; if (exit != toldFor) { toldFor = exit; told = 99999f; }
            if (exit == "" || !directions) { if (exit != "" && !directions) told = 99999f; return; }
            float m = world.ToExit; var marks = Rules.Directions == PhoneRules.Guide.EarlyAndOften ? Often : Three;
            float hit = -1f; foreach (var at in marks) if (m <= at && told > at + 1f) hit = at;
            if (hit < 0f || m < 0f) return;
            bool first = told > 90000f; told = hit;
            if (first && m < hit * .6f && hit > 1000f) return; // the route changed close by: wait for the next mark rather than say a wrong distance
            string far = hit >= 1600f ? $"In {Mathf.RoundToInt(hit / 1609f)} mile{(hit > 1700f ? "s" : "")}" : hit > 700f ? "In half a mile" : hit > 300f ? "In a quarter mile" : "";
            Tell(far == "" ? exit + " here, on the right" : far + ", " + exit + (hit < 1000f ? ". Move right" : ""), 5f); JustChimed = true; chimeUntil = Clock + 1.5f;
        }

        // ---------------------------------------------------------------- choosing

        /// <summary>One thing the player can press now, and how long it would keep their eyes down (0: no time at all).</summary>
        public struct Choice { public string Text; public float Seconds; public bool On; }
        readonly List<Choice> choices = new List<Choice>(); bool fresh;
        /// <summary>The most there ever is to choose from.</summary>
        public const int Most = 5;
        static Choice C(string text, float seconds = 0f, bool on = false) => new Choice { Text = text, Seconds = seconds, On = on };

        /// <summary>What 1 to 5 do at this moment.</summary>
        public List<Choice> Choices()
        {
            if (fresh) return choices; fresh = true; choices.Clear();
            if (CallFirst) { CallChoices(); return choices; }
            if (Eyes == Look.Road) { if (Where == Spot.Passenger) MapChoices(); else SpokenChoices(); return choices; }
            if (Eyes == Look.Floor || typing != null) return choices;
            switch (On)
            {
                case Page.Home: choices.Add(C("Map")); choices.Add(C(Unread > 0 ? $"Messages ({Unread})" : "Messages")); choices.Add(C("Calls")); choices.Add(C("Quiet")); if (Halted && Eyes == Look.Phone) choices.Add(C("Kill time")); break;
                case Page.Stuck: StuckChoices(); break; case Page.Holdup: HoldupChoices(); break; case Page.Tailback: GameChoices(); break; case Page.Horde: HordeChoices(); break; case Page.Quiz: QuizChoices(); break;
                case Page.Who: foreach (var f in Writable()) choices.Add(C(f.Def.name)); break;
                case Page.Map: MapChoices(); break;
                case Page.Messages: foreach (var f in Recent()) choices.Add(C(f.Def.name)); break;
                case Page.Chat: ChatChoices(); break;
                case Page.Calls: foreach (var f in Callable()) choices.Add(C(f.VoicemailNew ? "Voicemail: " + f.Def.name : f.Def.name)); break;
                case Page.Quiet: choices.Add(C("Messages " + (MessagesQuiet ? "silent" : "on"), 0f, MessagesQuiet)); choices.Add(C("Calls " + (CallsQuiet ? "silent" : "on"), 0f, CallsQuiet)); break;
            }
            return choices;
        }

        // A call has the buttons whenever your eyes are up. A ringing one can only be answered from the road on the car's own screen;
        // the phone itself takes one look down.
        bool CallFirst => InCall && (Eyes == Look.Road || On == Page.Call) || Ringing && (Eyes == Look.Road ? DashAnswers : Eyes != Look.Floor && !OwnLook && On == Page.Call);

        void MapChoices()
        {
            choices.Add(C(StopNext ? "Go straight there" : "Stop at the next exit")); choices.Add(C(UseExpress ? "Avoid tolls" : "Use the Express Lanes"));
            choices.Add(C(directions ? "Turn directions off" : "Turn directions on")); choices.Add(C(WholeTrip ? "Zoom in" : "Zoom out"));
        }

        /// <summary>1 to 5.</summary>
        public void Choose(int n)
        {
            if (OwnLook) return; // it's their look, not yours
            fresh = false; Pressed(n); fresh = false;
        }

        void Pressed(int n)
        {
            var now = Choices(); if (n < 1 || n > now.Count) return; idle = 0f;
            if (CallFirst) { CallChoose(n); return; }
            if (Eyes == Look.Road) { if (Where == Spot.Passenger) MapChoose(n); else SpokenChoose(n); return; }
            switch (On)
            {
                case Page.Home: On = n == 1 ? Page.Map : n == 2 ? Page.Messages : n == 3 ? Page.Calls : n == 4 ? Page.Quiet : Page.Stuck; break;
                case Page.Stuck: StuckChoose(n); break; case Page.Holdup: PlaceBet(n); break; case Page.Tailback: GameChoose(n); break; case Page.Horde: HordeChoose(n); break; case Page.Quiz: QuizChoose(n); break; case Page.Who: Open(Writable()[n - 1]); break;
                case Page.Map: MapChoose(n); break;
                case Page.Messages: var f = Recent()[n - 1]; if (Eyes == Look.Dash) ReadOut(f); else Open(f); break;
                case Page.Chat: ChatChoose(n); break;
                case Page.Calls: Dial(Callable()[n - 1]); break;
                case Page.Quiet: if (n == 1) MessagesQuiet = !MessagesQuiet; else CallsQuiet = !CallsQuiet; break;
            }
        }

        void MapChoose(int n)
        {
            if (n == 1) { StopNext = !StopNext; Tell(StopNext ? "Next exit first, then on" : "Straight there"); }
            else if (n == 2) { UseExpress = !UseExpress; Tell(UseExpress ? "Using 95 Express" : "Avoiding tolls"); }
            else if (n == 3) { directions = !directions; Tell(directions ? "Directions on" : "Directions off"); told = 99999f; }
            else WholeTrip = !WholeTrip;
        }

        /// <summary>0: stop typing, hang up, or back a page.</summary>
        public void Back()
        {
            if (OwnLook) return; idle = 0f; fresh = false;
            if (typing != null) { typing = null; return; }
            if (InCall || Ringing) { if (InCall || CallFirst) HangUp(); return; }
            if (Eyes == Look.Road) { asked = null; return; }
            On = On == Page.Chat ? Page.Messages : Idle(On) && On != Page.Stuck ? Page.Stuck : Page.Home;
        }

        // ---------------------------------------------------------------- each fixed step

        public void Step(float dt, PhoneWorld now)
        {
            world = now; Clock += dt; fresh = false; JustBuzzed = JustRang = JustChimed = JustDropped = JustSent = JustRead = JustLookedDown = JustPutBack = false; JustPaid = 0f; Standing(dt);
            Hands(dt); Guide(); Letters(dt); Reading(dt); if (!now.NoPlan) People(dt); Calls(dt); if (Where == Spot.Passenger) SamHasIt();
            if (EyesDown && Moving)
            {
                if (ReadingWords) SecondsTexting += dt; else SecondsMap += dt; if (now.WorkZone) SecondsInZone += dt;
                DownFor += dt; LongestLook = Mathf.Max(LongestLook, DownFor);
            }
            else if (!EyesDown) DownFor = 0f;
        }

        void Hands(float dt)
        {
            // Out of the hand and under the seat: only what the drive really did.
            if (Where == Spot.Hand && (world.BrakeG > Rules.DropG || world.Hit > Rules.DropHit)) { LookUp(); Where = Spot.Floor; typing = null; JustDropped = true; Drops++; Tell("The phone is on the floor"); }
            if (Eyes == Look.Floor)
            {
                if (Mathf.Abs(world.SideG) > .2f || world.BrakeG > .5f) { reach = 0f; Tell("It slid away"); LookUp(); }
                else if ((reach += dt) >= 3.5f) { Where = Spot.Hand; LookUp(); Tell("Got it"); }
            }
            if (OwnLook && Clock >= ownUntil) { OwnLook = false; PutBack(); }
            // Eyes up, it goes back to its mount by itself.
            if (Where == Spot.Hand && Eyes == Look.Road) { idle += dt; if (idle > 6f) PutBack(); }
            if (Eyes == Look.Dash && !OnDash) LookUp();
            if (world.Bike && Moving && InHand) { bool floor = Where == Spot.Floor; PutBack(); if (floor) Where = Spot.Floor; Tell("Phone away. Both hands on the bars"); }
        }

        /// <summary>An officer this far away, with a clear view, has seen a phone in a hand and eyes pointing down for long enough (M8).</summary>
        public bool PlainToSee(float meters) => EyesDown && InHand && Moving && DownFor >= Rules.SeenAfter && meters < (world.Night ? 60f : 40f);

        /// <summary>Eyes on words, not the map, while the car moves: what the texting law is about.</summary>
        public bool ReadingWords => EyesDown && Moving && Eyes == Look.Phone && (On == Page.Chat || On == Page.Messages || Idle(On));
        /// <summary>For the arrival card, once troopers price it themselves.</summary>
        public string Used() { float all = SecondsTexting + SecondsMap; return all < 1f ? "Never touched it while moving" : $"{all:0} second{(all < 1.5f ? "" : "s")} not looking at the road, {LongestLook:0.0} at the longest"; }

        /// <summary>What Florida would have charged (s. 316.305 and 316.306): reading or typing while moving; anything in the hand in a work zone.</summary>
        public string Ticket(out float dollars)
        {
            dollars = 0f; float all = SecondsTexting + SecondsMap; if (all < 1f) return "Never touched it while moving";
            string how = $"{all:0} second{(all < 1.5f ? "" : "s")}";
            if (SecondsInZone > 1f) { dollars = 179f; return $"{how}, some in a work zone: $179 and 3 points"; }
            if (SecondsTexting < 1f) return $"{how} on the map: legal, and still blind";
            dollars = Book.tickets > 0 ? 179f : 129f; return Book.tickets > 0 ? $"{how}: $179 and 3 points, not the first" : $"{how}: $129";
        }

        public string Status() => FormattableString.Invariant($"{Driver}: {Where} eyes={Eyes}{(OwnLook ? " (their own)" : "")} page={On}{(chat != null && On == Page.Chat ? ":" + chat.Def.name : "")} unread={Unread} quiet={MessagesQuiet}/{CallsQuiet} typing={(typing != null ? typed.ToString("F1") + "/" + typing.say.Length : "no")} call={(InCall ? "on" : Ringing ? "ringing" : "no")} looks={Looks} texting={SecondsTexting:F0}s map={SecondsMap:F0}s longest={LongestLook:F1}s drops={Drops}\n") + People();
    }
}
