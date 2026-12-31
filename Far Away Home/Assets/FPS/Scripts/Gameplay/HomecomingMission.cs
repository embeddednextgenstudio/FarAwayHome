using System;
using UnityEngine;
using UnityEngine.InputSystem;
using Unity.FPS.Gameplay;

namespace FarAwayHome.Gameplay
{
    /// <summary>Mission 01 vertical-slice objective controller. No scene transitions or destructive setup.</summary>
    public sealed class HomecomingMission : MonoBehaviour
    {
        public enum Stage { Briefing, Prepare, Deploy, ClearStation, RetrieveCore, ReturnHome, Debrief, Complete, RecorderAnalysis }
        [Header("Mission 01 - Invasion")]
        public Stage CurrentStage = Stage.Briefing;
        public Transform Player;
        public Transform Companion;
        public Transform PreparationPoint;
        public Transform AirlockPoint;
        public Transform StationPoint;
        public Transform DataCorePoint;
        public Transform ReturnPoint;
        [Min(1f)] public float InteractionRange = 3f;
        [Min(1f)] public float StationRadius = 12f;
        [Min(0)] public int HostilesRequired = 0;
        [Header("Debug")]
        public bool ShowObjectiveHUD = true;
        public bool AllowResetWithInspector = true;

        [Header("Mission Reward")]
        public bool GrantRewardsOnCompletion = true;
        internal const string RewardKey = "FAH_Homecoming_Rewards_v1";
        public static bool RewardsUnlocked => FreeRoamSession.Progress.invasion;

        public event Action<Stage> StageChanged;
        public int HostilesDefeated { get; private set; }
        public bool HasDataCore { get; private set; }
        public bool Finished => CurrentStage == Stage.Complete;
        public bool IsDeployed => deployed;

        InputAction interact;
        GUIStyle hudStyle;
        GUIStyle promptStyle;
        bool deployed;
        bool meridianRecovery;
        static HomecomingMission active;
        int usedInteractionFrame = -1;

        // Shared E/X input belongs to the mission whenever its current objective is in reach.
        internal static bool HasNearbyInteraction => active &&
            (active.usedInteractionFrame == Time.frameCount || active.CanInteractNow());

        bool CanInteractNow()
        {
            if (!Player || !Player.gameObject.activeInHierarchy || Time.timeScale <= 0f ||
                FieldTerminal.CapturesInput || MarsInvasion.CapturesInput || PhotoMode.IsActive ||
                DialogueCloseUp.IsActive || Social.SocialWorld.CapturesInput) return false;
            var controller = Player.GetComponent<PlayerCharacterController>();
            if (controller && controller.IsDead) return false;
            return CurrentStage switch
            {
                Stage.Briefing => Near(Companion),
                Stage.Prepare => Near(PreparationPoint),
                Stage.Deploy => !deployed && Near(AirlockPoint),
                Stage.RetrieveCore => Near(DataCorePoint),
                Stage.ReturnHome => HasDataCore && Near(ReturnPoint),
                Stage.Debrief => (!meridianRecovery || HasDataCore) && Near(Companion),
                _ => false
            };
        }

        internal void ConfigureMeridianRecovery(Transform may, Transform commandPost, Transform crashSite,
            Transform flightRecorder, int hostileCount)
        {
            meridianRecovery = true;
            Companion = may;
            ReturnPoint = commandPost;
            StationPoint = crashSite;
            DataCorePoint = flightRecorder;
            HostilesRequired = hostileCount;
            HostilesDefeated = 0;
            HasDataCore = false;
            CurrentStage = Stage.ClearStation;
        }

        void Awake()
        {
            interact = new InputAction("MissionInteract", InputActionType.Button);
            interact.AddBinding("<Keyboard>/e");
            interact.AddBinding("<Gamepad>/buttonWest");
        }
        void OnEnable()
        {
            active = this;
            interact?.Enable();
        }
        void OnDisable()
        {
            if (active == this) active = null;
            interact?.Disable();
        }
        void OnDestroy() { interact?.Dispose(); }

        public void ReportHostileDefeated()
        {
            if (!meridianRecovery && CurrentStage != Stage.Complete) CountDefeatedHostile();
        }

        internal void ReportMeridianHostileDefeated()
        {
            if (meridianRecovery && CurrentStage == Stage.ClearStation) CountDefeatedHostile();
        }

        void CountDefeatedHostile()
        {
            HostilesDefeated++;
            if (CurrentStage == Stage.ClearStation && HostilesDefeated >= HostilesRequired)
                Advance(Stage.RetrieveCore);
        }

        public void ReportCompanionBriefed()
        {
            if (CurrentStage == Stage.Briefing) Advance(Stage.Prepare);
        }

        public void ResetMission()
        {
            if (!AllowResetWithInspector) return;
            HostilesDefeated = 0;
            HasDataCore = false;
            deployed = false;
            Advance(meridianRecovery ? Stage.ClearStation : Stage.Briefing);
        }

        void Update()
        {
            if (Player == null)
            {
                PlayerInputHandler playerInput = FindAnyObjectByType<PlayerInputHandler>();
                if (playerInput != null) Player = playerInput.transform;
            }
            if (Player == null || FieldTerminal.CapturesInput || MarsInvasion.CapturesInput) return;
            if (CurrentStage == Stage.ClearStation && HostilesDefeated >= HostilesRequired)
                Advance(Stage.RetrieveCore);
            if (CurrentStage == Stage.Deploy && deployed && StationPoint != null &&
                Vector3.Distance(Player.position, StationPoint.position) <= StationRadius)
            {

                Advance(Stage.ClearStation);
            }

            if (!interact.WasPressedThisFrame() || !CanInteractNow()) return;
            usedInteractionFrame = Time.frameCount;
            switch (CurrentStage)
            {
                case Stage.Briefing:
                    ReportCompanionBriefed();
                    break;
                case Stage.Prepare:
                    Advance(Stage.Deploy);
                    break;
                case Stage.Deploy:
                    deployed = true;
                    break;
                case Stage.RetrieveCore:
                    HasDataCore = true;
                    Advance(meridianRecovery ? Stage.Debrief : Stage.ReturnHome);
                    break;
                case Stage.ReturnHome:
                    Advance(Stage.Debrief);
                    break;
                case Stage.Debrief:
                    if (meridianRecovery) Advance(Stage.RecorderAnalysis);
                    else Advance(Stage.Complete);
                    break;
            }
        }

        internal void CompleteRecorderAnalysis()
        {
            if (!meridianRecovery || CurrentStage != Stage.RecorderAnalysis) return;
            HasDataCore = false;
            Advance(Stage.Complete);
        }

        bool Near(Transform target) =>
            target != null && Player != null &&
            Vector3.Distance(Player.position, target.position) <= InteractionRange;

        void Advance(Stage stage)
        {
            if (stage == CurrentStage) return;
            CurrentStage = stage;
            if (stage == Stage.Complete && GrantRewardsOnCompletion && !RewardsUnlocked)
            {
                var owner = FreeRoamSession.ActiveSession;
                if (owner)
                {
                    if (meridianRecovery) owner.Reward(Milestone.Recorder);
                    owner.Reward(Milestone.Invasion);
                }
                FreeRoamSession.Progress.invasion = true;
                FreeRoamSession.PersistCampaign();
                Debug.Log("[Homecoming] Hydroponic Seed Vault and Earth-return research unlocked.", this);
            }
            StageChanged?.Invoke(stage);
            Debug.Log("[Homecoming] " + stage, this);
        }

        internal string Objective()
        {
            if (meridianRecovery)
            {
                return CurrentStage switch
                {
                    Stage.ClearStation => $"Clear the pod crash site ({HostilesDefeated}/{HostilesRequired})",
                    Stage.RetrieveCore => "Recover the flight recorder",
                    Stage.Debrief => "Bring the flight recorder to Rosey",
                    Stage.RecorderAnalysis => "Rosey is analyzing the flight recorder",
                    Stage.Complete => "INVASION COMPLETE",
                    _ => "Secure the crash site"
                };
            }
            switch (CurrentStage)
            {
                case Stage.Briefing: return "Meet May for the briefing";
                case Stage.Prepare: return "Prepare at the equipment station";
                case Stage.Deploy: return deployed ? "Travel to the research station" : "Use the airlock to deploy";
                case Stage.ClearStation: return "Defeat hostile robots (" + HostilesDefeated + "/" + HostilesRequired + ")";
                case Stage.RetrieveCore: return "Retrieve the research data core";
                case Stage.ReturnHome: return "Return to the spaceship";
                case Stage.Debrief: return "Return to May to debrief";
                default: return "MISSION COMPLETE - INVASION";
            }
        }

        internal Transform Target()
        {
            switch (CurrentStage)
            {
                case Stage.Briefing:
                case Stage.Debrief: return Companion;
                case Stage.ClearStation: return StationPoint;
                case Stage.Prepare: return PreparationPoint;
                case Stage.Deploy: return deployed ? StationPoint : AirlockPoint;
                case Stage.RetrieveCore: return DataCorePoint;
                case Stage.ReturnHome: return ReturnPoint;
                default: return null;
            }
        }

        void OnGUI()
        {
            if (PhotoMode.IsActive || FieldTerminal.CapturesInput || MarsInvasion.CapturesInput) return;
            if (!ShowObjectiveHUD || Finished) return;
            if (hudStyle == null)
            {
                hudStyle = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleLeft, fontSize = 18, fontStyle = FontStyle.Bold };
                promptStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 17, fontStyle = FontStyle.Bold };
            }
            float width = Mathf.Min(480f, Screen.width - 24f);
            float x = Mathf.Max(12f, Screen.width - width - 12f);
            GUI.Box(new Rect(x, 75f, width, 54f), "INVASION  |  " + Objective(), hudStyle);
            if (!CanInteractNow()) return;
            string action = meridianRecovery && CurrentStage == Stage.RetrieveCore ? "Take the flight recorder" :
                meridianRecovery && CurrentStage == Stage.Debrief ? "Hand the recorder to Rosey" : "Interact";
            GUI.Label(new Rect((Screen.width - 480f) * .5f, Screen.height - 110f, 480f, 40f), "E / Xbox X · " + action, promptStyle);
        }
    }
}
