#if UNITY_EDITOR
using FarAwayHome.LivingWorld;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

/// <summary>Manual opt-in setup of a removable living-world prototype.</summary>
public sealed class FAHLivingWorldInstaller : EditorWindow
{
    const string GroupName = "FAH_LivingWorld_NPCs";
    GameObject characterPrefabA;
    GameObject characterPrefabB;
    Transform habitat;
    Transform club;
    int count = 8;
    float walkSpeed = 1.7f;
    float spawnRadius = 3f;
    bool addNavMeshAgents = true;

    [MenuItem("Tools/Far Away Home/World/Install Living World NPCs")]
    static void Open() => GetWindow<FAHLivingWorldInstaller>("Living World NPCs");

    void OnGUI()
    {
        EditorGUILayout.HelpBox(
            "Optional NPC routines, social pauses and nighttime destinations. " +
            "Assign one or two character prefab assets and existing scene anchors for the habitat and nightclub. " +
            "Navigation requires a baked walkable NavMesh; this tool does NOT bake or change your terrain. " +
            "Only the generated FAH_LivingWorld_NPCs group is replaced.",MessageType.Info);
        characterPrefabA = (GameObject)EditorGUILayout.ObjectField("Character prefab A",characterPrefabA,typeof(GameObject),false);
        characterPrefabB = (GameObject)EditorGUILayout.ObjectField("Character prefab B (optional)",characterPrefabB,typeof(GameObject),false);
        habitat = (Transform)EditorGUILayout.ObjectField("Habitat / daytime location",habitat,typeof(Transform),true);
        club = (Transform)EditorGUILayout.ObjectField("Nightclub location",club,typeof(Transform),true);
        count = EditorGUILayout.IntSlider("NPC count",count,2,20);
        walkSpeed = EditorGUILayout.Slider("Walk speed",walkSpeed,.5f,3.5f);
        spawnRadius = EditorGUILayout.Slider("Spawn radius",spawnRadius,1f,6f);
        addNavMeshAgents = EditorGUILayout.Toggle("Add NavMeshAgents",addNavMeshAgents);
        if(GUILayout.Button("Build / Replace Living World")) Build();
        if(GUILayout.Button("Remove Generated Living World")) Remove();
    }

    static GameObject Existing()
    {
        foreach(var root in SceneManager.GetActiveScene().GetRootGameObjects())
            if(root.name == GroupName) return root;
        return null;
    }

    void Remove()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode) return;
        var old=Existing();
        if(!old) return;
        if(!EditorUtility.DisplayDialog("Remove living world?",
            "Deletes only the generated "+GroupName+" root. Existing gameplay and NPCs remain.","Remove","Cancel")) return;
        Undo.DestroyObjectImmediate(old);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
    }

    static FAHLivingWorldZone Zone(Transform root,string name,Vector3 worldPosition,
        FAHLivingWorldZone.ZoneKind kind,float radius)
    {
        var go=new GameObject(name);
        Undo.RegisterCreatedObjectUndo(go,"Create living world zone");
        go.transform.SetParent(root,true);
        go.transform.position=worldPosition;
        var zone=Undo.AddComponent<FAHLivingWorldZone>(go);
        zone.Kind=kind;
        zone.Radius=radius;
        return zone;
    }

    void Build()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)
        { EditorUtility.DisplayDialog("Edit Mode only","Stop Play Mode first.","OK"); return; }
        if(!characterPrefabA || !PrefabUtility.IsPartOfPrefabAsset(characterPrefabA) ||
            (characterPrefabB && !PrefabUtility.IsPartOfPrefabAsset(characterPrefabB)))
        { EditorUtility.DisplayDialog("Prefabs required","Select character prefab assets from the Project window.","OK"); return; }
        if(!habitat || !club || !habitat.gameObject.scene.IsValid() || !club.gameObject.scene.IsValid() ||
            habitat.gameObject.scene != SceneManager.GetActiveScene() ||
            club.gameObject.scene != SceneManager.GetActiveScene())
        { EditorUtility.DisplayDialog("Locations required",
            "Assign existing habitat and nightclub scene objects from the active scene.","OK"); return; }
        if(!EditorUtility.DisplayDialog("Create living world?",
            "Create "+count+" new NPCs and their own route zones. Existing NPCs, club dancers, buildings, " +
            "player and vehicles will not be modified. A baked NavMesh is required for walking.","Create","Cancel")) return;

        var previous=Existing();
        if(previous) Undo.DestroyObjectImmediate(previous);
        var root=new GameObject(GroupName);
        SceneManager.MoveGameObjectToScene(root,SceneManager.GetActiveScene());
        Undo.RegisterCreatedObjectUndo(root,"Create living world");
        var clock=Undo.AddComponent<FAHLivingWorldClock>(root);
        clock.StartingHour=12f;
        var zones=new FAHLivingWorldZone[5];
        zones[0]=Zone(root.transform,"Habitat - Day",habitat.position+habitat.right*3f,
            FAHLivingWorldZone.ZoneKind.Daytime,2.5f);
        zones[1]=Zone(root.transform,"Habitat - Home",habitat.position-habitat.right*3f,
            FAHLivingWorldZone.ZoneKind.Home,2.5f);
        zones[2]=Zone(root.transform,"Public Social Space",(habitat.position+club.position)*.5f,
            FAHLivingWorldZone.ZoneKind.Social,2.8f);
        zones[3]=Zone(root.transform,"Club Entrance - Night",club.position-club.forward*5f,
            FAHLivingWorldZone.ZoneKind.Nightlife,2.2f);
        zones[4]=Zone(root.transform,"Club Dance Area - Night",club.position+club.forward*1.5f,
            FAHLivingWorldZone.ZoneKind.Nightlife,3.5f);

        for(int i=0;i<count;i++)
        {
            var prefab=(i%2==0 || !characterPrefabB) ? characterPrefabA : characterPrefabB;
            var npc=PrefabUtility.InstantiatePrefab(prefab,SceneManager.GetActiveScene()) as GameObject;
            if(!npc) continue;
            Undo.RegisterCreatedObjectUndo(npc,"Create living world NPC");
            npc.name="Living NPC "+(i+1).ToString("00");
            npc.transform.SetParent(root.transform,true);
            Vector3 around=habitat.position + new Vector3(
                Mathf.Cos(i*2.39996f)*spawnRadius,0f,Mathf.Sin(i*2.39996f)*spawnRadius);
            NavMeshHit hit;
            if(NavMesh.SamplePosition(around,out hit,3f,NavMesh.AllAreas))
                npc.transform.position=hit.position;
            else npc.transform.position=around;
            npc.transform.rotation=Quaternion.Euler(0,i*73f,0);
            DisableConflictingGameplay(npc);
            var nav=npc.GetComponent<NavMeshAgent>();
            if(addNavMeshAgents && !nav) nav=Undo.AddComponent<NavMeshAgent>(npc);
            if(nav)
            {
                nav.speed=walkSpeed;
                nav.angularSpeed=240f;
                nav.acceleration=6f;
                nav.stoppingDistance=1f;
                nav.radius=.3f;
            }
            var brain=Undo.AddComponent<FAHLivingWorldAgent>(npc);
            brain.Clock=clock;
            brain.Zones=zones;
            brain.WalkSpeed=walkSpeed;
        }
        Selection.activeGameObject=root;
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Debug.Log("[FAH Living World] NPC prototype created. Bake a NavMesh, adjust route markers onto walkable ground, " +
            "assign walking/social animation parameters if available, then test in Play Mode. Save scene after review.",root);
        EditorUtility.DisplayDialog("Living World installed",
            "Created NPCs and route zones. For walking, bake a NavMesh covering the habitat, public area and club. " +
            "Move the generated zone markers onto walkable ground as needed. " +
            "NPCs with incompatible prefab scripts or rigs may need manual adjustments. " +
            "The optional clock is independent of your sky and game time. Save the scene after testing.","OK");
    }

    static void DisableConflictingGameplay(GameObject npc)
    {
        foreach(var behaviour in npc.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if(!behaviour) continue;
            var type=behaviour.GetType();
            var ns=type.Namespace??"";
            var n=type.Name.ToLowerInvariant();
            if(ns.StartsWith("UMA",System.StringComparison.OrdinalIgnoreCase)) continue;
            if(ns.StartsWith("Unity.FPS",System.StringComparison.OrdinalIgnoreCase) ||
                n.Contains("enemy") || n.Contains("weapon") || n.Contains("combat") ||
                n.Contains("mission") || n.Contains("health") || n.Contains("companion") ||
                n.Contains("navmesh") || n.EndsWith("ai"))
                behaviour.enabled=false;
        }
    }
}
#endif
