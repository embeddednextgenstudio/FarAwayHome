using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace FarAwayHome.EditorTools
{
internal static class CinematicMaterialAudit
{
    [Serializable] sealed class Inventory {
        public string Scene, UnityVersion, Pipeline, ColorSpace;
        public int ActiveRendererCount, EmptySlots, PrefabsScanned, ModelsScanned, ScenesScanned;
        public List<MaterialRow> Materials = new List<MaterialRow>();
        public List<TextureRow> Textures = new List<TextureRow>();
        public string[] ShaderAssets, ShaderGraphs;
    }
    [Serializable] sealed class MaterialRow {
        public string Name, Path, Shader, Category, Review;
        public long LocalId;
        public int ActiveSlots, ActiveSkinnedSlots;
        public bool Embedded, Transparent, NormalMapped, ColorMapped, MetallicMapped, OcclusionMapped, EmissionMapped;
        public float Metallic, Smoothness;
        public string[] TextureBindings, SceneDependencies, Prefabs, ActiveSamples;
    }
    [Serializable] sealed class TextureRow {
        public string Name, Path, ImportedType, ImportType, Compression, Wrap, Filter;
        public long LocalId;
        public int Width, Height, MaxSize;
        public bool Mipmaps, Srgb;
    }
    sealed class Usage {
        public List<string> Prefabs = new List<string>();
        public int Slots, Skinned;
        public List<string> Samples = new List<string>();
    }

    [MenuItem("Tools/Far Away Home/Graphics/Export Material Inventory")]
    internal static void ChooseFolder()
    {
        var output=EditorUtility.SaveFolderPanel("Export material inventory","","");
        if(!string.IsNullOrEmpty(output))Export(output);
    }

    internal static void Export(string output)
    {
        var scene = SceneManager.GetActiveScene();
        var inventory = new Inventory {
            Scene=scene.path, UnityVersion=Application.unityVersion,
            Pipeline=AssetDatabase.GetAssetPath(GraphicsSettings.currentRenderPipeline),
            ColorSpace=QualitySettings.activeColorSpace.ToString()
        };
        var paths=AssetDatabase.GetAllAssetPaths().Where(p=>p.StartsWith("Assets/",StringComparison.Ordinal)).ToArray();
        inventory.ShaderAssets=paths.Where(p=>p.EndsWith(".shader",StringComparison.OrdinalIgnoreCase)).ToArray();
        inventory.ShaderGraphs=paths.Where(p=>p.EndsWith(".shadergraph",StringComparison.OrdinalIgnoreCase)).ToArray();
        var prefabPaths=paths.Where(p=>p.EndsWith(".prefab",StringComparison.OrdinalIgnoreCase)).ToArray();
        var models=AssetDatabase.FindAssets("t:Model",new[]{"Assets"}).Select(AssetDatabase.GUIDToAssetPath).Distinct().ToArray();
        var scenes=paths.Where(p=>p.EndsWith(".unity",StringComparison.OrdinalIgnoreCase)).ToArray();
        inventory.PrefabsScanned=prefabPaths.Length;
        inventory.ModelsScanned=models.Length;
        inventory.ScenesScanned=scenes.Length;
        var modelIndex=new HashSet<string>(models,StringComparer.Ordinal);
        var usages=new Dictionary<Material,Usage>();
        var materials=new List<Material>();
        foreach(var path in AssetDatabase.FindAssets("t:Material",new[]{"Assets"}).Select(AssetDatabase.GUIDToAssetPath).Concat(models).Distinct())
            foreach(var m in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>()) materials.Add(m);
        foreach(var path in prefabPaths){
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if(prefab==null) continue;
            foreach(var renderer in prefab.GetComponentsInChildren<Renderer>(true))
                foreach(var m in renderer.sharedMaterials){
                    if(!m) continue;
                    materials.Add(m);
                    GetUsage(usages,m).Prefabs.Add(path);
                }
        }
        foreach(var root in scene.GetRootGameObjects())
            foreach(var renderer in root.GetComponentsInChildren<Renderer>(true)){
                inventory.ActiveRendererCount++;
                foreach(var m in renderer.sharedMaterials){
                    if(!m){inventory.EmptySlots++;continue;}
                    materials.Add(m);
                    var u=GetUsage(usages,m);
                    u.Slots++;
                    if(renderer is SkinnedMeshRenderer)u.Skinned++;
                    if(u.Samples.Count<8)u.Samples.Add(root.name+"/"+renderer.name);
                }
            }
        var sceneIndex=new Dictionary<string,List<string>>();
        foreach(var s in scenes)
            foreach(var dependency in AssetDatabase.GetDependencies(s,true)){
                if(!dependency.EndsWith(".mat",StringComparison.OrdinalIgnoreCase) && !modelIndex.Contains(dependency))continue;
                if(!sceneIndex.TryGetValue(dependency,out var owners)){
                    owners=new List<string>();sceneIndex.Add(dependency,owners);
                }
                owners.Add(s);
            }
        var textures=new List<Texture>();
        foreach(var m in materials.Where(m=>m).Distinct().OrderBy(AssetDatabase.GetAssetPath).ThenBy(m=>m.name)){
            var path=AssetDatabase.GetAssetPath(m);
            var u=GetUsage(usages,m);
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(m,out string guid,out long id);
            var entries=new List<string>();
            if(m.shader && m.shader.isSupported)
                foreach(var slot in m.GetTexturePropertyNames()){
                    var tex=m.GetTexture(slot);
                    if(tex==null)continue;
                    textures.Add(tex);
                    entries.Add(slot+" = "+AssetDatabase.GetAssetPath(tex)+" :: "+tex.name);
                }
            bool normal=Map(m,"_BumpMap")||Map(m,"_NormalMap");
            bool color=Map(m,"_BaseMap")||Map(m,"_MainTex");
            bool transparent=m.HasProperty("_Surface")&&m.GetFloat("_Surface")>.5f||m.GetTag("RenderType",false)=="Transparent";
            string shader=m.shader?m.shader.name:"Missing";
            string category=u.Skinned>0?"Character renderer":Classify(path,shader);
            bool embedded=!string.IsNullOrEmpty(path)&&!path.EndsWith(".mat",StringComparison.OrdinalIgnoreCase);
            string review=shader=="Missing"||shader=="Hidden/InternalErrorShader"?"Unsupported or shader missing":
                transparent||u.Skinned>0||shader.IndexOf("UMA",StringComparison.OrdinalIgnoreCase)>=0||m.IsKeywordEnabled("_ALPHATEST_ON")?
                    "Preserve shading and transparency":
                shader.EndsWith("/Lit",StringComparison.Ordinal)&&(!normal||!color)?"Review a scoped variant":"Preserve existing material";
            inventory.Materials.Add(new MaterialRow {
                Name=m.name,Path=path,LocalId=id,Shader=shader,Category=category,Review=review,
                Embedded=embedded,Transparent=transparent,NormalMapped=normal,ColorMapped=color,
                MetallicMapped=Map(m,"_MetallicGlossMap")||Map(m,"_MaskMap"),OcclusionMapped=Map(m,"_OcclusionMap")||Map(m,"_MaskMap"),
                EmissionMapped=Map(m,"_EmissionMap"), Metallic=Float(m,"_Metallic"),Smoothness=Float(m,"_Smoothness"),
                TextureBindings=entries.ToArray(),SceneDependencies=sceneIndex.TryGetValue(path,out var sceneRefs)?sceneRefs.ToArray():Array.Empty<string>(),
                Prefabs=u.Prefabs.Distinct().OrderBy(p=>p).ToArray(),ActiveSamples=u.Samples.ToArray(),ActiveSlots=u.Slots,ActiveSkinnedSlots=u.Skinned
            });
        }
        foreach(var path in AssetDatabase.FindAssets("t:Texture",new[]{"Assets"}).Select(AssetDatabase.GUIDToAssetPath).Distinct())
            foreach(var texture in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Texture>())textures.Add(texture);
        foreach(var t in textures.Where(t=>t).Distinct().OrderBy(AssetDatabase.GetAssetPath).ThenBy(t=>t.name)){
            var path=AssetDatabase.GetAssetPath(t);
            var importer=AssetImporter.GetAtPath(path) as TextureImporter;
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(t,out string guid,out long id);
            inventory.Textures.Add(new TextureRow{
                Name=t.name,Path=path,LocalId=id,Width=t.width,Height=t.height,ImportedType=t.GetType().Name,
                ImportType=importer?importer.textureType.ToString():"Embedded or native",
                Compression=importer?importer.textureCompression.ToString():"Embedded or native",
                MaxSize=importer?importer.maxTextureSize:0, Srgb=importer&&importer.sRGBTexture,
                Mipmaps=importer?importer.mipmapEnabled:t.mipmapCount>1, Wrap=t.wrapMode.ToString(),Filter=t.filterMode.ToString()
            });
        }
        File.WriteAllText(Path.Combine(output,"FAH-Material-Audit.json"),JsonUtility.ToJson(inventory,true));
        using(var file=new StreamWriter(Path.Combine(output,"FAH-Material-Inventory.tsv"),false)){
            file.WriteLine("Name\tPath\tLocalId\tShader\tCategory\tReview\tEmbedded\tTransparent\tActiveSlots\tActiveSkinnedSlots\tColorMapped\tNormalMapped\tMetallicMapped\tOcclusionMapped\tEmissionMapped\tMetallic\tSmoothness\tTextureBindings\tSceneDependencies\tPrefabs\tActiveSamples");
            foreach(var m in inventory.Materials)file.WriteLine(Row(m.Name,m.Path,m.LocalId,m.Shader,m.Category,m.Review,m.Embedded,m.Transparent,m.ActiveSlots,m.ActiveSkinnedSlots,m.ColorMapped,m.NormalMapped,m.MetallicMapped,m.OcclusionMapped,m.EmissionMapped,m.Metallic,m.Smoothness,string.Join(" | ",m.TextureBindings),string.Join(" | ",m.SceneDependencies),string.Join(" | ",m.Prefabs),string.Join(" | ",m.ActiveSamples)));
        }
        using(var file=new StreamWriter(Path.Combine(output,"FAH-Texture-Inventory.tsv"),false)){
            file.WriteLine("Name\tPath\tLocalId\tImportedType\tImportType\tWidth\tHeight\tMaxSize\tCompression\tWrap\tFilter\tMipmaps\tSrgb");
            foreach(var t in inventory.Textures)file.WriteLine(Row(t.Name,t.Path,t.LocalId,t.ImportedType,t.ImportType,t.Width,t.Height,t.MaxSize,t.Compression,t.Wrap,t.Filter,t.Mipmaps,t.Srgb));
        }
        Debug.Log($"{inventory.Materials.Count} materials / {inventory.Textures.Count} textures; {inventory.PrefabsScanned} prefabs, {inventory.ModelsScanned} models and {inventory.ScenesScanned} scenes; {inventory.ActiveRendererCount} loaded renderers, {inventory.EmptySlots} empty slots.");
        Debug.Log($"{inventory.Materials.Count(m=>m.ActiveSlots>0)} active-scene materials; {inventory.Materials.Count(m=>m.Review=="Review a scoped variant")} scoped review candidates; {inventory.Materials.Count(m=>m.Review=="Unsupported or shader missing")} shader failures; {inventory.ShaderAssets.Length} shader assets, {inventory.ShaderGraphs.Length} shader graphs.");
    }

    static Usage GetUsage(Dictionary<Material,Usage> usages,Material material) {
        if(!usages.TryGetValue(material,out var u)){u=new Usage();usages.Add(material,u);}
        return u;
    }
    static string Row(params object[] items)=>string.Join("\t",items.Select(x=>Convert.ToString(x,System.Globalization.CultureInfo.InvariantCulture).Replace('\t',' ').Replace('\r',' ').Replace('\n',' ')));
    static float Float(Material m,string slot){
        if(!m.shader)return -1;
        int index=m.shader.FindPropertyIndex(slot);
        if(index<0)return -1;
        var type=m.shader.GetPropertyType(index);
        return type==ShaderPropertyType.Float||type==ShaderPropertyType.Range?m.GetFloat(slot):-1;
    }
    static bool Map(Material m,string slot)=>m.HasProperty(slot)&&m.GetTexture(slot)!=null;
    static string Classify(string path,string shader){
        if(path.Length==0)return "Built-in or transient";
        string p=path.ToLowerInvariant();
        if(p.Contains("uma")||p.Contains("character")||p.Contains("skin"))return "Character or UMA asset";
        if(p.Contains("vfx")||p.Contains("particle")||shader.IndexOf("Particle",StringComparison.OrdinalIgnoreCase)>=0)return "VFX asset";
        if(p.Contains("weapon")||p.Contains("projectile"))return "Weapon or projectile asset";
        if(p.Contains("rover")||p.Contains("vehicle")||p.Contains("phoenix")||p.Contains("car"))return "Vehicle asset candidate";
        if(p.Contains("disco")||p.Contains("arcade")||p.Contains("club"))return "Entertainment asset candidate";
        if(p.Contains("architecture")||p.Contains("facade")||p.Contains("graphicsv")||p.Contains("textures"))return "Architecture or reusable finish candidate";
        if(p.Contains("terrain")||p.Contains("vegetation")||p.Contains("nature")||p.Contains("dinosaur"))return "Environment asset candidate";
        return "General project material";
    }
}
}

