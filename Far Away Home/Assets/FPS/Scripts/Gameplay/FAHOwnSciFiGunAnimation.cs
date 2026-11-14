using Unity.FPS.Game;
using UnityEngine;

/// <summary>
/// Cosmetic first-person recoil, idle sway and recharge motion.
/// The existing FPS systems continue to handle inventory, weapon switching,
/// projectile spawning, ammo and player weapon bob.
/// </summary>
public sealed class FAHOwnSciFiGunAnimation : MonoBehaviour
{
    public WeaponController Weapon;
    public AudioClip RechargeSfx;
    public float KickDistance = 0.055f;
    public float KickDegrees = 6.5f;
    public float KickRecovery = 10f;
    public float IdleSwayDegrees = 0.45f;
    public float IdleSwaySpeed = 1.8f;
    public float RechargeDip = 0.013f;

    Vector3 m_BasePosition;
    Quaternion m_BaseRotation;
    float m_Kick;
    bool m_Cached;
    bool m_WasCooling;

    void Awake()
    {
        CacheRestPose();
    }

    void CacheRestPose()
    {
        m_BasePosition = transform.localPosition;
        m_BaseRotation = transform.localRotation;
        m_Cached = true;
    }

    void OnEnable()
    {
        if (!m_Cached) CacheRestPose();
        if (Weapon != null) Weapon.OnShootProcessed += HandleShot;
    }

    void OnDisable()
    {
        if (Weapon != null) Weapon.OnShootProcessed -= HandleShot;
        m_Kick = 0f;
        m_WasCooling = false;
        if (!m_Cached) return;
        transform.localPosition = m_BasePosition;
        transform.localRotation = m_BaseRotation;
    }

    void HandleShot()
    {
        m_Kick = Mathf.Min(1.5f, m_Kick + 1f);
    }

    void LateUpdate()
    {
        if (Weapon == null || !Weapon.IsWeaponActive)
        {
            m_WasCooling = false;
            return;
        }

        bool cooling = Weapon.IsCooling;
        if (cooling && !m_WasCooling && RechargeSfx != null)
        {
            AudioSource audioSource = Weapon.GetComponent<AudioSource>();
            if (audioSource != null) audioSource.PlayOneShot(RechargeSfx, .45f);
        }
        m_WasCooling = cooling;

        m_Kick = Mathf.MoveTowards(m_Kick, 0f, KickRecovery * Time.deltaTime);
        float idle = Mathf.Sin(Time.time * IdleSwaySpeed) * IdleSwayDegrees;
        float breathing = Mathf.Sin(Time.time * IdleSwaySpeed * .7f) * .003f;
        float recharge = cooling ? RechargeDip *
            (.5f + .5f * Mathf.Sin(Time.time * 13f)) : 0f;
        transform.localPosition = m_BasePosition +
                                  new Vector3(0f, breathing - recharge, -m_Kick * KickDistance);
        transform.localRotation = m_BaseRotation *
                                  Quaternion.Euler(-m_Kick * KickDegrees + idle, idle * .35f, 0f);
    }
}
