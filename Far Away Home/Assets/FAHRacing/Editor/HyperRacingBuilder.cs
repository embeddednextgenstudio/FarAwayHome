using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using FAH.Racing;

public sealed class HyperRacingBuilder : EditorWindow
{
 Vector3 entrance=new Vector3(110,-12,-155);
 Vector3 center=new Vector3(110,100,-155);
 GameObject craft, registrar;
 [MenuItem("Tools/Far Away Home/World/Hyper Racing World Builder")]
 static void Open()=>GetWindow<HyperRacingBuilder>("Hyper Racing");
 void OnGUI()
 {
  EditorGUILayout.HelpBox("Build permanent scene geometry in Edit Mode. Choose a clear ground site and unobstructed airspace. Save the scene manually after inspection.",MessageType.Info);
  entrance=EditorGUILayout.Vector3Field("Building entrance",entrance);
  center=EditorGUILayout.Vector3Field("Track center",center);
  craft=(GameObject)EditorGUILayout.ObjectField("Hovercraft visual",craft,typeof(GameObject),false);
  registrar=(GameObject)EditorGUILayout.ObjectField("Registrar visual",registrar,typeof(GameObject),false);
  if(Selection.activeTransform && GUILayout.Button("Use selected position for entrance"))entrance=Selection.activeTransform.position;
  using(new EditorGUI.DisabledScope(EditorApplication.isPlaying || SceneManager.GetActiveScene().name!="Main_Scene"))
   if(GUILayout.Button("Build Hyper Racing"))Build();
 }
 void Build()
 {
  if(Object.FindObjectsByType<HyperRace>(FindObjectsSortMode.None).Length>0){EditorUtility.DisplayDialog("Hyper Racing","Remove the old HyperRace component or object before building. Existing infrastructure must be removed manually before rebuilding.","OK");return;}
  var root=new GameObject("Hyper Racing Activity");root.transform.position=entrance;
  Undo.RegisterCreatedObjectUndo(root,"Create Hyper Racing");
  var race=root.AddComponent<HyperRace>();race.center=center;race.hovercraftVisual=craft;race.receptionistVisual=registrar;
  Physics.SyncTransforms();race.BuildWorld();
  var so=new SerializedObject(race);var world=so.FindProperty("bakedWorld").objectReferenceValue as GameObject;
  if(!world){Undo.DestroyObjectImmediate(root);return;}
  Undo.RegisterCreatedObjectUndo(world,"Create Hyper Racing infrastructure");
  const string folder="Assets/FAHRacing/Generated";
  if(!AssetDatabase.IsValidFolder(folder))AssetDatabase.CreateFolder("Assets/FAHRacing","Generated");
  foreach(var filter in world.GetComponentsInChildren<MeshFilter>())
   if(filter.sharedMesh && !AssetDatabase.Contains(filter.sharedMesh))AssetDatabase.CreateAsset(filter.sharedMesh,AssetDatabase.GenerateUniqueAssetPath(folder+"/Track.asset"));
  foreach(var renderer in world.GetComponentsInChildren<Renderer>())
   foreach(var mat in renderer.sharedMaterials)
    if(mat && !AssetDatabase.Contains(mat))AssetDatabase.CreateAsset(mat,AssetDatabase.GenerateUniqueAssetPath(folder+"/Surface.mat"));
  EditorUtility.SetDirty(race);EditorSceneManager.MarkSceneDirty(root.scene);Selection.activeGameObject=root;
 }
}
