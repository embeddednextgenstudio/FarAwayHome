using System;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FarAwayHome.Gameplay.Social
{
    public sealed partial class SocialWorld
    {
        bool panelOpen,phoneCall;
        string selected="elias",selectedWoman,subtitle,notice;
        float subtitleUntil;
        readonly System.Collections.Generic.Dictionary<string, int> checkInCounts = new();
        Vector2 directoryScroll,detailScroll;
        CursorLockMode oldLock;
        bool oldCursor;
        string helpSubject;
        Vector3 helpStart;
        float helpUntil;
        GUIStyle heading,body,button,small;
        public event Action<string,string,string> ConversationRequested;
        void SpeakNearby(SocialIdentity person, string key)
        {
            if (person.Available && (phoneCall || (person.transform.position-Player.transform.position).sqrMagnitude<=25f))
                person.Speak(notice, NpcVoice.Line(key, person.Female), phoneCall);
        }

        public void Subtitle(string line,float seconds=5){subtitle=line;subtitleUntil=Time.unscaledTime+seconds;}
        void TickInterface()
        {
            if(!Player||Player.IsDead||PhotoMode.IsActive||RoseyKissCutscene.IsActive){if(panelOpen)ClosePanel();return;}
            var k=Keyboard.current;
            if(helpSubject!=null)
            {
                var target=PersonTransform(helpSubject);
                if(!target||(Player.transform.position-target.position).sqrMagnitude>20||(Player.transform.position-helpStart).sqrMagnitude>16)
                {helpSubject=null;notice="Help interrupted; no relationship change was awarded.";}
                else if(Time.time>=helpUntil)
                {
                    Ledger.Record(helpSubject,"player",SocialAct.Help,"you stayed and helped me sort the supplies");
                    Ledger.Record(helpSubject,"player",SocialAct.SharedInterest,"we worked on something useful together");
                    Subtitle(NameFor(helpSubject)+": Thanks for staying to help. I appreciate it.",5);
                    helpSubject=null;Save();
                }
            }
            var pad = Gamepad.current;
            if (!MarsInvasion.ShipPhotoAvailable && !panelOpen && pad?.rightStickButton.wasPressedThisFrame == true && !Unity.FPS.Gameplay.PlayerInputHandler.IsWeaponBashChordDown && CanUseNurseryShortcut())
            {
                ToggleNursery();
                return;
            }
            if(k==null)return;
            if(k.f6Key.wasPressedThisFrame&&!FieldTerminal.CapturesInput&&!HomeCompanionComputer.CapturesInput)
            {if(panelOpen)ClosePanel();else if(FamilyUnitInterior.NurseryFor(Player) || NearFamilyHome(Player.transform.position.x > 500f))OpenFamily();else if(People.ContainsKey("elias"))OpenContact("elias",false);else OpenFamily();}
            if(panelOpen&&k.escapeKey.wasPressedThisFrame)ClosePanel();
            if(!panelOpen&&!FieldTerminal.CapturesInput&&!HomeCompanionComputer.CapturesInput&&k.gKey.wasPressedThisFrame)
            {
                var target=People.Values.Where(x=>x&&x.Available&&(x.transform.position-Player.transform.position).sqrMagnitude<16)
                    .OrderBy(x=>(x.transform.position-Player.transform.position).sqrMagnitude).FirstOrDefault();
                if(target)OpenContact(target.Id,false);
            }
        }
        public void OpenContact(string id,bool phone)
        {
            if(!People.ContainsKey(id)||PhotoMode.CapturesInput||DialogueCloseUp.IsActive||HomeCompanionComputer.CapturesInput||FieldTerminal.CapturesInput)return;
            foreach(var resident in Residents)if(resident)resident.PauseForConversation(false);
            if(!panelOpen){oldLock=Cursor.lockState;oldCursor=Cursor.visible;Cursor.lockState=CursorLockMode.None;Cursor.visible=true;}
            panelOpen=true;phoneCall=phone;selected=id;notice="";
            var subject=People[id];if(subject.Resident&&(phone||(subject.transform.position-Player.transform.position).sqrMagnitude<25))subject.Resident.PauseForConversation(true);
            if(!selectedWoman.AnySafe())selectedWoman=People.Values.FirstOrDefault(x=>x&&x.Female&&x.gameObject.activeInHierarchy)?.Id;
        }
        public void ClosePanel()
        {
            if(!panelOpen)return;
            foreach(var resident in Residents)if(resident)resident.PauseForConversation(false);
            panelOpen=false;Cursor.lockState=oldLock;Cursor.visible=oldCursor;
        }
        internal void CancelHelpForTravel()
        {
            if (helpSubject == null) return;
            helpSubject = null;
            notice = "The help activity ended when you travelled.";
        }

        void BeginHelp(SocialIdentity who)
        {
            if(!who.Available||(who.transform.position-Player.transform.position).sqrMagnitude>16)
            {notice="Walk over to them first. Help requires spending time together in person.";return;}
            helpSubject=who.Id;helpStart=Player.transform.position;helpUntil=Time.time+8;
            ClosePanel();Subtitle("Help sort supplies · stay nearby for 8 seconds",8);
        }
        public void ProposeOuting(string resident,string guest,string activity)
        {
            OpenContact(resident,true);
            if(!panelOpen)return;
            proposalResident=resident;proposalGuest=guest;proposalActivity=activity;
            notice=NameFor(resident)+" proposed "+activity+". Confirm below; no commitment has been made yet.";
        }
        string proposalResident,proposalGuest,proposalActivity;
        void EnsureStyles()
        {
            if(body!=null)return;
            body=new GUIStyle(GUI.skin.label){fontSize=22,wordWrap=true};
            small=new GUIStyle(body){fontSize=19};
            heading=new GUIStyle(body){fontSize=32,fontStyle=FontStyle.Bold};
            button=new GUIStyle(GUI.skin.button){fontSize=22,wordWrap=true,alignment=TextAnchor.MiddleLeft,padding=new RectOffset(11,11,5,5)};
        }
        void OnGUI()
        {
            if(!Player||RoseyKissCutscene.IsActive||PhotoMode.IsActive||MarsInvasion.CapturesInput||CarrierSuiteShower.CapturesInput)return;
            EnsureStyles();var matrix=GUI.matrix;
            if (!panelOpen && subtitle != null && Time.unscaledTime < subtitleUntil && !FieldTerminal.CapturesInput &&
                !CompanionDialogue.Current && !MarsInvasion.HasStoryCaption && !PoliceOfficerVoice.HasCaption && !RoseyGameplayVoice.HasCaption)
                ReadableGameText.DrawSubtitle(subtitle, bottom: .83f);
            float scale=panelOpen ? Mathf.Min((Screen.width-24f)/1000f,(Screen.height-24f)/700f,1.65f) : Mathf.Clamp(Screen.height/900f,.7f,2f);GUI.matrix=Matrix4x4.Scale(Vector3.one*scale);
            float w=Screen.width/scale,h=Screen.height/scale;
            if(!panelOpen)
            {
                if(helpSubject!=null)GUI.Box(new Rect(w*.25f,h-210,w*.5f,36),"Helping · "+Mathf.Max(0,Mathf.CeilToInt(helpUntil-Time.time))+" seconds remaining");
                DrawResidentGuidance(w,h);
                if (Gamepad.current != null && !MarsInvasion.ShipPhotoAvailable && CanUseNurseryShortcut())
                    GUI.Box(new Rect((w - 320f) * .5f, h - 235f, 320f, 34f),
                        FamilyUnitInterior.NurseryFor(Player) ? "Press RS · Return home" : "Press RS · Visit nursery");
                GUI.matrix=matrix;return;
            }
            GUI.depth=-300;
            float left=(w-1000)*.5f,top=(h-700)*.5f;
            var background=GUI.color;GUI.color=new Color(.09f,.14f,.19f,.98f);GUI.DrawTexture(new Rect(left,top,1000,700),Texture2D.whiteTexture);GUI.color=background;
            GUI.Label(new Rect(left+22,top+17,810,40),"MERIDIAN NEIGHBORS  ·  "+((float)(Ledger.State.hours%24)).ToString("00.0"),heading);
            if(GUI.Button(new Rect(left+875,top+15,100,40),"Close",button))ClosePanel();
            directoryScroll=GUI.BeginScrollView(new Rect(left+20,top+70,245,592),directoryScroll,new Rect(0,0,220,Residents.Count*48+285));
            float y=0;
            foreach(var resident in Residents)
            {
                if(GUI.Button(new Rect(0,y,218,43),resident.Profile.Name,button))OpenContact(resident.ResidentId,false);y+=48;
            }
            if(GUI.Button(new Rect(0,y+10,218,48),"Calls & encounters",button)){selected="journal";detailScroll=Vector2.zero;}
            if(GUI.Button(new Rect(0,y+68,218,48),"Allies & neighbors",button)){selected="neighbors";detailScroll=Vector2.zero;}
            if(GUI.Button(new Rect(0,y+126,218,48),"Family",button)){selected="family";detailScroll=Vector2.zero;}
            GUI.EndScrollView();
            GUILayout.BeginArea(new Rect(left+290,top+75,680,590));detailScroll=GUILayout.BeginScrollView(detailScroll);
            if(SaveReadOnly)GUILayout.Label("The existing social save is protected because it could not be read. This session's social changes will not overwrite it.",body);
            if (selected == "family") DrawFamily();
            else if(selected=="journal")
            {
                GUILayout.Label("Recent neighborhood life",heading);
                foreach(var entry in Ledger.State.contacts.AsEnumerable().Reverse().Take(30))
                    GUILayout.Label((entry.phone?"PHONE  ":"STREET  ")+NameFor(entry.caller)+" → "+NameFor(entry.recipient)+"\n"+entry.line,body);
            }
            else if(selected=="neighbors")
            {
                GUILayout.Label("Allies & neighbors",heading);
                foreach(var who in People.Values.Where(x=>x&&x.Female).OrderBy(x=>x.DisplayName))
                    if(GUILayout.Button(who.DisplayName+(who.Available?"":" · occupied"),button))OpenContact(who.Id,true);
            }
            else if(People.TryGetValue(selected,out var person)&&person)
            {
                var profile=SocialResidents.Find(selected);
                GUILayout.Label(person.DisplayName+(phoneCall?" · phone":""),heading);
                if (!phoneCall && GUILayout.Button("Give food from backpack", button)) GiftFood(person);
                if(GUILayout.Button("Find "+person.DisplayName+" · track in world",button))TrackResident(person.Id);
                var groupOrigin=person.GetComponent<RecruitedCompanionOrigin>();
                if(groupOrigin&&GUILayout.Button("Part ways · return to your own routine",button))
                {groupOrigin.LeaveGroup();notice="They returned to civilian life. Your shared history is preserved.";ClosePanel();}
                if(profile!=null)
                {
                    GUILayout.Label(profile.Personality+"\nGoal: "+profile.Goal+"\nHome: "+profile.Home+" · "+profile.Building+"\nShift: "+profile.ShiftStart.ToString("00")+"–"+profile.ShiftEnd.ToString("00")+" · "+person.Resident.CurrentActivity,body);
                    if(GUILayout.Button("Call "+profile.Name,button))
                    {phoneCall=true;person.Resident.SetCalling(7);notice="Connected. Choose something to say below.";}
                }
                var relation=Ledger.Relation(person.Id,"player");
                GUILayout.Label("Familiarity "+relation.familiarity.ToString("0")+"    Trust "+relation.trust.ToString("0")+"    Attraction "+relation.attraction.ToString("0"),small);
                GUILayout.Label("Last impression: "+relation.lastReason,body);
                if(GUILayout.Button("How are things going?",button))
                {
                    if(!person.Available)
                    {
                        notice="I am occupied right now. I will talk when I am free.";
                        if (phoneCall || (person.transform.position-Player.transform.position).sqrMagnitude<=25f)
                            person.Speak(notice, NpcVoice.Line("busy", person.Female), phoneCall);
                    }
                    else if(!phoneCall&&(person.transform.position-Player.transform.position).sqrMagnitude>25)notice="Visit their home or call them first.";
                    else
                    {
                        Ledger.Record(person.Id,"player",SocialAct.Conversation,"you took time to ask how I was doing");
                        AudioClip clip;
                        if (relation.trust < 0)
                        {
                            notice="I am still upset about what happened.";
                            clip=NpcVoice.Line("upset", person.Female);
                        }
                        else
                        {
                            checkInCounts.TryGetValue(person.Id, out int visits);
                            checkInCounts[person.Id] = visits + 1;
                            clip = profile != null && visits == 0 ? GreetingFor(selected) : null;
                            if (clip) notice = GreetingText(selected);
                            else
                            {
                                var line = NpcVoice.CheckIn(Animator.StringToHash(person.Id) + visits);
                                notice = line.Text;
                                clip = line.Record(person.Female);
                            }
                        }
                        person.Speak(notice, clip, phoneCall);
                        ConversationRequested?.Invoke(person.Id,"player","How are things going?");Save();
                    }
                }
                if(GUILayout.Button("Help sort supplies together · 8 seconds",button))BeginHelp(person);
                if(GUILayout.Button("Would you like to meet at the café?",button)){TryOuting("player",person.Id,"cafe",out notice);Save();}
                if(GUILayout.Button("I am sorry about what happened.",button))
                {Ledger.Record(person.Id,"player",SocialAct.Apology,"you apologized; rebuilding trust still takes time");notice="Thank you for saying that. What happens next matters too.";SpeakNearby(person, "apology");Save();}
                if(GUILayout.Button("I understand. I will give you space.",button))
                {Ledger.Record(person.Id,"player",SocialAct.RespectBoundary,"you respected my request for space");notice="Thank you for understanding.";SpeakNearby(person, "boundary");Save();}
                if(GUILayout.Button("[Insult] You are wasting my time.",button))
                {Ledger.Record(person.Id,"player",SocialAct.Insult,"you said I was wasting your time");notice="That was unkind. I do not want to make plans right now.";SpeakNearby(person, "insult");Save();}
                if(person.Female)
                {
                    GUILayout.Space(12);GUILayout.Label("Her independent opinion",heading);
                    GUILayout.Label("Right now: "+Ledger.Preference(person.Id,"player","elias")+". This is an invitation preference, not a commitment to romance.",body);
                    GUILayout.Label("About Elias: "+Ledger.Relation(person.Id,"elias").lastReason,body);
                }
                else if(profile!=null)
                {
                    var women=People.Values.Where(x=>x&&x.Female&&x.Available).OrderBy(x=>x.DisplayName).ToArray();
                    if(women.Length>0)
                    {
                        int index=Math.Max(0,Array.FindIndex(women,x=>x.Id==selectedWoman));
                        if(GUILayout.Button("Shared contact: "+women[index].DisplayName+"  ·  next",button))
                        {index=(index+1)%women.Length;selectedWoman=women[index].Id;}
                        selectedWoman=women[index].Id;
                        GUILayout.Label("We make our own plans; "+women[index].DisplayName+" can accept or decline either of us.",body);
                        if(GUILayout.Button("Suggest a friendly café outing to "+women[index].DisplayName,button))
                        {TryOuting(profile.Id,selectedWoman,"cafe",out notice);Ledger.Contact(profile.Id,selectedWoman,notice,true,notice.StartsWith("Yes"),"cafe");person.Resident.SetCalling(6);Save();}
                        if(GUILayout.Button("Ask whether "+profile.Name+" can help "+women[index].DisplayName,button))
                            OfferResidentHelp(profile.Id,selectedWoman,out notice);
                    }
                }
            }
            if(proposalResident!=null)
            {
                if(GUILayout.Button("Confirm proposed outing",button))
                {ConfirmProposedOuting(proposalResident,proposalGuest,proposalActivity,out notice);proposalResident=null;}
                if(GUILayout.Button("Decline proposed outing",button)){notice="No commitment was made.";proposalResident=null;}
            }
            if(!string.IsNullOrEmpty(notice))GUILayout.Label(notice,body);
            GUILayout.Space(16);GUILayout.Label("Agreed plans",heading);
            foreach(var plan in Ledger.State.plans.Where(x=>x.status==PlanStatus.Accepted).Take(8))
                GUILayout.Label(NameFor(plan.host)+" & "+NameFor(plan.guest)+" · "+plan.activity+" · "+(plan.start%24).ToString("00.0")+"\nAttendance is checked in the world.",body);
            GUILayout.EndScrollView();GUILayout.EndArea();GUI.matrix=matrix;
        }
    }
    static class SocialString { internal static bool AnySafe(this string text)=>!string.IsNullOrEmpty(text); }
}
