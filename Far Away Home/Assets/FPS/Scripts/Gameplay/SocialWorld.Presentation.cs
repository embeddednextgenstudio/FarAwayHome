using System;
using System.Linq;
using UnityEngine;
namespace FarAwayHome.Gameplay.Social
{
    public sealed partial class SocialWorld
    {
        [Serializable] public sealed class ResidentVoice { public string Id; public AudioClip Greeting; }
        public ResidentVoice[] NaturalVoices = Array.Empty<ResidentVoice>();
        string trackedResident;
        float nextAmbientVoice;
        public AudioClip GreetingFor(string id)
        {
            var authored = NaturalVoices?.FirstOrDefault(x => x != null && x.Id == id)?.Greeting;
            return authored ? authored : NpcVoice.Clip("greeting_" + id);
        }
        public static string GreetingText(string id)
        {
            switch(id)
            {
                case "elias": return "My shift ends at nine. I try to keep my promises. If we make plans, I'll be there.";
                case "mateo": return "Good to see you. I'm working on a new engine at the depot. Come by when you've got a minute.";
                case "noah": return "Hey. The garden's doing better than I expected. It's nice having somewhere quiet in this city.";
                case "idris": return "Everything alright? I've been keeping an eye on the station. If somebody needs a hand, let me know.";
                case "theo": return "You look like you could use a break. Drop by the canteen. I'll find us a table.";
                case "gabriel": return "I'm heading out to the lodge later. Clear skies, quiet air. Sometimes that's all you need.";
                case "rafiq": return "Welcome back. There's always something happening at the market. Stay a while. Tell me what you've been up to.";
                case "julian": return "I've been putting a set together at Fathom Records. You should come listen sometime. I could use an honest opinion.";
                case "owen": return "If something breaks, bring it by Kestrel Yard. I've usually got a spare part.";
                case "darius": return "I'm keeping an eye on the tower today. Give me a shout if anybody needs help.";
                default: return "Good to see you.";
            }
        }
        public void OpenDirectory() { var first=Residents.FirstOrDefault(x=>x);if(first)OpenContact(first.ResidentId,false); }
        public void TrackResident(string id)
        {
            if(!People.TryGetValue(id,out var person)||!person)return;
            trackedResident=id;ClosePanel();
            Subtitle("Tracking "+person.DisplayName+" · follow the resident marker. G to talk when nearby.",5);
        }
        void DrawResidentGuidance(float w,float h)
        {
            if(MarsInvasion.HideMarsTravelHud||FieldTerminal.CapturesInput||HomeCompanionComputer.CapturesInput||DialogueCloseUp.IsActive||HomeFoodStation.CapturesInput)return;
            GUI.Box(new Rect(20,140,315,34),"");
            int originalResidents = Residents.Count - grown.Count;
            string added = grown.Count > 0 ? $" · {grown.Count} family" : "";
            GUI.Label(new Rect(29,145,297,27),$"F6 · Neighbors  /  {originalResidents}/10 residents{added}",small);
            if(originalResidents<10)GUI.Label(new Rect(29,178,360,32),SetupWarnings.Count>0?"Some homes could not load · check directory":"Preparing neighborhood residents…",small);
            var nearest=People.Values.Where(x=>x&&x.Available&&(x.transform.position-Player.transform.position).sqrMagnitude<16)
                .OrderBy(x=>(x.transform.position-Player.transform.position).sqrMagnitude).FirstOrDefault();
            if(nearest)
            {
                GUI.Box(new Rect(w*.5f-180,h*.5f+65,360,40),"");
                GUI.Label(new Rect(w*.5f-170,h*.5f+72,340,30),"G · Talk to "+nearest.DisplayName,body);
            }
            if(string.IsNullOrEmpty(trackedResident)||!People.TryGetValue(trackedResident,out var tracked)||!tracked)return;
            float distance=Vector3.Distance(Player.transform.position,tracked.transform.position);
            GUI.Box(new Rect(20,215,360,62),"");
            GUI.Label(new Rect(30,221,340,54),tracked.DisplayName+" · "+distance.ToString("0")+" m\n"+
                (tracked.Resident?tracked.Resident.CurrentActivity:"In the neighborhood"),small);
            var camera=Camera.main;if(!camera)return;
            var screen=camera.WorldToViewportPoint(tracked.transform.position+Vector3.up*2.1f);
            float x=screen.z>0?screen.x*w:(screen.x>.5f?25:w-25);
            float y=screen.z>0?(1-screen.y)*h:h*.5f;
            x=Mathf.Clamp(x,70,w-210);y=Mathf.Clamp(y,90,h-230);
            GUI.Box(new Rect(x-55,y-18,200,38),"");
            GUI.Label(new Rect(x-48,y-13,185,30),"◆ "+tracked.DisplayName+" · "+distance.ToString("0")+" m",small);
        }
        void AmbientGreeting(SocialResidentActor resident)
        {
            if(!Player||Time.time<nextAmbientVoice||(Player.transform.position-resident.transform.position).sqrMagnitude>100)return;
            var clip=GreetingFor(resident.ResidentId);if(!clip)return;
            nextAmbientVoice=Time.time+Mathf.Max(18,clip.length+3);
            resident.Speak(GreetingText(resident.ResidentId),clip);
        }
    }
}
