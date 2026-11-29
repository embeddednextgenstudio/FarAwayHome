#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
public static class GenesisLabInstaller {
 [MenuItem("Tools/Far Away Home/Missions/Install Genesis Assets")]
 public static void Install(){
 const string root="Assets/FerociousIndustries/PBRDinosaurs/PBRVelociraptor/";
 var source=AssetDatabase.LoadAssetAtPath<GameObject>(root+"Prefabs/PBR/LODG/Raptor_Animated_LODG_Green.prefab");
 if(!source){EditorUtility.DisplayDialog("Genesis","Raptor asset missing. Import the existing PBR Velociraptor pack first.","OK");return;}
 if(!AssetDatabase.IsValidFolder("Assets/Resources"))AssetDatabase.CreateFolder("Assets","Resources");
 if(!AssetDatabase.IsValidFolder("Assets/Resources/Genesis"))AssetDatabase.CreateFolder("Assets/Resources","Genesis");
 var obj=Object.Instantiate(source);
 foreach(var a in obj.GetComponentsInChildren<Animator>(true)){
 if(!a.runtimeAnimatorController)a.runtimeAnimatorController=AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(root+"Animators/DemoAnimatorWalk.controller");
 a.applyRootMotion=false;
 }
 PrefabUtility.SaveAsPrefabAsset(obj,"Assets/Resources/Genesis/Raptor.prefab");Object.DestroyImmediate(obj);AssetDatabase.SaveAssets();
 EditorUtility.DisplayDialog("Genesis","Raptor installed. Start Project Genesis from the Player Menu in free roam.","OK");
 }
 [MenuItem("Tools/Far Away Home/Missions/Assign Genesis Scientist")]
 public static void AssignScientist(){
 var source=Selection.activeObject as GameObject;
 if(!source || !EditorUtility.IsPersistent(source) || !source.GetComponentInChildren<Animator>(true)) source=FindVoss();
 Assign(source,true);
 }
 static GameObject FindVoss(){
 foreach(var guid in AssetDatabase.FindAssets("Voss",new[]{"Assets"})){
 var path=AssetDatabase.GUIDToAssetPath(guid);
 if(path.StartsWith("Assets/Resources/Genesis/"))continue;
 var model=AssetDatabase.LoadAssetAtPath<GameObject>(path);
 if(model && model.name.IndexOf("Voss",System.StringComparison.OrdinalIgnoreCase)>=0 && model.GetComponentInChildren<Animator>(true))return model;
 }
 return null;
 }
 [InitializeOnLoadMethod]
 static void AutoAssign(){
 EditorApplication.delayCall+=()=>{
 if(EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)return;
 if(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Genesis/Scientist.prefab"))return;
 var source=FindVoss();if(source)Assign(source,false);
 };
 }
 static void Assign(GameObject source,bool interactive){
 if(!source||!EditorUtility.IsPersistent(source)||!source.GetComponentInChildren<Animator>(true)){
 EditorUtility.DisplayDialog("Genesis","Select a new clothed humanoid character prefab or FBX in the Project window, then run this command again.","OK");return;}
 if(!AssetDatabase.IsValidFolder("Assets/Resources"))AssetDatabase.CreateFolder("Assets","Resources");
 if(!AssetDatabase.IsValidFolder("Assets/Resources/Genesis"))AssetDatabase.CreateFolder("Assets/Resources","Genesis");
 var obj=Object.Instantiate(source);obj.name="Dr Elias Voss";obj.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
 if(PrefabUtility.IsPartOfPrefabInstance(obj))PrefabUtility.UnpackPrefabInstance(obj,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
 int removed=0;
 foreach(var t in obj.GetComponentsInChildren<Transform>(true)){
 if(!t||t==obj.transform)continue;
 if(!t.name.StartsWith("Icosphere",System.StringComparison.OrdinalIgnoreCase))continue;
 // Remove only standalone mesh helpers, never a skeleton or skinned body.
 if(!t.GetComponent<MeshFilter>()||!t.GetComponent<MeshRenderer>()||t.childCount!=0||t.GetComponent<SkinnedMeshRenderer>())continue;
 Object.DestroyImmediate(t.gameObject);removed++;
 }
 foreach(var b in obj.GetComponentsInChildren<MonoBehaviour>(true)){
 if(!(b.GetType().Namespace??"").StartsWith("UMA"))Object.DestroyImmediate(b);
 }
 foreach(var c in obj.GetComponentsInChildren<Collider>(true))Object.DestroyImmediate(c);
 foreach(var a in obj.GetComponentsInChildren<Animator>(true)){a.applyRootMotion=false;a.fireEvents=false;}
 PrefabUtility.SaveAsPrefabAsset(obj,"Assets/Resources/Genesis/Scientist.prefab");Object.DestroyImmediate(obj);AssetDatabase.SaveAssets();
 Debug.Log("Genesis: assigned "+source.name+"; removed "+removed+" Icosphere helpers.");
 if(interactive)EditorUtility.DisplayDialog("Genesis","Dedicated scientist installed. Removed "+removed+" standalone Icosphere helpers. No civilian dialogue scripts are retained.","OK");
 }
}
#endif
