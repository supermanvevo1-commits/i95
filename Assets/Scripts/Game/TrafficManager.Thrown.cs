using System.Collections;
using System.Collections.Generic;
using SurviveI95.Sim;
using SurviveI95.World;
using UnityEngine;

namespace SurviveI95.Game
{
    /// <summary>
    /// Traffic's drivers without a seatbelt (7.6): when the simulation says one went through the windshield, the glass gives, the
    /// seat is empty, and a body dressed as the driver you saw goes over the hood. Six people nobody knows stand in for
    /// traffic (People/traffic_0-5, one for each of TrafficBody's drivers). They're made while the road is quiet, one at a time.
    /// </summary>
    public partial class TrafficManager
    {
        readonly Dictionary<int, Stack<Person>> spare = new Dictionary<int, Stack<Person>>();
        readonly List<RiderDoll> fromCars = new List<RiderDoll>(); RoadObject playerBody;
        /// <summary>For tests: the last one thrown from a car, traffic's or the player's.</summary>
        public RiderDoll LastThrown { get; private set; }

        /// <summary>The seated figure the ragdoll is made of: a motorcyclist sitting upright.</summary>
        public GameObject SeatedFigure
        {
            get
            {
                if (kits.TryGetValue("motorcycle_cruiser", out var k)) return k.Figure; foreach (var any in kits.Values) return any.Figure;
                k = BikeKit.Load("motorcycle_cruiser", root); if (k == null) return null; kits["motorcycle_cruiser"] = k; return k.Figure;
            }
        }

        /// <summary>Which of the six is at the wheel: the third and the last are women.</summary>
        public bool WomanDriving(TrafficCar c) { int who = Pick(c, 2) % TrafficBody.PeopleCount; return who == 2 || who == 5; }

        /// <summary>The body thrown from this vehicle, if it's near enough to be drawn.</summary>
        public RiderDoll BodyOf(TrafficCar c) { if (c != null) foreach (var o in Sim.RoadObjects) if (o.Rider == c && o.View is RiderDoll d) return d; return null; }

        IEnumerator MakeSpares()
        {
            yield return new WaitForSeconds(4f);
            for (int i = 0; i < TrafficBody.PeopleCount; i++)
            {
                var load = Resources.LoadAsync<GameObject>("People/traffic_" + i); yield return load; yield return new WaitForSeconds(.4f);
                var p = MakePerson(i); if (p != null) GiveBack(i, p); yield return new WaitForSeconds(.4f);
            }
        }
        Person MakePerson(int who) => Person.Make("traffic_" + who, root);
        void GiveBack(int who, Person p) { p.gameObject.SetActive(false); if (!spare.TryGetValue(who, out var s)) spare[who] = s = new Stack<Person>(); s.Push(p); }

        RiderDoll ThrowDriver(RoadObject o, RoutePath road)
        {
            var figure = SeatedFigure; if (figure == null) return null;
            Vector3 fwd = road.Tangent(o.S), right = road.Right(o.S); var c = o.Rider; RiderDoll doll;
            if (o.Up > 0f && c.View is View v)
            {
                float high = VehicleShape.Height(c.Def); var car = v.Root.transform; var hole = car.TransformPoint(new Vector3(-.36f, high < 2.4f ? high * .78f : Mathf.Min(2.2f, high * .66f), c.Length / 2f - TrafficSim.WindshieldBack));
                var vel = fwd * o.SpeedS + right * o.SpeedLat + Vector3.up * o.SpeedUp; float side = (c.Id & 1) == 0 ? 1f : -1f;
                doll = RiderDoll.Throw(figure, ThrownBody.RootFor(figure, hole, car.rotation * ThrownBody.HeadFirst), car.rotation * ThrownBody.HeadFirst, vel, ThrownBody.Tumble(car.right, car.forward, Mathf.Abs(o.SpeedS), side), side, true);
                ThrownBody.Burst(hole, vel, car.rotation); GetComponent<GameAudio>()?.Glass(hole);
            }
            else
            {
                var facing = Quaternion.LookRotation(fwd, Vector3.up) * Quaternion.Euler(0f, o.Yaw * Mathf.Rad2Deg, o.Id % 2 == 0 ? 80f : -80f);
                doll = RiderDoll.Throw(figure, ThrownBody.RootFor(figure, road.Point(o.S, o.Lateral) + Vector3.up * .35f, facing), facing, fwd * o.SpeedS, Vector3.zero);
            }
            int who = Pick(c, 2) % TrafficBody.PeopleCount; var person = spare.TryGetValue(who, out var s) && s.Count > 0 ? s.Pop() : MakePerson(who);
            if (person != null) { person.gameObject.SetActive(true); ThrownBody.Wear(person, doll, figure); doll.Worn = person; doll.Gone = () => GiveBack(who, person); }
            FromCar(doll, c, road, o.S); return doll;
        }

        /// <summary>A body out of a car is one that cars, poles and piers are solid to; its own car lets it out first.</summary>
        public void FromCar(RiderDoll doll, object own, RoutePath road, float s) { doll.Leave(own); ThrownBody.Standing(road, s, doll.Ground); fromCars.Add(doll); LastThrown = doll; }

        /// <summary>The player's own driver lies in the road for everyone else too, wherever the ragdoll has got to.</summary>
        void SyncThrown()
        {
            var mine = !player.IsBike && player.Sim.Ejected && player.Sim.Current == null ? player.Thrown : null;
            if (mine != null && mine.Pelvis != null)
            {
                mine.OnRoad(player.Path, playerBody != null ? playerBody.S : player.Sim.S, out float s, out float lat);
                if (playerBody == null) playerBody = Sim.AddPlayerBody(s, lat);
                Carry(playerBody, mine, s, lat); if (playerBody.Moved) { playerBody.Moved = false; if (mine.Pelvis.position.y - player.Path.Center(s).y < .5f) mine.Kick(player.Path.Tangent(s) * playerBody.SpeedS + player.Path.Right(s) * playerBody.SpeedLat + Vector3.up); }
            }
            else if (playerBody != null) { Sim.RemoveBody(playerBody); playerBody = null; }
            fromCars.RemoveAll(d => d.Root == null);
            foreach (var d in fromCars) if (!d.Landed && d.Pelvis.position.y - d.Ground.position.y < .42f) { d.Landed = true; GetComponent<GameAudio>()?.Thud(d.Pelvis.position); }
            ThrownBody.Solids(fromCars, player, Sim, root);
        }

        static void Carry(RoadObject o, RiderDoll doll, float s, float lat)
        {
            o.S = s; o.Lateral = lat; o.Up = Mathf.Max(0f, doll.Pelvis.position.y - doll.Ground.position.y - .35f);
        }

        void LateUpdate() { foreach (var d in fromCars) if (d.Root != null && d.Worn != null) d.Worn.Follow(d); }
    }
}
