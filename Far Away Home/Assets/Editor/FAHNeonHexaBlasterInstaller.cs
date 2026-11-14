#if UNITY_EDITOR
using System;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEditor;
using UnityEngine;

public class FAHNeonHexaBlasterInstaller : EditorWindow
{
    const string BaseWeapon = "Assets/FPS/Prefabs/Weapons/Weapon_AK74.prefab";
    const string BasePickup = "Assets/FPS/Prefabs/Pickups/Pickup_AK74.prefab";
    const string WeaponPath = "Assets/FPS/Prefabs/Weapons/Weapon_NeonHexaBlaster.prefab";
    const string PickupPath = "Assets/FPS/Prefabs/Pickups/Pickup_NeonHexaBlaster.prefab";

    [MenuItem("Tools/Far Away Home/Weapons/Create Neon Hexa-Blaster")]
    static void Open() => GetWindow<FAHNeonHexaBlasterInstaller>("Neon Hexa-Blaster");

    void OnGUI()
    {
        EditorGUILayout.HelpBox("Builds a separate six-barrel neon weapon from the installed AK74. Keeps the AK74, its projectiles, and all scenes unchanged. Generates new weapon and pickup prefabs.", MessageType.Info);
        if (GUILayout.Button("Create Neon Hexa-Blaster", GUILayout.Height(36))) Build();
    }

    static Material Neon(string name, Color color)
    {
        string folder = "Assets/FPS/Prefabs/Weapons/HexaBlasterMaterials";
        if (!AssetDatabase.IsValidFolder(folder))
            AssetDatabase.CreateFolder("Assets/FPS/Prefabs/Weapons", "HexaBlasterMaterials");
        string path = folder + "/" + name + ".mat";
        var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing) return existing;
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (!shader) shader = Shader.Find("Standard");
        if (!shader) throw new InvalidOperationException("No compatible material shader found.");
        var material = new Material(shader);
        material.color = color;
        material.EnableKeyword("_EMISSION");
        material.SetColor("_EmissionColor", color * 3.5f);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    static GameObject Cylinder(Transform parent, string name, Vector3 position, Vector3 scale, Material material)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        go.transform.localScale = scale;
        var collider = go.GetComponent<Collider>();
        if (collider) DestroyImmediate(collider);
        go.GetComponent<Renderer>().sharedMaterial = material;
        return go;
    }

    static void Decorate(GameObject root)
    {
        var weapon = root.GetComponent<WeaponController>();
        if (!weapon || !weapon.WeaponRoot || !weapon.WeaponMuzzle)
            throw new InvalidOperationException("AK74 weapon prefab is missing required FPS references.");
        var cyan = Neon("Hexa_Cyan", new Color(.03f, .9f, 1f));
        var magenta = Neon("Hexa_Magenta", new Color(1f, .05f, .55f));
        var dark = Neon("Hexa_DarkMetal", new Color(.065f, .075f, .13f));
        var assembly = new GameObject("FAH Hexa Barrel Assembly");
        assembly.transform.SetParent(weapon.WeaponRoot.transform, false);

        // The barrel group follows the existing FPS muzzle, without changing the firing origin.
        // This is a stylized six-barrel attachment rather than six independent projectile emitters.
        Vector3 localMuzzle = assembly.transform.InverseTransformPoint(weapon.WeaponMuzzle.position);
        assembly.transform.localPosition = localMuzzle + new Vector3(0f, 0f, -.28f);
        var rotor = new GameObject("Six Barrel Rotor");
        rotor.transform.SetParent(assembly.transform, false);
        const float radius = .09f;
        for (int i = 0; i < 6; i++)
        {
            float angle = i * Mathf.PI / 3f;
            var offset = new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, 0f);
            Cylinder(rotor.transform, "Barrel " + (i + 1), offset + Vector3.forward * .25f,
                new Vector3(.027f, .24f, .027f), dark);
            Cylinder(rotor.transform, "Neon Ring " + (i + 1), offset + Vector3.forward * .43f,
                new Vector3(.032f, .014f, .032f), i % 2 == 0 ? cyan : magenta);
        }
        Cylinder(rotor.transform, "Front Neon Hub", Vector3.forward * .43f,
            new Vector3(.04f, .025f, .04f), cyan);
        Cylinder(assembly.transform, "Rear Rotor Collar", Vector3.forward * .02f,
            new Vector3(.14f, .045f, .14f), magenta);
        var spin = assembly.AddComponent<FAHHexaBarrelSpin>();
        spin.Rotor = rotor.transform;
        spin.Weapon = weapon;
        weapon.WeaponName = "Neon Hexa-Blaster";
        weapon.ShootType = WeaponShootType.Automatic;
        weapon.DelayBetweenShots = .075f;
        weapon.MaxAmmo = 90;
        weapon.ClipSize = 90;
        weapon.AmmoReloadRate = 14f;
        weapon.RecoilForce = .35f;
    }

    void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Hexa-Blaster", "Exit Play Mode first.", "OK");
            return;
        }
        if (!AssetDatabase.LoadAssetAtPath<GameObject>(BaseWeapon) ||
            !AssetDatabase.LoadAssetAtPath<GameObject>(BasePickup))
        {
            EditorUtility.DisplayDialog("Hexa-Blaster", "First generate the AK74 weapon and pickup with the AK74 installer.", "OK");
            return;
        }
        if (AssetDatabase.LoadAssetAtPath<GameObject>(WeaponPath) ||
            AssetDatabase.LoadAssetAtPath<GameObject>(PickupPath))
        {
            EditorUtility.DisplayDialog("Hexa-Blaster", "A generated Hexa-Blaster prefab already exists. Nothing was overwritten.", "OK");
            return;
        }
        try
        {
            var root = PrefabUtility.LoadPrefabContents(BaseWeapon);
            try
            {
                Decorate(root);
                PrefabUtility.SaveAsPrefabAsset(root, WeaponPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }

            var weaponAsset = AssetDatabase.LoadAssetAtPath<GameObject>(WeaponPath);
            var controller = weaponAsset ? weaponAsset.GetComponent<WeaponController>() : null;
            if (!controller) throw new InvalidOperationException("Generated weapon is invalid.");
            var pickupRoot = PrefabUtility.LoadPrefabContents(BasePickup);
            try
            {
                var pickup = pickupRoot.GetComponent<WeaponPickup>();
                if (!pickup) throw new InvalidOperationException("AK74 pickup is missing WeaponPickup.");
                pickup.WeaponPrefab = controller;
                PrefabUtility.SaveAsPrefabAsset(pickupRoot, PickupPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(pickupRoot); }
            AssetDatabase.SaveAssets();
            EditorUtility.DisplayDialog("Hexa-Blaster created",
                "Drag Pickup_NeonHexaBlaster into your test scene. The original AK74 remains untouched. Check the barrel attachment alignment in first-person view.", "OK");
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            EditorUtility.DisplayDialog("Hexa-Blaster error", ex.Message, "OK");
        }
    }
}
#endif
