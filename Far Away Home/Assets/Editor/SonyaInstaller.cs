using UnityEditor;
using UnityEngine;
using System.IO;
public static class SonyaInstaller {
 [MenuItem("Tools/Far Away Home/Space/Install Sonya")]
 public static void Install(){
 const string path="Assets/Sonya/source/Meshy_AI_Aurora_Automaton_0308210913_texture.glb";
 var model=AssetDatabase.LoadAssetAtPath<GameObject>(path);
 if(!model){Debug.LogError("Sonya GLB not imported: "+path);return;}
 Directory.CreateDirectory("Assets/Resources/WorldAdditions");AssetDatabase.Refresh();
 var root=new GameObject("Sonya");var obj=Object.Instantiate(model,root.transform);
 var rs=obj.GetComponentsInChildren<Renderer>();if(rs.Length==0){Object.DestroyImmediate(root);return;}
 Bounds b=rs[0].bounds;foreach(var r in rs)b.Encapsulate(r.bounds);
 float scale=1.7f/Mathf.Max(.01f,b.size.y);obj.transform.localScale*=scale;obj.transform.localPosition=-new Vector3(b.center.x,b.min.y,b.center.z)*scale;
 foreach(var c in root.GetComponentsInChildren<Collider>())c.enabled=false;
 PrefabUtility.SaveAsPrefabAsset(root,"Assets/Resources/WorldAdditions/sonya.prefab");Object.DestroyImmediate(root);AssetDatabase.SaveAssets();
 Debug.Log("Sonya installed.");
 }
}
