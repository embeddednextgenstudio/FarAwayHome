#if UNITY_EDITOR
using FarAwayHome.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class FarAwayHomeNeonWeaponInstaller
{
    const string WeaponPath = "Assets/FPS/Prefabs/Weapons/Weapon_AlienBlaster.prefab";

    [MenuItem("Tools/Far Away Home/Visuals/Install Weapon Grip and Neon Scanner")]
    static void InstallWeapon()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Weapon Visor", "Exit Play Mode first.", "OK"); return;
        }
        GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(WeaponPath);
        if (asset == null)
        {
            EditorUtility.DisplayDialog("Weapon Visor", "Alien Blaster prefab not found at " + WeaponPath, "OK"); return;
        }
        GameObject root = PrefabUtility.LoadPrefabContents(WeaponPath);
        try
        {
            FarAwayHomeWeaponVisor visor = root.GetComponent<FarAwayHomeWeaponVisor>();
            if (visor == null) visor = root.AddComponent<FarAwayHomeWeaponVisor>();
            // WeaponRoot is already aligned with the held weapon's recoil motion.
            Unity.FPS.Game.WeaponController weapon = root.GetComponent<Unity.FPS.Game.WeaponController>();
            visor.WeaponVisual = weapon != null && weapon.WeaponRoot != null
                ? weapon.WeaponRoot.transform : root.transform;
            // Existing prefabs retain old serialized defaults unless explicitly updated.
            visor.RightGrip = new Vector3(.12f, -.08f, -.06f);
            visor.LeftGrip = new Vector3(-.17f, -.04f, .27f);
            visor.ScreenPosition = new Vector3(-.18f, .25f, .12f);
            visor.ScreenRotation = new Vector3(12f, 0f, 0f);
            visor.ForearmLength = .55f;
            visor.RightHandRotation = new Vector3(0f, 0f, -12f);
            visor.LeftHandRotation = new Vector3(0f, 0f, 12f);
            EditorUtility.SetDirty(visor);
            PrefabUtility.SaveAsPrefabAsset(root, WeaponPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        // Avoid doubled floating hands from the previous optional prototype.
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player != null)
        {
            FarAwayHomeFirstPersonSuit suit = player.GetComponent<FarAwayHomeFirstPersonSuit>();
            if (suit != null)
            {
                Undo.RecordObject(suit, "Disable old floating hands");
                suit.ShowArms = false;
                EditorUtility.SetDirty(suit);
                EditorSceneManager.MarkSceneDirty(player.scene);
            }
        }
        AssetDatabase.SaveAssets();
        EditorUtility.DisplayDialog("Weapon Visor",
            "Weapon grip hands and neon scanner installed in Weapon_AlienBlaster prefab. " +
            "Old floating suit hands disabled on scene Player if present. Save the scene. " +
            "Grip positions and screen alignment are adjustable on the weapon prefab component.", "OK");
    }

    [MenuItem("Tools/Far Away Home/Visuals/Add Lightweight Colony Neon")]
    static void InstallColonyNeon()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Colony Neon", "Exit Play Mode first.", "OK"); return;
        }
        GameObject old = GameObject.Find("FAH Colony Neon - Optional");
        if (old != null)
        {
            Selection.activeGameObject = old;
            EditorUtility.DisplayDialog("Colony Neon", "Neon is already installed. Select the existing root in Hierarchy to adjust it.", "OK");
            return;
        }
        GameObject root = new GameObject("FAH Colony Neon - Optional");
        Undo.RegisterCreatedObjectUndo(root, "Add Colony Neon");
        int count = 0;
        foreach (Renderer renderer in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (count >= 16) break;
            if (renderer == null || !renderer.gameObject.scene.IsValid() || renderer is ParticleSystemRenderer) continue;
            string name = renderer.name.ToLowerInvariant();
            if (!(name.Contains("building") || name.Contains("colony") ||
                  name.Contains("tower") || name.Contains("base") || name.Contains("station")))
                continue;
            Bounds bounds = renderer.bounds;
            if (bounds.size.magnitude < 2f || bounds.size.magnitude > 300f) continue;
            GameObject marker = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Undo.RegisterCreatedObjectUndo(marker, "Create Neon Marker");
            marker.name = "Neon Strip - " + renderer.name;
            marker.transform.SetParent(root.transform, true);
            marker.transform.position = bounds.center + Vector3.up * (bounds.extents.y * .55f);
            marker.transform.localScale = new Vector3(Mathf.Clamp(bounds.size.x * .65f, .6f, 7f), .065f, .09f);
            Collider collider = marker.GetComponent<Collider>();
            if (collider != null) Object.DestroyImmediate(collider);
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            Material mat = new Material(shader);
            Color color = count % 3 == 0 ? new Color(1f, .08f, .65f) : new Color(.08f, .8f, 1f);
            mat.color = color;
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", color * 2.5f);
            marker.GetComponent<Renderer>().sharedMaterial = mat;
            // Emission-only strips: no extra real-time lights or shadows.
            count++;
        }
        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject = root;
        EditorUtility.DisplayDialog("Colony Neon",
            "Added " + count + " optional emissive strips. No real-time lights were created. " +
            "Inspect their placement and save the scene; bloom requires a compatible post-processing setup.", "OK");
    }
}
#endif
