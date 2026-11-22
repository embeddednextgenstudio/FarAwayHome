using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
namespace FarAwayHome.Gameplay
{
    [DefaultExecutionOrder(-2000)]
    public sealed class WorldHackPanel:MonoBehaviour
    {
        public string PersistentId="service-cache";
        public Transform UsePoint,DoorPivot;
        public GameObject LootVisual;
        public int CreditReward=40;
        public UnityEvent OnUnlocked=new();
        public static bool CapturesInput=>current||closedFrame==Time.frameCount;
        static WorldHackPanel current;
        static int closedFrame=-1;
        PlayerCharacterController player;
        Quaternion closed;
        CursorLockMode previousLock;
        bool previousCursor,playerEnabled,unlocked,looted,near;
        string resolvedId,status;
        float searchAt,started,messageUntil;
        int stage,misses;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]static void ResetStatics(){current=null;closedFrame=-1;}
        void Awake(){if(DoorPivot)closed=DoorPivot.localRotation;}
        void Update()
        {
            if(Time.unscaledTime>=searchAt){searchAt=Time.unscaledTime+1;if(!player)player=FindAnyObjectByType<PlayerCharacterController>();}
            var economy=FreeRoamEconomy.Instance;
            if(economy&&resolvedId!=PersistentId){resolvedId=PersistentId;unlocked=economy.IsPanelUnlocked(PersistentId);looted=economy.IsCacheLooted(PersistentId);}
            if(DoorPivot)DoorPivot.localRotation=Quaternion.Slerp(DoorPivot.localRotation,closed*Quaternion.Euler(0,unlocked?-105:0,0),1-Mathf.Exp(-Time.deltaTime*5));
            if(LootVisual&&LootVisual.activeSelf!=(unlocked&&!looted))LootVisual.SetActive(unlocked&&!looted);
            if(current==this)
            {
                if(!player||player.IsDead||PhotoMode.CapturesInput||Keyboard.current?.escapeKey.wasPressedThisFrame==true||Gamepad.current?.buttonEast.wasPressedThisFrame==true){Close();return;}
                if(Pressed())Pulse();return;
            }
            near=false;if(!player||!player.enabled||current||FieldTerminal.CapturesInput||PhotoMode.CapturesInput||HomeCompanionComputer.CapturesInput||CompanionDialogue.Current)return;
            var point=UsePoint?UsePoint.position:transform.position+Vector3.up*.7f;var camera=player.PlayerCamera;
            near=camera&&(player.transform.position-point).sqrMagnitude<3*3&&Vector3.Dot(camera.transform.forward,(point-camera.transform.position).normalized)>.75f;
            if(!near||!Pressed())return;
            if(unlocked){Collect();return;}
            current=this;stage=misses=0;started=Time.unscaledTime;status="Align the signal and pulse inside the highlighted band.";
            previousLock=Cursor.lockState;previousCursor=Cursor.visible;playerEnabled=player.enabled;player.enabled=false;Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
        }
        static bool Pressed()=>Keyboard.current?.eKey.wasPressedThisFrame==true||Gamepad.current?.buttonWest.wasPressedThisFrame==true;
        float Signal=>Mathf.PingPong((Time.unscaledTime-started)*(.7f+stage*.15f),1);
        float Center=>.5f+Mathf.Sin(stage*1.9f)*.18f;
        float HalfWidth=>.13f-stage*.018f;
        void Pulse()
        {
            if(Mathf.Abs(Signal-Center)<=HalfWidth)
            {
                stage++;status="Signal accepted · "+stage+" / 3";
                if(stage>=3)
                {
                    var economy=FreeRoamEconomy.Instance;if(!economy){status="Connection unavailable. Try again.";stage=0;return;}
                    economy.UnlockPanel(PersistentId);unlocked=true;OnUnlocked.Invoke();status="Access granted. E / X · take supplies.";messageUntil=Time.unscaledTime+5;Close();return;
                }
            }
            else{misses++;status="Signal missed · "+misses+" / 3";if(misses>=3){status="Access denied. Try again.";messageUntil=Time.unscaledTime+4;Close();return;}}
            started=Time.unscaledTime;
        }
        void Collect()
        {
            var economy=FreeRoamEconomy.Instance;
            if(!economy||!economy.TryLootCache(PersistentId,CreditReward)){looted=economy&&economy.IsCacheLooted(PersistentId);status=looted?"Cache empty.":"Supplies unavailable.";messageUntil=Time.unscaledTime+3;return;}
            looted=true;var health=player.GetComponent<Health>();if(health)health.Heal(20);
            economy.Commit();
            bool witnessed=MainHubGuard.ReportTheft(transform.position);
            status="Collected "+CreditReward+" credits and medical supplies."+(witnessed?" Police witnessed the theft.":"");messageUntil=Time.unscaledTime+5;
        }
        public void Close()
        {
            if(current!=this)return;current=null;closedFrame=Time.frameCount;if(player&&!player.IsDead)player.enabled=playerEnabled;
            if(!PhotoMode.CapturesInput&&!FieldTerminal.CapturesInput&&!HomeCompanionComputer.CapturesInput){Cursor.lockState=previousLock;Cursor.visible=previousCursor;}
        }
        void OnDisable()=>Close();
        void OnDestroy()=>Close();
        void OnGUI()
        {
            if(current==this)
            {
                var old=GUI.matrix;float scale=Mathf.Clamp(Screen.height/900f,.7f,1.8f);GUI.matrix=Matrix4x4.Scale(Vector3.one*scale);
                float w=Screen.width/scale,h=Screen.height/scale;var box=new Rect((w-620)/2,(h-300)/2,620,300);GUI.Box(box,"COLONY ACCESS · SIGNAL BYPASS");
                var style=new GUIStyle(GUI.skin.label){fontSize=21,wordWrap=true,alignment=TextAnchor.MiddleCenter};GUI.Label(new Rect(box.x+25,box.y+40,570,75),status,style);
                var track=new Rect(box.x+45,box.y+135,530,36);GUI.Box(track,"");var oldColor=GUI.color;GUI.color=new Color(.15f,.9f,.65f);GUI.DrawTexture(new Rect(track.x+(Center-HalfWidth)*track.width,track.y+3,HalfWidth*2*track.width,30),Texture2D.whiteTexture);GUI.color=Color.white;GUI.DrawTexture(new Rect(track.x+Signal*track.width-3,track.y-5,6,46),Texture2D.whiteTexture);GUI.color=oldColor;
                if(GUI.Button(new Rect(box.x+80,box.y+205,280,44),"Pulse · E / Xbox X"))Pulse();if(GUI.Button(new Rect(box.x+385,box.y+205,150,44),"Cancel · B"))Close();GUI.matrix=old;
            }
            else if(near&&!PhotoMode.CapturesInput)
            {
                string text=Time.unscaledTime<messageUntil?status:looted?"Service cache · empty":unlocked?"E / X · take supplies":"E / X · hack access panel";
                var style=new GUIStyle(GUI.skin.box){fontSize=Mathf.Clamp(Screen.height/45,16,25),wordWrap=true};GUI.Box(new Rect((Screen.width-620)*.5f,Screen.height-150,620,62),text,style);
            }
        }
    }
}
