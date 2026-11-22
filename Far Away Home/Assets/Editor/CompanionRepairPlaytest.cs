using UnityEditor;
using UnityEngine;
using FarAwayHome.Gameplay;
namespace FarAwayHome.Editor
{
    [InitializeOnLoad]
    public static class CompanionRepairPlaytest
    {
        static CompanionRepairPlaytest(){EditorApplication.update+=Tick;}
        static void Tick()
        {
            if(!SessionState.GetBool("FAH.CompanionRepair.Verification",false)||!EditorApplication.isPlaying)return;
            foreach(var session in Object.FindObjectsByType<FreeRoamSession>())session.SuspendAutosaveForVerification();
        }
    }
}
