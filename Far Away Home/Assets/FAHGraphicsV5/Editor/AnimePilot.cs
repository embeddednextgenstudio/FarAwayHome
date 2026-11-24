using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using System.Collections.Generic;

namespace FAH.GraphicsV5
{
 public sealed class AnimePilot : EditorWindow
 {
  bool outline = true;
  bool warmLighting = false;
  bool grading = false;
  [MenuItem("Tools/Far Away Home/World/Visuals/Graphics V5/Anime Pilot")]
  static void Open() => GetWindow<AnimePilot>("Anime Pilot");
  void OnGUI()
  {
   EditorGUILayout.HelpBox("Select scene character or vehicle roots. Only opaque URP Lit materials are converted. Existing assets are preserved. Use Undo to restore scene changes.", MessageType.Info);
   outline = EditorGUILayout.Toggle("Character outlines", outline);
   warmLighting = EditorGUILayout.Toggle("Warm sun (scene-wide)", warmLighting);
   grading = EditorGUILayout.Toggle("Global color grading", grading);
   using (new EditorGUI.DisabledScope(EditorApplication.isPlaying || Selection.gameObjects.Length == 0))
    if (GUILayout.Button("Apply selected pilot")) Apply();
  }
  void Apply()
  {
   var shader = Shader.Find("FAH/Anime V5/Opaque");
   if (!shader || !shader.isSupported) { Debug.LogError("FAH V5 shader unavailable."); return; }
   const string folder = "Assets/FAHGraphicsV5/Generated";
   if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets/FAHGraphicsV5", "Generated");
   Undo.IncrementCurrentGroup();
   int group = Undo.GetCurrentGroup();
   Undo.SetCurrentGroupName("FAH Anime Pilot");
   var converted = new Dictionary<Material, Material>();
   var seen = new HashSet<Renderer>();
   int slots = 0;
   foreach (var root in Selection.gameObjects)
   {
    if (!root.scene.IsValid() || EditorUtility.IsPersistent(root)) continue;
    foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
    {
     if (!(renderer is MeshRenderer || renderer is SkinnedMeshRenderer) || !seen.Add(renderer)) continue;
     var mats = renderer.sharedMaterials;
     bool changed = false;
     for (int i=0; i<mats.Length; i++)
     {
      var src = mats[i];
      if (!src || !src.shader || src.shader.name != "Universal Render Pipeline/Lit" ||
          (src.HasProperty("_Surface") && src.GetFloat("_Surface") != 0) ||
          (src.HasProperty("_AlphaClip") && src.GetFloat("_AlphaClip") != 0) ||
          src.renderQueue > 2500) continue;
      if (!converted.TryGetValue(src, out var dst))
      {
       dst = new Material(shader);
       dst.name = src.name + "_AnimeV5";
       dst.SetTexture("_BaseMap", src.GetTexture("_BaseMap"));
       dst.SetTextureScale("_BaseMap", src.GetTextureScale("_BaseMap"));
       dst.SetTextureOffset("_BaseMap", src.GetTextureOffset("_BaseMap"));
       dst.SetColor("_BaseColor", src.GetColor("_BaseColor"));
       dst.SetFloat("_OutlineWidth", outline ? 0.003f : 0f);
       AssetDatabase.CreateAsset(dst, AssetDatabase.GenerateUniqueAssetPath(folder + "/AnimeMaterial.mat"));
       converted.Add(src,dst);
      }
      mats[i]=dst; changed=true; slots++;
     }
     if (!changed) continue;
     Undo.RecordObject(renderer,"FAH Anime Materials");
     renderer.sharedMaterials=mats;
     PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
     EditorSceneManager.MarkSceneDirty(renderer.gameObject.scene);
    }
   }
   if (slots > 0 && warmLighting && RenderSettings.sun)
   {
    var sun=RenderSettings.sun;
    Undo.RecordObject(sun,"FAH Warm Sun");
    sun.color=new Color(1f,0.78f,0.60f);
    PrefabUtility.RecordPrefabInstancePropertyModifications(sun);
    EditorSceneManager.MarkSceneDirty(sun.gameObject.scene);
   }
   if (slots > 0 && grading)
   {
    var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
    var existing=GameObject.Find("FAH Graphics V5 Pilot Volume");
    if (!existing)
    {
     var profile=ScriptableObject.CreateInstance<VolumeProfile>();
     var adjustments=profile.Add<ColorAdjustments>(true);
     adjustments.postExposure.Override(0f);
     adjustments.contrast.Override(12f);
     adjustments.saturation.Override(8f);
     adjustments.colorFilter.Override(new Color(1f,0.94f,0.88f));
     AssetDatabase.CreateAsset(profile,AssetDatabase.GenerateUniqueAssetPath(folder+"/AnimeGrade.asset"));
     AssetDatabase.AddObjectToAsset(adjustments,profile);
     var go=new GameObject("FAH Graphics V5 Pilot Volume");
     Undo.RegisterCreatedObjectUndo(go,"FAH Anime Grade");
     var volume=Undo.AddComponent<Volume>(go);
     volume.isGlobal=true; volume.priority=20; volume.sharedProfile=profile;
     EditorSceneManager.MarkSceneDirty(scene);
    }
   }
   AssetDatabase.SaveAssets();
   Undo.CollapseUndoOperations(group);
   Debug.Log($"FAH V5: converted {slots} material slots. Unsupported materials skipped. Undo restores scene assignments; generated assets remain.");
  }
 }
}
