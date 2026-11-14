#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Creates an independent, stationary Arquivo NPC. Never links it to the FPS player.</summary>
public static class FAHArquivoIndependentNPCInstaller
{
    const string NPCName = "Arquivo - Independent NPC";
    const string OldModelName = "Arquivo Model (check scale and orientation)";
    const string NewModelName = "Arquivo ORIGINAL Robot Dog";

    [MenuItem("Tools/Far Away Home/Test Lab/Create Independent Arquivo NPC")]
    public static void CreateNPC()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Stop Play Mode", "Stop Play Mode before creating the NPC.", "OK");
            return;
        }
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded || !scene.name.Contains("TestLab"))
        {
            EditorUtility.DisplayDialog("Test scene only", "Open Gameplay_TestLab first.", "OK");
            return;
        }

        // Explicitly isolate all old Arquivo companion objects, including nested copies.
        foreach (var root in scene.GetRootGameObjects())
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t.name != "Arquivo Companion") continue;
            Undo.RecordObject(t.gameObject, "Disable old Arquivo companion");
            t.gameObject.SetActive(false);
        }

        GameObject npc = null;
        foreach (var root in scene.GetRootGameObjects())
            if (root.name == NPCName) npc = root;
        if (!npc)
        {
            npc = new GameObject(NPCName);
            Undo.RegisterCreatedObjectUndo(npc, "Create independent Arquivo NPC");
        }
        npc.SetActive(true);
        // Do not parent to the player, camera, test-lab root, or old companion.
        npc.transform.SetParent(null);
        npc.transform.localScale = Vector3.one;
        npc.transform.rotation = Quaternion.identity;

        // Place by Scene view rather than the player transform; do not touch player state.
        Vector3 position = Vector3.zero;
        var sceneView = SceneView.lastActiveSceneView;
        if (sceneView && sceneView.camera)
        {
            Vector3 forward = sceneView.camera.transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < .01f) forward = Vector3.forward;
            position = sceneView.pivot + forward.normalized * 4f;
        }
        // Use a downward world ray to find walkable geometry when available.
        RaycastHit hit;
        if (Physics.Raycast(position + Vector3.up * 80f, Vector3.down, out hit, 200f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            position.y = hit.point.y;
        npc.transform.position = position;

        // Copy only the already-generated original model, not the imported FBX or AI.
        GameObject source = null;
        foreach (var root in scene.GetRootGameObjects())
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == NewModelName) { source = t.gameObject; break; }
        if (!source)
        {
            EditorUtility.DisplayDialog("Original model missing",
                "Run 'Replace Arquivo With Original Robot Dog' once first, then return here. " +
                "The old companion will stay disabled.", "OK");
            return;
        }
        // Avoid creating duplicate visuals when re-running the command.
        for (int i = npc.transform.childCount - 1; i >= 0; i--)
            Undo.DestroyObjectImmediate(npc.transform.GetChild(i).gameObject);
        var visual = Object.Instantiate(source, npc.transform);
        visual.name = "Arquivo NPC Visual - Original";
        visual.SetActive(true);
        visual.transform.localPosition = Vector3.zero;
        visual.transform.localRotation = Quaternion.identity;
        visual.transform.localScale = Vector3.one;
        foreach (var t in visual.GetComponentsInChildren<Transform>(true))
            t.gameObject.layer = 2; // Ignore Raycast
        foreach (var collider in visual.GetComponentsInChildren<Collider>(true))
            Object.DestroyImmediate(collider);
        foreach (var rb in visual.GetComponentsInChildren<Rigidbody>(true))
            Object.DestroyImmediate(rb);
        foreach (var ai in npc.GetComponentsInChildren<FAHArquivoCompanion>(true))
            Object.DestroyImmediate(ai);
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = npc;
        SceneView.FrameLastActiveSceneView();
        EditorUtility.DisplayDialog("Independent NPC created",
            "Arquivo is now a separate, stationary world NPC. Old companion disabled. " +
            "No player/camera references, AI scripts, colliders or rigidbodies. " +
            "Move the NPC root to a clear floor location before pressing Play.", "OK");
    }
}
#endif
