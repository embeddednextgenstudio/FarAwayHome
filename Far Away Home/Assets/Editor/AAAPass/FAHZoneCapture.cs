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
        static readonly string[] Paths={"Assets/Main_Scene.unity","Assets/Earth.unity","Assets/OrbitalPrison/OrbitalPrison.unity"};
        static FAHZoneCapture()
        {
            EditorApplication.playModeStateChanged+=Changed;
            EditorApplication.update+=Tick;
        }
        [MenuItem("Tools/FAH AAA/Performance/Profile Mars Earth Prison")]
        public static void Begin()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode || SessionState.GetBool(Key,false)) return;
            SessionState.SetString(Key+"Previous",AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene));
            SessionState.SetBool(Key+"Guard",SessionState.GetBool(Guard,false));
            SessionState.SetBool(Guard,true);
            SessionState.SetBool(Key,true);
            SessionState.SetInt(Key+"Index",0);
            Next();
        }
        static void Next()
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
                SessionState.SetFloat(Key+"Start",Time.realtimeSinceStartup);
            if(state!=PlayModeStateChange.EnteredEditMode) return;
            int n=SessionState.GetInt(Key+"Index",0);
            SessionState.SetInt(Key+"Index",SessionState.GetBool(Key+"Auto",false)?n+1:Paths.Length);
            EditorApplication.delayCall+=Next;
        }
        static void Tick()
        {
            if(!EditorApplication.isPlaying || !SessionState.GetBool(Key,false) || SessionState.GetInt(Key+"Index",-1)<0 ||
                !EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isPaused) return;
            if(Time.realtimeSinceStartup-SessionState.GetFloat(Key+"Start",float.PositiveInfinity)<22) return;
            SessionState.SetBool(Key+"Auto",true);
            EditorApplication.isPlaying=false;
        }
    }
}
