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
}
#endif
