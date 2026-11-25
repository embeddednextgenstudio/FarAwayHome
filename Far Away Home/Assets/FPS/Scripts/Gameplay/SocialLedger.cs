using System;
using System.Collections.Generic;
using System.Linq;

namespace FarAwayHome.Gameplay.Social
{
    public enum SocialAct { Conversation, TimeTogether, Help, SharedInterest, KeptPromise, BrokenPromise, Apology, RespectBoundary, Insult, Pressure, Aggression }
    public enum PlanStatus { Accepted, Completed, Missed, Cancelled }
    [Serializable] public sealed class SocialMemory
    {
        public string id, subject, actor, detail;
        public SocialAct act;
        public double hour;
    }
    [Serializable] public sealed class SocialRelation
    {
        public string subject, actor;
        public float familiarity, trust, attraction;
        public double lastContact, boundaryUntil, lastInvite = -1000;
        public string lastReason = "We have not spent much time together yet.", lastHarm;
        public List<SocialMemory> history = new List<SocialMemory>();
    }
    [Serializable] public sealed class SocialPlan
    {
        public string id, host, guest, activity, venue;
        public double start, end;
        public bool hostArrived, guestArrived;
        public PlanStatus status;
    }
    [Serializable] public sealed class SocialContact
    {
        public string caller, recipient, line, activity;
        public double hour;
        public bool accepted, phone;
    }
    [Serializable] public sealed class SocialWallet
    {
        public string person;
        public int credits;
    }
    [Serializable] public sealed class SocialContract
    {
        public string id, person, job;
        public double start, finish;
        public bool workReached, completed, failed;
    }
    [Serializable] public sealed class SocialState
    {
        public int version = 1;
        public bool starterBabyPending;
        public double hours = 10;
        public List<SocialRelation> relationships = new List<SocialRelation>();
        public List<SocialPlan> plans = new List<SocialPlan>();
        public List<SocialContact> contacts = new List<SocialContact>();
        public List<SocialWallet> wallets = new List<SocialWallet>();
        public List<SocialContract> contracts = new List<SocialContract>();
        public List<FamilyChild> children = new List<FamilyChild>();
        public List<ResidentMeal> meals = new List<ResidentMeal>();
    }
    public sealed class SocialJob
    {
        public string Id, Name, Eligibility, Completion;
        public double Duration;
        public int Payout;
    }
    public sealed class ResidentProfile
    {
        public string Id, Name, Building, Home, Personality, Goal, Job, Activity;
        public double ShiftStart, ShiftEnd;
        public ResidentProfile(string id, string name, string building, string home, string personality, string goal, string job, string activity, double start, double end)
        { Id=id;Name=name;Building=building;Home=home;Personality=personality;Goal=goal;Job=job;Activity=activity;ShiftStart=start;ShiftEnd=end; }
    }
    public static class SocialResidents
    {
        public static readonly ResidentProfile[] All = {
            new ResidentProfile("elias","Elias Ward","Tern Hotel","Garage-side apartment","Patient and dependable; extra shifts sometimes disrupt his plans.","Save for his own taxi.","taxi","cafe",13,21),
            new ResidentProfile("mateo","Mateo Cruz","Ashline Depot","Workshop bungalow","Charming and competitive; takes racing losses personally.","Build a race-worthy rover.","repair","race",12,17),
            new ResidentProfile("noah","Noah Bennett","Porous Gardens","Garden cottage","Thoughtful and reserved; helps neighbors but avoids hard conversations.","Keep the neighborhood supplied with fresh food.","supply","garden",8,13),
            new ResidentProfile("idris","Idris Cole","Gannet Station","Station-side flat","Protective and direct; sometimes offers advice before it is wanted.","Make the streets safer without intimidating residents.","police","walk",7,15),
            new ResidentProfile("theo","Theo Park","Lumen Canteen","Café studio","Sociable and witty; overcommits to keep everyone happy.","Open a late-night café.","catering","cafe",7,14),
            new ResidentProfile("gabriel","Gabriel Shaw","Vesper Lodge","Outskirts cabin","Quiet and practical; enjoys company and also needs time alone.","Restore an abandoned recovery vehicle.","recovery","walk",9,16),
            new ResidentProfile("rafiq","Rafiq Haddad","Salt Market","Market townhouse","Generous and ambitious; learning to listen before solving problems.","Build a reliable neighborhood delivery network.","market","market",9,17),
            new ResidentProfile("julian","Julian Mercer","Fathom Records","Rehearsal loft","Playful and expressive; memorable plans, imperfect punctuality.","Stage a concert of his own.","performance","music",14,19),
            new ResidentProfile("owen","Owen Pike","Kestrel Yard","Salvage house","Blunt and loyal; practical help comes easier than apologies.","Repair discarded machinery for people who need it.","salvage","workshop",8,16),
            new ResidentProfile("darius","Darius Vale","Iris Tower","Main-road apartment","Disciplined and guarded; keeps his word and opens up slowly.","Build a security service people can trust.","security","walk",6,14)
        };
        public static ResidentProfile Find(string id) => All.FirstOrDefault(x=>x.Id==id);
        public static SocialJob Job(string id)
        {
            if(FindByJob(id)==null)return null;
            return new SocialJob { Id=id,Name=id+" shift",Eligibility="Available resident or player with no overlapping commitment",Completion="Reach the work location and finish the committed shift; full activity missions are a later milestone",Duration=.5,Payout=id=="security"||id=="police"?45:30 };
        }
        static ResidentProfile FindByJob(string id)=>All.FirstOrDefault(x=>x.Job==id);
    }

    // Authoritative simulation shared by local dialogue, NPC decisions and the Convai adapter.
    // No service, transcript or model response can set scores or issue an arbitrary payout.
    public sealed partial class SocialLedger
    {
        public SocialState State { get; private set; }
        public SocialLedger(SocialState state=null)
        {
            State=state??new SocialState();
            if(State.version!=1)throw new InvalidOperationException("Unsupported social-save version; existing data must be preserved.");
            State.relationships??=new List<SocialRelation>();State.plans??=new List<SocialPlan>();
            State.children ??= new List<FamilyChild>();
            State.meals ??= new List<ResidentMeal>();
            State.contacts??=new List<SocialContact>();State.wallets??=new List<SocialWallet>();State.contracts??=new List<SocialContract>();
        }
        public static int StableHash(string text)
        { unchecked { uint h=2166136261;foreach(char c in text??""){h^=c;h*=16777619;}return (int)(h&0x7fffffff); } }
        public SocialRelation Relation(string subject,string actor)
        {
            if(string.IsNullOrWhiteSpace(subject)||string.IsNullOrWhiteSpace(actor)||subject==actor)throw new ArgumentException("Two distinct identities are required.");
            var r=State.relationships.FirstOrDefault(x=>x.subject==subject&&x.actor==actor);
            if(r==null){r=new SocialRelation { subject=subject,actor=actor,attraction=FamilyBlocksRomance(subject,actor) ? 0 : StableHash(subject+"|"+actor)%5 };State.relationships.Add(r);}
            r.history??=new List<SocialMemory>();return r;
        }
        public bool Record(string subject,string actor,SocialAct act,string detail,string eventId=null)
        {
            var r=Relation(subject,actor);eventId??=Guid.NewGuid().ToString("N");
            if(r.history.Any(m=>m.id==eventId))return false;
            bool positive=act!=SocialAct.Insult&&act!=SocialAct.Pressure&&act!=SocialAct.Aggression&&act!=SocialAct.BrokenPromise;
            // Repeated menu clicks are not a substitute for a history of good treatment.
            if(positive&&r.history.Count(m=>m.act==act&&State.hours-m.hour<24)>=3)return false;
            float f=0,t=0,a=0;
            switch(act)
            {
                case SocialAct.Conversation:f=3;t=2;break;
                case SocialAct.TimeTogether:f=7;t=5;a=4;break;
                case SocialAct.Help:f=4;t=9;a=3;break;
                case SocialAct.SharedInterest:f=4;t=4;a=6;break;
                case SocialAct.KeptPromise:f=4;t=12;a=5;break;
                case SocialAct.BrokenPromise:t=-16;a=-6;break;
                case SocialAct.Apology:t=r.trust<0?4:1;break;
                case SocialAct.RespectBoundary:t=5;break;
                case SocialAct.Insult:t=-20;a=-12;break;
                case SocialAct.Pressure:t=-25;a=-15;r.boundaryUntil=Math.Max(r.boundaryUntil,State.hours+4);break;
                case SocialAct.Aggression:t=-55;a=-30;r.boundaryUntil=Math.Max(r.boundaryUntil,State.hours+48);break;
            }
            // Preferences belong to the observer, with the same rule for every actor.
            int preference=StableHash(subject)%3;
            if(act==SocialAct.KeptPromise&&preference==0)t*=1.2f;
            if(act==SocialAct.Help&&preference==1)t*=1.2f;
            if(act==SocialAct.SharedInterest&&preference==2)a*=1.2f;
            r.familiarity=Clamp(r.familiarity+f,0,100);r.trust=Clamp(r.trust+t,-100,100);r.attraction=FamilyBlocksRomance(subject,actor) ? 0 : Clamp(r.attraction+a,0,100);
            r.lastContact=State.hours;
            if(!positive)r.lastHarm=detail;
            r.lastReason=r.trust<8&&!string.IsNullOrEmpty(r.lastHarm)?r.lastHarm:detail;
            r.history.Add(new SocialMemory { id=eventId,subject=subject,actor=actor,act=act,detail=detail,hour=State.hours });
            while(r.history.Count>24)r.history.RemoveAt(0);
            return true;
        }
        static float Clamp(float v,float a,float b)=>Math.Max(a,Math.Min(b,v));
        public bool CanInvite(string subject,string actor,out string reason,bool romance=false)
        {
            if (romance && FamilyBlocksRomance(subject, actor)) { reason = "Our relationship is family or friendship."; return false; }
            var r=Relation(subject,actor);
            if(State.hours<r.boundaryUntil){reason="I need some space. "+r.lastReason;return false;}
            if(r.trust<8||r.familiarity<3){reason=r.trust<0?"I am declining because "+r.lastReason:"Let us get to know each other first.";return false;}
            if(romance&&(r.trust<25||r.familiarity<20||r.attraction<30)){reason="I would rather keep this friendly.";return false;}
            reason=romance?"I would like that.":"Yes, let us spend some time together.";return true;
        }
        public string Preference(string subject,string first,string second)
        {
            bool a=CanInvite(subject,first,out _),b=CanInvite(subject,second,out _);
            if(!a&&!b)return "neither";
            if(!a)return second;if(!b)return first;
            var x=Relation(subject,first);var y=Relation(subject,second);
            float one=x.trust*.65f+x.familiarity*.2f+x.attraction*.15f;
            float two=y.trust*.65f+y.familiarity*.2f+y.attraction*.15f;
            return Math.Abs(one-two)<3?"friends with both":one>two?first:second;
        }
        public bool Available(string person,double start,double end)
        {
            if(end<=start)return false;
            return !State.plans.Any(x=>x.status==PlanStatus.Accepted&&(x.host==person||x.guest==person)&&start<x.end&&end>x.start)
                &&!State.contracts.Any(x=>x.person==person&&!x.completed&&!x.failed&&start<x.finish&&end>x.start);
        }
        public bool TryPlan(string host,string guest,string activity,string venue,double start,double duration,out SocialPlan plan,out string reason)
        {
            plan=null;
            if(host==guest||duration<=0||duration>2||start<State.hours-.01||start>State.hours+24||string.IsNullOrWhiteSpace(venue))
            {reason="That plan is not valid.";return false;}
            var relation=Relation(guest,host);
            if(!CanInvite(guest,host,out reason))
            {
                if(State.hours-relation.lastInvite<.2)
                    Record(guest,host,SocialAct.Pressure,"you kept pushing after I declined");
                relation.lastInvite=State.hours;return false;
            }
            relation.lastInvite=State.hours;
            if(!Available(host,start,start+duration)||!Available(guest,start,start+duration)){reason="Someone already has a commitment then.";return false;}
            plan=new SocialPlan { id=Guid.NewGuid().ToString("N"),host=host,guest=guest,activity=activity,venue=venue,start=start,end=start+duration,status=PlanStatus.Accepted };
            State.plans.Add(plan);while(State.plans.Count>100){var old=State.plans.FindIndex(x=>x.status!=PlanStatus.Accepted);if(old<0)break;State.plans.RemoveAt(old);}
            reason="Plan confirmed. We will remember whether everyone shows up.";return true;
        }
        public void Contact(string caller,string recipient,string line,bool phone,bool accepted,string activity="")
        {
            State.contacts.Add(new SocialContact{caller=caller,recipient=recipient,line=line,phone=phone,accepted=accepted,hour=State.hours,activity=activity});
            while(State.contacts.Count>120)State.contacts.RemoveAt(0);
        }
        public void ResolvePlans()
        {
            foreach(var p in State.plans.Where(x=>x.status==PlanStatus.Accepted&&x.end<=State.hours))
            {
                bool met=p.hostArrived&&p.guestArrived;
                p.status=met?PlanStatus.Completed:PlanStatus.Missed;
                if(met)
                {
                    Record(p.guest,p.host,SocialAct.TimeTogether,"we spent time together at "+p.venue,p.id+"time");
                    Record(p.guest,p.host,SocialAct.KeptPromise,"you arrived for our "+p.activity+" plan",p.id+"kept");
                    Record(p.host,p.guest,SocialAct.TimeTogether,"we spent time together at "+p.venue,p.id+"reverse");
                }
                else if(p.guestArrived&&!p.hostArrived)Record(p.guest,p.host,SocialAct.BrokenPromise,"you did not come to our agreed meeting",p.id+"missed");
                else if(p.hostArrived&&!p.guestArrived)Record(p.host,p.guest,SocialAct.BrokenPromise,"you did not come to our agreed meeting",p.id+"missed");
            }
        }
        public bool TryJob(string person,string id,out SocialContract contract)
        {
            contract=null;var job=SocialResidents.Job(id);
            if(job==null||person!="player"&&SocialResidents.Find(person)==null||!Available(person,State.hours,State.hours+job.Duration))return false;
            contract=new SocialContract { id=Guid.NewGuid().ToString("N"),person=person,job=id,start=State.hours,finish=State.hours+job.Duration };
            State.contracts.Add(contract);
            while(State.contracts.Count>160)
            {int old=State.contracts.FindIndex(x=>x.completed||x.failed);if(old<0)break;State.contracts.RemoveAt(old);}
            return true;
        }
        public bool FinishJob(string contractId)
        {
            var c=State.contracts.FirstOrDefault(x=>x.id==contractId);
            if(c==null||c.completed||c.failed||!c.workReached||State.hours<c.finish)return false;
            var job=SocialResidents.Job(c.job);if(job==null)return false;
            var wallet=State.wallets.FirstOrDefault(x=>x.person==c.person);
            if(wallet==null){wallet=new SocialWallet{person=c.person};State.wallets.Add(wallet);}
            c.completed=true;wallet.credits+=job.Payout;return true;
        }
        public string Context(string person)
        {
            var profile=SocialResidents.Find(person);
            string text=profile==null?person:profile.Name+". "+profile.Personality+" Goal: "+profile.Goal;
            var plan=State.plans.FirstOrDefault(x=>x.status==PlanStatus.Accepted&&(x.host==person||x.guest==person));
            if(plan!=null)text+=" Current plan: "+plan.activity+" at "+plan.venue+" at colony hour "+plan.start.ToString("0.00")+".";
            foreach(var r in State.relationships.Where(x=>x.actor==person).Take(4))text+=" "+r.subject+": "+r.lastReason+"; trust "+r.trust.ToString("0")+".";
            return text;
        }
    }
}
