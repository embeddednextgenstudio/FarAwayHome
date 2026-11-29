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
 if(!source||!EditorUtility.IsPersistent(source)||!source.GetComponentInChildren<Animator>(true)){
 EditorUtility.DisplayDialog("Genesis","Select a new clothed humanoid character prefab or FBX in the Project window, then run this command again.","OK");return;}
 if(!AssetDatabase.IsValidFolder("Assets/Resources"))AssetDatabase.CreateFolder("Assets","Resources");
 if(!AssetDatabase.IsValidFolder("Assets/Resources/Genesis"))AssetDatabase.CreateFolder("Assets/Resources","Genesis");
 var obj=Object.Instantiate(source);obj.name="Dr Elias Voss";obj.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
 foreach(var b in obj.GetComponentsInChildren<MonoBehaviour>(true)){
 if(!(b.GetType().Namespace??"").StartsWith("UMA"))Object.DestroyImmediate(b);
 }
 foreach(var c in obj.GetComponentsInChildren<Collider>(true))Object.DestroyImmediate(c);
 foreach(var a in obj.GetComponentsInChildren<Animator>(true)){a.applyRootMotion=false;a.fireEvents=false;}
 PrefabUtility.SaveAsPrefabAsset(obj,"Assets/Resources/Genesis/Scientist.prefab");Object.DestroyImmediate(obj);AssetDatabase.SaveAssets();
 EditorUtility.DisplayDialog("Genesis","Dedicated scientist installed. No civilian dialogue scripts are retained.","OK");
 }
}
#endif
