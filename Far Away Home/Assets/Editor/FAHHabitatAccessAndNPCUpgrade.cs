#if UNITY_EDITOR
using FarAwayHome.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Upgrades the existing prototype; never edits the special Asuna story NPC.</summary>
public sealed class FAHHabitatAccessAndNPCUpgrade : EditorWindow
{
    const string RootName = "FAH PLAYABLE HABITAT - Prototype";
    GameObject characterPrefab;
    bool replacePlaceholders = true;
    [MenuItem("Tools/Far Away Home/World/Upgrade Habitat Access and NPCs")]
    static void Open() => GetWindow<FAHHabitatAccessAndNPCUpgrade>("Habitat Access + NPCs");
    void OnGUI()
    {
        EditorGUILayout.HelpBox("Open Main_Scene. This tool adds two linked lift pads to the existing habitat. Assign a real character prefab from the Project window to replace primitive NPCs. It will NOT copy the unique Asuna scene NPC.",MessageType.Info);
        characterPrefab=(GameObject)EditorGUILayout.ObjectField("NPC Character Prefab",characterPrefab,typeof(GameObject),false);
        replacePlaceholders=EditorGUILayout.Toggle("Replace primitive NPCs",replacePlaceholders);
        if (GUILayout.Button("Install / Update Lift Pads")) InstallPads();
        using (new EditorGUI.DisabledScope(!characterPrefab))
            if (GUILayout.Button("Replace Habitat NPCs With Prefab")) ReplaceNPCs();
    }
    static GameObject FindRoot()
    {
        var scene=SceneManager.GetActiveScene();
        if (!scene.IsValid() || scene.name!="Main_Scene")
        { EditorUtility.DisplayDialog("Main_Scene required","Open Main_Scene first.","OK"); return null; }
        foreach (var root in scene.GetRootGameObjects()) if (root.name==RootName) return root;
        EditorUtility.DisplayDialog("Habitat missing","Create the prototype habitat first using the existing World menu.","OK");
        return null;
    }
    void InstallPads()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var root=FindRoot();
        if (!root) return;
        Transform lower=root.transform.Find("Habitat Lift - Ground");
        Transform upper=root.transform.Find("Habitat Lift - Upper");
        if (!lower) lower=Pad(root.transform,"Habitat Lift - Ground",new Vector3(1.7f,.08f,-6f));
        if (!upper) upper=Pad(root.transform,"Habitat Lift - Upper",new Vector3(1.7f,3.73f,-6f));
        ConfigurePad(lower,new Vector3(1.7f,.08f,-6f));
        ConfigurePad(upper,new Vector3(1.7f,3.73f,-6f));
        var a=lower.GetComponent<FAHHabitatLiftPortal>();
        if (!a) a=Undo.AddComponent<FAHHabitatLiftPortal>(lower.gameObject);
        var b=upper.GetComponent<FAHHabitatLiftPortal>();
        if (!b) b=Undo.AddComponent<FAHHabitatLiftPortal>(upper.gameObject);
        Undo.RecordObject(a,"Connect habitat lift");
        Undo.RecordObject(b,"Connect habitat lift");
        a.Destination=upper;
        b.Destination=lower;
        a.ActivationRadius=1.6f;
        b.ActivationRadius=1.6f;
        EditorUtility.SetDirty(a);
        EditorUtility.SetDirty(b);
        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject=lower.gameObject;
        EditorUtility.DisplayDialog("Lift access installed",
            "Walk onto the large lift marker on the ground floor to transfer upstairs; walk onto the upstairs marker to return. This is an instant-transfer pad, not a moving elevator. " +
            "The player must use a CharacterController and Camera.main. Save Main_Scene.","OK");
    }
    static Transform Pad(Transform parent,string name,Vector3 pos)
    {
        var obj=new GameObject(name);
        Undo.RegisterCreatedObjectUndo(obj,"Create habitat lift pad");
        obj.transform.SetParent(parent,false);
        obj.transform.localPosition=pos;
        var visual=GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        visual.name="Lift marker - visual only";
        Undo.RegisterCreatedObjectUndo(visual,"Create lift marker");
        visual.transform.SetParent(obj.transform,false);
        visual.transform.localPosition=Vector3.zero;
        visual.transform.localScale=new Vector3(3f,.08f,3f);
        var collider=visual.GetComponent<Collider>();
        if (collider) Undo.DestroyObjectImmediate(collider);
        var renderer=visual.GetComponent<Renderer>();
        // Shared primitive material is kept; no modification to scene/global materials.
        return obj.transform;
    }
    static void ConfigurePad(Transform pad,Vector3 localPosition)
    {
        Undo.RecordObject(pad,"Align habitat lift to floor");
        pad.localPosition=localPosition;
        Transform visual=pad.Find("Lift marker - visual only");
        if (!visual)
        {
            var marker=GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            marker.name="Lift marker - visual only";
            Undo.RegisterCreatedObjectUndo(marker,"Add missing lift marker");
            marker.transform.SetParent(pad,false);
            visual=marker.transform;
        }
        Undo.RecordObject(visual,"Resize habitat lift marker");
        visual.localPosition=Vector3.zero;
        visual.localScale=new Vector3(3f,.08f,3f);
        var collider=visual.GetComponent<Collider>();
        if (collider) Undo.DestroyObjectImmediate(collider);
        EditorUtility.SetDirty(pad);
    }
    void ReplaceNPCs()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var root=FindRoot();
        if (!root) return;
        if (!PrefabUtility.IsPartOfPrefabAsset(characterPrefab))
        {
            EditorUtility.DisplayDialog("Prefab required",
                "Select a complete character prefab asset in the Project window, not a scene instance or FBX model.","OK");
            return;
        }
        string[] names={"Technician","Civilian","Security"};
        Vector3[] positions={new Vector3(-6,0,-4),new Vector3(-5.7f,0,0),new Vector3(1.5f,0,5)};
        for(int i=0;i<names.Length;i++)
        {
            string newName="Habitat "+names[i]+" - Real Character";
            if (root.transform.Find(newName)) continue;
            var npc=(GameObject)PrefabUtility.InstantiatePrefab(characterPrefab,root.scene);
            if (!npc) continue;
            Undo.RegisterCreatedObjectUndo(npc,"Place habitat NPC");
            npc.name=newName;
            npc.transform.SetParent(root.transform,false);
            npc.transform.localPosition=positions[i];
            npc.transform.localRotation=Quaternion.Euler(0,i*95f,0);
            // Do not add MarsAsunaSpecialNpc, or copy the unique medical-bay character.
            // The supplied prefab retains its own animator and existing scripts.
            if (replacePlaceholders)
            {
                string oldName=names[i]+" - ambient NPC";
                var old=root.transform.Find(oldName);
                if (old) Undo.DestroyObjectImmediate(old.gameObject);
            }
        }
        EditorSceneManager.MarkSceneDirty(root.scene);
        EditorUtility.DisplayDialog("Real character NPCs placed",
            "Three prefab instances were added. Inspect their scale, ground alignment, Animator, colliders and any scripts. " +
            "Choose a civilian-safe prefab: this tool does not configure NPC patrol AI or remove combat/companion components from supplied prefabs. Save Main_Scene.","OK");
    }
}
#endif
