using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace FarAwayHome.Gameplay.Social
{
    public sealed partial class SocialWorld
    {
        sealed class HelpTask
        {
            public SocialResidentActor actor;
            public SocialIdentity subject;
            public float accumulated,expires;
        }
        readonly List<HelpTask> residentHelp=new();
        public bool TryHelp(string subjectId)
        {
            if(!People.TryGetValue(subjectId,out var who)||!who||!who.Available||!Player||
                (Player.transform.position-who.transform.position).sqrMagnitude>16)return false;
            BeginHelp(who);return helpSubject==subjectId;
        }
        public bool OfferResidentHelp(string residentId,string subjectId,out string message)
        {
            var actor=Residents.FirstOrDefault(x=>x.ResidentId==residentId);
            if(!actor||!People.TryGetValue(subjectId,out var who)||!who||!who.Available||
                !Ledger.Available(residentId,Ledger.State.hours,Ledger.State.hours+.2)||residentHelp.Any(x=>x.actor==actor))
            {message="Someone is unavailable or already committed.";return false;}
            var relation=Ledger.Relation(subjectId,residentId);
            if(relation.trust<0||Ledger.State.hours<relation.boundaryUntil)
            {message="I do not want your help right now. Please give me space.";return false;}
            residentHelp.Add(new HelpTask{actor=actor,subject=who,expires=Time.time+120});
            message=who.DisplayName+": Yes, I could use some help sorting these supplies.";
            Ledger.Contact(residentId,subjectId,"Can I help with the supplies?",false,true);
            if(Player&&(Player.transform.position-actor.transform.position).sqrMagnitude<144)Subtitle(actor.Profile.Name+": Can I help?\n"+message,6);
            return true;
        }
        bool RouteHelp(SocialResidentActor actor)
        {
            var task=residentHelp.FirstOrDefault(x=>x.actor==actor);
            if(task==null)return false;
            if(!task.subject||!task.subject.Available||Time.time>task.expires){residentHelp.Remove(task);return false;}
            actor.GoTo(task.subject.transform.position+task.subject.transform.right*1.3f,"Helping · "+task.subject.DisplayName);
            if((actor.transform.position-task.subject.transform.position).sqrMagnitude<12)
            {
                task.accumulated+=.5f;
                actor.PauseForConversation(true);
                if(task.accumulated>=8)
                {
                    Ledger.Record(task.subject.Id,actor.ResidentId,SocialAct.Help,actor.Profile.Name+" stayed and helped me sort supplies");
                    Ledger.Record(task.subject.Id,actor.ResidentId,SocialAct.SharedInterest,"we worked on something useful together");
                    Ledger.Contact(task.subject.Id,actor.ResidentId,"Thanks for taking the time to help.",false,true);
                    residentHelp.Remove(task);actor.PauseForConversation(false);Save();
                }
            }
            return true;
        }
    }
}
