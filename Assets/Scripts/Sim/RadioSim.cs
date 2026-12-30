using System;
using System.Collections.Generic;

namespace SurviveI95.Sim
{
    /// <summary>The written permission a song needs before it can ship: the song as written, the recording of it, and clips and streams with it in.</summary>
    [Serializable] public class RadioLicense
    {
        public string owner = "", signed = "", credit = "";
        public bool song, recording, clips, streams;
        public bool Complete => song && recording && clips && streams && !string.IsNullOrEmpty(owner) && !string.IsNullOrEmpty(signed);
    }

    /// <summary>A song. A placeholder has no recording yet, so it is never played: the game makes no music up (the creator, 2026-12-30).</summary>
    [Serializable] public class RadioSong { public string id, title, artist, style; public float bpm, seconds, gainDb; public bool placeholder; public RadioLicense license; }

    /// <summary>Something said on air: lines as WHO|what they say. When is empty, or evening, rush or broward for a moment on the road.</summary>
    [Serializable] public class RadioTalk { public string id, when; public string[] say; }

    /// <summary>A station. Reach is in kilometers along I-95 from Miami, for when stations fade into each other up the coast (M12).</summary>
    [Serializable] public class RadioStationDef
    {
        public string id, name, dial, band, genre, color, news; public string[] hosts; public float reachFrom, reachTo;
        /// <summary>Mostly talk (news, traffic, callers), with a little music between; the others are mostly music.</summary>
        public bool talkShow;
        /// <summary>One song after another: no host, no ads, and no news over the music (the creator's own stations).</summary>
        public bool nonstop;
        /// <summary>The creator's station this one's host plays records from (RadioFile.With): they have none of their own.</summary>
        public string songsFrom;
        public RadioSong[] songs; public RadioTalk[] idents, links, ads, bulletins;
        public string Label => band == "AM" ? dial + " AM" : dial;
    }
    [Serializable] public class RadioDriver { public string driver, station; }
    /// <summary>Resources/Data/radio.json, written by Tools/make_radio.py.</summary>
    [Serializable] public class RadioFile { public int songsPerBreak = 3; public float trafficMinutes = 10f; public RadioDriver[] drivers; public RadioStationDef[] stations;

        /// <summary>The whole dial: the creator's own stations first, then the ones with hosts, who play the creator's songs too. Without
        /// those songs (own is null: they aren't here, or "Safe for streaming" is on) only the talk station is left, since a music host with nothing to play has two minutes to say.</summary>
        public RadioFile With(RadioFile own)
        {
            var dial = new List<RadioStationDef>(); if (own != null) dial.AddRange(own.stations);
            foreach (var s in stations)
            {
                var from = own == null || string.IsNullOrEmpty(s.songsFrom) ? null : Array.Find(own.stations, o => o.id == s.songsFrom); s.songs = Array.FindAll(from != null ? from.songs : s.songs ?? new RadioSong[0], x => !x.placeholder);
                if (s.songs.Length > 0 || s.talkShow) dial.Add(s);
            }
            stations = dial.ToArray(); if (own != null && own.drivers != null) { var who = new List<RadioDriver>(own.drivers); if (drivers != null) who.AddRange(drivers); drivers = who.ToArray(); /* the first line about a driver counts */ } return this;
        }
    }

    public enum RadioKind { Song, Talk, Ad, Ident, Traffic, News }

    /// <summary>One thing on air: a song, or a few spoken lines.</summary>
    public class RadioItem
    {
        public RadioKind Kind; public RadioSong Song; public string Id = "";
        public readonly List<RadioLine> Lines = new List<RadioLine>();
        public float Length;
        public bool Spoken => Song == null;
        /// <summary>The line being said at this point, or null.</summary>
        public RadioLine LineAt(float t) { foreach (var l in Lines) if (t >= l.From && t < l.From + l.Length) return l; return null; }
    }

    public class RadioLine
    {
        public string Who, Text, Id; public float From, Length;
        /// <summary>Traffic and emergency news: shown as text unless the player turns that off.</summary>
        public bool News;
    }

    /// <summary>A station on the air. It runs whether or not anyone is listening, so you come back in the middle of a song.</summary>
    public class RadioStation
    {
        public readonly RadioStationDef Def;
        public RadioItem Now { get; internal set; }
        /// <summary>Seconds into it.</summary>
        public float At { get; internal set; }
        /// <summary>A bulletin read over the song: big news doesn't wait for the song to end.</summary>
        public RadioItem Over { get; internal set; }
        public float OverAt { get; internal set; }
        internal readonly Queue<RadioItem> Queue = new Queue<RadioItem>(); internal readonly List<RadioSong> Order = new List<RadioSong>(); internal readonly HashSet<string> Used = new HashSet<string>(); internal readonly List<string> Said = new List<string>();
        internal int SongAt, SinceBreak; internal float TrafficAt; internal Random Dice; internal int TalkTurn;
        /// <summary>For tests: how many things have gone out.</summary>
        public int Aired;
        /// <summary>For tests: that much further into what is on.</summary>
        public void Skip(float seconds) => At += seconds;
        internal RadioStation(RadioStationDef def) { Def = def; }
        /// <summary>The line being said now, if any (a bulletin over a song first).</summary>
        public RadioLine Line => Over != null ? Over.LineAt(OverAt) : Now?.LineAt(At);
        /// <summary>The song playing, or the last one before the talk.</summary>
        public RadioSong Song => Now?.Song;
        /// <summary>The song that will come after whatever is on, so it can be loaded in time.</summary>
        public RadioSong NextSong { get { foreach (var i in Queue) if (i.Song != null) return i.Song; return Order.Count > 0 ? Order[SongAt % Order.Count] : null; } }
    }

    /// <summary>
    /// The stations (M7d.1): what plays on each and what comes next. Music stations play three songs, then half a minute of the host and
    /// one ad; the news station talks, with traffic every ten minutes. Songs go round in an order drawn for each drive, so none comes
    /// back until all the others have played. A line is said once a drive; when a host has said everything, there's just more music, and a station with no music starts again with what it said longest ago.
    /// Plain C# with its own dice, so it can be tested without graphics and shared between two players (M13).
    /// </summary>
    public class RadioSim
    {
        public readonly List<RadioStation> Stations = new List<RadioStation>();
        public readonly RadioFile File;
        public readonly RadioNews News;
        /// <summary>How long a spoken line really takes, once it has been recorded (by its id); 0 or null: worked out from its words.</summary>
        public Func<string, float> VoiceLength;
        /// <summary>How long a real recording of a song is; 0 or null: what the list says.</summary>
        public Func<RadioSong, float> SongLength;
        /// <summary>Seconds on air this drive.</summary>
        public float Clock { get; private set; }
        /// <summary>The station being listened to, by its place in the list, or -1: what it says counts as heard on the others too.</summary>
        public int Tuned = -1;
        readonly HashSet<string> heard = new HashSet<string>(); readonly int seed; string heardLine = "";

        public RadioSim(RadioFile file, int seed)
        {
            File = file; this.seed = seed; News = new RadioNews(seed);
            for (int i = 0; i < file.stations.Length; i++)
            {
                var s = new RadioStation(file.stations[i]) { Dice = new Random(seed * 31 + i * 7919) };
                s.Order.AddRange(s.Def.songs); Shuffle(s.Order, s.Dice); s.SinceBreak = s.Dice.Next(Math.Max(1, file.songsPerBreak));
                // The first traffic is within a few minutes: a driver who has just set off should hear what's ahead.
                s.TrafficAt = s.Def.talkShow ? 45f + (float)s.Dice.NextDouble() * 60f : 150f + (float)s.Dice.NextDouble() * 200f;
                // They were on the air before you got in: start somewhere in the middle of a song.
                s.Now = s.Order.Count > 0 && !s.Def.talkShow ? SongItem(s) : Next(s, null); s.At = s.Now.Length * (.1f + .5f * (float)s.Dice.NextDouble());
                Stations.Add(s);
            }
        }

        static void Shuffle<T>(List<T> list, Random dice) { for (int i = list.Count - 1; i > 0; i--) { int j = dice.Next(i + 1); (list[i], list[j]) = (list[j], list[i]); } }

        public int IndexOf(string id) => Stations.FindIndex(s => s.Def.id == id);
        /// <summary>The station this driver keeps their radio on.</summary>
        public string StationOf(string driver) { if (File.drivers != null) foreach (var d in File.drivers) if (d.driver == driver) return d.station; return File.stations[0].id; }

        public void Step(float dt, RadioFacts road)
        {
            if (dt <= 0f) return; Clock += dt; int fresh = News.Fresh; News.Step(Clock, road); if (News.Fresh != fresh) foreach (var s in Stations) s.TrafficAt = Math.Min(s.TrafficAt, Clock); // news: the next break has it
            foreach (var s in Stations)
            {
                s.At += dt;
                if (s.Over != null) { s.OverAt += dt; if (s.OverAt >= s.Over.Length) s.Over = null; }
                // Big news breaks in: over a song at once, otherwise as the next thing said.
                if (!s.Def.nonstop && s.Over == null && News.Big(road, id => heard.Contains(id) || s.Used.Contains(id)) is RadioReport big)
                {
                    var item = Report(s, big, RadioKind.News);
                    if (s.Now.Song != null && s.Now.Length - s.At > item.Length + 2f) { s.Over = item; s.OverAt = 0f; }
                    else { var held = s.Queue.ToArray(); s.Queue.Clear(); s.Queue.Enqueue(item); foreach (var h in held) s.Queue.Enqueue(h); }
                }
                int guard = 0; while (s.At >= s.Now.Length && guard++ < 50) { s.At -= s.Now.Length; s.Now = Next(s, road); s.Aired++; }
            }
            // What the player hears is used up on every station.
            if (Tuned >= 0 && Tuned < Stations.Count && Stations[Tuned].Line is RadioLine line && line.Id != heardLine) { heardLine = line.Id; heard.Add(line.Id); }
        }

        // ---------------------------------------------------------------- what comes next
        RadioItem Next(RadioStation s, RadioFacts road)
        {
            // Planned a minute ago, and heard on another station since: skip it.
            while (s.Queue.Count > 0) { var item = s.Queue.Dequeue(); if (item.Song != null || !heard.Contains(item.Lines[0].Id)) return item; }
            if (s.Def.nonstop) return SongItem(s); if (s.Def.talkShow) PlanTalk(s, road); else PlanMusic(s, road);
            return s.Queue.Count > 0 ? s.Queue.Dequeue() : s.Order.Count > 0 ? SongItem(s) : Again(s, road);
        }

        /// <summary>Everything has been said and there is no music: the older half may be said again, the oldest first forgotten.</summary>
        RadioItem Again(RadioStation s, RadioFacts road)
        {
            int half = (s.Said.Count + 1) / 2; for (int i = 0; i < half; i++) { s.Used.Remove(s.Said[i]); heard.Remove(s.Said[i] + ".0"); } s.Said.RemoveRange(0, half);
            return Pick(s, s.Def.links, road) ?? Pick(s, s.Def.bulletins, road) ?? Pick(s, s.Def.ads, road, RadioKind.Ad) ?? Pick(s, s.Def.idents, road, RadioKind.Ident) ?? Quiet(s);
        }
        /// <summary>Nothing at all to say: the station's name, so there is never silence.</summary>
        RadioItem Quiet(RadioStation s) { var item = new RadioItem { Kind = RadioKind.Ident, Id = "name" }; Add(item, Reader(s), s.Def.name + ".", "name", false); return item; }

        RadioItem SongItem(RadioStation s)
        {
            var song = s.Order[s.SongAt++ % s.Order.Count]; s.SinceBreak++; float real = SongLength?.Invoke(song) ?? 0f;
            return new RadioItem { Kind = RadioKind.Song, Song = song, Id = song.id, Length = Math.Max(10f, real > 0f ? real : song.seconds) };
        }

        void PlanMusic(RadioStation s, RadioFacts road)
        {
            if (s.SinceBreak < Math.Max(1, File.songsPerBreak)) { s.Queue.Enqueue(SongItem(s)); return; }
            s.SinceBreak = 0; var last = s.Order[(s.SongAt + s.Order.Count - 1) % s.Order.Count];
            // The host first (what just played, then a story), the road if there's anything to say, an ad, and the station's name into the next song.
            var link = Pick(s, s.Def.links, road); if (link != null) s.Queue.Enqueue(link); else { var back = BackAnnounce(s, last); if (back != null) s.Queue.Enqueue(back); }
            if (Clock >= s.TrafficAt) { var t = Traffic(s, road, 1); if (t != null) s.Queue.Enqueue(t); }
            var ad = Pick(s, s.Def.ads, road, RadioKind.Ad); if (ad != null) s.Queue.Enqueue(ad);
            var name = Pick(s, s.Def.idents, road, RadioKind.Ident); if (name != null) s.Queue.Enqueue(name);
            s.Queue.Enqueue(SongItem(s));
        }

        void PlanTalk(RadioStation s, RadioFacts road)
        {
            if (Clock >= s.TrafficAt) { var t = Traffic(s, road, 3); if (t != null) { s.Queue.Enqueue(t); return; } }
            // A caller or the two of them, a caller, the news, an ad; and every other time round one whole song while Hal finds the traffic.
            bool song = s.TalkTurn % 10 == 9; int turn = s.TalkTurn++ % 5; RadioItem item = null;
            if (turn == 0 || turn == 1 || turn == 3) item = Pick(s, s.Def.links, road); else if (turn == 2) item = Pick(s, s.Def.bulletins, road); else { item = Pick(s, s.Def.ads, road, RadioKind.Ad); var name = Pick(s, s.Def.idents, road, RadioKind.Ident); if (name != null) { if (item != null) s.Queue.Enqueue(item); item = name; } }
            if (item != null) s.Queue.Enqueue(item); if (s.Order.Count > 0 && (song || item == null)) s.Queue.Enqueue(SongItem(s));
        }

        RadioItem Traffic(RadioStation s, RadioFacts road, int most)
        {
            s.TrafficAt = Clock + File.trafficMinutes * 60f; if (road == null) return null;
            var reports = News.Traffic(road, most, id => heard.Contains(id) || s.Used.Contains(id)); if (reports.Count == 0) return null;
            var item = new RadioItem { Kind = RadioKind.Traffic, Id = "traffic" }; foreach (var r in reports) { s.Used.Add(r.Id); foreach (var l in r.Say) Add(item, Reader(s), l, r.Id, true); }
            return item;
        }

        static string Reader(RadioStation s) => string.IsNullOrEmpty(s.Def.news) ? s.Def.hosts[0] : s.Def.news;

        RadioItem Report(RadioStation s, RadioReport r, RadioKind kind) { var item = new RadioItem { Kind = kind, Id = r.Id }; s.Used.Add(r.Id); foreach (var l in r.Say) Add(item, Reader(s), l, r.Id, true); return item; }

        /// <summary>One nobody has heard this drive, that fits the moment. Lines about the moment go before the ones that fit any time.</summary>
        RadioItem Pick(RadioStation s, RadioTalk[] from, RadioFacts road, RadioKind kind = RadioKind.Talk)
        {
            if (from == null) return null; var fits = new List<RadioTalk>(); bool now = false;
            foreach (var t in from)
            {
                if (s.Used.Contains(t.id) || heard.Contains(t.id + ".0")) continue; bool moment = !string.IsNullOrEmpty(t.when); if (moment && (road == null || !road.Is(t.when))) continue;
                if (moment && !now) { now = true; fits.Clear(); } if (moment == now) fits.Add(t);
            }
            if (fits.Count == 0) return null; var pick = fits[s.Dice.Next(fits.Count)]; s.Used.Add(pick.id); s.Said.Add(pick.id); var item = new RadioItem { Kind = kind, Id = pick.id };
            for (int i = 0; i < pick.say.Length; i++) { int bar = pick.say[i].IndexOf('|'); Add(item, pick.say[i].Substring(0, bar), pick.say[i].Substring(bar + 1), pick.id + "." + i, false); }
            return item;
        }

        static readonly string[] Backs = { "That was {0}, with {1}.", "{1} there. That one's called {0}.", "{0}. {1}. More on the way.", "You just heard {1}, and {0}." };
        RadioItem BackAnnounce(RadioStation s, RadioSong song)
        {
            for (int i = 0; i < Backs.Length; i++) { string id = "back" + i + "." + song.id; if (s.Used.Contains(id) || heard.Contains(id)) continue; s.Used.Add(id); var item = new RadioItem { Kind = RadioKind.Talk, Id = id }; Add(item, s.Def.hosts[0], string.Format(Backs[i], song.title, song.artist), id, false); return item; }
            return null;
        }

        void Add(RadioItem item, string who, string text, string id, bool news)
        {
            string voice = VoiceId(who, text); float real = VoiceLength?.Invoke(voice) ?? 0f;
            var line = new RadioLine { Who = who, Text = text, Id = id, News = news, From = item.Length, Length = real > 0f ? real + .25f : Seconds(text) }; item.Lines.Add(line); item.Length += line.Length;
        }

        /// <summary>How long it takes to say: about 165 words a minute, with a breath at the end.</summary>
        public static float Seconds(string text) { int words = 1; foreach (char c in text) if (c == ' ') words++; int stops = 0; foreach (char c in text) if (c == '.' || c == '?' || c == '!' || c == ':') stops++; return .35f + words / 2.9f + stops * .18f; }

        /// <summary>The name of a line's recording: the speaker and a number made from the words, so a changed line never plays an old recording.</summary>
        public static string VoiceId(string who, string text) { uint h = 2166136261; foreach (char c in text) { h ^= c; h *= 16777619; } return who.ToLowerInvariant() + "_" + h.ToString("x8"); }
    }
}
