using SurviveI95.Sim;
using SurviveI95.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SurviveI95.Game
{
    /// <summary>
    /// Truck jobs in the running game (10.5d). The rules are HaulRun's; this gives it the keys, puts the truck and its load in
    /// place, and passes dispatch's words along. Drawn by Hud.Haul.cs. Keys: 1-4 take a load at the board and pick a door at the
    /// drop, Enter opens the doors once the marks are green, B looks down from above (get out and look).
    /// </summary>
    public class Haul : MonoBehaviour
    {
        PlayerCar car; TrafficManager traffic; AudioSource beeper;
        public HaulRun Run { get; private set; }
        public bool On { get; private set; }
        /// <summary>How the truck sits against its door right now, and whether it's in the yard at all.</summary>
        public BayFit Fit { get; private set; } public bool AtDrop { get; private set; } public bool Ready { get; private set; }
        public bool Above { get; private set; }
        /// <summary>Missed the exit: R sends you around for another try.</summary>
        public bool Missed { get; private set; }
        bool burned; float say; string line;

        void Awake() { car = GetComponent<PlayerCar>(); }

        /// <summary>Starts a shift at the first yard, at its load board.</summary>
        public void Begin()
        {
            Run = HaulRun.Load(car.Path); if (Run == null) return;
            traffic = GetComponent<TrafficManager>(); On = true; Above = false; Run.Say = Dispatch;
            Run.Begin(Run.Find(Run.File.jobs[0].from)); Park(Run.File.jobs[0]);
            car.Trip.CompanyFuel = true; car.SetCockpit(false);
        }

        /// <summary>Back to ordinary driving.</summary>
        public void End() { On = false; Above = false; Run = null; car.Held = false; AtDrop = Ready = Missed = false; }

        void Dispatch(string words) { line = words; say = 0f; car.Trip.Speak("Dispatch", words, 4.5f); }

        // The truck in the yard with this load on: at the straight door in a van yard, over the fill at a station.
        void Park(HaulJob j, bool move = true)
        {
            float s = car.Sim.S, lat = car.Sim.Lateral, th = car.Sim.Theta, fold = car.Sim.Rig != null ? car.Sim.Rig.Angle : 0f; var on = car.Sim.Current; var junction = car.Sim.CurrentJunction;
            bool same = car.Sim.Car.id == Run.RigOf(j).handling && !move && on == Run.At.Lot;
            car.UseCar(Run.Handling(j), true);
            if (same) { car.Sim.S = s; car.Sim.Lateral = lat; car.Sim.Theta = th; car.Sim.Current = on; car.Sim.CurrentJunction = junction; car.Sim.Rig.Angle = fold; } // still backed in: they swap the load behind you
            else
            {
                bool van = Run.RigOf(j).liquid <= 0f; var want = Run.At.IsStation ? BayKind.FuelDrop : van ? BayKind.Straight : BayKind.PullThrough;
                car.PlaceOnLot(Run.At, Run.At.Bays.Find(b => b.Kind == want));
            }
            car.Sim.LiquidShare = Run.LiquidShare(j); car.Held = true; burned = false; Missed = false; Aim(null);
        }

        void Aim(RouteSite to)
        {
            if (car.Hud == null) return; var at = to ?? Run.At;
            car.Hud.DestinationName = at.Row.name; car.Hud.DestinationExit = at.Exit; car.Hud.DestinationS = at.Exit.divergeS;
        }

        public void Take(int i)
        {
            var board = Run.Board(); if (Run.Now != HaulRun.Stage.Board || i < 0 || i >= board.Count) return;
            var j = board[i]; Park(j, false); Run.Take(j, traffic != null && traffic.Sim != null ? Mathf.Clamp01(traffic.Sim.Congestion) : 0f);
            car.Held = false; Aim(Run.To); Dispatch(j.note); car.Trip.Refuel(.8f);
        }

        /// <summary>The recovery key. True if this handled it.</summary>
        public bool Recover()
        {
            if (!On || Run == null) return false;
            if (Run.Now == HaulRun.Stage.Lost) { NextLoad(); return true; }
            if (Missed)
            {
                Run.WentAround(); Missed = false; float share = car.Sim.LiquidShare; car.Place(Mathf.Max(200f, Run.To.Exit.divergeS - 1500f)); car.Sim.LiquidShare = share; return true;
            }
            return false;
        }

        void NextLoad()
        {
            bool lost = Run.Now == HaulRun.Stage.Lost; Run.Next(); if (Run.Now != HaulRun.Stage.Board) return;
            if (Run.WentHome) { Park(Run.Board()[0]); Dispatch(lost ? "Go home, sleep, come back. There's always another load." : "Nothing north of here. Someone drove you back down to Miami."); }
            else { car.Held = true; Dispatch("Nice work. Here's what's on the board."); }
        }

        void FixedUpdate()
        {
            if (!On || Run == null || car.InMenu) return;
            var sim = car.Sim; var t = traffic != null ? traffic.Sim : null;
            float? poles = t != null && sim.Current == null && t.RunAt(sim.S) != null ? t.PoleLine(sim.S) : (float?)null;
            var was = Run.Now; float earned = Run.Earned;
            Run.Step(Time.fixedDeltaTime, sim, car.LimitMph, poles);
            if (Run.Earned != earned) car.Trip.Earn(Run.Earned - earned);
            if (was != Run.Now && Run.Now == HaulRun.Stage.Paid) Paid();
            // A tanker over on its side with fuel in it burns, and the whole response comes: the road shut, the traffic behind it standing.
            if (Run.Now == HaulRun.Stage.Lost && !burned) { burned = true; Above = false; if (t != null && sim.LiquidShare > 0f && sim.Current == null && sim.RolledOver) t.IgnitePlayer(sim.S, sim.Lateral); }
            if (Run.Now == HaulRun.Stage.Driving)
            {
                AtDrop = sim.Site == Run.To; Fit = AtDrop ? sim.FitTo(Run.Bay) : default; Ready = AtDrop && Fit.Good && Fit.Stopped;
                if (t != null && sim.Current == null && t.ClosedBetween(sim.S, Run.To.Exit.divergeS)) Run.RoadClosed();
                float past = Run.To.Exit.divergeS + RoutePath.GateLength + 5f;
                bool gone = sim.Current == null ? sim.S > past : sim.CurrentJunction != Run.To.Exit && sim.CurrentJunction.mergeS > past || sim.CurrentJunction == Run.To.Exit && !sim.InLot && sim.S > Run.To.Row.at + Run.To.Length + 25f;
                if (gone && !Missed) { Missed = true; Dispatch("You drove past it. Press R and go around."); }
            }
            else AtDrop = Ready = false;
        }

        void Paid()
        {
            car.Sim.LiquidShare = 0f; Above = false;
            if (Run.To.IsStation && car.Shop != null) { car.Shop.StationOf(Run.To).Deliver(4800f); car.Shop.Save(); }
        }

        void Update()
        {
            if (!On || Run == null || car.InMenu || car.OnFoot || Time.timeScale <= 0f) { Beep(false); return; }
            var k = Keyboard.current; var pad = Gamepad.current;
            int digit = -1;
            if (car.PhoneHasButtons) pad = null; // choosing on the phone (M7e)
            if (k != null && !car.PhoneTakesNumbers) { if (k.digit1Key.wasPressedThisFrame) digit = 0; else if (k.digit2Key.wasPressedThisFrame) digit = 1; else if (k.digit3Key.wasPressedThisFrame) digit = 2; else if (k.digit4Key.wasPressedThisFrame) digit = 3; }
            bool enter = k != null && (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame);
            // A pad: down on the d-pad steps through the doors or loads, A takes it.
            if (pad != null && (Run.Now == HaulRun.Stage.Board || AtDrop || Run.Now == HaulRun.Stage.Paid) && pad.buttonSouth.wasPressedThisFrame) { if (Run.Now == HaulRun.Stage.Board) digit = padRow; else enter = true; }
            if (pad != null && Run.Now == HaulRun.Stage.Board) { int n = Run.Board().Count; if (pad.dpad.down.wasPressedThisFrame) padRow = (padRow + 1) % n; if (pad.dpad.up.wasPressedThisFrame) padRow = (padRow + n - 1) % n; }
            switch (Run.Now)
            {
                case HaulRun.Stage.Board: if (digit >= 0) Take(digit); break;
                case HaulRun.Stage.Driving:
                    if (digit >= 0 && AtDrop && car.Shop.Here == null) Run.PickBay(digit);
                    if (k != null && k.bKey.wasPressedThisFrame || pad != null && pad.rightStickButton.wasPressedThisFrame && car.Sim.InLot) Above = !Above;
                    if (Above && !car.Sim.InLot && Mathf.Abs(car.Sim.Speed) > 9f) Above = false;
                    if (enter && Ready) Run.Finish(car.Sim);
                    break;
                case HaulRun.Stage.Paid: if (enter) NextLoad(); break;
                case HaulRun.Stage.Lost: break; // R (Recover)
            }
            Beep(car.Sim.Speed < -.15f && !car.Held);
        }
        int padRow; public int PadRow => Gamepad.current != null ? padRow : -1;

        // The backup alarm.
        void Beep(bool on)
        {
            if (beeper == null)
            {
                if (!on) return;
                const int hz = 22050; var data = new float[hz]; for (int i = 0; i < hz / 2; i++) data[i] = .22f * Mathf.Sin(2f * Mathf.PI * 1250f * i / hz) * Mathf.Min(1f, Mathf.Min(i, hz / 2 - i) / 200f);
                var clip = AudioClip.Create("BackupBeep", hz, 1, hz, false); clip.SetData(data, 0);
                beeper = gameObject.AddComponent<AudioSource>(); beeper.clip = clip; beeper.loop = true; beeper.spatialBlend = 0f; beeper.volume = .35f; beeper.playOnAwake = false;
            }
            if (on != beeper.isPlaying) { if (on) beeper.Play(); else beeper.Stop(); }
        }

        /// <summary>The view from above: over the yard with the dock at the top, or over the truck anywhere else.</summary>
        public bool LookDown(Camera cam)
        {
            if (!Above || !On) return false;
            var t = car.transform; var site = car.Sim.Site; var middle = t.position - t.forward * 7f;
            if (site != null && Run.Bay != null && Run.To == site) middle = Vector3.Lerp(middle, site.World(Run.Bay.S, Run.Bay.Lat), .3f);
            cam.transform.SetPositionAndRotation(middle + Vector3.up * 52f, Quaternion.LookRotation(Vector3.down, site != null ? site.Away : t.forward));
            return true;
        }

        public string Status() => !On || Run == null ? "no truck job" :
            System.FormattableString.Invariant($"stage={Run.Now} job={(Run.Job != null ? Run.Job.id : "-")} at={Run.At.Row.id} to={(Run.To != null ? Run.To.Row.id : "-")} door={(Run.Bay != null ? Run.Bay.Name : "-")} clock={Run.Clock:F1} due={Run.Due:F1} load={Run.Condition:F2} inLot={car.Sim.InLot} gap={Fit.Gap:F2} side={Fit.Side:F2} angle={Fit.Angle:F1} ready={Ready} hits={car.Sim.LotHits} brakes={Run.HardBrakes} speeding={Run.Speeding} earned={Run.Earned:F0} liquid={car.Sim.LiquidShare:F2} missed={Missed} said=\"{line}\"");
        public void TestDoor(int i) => Run?.PickBay(i);
        public void TestEnter() { if (Run == null) return; if (Run.Now == HaulRun.Stage.Paid) NextLoad(); else Run.Finish(car.Sim); }
        public void TestAbove(bool on) => Above = on;
    }
}
