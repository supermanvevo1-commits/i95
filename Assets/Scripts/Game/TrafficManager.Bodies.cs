using System.Collections.Generic;
using SurviveI95.Data;
using SurviveI95.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace SurviveI95.Game
{
    /// <summary>
    /// Traffic's real-looking bodies (7.8): each kind of vehicle has one or more looks, and a car keeps the look its number
    /// gives it. Close by you see in through the glass to the driver, and the wheels turn; further off it's a simpler
    /// model; past batchDistance the simplest, drawn in batches. A kind without models keeps the old simple shape.
    /// </summary>
    public partial class TrafficManager
    {
        /// <summary>Within this many meters traffic wears its full model.</summary>
        public float closeDistance = 40f;

        readonly Dictionary<string, string[]> looks = new Dictionary<string, string[]>();
        readonly Dictionary<int, Material[]> bodyMaterials = new Dictionary<int, Material[]>();
        readonly Dictionary<Mesh, List<Matrix4x4>[]> farBodies = new Dictionary<Mesh, List<Matrix4x4>[]>();
        Material clearGlass, clearGlassPhone, schoolBusYellow;
        const int Taxi = 12, Trooper = 13, SchoolBus = 14, PaintKinds = 15; // after the twelve paints

        /// <summary>Loads every look of this kind: suv_a, suv_b and so on.</summary>
        void LoadLooks(VehicleDefinition def)
        {
            var found = new List<string>();
            for (char letter = 'a'; letter <= 'z'; letter++)
            {
                string look = def.id + "_" + letter;
                var set = TrafficBody.Load(look); if (set == null) break;
                sets[look] = set; found.Add(look);
            }
            if (found.Count > 0) looks[def.id] = found.ToArray();
        }

        /// <summary>Which model a car wears: the same one for as long as it's on the road. Troopers always drive the first SUV.</summary>
        string LookOf(TrafficCar c)
        {
            if (!looks.TryGetValue(c.Def.id, out var l)) return c.Def.id;
            return c.Police != null ? l[0] : l[Pick(c, 0) % l.Length];
        }

        static int Pick(TrafficCar c, int what) { unchecked { uint h = ((uint)c.Id + (uint)what * 7919u) * 2654435761u; h ^= h >> 15; h *= 2246822519u; return (int)(h >> 8 & 0xffff); } }

        /// <summary>The paint the simulation gave it, which is also what the game calls it by ("a red pickup").</summary>
        int PaintOf(TrafficCar c)
        {
            if (c.Police != null) return Trooper;
            string id = c.Def.id;
            if (id == "taxi") return Taxi;
            if (id == "school_bus") return SchoolBus;
            return c.PaintIndex % Paints.Length;
        }

        Material PaintMaterial(int paint)
        {
            if (paint == Trooper) return trooper[0];
            if (paint == Taxi) return taxi[0];
            if (paint == SchoolBus) return schoolBusYellow != null ? schoolBusYellow : schoolBusYellow = Surface(Find("Universal Render Pipeline/Lit"), new Color(.93f, .55f, .02f), .6f);
            return paintMaterials[paint][0];
        }

        Material[] BodyMaterials(TrafficCar c, bool phone, bool close)
        {
            int paint = PaintOf(c), who = Pick(c, 2) % TrafficBody.PeopleCount, key = (paint * 16 + who) * 4 + (close ? 2 : 0) + (phone ? 1 : 0);
            if (bodyMaterials.TryGetValue(key, out var made)) return made;
            if (clearGlass == null)
            {
                clearGlass = TrafficBody.ClearGlass(); clearGlassPhone = new Material(clearGlass);
                clearGlassPhone.EnableKeyword("_EMISSION"); clearGlassPhone.SetColor("_EmissionColor", new Color(.022f, .038f, .075f)); // the same faint screen light as the solid glass
                clearGlassPhone.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            var glass = close ? (phone ? clearGlassPhone : clearGlass) : (phone ? phoneMaterials : paintMaterials)[0][TrafficModels.Glass];
            return bodyMaterials[key] = new[] { PaintMaterial(paint), glass, TrafficBody.Palette(who) };
        }

        /// <summary>The wheels of a new view, one piece an axle, so they can turn.</summary>
        void MakeWheels(View v)
        {
            var b = v.Set.Body; if (b == null) return;
            v.Wheels = new List<(Transform, MeshRenderer, float, Vector3)>();
            void Add(List<TrafficBody.Axle> axles, Transform parent)
            {
                foreach (var a in axles)
                {
                    var g = new GameObject("Wheels", typeof(MeshFilter), typeof(MeshRenderer)); g.transform.SetParent(parent, false); g.transform.localPosition = a.At;
                    g.GetComponent<MeshFilter>().sharedMesh = a.Mesh; g.SetActive(false);
                    v.Wheels.Add((g.transform, g.GetComponent<MeshRenderer>(), a.Radius, a.At));
                }
            }
            Add(b.Axles, v.Root.transform); if (v.TrailerRoot != null) Add(b.TrailerAxles, v.TrailerRoot);
        }

        /// <summary>The model for how far off it is, and how far its wheels have rolled (HoldToRoad turns them).</summary>
        void ShowBody(TrafficCar c, View v, float distance)
        {
            var b = v.Set.Body;
            bool close = distance < (v.Close ? closeDistance + 6f : closeDistance); // a little give, so a car at the edge doesn't flicker
            if (close != v.Close || !v.Used || c.Thrown != v.Broken)
            {
                v.Close = close; v.Used = true; v.Broken = c.Thrown;
                v.Filter.sharedMesh = close ? (c.Thrown ? TrafficBody.Broken(v.Key) : null) ?? b.Near : b.Mid; // the windshield gone and nobody at the wheel (7.6)
                if (v.TrailerRoot != null) v.TrailerRoot.GetComponent<MeshFilter>().sharedMesh = close || b.TrailerMid == null ? b.Trailer : b.TrailerMid;
                foreach (var w in v.Wheels) w.at.gameObject.SetActive(close);
                DressBody(c, v, v.PhoneLit);
            }
            if (!close || Time.deltaTime <= 0f) return;
            v.Rolled = Mathf.Repeat(v.Rolled + c.Speed * Time.deltaTime, 10000f);
        }

        void DressBody(TrafficCar c, View v, bool phone)
        {
            var mats = BodyMaterials(c, phone, v.Close);
            v.Renderer.sharedMaterials = v.Broken && v.Close && v.Filter.sharedMesh.subMeshCount > 3 ? new[] { mats[0], mats[1], mats[2], ThrownBody.Cracked() } : mats; if (v.TrailerRenderer != null) v.TrailerRenderer.sharedMaterials = mats;
            foreach (var w in v.Wheels) { w.shown.sharedMaterials = new[] { mats[TrafficBody.Paint], mats[TrafficBody.Rest] }; w.shown.shadowCastingMode = v.Renderer.shadowCastingMode; }
        }

        /// <summary>A distant car goes into its look's batches: its paint with the others of that paint, the rest with every
        /// car of that look. False when this kind has no model of its own.</summary>
        bool BatchBody(TrafficCar c, TrafficModels.Set set, Matrix4x4 m)
        {
            if (set.Body == null) return false;
            if (!farBodies.TryGetValue(set.Far, out var lists)) farBodies[set.Far] = lists = new List<Matrix4x4>[PaintKinds + 1];
            int paint = PaintOf(c); if (paint < Paints.Length) paint = Tone(paint);
            (lists[paint] ??= new List<Matrix4x4>()).Add(m); (lists[PaintKinds] ??= new List<Matrix4x4>()).Add(m);
            return true;
        }

        void DrawBodies(ref int cars, ref int calls, ref int tris)
        {
            foreach (var kv in farBodies)
                for (int i = 0; i <= PaintKinds; i++)
                {
                    var at = kv.Value[i]; if (at == null || at.Count == 0) continue;
                    int sub = i == PaintKinds ? 1 : 0, count = (int)kv.Key.GetIndexCount(sub);
                    if (drawFar && count > 0)
                    {
                        Graphics.DrawMeshInstanced(kv.Key, sub, sub == 1 ? TrafficBody.Palette(0) : PaintMaterial(i), at, null, ShadowCastingMode.Off, false);
                        calls++; tris += count / 3 * at.Count;
                    }
                    if (sub == 1) cars += at.Count;
                    at.Clear();
                }
        }

        /// <summary>For tests: how many looks each kind has, and what's in view now.</summary>
        public string LooksReport()
        {
            var sb = new System.Text.StringBuilder(); int close = 0, mid = 0, far = 0;
            foreach (var c in Sim.Cars) { if (!(c.View is View v)) far++; else if (v.Close) close++; else mid++; }
            foreach (var kv in looks) sb.Append(kv.Key).Append(' ').Append(kv.Value.Length).Append(", ");
            return $"{sets.Count} shapes; near {close}, middle {mid}, far {far} | looks: {sb}";
        }
    }
}
