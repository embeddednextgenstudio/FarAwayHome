using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using System.IO;

namespace FarAwayHome.EditorTools
{
    [InitializeOnLoad]
    public static class FAHZoneCapture
    {
        const string Key="FAH.AAA.Profile", Guard="FAH.CompanionRepair.Verification";
        static readonly string[] Paths={"Assets/Main_Scene.unity","Assets/Earth.unity","Assets/OrbitalPrison/OrbitalPrison.unity",FAHPass.Slice};
        static FAHZoneCapture()
        {
            EditorApplication.playModeStateChanged+=Changed;
            EditorApplication.update+=Tick;
        }
        [MenuItem("Tools/FAH AAA/Performance/Profile Mars Earth Prison and Slice")]
        public static void Begin() => BeginAt(0);
        [MenuItem("Tools/FAH AAA/Performance/Profile Earth through Slice")]
        public static void Meridian() => BeginAt(1);
        [MenuItem("Tools/FAH AAA/Slice/Profile comparison and dialogue")]
        public static void Compare()=>BeginAt(3);
        static void BeginAt(int index)
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode || SessionState.GetBool(Key,false)) return;
            SessionState.SetString(Key+"Previous",AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene));
            SessionState.SetBool(Key+"Guard",SessionState.GetBool(Guard,false));
            SessionState.SetBool(Guard,true);
            SessionState.SetBool(Key,true);
            SessionState.SetInt(Key+"Index",index);
            Next();
        }
        public static void Next()
        {
            int n=SessionState.GetInt(Key+"Index",0);
            if(n>=Paths.Length || !AssetDatabase.LoadAssetAtPath<SceneAsset>(Paths[n]))
            {
                string prior=SessionState.GetString(Key+"Previous","");
                EditorSceneManager.playModeStartScene=prior==""?null:AssetDatabase.LoadAssetAtPath<SceneAsset>(prior);
                SessionState.SetBool(Guard,SessionState.GetBool(Key+"Guard",false));
                SessionState.SetBool(Key,false);
                return;
            }
            SessionState.SetBool(Key+"Auto",false);
            EditorSceneManager.playModeStartScene=AssetDatabase.LoadAssetAtPath<SceneAsset>(Paths[n]);
            EditorApplication.isPlaying=true;
        }
        static void Changed(PlayModeStateChange state)
        {
            if(!SessionState.GetBool(Key,false) || SessionState.GetInt(Key+"Index",-1)<0) return;
            if(state==PlayModeStateChange.EnteredPlayMode)
                {
                shot=0;
                SessionState.SetFloat(Key+"Start",Time.realtimeSinceStartup);
                if(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name=="Earth")
                {
                    var street=GameObject.Find("Landing avenue");
                    var camera=new GameObject("QA Meridian approach").AddComponent<Camera>();
                    camera.tag="MainCamera";
                    camera.transform.position=(street ? street.transform.position : new Vector3(1100,0,-761))+new Vector3(0,2,-95);
                    camera.transform.rotation=Quaternion.Euler(-6,0,0);
                    camera.farClipPlane=2400;
                }
            }
            if(state!=PlayModeStateChange.EnteredEditMode) return;
            int n=SessionState.GetInt(Key+"Index",0);
            SessionState.SetInt(Key+"Index",SessionState.GetBool(Key+"Auto",false)?n+1:Paths.Length);
            SessionState.SetBool(Key+"Continue",true);
        }
        static int shot;
        static float switched;
        static void Tick()
        {
            if(!EditorApplication.isPlayingOrWillChangePlaymode && SessionState.GetBool(Key+"Continue",false))
            {
                SessionState.SetBool(Key+"Continue",false);
                Next();
                return;
            }
            if(!EditorApplication.isPlaying || !SessionState.GetBool(Key,false) || SessionState.GetInt(Key+"Index",-1)<0 ||
                !EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isPaused) return;
            float seconds=Time.realtimeSinceStartup-SessionState.GetFloat(Key+"Start",float.PositiveInfinity);
            int index=SessionState.GetInt(Key+"Index",0);
            if(seconds>8 && shot==0)
            {
                Directory.CreateDirectory("Logs");
                ScreenCapture.CaptureScreenshot("Logs/FAH-zone-"+index+".png");
                shot++;
            }
            if(index==3)
            {
                if(seconds>10 && shot==1){ Gameplay.FAHQuality.Enabled=false; shot++; }
                if(seconds>12 && shot==2){ ScreenCapture.CaptureScreenshot("Logs/FAH-before.png"); shot++; }
                if(seconds>14 && shot==3)
                {
                    Gameplay.FAHQuality.Enabled=true;
                    Gameplay.FAHQuality.Level=Gameplay.FAHQuality.Tier.High;
                    switched=seconds;
                    shot++;
                }
                if(shot==4 && seconds-switched>6 && !ShaderUtil.anythingCompiling)
                {
                    ScreenCapture.CaptureScreenshot("Logs/FAH-high.png"); shot++;
                    switched=seconds;
                }
                if(shot==5 && seconds-switched>1)
                {
                    var demo=Object.FindAnyObjectByType<Gameplay.FAHStreetSlice>();
                    if(demo) demo.CheckEncounter();
                    switched=seconds;
                    shot++;
                }
                if(shot==6 && seconds-switched>2.5f)
                {
                    ScreenCapture.CaptureScreenshot("Logs/FAH-dialogue.png");shot++;
                    switched=seconds;
                }
                if(seconds<100 && (shot<7 || seconds-switched<2))return;
            }
            if(seconds<22) return;
            SessionState.SetBool(Key+"Auto",true);
            EditorApplication.isPlaying=false;
        }
    }
}
