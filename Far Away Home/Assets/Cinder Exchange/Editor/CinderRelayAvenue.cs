using System;
using System.Collections.Generic;
using FarAwayHome.Gameplay;
using UnityEditor;
using UnityEngine;

internal static class CinderRelayAvenue
{
    const float HalfWidth = 5f;
    const string MeshFolder = "Assets/Cinder Exchange/Street Meshes";
    static readonly Vector2[] Alignment =
    {
        new Vector2(-39,-89), new Vector2(30,-89), new Vector2(45,-89),
        new Vector2(59,-79), new Vector2(95,-54), new Vector2(106,-46),
        new Vector2(119,-46), new Vector2(166,-46)
    };

    struct Station
    {
        public Vector3 Position;
        public Vector3 Left;
        public float Distance;
    }

    internal static MeshCollider FindTerrain() =>
        GameObject.Find("FAH Mars Planetary Surroundings/Mars Hills and Mountain Ring")?.GetComponent<MeshCollider>();

    internal static void Build(Transform streets, Material road, Material curb, Material amber, Material white)
    {
        var terrain = FindTerrain();
        if (!terrain) throw new InvalidOperationException("Mars terrain is required for Relay Avenue.");
        if (!AssetDatabase.IsValidFolder(MeshFolder))
            AssetDatabase.CreateFolder("Assets/Cinder Exchange", "Street Meshes");
        var avenue = new GameObject("Relay Avenue").transform;
        avenue.SetParent(streets, false);
        var stations = Survey(terrain, streets.position.y);
        Ribbon(avenue, stations, "Avenue asphalt", 0, HalfWidth*2, 0, road, true);
        Ribbon(avenue, stations, "North avenue sidewalk", 5.95f, 1.85f, .105f, curb, true);
        Ribbon(avenue, stations, "South avenue sidewalk", -5.95f, 1.85f, .105f, curb, true,
            (a,b) => !Junction(a,b,5.05f));
        Ribbon(avenue, stations, "Westbound edge stripe", 4.85f, .09f, .019f, white, false);
        Ribbon(avenue, stations, "Eastbound edge stripe", -4.85f, .09f, .019f, white, false,
            (a,b) => !Junction(a,b,5.05f));
        Ribbon(avenue, stations, "Avenue lane markings", 0, .10f, .024f, amber, false,
            (a,b) => (int)(a.Distance / 2f) % 2 == 0 && !Junction(a,b,6));
        Wayfinding(avenue, stations[6], "RELAY AVENUE", "CINDER EXCHANGE  →", amber, road);
        Wayfinding(avenue, stations[stations.Count-54], "CINDER EXCHANGE", "ASTER HOUSE  /  BRINEWORKS CLINIC", amber, road);
    }

    static List<Station> Survey(MeshCollider terrain, float districtHeight)
    {
        var points = new List<Vector2>{Alignment[0]};
        foreach (int i in new[]{0,1,3,4,6})
        {
            bool curved = i == 1 || i == 4;
            var a = Alignment[i];
            var b = Alignment[i+1];
            var c = curved ? Alignment[i+2] : b;
            int count = Mathf.CeilToInt((Vector2.Distance(a,b)+Vector2.Distance(b,c)) / 1.4f);
            for(int j=1;j<=count;j++)
            {
                float t = (float)j/count;
                points.Add(curved ? Vector2.Lerp(Vector2.Lerp(a,b,t),Vector2.Lerp(b,c,t),t)
                    : Vector2.Lerp(a,b,t));
            }
        }

        var result = new List<Station>(points.Count);
        float distance=0;
        for(int i=0;i<points.Count;i++)
        {
            var point=points[i];
            var tangent=(points[Mathf.Min(i+1,points.Count-1)]-points[Mathf.Max(i-1,0)]).normalized;
            var left=new Vector3(-tangent.y,0,tangent.x);
            var world=new Vector3(point.x,0,point.y);
            float terrainHeight=float.NegativeInfinity;
            foreach(float offset in new[]{-6.9f,-5f,-2.5f,0f,2.5f,5f,6.9f})
            {
                var origin=world+left*offset+Vector3.up*120f;
                if(terrain.Raycast(new Ray(origin,Vector3.down),out var hit,300f))
                    terrainHeight=Mathf.Max(terrainHeight,hit.point.y);
            }
            if(float.IsNegativeInfinity(terrainHeight))
                throw new InvalidOperationException("No terrain beneath Relay Avenue at "+world);
            float approachBlend = Mathf.InverseLerp(96f,119f,point.x);
            world.y=Mathf.Lerp(terrainHeight+.08f,districtHeight,approachBlend);
            if(i>0) distance+=Vector2.Distance(points[i-1],point);
            result.Add(new Station{Position=world,Left=left,Distance=distance});
        }
        return result;
    }

    static bool Junction(Station a, Station b, float margin)
    {
        if(a.Position.z < -46.1f) return false;
        float x=(a.Position.x+b.Position.x)*.5f;
        return Mathf.Abs(x-125)<margin || Mathf.Abs(x-161)<margin;
    }

    static void Ribbon(Transform parent, List<Station> stations, string name, float lateral, float width,
        float rise, Material material, bool solid, Func<Station,Station,bool> include=null)
    {
        var vertices=new Vector3[stations.Count*2];
        var uvs=new Vector2[vertices.Length];
        var triangles=new List<int>();
        for(int i=0;i<stations.Count;i++)
        {
            var station=stations[i];
            var center=station.Position+Vector3.up*rise+station.Left*lateral;
            int k=i*2;
            vertices[k]=parent.InverseTransformPoint(center+station.Left*width*.5f);
            vertices[k+1]=parent.InverseTransformPoint(center-station.Left*width*.5f);
            uvs[k]=new Vector2(0,station.Distance/10);
            uvs[k+1]=new Vector2(1,station.Distance/10);
            if(i+1<stations.Count && (include==null || include(station,stations[i+1])))
                triangles.AddRange(new[]{k,k+2,k+3,k,k+3,k+1});
        }
        string path=MeshFolder+"/"+name+".asset";
        var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if(!mesh)
        {
            mesh=new Mesh{name=name};
            mesh.vertices=vertices;
            mesh.uv=uvs;
            mesh.SetTriangles(triangles,0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh,path);
        }
        var go=new GameObject(name);
        go.transform.SetParent(parent,false);
        go.AddComponent<MeshFilter>().sharedMesh=mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial=material;
        if(solid) go.AddComponent<MeshCollider>().sharedMesh=mesh;
        if(name=="Avenue asphalt") go.AddComponent<CinderRoadSurface>();
        go.isStatic=true;
    }

    static void Wayfinding(Transform parent,Station station,string title,string caption,Material accent,Material backing)
    {
        var board=new GameObject(title+" wayfinding").transform;
        board.SetParent(parent,false);
        board.position=station.Position-station.Left*7.85f;
        board.rotation=Quaternion.LookRotation(station.Left);
        var post=GameObject.CreatePrimitive(PrimitiveType.Cube);
        post.name="Sign post";
        post.transform.SetParent(board,false);
        post.transform.localPosition=new Vector3(0,1.6f,0);
        post.transform.localScale=new Vector3(.13f,3.2f,.13f);
        post.GetComponent<MeshRenderer>().sharedMaterial=accent;
        var face=GameObject.CreatePrimitive(PrimitiveType.Cube);
        face.name="Sign board";
        face.transform.SetParent(board,false);
        face.transform.localPosition=new Vector3(0,3.05f,0);
        face.transform.localScale=new Vector3(3.75f,.8f,.11f);
        face.GetComponent<MeshRenderer>().sharedMaterial=backing;
        UnityEngine.Object.DestroyImmediate(face.GetComponent<Collider>());
        Label(title,3.2f,.14f);
        Label(caption,2.91f,.085f);
        void Label(string value,float height,float size)
        {
            var text=new GameObject(value).AddComponent<TextMesh>();
            text.transform.SetParent(board,false);
            text.transform.localPosition=new Vector3(0,height,.064f);
            text.transform.localRotation=Quaternion.Euler(0,180,0);
            text.text=value;
            text.fontSize=74;
            text.characterSize=size;
            text.color=Color.white;
            text.anchor=TextAnchor.MiddleCenter;
        }
    }
}
