#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Copies the proven independent Arquivo NPC from TestLab into an open Main_Scene.</summary>
public static class FAHArquivoMainScenePlacer
{
    const string NpcName = "Arquivo - Independent NPC";
    const string MainSceneName = "Main_Scene";
    const string TestSceneName = "Gameplay_TestLab";

    [MenuItem("Tools/Far Away Home/Arquivo/Place Independent NPC in Main Scene")]
    public static void Place()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Stop Play Mode", "Stop Play Mode before placing Arquivo.", "OK");
            return;
        }
        Scene destination = SceneManager.GetActiveScene();
        if (!destination.IsValid() || !destination.isLoaded ||
            destination.name != MainSceneName)
        {
            EditorUtility.DisplayDialog("Open Main_Scene",
                "Open Main_Scene, make it the active scene, then run this command. Other scenes will not be modified.", "OK");
            return;
        }

        // Reuse the original model from the existing test scene, without any player or camera links.
        string[] guids = AssetDatabase.FindAssets("t:Scene " + TestSceneName);
        string testPath = null;
        foreach (var guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (System.IO.Path.GetFileNameWithoutExtension(path) == TestSceneName)
            {
                testPath = path;
                break;
            }
        }
        if (string.IsNullOrEmpty(testPath))
        {
            EditorUtility.DisplayDialog("Test lab missing",
                "Save Gameplay_TestLab.unity first. The installer copies the working independent NPC from it.", "OK");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var test = EditorSceneManager.OpenScene(testPath, OpenSceneMode.Additive);
        GameObject source = null;
        try
        {
            foreach (var root in test.GetRootGameObjects())
                if (root.name == NpcName) { source = root; break; }
            if (!source)
            {
                EditorUtility.DisplayDialog("Independent NPC missing",
                    "Open Gameplay_TestLab, create the independent Arquivo NPC, and save the test scene first.", "OK");
                return;
            }
            foreach (var root in destination.GetRootGameObjects())
            {
                if (root.name != NpcName) continue;
                EditorUtility.DisplayDialog("Arquivo already present",
                    "Main_Scene already contains an independent Arquivo NPC. Select and move that object instead.", "OK");
                Selection.activeGameObject = root;
                return;
            }

            GameObject copy = Object.Instantiate(source);
            copy.name = NpcName;
            copy.transform.SetParent(null);
            SceneManager.MoveGameObjectToScene(copy, destination);
            copy.SetActive(true);
            // Scene-view-based initial position; the user can adjust to an open floor area.
            Vector3 position = Vector3.zero;
            var view = SceneView.lastActiveSceneView;
            if (view && view.camera)
            {
                position = view.pivot;
                Vector3 forward = view.camera.transform.forward;
                forward.y = 0f;
                if (forward.sqrMagnitude > .01f) position += forward.normalized * 3f;
            }
            RaycastHit hit;
            if (Physics.Raycast(position + Vector3.up * 100f, Vector3.down, out hit,
                250f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                position.y = hit.point.y;
            copy.transform.position = position;
            copy.transform.localScale = Vector3.one;
            // Keep the NPC completely separate from the old player-follow system.
            foreach (var oldCompanion in copy.GetComponentsInChildren<FAHArquivoCompanion>(true))
                Object.DestroyImmediate(oldCompanion);
            foreach (var collider in copy.GetComponentsInChildren<Collider>(true))
                Object.DestroyImmediate(collider);
            foreach (var rb in copy.GetComponentsInChildren<Rigidbody>(true))
                Object.DestroyImmediate(rb);
            foreach (var renderer in copy.GetComponentsInChildren<Renderer>(true))
                renderer.gameObject.layer = 2;
            var patrol = copy.GetComponent<FAHArquivoIndependentPatrol>();
            if (!patrol) patrol = copy.AddComponent<FAHArquivoIndependentPatrol>();
            patrol.PatrolEnabled = false; // Safe first test; enable after confirming placement.
            Undo.RegisterCreatedObjectUndo(copy, "Place independent Arquivo in Main_Scene");
            Selection.activeGameObject = copy;
            EditorSceneManager.MarkSceneDirty(destination);
            EditorUtility.DisplayDialog("Arquivo placed in Main_Scene",
                "Independent Arquivo has been copied from the test scene. Patrol starts OFF for safety. " +
                "Move the NPC to clear, level ground, save Main_Scene, and press Play. " +
                "Then enable Patrol Enabled on the NPC component when ready.", "OK");
        }
        finally
        {
            if (test.IsValid() && test.isLoaded)
                EditorSceneManager.CloseScene(test, true);
        }
    }
}
#endif
