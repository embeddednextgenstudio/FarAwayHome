using UnityEditor;
using UnityEngine;
using System;

// Manual scene-NPC cloning for the nightclub. Original NPCs remain untouched.
public sealed class FAHDiscoIdleCrowdWindow : EditorWindow
{
    const string ClubName = "FAH_NeonDisco_Building";
    GameObject maleSource, femaleSource;
    int count = 8;
    float spacing = 2.1f;
    bool disableGameplayScripts = true;

    [MenuItem("Tools/Far Away Home/Disco/Add Idle NPC Crowd")]
    static void Open() { GetWindow<FAHDiscoIdleCrowdWindow>("Disco Idle Crowd"); }

    void OnGUI()
    {
        EditorGUILayout.HelpBox("Drag existing NPCs from the Hierarchy, not the Project window. This duplicates their current avatar/Animator setup; it does not install dance animations. Preview only; inspect clones before saving.", MessageType.Info);
        maleSource = (GameObject)EditorGUILayout.ObjectField("Male NPC in Scene", maleSource, typeof(GameObject), true);
        femaleSource = (GameObject)EditorGUILayout.ObjectField("Female NPC in Scene", femaleSource, typeof(GameObject), true);
        count = EditorGUILayout.IntSlider("Total NPCs", count, 2, 12);
        spacing = EditorGUILayout.Slider("Spacing", spacing, 1.6f, 3f);
        disableGameplayScripts = EditorGUILayout.Toggle("Disable Clone Gameplay Scripts", disableGameplayScripts);
        if (GUILayout.Button("Add Idle NPCs")) Add();
        if (GUILayout.Button("Remove Idle NPCs")) Remove();
    }

    static Transform Club()
    {
        foreach (var root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
            if (root.name == ClubName) return root.transform;
        return null;
    }

    static Transform Crowd(Transform club)
    {
        return club ? club.Find("FAH_Disco_IdleCrowd") : null;
    }

    void Remove()
    {
        var crowd = Crowd(Club());
        if (crowd) Undo.DestroyObjectImmediate(crowd.gameObject);
    }

    void Add()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { EditorUtility.DisplayDialog("Edit Mode", "Exit Play Mode first.", "OK"); return; }
        var club = Club();
        if (!club || !maleSource || !femaleSource) { EditorUtility.DisplayDialog("Missing references", "Build the nightclub first and assign both existing scene NPCs.", "OK"); return; }
        if (maleSource.scene != club.gameObject.scene || femaleSource.scene != club.gameObject.scene)
        { EditorUtility.DisplayDialog("Scene mismatch", "Both NPC sources must be in the same scene as the nightclub.", "OK"); return; }
        if (maleSource.transform == club || femaleSource.transform == club || maleSource.transform.IsChildOf(club) || femaleSource.transform.IsChildOf(club))
        { EditorUtility.DisplayDialog("Invalid source", "Choose existing NPCs outside the nightclub.", "OK"); return; }
        if (!EditorUtility.DisplayDialog("Create idle crowd?", "Creates duplicates of the selected NPCs. Does not change the original characters. Any previous generated idle crowd will be replaced.", "Create", "Cancel")) return;
        Remove();
        var root = new GameObject("FAH_Disco_IdleCrowd");
        Undo.RegisterCreatedObjectUndo(root, "Create disco crowd");
        root.transform.SetParent(club, false);
        for (int i = 0; i < count; i++)
        {
            var source = i % 2 == 0 ? maleSource : femaleSource;
            var actor = Instantiate(source);
            Undo.RegisterCreatedObjectUndo(actor, "Create idle NPC");
            actor.name = "Disco_Idle_" + (i + 1);
            actor.transform.SetParent(root.transform, false);
            int col = i % 4, row = i / 4;
            actor.transform.localPosition = new Vector3((col - 1.5f) * spacing, 0f, -2.5f + row * spacing);
            actor.transform.localRotation = Quaternion.Euler(0, 180f + i * 37f, 0);
            if (disableGameplayScripts)
            {
                foreach (var behaviour in actor.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (!behaviour) continue;
                    var type = behaviour.GetType();
                    string ns = type.Namespace ?? "";
                    string n = type.Name.ToLowerInvariant();
                    // Preserve UMA avatar generation and appearance components.
                    if (ns.StartsWith("UMA", StringComparison.OrdinalIgnoreCase)) continue;
                    // Disable gameplay scripts on duplicates; source NPCs are unchanged.
                    if (ns.StartsWith("Unity.FPS", StringComparison.OrdinalIgnoreCase) ||
                        n.Contains("enemy") || n.Contains("combat") || n.Contains("weapon") ||
                        n.Contains("health") || n.Contains("mission") || n.Contains("companion") ||
                        n.Contains("ai") || n.Contains("navmesh"))
                        behaviour.enabled = false;
                }
                foreach (var agent in actor.GetComponentsInChildren<UnityEngine.AI.NavMeshAgent>(true))
                    agent.enabled = false;
            }
        }
        Selection.activeGameObject = root;
        Debug.Log("[FAH Disco] Idle NPC clones added. Check UMA rendering, idle Animator, and unintended gameplay behaviours before saving.", root);
    }
}
