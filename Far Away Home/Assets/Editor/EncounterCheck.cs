#if UNITY_EDITOR
using System.IO;
using UnityEditor;
[InitializeOnLoad]
static class EncounterCheck
{
    static EncounterCheck() { EditorApplication.update += Tick; }
    static void Tick()
    {
        const string path="Temp/EncounterCheck.request";
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating || !File.Exists(path)) return;
        var mode=File.ReadAllText(path).Trim();
        File.Delete(path);
        if (mode=="moon") FAHMission3PlayModeQA.RunBatch();
        if (mode=="menu") FAHMission3PlayModeQA.RunMenuReplay();
    }
}
#endif
