using System;
using System.Linq;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace FarAwayHome.Gameplay
{
    [DefaultExecutionOrder(900)]
    public sealed partial class PenalColonyCampaign : MonoBehaviour
    {
        public const string SaveKey = "FarAwayHome.PenalColony.v1";
        public static bool Selected { get; set; }
        public static string CheckpointKey { get; set; } = SaveKey;
        public static bool HasCheckpoint => PlayerPrefs.HasKey(CheckpointKey);

        enum Step { Transport, Cell, ServiceWing, Powered, Armed, City, Safehouse }
        FreeRoamSession session;
        PlayerCharacterController player;
        PlayerWeaponsManager weapons;
        PlayerInputHandler input;
        WeaponController sidearm;
        Step step;
        int isolator;
        float introStart, alert, hintUntil;
        string hint;
        bool started;
        GUIStyle heading, copy;
        public bool InPrison => step < Step.City;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Hook()
        {
            SceneManager.sceneLoaded -= Install;
            SceneManager.sceneLoaded += Install;
        }

        static void Install(Scene scene, LoadSceneMode mode)
        {
            if (!Selected || scene.name != "Main_Scene") return;
            var target = FindAnyObjectByType<FreeRoamSession>();
            if (!target || target.gameObject.scene != scene || !target.Player || target.Campaign) return;
            var campaign = target.gameObject.AddComponent<PenalColonyCampaign>();
            campaign.session = target;
            target.Campaign = campaign;
            target.SaveKey = CheckpointKey;
            var gameFlow = FindAnyObjectByType<GameFlowManager>();
            if (gameFlow) gameFlow.FreeRoam = true;
            campaign.player = target.Player;
            campaign.weapons = target.Player.GetComponent<PlayerWeaponsManager>();
            campaign.input = target.Player.GetComponent<PlayerInputHandler>();
            campaign.weapons.StartingWeapons.Clear();
            campaign.sidearm = target.WeaponCatalog.FirstOrDefault(x => x.Id == "c0f8377c1de07a2458106271a9f74931").Prefab;
            if (!campaign.sidearm) campaign.sidearm = target.WeaponCatalog.FirstOrDefault(x => x.Prefab).Prefab;

            // The campaign has its own contact and checkpoint data. Leave free-roam relationships untouched.
            Mute<CompanionBedSleep>();
            Mute<CompanionDialogue>();
            Mute<CompanionHomeInvitation>();
            Mute<HomeCompanionComputer>();
            Mute<HomeRelationshipVisitor>();
            Mute<PlayerCompanionActivities>();
            Mute<HomecomingMission>();
            Mute<HomecomingWaypointHUD>();
            if (target.Player.TryGetComponent<FieldTerminal>(out var terminal))
                terminal.CompanionComputer = null;
            foreach (var ally in FindObjectsByType<MainHubFemaleSoldierCompanion>(FindObjectsInactive.Include))
                if (ally.gameObject.scene == scene && ally.GetComponent<CompanionBedSleep>())
                    ally.gameObject.SetActive(false);

            void Mute<T>() where T : Behaviour
            {
                foreach (var component in FindObjectsByType<T>(FindObjectsInactive.Include))
                    if (component.gameObject.scene == scene) component.enabled = false;
            }
        }

        void Start()
        {
            step = (Step)Mathf.Clamp(session.CampaignCheckpoint, 0, (int)Step.Safehouse);
            BuildSpaces();
            ApplyStep();
            started = true;
            if (step == Step.Transport)
            {
                introStart = Time.unscaledTime;
                player.enabled = false;
                MoveTo(cell, 0);
                ShowTransport(0);
            }
            else if (InPrison)
                ResetAtCheckpoint();

        }

        void Update()
        {
            if (!started || !player || PhotoMode.CapturesInput || Time.timeScale <= 0f) return;
            var keyboard = Keyboard.current;
            var pad = Gamepad.current;
            bool use = (keyboard != null && keyboard.eKey.wasPressedThisFrame) ||
                (pad != null && pad.buttonWest.wasPressedThisFrame);

            if (step == Step.Transport)
            {
                float elapsed = Time.unscaledTime - introStart;
                if (elapsed >= 8f || use)
                {
                    player.enabled = true;
                    MoveTo(cell, 0);
                    Advance(Step.Cell);
                }
                else ShowTransport(elapsed);
                return;
            }
            if (player.IsDead || !player.isActiveAndEnabled) return;
            if (InPrison)
            {
                AnimateCellDoor();
                TickGuard();
            }
            else UpdateMara();
            if (!input.CanProcessInput() || input.ActivityCapturesInput) return;
            if (keyboard != null && keyboard.f6Key.wasPressedThisFrame && InPrison)
            {
                ResetAtCheckpoint();
                return;
            }
            if (!use) return;
            switch (step)
            {
                case Step.Cell when Near(latch):
                    cellDoor.SetActive(false);
                    PlayInterlock(latchSound);
                    Note("Bulkhead releasing. Watch the searchlights and listen for boots.");
                    break;
                case Step.ServiceWing when Near(isolationSwitch):
                    isolator = 1;
                    SetSignal(isolationSwitch, true);
                    Note("Exhaust isolated. Transfer power at the second panel.");
                    break;
                case Step.ServiceWing when Near(transferSwitch):
                    if (isolator == 1) Advance(Step.Powered);
                    else Note("Interlock active. Isolate exhaust before transferring power.");
                    break;
                case Step.Powered when Near(weaponRack):
                    if (EquipSidearm()) Advance(Step.Armed);
                    else Note("The sidearm could not be equipped.");
                    break;
                case Step.Armed when Near(hatch):
                    MoveTo(cityEntry, 95f);
                    Advance(Step.City);
                    RenderSettings.fog = originalFog;
                    Note("Mara: I keep the colony water pumps working. They took me to the annex. I know where they're holding the next labor detail.");
                    break;
                case Step.City when Near(rescuePanel):
                    if (session.TryGetComponent<FreeRoamEconomy>(out var economy))
                        economy.Data.credits += 50;
                    maraWalking = true;
                    Advance(Step.Safehouse);
                    PlayInterlock(gateSound);
                    Note("Mara: Check the pump console with me. I saved a copy of the labor manifest. +50 credits and safehouse access.");
                    break;
                case Step.Safehouse when Near(supply):
                    ResetVitals();
                    session.SaveNow();
                    Note("Safehouse supplies restored your health and stamina.");
                    break;
                case Step.Safehouse when !maraWalking && Near(worker):
                    Note("Mara: The manifest has names and transfer times. The regime moves the next work detail at dawn.");
                    break;
            }
        }

        void LateUpdate()
        {
            if (started && InPrison) RenderSettings.fog = false;
        }

        bool Near(Transform target) => target &&
            (player.transform.position + Vector3.up - target.position).sqrMagnitude <= 2.1f * 2.1f;

        bool EquipSidearm()
        {
            if (!sidearm) return false;
            var owned = weapons.HasWeapon(sidearm);
            if (!owned && weapons.AddWeapon(sidearm)) owned = weapons.HasWeapon(sidearm);
            if (!owned) return false;
            for (int i = 0; i < 9; i++)
                if (weapons.GetWeaponAtSlotIndex(i) == owned)
                {
                    weapons.SwitchToWeaponIndex(i, true);
                    return true;
                }
            return false;
        }

        void Advance(Step next)
        {
            step = next;
            session.CampaignCheckpoint = (int)step;
            ApplyStep();
            session.SaveNow();
        }

        internal void ResetAtCheckpoint()
        {
            if (!InPrison) return;
            isolator = 0;
            alert = 0;
            ApplyStep();
            Vector3 point = step switch
            {
                Step.Cell => cell,
                Step.ServiceWing => panelStart,
                Step.Powered or Step.Armed => armoryStart,
                _ => cell
            };
            MoveTo(point, 0f);
            if (step == Step.Armed) EquipSidearm();
            ResetVitals();
        }

        void ResetVitals()
        {
            var health = player.GetComponent<Health>();
            player.RestoreFreeRoamVitals(health.MaxHealth, player.MaxStamina, player.MaxStamina);
        }

        void MoveTo(Vector3 point, float yaw)
        {
            var controller = player.GetComponent<CharacterController>();
            bool enabledBefore = controller.enabled;
            controller.enabled = false;
            player.transform.SetPositionAndRotation(point, Quaternion.Euler(0, yaw, 0));
            controller.enabled = enabledBefore;
            player.PlayerCamera.transform.SetLocalPositionAndRotation(baseViewPosition, Quaternion.identity);
            Physics.SyncTransforms();
        }

        void ApplyStep()
        {
            prison.SetActive(InPrison);
            player.PlayerCamera.farClipPlane = InPrison ? Mathf.Min(28f, originalViewDistance) : originalViewDistance;
            cellDoor.SetActive(step <= Step.Cell);
            serviceDoor.SetActive(step < Step.Powered);
            lockerDisplay.SetActive(step < Step.Armed);
            bool patrolsActive = step >= Step.Cell && step <= Step.Armed;
            warden.SetActive(patrolsActive);
            secondWarden.SetActive(patrolsActive);
            transport.SetActive(step == Step.Transport);
            cellWarden.gameObject.SetActive(false);
            citySite.SetActive(!InPrison);
            cageDoor.SetActive(step < Step.Safehouse);
            supply.gameObject.SetActive(step == Step.Safehouse);
            if (!maraWalking) worker.position = step == Step.Safehouse ? freedWorker : captiveWorker;
            SetSignal(isolationSwitch, step >= Step.Powered || isolator == 1);
            SetSignal(transferSwitch, step >= Step.Powered);
            SetSignal(rescuePanel, step >= Step.Safehouse);
            if (step >= Step.City) AddSafehouseToMap(step == Step.Safehouse);
        }

        void AddSafehouseToMap(bool open)
        {
            var terminal = player.GetComponent<FieldTerminal>();
            if (!terminal) return;
            string name = open ? "Pump Station safehouse" : "Detention annex";
            var locations = (terminal.Locations ?? Array.Empty<FieldTerminal.Location>())
                .Where(x => x.Point != rescuePanel).ToList();
            locations.Add(new FieldTerminal.Location { Name = name, Point = rescuePanel });
            terminal.Locations = locations.ToArray();
        }

        void Note(string message)
        {
            hint = message;
            hintUntil = Time.unscaledTime + 6f;
        }

        void OnGUI()
        {
            if (!started || PhotoMode.IsActive || FieldTerminal.CapturesInput || Time.timeScale <= 0f) return;
            if (Event.current.type != EventType.Repaint) return;
            heading ??= new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold };
            copy ??= new GUIStyle(GUI.skin.label) { wordWrap = true };
            heading.fontSize = Mathf.Clamp(Screen.height / 39, 19, 32);
            copy.fontSize = Mathf.Clamp(Screen.height / 53, 15, 25);
            heading.normal.textColor = new Color(.55f, .94f, 1f);
            copy.normal.textColor = Color.white;
            if (step == Step.Transport)
            {
                float t = Time.unscaledTime - introStart;
                Panel(new Rect(24, Screen.height * .72f, Mathf.Min(Screen.width - 48, 750), 115),
                    t < 2.7f ? "ONE WORLD DICTATORSHIP · PRISONER TRANSFER" : t < 5.4f ? "MARS · PENAL COLONY" : "CELL 07 · MAXIMUS",
                    (t < 2.7f ? "Earth has sentenced you to forced labor." : t < 5.4f ? "The escort brings the shuttle down at the colony." :
                    "Warden: Lock him in. The mine detail leaves at dawn.") + "\nE / X  Skip");
                return;
            }

            string title = InPrison ? "01  PENAL TRANSFER" : "02  THE PUMP STATION";
            string instruction = step switch
            {
                Step.Cell => cellDoor.activeSelf ? "Use the cell's maintenance release." : "Crouch past the patrol. Use the side recesses to break line of sight.",
                Step.ServiceWing => "Isolate exhaust at panel 1, then transfer power at panel 2.",
                Step.Powered => "Pick up the confiscated sidearm in the unlocked armory.",
                Step.Armed => "Open the service hatch and get out into the city.",
                Step.City => "Find Mara at the detention annex. Free her before the next labor detail.",
                _ => "Restock at the medical bench or speak to Mara about the next labor detail."
            };
            Transform point = step switch
            {
                Step.Cell => cellDoor.activeSelf ? latch : null,
                Step.ServiceWing => isolator == 0 ? isolationSwitch : transferSwitch,
                Step.Powered => weaponRack,
                Step.Armed => hatch,
                Step.City => rescuePanel,
                _ => !maraWalking && Near(worker) ? worker : supply
            };
            if (point && !Near(point))
                instruction += $"  {Vector3.Distance(player.transform.position, point.position):0} m";
            if (point && Near(point)) instruction += "\nE / X  Interact";
            else if (InPrison) instruction += "\nF6  Retry checkpoint";
            if (alert > .1f && step <= Step.ServiceWing)
                instruction += $"\nWarden detection {alert * 100f:0}%";
            Panel(new Rect(22, Screen.height * .15f, Mathf.Min(Screen.width - 44, 600), 132), title, instruction);
            if (Time.unscaledTime < hintUntil)
                Panel(new Rect(22, Screen.height * .75f, Mathf.Min(Screen.width - 44, 670), 90), "COMMS", hint);
        }

        void Panel(Rect rect, string title, string body)
        {
            var old = GUI.color;
            GUI.color = new Color(.023f,.047f,.067f,.94f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = old;
            GUI.Label(new Rect(rect.x+13,rect.y+6,rect.width-26,heading.fontSize+9),title,heading);
            GUI.Label(new Rect(rect.x+13,rect.y+heading.fontSize+16,rect.width-26,rect.height-heading.fontSize-19),body,copy);
        }
    }
}
