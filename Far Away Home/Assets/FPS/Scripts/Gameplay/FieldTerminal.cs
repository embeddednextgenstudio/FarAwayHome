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
        static int closedFrame = -1;
        public static bool ClosedThisFrame => closedFrame == Time.frameCount;
        public static FieldTerminal Instance { get; private set; }
        public event Action<string,bool> CallResolved;
        enum Page { Closed, Map, Phone, Inventory, StarMap, Trails, Hub, Companion, ContextChoices, ControlSettings, SaveLoad, WeaponShop, TimeOfDay, Wardrobe, Progress, Browser, Posters, Expedition }
        Page page;
        bool PhoneOpen => page is Page.Phone or Page.Trails;

        Vector2 scroll;
        CursorLockMode previousLock;
        bool previousCursor, ownsPause;
        float previousTimeScale;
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
            CancelVoice();
            DisposeItemDetail();
            DisposeCompanionPreview();
            DisposeMarsGlobe();
            DisposeHologram();
            if (ShipNavigationOpen) SetPage(Page.Closed);
            starView?.Dispose();
            RestoreMapClock();
            if (Instance == this) CapturesInput = false;
            if (lockerMaterial) Destroy(lockerMaterial);
            if (lockerTrim) Destroy(lockerTrim);
            DisposeMessages();EndAllyCall();if(Instance==this)Instance=null;
            DisposeTrailsImages();
            if(ringClip)Destroy(ringClip);
            if(phoneSpeaker)Destroy(phoneSpeaker);
        }

        public bool QueueIncoming(string name,string line)
        {
            if(string.IsNullOrWhiteSpace(name)||caller!=null||contact!=null)return false;
            pendingAlly=FindPhoneContact(name);caller=name;incoming=line;nextRing=Time.unscaledTime;ringUntil=nextRing+30f;
            return true;
        }

        void OnApplicationFocus(bool focus)
        {
            if (!focus) CancelVoice();
        }

        void Update()
        {
            if (ShipNavigationOpen) { TickStarMap(); return; }
            if (UsingMountedView) return;
            if(unifiedInput && unifiedInput.IsRebinding)
            {
                if(Gamepad.current?.buttonEast.wasPressedThisFrame==true) unifiedInput.CancelBindingOverride();
                return;
            }
            if(caller!=null&&Time.unscaledTime>=ringUntil)ResolveIncoming(false);
            if(contact!=null&&Time.unscaledTime>=callEnds){EndAllyCall();contact=null;conversation=null;}
            if(callback!=null&&Time.unscaledTime>=callbackAt&&caller==null&&contact==null &&
                Player && Player.isActiveAndEnabled && !PhotoMode.IsActive)
            {
                if(QueueIncoming(callback,"I will be at your place. Come find me when you are ready."))callback=null;
            }
            bool blocked=MoonMission.CapturesInput||CarrierSuiteShower.CapturesInput||CarrierSuiteConversation.CapturesInput||CarrierSuiteAccess.CapturesInput||Social.SocialWorld.CapturesInput||RoseyKissCutscene.IsActive||LakeRaceIntroduction.IsActive||MarsInvasion.CapturesInput||PhotoMode.CapturesInput||DialogueCloseUp.IsActive||HomeCompanionComputer.CapturesInput||
                PlayerCompanionActivities.IsActive||LeisureVenue.IsActive||HomeArcade.IsActive||
                !Player||!Player.isActiveAndEnabled||Player.IsDead||(!ownsPause && Time.timeScale<=0f);
            if(blocked){if(dictation!=null)CancelVoice();wasVoiceHeld=VoiceHeld;SuspendMessagePortrait();if(IsAllyCallActive)EndAllyCall();if(page!=Page.Closed)SetPage(Page.Closed);return;}
            if (returnToHubAfterDesigner)
            {
                returnToHubAfterDesigner = false;
                SetPage(Page.Hub);
                return;
            }
            if (SquadEquipment.CapturesInput || HandlePlayerHub()) return;
            if (MoonMission.AwayFromMars && page == Page.Closed) return;
            if (page == Page.Browser && UpdateCommerceBrowser()) return;
            if ((Keyboard.current?.mKey.wasPressedThisFrame == true || Gamepad.current?.startButton.wasPressedThisFrame == true)
                && (page == Page.Closed || page == Page.Map))
            {
                SetPage(page == Page.Map ? Page.Closed : Page.Map);
                return;
            }
            if (page == Page.Companion) { UpdateCompanionMenu(); return; }
            TickVoiceInput();
            DiscoverMarsOutposts();
            UpdateMarsTravel();
            ScanHomeStorage();
            TickMessages();
            TickTrailsFeed();
            UpdateAllyCalls();
            if(caller!=null&&Time.unscaledTime>=nextRing)
            {
                nextRing=Time.unscaledTime+4f;
                PlayRing();
            }
            var k=Keyboard.current;
            var pad=Gamepad.current;

            if(page==Page.Trails) UpdateTrailsInput(pad);
            else if (pad?.buttonEast.wasPressedThisFrame == true && page!=Page.Closed) SetPage(Page.Closed);
            UpdateAtlasSelection(pad);
            if(k==null)return;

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
                closedFrame = Time.frameCount;
                bool gameplay = Player && Player.gameObject.activeInHierarchy && !PhotoMode.CapturesInput;
                Cursor.lockState = gameplay ? CursorLockMode.Locked : previousLock;
                Cursor.visible = !gameplay && previousCursor;
            }
            if (page == Page.Companion && next != Page.Companion) DisposeCompanionPreview();
            if (page == Page.Map && next != Page.Map) { globeOpen = false; DisposeHologram(); }
            if (page == Page.StarMap && next != Page.StarMap) ClearShipNavigation();
            if (page == Page.Trails) { typingTrail=false; DisposeTrailsImages(); }
            if (next == Page.Trails) LoadTrails();
            if (dictation != null) CancelVoice();
            if (next != Page.Phone) { voiceDraft = false; focusDictatedDraft = false; }
            bool opening = page == Page.Closed;
            if (opening && next != Page.Map) MenuPortal.Open();
            else if (next == Page.Closed && page != Page.Map) MenuPortal.Close();
            page=next;scroll=Vector2.zero;CapturesInput=next!=Page.Closed;
            if (page is Page.Map or Page.Inventory or Page.StarMap or Page.Hub or Page.Companion or Page.ContextChoices or Page.ControlSettings or Page.SaveLoad or Page.WeaponShop or Page.TimeOfDay or Page.Wardrobe or Page.Progress or Page.Expedition or Page.Browser or Page.Posters)
            {
                if (!ownsPause)
                {
                    previousTimeScale = Time.timeScale;
                    ownsPause = true;
                    Time.timeScale = 0f;
                }
            }
            else RestoreMapClock();
            if (page == Page.Map) OpenMap();
            InterfaceAudio.Play(opening ? InterfaceAudio.Cue.Open :
                page == Page.Closed ? InterfaceAudio.Cue.Close : InterfaceAudio.Cue.Navigate);
        }

        void RestoreMapClock()
        {
            if (!ownsPause) return;
            ownsPause = false;
            Time.timeScale = previousTimeScale;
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
            title=new GUIStyle(GUI.skin.label){fontSize=40,fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleLeft};
            title.normal.textColor=new Color(.80f,.95f,1f);
            body=new GUIStyle(GUI.skin.label){fontSize=22,wordWrap=true};
            body.normal.textColor=new Color(.86f,.93f,1f);
            button=new GUIStyle(GUI.skin.button){fontSize=20,alignment=TextAnchor.MiddleLeft,padding=new RectOffset(10,8,3,3)};
            selected=new GUIStyle(button){fontStyle=FontStyle.Bold};
            selected.normal.textColor=cyan;
        }

        void OnGUI()
        {
            if (!ShipNavigationOpen && (PhotoMode.IsActive || MarsInvasion.CapturesInput ||
                !Player || !Player.isActiveAndEnabled)) return;
            DrawTerminal();
        }

        void DrawTerminal()
        {
            if(page==Page.Closed && Event.current.type != EventType.Repaint) return;
            Styles();
            if(page==Page.Closed)
            {
                if(caller!=null)GUI.Box(new Rect(Screen.width-380f,86f,353f,55f),caller+" is calling · Player Menu",selected);
                DrawNavigation();
                DrawWorldVoiceNotice();
                if (Player.gameObject.activeInHierarchy && CityDistrictAmenities.NearMarket(Player.transform.position))
                    GUI.Box(new Rect(22f, Screen.height-169f, 288f, 42f), "Player Menu · Browse market", button);
                else if (Player.gameObject.activeInHierarchy && NearbyLocker() != null)
                    GUI.Box(new Rect(22f, Screen.height-169f, 260f, 42f), "Player Menu · Home locker", button);
                return;
            }
            float scale=Mathf.Min((Screen.width-24f)/1000f,(Screen.height-24f)/650f,1.65f);
            Matrix4x4 previous=GUI.matrix;
            GUI.matrix=Matrix4x4.TRS(new Vector3((Screen.width-1000f*scale)*.5f,(Screen.height-650f*scale)*.5f,0f),Quaternion.identity,Vector3.one*scale);
            if (page != Page.Map)
                GUI.matrix=MenuPortal.Unfold(new Rect((Screen.width-1000f*scale)*.5f,(Screen.height-650f*scale)*.5f,1000f*scale,650f*scale),GUI.matrix);
            Rect panel=new(0f,0f,1000f,650f);
            Color previousColor=GUI.color;GUI.color=new Color(.025f,.055f,.089f,.97f);
            GUI.DrawTexture(panel,Texture2D.whiteTexture);GUI.color=previousColor;
            string heading=page switch
            {
                Page.Map => FreeRoamSession.InNewEden ? "EARTH · NEW EDEN" : globeOpen ? "MARS · GLOBE" : "MARS · 3D MAP",
                Page.StarMap => starFromHub ? "PLANETS" : "ORBITAL NAVIGATION", Page.Inventory => "INVENTORY", Page.Trails => "TRAILS",
                Page.WeaponShop => "WEAPON SHOP", Page.SaveLoad => "SAVE & LOAD", Page.Hub => "FIELD COMMAND", Page.Companion => "COMPANION", Page.ContextChoices => "INTERACT", Page.ControlSettings => "CONTROLS",
                Page.TimeOfDay => "MARS · TIME OF DAY", Page.Wardrobe => "WARDROBE", Page.Progress => "PROGRESS", Page.Expedition => "EXPEDITION",
                Page.Browser => counterShopping ? "CUT & WEAVE" : "MERIDIAN BROWSER",
                Page.Posters => "POSTER COLLECTION",
                _ => "COMMLINK · MESSAGES"
            };
            GUI.Label(new Rect(30f,20f,540f,53f),heading,title);
            if (page == Page.Map && !FreeRoamSession.InNewEden && Player.isActiveAndEnabled && GUI.Button(new Rect(523,26,160,38),
                globeOpen ? "Map · G/X" : "Globe · G/X", globeOpen ? selected : button)) ToggleGlobe();
            if (Player.gameObject.activeInHierarchy && page == Page.Map && GUI.Button(new Rect(693,26,147,38),"Equipment",button)) SetPage(Page.Inventory);
            else if (page == Page.Inventory && GUI.Button(new Rect(693,26,147,38),"Map",button)) SetPage(Page.Map);
            else if (page == Page.Phone && !HasAnyCall && GUI.Button(new Rect(693,26,147,38),"Trails · RB",button)) SetPage(Page.Trails);
            else if (page == Page.Trails && GUI.Button(new Rect(693,26,147,38),"Messages · RB",button)) SetPage(Page.Phone);
            if (page == Page.Phone && !HasAnyCall && GUI.Button(new Rect(526,26,155,38),"Browser",button))
                OpenCommerceBrowser();
            bool backToHub = page is Page.WeaponShop or Page.Inventory or Page.Map or Page.Phone or Page.Trails or Page.ControlSettings or Page.Companion or Page.SaveLoad or Page.TimeOfDay or Page.Wardrobe or Page.Progress or Page.Expedition or Page.Posters ||
                (page == Page.StarMap && starFromHub);
            if (GUI.Button(new Rect(850f, 26f, 120f, 38f), backToHub ? "Menu" : "Resume", button))
                SetPage(backToHub ? Page.Hub : Page.Closed);
            else if (page == Page.Map) { if (globeOpen) DrawMarsGlobe(); else DrawAtlas(); }
            else if (page == Page.StarMap) DrawStarMap();
            else if (page == Page.Phone) DrawPhone();
            else if (page == Page.Trails) DrawTrails();
            else if (page == Page.Inventory) DrawInventory();
            else if (page == Page.WeaponShop) DrawWeaponShop();
            else if (page == Page.Companion) DrawCompanionMenu();
            else if (page == Page.Wardrobe) DrawWardrobe();
            else if (page == Page.Browser) DrawCommerceBrowser();
            else if (page == Page.Expedition) DrawExpedition();
            else if (page == Page.Posters) DrawPosters();
            else if (page == Page.SaveLoad) DrawSaveLoad();
            else if (page is Page.Hub or Page.ContextChoices or Page.ControlSettings or Page.TimeOfDay or Page.Progress) DrawPlayerHub();
            GUI.matrix=previous;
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

        void OnDisable(){if(unifiedInput)unifiedInput.CancelBindingOverride();CancelVoice();SuspendMessagePortrait();SaveMessages();EndAllyCall();pendingAlly=null;caller=incoming=null;SetPage(Page.Closed);}
    }
}

