using System;
using System.Collections.Generic;
using FarAwayHome.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

internal static class CinderReserveRoad
{
    const string RootName = "Cretaceous Reserve Access";
    const string Folder = "Assets/Cinder Exchange/Street Meshes";
    const string Materials = "Assets/Cinder Exchange/Materials/";
    const float LotX = 174, LotZ = -181.6f, LotRadius = 10;
    const float BridgeStart = -121f, BridgeEnd = -149f;
    static readonly Vector2[] Knots =
    {
        new(161,-92), new(168,-92), new(181,-92), new(189,-100), new(189,-113),
        new(189,-153), new(189,-170), new(185,-181.6f), new(174,-181.6f)
    };

    [MenuItem("Tools/Far Away Home/World/Build Reserve Access Road")]
    static void Build()
    {
        var scene = SceneManager.GetActiveScene();
        if (scene.path != "Assets/Main_Scene.unity" || EditorApplication.isPlaying) return;
        var district = GameObject.Find("Cinder Exchange District");
        var terrain = CinderRelayAvenue.FindTerrain();
        var junction = district?.transform.Find("Street Network/Switchyard Lane/Road surface")?.GetComponent<Collider>();
        if (!terrain || !junction || !GameObject.Find("Cretaceous Reserve - Dinosaur Theme Park"))
        { Debug.LogError("Cinder Exchange, the terrain, and the reserve entrance must be present."); return; }
        if (GameObject.Find(RootName)) return;
        Physics.SyncTransforms();
        float lotHeight = SurveyLot(terrain);
        var route = SurveyRoad(terrain,junction,lotHeight);
        var walk = SurveyWalk(terrain,lotHeight);
        var root = new GameObject(RootName).transform;
        Undo.RegisterCreatedObjectUndo(root.gameObject,"Build reserve access");
        Strip(root,"Reserve carriageway",route,0,10f,0,Material("Carbon Asphalt"),true,true);
        Strip(root,"Direction divider",route,0,.13f,.02f,Material("Amber Signal"),false,false,true);
        foreach(int side in new[]{-1,1})
            Strip(root,"Reserve edge "+side,route,side*4.79f,.12f,.022f,Material("Ivory Paint"),false,false);
        Bridge(root,terrain,route);
        Turnaround(root,lotHeight);
        Strip(root,"Gate footpath",walk,0,1.65f,0,Material("Pavement"),true,false);
        Sign(root,"CRETACEOUS RESERVE","VISITOR PARKING AHEAD",route[16]+new Vector3(0,0,-6.4f),Quaternion.identity);
        Sign(root,"RESERVE GATE","CONTINUE ON FOOT",new Vector3(164.8f,LotY(166,lotHeight),LotZ+2f),Quaternion.Euler(0,-90,0));
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject=root.gameObject;
    }

    static float Height(MeshCollider terrain,float x,float z)
    {
        if(terrain.Raycast(new Ray(new Vector3(x,120,z),Vector3.down),out var h,280))
            return h.point.y;
        throw new InvalidOperationException($"No terrain beneath ({x}, {z})");
    }

    static float LotY(float x,float baseHeight)=>baseHeight+(x-LotX)*.085f;

    static float SurveyLot(MeshCollider terrain)
    {
        float height = float.NegativeInfinity;
        for(float x=LotX-LotRadius;x<=LotX+LotRadius;x+=1)
        for(float z=LotZ-LotRadius;z<=LotZ+LotRadius;z+=1)
        {
            if((new Vector2(x-LotX,z-LotZ)).sqrMagnitude>LotRadius*LotRadius)continue;
            height=Mathf.Max(height,Height(terrain,x,z)-(x-LotX)*.085f);
        }
        return height+.23f;
    }

    static List<Vector3> SurveyRoad(MeshCollider terrain,Collider junction,float lotHeight)
    {
        var points=new List<Vector2>{Knots[0]};
        Add(0,1); Add(1,4,2,3); Add(4,5); Add(5,8,6,7);
        for(int x=173;x>=166;x--)points.Add(new Vector2(x,LotZ));
        void Add(int from,int to,int h1=-1,int h2=-1)
        {
            var a=Knots[from];var b=Knots[to];
            int samples=Mathf.CeilToInt(h1<0?Vector2.Distance(a,b):Vector2.Distance(a,Knots[h1])+Vector2.Distance(Knots[h1],Knots[h2])+Vector2.Distance(Knots[h2],b));
            for(int i=1;i<=samples;i++)
            {
                float u=(float)i/samples;
                if(h1<0){points.Add(Vector2.Lerp(a,b,u));continue;}
                var q=Vector2.Lerp(a,Knots[h1],u);
                var w=Vector2.Lerp(Knots[h1],Knots[h2],u);
                var e=Vector2.Lerp(Knots[h2],b,u);
                points.Add(Vector2.Lerp(Vector2.Lerp(q,w,u),Vector2.Lerp(w,e,u),u));
            }
        }
        var grades=new List<Vector3>(points.Count);
        for(int i=0;i<points.Count;i++)
        {
            var p=points[i];
            var tangent=(points[Mathf.Min(i+1,points.Count-1)]-points[Mathf.Max(i-1,0)]).normalized;
            var side=new Vector2(-tangent.y,tangent.x);
            float roadY=float.NegativeInfinity;
            foreach(float offset in new[]{-5f,-2.5f,0f,2.5f,5f})
            {
                var q=p+side*offset;
                roadY=Mathf.Max(roadY,Height(terrain,q.x,q.y)+.08f);
            }
            if(p.x<173 && p.y>-97)
                roadY=Mathf.Lerp(junction.bounds.max.y+.017f,roadY,Mathf.SmoothStep(0,1,Mathf.InverseLerp(166,173,p.x)));
            float apronBlend=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-161f,LotZ,p.y));
            roadY=Mathf.Lerp(roadY,LotY(p.x,lotHeight),apronBlend);
            float deck=Mathf.SmoothStep(0,1,Mathf.InverseLerp(BridgeStart+8,BridgeStart,p.y))*
                Mathf.SmoothStep(0,1,Mathf.InverseLerp(BridgeEnd-8,BridgeEnd,p.y));
            grades.Add(new Vector3(p.x,roadY+deck*.58f,p.y));
        }
        return grades;
    }

    static List<Vector3> SurveyWalk(MeshCollider terrain,float lotHeight)
    {
        var path=new List<Vector3>();
        for(int i=0;i<=61;i++)
        {
            float x=166-i;
            float z=Mathf.Lerp(-179.8f,LotZ,Mathf.SmoothStep(0,1,Mathf.InverseLerp(154,166,x)));
            float ground=Mathf.Max(Height(terrain,x,z-.86f),Height(terrain,x,z+.86f))+.055f;
            float y=Mathf.Lerp(ground,LotY(166,lotHeight)+.023f,Mathf.SmoothStep(0,1,Mathf.InverseLerp(142,166,x)));
            path.Add(new Vector3(x,y,z));
        }
        return path;
    }

    static void Strip(Transform root,string name,List<Vector3> points,float shift,float width,float raise,
        Material mat,bool solid,bool vehicle,bool dashed=false)
    {
        var verts=new Vector3[points.Count*2];var uv=new Vector2[verts.Length];var tris=new List<int>();
        float distance=0;
        for(int i=0;i<points.Count;i++)
        {
            if(i>0)distance+=Vector3.Distance(points[i-1],points[i]);
            var f=points[Mathf.Min(points.Count-1,i+1)]-points[Mathf.Max(0,i-1)];
            var side=Vector3.Cross(f,Vector3.up).normalized;
            var p=points[i]+side*shift+Vector3.up*raise;int a=i*2;
            float span=width;
            if(vehicle && p.z< -173f)
                span+=9f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(185,177,p.x))*
                    Mathf.Lerp(.42f,1,Mathf.SmoothStep(0,1,Mathf.InverseLerp(166,170,p.x)));
            verts[a]=p+side*span*.5f;verts[a+1]=p-side*span*.5f;
            uv[a]=new Vector2(0,distance/6);uv[a+1]=new Vector2(1,distance/6);
            if(i+1<points.Count&&(!dashed||i>7&&i<points.Count-7&&(int)(distance/2.5f)%2==0))
                tris.AddRange(new[]{a,a+2,a+3,a,a+3,a+1});
        }
        MeshObject(root,name,verts,uv,tris,mat,solid,vehicle);
    }

    static void Bridge(Transform root,MeshCollider terrain,List<Vector3> path)
    {
        var bridge=new GameObject("Ironwash Bridge").transform;
        bridge.SetParent(root,false);
        var deck=new List<Vector3>();
        foreach(var p in path)if(p.z<=BridgeStart&&p.z>=BridgeEnd&&p.x>185)deck.Add(p);
        if(deck.Count<3)return;
        var steel=Material("Oxide Steel");
        foreach(int sign in new[]{-1,1})
        {
            Strip(bridge,"Deck fascia "+sign,deck,sign*4.98f,.23f,-.19f,steel,false,false);
            for(int i=0;i<deck.Count-1;i++)
            {
                var a=deck[i]+new Vector3(sign*5.08f,.59f,0);
                var b=deck[i+1]+new Vector3(sign*5.08f,.59f,0);
                Block(bridge,"Safety rail",Vector3.Lerp(a,b,.5f),new Vector3(.14f,.19f,Vector3.Distance(a,b)+.035f),steel,Quaternion.LookRotation(b-a));
                if(i%4!=0)continue;
                Block(bridge,"Rail upright",a-Vector3.up*.26f,new Vector3(.16f,.64f,.15f),steel,Quaternion.identity);
            }
        }
        foreach(int i in new[]{2,deck.Count/2,deck.Count-3})
        for(int side=-1;side<=1;side+=2)
        {
            var p=deck[i]+Vector3.right*side*3.58f;
            float ground=Height(terrain,p.x,p.z)-.12f;
            float height=p.y-ground;
            Block(bridge,"Bridge pier",new Vector3(p.x,ground+(height-.14f)*.5f,p.z),
                new Vector3(.72f,height-.14f,1.0f),steel,Quaternion.identity);
        }
    }

    static void Turnaround(Transform root,float y)
    {
        var lot=new GameObject("Reserve trailhead parking").transform;
        lot.SetParent(root,false);
        var paint=Material("Ivory Paint");
        for(int i=0;i<4;i++)
        {
            float x=170+i*2.55f;
            Block(lot,"Parking separator",new Vector3(x,LotY(x,y)+.018f,LotZ+6f),
                new Vector3(.10f,.018f,4.1f),paint,Quaternion.identity,false);
        }
        foreach(float z in new[]{LotZ-.65f,LotZ+1.55f})
            Block(lot,"Trail bollard",new Vector3(164.84f,LotY(165,y)+.44f,z),new Vector3(.16f,.85f,.16f),Material("Amber Signal"),Quaternion.identity);
    }

    static void Sign(Transform parent,string title,string caption,Vector3 p,Quaternion rotation)
    {
        var sign=new GameObject(title).transform;
        sign.SetParent(parent,false);sign.SetPositionAndRotation(p,rotation);
        Block(sign,"Sign post",sign.TransformPoint(new Vector3(0,1.55f,0)),new Vector3(.12f,3.1f,.12f),Material("Oxide Steel"),rotation);
        Block(sign,"Sign back",sign.TransformPoint(new Vector3(0,2.9f,0)),new Vector3(4.4f,.9f,.14f),Material("Carbon Black"),rotation,false);
        Label(title,3.04f,.13f); Label(caption,2.77f,.085f);
        void Label(string value,float height,float size)
        {
            var label=new GameObject(value).AddComponent<TextMesh>();
            label.transform.SetParent(sign,false);label.transform.localPosition=new Vector3(0,height,-.09f);
            label.text=value;label.anchor=TextAnchor.MiddleCenter;label.fontSize=72;label.characterSize=size;
        }
    }

    static void MeshObject(Transform root,string name,Vector3[] vertices,Vector2[] uv,List<int> indices,Material mat,bool solid,bool vehicle)
    {
        var mesh=new Mesh{name=name};mesh.vertices=vertices;mesh.uv=uv;mesh.SetTriangles(indices,0);mesh.RecalculateNormals();mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh,AssetDatabase.GenerateUniqueAssetPath($"{Folder}/{name}.asset"));
        var go=new GameObject(name);go.transform.SetParent(root,false);
        go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterial=mat;
        if(solid)go.AddComponent<MeshCollider>().sharedMesh=mesh;
        if(vehicle)go.AddComponent<CinderRoadSurface>();
        go.isStatic=true;
    }

    static void Block(Transform root,string name,Vector3 p,Vector3 size,Material mat,Quaternion q,bool solid=true)
    {
        var obj=GameObject.CreatePrimitive(PrimitiveType.Cube);obj.name=name;obj.transform.SetParent(root,false);
        obj.transform.SetPositionAndRotation(p,q);obj.transform.localScale=size;
        obj.GetComponent<MeshRenderer>().sharedMaterial=mat;
        if(!solid)UnityEngine.Object.DestroyImmediate(obj.GetComponent<BoxCollider>());
        obj.isStatic=true;
    }

    static Material Material(string name)=>AssetDatabase.LoadAssetAtPath<Material>(Materials+name+".mat");
}
