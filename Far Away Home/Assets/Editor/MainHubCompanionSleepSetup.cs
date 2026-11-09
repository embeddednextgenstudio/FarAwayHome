#if UNITY_EDITOR
using FarAwayHome.Gameplay;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class MainHubCompanionSleepSetup
{
    [MenuItem("Tools/Far Away Home/Configure Companion Bed Sleep")]
    public static void Configure()
    {
        GameObject companion = GameObject.Find("MainHub_FemaleSoldier_Companion");
        if (companion == null)
        {
            Debug.LogError("Open the Main Hub scene containing MainHub_FemaleSoldier_Companion first.");
            return;
        }

        CompanionBedSleep sleep = companion.GetComponent<CompanionBedSleep>();
        if (sleep == null) sleep = Undo.AddComponent<CompanionBedSleep>(companion);
        Animator animator = companion.GetComponent<Animator>();
        if (animator == null || animator.runtimeAnimatorController == null)
        {
            Debug.LogError("Companion has no Animator Controller.", companion);
            return;
        }

        AnimationClip clip = sleep.SleepingIdleClip;
        if (clip == null)
        {
            string[] ids = AssetDatabase.FindAssets("Sleeping Idle t:AnimationClip", new[] { "Assets/civilian_girl" });
            foreach (string id in ids)
            {
                AnimationClip candidate = AssetDatabase.LoadAssetAtPath<AnimationClip>(AssetDatabase.GUIDToAssetPath(id));
                if (candidate != null && candidate.name == "Sleeping Idle")
                {
                    clip = candidate;
                    break;
                }
            }
        }
        if (clip == null)
        {
            Debug.LogError("Sleeping Idle clip not found. Assign it to CompanionBedSleep in the Inspector first.", companion);
            return;
        }
        sleep.SleepingIdleClip = clip;
        sleep.SleepingStateName = "Sleeping Idle";

        // Never modify the shared Starter Assets controller: give this companion its own copy.
        string folder = "Assets/FPS/Animations";
        if (!AssetDatabase.IsValidFolder(folder))
            AssetDatabase.CreateFolder("Assets/FPS", "Animations");
        string path = folder + "/MainHubCompanionSleeping.controller";
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
        if (controller == null)
        {
            AnimatorController source = animator.runtimeAnimatorController as AnimatorController;
            if (source == null)
            {
                Debug.LogError("Expected an AnimatorController. Override controllers need manual setup.", companion);
                return;
            }
            if (!AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(source), path))
            {
                Debug.LogError("Could not create companion-specific Animator Controller.", companion);
                return;
            }
            controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
        }

        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        AnimatorState state = null;
        foreach (ChildAnimatorState child in machine.states)
            if (child.state.name == "Sleeping Idle") state = child.state;
        if (state == null) state = machine.AddState("Sleeping Idle");
        state.motion = clip;
        state.writeDefaultValues = true;
        EditorUtility.SetDirty(controller);

        Undo.RecordObject(animator, "Assign companion sleeping controller");
        animator.runtimeAnimatorController = controller;
        EditorUtility.SetDirty(animator);
        PrefabUtility.RecordPrefabInstancePropertyModifications(animator);
        EditorUtility.SetDirty(sleep);
        PrefabUtility.RecordPrefabInstancePropertyModifications(sleep);

        GameObject bed = GameObject.Find("bed");
        if (bed == null) bed = GameObject.Find("Bed");
        if (bed != null)
        {
            Transform point = bed.transform.Find("SleepPoint");
            if (point == null)
            {
                GameObject marker = new GameObject("SleepPoint");
                Undo.RegisterCreatedObjectUndo(marker, "Create bed sleep point");
                point = marker.transform;
                point.SetParent(bed.transform, false);
                // The marker starts at the bed pivot. Move it onto the mattress in Scene view.
            }
            sleep.SleepPoint = point;
            EditorUtility.SetDirty(sleep);
            PrefabUtility.RecordPrefabInstancePropertyModifications(sleep);
        }

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(companion.scene);
        Selection.activeGameObject = companion;
        Debug.Log("Companion sleeping Animator state configured. Move bed/SleepPoint onto the mattress, save the scene, then test Play Mode.", companion);
    }
}
#endif
