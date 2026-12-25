using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace SurviveI95.Game
{
    /// <summary>
    /// Clothes in sets. A model that can change has its pieces named "Set&lt;n&gt;_&lt;Slot&gt;" (Set1_Top, Set1_Jeans) and its skin in zones named
    /// "Body_&lt;Zone&gt;". Wearing a set shows its pieces, keeps set 1's piece in any slot the set lacks, and hides the skin that is covered, so
    /// nothing pokes through. Garments from another model with the same bone names can be put on too (Add).
    /// </summary>
    public class Outfit : MonoBehaviour
    {
        /// <summary>Which skin each slot covers. A slot not listed here covers nothing.</summary>
        static readonly Dictionary<string, string[]> Covers = new Dictionary<string, string[]>
        {
            ["Top"] = new[] { "Torso", "Hips", "UpperArms" }, ["LongTop"] = new[] { "Torso", "Hips", "UpperArms", "Forearms" }, ["HighTop"] = new[] { "Torso", "Hips", "UpperArms", "Chest" }, ["Jacket"] = new[] { "Torso", "Hips", "UpperArms", "Forearms" }, ["Dress"] = new[] { "Torso", "Hips", "UpperArms", "Forearms", "Legs" }, ["Gown"] = new[] { "Hips", "Legs", "Feet" }, ["Skirt"] = new[] { "Hips", "Legs" }, ["Jeans"] = new[] { "Hips", "Legs", "Calves" }, ["Legs"] = new[] { "Hips", "Legs", "Calves" }, ["Shoes"] = new[] { "Feet" }, ["Gloves"] = new[] { "Hands" },
        };
        readonly Dictionary<string, Dictionary<string, Renderer>> sets = new Dictionary<string, Dictionary<string, Renderer>>(); readonly Dictionary<string, Renderer> skin = new Dictionary<string, Renderer>();
        public string Now { get; private set; } = "";
        public IEnumerable<string> Sets => sets.Keys;

        /// <summary>Gives a person their wardrobe, dressed in the first set; null when the model has none.</summary>
        public static Outfit On(Person p)
        {
            var all = p.GetComponentsInChildren<Renderer>(true); if (!all.Any(r => r.name.StartsWith("Set1_"))) return null;
            var o = p.gameObject.AddComponent<Outfit>();
            foreach (var r in all) if (r.name.StartsWith("Body_")) o.skin[r.name.Substring(5)] = r; else if (r.name.StartsWith("Set")) o.Keep(r);
            o.Wear("1"); o.Wear(PlayerPrefs.GetString("outfit_" + o.name, "1")); return o;
        }

        // A long and a short top are worn in the same place, as are jeans and any other trousers.
        static string Place(string slot) => slot == "LongTop" || slot == "HighTop" ? "Top" : slot == "Jeans" || slot == "Skirt" ? "Legs" : slot;

        void Keep(Renderer r) { int cut = r.name.IndexOf('_'); string set = r.name.Substring(3, cut - 3), slot = r.name.Substring(cut + 1); if (!sets.TryGetValue(set, out var s)) sets[set] = s = new Dictionary<string, Renderer>(); s[slot] = r; }

        /// <summary>Changes clothes. An unknown set changes nothing: there is always something on.</summary>
        public bool Wear(string set)
        {
            if (!sets.TryGetValue(set, out var pick)) return false; Now = set; var worn = new Dictionary<string, Renderer>(sets["1"]); foreach (var s in pick) { foreach (var same in worn.Keys.Where(k => Place(k) == Place(s.Key) || (s.Key == "Dress" || s.Key == "Gown") && (Place(k) == "Top" || Place(k) == "Legs") || s.Key == "Jacket" && Place(k) == "Top" && !pick.Keys.Any(q => Place(q) == "Top")).ToList()) worn.Remove(same); worn[s.Key] = s.Value; }
            foreach (var s in sets.Values) foreach (var r in s.Values) r.gameObject.SetActive(worn.ContainsValue(r));
            var hidden = new HashSet<string>(); foreach (var w in worn) if (Covers.TryGetValue(w.Key, out var zones)) hidden.UnionWith(zones);
            foreach (var z in skin) z.Value.gameObject.SetActive(!hidden.Contains(z.Key)); return true;
        }

        static readonly Dictionary<string, string> Names = new Dictionary<string, string> { ["1"] = "Ivory blouse and wrap skirt", ["2"] = "Emerald satin dress", ["3"] = "Pinstripe suit", ["4"] = "Black satin evening dress", ["5"] = "Oxblood leather jacket", ["6"] = "Red sundress" };
        /// <summary>Puts on the next set and remembers it for next time. Gives its name, or nothing when there is only one.</summary>
        public string Next()
        {
            var all = sets.Keys.OrderBy(k => k).ToList(); if (all.Count < 2) return ""; string to = all[(all.IndexOf(Now) + 1) % all.Count]; Wear(to); PlayerPrefs.SetString("outfit_" + name, to); return Names.TryGetValue(to, out var n) ? n : "Outfit " + to;
        }

        /// <summary>Puts a garment made for the same skeleton into a set: its mesh is hung on this person's bones by name.</summary>
        public bool Add(SkinnedMeshRenderer garment, string set, string slot)
        {
            var bones = GetComponentsInChildren<Transform>(true).GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First()); if (garment.bones.Any(b => b == null || !bones.ContainsKey(b.name))) return false;
            var g2 = new GameObject($"Set{set}_{slot}").AddComponent<SkinnedMeshRenderer>(); g2.transform.SetParent(transform, false); g2.sharedMesh = garment.sharedMesh; g2.sharedMaterials = garment.sharedMaterials; g2.bones = garment.bones.Select(b => bones[b.name]).ToArray(); g2.rootBone = bones["pelvis"]; g2.updateWhenOffscreen = true;
            Keep(g2); Wear(Now); return true;
        }

        public string Describe() => $"wearing set {Now} of {string.Join(", ", sets.Select(s => s.Key + " (" + string.Join(" ", s.Value.Keys) + ")"))}; skin showing: {string.Join(" ", skin.Where(z => z.Value.gameObject.activeSelf).Select(z => z.Key))}";
    }
}
