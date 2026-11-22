#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Unity.FPS.Gameplay;

namespace FarAwayHome.Gameplay
{
    // Local, opt-in verification commands. Never runs in a player build.
    [InitializeOnLoad] internal static class PresentationAuditHarness
    {
        static readonly string Folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../Library/PresentationAudit"));
        static double next;
        [Serializable] sealed class SavedPrefs {public bool worldExists,messagesExists;public string world,messages;}
        static PresentationAuditHarness(){EditorApplication.update+=Poll;}
        static void Poll()
        {
            if(EditorApplication.timeSinceStartup<next||EditorApplication.isCompiling)return;next=EditorApplication.timeSinceStartup+.5;
            string file=Path.Combine(Folder,"request.txt");if(!File.Exists(file))return;
            string request=File.ReadAllText(file).Trim();File.Delete(file);
            try{string response=Run(request);File.WriteAllText(Path.Combine(Folder,"response.txt"),request+"\n"+response);}
            catch(Exception e){File.WriteAllText(Path.Combine(Folder,"response.txt"),request+"\nERROR "+e);Debug.LogException(e);}
        }
        static string Run(string command)
        {
            Directory.CreateDirectory(Folder);
            var session=UnityEngine.Object.FindAnyObjectByType<FreeRoamSession>();
            if(session&&EditorApplication.isPlaying)session.SaveKey=FreeRoamSession.DefaultSaveKey+".PresentationAudit";
            switch(command)
            {
                case "begin":
                case "fresh":
                    if(EditorApplication.isPlaying)return "Already playing";
                    if(!File.Exists(Path.Combine(Folder,"protected-prefs.json")))File.WriteAllText(Path.Combine(Folder,"protected-prefs.json"),JsonUtility.ToJson(new SavedPrefs{worldExists=PlayerPrefs.HasKey(FreeRoamSession.DefaultSaveKey),world=PlayerPrefs.GetString(FreeRoamSession.DefaultSaveKey,""),messagesExists=PlayerPrefs.HasKey("FarAwayHome.Messenger.v1"),messages=PlayerPrefs.GetString("FarAwayHome.Messenger.v1","")}));
                    if(command=="fresh")PlayerPrefs.DeleteKey(FreeRoamSession.DefaultSaveKey);
                    EditorApplication.isPlaying=true;return "Entering Play; original saves protected";
                case "stop":EditorApplication.isPlaying=false;return "Leaving Play";
                case "restore":
                    if(EditorApplication.isPlaying)return "Stop first";
                    var saved=JsonUtility.FromJson<SavedPrefs>(File.ReadAllText(Path.Combine(Folder,"protected-prefs.json")));
                    if(saved.worldExists)PlayerPrefs.SetString(FreeRoamSession.DefaultSaveKey,saved.world);else PlayerPrefs.DeleteKey(FreeRoamSession.DefaultSaveKey);
                    if(saved.messagesExists)PlayerPrefs.SetString("FarAwayHome.Messenger.v1",saved.messages);else PlayerPrefs.DeleteKey("FarAwayHome.Messenger.v1");
                    PlayerPrefs.DeleteKey(FreeRoamSession.DefaultSaveKey+".PresentationAudit");PlayerPrefs.Save();return "Original progression and messages restored";
                case "range":
                    if(!session||!session.Player)return "Player unavailable";
                    var range=UnityEngine.Object.FindAnyObjectByType<BotTrainingRange>();if(!range)return "Range unavailable";
                    var p=session.Player;var cc=p.GetComponent<CharacterController>();bool enabled=cc&&cc.enabled;if(cc)cc.enabled=false;
                    p.transform.SetPositionAndRotation(range.transform.TransformPoint(new Vector3(5,.1f,-15)),range.transform.rotation);p.CharacterVelocity=Vector3.zero;
                    if(cc)cc.enabled=enabled;if(p.PlayerCamera){p.PlayerCamera.transform.localRotation=Quaternion.identity;p.PlayerCamera.fieldOfView=60;}
                    return "Range fixture "+p.transform.position+" console="+range.Console.position;
                case "measure":
                    if(!EditorApplication.isPlaying)return "Play first";
                    var probe=new GameObject("Presentation audit sample").AddComponent<PresentationAuditSample>();probe.Output=Path.Combine(Folder,"timing-"+DateTime.Now.ToString("HHmmss")+".json");return "Sampling 20 seconds to "+probe.Output;
                case "clip":
                    if(!EditorApplication.isPlaying)return "Play first";
                    var clip=new GameObject("Presentation audit clip").AddComponent<PresentationAuditClip>();clip.Folder=Path.Combine(Folder,"ClipFrames");Directory.CreateDirectory(clip.Folder);return "Capturing 5 seconds at 10fps; exclude from profiling";
                case "snapshot":return Snapshot();
            }
            if(command.StartsWith("capture:")){string name=command.Substring(8);if(name.Any(c=>!char.IsLetterOrDigit(c)&&c!='-'&&c!='_'))return "Invalid capture name";ScreenCapture.CaptureScreenshot(Path.Combine(Folder,name+".png"));return "Capture requested at "+Screen.width+"x"+Screen.height;}
            return "Unknown command";
        }
        static string Snapshot()
        {
            var lights=UnityEngine.Object.FindObjectsByType<Light>();var cameras=UnityEngine.Object.FindObjectsByType<Camera>();
            string text="Unity "+Application.unityVersion+" scene="+UnityEngine.SceneManagement.SceneManager.GetActiveScene().path+" dirty="+UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty+" play="+EditorApplication.isPlaying+"\n";
            text+="Screen="+Screen.width+"x"+Screen.height+" quality="+QualitySettings.names[QualitySettings.GetQualityLevel()]+" target="+Application.targetFrameRate+" vSync="+QualitySettings.vSyncCount+"\n";
            text+="GPU="+SystemInfo.graphicsDeviceName+" VRAM="+SystemInfo.graphicsMemorySize+" CPU="+SystemInfo.processorType+" RAM="+SystemInfo.systemMemorySize+"\n";
            text+="Lights="+lights.Length+" enabled="+lights.Count(x=>x.enabled)+" shadows="+lights.Count(x=>x.enabled&&x.shadows!=LightShadows.None)+" cameras="+cameras.Length+" enabled cameras="+cameras.Count(x=>x.enabled)+" postFX="+cameras.Count(x=>x.TryGetComponent<UniversalAdditionalCameraData>(out var d)&&d.renderPostProcessing)+"\n";
            text+="Renderers="+UnityEngine.Object.FindObjectsByType<Renderer>().Length+" animators="+UnityEngine.Object.FindObjectsByType<Animator>().Length+"\n";
            foreach(var f in UnityEngine.Object.FindObjectsByType<FieldTerminal>())text+="Phone="+f.enabled+" player="+(f.Player?f.Player.transform.position.ToString():"missing")+"\n";
            foreach(var range in UnityEngine.Object.FindObjectsByType<BotTrainingRange>())text+="Range="+range.transform.position+" running="+range.Running+" kills="+range.DestroyedBots+" hits="+range.Hits+"\n";
            File.WriteAllText(Path.Combine(Folder,"snapshot-"+DateTime.Now.ToString("HHmmss")+".txt"),text);return text;
        }
    }

    internal sealed class PresentationAuditSample:MonoBehaviour
    {
        public string Output;
        readonly System.Collections.Generic.List<float> frames=new();float elapsed,warmup=2;
        void Update()
        {
            if(warmup>0){warmup-=Time.unscaledDeltaTime;return;}frames.Add(Time.unscaledDeltaTime*1000);elapsed+=Time.unscaledDeltaTime;
            if(elapsed<20)return;frames.Sort();int n=frames.Count;
            File.WriteAllText(Output,"{\"editor\":true,\"width\":"+Screen.width+",\"height\":"+Screen.height+",\"frames\":"+n+",\"mean_ms\":"+frames.Average().ToString(System.Globalization.CultureInfo.InvariantCulture)+",\"median_ms\":"+frames[n/2].ToString(System.Globalization.CultureInfo.InvariantCulture)+",\"p95_ms\":"+frames[Mathf.Min(n-1,(int)(n*.95f))].ToString(System.Globalization.CultureInfo.InvariantCulture)+",\"max_ms\":"+frames[n-1].ToString(System.Globalization.CultureInfo.InvariantCulture)+"}");Destroy(gameObject);
        }
    }
    internal sealed class PresentationAuditClip:MonoBehaviour
    {
        public string Folder;int frame;float next;
        void Update(){if(Time.unscaledTime<next)return;next=Time.unscaledTime+.1f;ScreenCapture.CaptureScreenshot(Path.Combine(Folder,"frame-"+frame.ToString("000")+".png"));frame++;if(frame>=50){File.WriteAllText(Path.Combine(Folder,"complete.txt"),"50 frames, 10fps nominal; editor sampling");Destroy(gameObject);}}
    }
}
#endif
