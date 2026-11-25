using UnityEngine;

namespace FarAwayHome.Gameplay
{
    internal static class NpcVoice
    {
        internal static AudioClip Clip(string key) => Resources.Load<AudioClip>("NpcDialogue/" + key);

        internal static AudioClip Line(string key, bool female) => Clip(key + (female ? "_f" : "_m"));

        internal readonly struct Dialogue
        {
            internal readonly string Key, Text;

            internal Dialogue(string key, string text)
            {
                Key = key;
                Text = text;
            }

            internal AudioClip Record(bool female) =>
                Clip("City/" + Key + (female ? "_f" : "_m"));
        }

        internal static readonly Dialogue Engineer = new("engineer", "The air recyclers are older than half this block. I know which ones are struggling by the sound they make.");
        internal static readonly Dialogue Scientist = new("scientist", "I'm trying to grow basil in Martian soil. After six months, I've got three leaves and a very expensive salad.");
        internal static readonly Dialogue Explorer = new("explorer", "I used to take the same route every day. Then I took a wrong turn and found the best view in the city.");
        internal static readonly Dialogue Settler = new("settler", "We moved here with two suitcases. Now I've got three neighbors who won't let me carry groceries up alone.");
        internal static readonly Dialogue Technician = new("technician", "I repair door motors. Everybody remembers me when they're stuck on the wrong side of one.");
        internal static readonly Dialogue MeridianA = new("meridian_a", "Glass Meridian looks different once the storefront lights come on. Come back after your shift and take a look.");
        internal static readonly Dialogue MeridianB = new("meridian_b", "The park out east is where I go when I need a break. You can still see the mountains from there.");
        internal static readonly Dialogue DesertA = new("desert_a", "I like it here in the early morning. You can hear people opening their shops before the traffic starts.");
        internal static readonly Dialogue DesertB = new("desert_b", "If you need somewhere to sit, try the park. I take my lunch over there when the wind settles.");
        internal static readonly Dialogue ColonyA = new("colony_a", "The best part of living here is that somebody always knows where to find a spare part.");
        internal static readonly Dialogue ColonyB = new("colony_b", "I still catch myself looking for Earth's moon. Old habits, I guess.");
        internal static readonly Dialogue Work = new("work", "I'm on my way to work. I left a few things unfinished yesterday, and they've been bothering me all morning.");
        internal static readonly Dialogue Home = new("home", "I'm heading home. I think I've earned a quiet evening.");
        internal static readonly Dialogue Break = new("break", "I'm taking a walk before I have to be anywhere. I needed to get out for a few minutes.");
        internal static readonly Dialogue Idle = new("idle", "I've got a few minutes before I have to head out. What's on your mind?");
        internal static readonly Dialogue CheckinA = new("checkin_a", "Pretty good, actually. I got a chance to slow down for a bit. How's your day going?");
        internal static readonly Dialogue CheckinB = new("checkin_b", "It's been a long day. I'm looking forward to sitting down somewhere quiet.");
        internal static readonly Dialogue CheckinC = new("checkin_c", "I ran into an old friend today. Funny how small Mars can feel sometimes.");
        internal static readonly Dialogue ShopGreeting = new("shop_greeting", "Take your time. If you're looking for something specific, just ask.");
        internal static readonly Dialogue ShopPurchase = new("shop_purchase", "You're all set. Let me know how it works out for you.");
        internal static readonly Dialogue ShopFarewell = new("shop_farewell", "Take care out there. I'll see you around.");

        static readonly Dialogue[] jobs = { Engineer, Scientist, Explorer, Settler, Technician };
        static readonly Dialogue[] checkIns = { CheckinA, CheckinB, CheckinC };

        internal static Dialogue ForJob(MarsUmaCivilian.CivilianRole role) => jobs[(int)role];

        internal static Dialogue Neighborhood(int district, bool alternate) => district switch
        {
            0 => alternate ? DesertB : DesertA,
            1 => alternate ? MeridianB : MeridianA,
            _ => alternate ? ColonyB : ColonyA
        };

        internal static Dialogue CheckIn(int index) => checkIns[(int)((uint)index % (uint)checkIns.Length)];
    }
}

