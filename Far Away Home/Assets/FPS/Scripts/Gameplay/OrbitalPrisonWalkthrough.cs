using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;

namespace FarAwayHome.Gameplay
{
    [DefaultExecutionOrder(-100)]
    public sealed partial class OrbitalPrisonWalkthrough : MonoBehaviour
    {
        public Camera View;
        public GameObject MainPower;
        public Light ReviewLight;
        public GameObject PlayerPrefab;
        public GameObject GameManagerPrefab;
        public GameObject HudPrefab;
        public WeaponController Carbine;
        public WeaponController Sidearm;

        PlayerCharacterController player;
        PlayerInputHandler input;
        PlayerWeaponsManager weapons;
        CharacterController motor;
        CursorLockMode previousLock;
        bool previousCursor;

        void Awake()
        {
            // Campaign traversal will bring its own player when it loads this level additively.
            var activeScene = SceneManager.GetActiveScene();
            bool canPreview = gameObject.scene == activeScene;
#if UNITY_EDITOR
            // The editor can keep ShipInterior open while reviewing its neighboring level.
            canPreview |= activeScene.path == "Assets/ShipInterior.unity";
#endif
            if (!canPreview || FindAnyObjectByType<PlayerCharacterController>())
            {
                if (View) View.gameObject.SetActive(false);
                if (TryGetComponent<CharacterController>(out var unusedMotor)) unusedMotor.enabled = false;
                enabled = false;
                return;
            }

            if (!PlayerPrefab || !GameManagerPrefab || !HudPrefab)
            {
                Debug.LogError("Orbital Prison needs its player, game manager, and HUD prefabs assigned.", this);
                if (TryGetComponent<CharacterController>(out var fallbackMotor)) fallbackMotor.enabled = false;
                enabled = false;
                return;
            }

            if (activeScene != gameObject.scene) SceneManager.SetActiveScene(gameObject.scene);
            previousLock = Cursor.lockState;
            previousCursor = Cursor.visible;
            if (TryGetComponent<CharacterController>(out var oldMotor)) oldMotor.enabled = false;
            if (View)
            {
                View.enabled = false;
                if (View.TryGetComponent<AudioListener>(out var listener)) listener.enabled = false;
                if (ReviewLight) ReviewLight.enabled = false;
            }


            var manager = Instantiate(GameManagerPrefab);
            foreach (var source in manager.GetComponentsInChildren<AudioSource>(true))
            {
                if (source.resource is not AudioClip ambience || ambience.name != "Wind Ambience") continue;
                source.playOnAwake = false;
                source.Stop();
                source.enabled = false;
            }
            manager.GetComponent<GameFlowManager>().FreeRoam = true;
            if (!FindAnyObjectByType<EventSystem>())
                new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

            var instance = Instantiate(PlayerPrefab, transform.position, transform.rotation);
            player = instance.GetComponent<PlayerCharacterController>();
            motor = instance.GetComponent<CharacterController>();
            input = instance.GetComponent<PlayerInputHandler>();
            weapons = instance.GetComponent<PlayerWeaponsManager>();
            // The Microgame prefab's original weapon reference is not the campaign loadout.
            weapons.StartingWeapons.Clear();
            if (Carbine) weapons.StartingWeapons.Add(Carbine);
            if (Sidearm) weapons.StartingWeapons.Add(Sidearm);

            if (View)
            {
                player.PlayerCamera.clearFlags = View.clearFlags;
                player.PlayerCamera.backgroundColor = View.backgroundColor;
                if (ReviewLight)
                {
                    ReviewLight.transform.SetParent(player.PlayerCamera.transform, false);
                    ReviewLight.transform.localPosition = Vector3.zero;
                    ReviewLight.transform.localRotation = Quaternion.identity;
                }
                View.gameObject.SetActive(false);
            }
            if (!FieldTerminal.Instance)
            {
                var terminal = instance.AddComponent<FieldTerminal>();
                terminal.Player = player;
                terminal.PrisonPreviewMenu = true;
            }
            Instantiate(HudPrefab);
            BuildPrisonEncounters();
        }

        void Update()
        {
            if (!player) return;
            if (player.IsDead || player.transform.position.y < -12f)
            {
                ResetToDock();
                return;
            }

            if (scanning || Time.timeScale <= 0f) return;
            UpdatePrisonSecurity();
            if (player.IsDead) return;
            var keys = Keyboard.current;
            if (keys == null || !input.CanProcessInput() || input.ActivityCapturesInput) return;
            if (keys.bKey.wasPressedThisFrame && MainPower) MainPower.SetActive(!MainPower.activeSelf);
            if (keys.nKey.wasPressedThisFrame && ReviewLight) ReviewLight.enabled = !ReviewLight.enabled;
            if (keys.f6Key.wasPressedThisFrame) ResetToDock();
        }

        void ResetToDock()
        {
            bool died = player.IsDead;
            motor.enabled = false;
            player.transform.SetPositionAndRotation(transform.position, transform.rotation);
            player.ResetEarthGrounding();
            if (died)
            {
                player.RestoreFreeRoamVitals(player.GetComponent<Health>().MaxHealth, player.MaxStamina, player.MaxStamina);
                weapons.SwitchToWeaponIndex(Mathf.Max(0, player.WeaponBeforeDefeat), true);
            }
            motor.enabled = true;
        }

        void OnDestroy()
        {
            DisposePrisonEncounters();
            if (!player) return;
            Cursor.lockState = previousLock;
            Cursor.visible = previousCursor;
        }
    }
}
