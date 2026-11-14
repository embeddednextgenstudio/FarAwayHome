#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Attaches patrol to independent Arquivo only, never the player or old companion.</summary>
public static class FAHArquivoPatrolInstaller
{
    [MenuItem("Tools/Far Away Home/Test Lab/Enable Independent Arquivo Patrol")]
    static void Enable()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Stop Play Mode", "Stop Play Mode before enabling patrol.", "OK");
            return;
        }
        var scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.name.Contains("TestLab"))
        {
            EditorUtility.DisplayDialog("Test lab only", "Open Gameplay_TestLab first.", "OK");
            return;
        }
        GameObject npc = null;
        foreach (var root in scene.GetRootGameObjects())
            if (root.name == "Arquivo - Independent NPC") npc = root;
        if (!npc)
        {
            EditorUtility.DisplayDialog("NPC not found",
                "First use Tools > Far Away Home > Test Lab > Create Independent Arquivo NPC.", "OK");
            return;
        }
        if (npc.GetComponentInChildren<FAHArquivoCompanion>(true))
        {
            EditorUtility.DisplayDialog("Unsafe setup",
                "The independent NPC still has a companion component. Remove it before enabling patrol.", "OK");
            return;
        }
        Undo.RegisterFullObjectHierarchyUndo(npc, "Enable Arquivo patrol");
        var patrol = npc.GetComponent<FAHArquivoIndependentPatrol>();
        if (!patrol) patrol = Undo.AddComponent<FAHArquivoIndependentPatrol>(npc);
        patrol.PatrolEnabled = true;
        npc.SetActive(true);
        EditorUtility.SetDirty(npc);
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = npc;
        EditorUtility.DisplayDialog("Patrol enabled",
            "Arquivo will patrol within 3m of this position. Ensure there is a clear, flat floor. " +
            "No player/camera link or physical collisions were added.", "OK");
    }

    [MenuItem("Tools/Far Away Home/Test Lab/Disable Independent Arquivo Patrol")]
    static void Disable()
    {
        foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
        {
            if (root.name != "Arquivo - Independent NPC") continue;
            var patrol = root.GetComponent<FAHArquivoIndependentPatrol>();
            if (!patrol) continue;
            Undo.RecordObject(patrol, "Disable Arquivo patrol");
            patrol.PatrolEnabled = false;
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            break;
        }
    }
}
#endif
