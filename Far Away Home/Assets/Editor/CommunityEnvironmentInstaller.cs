using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
namespace FarAwayHome.Editor
{
    public static class CommunityEnvironmentInstaller
    {
        const string Root="Assets/ThirdParty/CommunityEnvironments/";
        [Serializable] class Pack { public string name; public Surface[] materials; }
        [Serializable] class Surface
        {
            public string name;
            public float[] color;
            public string @base,normal,alpha;
            public float roughness;
        }
        static string Safe(string text)=>string.Concat(text.Select(c=>char.IsLetterOrDigit(c)||c=='_'||c=='-'?c:'_'));
        [MenuItem("Tools/Far Away Home/Environment/Prepare supplied community assets")]
        public static void BuildAll()
        {
            foreach(string directory in Directory.GetDirectories(Root))
            {
                string json=directory+"/materials.json";
                if(!File.Exists(json))continue;
                Build(directory.Replace('\\','/'),JsonUtility.FromJson<Pack>(File.ReadAllText(json)));
            }
            AssetDatabase.SaveAssets();
            Debug.Log("Prepared six community environment prefabs, URP materials, lounge furniture and grass clump.");
        }
        public static void RebuildLounge()
        {
            string folder=Root+"living-room";
            Build(folder,JsonUtility.FromJson<Pack>(File.ReadAllText(folder+"/materials.json")));
            AssetDatabase.SaveAssets();
        }
        public static void BuildCharacterPack(string folder,string variant)
        {
            Directory.CreateDirectory(folder+"/Textures");
            Build(folder,JsonUtility.FromJson<Pack>(File.ReadAllText(folder+"/"+variant+".json")),variant);
        }
        public static void BuildSharedLounge()
        {
            string folder=Root+"living-room";
            var source=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(folder+"/Environment.fbx"));
            var lounge=new GameObject("BlenderItUp · shared lounge furniture");
            try
            {
                GameObject Pieces(string label,Func<MeshFilter,bool> choose,float size)
                {
                    var group=new GameObject(label);
                    foreach(var mesh in source.GetComponentsInChildren<MeshFilter>().Where(choose))
                    {
                        var original=mesh.GetComponent<MeshRenderer>();if(!original)continue;
                        var copy=new GameObject(mesh.name,typeof(MeshFilter),typeof(MeshRenderer));
                        copy.transform.SetParent(group.transform,false);copy.transform.SetPositionAndRotation(mesh.transform.position,mesh.transform.rotation);copy.transform.localScale=mesh.transform.lossyScale;
                        copy.GetComponent<MeshFilter>().sharedMesh=mesh.sharedMesh;
                        copy.GetComponent<MeshRenderer>().sharedMaterials=original.sharedMaterials.Select(m=>AssetDatabase.LoadAssetAtPath<Material>(folder+"/Materials/"+Safe(m.name)+".mat")??m).ToArray();
                    }
                    if(group.GetComponentsInChildren<Renderer>().Length==0){UnityEngine.Object.DestroyImmediate(group);return null;}
                    Normalize(group,size,false);return group;
                }
                var sofa=Pieces("sofa_base south",m=>m.name.StartsWith("triple_sofa"),4.8f);
                if(!sofa)throw new Exception("Sofa source missing.");
                sofa.transform.SetParent(lounge.transform,false);sofa.transform.localPosition=new Vector3(0,0,-2.4f);sofa.transform.localRotation=Quaternion.Euler(0,90,0);
                var north=UnityEngine.Object.Instantiate(sofa,lounge.transform);north.name="sofa_base north";north.transform.localPosition=new Vector3(0,0,2.4f);north.transform.localRotation=Quaternion.Euler(0,-90,0);
                var table=Pieces("Wood coffee table",m=>m.GetComponent<MeshRenderer>()&&m.GetComponent<MeshRenderer>().sharedMaterials.Any(s=>s&&s.name.Contains("GCT")),1.7f);
                if(table)table.transform.SetParent(lounge.transform,false);
                foreach(var item in new[]{sofa,north,table}.Where(x=>x))
                {
                    var renderers=item.GetComponentsInChildren<Renderer>();var b=renderers[0].bounds;foreach(var rr in renderers)b.Encapsulate(rr.bounds);
                    var collider=item.AddComponent<BoxCollider>();collider.center=item.transform.InverseTransformPoint(b.center);
                    // Bounds are axis-aligned in world space. Convert their eight corners
                    // into this rotated local space to preserve a correct box footprint.
                    var local=new Bounds(collider.center,Vector3.zero);
                    for(int i=0;i<8;i++)local.Encapsulate(item.transform.InverseTransformPoint(b.center+Vector3.Scale(b.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1))));
                    collider.center=local.center;collider.size=local.size;
                }
                PrefabUtility.SaveAsPrefabAsset(lounge,folder+"/SharedLoungeFurniture.prefab");
                Debug.Log("Installed selected sofas and coffee table; original enclosing architecture excluded.");
            }
            finally{UnityEngine.Object.DestroyImmediate(source);UnityEngine.Object.DestroyImmediate(lounge);}
        }
        static Texture2D Texture(string folder,string relative)=>string.IsNullOrEmpty(relative)?null:AssetDatabase.LoadAssetAtPath<Texture2D>(folder+"/"+relative);
        static void Build(string folder,Pack pack,string modelName="Environment")
        {
            var bases=new HashSet<string>(pack.materials.Where(m=>!string.IsNullOrEmpty(m.@base)).Select(m=>m.@base));
            var normals=new HashSet<string>(pack.materials.Where(m=>!string.IsNullOrEmpty(m.normal)).Select(m=>m.normal));
            foreach(var file in Directory.GetFiles(folder+"/Textures","*.png"))
            {
                string path=file.Replace('\\','/');
                var importer=AssetImporter.GetAtPath(path) as TextureImporter;
                if(!importer)continue;
                bool normal=normals.Contains("Textures/"+Path.GetFileName(path))&&!bases.Contains("Textures/"+Path.GetFileName(path));
                var desired=normal?TextureImporterType.NormalMap:TextureImporterType.Default;
                if(importer.textureType==desired&&importer.maxTextureSize==2048&&importer.mipmapEnabled&&importer.streamingMipmaps&&importer.textureCompression==TextureImporterCompression.CompressedHQ&&importer.anisoLevel==4&&!importer.isReadable)continue;
                importer.textureType=desired;
                importer.maxTextureSize=2048;importer.mipmapEnabled=true;importer.streamingMipmaps=true;
                importer.textureCompression=TextureImporterCompression.CompressedHQ;importer.anisoLevel=4;
                importer.isReadable=false;importer.SaveAndReimport();
            }
            Directory.CreateDirectory(folder+"/Materials");
            var surfaces=new Dictionary<string,Material>();
            foreach(var surface in pack.materials)
            {
                string path=folder+"/Materials/"+Safe(surface.name)+".mat";
                var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
                if(!mat){mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(mat,path);}
                mat.enableInstancing=true;
                mat.color=surface.color!=null&&surface.color.Length>=3?new Color(surface.color[0],surface.color[1],surface.color[2],1):Color.white;
                mat.SetFloat("_Smoothness",Mathf.Clamp01(1-surface.roughness));mat.SetFloat("_Metallic",0);
                var albedo=Texture(folder,surface.@base);
                if(albedo)
                {
                    if(!string.IsNullOrEmpty(surface.alpha))albedo=PackAlpha(folder,surface.@base,surface.alpha);
                    mat.SetTexture("_BaseMap",albedo);
                    // A texture already encodes the authored color.
                    mat.SetColor("_BaseColor",Color.white);
                }
                if(!string.IsNullOrEmpty(surface.normal)&&!bases.Contains(surface.normal))
                {mat.SetTexture("_BumpMap",Texture(folder,surface.normal));mat.EnableKeyword("_NORMALMAP");mat.SetFloat("_BumpScale",.65f);}
                if(!string.IsNullOrEmpty(surface.alpha))
                {mat.SetFloat("_AlphaClip",1);mat.SetFloat("_Cutoff",.42f);mat.SetFloat("_Cull",0);mat.EnableKeyword("_ALPHATEST_ON");mat.renderQueue=(int)RenderQueue.AlphaTest;}
                EditorUtility.SetDirty(mat);surfaces[surface.name]=mat;
            }
            var model=AssetDatabase.LoadAssetAtPath<GameObject>(folder+"/"+modelName+".fbx");
            if(!model){Debug.LogError("Missing converted model: "+folder);return;}
            var root=UnityEngine.Object.Instantiate(model);root.name=pack.name;
            try
            {
                foreach(var renderer in root.GetComponentsInChildren<Renderer>())
                {
                    renderer.sharedMaterials=renderer.sharedMaterials.Select(m=>m&&surfaces.TryGetValue(m.name,out var replacement)?replacement:m).ToArray();
                    renderer.receiveShadows=true;
                }
                PrefabUtility.SaveAsPrefabAsset(root,folder+"/"+modelName+".prefab");
                if(pack.name=="living-room")
                {
                    // Keep the actual house architecture and interactions. Bring in
                    // furniture, not the downloaded room's enclosing walls/windows.
                    foreach(var mesh in root.GetComponentsInChildren<MeshFilter>().ToArray())
                        if(new[]{"Cube","Cube.001","Cube.002","Cube.003","Window","Window.001","Window.002"}.Contains(mesh.name))
                            UnityEngine.Object.DestroyImmediate(mesh.gameObject);
                    Normalize(root,7.6f,false);
                    foreach(var mesh in root.GetComponentsInChildren<MeshFilter>())
                    {
                        var bounds=mesh.sharedMesh.bounds;
                        if(bounds.size.x>.6f&&bounds.size.y>.25f&&bounds.size.z>.4f)
                        {var collider=mesh.gameObject.AddComponent<BoxCollider>();collider.center=bounds.center;collider.size=bounds.size;}
                    }
                    MergeFurniture(root,folder);
                    root.name="BlenderItUp · furnished shared lounge";
                    PrefabUtility.SaveAsPrefabAsset(root,folder+"/SharedLoungeFurniture.prefab");
                }
                if(pack.name=="simple-grass-chunks")
                {
                    var clump=root.GetComponentsInChildren<MeshFilter>().FirstOrDefault(m=>m.name=="r12_a");
                    if(clump)
                    {
                        var grass=new GameObject("3dhdscan · irrigated grass clump");
                        var visual=UnityEngine.Object.Instantiate(clump.gameObject,grass.transform,true);
                        Normalize(grass,.42f,true);
                        foreach(var renderer in grass.GetComponentsInChildren<Renderer>())
                        {renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=true;}
                        PrefabUtility.SaveAsPrefabAsset(grass,folder+"/IrrigatedGrassClump.prefab");
                        UnityEngine.Object.DestroyImmediate(grass);
                    }
                }
            }
            finally{UnityEngine.Object.DestroyImmediate(root);}
        }
        static void Normalize(GameObject root,float target,bool height)
        {
            var renderers=root.GetComponentsInChildren<Renderer>();
            if(renderers.Length==0)return;
            var bounds=renderers[0].bounds;foreach(var r in renderers)bounds.Encapsulate(r.bounds);
            float factor=target/Mathf.Max(.01f,height?bounds.size.y:Mathf.Max(bounds.size.x,bounds.size.z));
            var wrapper=new GameObject("Normalized layout").transform;wrapper.SetParent(root.transform,false);
            foreach(var child in root.transform.Cast<Transform>().Where(t=>t!=wrapper).ToArray())child.SetParent(wrapper,true);
            wrapper.localScale*=factor;
            wrapper.position-=new Vector3(bounds.center.x,bounds.min.y,bounds.center.z)*factor;
        }
        static void MergeFurniture(GameObject root,string folder)
        {
            Directory.CreateDirectory(folder+"/Meshes");
            var filters=root.GetComponentsInChildren<MeshFilter>();
            var groups=new Dictionary<Material,List<CombineInstance>>();
            foreach(var filter in filters)
            {
                var renderer=filter.GetComponent<MeshRenderer>();
                if(!renderer||!filter.sharedMesh)continue;
                for(int s=0;s<Mathf.Min(filter.sharedMesh.subMeshCount,renderer.sharedMaterials.Length);s++)
                {
                    var mat=renderer.sharedMaterials[s];if(!mat)continue;
                    if(!groups.TryGetValue(mat,out var parts))groups[mat]=parts=new List<CombineInstance>();
                    parts.Add(new CombineInstance{mesh=filter.sharedMesh,subMeshIndex=s,transform=root.transform.worldToLocalMatrix*filter.transform.localToWorldMatrix});
                }
                var box=filter.GetComponent<BoxCollider>();
                if(box)
                {
                    var collision=new GameObject(filter.name+" collision").transform;collision.SetParent(root.transform,false);
                    collision.SetPositionAndRotation(filter.transform.position,filter.transform.rotation);collision.localScale=filter.transform.lossyScale;
                    var copy=collision.gameObject.AddComponent<BoxCollider>();copy.center=box.center;copy.size=box.size;
                }
            }
            int index=0;
            foreach(var group in groups)
            {
                var mesh=new Mesh{indexFormat=IndexFormat.UInt32,name="Lounge material group "+index};
                mesh.CombineMeshes(group.Value.ToArray(),true,true);
                string path=folder+"/Meshes/Lounge_"+index+".asset";var existing=AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if(existing){EditorUtility.CopySerialized(mesh,existing);UnityEngine.Object.DestroyImmediate(mesh);mesh=existing;}
                else AssetDatabase.CreateAsset(mesh,path);
                var go=new GameObject(mesh.name,typeof(MeshFilter),typeof(MeshRenderer));go.transform.SetParent(root.transform,false);
                go.GetComponent<MeshFilter>().sharedMesh=mesh;go.GetComponent<MeshRenderer>().sharedMaterial=group.Key;index++;
            }
            foreach(var filter in filters)UnityEngine.Object.DestroyImmediate(filter.gameObject);
        }
        static Texture2D PackAlpha(string folder,string color,string opacity)
        {
            string output=folder+"/Textures/"+Safe(Path.GetFileNameWithoutExtension(color))+"_RGBA.png";
            if(File.Exists(output))return AssetDatabase.LoadAssetAtPath<Texture2D>(output);
            var baseImage=new Texture2D(2,2);baseImage.LoadImage(File.ReadAllBytes(folder+"/"+color));
            var alphaImage=new Texture2D(2,2);alphaImage.LoadImage(File.ReadAllBytes(folder+"/"+opacity));
            var pixels=baseImage.GetPixels32();var mask=alphaImage.GetPixels32();
            for(int y=0;y<baseImage.height;y++)for(int x=0;x<baseImage.width;x++)
            {int ax=x*alphaImage.width/baseImage.width,ay=y*alphaImage.height/baseImage.height;pixels[y*baseImage.width+x].a=mask[ay*alphaImage.width+ax].r;}
            baseImage.SetPixels32(pixels);File.WriteAllBytes(output,baseImage.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(baseImage);UnityEngine.Object.DestroyImmediate(alphaImage);
            AssetDatabase.ImportAsset(output);
            var importer=(TextureImporter)AssetImporter.GetAtPath(output);importer.alphaIsTransparency=true;importer.mipmapEnabled=true;importer.streamingMipmaps=true;importer.maxTextureSize=1024;importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(output);
        }
    }
}
