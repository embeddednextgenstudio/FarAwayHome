using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using FarAwayHome.Gameplay;

internal static class RoseyGameplayInstaller
{
    [Serializable] sealed class Pack { public Line[] lines; }
    [Serializable] sealed class Line { public string id, category, text, status; public float duration; }
    const string Folder="Assets/Audio/Dialogue/Rosey/Gameplay100/";
    [MenuItem("Tools/Far Away Home/Companions/Install Rosey Gameplay 100")]
    public static void Install()
    {
        if(EditorApplication.isPlaying)throw new Exception("Install outside Play Mode.");
        var pack=JsonUtility.FromJson<Pack>(File.ReadAllText(Folder+"manifest.json"));
        if(pack.lines.Length!=100 || pack.lines.Any(l=>l.status!="generated" || !File.Exists(Folder+l.id+".wav")))throw new Exception("Incomplete gameplay voice pack");
        AssetDatabase.StartAssetEditing();
        try{foreach(var line in pack.lines){var importer=AssetImporter.GetAtPath(Folder+line.id+".wav") as AudioImporter;
            var settings=importer.defaultSampleSettings;settings.loadType=AudioClipLoadType.DecompressOnLoad;settings.preloadAudioData=false;settings.sampleRateSetting=AudioSampleRateSetting.PreserveSampleRate;
            importer.defaultSampleSettings=settings;importer.forceToMono=true;importer.loadInBackground=false;importer.SaveAndReimport();}}
        finally{AssetDatabase.StopAssetEditing();}
        float seconds=0;var lines=pack.lines.Select(line=>{
            var clip=AssetDatabase.LoadAssetAtPath<AudioClip>(Folder+line.id+".wav");
            if(!clip || Mathf.Abs(clip.length-line.duration)>.04f)throw new Exception("Duration mismatch: "+line.id);
            clip.LoadAudioData();float[] samples=new float[clip.samples*clip.channels];
            if(!clip.GetData(samples,0)||!samples.Any(s=>Mathf.Abs(s)>.001f))throw new Exception("Unreadable/silent clip "+line.id);
            clip.UnloadAudioData();seconds+=clip.length;
            return new CompanionGameplayLine{Id=line.id,Context=(CompanionVoiceContext)Enum.Parse(typeof(CompanionVoiceContext),line.category),Text=line.text,Clip=clip};
        }).ToArray();
        var profile=AssetDatabase.LoadAssetAtPath<CompanionDialogueProfile>("Assets/Audio/Dialogue/Rosey/Rosey Dialogue.asset");
        Undo.RecordObject(profile,"Install Rosey gameplay speech");profile.GameplayLines=lines;EditorUtility.SetDirty(profile);AssetDatabase.SaveAssets();
        Debug.Log("Installed 100 Rosey gameplay lines; "+seconds.ToString("F2")+" seconds; all durations and waveform data validated. Existing conversation topics: "+profile.Topics.Length);
    }
}
