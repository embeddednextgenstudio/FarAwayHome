#if UNITY_EDITOR
using UnityEngine;
namespace FarAwayHome.Gameplay
{
    public sealed partial class HomeCompanionComputer
    {
        public static string VerifyVisitorCounter()
        {
            if(Application.isPlaying)return "Run this check outside Play mode.";
            var host=new GameObject("Temporary visitor counter check");
            var guest=new GameObject("Temporary visitor");
            try
            {
                var computer=host.AddComponent<HomeCompanionComputer>();
                var visitor=guest.AddComponent<CompanionBedSleep>();
                computer.m_HomeVisitors[0]=visitor;
                if(computer.VisitorCount()!=1||computer.VisitorAt(0)!=visitor)
                    throw new System.Exception("An active visitor was not counted.");
                guest.SetActive(false);
                if(computer.VisitorCount()!=0||computer.VisitorAt(0)!=null)
                    throw new System.Exception("A dismissed visitor still occupies a slot.");
                computer.m_HomeVisitors.Clear();
                return "PASS: active visitor counts once; inactive visitor frees its slot and cannot be selected.";
            }
            finally
            {
                Object.DestroyImmediate(guest);Object.DestroyImmediate(host);
            }
        }
    }
}
#endif
