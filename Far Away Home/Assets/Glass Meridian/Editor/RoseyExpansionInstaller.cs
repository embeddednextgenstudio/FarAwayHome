using System;using System.IO;using System.Linq;using System.Collections.Generic;using UnityEngine;using UnityEditor;using UnityEditor.SceneManagement;using FarAwayHome.Gameplay;
internal static class RoseyExpansionInstaller {
[Serializable] public sealed class Pack { public Group[] groups;public Line[] lines; }
[Serializable] public sealed class Group { public string key,title; }
[Serializable] public sealed class Line { public string id,group,topic,kind,prompt,text,status;public float duration; }
const string Folder="Assets/Audio/Dialogue/Rosey/Expansion100/";
[MenuItem("Tools/Far Away Home/Companions/Install Rosey 100 Lines")]
static void Install(){
if(EditorApplication.isPlaying){Debug.LogError("Install dialogue outside Play Mode.");return;}
var pack=JsonUtility.FromJson<Pack>(File.ReadAllText(Folder+"manifest.json"));
if(pack.lines.Length!=100||pack.lines.Any(l=>l.status!="generated"))throw new Exception("The pack is not fully generated.");
if(pack.lines.Any(l=>!File.Exists(Folder+l.id+".wav")))throw new Exception("Some dialogue downloads are missing.");
AssetDatabase.StartAssetEditing();
try {foreach(var line in pack.lines){string path=Folder+line.id+".wav";var importer=(AudioImporter)AssetImporter.GetAtPath(path);if(!importer)throw new Exception("Audio importer missing for "+line.id);var settings=importer.defaultSampleSettings;settings.loadType=AudioClipLoadType.DecompressOnLoad;settings.sampleRateSetting=AudioSampleRateSetting.PreserveSampleRate;settings.preloadAudioData=false;importer.defaultSampleSettings=settings;importer.loadInBackground=false;importer.forceToMono=true;importer.SaveAndReimport();}}
finally {AssetDatabase.StopAssetEditing();}
var clips=new Dictionary<string,AudioClip>();float seconds=0;int silent=0;
foreach(var line in pack.lines){var clip=AssetDatabase.LoadAssetAtPath<AudioClip>(Folder+line.id+".wav");if(!clip||Mathf.Abs(clip.length-line.duration)>.04f)throw new Exception("Invalid duration "+line.id);clip.LoadAudioData();var data=new float[clip.samples*clip.channels];if(!clip.GetData(data,0)||!data.Any(v=>Mathf.Abs(v)>.001f))silent++;clip.UnloadAudioData();clips[line.id]=clip;seconds+=clip.length;}
if(silent>0)throw new Exception("Silent or unreadable clips: "+silent);
var profile=AssetDatabase.LoadAssetAtPath<CompanionDialogueProfile>("Assets/Audio/Dialogue/Rosey/Rosey Dialogue.asset");Undo.RecordObject(profile,"Install 100 Rosey voice lines");var topics=profile.Topics.ToList();
foreach(var group in pack.groups){var lines=pack.lines.Where(l=>l.group==group.key).ToArray();var opening=lines.Single(l=>l.kind=="opening");var topic=new CompanionDialogue.DialogueTopic{Title=group.title,OpeningLine=opening.text,OpeningVoice=clips[opening.id],Choices=lines.Where(l=>l.kind=="reply").Select(l=>new CompanionDialogue.DialogueChoice{PlayerLine=l.prompt,CompanionReply=l.text,CompanionVoice=clips[l.id]}).ToArray()};int existing=topics.FindIndex(t=>t.Title==group.title);if(existing>=0)topics[existing]=topic;else topics.Add(topic);}
profile.Topics=topics.ToArray();EditorUtility.SetDirty(profile);AssetDatabase.SaveAssets();EditorSceneManager.SaveOpenScenes();
Debug.Log("Rosey pack installed: 100 voiced lines; "+pack.groups.Length+" topics; "+seconds.ToString("F2")+" seconds; "+silent+" silent clips.");
}
}