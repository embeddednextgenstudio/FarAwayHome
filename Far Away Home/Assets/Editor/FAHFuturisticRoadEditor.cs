#if UNITY_EDITOR
using System.Collections.Generic;
using FarAwayHome.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[CustomEditor(typeof(FAHFuturisticRoad))]
public sealed class FAHFuturisticRoadEditor : Editor
{
    const string RootName = "FAH_Futuristic_RoadNetwork";
    const string Folder = "Assets/FAHGeneratedRoads";

    [MenuItem("Tools/Far Away Home/World/Roads/Create Futuristic Road")]
    static void CreateRoad()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var root = GameObject.Find(RootName);
        if (!root)
        {
            root = new GameObject(RootName);
            Undo.RegisterCreatedObjectUndo(root,"Create road network");
        }
        var roadObject = new GameObject("FAH Futuristic Road");
        Undo.RegisterCreatedObjectUndo(roadObject,"Create futuristic road");
        roadObject.transform.SetParent(root.transform,false);
        var road = Undo.AddComponent<FAHFuturisticRoad>(roadObject);
        Vector3 origin = Selection.activeTransform ? Selection.activeTransform.position :
            (SceneView.lastActiveSceneView && SceneView.lastActiveSceneView.camera
                ? SceneView.lastActiveSceneView.pivot : Vector3.zero);
        roadObject.transform.position = origin;
        road.Waypoints = new Transform[3];
        for (int i=0;i<3;i++)
        {
            var point = new GameObject("Road Waypoint " + (i+1));
            Undo.RegisterCreatedObjectUndo(point,"Add road waypoint");
            point.transform.SetParent(roadObject.transform,false);
            point.transform.localPosition = new Vector3(0f,.08f,i*14f);
            road.Waypoints[i] = point.transform;
        }
        road.RoadMaterial = GetMaterial("Road_Asphalt",new Color(.11f,.15f,.19f,1f),false);
        road.MarkingMaterial = GetMaterial("Road_Cyan_Markings",new Color(.05f,.9f,1f,1f),true);
        CreateMeshes(road);
        Rebuild(road);
        Selection.activeGameObject = roadObject;
        EditorSceneManager.MarkSceneDirty(roadObject.scene);
        Debug.Log("[FAH Roads] Road created. Move Road Waypoint children with Move tool, then click Rebuild Road in Inspector. Save scene after testing.",roadObject);
    }

    [MenuItem("Tools/Far Away Home/World/Roads/Remove Generated Road Network")]
    static void RemoveRoads()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var root = GameObject.Find(RootName);
        if (!root) return;
        if (!EditorUtility.DisplayDialog("Remove road network?",
            "Remove only FAH_Futuristic_RoadNetwork scene objects? Generated mesh/material assets remain available.",
            "Remove","Cancel")) return;
        var scene=root.scene;
        Undo.DestroyObjectImmediate(root);
        EditorSceneManager.MarkSceneDirty(scene);
    }

    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        var road=(FAHFuturisticRoad)target;
        EditorGUILayout.Space();
        EditorGUILayout.HelpBox("Move waypoint objects in Scene view, then Rebuild Road. " +
            "The generated MeshCollider is driveable. Roads do not deform terrain or modify existing buildings. " +
            "Raise/lower waypoint Y values to match terrain. Cyan strips are visual markings.",MessageType.Info);
        using(new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
        {
            if (GUILayout.Button("Add Waypoint At End")) AddWaypoint(road);
            if (GUILayout.Button("Rebuild Road Meshes")) Rebuild(road);
        }
    }

    void OnSceneGUI()
    {
        var road=(FAHFuturisticRoad)target;
        if (road.Waypoints == null) return;
        Handles.color=Color.cyan;
        for (int i=0;i<road.Waypoints.Length;i++)
        {
            var p=road.Waypoints[i];
            if (!p) continue;
            Handles.Label(p.position+Vector3.up*.5f,"Road "+(i+1));
            if (i>0 && road.Waypoints[i-1])
                Handles.DrawDottedLine(road.Waypoints[i-1].position,p.position,4f);
        }
    }

    static void AddWaypoint(FAHFuturisticRoad road)
    {
        if (!road.HasValidPath) return;
        var last=road.Waypoints[road.Waypoints.Length-1];
        var prev=road.Waypoints[road.Waypoints.Length-2];
        var point=new GameObject("Road Waypoint "+(road.Waypoints.Length+1));
        Undo.RegisterCreatedObjectUndo(point,"Add road waypoint");
        point.transform.SetParent(road.transform,true);
        point.transform.position=last.position+(last.position-prev.position);
        Undo.RecordObject(road,"Add road waypoint");
        var list=new List<Transform>(road.Waypoints) { point.transform };
        road.Waypoints=list.ToArray();
        EditorUtility.SetDirty(road);
        Selection.activeGameObject=point;
    }

    static void EnsureFolder()
    {
        if(!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets","FAHGeneratedRoads");
    }

    static Material GetMaterial(string name,Color color,bool glow)
    {
        EnsureFolder();
        string path=Folder+"/"+name+".mat";
        var existing=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(existing) return existing;
        var shader=Shader.Find("Universal Render Pipeline/Unlit");
        if(!shader) shader=Shader.Find("Unlit/Color");
        if(!shader) shader=Shader.Find("Standard");
        if(!shader) { Debug.LogError("[FAH Roads] No compatible road shader found."); return null; }
        var material=new Material(shader) { name=name };
        if(material.HasProperty("_BaseColor")) material.SetColor("_BaseColor",color);
        if(material.HasProperty("_Color")) material.SetColor("_Color",color);
        if(glow && material.HasProperty("_EmissionColor"))
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor",color*2f);
        }
        AssetDatabase.CreateAsset(material,path);
        return material;
    }

    static void CreateMeshes(FAHFuturisticRoad road)
    {
        var surface=new GameObject("Road Surface - Driveable");
        Undo.RegisterCreatedObjectUndo(surface,"Add road surface");
        surface.transform.SetParent(road.transform,false);
        road.RoadMesh=Undo.AddComponent<MeshFilter>(surface);
        var renderer=Undo.AddComponent<MeshRenderer>(surface);
        renderer.sharedMaterial=road.RoadMaterial;
        road.RoadCollider=Undo.AddComponent<MeshCollider>(surface);

        var markings=new GameObject("Cyan Neon Road Markings");
        Undo.RegisterCreatedObjectUndo(markings,"Add road markings");
        markings.transform.SetParent(road.transform,false);
        road.MarkingMesh=Undo.AddComponent<MeshFilter>(markings);
        var markingRenderer=Undo.AddComponent<MeshRenderer>(markings);
        markingRenderer.sharedMaterial=road.MarkingMaterial;
    }

    static void SaveMesh(MeshFilter filter,Mesh generated)
    {
        if(!filter || !generated) return;
        EnsureFolder();
        var existing=filter.sharedMesh;
        if(existing && AssetDatabase.Contains(existing))
        {
            Undo.RecordObject(existing,"Rebuild road mesh");
            EditorUtility.CopySerialized(generated,existing);
            EditorUtility.SetDirty(existing);
            Object.DestroyImmediate(generated);
            filter.sharedMesh=existing;
        }
        else
        {
            string path=AssetDatabase.GenerateUniqueAssetPath(Folder+"/"+generated.name+".asset");
            AssetDatabase.CreateAsset(generated,path);
            filter.sharedMesh=generated;
        }
    }

    static void Rebuild(FAHFuturisticRoad road)
    {
        if(!road || !road.HasValidPath)
        { Debug.LogWarning("[FAH Roads] Assign at least two waypoints.",road); return; }
        foreach(var point in road.Waypoints)
            if(!point) { Debug.LogWarning("[FAH Roads] Missing waypoint.",road); return; }
        if(!road.RoadMesh || !road.MarkingMesh || !road.RoadCollider)
        { Debug.LogWarning("[FAH Roads] Generated mesh children are missing. Create a new road.",road); return; }
        Undo.RecordObject(road.RoadMesh,"Rebuild road");
        Undo.RecordObject(road.MarkingMesh,"Rebuild markings");
        Undo.RecordObject(road.RoadCollider,"Rebuild collider");
        var surface=road.GenerateMesh(false);
        var markings=road.GenerateMesh(true);
        SaveMesh(road.RoadMesh,surface);
        if(markings != null) SaveMesh(road.MarkingMesh,markings);
        else road.MarkingMesh.sharedMesh=null;
        road.RoadCollider.sharedMesh=null;
        road.RoadCollider.sharedMesh=road.RoadMesh.sharedMesh;
        road.RoadCollider.convex=false;
        if(road.RoadMesh.TryGetComponent<MeshRenderer>(out var renderer))
            renderer.sharedMaterial=road.RoadMaterial;
        if(road.MarkingMesh.TryGetComponent<MeshRenderer>(out var markRenderer))
            markRenderer.sharedMaterial=road.MarkingMaterial;
        EditorUtility.SetDirty(road);
        EditorSceneManager.MarkSceneDirty(road.gameObject.scene);
        AssetDatabase.SaveAssets();
    }
}
#endif
