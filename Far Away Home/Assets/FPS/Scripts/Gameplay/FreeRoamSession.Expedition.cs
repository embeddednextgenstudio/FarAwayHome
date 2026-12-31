using UnityEngine;

namespace FarAwayHome.Gameplay
{
    public sealed partial class FreeRoamSession
    {
        internal static FreeRoamSession ActiveSession { get; private set; }
        internal Expedition Build { get; private set; } = new();
        bool expeditionLoaded;
        int pendingXp, pendingRanks;

        void BuildExpedition(ExpeditionSnapshot saved)
        {
            Build = new Expedition(saved);
            expeditionLoaded = true;
            Build.Earned += (xp, ranks) => { pendingXp += xp; pendingRanks += ranks; };
        }

        internal static int Hero => InvasionTacticalCamera.PartnerDrivingPlayer ? 1 : 0;
        internal static float Modifier(int node, Component owner = null)
        {
            var session = ActiveSession;
            if (!session || !session.Player || (owner && owner.gameObject != session.Player.gameObject)) return 1f;
            return session.Build.Factor(Hero,node);
        }

        internal void RewardAssault(int slot)
        {
            if (this == ActiveSession && homecomingRun && expeditionLoaded && !resetting && !IsCarrierPreview &&
                !Application.isBatchMode && !FieldTerminal.CapturesInput && Time.timeScale > 0) Build.AssaultDefeat(slot);
        }

        internal void Reward(Milestone id)
        {
            if (this != ActiveSession || !expeditionLoaded || resetting || IsCarrierPreview || (!homecomingRun && saveReadOnly)) return;
#if UNITY_EDITOR
            if (UnityEditor.SessionState.GetBool("FAH.Mission3.QA.Running", false) ||
                UnityEditor.SessionState.GetBool("FAH.CompanionRepair.Verification", false)) return;
#endif
            Build.Award(id,Hero);
        }

        internal bool Unlock(int hero, int node) => CanManageSaves && expeditionLoaded &&
            Build.Buy(hero,node,()=>ManualSave(0) == "Game saved.");

        void PresentExpedition()
        {
            if (pendingXp == 0 || Time.unscaledTime < messageUntil || Time.timeScale <= 0 ||
                !Player || Player.IsDead || DialogueCloseUp.IsActive || FieldTerminal.CapturesInput ||
                MarsInvasion.CapturesInput || MoonMission.CapturesInput || PhotoMode.CapturesInput ||
                loadingPrison || OrbitalPrisonWalkthrough.CampaignFilmActive || MoonMission.CinematicActive || MoonMission.AtDebrief) return;
            Notify($"+{pendingXp} XP   ·   Expedition rank {Build.Rank}" +
                (pendingRanks > 0 ? $"   ·   Maximus +{pendingRanks}   ·   Maxime +{pendingRanks}" : ""));
            pendingXp = pendingRanks = 0;
        }
    }
}
