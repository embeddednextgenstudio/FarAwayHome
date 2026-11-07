using System.Collections.Generic;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.AI;

namespace FarAwayHome.Gameplay
{
    /// <summary>
    /// Controller-free Main Hub squad companion. Follows the player, selects hostile FPS actors,
    /// and uses a short hitscan burst to support the player.
    /// </summary>
    [RequireComponent(typeof(Actor), typeof(NavMeshAgent), typeof(Health))]
    public class MainHubFemaleSoldierCompanion : MonoBehaviour
    {
        [Header("Squad behavior")]
        [Min(2f)] public float FollowDistance = 4f;
        [Min(5f)] public float DetectionRange = 32f;
        [Min(5f)] public float WeaponRange = 26f;
        [Min(0.1f)] public float FireInterval = 0.42f;
        [Min(1f)] public float ShotDamage = 18f;
        [Min(0.1f)] public float FollowRefreshInterval = 0.25f;
        [Header("Voice - US English clips can be assigned here")]
        public AudioClip[] HitVoiceClips;
        public AudioClip[] CombatCallouts;
        public AudioClip[] IdleDialogue;
        [Range(0f, 1f)] public float VoiceVolume = 0.75f;
        [Min(2f)] public float MinimumDialogueInterval = 24f;
        [Min(5f)] public float MaximumDialogueInterval = 48f;

        Actor m_Actor;
        NavMeshAgent m_Agent;
        Health m_Health;
        ActorsManager m_ActorsManager;
        Transform m_Player;
        AudioSource m_Voice;
        float m_NextShotTime;
        float m_NextPathTime;
        float m_NextDialogueTime;
        float m_NextCombatCalloutTime;
        float m_LastHealth;
        Actor m_CurrentTarget;
        readonly List<Actor> m_Targets = new List<Actor>();

        void Awake()
        {
            m_Actor = GetComponent<Actor>();
            m_Agent = GetComponent<NavMeshAgent>();
            m_Health = GetComponent<Health>();
            m_Voice = GetComponent<AudioSource>();
            if (m_Voice == null) m_Voice = gameObject.AddComponent<AudioSource>();
            m_Voice.playOnAwake = false;
            m_Voice.spatialBlend = 0f;
            m_Voice.volume = VoiceVolume;
            m_LastHealth = m_Health.CurrentHealth;
            m_NextDialogueTime = Time.time + Random.Range(MinimumDialogueInterval, MaximumDialogueInterval);
        }

        void Start()
        {
            m_ActorsManager = FindAnyObjectByType<ActorsManager>();
            PlayerInputHandler[] players = FindObjectsByType<PlayerInputHandler>(FindObjectsSortMode.None);
            foreach (PlayerInputHandler player in players)
            {
                Actor playerActor = player.GetComponent<Actor>();
                if (playerActor != null)
                {
                    m_Player = player.transform;
                    // Match the player's team so enemy AI treats this soldier as a fellow hostile target.
                    m_Actor.Affiliation = playerActor.Affiliation;
                    break;
                }
            }

            if (m_Player == null)
            {
                Debug.LogWarning("Main Hub companion could not find the player Actor; it will remain idle.", this);
                enabled = false;
                return;
            }

            if (m_ActorsManager != null && !m_ActorsManager.Actors.Contains(m_Actor))
                m_ActorsManager.Actors.Add(m_Actor);
        }

        void Update()
        {
            if (m_Player == null || m_Health.CurrentHealth <= 0f) return;

            if (m_Health.CurrentHealth < m_LastHealth)
                PlayRandom(HitVoiceClips);
            m_LastHealth = m_Health.CurrentHealth;

            m_CurrentTarget = FindBestTarget();
            if (Time.time >= m_NextPathTime)
            {
                UpdateMovement();
                m_NextPathTime = Time.time + FollowRefreshInterval;
            }

            if (m_CurrentTarget != null)
            {
                AttackTarget(m_CurrentTarget);
                if (Time.time >= m_NextCombatCalloutTime)
                {
                    PlayRandom(CombatCallouts);
                    m_NextCombatCalloutTime = Time.time + Random.Range(18f, 30f);
                }
            }
            else if (Time.time >= m_NextDialogueTime)
            {
                PlayRandom(IdleDialogue);
                m_NextDialogueTime = Time.time + Random.Range(MinimumDialogueInterval, MaximumDialogueInterval);
            }
        }

        Actor FindBestTarget()
        {
            if (m_ActorsManager == null) return null;
            Actor best = null;
            float bestDistance = DetectionRange * DetectionRange;
            foreach (Actor candidate in m_ActorsManager.Actors)
            {
                if (candidate == null || candidate == m_Actor || candidate.Affiliation == m_Actor.Affiliation)
                    continue;
                Health health = candidate.GetComponent<Health>();
                if (health == null || health.CurrentHealth <= 0f) continue;
                Vector3 toTarget = candidate.transform.position - transform.position;
                float distance = toTarget.sqrMagnitude;
                if (distance >= bestDistance) continue;
                Vector3 origin = transform.position + Vector3.up * 1.35f;
                Vector3 aim = candidate.AimPoint != null ? candidate.AimPoint.position : candidate.transform.position + Vector3.up;
                if (Physics.Linecast(origin, aim, out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    Actor hitActor = hit.collider.GetComponentInParent<Actor>();
                    if (hitActor != candidate) continue;
                }
                best = candidate;
                bestDistance = distance;
            }
            return best;
        }

        void UpdateMovement()
        {
            Vector3 desired = m_Player.position - m_Player.forward * FollowDistance + m_Player.right * 1.4f;
            if (m_CurrentTarget != null && Vector3.Distance(transform.position, m_CurrentTarget.transform.position) < WeaponRange * 0.8f)
                desired = transform.position;
            if (NavMesh.SamplePosition(desired, out NavMeshHit hit, 4f, NavMesh.AllAreas))
                m_Agent.SetDestination(hit.position);
            m_Agent.isStopped = m_CurrentTarget != null &&
                Vector3.Distance(transform.position, m_CurrentTarget.transform.position) < WeaponRange * 0.7f;
        }

        void AttackTarget(Actor target)
        {
            if (target == null || Time.time < m_NextShotTime) return;
            Vector3 aim = target.AimPoint != null ? target.AimPoint.position : target.transform.position + Vector3.up;
            Vector3 origin = transform.position + Vector3.up * 1.35f;
            Vector3 direction = (aim - origin).normalized;
            transform.rotation = Quaternion.Slerp(transform.rotation,
                Quaternion.LookRotation(Vector3.ProjectOnPlane(direction, Vector3.up)), Time.deltaTime * 8f);
            if (Physics.Raycast(origin, direction, out RaycastHit hit, WeaponRange,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                Actor hitActor = hit.collider.GetComponentInParent<Actor>();
                if (hitActor == target)
                {
                    Damageable damageable = hit.collider.GetComponent<Damageable>();
                    if (damageable == null) damageable = hit.collider.GetComponentInParent<Damageable>();
                    if (damageable != null)
                        damageable.InflictDamage(ShotDamage, false, gameObject);
                }
            }
            m_NextShotTime = Time.time + FireInterval;
        }

        void PlayRandom(AudioClip[] clips)
        {
            if (clips == null || clips.Length == 0 || m_Voice == null || m_Voice.isPlaying) return;
            AudioClip clip = clips[Random.Range(0, clips.Length)];
            if (clip != null)
            {
                m_Voice.volume = VoiceVolume;
                m_Voice.PlayOneShot(clip);
            }
        }

        void OnDestroy()
        {
            if (m_ActorsManager != null && m_ActorsManager.Actors.Contains(m_Actor))
                m_ActorsManager.Actors.Remove(m_Actor);
        }
    }
}