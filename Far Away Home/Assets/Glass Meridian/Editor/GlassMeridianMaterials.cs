using System.Collections.Generic;
using System.Globalization;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

internal static partial class GlassMeridianBuilder
{
    const string DetailFolder=Folder+"/Surface Materials";

    [MenuItem("Tools/Far Away Home/World/Apply Glass Meridian Surface Detail")]
    static void ApplySurfaceDetail()
    {
        var scene=SceneManager.GetActiveScene();
        if(scene.path!=ScenePath||EditorApplication.isPlaying)return;
        var city=GameObject.Find("GLASS MERIDIAN");
        if(!city)return;
        if(!AssetDatabase.IsValidFolder(DetailFolder))
            AssetDatabase.CreateFolder(Folder,"Surface Materials");
        if(!AssetDatabase.IsValidFolder(DetailFolder+"/UV Meshes"))
            AssetDatabase.CreateFolder(DetailFolder,"UV Meshes");
        var asphaltDetail=Detail("Asphalt",new Color(.91f,.94f,1),.53f,.55f);
        var claddingDetail=Detail("Cladding",new Color(.87f,.93f,1),.40f,.78f);
        var pavingDetail=Detail("Paving",new Color(.85f,.89f,.96f),.30f,.80f);
        if(!asphaltDetail||!claddingDetail||!pavingDetail)
        {Debug.LogError("Glass Meridian surface maps are missing.");return;}
        var meshes=new Dictionary<string,Mesh>();
        int count=0;
        foreach(var renderer in city.GetComponentsInChildren<MeshRenderer>())
        {
            if(!renderer.sharedMaterial||!renderer.TryGetComponent<MeshFilter>(out var filter)||!filter.sharedMesh)continue;
            Material choice;float tile;
            switch(renderer.sharedMaterial.name)
            {
                case "Wet asphalt": choice=asphaltDetail;tile=3;break;
                case "Ceramic pavement": choice=pavingDetail;tile=3;break;
                case "Mineral panel": choice=claddingDetail;tile=3.3f;break;
                case "Blue steel" when renderer.name=="Tower core": choice=claddingDetail;tile=3.3f;break;
                default: continue;
            }
            var source=filter.sharedMesh;
            var scale=renderer.transform.lossyScale;
            string key=source.name+" "+scale.x.ToString("F2",CultureInfo.InvariantCulture)+"x"+
                scale.y.ToString("F2",CultureInfo.InvariantCulture)+"x"+scale.z.ToString("F2",CultureInfo.InvariantCulture)+"-"+tile.ToString("F1",CultureInfo.InvariantCulture);
            if(!meshes.TryGetValue(key,out var mesh))
            {
                string path=DetailFolder+"/UV Meshes/"+key+".asset";
                mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if(!mesh)
                {
                    mesh=Object.Instantiate(source);
                    mesh.name=key;
                    var vertices=mesh.vertices;
                    var normals=mesh.normals;
                    var uv=new Vector2[vertices.Length];
                    for(int i=0;i<uv.Length;i++)
                    {
                        var p=Vector3.Scale(vertices[i],scale)/tile;
                        var n=normals[i];
                        uv[i]=Mathf.Abs(n.y)>.8f?new Vector2(p.x,p.z):
                            Mathf.Abs(n.x)>.8f?new Vector2(p.z,p.y):new Vector2(p.x,p.y);
                    }
                    mesh.uv=uv;mesh.RecalculateTangents();
                    AssetDatabase.CreateAsset(mesh,path);
                }
                meshes[key]=mesh;
            }
            Undo.RecordObject(renderer,"Apply district material");
            Undo.RecordObject(filter,"Apply physically scaled UVs");
            renderer.sharedMaterial=choice;filter.sharedMesh=mesh;
            count++;
        }
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log($"Glass Meridian detailed surfaces: {count} material assignments, {meshes.Count} UV meshes.");
    }

    static Material Detail(string name,Color tint,float smoothness,float normalStrength)
    {
        var color=LoadMap(name+"_BaseColor",false);
        var normal=LoadMap(name+"_Normal",true);
        if(!color||!normal)return null;
        string path=DetailFolder+"/"+name+".mat";
        var material=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!material)
        {
            material=new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(material,path);
        }
        material.SetColor("_BaseColor",tint);material.SetFloat("_Smoothness",smoothness);
        material.SetTexture("_BaseMap",color);material.SetTexture("_BumpMap",normal);
        material.SetFloat("_BumpScale",normalStrength);material.EnableKeyword("_NORMALMAP");
        EditorUtility.SetDirty(material);
        return material;
    }

    static Texture2D LoadMap(string name,bool normal)
    {
        string path=Folder+"/Textures/"+name+".png";
        var importer=AssetImporter.GetAtPath(path) as TextureImporter;
        if(!importer)return null;
        var type=normal?TextureImporterType.NormalMap:TextureImporterType.Default;
        if(importer.textureType!=type||importer.sRGBTexture==normal||
            importer.wrapMode!=TextureWrapMode.Repeat||importer.anisoLevel!=8||importer.maxTextureSize!=1024)
        {
            importer.textureType=type;importer.sRGBTexture=!normal;
            importer.wrapMode=TextureWrapMode.Repeat;importer.anisoLevel=8;
            importer.maxTextureSize=1024;importer.mipmapEnabled=true;
            importer.textureCompression=TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }
}
