using System;
using UnityEngine;
using UnityEngine.InputSystem;
using Unity.FPS.Gameplay;

namespace FarAwayHome.Gameplay
{
    /// <summary>Mission 01 vertical-slice objective controller. No scene transitions or destructive setup.</summary>
    public sealed class HomecomingMission : MonoBehaviour
    {
        public enum Stage { Briefing, Prepare, Deploy, ClearStation, RetrieveCore, ReturnHome, Debrief, Complete }
        [Header("Mission 01 - Homecoming")]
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
        [Tooltip("Award the Hydroponic Seed Vault and Earth-return research blueprint once after debrief.")]
        public bool GrantRewardsOnCompletion = true;
        const string RewardKey = "FAH_Homecoming_Rewards_v1";
        public static bool RewardsUnlocked => PlayerPrefs.GetInt(RewardKey, 0) == 1;

        public event Action<Stage> StageChanged;
        public int HostilesDefeated { get; private set; }
        public bool HasDataCore { get; private set; }
        public bool Finished => CurrentStage == Stage.Complete;

        InputAction interact;
        GUIStyle hudStyle;
        GUIStyle promptStyle;
        bool deployed;
        bool companionBriefed;

        void Awake()
        {
            interact = new InputAction("MissionInteract", InputActionType.Button);
            interact.AddBinding("<Keyboard>/e");
            interact.AddBinding("<Gamepad>/buttonWest");
        }
        void OnEnable() { interact?.Enable(); }
        void OnDisable() { interact?.Disable(); }
        void OnDestroy() { interact?.Dispose(); }

        public void ReportHostileDefeated()
        {
            if (CurrentStage != Stage.ClearStation) return;
            HostilesDefeated++;
            if (HostilesDefeated >= HostilesRequired) Advance(Stage.RetrieveCore);
        }

        public void ReportCompanionBriefed()
        {
            companionBriefed = true;
            if (CurrentStage == Stage.Briefing) Advance(Stage.Prepare);
        }

        public void ResetMission()
        {
            if (!AllowResetWithInspector) return;
            HostilesDefeated = 0;
            HasDataCore = false;
            companionBriefed = false;
            deployed = false;
            Advance(Stage.Briefing);
        }

        void Update()
        {
            if (Player == null)
            {
                PlayerInputHandler playerInput = FindAnyObjectByType<PlayerInputHandler>();
                if (playerInput != null) Player = playerInput.transform;
            }
            if (Player == null) return;
            if (CurrentStage == Stage.ClearStation && HostilesRequired == 0)
                Advance(Stage.RetrieveCore);
            if (CurrentStage == Stage.Deploy && deployed && StationPoint != null &&
                Vector3.Distance(Player.position, StationPoint.position) <= StationRadius)
            {

                Advance(Stage.ClearStation);
            }

            if (!interact.WasPressedThisFrame()) return;
            switch (CurrentStage)
            {
                case Stage.Briefing:
                    if (Near(Companion)) ReportCompanionBriefed();
                    break;
                case Stage.Prepare:
                    if (Near(PreparationPoint)) Advance(Stage.Deploy);
                    break;
                case Stage.Deploy:
                    if (Near(AirlockPoint)) deployed = true;
                    break;
                case Stage.ClearStation:
                    if (HostilesDefeated >= HostilesRequired) Advance(Stage.RetrieveCore);
                    break;
                case Stage.RetrieveCore:
                    if (Near(DataCorePoint))
                    {
                        HasDataCore = true;
                        Advance(Stage.ReturnHome);
                    }
                    break;
                case Stage.ReturnHome:
                    if (HasDataCore && Near(ReturnPoint)) Advance(Stage.Debrief);
                    break;
                case Stage.Debrief:
                    if (Near(Companion)) Advance(Stage.Complete);
                    break;
            }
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
                PlayerPrefs.SetInt(RewardKey, 1);
                PlayerPrefs.Save();
                Debug.Log("[Homecoming] Rewards unlocked: Hydroponic Seed Vault and Earth-return propulsion research blueprint.", this);
            }
            StageChanged?.Invoke(stage);
            Debug.Log("[Homecoming] " + stage, this);
        }

        string Objective()
        {
            switch (CurrentStage)
            {
                case Stage.Briefing: return "Talk to your companion";
                case Stage.Prepare: return "Prepare at the equipment station";
                case Stage.Deploy: return deployed ? "Travel to the research station" : "Use the airlock to deploy";
                case Stage.ClearStation: return "Defeat hostile robots (" + HostilesDefeated + "/" + HostilesRequired + ")";
                case Stage.RetrieveCore: return "Retrieve the research data core";
                case Stage.ReturnHome: return "Return to the spaceship";
                case Stage.Debrief: return "Talk to your companion to finish";
                default: return RewardsUnlocked ? "COMPLETE - Seed Vault + Earth-return Blueprint Unlocked" : "MISSION COMPLETE - HOMECOMING";
            }
        }

        Transform Target()
        {
            switch (CurrentStage)
            {
                case Stage.Briefing:
                case Stage.Debrief: return Companion;
                case Stage.Prepare: return PreparationPoint;
                case Stage.Deploy: return deployed ? StationPoint : AirlockPoint;
                case Stage.RetrieveCore: return DataCorePoint;
                case Stage.ReturnHome: return ReturnPoint;
                default: return null;
            }
        }

        void OnGUI()
        {
            if (!ShowObjectiveHUD) return;
            if (hudStyle == null)
            {
                hudStyle = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleLeft, fontSize = 18, fontStyle = FontStyle.Bold };
                promptStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 17, fontStyle = FontStyle.Bold };
            }
            // Existing FPS objectives occupy the top-left; place this mission panel top-right.
            float width = Mathf.Min(480f, Screen.width - 24f);
            float x = Mathf.Max(12f, Screen.width - width - 12f);
            GUI.Box(new Rect(x, 12f, width, 54f), "HOMECOMING  |  " + Objective(), hudStyle);
            if (CurrentStage != Stage.Complete && Near(Target()))
                GUI.Label(new Rect((Screen.width - 380f) * .5f, Screen.height - 110f, 380f, 40f), "E / Xbox X - Interact", promptStyle);
        }
    }
}
