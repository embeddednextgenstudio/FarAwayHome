using System.Linq;
using UnityEngine;
using UnityEngine.AI;

namespace FarAwayHome.Gameplay.Social
{
    public sealed partial class SocialWorld
    {
        void TickSchedules()
        {
            double now=Ledger.State.hours,hour=now%24;
            foreach(var resident in Residents)
            {
                if(!resident)continue;
                var profile=resident.Profile;
                if(!resident.ForceHome&&RouteHelp(resident))continue;
                var plan=Ledger.State.plans.FirstOrDefault(x=>x.status==PlanStatus.Accepted&&(x.host==profile.Id||x.guest==profile.Id)&&now>=x.start-.25&&now<x.end);
                if(!resident.ForceHome&&plan!=null&&Venues.TryGetValue(plan.venue,out var meeting)&&meeting)
                    resident.GoTo(meeting.position+(plan.host==profile.Id?Vector3.left:Vector3.right)*.8f,"Meeting · "+plan.activity);
                else if (TryResidentMeal(resident, hour)) { }
                else if(resident.ForceHome||hour<6||hour>=22)
                    resident.GoTo(resident.Home.position,"At home");
                else if(hour>=profile.ShiftStart&&hour<profile.ShiftEnd)
                {
                    resident.GoTo(resident.Work.position,"Working · "+profile.Job);
                    if(Ledger.Child(profile.Id)==null&&!Ledger.State.contracts.Any(x=>x.person==profile.Id&&(int)(x.start/24)==(int)(now/24)))Ledger.TryJob(profile.Id,profile.Job,out _);
                }
                else if(hour>=17&&hour<21)resident.GoTo(Venues.TryGetValue(profile.Activity,out var shared)&&shared?shared.position:resident.Leisure.position,"Free time · "+profile.Activity);
                else
                {
                    int slot=(int)(now*2)+SocialLedger.StableHash(profile.Id)%3;
                    Transform place=slot%3==0?resident.Home:
                        Venues.TryGetValue(slot%2==0?"cafe":"market",out var publicSpace)&&publicSpace?publicSpace:resident.Leisure;
                    resident.GoTo(place.position,place==resident.Home?"At home":"Neighborhood walk · "+(slot%2==0?"café":"market"));
                }
                var contract=Ledger.State.contracts.FirstOrDefault(x=>x.person==profile.Id&&!x.completed&&!x.failed);
                if(contract!=null)
                {
                    if((resident.transform.position-resident.Work.position).sqrMagnitude<5)contract.workReached=true;
                    if(now>=contract.finish&&!Ledger.FinishJob(contract.id)&&now>contract.finish+2)contract.failed=true;
                }
            }
            foreach(var plan in Ledger.State.plans.Where(x=>x.status==PlanStatus.Accepted&&now>=x.start&&now<x.end))
            {
                if(!Venues.TryGetValue(plan.venue,out var venue)||!venue)continue;
                var host=PersonTransform(plan.host);var guest=PersonTransform(plan.guest);
                if(host&&(host.position-venue.position).sqrMagnitude<16)plan.hostArrived=true;
                if(guest&&(guest.position-venue.position).sqrMagnitude<16)plan.guestArrived=true;
                foreach(string id in new[]{plan.host,plan.guest})
                {
                    if(id=="player"||!People.TryGetValue(id,out var who)||!who||who.Resident)continue;
                    if(!who.Available)continue;
                    var visitor=who.GetComponent<SocialActivityGuest>();if(!visitor)visitor=who.gameObject.AddComponent<SocialActivityGuest>();
                    visitor.Meet(this,plan.id,venue.position+Vector3.right*1.2f);
                }
                if(plan.hostArrived&&plan.guestArrived)
                {
                    foreach(string id in new[]{plan.host,plan.guest})
                        if(People.TryGetValue(id,out var who)&&who&&who.Resident)who.Resident.PauseForConversation(true);
                }
            }
            Ledger.ResolvePlans();
            foreach(var visitor in FindObjectsByType<SocialActivityGuest>())visitor.CheckEnd();
        }
        void TickSocial()
        {
            if(Time.timeScale<=0||PhotoMode.IsActive)return;
            foreach(var male in Residents)
            {
                if(!male||!male.gameObject.activeInHierarchy)continue;
                var self=male.GetComponent<SocialIdentity>();if(!self.Available)continue;
                var nearby=People.Values.Where(x=>x&&x.Id!=self.Id&&x.Available&&(x.transform.position-male.transform.position).sqrMagnitude<49)
                    .OrderBy(x=>(x.transform.position-male.transform.position).sqrMagnitude).FirstOrDefault();
                if(nearby!=null&&CanContact(self.Id,nearby.Id,.25))
                {
                    bool mayInvite=CanContact(self.Id,nearby.Id,1);
                    Ledger.Record(nearby.Id,self.Id,SocialAct.Conversation,"we stopped to talk near "+male.Profile.Building);
                    Ledger.Record(self.Id,nearby.Id,SocialAct.Conversation,"we talked about life in the colony");
                    if(Ledger.Relation(nearby.Id,self.Id).familiarity>=6)
                        Ledger.Record(nearby.Id,self.Id,SocialAct.SharedInterest,"we found a shared interest in "+male.Profile.Activity);
                    string line="Good to see you. How has your day been?";
                    Ledger.Contact(self.Id,nearby.Id,line,false,true);
                    if(Player&&(Player.transform.position-male.transform.position).sqrMagnitude<144)
                    {
                        if(GreetingFor(male.ResidentId))AmbientGreeting(male);
                        else Subtitle(male.Profile.Name+": "+line+"\n"+nearby.DisplayName+": Busy, but I can stop for a moment.",6);
                    }
                    if(nearby.Female&&Ledger.CanInvite(nearby.Id,self.Id,out _)&&mayInvite)
                        TryOuting(self.Id,nearby.Id,male.Profile.Activity,out _);
                    break; // One audible scene exchange at a time.
                }
                var known=People.Values.Where(x=>x&&x.Id!=self.Id&&x.Available&&Ledger.State.relationships.Any(rel=>rel.subject==x.Id&&rel.actor==self.Id&&rel.familiarity>=3))
                    .OrderBy(x=>SocialLedger.StableHash(x.Id+((int)Ledger.State.hours).ToString())).FirstOrDefault();
                if(known!=null&&CanContact(self.Id,known.Id,2))
                {
                    CallBetween(self.Id,known.Id,male.Profile.Activity,out _);
                    break;
                }
            }
            TickFemaleCalls();
        }
        bool CanContact(string a,string b,double interval)=>!Ledger.State.contacts.Any(x=>x.caller==a&&x.recipient==b&&Ledger.State.hours-x.hour<interval);
        public bool TryOuting(string host,string guest,string activity,out string response)
        {
            if(!Venues.TryGetValue(activity,out var venue)||!venue){response="That location is unavailable.";return false;}
            foreach(string id in new[]{host,guest})
                if(id!="player"&&(!People.TryGetValue(id,out var who)||!who||!who.Available))
                {response="I am busy right now. Please ask me later.";return false;}
            foreach(string id in new[]{host,guest}) if(People.TryGetValue(id,out var visitor)&&visitor&&visitor.GetComponent<PoseAwareResident>()) {response="I am staying here. You are welcome to visit me.";return false;}
            double start=Ledger.State.hours+.15;
            foreach(string id in new[]{host,guest})
            {
                var profile=SocialResidents.Find(id);if(profile==null)continue;
                double h=start%24;
                if(h>=profile.ShiftStart&&h<profile.ShiftEnd)start+=profile.ShiftEnd-h+.15;
            }
            bool accepted=Ledger.TryPlan(host,guest,activity,activity,start,1.5,out _,out response);
            if(accepted){response="Yes. Meet me at "+activity+" after my commitments. See the neighborhood journal for the time.";Save();}
            return accepted;
        }
        // External dialogue can propose this action, but only the UI confirms a player commitment.
        public bool ConfirmProposedOuting(string residentId,string guestId,string activity,out string message)
        {
            if(SocialResidents.Find(residentId)==null||guestId!="player"&&!People.ContainsKey(guestId))
            {message="Unknown participant.";return false;}
            return guestId=="player"?TryOuting("player",residentId,activity,out message):TryOuting(residentId,guestId,activity,out message);
        }
    }
}
