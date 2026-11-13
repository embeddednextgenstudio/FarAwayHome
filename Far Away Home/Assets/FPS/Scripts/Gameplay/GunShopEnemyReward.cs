using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    /// <summary>Award credits once when this enemy dies, only for player-caused damage.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Health))]
    public sealed class GunShopEnemyReward : MonoBehaviour
    {
        [Min(0)] public int CreditsOnKill = 25;
        Health m_Health;
        bool m_KilledByPlayer;
        bool m_Rewarded;

        void Awake()
        {
            m_Health = GetComponent<Health>();
            m_Health.OnDamaged += CheckDamageSource;
            m_Health.OnDie += OnDied;
        }

        void CheckDamageSource(float amount, GameObject source)
        {
            if (amount <= 0 || source == null) return;
            // Source can be a projectile, weapon, or the player root.
            if (source.GetComponentInParent<PlayerWeaponsManager>() != null)
            {
                m_KilledByPlayer = true;
                return;
            }
            WeaponController weapon = source.GetComponentInParent<WeaponController>();
            if (weapon && weapon.Owner && weapon.Owner.GetComponent<PlayerWeaponsManager>())
                m_KilledByPlayer = true;
        }

        void OnDied()
        {
            if (m_Rewarded || !m_KilledByPlayer) return;
            m_Rewarded = true;
            PlayerWeaponsManager player = FindAnyObjectByType<PlayerWeaponsManager>();
            if (!player) return;
            GunShopWallet wallet = player.GetComponent<GunShopWallet>();
            if (wallet) wallet.Earn(CreditsOnKill);
        }

        void OnDestroy()
        {
            if (!m_Health) return;
            m_Health.OnDamaged -= CheckDamageSource;
            m_Health.OnDie -= OnDied;
        }
    }
}
