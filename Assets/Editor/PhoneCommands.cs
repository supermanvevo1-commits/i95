using System;
using System.IO;
using System.Linq;
using SurviveI95.Game;
using SurviveI95.Sim;
using UnityEngine;

namespace SurviveI95.EditorTools
{
    /// <summary>The live bridge's commands for the phone (M7e) and the playstyle.</summary>
    public static class PhoneCommands
    {
        /// <summary>
        /// phone: how everything stands. phone look (M), hold (M held), press n, back (0), pass (to the passenger), left|right;
        /// event crash|late|missed|county|lowfuel|jam; msg id (a message from phone.json now); page name (any page of the phone
        /// now); stuck (as if traffic had stood for a while: stop the car first); flat on|off (the phone drawn over the view, or
        /// only in the driver's hand); shot name (the phone's own screen as a picture, once it's up).
        /// </summary>
        public static string Phone(string[] a, PlayerCar car)
        {
            if (car == null || car.Phone == null || car.Phone.Sim == null) return "ERROR no phone: start with play"; var life = car.Phone; var p = life.Sim; string rest = a.Length > 3 ? a[3] : "";
            switch (a.Length > 2 ? a[2] : "")
            {
                case "look": case "up": life.Press(); break;
                case "hold": p.Hold(); break;
                case "press": life.Press(int.Parse(rest)); break;
                case "left": life.Press(1); break;
                case "right": life.Press(2); break;
                case "back": p.Back(); break;
                case "pass": p.Pass(); break;
                case "event": p.Event(rest); break;
                case "msg": if (!p.TestMessage(rest)) return "ERROR no message " + rest + ": " + string.Join(" ", p.Book.messages.Select(m => m.id)); break;
                case "page": if (!p.TestPage(rest)) return "ERROR pages: " + string.Join(" ", Enum.GetNames(typeof(Sim.Phone.Page))); break;
                case "stuck": p.TestBored(); break;
                case "flat": PhoneView.Flat = rest != "off"; break;
                case "shot": return Shot(life, rest == "" ? "phone" : rest);
                case "": break;
                default: return "ERROR phone look|hold|press n|back|pass|event e|msg id|page p|stuck|flat on/off|shot name";
            }
            return life.Status() + "\n  choices: " + string.Join(" | ", p.Choices().Select((c, i) => $"{i + 1} {c.Text}")) + (p.Toast != "" && p.ToastUntil > p.Clock ? "\n  says: " + p.Toast : "") + $"\n  holdup: {p.Why}. {p.Wait}";
        }

        static string Shot(PhoneLife life, string name)
        {
            if (!(life.View.Screen is RenderTexture rt)) return "ERROR the phone hasn't been up yet: phone look"; var was = RenderTexture.active; RenderTexture.active = rt; var t = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); RenderTexture.active = was;
            string file = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".livebridge", "shots", name + ".png")); Directory.CreateDirectory(Path.GetDirectoryName(file)); File.WriteAllBytes(file, t.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(t); return file;
        }

        public static string Style(string[] a)
        {
            var s = Playstyles.Now; if (a.Length > 2) { int i = Enumerable.Range(0, s.Count).FirstOrDefault(n => s.Name(n).Equals(a[2], StringComparison.OrdinalIgnoreCase)); if (int.TryParse(a[2], out int n2)) i = n2; s.Pick(i); }
            return s.Name(s.Current) + "\n" + string.Join("\n", s.Settings.Select(x => $"  {x.name}: {s.OptionName(x.id)}{(s.Differs(x.id) ? " (changed)" : "")}"));
        }
    }
}
