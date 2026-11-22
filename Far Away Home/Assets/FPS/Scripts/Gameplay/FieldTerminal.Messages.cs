using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

namespace FarAwayHome.Gameplay
{
    public sealed partial class FieldTerminal
    {
        const string MessageSaveKey="FarAwayHome.Messenger.v1";
        [Serializable] public sealed class PhoneMessage
        {
            public string text,photo,destination;public bool outgoing;public int emoji=-1,playerReaction=-1,allyReaction=-1;
            public bool invitation,handled;public long timestamp;
        }
        [Serializable] public sealed class PhoneThread {public string key,name;public List<PhoneMessage> messages=new();}
        [Serializable] sealed class PhoneArchive {public int version=1;public List<PhoneThread> threads=new();}
        PhoneArchive messages;
        PhoneThread openThread;
        CompanionBedSleep chatAlly;
        Vector2 chatScroll;
        Vector2 contactScroll;
        bool typingMessage;
        Camera portraitCamera;
        RenderTexture portraitTarget;
        string portraitKey;
        int portraitFrame;
        string compose="",messageStatus;
        int replySelection,reacting=-1,pendingIntent;
        float replyAt,nextCasual;
        PhoneThread pendingThread;
        string pendingName;
        readonly Dictionary<string,Texture2D> portraits=new();
        readonly string[] quickMessages={"How are you?","Come here","Can I visit?","Let's go swimming","Jet ski race?"};

        void LoadMessages()
        {
            if(messages!=null)return;
            try{messages=JsonUtility.FromJson<PhoneArchive>(PlayerPrefs.GetString(MessageSaveKey,""));}catch(ArgumentException){}
            messages??=new PhoneArchive();messages.threads??=new List<PhoneThread>();
            foreach(var thread in messages.threads)thread.messages??=new List<PhoneMessage>();
            PruneChatPhotos();
            nextCasual=Time.unscaledTime+UnityEngine.Random.Range(100,180);
        }
        void SaveMessages(){if(messages!=null){PlayerPrefs.SetString(MessageSaveKey,JsonUtility.ToJson(messages));PlayerPrefs.Save();}}
        string ChatKey(CompanionBedSleep ally)
        {
            if(CompanionComputer)for(int i=0;i<HomeCompanionComputer.SlotCount;i++)if(CompanionComputer.VisitorAt(i)==ally)return "home:"+i+":"+ally.CompanionName;
            return "ally:"+ally.CompanionName;
        }
        PhoneThread ThreadFor(CompanionBedSleep ally)
        {
            LoadMessages();string key=ChatKey(ally);var t=messages.threads.Find(x=>x.key==key);
            if(t==null){t=new PhoneThread{key=key,name=ally.CompanionName};messages.threads.Add(t);}
            t.name=ally.CompanionName;return t;
        }
        public void OpenAllyChat(CompanionBedSleep ally)
        {
            if(!ally||ally.IsSeparated||HasAnyCall)return;
            chatAlly=ally;openThread=ThreadFor(ally);reacting=-1;replySelection=0;chatScroll.y=100000;compose="";SetPage(Page.Phone);
            if(openThread.messages.Count==0)AddMessage(openThread,false,"Hey! You can call me or leave a message here.");
        }
        PhoneMessage AddMessage(PhoneThread t,bool outgoing,string text,int emoji=-1,bool invitation=false)
        {
            var m=new PhoneMessage{text=text,outgoing=outgoing,emoji=emoji,invitation=invitation,timestamp=DateTimeOffset.UtcNow.ToUnixTimeSeconds()};
            t.messages.Add(m);while(t.messages.Count>60){DeleteChatPhoto(t.messages[0]);t.messages.RemoveAt(0);}
            if(t==openThread)chatScroll.y=100000;SaveMessages();return m;
        }
        public void SendAllyMessage(string text,int emoji=-1)
        {
            if(openThread==null||!chatAlly||pendingThread!=null)return;
            text=(text??"").Trim();if(text.Length>240)text=text.Substring(0,240);
            if(text.Length==0&&emoji<0)return;
            emoji=Mathf.Clamp(emoji,-1,5);AddMessage(openThread,true,text,emoji);compose="";
            pendingThread=openThread;pendingName=chatAlly.CompanionName;replyAt=Time.unscaledTime+1.4f;
            pendingIntent=emoji>=0?10+emoji:text.Equals("Come here",StringComparison.OrdinalIgnoreCase)?1:text.Equals("Can I visit?",StringComparison.OrdinalIgnoreCase)?2:text.Contains("swimming")?3:text.Contains("ski")?4:0;
        }
        public void ReactToAllyMessage(int index,int emoji)
        {
            if(openThread==null||index<0||index>=openThread.messages.Count||emoji<0||emoji>=6)return;
            var m=openThread.messages[index];m.playerReaction=m.playerReaction==emoji?-1:emoji;SaveMessages();reacting=-1;
        }
        public bool AcceptAllyInvitation(int index)
        {
            if(openThread==null||index<0||index>=openThread.messages.Count)return false;
            var m=openThread.messages[index];if(!m.invitation||m.handled||!chatAlly)return false;
            if(!string.IsNullOrEmpty(m.destination)){if(!TravelToActivity(chatAlly,m.destination))return false;}
            else if(!MoveForInvitation(chatAlly,true))return false;
            m.handled=true;SaveMessages();SetPage(Page.Closed);return true;
        }
        void TickMessages()
        {
            LoadMessages();
            TickPortraits();
            if(Time.unscaledTime>=nextPhotoPrune){nextPhotoPrune=Time.unscaledTime+300;PruneChatPhotos();}
            if(pendingThread!=null&&Time.unscaledTime>=replyAt)
            {
                var t=pendingThread;pendingThread=null;var ally=FindPhoneContact(pendingName);
                if(!ally){AddMessage(t,false,"I'm unavailable right now. Try me again later.");return;}
                var last=t.messages.Count>0?t.messages[t.messages.Count-1]:null;
                if(last!=null&&last.outgoing)last.allyReaction=pendingIntent>=10?(pendingIntent-10):4;
                if(pendingIntent>=10)AddMessage(t,false,"",pendingIntent==12?2:pendingIntent==11?1:0);
                else if(pendingIntent==1)AddMessage(t,false,MoveForInvitation(ally,false)?"I'm here. What shall we do?":messageStatus);
                else if(pendingIntent==2)AddMessage(t,false,"Come over when you're ready. Shall I send you my location?",-1,true);
                else AddMessage(t,false,CharacterMessage(ally,pendingIntent),pendingIntent==0?0:-1);
                SaveMessages();
            }
            if(Time.unscaledTime<nextCasual||HasAnyCall||PhotoMode.IsActive)return;
            nextCasual=Time.unscaledTime+UnityEngine.Random.Range(150,240);var contacts=PhoneContacts();if(contacts.Count==0)return;
            var resident=contacts[UnityEngine.Random.Range(0,contacts.Count)];var thread=ThreadFor(resident);
            if(UnityEngine.Random.value<.35f&&CanSendPhoto(resident)&&CaptureChatPhoto(thread,resident,false))return;
            int activity=UnityEngine.Random.Range(0,4);var place=ActivityLocation(activity);
            var invite=AddMessage(thread,false,place.HasValue?"Want to meet at "+place.Value.Name+"?":"Got a moment? Come say hello when you're free.",5,true);
            if(place.HasValue){invite.destination=place.Value.Name;SaveMessages();}
        }
        string CharacterMessage(CompanionBedSleep ally,int intent)
        {
            var dialogue=ally.GetComponent<CompanionDialogue>();var profile=dialogue?dialogue.Profile:null;
            string id=intent==3?"phone_swim":intent==4?"phone_race":"phone_mood";
            if(profile&&profile.GameplayLines!=null)foreach(var line in profile.GameplayLines)
                if(line!=null&&line.Id==id&&!string.IsNullOrWhiteSpace(line.Text))return line.Text;
            return intent==3?"A swim sounds great. Meet me and we'll head to the pool.":intent==4?"You're on! Let's meet at the lake dock.":"I'm doing well. It's good to hear from you.";
        }
        bool MoveForInvitation(CompanionBedSleep ally,bool playerVisits)
        {
            if(!Player||!Player.isActiveAndEnabled||Player.IsDead||Player.IsSwimming||HasAnyCall||!ally||ally.IsSeparated||ally.VehicleSeated){messageStatus="Let's meet when we're both on foot and available.";return false;}
            Transform mover=playerVisits?Player.transform:ally.transform,target=playerVisits?ally.transform:Player.transform;
            Vector3 destination=default;bool found=false;
            for(int i=0;i<12;i++)
            {
                Vector3 offset=Quaternion.Euler(0,i*30,0)*Vector3.forward*2.2f;
                Vector3 probe=target.position+offset;
                if(!Physics.Raycast(probe+Vector3.up*2,Vector3.down,out var floor,5,~0,QueryTriggerInteraction.Ignore)||floor.normal.y<.7f)continue;
                if(!NavMesh.SamplePosition(floor.point,out var hit,1,NavMesh.AllAreas)||Mathf.Abs(hit.position.y-floor.point.y)>.45f)continue;
                if(CommunalPool.SwimmingAt(hit.position))continue;
                var overlaps=Physics.OverlapCapsule(hit.position+Vector3.up*.4f,hit.position+Vector3.up*1.5f,.3f,~0,QueryTriggerInteraction.Ignore);
                bool blocked=false;foreach(var c in overlaps)if(!c.transform.IsChildOf(mover)&&!c.transform.IsChildOf(target)){blocked=true;break;}
                if(blocked)continue;destination=hit.position;found=true;break;
            }
            if(!found){messageStatus="There's no clear place to meet here. Move into an open area and try again.";return false;}
            if(!playerVisits)ally.CommandFollow();
            var agent=mover.GetComponent<NavMeshAgent>();bool navEnabled=agent&&agent.enabled;if(navEnabled)agent.enabled=false;
            var controller=mover.GetComponent<CharacterController>();bool ccEnabled=controller&&controller.enabled;if(ccEnabled)controller.enabled=false;
            mover.position=destination;
            if(ccEnabled)controller.enabled=true;if(navEnabled){agent.enabled=true;if(agent.isOnNavMesh)agent.Warp(destination);}
            messageStatus=playerVisits?"You joined "+ally.CompanionName+".":ally.CompanionName+" joined you.";return true;
        }
        void MessageInput()
        {
            var p=Gamepad.current;var k=Keyboard.current;
            bool down=p?.dpad.down.wasPressedThisFrame==true||k?.downArrowKey.wasPressedThisFrame==true;
            bool up=p?.dpad.up.wasPressedThisFrame==true||k?.upArrowKey.wasPressedThisFrame==true;
            bool accept=p?.buttonSouth.wasPressedThisFrame==true;
            if(openThread==null)
            {
                var list=PhoneContacts();if(list.Count==0)return;
                contactSelection=Mathf.Clamp(contactSelection+(down?1:up?-1:0),0,list.Count-1);
                if(accept||k?.enterKey.wasPressedThisFrame==true)OpenAllyChat(list[contactSelection]);
            }
            else
            {
                replySelection=(replySelection+(down?1:up?16:0))%17;
                if(accept){if(replySelection<5)SendAllyMessage(quickMessages[replySelection]);else if(replySelection<11)SendAllyMessage("",replySelection-5);else if(replySelection<15)SendActivityInvitation(replySelection-11);else if(replySelection==15)SendChatPhoto(true);else ClearThreadPhotos();}
                if(p?.buttonWest.wasPressedThisFrame==true&&chatAlly)CallAlly(chatAlly);
                if(p?.buttonNorth.wasPressedThisFrame==true&&openThread.messages.Count>0)ReactToAllyMessage(openThread.messages.Count-1,replySelection>=5?replySelection-5:0);
            }
            if(p?.buttonEast.wasPressedThisFrame==true){if(openThread!=null){openThread=null;chatAlly=null;}else SetPage(Page.Closed);}
        }
        void TickPortraits()
        {
            if(portraitCamera&&portraitKey!=null&&Time.frameCount>portraitFrame)
            {
                portraitCamera.enabled=false;var previous=RenderTexture.active;RenderTexture.active=portraitTarget;
                var photo=new Texture2D(128,128,TextureFormat.RGB24,false){name="Commlink portrait",hideFlags=HideFlags.HideAndDontSave};
                photo.ReadPixels(new Rect(0,0,128,128),0,0);photo.Apply(false,true);RenderTexture.active=previous;
                portraits[portraitKey]=photo;portraitKey=null;
            }
            if(page!=Page.Phone||HasAnyCall||portraitKey!=null)return;
            foreach(var ally in PhoneContacts())
            {
                string key=ChatKey(ally);if(portraits.ContainsKey(key))continue;
                var anim=ally.GetComponentInChildren<Animator>();var head=anim&&anim.isHuman?anim.GetBoneTransform(HumanBodyBones.Head):null;
                if(!head){portraits[key]=null;continue;}
                if(!portraitCamera)
                {
                    var go=new GameObject("Commlink portrait capture");portraitCamera=go.AddComponent<Camera>();
                    portraitTarget=new RenderTexture(128,128,16){name="Commlink portrait buffer"};portraitTarget.Create();
                    portraitCamera.targetTexture=portraitTarget;portraitCamera.clearFlags=CameraClearFlags.SolidColor;portraitCamera.backgroundColor=new Color(.05f,.13f,.16f);
                    portraitCamera.fieldOfView=30;portraitCamera.nearClipPlane=.04f;portraitCamera.farClipPlane=4;portraitCamera.allowHDR=false;portraitCamera.allowMSAA=false;
                }
                portraitCamera.transform.position=head.position+ally.transform.forward*1.25f+Vector3.up*.04f;
                portraitCamera.transform.LookAt(head.position-Vector3.up*.06f);
                portraitKey=key;portraitFrame=Time.frameCount;portraitCamera.enabled=true;break;
            }
        }
        void DisposeMessages()
        {
            SaveMessages();DisposeChatPhotos();if(portraitCamera)Destroy(portraitCamera.gameObject);
            if(portraitTarget){portraitTarget.Release();Destroy(portraitTarget);}
            foreach(var photo in portraits.Values)if(photo)Destroy(photo);portraits.Clear();
        }
        void SuspendMessagePortrait()
        {
            if(portraitCamera)portraitCamera.enabled=false;portraitKey=null;
        }
        void DrawMessenger()
        {
            LoadMessages();var list=PhoneContacts();
            GUI.Label(new Rect(30,83,135,32),"CHATS",selected);
            if(Social.SocialWorld.Instance&&GUI.Button(new Rect(166,83,134,32),"Neighbors · F6",button))
            {
                SetPage(Page.Closed);Social.SocialWorld.Instance.OpenDirectory();return;
            }
            contactScroll=GUI.BeginScrollView(new Rect(30,123,270,460),contactScroll,new Rect(0,0,248,Mathf.Max(455,list.Count*57)));
            for(int i=0;i<list.Count;i++)
            {
                var ally=list[i];float y=i*57;
                if(GUI.Button(new Rect(0,y,245,52),"       "+ally.CompanionName,ally==chatAlly?selected:button))OpenAllyChat(ally);
                if(portraits.TryGetValue(ChatKey(ally),out var photo)&&photo)GUI.DrawTexture(new Rect(5,y+5,42,42),photo,ScaleMode.ScaleToFit);
                else GUI.Label(new Rect(9,y+7,40,38),ally.CompanionName.Length>0?ally.CompanionName.Substring(0,1).ToUpperInvariant():"?",title);
            }
            GUI.EndScrollView();
            if(list.Count==0)GUI.Label(new Rect(32,130,250,150),"Recruit an ally or invite a saved companion from your home terminal.",body);
            if(GUI.Button(new Rect(30,592,262,38),"Saved contacts",button)){showSavedContacts=true;openThread=null;DrawLegacyPhone=true;}
            if(openThread==null){GUI.Label(new Rect(325,150,600,120),"Select an ally to message.\nP / View: phone · D-pad: select · A: open",body);return;}
            GUI.Label(new Rect(320,85,450,40),openThread.name,title);
            if(GUI.Button(new Rect(798,86,164,37),"Call · X",button)&&chatAlly)CallAlly(chatAlly);
            float height=0;foreach(var m in openThread.messages)height+=ValidPhotoId(m.photo)?270:m.invitation&&!m.handled?126:90;
            chatScroll=GUI.BeginScrollView(new Rect(316,133,650,304),chatScroll,new Rect(0,0,625,Mathf.Max(300,height)));
            float top=0;
            for(int i=0;i<openThread.messages.Count;i++)
            {
                var m=openThread.messages[i];float x=m.outgoing?110:4;float h=ValidPhotoId(m.photo)?262:m.invitation&&!m.handled?118:82;
                var old=GUI.color;GUI.color=m.outgoing?new Color(.08f,.3f,.29f):new Color(.12f,.18f,.24f);GUI.DrawTexture(new Rect(x,top,500,h-4),Texture2D.whiteTexture);GUI.color=old;
                if(m.emoji>=0)GUI.DrawTexture(new Rect(x+12,top+5,38,38),PhoneEmojiIcons.Get(m.emoji));
                GUI.Label(new Rect(x+(m.emoji>=0?58:10),top+3,m.emoji>=0?420:477,49),m.text,body);
                if(GUI.Button(new Rect(x+10,top+52,68,23),"React"))reacting=reacting==i?-1:i;
                if(m.playerReaction>=0)GUI.DrawTexture(new Rect(x+85,top+50,25,25),PhoneEmojiIcons.Get(m.playerReaction));
                if(m.allyReaction>=0)GUI.DrawTexture(new Rect(x+116,top+50,25,25),PhoneEmojiIcons.Get(m.allyReaction));
                if(reacting==i)for(int e=0;e<6;e++)if(GUI.Button(new Rect(x+157+e*42,top+46,40,32),new GUIContent(PhoneEmojiIcons.Get(e),PhoneEmojiIcons.Names[e])))ReactToAllyMessage(i,e);
                if(m.invitation&&!m.handled)
                {
                    if(GUI.Button(new Rect(x+10,top+82,270,30),"Accept invitation & travel",button))AcceptAllyInvitation(i);
                    if(GUI.Button(new Rect(x+290,top+82,195,30),"Maybe later",button)){m.handled=true;SaveMessages();}
                }
                if(ValidPhotoId(m.photo)&&top+h>=chatScroll.y&&top<=chatScroll.y+304){var image=ChatPhoto(m.photo);if(image)GUI.DrawTexture(new Rect(x+10,top+82,480,174),image,ScaleMode.ScaleToFit);else GUI.Label(new Rect(x+10,top+90,480,50),"Photo expired or unavailable",body);}
                top+=h+8;
            }
            GUI.EndScrollView();
            for(int i=0;i<5;i++)if(GUI.Button(new Rect(320+(i%3)*215,445+(i/3)*37,208,33),quickMessages[i],replySelection==i?selected:button))SendAllyMessage(quickMessages[i]);
            DrawPhotoActions();DrawActivityInvites();
            for(int e=0;e<6;e++)
            {
                var previous=GUI.color;if(replySelection==e+5)GUI.color=cyan;
                if(GUI.Button(new Rect(320+e*54,557,49,21),new GUIContent(PhoneEmojiIcons.Get(e),PhoneEmojiIcons.Names[e])))SendAllyMessage("",e);
                GUI.color=previous;
            }
            GUI.SetNextControlName("Commlink compose");compose=GUI.TextField(new Rect(320,579,489,34),compose,240,button);
            typingMessage=GUI.GetNameOfFocusedControl()=="Commlink compose";
            if(typingMessage&&Event.current.type==EventType.KeyDown&&Event.current.keyCode==KeyCode.Return){SendAllyMessage(compose);Event.current.Use();}
            if(GUI.Button(new Rect(818,579,144,34),"Send",button))SendAllyMessage(compose);
            GUI.Label(new Rect(320,615,650,27),messageStatus??"A: send selected · X: call · Y: react to latest · B: back",GUI.skin.label);
        }
        bool DrawLegacyPhone;
    }
}
