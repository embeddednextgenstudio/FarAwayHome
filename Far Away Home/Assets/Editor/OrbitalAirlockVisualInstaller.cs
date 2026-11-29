using UnityEditor;
using UnityEngine;
using System.IO;
public static class OrbitalAirlockVisualInstaller
{
 static Texture TextureOf(Material m,params string[] names)
 {
  foreach(var n in names)if(m.HasProperty(n)&&m.GetTexture(n))return m.GetTexture(n);
  return null;
 }
 [MenuItem("Tools/Far Away Home/Space/Install Airlock Visuals")]
 public static void Install()
 {
  const string source="Assets/Sci Fi Modular Pack/Prefabs/";
  const string target="Assets/Resources/WorldAdditions/AirlockVisuals";
  Directory.CreateDirectory(target);AssetDatabase.Refresh();
  var shader=Shader.Find("Universal Render Pipeline/Lit");
  if(!shader){Debug.LogError("URP Lit shader missing.");return;}
  int count=0;
  foreach(string name in new[]{"Wall12","TopWall4","Floor1","DoorFrame","Door","Light1"})
  {
   var asset=AssetDatabase.LoadAssetAtPath<GameObject>(source+name+".prefab");
   if(!asset){Debug.LogWarning("Airlock visual missing: "+name);continue;}
   var obj=(GameObject)PrefabUtility.InstantiatePrefab(asset);
   try{
    foreach(var c in obj.GetComponentsInChildren<Collider>(true))c.enabled=false;
    foreach(var b in obj.GetComponentsInChildren<MonoBehaviour>(true))if(b)b.enabled=false;
    foreach(var a in obj.GetComponentsInChildren<Animator>(true))a.enabled=false;
    foreach(var renderer in obj.GetComponentsInChildren<Renderer>(true))
    {
     var materials=renderer.sharedMaterials;
     for(int i=0;i<materials.Length;i++)
     {
      var original=materials[i];if(!original)continue;
      string key=AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(original));
      if(string.IsNullOrEmpty(key))key=name+"_"+renderer.name+"_"+i;
      foreach(char invalid in Path.GetInvalidFileNameChars())key=key.Replace(invalid,'_');
      string materialPath=target+"/URP_"+key+".mat";
      var converted=AssetDatabase.LoadAssetAtPath<Material>(materialPath);
      if(!converted){converted=new Material(shader);AssetDatabase.CreateAsset(converted,materialPath);}
      converted.shader=shader;
      Texture albedo=TextureOf(original,"_BaseMap","_MainTex","_BaseColorMap");
      Texture normal=TextureOf(original,"_BumpMap","_NormalMap");
      Texture metallic=TextureOf(original,"_MetallicGlossMap","_MetallicMap");
      Texture emission=TextureOf(original,"_EmissionMap","_EmissiveColorMap");
      converted.SetTexture("_BaseMap",albedo);
      converted.SetColor("_BaseColor",original.HasProperty("_BaseColor")?original.GetColor("_BaseColor"):original.HasProperty("_Color")?original.GetColor("_Color"):Color.white);
      if(original.HasProperty("_MainTex")){converted.SetTextureScale("_BaseMap",original.GetTextureScale("_MainTex"));converted.SetTextureOffset("_BaseMap",original.GetTextureOffset("_MainTex"));}
      converted.SetTexture("_BumpMap",normal);if(normal)converted.EnableKeyword("_NORMALMAP");else converted.DisableKeyword("_NORMALMAP");
      converted.SetTexture("_MetallicGlossMap",metallic);if(metallic)converted.EnableKeyword("_METALLICSPECGLOSSMAP");else converted.DisableKeyword("_METALLICSPECGLOSSMAP");
      converted.SetFloat("_Metallic",original.HasProperty("_Metallic")?original.GetFloat("_Metallic"):.35f);
      converted.SetFloat("_Smoothness",original.HasProperty("_Smoothness")?original.GetFloat("_Smoothness"):original.HasProperty("_Glossiness")?original.GetFloat("_Glossiness"):.45f);
      converted.SetTexture("_EmissionMap",emission);
      Color ec=original.HasProperty("_EmissionColor")?original.GetColor("_EmissionColor"):Color.black;
      if(emission&&ec.maxColorComponent<.01f)ec=Color.white;
      converted.SetColor("_EmissionColor",ec);if(ec.maxColorComponent>.01f)converted.EnableKeyword("_EMISSION");else converted.DisableKeyword("_EMISSION");
      EditorUtility.SetDirty(converted);materials[i]=converted;
     }
     renderer.sharedMaterials=materials;
    }
    PrefabUtility.SaveAsPrefabAsset(obj,target+"/"+name+".prefab");count++;
   }finally{Object.DestroyImmediate(obj);}
  }
  AssetDatabase.SaveAssets();Debug.Log("Airlock visuals installed: "+count+"/6. Restart Play Mode.");
 }
}
