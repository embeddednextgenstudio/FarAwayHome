using UnityEngine;

namespace FarAwayHome.Gameplay
{
    public sealed partial class CompanionBedSleep
    {
        public BoxCollider AssignedHomeMattress;

        internal void TryVisitCommonRoom(Transform spot)
        {
            if(UsesStaticModel||GetComponent<PoseAwareResident>()||!spot||!m_AtHome||m_MenuOpen||IsInHomeBed||m_ShowerEnd>=0||m_GestureStarted>=0||m_RomanceStarted>=0||m_ImportedRomanceEnds>=0)return;
            if(PlayHomeActivity("Home Standing Pose",spot))m_RoutineEnds=Time.time+UnityEngine.Random.Range(15f,25f);
        }

        internal void SetResidence(BoxCollider interior, Transform wait, Transform sleep, Transform activity)
        {
            bool moved=HomeActivityAnchor!=activity;
            if(HomeInterior!=interior)m_Shower=null;
            HomeInterior=interior;HomeWaitAnchor=wait;HomeSleepAnchor=sleep;HomeActivityAnchor=activity;
            if(moved&&m_HomeActivity&&activity&&m_ShowerEnd<0&&m_RomanceStarted<0&&m_ImportedRomanceEnds<0)
            {
                m_ActivityPosition=activity.position;
                transform.SetPositionAndRotation(activity.position,activity.rotation);
                if(m_Animator&&m_Animator.HasState(0,Animator.StringToHash("Home Standing Pose")))
                    m_Animator.Play("Home Standing Pose",0,0);
            }
        }
    }
}
