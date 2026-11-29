#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
public static class GenesisLabInstaller {
 [MenuItem("Tools/Far Away Home/Missions/Install Genesis Assets")]
 public static void Install(){
 InstallAlpha();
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
 [MenuItem("Tools/Far Away Home/Missions/Install Gorgosaurus Boss")]
 public static void InstallAlpha(){
 const string folder="Assets/Resources/Genesis";
 if(EditorApplication.isPlayingOrWillChangePlaymode){Debug.LogWarning("Genesis: exit Play Mode before installing boss.");return;}
 AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
 string modelPath=FindAlphaPath();
 if(string.IsNullOrEmpty(modelPath)){Debug.LogError("Genesis: FemaleGorgo model not found anywhere in local Assets. Pull origin or copy the GLB into Assets, then refresh. You may also select the imported Gorgosaurus model before running this command.");return;}
 var source=AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
 if(!source){AssetDatabase.ImportAsset(modelPath,ImportAssetOptions.ForceSynchronousImport);source=AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);}
 if(!source){Debug.LogError("Genesis: Gorgosaurus GLB import failed. Check glTFast and model import errors: "+modelPath);return;}
 if(!AssetDatabase.IsValidFolder("Assets/Resources"))AssetDatabase.CreateFolder("Assets","Resources");
 if(!AssetDatabase.IsValidFolder(folder))AssetDatabase.CreateFolder("Assets/Resources","Genesis");
 var root=new GameObject("Gorgosaurus Alpha");
 var model=Object.Instantiate(source,root.transform);
 var renderers=model.GetComponentsInChildren<Renderer>(true);
 if(renderers.Length==0){Object.DestroyImmediate(root);Debug.LogWarning("Genesis: Gorgosaurus has no renderers.");return;}
 var bounds=renderers[0].bounds;foreach(var renderer in renderers)bounds.Encapsulate(renderer.bounds);
 float scale=2.2f/Mathf.Max(.01f,bounds.size.y);
 model.transform.localScale*=scale;
 model.transform.localPosition-=new Vector3(bounds.center.x,bounds.min.y,bounds.center.z)*scale;
 var clips=System.Array.FindAll(AssetDatabase.LoadAllAssetsAtPath(modelPath),x=>x is AnimationClip&&!x.name.StartsWith("__"));
 AnimationClip walk=null;
 foreach(var clip in clips)if(clip.name.ToLowerInvariant().Contains("walk")||clip.name.ToLowerInvariant().Contains("run")){walk=(AnimationClip)clip;break;}
 if(walk){
 var controllerPath=folder+"/AlphaWalk.controller";
 var controller=AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>(controllerPath);
 if(!controller)controller=UnityEditor.Animations.AnimatorController.CreateAnimatorControllerAtPathWithClip(controllerPath,walk);
 var animator=model.GetComponentInChildren<Animator>();if(!animator)animator=model.AddComponent<Animator>();
 animator.runtimeAnimatorController=controller;animator.applyRootMotion=false;
 }else Debug.LogWarning("Genesis: Gorgosaurus has no identified walk/run clip; dedicated animation required.");
 PrefabUtility.SaveAsPrefabAsset(root,folder+"/Alpha.prefab");Object.DestroyImmediate(root);AssetDatabase.SaveAssets();
 Debug.Log("Genesis: Gorgosaurus Alpha installed at "+folder+"/Alpha.prefab");
 }
 static string FindAlphaPath(){
 var selected=AssetDatabase.GetAssetPath(Selection.activeObject);
 if(IsAlphaPath(selected))return selected;
 foreach(var path in AssetDatabase.GetAllAssetPaths())if(IsAlphaPath(path))return path;
 return null;
 }
 static bool IsAlphaPath(string path){
 if(string.IsNullOrEmpty(path)||!path.StartsWith("Assets/")||path.StartsWith("Assets/Resources/Genesis/"))return false;
 string name=System.IO.Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
 string ext=System.IO.Path.GetExtension(path).ToLowerInvariant();
 return (name.Contains("gorgo")||name.Contains("t-rex")||name.Contains("trex"))&&(ext==".glb"||ext==".gltf"||ext==".fbx"||ext==".prefab");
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
 if(!AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Genesis/Alpha.prefab")&&!string.IsNullOrEmpty(FindAlphaPath()))InstallAlpha();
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
