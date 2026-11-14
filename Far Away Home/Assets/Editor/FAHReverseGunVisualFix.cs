#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;

/// <summary>Reversible visual-only orientation correction for the AK74 and Neon Hexa-Blaster.</summary>
public sealed class FAHReverseGunVisualFix : EditorWindow
{
    const string Folder = "Assets/FPS/Prefabs/Weapons/";
    bool ak74 = true;
    bool hexa = true;

    [MenuItem("Tools/Far Away Home/Weapons/Fix AK74 + Hexa-Blaster Direction")]
    static void Open() => GetWindow<FAHReverseGunVisualFix>("Weapon Direction");

    void OnGUI()
    {
        EditorGUILayout.HelpBox(
            "Rotates the imported gun visuals by 180 degrees around their local Y axes. " +
            "The Hexa-Blaster's six-barrel assembly rotates too. FPS muzzle, projectile direction, " +
            "weapon controller, sounds and all other guns are left unchanged. " +
            "Use the same button again to reverse the correction if necessary.", MessageType.Info);
        ak74 = EditorGUILayout.ToggleLeft("AK74", ak74);
        hexa = EditorGUILayout.ToggleLeft("Neon Hexa-Blaster", hexa);
        if (GUILayout.Button("Rotate Selected Weapon Visuals 180°", GUILayout.Height(32)))
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("Weapon Direction", "Exit Play Mode first.", "OK");
                return;
            }
            int count = 0;
            string errors = "";
            if (ak74) Apply("Weapon_AK74", false, ref count, ref errors);
            if (hexa) Apply("Weapon_NeonHexaBlaster", true, ref count, ref errors);
            AssetDatabase.SaveAssets();
            EditorUtility.DisplayDialog("Weapon Direction",
                "Updated " + count + " weapon prefab(s). " + errors +
                "\nTest in Play Mode. If direction is worse, run the correction again to reverse it.", "OK");
        }
    }

    static Transform Find(Transform root, string target)
    {
        if (root.name == target) return root;
        foreach (Transform child in root)
        {
            var result = Find(child, target);
            if (result) return result;
        }
        return null;
    }

    static void Apply(string name, bool includeBarrels, ref int count, ref string errors)
    {
        string path = Folder + name + ".prefab";
        if (!AssetDatabase.LoadAssetAtPath<GameObject>(path))
        {
            errors += name + " prefab not found. ";
            return;
        }
        var root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            var visual = Find(root.transform, "AK74 Imported Visual");
            if (!visual)
            {
                errors += name + " AK74 visual not found. ";
                return;
            }
            var barrels = includeBarrels ? Find(root.transform, "FAH Hexa Barrel Assembly") : null;
            if (includeBarrels && !barrels)
            {
                errors += name + " barrel assembly not found. ";
                return;
            }
            visual.localRotation = visual.localRotation * Quaternion.Euler(0f, 180f, 0f);
            if (barrels)
                barrels.localRotation = barrels.localRotation * Quaternion.Euler(0f, 180f, 0f);
            PrefabUtility.SaveAsPrefabAsset(root, path);
            count++;
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            errors += name + ": " + ex.Message + ". ";
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }
}
#endif
