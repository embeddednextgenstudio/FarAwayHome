using System.Linq;
using FarAwayHome.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

internal static class CityDanceHologramBuilder
{
    [MenuItem("Tools/Far Away Home/World/Install City Dance Holograms")]
    static void Install()
    {
        if(EditorApplication.isPlaying||SceneManager.GetActiveScene().path!="Assets/Main_Scene.unity")return;
        var home=GameObject.Find("FAH_ReadyMade_PlayerHome");
        var second=GameObject.Find("Glass Meridian Player Home");
        var terminal=home.GetComponentInChildren<HomeCompanionComputer>();
        var preset=terminal.Models.First(m=>!m.Uma&&m.Model&&m.Wardrobe&&m.Hair);
        var profile=AssetDatabase.FindAssets("t:FAHClubDanceProfile")
            .Select(g=>AssetDatabase.LoadAssetAtPath<FAHClubDanceProfile>(AssetDatabase.GUIDToAssetPath(g)))
            .FirstOrDefault(p=>p.Dances.Count(e=>FAHClubDanceProfile.IsCompatible(e.Clip))>1);
        var shader=Shader.Find("Far Away Home/City Hologram");
        if(!profile||!shader){Debug.LogError("Dance profile or hologram shader unavailable.");return;}
        if(GameObject.Find("City dance projections"))return;
        var root=new GameObject("City dance projections");Undo.RegisterCreatedObjectUndo(root,"Install dancing holograms");
        var terrain=GameObject.Find("Mars Hills and Mountain Ring").GetComponent<MeshCollider>();
        terrain.Raycast(new Ray(new Vector3(-52,30,-85),Vector3.down),out var hit,70);
        Create(root.transform,"Original city public hologram",new Vector3(-52,hit.point.y,-85),3,preset,profile,shader);
        var sector=GameObject.Find("Glass Meridian World Sector").transform;
        Create(sector,"Meridian public hologram",sector.TransformPoint(new Vector3(-12,.16f,-18)),3,preset,profile,shader);
        Create(home.transform,"Home living room hologram",home.transform.TransformPoint(new Vector3(18.4f,0,4.6f)),1,preset,profile,shader);
        Create(second.transform,"Meridian living room hologram",second.transform.TransformPoint(new Vector3(18.4f,0,4.6f)),1,preset,profile,shader);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
    }

    static void Create(Transform parent,string name,Vector3 at,float scale,
        HomeCompanionComputer.ModelPreset model,FAHClubDanceProfile dances,Shader shader)
    {
        var go=new GameObject(name);go.transform.SetParent(parent,true);go.transform.position=at;
        Undo.RegisterCreatedObjectUndo(go,"Install hologram");
        var pad=GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        pad.name="Projection pedestal";pad.transform.SetParent(go.transform,false);
        pad.transform.localPosition=Vector3.up*.14f;
        pad.transform.localScale=new Vector3(scale==1?.80f:2.1f,.14f,scale==1?.80f:2.1f);
        pad.GetComponent<MeshRenderer>().sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/Glass Meridian/Blue steel.mat");
        var origin=new GameObject("Dance projection").transform;origin.SetParent(go.transform,false);origin.localPosition=Vector3.up*.29f;
        var holo=origin.gameObject.AddComponent<CityDanceHologram>();
        holo.Model=model;holo.Dances=dances;holo.ProjectionShader=shader;holo.Scale=scale;holo.Seed=(int)(at.x+at.z);
    }
}
