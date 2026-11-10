using Unity.FPS.Game;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    /// <summary>Connects an existing FPS enemy's Health.OnDie to Mission 01 once per enemy.</summary>
    [DisallowMultipleComponent]
    public sealed class HomecomingHostileObjective : MonoBehaviour
    {
        public HomecomingMission Mission;
        public Health EnemyHealth;
        bool reported;

        void Awake()
        {
            if (EnemyHealth == null) EnemyHealth = GetComponent<Health>();
            if (EnemyHealth == null) EnemyHealth = GetComponentInChildren<Health>();
        }

        void OnEnable()
        {
            if (EnemyHealth != null) EnemyHealth.OnDie += HandleDeath;
        }

        void OnDisable()
        {
            if (EnemyHealth != null) EnemyHealth.OnDie -= HandleDeath;
        }

        void HandleDeath()
        {
            if (reported) return;
            reported = true;
            if (Mission != null) Mission.ReportHostileDefeated();
        }
    }
}
