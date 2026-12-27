using UnityEditor;
using UnityEngine;
using System.IO;

[InitializeOnLoad]
static class FAHLocalMissionCheck
{
    const string Request="Temp/FAHLocalMissionCheck.request";
    static double next;
    static FAHLocalMissionCheck() => EditorApplication.update+=Poll;
    static void Poll()
    {
        if(EditorApplication.timeSinceStartup<next) return;
        next=EditorApplication.timeSinceStartup+1;
        if(!File.Exists(Request) || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        var command=File.ReadAllText(Request).Trim();
        File.Delete(Request);
        if(EditorApplication.isPlayingOrWillChangePlaymode || Application.isBatchMode) return;
        if(command=="moon" && !SessionState.GetBool("FAH.Mission3.QA.Running",false))
            FAHMission3PlayModeQA.RunBatch();
    }
}
