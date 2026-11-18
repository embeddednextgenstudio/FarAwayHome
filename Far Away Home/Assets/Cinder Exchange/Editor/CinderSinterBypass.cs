using System;
using System.Collections.Generic;
using FarAwayHome.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

internal static class CinderSinterBypass
{
    const string District = "Cinder Exchange District";
    const string Prototype = "FAH_VerticalCity_Infrastructure";
    const string Name = "Sinter Bypass";
    const string Folder = "Assets/Cinder Exchange/Street Meshes";
    const string Materials = "Assets/Cinder Exchange/Materials/";
    static readonly Vector2[] Nodes =
    {
        new(26,-89),new(26,-67),new(26,-53),new(43,-53),
        new(68,-53),new(78,-53),new(84,-56),new(89,-58.17f)
    };

    [MenuItem("Tools/Far Away Home/World/Install Sinter Bypass")]
    public static void Install()
    {
        var scene = SceneManager.GetActiveScene();
        if (scene.path != "Assets/Main_Scene.unity" || EditorApplication.isPlaying) return;
        var district = GameObject.Find(District);
        var existing = district?.transform.Find("Street Network/Relay Avenue");
        var asphalt = existing?.Find("Avenue asphalt")?.GetComponent<MeshCollider>();
        var terrain = CinderRelayAvenue.FindTerrain();
        if (!asphalt || !terrain) { Debug.LogError("Relay Avenue and the Mars terrain are required."); return; }
        if (district.transform.Find(Name)) return;
        Physics.SyncTransforms();

        var path = Survey(terrain, asphalt);
        Undo.IncrementCurrentGroup();
        int undo = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Install Sinter Bypass");
        var route = new GameObject(Name).transform;
        route.SetParent(district.transform, true);
        Undo.RegisterCreatedObjectUndo(route.gameObject,"Install Sinter Bypass");
        Ribbon(route,path,"Sinter asphalt",0,10f,0,Material("Carbon Asphalt"),true);
        Ribbon(route,path,"Sinter edge east",4.81f,.10f,.018f,Material("Ivory Paint"),false);
        Ribbon(route,path,"Sinter edge west",-4.81f,.10f,.018f,Material("Ivory Paint"),false);
        Ribbon(route,path,"Sinter center line",0,.13f,.02f,Material("Amber Signal"),false,true);
        Tunnel(route,path);
        OpenJunctions(district.transform);
        foreach (var item in scene.GetRootGameObjects())
        {
            if (item.name != Prototype) continue;
            Undo.RecordObject(item,"Retire prototype ramps");
            item.SetActive(false);
            break;
        }
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        Undo.CollapseUndoOperations(undo);
        Selection.activeGameObject=route.gameObject;
    }

    static List<Vector3> Survey(MeshCollider terrain,MeshCollider avenue)
    {
        var samples=new List<Vector2>{Nodes[0]};
        foreach(int i in new[]{0,1,3,4,6})
        {
            bool arc=i==1||i==4;
            Vector2 a=Nodes[i],b=Nodes[i+1],c=arc?Nodes[i+2]:b;
            int count=Mathf.CeilToInt(Vector2.Distance(a,b)+Vector2.Distance(b,c));
            for(int j=1;j<=count;j++)
            {
                float t=(float)j/count;
                samples.Add(arc ? Vector2.Lerp(Vector2.Lerp(a,b,t),Vector2.Lerp(b,c,t),t) : Vector2.Lerp(a,b,t));
            }
        }
        var path=new List<Vector3>(samples.Count);
        for(int i=0;i<samples.Count;i++)
        {
            var p=samples[i];
            var along=(samples[Mathf.Min(i+1,samples.Count-1)]-samples[Mathf.Max(0,i-1)]).normalized;
            var side=new Vector3(-along.y,0,along.x);
            var world=new Vector3(p.x,100,p.y);
            float height=float.NegativeInfinity;
            foreach(float offset in new[]{-5f,-2.5f,0f,2.5f,5f})
                if(terrain.Raycast(new Ray(world+side*offset,Vector3.down),out var h,300))
                    height=Mathf.Max(height,h.point.y+.09f);
            if(float.IsNegativeInfinity(height)) throw new InvalidOperationException("Missing terrain beneath "+p);
            if(avenue.Raycast(new Ray(world,Vector3.down),out var join,300)) height=join.point.y+.027f;
            world.y=height;
            path.Add(world);
        }
        return path;
    }

    static void Ribbon(Transform parent,List<Vector3> path,string name,float offset,float width,
        float height,Material material,bool solid,bool dashed=false)
    {
        var vertex=new Vector3[path.Count*2];
        var uv=new Vector2[vertex.Length];
        var index=new List<int>();
        for(int i=0;i<path.Count;i++)
        {
            var direction=Vector3.ProjectOnPlane(path[Mathf.Min(i+1,path.Count-1)]-path[Mathf.Max(0,i-1)],Vector3.up).normalized;
            var side=Vector3.Cross(direction,Vector3.up);
            var center=path[i]+Vector3.up*height+side*offset;
            int k=i*2;
            vertex[k]=parent.InverseTransformPoint(center+side*width*.5f);
            vertex[k+1]=parent.InverseTransformPoint(center-side*width*.5f);
            uv[k]=new Vector2(0,i*.1f); uv[k+1]=new Vector2(1,i*.1f);
            if(i+1<path.Count && (!dashed || i>6&&i<path.Count-8&&i%5<2))
                index.AddRange(new[]{k,k+2,k+3,k,k+3,k+1});
        }
        var mesh=new Mesh{name=name};
        mesh.vertices=vertex;mesh.uv=uv;mesh.SetTriangles(index,0);mesh.RecalculateNormals();mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh,AssetDatabase.GenerateUniqueAssetPath($"{Folder}/{name}.asset"));
        var go=new GameObject(name);
        go.transform.SetParent(parent,false);
        go.AddComponent<MeshFilter>().sharedMesh=mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial=material;
        if(solid)
        {
            go.AddComponent<MeshCollider>().sharedMesh=mesh;
            go.AddComponent<CinderRoadSurface>();
        }
        go.isStatic=true;
    }

    internal static void OpenJunctions(Transform district)
    {
        if (!district.Find(Name)) return;
        var avenue = district.Find("Street Network/Relay Avenue");
        if (!avenue) return;
        ClearJunction(avenue.Find("North avenue sidewalk"));
        ClearJunction(avenue.Find("Westbound edge stripe"));
    }

    static void ClearJunction(Transform target)
    {
        if(!target) return;
        var filter=target.GetComponent<MeshFilter>();
        if (AssetDatabase.GetAssetPath(filter.sharedMesh).Contains("junction openings")) return;
        var mesh=UnityEngine.Object.Instantiate(filter.sharedMesh);
        var vertices=mesh.vertices;
        var oldTriangles=mesh.triangles;
        var retained=new List<int>(oldTriangles.Length);
        for(int i=0;i<oldTriangles.Length;i+=3)
        {
            Vector3 p=target.TransformPoint((vertices[oldTriangles[i]]+
                vertices[oldTriangles[i+1]]+vertices[oldTriangles[i+2]])/3);
            if (p.z < -80 && Mathf.Abs(p.x-26)<6.2f ||
                p.x>69 && p.x<91 && p.z>-68 && p.z< -49) continue;
            retained.Add(oldTriangles[i]);retained.Add(oldTriangles[i+1]);retained.Add(oldTriangles[i+2]);
        }
        mesh.triangles=retained.ToArray();
        AssetDatabase.CreateAsset(mesh,AssetDatabase.GenerateUniqueAssetPath($"{Folder}/{target.name} junction openings.asset"));
        Undo.RecordObject(filter,"Open bypass junctions");
        filter.sharedMesh=mesh;
        var collider=target.GetComponent<MeshCollider>();
        if(collider){Undo.RecordObject(collider,"Open bypass junctions");collider.sharedMesh=mesh;}
    }

    static void Tunnel(Transform route,List<Vector3> path)
    {
        var tunnel=new GameObject("Sinter Freight Tunnel").transform;
        tunnel.SetParent(route,false);
        float floor=float.NegativeInfinity;
        foreach(var p in path) if(p.x>=44&&p.x<=67) floor=Mathf.Max(floor,p.y);
        const float z=-53f, mid=55.5f, length=23f;
        var steel=Material("Oxide Steel");var concrete=Material("Warm Cement");
        var dark=Material("Carbon Black");var amber=Material("Amber Signal");var cyan=Material("Aqua Signal");
        Block(tunnel,"Utility deck roof",new Vector3(mid,floor+5.7f,z),new Vector3(length,.68f,13.6f),steel);
        foreach(int side in new[]{-1,1})
        {
            float lateral=side*6.25f;
            Block(tunnel,"Retaining wall",new Vector3(mid,floor+2.45f,z+lateral),new Vector3(length,5.8f,.60f),concrete);
            Block(tunnel,"Protected service walk",new Vector3(mid,floor+.053f,z+side*5.46f),new Vector3(length,.18f,1.02f),steel);
            Block(tunnel,"Utility trunking",new Vector3(mid,floor+5.02f,z+side*5.75f),new Vector3(length,.25f,.27f),dark,false);
            Block(tunnel,"Marker strip",new Vector3(mid,floor+.57f,z+side*5.93f),new Vector3(length,.08f,.03f),cyan,false);
            for(float x=45;x<=66;x+=4.2f)
                Block(tunnel,"Portal rib",new Vector3(x,floor+2.53f,z+side*6.10f),new Vector3(.27f,5.25f,.23f),steel,false);
        }
        for(float x=46;x<=65;x+=4.6f)
        {
            Block(tunnel,"Ceiling armature",new Vector3(x,floor+5.29f,z),new Vector3(.32f,.13f,12f),dark,false);
            Block(tunnel,"Ceiling light strip",new Vector3(x,floor+5.19f,z),new Vector3(.21f,.075f,9.4f),amber,false);
        }
        foreach(float x in new[]{48f,56f,63f})
        {
            var go=new GameObject("Tunnel luminaire");
            go.transform.SetParent(tunnel,false);
            go.transform.position=new Vector3(x,floor+4.92f,z);
            var lamp=go.AddComponent<Light>();
            lamp.type=LightType.Point;lamp.range=9;lamp.intensity=2f;lamp.shadows=LightShadows.None;
            lamp.color=new Color(1f,.85f,.60f);
        }
        Portal(tunnel,44.03f,z,floor,90,steel,amber,dark);
        Portal(tunnel,66.97f,z,floor,-90,steel,amber,dark);
        Block(tunnel,"Ventilation spine",new Vector3(mid,floor+6.25f,z),new Vector3(17,1,3),steel);
        for(float x=49;x<=62;x+=4.2f)
            Block(tunnel,"Heat exchanger",new Vector3(x,floor+7,z),new Vector3(2.1f,.6f,2),dark,false);
    }

    static void Portal(Transform root,float x,float z,float floor,float yaw,Material steel,Material amber,Material dark)
    {
        var frame=new GameObject("Sinter tunnel portal").transform;
        frame.SetParent(root,false);
        frame.SetPositionAndRotation(new Vector3(x,floor,z),Quaternion.Euler(0,yaw,0));
        foreach(int sign in new[]{-1,1})
        {
            Block(frame,"Portal upright",frame.TransformPoint(new Vector3(sign*6.38f,2.72f,0)),new Vector3(.78f,5.7f,.9f),steel);
            var stripe=Block(frame,"Clearance post light",frame.TransformPoint(new Vector3(sign*6.34f,2.4f,-.49f)),
                new Vector3(.14f,3.95f,.1f),amber,false);
            stripe.transform.rotation=frame.rotation;
        }
        var lintel=Block(frame,"Portal lintel",frame.TransformPoint(new Vector3(0,5.65f,-.22f)),
            new Vector3(13.35f,.82f,.8f),steel);
        lintel.transform.rotation=frame.rotation;
        var plaque=Block(frame,"Route sign backing",frame.TransformPoint(new Vector3(0,5.64f,-.67f)),
            new Vector3(7,.62f,.11f),dark,false);
        plaque.transform.rotation=frame.rotation;
        var text=new GameObject("SINTER FREIGHT / CINDER EXCHANGE").AddComponent<TextMesh>();
        text.transform.SetParent(frame,false);text.transform.localPosition=new Vector3(0,5.65f,-.74f);
        text.text=text.name;text.anchor=TextAnchor.MiddleCenter;text.fontSize=68;text.characterSize=.12f;
    }

    static GameObject Block(Transform parent,string name,Vector3 position,Vector3 scale,Material material,bool solid=true)
    {
        var part=GameObject.CreatePrimitive(PrimitiveType.Cube);
        part.name=name;part.transform.SetParent(parent,false);
        part.transform.position=position;part.transform.localScale=scale;
        part.GetComponent<MeshRenderer>().sharedMaterial=material;
        if(!solid) UnityEngine.Object.DestroyImmediate(part.GetComponent<BoxCollider>());
        part.isStatic=solid;
        return part;
    }

    static Material Material(string name)=>AssetDatabase.LoadAssetAtPath<Material>(Materials+name+".mat");
}
