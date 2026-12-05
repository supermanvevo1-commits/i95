using System.Collections.Generic;
using SurviveI95.Sim;
using UnityEngine;

namespace SurviveI95.Game
{
    /// <summary>
    /// Draws tanker fires (6.7): flames over the burning pool (as wide as it is), a thick black column of smoke rising a few
    /// hundred meters and leaning west on the trade wind (seen for miles), and an orange light that flickers on everything
    /// near. When the foam knocks the fire down the flames shrink and the smoke turns gray and thins.
    /// </summary>
    public class FireView : MonoBehaviour
    {
        class View { public GameObject Root; public ParticleSystem Flames, Smoke; public Light Glow; }
        readonly Dictionary<TankerFire, View> views = new Dictionary<TankerFire, View>();
        PlayerCar player; TrafficManager traffic;

        void Start() { player = GetComponent<PlayerCar>(); traffic = GetComponent<TrafficManager>(); }

        void Update()
        {
            if (traffic == null || traffic.Sim == null) return;
            var sim = traffic.Sim;
            foreach (var f in sim.Fires) if (!views.ContainsKey(f)) views[f] = Make();
            var gone = new List<TankerFire>();
            foreach (var kv in views) if (!sim.Fires.Contains(kv.Key)) gone.Add(kv.Key);
            foreach (var f in gone) { Destroy(views[f].Root); views.Remove(f); }
            foreach (var kv in views)
            {
                var f = kv.Key; var v = kv.Value;
                v.Root.transform.position = player.Path.Point(f.S, f.Lateral);
                float r = Mathf.Max(0f, f.Radius), burning = f.Out ? 0f : Mathf.Clamp01(r / 6f);
                var fs = v.Flames.shape; fs.radius = Mathf.Max(.5f, r * .8f);
                var fe = v.Flames.emission; fe.rateOverTime = 40f + r * r * 1.6f * burning;
                var fm = v.Flames.main; fm.startSize = new ParticleSystem.MinMaxCurve(2f + r * .12f, 4f + r * .22f);
                if (burning <= 0f && v.Flames.isEmitting) v.Flames.Stop();
                // Black while it burns; gray and thinner under the foam; gone a while after it's out.
                var sm = v.Smoke.main; sm.startColor = Color.Lerp(new Color(.5f, .5f, .5f, .18f), new Color(.07f, .065f, .06f, .4f), burning);
                var se = v.Smoke.emission; se.rateOverTime = f.Out ? 0f : 10f + 26f * burning;
                var ss = v.Smoke.shape; ss.radius = Mathf.Max(1f, r * .35f);
                v.Glow.intensity = burning * (9f + Mathf.PerlinNoise(Time.time * 7f, f.S) * 6f);
                v.Glow.range = 30f + r * 2.5f;
            }
        }

        View Make()
        {
            var mat = player.smokeMaterial;
            var root = new GameObject("TankerFire");
            var v = new View { Root = root };
            v.Flames = System(root.transform, "Flames", mat, 500);
            var m = v.Flames.main; m.startLifetime = new ParticleSystem.MinMaxCurve(.8f, 1.6f); m.startSpeed = new ParticleSystem.MinMaxCurve(2f, 5f);
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(3f, 1.2f, .25f, .9f), new Color(2.2f, .55f, .1f, .8f)); m.gravityModifier = -.25f;
            var col = v.Flames.colorOverLifetime; col.enabled = true;
            var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, .5f, .2f), .6f), new GradientColorKey(new Color(.2f, .1f, .05f), 1f) },
                                        new[] { new GradientAlphaKey(.9f, 0f), new GradientAlphaKey(.7f, .5f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var fs = v.Flames.shape; fs.shapeType = ParticleSystemShapeType.Circle; fs.rotation = new Vector3(-90f, 0f, 0f);
            v.Smoke = System(root.transform, "SmokeColumn", mat, 1500);
            var s = v.Smoke.main; s.startLifetime = new ParticleSystem.MinMaxCurve(28f, 40f); s.startSpeed = new ParticleSystem.MinMaxCurve(7f, 9f);
            s.startSize = new ParticleSystem.MinMaxCurve(12f, 20f); s.gravityModifier = -.02f; s.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            var size = v.Smoke.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 4f));
            // The trade wind blows from the east: the column leans west (-x in this world).
            var vel = v.Smoke.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-1.6f, -.9f); vel.y = new ParticleSystem.MinMaxCurve(0f, 0f); vel.z = new ParticleSystem.MinMaxCurve(-.3f, .3f);
            var ss = v.Smoke.shape; ss.shapeType = ParticleSystemShapeType.Circle; ss.rotation = new Vector3(-90f, 0f, 0f);
            v.Smoke.transform.localPosition = Vector3.up * 3f;
            var lg = new GameObject("FireLight").AddComponent<Light>();
            lg.transform.SetParent(root.transform, false); lg.transform.localPosition = Vector3.up * 4f;
            lg.type = LightType.Point; lg.color = new Color(1f, .55f, .2f); lg.shadows = LightShadows.None;
            v.Glow = lg;
            return v;
        }

        static ParticleSystem System(Transform parent, string name, Material mat, int max)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = max;
            if (mat != null) go.GetComponent<ParticleSystemRenderer>().sharedMaterial = mat;
            ps.Play();
            return ps;
        }
    }
}
