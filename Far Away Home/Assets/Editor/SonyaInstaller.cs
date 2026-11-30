using UnityEditor;
using UnityEngine;
using System.IO;
using System.Linq;
using System.Collections.Generic;
public static class SonyaInstaller {
 [MenuItem("Tools/Far Away Home/Space/Install Sonya")]
 public static void Install(){
 var candidates=Directory.GetFiles("Assets/Sonya","*",SearchOption.AllDirectories)
 .Where(x=>new[]{".fbx",".glb",".gltf",".prefab",".obj"}.Contains(Path.GetExtension(x).ToLowerInvariant()))
 .Select(x=>x.Replace('\\','/')).Where(x=>!x.ToLowerInvariant().Contains("aurora_automaton")).ToArray();
 var models=candidates.Select(x=>AssetDatabase.LoadAssetAtPath<GameObject>(x)).Where(x=>x).ToArray();
 var model=Selection.activeObject as GameObject;
 if(!model||!AssetDatabase.GetAssetPath(model).StartsWith("Assets/Sonya/")||AssetDatabase.GetAssetPath(model).ToLowerInvariant().Contains("aurora_automaton"))
 model=models.OrderByDescending(x=>x.GetComponentsInChildren<Animator>(true).Any(a=>a.avatar&&a.avatar.isValid&&a.isHuman)).ThenByDescending(x=>x.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length).FirstOrDefault();
 if(!model){Debug.LogError("No replacement Sonya model imported under Assets/Sonya. Extract any ZIP and select the imported model.");return;}
 Debug.Log("Sonya source: "+AssetDatabase.GetAssetPath(model));
 Directory.CreateDirectory("Assets/Resources/WorldAdditions");AssetDatabase.Refresh();
 var root=new GameObject("Sonya");var obj=Object.Instantiate(model,root.transform);
 var rs=obj.GetComponentsInChildren<Renderer>();if(rs.Length==0){Object.DestroyImmediate(root);return;}
 Bounds b=rs[0].bounds;foreach(var r in rs)b.Encapsulate(r.bounds);
 float scale=1.7f/Mathf.Max(.01f,b.size.y);obj.transform.localScale*=scale;obj.transform.localPosition=-new Vector3(b.center.x,b.min.y,b.center.z)*scale;
 var skins=obj.GetComponentsInChildren<SkinnedMeshRenderer>(true);
 Debug.Log("Sonya rig diagnostic: "+skins.Length+" skinned meshes; "+skins.Sum(x=>x.bones.Length)+" bone references.");
 if(!skins.Any(x=>x.bones.Length>0)){Debug.LogError("Sonya replacement is not skinned. Existing prefab retained; rig the model before installing.");Object.DestroyImmediate(root);return;}
 var animator=obj.GetComponentInChildren<Animator>(true);
 if(!animator)animator=obj.AddComponent<Animator>();
 if(!animator.avatar||!animator.avatar.isValid||!animator.isHuman){
 var avatar=AvatarBuilder.BuildHumanAvatar(animator.gameObject,new HumanDescription{
 human=HumanTrait.BoneName.Select(n=>new HumanBone{humanName=n,boneName=FindBone(animator.transform,n),limit=new HumanLimit{useDefaultValues=true}}).Where(n=>!string.IsNullOrEmpty(n.boneName)).ToArray(),
 skeleton=System.Array.ConvertAll(animator.GetComponentsInChildren<Transform>(true),x=>new SkeletonBone{name=x.name,position=x.localPosition,rotation=x.localRotation,scale=x.localScale}),
 upperArmTwist=.5f,lowerArmTwist=.5f,upperLegTwist=.5f,lowerLegTwist=.5f,armStretch=.05f,legStretch=.05f});
 if(avatar&&avatar.isValid&&avatar.isHuman){avatar.name="Sonya Humanoid";const string ap="Assets/Resources/WorldAdditions/sonya-avatar.asset";AssetDatabase.DeleteAsset(ap);AssetDatabase.CreateAsset(avatar,ap);animator.avatar=avatar;}else {Debug.LogError("Sonya humanoid mapping failed; existing prefab retained. Configure a Humanoid avatar on the imported model.");Object.DestroyImmediate(root);return;}
 }
 animator.applyRootMotion=false;
 foreach(var c in root.GetComponentsInChildren<Collider>())c.enabled=false;
 PrefabUtility.SaveAsPrefabAsset(root,"Assets/Resources/WorldAdditions/sonya.prefab");Object.DestroyImmediate(root);AssetDatabase.SaveAssets();
 Debug.Log("Sonya installed.");
 }
 static string FindBone(Transform root,string human){string target=human.Replace(" ","").ToLowerInvariant();foreach(var t in root.GetComponentsInChildren<Transform>(true)){string n=t.name.ToLowerInvariant().Replace(" ","").Replace("_","").Replace("-","");if(n==target||n.EndsWith(":"+target)||n=="mixamorig"+target)return t.name;}return "";}
}
