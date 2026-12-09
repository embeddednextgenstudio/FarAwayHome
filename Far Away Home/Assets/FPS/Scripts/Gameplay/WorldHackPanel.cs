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
        PlayerInputHandler contextInput;
        Quaternion closed;
        CursorLockMode previousLock;
        bool previousCursor,playerEnabled,unlocked,looted,near;
        string resolvedId,status;
        float searchAt,messageUntil;
        WorldHackTerminal terminal;
        WorldHackTerminal.Device deviceType;
        bool dataOnly, focusCommand;
        int selectedCommand;
        string command = "";
        Vector2 consoleScroll;

        internal static void RegisterDevice(GameObject target, string id, WorldHackTerminal.Device kind, Transform usePoint = null)
        {
            if (!target || target.GetComponent<WorldHackPanel>()) return;
            var panel = target.AddComponent<WorldHackPanel>();
            panel.PersistentId = id;
            panel.deviceType = kind;
            panel.dataOnly = true;
            panel.UsePoint = usePoint;
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]static void ResetStatics(){current=null;closedFrame=-1;}
        void Awake(){if(DoorPivot)closed=DoorPivot.localRotation;}
        void Update()
        {
            if(Time.unscaledTime>=searchAt)
            {
                searchAt=Time.unscaledTime+1;
                if(!player)player=FindAnyObjectByType<PlayerCharacterController>();
                if(player && !contextInput)
                {
                    contextInput=player.GetComponent<PlayerInputHandler>();
                    if(!UsePoint)
                    {
                        UsePoint=new GameObject("Terminal interaction").transform;
                        UsePoint.SetParent(transform,false);
                        UsePoint.position=transform.position+Vector3.up*.7f;
                    }
                    if(contextInput) contextInput.RegisterContextInteraction(this,UsePoint,"Use terminal",3f,35,
                        ()=>isActiveAndEnabled&&!CapturesInput,()=>TryOpenForPlayer(player));
                }
            }
            var economy=FreeRoamEconomy.Instance;
            if(economy&&resolvedId!=PersistentId){resolvedId=PersistentId;unlocked=economy.IsPanelUnlocked(PersistentId);looted=economy.IsCacheLooted(PersistentId);}
            if(DoorPivot)DoorPivot.localRotation=Quaternion.Slerp(DoorPivot.localRotation,closed*Quaternion.Euler(0,unlocked?-105:0,0),1-Mathf.Exp(-Time.deltaTime*5));
            if(LootVisual&&LootVisual.activeSelf!=(unlocked&&!looted))LootVisual.SetActive(unlocked&&!looted);
            if(current==this)
            {
                if(!player||player.IsDead||PhotoMode.CapturesInput||Keyboard.current?.escapeKey.wasPressedThisFrame==true||Gamepad.current?.buttonEast.wasPressedThisFrame==true){Close();return;}
                var pad = Gamepad.current;
                var commands = WorldHackTerminal.Suggested;
                int move = pad?.dpad.down.wasPressedThisFrame == true ? 1 : pad?.dpad.up.wasPressedThisFrame == true ? -1 : 0;
                selectedCommand = (selectedCommand + move + commands.Length) % commands.Length;
                if (pad?.buttonSouth.wasPressedThisFrame == true) Submit(commands[selectedCommand]);
                return;
            }
            near=false;if(!player||!player.enabled||current||FieldTerminal.CapturesInput||PhotoMode.CapturesInput||HomeCompanionComputer.CapturesInput||Social.SocialWorld.CapturesInput||MarsInvasion.CapturesInput||CompanionDialogue.Current)return;
            near=contextInput&&UsePoint&&(player.transform.position-UsePoint.position).sqrMagnitude<9f&&
                contextInput.OwnsContextInteraction(this);
        }

        internal bool TryOpenForPlayer(PlayerCharacterController actor)
        {
            if (!actor || !actor.isActiveAndEnabled || current || !isActiveAndEnabled) return false;
            var point=UsePoint?UsePoint.position:transform.position+Vector3.up*.7f;
            if ((actor.transform.position-point).sqrMagnitude>=9f) return false;
            player=actor;
            if(unlocked && !dataOnly){Collect();return true;}
            current=this;
            terminal=new WorldHackTerminal(deviceType,unlocked);
            command="";
            focusCommand=true;
            selectedCommand=0;
            consoleScroll=Vector2.zero;
            previousLock=Cursor.lockState;previousCursor=Cursor.visible;playerEnabled=player.enabled;player.enabled=false;Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
            InterfaceAudio.Play(InterfaceAudio.Cue.TerminalOpen);
            return true;
        }
        internal bool RecoverWithAlly(CompanionBedSleep ally)
        {
            if (!ally || ally.IsSeparated || ally.VehicleSeated || unlocked || current || !isActiveAndEnabled) return false;
            var point = UsePoint ? UsePoint.position : transform.position + Vector3.up*.7f;
            if ((ally.transform.position-point).sqrMagnitude > 16f) return false;
            if (FreeRoamEconomy.Instance && FreeRoamEconomy.Instance.IsPanelUnlocked(PersistentId)) return false;
            terminal = new WorldHackTerminal(deviceType,false);
            terminal.Run("cat /data/intel.txt");
            Submit("recover /data/intel.txt");
            return unlocked;
        }

        void Submit(string line)
        {
            if (terminal == null) return;
            terminal.Run(line);
            consoleScroll.y = 10000f;
            if (!terminal.Recovered || unlocked) return;
            var economy = FreeRoamEconomy.Instance;
            if (!economy && !dataOnly) return;
            if (economy) economy.UnlockPanel(PersistentId);
            unlocked = true;
            if (current == this) InterfaceAudio.Play(InterfaceAudio.Cue.TerminalSuccess);
            else SciFiSoundBank.PlayAt(this, SciFiSoundBank.Cue.Unlock, .55f, 12f);
            OnUnlocked.Invoke();
            if (dataOnly) return;
            status = "Archive recovered. E / X · Take supplies";
            messageUntil = Time.unscaledTime + 6f;
            Close(false);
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
        public void Close() => Close(true);

        void Close(bool playSound)
        {
            if(current!=this)return;current=null;closedFrame=Time.frameCount;if(player&&!player.IsDead)player.enabled=playerEnabled;
            if (playSound) InterfaceAudio.Play(InterfaceAudio.Cue.TerminalClose);
            if(!PhotoMode.CapturesInput&&!FieldTerminal.CapturesInput&&!HomeCompanionComputer.CapturesInput){Cursor.lockState=previousLock;Cursor.visible=previousCursor;}
        }
        void OnDisable()=>Close(false);
        void OnDestroy()=>Close(false);
        void OnGUI()
        {
            if(current==this)
            {
                DrawTerminal();
            }
            else if(near&&!PhotoMode.CapturesInput)
            {
                string hint=contextInput.BindingName(UnifiedControl.Interact,contextInput.UsesGamepad);
                string text=dataOnly?hint+" · Open device terminal":Time.unscaledTime<messageUntil?status:looted?"Service cache · empty":
                    unlocked?hint+" · Take supplies":hint+" · Access terminal";
                var style=new GUIStyle(GUI.skin.box){fontSize=Mathf.Clamp(Screen.height/45,16,25),wordWrap=true};GUI.Box(new Rect((Screen.width-620)*.5f,Screen.height-150,620,62),text,style);
            }
        }

        GUIStyle terminalTitle, terminalBody, terminalButton, terminalField;

        void DrawTerminal()
        {
            terminalBody ??= new GUIStyle(GUI.skin.label) { fontSize = 21, wordWrap = true, richText = false };
            terminalBody.normal.textColor = new Color(.73f,.96f,.91f);
            terminalTitle ??= new GUIStyle(terminalBody) { fontSize = 33, fontStyle = FontStyle.Bold };
            terminalButton ??= new GUIStyle(GUI.skin.button) { fontSize = 21, wordWrap = true };
            terminalField ??= new GUIStyle(GUI.skin.textField) { fontSize = 22 };
            var old = GUI.matrix;
            float scale = Mathf.Min((Screen.width-24f)/850f,(Screen.height-24f)/562f,1.65f);
            GUI.matrix = Matrix4x4.Scale(Vector3.one * scale);
            float width = Mathf.Min(850f, Screen.width / scale - 32f), height = 562f;
            float x = (Screen.width / scale - width) * .5f, y = (Screen.height / scale - height) * .5f;
            GUILayout.BeginArea(new Rect(x,y,width,height), GUI.skin.box);
            GUILayout.Label("DEVICE RECOVERY · " + deviceType.ToString().ToUpperInvariant(), terminalTitle);
            GUILayout.BeginHorizontal();
            consoleScroll = GUILayout.BeginScrollView(consoleScroll, GUILayout.Height(301f));
            GUILayout.Label(terminal.Output, terminalBody);
            GUILayout.EndScrollView();
            GUILayout.BeginVertical(GUILayout.Width(260f));
            var commands = WorldHackTerminal.Suggested;
            for (int i = 0; i < commands.Length; i++)
                if (GUILayout.Button((i == selectedCommand ? "> " : "  ") + commands[i], terminalButton))
                { selectedCommand = i; Submit(commands[i]); }
            GUILayout.Label("Xbox · D-pad selects\nA runs · B closes", terminalBody);
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();
            GUILayout.Label(terminal.Prompt, terminalBody);
            GUILayout.BeginHorizontal();
            GUI.SetNextControlName("Device command");
            command = GUILayout.TextField(command, 132, terminalField);
            if (focusCommand) { GUI.FocusControl("Device command"); focusCommand = false; }
            bool enter = Event.current.type == EventType.KeyDown &&
                (Event.current.keyCode == KeyCode.Return || Event.current.keyCode == KeyCode.KeypadEnter);
            if (enter) Event.current.Use();
            if (GUILayout.Button("Run", terminalButton, GUILayout.Width(76f)) || enter)
            { Submit(command); command = ""; focusCommand = true; }
            GUILayout.EndHorizontal();
            if (GUILayout.Button("Close · Esc / B", terminalButton)) Close();
            GUILayout.EndArea();
            GUI.matrix = old;
        }
    }
}
