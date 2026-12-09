using System.Collections;
using Unity.FPS.Game;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FarAwayHome.Gameplay
{
    public sealed partial class FreeRoamSession
    {
        static bool carrierPreviewRequested;
        internal bool IsCarrierPreview { get; private set; }
        CarrierPrivateSuite previewSuite;

        public static bool MissionTwoComplete => PlayerPrefs.GetInt(MarsInvasion.ShadowsCompleteKey) == 1;
        public static bool MissionTwoUnlocked => HomecomingMission.RewardsUnlocked || HasShadowsCheckpoint ||
            MarsInvasion.CarrierConversationUnlocked;

        public static void LaunchCarrierCutscenePreview()
        {
            PenalColonyCampaign.Selected = false;
            RequestHomecoming(false);
            carrierPreviewRequested = true;
            Time.timeScale = 1f;
            SceneManager.LoadSceneAsync("Main_Scene");
        }

        internal static void LaunchMissionTwoFromProgress()
        {
            if (!MissionTwoUnlocked) return;
            PenalColonyCampaign.Selected = false;
            RequestHomecoming(true, MissionChapter.ShadowsOfEarth);
            Time.timeScale = 1f;
            SceneManager.LoadSceneAsync("Main_Scene");
        }

        internal void ResumeFreeRoamAfterShadows()
        {
            homecomingRun = false;
            Notify("Shadows of Earth complete · Free flight is available.");
            StartCoroutine(RestoreMarsFreeRoam());
        }

        IEnumerator RestoreMarsFreeRoam()
        {
            // Let the mission sets unload before restoring the ordinary Mars activities.
            yield return null;
            var scene = gameObject.scene;
            AtlantisCityRuntime.OnSceneLoaded(scene, LoadSceneMode.Single);
            AnimeSciFiWorld.Loaded(scene, LoadSceneMode.Single);
            BeachConcert.Loaded(scene, LoadSceneMode.Single);
            LakeResortWorld.Loaded(scene, LoadSceneMode.Single);
            Social.SocialWorld.Loaded(scene, LoadSceneMode.Single);
            WorldAdditionRuntime.Loaded(scene, LoadSceneMode.Single);
            AtlantisApartment.InstallExistingHomes(this);
            InstallCombatPickups();
            MainHubGuard.Populate(this);
            CitySecurityPatrol.Install(this);
            CityDistrictAmenities.Install(this);
            playerBedroom = NeonMoonBedroom.Install(this);
        }

        internal void ReplayCarrierCutscenePreview()
        {
            if (!IsCarrierPreview || CarrierSuiteConversation.CapturesInput) return;
            if (!previewSuite) { StartCoroutine(LoadCarrierCutscenePreview()); return; }
            PutPlayerAtPreviewMark(previewSuite.transform);
            previewSuite.RestartPreview();
        }

        void PutPlayerAtPreviewMark(Transform room)
        {
            PhotoMode.CloseForCinematic();
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            MovePlayer(room.TransformPoint(new Vector3(-7.65f, .075f, -.75f)), Quaternion.LookRotation(-room.right));
            Physics.SyncTransforms();
            Player.ResetEarthGrounding();
        }

        IEnumerator LoadCarrierCutscenePreview()
        {
            // Let the gameplay HUD, player rig and companion initialize before staging the preview.
            yield return null;
            const string path = "Assets/ShipInterior.unity";
            var scene = SceneManager.GetSceneByPath(path);
            if (!scene.isLoaded)
            {
                var load = SceneManager.LoadSceneAsync(path, LoadSceneMode.Additive);
                if (load == null)
                {
                    Notify("The carrier interior could not be loaded.");
                    yield break;
                }
                yield return load;
                scene = SceneManager.GetSceneByPath(path);
            }
            if (!scene.isLoaded)
            {
                Notify("The carrier interior could not be loaded.");
                yield break;
            }
            Transform root = null;
            foreach (var item in scene.GetRootGameObjects())
                if (item.name == "Ship Interior") { root = item.transform; break; }
            if (root) CarrierSharedShower.Install(root);
            var suite = root ? CarrierPrivateSuite.Install(root, Player) : null;
            MainHubFemaleSoldierCompanion maxime = null;
            foreach (var companion in FindObjectsByType<MainHubFemaleSoldierCompanion>(FindObjectsInactive.Include))
            {
                if (!MaximeVoice.IsMaxime(companion)) continue;
                maxime = companion;
                if (companion.gameObject.activeInHierarchy) break;
            }
            if (!maxime)
                foreach (var mission in FindObjectsByType<HomecomingMission>(FindObjectsInactive.Include))
                    if (mission.Companion && mission.Companion.TryGetComponent(out maxime)) break;
            if (!suite || !maxime)
            {
                Notify("The carrier cutscene could not be staged.");
                if (scene.IsValid() && scene.isLoaded) SceneManager.UnloadSceneAsync(scene);
                yield break;
            }

            previewSuite = suite;
            CarrierRecreation.InstallOnShip(root, Player);
            CarrierCrewContact.BoardAll(root, root, Player);
            CarrierChartHolograms.Install(root);
            CarrierAmbientMusic.Install(root, null);
            root.gameObject.AddComponent<CarrierViewport>().Connect(Player.PlayerCamera);
            var room = suite.transform;
            PutPlayerAtPreviewMark(room);
            maxime.gameObject.SetActive(true);
            if (!maxime.gameObject.activeInHierarchy) maxime.transform.SetParent(room, true);
            if (maxime.TryGetComponent<Health>(out var health) && health.CurrentHealth <= 0f)
                health.Restore(health.MaxHealth);
            maxime.ArriveWithPlayer(room.TransformPoint(new Vector3(-9.8f, .04f, .90f)), Quaternion.LookRotation(room.right));
            suite.StagePreviewGuest(maxime);
        }
    }
}
