using UnityEngine;
using UnityEngine.InputSystem;
using Unity.FPS.Gameplay;

namespace FarAwayHome.Gameplay
{
    /// <summary>
    /// Optional story teaser at the ship's navigation console.
    /// Does not teleport the player or change gameplay scenes.
    /// </summary>
    public sealed class EarthReturnArchive : MonoBehaviour
    {
        [Min(1f)] public float InteractionRange = 3f;
        public bool RequireHomecomingReward = true;
        public bool ShowPrompt = true;
        public string[] ArchiveEntries =
        {
            "EARTH RETURN PROGRAM // ARCHIVE 01",
            "Recovered research: experimental transit drive may distort travel time.",
            "The destination is Earth. The arrival epoch is unknown.",
            "Biological scans predict ancestral hominins, not modern civilization.",
            "COMPANION: We may reach our home before humanity ever existed.",
            "MISSION THREAD UNLOCKED: Rebuild the Earth-return drive."
        };

        Transform player;
        InputAction interact;
        bool viewing;
        int page;
        GUIStyle panel;
        GUIStyle prompt;

        void Awake()
        {
            interact = new InputAction("EarthArchiveInteract", InputActionType.Button);
            interact.AddBinding("<Keyboard>/e");
            interact.AddBinding("<Gamepad>/buttonWest");
        }
        void OnEnable() { interact?.Enable(); }
        void OnDisable() { interact?.Disable(); }
        void OnDestroy() { interact?.Dispose(); }

        void Update()
        {
            if (player == null)
            {
                PlayerInputHandler input = FindAnyObjectByType<PlayerInputHandler>();
                if (input != null) player = input.transform;
            }
            if (player == null) return;
            bool near = Vector3.Distance(player.position, transform.position) <= InteractionRange;
            if (!near) { viewing = false; return; }
            if (RequireHomecomingReward && !HomecomingMission.RewardsUnlocked) return;
            if (interact != null && interact.WasPressedThisFrame())
            {
                if (!viewing) { viewing = true; page = 0; }
                else if (ArchiveEntries != null && page < ArchiveEntries.Length - 1) page++;
                else viewing = false;
            }
        }

        void OnGUI()
        {
            if (FarAwayHome.Gameplay.PhotoMode.IsActive) return;
            if (!ShowPrompt || player == null) return;
            if (Vector3.Distance(player.position, transform.position) > InteractionRange) return;
            if (RequireHomecomingReward && !HomecomingMission.RewardsUnlocked) return;
            if (panel == null)
            {
                panel = new GUIStyle(GUI.skin.box) { fontSize = 20, alignment = TextAnchor.MiddleCenter, wordWrap = true };
                prompt = new GUIStyle(GUI.skin.box) { fontSize = 15, alignment = TextAnchor.MiddleCenter };
            }
            if (!viewing)
            {
                GUI.Box(new Rect(Screen.width * .5f - 200f, Screen.height - 215f, 400f, 40f),
                    "E / Xbox X - Access Earth Return Archive", prompt);
                return;
            }
            if (ArchiveEntries == null || ArchiveEntries.Length == 0) return;
            float w = Mathf.Min(660f, Screen.width - 24f);
            GUI.Box(new Rect((Screen.width - w) * .5f, Screen.height * .25f, w, 180f),
                ArchiveEntries[Mathf.Clamp(page, 0, ArchiveEntries.Length - 1)] +
                "\n\nE / Xbox X - Next / Close", panel);
        }
    }
}
