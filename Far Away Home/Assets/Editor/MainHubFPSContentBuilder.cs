using System;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FarAwayHome.EditorTools
{
    public static class MainHubFPSContentBuilder
    {
        const string MainScenePath = "Assets/Main_Scene.unity";
        const string ProjectileSourcePath = "Assets/FPS/Prefabs/Projectiles/Projectile_Disc.prefab";
        const string LauncherSourcePath = "Assets/FPS/Prefabs/Weapons/Weapon_Launcher.prefab";
        const string BlasterSourcePath = "Assets/FPS/Prefabs/Weapons/Weapon_Blaster.prefab";
        const string LauncherPickupSourcePath = "Assets/FPS/Prefabs/Pickups/Pickup_Launcher.prefab";
        const string BlasterPickupSourcePath = "Assets/FPS/Prefabs/Pickups/Pickup_Blaster.prefab";

        const string RocketProjectilePath = "Assets/FPS/Prefabs/Projectiles/Projectile_FireworksRocket.prefab";
        const string RocketWeaponPath = "Assets/FPS/Prefabs/Weapons/Weapon_FireworksRocket.prefab";
        const string RocketPickupPath = "Assets/FPS/Prefabs/Pickups/Pickup_FireworksRocket.prefab";
        const string OverdriveWeaponPath = "Assets/FPS/Prefabs/Weapons/Weapon_OverdriveBlaster.prefab";
        const string OverdrivePickupPath = "Assets/FPS/Prefabs/Pickups/Pickup_OverdriveBlaster.prefab";

        [MenuItem("Tools/Far Away Home/Set Up Main Hub FPS Variety + New Weapons")]
        static void BuildMainHubFPSContent()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (scene.path != MainScenePath)
            {
                EditorUtility.DisplayDialog("Main Hub FPS Setup",
                    "Open Far Away Home/Assets/Main_Scene.unity first. This setup intentionally edits only Main_Scene.",
                    "OK");
                return;
            }

            try
            {
                ProjectileBase rocketProjectile = CreateRocketProjectile();
                WeaponController rocketWeapon = CreateRocketWeapon(rocketProjectile);
                WeaponPickup rocketPickup = CreateRocketPickup(rocketWeapon);

                WeaponController overdriveWeapon = CreateOverdriveWeapon();
                WeaponPickup overdrivePickup = CreateOverdrivePickup(overdriveWeapon);

                PlacePickup(scene, rocketPickup, "Pickup_Launcher", "Pickup_FireworksRocket", new Vector3(2f, 0f, 0f));
                PlacePickup(scene, overdrivePickup, "Pickup_Shotgun", "Pickup_OverdriveBlaster", new Vector3(2f, 0f, 0f));
                ApplyEnemyVariants(scene);

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                EditorUtility.DisplayDialog("Main Hub FPS Setup Complete",
                    "Added Scout, Heavy, and Veteran HoverBot variants, plus the Fireworks Rocket and Overdrive Blaster pickups. Review the scene and test in Play Mode.",
                    "OK");
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                EditorUtility.DisplayDialog("Main Hub FPS Setup Failed",
                    "The setup stopped with an error. Check the Console before continuing.\n\n" + exception.Message,
                    "OK");
            }
        }

        static ProjectileBase CreateRocketProjectile()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(ProjectileSourcePath);
            try
            {
                ProjectileStandard standard = root.GetComponent<ProjectileStandard>();
                if (standard == null)
                    throw new InvalidOperationException("The Disc projectile prefab has no ProjectileStandard component.");

                AudioClip impactSound = standard.ImpactSfxClip;
                UnityEngine.Object.DestroyImmediate(standard, true);

                FireworksRocketProjectile rocket = root.AddComponent<FireworksRocketProjectile>();
                rocket.Speed = 18f;
                rocket.Radius = 0.12f;
                rocket.MaxLifetime = 8f;
                rocket.FireworksLifetime = 2f;
                rocket.FireworksParticleCount = 90;
                rocket.ExplosionSfx = impactSound;

                PrefabUtility.SaveAsPrefabAsset(root, RocketProjectilePath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            AssetDatabase.ImportAsset(RocketProjectilePath);
            GameObject prefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(RocketProjectilePath);
            ProjectileBase result = prefabAsset != null ? prefabAsset.GetComponent<ProjectileBase>() : null;
            if (result == null)
                throw new InvalidOperationException("Could not load the generated fireworks projectile prefab.");
            return result;
        }

        static WeaponController CreateRocketWeapon(ProjectileBase projectile)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(LauncherSourcePath);
            try
            {
                WeaponController weapon = root.GetComponent<WeaponController>();
                if (weapon == null)
                    throw new InvalidOperationException("The launcher prefab has no WeaponController.");

                weapon.WeaponName = "Fireworks Rocket";
                weapon.ProjectilePrefab = projectile;
                weapon.MaxAmmo = 3;
                weapon.ClipSize = 3;
                weapon.DelayBetweenShots = 1.2f;
                weapon.AutomaticReload = true;
                PrefabUtility.SaveAsPrefabAsset(root, RocketWeaponPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            AssetDatabase.ImportAsset(RocketWeaponPath);
            GameObject prefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(RocketWeaponPath);
            WeaponController result = prefabAsset != null ? prefabAsset.GetComponent<WeaponController>() : null;
            if (result == null)
                throw new InvalidOperationException("Could not load the generated fireworks weapon prefab.");
            return result;
        }

        static WeaponPickup CreateRocketPickup(WeaponController weapon)
        {
            return CreatePickupFromSource(LauncherPickupSourcePath, RocketPickupPath, weapon,
                "The launcher pickup prefab has no WeaponPickup.");
        }

        static WeaponController CreateOverdriveWeapon()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(BlasterSourcePath);
            try
            {
                WeaponController weapon = root.GetComponent<WeaponController>();
                if (weapon == null)
                    throw new InvalidOperationException("The blaster prefab has no WeaponController.");

                weapon.WeaponName = "Overdrive Blaster";
                weapon.MaxAmmo = 24;
                weapon.ClipSize = 100;
                weapon.DelayBetweenShots = 0.12f;
                weapon.BulletSpreadAngle = 1.4f;
                weapon.RecoilForce = 0.5f;
                PrefabUtility.SaveAsPrefabAsset(root, OverdriveWeaponPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            AssetDatabase.ImportAsset(OverdriveWeaponPath);
            GameObject prefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(OverdriveWeaponPath);
            WeaponController result = prefabAsset != null ? prefabAsset.GetComponent<WeaponController>() : null;
            if (result == null)
                throw new InvalidOperationException("Could not load the generated Overdrive Blaster prefab.");
            return result;
        }

        static WeaponPickup CreateOverdrivePickup(WeaponController weapon)
        {
            return CreatePickupFromSource(BlasterPickupSourcePath, OverdrivePickupPath, weapon,
                "The blaster pickup prefab has no WeaponPickup.");
        }

        static WeaponPickup CreatePickupFromSource(string sourcePath, string outputPath, WeaponController weapon,
            string missingComponentMessage)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(sourcePath);
            try
            {
                WeaponPickup pickup = root.GetComponent<WeaponPickup>();
                if (pickup == null)
                    throw new InvalidOperationException(missingComponentMessage);

                pickup.WeaponPrefab = weapon;
                PrefabUtility.SaveAsPrefabAsset(root, outputPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            AssetDatabase.ImportAsset(outputPath);
            GameObject prefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(outputPath);
            WeaponPickup result = prefabAsset != null ? prefabAsset.GetComponent<WeaponPickup>() : null;
            if (result == null)
                throw new InvalidOperationException("Could not load generated weapon pickup: " + outputPath);
            return result;
        }

        static void PlacePickup(Scene scene, WeaponPickup pickupPrefab, string referencePickupName,
            string newPickupName, Vector3 offset)
        {
            if (GameObject.Find(newPickupName) != null)
                return;

            GameObject referencePickup = GameObject.Find(referencePickupName);
            GameObject player = GameObject.Find("Player");
            Vector3 position = referencePickup != null
                ? referencePickup.transform.position + offset
                : player != null
                    ? player.transform.position + player.transform.forward * 2f + offset
                    : Vector3.zero;

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(pickupPrefab.gameObject, scene);
            Undo.RegisterCreatedObjectUndo(instance, "Place " + newPickupName);
            instance.name = newPickupName;
            instance.transform.position = position;
            instance.transform.rotation = Quaternion.identity;
            PrefabUtility.RecordPrefabInstancePropertyModifications(instance.transform);
        }

        static void ApplyEnemyVariants(Scene scene)
        {
            GameObject[] objects = UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None);
            int hoverBotIndex = 0;
            foreach (GameObject candidate in objects)
            {
                if (candidate.scene != scene || !candidate.name.StartsWith("Enemy_HoverBot", StringComparison.Ordinal))
                    continue;

                // Leave every other HoverBot untouched, preserving the original baseline enemy population.
                if (hoverBotIndex % 2 == 0)
                {
                    MainHubEnemyVariant variant = candidate.GetComponent<MainHubEnemyVariant>();
                    if (variant == null)
                        variant = Undo.AddComponent<MainHubEnemyVariant>(candidate);

                    int archetype = (hoverBotIndex / 2) % 3;
                    variant.Variant = (MainHubEnemyVariant.VariantType)archetype;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(variant);
                    EditorUtility.SetDirty(candidate);
                }

                hoverBotIndex++;
            }
        }
    }
}
