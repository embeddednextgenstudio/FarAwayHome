using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
namespace FarAwayHome.Editor
{
    public static class HomeFurnitureFinish
    {
        const string Root="Assets/ThirdParty/WorldAdditions/HomeFinishes";
        static Material Mat(string name,Color color,float metal,float smooth,Color emission)
        {
            string path=Root+"/"+name+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);if(!m){m=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(m,path);}
            m.SetColor("_BaseColor",color);m.SetFloat("_Metallic",metal);m.SetFloat("_Smoothness",smooth);m.enableInstancing=true;
            if(emission.maxColorComponent>0){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",emission);}EditorUtility.SetDirty(m);return m;
        }
        public static string FinishBed()
        {
            Directory.CreateDirectory(Root);string path="Assets/ThirdParty/WorldAdditions/Resources/WorldAdditions/scifi-ish-bed.prefab";var prefab=PrefabUtility.LoadPrefabContents(path);
            try
            {
                var frame=Mat("Bed brushed midnight alloy",new Color(.055f,.075f,.11f),.65f,.3f,Color.black);
                var cloth=Mat("Bed indigo woven fabric",new Color(.075f,.035f,.16f),0,.16f,Color.black);
                var pillow=Mat("Bed violet upholstery",new Color(.18f,.065f,.24f),0,.2f,Color.black);
                var trim=Mat("Bed cyan edge light",new Color(0,.35f,.6f),.3f,.4f,new Color(0,.7f,1.2f));
                var weave=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ThirdParty/CompanionRepairs/OriginalMaterials/Fabric.asset");if(weave){cloth.SetTexture("_BaseMap",weave);cloth.SetTextureScale("_BaseMap",Vector2.one*5);pillow.SetTexture("_BaseMap",weave);}
                foreach(var filter in prefab.GetComponentsInChildren<MeshFilter>())
                {
                    if(filter.name.StartsWith("Cyan frame trim",StringComparison.Ordinal))continue;
                    var renderer=filter.GetComponent<MeshRenderer>();if(!renderer)continue;var source=filter.sharedMesh;var mesh=UnityEngine.Object.Instantiate(source);var vertices=mesh.vertices;var bounds=renderer.bounds;var groups=new[]{new List<int>(),new List<int>(),new List<int>()};var triangles=source.triangles;
                    for(int i=0;i<triangles.Length;i+=3){float y=(filter.transform.TransformPoint(vertices[triangles[i]]).y+filter.transform.TransformPoint(vertices[triangles[i+1]]).y+filter.transform.TransformPoint(vertices[triangles[i+2]]).y)/3;float t=Mathf.InverseLerp(bounds.min.y,bounds.max.y,y);int group=t<.28f?0:t>.72f?2:1;groups[group].Add(triangles[i]);groups[group].Add(triangles[i+1]);groups[group].Add(triangles[i+2]);}
                    mesh.subMeshCount=3;for(int i=0;i<3;i++)mesh.SetTriangles(groups[i],i);string meshPath=Root+"/FinishedBed.asset";var existing=AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(meshPath);if(existing){EditorUtility.CopySerialized(mesh,existing);UnityEngine.Object.DestroyImmediate(mesh);}else AssetDatabase.CreateAsset(mesh,meshPath);filter.sharedMesh=AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(meshPath);renderer.sharedMaterials=new[]{frame,cloth,pillow};
                }
                foreach(int side in new[]{-1,1})if(!prefab.transform.Find("Cyan frame trim "+side)){var strip=GameObject.CreatePrimitive(PrimitiveType.Cube);strip.name="Cyan frame trim "+side;UnityEngine.Object.DestroyImmediate(strip.GetComponent<Collider>());strip.transform.SetParent(prefab.transform,false);strip.transform.localPosition=new Vector3(side*.615f,.23f,0);strip.transform.localScale=new Vector3(.018f,.025f,1.8f);strip.GetComponent<Renderer>().sharedMaterial=trim;}
                PrefabUtility.SaveAsPrefabAsset(prefab,path);AssetDatabase.SaveAssets();return "Supplied bed: original geometry retained, three authored surface groups and emissive cyan frame trim; no lights added.";
            }
            finally{PrefabUtility.UnloadPrefabContents(prefab);}
        }
        public static string FinishDisplay()
        {
            string folder="Assets/ThirdParty/WorldAdditions/scifi-display-earth/Textures";Directory.CreateDirectory(folder);
            string source="Library/WorldAssetReview/scifi-display-earth/textures/";foreach(var kind in new[]{"BaseColor","Emissive","Normal"})
            {
                string name="SM_screen_T_bed_display_"+kind+".1001.png";string target=folder+"/"+name;File.Copy(source+name,target,true);AssetDatabase.ImportAsset(target,ImportAssetOptions.ForceSynchronousImport);var importer=(TextureImporter)AssetImporter.GetAtPath(target);importer.maxTextureSize=1024;importer.textureCompression=TextureImporterCompression.Compressed;if(kind=="Normal")importer.textureType=TextureImporterType.NormalMap;importer.SaveAndReimport();
            }
            var material=AssetDatabase.LoadAssetAtPath<Material>("Assets/ThirdParty/WorldAdditions/scifi-display-earth/Materials/T_bed_display.mat");material.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(folder+"/SM_screen_T_bed_display_BaseColor.1001.png"));material.SetColor("_BaseColor",Color.white);material.SetTexture("_BumpMap",AssetDatabase.LoadAssetAtPath<Texture2D>(folder+"/SM_screen_T_bed_display_Normal.1001.png"));material.EnableKeyword("_NORMALMAP");material.SetTexture("_EmissionMap",AssetDatabase.LoadAssetAtPath<Texture2D>(folder+"/SM_screen_T_bed_display_Emissive.1001.png"));material.SetColor("_EmissionColor",Color.white*1.3f);material.EnableKeyword("_EMISSION");material.SetFloat("_Metallic",.35f);material.SetFloat("_Smoothness",.3f);EditorUtility.SetDirty(material);AssetDatabase.SaveAssets();return "Supplied Earth display: recovered provided base-color, normal and emissive maps at 1K; original attribution retained.";
        }
    }
}
