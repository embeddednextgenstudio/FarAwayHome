#if UNITY_EDITOR
using System;
using FarAwayHome.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Replaces the circular decorative oasis water with an irregular lake and shore dressing.</summary>
public static class FarAwayHomeMarsLakeV3
{
    const string Oasis = "FAH Mars Oasis and Vegetation";
    const string Folder = "Assets/FarAwayHomeGenerated";
    const string Upgrade = "FAH Mars Lake V3";
    const int Segments = 96;

    [MenuItem("Tools/Far Away Home/World/Upgrade Mars Lake V3")]
    static void UpgradeLake()
    {
        GameObject oasis = GameObject.Find(Oasis);
        if (oasis == null)
        {
            EditorUtility.DisplayDialog("Mars Lake V3","Create the original Mars oasis first.","OK");
            return;
        }
        Transform pool = oasis.transform.Find("Oasis lake and fish");
        Transform original = pool != null ? pool.Find("Shallow water surface (decorative)") : null;
        if (original == null)
        {
            EditorUtility.DisplayDialog("Mars Lake V3","The original lake water surface was not found.","OK");
            return;
        }
        if (pool.Find(Upgrade) != null)
        {
            Selection.activeGameObject = pool.Find(Upgrade).gameObject;
            EditorUtility.DisplayDialog("Mars Lake V3","Already installed. Select the V3 group to inspect it.","OK");
            return;
        }
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets","FarAwayHomeGenerated");
        Material water = WaterMaterial();
        Material bank = SolidMaterial("FAH V3 Rust Shore",new Color(.37f,.20f,.15f));
        Material pebble = SolidMaterial("FAH V3 Pebbles",new Color(.24f,.18f,.17f));
        Material reeds = SolidMaterial("FAH V3 Shore Reeds",new Color(.33f,.37f,.24f));
        float[] radii = new float[Segments];
        for (int i=0;i<Segments;i++)
        {
            float a=i*2f*Mathf.PI/Segments;
            // Seamless low-frequency harmonic noise for a gently irregular outline.
            radii[i]=11.5f+1.1f*Mathf.Sin(a*3f+.6f)+.65f*Mathf.Sin(a*5f+1.2f)+.35f*Mathf.Sin(a*9f+.2f);
        }
        GameObject root = new GameObject(Upgrade);
        Undo.RegisterCreatedObjectUndo(root,"Create Mars Lake V3");
        root.transform.SetParent(pool,false);
        // Align with existing lake: works whether or not the basin fix has been run.
        root.transform.localPosition=original.localPosition;
        root.transform.localRotation=original.localRotation;
        GameObject surface = MeshObject(root.transform,"Irregular blue-green water",WaterMesh(radii),water);
        surface.AddComponent<MarsLakeWaterMotion>();
        // Thin rim lies near water level. Terrain intersections remain possible on steep slopes.
        GameObject rim = MeshObject(root.transform,"Natural shoreline",ShoreMesh(radii),bank);
        rim.transform.localPosition=Vector3.down*.055f;
        Transform details = new GameObject("Shoreline pebbles and reeds").transform;
        details.SetParent(root.transform,false);
        System.Random rng=new System.Random(81142);
        for(int i=0;i<85;i++)
        {
            float a=(i+Range(rng,-.4f,.4f))*Mathf.PI*2f/85f;
            float r=RadiusAt(a)+Range(rng,.45f,2.6f);
            Vector3 pos=new Vector3(Mathf.Cos(a)*r,Range(rng,-.10f,.03f),Mathf.Sin(a)*r);
            if(i%5==0)
            {
                Transform tuft=new GameObject("Shore reed tuft").transform;
                tuft.SetParent(details,false);
                tuft.localPosition=pos;
                for(int k=0;k<4;k++)
                {
                    float h=Range(rng,.3f,.85f);
                    Primitive(tuft,"Reed",PrimitiveType.Cube,reeds,
                        new Vector3(Range(rng,-.13f,.13f),h*.5f,Range(rng,-.13f,.13f)),
                        new Vector3(.045f,h,.045f),false);
                }
            }
            else
            {
                Primitive(details,"Small shore pebble",PrimitiveType.Sphere,pebble,
                    pos,new Vector3(Range(rng,.25f,.85f),Range(rng,.12f,.32f),Range(rng,.25f,.65f)),false);
            }
        }
        Undo.RecordObject(original.gameObject,"Hide old circular lake");
        original.gameObject.SetActive(false);
        // Original fish remain animated in the pool, and their relative depths are unchanged.
        EditorSceneManager.MarkSceneDirty(oasis.scene);
        Selection.activeGameObject=root;
        EditorUtility.DisplayDialog("Mars Lake V3",
            "Created irregular water, subtle motion, a shoreline rim, reeds and pebbles. " +
            "The original circular lake is hidden, not deleted. " +
            "Inspect for terrain intersections and save the scene. Fish and missions are unchanged.","OK");
    }

    static float RadiusAt(float a)
    { return 11.5f+1.1f*Mathf.Sin(a*3f+.6f)+.65f*Mathf.Sin(a*5f+1.2f)+.35f*Mathf.Sin(a*9f+.2f); }
    static float Range(System.Random rng,float a,float b)
    { return a+(float)rng.NextDouble()*(b-a); }

    static Mesh WaterMesh(float[] radii)
    {
        Vector3[] v=new Vector3[Segments+1];
        Vector2[] uv=new Vector2[v.Length];
        int[] t=new int[Segments*3];
        uv[0]=new Vector2(.5f,.5f);
        for(int i=0;i<Segments;i++)
        {
            float a=i*Mathf.PI*2f/Segments;
            v[i+1]=new Vector3(Mathf.Cos(a)*radii[i],0f,Mathf.Sin(a)*radii[i]);
            uv[i+1]=new Vector2(.5f+v[i+1].x/30f,.5f+v[i+1].z/30f);
            t[i*3]=0; t[i*3+1]=(i+1)%Segments+1; t[i*3+2]=i+1;
        }
        Mesh mesh=new Mesh { name="FAH V3 Irregular Water" };
        mesh.vertices=v; mesh.uv=uv; mesh.triangles=t;
        mesh.RecalculateNormals(); mesh.RecalculateBounds();
        return mesh;
    }
    static Mesh ShoreMesh(float[] radii)
    {
        Vector3[] v=new Vector3[Segments*2];
        Vector2[] uv=new Vector2[v.Length];
        int[] t=new int[Segments*6];
        for(int i=0;i<Segments;i++)
        {
            float a=i*Mathf.PI*2f/Segments;
            Vector3 dir=new Vector3(Mathf.Cos(a),0f,Mathf.Sin(a));
            v[i*2]=dir*(radii[i]-.12f);
            v[i*2+1]=dir*(radii[i]+RangeWidth(a));
            uv[i*2]=new Vector2((float)i/Segments,0f);
            uv[i*2+1]=new Vector2((float)i/Segments,1f);
            int next=(i+1)%Segments;
            int k=i*6;
            t[k]=i*2; t[k+1]=next*2; t[k+2]=i*2+1;
            t[k+3]=i*2+1; t[k+4]=next*2; t[k+5]=next*2+1;
        }
        Mesh mesh=new Mesh { name="FAH V3 Shore Rim" };
        mesh.vertices=v; mesh.uv=uv; mesh.triangles=t;
        mesh.RecalculateNormals(); mesh.RecalculateBounds();
        return mesh;
    }
    static float RangeWidth(float a) { return 1.2f+.45f*Mathf.Sin(a*7f); }
    static GameObject MeshObject(Transform parent,string name,Mesh mesh,Material mat)
    {
        GameObject go=new GameObject(name);
        go.transform.SetParent(parent,false);
        go.AddComponent<MeshFilter>().sharedMesh=mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial=mat;
        return go;
    }
    static void Primitive(Transform parent,string name,PrimitiveType type,Material mat,
        Vector3 pos,Vector3 scale,bool collision)
    {
        GameObject go=GameObject.CreatePrimitive(type);
        go.name=name;
        go.transform.SetParent(parent,false);
        go.transform.localPosition=pos;
        go.transform.localScale=scale;
        go.GetComponent<Renderer>().sharedMaterial=mat;
        if(!collision) UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
    }
    static Material SolidMaterial(string name,Color color)
    {
        string path=Folder+"/"+name+".mat";
        Material existing=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(existing!=null) return existing;
        Shader shader=Shader.Find("Universal Render Pipeline/Lit");
        if(shader==null) shader=Shader.Find("Standard");
        Material mat=new Material(shader) { name=name };
        mat.color=color;
        AssetDatabase.CreateAsset(mat,path);
        return mat;
    }
    static Material WaterMaterial()
    {
        string path=Folder+"/FAH V3 Blue Green Water.mat";
        Material existing=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(existing!=null) return existing;
        Shader shader=Shader.Find("Universal Render Pipeline/Lit");
        bool urp=shader!=null;
        if(shader==null) shader=Shader.Find("Standard");
        Material mat=new Material(shader) { name="FAH V3 Blue Green Water" };
        Color tint=new Color(.055f,.34f,.39f,.78f);
        mat.color=tint;
        if(urp)
        {
            mat.SetFloat("_Surface",1f);
            mat.SetFloat("_Blend",0f);
            mat.SetFloat("_SrcBlend",(float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend",(float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite",0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue=(int)UnityEngine.Rendering.RenderQueue.Transparent;
            mat.SetColor("_BaseColor",tint);
            if(mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness",.82f);
        }
        else
        {
            mat.SetFloat("_Mode",3f);
            mat.SetInt("_SrcBlend",(int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend",(int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite",0);
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.EnableKeyword("_ALPHABLEND_ON");
            mat.renderQueue=(int)UnityEngine.Rendering.RenderQueue.Transparent;
        }
        AssetDatabase.CreateAsset(mat,path);
        return mat;
    }
}
#endif
