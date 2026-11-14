#if UNITY_EDITOR
using System;
using System.IO;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Opt-in builder for Assets/Guns_Nova/own_scifi_gun.blend.
/// Uses the existing FPS weapon/pickup implementation and creates NEW prefabs.
/// No existing weapons or scenes are edited unless explicitly requested.
/// </summary>
public sealed class FAHOwnSciFiGunInstaller : EditorWindow
{
    const string ModelPath = "Assets/Guns_Nova/own_scifi_gun.blend";
    const string BaseWeapon = "Assets/FPS/Prefabs/Weapons/Weapon_AK74.prefab";
    const string BasePickup = "Assets/FPS/Prefabs/Pickups/Pickup_AK74.prefab";
    const string WeaponPath = "Assets/FPS/Prefabs/Weapons/Weapon_OwnSciFi.prefab";
    const string PickupPath = "Assets/FPS/Prefabs/Pickups/Pickup_OwnSciFi.prefab";
    const string AudioFolder = "Assets/FAHGeneratedWeaponAudio";

    Vector3 heldPosition = new Vector3(-.12f, .045f, .22f);
    Vector3 heldRotation = new Vector3(0f, 180f, 0f);
    Vector3 pickupRotation = new Vector3(0f, 90f, 0f);
    Vector3 muzzlePosition = new Vector3(0f, .124f, .456f);
    float heldLength = .86f;
    float pickupLength = .7f;
    float fireDelay = .14f;
    int maxAmmo = 48;
    bool useAutoFire = true;

    [MenuItem("Tools/Far Away Home/Weapons/Install Own Sci-Fi Gun")]
    static void Open() => GetWindow<FAHOwnSciFiGunInstaller>("Own Sci-Fi Gun");

    void OnGUI()
    {
        EditorGUILayout.HelpBox(
            "Builds a new weapon + spinning pickup from Guns_Nova/own_scifi_gun.blend. " +
            "Uses the existing projectile, muzzle flash, inventory, player switching, aiming, and HUD. " +
            "Creates original shot / equip / pickup / recharge sounds and cosmetic first-person animation. " +
            "Requires Unity to successfully import the .blend (Blender installed on this computer).",
            MessageType.Info);
        EditorGUILayout.LabelField("Imported Model", ModelPath);
        heldPosition = EditorGUILayout.Vector3Field("Held Position", heldPosition);
        heldRotation = EditorGUILayout.Vector3Field("Held Model Rotation", heldRotation);
        heldLength = EditorGUILayout.Slider("Held Model Length", heldLength, .2f, 1.5f);
        pickupRotation = EditorGUILayout.Vector3Field("Pickup Model Rotation", pickupRotation);
        pickupLength = EditorGUILayout.Slider("Pickup Model Length", pickupLength, .2f, 1.5f);
        muzzlePosition = EditorGUILayout.Vector3Field("Muzzle Position (weapon root)", muzzlePosition);
        useAutoFire = EditorGUILayout.Toggle("Automatic Fire", useAutoFire);
        fireDelay = EditorGUILayout.Slider("Seconds Between Shots", fireDelay, .06f, .6f);
        maxAmmo = EditorGUILayout.IntSlider("Energy Capacity", maxAmmo, 8, 150);

        bool exists = AssetDatabase.LoadAssetAtPath<GameObject>(WeaponPath) ||
                      AssetDatabase.LoadAssetAtPath<GameObject>(PickupPath);
        EditorGUILayout.HelpBox(exists
            ? "Generated prefabs already exist. Rebuild replaces ONLY the two OwnSciFi prefabs; changes you made directly to those prefabs will be lost."
            : "Create the gun and pickup, then use the button below to place a pickup in your open scene.",
            exists ? MessageType.Warning : MessageType.None);

        if (GUILayout.Button(exists ? "Rebuild Own Sci-Fi Weapon + Pickup" : "Create Own Sci-Fi Weapon + Pickup",
                GUILayout.Height(38)))
        {
            if (!exists || EditorUtility.DisplayDialog("Rebuild custom gun?",
                    "Replace only Weapon_OwnSciFi and Pickup_OwnSciFi? Other guns and scenes will remain unchanged.",
                    "Rebuild", "Cancel"))
                Build();
        }

        if (GUILayout.Button("Place Own Sci-Fi Pickup in Open Scene"))
            PlacePickup();

        EditorGUILayout.HelpBox(
            "If the model points backward, change Held Model Rotation Y by 180 degrees and rebuild. " +
            "Verify the muzzle is at the barrel tip before firing. Unity must compile and import the Blender model first.",
            MessageType.Info);
    }

    static void MakeFolder()
    {
        if (!AssetDatabase.IsValidFolder(AudioFolder))
            AssetDatabase.CreateFolder("Assets", "FAHGeneratedWeaponAudio");
    }

    static GameObject InstantiateModel(GameObject model, Transform parent, string objectName,
        Vector3 position, Vector3 euler, float desiredLength)
    {
        var visualRoot = new GameObject(objectName);
        visualRoot.transform.SetParent(parent, false);
        visualRoot.transform.localPosition = position;
        visualRoot.transform.localRotation = Quaternion.identity;

        var instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
        if (!instance) throw new InvalidOperationException("Failed to instantiate " + ModelPath);
        instance.name = "own_scifi_gun Imported Model";
        instance.transform.SetParent(visualRoot.transform, false);
        instance.transform.localPosition = Vector3.zero;
        instance.transform.localRotation = Quaternion.Euler(euler);
        instance.transform.localScale = Vector3.one;

        // Prevent any unwanted imported scripts, physics or animation from running on the held model.
        foreach (var collider in instance.GetComponentsInChildren<Collider>(true))
            DestroyImmediate(collider);
        foreach (var rigidbody in instance.GetComponentsInChildren<Rigidbody>(true))
            DestroyImmediate(rigidbody);
        foreach (var behaviour in instance.GetComponentsInChildren<MonoBehaviour>(true))
            if (behaviour) behaviour.enabled = false;

        var renderers = instance.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0)
            throw new InvalidOperationException("The imported .blend has no renderer/mesh. Verify Blender export and Unity import.");

        // Fit the rendered model, regardless of Blender model units or pivot offset.
        bool found = false;
        Bounds bounds = new Bounds();
        foreach (var renderer in renderers)
        {
            if (!renderer.enabled) continue;
            if (!found) { bounds = renderer.bounds; found = true; }
            else bounds.Encapsulate(renderer.bounds);
        }
        if (!found) throw new InvalidOperationException("All imported mesh renderers are disabled.");
        float maxDimension = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
        if (maxDimension < .00001f) throw new InvalidOperationException("The gun mesh has zero size.");
        float scale = Mathf.Clamp(desiredLength / maxDimension, .00001f, 10000f);
        instance.transform.localScale = Vector3.one * scale;

        // Recenter after scaling so off-center pivots don't send the gun off screen.
        found = false;
        foreach (var renderer in renderers)
        {
            if (!renderer.enabled) continue;
            if (!found) { bounds = renderer.bounds; found = true; }
            else bounds.Encapsulate(renderer.bounds);
        }
        Vector3 centerLocal = visualRoot.transform.InverseTransformPoint(bounds.center);
        instance.transform.localPosition -= centerLocal;

        return visualRoot;
    }

    static AudioClip GenerateSound(string fileName, int style)
    {
        MakeFolder();
        string assetPath = AudioFolder + "/" + fileName;
        if (!File.Exists(assetPath))
        {
            const int rate = 44100;
            float seconds = style == 0 ? .32f : style == 1 ? .22f : style == 2 ? .42f : .36f;
            int count = Mathf.CeilToInt(seconds * rate);
            float[] samples = new float[count];
            float phase = 0f;
            float smoothNoise = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)rate;
                float decay = style == 0 ? 13f : style == 1 ? 20f : style == 2 ? 10f : 15f;
                float attack = Mathf.Clamp01(t / .008f);
                float fade = Mathf.Clamp01((seconds - t) / .03f);
                float envelope = attack * Mathf.Exp(-decay * t) * fade;
                float startHz = style == 0 ? 850f : style == 1 ? 500f : style == 2 ? 740f : 360f;
                float endHz = style == 0 ? 125f : style == 1 ? 980f : style == 2 ? 400f : 720f;
                float freq = Mathf.Lerp(startHz, endHz, Mathf.Clamp01(t / seconds));
                phase += 2f * Mathf.PI * freq / rate;

                unchecked
                {
                    uint h = (uint)(i + 177 * style + 1);
                    h ^= h >> 16;
                    h *= 0x7feb352du;
                    h ^= h >> 15;
                    h *= 0x846ca68bu;
                    h ^= h >> 16;
                    float noise = h / (float)uint.MaxValue * 2f - 1f;
                    smoothNoise = .75f * smoothNoise + .25f * noise;
                    float tone = Mathf.Sin(phase) + .2f * Mathf.Sin(phase * 2f);
                    float grit = style == 0 ? .25f : .08f;
                    samples[i] = Mathf.Clamp((tone * .47f + grit * smoothNoise) * envelope, -1f, 1f);
                }
            }
            using (var output = new FileStream(assetPath, FileMode.CreateNew, FileAccess.Write))
            using (var writer = new BinaryWriter(output))
            {
                int dataBytes = count * 2;
                writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
                writer.Write(36 + dataBytes);
                writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVE"));
                writer.Write(System.Text.Encoding.ASCII.GetBytes("fmt "));
                writer.Write(16);
                writer.Write((short)1);
                writer.Write((short)1);
                writer.Write(rate);
                writer.Write(rate * 2);
                writer.Write((short)2);
                writer.Write((short)16);
                writer.Write(System.Text.Encoding.ASCII.GetBytes("data"));
                writer.Write(dataBytes);
                foreach (float f in samples)
                    writer.Write((short)Mathf.RoundToInt(f * 32767f));
            }
        }

        AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
        var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(assetPath);
        if (!clip) throw new InvalidOperationException("Audio import failed: " + assetPath);
        return clip;
    }

    void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Own Sci-Fi Gun", "Exit Play Mode before building.", "OK");
            return;
        }

        var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        if (!model)
        {
            EditorUtility.DisplayDialog("Own Sci-Fi Gun",
                "Unity cannot load " + ModelPath + " as a model.\n" +
                "Install Blender, reimport the .blend, and check Unity's Console for model import errors.", "OK");
            return;
        }
        if (!AssetDatabase.LoadAssetAtPath<GameObject>(BaseWeapon) ||
            !AssetDatabase.LoadAssetAtPath<GameObject>(BasePickup))
        {
            EditorUtility.DisplayDialog("Own Sci-Fi Gun", "Missing AK74 base weapon/pickup prefabs.", "OK");
            return;
        }

        try
        {
            AudioClip shot = GenerateSound("FAH_OwnSciFi_Shot.wav", 0);
            AudioClip equip = GenerateSound("FAH_OwnSciFi_Equip.wav", 1);
            AudioClip pickupSound = GenerateSound("FAH_OwnSciFi_Pickup.wav", 2);
            AudioClip recharge = GenerateSound("FAH_OwnSciFi_Recharge.wav", 3);

            GameObject root = PrefabUtility.LoadPrefabContents(BaseWeapon);
            try
            {
                root.name = "Weapon_OwnSciFi";
                var gun = root.GetComponent<WeaponController>();
                if (!gun || !gun.WeaponRoot || !gun.WeaponMuzzle || !gun.ProjectilePrefab)
                    throw new InvalidOperationException("AK74 is missing required FPS references.");

                gun.WeaponName = "Own Sci-Fi Gun";
                gun.ShootType = useAutoFire ? WeaponShootType.Automatic : WeaponShootType.Manual;
                gun.DelayBetweenShots = fireDelay;
                gun.BulletsPerShot = 1;
                gun.BulletSpreadAngle = 1.2f;
                gun.RecoilForce = .6f;
                gun.MaxAmmo = maxAmmo;
                gun.ClipSize = maxAmmo;
                gun.HasPhysicalBullets = false;
                gun.AutomaticReload = true;
                gun.AmmoReloadDelay = 1.25f;
                gun.AmmoReloadRate = 9f;
                gun.ShootSfx = shot;
                gun.ChangeWeaponSfx = equip;
                gun.UseContinuousShootSound = false;

                // Preserve muzzle flash, firing logic and projectile. Move its origin to a tunable point.
                gun.WeaponMuzzle.localPosition = muzzlePosition;
                foreach (var renderer in gun.WeaponRoot.GetComponentsInChildren<Renderer>(true))
                    if (renderer is MeshRenderer || renderer is SkinnedMeshRenderer)
                        renderer.enabled = false;

                var visual = InstantiateModel(model, gun.WeaponRoot.transform,
                    "Own Sci-Fi Gun First Person Visual", heldPosition, heldRotation, heldLength);
                var motion = visual.AddComponent<FAHOwnSciFiGunAnimation>();
                motion.Weapon = gun;
                motion.RechargeSfx = recharge;
                PrefabUtility.SaveAsPrefabAsset(root, WeaponPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }

            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(WeaponPath);
            var controller = asset ? asset.GetComponent<WeaponController>() : null;
            if (!controller) throw new InvalidOperationException("Created weapon has no WeaponController.");

            GameObject pickupRoot = PrefabUtility.LoadPrefabContents(BasePickup);
            try
            {
                pickupRoot.name = "Pickup_OwnSciFi";
                var pickup = pickupRoot.GetComponent<WeaponPickup>();
                if (!pickup) throw new InvalidOperationException("AK74 pickup has no WeaponPickup component.");
                pickup.WeaponPrefab = controller;
                pickup.PickupSfx = pickupSound;
                pickup.VerticalBobFrequency = 1.2f;
                pickup.BobbingAmount = .24f;
                pickup.RotatingSpeed = 85f;

                foreach (var renderer in pickupRoot.GetComponentsInChildren<Renderer>(true))
                    if (renderer is MeshRenderer || renderer is SkinnedMeshRenderer)
                        renderer.enabled = false;
                InstantiateModel(model, pickupRoot.transform,
                    "Own Sci-Fi Gun Pickup Visual", new Vector3(0f, .42f, 0f),
                    pickupRotation, pickupLength);

                PrefabUtility.SaveAsPrefabAsset(pickupRoot, PickupPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(pickupRoot); }

            AssetDatabase.SaveAssets();
            EditorUtility.DisplayDialog("Own Sci-Fi Gun created",
                "Generated weapon, pickup and four sounds.\n" +
                WeaponPath + "\n" + PickupPath + "\n\n" +
                "Press 'Place Own Sci-Fi Pickup in Open Scene' to add the pickup.\n" +
                "Check model orientation and move the muzzle to the barrel tip before testing.",
                "OK");
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            EditorUtility.DisplayDialog("Own Sci-Fi Gun failed", ex.Message, "OK");
        }
    }

    void PlacePickup()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Own Sci-Fi Gun", "Exit Play Mode first.", "OK");
            return;
        }
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PickupPath);
        if (!prefab)
        {
            EditorUtility.DisplayDialog("Own Sci-Fi Gun", "Generate the pickup prefab first.", "OK");
            return;
        }
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded)
        {
            EditorUtility.DisplayDialog("Own Sci-Fi Gun", "Open a Unity scene first.", "OK");
            return;
        }
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        if (!instance) throw new InvalidOperationException("Failed to place pickup.");
        Undo.RegisterCreatedObjectUndo(instance, "Place Own Sci-Fi Gun pickup");
        Vector3 location = Vector3.up * 1.25f;
        if (SceneView.lastActiveSceneView)
            location = SceneView.lastActiveSceneView.pivot + Vector3.up * 1.25f;
        instance.transform.position = location;
        Selection.activeGameObject = instance;
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("Own Sci-Fi Gun pickup placed. Move it onto accessible ground, save the scene, then test in Play Mode.", instance);
    }
}
#endif
