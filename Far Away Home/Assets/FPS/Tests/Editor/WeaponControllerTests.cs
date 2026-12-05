using System.Collections;
using System.Reflection;
using FarAwayHome.Gameplay;
using NUnit.Framework;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

public sealed class WeaponControllerTests
{
    GameObject owner;
    WeaponController weapon;

    [SetUp]
    public void SetUp()
    {
        owner = new GameObject("Test weapon");
        weapon = owner.AddComponent<WeaponController>();
        weapon.AutomaticReload = false;
        weapon.MaxAmmo = 8;
    }

    [TearDown]
    public void TearDown() { if (owner) Object.DestroyImmediate(owner); }

    [Test]
    public void PartialReloadTransfersOnlyMissingRounds()
    {
        weapon.RestoreAmmo(6f, 5);
        weapon.StartReloadAnimation();
        Assert.That(weapon.IsReloading, Is.True);
        Assert.That(weapon.HandleShootInputs(true, true, false), Is.False);
        CompleteReload();
        Assert.That(weapon.SavedAmmo, Is.EqualTo(8f));
        Assert.That(weapon.SavedReserve, Is.EqualTo(3));
        Assert.That(weapon.CurrentAmmoRatio, Is.EqualTo(1f));
    }

    [Test]
    public void ManualEnergyReloadRefillsWithoutUsingReserve()
    {
        weapon.AutomaticReload = true;
        weapon.EnergyReloadDuration = 1.1f;
        weapon.RestoreAmmo(2f, 4);
        weapon.StartReloadAnimation();
        Assert.That(weapon.IsReloading, Is.True);
        Assert.That(weapon.SavedAmmo, Is.EqualTo(2f));
        CompleteReload();
        Assert.That(weapon.GetCurrentAmmo(), Is.EqualTo(8));
        Assert.That(weapon.SavedReserve, Is.EqualTo(4));
    }

    [Test]
    public void SingleRoundLauncherKeepsItsAutomaticCycle()
    {
        var launcher = AssetDatabase.LoadAssetAtPath<WeaponController>("Assets/FPS/Prefabs/Weapons/Weapon_Skybreaker.prefab");
        Assert.That(launcher, Is.Not.Null);
        Assert.That(launcher.SupportsReload, Is.False);
        Assert.That(launcher.MaxAmmo, Is.EqualTo(1));
        Assert.That(launcher.ShootType, Is.EqualTo(WeaponShootType.Manual));
        Assert.That(launcher.BulletsPerShot, Is.EqualTo(1));
        Assert.That(launcher.DelayBetweenShots, Is.GreaterThan(((ProjectileStandard)launcher.ProjectilePrefab).MaxLifeTime));
    }

    [Test]
    public void InterruptedReloadDoesNotMoveAmmunition()
    {
        weapon.RestoreAmmo(0f, 2);
        weapon.StartReloadAnimation();
        weapon.InterruptUse();
        CompleteReload();
        Assert.That(weapon.IsReloading, Is.False);
        Assert.That(weapon.SavedAmmo, Is.Zero);
        Assert.That(weapon.SavedReserve, Is.EqualTo(2));
    }

    [Test]
    public void AmmoPickupAddsExactlyItsPayload()
    {
        weapon.RestoreAmmo(3f, 0);
        weapon.AddCarriablePhysicalBullets(2);
        Assert.That(weapon.SavedReserve, Is.EqualTo(2));
    }

    [Test]
    public void ArcSidearmIsInResourcesWithAChargedProjectileConfiguration()
    {
        var arc = Resources.Load<WeaponController>("Weapon_ArcSidearm");
        Assert.That(arc, Is.Not.Null);
        Assert.That(arc.ShootType, Is.EqualTo(WeaponShootType.Charge));
        Assert.That(arc.BulletsPerShot, Is.EqualTo(4));
        Assert.That(arc.ProjectilePrefab, Is.TypeOf<ProjectileStandard>());
    }

    [Test]
    public void PulseRifleAndRailstormUseDistinctFireModesAndDamage()
    {
        const string folder = "Assets/FPS/Prefabs/Weapons/";
        var pulse = AssetDatabase.LoadAssetAtPath<WeaponController>(folder + "Weapon_PulseRifle.prefab");
        var rail = AssetDatabase.LoadAssetAtPath<WeaponController>(folder + "Weapon_Railstorm.prefab");
        Assert.That(pulse.ShootType, Is.EqualTo(WeaponShootType.Burst));
        Assert.That(pulse.BurstSize, Is.EqualTo(3));
        Assert.That(rail.ShootType, Is.EqualTo(WeaponShootType.Manual));
        Assert.That(((ProjectileStandard)rail.ProjectilePrefab).Damage,
            Is.GreaterThan(((ProjectileStandard)pulse.ProjectilePrefab).Damage));
    }

    [Test]
    public void WeaponShopContainsFourCompleteInstantHitWeapons()
    {
        var catalog = Resources.Load<CityWeaponCatalog>("CityWeaponCatalog");
        Assert.That(catalog, Is.Not.Null);
        Assert.That(catalog.Weapons.Count, Is.EqualTo(5));
        int instantHitWeapons = 0;
        foreach (var entry in catalog.Weapons)
        {
            if (entry.Prefab && entry.Prefab.MaxAmmo == 1) continue;
            instantHitWeapons++;
            Assert.That(entry.Prefab, Is.Not.Null, entry.Id);
            Assert.That(entry.Prefab.UsesCleanPresentation, Is.True, entry.Id);
            Assert.That(entry.Prefab.ShootType, Is.EqualTo(WeaponShootType.Automatic), entry.Id);
            Assert.That(entry.Prefab.DelayBetweenShots, Is.InRange(.105f, .30f), entry.Id);
            Assert.That(entry.Prefab.AutomaticReload, Is.True, entry.Id);
            Assert.That(entry.Prefab.AmmoReloadDelay, Is.EqualTo(.8f), entry.Id);
            Assert.That(entry.Prefab.AmmoReloadRate, Is.EqualTo(15f), entry.Id);
            Assert.That(entry.Prefab.RecoilForce, Is.LessThanOrEqualTo(.65f), entry.Id);
            Assert.That(entry.Prefab.WeaponRoot, Is.Not.Null, entry.Id);
            Assert.That(entry.Prefab.WeaponMuzzle.IsChildOf(entry.Prefab.WeaponRoot.transform), Is.True, entry.Id);
            Assert.That(((ProjectileStandard)entry.Prefab.ProjectilePrefab).InstantHitRange, Is.Positive, entry.Id);
            Assert.That(entry.Prefab.ShotVariations.Length, Is.GreaterThanOrEqualTo(2), entry.Id);
            Assert.That(entry.Prefab.SupportsReload, Is.True, entry.Id);
        }
        Assert.That(instantHitWeapons, Is.EqualTo(4));
    }

    [Test]
    public void DirectHitscanIgnoresOwnerAndChoosesNearestObstruction()
    {
        owner.transform.position = new Vector3(7000f, 9000f, 11000f);
        var ownCollider = new GameObject("Owner collider");
        ownCollider.transform.SetParent(owner.transform, false);
        ownCollider.transform.localPosition = Vector3.forward;
        ownCollider.AddComponent<BoxCollider>();
        weapon.Owner = owner;
        weapon.WeaponMuzzle = owner.transform;
        var projectile = owner.AddComponent<ProjectileStandard>();
        projectile.InstantHitRange = 20f;
        var first = GameObject.CreatePrimitive(PrimitiveType.Cube);
        var second = GameObject.CreatePrimitive(PrimitiveType.Cube);
        try
        {
            first.transform.position = owner.transform.position + Vector3.forward * 3f;
            second.transform.position = owner.transform.position + Vector3.forward * 8f;
            Physics.SyncTransforms();
            Assert.That(projectile.TryResolveInstantShot(weapon, Vector3.forward, out var result), Is.True);
            Assert.That(result.Collider.gameObject, Is.SameAs(first));
            Assert.That(result.HealthDamage, Is.Zero);
            Assert.That(Vector3.Dot(result.Normal, Vector3.back), Is.GreaterThan(.99f));
            Assert.That(Vector3.Distance(result.End, result.Origin), Is.EqualTo(2.5f).Within(.02f));
        }
        finally
        {
            Object.DestroyImmediate(first);
            Object.DestroyImmediate(second);
        }
    }

    [Test]
    public void DirectHitscanAppliesFalloffAndReportsHealthDamage()
    {
        owner.transform.position = new Vector3(7000f, 9000f, 11000f);
        weapon.Owner = owner;
        weapon.WeaponMuzzle = owner.transform;
        var projectile = owner.AddComponent<ProjectileStandard>();
        projectile.InstantHitRange = 20f;
        projectile.Damage = 20f;
        projectile.FalloffStartRatio = .5f;
        projectile.DamageAtMaxRange = .5f;
        var target = GameObject.CreatePrimitive(PrimitiveType.Cube);
        try
        {
            target.transform.position = owner.transform.position + Vector3.forward * 15.5f;
            var health = target.AddComponent<Health>();
            health.MaxHealth = 100f;
            health.Restore(100f);
            var damageable = target.AddComponent<Damageable>();
            typeof(Damageable).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(damageable, null);
            Physics.SyncTransforms();
            int damageEvents = 0;
            health.OnDamaged += (_, __) => damageEvents++;
            Assert.That(projectile.TryResolveInstantShot(weapon, Vector3.forward, out var result), Is.True);
            Assert.That(damageEvents, Is.EqualTo(1));
            Assert.That(result.HealthDamage, Is.EqualTo(15f).Within(.02f));
            Assert.That(health.CurrentHealth, Is.EqualTo(85f).Within(.02f));
        }
        finally { Object.DestroyImmediate(target); }
    }

    [Test]
    public void DirectRaycastTimingSample()
    {
        owner.transform.position = new Vector3(7000f, 9000f, 11000f);
        weapon.Owner = owner;
        weapon.WeaponMuzzle = owner.transform;
        var projectile = owner.AddComponent<ProjectileStandard>();
        projectile.InstantHitRange = 40f;
        var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        try
        {
            wall.transform.position = owner.transform.position + Vector3.forward * 10f;
            Physics.SyncTransforms();
            const int sampleCount = 2000;
            projectile.TryResolveInstantShot(weapon, Vector3.forward, out _);
            var timer = System.Diagnostics.Stopwatch.StartNew();
            int impacts = 0;
            for (int i = 0; i < sampleCount; i++)
            {
                if (projectile.TryResolveInstantShot(weapon, Vector3.forward, out var hit) && hit.Collider)
                    impacts++;
            }
            timer.Stop();
            Debug.Log($"[Weapon timing] {sampleCount} direct rays against one wall in {timer.Elapsed.TotalMilliseconds:F3} ms (Edit Mode).");
            Assert.That(impacts, Is.EqualTo(sampleCount));
        }
        finally { Object.DestroyImmediate(wall); }
    }

    [UnityTest]
    public IEnumerator ShotgunTriggerResolvesSixHitsWithoutSpawningProjectiles()
    {
        Object.DestroyImmediate(owner);
        owner = null;
        yield return new EnterPlayMode();
        var shooter = new GameObject("Shotgun smoke test");
        var source = new GameObject("Hitscan profile");
        var target = GameObject.CreatePrimitive(PrimitiveType.Cube);
        try
        {
            shooter.SetActive(false);
            source.SetActive(false);
            shooter.transform.position = new Vector3(7000f, 9000f, 11000f);
            target.transform.position = shooter.transform.position + Vector3.forward * 10f;
            var projectile = source.AddComponent<ProjectileStandard>();
            projectile.InstantHitRange = 20f;
            projectile.Damage = 4f;
            var gun = shooter.AddComponent<WeaponController>();
            gun.Owner = shooter;
            gun.WeaponRoot = shooter;
            gun.WeaponMuzzle = shooter.transform;
            gun.ProjectilePrefab = projectile;
            gun.BulletsPerShot = 6;
            var health = target.AddComponent<Health>();
            health.MaxHealth = 100f;
            target.AddComponent<Damageable>();
            shooter.SetActive(true);
            yield return null;
            Physics.SyncTransforms();

            int initialProfiles = Object.FindObjectsByType<ProjectileStandard>(FindObjectsInactive.Include).Length;
            int rays = 0, shots = 0;
            gun.OnInstantShotResolved += _ => rays++;
            gun.OnShootProcessed += () => shots++;
            Assert.That(gun.HandleShootInputs(true, true, false), Is.True);
            Assert.That(rays, Is.EqualTo(6));
            Assert.That(shots, Is.EqualTo(1));
            Assert.That(health.CurrentHealth, Is.EqualTo(76f));
            Assert.That(gun.SavedAmmo, Is.EqualTo(7f));
            Assert.That(Object.FindObjectsByType<ProjectileStandard>(FindObjectsInactive.Include).Length, Is.EqualTo(initialProfiles));
        }
        finally
        {
            Object.Destroy(shooter);
            Object.Destroy(source);
            Object.Destroy(target);
        }
        yield return new ExitPlayMode();
    }

    void CompleteReload() => typeof(WeaponController)
        .GetMethod("Reload", BindingFlags.Instance | BindingFlags.NonPublic)
        .Invoke(weapon, null);
}

