using System;
using System.Collections.Generic;
using UnityEngine;

namespace SurviveI95.Sim
{
    /// <summary>One line of the playstyle page: a setting and the ways it can be set, gentlest last.</summary>
    [Serializable] public class StyleSetting { public string id, name, about; public string[] options; }
    /// <summary>A preset: which option each setting is on.</summary>
    [Serializable] public class StylePreset { public string id, name, line; public StyleChoice[] values; }
    [Serializable] public class StyleChoice { public string id; public int option; }
    /// <summary>A preset the player made: the one it started from, and only what differs. A setting added to the game
    /// later is then simply on whatever that preset has.</summary>
    [Serializable] public class CustomStyle { public string name = "", from = "medium"; public List<StyleChoice> changed = new List<StyleChoice>(); }

    /// <summary>
    /// How demanding the game is (M7e, the creator's idea): easy, medium and hard, each a full list of settings, and up to
    /// three of the player's own made by changing any of them. The three themselves never change. Settings and presets are
    /// in Resources/Data/playstyles.json. Plain C#; the menu saves what Save() gives and hands it back to Load().
    /// </summary>
    public class Playstyles
    {
        [Serializable] class Table { public List<StyleSetting> settings = new List<StyleSetting>(); public List<StylePreset> presets = new List<StylePreset>(); }
        [Serializable] class Kept { public string using_ = "medium"; public List<CustomStyle> customs = new List<CustomStyle>(); }

        public const int MaxCustoms = 3;
        public readonly List<StyleSetting> Settings; public readonly List<StylePreset> Presets;
        public readonly List<CustomStyle> Customs = new List<CustomStyle>();
        /// <summary>Which one is in use: the presets first, then the player's own.</summary>
        public int Current { get; private set; }
        public int Count => Presets.Count + Customs.Count;
        public CustomStyle Custom => Current >= Presets.Count ? Customs[Current - Presets.Count] : null;
        /// <summary>The preset in use, or the one a custom style started from.</summary>
        public StylePreset Base => Custom == null ? Presets[Current] : PresetOf(Custom.from);
        /// <summary>Counts every change, so whoever reads the settings knows to read them again.</summary>
        public int Version { get; private set; }

        public Playstyles(string json)
        {
            var t = JsonUtility.FromJson<Table>(json); Settings = t.settings; Presets = t.presets; Current = IndexOf("medium");
        }

        static Playstyles now;
        /// <summary>The player's playstyle, as the menu left it.</summary>
        public static Playstyles Now
        {
            get
            {
                if (now != null) return now;
                now = new Playstyles(Resources.Load<TextAsset>("Data/playstyles").text); now.Load(PlayerPrefs.GetString("playstyle", ""));
                return now;
            }
        }
        /// <summary>Keeps it for next time.</summary>
        public void Remember() { PlayerPrefs.SetString("playstyle", Save()); PlayerPrefs.Save(); }

        int IndexOf(string preset) { int i = Presets.FindIndex(p => p.id == preset); return i < 0 ? 0 : i; }
        StylePreset PresetOf(string id) => Presets[IndexOf(id)];
        StyleSetting Setting(string id) => Settings.Find(s => s.id == id);
        static int Option(StylePreset p, string id) { foreach (var v in p.values) if (v.id == id) return v.option; return 0; }

        /// <summary>The option a setting is on.</summary>
        public int Option(string id)
        {
            int o = Option(Base, id); if (Custom != null) foreach (var c in Custom.changed) if (c.id == id) o = c.option;
            var s = Setting(id); return s == null ? 0 : Math.Max(0, Math.Min(s.options.Length - 1, o));
        }
        public string OptionName(string id) { var s = Setting(id); return s == null ? "" : s.options[Option(id)]; }
        /// <summary>What the preset has there.</summary>
        public string BaseName(string id) { var s = Setting(id); return s == null ? "" : s.options[Math.Max(0, Math.Min(s.options.Length - 1, Option(Base, id)))]; }
        public string Name(int i) => i < Presets.Count ? Presets[i].name : Customs[i - Presets.Count].name;
        /// <summary>The setting isn't what the preset it came from has.</summary>
        public bool Differs(string id) => Custom != null && Custom.changed.Exists(c => c.id == id);

        public void Pick(int i) { Current = Math.Max(0, Math.Min(Count - 1, i)); Version++; }

        /// <summary>Turns a setting one step. On easy, medium or hard this first makes a copy to change; false when there is
        /// no room for another copy.</summary>
        public bool Change(string id, int step)
        {
            var s = Setting(id); if (s == null) return false;
            int want = ((Option(id) + step) % s.options.Length + s.options.Length) % s.options.Length;
            if (Custom == null && !Copy()) return false;
            Custom.changed.RemoveAll(c => c.id == id);
            if (want != Option(Base, id)) Custom.changed.Add(new StyleChoice { id = id, option = want });
            Version++; return true;
        }

        /// <summary>A copy of the one in use, to change; false when there's no room for another.</summary>
        public bool Copy()
        {
            if (Customs.Count >= MaxCustoms) return false; var from = Base; var made = new CustomStyle { name = FreeName("Custom, from " + from.name), from = from.id };
            if (Custom != null) foreach (var c in Custom.changed) made.changed.Add(new StyleChoice { id = c.id, option = c.option });
            Customs.Add(made); Current = Count - 1; Version++; return true;
        }

        string FreeName(string name) { string n = name; for (int i = 2; Customs.Exists(c => c.name == n); i++) n = name + " " + i; return n; }

        /// <summary>Puts one setting back to what its preset has; null puts them all back.</summary>
        public void Reset(string id) { if (Custom == null) return; Custom.changed.RemoveAll(c => id == null || c.id == id); Version++; }
        public void Rename(string name) { if (Custom == null) return; name = (name ?? "").Trim(); if (name.Length > 24) name = name.Substring(0, 24); if (name != "" && name != Custom.name) Custom.name = FreeName(name); }
        /// <summary>Throws a custom style away and goes back to the preset it came from.</summary>
        public void Delete() { if (Custom == null) return; int back = IndexOf(Custom.from); Customs.Remove(Custom); Current = back; Version++; }

        public string Save() => JsonUtility.ToJson(new Kept { using_ = Custom == null ? Presets[Current].id : "#" + (Current - Presets.Count), customs = Customs });
        public void Load(string json)
        {
            Customs.Clear(); Current = IndexOf("medium"); Version++;
            if (string.IsNullOrEmpty(json)) return;
            Kept k; try { k = JsonUtility.FromJson<Kept>(json); } catch (Exception) { return; } // a damaged save is no save
            if (k == null) return;
            foreach (var c in k.customs) { if (c == null || Customs.Count >= MaxCustoms) continue; c.changed.RemoveAll(x => Setting(x.id) == null || x.option == Option(PresetOf(c.from), x.id)); Customs.Add(c); }
            if (k.using_ != null && k.using_.StartsWith("#")) { if (int.TryParse(k.using_.Substring(1), out int i) && i >= 0 && i < Customs.Count) Current = Presets.Count + i; }
            else Current = IndexOf(k.using_);
        }
    }

    /// <summary>What the playstyle means for the phone, in numbers. The defaults are medium.</summary>
    public class PhoneRules
    {
        public enum Corner { Never, WhileMounted, Always }
        public enum Dash { Off, MapAndCalls, Everything }
        public enum Guide { OffAtFirst, ThreeTimes, EarlyAndOften }

        public Corner CornerMap = Corner.WhileMounted; public Dash Dashboard = Dash.Everything; public Guide Directions = Guide.ThreeTimes;
        /// <summary>Share of spoken replies the car hears wrong.</summary>
        public float Misheard = .125f;
        public bool ReadAloud, Faces, Gentle;
        /// <summary>Letters a second, and the share of letters that go wrong on the roughest road.</summary>
        public float Typing = 4f, Typos;
        /// <summary>Braking (g) and a hit (m/s) that throw the phone out of the hand.</summary>
        public float DropG = .8f, DropHit = 2f;
        /// <summary>Seconds of eyes down in an officer's view before they act on it (M8).</summary>
        public float SeenAfter = 1.5f;

        public static PhoneRules From(Playstyles p)
        {
            var r = new PhoneRules { CornerMap = (Corner)p.Option("corner"), Directions = (Guide)p.Option("directions"), ReadAloud = p.Option("read") == 1, Faces = p.Option("feelings") == 1, Gentle = p.Option("gentle") == 1 };
            int dash = p.Option("dash"); r.Dashboard = dash == 0 ? Dash.Off : dash == 1 ? Dash.MapAndCalls : Dash.Everything; r.Misheard = dash == 3 ? 0f : .125f;
            int typing = p.Option("typing"); r.Typing = typing == 0 ? 3.2f : typing == 1 ? 4f : 8f; r.Typos = typing == 0 ? .16f : 0f;
            int drop = p.Option("drop"); r.DropG = drop == 0 ? .6f : drop == 1 ? .8f : 99f; r.DropHit = drop == 0 ? 1f : drop == 1 ? 2f : 9999f;
            r.SeenAfter = p.Option("seen") == 0 ? 1f : p.Option("seen") == 1 ? 1.5f : 3f; return r;
        }
    }
}
