using UnityEngine;

namespace FarAwayHome.Gameplay
{
    internal enum CompanionMassageArea
    {
        None, Head, Shoulders, UpperBack, LowerBack, Arms, Hands, Legs, Feet
    }

    public sealed partial class CompanionBedSleep
    {
        static readonly (string label, CompanionMassageArea area)[] MassageOptions =
        {
            ("Head and neck", CompanionMassageArea.Head),
            ("Shoulders", CompanionMassageArea.Shoulders),
            ("Upper back", CompanionMassageArea.UpperBack),
            ("Lower back", CompanionMassageArea.LowerBack),
            ("Arms", CompanionMassageArea.Arms),
            ("Hands", CompanionMassageArea.Hands),
            ("Legs", CompanionMassageArea.Legs),
            ("Feet", CompanionMassageArea.Feet)
        };

        CompanionMassageArea m_MassageArea;
        string m_AffectionSlot;
        internal string SocialPersistentId => m_AffectionSlot ?? gameObject.scene.name + "." + gameObject.name;
        string AffectionKey => "FarAwayHome.Affection." + (m_AffectionSlot ?? gameObject.scene.name + "." + gameObject.name);
        int Affection => Mathf.Clamp(PlayerPrefs.GetInt(AffectionKey), 0, 100);
        string MassageStatus => $"Ally stamina {Mathf.CeilToInt(m_Companion ? m_Companion.Stamina : 0f)}/100    ·    Affection {Affection}/100";

        internal void SetAffectionSlot(int slot) => m_AffectionSlot = "Designer." + slot;

        void OpenMassageMenu() => OpenCommandPage(HomeMenuPage.Massage);

        void StartMassage(CompanionMassageArea area)
        {
            if (!HomeCompanionComputer.DevelopmentUnlocked) return;
            if (!CanSpendTimeTogether() || !IsInsideHome(transform.position)) return;
            if ((m_PlayerInput.transform.position - transform.position).sqrMagnitude > 4f)
            {
                ShowHomeMessage("Move closer to your companion before offering a massage.");
                return;
            }

            bool fromBehind = area == CompanionMassageArea.Head || area == CompanionMassageArea.UpperBack ||
                              area == CompanionMassageArea.LowerBack || CanReachFromBehind();
            if (PlayHomeActivity("Home Standing Pose", HomeActivityAnchor, inPlace: !IsInHomeBed && !IsInSeatedPose))
                BeginGesture(4.5f, touchShoulder: false, fromBehind: fromBehind, massage: area);
        }

        void RewardMassage()
        {
            if (m_Companion) m_Companion.RestoreStamina(25f);
            PlayerPrefs.SetInt(AffectionKey, Mathf.Min(Affection + 5, 100));
            RecordPartnerAttention();
            PlayerPrefs.Save();
            ShowHomeMessage(MassageStatus);
        }
    }
}

