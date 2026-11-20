using System;
using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEditor.Scripting.Python;
using UnityEngine;
using Debug=UnityEngine.Debug;

/// <summary>Run the imported VoiceGPT engine outside Unity's process, then import baked WAVs.</summary>
internal static class PoliceVoiceGPTBaker
{
    static Process bake;
    static string output;
    static readonly object LogLock=new object();
    [MenuItem("Tools/Far Away Home/Audio/Bake Police Lines with VoiceGPT")]
    static void Bake()
    {
        if(EditorApplication.isPlaying){Debug.LogWarning("Bake speech outside Play Mode.");return;}
        if(bake!=null){Debug.LogWarning("A police voice bake is already running.");return;}
        PythonRunner.EnsureInitialized();
        string root=Path.GetDirectoryName(Application.dataPath);
        output=Path.Combine(root,"Library/PoliceVoiceGPTBake");Directory.CreateDirectory(output);
        string script=Path.Combine(Application.dataPath,"Glass Meridian/Editor/VoiceGPT/generate_police.py");
        string lines=Path.Combine(Application.dataPath,"Audio/Police/VoiceGPT/lines.json");
        string Quote(string path)=>"\""+path+"\"";
        var start=new ProcessStartInfo(PythonSettings.kDefaultPythonFullPath){WorkingDirectory=root,UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=System.Text.Encoding.UTF8,StandardErrorEncoding=System.Text.Encoding.UTF8,
            Arguments=Quote(script)+" --project "+Quote(root)+" --output "+Quote(output)+" --lines "+Quote(lines)+" --voice Royce"};
        string log=Path.Combine(output,"generation.log");File.WriteAllText(log,"");
        bake=new Process{StartInfo=start};
        bake.OutputDataReceived+=(sender,args)=>{if(args.Data!=null)lock(LogLock)File.AppendAllText(log,args.Data+Environment.NewLine);};
        bake.ErrorDataReceived+=(sender,args)=>{if(args.Data!=null)lock(LogLock)File.AppendAllText(log,args.Data+Environment.NewLine);};
        bake.Start();bake.BeginOutputReadLine();bake.BeginErrorReadLine();EditorApplication.update+=Poll;
        Debug.Log("Police VoiceGPT bake started outside Unity. It uses the project's local Python dependencies. Output: "+output);
    }
    static void Poll()
    {
        if(bake==null||!bake.HasExited)return;
        EditorApplication.update-=Poll;bake.WaitForExit();int code=bake.ExitCode;bake.Dispose();bake=null;
        if(code!=0){Debug.LogError("VoiceGPT bake failed (exit "+code+"). See "+Path.Combine(output,"generation.log"));return;}
        string destination=Path.Combine(Application.dataPath,"Audio/Police/VoiceGPT");Directory.CreateDirectory(destination);
        foreach(string wav in Directory.GetFiles(output,"police_*.wav"))File.Copy(wav,Path.Combine(destination,Path.GetFileName(wav)),true);
        File.Copy(Path.Combine(output,"manifest.json"),Path.Combine(destination,"manifest.json"),true);
        AssetDatabase.Refresh();PoliceVoiceGPTInstaller.Install();
    }
}
