using System;
using System.Collections.Generic;
using UnityEngine;

namespace SurviveI95.Sim
{
    // What's in each driver's phone (M7e): who writes to them, what they say and when, and how it can end. All of it is in
    // Resources/Data/phone.json, whose note explains every field.

    /// <summary>One of the answers to a message.</summary>
    [Serializable] public class PhoneReply
    {
        public string say, wrong, promise, then; public float feel, value;
        /// <summary>One or two letters: "k", "no".</summary>
        public bool Curt => say != null && say.Trim().Length <= 2;
    }
    /// <summary>Something said on a call, and what can be said back.</summary>
    [Serializable] public class PhoneLine { public string say; public PhoneReply[] replies; }

    [Serializable] public class PhoneMessage
    {
        public string id, from, on, after, needs, say, voicemail;
        public float minute, left, at, delay;
        public bool call, quiet, chatter, photo;
        public PhoneReply[] replies; public PhoneLine[] lines;
    }

    [Serializable] public class PhoneContact
    {
        public string id, name, who, group;
        public float feel, weight;
        public bool sees, unknown, noCalls, easy;
        public string[] worried, ignored, kept, broke, caught, enough, texting, sam, gossip, curt;
        public PhoneLine[] dial;
    }

    /// <summary>Something you can write to them first, when there's time (standing in traffic), and what comes back.</summary>
    [Serializable] public class PhoneOpener { public string to, say, back; public PhoneReply[] replies; }
    /// <summary>Someone's best at Tailback, and what they say when you beat it.</summary>
    [Serializable] public class PhoneRival { public string who, beaten; public int best; }

    [Serializable] public class PhoneEnding { public string with, when, feel, say; }

    [Serializable] public class PhoneBook
    {
        public string driver; public float typing = 1f; public bool typos; public int tickets;
        public PhoneContact[] contacts; public PhoneMessage[] messages; public PhoneEnding[] endings; public PhoneRival[] rivals; public PhoneOpener[] openers;

        [Serializable] class Table { public PhoneContact anyone; public List<PhoneBook> phones = new List<PhoneBook>(); }

        public static List<PhoneBook> Parse(string json)
        {
            var t = JsonUtility.FromJson<Table>(json);
            // Someone with nothing of their own to say about it says what anyone would.
            foreach (var b in t.phones) foreach (var c in b.contacts)
            {
                c.worried = Or(c.worried, t.anyone.worried); c.ignored = Or(c.ignored, t.anyone.ignored); c.kept = Or(c.kept, t.anyone.kept); c.broke = Or(c.broke, t.anyone.broke); c.caught = Or(c.caught, t.anyone.caught);
                c.enough = Or(c.enough, t.anyone.enough); c.texting = Or(c.texting, t.anyone.texting); c.sam = Or(c.sam, t.anyone.sam); c.gossip = Or(c.gossip, t.anyone.gossip); c.curt = Or(c.curt, t.anyone.curt);
            }
            return t.phones;
        }
        static string[] Or(string[] own, string[] anyone) => own != null && own.Length > 0 ? own : anyone;

        public static PhoneBook For(string driver)
        {
            var asset = Resources.Load<TextAsset>("Data/phone"); var none = new PhoneBook { driver = driver, contacts = new PhoneContact[0], messages = new PhoneMessage[0], endings = new PhoneEnding[0] };
            return asset == null || string.IsNullOrEmpty(driver) ? none : Parse(asset.text).Find(b => b.driver == driver) ?? none;
        }
    }

    /// <summary>One line of a chat.</summary>
    public class PhoneEntry
    {
        public string Text; public bool Mine, Read, Heard, Photo, BySam; public float At, ReadAt = -1f, SentAt; public PhoneMessage From;
        /// <summary>What was meant, when the car sent something else.</summary>
        public string Meant;
    }

    /// <summary>Someone in the phone, and how things stand between you this run.</summary>
    public class PhoneFriend
    {
        public PhoneContact Def; public readonly List<PhoneEntry> Log = new List<PhoneEntry>();
        /// <summary>-1 done with you to 1 warm.</summary>
        public float Feel;
        /// <summary>The message still waiting for an answer.</summary>
        public PhoneEntry Open;
        public int Curt, Ignored, Answered, Unread, Lied; public bool Gone, Worried, MetSam; public float LastAt = -1f, CalledAt = -99f; public string Voicemail; public bool VoicemailNew;
        public string Mood => Feel <= -.7f ? "done with you" : Feel <= -.25f ? "annoyed" : Feel >= .35f ? "warm" : "fine";
    }

    /// <summary>Something said that the drive will prove right or wrong.</summary>
    public class PhonePromise { public PhoneFriend To; public string Kind, Said; public float MadeAt, By, Value, Over; }
}
