using System.Collections.Generic;
using SurviveI95.Sim;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SurviveI95.Game
{
    /// <summary>
    /// The playstyle page (M7e, the creator's idea): easy, medium and hard as exit signs along the top, every setting of the
    /// one in use under them. Changing a setting on one of the three makes a copy of your own, up to three; the three never
    /// change. An orange mark shows what differs from the preset it came from, with what that preset has. Reached from the
    /// title's list and from the pause menu, where a change works at once.
    /// </summary>
    public partial class GameMenu
    {
        static Playstyles How => Playstyles.Now;
        const float RowTall = 58f, RowsAt = 330f;
        static readonly string[] Acts = { "NAME IT", "PUT ALL BACK", "DELETE" };

        // 0 the presets, then a line per setting, then what you can do with one of your own.
        int styleRow, tab, act; bool stylePaused; string naming, styleSays = ""; float saysAt = -99f, rubAt;

        int Lines => How.Settings.Count; bool OnActs => styleRow > Lines;
        bool Room => How.Customs.Count < Playstyles.MaxCustoms;

        void OpenStyle(bool paused)
        {
            stylePaused = paused; styleRow = act = 0; tab = How.Current; naming = null; styleSays = "";
            if (paused) { Now = Page.Style; pageAt = T; spots.Clear(); Hit(ArcadeSounds.Pick, .8f, .5f); } else Choose(Page.Style);
        }

        void CloseStyle()
        {
            How.Remember(); Hit(ArcadeSounds.Back, .8f, .3f); if (stylePaused) { Now = Page.Pause; pageAt = T; spots.Clear(); } else SetPage(Page.Mode);
        }

        void StyleSays(string text) { styleSays = text; saysAt = T; }

        void MoveStyle(int dx, int dy)
        {
            if (naming != null) return;
            if (dy != 0) { styleRow = Wrap(styleRow + dy, Lines + (How.Custom != null ? 2 : 1)); if (styleRow == 0) tab = How.Current; Moved(); }
            else if (dx != 0 && styleRow == 0) { tab = Wrap(tab + dx, How.Count + (Room ? 1 : 0)); if (tab < How.Count) UseStyle(tab); Moved(); }
            else if (dx != 0 && OnActs) { act = Wrap(act + dx, Acts.Length); Moved(); }
            else if (dx != 0) Turn(styleRow - 1, dx);
        }

        void UseStyle(int i) { How.Pick(i); How.Remember(); }

        void Turn(int line, int step)
        {
            bool own = How.Custom != null;
            if (!How.Change(How.Settings[line].id, step)) { Denied(); StyleSays("You already have three of your own. Delete one, or change one of those"); return; }
            if (!own) StyleSays("Made you a copy: " + How.Name(How.Current)); tab = How.Current; How.Remember(); Moved();
        }

        void PickStyle()
        {
            if (naming != null) return;
            if (styleRow == 0) { if (tab < How.Count) CloseStyle(); else { How.Copy(); tab = How.Current; How.Remember(); StyleSays("Yours now. Change anything you like"); Moved(); } }
            else if (!OnActs) Turn(styleRow - 1, 1);
            else if (act == 0) StartNaming();
            else if (act == 1) { How.Reset(null); How.Remember(); StyleSays("Everything is as " + How.Base.name + " has it"); Moved(); }
            else { string gone = How.Name(How.Current); How.Delete(); tab = How.Current; styleRow = 0; How.Remember(); StyleSays(gone + " is gone"); Moved(); }
        }

        /// <summary>R (gamepad X): this one setting back to what the preset has.</summary>
        void PutBack()
        {
            if (naming != null || styleRow < 1 || OnActs) return; var s = How.Settings[styleRow - 1];
            if (How.Differs(s.id)) { How.Reset(s.id); How.Remember(); Moved(); } else Denied();
        }

        // ---- typing a name
        void StartNaming()
        {
            if (Keyboard.current == null) { Denied(); StyleSays("Naming one takes a keyboard"); return; }
            naming = How.Custom.name; Keyboard.current.onTextInput -= Letter; Keyboard.current.onTextInput += Letter; Moved();
        }
        void Letter(char c) { if (naming != null && c >= ' ' && c < 127 && naming.Length < 24) naming += c; }
        void StopNaming(bool keep) { if (keep) { How.Rename(naming); How.Remember(); } naming = null; if (Keyboard.current != null) Keyboard.current.onTextInput -= Letter; Moved(); }

        /// <summary>The keys go into the name while one is being typed. True: nothing else gets them.</summary>
        bool Naming(Keyboard k)
        {
            if (naming == null) return false; if (k == null || Now != Page.Style) { naming = null; return false; }
            if (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame) StopNaming(true);
            else if (k.escapeKey.wasPressedThisFrame) StopNaming(false);
            else if (k.backspaceKey.wasPressedThisFrame || k.backspaceKey.isPressed && T > rubAt) { rubAt = T + (k.backspaceKey.wasPressedThisFrame ? .4f : .05f); if (naming.Length > 0) naming = naming.Substring(0, naming.Length - 1); }
            return true;
        }

        // ---------------------------------------------------------------- the page

        string StyleLine
        {
            get
            {
                if (How.Custom == null) return How.Base.line; int n = How.Custom.changed.Count;
                return n == 0 ? $"Yours. The same as {How.Base.name} so far" : $"Yours, from {How.Base.name}: {n} setting{(n == 1 ? "" : "s")} changed";
            }
        }

        void DrawStyle()
        {
            Say("PLAYSTYLE", 120f + In(0f, -900f), 40f, 900f, 92f, White, -1, false, false, 4f); Say("How much the game helps you", 640f + In(.03f, 900f), 86f, 1160f, 32f, new Color(1f, 1f, 1f, .7f), 1, true);
            // The presets, as exit signs; yours after them, and room for another.
            int count = How.Count + (Room ? 1 : 0); float wide = Mathf.Min(330f, 1680f / count), ty = 162f + In(.05f, -500f);
            for (int i = 0; i < count; i++)
            {
                bool plus = i == How.Count, use = i == How.Current, on = styleRow == 0 && i == tab, own = i >= How.Presets.Count; int me = i; float x = 120f + i * wide, w = wide - 14f;
                Spot(x, ty, w, 92f, click => { if (!click || naming != null) return; styleRow = 0; tab = me; if (me < How.Count) { UseStyle(me); Moved(); } else PickStyle(); });
                var face = plus ? new Color(1f, 1f, 1f, .08f) : own ? Blue : Sign; if (!use && !plus) face = new Color(face.r * .55f, face.g * .55f, face.b * .55f);
                Box(x, ty, w, 92f, face, 10f); Frame(x + 6f, ty + 6f, w - 12f, 80f, new Color(1f, 1f, 1f, use ? 1f : .35f), 3f, 7f); if (on) Frame(x - 6f, ty - 6f, w + 12f, 104f, Orange, 6f, 14f);
                string name = plus ? "+  MAKE YOUR OWN" : naming != null && use ? naming + (Mathf.Repeat(T, .8f) < .5f ? "|" : " ") : How.Name(i).ToUpper(); float size = own ? 34f : 46f; while (size > 17f && Wide(name, size) > w - 34f) size -= 1f;
                Say(name, x, ty + 46f - size * .6f, w, size, use || on ? White : new Color(1f, 1f, 1f, .6f), 0);
            }
            Say(naming != null ? "Type a name.  ENTER keeps it, ESC leaves it as it was" : T - saysAt < 4f && styleSays != "" ? styleSays : StyleLine, 124f, 272f, 1500f, 31f, Yellow, -1, true, false, 2f);

            for (int i = 0; i < Lines; i++)
            {
                var s = How.Settings[i]; bool on = styleRow == i + 1, differs = How.Differs(s.id); int me = i + 1; float y = RowsAt + i * RowTall, x = 120f + In(.06f + i * .02f, i % 2 == 0 ? -1900f : 1900f);
                if (on && T - deniedAt < .3f) x += Mathf.Sin((T - deniedAt) * 70f) * 12f;
                Spot(120f, y, 1680f, RowTall - 6f, click => { if (naming != null) return; if (styleRow != me) { styleRow = me; Moved(); } if (click) Turn(me - 1, 1); });
                Box(x, y, 1680f, RowTall - 6f, on ? Orange : new Color(.02f, .02f, .035f, .62f), 5f); if (differs) Box(x - 22f, y + 12f, 12f, RowTall - 30f, Orange, 3f);
                Say(s.name, x + 24f, y + 6f, 600f, 34f, on ? Ink : White); string value = How.OptionName(s.id);
                Say(on ? "<  " + value + "  >" : value, x + 700f, y + 6f, 950f, 34f, on ? Ink : differs ? new Color(1f, .62f, .3f) : new Color(.6f, 1f, .72f), 1, !on);
            }
            // What the line means, and what the preset has where yours differs.
            float under = RowsAt + Lines * RowTall + 10f;
            if (styleRow >= 1 && !OnActs) { var s = How.Settings[styleRow - 1]; float h = Wide(s.about, 30f, true); Say(s.about, 124f, under, 1680f, 30f, White, -1, true, false, 2f); if (How.Differs(s.id)) Say(How.Base.name + ": " + How.BaseName(s.id), 124f + h + 40f, under, 1500f, 30f, new Color(1f, .62f, .3f), -1, true, false, 2f); }
            else if (styleRow == 0) Say(tab < How.Count ? "Change any line to make it your own" : "A copy of " + How.Name(How.Current) + ", to change as you like", 124f, under, 1680f, 30f, White, -1, true, false, 2f);
            if (How.Custom != null)
            {
                float ax = 120f, ay = under + 48f;
                for (int i = 0; i < Acts.Length; i++) { bool on = OnActs && act == i; int me = i; float w = Wide(Acts[i], 34f) + 48f; Spot(ax, ay, w, 54f, click => { if (!click || naming != null) return; styleRow = Lines + 1; act = me; PickStyle(); }); Box(ax, ay, w, 54f, on ? Orange : new Color(1f, 1f, 1f, .12f), 5f); Say(Acts[i], ax, ay + 7f, w, 34f, on ? Ink : White, 0); ax += w + 14f; }
            }
            Help(naming != null ? "ENTER  KEEP IT        ESC  LEAVE IT" : OnActs ? "LEFT / RIGHT  CHOOSE        ENTER  DO IT        ESC  BACK" : styleRow == 0 ? "LEFT / RIGHT  CHOOSE        DOWN  WHAT'S IN IT        ENTER  USE IT" : "LEFT / RIGHT  CHANGE        R  PUT IT BACK        ESC  BACK");
        }
    }
}
