using Unity.FPS.Game;
using UnityEngine;

/// <summary>Spins the cosmetic six-barrel rotor when the FPS weapon fires.</summary>
public sealed class FAHHexaBarrelSpin : MonoBehaviour
{
    public WeaponController Weapon;
    public Transform Rotor;
    public float SpinImpulse = 560f;
    public float MaxSpinSpeed = 1650f;
    public float SpinDecay = 850f;

    float speed;

    void OnEnable()
    {
        if (Weapon) Weapon.OnShootProcessed += OnShot;
    }

    void OnDisable()
    {
        if (Weapon) Weapon.OnShootProcessed -= OnShot;
    }

    void OnShot()
    {
        speed = Mathf.Min(MaxSpinSpeed, speed + SpinImpulse);
    }

    void Update()
    {
        if (!Rotor) return;
        Rotor.Rotate(Vector3.forward, speed * Time.deltaTime, Space.Self);
        speed = Mathf.MoveTowards(speed, 0f, SpinDecay * Time.deltaTime);
    }
}
