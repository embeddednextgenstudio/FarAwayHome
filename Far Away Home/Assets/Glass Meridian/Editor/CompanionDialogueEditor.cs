using UnityEditor;
using UnityEngine;
using FarAwayHome.Gameplay;
[CustomEditor(typeof(CompanionDialogue))]
internal sealed class CompanionDialogueEditor:Editor {
 public override void OnInspectorGUI(){serializedObject.Update();EditorGUILayout.PropertyField(serializedObject.FindProperty("Profile"));var profile=((CompanionDialogue)target).Profile;
 if(profile){EditorGUILayout.HelpBox("These lines and clips are shared by all instances of this character. Edit Opening Voice for a topic reply, or Companion Voice inside a choice for the reply after the player speaks. Keep the written subtitle matched to your recording.",MessageType.Info);var shared=new SerializedObject(profile);shared.Update();EditorGUILayout.PropertyField(shared.FindProperty("Topics"),true);shared.ApplyModifiedProperties();DrawPropertiesExcluding(serializedObject,"m_Script","Profile","Topics");}
 else DrawPropertiesExcluding(serializedObject,"m_Script","Profile");serializedObject.ApplyModifiedProperties();}
}
