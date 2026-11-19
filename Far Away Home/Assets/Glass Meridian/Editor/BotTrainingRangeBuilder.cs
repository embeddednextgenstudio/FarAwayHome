using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
using UnityEditor;
using UnityEditor.SceneManagement;
using FarAwayHome.Gameplay;

internal static class BotTrainingRangeBuilder
{
    const string Folder="Assets/Audio/Dialogue/Rosey/Gameplay100/";
    [MenuItem("Tools/Far Away Home/World/Build Ally Bot Training Range")]
    static void Build()
    {
        if(EditorApplication.isPlaying)return;
        if(GameObject.Find("Ally Bot Training Range")){Debug.Log("Training range already exists; left unchanged.");return;}
        Vector3 origin=new Vector3(1350,-6.15f,-240);
        var hits=Physics.RaycastAll(origin+Vector3.up*100,Vector3.down,150);
        foreach(var hit in hits.OrderBy(h=>h.distance))if(hit.normal.y>.8f && hit.point.y<origin.y+2){origin.y=hit.point.y+.04f;break;}
        var root=new GameObject("Ally Bot Training Range");Undo.RegisterCreatedObjectUndo(root,"Build ally training range");root.transform.position=origin;
        Material Make(string name,Color color,float metal=0){var m=new Material(Shader.Find("Universal Render Pipeline/Lit")){name=name,color=color};m.SetFloat("_Metallic",metal);m.SetFloat("_Smoothness",.3f);AssetDatabase.CreateAsset(m,Folder+name+".mat");return m;}
        var steel=Make("Training graphite",new Color(.08f,.11f,.14f),.5f);var floor=Make("Training deck",new Color(.19f,.22f,.23f));var amber=Make("Training safety amber",new Color(.95f,.55f,.08f));
        GameObject Box(string name,Vector3 pos,Vector3 size,Material mat){var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;go.transform.SetParent(root.transform,false);go.transform.localPosition=pos;go.transform.localScale=size;go.GetComponent<Renderer>().sharedMaterial=mat;return go;}
        Box("Practice deck",new Vector3(0,-.2f,0),new Vector3(30,.4f,36),floor);
        Box("Backstop",new Vector3(0,3,17.8f),new Vector3(30,6,.5f),steel);
        Box("West safety wall",new Vector3(-14.8f,2,0),new Vector3(.5f,4,36),steel);
        Box("East safety wall",new Vector3(14.8f,2,0),new Vector3(.5f,4,36),steel);
        Box("Entrance apron",new Vector3(0,-.2f,-22),new Vector3(16,.4f,8),floor);
        for(int i=0;i<3;i++){Box("Lane divider",new Vector3((i-1)*8, .015f,3),new Vector3(.12f,.025f,22),amber);Box("Firing cover",new Vector3((i-1)*8, .55f,-5),new Vector3(3.5f,1.1f,.6f),steel);}
        var panel=Box("Practice console",new Vector3(8,.8f,-15),new Vector3(1.2f,1.6f,.6f),steel);
        var title=new GameObject("Training sign");title.transform.SetParent(root.transform,false);title.transform.localPosition=new Vector3(0,4,17.45f);title.transform.localRotation=Quaternion.Euler(0,180,0);
        var label=title.AddComponent<TextMesh>();label.text="MERIDIAN · BOT TRAINING\nPLAYER + ALLIES  /  PRACTICE DRONES";label.anchor=TextAnchor.MiddleCenter;label.alignment=TextAlignment.Center;label.fontSize=64;label.characterSize=.055f;label.color=new Color(.95f,.65f,.2f);
        var target=PrefabUtility.LoadPrefabContents("Assets/FPS/Prefabs/Enemies/Enemy_HoverBot.prefab");
        GameObject targetPrefab;
        try
        {
            foreach(var script in target.GetComponentsInChildren<MonoBehaviour>(true))if(!(script is Unity.FPS.Game.Health)&&!(script is Unity.FPS.Game.Actor)&&!(script is Unity.FPS.Game.Damageable))script.enabled=false;
            foreach(var agent in target.GetComponentsInChildren<NavMeshAgent>(true))agent.enabled=false;
            foreach(var source in target.GetComponentsInChildren<AudioSource>(true))source.playOnAwake=false;
            targetPrefab=PrefabUtility.SaveAsPrefabAsset(target,Folder+"Training Drone.prefab");
        }
        finally{PrefabUtility.UnloadPrefabContents(target);}
        var range=root.AddComponent<BotTrainingRange>();range.Console=panel.transform;range.TargetPrefab=targetPrefab;
        range.PracticeWeapon=AssetDatabase.LoadAssetAtPath<Unity.FPS.Game.WeaponController>("Assets/FPS/Prefabs/Weapons/Weapon_Blaster 1.prefab");
        range.Lanes=new Transform[3];for(int i=0;i<3;i++){var lane=new GameObject("Drone lane "+(i+1)).transform;lane.SetParent(root.transform,false);lane.localPosition=new Vector3((i-1)*8,1.2f,8+i*2);range.Lanes[i]=lane;}
        var sources=new List<NavMeshBuildSource>();foreach(var box in root.GetComponentsInChildren<BoxCollider>())sources.Add(new NavMeshBuildSource{shape=NavMeshBuildSourceShape.Box,transform=box.transform.localToWorldMatrix,size=box.size,area=0});
        var settings=NavMesh.GetSettingsByID(0);settings.overrideVoxelSize=true;settings.voxelSize=.15f;
        var data=NavMeshBuilder.BuildNavMeshData(settings,sources,new Bounds(origin,new Vector3(36,15,60)),Vector3.zero,Quaternion.identity);
        if(data){AssetDatabase.CreateAsset(data,Folder+"Training range navigation.asset");range.Navigation=data;}
        foreach(var terminal in Object.FindObjectsByType<FieldTerminal>(FindObjectsInactive.Include))
        {Undo.RecordObject(terminal,"Add training range map location");var locations=(terminal.Locations??new FieldTerminal.Location[0]).ToList();locations.Add(new FieldTerminal.Location{Name="Ally Bot Training Range",Point=panel.transform});terminal.Locations=locations.ToArray();EditorUtility.SetDirty(terminal);}
        EditorSceneManager.MarkSceneDirty(root.scene);AssetDatabase.SaveAssets();EditorSceneManager.SaveOpenScenes();Debug.Log("Bot training range built at "+origin+". Map waypoint added. T / Y at console.");
    }
}
