using System;
using System.Linq;

namespace FarAwayHome.Gameplay.Social
{
    [Serializable] public sealed class FamilyChild
    {
        public string id, name, mother, motherName, partner, memory;
        public bool female, meridian, sick, birthAnnounced, movedOut;
        public double bornAt, lastCareAt, lastActivityAt = -1000d;
        public int unit, missedCare, bond = 50;
    }

    public sealed partial class SocialLedger
    {
        public const int FamilyLimit = 100;
        public const double BirthDelay = 72d;
        public const double HoursPerFamilyYear = 168d;
        static readonly string[] Girls = { "Iris","Leila","Nia","Mara","Tessa","June","Zora","Amara","Skye","Cleo","Nadia","Mina","Lena","Nora","Rhea","Ada","Kira","Asha","Vera","Rina" };
        static readonly string[] Boys = { "Arun","Felix","Leo","Ravi","Samir","Jules","Kit","Kai","Leon","Emil","Ezra","Omar","Ivo","Ben","Rami","Dane","Tariq","Eli","Tomas","Nico" };

        public FamilyChild Child(string id) => State.children.Find(c => c.id == id);
        public bool IsBorn(FamilyChild child) => child != null && State.hours >= child.bornAt;
        public int Age(FamilyChild child) => !IsBorn(child) ? -1 : (int)Math.Min(120, (State.hours - child.bornAt) / HoursPerFamilyYear);
        public bool IsAdult(FamilyChild child) => Age(child) >= 18;

        public bool TryPlanChild(string mother, string motherName, bool meridian, int seed, out FamilyChild child, out string reason)
        {
            child = null;
            if (string.IsNullOrEmpty(mother) || mother == "player" || Child(mother) != null)
            { reason = "A child can only be planned with an eligible partner."; return false; }
            if (State.children.Count >= FamilyLimit)
            { reason = "Your family has reached 100 children."; return false; }
            if (State.children.Exists(c => c.mother == mother && !IsBorn(c)))
            { reason = "You are already expecting a child together."; return false; }
            int unit = State.children.Count + 1;
            bool girl = (seed & 1) == 0;
            var options = girl ? Girls : Boys;
            string name = options[(seed & int.MaxValue) % options.Length];
            if (State.children.Exists(c => c.name == name)) name += " " + unit;
            child = new FamilyChild
            {
                id = "family:" + Guid.NewGuid().ToString("N"), name = name, female = girl, mother = mother,
                motherName = motherName, meridian = meridian, bornAt = State.hours + BirthDelay, lastCareAt = State.hours + BirthDelay,
                unit = unit, memory = "Waiting to be born."
            };
            State.children.Add(child);
            reason = "You are expecting a child in three in-game days. Follow progress under F6 → Family.";
            return true;
        }

        public bool FamilyBlocksRomance(string first, string second)
        {
            var a = Child(first);
            var b = Child(second);
            if (a != null && (second == "player" || second == a.mother || !IsAdult(a))) return true;
            if (b != null && (first == "player" || first == b.mother || !IsAdult(b))) return true;
            return a != null && b != null; // Each child in this household has the same father.
        }

        public void GiveCare(FamilyChild child, string memory, int amount)
        {
            if (!IsBorn(child)) return;
            child.lastCareAt = State.hours;
            child.sick = false;
            AddFamilyBond(child, memory, amount);
        }

        public void AddFamilyBond(FamilyChild child, string memory, int amount)
        {
            if (!IsBorn(child)) return;
            child.bond = Math.Max(0, Math.Min(100, child.bond + amount));
            child.memory = memory;
        }

        public bool UpdateChildCare(FamilyChild child)
        {
            if (!IsBorn(child) || IsAdult(child) || child.sick || State.hours - child.lastCareAt < FreeRoamEconomy.SickAfter) return false;
            child.sick = true;
            child.missedCare++;
            AddFamilyBond(child, "I remember going without care when I needed it.", -12);
            return true;
        }

        internal bool TrySetPartner(FamilyChild child, string candidate, bool candidateFemale)
        {
            if (!IsAdult(child) || child.female == candidateFemale || FamilyBlocksRomance(child.id, candidate) ||
                string.IsNullOrEmpty(candidate) || !string.IsNullOrEmpty(child.partner) ||
                State.children.Any(x => x.partner == candidate) ||
                !CanInvite(child.id, candidate, out _, true) || !CanInvite(candidate, child.id, out _, true)) return false;
            child.partner = candidate;
            return true;
        }
    }
}
