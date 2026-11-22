using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using Unity.Profiling;
namespace FarAwayHome.Gameplay
{
    // Explicit diagnostic capture only; never installed automatically.
    [DefaultExecutionOrder(20000)]
    public sealed class WorldPerformanceProbe:MonoBehaviour
    {
        public string CaptureName="baseline";
        public float Duration=20;
        public bool LockView;
        public Vector3 ViewPosition;
        public Quaternion ViewRotation;
        void LateUpdate(){if(LockView&&Camera.main)Camera.main.transform.SetPositionAndRotation(ViewPosition,ViewRotation);}
        float start,warmup;
        readonly List<float> samples=new();
        ProfilerRecorder mainThread,gc,draws,triangles;
        long mainSum,gcSum,drawSum,triSum;
        void Start()
        {
            start=Time.realtimeSinceStartup;warmup=start+2;
            mainThread=ProfilerRecorder.StartNew(ProfilerCategory.Internal,"Main Thread",1);
            gc=ProfilerRecorder.StartNew(ProfilerCategory.Memory,"GC Allocated In Frame",1);
            draws=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Draw Calls Count",1);
            triangles=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Triangles Count",1);
        }
        void Update()
        {
            if(Time.realtimeSinceStartup<warmup)return;
            samples.Add(Time.unscaledDeltaTime*1000);
            if(mainThread.Valid)mainSum+=mainThread.LastValue;
            if(gc.Valid)gcSum+=gc.LastValue;
            if(draws.Valid)drawSum+=draws.LastValue;
            if(triangles.Valid)triSum+=triangles.LastValue;
            if(Time.realtimeSinceStartup-start<Duration)return;
            samples.Sort();int n=samples.Count;
            var lines=new List<string>{"Capture: "+CaptureName,"Resolution: "+Screen.width+" x "+Screen.height,"Samples: "+n,"Mean frame ms: "+samples.Average().ToString("F2"),"Median frame ms: "+samples[n/2].ToString("F2"),"P95 frame ms: "+samples[Math.Min(n-1,(int)(n*.95))].ToString("F2"),"Main thread ms: "+(mainSum/(double)n/1000000).ToString("F2"),"GC bytes/frame: "+gcSum/n,"Draw calls/frame: "+drawSum/n,"Triangles/frame: "+triSum/n,"Allocated memory MB: "+(UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong()/1048576),"Reserved memory MB: "+(UnityEngine.Profiling.Profiler.GetTotalReservedMemoryLong()/1048576)};
            foreach(var camera in FindObjectsByType<Camera>())if(camera.enabled)lines.Add("Camera: "+camera.name+" type="+camera.cameraType+" target="+(camera.targetTexture?camera.targetTexture.width+"x"+camera.targetTexture.height:"screen"));
            foreach(var type in FindObjectsByType<MonoBehaviour>().Where(x=>x.enabled).GroupBy(x=>x.GetType().Name).OrderByDescending(x=>x.Count()).Take(20))lines.Add("Enabled scripts: "+type.Key+" = "+type.Count());
            string folder=Path.Combine(Application.dataPath,"../Library/PerformanceReview");Directory.CreateDirectory(folder);File.WriteAllLines(Path.Combine(folder,CaptureName+".txt"),lines);
            Debug.Log("Performance capture saved: "+CaptureName+" mean="+samples.Average().ToString("F2")+"ms");Destroy(gameObject);
        }
        void OnDestroy(){mainThread.Dispose();gc.Dispose();draws.Dispose();triangles.Dispose();}
    }
}
