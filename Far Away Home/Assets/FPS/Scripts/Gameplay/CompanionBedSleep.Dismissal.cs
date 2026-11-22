using UnityEngine;
namespace FarAwayHome.Gameplay
{
    public sealed partial class CompanionBedSleep
    {
        int DismissCommandIndex=>ActivityCommandCount+(CanSwitchCompanion?1:0);
        public void DismissFromGroup()
        {
            m_MenuOpen=false;
            DialogueCloseUp.End(this);
            if(s_CommandOwner==this)s_CommandOwner=null;
            var next=AlternateCompanion;
            if(next&&next!=this&&next.isActiveAndEnabled)next.SelectForCommands();
            var origin=GetComponent<RecruitedCompanionOrigin>();
            if(origin&&origin.Source){origin.LeaveGroup();return;}
            foreach(var computer in FindObjectsByType<HomeCompanionComputer>(FindObjectsSortMode.None))
                if(computer.DismissVisitor(this))return;
            gameObject.SetActive(false);
        }
    }
}
