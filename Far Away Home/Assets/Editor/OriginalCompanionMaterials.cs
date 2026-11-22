using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using FarAwayHome.Gameplay;
namespace FarAwayHome.Editor
{
    public static class OriginalCompanionMaterials
    {
        const string Root="Assets/ThirdParty/CompanionRepairs/OriginalMaterials";
        static Texture2D Texture(string kind)
        {
            string path=Root+"/"+kind+".asset";var old=AssetDatabase.LoadAssetAtPath<Texture2D>(path);if(old)return old;
            const int size=256;var map=new Texture2D(size,size,TextureFormat.RGBA32,true,kind=="PoreNormal"){name=kind,wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Trilinear};var pixels=new Color[size*size];
            for(int y=0;y<size;y++)for(int x=0;x<size;x++)
            {
                float u=(x+.5f)/size,v=(y+.5f)/size;float noise=Mathf.PerlinNoise(u*37.3f+17,v*37.3f+11);Color c;
                if(kind=="PoreNormal"){float dx=Mathf.PerlinNoise(u*41+1,v*41)-Mathf.PerlinNoise(u*41-.3f,v*41);float dy=Mathf.PerlinNoise(u*41,v*41+1)-Mathf.PerlinNoise(u*41,v*41-.3f);c=new Color(.5f+dx*.12f,.5f+dy*.12f,1,1);}
                else if(kind=="Iris") {float d=Vector2.Distance(new Vector2(u,v),Vector2.one*.5f);float angle=Mathf.Atan2(v-.5f,u-.5f);float rays=.6f+.4f*Mathf.Sin(angle*73+noise*8);c=d<.075f?new Color(.008f,.012f,.016f):d<.21f?Color.Lerp(new Color(.04f,.15f,.19f),new Color(.22f,.55f,.57f),rays):new Color(.9f,.87f,.83f);}
                else if(kind=="Hair") {float strand=Mathf.Pow(Mathf.Sin(u*123+noise*1.1f),2);float alpha=Mathf.Clamp01(Mathf.Sin(u*Mathf.PI)*2.3f)*Mathf.SmoothStep(0,1,v*5)*(.45f+.55f*strand);c=new Color(.65f+strand*.35f,.65f+strand*.35f,.65f+strand*.35f,alpha);}
                else if(kind=="Fabric"){float weave=((x%4==0||y%4==0)?-.05f:0);float value=.94f+noise*.04f+weave;c=new Color(value,value,value,1);}
                else{float value=.96f+noise*.04f;c=new Color(value,value,value,1);}
                pixels[y*size+x]=c;
            }
            map.SetPixels(pixels);map.Apply(true,true);AssetDatabase.CreateAsset(map,path);return map;
        }
        public static string Apply(string label)
        {
            Directory.CreateDirectory(Root);var options=Resources.Load<HomeCompanionImports>("CompanionDesigner/Imported Options");var entry=options.Characters.First(c=>c!=null&&(c.Label==label||c.Label.StartsWith(label+" ·")));var model=entry.Model?entry.Model:Resources.Load<GameObject>(entry.ResourceName);string path=AssetDatabase.GetAssetPath(model);
            var prefab=PrefabUtility.LoadPrefabContents(path);int count=0;
            try
            {
                foreach(var renderer in prefab.GetComponentsInChildren<Renderer>(true))
                {
                    if(renderer.name.IndexOf("EyeOcclusion",StringComparison.OrdinalIgnoreCase)>=0||renderer.name.IndexOf("TearLine",StringComparison.OrdinalIgnoreCase)>=0){renderer.enabled=false;continue;}
                    renderer.sharedMaterials=renderer.sharedMaterials.Select((source,index)=>
                    {
                        if(!source)return source;if(source.HasProperty("_BaseMap")&&source.GetTexture("_BaseMap"))return source;
                        string name=source.name;string key=(name+" "+renderer.name).ToLowerInvariant();string safe=string.Concat((label+"_"+name).Select(c=>char.IsLetterOrDigit(c)?c:'_'));string target=Root+"/"+safe+".mat";var material=AssetDatabase.LoadAssetAtPath<Material>(target);
                        if(!material){material=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(material,target);}
                        bool hair=key.Contains("hair")||key.Contains("brow")||key.Contains("lash")||key.Contains("scalp"),eye=key.Contains("eye")||key.Contains("iris")||key.Contains("sclera")||key.Contains("pupil");
                        bool skin=key.Contains("skin")||key.Contains("torso")||key.Contains("face")||key.Contains("body")||key.Contains("arms")||key.Contains("legs")||key.Contains("lips")||key.Contains("ears")||key.Contains("nail");
                        Color tint;float metallic=0,smoothness=.25f;
                        if(hair){tint=new Color(.055f,.025f,.018f);material.SetTexture("_BaseMap",Texture("Hair"));material.SetFloat("_AlphaClip",1);material.SetFloat("_Cutoff",.32f);material.EnableKeyword("_ALPHATEST_ON");material.SetFloat("_Cull",0);material.renderQueue=2450;}
                        else if(eye){tint=Color.white;material.SetTexture("_BaseMap",Texture("Iris"));smoothness=.38f;if(key.Contains("pupil"))tint=new Color(.01f,.015f,.02f);}
                        else if(skin){tint=label=="Hani"?new Color(.70f,.48f,.36f):label=="Helena"?new Color(.72f,.53f,.42f):new Color(.82f,.64f,.52f);if(key.Contains("lip"))tint=new Color(.5f,.18f,.17f);material.SetTexture("_BaseMap",Texture("Skin"));material.SetTextureScale("_BaseMap",Vector2.one*4);material.SetTexture("_BumpMap",Texture("PoreNormal"));material.SetFloat("_BumpScale",.22f);material.EnableKeyword("_NORMALMAP");}
                        else{bool metal=key.Contains("armor")||key.Contains("metal")||key.Contains("plate")||key.Contains("helmet");tint=metal?new Color(.11f,.20f,.25f):key.Contains("top")||key.Contains("cloth")||key.Contains("dress")?new Color(.16f,.045f,.23f):new Color(.035f,.09f,.13f);metallic=metal?.65f:0;material.SetTexture("_BaseMap",Texture("Fabric"));material.SetTextureScale("_BaseMap",Vector2.one*6);}
                        if(key.Contains("teeth"))tint=new Color(.88f,.84f,.76f);
                        material.SetColor("_BaseColor",tint);material.SetFloat("_Metallic",metallic);material.SetFloat("_Smoothness",smoothness);material.enableInstancing=true;EditorUtility.SetDirty(material);count++;return material;
                    }).ToArray();
                }
                PrefabUtility.SaveAsPrefabAsset(prefab,path);
                var skins=prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true);var top=skins.FirstOrDefault(s=>s.name==entry.Top);var bottom=skins.FirstOrDefault(s=>s.name==entry.Bottom);
                if(top)entry.Tops=Enumerable.Repeat(top.sharedMaterial,5).ToArray();if(bottom)entry.Bottoms=Enumerable.Repeat(bottom.sharedMaterial,5).ToArray();
                var hairSkin=skins.FirstOrDefault(s=>s.name==entry.Hair);if(hairSkin){var colors=new[]{new Color(.025f,.02f,.018f),new Color(.13f,.06f,.025f),new Color(.32f,.05f,.02f),new Color(.60f,.40f,.17f),new Color(.72f,.72f,.72f)};entry.HairColors=colors.Select((color,i)=>{string materialPath=Root+"/"+label+"_Hair_"+i+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(materialPath);if(!m){m=new Material(hairSkin.sharedMaterial);AssetDatabase.CreateAsset(m,materialPath);}m.SetColor("_BaseColor",color);EditorUtility.SetDirty(m);return m;}).ToArray();}
                EditorUtility.SetDirty(options);AssetDatabase.SaveAssets();return label+": assigned "+count+" authored skin/eye/hair/fabric/armor material slots; original meshes retained.";
            }
            finally{PrefabUtility.UnloadPrefabContents(prefab);}
        }
    }
}
