using UnityEditor;
using UnityEngine;
using System.IO;
public static class OrbitalAirlockVisualInstaller
{
 [MenuItem("Tools/Far Away Home/Space/Install Airlock Visuals")]
 public static void Install()
 {
  const string source="Assets/Sci Fi Modular Pack/Prefabs/";
  const string target="Assets/Resources/WorldAdditions/AirlockVisuals";
  Directory.CreateDirectory(target);AssetDatabase.Refresh();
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
    PrefabUtility.SaveAsPrefabAsset(obj,target+"/"+name+".prefab");count++;
   }finally{Object.DestroyImmediate(obj);}
  }
  AssetDatabase.SaveAssets();Debug.Log("Airlock visuals installed: "+count+"/6. Restart Play Mode.");
 }
}
