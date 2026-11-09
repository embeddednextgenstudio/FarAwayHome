using UnityEngine;

namespace FarAwayHome.Gameplay
{
    /// <summary>
    /// Safe, proximity-activated visual spaceship doors.
    /// Panels intentionally do not block movement or NavMesh agents.
    /// </summary>
    public sealed class SpaceshipSlidingDoor : MonoBehaviour
    {
        public Transform LeftPanel;
        public Transform RightPanel;
        [Min(1f)] public float ActivationRadius = 6f;
        [Min(0.1f)] public float OpenDistance = 2.8f;
        [Min(0.1f)] public float SlideSpeed = 5f;
        [Min(0f)] public float HoldOpenSeconds = 2f;
        [Tooltip("Optional MP3/WAV clips")]
        public AudioClip OpenSound;
        public AudioClip CloseSound;
        [Range(0f, 1f)] public float SoundVolume = 0.65f;

        Vector3 m_LeftClosed, m_RightClosed;
        float m_LastNearby = -1000f;
        bool m_Ready, m_WasOpen;
        Transform m_Player;
        AudioSource m_Audio;
        float m_NextSearch;
        readonly Collider[] m_Nearby = new Collider[64];

        void Awake()
        {
            if (LeftPanel == null || RightPanel == null) return;
            m_LeftClosed = LeftPanel.localPosition;
            m_RightClosed = RightPanel.localPosition;
            // Existing decorative panels should never trap the player or NPCs.
            foreach (Collider collider in LeftPanel.GetComponentsInChildren<Collider>())
                collider.enabled = false;
            foreach (Collider collider in RightPanel.GetComponentsInChildren<Collider>())
                collider.enabled = false;
            m_Audio = GetComponent<AudioSource>();
            if (m_Audio == null) m_Audio = gameObject.AddComponent<AudioSource>();
            m_Audio.playOnAwake = false;
            m_Audio.spatialBlend = 1f;
            m_Audio.minDistance = 2f;
            m_Audio.maxDistance = 16f;
            m_Ready = true;
        }

        void Update()
        {
            if (!m_Ready) return;
            if (Time.time >= m_NextSearch)
            {
                m_NextSearch = Time.time + 0.5f;
                if (m_Player == null)
                {
                    // Main camera is a useful fallback for FPS controllers without a Player tag.
                    GameObject tagged = GameObject.FindGameObjectWithTag("Player");
                    if (tagged != null) m_Player = tagged.transform;
                    else if (Camera.main != null) m_Player = Camera.main.transform;
                }
            }

            bool nearby = m_Player != null && Vector3.Distance(m_Player.position, transform.position) <= ActivationRadius;
            int count = Physics.OverlapSphereNonAlloc(transform.position, ActivationRadius,
                m_Nearby, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < count && !nearby; i++)
            {
                Collider hit = m_Nearby[i];
                if (hit != null && hit.GetComponentInParent<MainHubFemaleSoldierCompanion>() != null)
                    nearby = true;
            }
            if (nearby) m_LastNearby = Time.time;
            bool open = Time.time - m_LastNearby <= HoldOpenSeconds;
            if (open != m_WasOpen)
            {
                AudioClip clip = open ? OpenSound : CloseSound;
                if (clip != null && m_Audio != null) m_Audio.PlayOneShot(clip, SoundVolume);
                m_WasOpen = open;
            }
            float step = SlideSpeed * Time.deltaTime;
            LeftPanel.localPosition = Vector3.MoveTowards(LeftPanel.localPosition,
                m_LeftClosed + Vector3.left * (open ? OpenDistance : 0f), step);
            RightPanel.localPosition = Vector3.MoveTowards(RightPanel.localPosition,
                m_RightClosed + Vector3.right * (open ? OpenDistance : 0f), step);
        }
    }
}
