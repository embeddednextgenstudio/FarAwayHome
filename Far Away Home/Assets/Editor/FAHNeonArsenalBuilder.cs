#if UNITY_EDITOR
using System;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEditor;
using UnityEngine;

/// <summary>Opt-in neon arsenal: generates independent FPS weapon/pickup prefabs, never edits a scene.</summary>
public sealed class FAHNeonArsenalBuilder : EditorWindow
{
    const string WeaponTemplate = "Assets/FPS/Prefabs/Weapons/Weapon_AK74.prefab";
    const string PickupTemplate = "Assets/FPS/Prefabs/Pickups/Pickup_AK74.prefab";
    const string Models = "Assets/Low Poly Weapons VOL.1/Prefabs/";
    const string Weapons = "Assets/FPS/Prefabs/Weapons/";
    const string Pickups = "Assets/FPS/Prefabs/Pickups/";
    static readonly string[] Names = { "PulseRifle", "ViperSMG", "Thunderforge", "Railstorm", "OverdriveLMG", "NovaSidearm" };
    static readonly string[] ModelsByName = { "M4_8", "Uzi", "Bennelli_M4", "M107", "M249", "M1911" };
    static readonly string[] Titles = { "Neon Pulse Rifle", "Viper SMG", "Thunderforge Shotgun", "Railstorm Sniper", "Overdrive LMG", "Nova Sidearm" };
    static readonly float[] FireDelay = { .12f, .065f, .8f, 1.25f, .085f, .28f };
    static readonly int[] Ammo = { 42, 64, 12, 8, 120, 18 };
    static readonly int[] Pellets = { 1, 1, 7, 1, 1, 1 };
    static readonly float[] Spread = { 1.1f, 3f, 9f, .12f, 2.5f, 1.2f };
    bool[] selected = { true, true, true, true, true, true };
    bool hideOldVisual = true;
    int alignmentIndex;
    Vector3 viewOffset = Vector3.zero;
    Vector3 viewRotation = Vector3.zero;
    float viewScale = 1f;

    [MenuItem("Tools/Far Away Home/Weapons/Create Neon Arsenal")]
    static void Open() => GetWindow<FAHNeonArsenalBuilder>("Neon Arsenal");

    void OnGUI()
    {
        EditorGUILayout.HelpBox("Generates separate futuristic weapons using imported Low Poly Weapons VOL.1 models, existing FPS firing and pickup components. Nothing in Main_Scene or existing prefabs is changed. Visual transforms may need tuning in Play Mode.", MessageType.Info);
        for (int i = 0; i < Names.Length; i++)
            selected[i] = EditorGUILayout.ToggleLeft(Titles[i] + " (" + ModelsByName[i] + ")", selected[i]);
        hideOldVisual = EditorGUILayout.Toggle("Hide Template Gun Mesh", hideOldVisual);
        viewOffset = EditorGUILayout.Vector3Field("Model Position Offset", viewOffset);
        viewRotation = EditorGUILayout.Vector3Field("Model Rotation Offset", viewRotation);
        viewScale = EditorGUILayout.Slider("Model Scale", viewScale, .1f, 2f);
        if (GUILayout.Button("Generate Selected Weapons + Pickups", GUILayout.Height(34))) Generate();
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Fix Existing Weapon Alignment", EditorStyles.boldLabel);
        alignmentIndex = EditorGUILayout.Popup("Weapon", alignmentIndex, Titles);
        EditorGUILayout.HelpBox("Load the current transform first, then adjust it. Rotate Y by 180 degrees if the model points backward. Only the imported model visual is changed.", MessageType.Info);
        if (GUILayout.Button("Load Current Model Transform")) LoadAlignment();
        if (GUILayout.Button("Rotate Model 180 Degrees")) viewRotation.y = Mathf.Repeat(viewRotation.y + 180f, 360f);
        if (alignmentIndex == 5 && GUILayout.Button("Nova Sidearm: Bring Forward + Enlarge"))
        {
            // Relative adjustment keeps any user-tuned rotation and lateral alignment.
            viewOffset += new Vector3(0f, .035f, .22f);
            viewScale *= 1.3f;
        }
        if (GUILayout.Button("Apply Alignment to Existing Weapon")) ApplyAlignment();
        if (alignmentIndex == 5 && GUILayout.Button("Repair Nova Sidearm Complete Assembly")) RepairNova();
    }

    static void Visual(Transform parent, GameObject asset, Vector3 offset, Vector3 rotation, float scale)
    {
        var visual = (GameObject)PrefabUtility.InstantiatePrefab(asset);
        if (!visual) throw new InvalidOperationException("Could not instantiate " + asset.name);
        visual.name = asset.name + " Neon Visual";
        visual.transform.SetParent(parent, false);
        visual.transform.localPosition = offset;
        visual.transform.localRotation = Quaternion.Euler(rotation);
        visual.transform.localScale = Vector3.one * scale;
        foreach (var c in visual.GetComponentsInChildren<Collider>(true)) c.enabled = false;
        foreach (var rb in visual.GetComponentsInChildren<Rigidbody>(true)) DestroyImmediate(rb);
        foreach (var behaviour in visual.GetComponentsInChildren<MonoBehaviour>(true)) if (behaviour) behaviour.enabled = false;
    }

    static Transform FindVisual(Transform root, string name)
    {
        if (root.name == name) return root;
        foreach (Transform child in root)
        {
            var found = FindVisual(child, name);
            if (found) return found;
        }
        return null;
    }

    void LoadAlignment()
    {
        string path = Weapons + "Weapon_" + Names[alignmentIndex] + ".prefab";
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (!prefab)
        {
            EditorUtility.DisplayDialog("Neon Arsenal", "Generate this weapon first.", "OK");
            return;
        }
        var visual = FindVisual(prefab.transform, ModelsByName[alignmentIndex] + " Neon Visual");
        if (!visual)
        {
            EditorUtility.DisplayDialog("Neon Arsenal", "Imported model visual was not found.", "OK");
            return;
        }
        viewOffset = visual.localPosition;
        viewRotation = visual.localEulerAngles;
        viewScale = visual.localScale.x;
    }

    void ApplyAlignment()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Neon Arsenal", "Exit Play Mode first.", "OK");
            return;
        }
        string path = Weapons + "Weapon_" + Names[alignmentIndex] + ".prefab";
        if (!AssetDatabase.LoadAssetAtPath<GameObject>(path))
        {
            EditorUtility.DisplayDialog("Neon Arsenal", "Generate this weapon first.", "OK");
            return;
        }
        var root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            var visual = FindVisual(root.transform, ModelsByName[alignmentIndex] + " Neon Visual");
            if (!visual)
            {
                EditorUtility.DisplayDialog("Neon Arsenal", "Imported model visual was not found.", "OK");
                return;
            }
            visual.localPosition = viewOffset;
            visual.localRotation = Quaternion.Euler(viewRotation);
            visual.localScale = Vector3.one * viewScale;
            PrefabUtility.SaveAsPrefabAsset(root, path);
            AssetDatabase.SaveAssets();
            EditorUtility.DisplayDialog("Neon Arsenal", Titles[alignmentIndex] + " visual alignment saved. Test in Play Mode.", "OK");
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }


    void RepairNova()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Nova Sidearm", "Exit Play Mode first.", "OK");
            return;
        }
        const string path = Weapons + "Weapon_NovaSidearm.prefab";
        if (!AssetDatabase.LoadAssetAtPath<GameObject>(path))
        {
            EditorUtility.DisplayDialog("Nova Sidearm", "Generate the Nova Sidearm first.", "OK");
            return;
        }
        var root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            var weapon = root.GetComponent<WeaponController>();
            if (!weapon || !weapon.WeaponRoot || !weapon.WeaponMuzzle)
                throw new InvalidOperationException("Nova Sidearm is missing FPS weapon references.");
            var visual = FindVisual(root.transform, "M1911 Neon Visual");
            if (!visual) throw new InvalidOperationException("M1911 Neon Visual not found.");

            // Reset the previous cumulative scale/position tweaks to a stable baseline.
            visual.localPosition = new Vector3(-.12f, .04f, .26f);
            visual.localRotation = Quaternion.Euler(0f, 180f, 0f);
            visual.localScale = Vector3.one * 1.15f;

            // Hide inherited gun visuals, but leave particle effects and muzzle intact.
            foreach (var renderer in weapon.WeaponRoot.GetComponentsInChildren<Renderer>(true))
                if (renderer && renderer.transform != visual && !renderer.transform.IsChildOf(visual) &&
                    (renderer is MeshRenderer || renderer is SkinnedMeshRenderer))
                    renderer.enabled = false;
            foreach (var renderer in visual.GetComponentsInChildren<Renderer>(true))
                renderer.enabled = true;

            PrefabUtility.SaveAsPrefabAsset(root, path);
            AssetDatabase.SaveAssets();
            EditorUtility.DisplayDialog("Nova Sidearm",
                "Reset pistol view alignment and disabled oversized floating neon cylinders. Test the weapon in Play Mode. Projectile and muzzle systems were not modified.", "OK");
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            EditorUtility.DisplayDialog("Nova Sidearm repair failed", ex.Message, "OK");
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    void Generate()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Neon Arsenal", "Exit Play Mode first.", "OK");
            return;
        }
        if (!AssetDatabase.LoadAssetAtPath<GameObject>(WeaponTemplate) ||
            !AssetDatabase.LoadAssetAtPath<GameObject>(PickupTemplate))
        {
            EditorUtility.DisplayDialog("Neon Arsenal", "Generate AK74 weapon and pickup first.", "OK");
            return;
        }
        int created = 0;
        string errors = "";
        for (int i = 0; i < Names.Length; i++)
        {
            if (!selected[i]) continue;
            string weaponPath = Weapons + "Weapon_" + Names[i] + ".prefab";
            string pickupPath = Pickups + "Pickup_" + Names[i] + ".prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(weaponPath) ||
                AssetDatabase.LoadAssetAtPath<GameObject>(pickupPath))
            {
                errors += Names[i] + ": already exists (skipped)\n";
                continue;
            }
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Models + ModelsByName[i] + ".prefab");
            if (!model) { errors += Names[i] + ": imported model missing\n"; continue; }
            try
            {
                var root = PrefabUtility.LoadPrefabContents(WeaponTemplate);
                try
                {
                    var gun = root.GetComponent<WeaponController>();
                    if (!gun || !gun.WeaponRoot || !gun.WeaponMuzzle)
                        throw new InvalidOperationException("AK74 FPS weapon references missing.");
                    gun.WeaponName = Titles[i];
                    gun.ShootType = i switch
                    {
                        0 => WeaponShootType.Burst,
                        2 or 3 or 5 => WeaponShootType.Manual,
                        _ => WeaponShootType.Automatic
                    };
                    gun.DelayBetweenShots = i == 0 || i == 5 ? 0.22f : i == 2 ? 0.86f : FireDelay[i];
                    gun.MaxAmmo = Ammo[i];
                    gun.ClipSize = Ammo[i];
                    if (i == 3)
                    {
                        gun.ProjectilePrefab = AssetDatabase.LoadAssetAtPath<ProjectileBase>("Assets/FPS/Prefabs/Projectiles/Projectile_Railstorm.prefab");
                        if (!gun.ProjectilePrefab)
                            throw new InvalidOperationException("Railstorm projectile prefab missing.");
                        gun.AimZoomRatio = 0.34f;
                    }
                    gun.BulletsPerShot = i == 2 ? 12 : Pellets[i];
                    gun.BulletSpreadAngle = i == 2 ? 11f : Spread[i];
                    gun.RecoilForce = i == 2 ? 2f : i == 3 ? 1.5f : .55f;
                    gun.AmmoReloadRate = i == 3 ? 2f : 8f;
                    if (hideOldVisual)
                        foreach (var renderer in gun.WeaponRoot.GetComponentsInChildren<Renderer>(true))
                            if (renderer is MeshRenderer || renderer is SkinnedMeshRenderer)
                                renderer.enabled = false;
                    // Replace AK74 visual with the requested imported weapon model.
                    foreach (Transform child in gun.WeaponRoot.transform)
                        if (child.name == "AK74 Imported Visual") DestroyImmediate(child.gameObject);
                    Visual(gun.WeaponRoot.transform, model, viewOffset, viewRotation, viewScale);
                    PrefabUtility.SaveAsPrefabAsset(root, weaponPath);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
                var weaponAsset = AssetDatabase.LoadAssetAtPath<GameObject>(weaponPath);
                var controller = weaponAsset ? weaponAsset.GetComponent<WeaponController>() : null;
                if (!controller) throw new InvalidOperationException("Generated weapon controller missing.");
                var pickupRoot = PrefabUtility.LoadPrefabContents(PickupTemplate);
                try
                {
                    var pickup = pickupRoot.GetComponent<WeaponPickup>();
                    if (!pickup) throw new InvalidOperationException("Pickup component missing.");
                    pickup.WeaponPrefab = controller;
                    foreach (Transform child in pickupRoot.transform)
                        if (child.name == "AK74 Pickup Visual") DestroyImmediate(child.gameObject);
                    Visual(pickupRoot.transform, model, new Vector3(0, .35f, 0), new Vector3(0, 90, 0), .7f);
                    PrefabUtility.SaveAsPrefabAsset(pickupRoot, pickupPath);
                }
                finally { PrefabUtility.UnloadPrefabContents(pickupRoot); }
                created++;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                errors += Names[i] + ": " + e.Message + "\n";
            }
        }
        AssetDatabase.SaveAssets();
        EditorUtility.DisplayDialog("Neon Arsenal", created + " weapon/pickup pairs created. Drag pickups into a test scene and check visual alignment and combat.\n" + errors, "OK");
    }
}
#endif
