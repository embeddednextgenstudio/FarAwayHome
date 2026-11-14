#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Explicitly targets the selected club Asuna instance. Does not touch the Medical Bay Asuna.
/// </summary>
public sealed class FAHClubAsunaDanceFix : EditorWindow
{
    const string ControllerFolder = "Assets/FarAwayHomeGenerated";
    const string DanceFolder = ControllerFolder + "/ClubDance";
    GameObject dancer;
    AnimationClip danceClip;
    bool forceLoop = true;

    [MenuItem("Tools/Far Away Home/Characters/Fix Club Asuna Dance")]
    static void Open()
    {
        var window = GetWindow<FAHClubAsunaDanceFix>("Club Asuna Dance");
        if (Selection.activeGameObject) window.dancer = Selection.activeGameObject;
    }

    void OnGUI()
    {
        EditorGUILayout.HelpBox(
            "Select the Asuna INSTANCE in the club Hierarchy (not the Project prefab), then assign a compatible dance AnimationClip. " +
            "Creates a separate controller for this character only. Does not alter the Medical Bay Asuna, the source prefab or existing animation clips.",
            MessageType.Info);
        dancer = (GameObject)EditorGUILayout.ObjectField("Club Asuna in scene",dancer,typeof(GameObject),true);
        danceClip = (AnimationClip)EditorGUILayout.ObjectField("Dance animation clip",danceClip,typeof(AnimationClip),false);
        forceLoop = EditorGUILayout.Toggle("Loop dance using transition",forceLoop);
        if (GUILayout.Button("Inspect Animator")) Inspect();
        using(new EditorGUI.DisabledScope(!dancer || !danceClip))
            if(GUILayout.Button("Fix and Start Club Dance")) Apply();
    }

    Animator FindAnimator()
    {
        if (!dancer || !dancer.scene.IsValid())
        {
            EditorUtility.DisplayDialog("Scene instance required",
                "Select the actual Asuna character in the club from the Hierarchy.","OK");
            return null;
        }
        var anim = dancer.GetComponent<Animator>();
        if (!anim) anim = dancer.GetComponentInChildren<Animator>(true);
        if (!anim)
            EditorUtility.DisplayDialog("Animator missing",
                "This character has no Animator component. Check the imported rigged prefab.","OK");
        return anim;
    }

    void Inspect()
    {
        var anim=FindAnimator();
        if (!anim) return;
        string message="Animator: "+anim.gameObject.name+
            "\nEnabled: "+anim.enabled+
            "\nGameObject active: "+anim.gameObject.activeInHierarchy+
            "\nController: "+(anim.runtimeAnimatorController ? anim.runtimeAnimatorController.name : "(none)")+
            "\nAvatar: "+(anim.avatar ? anim.avatar.name : "(none)")+
            "\nAvatar valid: "+(anim.avatar && anim.avatar.isValid)+
            "\nSpeed: "+anim.speed+
            "\nCulling: "+anim.cullingMode+
            "\nRoot motion: "+anim.applyRootMotion+
            "\nSelected clip: "+(danceClip ? danceClip.name : "(none)");
        Debug.Log("[FAH Club Dance] "+message,anim);
        EditorUtility.DisplayDialog("Club Asuna animation diagnostics",message,"OK");
    }

    void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Edit Mode required","Stop Play Mode first.","OK");
            return;
        }
        var anim=FindAnimator();
        if (!anim) return;
        if (danceClip.legacy)
        {
            EditorUtility.DisplayDialog("Legacy animation",
                "Select a non-legacy animation clip compatible with Animator.","OK");
            return;
        }
        if (!anim.avatar || !anim.avatar.isValid)
        {
            EditorUtility.DisplayDialog("Avatar not ready",
                "Asuna needs a valid Avatar in the Animator. Configure the character model's Rig import settings first.","OK");
            return;
        }
        if (anim.avatar.isHuman && !danceClip.humanMotion)
        {
            EditorUtility.DisplayDialog("Rig mismatch",
                "Asuna uses a Humanoid Avatar, but the selected clip is not Humanoid. Choose a compatible Humanoid dance clip.","OK");
            return;
        }
        if (!EditorUtility.DisplayDialog("Apply dance to selected character?",
            "Only the Animator on '"+dancer.name+"' will be changed. Confirm this is the club Asuna, NOT the Medical Bay Asuna.",
            "Apply","Cancel")) return;

        if (!AssetDatabase.IsValidFolder(ControllerFolder))
            AssetDatabase.CreateFolder("Assets","FarAwayHomeGenerated");
        if (!AssetDatabase.IsValidFolder(DanceFolder))
            AssetDatabase.CreateFolder(ControllerFolder,"ClubDance");

        // A distinct asset per Animator avoids changing any other dancer's controller.
        string globalId=GlobalObjectId.GetGlobalObjectIdSlow(anim.gameObject).ToString();
        string safeId=globalId.Replace(':','_').Replace('-','_');
        string path=DanceFolder+"/ClubDance_"+safeId+".controller";
        var controller=AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
        if (!controller) controller=AnimatorController.CreateAnimatorControllerAtPath(path);
        if (!controller || controller.layers.Length==0)
        {
            EditorUtility.DisplayDialog("Controller creation failed","Could not create a dance controller.","OK");
            return;
        }
        var machine=controller.layers[0].stateMachine;
        var state=machine.defaultState;
        if (!state || state.name!="Club Dance")
        {
            state=machine.AddState("Club Dance");
            machine.defaultState=state;
        }
        Undo.RecordObject(state,"Set club dance animation");
        state.motion=danceClip;
        state.speed=1f;
        state.writeDefaultValues=true;
        // For imported non-loop clips, a self transition restarts the dance.
        // No changes are made to the imported AnimationClip or source model.
        var transitions=state.transitions;
        for(int i=transitions.Length-1;i>=0;i--)
            state.RemoveTransition(transitions[i]);
        if(forceLoop)
        {
            var transition=state.AddTransition(state);
            transition.hasExitTime=true;
            transition.exitTime=.98f;
            transition.hasFixedDuration=true;
            transition.duration=.06f;
            transition.canTransitionToSelf=true;
            transition.hasFixedDuration=true;
        }
        Undo.RecordObject(anim,"Enable club dance Animator");
        anim.runtimeAnimatorController=controller;
        anim.enabled=true;
        anim.speed=1f;
        anim.cullingMode=AnimatorCullingMode.AlwaysAnimate;
        anim.applyRootMotion=false;
        EditorUtility.SetDirty(state);
        EditorUtility.SetDirty(controller);
        EditorUtility.SetDirty(anim);
        PrefabUtility.RecordPrefabInstancePropertyModifications(anim);
        EditorSceneManager.MarkSceneDirty(dancer.scene);
        AssetDatabase.SaveAssets();
        Selection.activeGameObject=anim.gameObject;
        EditorUtility.DisplayDialog("Club dance configured",
            "A dedicated controller was assigned to this character. Press Play to test. " +
            "If the Animator state plays but the model stays frozen, inspect the clip's rig compatibility and any other scripts overriding the Animator. Save the scene.","OK");
    }
}
#endif
