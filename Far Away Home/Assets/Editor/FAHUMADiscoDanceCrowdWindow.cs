#if UNITY_EDITOR
using System;
using FarAwayHome.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

/// <summary>Optional, removable UMA dancers inside the existing nightclub.</summary>
public sealed class FAHUMADiscoDanceCrowdWindow : EditorWindow
{
    const string ClubName = "FAH_NeonDisco_Building";
    const string CrowdName = "FAH_UMA_DanceCrowd";
    GameObject maleUmaPrefab;
    GameObject femaleUmaPrefab;
    GameObject clubAsuna;
    RuntimeAnimatorController danceController;
    int dancerCount = 8;
    int seed = 208;
    float spacing = 2.35f;
    bool disableGameplayScripts = true;

    [MenuItem("Tools/Far Away Home/Disco/Create UMA Dance Crowd")]
    static void Open() => GetWindow<FAHUMADiscoDanceCrowdWindow>("UMA Dance Crowd");

    void OnGUI()
    {
        EditorGUILayout.HelpBox(
            "Create a removable dancing crowd in the EXISTING nightclub. Assign one or two UMA character prefab assets. " +
            "Select club Asuna in the Hierarchy to reuse her Animator Controller, or assign a dance controller directly. " +
            "Characters must have a compatible Avatar. This tool never edits Asuna or source prefabs.",MessageType.Info);
        maleUmaPrefab=(GameObject)EditorGUILayout.ObjectField("UMA character prefab A",maleUmaPrefab,typeof(GameObject),false);
        femaleUmaPrefab=(GameObject)EditorGUILayout.ObjectField("UMA character prefab B (optional)",femaleUmaPrefab,typeof(GameObject),false);
        clubAsuna=(GameObject)EditorGUILayout.ObjectField("Club Asuna in scene",clubAsuna,typeof(GameObject),true);
        danceController=(RuntimeAnimatorController)EditorGUILayout.ObjectField("Dance Controller override",danceController,typeof(RuntimeAnimatorController),false);
        dancerCount=EditorGUILayout.IntSlider("Dancers",dancerCount,2,12);
        spacing=EditorGUILayout.Slider("Spacing",spacing,1.8f,3.2f);
        seed=EditorGUILayout.IntField("Layout seed",seed);
        disableGameplayScripts=EditorGUILayout.Toggle("Disable cloned combat / AI scripts",disableGameplayScripts);
        if(GUILayout.Button("Create / Replace UMA Dance Crowd")) Build();
        if(GUILayout.Button("Remove Generated UMA Dance Crowd")) Remove();
    }

    static Transform FindClub()
    {
        var scene=SceneManager.GetActiveScene();
        foreach(var go in scene.GetRootGameObjects())
            if(go.name==ClubName) return go.transform;
        return null;
    }

    static bool ValidPrefab(GameObject prefab)
    {
        return prefab && PrefabUtility.IsPartOfPrefabAsset(prefab);
    }

    RuntimeAnimatorController ResolveController()
    {
        if(danceController) return danceController;
        if(!clubAsuna || !clubAsuna.scene.IsValid()) return null;
        var animator=clubAsuna.GetComponentInChildren<Animator>(true);
        return animator ? animator.runtimeAnimatorController : null;
    }

    void Remove()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode) return;
        var club=FindClub();
        if(!club) return;
        var crowd=club.Find(CrowdName);
        if(!crowd) return;
        if(!EditorUtility.DisplayDialog("Remove generated dancers?",
            "Only "+CrowdName+" will be deleted. Asuna and other nightclub objects are unchanged.","Remove","Cancel")) return;
        Undo.DestroyObjectImmediate(crowd.gameObject);
        EditorSceneManager.MarkSceneDirty(club.gameObject.scene);
    }

    void Build()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)
        { EditorUtility.DisplayDialog("Edit Mode required","Exit Play Mode first.","OK"); return; }
        var club=FindClub();
        if(!club)
        { EditorUtility.DisplayDialog("Club missing","Open the scene with FAH_NeonDisco_Building.","OK"); return; }
        if(!ValidPrefab(maleUmaPrefab) || (femaleUmaPrefab && !ValidPrefab(femaleUmaPrefab)))
        { EditorUtility.DisplayDialog("UMA prefabs required","Choose prefab assets from the Project window, not scene instances.","OK"); return; }
        var controller=ResolveController();
        if(!controller)
        { EditorUtility.DisplayDialog("Dance controller missing",
            "Assign club Asuna (with her dance Animator Controller) or drag a compatible dance Animator Controller into the override field.","OK"); return; }
        if(clubAsuna && clubAsuna.scene.IsValid() && clubAsuna.scene!=club.gameObject.scene)
        { EditorUtility.DisplayDialog("Scene mismatch","Club Asuna must be in the same scene as the nightclub.","OK"); return; }
        if(!EditorUtility.DisplayDialog("Build UMA dancing crowd?",
            "Create "+dancerCount+" UMA characters inside the club, using '"+controller.name+"' for dancing. " +
            "Only the previous "+CrowdName+" group will be replaced. Original Asuna remains untouched.",
            "Build","Cancel")) return;

        var previous=club.Find(CrowdName);
        if(previous) Undo.DestroyObjectImmediate(previous.gameObject);
        var crowd=new GameObject(CrowdName);
        Undo.RegisterCreatedObjectUndo(crowd,"Create UMA dance crowd");
        crowd.transform.SetParent(club,false);
        var rng=new System.Random(seed);
        int created=0;
        for(int i=0;i<dancerCount;i++)
        {
            var prefab=(i%2==0 || !femaleUmaPrefab) ? maleUmaPrefab : femaleUmaPrefab;
            var actor=PrefabUtility.InstantiatePrefab(prefab,club.gameObject.scene) as GameObject;
            if(!actor) continue;
            Undo.RegisterCreatedObjectUndo(actor,"Create UMA dancer");
            actor.name="UMA Club Dancer "+(i+1).ToString("00");
            actor.transform.SetParent(crowd.transform,false);
            int column=i%4, row=i/4;
            float jitterX=((float)rng.NextDouble()-.5f)*.28f;
            float jitterZ=((float)rng.NextDouble()-.5f)*.28f;
            actor.transform.localPosition=new Vector3((column-1.5f)*spacing+jitterX,.08f,
                (row-1f)*spacing+jitterZ);
            actor.transform.localRotation=Quaternion.Euler(0,(float)rng.NextDouble()*360f,0);
            if(disableGameplayScripts) DisableGameplay(actor);
            var animator=actor.GetComponentInChildren<Animator>(true);
            if(animator)
            {
                Undo.RecordObject(animator,"Set UMA dancer animation");
                animator.runtimeAnimatorController=controller;
                animator.enabled=true;
                animator.speed=1f;
                animator.applyRootMotion=false;
                animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
                PrefabUtility.RecordPrefabInstancePropertyModifications(animator);
                if(animator.avatar && animator.avatar.isValid && animator.avatar.isHuman==false)
                    Debug.LogWarning("[FAH UMA Dance] "+actor.name+" has a non-Humanoid Avatar. Verify dance rig compatibility.",actor);
            }
            else
                Debug.LogWarning("[FAH UMA Dance] "+actor.name+" has no Animator yet. UMA must generate a compatible Avatar at runtime.",actor);
            var keeper=Undo.AddComponent<FAHUMADanceAnimatorKeeper>(actor);
            keeper.DanceController=controller;
            created++;
        }
        EditorSceneManager.MarkSceneDirty(club.gameObject.scene);
        Selection.activeGameObject=crowd;
        Debug.Log("[FAH UMA Dance] Created "+created+" dancers. Inspect their positions, generated UMA avatars, controller compatibility and animations in Play Mode; save scene when satisfied.",crowd);
        EditorUtility.DisplayDialog("UMA dancers created",
            "Created "+created+" dancers. Enter Play Mode to check the dance animation. " +
            "If they remain in T-pose, verify UMA Avatar generation and the dance clip's rig compatibility. " +
            "No changes were made to Asuna. Save the scene.","OK");
    }

    static void DisableGameplay(GameObject actor)
    {
        foreach(var behaviour in actor.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if(!behaviour) continue;
            var type=behaviour.GetType();
            string ns=type.Namespace??"";
            string name=type.Name.ToLowerInvariant();
            if(ns.StartsWith("UMA",StringComparison.OrdinalIgnoreCase)) continue;
            if(ns.StartsWith("Unity.FPS",StringComparison.OrdinalIgnoreCase) ||
                name.Contains("enemy") || name.Contains("combat") || name.Contains("weapon") ||
                name.Contains("health") || name.Contains("mission") || name.Contains("companion") ||
                name.Contains("navmesh") || name.EndsWith("ai"))
                behaviour.enabled=false;
        }
        foreach(var agent in actor.GetComponentsInChildren<NavMeshAgent>(true))
            agent.enabled=false;
    }
}
#endif
