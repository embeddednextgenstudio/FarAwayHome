using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Unity.Profiling;
using System.Collections.Generic;

namespace FarAwayHome.Gameplay
{
    [DefaultExecutionOrder(32000)]
    public sealed class FAHFrameMeter : MonoBehaviour
    {
        bool show;
        static readonly bool Benchmark = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-fahBenchmark") >= 0;
        int exceptions;
        void CountException(string message, string trace, LogType type)
        {
            if (type == LogType.Exception || type == LogType.Error) exceptions++;
        }
        float elapsed;
        int frames;
        string label;
        readonly List<float> sample = new(256);
        ProfilerRecorder draws, gc, main, shadows, batches, scripts, canvas;
        readonly FrameTiming[] timing = new FrameTiming[1];
        string zone;
        float warm;
        long drawTotal, gcTotal, mainTotal, shadowTotal, batchTotal, scriptTotal, canvasTotal;
        double gpu;
        int gpuFrames;
        public static bool SuspendMarsDistricts => MarsInvasion.RemoteCampaign;
        public static bool CombatVisibility => MarsInvasion.CombatVisibility;
        public static Camera MissionCamera => MarsInvasion.EnvironmentCamera;
        public static string Zone
        {
            get
            {
                if (MoonMission.AwayFromMars) return MoonMission.InFlight ? "Space" : "Moon";
                if (OrbitalPrisonWalkthrough.CampaignTransportActive) return "Prison";
                if (MarsInvasion.OnShadowsEarth) return "Earth";
                return SceneManager.GetActiveScene().name switch {
                    "Earth"=>"Earth","ShipInterior"=>"Ship","OrbitalPrison"=>"Prison",
                    "Main_Scene" or "MainScene"=>"Mars","FAHStreetSlice"=>"Slice",_=>"Menu" };
            }
        }
        void OnEnable()
        {
            if (Benchmark) Application.logMessageReceived += CountException;
            draws=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Draw Calls Count");
            gc=ProfilerRecorder.StartNew(ProfilerCategory.Memory,"GC Allocated In Frame");
            main=ProfilerRecorder.StartNew(ProfilerCategory.Internal,"Main Thread");
            shadows=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Shadow Casters Count");
            batches=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Batches Count");
            scripts=ProfilerRecorder.StartNew(ProfilerCategory.Scripts,"BehaviourUpdate");
            canvas=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Canvas.BuildBatch");
        }
        void OnDisable()
        {
            Application.logMessageReceived -= CountException;
            draws.Dispose();gc.Dispose();main.Dispose();shadows.Dispose();batches.Dispose();scripts.Dispose();canvas.Dispose();
        }
        static long Read(ProfilerRecorder p)=>p.Valid ? p.LastValue : 0;
        void Update()
        {
            ReadableGameText.BeginFrame();
            if (Keyboard.current?.f3Key.wasPressedThisFrame==true) show=!show;
            if(show && Keyboard.current?.f4Key.wasPressedThisFrame==true)
                FAHQuality.Level=(FAHQuality.Tier)(((int)FAHQuality.Level+1)%4);
            elapsed+=Time.unscaledDeltaTime;
            frames++;
            if (elapsed>=.5f)
            {
                if(show) label=$"{Zone} {FAHQuality.Level} [F4] {frames/elapsed:F0} FPS  {elapsed*1000/frames:F1} ms   {Read(draws)} draws  GC {Read(gc)/1024} KiB";
                frames=0;elapsed=0;
            }
            var encounter = MarsInvasion.CombatProfile;
#if UNITY_EDITOR
            if (!Benchmark && encounter == null && !UnityEditor.SessionState.GetBool("FAH.AAA.Profile",false) && !UnityEditor.SessionState.GetBool("FAH.Mission3.QA.Running",false)) return;
#else
            if (!Benchmark) return;
#endif
            string profile = OrbitalPrisonWalkthrough.CampaignTransportActive ?
                (OrbitalPrisonWalkthrough.CampaignPrison.OnRescueCarrier ? "RescueCarrier" : "Prison") :
                MoonMission.AwayFromMars ? Zone : encounter ?? Zone;
            if(zone!=profile)
            {
                zone=profile;warm=Time.realtimeSinceStartup+2;
                sample.Clear();drawTotal=gcTotal=mainTotal=shadowTotal=batchTotal=scriptTotal=canvasTotal=0;
                gpu=0;gpuFrames=0;exceptions=0;
            }
            if(Time.realtimeSinceStartup<warm || sample.Count>=120 || zone=="Menu") return;
            FrameTimingManager.CaptureFrameTimings();
            if(FrameTimingManager.GetLatestTimings(1,timing)>0 && timing[0].gpuFrameTime>0)
            {gpu+=timing[0].gpuFrameTime;gpuFrames++;}
            sample.Add(Time.unscaledDeltaTime*1000);
            long count = Read(draws);
#if UNITY_EDITOR
            if (count <= 0) count = UnityEditor.UnityStats.drawCalls;
#endif
            drawTotal+=count;gcTotal+=Read(gc);mainTotal+=Read(main);shadowTotal+=Read(shadows);
            batchTotal+=Read(batches);scriptTotal+=Read(scripts);canvasTotal+=Read(canvas);
            if(sample.Count!=120 && (Benchmark || sample.Count!=60)) return;
            var sorted=sample.ToArray();
            System.Array.Sort(sorted);
            int n=sorted.Length, particles=0, systems=0;
            foreach(var ps in FindObjectsByType<ParticleSystem>()) { particles+=ps.particleCount;systems++; }
            string Ms(long v)=>v>0?(v/1e6/n).ToString("F2"):"n/a";
            string row=$"{zone} {FAHQuality.Level} {Screen.width}x{Screen.height} n={n} median={sorted[n/2]:F2}ms p95={sorted[n*95/100]:F2}ms main={Ms(mainTotal)} gpu={(gpuFrames>0?(gpu/gpuFrames).ToString("F2"):"n/a")} Update={Ms(scriptTotal)} canvas={Ms(canvasTotal)} draws={drawTotal/n} batches={(batchTotal>0?(batchTotal/n).ToString():"n/a")} shadows={shadowTotal/n} gcBytes={gcTotal/n} particles={particles}/{systems}";
            if (Benchmark)
            {
                long resident = -1;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
                using (var process = System.Diagnostics.Process.GetCurrentProcess()) resident = process.WorkingSet64;
#endif
                row += $" split={MoonMission.SplitSegments} residentBytes={resident} errors={exceptions} scenes={SceneManager.sceneCount} cpu={SystemInfo.processorType} gpuDevice={SystemInfo.graphicsDeviceName}";
                Debug.Log("[FAH benchmark] " + row);
            }
#if UNITY_EDITOR
            System.IO.Directory.CreateDirectory("Logs");
            System.IO.File.AppendAllText("Logs/FAH-frames.txt",row+System.Environment.NewLine);
#endif
        }
        void OnGUI()
        {
            ReadableGameText.Flush();
            if(show && Event.current.type==EventType.Repaint)
                GUI.Box(new Rect(Screen.width-370,48,360,25),label??"Sampling...");
        }
    }
}
