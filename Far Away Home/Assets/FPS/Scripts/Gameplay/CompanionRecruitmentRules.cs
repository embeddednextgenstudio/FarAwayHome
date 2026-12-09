using System.Collections.Generic;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    // One shared limit for street recruitment and the home/phone designer.
    public static class CompanionRecruitmentRules
    {
        public const int MaximumCompanions = 10;
        public static int ActiveCount
        {
            get
            {
                int count=0;
                foreach(var ally in CompanionBedSleep.ActiveResidents)
                    if(ally && ally.isActiveAndEnabled && !ally.IsSeparated && !MarsInvasion.IsCarrierResident(ally))
                        count++;
                return count;
            }
        }
        public static bool HasCapacity(out string reason)
        {
            bool available=ActiveCount<MaximumCompanions;
            reason=available?"":"Your group is full (10 allies). Dismiss an ally before inviting another.";
            return available;
        }
        public static bool IsEventRole(MeridianRecruitable npc)
        {
            return npc && (npc.GetComponent<BeachConcertActor>() ||
                npc.Role!=MeridianRecruitable.RecruitmentRole.Civilian);
        }
        public static bool CanJoin(MeridianRecruitable npc,bool restoring,out string reason)
        {
            if(!npc){reason="That person is unavailable.";return false;}
            if(IsEventRole(npc))
            {
                var concert=npc.GetComponent<BeachConcertActor>();
                if(npc.Role==MeridianRecruitable.RecruitmentRole.OnDuty)
                {reason="I'm on duty. I can't leave my post to follow you.";return false;}
                reason=(concert&&concert.Singer)||npc.Role==MeridianRecruitable.RecruitmentRole.Performer?
                    "I'm performing here. I can't leave the show to follow you.":
                    "I'm here for the show. I'm staying with my friends.";
                return false;
            }
            if(!HasCapacity(out reason))return false;
            if(restoring)return true; // Previously earned contacts keep their history.
            var world=Social.SocialWorld.Instance;
            if(!world){reason="Let's talk and get to know each other first.";return false;}
            string id=Social.SocialWorld.FemaleId(npc.ResidentId);
            if(world.HasBoundary(id)){reason="I need some space. Please respect my decision.";return false;}
            var relationship=world.Ledger.Relation(id,"player");
            bool establishedContact=PlayerPrefs.GetInt("FarAwayHome.Recruit."+npc.ResidentId,0)==1;
            if(!npc.ManagedByCarrier&&!establishedContact&&(relationship.familiarity<6||!world.Ledger.CanInvite(id,"player",out reason)))
            {reason="I'd like to know you better before joining you. Talk to me first (G).";return false;}
            double now=world.Ledger.State.hours;
            foreach(var plan in world.Ledger.State.plans)
                if(plan.status==Social.PlanStatus.Accepted&&(plan.host==id||plan.guest==id)&&now>=plan.start-.25&&now<plan.end)
                {reason="I've already made plans. Ask me after my meeting.";return false;}
            reason="I'd be happy to join you.";
            return true;
        }
        public static bool CanFollow(CompanionBedSleep ally,out string reason)
        {
            reason="";
            if(ally&&ally.GetComponent<PoseAwareResident>())
            {reason="I'm staying here. This visitor has a fixed pose and no walking rig.";return false;}
            var world=Social.SocialWorld.Instance;
            var identity=ally?ally.GetComponent<Social.SocialIdentity>():null;
            if(!world||!identity)return true;
            if(world.HasBoundary(identity.Id)){reason="I need some space. I'm not following you right now.";return false;}
            double now=world.Ledger.State.hours;
            foreach(var plan in world.Ledger.State.plans)
                if(plan.status==Social.PlanStatus.Accepted&&(plan.host==identity.Id||plan.guest==identity.Id)&&now>=plan.start-.25&&now<plan.end)
                {reason="I'm meeting someone. I'll be available when we're finished.";return false;}
            return true;
        }
    }
}
