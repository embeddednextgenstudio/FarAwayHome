#if UNITY_EDITOR
using System;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Builds a working FPS weapon from the user's imported Alien Blaster model.</summary>
public sealed class FarAwayHomeAlienBlasterInstaller : EditorWindow
{
    const string MainScene = "Assets/Main_Scene.unity";
    const string BaseWeapon = "Assets/FPS/Prefabs/Weapons/Weapon_Blaster 1.prefab";
    const string BasePickup = "Assets/FPS/Prefabs/Pickups/Pickup_Blaster.prefab";
    const string OutputFolder = "Assets/FPS/Prefabs/Weapons";
    const string WeaponPath = OutputFolder + "/Weapon_AlienBlaster.prefab";
    const string PickupPath = "Assets/FPS/Prefabs/Pickups/Pickup_AlienBlaster.prefab";
    GameObject model;
    // Confirmed by manual in-game tuning; applies to held weapon visual only.
    Vector3 modelPosition = new Vector3(0f, 0.04f, -0.42f);
    Vector3 modelRotation = new Vector3(0f, 262.4f, 0f);
    float modelScale = 1f;
    bool hideBaseVisuals = true;

    [MenuItem("Tools/Far Away Home/Weapons/Install High-Detail Alien Blaster")]
    static void Open() { GetWindow<FarAwayHomeAlienBlasterInstaller>("Alien Blaster"); }


    [MenuItem("Tools/Far Away Home/Weapons/Apply Correct Alien Blaster View Transform")]
    static void ApplyCorrectViewTransform()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Alien Blaster", "Exit Play Mode before editing the weapon prefab.", "OK");
            return;
        }

        if (AssetDatabase.LoadAssetAtPath<GameObject>(WeaponPath) == null)
        {
            EditorUtility.DisplayDialog("Alien Blaster", "Generated weapon prefab not found. Install the Alien Blaster first.", "OK");
            return;
        }

        GameObject root = PrefabUtility.LoadPrefabContents(WeaponPath);
        try
        {
            Transform visual = FindVisual(root.transform);
            if (visual == null)
            {
                EditorUtility.DisplayDialog("Alien Blaster",
                    "Cannot find 'Alien Blaster - High Detail Model' inside the generated weapon prefab.", "OK");
                return;
            }

            // Absolute values: safe to apply repeatedly, unlike cumulative offsets.
            visual.localPosition = new Vector3(0f, 0.04f, -0.42f);
            visual.localRotation = Quaternion.Euler(0f, 262.4f, 0f);
            visual.localScale = Vector3.one;
            PrefabUtility.SaveAsPrefabAsset(root, WeaponPath);
            AssetDatabase.SaveAssets();
            Debug.Log("Alien Blaster held model corrected: Position (0, 0.04, -0.42), Rotation (0, 262.4, 0), Scale (1, 1, 1).");
            EditorUtility.DisplayDialog("Alien Blaster", "Correct view transform saved to Weapon_AlienBlaster.prefab. Test in Play Mode.", "OK");
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    static Transform FindVisual(Transform root)
    {
        if (root.name == "Alien Blaster - High Detail Model") return root;
        foreach (Transform child in root)
        {
            Transform found = FindVisual(child);
            if (found != null) return found;
        }
        return null;
    }

    void OnGUI()
    {
        EditorGUILayout.LabelField("High-Detail Alien Blaster", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Import the Alien Blaster 3D model into Assets first, then drag its prefab or FBX from the Project window below. " +
            "This builds a functional FPS weapon using the existing blaster projectile and firing system, plus a pickup in Main_Scene. " +
            "The model is not included in this GitHub change.", MessageType.Info);
        model = (GameObject)EditorGUILayout.ObjectField("Alien Blaster Model", model, typeof(GameObject), false);
        modelPosition = EditorGUILayout.Vector3Field("Model Local Position", modelPosition);
        modelRotation = EditorGUILayout.Vector3Field("Model Local Rotation", modelRotation);
        modelScale = EditorGUILayout.FloatField("Model Scale", modelScale);
        hideBaseVisuals = EditorGUILayout.Toggle("Hide Original Blaster Mesh", hideBaseVisuals);
        using (new EditorGUI.DisabledScope(model == null))
            if (GUILayout.Button("Create Weapon + Place Pickup", GUILayout.Height(32))) Install();
    }

    void ConfigurePickupVisual(GameObject pickupRoot)
    {
        // Hide only the old pickup mesh. Leave its rotating scripts, collider and effects intact.
        foreach (Renderer renderer in pickupRoot.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer is MeshRenderer || renderer is SkinnedMeshRenderer)
                renderer.enabled = false;
        }

        Transform previous = pickupRoot.transform.Find("Alien Blaster - Pickup Visual");
        if (previous != null) UnityEngine.Object.DestroyImmediate(previous.gameObject);

        GameObject pivot = new GameObject("Alien Blaster - Pickup Visual");
        pivot.transform.SetParent(pickupRoot.transform, false);
        GameObject visual = (GameObject)PrefabUtility.InstantiatePrefab(model);
        if (visual == null) throw new InvalidOperationException("Unable to instantiate pickup model.");
        visual.transform.SetParent(pivot.transform, false);
        visual.transform.localPosition = Vector3.zero;
        visual.transform.localRotation = Quaternion.Euler(modelRotation);
        visual.transform.localScale = Vector3.one * modelScale;
        foreach (Collider collider in visual.GetComponentsInChildren<Collider>(true))
            collider.enabled = false;
        foreach (Rigidbody rigidbody in visual.GetComponentsInChildren<Rigidbody>(true))
            UnityEngine.Object.DestroyImmediate(rigidbody, true);

        // Imported high-poly models can have enormous or tiny units and offset pivots.
        // Normalize the visible mesh to a 0.8-metre pickup without changing the source asset.
        Bounds bounds = new Bounds();
        bool found = false;
        foreach (Renderer renderer in visual.GetComponentsInChildren<Renderer>(true))
        {
            if (!renderer.enabled) continue;
            if (!found) { bounds = renderer.bounds; found = true; }
            else bounds.Encapsulate(renderer.bounds);
        }
        if (!found || bounds.size.magnitude < 0.0001f)
            throw new InvalidOperationException("The selected Alien Blaster model has no enabled renderers.");
        Vector3 center = bounds.center;
        float maxDimension = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
        float factor = 0.8f / maxDimension;
        visual.transform.localScale *= factor;
        // Recalculate bounds after scaling, then center model around the rotating pickup pivot.
        Bounds scaled = new Bounds();
        bool hasScaled = false;
        foreach (Renderer renderer in visual.GetComponentsInChildren<Renderer>(true))
        {
            if (!renderer.enabled) continue;
            if (!hasScaled) { scaled = renderer.bounds; hasScaled = true; }
            else scaled.Encapsulate(renderer.bounds);
        }
        visual.transform.position += pivot.transform.position - scaled.center;
        // Put the visual slightly above the pivot for an easy-to-see floating pickup.
        pivot.transform.localPosition = Vector3.up * 0.3f;
    }

    void Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode ||
            SceneManager.GetActiveScene().path != MainScene)
        {
            EditorUtility.DisplayDialog("Alien Blaster",
                "Exit Play Mode and open Assets/Main_Scene.unity before installing.", "OK");
            return;
        }
        if (model == null || !EditorUtility.IsPersistent(model) || modelScale <= 0f)
        {
            EditorUtility.DisplayDialog("Alien Blaster",
                "Select a prefab or FBX model asset from the Project window and use a positive scale.", "OK");
            return;
        }
        if (AssetDatabase.LoadAssetAtPath<GameObject>(BaseWeapon) == null ||
            AssetDatabase.LoadAssetAtPath<GameObject>(BasePickup) == null)
        {
            EditorUtility.DisplayDialog("Alien Blaster", "FPS blaster weapon/pickup source prefab missing.", "OK");
            return;
        }

        try
        {
            GameObject root = PrefabUtility.LoadPrefabContents(BaseWeapon);
            try
            {
                WeaponController weapon = root.GetComponent<WeaponController>();
                if (weapon == null || weapon.WeaponRoot == null || weapon.WeaponMuzzle == null)
                    throw new InvalidOperationException("Base blaster is missing WeaponController, WeaponRoot or muzzle.");

                weapon.WeaponName = "Alien Blaster";
                weapon.ShootType = WeaponShootType.Automatic;
                weapon.MaxAmmo = 36;
                weapon.ClipSize = 36;
                weapon.DelayBetweenShots = 0.18f;
                weapon.BulletSpreadAngle = 0.8f;
                weapon.RecoilForce = 0.4f;
                weapon.AutomaticReload = true;
                weapon.AmmoReloadRate = 5f;

                if (hideBaseVisuals)
                {
                    foreach (Renderer renderer in weapon.WeaponRoot.GetComponentsInChildren<Renderer>(true))
                    {
                        // Preserve muzzle and particle effects; only hide static gun geometry.
                        if (renderer is MeshRenderer || renderer is SkinnedMeshRenderer)
                            renderer.enabled = false;
                    }
                }

                GameObject visual = (GameObject)PrefabUtility.InstantiatePrefab(model);
                if (visual == null) throw new InvalidOperationException("Unable to instantiate Alien Blaster model.");
                visual.name = "Alien Blaster - High Detail Model";
                visual.transform.SetParent(weapon.WeaponRoot.transform, false);
                visual.transform.localPosition = modelPosition;
                visual.transform.localRotation = Quaternion.Euler(modelRotation);
                visual.transform.localScale = Vector3.one * modelScale;

                // A first-person weapon model should not block its own shots or use physics.
                foreach (Collider collider in visual.GetComponentsInChildren<Collider>(true))
                    collider.enabled = false;
                foreach (Rigidbody rigidbody in visual.GetComponentsInChildren<Rigidbody>(true))
                    UnityEngine.Object.DestroyImmediate(rigidbody, true);
                PrefabUtility.SaveAsPrefabAsset(root, WeaponPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }

            AssetDatabase.ImportAsset(WeaponPath);
            GameObject weaponAsset = AssetDatabase.LoadAssetAtPath<GameObject>(WeaponPath);
            WeaponController newWeapon = weaponAsset != null ? weaponAsset.GetComponent<WeaponController>() : null;
            if (newWeapon == null) throw new InvalidOperationException("Generated Alien Blaster weapon missing.");

            GameObject pickupRoot = PrefabUtility.LoadPrefabContents(BasePickup);
            try
            {
                WeaponPickup pickup = pickupRoot.GetComponent<WeaponPickup>();
                if (pickup == null) throw new InvalidOperationException("Base pickup missing WeaponPickup.");
                pickup.WeaponPrefab = newWeapon;
                ConfigurePickupVisual(pickupRoot);
                PrefabUtility.SaveAsPrefabAsset(pickupRoot, PickupPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(pickupRoot); }

            AssetDatabase.ImportAsset(PickupPath);
            GameObject pickupAsset = AssetDatabase.LoadAssetAtPath<GameObject>(PickupPath);
            if (pickupAsset == null) throw new InvalidOperationException("Generated Alien Blaster pickup missing.");

            GameObject existing = GameObject.Find("Pickup_AlienBlaster");
            if (existing == null)
            {
                GameObject reference = GameObject.Find("Pickup_Blaster");
                GameObject player = GameObject.Find("Player");
                if (reference == null && player == null)
                    throw new InvalidOperationException("Cannot place pickup: no Pickup_Blaster or Player found in Main_Scene.");

                GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(pickupAsset, SceneManager.GetActiveScene());
                Undo.RegisterCreatedObjectUndo(instance, "Place Alien Blaster pickup");
                instance.name = "Pickup_AlienBlaster";
                instance.transform.position = reference != null
                    ? reference.transform.position + new Vector3(2.5f, 0f, 0f)
                    : player.transform.position + player.transform.forward * 2.5f;
                PrefabUtility.RecordPrefabInstancePropertyModifications(instance.transform);
            }
            else
            {
                // Rebuild only the generated pickup so the newly configured prefab visuals appear.
                Vector3 position = existing.transform.position;
                Quaternion rotation = existing.transform.rotation;
                Transform parent = existing.transform.parent;
                Undo.DestroyObjectImmediate(existing);
                GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(pickupAsset, SceneManager.GetActiveScene());
                Undo.RegisterCreatedObjectUndo(instance, "Refresh Alien Blaster pickup");
                instance.name = "Pickup_AlienBlaster";
                if (parent != null) Undo.SetTransformParent(instance.transform, parent, "Restore Alien Blaster pickup parent");
                instance.transform.SetPositionAndRotation(position, rotation);
                PrefabUtility.RecordPrefabInstancePropertyModifications(instance.transform);
            }

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorUtility.DisplayDialog("Alien Blaster created",
                "Weapon and pickup generated. Save Main_Scene, then test the pickup, firing, model orientation, and performance in Play Mode. " +
                "Use the installer model position/rotation/scale controls to adjust the view model if needed.", "OK");
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            EditorUtility.DisplayDialog("Alien Blaster installation failed", ex.Message, "OK");
        }
    }
}
#endif
