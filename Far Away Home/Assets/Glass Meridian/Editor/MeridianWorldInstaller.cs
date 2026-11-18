using System.Collections.Generic;
using System.Linq;
using FarAwayHome.Gameplay;
using FarAwayHome.World;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

internal static class MeridianWorldInstaller
{
    const string Main="Assets/Main_Scene.unity";
    const string Standalone="Assets/Glass Meridian/Glass Meridian.unity";
    const string Folder="Assets/Glass Meridian/World Integration";
    const string PrefabPath=Folder+"/Glass Meridian World Sector.prefab";
    static readonly Vector3 CityCenter=new(1040,-6,0);
    const float EastEdge=1420;

    [MenuItem("Tools/Far Away Home/World/Integrate Glass Meridian into Main Scene")]
    static void Install()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)return;
        var current=SceneManager.GetActiveScene();
        if(current.isDirty||SceneManager.sceneCount!=1)
        {Debug.LogError("Save the open scene and close other scene tabs before integrating the cities.");return;}
        if(!AssetDatabase.IsValidFolder(Folder))AssetDatabase.CreateFolder("Assets/Glass Meridian","World Integration");
        var sector=AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if(!sector)
        {
            var source=current.path==Standalone?current:EditorSceneManager.OpenScene(Standalone,OpenSceneMode.Additive);
            sector=CreateSector(source);
            if(source!=current)EditorSceneManager.CloseScene(source,true);
            if(!sector){Debug.LogError("Glass Meridian sector packaging failed.");return;}
        }
        var scene=current.path==Main?current:EditorSceneManager.OpenScene(Main,OpenSceneMode.Single);
        if(scene.GetRootGameObjects().Any(o=>o.name=="Glass Meridian Integration"))return;
        var land=scene.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<MeshCollider>())
            .FirstOrDefault(c=>c.name=="Mars Hills and Mountain Ring");
        var boundary=scene.GetRootGameObjects().Select(o=>o.GetComponent<MarsDangerBoundary>()).FirstOrDefault(c=>c);
        if(!land||!land.sharedMesh||!boundary){Debug.LogError("The Mars terrain or perimeter is missing.");return;}

        var integration=new GameObject("Glass Meridian Integration");
        Undo.RegisterCreatedObjectUndo(integration,"Integrate Glass Meridian");
        AssetDatabase.StartAssetEditing();
        try { BuildEasternTile(integration.transform,land); }
        finally { AssetDatabase.StopAssetEditing(); }
        ExpandBoundary(boundary);
        var city=PrefabUtility.InstantiatePrefab(sector,scene) as GameObject;
        city.transform.SetParent(integration.transform,false);
        city.transform.position=CityCenter;
        var from=new Vector3(-45,0,-92);
        if(!land.Raycast(new Ray(from+Vector3.up*55f,Vector3.down),out var ground,120))
        {Debug.LogError("Could not sample the hub shuttle floor.");return;}
        from.y=ground.point.y;
        var hub=Station(integration.transform,"ORIGINAL CITY  /  TRANSIT","GLASS MERIDIAN SHUTTLE",from,0);
        var east=Station(city.transform,"GLASS MERIDIAN  /  TRANSIT","ORIGINAL CITY SHUTTLE",
            CityCenter+new Vector3(-15.8f,.175f,-65f),90);
        var transport=integration.AddComponent<MeridianWorldTransit>();
        transport.City=city;transport.HubPanel=hub.panel;transport.MeridianPanel=east.panel;
        transport.HubArrival=hub.arrival;transport.MeridianArrival=east.arrival;
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject=integration;
        Debug.Log("Glass Meridian is installed at X 1040. Main world now extends east to X 1420.");
    }

    static GameObject CreateSector(Scene scene)
    {
        var root=scene.GetRootGameObjects().FirstOrDefault(o=>o.name=="GLASS MERIDIAN");
        if(!root||!root.transform.Find("Outer boroughs"))return null;
        var original=SceneManager.GetActiveScene();
        SceneManager.SetActiveScene(scene);
        var staging=new GameObject("Glass Meridian World Sector");
        try
        {
            var environment=Object.Instantiate(root,staging.transform,false);
            environment.name="Glass Meridian City";
            foreach(string name in new[]{"FAH PHOENIX GT - Playable","FAH XR-7 Tandem Hoverbike"})
            {
                var source=scene.GetRootGameObjects().FirstOrDefault(o=>o.name==name);
                if(!source)continue;
                var vehicle=Object.Instantiate(source,staging.transform,false);
                vehicle.name="Meridian "+(name.Contains("PHOENIX")?"Phoenix GT":"XR-7 Hoverbike");
            }
            var input=staging.AddComponent<CinderExchangeInteraction>();
            input.DistrictInput=true;input.DistrictRange=390;
            var map=staging.AddComponent<MeridianWayfinding>();
            map.ExpandedCity=true;map.LocalDistrictOnly=true;
            return PrefabUtility.SaveAsPrefabAsset(staging,PrefabPath);
        }
        finally { Object.DestroyImmediate(staging);SceneManager.SetActiveScene(original); }
    }

    static void BuildEasternTile(Transform parent,MeshCollider land)
    {
        float seam=land.bounds.max.x;
        var bounds=land.bounds;
        var west=land.sharedMesh.vertices.Select(v=>land.transform.TransformPoint(v))
            .Where(v=>Mathf.Abs(v.x-seam)<.025f).OrderBy(v=>v.z).ToArray();
        if(west.Length<2)throw new System.InvalidOperationException("Could not identify the east terrain seam.");
        const int columns=109;
        var vertices=new Vector3[west.Length*columns];var uv=new Vector2[vertices.Length];
        var triangles=new List<int>((west.Length-1)*(columns-1)*6);
        float minX=bounds.min.x,minZ=bounds.min.z;
        for(int z=0;z<west.Length;z++)
        for(int x=0;x<columns;x++)
        {
            float wx=Mathf.Lerp(seam,EastEdge,(float)x/(columns-1));float wz=west[z].z;
            float delta=wx-seam;
            float ridge=48*Mathf.PerlinNoise(wx*.009f+4,wz*.012f+1)+
                       15*Mathf.PerlinNoise(wx*.027f,wz*.023f+3);
            float rise=Mathf.Clamp01((Mathf.Abs(wz)-265)/155);
            float eastHill=Mathf.Clamp01((wx-1310)/105);
            float plateau=CityCenter.y-.19f+ridge*Mathf.Max(rise,eastHill);
            float weight=Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,73,delta));
            float y=Mathf.Lerp(west[z].y,plateau,weight);
            int a=z*columns+x;
            vertices[a]=new Vector3(wx,y,wz);uv[a]=new Vector2((wx-minX)*12/bounds.size.x,(wz-minZ)*12/bounds.size.z);
            if(z<west.Length-1&&x<columns-1)
                triangles.AddRange(new[]{a,a+columns,a+1,a+1,a+columns,a+columns+1});
        }
        var mesh=new Mesh{name="East Meridional Plateau",indexFormat=IndexFormat.UInt32};
        mesh.vertices=vertices;mesh.uv=uv;mesh.SetTriangles(triangles,0);
        mesh.RecalculateNormals();mesh.RecalculateTangents();mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh,AssetDatabase.GenerateUniqueAssetPath(Folder+"/East Meridional Plateau.asset"));
        var tile=new GameObject("East Meridional Plateau");
        tile.transform.SetParent(parent,false);
        tile.AddComponent<MeshFilter>().sharedMesh=mesh;
        tile.AddComponent<MeshRenderer>().sharedMaterial=land.GetComponent<MeshRenderer>().sharedMaterial;
        tile.AddComponent<MeshCollider>().sharedMesh=mesh;
        tile.isStatic=true;
    }

    static void ExpandBoundary(MarsDangerBoundary boundary)
    {
        Undo.RecordObject(boundary,"Expand Mars perimeter");
        var old=boundary.WorldMaxXZ;
        boundary.WorldMaxXZ=new Vector2(EastEdge-3,old.y);
        float widthChange=boundary.WorldMaxXZ.x-old.x;
        foreach(var wall in boundary.GetComponentsInChildren<BoxCollider>())
        {
            if(wall.name.StartsWith("West"))continue;
            if(!wall.name.StartsWith("East")&&!wall.name.StartsWith("North")&&!wall.name.StartsWith("South"))continue;
            Undo.RecordObject(wall.transform,"Extend Mars perimeter wall");
            wall.transform.position+=Vector3.right*(wall.name.StartsWith("East")?widthChange:widthChange*.5f);
            if(!wall.name.StartsWith("East"))
            {
                Undo.RecordObject(wall,"Lengthen Mars perimeter wall");
                var worldWidth=wall.bounds.size.x;
                if(worldWidth>0)wall.size+=Vector3.right*(widthChange/Mathf.Abs(wall.transform.lossyScale.x));
            }
        }
        EditorUtility.SetDirty(boundary);
    }

    static (Transform panel,Transform arrival) Station(Transform parent,string name,string label,Vector3 position,float yaw)
    {
        var station=new GameObject(name).transform;
        station.SetParent(parent,false);
        station.SetPositionAndRotation(position,Quaternion.Euler(0,yaw,0));
        Material Steel()=>AssetDatabase.LoadAssetAtPath<Material>("Assets/Glass Meridian/Blue steel.mat");
        Material Neon()=>AssetDatabase.LoadAssetAtPath<Material>("Assets/Glass Meridian/Verdigris.mat");
        Block("Pylon",new Vector3(0,1.26f,0),new Vector3(2.05f,2.52f,.42f),Steel());
        var panel=Block("Shuttle call panel",new Vector3(0,1.18f,-.27f),new Vector3(1.04f,.72f,.15f),Neon());
        Block("Destination header",new Vector3(0,2.51f,-.24f),new Vector3(3.4f,.48f,.13f),Steel());
        var sign=new GameObject("Destination lettering").AddComponent<TextMeshPro>();
        sign.transform.SetParent(station,false);sign.transform.localPosition=new Vector3(0,2.52f,-.335f);
        sign.text=label;sign.textWrappingMode=TextWrappingModes.NoWrap;
        sign.fontSize=2.8f;sign.alignment=TextAlignmentOptions.Center;sign.color=new Color(.51f,1,.84f);
        var marker=new GameObject("Shuttle arrival").transform;
        marker.SetParent(station,false);marker.localPosition=new Vector3(0,.14f,-2.13f);
        return (panel,marker);
        Transform Block(string n,Vector3 positionLocal,Vector3 scale,Material material)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=n;
            go.transform.SetParent(station,false);go.transform.localPosition=positionLocal;
            go.transform.localScale=scale;go.GetComponent<MeshRenderer>().sharedMaterial=material;
            return go.transform;
        }
    }
}
