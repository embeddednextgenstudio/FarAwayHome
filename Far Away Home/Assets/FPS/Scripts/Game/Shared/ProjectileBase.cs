using UnityEngine;
using UnityEngine.Events;

namespace Unity.FPS.Game
{
    public readonly struct ShotResult
    {
        public readonly Vector3 Origin, End, Normal;
        public readonly Collider Collider;
        public readonly float HealthDamage;

        public ShotResult(Vector3 origin, Vector3 end, Collider collider, float healthDamage, Vector3 normal = default)
        {
            Origin = origin;
            End = end;
            Normal = normal;
            Collider = collider;
            HealthDamage = Mathf.Max(0f, healthDamage);
        }
    }

    public abstract class ProjectileBase : MonoBehaviour
    {
        public GameObject Owner { get; private set; }
        public Vector3 InitialPosition { get; private set; }
        public Vector3 InitialDirection { get; private set; }
        public Vector3 InheritedMuzzleVelocity { get; private set; }
        public float InitialCharge { get; private set; }

        public UnityAction OnShoot;
        protected WeaponController SourceWeapon { get; private set; }

        public virtual bool TryResolveInstantShot(WeaponController weapon, Vector3 direction, out ShotResult result)
        {
            result = default;
            return false;
        }

        public void Shoot(WeaponController controller)
        {
            SourceWeapon = controller;
            Owner = controller.Owner;
            InitialPosition = transform.position;
            InitialDirection = transform.forward;
            InheritedMuzzleVelocity = controller.MuzzleWorldVelocity;
            InitialCharge = controller.CurrentCharge;

            OnShoot?.Invoke();
        }
    }
}