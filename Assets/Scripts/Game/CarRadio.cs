using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using SurviveI95.Sim;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SurviveI95.Game
{
    /// <summary>
    /// The car radio (M7d): plays whatever the stations (RadioSim) have on the air through this car's own speakers, and takes the
    /// player's keys. N is the next station, Shift + N the one before, holding N opens the list (move the mouse, let go), comma and
    /// period turn the volume, slash turns it off. On a gamepad, hold the left bumper and use the d-pad.
    /// Songs come from Resources/Radio (kept out of the public repository); one whose recording is missing is skipped, never made up, and a line with
    /// no voice yet is mumbled (RadioTunes). The dashboard's picture is in CarRadio.Face.cs, the player's own songs in CarRadio.Mine.cs.
    /// </summary>
    public partial class CarRadio : MonoBehaviour
    {
        PlayerCar car; TrafficManager traffic; Trip trip; RadioFile file; GameMenu menu;
        public RadioSim Sim { get; private set; }
        public readonly RadioFacts Road = new RadioFacts();
        /// <summary>On, and how loud from 0 to 1 (the display shows 0 to 30).</summary>
        public bool On { get; private set; } = true;
        public float Volume { get; private set; } = .5f;
        /// <summary>The station by its place in the list. The one after the last is My Music, when there is any.</summary>
        public int Station { get; private set; }
        public int StationCount => (Sim?.Stations.Count ?? 0) + (HasMine ? 1 : 0);
        public bool OnMine => Sim != null && Station == Sim.Stations.Count;
        /// <summary>The wheel of stations is held open; Pointed is the one the mouse is on.</summary>
        public bool ListOpen { get; private set; }
        public int Pointed => Mathf.Clamp(pointer, 0, Mathf.Max(0, StationCount - 1));
        /// <summary>When the station was last changed, for the card with its picture.</summary>
        public float TunedAt { get; private set; } = -99f;
        /// <summary>When something was last changed, for the card on screen.</summary>
        public float ChangedAt { get; private set; } = -99f;
        /// <summary>The hand is on the volume knob rather than the station's.</summary>
        public bool HandOnVolume { get; private set; }
        /// <summary>Text for what is said: 0 none, 1 traffic and emergency news, 2 everything.</summary>
        public static int Captions { get => PlayerPrefs.GetInt("radioCaptions", 1); set => PlayerPrefs.SetInt("radioCaptions", Mathf.Clamp(value, 0, 2)); }
        /// <summary>Only music that is cleared for videos and streams: hides My Music.</summary>
        public static bool StreamSafe { get => PlayerPrefs.GetInt("streamSafe", 0) == 1; set => PlayerPrefs.SetInt("streamSafe", value ? 1 : 0); }

        public void Init(PlayerCar owner)
        {
            car = owner; trip = GetComponent<Trip>(); file = LoadStations(); if (file == null) { enabled = false; return; }
            On = PlayerPrefs.GetInt("radioOn", 1) == 1; Volume = Mathf.Clamp01(PlayerPrefs.GetFloat("radioVolume", .5f));
            var voices = Resources.Load<TextAsset>("Radio/voices"); if (voices != null) foreach (var row in voices.text.Split('\n')) { var p = row.Trim().Split(' '); if (p.Length == 2 && float.TryParse(p[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float sec)) voiceSeconds[p[0]] = sec; }
            BuildSpeakers(); foreach (var z in car.Path.WorkZones) Road.Zones.Add(new RadioZone { Start = z.Start, End = z.End, Left = z.Side > 0, LimitMph = z.LimitMph(car.Path.LimitMph(z.Start - 600f)) }); Road.Place = PlaceName;
            loadedSafe = StreamSafe; ReadFolder(); NewDrive(UnityEngine.Random.Range(1, 1000000)); if (car.Dash != null) car.Dash.Radio = this;
        }

        /// <summary>Every station on the dial. The creator's own (Tools/make_my_stations.py; their songs are kept out of the repository) come first, when they are here and "Safe for streaming" is off.</summary>
        public static RadioFile LoadStations()
        {
            var asset = Resources.Load<TextAsset>("Data/radio"); if (asset == null) return null; var own = StreamSafe ? null : Resources.Load<TextAsset>("Radio/my_stations");
            return JsonUtility.FromJson<RadioFile>(asset.text).With(own != null ? JsonUtility.FromJson<RadioFile>(own.text) : null);
        }
        bool loadedSafe;

        readonly Dictionary<string, float> voiceSeconds = new Dictionary<string, float>();
        string driverId = "";

        /// <summary>A fresh evening on the air, on this driver's own station (or whichever they were left on).</summary>
        public void NewDrive(int seed)
        {
            Sim = new RadioSim(file, seed) { VoiceLength = id => voiceSeconds.TryGetValue(id, out float s) ? s : 0f }; Road.Crashes.Clear(); Road.Fires.Clear(); fireIds.Clear(); crossedAt = duskAt = -9999f; wasS = float.NaN; wasNight = 1f; lastHitAt = -99f; Seat();
        }

        // A Cannonball run keeps its own station, whoever drives: it starts on the creator's electro-punk (2026-12-30), and remembers a change.
        const string RunRadio = "cannonball", RunStation = "feral";
        string WhoseRadio() => car.Cannon != null && car.Cannon.On ? RunRadio : car.Life != null && car.Life.Who != null ? car.Life.Who.id : "";

        void Seat()
        {
            driverId = WhoseRadio(); string want = PlayerPrefs.GetString("radioStation." + driverId, driverId == RunRadio ? RunStation : Sim.StationOf(driverId)); int at = want == "mine" && HasMine ? Sim.Stations.Count : Sim.IndexOf(want); Station = at < 0 ? 0 : at; Quiet();
        }

        // ---------------------------------------------------------------- what the player does
        const float HoldFor = .28f, HandFor = .9f;
        int pointer; Vector2 aim; float heldSince = -1f, repeatAt, handUntil = -1f, turnAt = -1f; int clicks; bool padUsed;

        /// <summary>The left bumper is being used for the radio, so it isn't a glance at the mirror.</summary>
        public bool PadUsed => padUsed;

        void Keys()
        {
            var k = Keyboard.current; var pad = Gamepad.current;
            if (k != null)
            {
                if (k.nKey.wasPressedThisFrame) heldSince = Time.unscaledTime;
                if (heldSince >= 0f && k.nKey.isPressed && !ListOpen && Time.unscaledTime - heldSince > HoldFor) OpenList();
                if (heldSince >= 0f && !k.nKey.isPressed) { heldSince = -1f; if (ListOpen) CloseList(true); else Next(k.shiftKey.isPressed ? -1 : 1); }
                int turn = (k.periodKey.isPressed ? 1 : 0) - (k.commaKey.isPressed ? 1 : 0); if (turn != 0 && Time.unscaledTime >= repeatAt) { bool first = k.periodKey.wasPressedThisFrame || k.commaKey.wasPressedThisFrame; repeatAt = Time.unscaledTime + (first ? .3f : .07f); Louder(turn); } if (turn == 0) repeatAt = 0f;
                if (k.slashKey.wasPressedThisFrame) Power(!On);
            }
            if (ListOpen && Mouse.current != null) 
 Aim(Mouse.current.delta.ReadValue());
            if (pad != null)
            {
                if (!pad.leftShoulder.isPressed) padUsed = false;
                else
                {
                    if (pad.dpad.right.wasPressedThisFrame) { Next(1); padUsed = true; } if (pad.dpad.left.wasPressedThisFrame) { Next(-1); padUsed = true; }
                    int turn = (pad.dpad.up.isPressed ? 1 : 0) - (pad.dpad.down.isPressed ? 1 : 0); if (turn != 0) { padUsed = true; if (Time.unscaledTime >= padRepeatAt) { bool first = pad.dpad.up.wasPressedThisFrame || pad.dpad.down.wasPressedThisFrame; padRepeatAt = Time.unscaledTime + (first ? .3f : .07f); Louder(turn); } } else padRepeatAt = 0f;
                }
            }
            if (Wheel.Pressed(Wheel.NextStation)) Next(1);
        }
        float padRepeatAt;

        public void OpenList() { if (ListOpen || car.HandBy == "phone") return; if (!On) Power(true); ListOpen = true; pointer = Station; aim = Vector2.zero; Reach(false, 99f); Changed(); /* the wheel is in front of the driver, so the eyes stay up */ }
        /// <summary>The mouse pushes a point about inside the wheel, and the station on that side is picked. Near the middle nothing changes.</summary>
        public void Aim(Vector2 moved) { aim = Vector2.ClampMagnitude(aim + moved * .011f, 1f); if (aim.magnitude > .4f) pointer = Mathf.RoundToInt(Mathf.Repeat(Mathf.Atan2(aim.x, aim.y) / (2f * Mathf.PI), 1f) * StationCount) % StationCount; }
        /// <summary>For tests: as if the mouse were on this one.</summary>
        public void Skip(float seconds) { if (!OnMine) Sim.Stations[Station].Skip(seconds); }
        public void Point(int to) { pointer = to; aim = Vector2.zero; }
        public void CloseList(bool choose) { if (!ListOpen) return; int to = Pointed; ListOpen = false; handUntil = Time.time + .35f; if (choose && to != Station) Tune(to); Changed(); }
        public void Next(int step) { if (StationCount == 0) return; if (!On) { Power(true); return; } clicks += step; Tune(((Station + step) % StationCount + StationCount) % StationCount); Reach(false, HandFor); }

        public void Tune(int to)
        {
            if (to < 0 || to >= StationCount) return; CloseOpening(); Station = to; PlayerPrefs.SetString("radioStation." + driverId, OnMine ? "mine" : Sim.Stations[to].Def.id); Quiet(); hiss = .22f; TunedAt = Time.unscaledTime; Changed();
        }

        /// <summary>One click of the volume knob: a thirtieth.</summary>
        public void Louder(int step) { if (!On) { if (step > 0) Power(true); return; } SetVolume(Mathf.Round(Volume * 30f + step) / 30f); Reach(true, .95f); }
        public void SetVolume(float v) { Volume = Mathf.Clamp01(v); PlayerPrefs.SetFloat("radioVolume", Volume); Changed(); }
        public void Power(bool on) { if (On == on) return; On = on; PlayerPrefs.SetInt("radioOn", on ? 1 : 0); Reach(true, .95f); Changed(); }
        void Changed() { ChangedAt = Time.unscaledTime; car.Dash?.Dirty(); }

        // The right hand goes to the knob, if the phone hasn't got it: the station changes either way.
        void Reach(bool volume, float seconds) { if (car.HandBy != "radio" || HandOnVolume != volume) turnAt = Time.time + .34f; HandOnVolume = volume; if (car.TakeHand("radio")) handUntil = Time.time + seconds; }

        // ---- quieter while someone is talking
        readonly HashSet<string> ducks = new HashSet<string>();
        /// <summary>A call, a spoken direction, a message read out loud: the radio drops under it until everyone has let go.</summary>
        public void Duck(string who, bool on) { if (on) ducks.Add(who); else ducks.Remove(who); }
        public bool Ducked => ducks.Count > 0;

        // ---------------------------------------------------------------- the road, for the hosts
        readonly Dictionary<TankerFire, int> fireIds = new Dictionary<TankerFire, int>(); float crossedAt, duskAt, wasS, wasNight, lastHitAt, factsAt; int impacts, crashIds; const float County = 25300f;

        void LookAtRoad()
        {
            var sim = car.Sim; Road.S = sim.Current == null ? sim.S : sim.CurrentJunction != null ? sim.CurrentJunction.divergeS + sim.S : Road.S; if (traffic == null) traffic = GetComponent<TrafficManager>(); var ts = traffic != null ? traffic.Sim : null; float now = Sim.Clock;
            if (sim.ImpactCount != impacts)
            {
                impacts = sim.ImpactCount;
                // One wreck, however many times you bounce in it. Bumps too small to call in don't count.
                if (sim.LastImpact > 6f) { if (now - lastHitAt > 40f) Road.Crashes.Add(new RadioCrash { Id = ++crashIds, At = now, S = Road.S, Vehicle = Describe(), Wall = sim.LastHitKind == "barrier" }); lastHitAt = now; }
            }
            if (Time.unscaledTime < factsAt) return; factsAt = Time.unscaledTime + .5f;
            Road.Minutes = ts != null ? ts.DayMinutes : 940f; Road.Jam = ts != null ? ts.Jam : 0f; Road.SouthJam = ts != null ? ts.SouthJam : 0f;
            if (!float.IsNaN(wasS) && wasS < County && Road.S >= County && Road.S - wasS < 500f) crossedAt = now; wasS = Road.S; float night = car.Night; if (wasNight < .3f && night >= .3f) duskAt = now; wasNight = night;
            Road.Broward = now - crossedAt < 900f; Road.Evening = now - duskAt < 900f;
            Road.Fires.Clear();
            if (ts != null) foreach (var f in ts.Fires) { if (!fireIds.TryGetValue(f, out int id)) fireIds[f] = id = fireIds.Count + 1; Road.Fires.Add(new RadioFire { Id = id, S = f.S, Gasoline = f.Gasoline, Closed = f.Closed, Out = f.Out, LanesOpen = f.LanesOpen }); }
            // Who else was in it: everyone wrecked around you within half a minute, as the caller would count them.
            if (ts != null && Road.Crashes.Count > 0 && now - lastHitAt < 30f)
            {
                var c = Road.Crashes[Road.Crashes.Count - 1]; int others = 0; foreach (var o in ts.Cars) if (o.Wrecked && o.Involved && Mathf.Abs(o.S - c.S) < 160f) others++; if (others > c.Others) { c.Others = others; Road.Crashes[Road.Crashes.Count - 1] = c; }
            }
        }

        /// <summary>The player's car as a stranger would describe it on the phone.</summary>
        string Describe()
        {
            string what; switch (car.VehicleId) { case "sport_sedan": what = "sport sedan"; break; case "muscle": what = "muscle car"; break; case "pickup": what = "pickup truck"; break; case "semi": what = "tractor-trailer"; break; case "motorcycle_sport": case "motorcycle_cruiser": what = "motorcycle"; break; default: what = "sedan"; break; }
            string color = car.Paint is Color c && !car.Sim.IsBike && !car.IsRig ? ColorWord(c) : ""; string all = color + what; return ("aeiou".IndexOf(all[0]) >= 0 ? "an " : "a ") + all;
        }

        /// <summary>The garage's colors (CarPaint) in a stranger's words; "" for the paint it came with.</summary>
        static readonly Dictionary<string, string> Words = new Dictionary<string, string> { ["SALT WHITE"] = "white", ["ASPHALT"] = "black", ["PRIMER GRAY"] = "gray", ["BRAKE LIGHT"] = "red", ["INTERSTATE"] = "blue", ["CONE ORANGE"] = "orange", ["TAXI"] = "yellow", ["EXIT GREEN"] = "green", ["BISCAYNE"] = "teal", ["OCEAN DRIVE"] = "pink", ["LAST CALL"] = "purple" };
        static string ColorWord(Color c) { foreach (var (name, color) in CarPaint.Colors) if (color == c && Words.TryGetValue(name, out var w)) return w + " "; return ""; }

        /// <summary>What people call that part of the road: the last exit with a name before it.</summary>
        string PlaceName(float s)
        {
            string name = "", number = ""; float best = -1f; var exits = car.Path.File.exits; if (exits != null) foreach (var e in exits) if (e.s <= s + 300f && e.s > best && !string.IsNullOrEmpty(e.name) && !e.name.StartsWith("Express")) { best = e.s; name = e.name.Split(';')[0]; number = e.@ref; }
            if (best < 0f) return "just out of downtown Miami"; number = (number ?? "").Replace('\u0410', 'A').Replace('\u0412', 'B'); // the map has a few Cyrillic letters that look the same
            return "near " + (number != "" ? "exit " + number + ", " : "") + name;
        }

        // ---------------------------------------------------------------- the sound
        const int Rate = 32000; AudioSource[] decks; AudioSource voice, air; AudioLowPassFilter low; AudioHighPassFilter high; int deck; string deckSong = "", voiceLine = ""; float hiss, cut, wake, gain; int shownImpacts;
        class Sound { public AudioClip Clip; public bool Made, Missing; public Task<float[]> Making; public ResourceRequest Loading; public float Used; }
        readonly Dictionary<string, Sound> sounds = new Dictionary<string, Sound>();

        void BuildSpeakers()
        {
            var go = new GameObject("RadioSound"); go.transform.SetParent(transform, false); AudioSource Make(bool loop) { var s = go.AddComponent<AudioSource>(); s.playOnAwake = false; s.loop = loop; s.spatialBlend = 0f; s.dopplerLevel = 0f; s.volume = 0f; s.priority = 40; return s; }
            decks = new[] { Make(true), Make(true) }; voice = Make(false); air = Make(true); low = go.AddComponent<AudioLowPassFilter>(); high = go.AddComponent<AudioHighPassFilter>(); high.highpassResonanceQ = low.lowpassResonanceQ = .7f;
            var n = new float[Rate]; var dice = new System.Random(3); float a = 0f; for (int i = 0; i < n.Length; i++) { a += ((float)dice.NextDouble() * 2f - 1f - a) * .6f; n[i] = a * .35f; } air.clip = AudioClip.Create("RadioStatic", Rate, 1, Rate, false); air.clip.SetData(n, 0); shownImpacts = car.Sim.ImpactCount;
        }

        /// <summary>Each car's speakers: how deep and how high they reach. Thin in the truck and in a helmet, deep in the muscle car.</summary>
        static (float from, float to) Speakers(string car) { switch (car) { case "sport_sedan": return (45f, 17000f); case "muscle": return (35f, 14000f); case "pickup": return (80f, 9500f); case "semi": return (210f, 6000f); case "motorcycle_sport": case "motorcycle_cruiser": return (320f, 5200f); default: return (75f, 11000f); } }

        Sound Get(string id, string path, Func<float[]> make, string spare = null)
        {
            if (sounds.TryGetValue(id, out var s)) { s.Used = Time.unscaledTime; return s; }
            s = new Sound { Used = Time.unscaledTime, Loading = Resources.LoadAsync<AudioClip>(path) }; sounds[id] = s; s.Loading.completed += _ => { s.Clip = s.Loading.asset as AudioClip; if (s.Clip != null) return; if (make == null) { s.Missing = true; return; } if (spare == null) { s.Making = Task.Run(make); return; } var second = Resources.LoadAsync<AudioClip>(spare); second.completed += __ => { s.Clip = second.asset as AudioClip; if (s.Clip == null) s.Making = Task.Run(make); }; }; Forget(); return s;
        }
        Sound SongSound(RadioSong song) => Get(song.id, "Radio/" + song.id, null);
        Sound LineSound(RadioLine l) { string id = RadioSim.VoiceId(l.Who, l.Text); return Get(id, "Radio/Voices/" + id, () => RadioTunes.Mumble(l.Who, l.Text, l.Length - .2f, Rate), "Radio/Voices/temp_" + id); } // a temporary computer voice, while building only (RadioCheck keeps them out of the finished game)

        /// <summary>The clip, once it has loaded or been made (a blink or two; never on the main thread).</summary>
        AudioClip Ready(string id, Sound s)
        {
            if (s.Clip != null) return s.Clip; if (s.Making == null || !s.Making.IsCompleted) return null; if (s.Making.IsFaulted) { Debug.LogException(s.Making.Exception); s.Making = null; return null; }
            var d = s.Making.Result; s.Making = null; s.Clip = AudioClip.Create(id, d.Length, 1, Rate, false); s.Clip.SetData(d, 0); s.Made = true; return s.Clip;
        }

        // Only the last few are kept: a song is a couple of megabytes.
        void Forget()
        {
            if (sounds.Count < 14) return; string old = null; float when = Time.unscaledTime - 20f; foreach (var p in sounds) if (p.Value.Used < when && p.Value.Clip != null && decks[0].clip != p.Value.Clip && decks[1].clip != p.Value.Clip && voice.clip != p.Value.Clip) { when = p.Value.Used; old = p.Key; }
            if (old == null) return; var s = sounds[old]; sounds.Remove(old); if (s.Made) Destroy(s.Clip); else Resources.UnloadAsset(s.Clip);
        }

        void Quiet() { deckSong = voiceLine = ""; if (voice != null) voice.Stop(); }

        static float Db(float db) => Mathf.Pow(10f, db / 20f);

        void Update()
        {
            if (Sim == null) return; float dt = Time.deltaTime, real = Time.unscaledDeltaTime;
            if (trip != null) { if (trip.Elapsed < tripWas - 1f) NewDrive(UnityEngine.Random.Range(1, 1000000)); tripWas = trip.Elapsed; } if (WhoseRadio() != driverId) Seat();
            bool driving = !car.InMenu && Time.timeScale > 0f; if (!driving) { if (ListOpen) CloseList(false); heldSince = -1f; } else Keys();
            if (ListOpen && car.HandBy == "phone") { ListOpen = false; heldSince = -1f; Changed(); }
            if (!ListOpen && Time.time > handUntil) car.FreeHand("radio"); if (car.Dash != null && Time.time >= turnAt) car.Dash.Turn(On ? Volume : 0f, clicks);
            if (StreamSafe != loadedSafe) { loadedSafe = StreamSafe; CloseOpening(); file = LoadStations(); NewDrive(UnityEngine.Random.Range(1, 1000000)); } if (Station >= StationCount) Station = 0;
            if (driving) { LookAtRoad(); Sim.Tuned = On && !OnMine && !Opening && gain > .05f ? Station : -1; Sim.Step(dt, Road); }
            if (OnMine && !Opening) StepMine(); else StopMine(); StepOpening();

            // It waits for the title song: the two never play together. Then it comes up as if someone had just switched it on.
            if (menu == null && real > 0f && Time.unscaledTime >= menuAskAt) { menuAskAt = Time.unscaledTime + 2f; menu = FindAnyObjectByType<GameMenu>(); } bool clear = !car.InMenu && (menu == null || menu.SongVolume < .02f); wake = clear ? Mathf.MoveTowards(wake, 1f, real / 2.2f) : car.InMenu && Time.timeScale > 0f ? 0f : wake;
            // A hard hit knocks it out for a second.
            if (car.Sim.ImpactCount != shownImpacts) { shownImpacts = car.Sim.ImpactCount; if (car.Sim.LastImpact > 8f) { cut = 1f; hiss = Mathf.Max(hiss, .9f); } } cut = Mathf.MoveTowards(cut, 0f, dt / 1.1f); bool gone = cut > .05f && Mathf.PerlinNoise(Time.time * 19f, 2f) < .3f + .5f * cut;
            float want = On ? Volume * (Ducked ? .22f : 1f) * wake * (car.Cockpit ? 1f : .8f) * (gone ? 0f : 1f) : 0f; gain = Mathf.MoveTowards(gain, want, real / (gone ? .02f : Ducked ? .25f : .4f)); hiss = Mathf.MoveTowards(hiss, 0f, real);
            var (from, to) = Speakers(car.VehicleId); if (!car.Cockpit) to *= .8f; high.cutoffFrequency = Opening || !OnMine && Sim.Stations[Station].Now.Song != null ? Mathf.Min(from, 40f) : from; /* the opening song and the creator's records keep their bass in any car, on any station */ low.cutoffFrequency = Mathf.Lerp(low.cutoffFrequency, to, 1f - Mathf.Exp(-real * 6f));
            Play(real); Air();
        }
        float tripWas, menuAskAt;

        void Air() { float v = hiss > 0f && On ? .5f * Mathf.Clamp01(hiss * 8f) * Volume * wake : 0f; air.volume = v; if (v > 0f && !air.isPlaying) air.Play(); else if (v <= 0f && air.isPlaying) air.Stop(); }

        // Keeps the two decks and the voice where the station is, crossfading from one to the other when the song or the station changes.
        void Play(float real)
        {
            float songGain = 0f; RadioLine line = null;
            if (!OnMine && !Opening && On)
            {
                var s = Sim.Stations[Station]; line = s.Line;
                if (s.Now.Song != null)
                {
                    var song = s.Now.Song; var sound = SongSound(song); var clip = Ready(song.id, sound); if (sound.Missing) s.Skip(s.Now.Length); // no recording: on to the next thing
                    songGain = Db(song.gainDb) * (song.placeholder ? 1f : 1.4f) /* a real record has to stand over the road */ * (s.Over != null ? .16f : 1f) * (hiss > .06f && cut <= 0f ? .15f : 1f);
                    if (s.Now.Length - s.At < 9f && s.NextSong != null) SongSound(s.NextSong); // the next one is ready when this one ends
                    if (clip != null)
                    {
                        float at = song.placeholder ? s.At % clip.length : Mathf.Min(s.At, clip.length - .05f);
                        if (deckSong != song.id) { deck = 1 - deck; var d = decks[deck]; d.clip = clip; d.loop = song.placeholder; d.volume = 0f; d.time = at; d.Play(); deckSong = song.id; }
                        else if (decks[deck].isPlaying) { float off = Mathf.Abs(decks[deck].time - at); if (off > .4f && Mathf.Abs(off - clip.length) > .4f) decks[deck].time = at; } else if (!AudioListener.pause && s.At < clip.length - .5f) { decks[deck].time = at; decks[deck].Play(); }
                        float end = s.Now.Length - s.At; if (song.placeholder) songGain *= Mathf.Clamp01(end / 2.5f); // it has no ending of its own, so it fades out
                    }
                }
                else { deckSong = ""; if (s.Now.Length - s.At < 9f && s.NextSong != null) SongSound(s.NextSong); foreach (var l in s.Now.Lines) if (l.From + l.Length > s.At && l.From < s.At + 12f) Ready(RadioSim.VoiceId(l.Who, l.Text), LineSound(l)); }
                if (line != null)
                {
                    string id = RadioSim.VoiceId(line.Who, line.Text); float into = (s.Over != null ? s.OverAt : s.At) - line.From; var clip = Ready(id, LineSound(line));
                    if (clip != null && voiceLine != id) { voiceLine = id; if (into < clip.length - .1f) { voice.clip = clip; voice.time = Mathf.Max(0f, into); voice.Play(); } }
                }
                else voiceLine = "";
            }
            else { deckSong = ""; }
            for (int i = 0; i < 2; i++) { bool live = i == deck && deckSong != ""; float to = live ? songGain * gain : 0f; decks[i].volume = Mathf.MoveTowards(decks[i].volume, to, real / (live ? .35f : .14f)); if (!live && decks[i].volume <= 0f && decks[i].isPlaying) decks[i].Stop(); }
            voice.volume = gain; if (voice.isPlaying && (line == null || !On)) voice.Stop();
        }

        // ---------------------------------------------------------------- for the screen, the HUD and the tests
        /// <summary>What to write for what is being said: who, and the words. Null when there's nothing to show.</summary>
        public RadioLine Caption { get { if (Sim == null || !On || OnMine || Opening || car.InMenu || gain < .01f || Captions == 0) return null; var l = Sim.Stations[Station].Line; return l != null && (l.News || Captions == 2) ? l : null; } }

        public string Status()
        {
            if (Sim == null) return "no radio"; var sb = new System.Text.StringBuilder(FormattableString.Invariant($"{(On ? "on" : "off")} volume {Volume * 30f:0} gain {gain:F2} station {Station + 1} of {StationCount} hand={car.HandBy} eyes={car.EyesOff:F1} list={ListOpen} ducked={Ducked}"));
            for (int i = 0; i < Sim.Stations.Count; i++) { var s = Sim.Stations[i]; sb.Append(FormattableString.Invariant($"\n{(i == Station ? ">" : " ")} {s.Def.Label} {s.Def.name}: {(s.Now.Song != null ? s.Now.Song.title + (s.Now.Song.placeholder ? " (made up)" : "") : s.Now.Kind + " " + s.Now.Id)} {s.At:0}/{s.Now.Length:0} s{(s.Line != null ? "  " + s.Line.Who + ": " + s.Line.Text : "")}")); }
            sb.Append(FormattableString.Invariant($"\nroad: s={Road.S:F0} jam={Road.Jam:F2} zones={Road.Zones.Count} fires={Road.Fires.Count} wrecks={Road.Crashes.Count} | sounds kept {sounds.Count}, playing {(deckSong == "" ? "-" : deckSong)} at {decks[deck].time:F1} s, voice {(voice.isPlaying ? voiceLine : "-")} | opening {(Opening ? $"{firstTitle} at {OpeningAt:F1} s, playing {first != null && first.isPlaying}" : "-")} | my songs {MineCount}{(own != null && own.isPlaying ? $", playing {mineTitle} at {own.time:F1} s" : "")}")); return sb.ToString();
        }

        /// <summary>For tests: the traffic report as it would be read now.</summary>
        public string NewsNow() { var r = Sim.News.Traffic(Road, 9, _ => false); var big = Sim.News.Big(Road, _ => false); return (big != null ? "BREAKING: " + string.Join(" ", big.Say) + "\n" : "") + string.Join("\n", r.ConvertAll(x => x.Id + ": " + string.Join(" ", x.Say))); }

        void OnDestroy() { StopMine(); foreach (var s in sounds.Values) if (s.Made && s.Clip != null) Destroy(s.Clip); }
    }
}
