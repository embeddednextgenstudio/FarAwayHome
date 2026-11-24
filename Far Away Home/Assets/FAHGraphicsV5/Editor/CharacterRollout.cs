using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FAH.GraphicsV5
{
 public sealed class CharacterRollout : EditorWindow
 {
  Material reference;
  [MenuItem("Tools/Far Away Home/World/Visuals/Graphics V5/Character Rollout")]
  static void Open()=>GetWindow<CharacterRollout>("V5.1 Rollout");
  void OnGUI()
  {
   EditorGUILayout.HelpBox("Choose your approved V5.1 material asset, then select character roots (not the whole world) in the Hierarchy. The component applies its shading settings in Play Mode to supported opaque skinned materials, retaining each source albedo and tint. Select prefab roots in Prefab Mode for future spawned characters.",MessageType.Info);
   reference=(Material)EditorGUILayout.ObjectField("Approved V5.1 look",reference,typeof(Material),false);
   bool valid=reference && reference.shader && reference.shader.name=="FAH/Anime V5/Opaque";
   using(new EditorGUI.DisabledScope(!valid || EditorApplication.isPlaying || Selection.gameObjects.Length==0))
    if(GUILayout.Button("Enable on selected character roots")) Apply();
  }
  void Apply()
  {
   Undo.IncrementCurrentGroup(); int group=Undo.GetCurrentGroup();
   Undo.SetCurrentGroupName("FAH Character Rollout");
   int count=0;
   foreach(var root in Selection.gameObjects)
   {
    if(EditorUtility.IsPersistent(root) || !root.scene.IsValid()) continue;
    if(root.GetComponentInParent<CharacterLook>() && !root.GetComponent<CharacterLook>()) continue;
    if(root.GetComponentsInChildren<CharacterLook>(true).Length>(root.GetComponent<CharacterLook>()?1:0)) continue;
    var look=root.GetComponent<CharacterLook>();
    if(!look) look=Undo.AddComponent<CharacterLook>(root);
    Undo.RecordObject(look,"Set V5.1 reference");
    look.Configure(reference);
    PrefabUtility.RecordPrefabInstancePropertyModifications(look);
    EditorSceneManager.MarkSceneDirty(root.scene); count++;
   }
   Undo.CollapseUndoOperations(group);
   Debug.Log($"FAH V5.1 rollout: configured {count} roots. Enter Play Mode to preview.");
  }
 }
}
