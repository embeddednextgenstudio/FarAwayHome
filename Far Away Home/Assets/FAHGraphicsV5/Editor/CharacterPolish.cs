using UnityEditor;
using UnityEngine;
using System.Collections.Generic;

namespace FAH.GraphicsV5
{
 public sealed class CharacterPolish : EditorWindow
 {
  enum Look { Skin, Hair, Clothing }
  Look look;
  [MenuItem("Tools/Far Away Home/World/Visuals/Graphics V5/Character Polish")]
  static void Open() => GetWindow<CharacterPolish>("Character Polish");
  void OnGUI()
  {
   EditorGUILayout.HelpBox("Select generated V5 material assets in the Project window, not original character materials. Choose the surface type manually. Changes affect all renderers sharing those generated assets.", MessageType.Info);
   look=(Look)EditorGUILayout.EnumPopup("Surface",look);
   using(new EditorGUI.DisabledScope(EditorApplication.isPlaying))
    if(GUILayout.Button("Apply polish preset")) Apply();
  }
  void Apply()
  {
   int count=0;
   foreach(var obj in Selection.objects)
   {
    if(!(obj is Material m) || !m.shader || m.shader.name!="FAH/Anime V5/Opaque" ||
      !AssetDatabase.GetAssetPath(m).StartsWith("Assets/FAHGraphicsV5/Generated/")) continue;
    Undo.RecordObject(m,"FAH Character Polish");
    bool skin=look==Look.Skin, hair=look==Look.Hair;
    m.SetFloat("_FaceFill",skin ? 0.85f : 0.1f);
    m.SetFloat("_Softness",skin ? 0.16f : 0.07f);
    m.SetFloat("_Threshold",skin ? 0.32f : 0.45f);
    m.SetFloat("_Highlight",hair ? 0.15f : 0.025f);
    m.SetFloat("_RimStrength",skin ? 0.045f : 0.12f);
    m.SetFloat("_OutlineWidth",skin ? 0.001f : 0.003f);
    EditorUtility.SetDirty(m); count++;
   }
   Debug.Log($"FAH V5.1: polished {count} generated materials. Review before saving assets.");
  }
 }
}
