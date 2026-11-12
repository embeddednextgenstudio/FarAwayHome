#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;

/// <summary>Corrects the imported Alien Blaster view model orientation without moving its muzzle.</summary>
public sealed class FarAwayHomeAlienBlasterFacingFix : EditorWindow
{
    const string WeaponPath = "Assets/FPS/Prefabs/Weapons/Weapon_AlienBlaster.prefab";
    const string ModelName = "Alien Blaster - High Detail Model";
    Vector3 rotationCorrection = new Vector3(0f, 180f, 0f);

    [MenuItem("Tools/Far Away Home/Weapons/Rotate Alien Blaster View Model")]
    static void Open() => GetWindow<FarAwayHomeAlienBlasterFacingFix>("Alien Blaster Facing");

    void OnGUI()
    {
        EditorGUILayout.LabelField("Alien Blaster — View Model Facing", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "The imported mesh appears backward. Apply a 180-degree Y rotation to the visual mesh only. " +
            "The weapon muzzle, projectile trajectory, and pickup are unchanged. " +
            "Rotation is relative to its current orientation; clicking twice reverses the first 180-degree turn.",
            MessageType.Info);
        rotationCorrection = EditorGUILayout.Vector3Field("Local Rotation Correction", rotationCorrection);
        if (GUILayout.Button("Rotate Held Gun Model", GUILayout.Height(32))) Apply();
    }

    void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Alien Blaster", "Exit Play Mode before changing the weapon.", "OK");
            return;
        }
        if (AssetDatabase.LoadAssetAtPath<GameObject>(WeaponPath) == null)
        {
            EditorUtility.DisplayDialog("Alien Blaster",
                "Weapon_AlienBlaster.prefab not found. Install the Alien Blaster first.", "OK");
            return;
        }

        GameObject root = PrefabUtility.LoadPrefabContents(WeaponPath);
        try
        {
            Transform model = FindRecursive(root.transform, ModelName);
            if (model == null)
                throw new InvalidOperationException("Alien Blaster visual mesh not found in the generated weapon prefab.");
            model.localRotation = model.localRotation * Quaternion.Euler(rotationCorrection);
            PrefabUtility.SaveAsPrefabAsset(root, WeaponPath);
            AssetDatabase.SaveAssets();
            Debug.Log("Alien Blaster visual rotation corrected by " + rotationCorrection + ". Projectile muzzle was not modified.");
            EditorUtility.DisplayDialog("Alien Blaster",
                "Updated the held gun's model rotation. Test it in Play Mode. " +
                "If it faces the wrong way, applying the same 180-degree rotation again restores the original direction.", "OK");
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            EditorUtility.DisplayDialog("Alien Blaster", ex.Message, "OK");
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    static Transform FindRecursive(Transform parent, string target)
    {
        if (parent.name == target) return parent;
        foreach (Transform child in parent)
        {
            Transform found = FindRecursive(child, target);
            if (found != null) return found;
        }
        return null;
    }
}
#endif
