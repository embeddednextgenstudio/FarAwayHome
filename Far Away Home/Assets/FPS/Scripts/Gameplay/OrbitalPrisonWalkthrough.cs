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
        GameObject gameplayManager, gameplayHud;
        const float CampaignPrisonX = 12000f;
        Vector3 missionOrigin;
        FreeRoamSession campaignSession;
        MainHubFemaleSoldierCompanion campaignMaxime;
        CameraClearFlags oldClearFlags;
        Color oldBackground;
        Skybox oldSkybox;
        Material oldSkyMaterial;
        bool oldSkyEnabled;
        CarrierViewport rescueViewport;
        GameFlowManager campaignFlow;
        bool oldFreeRoam;
        bool campaignAttached;
        bool campaignReleased;
        bool campaignPlayerEnabled, campaignWeaponEnabled, campaignWeaponView, campaignHudVisible;
        int campaignWeaponSlot;
        float campaignFarClip, campaignFov;
        readonly System.Collections.Generic.List<AudioSource> windSources = new();

        internal static OrbitalPrisonWalkthrough CampaignPrison { get; private set; }
        internal bool OnRescueCarrier => extractionComplete;
        internal static bool CampaignTransportActive => CampaignPrison;
        internal static bool CampaignFilmActive => CampaignPrison && CampaignPrison.scanning;

        Vector3 PrisonPoint(Vector3 localPosition) => missionOrigin + localPosition;
        CursorLockMode previousLock;
        bool previousCursor;

        void Awake()
        {
            // The additive campaign entry binds the existing player after the scene has loaded.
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


            // The GameManager also contains a HUD whose Awake binds the player and weapons.
            // Spawn the player first, then register it with the newly instantiated actor manager.
            var instance = Instantiate(PlayerPrefab, transform.position, transform.rotation);
            player = instance.GetComponent<PlayerCharacterController>();
            motor = instance.GetComponent<CharacterController>();
            input = instance.GetComponent<PlayerInputHandler>();
            weapons = instance.GetComponent<PlayerWeaponsManager>();
            gameplayManager = Instantiate(GameManagerPrefab);
            var actors = gameplayManager.GetComponent<ActorsManager>();
            if (actors) actors.SetPlayer(instance);
            foreach (var source in gameplayManager.GetComponentsInChildren<AudioSource>(true))
            {
                if (source.resource is not AudioClip ambience || ambience.name != "Wind Ambience") continue;
                source.playOnAwake = false;
                source.Stop();
                source.enabled = false;
            }
            gameplayManager.GetComponent<GameFlowManager>().FreeRoam = true;
            if (!FindAnyObjectByType<EventSystem>())
                new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

            var health = instance.GetComponent<Health>();
            health.MaxHealth = Mathf.Max(health.MaxHealth, 500f);
            health.Restore(health.MaxHealth);
            if (!instance.GetComponent<MainHubPlayerShield>()) instance.AddComponent<MainHubPlayerShield>();
            // The Microgame prefab's original weapon reference is not the campaign loadout.
            weapons.StartingWeapons.Clear();


            BindPrisonView();
            if (!FieldTerminal.Instance)
            {
                var terminal = instance.AddComponent<FieldTerminal>();
                terminal.Player = player;
                terminal.PrisonPreviewMenu = true;
            }
            var existingHud = gameplayManager.transform.Find("GameHUD");
            gameplayHud = existingHud ? existingHud.gameObject : Instantiate(HudPrefab);
            BuildPrisonEncounters();
            StartCoroutine(EquipPrisonLoadout());
        }

        internal bool AttachCampaign(FreeRoamSession session, bool restoreCarrier, int recruitedGuards)
        {
            if (player || CampaignPrison || !session || !session.Player) return false;
            var scene = gameObject.scene;
            var prison = System.Array.Find(scene.GetRootGameObjects(), item => item.name.StartsWith("Orbital Prison |"));
            if (!prison || !prison.transform.Find("03 Detention atrium | three levels") ||
                !prison.transform.Find("04 Isolation and Kai") || !SceneManager.SetActiveScene(scene)) return false;

            campaignSession = session;
            campaignAttached = true;
            campaignReleased = false;
            CampaignPrison = this;
            campaignFlow = FindAnyObjectByType<GameFlowManager>();
            if (campaignFlow)
            {
                oldFreeRoam = campaignFlow.FreeRoam;
                campaignFlow.FreeRoam = true;
            }
            var origin = new Vector3(CampaignPrisonX, 0, 0);
            foreach (var root in scene.GetRootGameObjects()) root.transform.position += origin;
            missionOrigin = origin;

            player = session.Player;
            motor = player.GetComponent<CharacterController>();
            weapons = player.GetComponent<PlayerWeaponsManager>();
            input = player.GetComponent<PlayerInputHandler>();
            gameplayHud = GameObject.Find("GameHUD");
            var camera = player.PlayerCamera;
            campaignPlayerEnabled = player.enabled;
            campaignWeaponEnabled = weapons && weapons.enabled;
            campaignWeaponView = weapons && weapons.WeaponCamera && weapons.WeaponCamera.enabled;
            campaignWeaponSlot = weapons ? weapons.ActiveWeaponIndex : -1;
            campaignHudVisible = gameplayHud && gameplayHud.activeSelf;
            campaignFarClip = camera.farClipPlane;
            campaignFov = camera.fieldOfView;
            oldClearFlags = camera.clearFlags;
            oldBackground = camera.backgroundColor;
            oldSkybox = camera.GetComponent<Skybox>();
            if (oldSkybox)
            {
                oldSkyMaterial = oldSkybox.material;
                oldSkyEnabled = oldSkybox.enabled;
            }
            previousLock = Cursor.lockState;
            previousCursor = Cursor.visible;
            BindPrisonView();
            foreach (var source in FindObjectsByType<AudioSource>())
            {
                if (source.mute || source.resource is not AudioClip ambience || ambience.name != "Wind Ambience") continue;
                source.mute = true;
                windSources.Add(source);
            }
            foreach (var companion in FindObjectsByType<MainHubFemaleSoldierCompanion>())
            {
                if (!MaximeVoice.IsMaxime(companion) ||
                    !companion.TryGetComponent<CompanionBedSleep>(out var activity) ||
                    activity.IsSeparated || activity.VehicleSeated ||
                    !companion.TryGetComponent<Health>(out var health) || health.CurrentHealth <= 0f) continue;
                campaignMaxime = companion;
                break;
            }

            enabled = true;
            ResetToDock();
            Physics.SyncTransforms();
            BuildPrisonEncounters(startIntro: !restoreCarrier);
            if (restoreCarrier)
            {
                RestorePrisonRecruits(recruitedGuards);
                StartCoroutine(RestoreRescueCarrier());
            }
            return true;
        }

        void BindPrisonView()
        {
            if (MainPower)
                foreach (var light in MainPower.GetComponentsInChildren<Light>(true))
                {
                    if (light.name == "Upper gallery cool") light.color = new Color(.53f,.76f,1f);
                    else if (light.name == "Isolation observation") light.color = new Color(.62f,.78f,.98f);
                }
            if (!View) return;
            player.PlayerCamera.clearFlags = View.clearFlags;
            player.PlayerCamera.backgroundColor = View.backgroundColor;
            View.enabled = false;
            if (View.TryGetComponent<AudioListener>(out var listener)) listener.enabled = false;
            if (!ReviewLight) return;
            ReviewLight.enabled = false;
            ReviewLight.transform.SetParent(player.PlayerCamera.transform, false);
            ReviewLight.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            ReviewLight.gameObject.SetActive(true);
        }

        internal void ReleaseCampaign()
        {
            if (!campaignAttached || campaignReleased) return;
            campaignReleased = true;
            if (CampaignPrison == this) CampaignPrison = null;
            CloseSecurityTerminal();
            DialogueCloseUp.End(this);
            if (activeNegotiation == this) activeNegotiation = null;
            if (scanning) FinishPrisonFilm();
            if (rescueViewport) rescueViewport.enabled = false;
            if (campaignFlow) campaignFlow.FreeRoam = oldFreeRoam;
            if (ReviewLight) Destroy(ReviewLight.gameObject);
            foreach (var source in windSources)
                if (source) source.mute = false;
            windSources.Clear();
            if (campaignMaxime && !campaignMaxime.gameObject.activeSelf) campaignMaxime.gameObject.SetActive(true);
            if (!player) return;
            var view = player.PlayerCamera;
            view.clearFlags = oldClearFlags;
            view.backgroundColor = oldBackground;
            view.farClipPlane = campaignFarClip;
            view.fieldOfView = campaignFov;
            player.enabled = campaignPlayerEnabled;
            if (motor) motor.enabled = campaignPlayerEnabled;
            if (gameplayHud) gameplayHud.SetActive(campaignHudVisible);
            if (weapons)
            {
                weapons.enabled = campaignWeaponEnabled;
                if (weapons.WeaponCamera) weapons.WeaponCamera.enabled = campaignWeaponView;
                if (campaignWeaponEnabled) weapons.RestoreAfterMissionTransfer(campaignWeaponSlot);
            }
            if (input) input.RestoreOnFootInput();
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            if (oldSkybox)
            {
                oldSkybox.material = oldSkyMaterial;
                oldSkybox.enabled = oldSkyEnabled;
            }
            else if (view.TryGetComponent<Skybox>(out var sky))
            {
                sky.enabled = false;
                Destroy(sky);
            }
            campaignSession = null;
        }

        System.Collections.IEnumerator EquipPrisonLoadout()
        {
            yield return null;
            if (FreeRoamSession.RestorePreviewWeapons(weapons)) yield break;
            if (Carbine && !weapons.HasWeapon(Carbine)) weapons.AddWeapon(Carbine);
            if (Sidearm && !weapons.HasWeapon(Sidearm)) weapons.AddWeapon(Sidearm);
            weapons.SwitchWeapon(true);
        }

        void Update()
        {
            if (!player) return;
            TickPrisonGuidance();
            if (terminalOpen)
            {
                if (player.IsDead) { CloseSecurityTerminal(); ResetToDock(); }
                else TickSecurityTerminal();
                return;
            }
            if (player.IsDead || player.transform.position.y < transform.position.y - 12f)
            {
                ResetToDock();
                return;
            }

            if (scanning || Time.timeScale <= 0f) return;
            UpdatePrisonSecurity();
            if (player.IsDead) return;
            var keys = Keyboard.current;
            if (!input.CanProcessInput() || input.ActivityCapturesInput) return;
            if (!campaignSession && input.Pressed(UnifiedControl.Gadget) && player.TryGetComponent<MainHubPlayerShield>(out var shield))
            {
                var partner = extractionMaxime ? extractionMaxime.GetComponent<MainHubPlayerShield>() : null;
                if (!shield.DeployForTeam(partner)) PrisonNote("Shield is recharging.");
            }
            if (keys == null) return;
            if (extractionComplete) return;
            if (keys.bKey.wasPressedThisFrame && MainPower) MainPower.SetActive(!MainPower.activeSelf);
            if (keys.nKey.wasPressedThisFrame && ReviewLight) ReviewLight.enabled = !ReviewLight.enabled;
            if (!campaignSession && keys.f6Key.wasPressedThisFrame) ResetToDock();
        }

        void ResetToDock()
        {
            CloseSecurityTerminal();
            DialogueCloseUp.End(this);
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
            DialogueCloseUp.End(this);
            DisposePrisonEncounters();
            if (CampaignPrison == this) ReleaseCampaign();
            if (!player || campaignAttached) return;
            Cursor.lockState = previousLock;
            Cursor.visible = previousCursor;
        }
    }
}
