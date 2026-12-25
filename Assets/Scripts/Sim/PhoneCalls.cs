using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace SurviveI95.Sim
{
    /// <summary>
    /// Calls (M7e): one look down to answer or dial (none with the car's own screen), then eyes up. They speak, you pick what
    /// to say back, and part of your mind is on it until you hang up. A missed call leaves a voicemail.
    /// </summary>
    public partial class Phone
    {
        PhoneFriend with; PhoneLine[] script; PhoneMessage ringFor; int line; float ringUntil = -1f, dialUntil = -1f, lineUntil, waitUntil; bool waiting, prompted;
        public bool Ringing => ringUntil > 0f;
        public bool Dialing => dialUntil > 0f;
        public bool InCall => script != null || Dialing;
        public PhoneFriend CallWith => with;
        public float CallFor { get; private set; }
        /// <summary>Extra seconds the foot takes to reach the brake with half a mind on a call.</summary>
        public float FootLag => InCall ? .1f : 0f;
        public int CallsTaken { get; private set; }
        public int CallsMissed { get; private set; }

        List<PhoneFriend> Callable() => friends.Where(f => f.VoicemailNew || !f.Def.noCalls && !f.Gone).OrderByDescending(f => f.VoicemailNew).ThenByDescending(f => f.LastAt).Take(Most).ToList();
        public List<PhoneFriend> CallList => Callable();

        void Ring(PhoneFriend f, PhoneMessage m)
        {
            with = f; ringFor = m; lastBuzz = Clock;
            if (CallsQuiet) { Missed(); return; }
            ringUntil = Clock + 18f; JustRang = true; if (EyesDown && !OwnLook && typing == null || Eyes == Look.Dash) On = Page.Call;
            if (Where == Spot.Passenger) { Tell(f.Def.name + " is calling"); return; }
            Tell(f.Def.unknown ? "Unknown number calling" + (DashAnswers ? ".  1  ANSWER" : "") : f.Def.name + " is calling" + (DashAnswers ? ".  1  ANSWER" : ""), 18f);
        }
        bool DashAnswers => OnDash && Where == Spot.Mount;

        void CallChoices()
        {
            if (Ringing) { choices.Add(C("Answer")); choices.Add(C("Decline")); return; }
            if (script != null && waiting) foreach (var r in script[line].replies.Take(3)) choices.Add(C(Fill(r.say)));
        }

        void CallChoose(int n)
        {
            if (Ringing) { if (n == 1) { ringUntil = -1f; answered[ringFor.id] = (0, Clock); CallsTaken++; Begin(with, ringFor.lines); } else { Missed(); } return; }
            if (script == null || !waiting) return; var r = script[line].replies[n - 1]; string say = Fill(r.say); waiting = false; Say(DriverName, say); Warm(with, r.feel);
            if (!string.IsNullOrEmpty(r.promise)) Promise(with, new PhoneReply { say = say, promise = r.promise, value = r.value });
            if (!string.IsNullOrEmpty(r.then)) Say(with.Def.name, Fill(r.then));
            Next();
        }

        void Begin(PhoneFriend f, PhoneLine[] lines)
        {
            with = f; script = lines; line = 0; CallFor = 0f; f.CalledAt = Clock; Toast = ""; prompted = false; SayLine(); if (Eyes == Look.Phone) On = Page.Call;
        }

        void SayLine() { Say(with.Def.name, Fill(script[line].say)); lineUntil = sayUntil; waiting = false; }
        void Next() { prompted = false; lineUntil = sayUntil; if (++line >= script.Length) { line = script.Length - 1; ending = true; } else { Say(with.Def.name, Fill(script[line].say)); lineUntil = sayUntil; } }
        bool ending; float voicemailAt = -99f;

        public void Dial(PhoneFriend f)
        {
            if (InCall || Ringing) return;
            if (f.VoicemailNew) { f.VoicemailNew = false; Say(f.Def.name, f.Voicemail); if (!Heard.Contains(f.Def.id)) Heard.Add(f.Def.id); return; }
            with = f; dialUntil = Clock + 4f; On = Page.Call; JustRang = false;
        }
        /// <summary>Whose voicemail has been played.</summary>
        public readonly List<string> Heard = new List<string>();

        void Missed()
        {
            ringUntil = -1f; if (ringFor == null) return; CallsMissed++; if (On == Page.Call) On = Page.Home;
            if (!string.IsNullOrEmpty(ringFor.voicemail)) { with.Voicemail = Fill(ringFor.voicemail); with.VoicemailNew = true; voicemailAt = Clock; if (!CallsQuiet) Tell("Voicemail from " + (with.Def.unknown ? "an unknown number" : with.Def.name)); }
            if (!with.Def.unknown) Warm(with, -.12f); ringFor = null;
        }

        public void HangUp()
        {
            if (Ringing) { Missed(); return; }
            if (script != null && !ending) Warm(with, -.1f); script = null; dialUntil = -1f; waiting = ending = false; lastBuzz = Clock; if (On == Page.Call) On = Page.Home; if (Eyes == Look.Road && Where == Spot.Hand) idle = 5f;
        }

        void CrashOnCall() { if (script != null) { Say(with.Def.name, "What was that? Are you there?!"); lineUntil = sayUntil; } }

        void Calls(float dt)
        {
            if (Ringing && Clock > ringUntil) { Missed(); return; }
            if (Dialing)
            {
                if (Clock < dialUntil) return; dialUntil = -1f; var f = with;
                if (f.Def.dial != null && f.Def.dial.Length > 0 && Clock - f.CalledAt > 90f) { Begin(f, f.Def.dial); Warm(f, .12f); }
                else { bool again = Clock - f.CalledAt < 300f; f.CalledAt = Clock; Say(f.Def.name, again ? "You already called. Drive." : "You've reached " + f.Def.name + ". Leave a message."); if (!again) Warm(f, .05f); On = On == Page.Call ? Page.Home : On; }
                return;
            }
            if (script == null) return; CallFor += dt;
            if (ending) { if (Clock > sayUntil + .4f) HangUp(); return; }
            if (waiting)
            {
                if (Clock < waitUntil) return;
                if (!prompted) { prompted = true; Say(with.Def.name, "Hello? You there?"); waitUntil = Clock + 9f; return; }
                waiting = false; Warm(with, -.1f); Next(); return;
            }
            if (Clock < lineUntil) return; var now = script[line];
            if (now.replies != null && now.replies.Length > 0) { waiting = true; waitUntil = Clock + 9f; } else Next();
        }
    }
}
