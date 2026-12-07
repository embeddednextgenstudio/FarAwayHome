using UnityEngine;
namespace FarAwayHome.Gameplay
{
    public sealed partial class CompanionBedSleep
    {
        int DismissCommandIndex=>ActivityCommandCount+(CanSwitchCompanion?1:0);
        string DismissAllyLabel => MarsInvasion.CanKeepMaximeAboard(this) ? "Stay aboard · off duty" : "Dismiss ally · free active slot";
        public void DismissFromGroup()
        {
            m_MenuOpen=false;
            DialogueCloseUp.End(this);
            if(s_CommandOwner==this)s_CommandOwner=null;
            var next=AlternateCompanion;
            if(next&&next!=this&&next.isActiveAndEnabled)next.SelectForCommands();
            if (MarsInvasion.TryKeepMaximeAboard(this)) return;
            var origin=GetComponent<RecruitedCompanionOrigin>();
            if(origin&&origin.Source){origin.LeaveGroup();return;}
            foreach(var computer in FindObjectsByType<HomeCompanionComputer>(FindObjectsSortMode.None))
                if(computer.DismissVisitor(this))return;
            gameObject.SetActive(false);
        }
    }
}
