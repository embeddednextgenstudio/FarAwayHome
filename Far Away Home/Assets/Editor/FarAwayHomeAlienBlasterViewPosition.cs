#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;

/// <summary>Adjusts only the Alien Blaster first-person mesh, not its muzzle or projectile aim.</summary>
public sealed class FarAwayHomeAlienBlasterViewPosition : EditorWindow
{
    const string WeaponPath = "Assets/FPS/Prefabs/Weapons/Weapon_AlienBlaster.prefab";
    const string ModelName = "Alien Blaster - High Detail Model";

    Vector3 adjustment = new Vector3(-0.12f, 0.10f, 0f);

    [MenuItem("Tools/Far Away Home/Weapons/Adjust Alien Blaster View Position")]
    static void Open() { GetWindow<FarAwayHomeAlienBlasterViewPosition>("Alien Blaster Position"); }

    void OnGUI()
    {
        EditorGUILayout.LabelField("Alien Blaster — First-Person Position", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Move the gun model left/up without moving its muzzle, altering projectiles, or changing the rotating pickup. " +
            "The default offset is a small adjustment; apply once, then fine-tune if needed.", MessageType.Info);
        adjustment = EditorGUILayout.Vector3Field("Position Adjustment (local)", adjustment);
        if (GUILayout.Button("Move Gun Model", GUILayout.Height(32))) Apply();
    }

    void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Alien Blaster", "Exit Play Mode first.", "OK");
            return;
        }
        if (AssetDatabase.LoadAssetAtPath<GameObject>(WeaponPath) == null)
        {
            EditorUtility.DisplayDialog("Alien Blaster",
                "Weapon_AlienBlaster.prefab is missing. Install the weapon first.", "OK");
            return;
        }
        GameObject root = PrefabUtility.LoadPrefabContents(WeaponPath);
        try
        {
            Transform model = FindDeep(root.transform, ModelName);
            if (model == null)
                throw new InvalidOperationException("Cannot find the high-detail gun model inside the generated weapon prefab.");
            model.localPosition += adjustment;
            PrefabUtility.SaveAsPrefabAsset(root, WeaponPath);
            AssetDatabase.SaveAssets();
            Debug.Log("Alien Blaster model moved by " + adjustment + ". Check in Play Mode and fine-tune as needed.");
            EditorUtility.DisplayDialog("Alien Blaster",
                "Updated first-person model position. Test in Play Mode. You can apply another small offset or reverse the change with opposite values.", "OK");
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            EditorUtility.DisplayDialog("Alien Blaster", ex.Message, "OK");
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    static Transform FindDeep(Transform parent, string name)
    {
        if (parent.name == name) return parent;
        foreach (Transform child in parent)
        {
            Transform found = FindDeep(child, name);
            if (found != null) return found;
        }
        return null;
    }
}
#endif
