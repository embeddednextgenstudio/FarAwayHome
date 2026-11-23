#if UNITY_EDITOR
using FarAwayHome.Gameplay;
using Unity.FPS.AI;
using UnityEditor;
using UnityEngine;

/// <summary>One-click opt-in setup for existing FPS enemy prefabs; no player/ally modifications.</summary>
public static class FAHEnemyCombatInstaller
{
    const string Menu = "Tools/Far Away Home/Combat/Install DOOM-Inspired Enemy Reactions";

    [MenuItem(Menu)]
    static void Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Stop Play Mode", "Run the installer in Edit Mode.", "OK");
            return;
        }
        string[] paths =
        {
            "Assets/FPS/Prefabs/Enemies/Enemy_HoverBot.prefab",
            "Assets/FPS/Prefabs/Enemies/Enemy_Turret.prefab"
        };
        int installed = 0;
        foreach (string path in paths)
        {
            GameObject root = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (root == null) { Debug.LogWarning("Enemy prefab not found: " + path); continue; }
            GameObject editable = PrefabUtility.LoadPrefabContents(path);
            try
            {
                EnemyController enemy = editable.GetComponentInChildren<EnemyController>(true);
                if (enemy == null) { Debug.LogWarning("No EnemyController in " + path); continue; }
                FAHEnemyCombatReactions reactions = enemy.GetComponent<FAHEnemyCombatReactions>();
                if (reactions == null) reactions = enemy.gameObject.AddComponent<FAHEnemyCombatReactions>();
                reactions.Kind = FAHEnemyCombatReactions.EnemyKind.Robot;
                FAHProceduralCombatFX fx = enemy.GetComponent<FAHProceduralCombatFX>();
                if (fx == null) fx = enemy.gameObject.AddComponent<FAHProceduralCombatFX>();
                fx.IsRobot = true;
                // No death visual is guessed: the user can assign a matching ragdoll or wreck prefab.
                // Existing EnemyController death VFX and loot remain untouched.
                PrefabUtility.SaveAsPrefabAsset(editable, path);
                installed++;
            }
            finally { PrefabUtility.UnloadPrefabContents(editable); }
        }
        Debug.Log("FAH: Installed combat reaction components on " + installed + " FPS enemy prefabs.");
        EditorUtility.DisplayDialog("Enemy reactions installed",
            "Updated " + installed + " enemy prefabs. Procedural flinches, sparks and robot wreckage now work without animation clips. Optional custom animation clips and humanoid ragdolls can still be assigned.", "OK");
    }

    [MenuItem("Tools/Far Away Home/Combat/Add Reactions To Selected Enemy")]
    static void AddSelected()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        GameObject selected = Selection.activeGameObject;
        if (selected == null) { Debug.LogWarning("Select an enemy in the Hierarchy."); return; }
        EnemyController enemy = selected.GetComponentInChildren<EnemyController>(true);
        if (enemy == null) { Debug.LogWarning("Selected object has no EnemyController."); return; }
        if (enemy.GetComponent<FAHEnemyCombatReactions>() == null)
            Undo.AddComponent<FAHEnemyCombatReactions>(enemy.gameObject);
        if (enemy.GetComponent<FAHProceduralCombatFX>() == null)
            Undo.AddComponent<FAHProceduralCombatFX>(enemy.gameObject);
        Debug.Log("Added combat reactions to " + enemy.name, enemy);
    }
}
#endif
