using System;using System.IO;using System.Linq;using System.Collections.Generic;using UnityEngine;using UnityEditor;using FarAwayHome.Gameplay;
namespace FarAwayHome.Editor {
public static class ModestWardrobeInstaller {
 [Serializable]class Info{public string label,wardrobeSource;}
 public static string Promote(string slug){
  string folder="Assets/ThirdParty/CommunityCharacters/"+slug;
  if(!File.Exists(folder+"/WardrobeApproved.txt"))throw new Exception("Garment pose and coverage review required");
  var data=JsonUtility.FromJson<Info>(File.ReadAllText(folder+"/Native.json"));
  var options=Resources.Load<HomeCompanionImports>("CompanionDesigner/Imported Options");var list=options.Characters.ToList();
  string resource="CommunityCharacters/"+data.wardrobeSource+"_Original_Clothed";
  var entry=list.FirstOrDefault(c=>c!=null&&c.ResourceName==resource);
  var source=list.FirstOrDefault(c=>c!=null&&c.ResourceName=="CommunityCharacters/"+data.wardrobeSource+"_Original");
  var actor=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(folder+"/Native.prefab"));
  try{
   var a=actor.GetComponent<Animator>();if(!a||!a.isHuman||!a.avatar.isValid)throw new Exception("Invalid wardrobe humanoid");
   a.runtimeAnimatorController=UnityEngine.Object.FindObjectsByType<HomeCompanionComputer>().SelectMany(c=>c.Models??Array.Empty<HomeCompanionComputer.ModelPreset>()).Select(c=>c.Controller).First(c=>c);a.applyRootMotion=false;
   foreach(var s in actor.GetComponentsInChildren<SkinnedMeshRenderer>(true)){s.updateWhenOffscreen=true;if(s.name.IndexOf("EyeOcclusion",StringComparison.OrdinalIgnoreCase)>=0||s.name.IndexOf("TearLine",StringComparison.OrdinalIgnoreCase)>=0)s.enabled=false;}
   foreach(var p in actor.GetComponentsInChildren<PoseAwareResident>(true))UnityEngine.Object.DestroyImmediate(p);
   string target="Assets/ThirdParty/CompanionRepairs/ClothedVariants/Resources/"+resource+".prefab";Directory.CreateDirectory(Path.GetDirectoryName(target));PrefabUtility.SaveAsPrefabAsset(actor,target);
   if(entry==null){entry=new HomeCompanionImports.Character{ResourceName=resource};list.Add(entry);}
   entry.Model=null;entry.Label=data.label+" · jacket & trousers";entry.DevelopmentOnly=false;entry.PreviewOnly=false;entry.Stationary=false;entry.Seated=false;
   if(!entry.DialogueProfile)entry.DialogueProfile=source?.DialogueProfile;
   if(!entry.DialogueProfile){var profile=ScriptableObject.CreateInstance<CompanionDialogueProfile>();profile.Topics=new[]{new CompanionDialogue.DialogueTopic{Title="Getting to know you",OpeningLine="I'm "+data.label+". Good to meet you.",Choices=new[]{new CompanionDialogue.DialogueChoice{PlayerLine="Want to explore together?",CompanionReply="Let's take a look around. There's a lot of city left to see."}}}};string path=folder+"/Dialogue.asset";var existing=AssetDatabase.LoadAssetAtPath<CompanionDialogueProfile>(path);if(existing){UnityEngine.Object.DestroyImmediate(profile);profile=existing;}else AssetDatabase.CreateAsset(profile,path);entry.DialogueProfile=profile;}
   options.Characters=list.ToArray();EditorUtility.SetDirty(options);AssetDatabase.SaveAssets();return entry.Label+": normal-mode original character with weighted modest garments; stable slot preserved.";
  }finally{UnityEngine.Object.DestroyImmediate(actor);}
 }
}}
