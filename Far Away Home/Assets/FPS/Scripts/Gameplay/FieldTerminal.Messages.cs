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
        const string MaximeActorName = "MainHub_FemaleSoldier_Companion";
        const string MaximeLegacyChatKey = "ally:Soldier";
        const string MaximeChatKey = "ally:Maxime";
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
        int replySelection,reacting=-1;
        PhoneMessage pendingMessage;
        float replyAt,nextCasual;
        PhoneThread pendingThread;
        CompanionBedSleep pendingRecipient;
        readonly Dictionary<string,Texture2D> portraits=new();
        static Dictionary<string,List<string>> romanticReplies;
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
            LoadMessages();
            if (MaximeVoice.IsMaxime(ally)) return MaximeThread(messages);
            string key=ChatKey(ally);var t=messages.threads.Find(x=>x.key==key);
            if(t==null){t=new PhoneThread{key=key,name=ally.CompanionName};messages.threads.Add(t);}
            t.name=ally.CompanionName;return t;
        }

        static bool IsMaximeThread(PhoneThread thread) =>
            thread != null && (thread.key == MaximeLegacyChatKey || thread.key == MaximeChatKey);

        static PhoneThread MaximeThread(PhoneArchive archive)
        {
            var thread = archive.threads.Find(candidate => candidate.key == MaximeLegacyChatKey)
                ?? archive.threads.Find(candidate => candidate.key == MaximeChatKey);
            if (thread == null)
            {
                thread = new PhoneThread { key = MaximeLegacyChatKey };
                archive.threads.Add(thread);
            }
            thread.name = "Maxime";
            return thread;
        }

        CompanionBedSleep FindMaximeActor()
        {
            foreach (var ally in CompanionBedSleep.ActiveResidents)
                if (ally && MaximeVoice.IsMaxime(ally) && ally.isActiveAndEnabled)
                    return ally;
            return Array.Find(FindObjectsByType<CompanionBedSleep>(FindObjectsInactive.Include),
                ally => MaximeVoice.IsMaxime(ally));
        }

        List<CompanionBedSleep> OtherMessageContacts()
        {
            var contacts = PhoneContacts();
            contacts.RemoveAll(ally => MaximeVoice.IsMaxime(ally));
            return contacts;
        }

        bool CanComposeChat => openThread != null &&
            (chatAlly ? !chatAlly.IsSeparated : IsMaximeThread(openThread));
        bool ChatAllyAvailable => chatAlly && chatAlly.isActiveAndEnabled && !chatAlly.IsSeparated;

        void OpenMaximeChat()
        {
            if (HasAnyCall) return;
            LoadMessages();
            OpenChat(MaximeThread(messages), FindMaximeActor());
        }

        public void OpenAllyChat(CompanionBedSleep ally)
        {
            if(!ally||ally.IsSeparated||HasAnyCall)return;
            OpenChat(ThreadFor(ally), ally);
        }

        void OpenChat(PhoneThread thread, CompanionBedSleep ally)
        {
            chatAlly=ally;openThread=thread;reacting=-1;replySelection=0;chatScroll.y=100000;compose="";voiceDraft=focusDictatedDraft=false;messageStatus=null;
            DrawLegacyPhone = showSavedContacts = false;
            SetPage(Page.Phone);
            if(openThread.messages.Count==0 && ChatAllyAvailable)
                AddMessage(openThread,false,"Hey! You can call me or leave a message here.");
        }
        AudioSource messageVoice;
        void PlayMessageVoice(PhoneThread thread, bool outgoing, string text)
        {
            if(thread != openThread || !IsMaximeThread(thread) || page != Page.Phone || HasAnyCall || PhotoMode.IsActive || string.IsNullOrWhiteSpace(text)) return;
            var clip = outgoing ? MaximeVoice.Player(text) : MaximeVoice.Resolve(text, null);
            if(!clip) return;
            if(!messageVoice){messageVoice=gameObject.AddComponent<AudioSource>();messageVoice.playOnAwake=false;messageVoice.spatialBlend=0;}
            messageVoice.Stop();messageVoice.clip=clip;messageVoice.Play();
        }
        PhoneMessage AddMessage(PhoneThread t,bool outgoing,string text,int emoji=-1,bool invitation=false)
        {
            var m=new PhoneMessage{text=text,outgoing=outgoing,emoji=emoji,invitation=invitation,timestamp=DateTimeOffset.UtcNow.ToUnixTimeSeconds()};
            t.messages.Add(m);while(t.messages.Count>60){DeleteChatPhoto(t.messages[0]);t.messages.RemoveAt(0);}
            if(t==openThread)chatScroll.y=100000;SaveMessages();PlayMessageVoice(t,outgoing,text);return m;
        }
        public void SendAllyMessage(string text,int emoji=-1)
        {
            if (IsMaximeThread(openThread) && !ChatAllyAvailable) chatAlly = FindMaximeActor();
            if (!CanComposeChat)
            {
                messageStatus = "This contact is unavailable.";
                return;
            }
            if (pendingThread != null)
            {
                messageStatus = "Waiting for the previous message.";
                return;
            }
            text=(text??"").Trim();if(text.Length>240)text=text.Substring(0,240);
            if(text.Length==0&&emoji<0)return;
            emoji=Mathf.Clamp(emoji,-1,5);
            pendingMessage=AddMessage(openThread,true,text,emoji);compose="";voiceDraft=false;
            pendingThread=openThread;pendingRecipient=chatAlly;replyAt=Time.unscaledTime+1.4f;
            messageStatus = ChatAllyAvailable ? null : "Message saved. " + openThread.name + " is away right now.";
        }
        public void ReactToAllyMessage(int index,int emoji)
        {
            if(openThread==null||index<0||index>=openThread.messages.Count||emoji<0||emoji>=6)return;
            var m=openThread.messages[index];m.playerReaction=m.playerReaction==emoji?-1:emoji;SaveMessages();reacting=-1;
        }
        public bool AcceptAllyInvitation(int index)
        {
            if(openThread==null||index<0||index>=openThread.messages.Count)return false;
            var m=openThread.messages[index];if(!m.invitation||m.handled)return false;
            if (!ChatAllyAvailable)
            {
                messageStatus = openThread.name + " is unavailable right now.";
                return false;
            }
            if(!string.IsNullOrEmpty(m.destination)){if(!TravelToActivity(chatAlly,m.destination))return false;}
            else if(!MoveForInvitation(chatAlly,true))return false;
            m.handled=true;
            SaveMessages();
            Social.SocialWorld.Instance?.CancelHelpForTravel();
            previousLock = CursorLockMode.Locked;
            previousCursor = false;
            SetPage(Page.Closed);
            return true;
        }
        void TickMessages()
        {
            LoadMessages();
            TickPortraits();
            if(Time.unscaledTime>=nextPhotoPrune){nextPhotoPrune=Time.unscaledTime+300;PruneChatPhotos();}
            if(messageVoice && (page!=Page.Phone || HasAnyCall || PhotoMode.IsActive || !IsMaximeThread(openThread)))messageVoice.Stop();
            if(pendingThread!=null&&Time.unscaledTime>=replyAt && (!messageVoice || !messageVoice.isPlaying))
            {
                var t = pendingThread;
                var sent = pendingMessage;
                pendingThread = null;
                pendingMessage = null;
                var ally = pendingRecipient;
                pendingRecipient = null;
                if (!ally && IsMaximeThread(t)) ally = FindMaximeActor();
                if (!ally || !ally.isActiveAndEnabled || ally.IsSeparated)
                {
                    if (t == openThread) messageStatus = "Message saved. " + t.name + " is unavailable right now.";
                    if (sent != null && IsMaximeThread(t) && (!ally || !ally.IsSeparated))
                    {
                        string reply = CommlinkIntent.Read(sent.text) == CommlinkIntent.Kind.ComeHere
                            ? "I got your message. I can't get to you right now."
                            : "I got your message. I'm tied up right now.";
                        AddMessage(t,false,reply);
                    }
                }
                else if (sent != null)
                {
                    if (sent.emoji >= 0)
                    {
                        sent.allyReaction = sent.emoji;
                        AddMessage(t,false,"",sent.emoji == 2 ? 2 : sent.emoji == 1 ? 1 : 0);
                    }
                    else ReplyToText(t, ally, sent.text);
                }
            }
            if(Time.unscaledTime<nextCasual||HasAnyCall||PhotoMode.IsActive)return;
            nextCasual=Time.unscaledTime+UnityEngine.Random.Range(150,240);var contacts=PhoneContacts();if(contacts.Count==0)return;
            var resident=contacts[UnityEngine.Random.Range(0,contacts.Count)];var thread=ThreadFor(resident);
            if (LatestInvitation(thread) >= 0) return;
            var lastSent = thread.messages.FindLast(message => message.outgoing && !string.IsNullOrWhiteSpace(message.text));
            if (lastSent != null && !resident.VehicleSeated && UnityEngine.Random.value < .32f &&
                CommlinkIntent.Read(lastSent.text) is CommlinkIntent.Kind.Affection or CommlinkIntent.Kind.Intimacy or CommlinkIntent.Kind.BedIntimacy)
            {
                AddMessage(thread,false,RomanticReply(thread, "reunion", "I miss your kiss. Come to me when you're free.",
                    "I miss having you close. Come see me.", "I miss your body next to mine."),2);
                return;
            }
            if(UnityEngine.Random.value<.35f&&CanSendPhoto(resident)&&CaptureChatPhoto(thread,resident,false))return;
            int activity=UnityEngine.Random.Range(0,4);var place=ActivityLocation(activity);
            var invite=AddMessage(thread,false,place.HasValue?"Want to meet at "+place.Value.Name+"?":"Got a moment? Come say hello when you're free.",5,true);
            if(place.HasValue){invite.destination=place.Value.Name;SaveMessages();}
        }
        static int LatestInvitation(PhoneThread thread) =>
            thread?.messages.FindLastIndex(m => m.invitation && !m.handled) ?? -1;

        void ReplyToText(PhoneThread thread, CompanionBedSleep ally, string text)
        {
            var intent = CommlinkIntent.Read(text);
            string matchedReply = null;
            if (intent is CommlinkIntent.Kind.Unknown or CommlinkIntent.Kind.Affection or CommlinkIntent.Kind.Intimacy)
                intent = CommlinkCorpus.Match(text,intent,out matchedReply);
            int openInvite = LatestInvitation(thread);
            var invite = openInvite >= 0 ? thread.messages[openInvite] : null;
            string place = invite?.destination;
            string reply;
            switch (intent)
            {
                case CommlinkIntent.Kind.ComeHere:
                    reply = MoveForInvitation(ally,false)
                        ? "I'm here. I missed you, too. Come sit with me."
                        : "I want to see you, too. " + messageStatus;
                    break;
                case CommlinkIntent.Kind.Visit:
                    if (invite != null) { reply = "My invitation's still open. Tap Accept when you're ready."; break; }
                    AddMessage(thread,false,"Come see me. I've got time for you.",-1,true);
                    return;
                case CommlinkIntent.Kind.Swim:
                case CommlinkIntent.Kind.Beach:
                case CommlinkIntent.Kind.Race:
                case CommlinkIntent.Kind.Concert:
                case CommlinkIntent.Kind.Workout:
                case CommlinkIntent.Kind.Club:
                    int activity = intent switch
                    {
                        CommlinkIntent.Kind.Workout => 0,
                        CommlinkIntent.Kind.Club => 1,
                        CommlinkIntent.Kind.Race => 2,
                        CommlinkIntent.Kind.Concert => 4,
                        _ => 3
                    };
                    var location = ActivityLocation(activity);
                    if (!location.HasValue) { reply = "I'd like that. I can't get directions to that spot right now."; break; }
                    if (place == location.Value.Name) { reply = "We're still on for " + place + ". The invitation is right here in our chat."; break; }
                    if (invite != null) invite.handled = true;
                    var plan = AddMessage(thread,false,"Let's do it. Meet me at " + location.Value.Name + "?",-1,true);
                    plan.destination = location.Value.Name;
                    SaveMessages();
                    return;
                case CommlinkIntent.Kind.Affection:
                    reply = matchedReply ?? RomanticReply(thread, "affection", "I miss you too. Come to me when you're free.", "I miss your kiss. Come see me.",
                        "I miss your body next to mine. Don't be a stranger.");
                    break;
                case CommlinkIntent.Kind.BedIntimacy:
                    reply = ally.IsAtHomeForVoice
                        ? FreshReply(thread, "Let's make love in bed. Come to me when you're ready. I love you.",
                            "I love you. Come to bed with me when you're ready.")
                        : "I love you. Let's make love in bed when we're both home.";
                    break;
                case CommlinkIntent.Kind.Boundary:
                    reply = "Of course. There's no rush. Tell me what feels right for you.";
                    break;
                case CommlinkIntent.Kind.Intimacy:
                    reply = matchedReply ?? RomanticReply(thread, "intimacy", "Come to me. I miss you, and I want some time alone with you.",
                        "I miss your kiss. Let's talk when we're together.", "I'd rather whisper that to you in person. Come find me.");
                    break;
                case CommlinkIntent.Kind.PrivatePhoto:
                    reply = "I'll send you a regular photo if you'd like. I'd rather save the flirting for when you're here.";
                    break;
                case CommlinkIntent.Kind.Photo:
                    if (CanSendPhoto(ally) && CaptureChatPhoto(thread,ally,false)) return;
                    reply = "I'd like to. Let me send you one when I get a quiet moment.";
                    break;
                case CommlinkIntent.Kind.FollowUp:
                    reply = invite != null ? (string.IsNullOrEmpty(place) ? "Use Accept and I'll share my location."
                        : "At " + place + ". Tap Accept when you want to head over.")
                        : PreviousMessageWasIntimate(thread)
                            ? "When we're both home and have time to ourselves. I love you."
                            : "I'm free to make a plan. Where would you like to meet?";
                    break;
                case CommlinkIntent.Kind.Cancel:
                    if (invite != null) invite.handled = true;
                    reply = invite != null ? "No rush. We'll find another time." : "Okay. Message me when you feel like talking.";
                    break;
                case CommlinkIntent.Kind.Greeting:
                    reply = FreshReply(thread,"Hey, you. What are you up to?", "I was hoping you'd text. What's on your mind?");
                    break;
                case CommlinkIntent.Kind.Mood:
                    reply = FreshReply(thread,ally.VehicleSeated ? "I'm on the move right now. How's your day going?"
                        : "Doing alright. It's nice hearing from you. How are you holding up?", "Better now that you've checked in.");
                    break;
                case CommlinkIntent.Kind.CheckIn:
                    reply = !string.IsNullOrEmpty(place) ? "I'm still thinking about " + place + ". Ready when you are."
                        : ally.IsAtHomeForVoice ? "I'm at home. Come see me if you're nearby." : "I'm out and about. Want me to come find you?";
                    break;
                case CommlinkIntent.Kind.Thanks: reply = "Anytime. You know where to find me."; break;
                case CommlinkIntent.Kind.Apology: reply = "Thanks for telling me. Want to talk about it when we see each other?"; break;
                default:
                    reply = !string.IsNullOrEmpty(place) ? "Did you mean our plan for " + place + "? Tell me if you want to change it."
                        : FreshReply(thread,"Tell me a little more. Is there something you want to do together?",
                            "I'm listening. What did you have in mind?");
                    break;
            }
            AddMessage(thread,false,reply);
        }

        static bool PreviousMessageWasIntimate(PhoneThread thread)
        {
            bool latest = true;
            for (int i = thread.messages.Count - 1; i >= 0; i--)
            {
                var message = thread.messages[i];
                if (!message.outgoing || string.IsNullOrWhiteSpace(message.text)) continue;
                if (latest) { latest = false; continue; }
                return CommlinkIntent.Read(message.text) is CommlinkIntent.Kind.Intimacy or CommlinkIntent.Kind.BedIntimacy;
            }
            return false;
        }

        static string RomanticReply(PhoneThread thread, string topic, params string[] authored)
        {
            if (romanticReplies == null)
            {
                romanticReplies = new Dictionary<string,List<string>>();
                var source = Resources.Load<TextAsset>("Commlink/RomanticReplies");
                if (source)
                    foreach (var line in source.text.Split('\n'))
                    {
                        int separator = line.IndexOf('|');
                        if (separator < 1 || line[0] == '#') continue;
                        string category = line.Substring(0,separator).Trim();
                        string reply = line.Substring(separator+1).Trim();
                        if (reply.Length == 0) continue;
                        if (!romanticReplies.TryGetValue(category,out var pool))
                            romanticReplies.Add(category,pool = new List<string>());
                        if (!pool.Contains(reply)) pool.Add(reply);
                    }
            }
            if (!romanticReplies.TryGetValue(topic,out var options) || UnityEngine.Random.value < .45f)
                return FreshReply(thread,authored);

            int index = UnityEngine.Random.Range(0,options.Count);
            var previous = thread.messages.FindLast(message => !message.outgoing && !string.IsNullOrEmpty(message.text));
            if (previous != null && options[index] == previous.text) index = (index+1) % options.Count;
            return options[index];
        }

        static string FreshReply(PhoneThread thread, params string[] options)
        {
            for (int i = thread.messages.Count - 1; i >= 0; i--)
            {
                var message = thread.messages[i];
                if (message.outgoing) continue;
                int last = Array.IndexOf(options, message.text);
                if (last >= 0) return options[(last+1) % options.Length];
                break;
            }
            return options[0];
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
            if (accept && voiceDraft && ChatCanDictate && dictation == null && !string.IsNullOrWhiteSpace(compose))
            {
                SendAllyMessage(compose);
                return;
            }
            if(openThread==null)
            {
                var list=OtherMessageContacts();
                contactSelection=Mathf.Clamp(contactSelection+(down?1:up?-1:0),0,list.Count);
                if (accept || k?.enterKey.wasPressedThisFrame == true)
                {
                    if (contactSelection == 0) OpenMaximeChat();
                    else OpenAllyChat(list[contactSelection-1]);
                }
            }
            else
            {
                int invite = LatestInvitation(openThread);
                int count = invite >= 0 ? 19 : 17;
                replySelection = (replySelection + (down ? 1 : up ? count-1 : 0)) % count;
                if (accept)
                {
                    if (replySelection < 5) SendAllyMessage(quickMessages[replySelection]);
                    else if (replySelection < 11) SendAllyMessage("",replySelection-5);
                    else if (replySelection < 15) SendActivityInvitation(replySelection-11);
                    else if (replySelection == 15) SendChatPhoto(true);
                    else if (replySelection == 16) ClearThreadPhotos();
                    else if (replySelection == 17) { if (AcceptAllyInvitation(invite)) return; }
                    else if (invite >= 0) { openThread.messages[invite].handled = true; SaveMessages(); }
                }
                if(p?.buttonWest.wasPressedThisFrame==true&&ChatAllyAvailable)CallAlly(chatAlly);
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
            if(messageVoice)Destroy(messageVoice);
            SaveMessages();DisposeChatPhotos();if(portraitCamera)Destroy(portraitCamera.gameObject);
            if(portraitTarget){portraitTarget.Release();Destroy(portraitTarget);}
            foreach(var photo in portraits.Values)if(photo)Destroy(photo);portraits.Clear();
        }
        void SuspendMessagePortrait()
        {
            if(portraitCamera)portraitCamera.enabled=false;portraitKey=null;
        }
        GUIStyle phoneHeading;
        readonly GUIContent chatBodyMeasure = new();

        float ChatBodyHeight(PhoneMessage message)
        {
            chatBodyMeasure.text = message.text ?? "";
            return Mathf.Max(message.emoji >= 0 ? 44f : 30f,
                body.CalcHeight(chatBodyMeasure, message.emoji >= 0 ? 420f : 477f) + 8f);
        }

        float ChatBubbleHeight(PhoneMessage message, float textHeight)
        {
            float image = ValidPhotoId(message.photo) ? 182f : 0f;
            float invitation = message.invitation && !message.handled ? 36f : 0f;
            return textHeight + 41f + image + invitation;
        }

        void DrawMessenger()
        {
            phoneHeading ??= new GUIStyle(title) { fontSize = 32 };
            LoadMessages();var list=OtherMessageContacts();
            GUI.Label(new Rect(30,83,135,32),"CHATS",selected);
            if(Social.SocialWorld.Instance&&GUI.Button(new Rect(166,83,134,32),"Neighbors · F6",button))
            {
                SetPage(Page.Closed);Social.SocialWorld.Instance.OpenDirectory();return;
            }
            contactScroll=GUI.BeginScrollView(new Rect(30,123,270,460),contactScroll,new Rect(0,0,248,Mathf.Max(455,(list.Count+1)*57)));
            var maxime = IsMaximeThread(openThread) ? chatAlly : null;
            if (DrawChatContact(0,"Maxime",maxime,IsMaximeThread(openThread))) OpenMaximeChat();
            for(int i=0;i<list.Count;i++)
            {
                var ally=list[i];
                if (DrawChatContact(i+1,ally.CompanionName,ally,ally==chatAlly)) OpenAllyChat(ally);
            }
            GUI.EndScrollView();
            if(GUI.Button(new Rect(30,592,262,38),"Saved contacts",button)){showSavedContacts=true;openThread=null;DrawLegacyPhone=true;}
            if(openThread==null){GUI.Label(new Rect(325,150,600,120),"Select an ally to message.\nPlayer Menu: Messages · D-pad: select · A: open",body);return;}
            GUI.Label(new Rect(320,82,450,43),openThread.name,phoneHeading);
            if(ChatAllyAvailable && GUI.Button(new Rect(798,86,164,37),"Call · X",button))CallAlly(chatAlly);
            float height=0; foreach (var message in openThread.messages) height += ChatBubbleHeight(message, ChatBodyHeight(message)) + 8f;
            chatScroll=GUI.BeginScrollView(new Rect(316,133,650,304),chatScroll,new Rect(0,0,625,Mathf.Max(300,height)));
            float top=0;
            for(int i=0;i<openThread.messages.Count;i++)
            {
                var m=openThread.messages[i]; float x=m.outgoing?110:4;
                float textHeight=ChatBodyHeight(m), h=ChatBubbleHeight(m,textHeight);
                float actions=top+textHeight+2f, attachment=actions+38f;
                var old=GUI.color;GUI.color=m.outgoing?new Color(.08f,.3f,.29f):new Color(.12f,.18f,.24f);GUI.DrawTexture(new Rect(x,top,500,h-4),Texture2D.whiteTexture);GUI.color=old;
                if(m.emoji>=0)GUI.DrawTexture(new Rect(x+12,top+5,38,38),PhoneEmojiIcons.Get(m.emoji));
                GUI.Label(new Rect(x+(m.emoji>=0?58:10),top+3,m.emoji>=0?420:477,textHeight),m.text,body);
                if(GUI.Button(new Rect(x+10,actions,78,31),"React",button))reacting=reacting==i?-1:i;
                if(m.playerReaction>=0)GUI.DrawTexture(new Rect(x+94,actions+3,25,25),PhoneEmojiIcons.Get(m.playerReaction));
                if(m.allyReaction>=0)GUI.DrawTexture(new Rect(x+123,actions+3,25,25),PhoneEmojiIcons.Get(m.allyReaction));
                if(reacting==i)for(int e=0;e<6;e++)if(GUI.Button(new Rect(x+157+e*42,actions,40,31),new GUIContent(PhoneEmojiIcons.Get(e),PhoneEmojiIcons.Names[e])))ReactToAllyMessage(i,e);
                if(m.invitation&&!m.handled)
                {
                    bool focused = i == LatestInvitation(openThread);
                    if(GUI.Button(new Rect(x+10,attachment,270,32),"Accept invitation & travel",focused && replySelection==17 ? selected : button))AcceptAllyInvitation(i);
                    if(GUI.Button(new Rect(x+290,attachment,195,32),"Maybe later",focused && replySelection==18 ? selected : button)){m.handled=true;SaveMessages();}
                    attachment += 36f;
                }
                if(ValidPhotoId(m.photo)&&top+h>=chatScroll.y&&top<=chatScroll.y+304){var image=ChatPhoto(m.photo);if(image)GUI.DrawTexture(new Rect(x+10,attachment,480,174),image,ScaleMode.ScaleToFit);else GUI.Label(new Rect(x+10,attachment+8,480,50),"Photo expired or unavailable",body);}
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
            GUI.SetNextControlName("Commlink compose");compose=GUI.TextField(new Rect(320,579,421,34),compose,240,button);
            if (focusDictatedDraft) { GUI.FocusControl("Commlink compose"); focusDictatedDraft = false; }
            if (GUI.Button(new Rect(747,579,62,34),dictation == null ? "Mic" : "Stop",button)) ToggleChatMic();
            typingMessage=GUI.GetNameOfFocusedControl()=="Commlink compose";
            if(typingMessage&&Event.current.type==EventType.KeyDown&&Event.current.keyCode==KeyCode.Return){SendAllyMessage(compose);Event.current.Use();}
            if(GUI.Button(new Rect(818,579,144,34),"Send",button))SendAllyMessage(compose);
            GUI.Label(new Rect(320,615,650,27),CurrentVoiceNotice??messageStatus??(replySelection == 17 ? "A: Accept invitation" : replySelection == 18 ? "A: Maybe later" : "F8 / LB+RB: speak · A: send · B: back"),body);
        }
        bool DrawChatContact(int index, string name, CompanionBedSleep ally, bool active)
        {
            float y=index*57;
            bool clicked = GUI.Button(new Rect(0,y,245,52),"       "+name,
                active||(openThread==null&&index==contactSelection)?selected:button);
            if(ally&&portraits.TryGetValue(ChatKey(ally),out var photo)&&photo)
                GUI.DrawTexture(new Rect(5,y+5,42,42),photo,ScaleMode.ScaleToFit);
            else GUI.Label(new Rect(9,y+7,40,38),name.Length>0?name.Substring(0,1).ToUpperInvariant():"?",phoneHeading);
            return clicked;
        }
        bool DrawLegacyPhone;
    }
}
