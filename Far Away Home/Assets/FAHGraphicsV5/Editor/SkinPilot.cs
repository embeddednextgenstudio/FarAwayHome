using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FAH.GraphicsV5
{
 public sealed class SkinPilot : EditorWindow
 {
  Renderer target;
  int slot;
  [MenuItem("Tools/Far Away Home/World/Visuals/Graphics V5/Facial Rendering V5.2")]
  static void Open() => GetWindow<SkinPilot>("V5.2 Skin");
  void OnGUI()
  {
   EditorGUILayout.HelpBox("Assign a scene renderer and explicitly choose its skin material slot. Only opaque V5 or URP Lit materials are supported. Do not select hair, eyes or clothing. Combined texture atlases cannot be isolated by this tool.",MessageType.Info);
   target=(Renderer)EditorGUILayout.ObjectField("Scene renderer",target,typeof(Renderer),true);
   if(!target) return;
   var materials=target.sharedMaterials;
   if(materials.Length==0) return;
   var names=new string[materials.Length];
   for(int i=0;i<names.Length;i++) names[i]=i+": "+(materials[i]?materials[i].name:"(empty)");
   slot=EditorGUILayout.Popup("Skin slot",Mathf.Clamp(slot,0,names.Length-1),names);
   using(new EditorGUI.DisabledScope(EditorApplication.isPlaying || EditorUtility.IsPersistent(target) || !target.gameObject.scene.IsValid()))
    if(GUILayout.Button("Create and assign skin material")) Apply();
  }
  void Apply()
  {
   var materials=target.sharedMaterials;
   if(slot<0 || slot>=materials.Length) return;
   var source=materials[slot];
   var shader=Shader.Find("FAH/Anime V5/Skin");
   if(!source || !shader || !shader.isSupported || !source.shader ||
     (source.shader.name!="FAH/Anime V5/Opaque" && source.shader.name!="Universal Render Pipeline/Lit") ||
     (source.HasProperty("_Surface") && source.GetFloat("_Surface")!=0) ||
     (source.HasProperty("_AlphaClip") && source.GetFloat("_AlphaClip")!=0) || source.renderQueue>2500)
   { Debug.LogWarning("V5.2: unsupported material or shader."); return; }
   const string folder="Assets/FAHGraphicsV5/Generated";
   if(!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets/FAHGraphicsV5","Generated");
   var skin=new Material(shader);
   skin.SetTexture("_BaseMap",source.GetTexture("_BaseMap"));
   skin.SetTextureScale("_BaseMap",source.GetTextureScale("_BaseMap"));
   skin.SetTextureOffset("_BaseMap",source.GetTextureOffset("_BaseMap"));
   skin.SetColor("_BaseColor",source.GetColor("_BaseColor"));
   AssetDatabase.CreateAsset(skin,AssetDatabase.GenerateUniqueAssetPath(folder+"/SkinV52.mat"));
   Undo.RecordObject(target,"Assign V5.2 skin");
   materials[slot]=skin;
   target.sharedMaterials=materials;
   PrefabUtility.RecordPrefabInstancePropertyModifications(target);
   EditorSceneManager.MarkSceneDirty(target.gameObject.scene);
   Selection.activeObject=skin;
   Debug.Log("V5.2 skin assigned. Inspect in Game view; Undo restores the slot, generated asset remains.");
  }
 }
}
