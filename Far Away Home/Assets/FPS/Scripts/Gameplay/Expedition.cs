using System;
using System.Collections.Generic;

namespace FarAwayHome.Gameplay
{
    [Serializable]
    internal sealed class ExpeditionSnapshot
    {
        public int schema = 1, xp, colonyHundredths;
        public List<string> maximus = new(), maxime = new(), receipts = new();
    }

    // Only authored milestones mint XP. Never subscribe to generic death events.
    internal enum Milestone { Recorder, Invasion, Rescue, Prison, Landing, Evidence, Evacuation, Moon, Aurora, Redstone }

    internal sealed class Expedition
    {
        internal const int Cap = 30;
        internal static readonly string[] Ids = { "steady-grip", "trail-legs", "field-circuit", "smooth-flight", "local-knowledge", "sure-step" };
        internal static readonly string[] Names = { "Steady Grip", "Trail Legs", "Field Circuit", "Smooth Flight", "Local Knowledge", "Sure Step" };
        internal static readonly string[] Branches = { "Vanguard", "Pathfinder", "Engineer", "Ace", "Liaison", "Pathfinder II" };
        internal static readonly float[] Factors = { .92f, .92f, 1.08f, 1.05f, 1.05f, 1.10f };
        static readonly (string id, int xp, int aid)[] Rewards = {
            ("m1.recorder",150,1), ("m1.complete",500,6), ("m2.rescue",180,3), ("m2.complete",600,6),
            ("m3.landing",150,1), ("m3.evidence",180,3), ("m3.evacuation",180,3), ("m3.complete",650,6),
            ("mars.aurora",60,0), ("mars.redstone",60,0)
        };
        internal readonly ExpeditionSnapshot Data;
        readonly HashSet<string>[] owned = { new(), new() };
        internal int Rank { get; private set; }
        internal event Action<int,int> Earned;
        internal static int Threshold(int rank)
        {
            int sum = 0;
            for (int i = 0; i < Math.Min(rank, Cap) - 1; i++) sum += 250 + 75*i + 8*i*i;
            return sum;
        }

        internal Expedition(ExpeditionSnapshot saved = null)
        {
            Data = saved ?? new ExpeditionSnapshot();
            Data.schema = Math.Max(1, Data.schema);
            Data.xp = Math.Clamp(Data.xp, 0, Threshold(Cap));
            Data.colonyHundredths = Math.Clamp(Data.colonyHundredths, 0, 10000);
            Data.receipts ??= new();
            Data.maximus ??= new();
            Data.maxime ??= new();
            Rank = 1;
            UpdateRank();
            for (int hero = 0; hero < 2; hero++)
            {
                var list = ListFor(hero);
                var seen = new HashSet<string>();
                list.RemoveAll(id => string.IsNullOrWhiteSpace(id) || !seen.Add(id));
                // Restore prerequisites first regardless of the ordering in an older save.
                for (int i = 0; i < Ids.Length; i++)
                {
                    if (i == 2 || !seen.Contains(Ids[i])) continue;
                    if (CanBuy(hero,i)) owned[hero].Add(Ids[i]);
                    else if (Data.schema == 1) list.Remove(Ids[i]);
                }
            }
        }

        List<string> ListFor(int hero) => hero == 0 ? Data.maximus : Data.maxime;
        void UpdateRank()
        {
            while (Rank < Cap && Data.xp >= Threshold(Rank + 1)) Rank++;
        }

        internal static int Cost(int node) => node == 5 ? 2 : 1;
        internal int Points(int hero) => Rank - owned[hero].Count - (Has(hero,5) ? 1 : 0);
        internal bool CanBuy(int hero, int node) => (uint)hero < 2 && (uint)node < Ids.Length &&
            node != 2 && Data.schema == 1 && !Has(hero,node) && Points(hero) >= Cost(node) &&
            (node != 5 || Rank >= 5 && Has(hero,1));
        internal bool Has(int hero, int node) => owned[hero].Contains(Ids[node]);
        internal float Factor(int hero, int node) => Has(hero,node) ? Factors[node] : 1f;

        internal bool Buy(int hero, int node, Func<bool> save)
        {
            if (save == null || !CanBuy(hero,node)) return false;
            var list = ListFor(hero);
            list.Add(Ids[node]);
            bool committed = false;
            try { committed = save(); }
            finally { if (!committed) list.RemoveAt(list.Count - 1); }
            if (committed) owned[hero].Add(Ids[node]);
            return committed;
        }

        internal bool Award(Milestone milestone, int hero)
        {
            if ((uint)milestone >= Rewards.Length || (uint)hero >= 2 || Data.schema > 1) return false;
            return Grant(Rewards[(int)milestone], hero);
        }

        // Stable authored slots in the opening assault, independent of labels and instance IDs.
        internal bool AssaultDefeat(int slot)
        {
            if ((uint)slot >= 10 || Data.schema > 1) return false;
            return Grant(("m1.assault." + slot, slot == 0 ? 100 : 25, 0), 0);
        }

        bool Grant((string id, int xp, int aid) reward, int hero)
        {
            if (Data.receipts.Contains(reward.id)) return false;
            int before = Data.xp, rank = Rank;
            Data.receipts.Add(reward.id);
            Data.xp = AddXp(before, reward.xp);
            Data.colonyHundredths = Math.Min(10000, Data.colonyHundredths +
                reward.aid * (Has(hero,4) ? 105 : 100));
            UpdateRank();
            Earned?.Invoke(Data.xp - before, Rank - rank);
            return true;
        }

        internal static int AddXp(int current, int amount) =>
            (int)Math.Min(Threshold(Cap), (long)Math.Max(0,current) + Math.Max(0,amount));
    }
}
