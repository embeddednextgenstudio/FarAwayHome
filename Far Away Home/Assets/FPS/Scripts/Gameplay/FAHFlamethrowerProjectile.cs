using Unity.FPS.Game;
using UnityEngine;

/// <summary>Short-range flame pulse: no physical bullet and no impact projectile.</summary>
public sealed class FAHFlamethrowerProjectile : ProjectileBase
{
    public float Range = 6.5f;
    public float Radius = .75f;
    public float DamagePerPulse = 1.5f;
    public LayerMask HitLayers = ~0;

    void Awake() { OnShoot += Burn; }
    void OnDestroy() { OnShoot -= Burn; }

    void Burn()
    {
        Vector3 direction = InitialDirection.normalized;
        RaycastHit[] hits = Physics.SphereCastAll(InitialPosition, Radius, direction, Range,
            HitLayers, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (a,b) => a.distance.CompareTo(b.distance));
        float obstruction = Range;
        foreach (var hit in hits)
        {
            if (!hit.collider || Owner != null && hit.collider.transform.IsChildOf(Owner.transform)) continue;
            var damageable = hit.collider.GetComponentInParent<Damageable>();
            if (damageable == null)
            {
                obstruction = Mathf.Min(obstruction, hit.distance);
                break;
            }
        }
        var damaged = new System.Collections.Generic.HashSet<Health>();
        foreach (var hit in hits)
        {
            if (!hit.collider || hit.distance > obstruction) continue;
            if (Owner != null && hit.collider.transform.IsChildOf(Owner.transform)) continue;
            var damageable = hit.collider.GetComponentInParent<Damageable>();
            if (damageable == null || damageable.Health == null) continue;
            if (!damaged.Add(damageable.Health)) continue;
            damageable.InflictDamage(DamagePerPulse, false, Owner);
        }
        Destroy(gameObject);
    }
}
