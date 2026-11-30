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
  Action<CompanionDialogue.DialogueTopic[]> topics=ts=>{if(ts==null)return;foreach(var t in ts){if(t==null)continue;addPlayer(t.Title);add(t.OpeningLine);if(t.Choices!=null)foreach(var c in t.Choices)if(c!=null){add(c.CompanionReply);addPlayer(c.PlayerLine);}}};
  foreach(var id in AssetDatabase.FindAssets("t:CompanionDialogueProfile")){
   var path=AssetDatabase.GUIDToAssetPath(id);var p=AssetDatabase.LoadAssetAtPath<CompanionDialogueProfile>(path);
   if(!p)continue;
   if(path.IndexOf("maxime",StringComparison.OrdinalIgnoreCase)<0 && path.IndexOf("soldier",StringComparison.OrdinalIgnoreCase)<0){if(p.Topics!=null)foreach(var t in p.Topics)if(t!=null){addPlayer(t.Title);if(t.Choices!=null)foreach(var c in t.Choices)if(c!=null)addPlayer(c.PlayerLine);}continue;}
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
  foreach(var q in new[]{"Follow me","Take some rest","Wake up","How are you feeling?","Is this place safe?"})addPlayer(q);
  foreach(var q in new[]{"How are you?","Let's go swimming later.","How about a jet ski ride?","I'll talk to you soon.","Come here","Can I visit?","Let's go swimming","Jet ski race?"})addPlayer(q);
  foreach(var q in new[]{"I'm doing all right. It's good to hear from you.","Take care. Talk soon.","Sounds good. Come find me and we'll go together.","Hey, you. What are you up to?","I was hoping you'd text. What's on your mind?","Doing alright. It's nice hearing from you. How are you holding up?","Better now that you've checked in."})add(q);
  add("Hey! You can call me or leave a message here.");
  add("I got your message. I can't get to you right now.");
  add("I got your message. I'm tied up right now.");
  // Fixed messenger replies; dynamic and free-form text remains text-only.
  foreach(var q in new[]{"I'm here. I missed you, too. Come sit with me.","My invitation's still open. Tap Accept when you're ready.","Come see me. I've got time for you.","I'd like that. I can't get directions to that spot right now.","I miss you too. Come to me when you're free.","I miss your kiss. Come see me.","I miss your body next to mine. Don't be a stranger.","Let's make love in bed. Come to me when you're ready. I love you.","I love you. Come to bed with me when you're ready.","I love you. Let's make love in bed when we're both home.","Of course. There's no rush. Tell me what feels right for you.","Come to me. I miss you, and I want some time alone with you.","I miss your kiss. Let's talk when we're together.","I'd rather whisper that to you in person. Come find me.","I'll send you a regular photo if you'd like. I'd rather save the flirting for when you're here.","I'd like to. Let me send you one when I get a quiet moment.","Use Accept and I'll share my location.","When we're both home and have time to ourselves. I love you.","I'm free to make a plan. Where would you like to meet?","No rush. We'll find another time.","Okay. Message me when you feel like talking.","Hey, you. What are you up to?","I was hoping you'd text. What's on your mind?","I'm on the move right now. How's your day going?","Doing alright. It's nice hearing from you. How are you holding up?","Better now that you've checked in.","I'm at home. Come see me if you're nearby.","I'm out and about. Want me to come find you?","Anytime. You know where to find me.","Thanks for telling me. Want to talk about it when we see each other?","Tell me a little more. Is there something you want to do together?","I'm listening. What did you have in mind?"})add(q);
  File.WriteAllLines("MaximVoiceLines.txt",player);
  File.WriteAllLines("MaximeVoiceLines.txt",lines);
  Directory.CreateDirectory("Assets/Resources/MaximeVoice");
  const string profile="Assets/Samples/uLipSync/3.1.5/00. Common/Profiles/uLipSync-Profile-UnityChan.asset";
  if(!File.Exists("Assets/Resources/MaximeVoice/PhonemeProfile.asset")&&File.Exists(profile))AssetDatabase.CopyAsset(profile,"Assets/Resources/MaximeVoice/PhonemeProfile.asset");
  AssetDatabase.Refresh();
  Debug.Log("Maxime: exported "+lines.Count+" lines to MaximeVoiceLines.txt. Run Tools/generate_maxime_voice.py from the Unity project folder.");
 }
}
