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

        const string OrbitalPrisonScene = "Assets/OrbitalPrison/OrbitalPrison.unity";
        const string OrbitalPrisonCompleteKey = "FAH.Campaign.OrbitalPrison.Complete";
        const int PrisonArrivalCheckpoint = 1;
        const int PrisonCarrierCheckpoint = 2;
        static int requestedPrisonCheckpoint;
        bool loadingPrison;
        Vector3 prisonReturnPosition;
        Quaternion prisonReturnRotation;
        Scene prisonReturnScene;
        internal OrbitalPrisonWalkthrough PrisonMission { get; private set; }

        public static bool MissionTwoComplete => PlayerPrefs.GetInt(OrbitalPrisonCompleteKey) == 1;
        public static bool MissionTwoUnlocked => HomecomingMission.RewardsUnlocked || MissionTwoComplete ||
            HasShadowsCheckpoint || PlayerPrefs.GetInt(MarsInvasion.ShadowsCompleteKey) == 1 ||
            MarsInvasion.CarrierConversationUnlocked;

        public static void RequestOrbitalPrison() => requestedPrisonCheckpoint = PrisonArrivalCheckpoint;

        internal bool CanLaunchOrbitalPrison => ready && !loadingPrison && !PrisonMission && !OpeningInProgress &&
            Player && Player.isActiveAndEnabled && !Player.IsDead && !Player.PickupSeat && !Player.IsSwimming &&
            !GenesisLabMission.Active && !MarsInvasion.CapturesInput && !MarsInvasion.IsTravelCarrierWalker(Player);

        public static void LaunchCarrierCutscenePreview()
        {
            PenalColonyCampaign.Selected = false;
            RequestHomecoming(false);
            carrierPreviewRequested = true;
            Time.timeScale = 1f;
            SceneManager.LoadSceneAsync("Main_Scene");
        }

        internal void LaunchMissionTwoFromProgress()
        {
            if (!MissionTwoUnlocked || !CanLaunchOrbitalPrison)
            {
                Notify("Finish the current activity before launching Orbital Prison.");
                return;
            }
            StartCoroutine(LoadOrbitalPrison(PrisonArrivalCheckpoint));
        }

        IEnumerator LoadOrbitalPrison(int checkpoint)
        {
            if (loadingPrison || PrisonMission) yield break;
            if (SceneUtility.GetBuildIndexByScenePath(OrbitalPrisonScene) < 0)
            {
                Notify("Orbital Prison is missing from this build.");
                yield break;
            }
            loadingPrison = true;
            prisonReturnPosition = Player.transform.position;
            prisonReturnRotation = Player.transform.rotation;
            prisonReturnScene = SceneManager.GetActiveScene();
            // Keep the existing campaign player, input, menus, equipment, and economy alive.
            PhotoMode.CloseForCinematic();
            var scene = SceneManager.GetSceneByPath(OrbitalPrisonScene);
            bool alreadyLoaded = scene.isLoaded;
            if (!alreadyLoaded)
            {
                var load = SceneManager.LoadSceneAsync(OrbitalPrisonScene, LoadSceneMode.Additive);
                if (load != null) yield return load;
                scene = SceneManager.GetSceneByPath(OrbitalPrisonScene);
            }
            OrbitalPrisonWalkthrough walkthrough = null;
            if (scene.isLoaded)
                foreach (var root in scene.GetRootGameObjects())
                    if (root.TryGetComponent(out walkthrough)) break;
            if (!Player || Player.IsDead || Player.PickupSeat || !Player.isActiveAndEnabled ||
                !walkthrough || !walkthrough.AttachCampaign(this, checkpoint == PrisonCarrierCheckpoint))
            {
                if (!alreadyLoaded && scene.isLoaded) SceneManager.UnloadSceneAsync(scene);
                Notify("Could not enter Orbital Prison.");
                loadingPrison = false;
                yield break;
            }

            PrisonMission = walkthrough;
            if (homecomingRun)
            {
                // Invasion has already finished if its Progress menu let this transition begin.
                homecomingRun = false;
                saveReadOnly = false;
            }
            loadingPrison = false;
            SaveNow();
        }

        internal void FinishOrbitalPrison()
        {
            PlayerPrefs.SetInt(OrbitalPrisonCompleteKey, 1);
            PlayerPrefs.Save();
            SaveNow();
        }

        internal void ReturnFromPrisonCarrier()
        {
            if (!PrisonMission || !PrisonMission.OnRescueCarrier || !PrisonMission.CanLandAtVoss) return;
            StartCoroutine(LandPrisonRescueOnMars(PrisonMission));
        }

        IEnumerator LandPrisonRescueOnMars(OrbitalPrisonWalkthrough departure)
        {
            var carrier = departure.gameObject.scene;
            var mars = prisonReturnScene.isLoaded ? prisonReturnScene : gameObject.scene;
            EnsurePrisonVossBase(mars);
            var pad = new Vector3(-168.5f, -13.2f, 60f);
            if (CityStreet.LocalGround(Player.transform, pad, 2f, 4f, out var surface)) pad = surface;
            yield return departure.PlayVossLanding(pad, mars);
            if (PrisonMission != departure || !Player) yield break;
            PrisonMission = null;
            SceneManager.SetActiveScene(prisonReturnScene.isLoaded ? prisonReturnScene : gameObject.scene);
            Vector3 arrival = pad + Vector3.left * 10f;
            if (CityStreet.LocalGround(Player.transform, arrival, 2f, 4f, out var ground)) arrival = ground;
            else arrival = pad;
            TravelOnMars(arrival, Quaternion.LookRotation(Vector3.forward));
            departure.DisembarkAtVoss(mars, arrival);
            Player.ResetEarthGrounding();
            departure.ReleaseCampaign();
            if (carrier.isLoaded) SceneManager.UnloadSceneAsync(carrier);
            FinishOrbitalPrison();
        }

        static void EnsurePrisonVossBase(Scene mars)
        {
            var origin = new Vector3(-179.6f, -11.4f, 93.77f);
            foreach (var root in mars.GetRootGameObjects())
            foreach (var item in root.GetComponentsInChildren<Transform>())
            {
                if ((item.position - origin).sqrMagnitude > 55f * 55f) continue;
                if (item.name is "Dr. Voss Research Base" or "Base_Wall_Dr_Voss") return;
            }

            var prefab = Resources.Load<GameObject>("WorldAdditions/dr-voss-base-mission02");
            if (!prefab) return;
            var site = Instantiate(prefab, origin, Quaternion.identity);
            site.name = "Dr. Voss Research Base";
            SceneManager.MoveGameObjectToScene(site, mars);
            var door = site.transform.Find("Pressure door");
            if (door && !door.TryGetComponent<FAHModularSlidingDoor>(out _))
            {
                bool wasActive = door.gameObject.activeSelf;
                door.gameObject.SetActive(false);
                var sliding = door.gameObject.AddComponent<FAHModularSlidingDoor>();
                sliding.leftPanel = door.Find("Left pressure leaf");
                sliding.rightPanel = door.Find("Right pressure leaf");
                sliding.slideDistance = 1.48f;
                sliding.speed = 3.8f;
                sliding.triggerDistance = 4.1f;
                sliding.holdTime = 2.2f;
                door.gameObject.SetActive(wasActive);
            }
            Physics.SyncTransforms();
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
