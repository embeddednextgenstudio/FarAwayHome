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
 var animator=obj.GetComponentInChildren<Animator>(true);
 if(!animator)animator=obj.AddComponent<Animator>();
 if(!animator.avatar||!animator.avatar.isValid||!animator.isHuman){
 var avatar=AvatarBuilder.BuildHumanAvatar(animator.gameObject,new HumanDescription{
 human=System.Array.ConvertAll(HumanTrait.BoneName,n=>new HumanBone{humanName=n,boneName=FindBone(animator.transform,n),limit=new HumanLimit{useDefaultValues=true}}),
 skeleton=System.Array.ConvertAll(animator.GetComponentsInChildren<Transform>(true),x=>new SkeletonBone{name=x.name,position=x.localPosition,rotation=x.localRotation,scale=x.localScale}),
 upperArmTwist=.5f,lowerArmTwist=.5f,upperLegTwist=.5f,lowerLegTwist=.5f,armStretch=.05f,legStretch=.05f});
 if(avatar&&avatar.isValid&&avatar.isHuman){avatar.name="Sonya Humanoid";const string ap="Assets/Resources/WorldAdditions/sonya-avatar.asset";AssetDatabase.DeleteAsset(ap);AssetDatabase.CreateAsset(avatar,ap);animator.avatar=avatar;}else Debug.LogWarning("Sonya humanoid mapping failed; model may need manual rigging.");
 }
 animator.applyRootMotion=false;
 foreach(var c in root.GetComponentsInChildren<Collider>())c.enabled=false;
 PrefabUtility.SaveAsPrefabAsset(root,"Assets/Resources/WorldAdditions/sonya.prefab");Object.DestroyImmediate(root);AssetDatabase.SaveAssets();
 Debug.Log("Sonya installed.");
 }
 static string FindBone(Transform root,string human){string target=human.Replace(" ","").ToLowerInvariant();foreach(var t in root.GetComponentsInChildren<Transform>(true)){string n=t.name.ToLowerInvariant().Replace(" ","").Replace("_","").Replace("-","");if(n==target||n.EndsWith(":"+target)||n=="mixamorig"+target)return t.name;}return "";}
}
