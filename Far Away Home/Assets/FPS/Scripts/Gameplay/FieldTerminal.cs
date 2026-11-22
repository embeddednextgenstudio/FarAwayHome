using System;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FarAwayHome.Gameplay
{
    public sealed partial class FieldTerminal : MonoBehaviour
    {
        [Serializable] public struct Location { public string Name; public Transform Point; }
        public PlayerCharacterController Player;
        public HomeCompanionComputer CompanionComputer;
        public Location[] Locations;
        public static bool CapturesInput { get; private set; }
        public static FieldTerminal Instance { get; private set; }
        public event Action<string,bool> CallResolved;
        enum Page { Closed, Map, Phone }
        Page page;
        int waypoint=-1;
        Vector2 scroll;
        CursorLockMode previousLock;
        bool previousCursor;
        string caller, incoming, conversation, contact, callback;
        float callbackAt;
        float ringUntil, callEnds, nextRing;
        AudioSource phoneSpeaker;
        AudioClip ringClip;
        GUIStyle title, body, button, selected;
        Color cyan=new(.24f,.85f,1f);

        void Awake()=>Instance=this;
        void OnDestroy()
        {
            DisposeMessages();EndAllyCall();if(Instance==this)Instance=null;
            if(ringClip)Destroy(ringClip);
            if(phoneSpeaker)Destroy(phoneSpeaker);
        }

        public bool QueueIncoming(string name,string line)
        {
            if(string.IsNullOrWhiteSpace(name)||caller!=null||contact!=null)return false;
            pendingAlly=FindPhoneContact(name);caller=name;incoming=line;nextRing=Time.unscaledTime;ringUntil=nextRing+30f;
            return true;
        }

        void Update()
        {
            if(caller!=null&&Time.unscaledTime>=ringUntil)ResolveIncoming(false);
            if(contact!=null&&Time.unscaledTime>=callEnds){EndAllyCall();contact=null;conversation=null;}
            if(callback!=null&&Time.unscaledTime>=callbackAt&&caller==null&&contact==null &&
                Player && Player.isActiveAndEnabled && !PhotoMode.IsActive)
            {
                if(QueueIncoming(callback,"I will be at your place. Come find me when you are ready."))callback=null;
            }
            bool blocked=Social.SocialWorld.CapturesInput||RoseyKissCutscene.IsActive||LakeRaceIntroduction.IsActive||PhotoMode.CapturesInput||DialogueCloseUp.IsActive||HomeCompanionComputer.CapturesInput||
                PlayerCompanionActivities.IsActive||LeisureVenue.IsActive||HomeArcade.IsActive||
                !Player||!Player.isActiveAndEnabled||Player.IsDead||Time.timeScale<=0f;
            if(blocked){SuspendMessagePortrait();if(IsAllyCallActive)EndAllyCall();if(page!=Page.Closed)SetPage(Page.Closed);return;}
            TickMessages();
            UpdateAllyCalls();
            if(caller!=null&&Time.unscaledTime>=nextRing)
            {
                nextRing=Time.unscaledTime+4f;
                PlayRing();
            }
            var k=Keyboard.current;
            if(k==null)return;
            if(!(page==Page.Phone&&typingMessage)&&k.mKey.wasPressedThisFrame)SetPage(page==Page.Map?Page.Closed:Page.Map);
            if(!(page==Page.Phone&&typingMessage)&&k.pKey.wasPressedThisFrame)SetPage(page==Page.Phone?Page.Closed:Page.Phone);
            if(k.escapeKey.wasPressedThisFrame&&page!=Page.Closed)SetPage(Page.Closed);
        }

        void PlayRing()
        {
            if(!phoneSpeaker)
            {
                phoneSpeaker=gameObject.AddComponent<AudioSource>();
                phoneSpeaker.playOnAwake=false;
                phoneSpeaker.spatialBlend=0f;
                if(FindAnyObjectByType<AudioManager>())
                    phoneSpeaker.outputAudioMixerGroup=AudioUtility.GetAudioGroup(AudioUtility.AudioGroups.HUDObjective);
                const int sampleRate=24000;
                const float duration=.32f;
                float[] samples=new float[(int)(sampleRate*duration)];
                for(int i=0;i<samples.Length;i++)
                {
                    float t=i/(float)sampleRate;
                    float noteTime=t<.16f?t:t-.16f;
                    float envelope=Mathf.Clamp01(noteTime/.012f)*Mathf.Clamp01((.125f-noteTime)/.035f);
                    samples[i]=.25f*envelope*Mathf.Sin(2f*Mathf.PI*(t<.16f?660f:880f)*noteTime);
                }
                ringClip=AudioClip.Create("Commlink ring",samples.Length,1,sampleRate,false);
                ringClip.SetData(samples,0);
            }
            phoneSpeaker.PlayOneShot(ringClip,.55f);
        }

        void SetPage(Page next)
        {
            if(page==next)return;
            if(page==Page.Closed)
            {
                previousLock=Cursor.lockState;previousCursor=Cursor.visible;
                Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
            }
            else if(next==Page.Closed)
            {
                Cursor.lockState=previousLock;Cursor.visible=previousCursor;
            }
            page=next;scroll=Vector2.zero;CapturesInput=next!=Page.Closed;
        }

        void ResolveIncoming(bool answer)
        {
            if(caller==null)return;
            string resolvedCaller=caller;
            var ally=pendingAlly;pendingAlly=null;
            if(answer){if(ally)StartAllyCall(ally);else OpenCall(resolvedCaller,incoming);}
            caller=null;incoming=null;
            if(phoneSpeaker)phoneSpeaker.Stop();
            CallResolved?.Invoke(resolvedCaller,answer);
        }

        void OpenCall(string name,string line)
        {
            contact=name;conversation=line;callEnds=Time.unscaledTime+45f;
        }

        void Styles()
        {
            if(title!=null)return;
            title=new GUIStyle(GUI.skin.label){fontSize=32,fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleLeft};
            title.normal.textColor=new Color(.80f,.95f,1f);
            body=new GUIStyle(GUI.skin.label){fontSize=19,wordWrap=true};
            body.normal.textColor=new Color(.86f,.93f,1f);
            button=new GUIStyle(GUI.skin.button){fontSize=18,alignment=TextAnchor.MiddleLeft,padding=new RectOffset(15,9,4,4)};
            selected=new GUIStyle(button){fontStyle=FontStyle.Bold};
            selected.normal.textColor=cyan;
        }

        void OnGUI()
        {
            if(PhotoMode.IsActive||!Player||!Player.isActiveAndEnabled)return;
            if(page==Page.Closed && (Event.current.type != EventType.Repaint ||
                (caller==null && waypoint<0))) return;
            Styles();
            if(page==Page.Closed)
            {
                if(caller!=null)GUI.Box(new Rect(Screen.width-380f,86f,353f,55f),caller+" is calling · P",selected);
                if(Locations!=null&&waypoint>=0&&waypoint<Locations.Length&&Locations[waypoint].Point)
                {
                    var p=Locations[waypoint];
                    GUI.Box(new Rect(18f,Screen.height-72f,360f,43f),$"{p.Name}  ·  {Vector3.Distance(Player.transform.position,p.Point.position):0} m  ·  M",button);
                }
                return;
            }
            float scale=Mathf.Min(Screen.width/1060f,Screen.height/720f,1.25f);
            Matrix4x4 previous=GUI.matrix;
            GUI.matrix=Matrix4x4.TRS(new Vector3((Screen.width-1000f*scale)*.5f,(Screen.height-650f*scale)*.5f,0f),Quaternion.identity,Vector3.one*scale);
            Rect panel=new(0f,0f,1000f,650f);
            Color previousColor=GUI.color;GUI.color=new Color(.025f,.055f,.089f,.97f);
            GUI.DrawTexture(panel,Texture2D.whiteTexture);GUI.color=previousColor;
            GUI.Label(new Rect(30f,20f,790f,53f),page==Page.Map?"MARS · DISTRICT MAP":"COMMLINK · MESSAGES",title);
            if(GUI.Button(new Rect(850f,26f,120f,38f),"Close",button))SetPage(Page.Closed);
            else if(page==Page.Map)DrawMap();else if(page==Page.Phone)DrawPhone();
            GUI.matrix=previous;
        }

        void DrawMap()
        {
            if(Locations==null)return;
            var map=new Rect(29f,92f,604f,510f);
            var old=GUI.color;
            GUI.color=new Color(.064f,.12f,.17f);
            GUI.DrawTexture(map,Texture2D.whiteTexture);
            GUI.color=new Color(.12f,.24f,.31f);
            for(int i=1;i<10;i++)
            {
                GUI.DrawTexture(new Rect(map.x+i*map.width/10f,map.y,1f,map.height),Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(map.x,map.y+i*map.height/10f,map.width,1f),Texture2D.whiteTexture);
            }
            GUI.color=old;
            Vector3 low=Player.transform.position,high=low;
            foreach(var x in Locations)if(x.Point){low=Vector3.Min(low,x.Point.position);high=Vector3.Max(high,x.Point.position);}
            Vector2 Plot(Vector3 p)=>new(Mathf.Lerp(map.x+30,map.xMax-30,Mathf.InverseLerp(low.x-20,high.x+20,p.x)),
                Mathf.Lerp(map.yMax-28,map.y+28,Mathf.InverseLerp(low.z-20,high.z+20,p.z)));
            Vector2 you=Plot(Player.transform.position);
            GUI.Label(new Rect(you.x-31,you.y+7,62,25),"YOU",selected);
            GUI.color=cyan;GUI.DrawTexture(new Rect(you.x-4,you.y-4,8,8),Texture2D.whiteTexture);GUI.color=old;
            GUI.Label(new Rect(map.x+10,map.y+10,100,25),"N ↑",body);
            scroll=GUI.BeginScrollView(new Rect(649f,92f,320f,510f),scroll,new Rect(0f,0f,299f,Mathf.Max(495f,Locations.Length*41f+43f)));
            for(int i=0;i<Locations.Length;i++)
                if(GUI.Button(new Rect(0f,41f*i,293f,36f),Locations[i].Name,waypoint==i?selected:button))waypoint=i;
            if(GUI.Button(new Rect(0f,41f*Locations.Length,293f,36f),"Clear waypoint",button))waypoint=-1;
            GUI.EndScrollView();
            for(int i=0;i<Locations.Length;i++)
            {
                if(!Locations[i].Point)continue;
                var p=Plot(Locations[i].Point.position);
                if(GUI.Button(new Rect(p.x-15,p.y-15,31,30),(i+1).ToString(),waypoint==i?selected:GUI.skin.button))waypoint=i;
            }
        }

        void DrawPhone()
        {
            if(DrawAllyCall())return;
            if(caller!=null)
            {
                GUI.Label(new Rect(30,86,900,40),caller+" is calling",title);
                if(GUI.Button(new Rect(30,141,200,46),"Answer",selected))ResolveIncoming(true);
                else if(GUI.Button(new Rect(246,141,200,46),"Decline",button))ResolveIncoming(false);
                return;
            }
            if(contact!=null)
            {
                GUI.Label(new Rect(32,92,900,52),contact,title);
                GUI.Label(new Rect(32,164,894,200),conversation,body);
                if(GUI.Button(new Rect(32,390,215,48),"Hang up",button)){contact=null;conversation=null;}
                return;
            }
            if(!DrawLegacyPhone){DrawMessenger();return;}
            if(GUI.Button(new Rect(30,610,250,32),"Back to messages",button)){DrawLegacyPhone=false;showSavedContacts=false;return;}
            if(DrawActiveContacts())return;
            if(!CompanionComputer)return;
            var companion=CompanionComputer.DefaultCompanion;
            if(companion&&!companion.IsSeparated)
                if(GUI.Button(new Rect(32,95,635,48),"Call "+companion.CompanionName,button))
                {CallAlly(companion);}
            scroll=GUI.BeginScrollView(new Rect(32,166,930,430),scroll,new Rect(0,0,905,HomeCompanionComputer.SlotCount*48));
            int row=0;
            for(int i=0;i<HomeCompanionComputer.SlotCount;i++)
            {
                string name=CompanionComputer.SavedContact(i);
                if(string.IsNullOrEmpty(name))continue;
                if(GUI.Button(new Rect(0,row*48,570,43),"Call "+name,button))
                {
                    bool accepted=CompanionComputer.InviteSavedContact(i,out var reply);
                    if(accepted){callback=name;callbackAt=Time.unscaledTime+22f;}
                    OpenCall(name,reply);CallResolved?.Invoke(name,true);
                }
                if(CompanionComputer.VisitorAt(i)&&GUI.Button(new Rect(586,row*48,293,43),"Ask to head home",button))
                    CompanionComputer.DismissContact(i);
                row++;
            }
            GUI.EndScrollView();
            if(row==0)GUI.Label(new Rect(32,175,870,100),"Save a companion at the home terminal to add them to your contacts.",body);
        }

        void OnDisable(){SuspendMessagePortrait();SaveMessages();EndAllyCall();pendingAlly=null;caller=incoming=null;SetPage(Page.Closed);}
    }
}

