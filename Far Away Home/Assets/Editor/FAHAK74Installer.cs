#if UNITY_EDITOR
using System;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEditor;
using UnityEngine;

// Small, opt-in AK74 installer. Does not modify existing weapon prefabs or scenes.
public sealed class FAHAK74Installer : EditorWindow
{
    const string SourceWeapon = "Assets/FPS/Prefabs/Weapons/Weapon_Blaster 1.prefab";
    const string SourcePickup = "Assets/FPS/Prefabs/Pickups/Pickup_Blaster.prefab";
    const string ModelPath = "Assets/Low Poly Weapons VOL.1/Prefabs/AK74.prefab";
    const string OutputWeapon = "Assets/FPS/Prefabs/Weapons/Weapon_AK74.prefab";
    const string OutputPickup = "Assets/FPS/Prefabs/Pickups/Pickup_AK74.prefab";

    Vector3 heldPosition = new Vector3(-0.12f, 0.06f, 0.24f);
    Vector3 heldRotation = new Vector3(0f, 180f, 0f);
    float heldScale = 1f;
    bool hideSourceWeaponMesh = true;

    [MenuItem("Tools/Far Away Home/Weapons/Install Low Poly AK74")]
    static void Open() { GetWindow<FAHAK74Installer>("AK74 Installer"); }

    void OnGUI()
    {
        EditorGUILayout.HelpBox(
            "Creates separate Weapon_AK74 and Pickup_AK74 prefabs using the imported AK74 model and existing FPS blaster systems. Does NOT alter Main_Scene or existing weapons. Review visual alignment before using in game.", MessageType.Info);
        heldPosition = EditorGUILayout.Vector3Field("Held Model Offset", heldPosition);
        heldRotation = EditorGUILayout.Vector3Field("Held Model Rotation", heldRotation);
        heldScale = EditorGUILayout.Slider("Held Model Scale", heldScale, .05f, 3f);
        hideSourceWeaponMesh = EditorGUILayout.Toggle("Hide Old Weapon Mesh", hideSourceWeaponMesh);
        if (GUILayout.Button("Generate AK74 Weapon + Pickup")) Install();
        if (GUILayout.Button("Apply Held Model Alignment to Existing AK74")) AlignExisting();
    }

    static void StripModelPhysics(GameObject model)
    {
        foreach (var collider in model.GetComponentsInChildren<Collider>(true))
            collider.enabled = false;
        foreach (var body in model.GetComponentsInChildren<Rigidbody>(true))
            DestroyImmediate(body);
        // Model assets should provide geometry only. Prevent imported scripts from affecting FPS gameplay.
        foreach (var script in model.GetComponentsInChildren<MonoBehaviour>(true))
            if (script) script.enabled = false;
        foreach (var animator in model.GetComponentsInChildren<Animator>(true))
            animator.enabled = false;
    }

    static GameObject AddModel(Transform parent, GameObject modelAsset, string name,
        Vector3 position, Vector3 rotation, float scale)
    {
        var model = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset);
        if (!model) throw new InvalidOperationException("Unable to instantiate AK74 model.");
        model.name = name;
        model.transform.SetParent(parent, false);
        model.transform.localPosition = position;
        model.transform.localRotation = Quaternion.Euler(rotation);
        model.transform.localScale = Vector3.one * scale;
        StripModelPhysics(model);
        return model;
    }


    void AlignExisting()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("AK74", "Exit Play Mode before editing the prefab.", "OK");
            return;
        }
        if (!AssetDatabase.LoadAssetAtPath<GameObject>(OutputWeapon))
        {
            EditorUtility.DisplayDialog("AK74", "Generate the AK74 weapon first.", "OK");
            return;
        }
        var root = PrefabUtility.LoadPrefabContents(OutputWeapon);
        try
        {
            var visual = FindChild(root.transform, "AK74 Imported Visual");
            if (!visual)
            {
                EditorUtility.DisplayDialog("AK74", "AK74 Imported Visual not found in weapon prefab.", "OK");
                return;
            }
            visual.localPosition = heldPosition;
            visual.localRotation = Quaternion.Euler(heldRotation);
            visual.localScale = Vector3.one * heldScale;
            PrefabUtility.SaveAsPrefabAsset(root, OutputWeapon);
            AssetDatabase.SaveAssets();
            EditorUtility.DisplayDialog("AK74", "Updated held AK74 model alignment. Test in Play Mode and fine-tune the offsets if needed.", "OK");
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    static Transform FindChild(Transform root, string childName)
    {
        if (root.name == childName) return root;
        foreach (Transform child in root)
        {
            var found = FindChild(child, childName);
            if (found) return found;
        }
        return null;
    }

    void Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("AK74", "Exit Play Mode first.", "OK");
            return;
        }
        var baseWeapon = AssetDatabase.LoadAssetAtPath<GameObject>(SourceWeapon);
        var basePickup = AssetDatabase.LoadAssetAtPath<GameObject>(SourcePickup);
        var modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        if (!baseWeapon || !basePickup || !modelAsset)
        {
            EditorUtility.DisplayDialog("AK74", "Required existing FPS prefabs or imported AK74 model not found.", "OK");
            return;
        }
        if (AssetDatabase.LoadAssetAtPath<GameObject>(OutputWeapon) ||
            AssetDatabase.LoadAssetAtPath<GameObject>(OutputPickup))
        {
            EditorUtility.DisplayDialog("AK74 already exists",
                "Generated AK74 prefabs already exist. Nothing overwritten. Delete them manually only if you intend to regenerate.", "OK");
            return;
        }
        if (!EditorUtility.DisplayDialog("Generate AK74 prefabs?",
            "Creates two NEW prefabs. Existing prefabs and scenes remain unchanged. Firing uses the existing blaster projectile until separately tuned.", "Generate", "Cancel"))
            return;

        try
        {
            var root = PrefabUtility.LoadPrefabContents(SourceWeapon);
            try
            {
                var gun = root.GetComponent<WeaponController>();
                if (!gun || !gun.WeaponRoot || !gun.WeaponMuzzle || !gun.ProjectilePrefab)
                    throw new InvalidOperationException("Base FPS weapon is missing WeaponController, WeaponRoot, muzzle or projectile.");
                gun.WeaponName = "AK74";
                gun.ShootType = WeaponShootType.Automatic;
                gun.DelayBetweenShots = .105f;
                gun.BulletSpreadAngle = 1.8f;
                gun.BulletsPerShot = 1;
                gun.MaxAmmo = 30;
                gun.ClipSize = 30;
                gun.AutomaticReload = true;
                gun.AmmoReloadRate = 8f;
                gun.RecoilForce = .7f;
                if (hideSourceWeaponMesh)
                    foreach (var renderer in gun.WeaponRoot.GetComponentsInChildren<Renderer>(true))
                        if (renderer is MeshRenderer || renderer is SkinnedMeshRenderer)
                            renderer.enabled = false;
                AddModel(gun.WeaponRoot.transform, modelAsset, "AK74 Imported Visual",
                    heldPosition, heldRotation, heldScale);
                PrefabUtility.SaveAsPrefabAsset(root, OutputWeapon);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }

            var newWeapon = AssetDatabase.LoadAssetAtPath<GameObject>(OutputWeapon);
            var controller = newWeapon ? newWeapon.GetComponent<WeaponController>() : null;
            if (!controller) throw new InvalidOperationException("Generated AK74 weapon is invalid.");
            var pickupRoot = PrefabUtility.LoadPrefabContents(SourcePickup);
            try
            {
                var pickup = pickupRoot.GetComponent<WeaponPickup>();
                if (!pickup) throw new InvalidOperationException("Base pickup has no WeaponPickup component.");
                pickup.WeaponPrefab = controller;
                foreach (var renderer in pickupRoot.GetComponentsInChildren<Renderer>(true))
                    if (renderer is MeshRenderer || renderer is SkinnedMeshRenderer)
                        renderer.enabled = false;
                AddModel(pickupRoot.transform, modelAsset, "AK74 Pickup Visual",
                    new Vector3(0, .35f, 0), new Vector3(0, 90, 0), .7f);
                PrefabUtility.SaveAsPrefabAsset(pickupRoot, OutputPickup);
            }
            finally { PrefabUtility.UnloadPrefabContents(pickupRoot); }
            AssetDatabase.SaveAssets();
            EditorUtility.DisplayDialog("AK74 generated",
                "Created Weapon_AK74 and Pickup_AK74. Drag Pickup_AK74 into a test scene, check model orientation, pickup, firing, ammo and switching. No scene was modified automatically.", "OK");
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            EditorUtility.DisplayDialog("AK74 generation failed", ex.Message, "OK");
        }
    }
}
#endif
