using UnityEngine;
using UnityEngine.InputSystem;
using Unity.FPS.Gameplay;

namespace FarAwayHome.Gameplay
{
    /// <summary>Small playable hydroponics prototype unlocked by Mission 01 completion.</summary>
    public sealed class HomecomingHydroponics : MonoBehaviour
    {
        [Min(2f)] public float GrowSeconds = 45f;
        [Min(1f)] public float UseRadius = 3f;
        public Renderer PlantRenderer;
        public int FruitPerHarvest = 2;
        const string FruitKey = "FAH_Homecoming_Fruit_v1";
        InputAction interact;
        Transform player;
        float plantedAt = -1f;
        bool planted;
        GUIStyle label;

        public static int FruitStock => PlayerPrefs.GetInt(FruitKey, 0);

        void Awake()
        {
            interact = new InputAction("HydroponicsInteract", InputActionType.Button);
            interact.AddBinding("<Keyboard>/e");
            interact.AddBinding("<Gamepad>/buttonWest");
        }
        void OnEnable() { interact?.Enable(); }
        void OnDisable() { interact?.Disable(); }
        void OnDestroy() { interact?.Dispose(); }

        void Update()
        {
            if (!HomecomingMission.RewardsUnlocked) return;
            if (player == null)
            {
                PlayerInputHandler input = FindAnyObjectByType<PlayerInputHandler>();
                if (input != null) player = input.transform;
            }
            if (player == null || Vector3.Distance(player.position, transform.position) > UseRadius) return;
            if (!interact.WasPressedThisFrame()) return;
            if (!planted)
            {
                planted = true;
                plantedAt = Time.time;
            }
            else if (Time.time - plantedAt >= GrowSeconds)
            {
                PlayerPrefs.SetInt(FruitKey, FruitStock + Mathf.Max(1, FruitPerHarvest));
                PlayerPrefs.Save();
                planted = false;
            }
        }

        void OnGUI()
        {
            if (!HomecomingMission.RewardsUnlocked || player == null ||
                Vector3.Distance(player.position, transform.position) > UseRadius) return;
            if (label == null) label = new GUIStyle(GUI.skin.box)
                { fontSize = 17, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            string status = !planted ? "E / X - Plant recovered seeds" :
                Time.time - plantedAt >= GrowSeconds ? "E / X - Harvest fruit" :
                "Fruit growing: " + Mathf.CeilToInt(GrowSeconds - (Time.time - plantedAt)) + "s";
            GUI.Box(new Rect((Screen.width - 400f) * .5f, Screen.height - 165f, 400f, 48f),
                status + "   |   Fruit: " + FruitStock, label);
        }
    }
}
