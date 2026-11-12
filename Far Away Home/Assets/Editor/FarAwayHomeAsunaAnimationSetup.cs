#if UNITY_EDITOR
using FarAwayHome.Gameplay;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Assigns a user-selected idle clip to the already placed Asuna instance.</summary>
public sealed class FarAwayHomeAsunaAnimationSetup : EditorWindow
{
    const string NpcName = "FAH Asuna - Special NPC";
    const string Folder = "Assets/FarAwayHomeGenerated";
    const string AnimFolder = Folder + "/Asuna";
    const string ControllerPath = AnimFolder + "/Asuna Medical Bay Idle.controller";

    AnimationClip idleClip;

    [MenuItem("Tools/Far Away Home/Characters/Set Up Asuna Idle Animation")]
    static void ShowWindow()
    {
        GetWindow<FarAwayHomeAsunaAnimationSetup>("Asuna Animation");
    }

    void OnGUI()
    {
        EditorGUILayout.LabelField("Asuna — Medical Bay Idle", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Select a compatible idle AnimationClip from the imported character/animation package. " +
            "This creates a separate idle-only controller and assigns it to Asuna's scene instance. " +
            "It does not modify the original prefab or other NPCs.", MessageType.Info);
        idleClip = (AnimationClip)EditorGUILayout.ObjectField("Idle Animation Clip", idleClip, typeof(AnimationClip), false);
        if (GUILayout.Button("Select Placed Asuna"))
        {
            MarsAsunaSpecialNpc npc = FindPlacedAsuna();
            if (npc != null) Selection.activeGameObject = npc.gameObject;
            else Debug.LogWarning("Asuna not found. Place her in the Medical Bay first.");
        }
        using (new EditorGUI.DisabledScope(idleClip == null))
        {
            if (GUILayout.Button("Apply Idle Animation", GUILayout.Height(32))) Apply();
        }
    }

    static MarsAsunaSpecialNpc FindPlacedAsuna()
    {
        MarsAsunaSpecialNpc[] npcs = Object.FindObjectsByType<MarsAsunaSpecialNpc>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (MarsAsunaSpecialNpc npc in npcs)
            if (npc.gameObject.name == NpcName && npc.gameObject.scene.IsValid())
                return npc;
        return null;
    }

    void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Asuna", "Exit Play Mode before editing animations.", "OK");
            return;
        }
        MarsAsunaSpecialNpc npc = FindPlacedAsuna();
        if (npc == null)
        {
            EditorUtility.DisplayDialog("Asuna", "Place Asuna in the Medical Bay first.", "OK");
            return;
        }
        Animator animator = npc.GetComponentInChildren<Animator>(true);
        if (animator == null)
        {
            EditorUtility.DisplayDialog("Asuna",
                "No Animator found on Asuna or her children. Check that you imported a rigged character prefab.", "OK");
            return;
        }
        if (animator.avatar == null || !animator.avatar.isValid)
        {
            EditorUtility.DisplayDialog("Asuna",
                "Asuna's Animator has no valid Avatar. Configure her model's Rig import settings first.", "OK");
            return;
        }
        if (idleClip == null || idleClip.legacy)
        {
            EditorUtility.DisplayDialog("Asuna", "Choose a non-legacy AnimationClip.", "OK");
            return;
        }
        if (animator.avatar.isHuman && !idleClip.humanMotion)
        {
            if (!EditorUtility.DisplayDialog("Animation rig mismatch",
                "Asuna has a Humanoid Avatar but this clip is not Humanoid. It may not animate her correctly. Continue?",
                "Continue", "Cancel")) return;
        }

        if (!AssetDatabase.IsValidFolder(Folder))
            AssetDatabase.CreateFolder("Assets", "FarAwayHomeGenerated");
        if (!AssetDatabase.IsValidFolder(AnimFolder))
            AssetDatabase.CreateFolder(Folder, "Asuna");

        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (controller == null)
            controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        if (controller == null)
        {
            Debug.LogError("Unable to create Asuna Animator Controller at " + ControllerPath);
            return;
        }

        Undo.RecordObject(controller, "Set Asuna idle clip");
        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        AnimatorState state = machine.defaultState;
        if (state == null)
        {
            state = machine.AddState("Asuna Idle");
            machine.defaultState = state;
        }
        Undo.RecordObject(state, "Set Asuna idle motion");
        state.name = "Asuna Idle";
        state.motion = idleClip;
        state.writeDefaultValues = true;
        EditorUtility.SetDirty(state);
        EditorUtility.SetDirty(controller);

        Undo.RecordObject(animator, "Assign Asuna idle controller");
        animator.runtimeAnimatorController = controller;
        animator.applyRootMotion = false; // Keep her at her Medical Bay station.
        PrefabUtility.RecordPrefabInstancePropertyModifications(animator);
        EditorSceneManager.MarkSceneDirty(npc.gameObject.scene);
        AssetDatabase.SaveAssets();
        Selection.activeGameObject = npc.gameObject;
        Debug.Log("Asuna idle animation assigned. Enter Play Mode to verify the clip and rig compatibility.", npc);
        EditorUtility.DisplayDialog("Asuna animation ready",
            "Assigned the selected idle clip to Asuna's scene instance. " +
            "Save the scene and test in Play Mode. If she stays in a T-pose, verify the clip and Avatar rig settings.", "OK");
    }
}
#endif
