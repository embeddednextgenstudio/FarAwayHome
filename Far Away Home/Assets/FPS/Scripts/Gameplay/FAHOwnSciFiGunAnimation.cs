using Unity.FPS.Game;
using UnityEngine;

/// <summary>
/// Cosmetic first-person motion for the player's custom sci-fi gun.
/// The existing PlayerWeaponsManager still handles global weapon bob, aiming,
/// weapon switching, firing and recoil. This only animates the imported model.
/// </summary>
public sealed class FAHOwnSciFiGunAnimation : MonoBehaviour
{
    public WeaponController Weapon;
    public float KickDistance = 0.055f;
    public float KickDegrees = 6.5f;
    public float KickRecovery = 10f;
    public float IdleSwayDegrees = 0.45f;
    public float IdleSwaySpeed = 1.8f;

    Vector3 m_BasePosition;
    Quaternion m_BaseRotation;
    float m_Kick;
    bool m_Initialized;

    void Awake()
    {
        CacheRestPose();
    }

    void CacheRestPose()
    {
        m_BasePosition = transform.localPosition;
        m_BaseRotation = transform.localRotation;
        m_Initialized = true;
    }

    void OnEnable()
    {
        if (!m_Initialized) CacheRestPose();
        if (Weapon != null) Weapon.OnShootProcessed += HandleShot;
    }

    void OnDisable()
    {
        if (Weapon != null) Weapon.OnShootProcessed -= HandleShot;
        m_Kick = 0f;
        if (!m_Initialized) return;
        transform.localPosition = m_BasePosition;
        transform.localRotation = m_BaseRotation;
    }

    void HandleShot()
    {
        m_Kick = Mathf.Min(1.5f, m_Kick + 1f);
    }

    void LateUpdate()
    {
        if (Weapon == null || !Weapon.IsWeaponActive) return;

        m_Kick = Mathf.MoveTowards(m_Kick, 0f, KickRecovery * Time.deltaTime);
        float idle = Mathf.Sin(Time.time * IdleSwaySpeed) * IdleSwayDegrees;
        float breathing = Mathf.Sin(Time.time * IdleSwaySpeed * 0.7f) * 0.003f;

        transform.localPosition = m_BasePosition +
                                  new Vector3(0f, breathing, -m_Kick * KickDistance);
        transform.localRotation = m_BaseRotation *
                                  Quaternion.Euler(-m_Kick * KickDegrees + idle, idle * 0.35f, 0f);
    }
}
