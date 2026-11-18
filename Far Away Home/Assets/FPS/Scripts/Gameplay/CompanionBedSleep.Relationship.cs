using UnityEngine;

namespace FarAwayHome.Gameplay
{
    public sealed partial class CompanionBedSleep
    {
        static readonly string[] RelationshipOptions =
        {
            "Separate", "Forgive and let the visitor leave", "Forgive and confront the visitor"
        };

        float m_LastPartnerAttention = -1f;
        float m_AwayFromHomeSince = -1f;
        bool m_AwayVisitReady;
        bool m_VisitorDiscovered;
        HomeRelationshipVisitor m_HomeVisitor;

        internal bool IsSeparated => PlayerPrefs.GetInt(AffectionKey + ".Separated") != 0;
        internal static bool IsDesignerSlotSeparated(int slot) =>
            PlayerPrefs.GetInt("FarAwayHome.Affection.Designer." + slot + ".Separated") != 0;

        void RecordPartnerAttention()
        {
            m_LastPartnerAttention = Time.time;
            m_AwayVisitReady = false;
            string key = AffectionKey + ".Established";
            if (PlayerPrefs.GetInt(key) != 0) return;
            PlayerPrefs.SetInt(key, 1);
            PlayerPrefs.Save();
        }

        void RecordFriendlyAttention()
        {
            if (PlayerPrefs.GetInt(AffectionKey + ".Established") != 0) RecordPartnerAttention();
        }

        void UpdateRelationshipVisit(bool inside)
        {
            if (!HomeCompanionComputer.DevelopmentUnlocked) return;
            if (m_HomeVisitor)
            {
                if (inside) InspectHomeVisitor();
                return;
            }
            if (!HomeVisitorPrefab || PlayerPrefs.GetInt(AffectionKey + ".Established") == 0) return;
            if (m_LastPartnerAttention < 0f) m_LastPartnerAttention = Time.time;

            if (!inside)
            {
                if (m_AwayFromHomeSince < 0f) m_AwayFromHomeSince = Time.time;
                m_AwayVisitReady = Time.time - m_AwayFromHomeSince >= 90f &&
                                  Time.time - m_LastPartnerAttention >= 240f + Affection * 1.5f;
                return;
            }
            m_AwayFromHomeSince = -1f;
            if (!m_AwayVisitReady || !CanSpendTimeTogether()) return;

            m_AwayVisitReady = false;
            InterruptHomeRoutine();
            m_VisitorDiscovered = false;
            var actor = Instantiate(HomeVisitorPrefab, HomeActivityAnchor.position + HomeActivityAnchor.right * .50f,
                HomeActivityAnchor.rotation);
            actor.name = "Home visitor";
            m_HomeVisitor = actor.AddComponent<HomeRelationshipVisitor>();
            m_HomeVisitor.Initialize(m_Animator ? m_Animator.runtimeAnimatorController : null);
        }

        void InspectHomeVisitor()
        {
            if (!m_PlayerInput.CanProcessInput()) return;
            Camera camera = Camera.main;
            if (!camera || DialogueCloseUp.IsActive || !m_HomeVisitor.IsVisibleTo(camera)) return;
            m_VisitorDiscovered = true;
            if (m_HomeVisitor.IsConfronted && m_HomeVisitor.CanStrike(m_PlayerInput.transform.position) &&
                m_Interact.WasPressedThisFrame())
                m_HomeVisitor.Strike(m_PlayerInput.gameObject);
        }

        string RelationshipPrompt()
        {
            if (!m_HomeVisitor || !m_VisitorDiscovered) return null;
            if (!m_HomeVisitor.IsConfronted) return "Visitor discovered · Q / D-pad Up to decide";
            if (!m_HomeVisitor.CanStrike(m_PlayerInput.transform.position)) return null;
            var camera = Camera.main;
            return camera && m_HomeVisitor.IsVisibleTo(camera) ? "E / X · Strike the visitor" : null;
        }

        void ResolveHomeVisitor(int choice)
        {
            if (!m_HomeVisitor || !m_VisitorDiscovered || m_HomeVisitor.IsConfronted) return;
            RecordPartnerAttention();
            switch (choice)
            {
                case 0:
                    PlayerPrefs.SetInt(AffectionKey + ".Separated", 1);
                    PlayerPrefs.Save();
                    gameObject.SetActive(false);
                    break;
                case 1:
                    RemoveHomeVisitor();
                    ShowHomeMessage("You chose to stay together. The visitor left.");
                    break;
                case 2:
                    m_HomeVisitor.BeginConfrontation();
                    ShowHomeMessage("You forgave " + CompanionName + ". The visitor can still walk away.");
                    break;
            }
        }

        void RemoveHomeVisitor()
        {
            if (m_HomeVisitor) Destroy(m_HomeVisitor.gameObject);
            m_HomeVisitor = null;
            m_VisitorDiscovered = false;
            if (m_MenuPage == HomeMenuPage.Relationship) m_MenuPage = HomeMenuPage.Commands;
        }
    }
}
