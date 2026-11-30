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
  var player=new SortedSet<string>(StringComparer.Ordinal);
  Action<string> addPlayer=s=>{if(!string.IsNullOrWhiteSpace(s))player.Add(s.Trim());};
  Action<string> add=s=>{if(!string.IsNullOrWhiteSpace(s))lines.Add(s.Trim());};
  Action<CompanionDialogue.DialogueTopic[]> topics=ts=>{if(ts==null)return;foreach(var t in ts){if(t==null)continue;add(t.OpeningLine);if(t.Choices!=null)foreach(var c in t.Choices)if(c!=null){add(c.CompanionReply);addPlayer(c.PlayerLine);}}};
  foreach(var id in AssetDatabase.FindAssets("t:CompanionDialogueProfile")){
   var path=AssetDatabase.GUIDToAssetPath(id);var p=AssetDatabase.LoadAssetAtPath<CompanionDialogueProfile>(path);
   if(!p)continue;
   if(path.IndexOf("maxime",StringComparison.OrdinalIgnoreCase)<0 && path.IndexOf("soldier",StringComparison.OrdinalIgnoreCase)<0){if(p.Topics!=null)foreach(var t in p.Topics)if(t?.Choices!=null)foreach(var c in t.Choices)if(c!=null)addPlayer(c.PlayerLine);continue;}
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
   foreach(Match m in Regex.Matches(source,@"Speak\s*\(\s*[^,]+,\s*""(?:Maximus|Maxim|Max)""\s*,\s*""((?:\\.|[^""\\])*)""",RegexOptions.IgnoreCase))addPlayer(Regex.Unescape(m.Groups[1].Value));
   foreach(Match m in Regex.Matches(source,@"const\s+string\s+May\w+\s*=\s*""((?:\\.|[^""\\])*)"""))add(Regex.Unescape(m.Groups[1].Value));
  }
  add("What else would you like to ask?");
  foreach(var q in new[]{"How are you?","Let's go swimming later.","How about a jet ski ride?","I'll talk to you soon.","Come here","Can I visit?","Let's go swimming","Jet ski race?"})addPlayer(q);
  foreach(var q in new[]{"I'm doing all right. It's good to hear from you.","Take care. Talk soon.","Sounds good. Come find me and we'll go together.","Hey, you. What are you up to?","I was hoping you'd text. What's on your mind?","Doing alright. It's nice hearing from you. How are you holding up?","Better now that you've checked in."})add(q);
  File.WriteAllLines("MaximVoiceLines.txt",player);
  File.WriteAllLines("MaximeVoiceLines.txt",lines);
  Directory.CreateDirectory("Assets/Resources/MaximeVoice");
  const string profile="Assets/Samples/uLipSync/3.1.5/00. Common/Profiles/uLipSync-Profile-UnityChan.asset";
  if(!File.Exists("Assets/Resources/MaximeVoice/PhonemeProfile.asset")&&File.Exists(profile))AssetDatabase.CopyAsset(profile,"Assets/Resources/MaximeVoice/PhonemeProfile.asset");
  AssetDatabase.Refresh();
  Debug.Log("Maxime: exported "+lines.Count+" lines to MaximeVoiceLines.txt. Run Tools/generate_maxime_voice.py from the Unity project folder.");
 }
}
