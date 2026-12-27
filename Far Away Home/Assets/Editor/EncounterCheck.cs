#if UNITY_EDITOR
using System.IO;
using System.Collections.Generic;
using FarAwayHome.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Unity.FPS.Game;

[InitializeOnLoad]
static class EncounterCheck
{
    const string Key="FAH.EncounterCheck", Guard="FAH.CompanionRepair.Verification", Report="Logs/EncounterCheck.txt", Request="Temp/EncounterCheck.request";
    static readonly string[] stages={"StreetBattle","Orbit","Carrier","Prison"};
    static int Index=>SessionState.GetInt(Key,-1);
    static double start,next;
    static int last;
    static bool launched;
    static Mouse mouse;
    static readonly List<double> samples=new();
    static double previous;
    static EncounterCheck(){EditorApplication.update+=Tick;EditorApplication.playModeStateChanged+=State;}
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Boot(){
        if(Index>=0 && Index<3) FreeRoamSession.RequestHomecoming(true,System.Enum.Parse<FreeRoamSession.MissionChapter>(stages[Index]));
    }
    static void Begin(int i){
        SessionState.SetInt(Key,i);
        SessionState.SetBool(Guard,true);
        SessionState.SetBool(Key+"next",false);
        EditorSceneManager.playModeStartScene=AssetDatabase.LoadAssetAtPath<SceneAsset>(i==3?"Assets/OrbitalPrison/OrbitalPrison.unity":"Assets/Main_Scene.unity");
        if(!EditorSceneManager.playModeStartScene){Restore();return;}
        File.AppendAllText(Report,"Starting "+stages[i]+"\n");
        EditorApplication.EnterPlaymode();
    }
    static void Restore(){
        SessionState.SetInt(Key,-1);
        SessionState.SetBool(Guard,SessionState.GetBool(Key+"guard",false));
        var path=SessionState.GetString(Key+"scene","");
        EditorSceneManager.playModeStartScene=path==""?null:AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
    }
    static void State(PlayModeStateChange state){
        if(Index<0)return;
        if(state==PlayModeStateChange.EnteredPlayMode){
            start=EditorApplication.timeSinceStartup;last=-1;launched=false;samples.Clear();previous=0;
        }
        if(state==PlayModeStateChange.ExitingPlayMode && mouse!=null && mouse.added)InputSystem.RemoveDevice(mouse);
        if(state==PlayModeStateChange.EnteredEditMode){
            int i=Index+1;
            if(i==3)i=4;
            if(i<4 && SessionState.GetBool(Key+"next",false))EditorApplication.delayCall+=()=>Begin(i);
            else {
                bool completed=SessionState.GetBool(Key+"next",false);
                Restore();
                if(completed) EditorApplication.delayCall+=FAHMission3PlayModeQA.RunBatch;
            }
        }
    }
    static void Finish(string line){
        File.AppendAllText(Report,line+"\n");SessionState.SetBool(Key+"next",true);EditorApplication.ExitPlaymode();
    }
    static void Tick(){
        double now=EditorApplication.timeSinceStartup;
        if(Index<0){
            if(now<next)return;next=now+1;
            if(!File.Exists(Request)||EditorApplication.isCompiling||EditorApplication.isUpdating)return;
            File.Delete(Request);
            if(EditorApplication.isPlayingOrWillChangePlaymode)return;
            SessionState.SetBool(Key+"guard",SessionState.GetBool(Guard,false));
            SessionState.SetString(Key+"scene",AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene));
            Begin(0);return;
        }
        if(!EditorApplication.isPlaying||start==0||SessionState.GetBool(Key+"next",false))return;
        if(now-start>(Index==3?300:150)){Finish("Timeout "+stages[Index]);return;}
        if(last==Time.frameCount)return;last=Time.frameCount;
        if(Index==3){
            const string results="Logs/Mission2CombatQA/results.txt";
            if(!launched && Time.timeSinceLevelLoad>3 && Object.FindAnyObjectByType<OrbitalPrisonWalkthrough>()){
                launched=true;FAHMission2PlayModeSmoke.RunCombatRoute();
            }
            if(launched && last%20==0 && File.Exists(results)&&File.ReadAllText(results).Contains("COMPLETE"))Finish("Prison test complete");
            return;
        }
        if(!launched){
            if(last%10!=0)return;
            var session=Object.FindAnyObjectByType<FreeRoamSession>();
            if(!session||!session.Player)return;
            var director=session.GetComponent("MarsInvasion");
            if(!director)return;
            string phase=director.GetType().GetField("phase",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(director).ToString();
            if(phase!=(Index==0?"Battle":Index==1?"Dogfight":"CarrierDeck"))return;
            session.Player.GetComponent<Health>().Invincible=true;
            mouse=InputSystem.AddDevice<Mouse>();mouse.MakeCurrent();
            launched=true;File.AppendAllText(Report,"Entered "+phase+"\n");
        }
        InputSystem.QueueStateEvent(mouse,new MouseState().WithButton(MouseButton.Left,last%40<35));
        if(samples.Count==15){
            int shadow=0,lights=0;
            foreach(var l in Object.FindObjectsByType<Light>())if(l.enabled){lights++;if(l.shadows!=LightShadows.None)shadow++;}
            File.AppendAllText(Report,$"Enabled lights {lights}, shadow casters {shadow}, animators {Object.FindObjectsByType<Animator>().Length}, cameras {Camera.allCamerasCount}\\n");
        }
        if(previous>0)samples.Add((now-previous)*1000);
        previous=now;
        if(samples.Count>=200){
            samples.RemoveRange(0,40);samples.Sort();
            Finish($"{stages[Index]} 160 frames median {samples[80]:F1} ms p95 {samples[152]:F1} ms");
        }
    }
}
#endif
