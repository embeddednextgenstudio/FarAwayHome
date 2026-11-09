using UnityEngine;

namespace FarAwayHome.Gameplay
{
    /// <summary>Proximity-activated decorative sliding bulkhead. Non-blocking to keep NavMesh traversal reliable.</summary>
    public sealed class SpaceshipSlidingDoor : MonoBehaviour
    {
        public Transform LeftPanel;
        public Transform RightPanel;
        [Min(1f)] public float ActivationRadius = 5f;
        [Min(0.1f)] public float OpenDistance = 2.8f;
        [Min(0.1f)] public float SlideSpeed = 5f;
        [Min(0f)] public float HoldOpenSeconds = 1.5f;

        Vector3 m_LeftClosed, m_RightClosed;
        float m_LastNearby;
        bool m_Ready;
        Transform m_Player;
        float m_NextSearch;

        void Awake()
        {
            if (LeftPanel == null || RightPanel == null) return;
            m_LeftClosed = LeftPanel.localPosition;
            m_RightClosed = RightPanel.localPosition;
            m_Ready = true;
            m_LastNearby = -100f;
        }

        void Update()
        {
            if (!m_Ready) return;
            if (Time.time >= m_NextSearch)
            {
                m_NextSearch = Time.time + 1f;
                if (m_Player == null)
                {
                    GameObject tagged = GameObject.FindGameObjectWithTag("Player");
                    if (tagged != null) m_Player = tagged.transform;
                }
            }

            bool nearby = m_Player != null && Vector3.Distance(m_Player.position, transform.position) <= ActivationRadius;
            // Include allied NPCs without hard-coding their scene instance or modifying their AI.
            Collider[] hits = Physics.OverlapSphere(transform.position, ActivationRadius, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length && !nearby; i++)
            {
                if (hits[i].GetComponentInParent<MainHubFemaleSoldierCompanion>() != null)
                    nearby = true;
            }
            if (nearby) m_LastNearby = Time.time;
            bool open = Time.time - m_LastNearby <= HoldOpenSeconds;
            float step = SlideSpeed * Time.deltaTime;
            LeftPanel.localPosition = Vector3.MoveTowards(LeftPanel.localPosition,
                m_LeftClosed + Vector3.left * (open ? OpenDistance : 0f), step);
            RightPanel.localPosition = Vector3.MoveTowards(RightPanel.localPosition,
                m_RightClosed + Vector3.right * (open ? OpenDistance : 0f), step);
        }
    }
}
