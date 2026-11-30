using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using FarAwayHome.Gameplay;
public static class MaximeVoiceExporter {
 [MenuItem("Tools/Far Away Home/Audio/Prepare Maxime Voice")]
 public static void Export(){
  var lines=new SortedSet<string>(StringComparer.Ordinal);
  Action<string> add=s=>{if(!string.IsNullOrWhiteSpace(s))lines.Add(s.Trim());};
  Action<CompanionDialogue.DialogueTopic[]> topics=ts=>{if(ts==null)return;foreach(var t in ts){if(t==null)continue;add(t.OpeningLine);if(t.Choices!=null)foreach(var c in t.Choices)if(c!=null)add(c.CompanionReply);}};
  foreach(var id in AssetDatabase.FindAssets("t:CompanionDialogueProfile")){
   var path=AssetDatabase.GUIDToAssetPath(id);var p=AssetDatabase.LoadAssetAtPath<CompanionDialogueProfile>(path);
   if(!p||path.IndexOf("maxime",StringComparison.OrdinalIgnoreCase)<0)continue;
   topics(p.Topics);if(p.GameplayLines!=null)foreach(var l in p.GameplayLines)if(l!=null)add(l.Text);
  }
  foreach(var d in Resources.FindObjectsOfTypeAll<CompanionDialogue>())if(MaximeVoice.IsMaxime(d))topics(d.Topics);
  foreach(var id in AssetDatabase.FindAssets("t:Prefab")){
   var path=AssetDatabase.GUIDToAssetPath(id);if(path.IndexOf("maxime",StringComparison.OrdinalIgnoreCase)<0&&path.IndexOf("FemaleSoldier",StringComparison.OrdinalIgnoreCase)<0)continue;
   var p=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(p)foreach(var d in p.GetComponentsInChildren<CompanionDialogue>(true))if(MaximeVoice.IsMaxime(d))topics(d.Topics);
  }
  foreach(var path in Directory.GetFiles("Assets/FPS/Scripts/Gameplay","MarsInvasion*.cs")){
   string source=File.ReadAllText(path);
   foreach(Match m in Regex.Matches(source,@"Speak\s*\(\s*[^,]+,\s*""Maxime""\s*,\s*""((?:\\.|[^""\\])*)"""))add(Regex.Unescape(m.Groups[1].Value));
   foreach(Match m in Regex.Matches(source,@"const\s+string\s+May\w+\s*=\s*""((?:\\.|[^""\\])*)"""))add(Regex.Unescape(m.Groups[1].Value));
  }
  add("What else would you like to ask?");
  File.WriteAllLines("MaximeVoiceLines.txt",lines);
  Directory.CreateDirectory("Assets/Resources/MaximeVoice");
  const string profile="Assets/Samples/uLipSync/3.1.5/00. Common/Profiles/uLipSync-Profile-UnityChan.asset";
  if(!File.Exists("Assets/Resources/MaximeVoice/PhonemeProfile.asset")&&File.Exists(profile))AssetDatabase.CopyAsset(profile,"Assets/Resources/MaximeVoice/PhonemeProfile.asset");
  AssetDatabase.Refresh();
  Debug.Log("Maxime: exported "+lines.Count+" lines to MaximeVoiceLines.txt. Run Tools/generate_maxime_voice.py from the Unity project folder.");
 }
}
