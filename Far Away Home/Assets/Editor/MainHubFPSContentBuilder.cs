using System;
using Unity.FPS.AI;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.AI;
using FarAwayHome.Gameplay;

namespace FarAwayHome.EditorTools
{
    public static class MainHubFPSContentBuilder
    {
        const string MainScenePath = "Assets/Main_Scene.unity";
        const string ProjectileSourcePath = "Assets/FPS/Prefabs/Projectiles/Projectile_Disc.prefab";
        const string LauncherSourcePath = "Assets/FPS/Prefabs/Weapons/Weapon_Launcher.prefab";
        const string BlasterSourcePath = "Assets/FPS/Prefabs/Weapons/Weapon_Blaster 1.prefab";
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
                CreateHordeArena(scene);
                EnsurePlayerShield(scene);
                EnsureFemaleSoldierCompanion(scene);

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                EditorUtility.DisplayDialog("Main Hub FPS Setup Complete",
                    "Added Scout, Heavy, and Veteran HoverBot variants, Fireworks Rocket and Overdrive Blaster pickups, and an optional central horde arena, and a visible automatic energy shield (cyan energy shell and first-person screen shimmer; 5 seconds active after a hit, then 30 seconds recharge). Enter the cyan arena ring in Play Mode to start waves. Review the scene and test in Play Mode.",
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
            // The source asset in this project is named "Weapon_Blaster 1.prefab".
            // Keep this path aligned with the actual asset name in the FPS prefab folder.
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




        static void EnsureFemaleSoldierCompanion(Scene scene)
        {
            const string companionName = "MainHub_FemaleSoldier_Companion";
            const string characterPrefabPath = "Assets/civilian_girl/Prefabs/civilian_girl.prefab";
            const string characterModelPath = "Assets/civilian_girl/Models/civilian_girl.FBX";
            const string animatorControllerPath = "Assets/Survo_Assets/Unity Companion License/StarterAssets/ThirdPersonController/Character/Animations/StarterAssetsThirdPerson.controller";

            GameObject characterPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(characterPrefabPath);
            if (characterPrefab == null)
                throw new InvalidOperationException("Could not load the existing civilian_girl prefab at " + characterPrefabPath);

            GameObject existingCompanion = GameObject.Find(companionName);
            if (existingCompanion != null)
            {
                GameObject existingSource = PrefabUtility.GetCorrespondingObjectFromSource(existingCompanion);
                if (existingSource == characterPrefab)
                {
                    // Repair animation on an already-placed companion without replacing the
                    // user's scene instance or disturbing its current gameplay components.
                    EnsureCompanionAnimation(existingCompanion, characterModelPath, animatorControllerPath);
                    MainHubFemaleSoldierCompanion existingCompanionController =
                        existingCompanion.GetComponent<MainHubFemaleSoldierCompanion>();
                    WeaponController companionWeapon =
                        AssetDatabase.LoadAssetAtPath<WeaponController>(BlasterSourcePath);
                    if (existingCompanionController != null)
                    {
                        existingCompanionController.CompanionWeaponPrefab = companionWeapon;
                        EditorUtility.SetDirty(existingCompanionController);
                        PrefabUtility.RecordPrefabInstancePropertyModifications(existingCompanionController);
                    }
                    EditorUtility.SetDirty(existingCompanion);
                    EditorSceneManager.MarkSceneDirty(scene);
                    return;
                }

                // Replace the earlier placeholder / previous character while leaving the user's
                // separate civilian_girl reference instance in Main_Scene untouched.
                Undo.DestroyObjectImmediate(existingCompanion);
            }

            PlayerInputHandler playerInput = UnityEngine.Object.FindAnyObjectByType<PlayerInputHandler>();
            if (playerInput == null || playerInput.gameObject.scene != scene)
                throw new InvalidOperationException("Could not find the Main_Scene player for the squad companion.");

            GameObject root = (GameObject)PrefabUtility.InstantiatePrefab(characterPrefab, scene);
            if (root == null)
                throw new InvalidOperationException("Unity could not instantiate the Futuristic Girl character prefab.");

            Undo.RegisterCreatedObjectUndo(root, "Create Civilian Girl Squad Companion");
            root.name = companionName;

            Vector3 desiredStart = playerInput.transform.position
                + playerInput.transform.right * 2.2f
                + playerInput.transform.forward * 1.5f;
            if (NavMesh.SamplePosition(desiredStart, out NavMeshHit navHit, 6f, NavMesh.AllAreas))
                desiredStart = navHit.position;
            else
                Debug.LogWarning("No NavMesh point was found near the player. Bake the Main_Scene NavMesh before testing companion movement.", root);

            root.transform.SetPositionAndRotation(desiredStart, playerInput.transform.rotation);

            CapsuleCollider capsule = root.AddComponent<CapsuleCollider>();
            capsule.center = new Vector3(0f, 0.9f, 0f);
            capsule.height = 1.8f;
            capsule.radius = 0.30f;

            Health health = root.GetComponent<Health>();
            if (health == null)
                health = root.AddComponent<Health>();
            health.MaxHealth = 150f;

            Damageable damageable = root.GetComponent<Damageable>();
            if (damageable == null)
                damageable = root.AddComponent<Damageable>();

            Actor actor = root.AddComponent<Actor>();
            Actor playerActor = playerInput.GetComponent<Actor>();
            actor.Affiliation = playerActor != null ? playerActor.Affiliation : 1;

            NavMeshAgent agent = root.AddComponent<NavMeshAgent>();
            agent.speed = 4.2f;
            agent.angularSpeed = 540f;
            agent.acceleration = 12f;
            agent.radius = 0.30f;
            agent.height = 1.8f;
            agent.stoppingDistance = 2.5f;
            agent.autoBraking = true;

            Transform aimPoint = new GameObject("AimPoint").transform;
            aimPoint.SetParent(root.transform, false);
            aimPoint.localPosition = new Vector3(0f, 1.55f, 0f);
            actor.AimPoint = aimPoint;

            Avatar avatar = null;
            UnityEngine.Object[] modelAssets = AssetDatabase.LoadAllAssetsAtPath(characterModelPath);
            foreach (UnityEngine.Object modelAsset in modelAssets)
            {
                if (modelAsset is Avatar)
                {
                    avatar = (Avatar)modelAsset;
                    break;
                }
            }

            RuntimeAnimatorController animatorController = EnsureGunplayAnimatorController(animatorControllerPath);
            if (avatar != null && animatorController != null)
            {
                Animator animator = root.AddComponent<Animator>();
                animator.avatar = avatar;
                animator.runtimeAnimatorController = animatorController;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                root.AddComponent<MainHubCompanionAnimatorDriver>();
            }
            else
            {
                Debug.LogWarning("The civilian_girl humanoid Avatar or Starter Assets animation controller could not be loaded. The ally will still follow and fight, but will not play locomotion animations.", root);
            }

            MainHubFemaleSoldierCompanion companion = root.AddComponent<MainHubFemaleSoldierCompanion>();
            companion.FollowDistance = 3.5f;
            companion.DetectionRange = 32f;
            companion.WeaponRange = 26f;
            companion.FollowRefreshInterval = 0.2f;
            companion.CompanionWeaponPrefab =
                AssetDatabase.LoadAssetAtPath<WeaponController>(BlasterSourcePath);
            if (companion.CompanionWeaponPrefab == null)
                throw new InvalidOperationException("Could not load the companion's independent weapon prefab at " + BlasterSourcePath);

            EditorUtility.SetDirty(root);
            PrefabUtility.RecordPrefabInstancePropertyModifications(root.transform);
            PrefabUtility.RecordPrefabInstancePropertyModifications(agent);
            PrefabUtility.RecordPrefabInstancePropertyModifications(health);
            PrefabUtility.RecordPrefabInstancePropertyModifications(actor);
        }

        static RuntimeAnimatorController EnsureShootingParameter(RuntimeAnimatorController runtimeController)
        {
            AnimatorController controller = runtimeController as AnimatorController;
            if (controller == null)
                return runtimeController;

            foreach (AnimatorControllerParameter parameter in controller.parameters)
            {
                if (parameter.name == "CompanionShooting" &&
                    parameter.type == AnimatorControllerParameterType.Bool)
                    return controller;
            }

            controller.AddParameter("CompanionShooting", AnimatorControllerParameterType.Bool);
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            return controller;
        }

        static RuntimeAnimatorController EnsureGunplayAnimatorController(string baseControllerPath)
        {
            const string animationPath = "Assets/civilian_girl/Animations/Gunplay_Standing_Holding_Gun_Shooting.fbx";
            const string characterModelPath = "Assets/civilian_girl/Models/civilian_girl.FBX";
            const string generatedFolder = "Assets/FPS/MainHubFPS/Animations";
            const string generatedControllerPath = generatedFolder + "/MainHubFemaleSoldier.controller";
            const string shootingStateName = "Gunplay Standing Shoot";
            const string shootingParameter = "CompanionShooting";

            ModelImporter importer = AssetImporter.GetAtPath(animationPath) as ModelImporter;
            if (importer == null)
            {
                Debug.LogWarning("Could not find the companion Mixamo gunplay FBX at " + animationPath);
                return EnsureShootingParameter(AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(baseControllerPath));
            }

            Avatar companionAvatar = null;
            foreach (UnityEngine.Object modelAsset in AssetDatabase.LoadAllAssetsAtPath(characterModelPath))
            {
                if (modelAsset is Avatar candidateAvatar && candidateAvatar.isValid && candidateAvatar.isHuman)
                {
                    companionAvatar = candidateAvatar;
                    break;
                }
            }

            if (companionAvatar == null)
            {
                Debug.LogWarning("The civilian_girl model has no valid Humanoid Avatar. The Mixamo gunplay clip cannot be safely retargeted.", importer);
                return EnsureShootingParameter(AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(baseControllerPath));
            }

            bool importerChanged = false;
            if (importer.animationType != ModelImporterAnimationType.Human ||
                importer.avatarSetup != ModelImporterAvatarSetup.CopyFromOther ||
                importer.sourceAvatar != companionAvatar)
            {
                importer.animationType = ModelImporterAnimationType.Human;
                importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                importer.sourceAvatar = companionAvatar;
                importerChanged = true;
            }

            ModelImporterClipAnimation[] importedClips = importer.defaultClipAnimations;
            if (importedClips != null && importedClips.Length > 0)
            {
                foreach (ModelImporterClipAnimation importedClip in importedClips)
                {
                    if (!importedClip.loopTime)
                    {
                        importedClip.loopTime = true;
                        importerChanged = true;
                    }
                }
                if (importerChanged)
                    importer.clipAnimations = importedClips;
            }

            if (importerChanged)
            {
                importer.SaveAndReimport();
                importer = AssetImporter.GetAtPath(animationPath) as ModelImporter;
            }

            if (importer == null || importer.animationType != ModelImporterAnimationType.Human)
            {
                Debug.LogWarning("Unity could not import the companion gunplay FBX as a Humanoid animation. Check the FBX Rig tab and Avatar mapping.", importer);
                return EnsureShootingParameter(AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(baseControllerPath));
            }

            AnimationClip shootingClip = null;
            UnityEngine.Object[] animationAssets = AssetDatabase.LoadAllAssetsAtPath(animationPath);
            foreach (UnityEngine.Object animationAsset in animationAssets)
            {
                if (animationAsset is AnimationClip candidate &&
                    candidate.name.IndexOf("Gunplay_Standing_Holding_Gun_Shooting", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    shootingClip = candidate;
                    break;
                }
            }

            if (shootingClip == null)
            {
                Debug.LogWarning("Unity imported the Mixamo FBX but did not expose the expected Gunplay_Standing_Holding_Gun_Shooting AnimationClip.", importer);
                return EnsureShootingParameter(AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(baseControllerPath));
            }

            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(generatedControllerPath);
            if (controller == null)
            {
                AnimatorController source = AssetDatabase.LoadAssetAtPath<AnimatorController>(baseControllerPath);
                if (source == null)
                {
                    Debug.LogWarning("Could not load the companion's base Starter Assets Animator Controller.", importer);
                    return EnsureShootingParameter(AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(baseControllerPath));
                }

                System.IO.Directory.CreateDirectory(generatedFolder);
                AssetDatabase.Refresh();
                controller = UnityEngine.Object.Instantiate(source);
                controller.name = "MainHubFemaleSoldier";
                AssetDatabase.CreateAsset(controller, generatedControllerPath);
            }

            if (controller.layers == null || controller.layers.Length == 0)
            {
                Debug.LogWarning("The companion Animator Controller has no layers.", controller);
                return controller;
            }

            AnimatorStateMachine stateMachine = controller.layers[0].stateMachine;
            AnimatorState locomotionState = stateMachine.defaultState;
            if (locomotionState == null)
            {
                Debug.LogWarning("The companion's base Animator Controller has no default locomotion state.", controller);
                return controller;
            }

            AnimatorState shootingState = null;
            foreach (ChildAnimatorState child in stateMachine.states)
            {
                if (child.state != null && child.state.name == shootingStateName)
                {
                    shootingState = child.state;
                    break;
                }
            }

            if (shootingState == null)
                shootingState = stateMachine.AddState(shootingStateName);

            // Always refresh the motion reference. This also repairs controllers generated
            // by an earlier setup pass if their state exists but has no valid clip.
            shootingState.motion = shootingClip;
            shootingState.speed = 1f;

            bool hasParameter = false;
            foreach (AnimatorControllerParameter parameter in controller.parameters)
            {
                if (parameter.name == shootingParameter)
                {
                    hasParameter = true;
                    break;
                }
            }
            if (!hasParameter)
                controller.AddParameter(shootingParameter, AnimatorControllerParameterType.Bool);

            AnimatorStateTransition enterShooting = null;
            foreach (AnimatorStateTransition transition in stateMachine.anyStateTransitions)
            {
                if (transition != null && transition.destinationState == shootingState)
                {
                    enterShooting = transition;
                    break;
                }
            }

            if (enterShooting == null)
                enterShooting = stateMachine.AddAnyStateTransition(shootingState);

            enterShooting.hasExitTime = false;
            enterShooting.duration = 0.12f;
            enterShooting.canTransitionToSelf = false;
            bool hasEnterCondition = false;
            foreach (AnimatorCondition condition in enterShooting.conditions)
            {
                if (condition.parameter == shootingParameter && condition.mode == AnimatorConditionMode.If)
                    hasEnterCondition = true;
            }
            if (!hasEnterCondition)
                enterShooting.AddCondition(AnimatorConditionMode.If, 0f, shootingParameter);

            AnimatorStateTransition returnToLocomotion = null;
            foreach (AnimatorStateTransition transition in shootingState.transitions)
            {
                if (transition != null && transition.destinationState == locomotionState)
                {
                    returnToLocomotion = transition;
                    break;
                }
            }

            if (returnToLocomotion == null)
                returnToLocomotion = shootingState.AddTransition(locomotionState);

            returnToLocomotion.hasExitTime = false;
            returnToLocomotion.duration = 0.16f;
            bool hasExitCondition = false;
            foreach (AnimatorCondition condition in returnToLocomotion.conditions)
            {
                if (condition.parameter == shootingParameter && condition.mode == AnimatorConditionMode.IfNot)
                    hasExitCondition = true;
            }
            if (!hasExitCondition)
                returnToLocomotion.AddCondition(AnimatorConditionMode.IfNot, 0f, shootingParameter);

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            return controller;
        }

        static void EnsureCompanionAnimation(GameObject root, string characterModelPath,
            string animatorControllerPath)
        {
            Avatar avatar = null;
            UnityEngine.Object[] modelAssets = AssetDatabase.LoadAllAssetsAtPath(characterModelPath);
            foreach (UnityEngine.Object modelAsset in modelAssets)
            {
                if (modelAsset is Avatar candidateAvatar)
                {
                    avatar = candidateAvatar;
                    break;
                }
            }

            RuntimeAnimatorController controller = EnsureGunplayAnimatorController(animatorControllerPath);
            if (avatar == null || controller == null)
            {
                Debug.LogWarning("Could not load the civilian_girl humanoid Avatar or Starter Assets animation controller. Check the model import rig and controller asset path.", root);
                return;
            }

            Animator animator = root.GetComponent<Animator>();
            if (animator == null)
                animator = Undo.AddComponent<Animator>(root);

            animator.avatar = avatar;
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            MainHubCompanionAnimatorDriver driver = root.GetComponent<MainHubCompanionAnimatorDriver>();
            if (driver == null)
                Undo.AddComponent<MainHubCompanionAnimatorDriver>(root);

            EditorUtility.SetDirty(animator);
            EditorUtility.SetDirty(root);
            PrefabUtility.RecordPrefabInstancePropertyModifications(animator);
        }

        static void EnsurePlayerShield(Scene scene)
        {
            PlayerInputHandler[] players = UnityEngine.Object.FindObjectsByType<PlayerInputHandler>(FindObjectsSortMode.None);
            foreach (PlayerInputHandler input in players)
            {
                if (input.gameObject.scene != scene)
                    continue;

                MainHubPlayerShield shield = input.GetComponent<MainHubPlayerShield>();
                if (shield == null)
                    shield = Undo.AddComponent<MainHubPlayerShield>(input.gameObject);

                shield.ShieldDuration = 5f;
                shield.RechargeDuration = 30f;
                EditorUtility.SetDirty(shield);
                PrefabUtility.RecordPrefabInstancePropertyModifications(shield);
                return;
            }

            throw new InvalidOperationException("Could not find the Main_Scene player to add the shield ability.");
        }

        static void CreateHordeArena(Scene scene)
        {
            const string arenaName = "MainHub_HordeArena";
            const string enemyPrefabPath = "Assets/FPS/Prefabs/Enemies/Enemy_HoverBot.prefab";
            GameObject existing = GameObject.Find(arenaName);
            if (existing != null)
                return;

            GameObject enemyAsset = AssetDatabase.LoadAssetAtPath<GameObject>(enemyPrefabPath);
            EnemyController enemyPrefab = enemyAsset != null ? enemyAsset.GetComponent<EnemyController>() : null;
            if (enemyPrefab == null)
                throw new InvalidOperationException("Could not load the HoverBot enemy prefab for horde mode.");

            GameObject arena = new GameObject(arenaName);
            Undo.RegisterCreatedObjectUndo(arena, "Create Main Hub Horde Arena");
            SceneManager.MoveGameObjectToScene(arena, scene);
            arena.transform.position = Vector3.zero;

            BoxCollider trigger = arena.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.center = new Vector3(0f, 2.5f, 0f);
            trigger.size = new Vector3(22f, 5f, 22f);

            MainHubHordeArena horde = arena.AddComponent<MainHubHordeArena>();
            horde.EnemyPrefab = enemyPrefab;
            horde.FirstWaveEnemyCount = 4;
            horde.AdditionalEnemiesPerWave = 2;
            horde.MaximumEnemiesPerWave = 18;
            horde.BreakBetweenWaves = 6f;
            horde.SpawnRadius = 2f;
            horde.NavMeshSampleRadius = 6f;

            GameObject spawnRoot = new GameObject("HordeSpawnPoints");
            spawnRoot.transform.SetParent(arena.transform, false);
            horde.SpawnPointsRoot = spawnRoot.transform;
            const int spawnCount = 8;
            const float spawnRingRadius = 12f;
            for (int i = 0; i < spawnCount; i++)
            {
                float angle = i * Mathf.PI * 2f / spawnCount;
                GameObject point = new GameObject("SpawnPoint_" + (i + 1));
                point.transform.SetParent(spawnRoot.transform, false);
                point.transform.localPosition = new Vector3(Mathf.Cos(angle) * spawnRingRadius, 0f,
                    Mathf.Sin(angle) * spawnRingRadius);
                point.transform.rotation = Quaternion.LookRotation(-point.transform.localPosition);
            }

            // A lightweight visible boundary marks the optional arena in Play Mode.
            GameObject boundary = new GameObject("ArenaBoundary");
            boundary.transform.SetParent(arena.transform, false);
            LineRenderer line = boundary.AddComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.loop = true;
            line.positionCount = 48;
            line.widthMultiplier = 0.12f;
            line.material = new Material(Shader.Find("Sprites/Default"));
            line.startColor = new Color(0.1f, 0.85f, 1f, 0.9f);
            line.endColor = line.startColor;
            for (int i = 0; i < line.positionCount; i++)
            {
                float angle = i * Mathf.PI * 2f / line.positionCount;
                line.SetPosition(i, new Vector3(Mathf.Cos(angle) * 11f, 0.08f,
                    Mathf.Sin(angle) * 11f));
            }

            EditorUtility.SetDirty(horde);
            PrefabUtility.RecordPrefabInstancePropertyModifications(horde);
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
