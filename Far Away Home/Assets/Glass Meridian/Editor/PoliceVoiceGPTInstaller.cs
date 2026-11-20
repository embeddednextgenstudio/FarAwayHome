using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using FarAwayHome.Gameplay;

internal static class PoliceVoiceGPTInstaller
{
    [Serializable] sealed class Manifest { public Entry[] lines; }
    [Serializable] sealed class Entry { public string id,context,text;public float duration; }
    const string Folder="Assets/Audio/Police/VoiceGPT/";
    [MenuItem("Tools/Far Away Home/Audio/Install Police VoiceGPT Experiment")]
    public static void Install()
    {
        if(EditorApplication.isPlaying)throw new Exception("Install outside Play Mode.");
        var manifest=JsonUtility.FromJson<Manifest>(File.ReadAllText(Folder+"manifest.json"));
        if(manifest.lines==null||manifest.lines.Length!=12)throw new Exception("Expected all 12 generated lines.");
        foreach(var line in manifest.lines)
        {
            var importer=AssetImporter.GetAtPath(Folder+line.id+".wav") as AudioImporter;
            if(!importer)throw new Exception("Missing generated clip "+line.id);
            var settings=importer.defaultSampleSettings;settings.preloadAudioData=false;settings.loadType=AudioClipLoadType.DecompressOnLoad;settings.sampleRateSetting=AudioSampleRateSetting.PreserveSampleRate;
            importer.defaultSampleSettings=settings;importer.loadInBackground=false;importer.forceToMono=true;importer.SaveAndReimport();
        }
        string path="Assets/Resources/PoliceVoiceGPT.asset";
        Directory.CreateDirectory("Assets/Resources");AssetDatabase.Refresh();
        var profile=AssetDatabase.LoadAssetAtPath<PoliceVoiceProfile>(path);
        if(!profile){profile=ScriptableObject.CreateInstance<PoliceVoiceProfile>();AssetDatabase.CreateAsset(profile,path);}
        Undo.RecordObject(profile,"Install police VoiceGPT experiment");float seconds=0;
        profile.Lines=manifest.lines.Select(line=>{
            var clip=AssetDatabase.LoadAssetAtPath<AudioClip>(Folder+line.id+".wav");
            if(!clip||Mathf.Abs(clip.length-line.duration)>.04f)throw new Exception("Clip duration mismatch "+line.id);
            clip.LoadAudioData();var samples=new float[clip.samples*clip.channels];if(!clip.GetData(samples,0)||!samples.Any(x=>Mathf.Abs(x)>.001f))throw new Exception("Empty audio "+line.id);clip.UnloadAudioData();seconds+=clip.length;
            return new PoliceVoiceProfile.Line{Id=line.id,Context=(PoliceVoiceContext)Enum.Parse(typeof(PoliceVoiceContext),line.context),Text=line.text,Clip=clip};
        }).ToArray();
        EditorUtility.SetDirty(profile);AssetDatabase.SaveAssets();Debug.Log("Police VoiceGPT experiment installed: 12 lines, "+seconds.ToString("F2")+" seconds. Local models are not used in Play Mode.");
    }
}
