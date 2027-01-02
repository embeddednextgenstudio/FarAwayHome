using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Security.Cryptography;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FarAwayHome.Gameplay
{
    [DefaultExecutionOrder(800)]
    public sealed partial class FreeRoamSession : MonoBehaviour
    {
        [Serializable] public struct WeaponEntry { public string Id; public WeaponController Prefab; }
        [Serializable] sealed class WeaponState { public string id; public float ammo; public int reserve; }
        [Serializable] sealed class WorldPosition { public string id; public Vector3 position; public Quaternion rotation; }
        [Serializable] sealed class AllyState { public string id; public Vector3 position; public float health; public float stamina; }
        [Serializable] public sealed class ShipState
        {
            public bool aboard, inOrbit, secondPort;
            public string plottedLanding, portId;
            public Vector3 position;
            public Quaternion rotation;
        }
        public static event Func<ShipState> CaptureShip;
        public static event Action<ShipState> RestoreShip;
        [Serializable] sealed class Snapshot
        {
            public int version = 2;
            public CampaignState campaign;
            public ExpeditionSnapshot expedition;
            public bool campaignOnly;
            public float secondsPlayed;
            public string location, previewJpeg;
            public ShipState ship;
            public Vector3 position;
            public Quaternion rotation;
            public float health, stamina, maxStamina;
            public int equipped = -1;
            public int campaignCheckpoint, orbitalPrisonCheckpoint, orbitalPrisonRecruits;
            public MoonMission.Checkpoint moon;
            public bool jetpack, recovery, scaledAtlantis, relocatedAtlantis;
            public FreeRoamEconomy.State economy;
            public ShipPosterCollection.State posters;
            public List<WeaponState> weapons = new();
            public List<WorldPosition> vehicles = new();
            public List<AllyState> allies = new();
            public List<string> collected = new();
        }

        public PlayerCharacterController Player;
        public Transform ClinicBed;
        public WeaponEntry[] WeaponCatalog = Array.Empty<WeaponEntry>();
        public const string DefaultSaveKey = "FarAwayHome.FreeRoam.v1";
        public string SaveKey = DefaultSaveKey;
        internal int CampaignCheckpoint { get; set; }
        internal PenalColonyCampaign Campaign { get; set; }
        public bool OpeningInProgress => homecomingRun && TryGetComponent<MarsInvasion>(out var invasion) && invasion.OpeningActive;
        readonly Dictionary<string, Pickup> pickups = new();
        readonly Dictionary<MainHubFemaleSoldierCompanion,float> recoveryTimes = new();
        readonly Dictionary<string,Transform> vehicles = new();
        PlayerWeaponsManager weapons;
        NeonMoonBedroom playerBedroom;
        Health health;
        bool ready, resetting, confirmReset, saveReadOnly, homecomingRun;
        public enum MissionChapter { FullMission, StreetBattle, BreachGates, Airstrip, Orbit, Carrier, Recovery, Epilogue, ShadowsOfEarth }

        static bool homecomingRequested, reopenChapters;
        static MissionChapter chapterRequested;
        internal static bool InvasionLaunchRequested => homecomingRequested;
        internal static bool ShadowsLaunchRequested => homecomingRequested && chapterRequested == MissionChapter.ShadowsOfEarth;
        public static bool InNewEden => MarsInvasion.OnShadowsEarth;
        public static bool HideMeridianWayfinding => MarsInvasion.ShadowsOutsideMeridian;
        public static bool HasShadowsCheckpoint => Progress.hasShadows;

        public static void ResetShadowsCheckpoint()
        {
            Progress.hasShadows = Progress.evidence = false;
            Progress.shadowsStage = 0;
            PersistCampaign();
        }

        internal static void ReturnToMissionMenu()
        {
            Time.timeScale = 1f;
            SceneManager.LoadSceneAsync("IntroMenu");
        }

        public static void RequestHomecoming(bool selected, MissionChapter chapter = MissionChapter.FullMission)
        {
            if (selected) InvasionGraphicsBudget.PrepareLaunch(chapter == MissionChapter.ShadowsOfEarth);
            homecomingRequested = selected;
            chapterRequested = selected ? chapter : MissionChapter.FullMission;
        }

        public static bool ConsumeChapterMenuRequest()
        {
            bool requested = reopenChapters;
            reopenChapters = false;
            return requested;
        }

        internal static void ReturnToChapterMenu()
        {
            reopenChapters = true;
            Time.timeScale = 1f;
            UnityEngine.SceneManagement.SceneManager.LoadScene("IntroMenu");
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ClearLaunchRequest()
        {
            progressLoaded = false;
            progress = default;
            carrierPreviewRequested = false;
            requestedPrisonCheckpoint = 0;
            requestedPrisonRecruits = 0;
            moonRequested = false;
            RequestHomecoming(false);
            reopenChapters = false;
        }
        const float SaveInterval=90f;
        float playTime, nextPreview;
        string lastPreview;
        System.Threading.Tasks.Task pendingWrite;
        float nextSave, nextAllyCheck, returnAt = -1f, messageUntil;
        string message;

        void Awake() => EventManager.AddListener<PlayerDeathEvent>(OnPlayerDefeated);
        void OnDestroy()
        {
            if (ActiveSession == this) ActiveSession = null;
            FlushPending();
            foreach(var image in slotImages) if(image) Destroy(image);
            EventManager.RemoveListener<PlayerDeathEvent>(OnPlayerDefeated);
        }

        void Start()
        {
            if (gameObject.scene.name == "Main_Scene" && carrierPreviewRequested)
            {
                carrierPreviewRequested = false;
                saveReadOnly = IsCarrierPreview = true;
                if (Player) StartCoroutine(LoadCarrierCutscenePreview());
                return;
            }
            if (!Player || !ClinicBed) return;
            bool shadowsRun = gameObject.scene.name == "Main_Scene" && !Campaign && ShadowsLaunchRequested;
            var armory = CityWeaponCatalog.Current;
            if (armory) WeaponCatalog = new List<WeaponEntry>(armory.Weapons).ToArray();
            InitializeMoonWeapon();
            if (TryGetComponent<FreeRoamEconomy>(out var economy))
                economy.InitializeStartingBalance();
            health = Player.GetComponent<Health>();
            weapons = Player.GetComponent<PlayerWeaponsManager>();
            if (gameObject.scene.name == "Main_Scene")
            {
                VehicleTeamTravel.ParkSoloFleet();
                if (!shadowsRun) AtlantisApartment.InstallExistingHomes(this);
            }
            foreach (var pickup in FindObjectsByType<Pickup>(FindObjectsInactive.Include))
                if (pickup.gameObject.scene == gameObject.scene) pickups[SceneKey(pickup.transform)] = pickup;
            foreach (var car in FindObjectsByType<FAHPhoenixGTController>()) AddVehicle(car.transform);
            foreach (var bike in FindObjectsByType<FAHHoverbike>()) AddVehicle(bike.transform);
            foreach (var rover in FindObjectsByType<MarsTwoSeatRover>()) AddVehicle(rover.transform);
            MissionChapter chapter = MissionChapter.FullMission;
            if (gameObject.scene.name == "Main_Scene")
            {
                homecomingRun = homecomingRequested && !Campaign;
                if (homecomingRun) chapter = chapterRequested;
                RequestHomecoming(false);
                if (!shadowsRun) InstallCombatPickups();
            }

            if (homecomingRun)
            {
                saveReadOnly = true;
                try { BuildExpedition(ReadSource(SaveKey, out _)?.expedition); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or InvalidDataException)
                { Debug.LogWarning("Cannot read expedition: " + ex.Message); }
                StartHomecoming(chapter);
            }
            else
            {
                RestoreSaved();
                if (!Campaign && gameObject.scene.name == "Main_Scene")
                {
                    foreach (var mission in FindObjectsByType<HomecomingMission>())
                        if (mission.gameObject.scene == gameObject.scene) mission.enabled = false;
                    foreach (var waypoint in FindObjectsByType<HomecomingWaypointHUD>())
                        if (waypoint.gameObject.scene == gameObject.scene) waypoint.enabled = false;
                    MainHubGuard.Populate(this);
                    MarsInvasion.Install(this);
                }
            }
            if (gameObject.scene.name == "Main_Scene")
            {
                if (!shadowsRun)
                {
                    CitySecurityPatrol.Install(this);
                    CityDistrictAmenities.Install(this);
                    FAHMegaHighway.Install(this);
                    if (!homecomingRun && !Campaign && Player.TryGetComponent<Jetpack>(out var flightPack))
                        flightPack.TryUnlock();
                    playerBedroom = NeonMoonBedroom.Install(this);
                }
                SquadEquipment.Install(this,Player);
                MarsScore.Install(this);
            }
            if (gameObject.scene.name == "Main_Scene" && !Campaign) ActiveSession = this;
            ready = true;
            nextSave = Time.unscaledTime + SaveInterval;
            if (requestedPrisonCheckpoint > 0 && gameObject.scene.name == "Main_Scene" && !homecomingRun && !Campaign)
            {
                int prisonCheckpoint = requestedPrisonCheckpoint;
                int recruitedGuards = requestedPrisonRecruits;
                requestedPrisonCheckpoint = 0;
                requestedPrisonRecruits = 0;
                StartCoroutine(LoadOrbitalPrison(prisonCheckpoint, recruitedGuards));
            }
            else if (!homecomingRun && !Campaign && gameObject.scene.name == "Main_Scene") RestoreMoonMission();
        }

        void StartHomecoming(MissionChapter chapter)
        {
            PhotoMode.CloseForCinematic();
            foreach (var mission in FindObjectsByType<HomecomingMission>(FindObjectsInactive.Include))
            {
                if (mission.gameObject.scene != gameObject.scene) continue;
                if (chapter != MissionChapter.FullMission) mission.GrantRewardsOnCompletion = false;
                if (!MarsInvasion.Install(this, mission, ActivateMission, chapter))
                {
                    MissionOneLoading.Close();
                    ActivateMission();
                }
                return;

                void ActivateMission()
                {
                    if (!mission) return;
                    mission.Player = Player.transform;
                    mission.gameObject.SetActive(true);
                    mission.enabled = true;
                    if (mission.TryGetComponent<HomecomingWaypointHUD>(out var waypoint))
                        waypoint.enabled = true;
                }
            }
            MissionOneLoading.Close();
            Debug.LogError("Homecoming was selected, but the scene has no Homecoming mission.", this);
        }

        void InstallCombatPickups()
        {
            Physics.SyncTransforms();
            var helix = CombatPickupTruck.Spawn(this, "Helix combat pickup", new Vector3(83f, -11.73f, -141f), 90f);
            if (helix) AddVehicle(helix.transform);
            var meridian = CombatPickupTruck.Spawn(this, "Meridian combat pickup", new Vector3(1017f, -5.83f, -68f), 90f);
            if (meridian) AddVehicle(meridian.transform);
        }

        void AddVehicle(Transform vehicle)
        {
            string key = vehicle.name == CityVehicleShuttle.PlayerCraftName ? CityVehicleShuttle.PlayerCraftName : SceneKey(vehicle);
            vehicles[key] = vehicle;
        }

        static string SceneKey(Transform item)
        {
            string key = item.name + "#" + item.GetSiblingIndex();
            for (item = item.parent; item; item = item.parent)
                key = item.name + "#" + item.GetSiblingIndex() + "/" + key;
            return key;
        }

        void Update()
        {
            if (!ready || resetting) return;
            if (FieldTerminal.Instance) FieldTerminal.Instance.UpdateMountedMap();
            playTime+=Time.deltaTime;
            PresentExpedition();
            if (pendingWrite?.IsCompleted==true) FlushPending();
            if (Time.unscaledTime>=nextPreview && !FieldTerminal.CapturesInput && !MoonMission.CapturesInput && CanManageSaves)
            {
                nextPreview=Time.unscaledTime+60;
                StartCoroutine(CapturePreview());
            }
            float now = Time.unscaledTime;
            if (returnAt >= 0f && now >= returnAt) RecoverPlayer();
            if (now >= nextAllyCheck)
            {
                nextAllyCheck = now + .8f;
                CheckAllies(now);
            }
            if (now >= nextSave)
            {
                nextSave = now + SaveInterval;
                WriteProgress(true);
            }
        }

        void OnPlayerDefeated(PlayerDeathEvent evt)
        {
            if (!ready || resetting || returnAt >= 0f || PrisonMission) return;
            returnAt = Time.unscaledTime + 1.4f;
            Notify(MoonMission ? "Recovering at the lunar mission checkpoint…" : OpeningInProgress ? (InNewEden ? "Recovering at the New Eden checkpoint…" : "Recovering at the mission checkpoint…")
                : "Recovering at the clinic…");
            Save();
        }

        void RecoverPlayer()
        {
            returnAt = -1f;
            MeridianTrafficCar.ReleaseActiveTrafficCar();
            foreach (var car in FindObjectsByType<FAHPhoenixGTController>()) if (car.IsDriving) car.Exit();
            foreach (var bike in FindObjectsByType<FAHHoverbike>()) if (bike.IsDriving) bike.Exit();
            foreach (var rover in FindObjectsByType<MarsTwoSeatRover>()) if (rover.IsDriving) rover.Exit();
            Player.GetComponent<PlayerCompanionActivities>()?.EndForRecovery();
            foreach(var arcade in FindObjectsByType<HomeArcade>()) arcade.End();
            foreach(var venue in FindObjectsByType<LeisureVenue>()) venue.End();
            var checkpoint = Vector3.zero;
            var facing = Quaternion.identity;
            bool returnedToMeridian = homecomingRun && TryGetComponent<MarsInvasion>(out var invasion) &&
                invasion.TryGetOpeningCheckpoint(out checkpoint, out facing);
            if (Campaign && Campaign.InPrison) Campaign.ResetAtCheckpoint();
            else if (MoonMission) MoonMission.RetryCheckpoint();
            else if (returnedToMeridian) MovePlayer(checkpoint, facing);
            else MovePlayer(ClinicBed.position,ClinicBed.rotation);
            Player.RestoreFreeRoamVitals(health.MaxHealth,Player.MaxStamina,Player.MaxStamina);
            if (weapons)
            {
                if (Player.WeaponBeforeDefeat >= 0 && weapons.GetWeaponAtSlotIndex(Player.WeaponBeforeDefeat))
                    weapons.SwitchToWeaponIndex(Player.WeaponBeforeDefeat,true);
                else if (weapons.GetActiveWeapon() == null) weapons.SwitchWeapon(true);
            }
            var economy=GetComponent<FreeRoamEconomy>();
            if(economy) economy.Data.hunger=Mathf.Max(50f,economy.Data.hunger);
            Notify(MoonMission ? "Recovered at the Ghosts of the Moon checkpoint." : returnedToMeridian ? (InNewEden ? "Recovered at the New Eden checkpoint." : "Recovered at the mission checkpoint.")
                : "You woke up at the clinic.");
            Save();
        }

        void CheckAllies(float now)
        {
            foreach (var ally in FindObjectsByType<MainHubFemaleSoldierCompanion>())
            {
                if (!ally.TryGetComponent<CompanionBedSleep>(out var activity) ||
                    !activity.isActiveAndEnabled || activity.IsSeparated || activity.VehicleSeated ||
                    !ally.TryGetComponent<Health>(out var vitals)) continue;
                if (vitals.CurrentHealth > 0f) { recoveryTimes.Remove(ally); continue; }
                if (!recoveryTimes.TryGetValue(ally,out float due))
                {
                    recoveryTimes[ally] = now + 12f;
                    Notify(activity.CompanionName + " is injured and needs time to recover.");
                    continue;
                }
                if (now < due) continue;
                recoveryTimes.Remove(ally);
                // Recovery must not silently warp a visible companion across the world.
                // Preserve their position, navigation attachment and current activity.
                vitals.Restore(Mathf.Max(1f,vitals.MaxHealth*.35f));
                ally.RestoreStamina(35f);
                Notify(activity.CompanionName + " has recovered enough to continue.");
                Save();
            }
        }

        void MovePlayer(Vector3 position, Quaternion rotation)
        {
            if (gameObject.scene.name == "Main_Scene" && OrbitalStationHub.Contains(position))
            {
                if (!OrbitalStationHub.Ensure()) position = ClinicBed.position;
            }
            else if (gameObject.scene.name == "Main_Scene" && SidonSurface.Contains(position))
            {
                if (!SidonSurface.Ensure()) position = ClinicBed.position;
            }
            else if (gameObject.scene.name == "Main_Scene" &&
                (AtlantisApartment.ContainsSuitePosition(position) || AtlantisFamilyTower.IsAtlantisUpperPosition(position)))
            {
                if (!AtlantisCityRuntime.EnsureApartment(position)) position = AtlantisCityRuntime.Arrival;
            }
            else if (AtlantisFamilyTower.Contains(position) && !AtlantisFamilyTower.EnsureAt(position))
                position=ClinicBed.position;
            else if (AtlantisCityRuntime.IsInSector(position)) AtlantisCityRuntime.EnsureReady();
            var controller = Player.GetComponent<CharacterController>();
            bool wasEnabled = controller && controller.enabled;
            if (controller) controller.enabled = false;
            Player.transform.SetPositionAndRotation(position,rotation);
            if (controller) controller.enabled = wasEnabled;
        }

        internal void TravelOnMars(Vector3 arrival) => TravelOnMars(arrival, Player.transform.rotation);

        internal void TravelOnMars(Vector3 arrival, Quaternion rotation)
        {
            var departure = Player.transform.position;
            MovePlayer(arrival, rotation);
            Player.CharacterVelocity = Vector3.zero;
            Physics.SyncTransforms();
            BringMaxime(departure);
        }

        internal static bool IsMaxime(MainHubFemaleSoldierCompanion ally, CompanionBedSleep activity) =>
            string.Equals(activity.CompanionName, "Maxime", StringComparison.OrdinalIgnoreCase) ||
            ally.name.StartsWith("MainHub_FemaleSoldier_Companion", StringComparison.OrdinalIgnoreCase);

        void BringMaxime(Vector3 departure)
        {
            var arrival = Player.transform.position;
            if ((arrival - departure).sqrMagnitude < 64f) return;

            MainHubFemaleSoldierCompanion nearest = null;
            float distance = float.PositiveInfinity;
            foreach (var ally in FindObjectsByType<MainHubFemaleSoldierCompanion>())
            {
                if (!ally.isActiveAndEnabled || !ally.TryGetComponent<CompanionBedSleep>(out var activity) ||
                    !IsMaxime(ally, activity) || activity.IsSeparated || activity.VehicleSeated || MarsInvasion.IsCarrierResident(activity) ||
                    !ally.TryGetComponent<Health>(out var hp) || hp.CurrentHealth <= 0f) continue;
                float squared = (ally.transform.position - departure).sqrMagnitude;
                if (squared >= distance) continue;
                distance = squared;
                nearest = ally;
            }
            if (!nearest) return;

            var facing = Quaternion.Euler(0f, Player.transform.eulerAngles.y, 0f);
            var offsets = new[] { new Vector3(1.7f, 0f, -1.6f), new Vector3(-1.7f, 0f, -1.6f),
                new Vector3(1.7f, 0f, 1.6f), new Vector3(-1.7f, 0f, 1.6f) };
            foreach (var offset in offsets)
            {
                var point = arrival + facing * offset;
                if (!Physics.Raycast(point + Vector3.up * .9f, Vector3.down, out var floor, 2.4f,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || floor.normal.y < .65f) continue;
                var feet = floor.point + Vector3.up * .04f;
                if (Physics.CheckCapsule(feet + Vector3.up * .4f, feet + Vector3.up * 1.4f, .32f,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                nearest.ArriveWithPlayer(feet, facing);
                break;
            }
        }

        public void SaveNow() => Save();
#if UNITY_EDITOR
        public void SuspendAutosaveForVerification() => saveReadOnly=true;
#endif

        // Keep each existing mode/key isolated, including custom campaign keys.
        string SavePath => SavePathFor(SaveKey);

        static string SavePathFor(string key)
        {
            using var hash = SHA256.Create();
            string id = BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(key))).Replace("-", "");
            return Path.Combine(Application.persistentDataPath, "Saves", id + ".json");
        }

        // A standalone scene may borrow the player’s saved arsenal without loading or modifying the world.
        internal static bool RestorePreviewWeapons(PlayerWeaponsManager manager)
        {
            if (!manager || !CityWeaponCatalog.Current) return false;
            Snapshot saved = null;
            string path = SavePathFor(DefaultSaveKey);
            try
            {
                if (File.Exists(path)) TryDecode(File.ReadAllText(path), out saved);
                if (saved == null && File.Exists(path + ".bak")) TryDecode(File.ReadAllText(path + ".bak"), out saved);
                if (saved == null) TryDecode(PlayerPrefs.GetString(DefaultSaveKey, string.Empty), out saved);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is NotSupportedException)
            {
                Debug.LogWarning("Preview inventory could not be read: " + ex.Message);
            }

            var catalog = CityWeaponCatalog.Current.Weapons;
            if (saved?.weapons == null || catalog == null) return false;
            var equipped = default(WeaponController);
            bool restored = false;
            for (int i = 0; i < saved.weapons.Count; i++)
            {
                var item = saved.weapons[i];
                if (item == null || string.IsNullOrEmpty(item.id)) continue;
                WeaponController prefab = null;
                foreach (var entry in catalog)
                    if (entry.Id == item.id) { prefab = entry.Prefab; break; }
                if (!prefab) continue;
                var instance = manager.HasWeapon(prefab);
                if (!instance && manager.AddWeapon(prefab)) instance = manager.HasWeapon(prefab);
                if (!instance) continue;
                instance.RestoreAmmo(item.ammo, item.reserve);
                if (!equipped || i == saved.equipped) equipped = instance;
                restored = true;
            }
            if (equipped)
                for (int i = 0; i < 9; i++)
                    if (manager.GetWeaponAtSlotIndex(i) == equipped) { manager.SwitchToWeaponIndex(i, true); break; }
            return restored;
        }

        bool recoveredBackup;

        [Serializable]
        internal struct CampaignState
        {
            public bool invasion, prison, moon, hellraizer, naomiCrew;
            public bool vossBriefed, suiteSeen, moonLead, evidence, hasShadows;
            public int shadowsStage;
        }

        static CampaignState progress;
        static bool progressLoaded;
        internal static ref CampaignState Progress
        {
            get
            {
                // IntroMenu and chapter replays can run before a free-roam session exists.
                if (!progressLoaded)
                {
                    progressLoaded = true;
                    try { progress = ReadCampaignSource(out _).campaign; }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or InvalidDataException)
                    { Debug.LogWarning("Cannot read campaign progress. " + ex.Message); }
                }
                return ref progress;
            }
        }

        static readonly string[] LegacyKeys = {
            HomecomingMission.RewardKey, OrbitalPrisonCompleteKey, MoonCompleteKey, HellraizerKey,
            CarrierCrewContact.NaomiKey, CarrierSuiteConversation.BriefingKey, CarrierSuiteConversation.SeenKey,
            MarsInvasion.ShadowsCompleteKey, MarsInvasion.ShadowsEvidenceKey, MarsInvasion.ShadowsCheckpointKey
        };

        static void ForgetLegacyProgress()
        {
            bool changed = false;
            foreach (string key in LegacyKeys)
                if (PlayerPrefs.HasKey(key)) { PlayerPrefs.DeleteKey(key); changed = true; }
            if (changed) PlayerPrefs.Save();
        }

        static CampaignState LegacyProgress()
        {
            bool Flag(string key) => PlayerPrefs.GetInt(key) == 1;
            return new CampaignState {
                invasion = Flag(HomecomingMission.RewardKey), prison = Flag(OrbitalPrisonCompleteKey),
                moon = Flag(MoonCompleteKey), hellraizer = Flag(HellraizerKey),
                naomiCrew = Flag(CarrierCrewContact.NaomiKey), vossBriefed = Flag(CarrierSuiteConversation.BriefingKey),
                suiteSeen = Flag(CarrierSuiteConversation.SeenKey), moonLead = Flag(MarsInvasion.ShadowsCompleteKey),
                evidence = Flag(MarsInvasion.ShadowsEvidenceKey), hasShadows = PlayerPrefs.HasKey(MarsInvasion.ShadowsCheckpointKey),
                shadowsStage = PlayerPrefs.GetInt(MarsInvasion.ShadowsCheckpointKey)
            };
        }

        // Only the active legacy save owns the old global flags. Older slots can
        // establish prerequisites from their own checkpoints, never from another slot.
        static void UpgradeCampaign(Snapshot saved, CampaignState legacy)
        {
            if (saved.version != 1) return;
            legacy.hellraizer |= saved.moon?.giftReceived == true || saved.weapons?.Exists(w => w != null && w.id == HellraizerId) == true;
            legacy.prison |= saved.moon?.IsAccepted == true || legacy.hellraizer || legacy.moon;
            legacy.invasion |= saved.orbitalPrisonCheckpoint > 0 || legacy.prison;
            saved.campaign = legacy;
            saved.version = 2;
        }

        static Snapshot ReadSource(string key, out bool recovered)
        {
            return ReadSourceAt(SavePathFor(key), () => PlayerPrefs.GetString(key, ""), out recovered);
        }

        static Snapshot ReadSourceAt(string path, Func<string> legacy, out bool recovered)
        {
            recovered = false;
            Snapshot saved;
            if (File.Exists(path) && TryDecode(File.ReadAllText(path), out saved)) { }
            else if (File.Exists(path + ".bak") && TryDecode(File.ReadAllText(path + ".bak"), out saved))
                recovered = true;
            else if (File.Exists(path) || File.Exists(path + ".bak"))
                throw new InvalidDataException("No readable campaign save.");
            else
            {
                string raw = legacy();
                if (string.IsNullOrEmpty(raw)) return null;
                else if (!TryDecode(raw, out saved)) throw new InvalidDataException("Unreadable legacy save.");
            }
            return saved;
        }

        static Snapshot ReadCampaignSource(out bool recovered)
        {
            var saved = ReadSource(DefaultSaveKey, out recovered) ?? new Snapshot { version = 1, campaignOnly = true };
            if (saved.version == 1) UpgradeCampaign(saved, LegacyProgress());
            return saved;
        }

        // Standalone chapters suppress ordinary world saves. Keep their rewards
        // without replacing the player's free-roam position, inventory or vitals.
        internal static void PersistCampaign()
        {
#if UNITY_EDITOR
            if (UnityEditor.SessionState.GetBool("FAH.Mission3.QA.Running", false) ||
                UnityEditor.SessionState.GetBool("FAH.CompanionRepair.Verification", false)) return;
#endif
            try
            {
                var session = FindAnyObjectByType<FreeRoamSession>();
                if (session && session.SaveKey == DefaultSaveKey) session.FlushPending();
                var saved = ReadCampaignSource(out bool recovered);
                saved.campaign = Progress;
                if (session && session.SaveKey == DefaultSaveKey && session.expeditionLoaded)
                    saved.expedition = session.Build.Data;
                WriteSnapshot(SavePathFor(DefaultSaveKey), JsonUtility.ToJson(saved), recovered);
                ForgetLegacyProgress();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or InvalidDataException)
            { Debug.LogWarning("Campaign progress could not be saved. " + ex.Message); }
        }

        static bool TryDecode(string raw, out Snapshot snapshot)
        {
            snapshot = null;
            if (string.IsNullOrWhiteSpace(raw)) return false;
            try { snapshot = JsonUtility.FromJson<Snapshot>(raw); }
            catch (ArgumentException) { return false; }
            if (snapshot == null || snapshot.version is not (1 or 2)) return false;
            if (snapshot.version == 2 && snapshot.campaignOnly) return true;
            snapshot.moon = MoonMission.Checkpoint.Restore(snapshot.moon, snapshot.position, snapshot.rotation);
            return
                Finite(snapshot.position.x) && Finite(snapshot.position.y) && Finite(snapshot.position.z) &&
                Finite(snapshot.rotation.x) && Finite(snapshot.rotation.y) &&
                Finite(snapshot.rotation.z) && Finite(snapshot.rotation.w) &&
                Quaternion.Dot(snapshot.rotation, snapshot.rotation) > .5f &&
                Finite(snapshot.health) && Finite(snapshot.stamina) && Finite(snapshot.maxStamina) &&
                snapshot.maxStamina > 0f;
        }

        static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        static void WriteSnapshot(string path, string raw, bool preserveBackup = false)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + ".tmp";
            using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                byte[] bytes = Encoding.UTF8.GetBytes(raw);
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(true);
            }
            if (File.Exists(path))
            {
                // Do not rotate a corrupt primary over the last good backup.
                bool validPrimary = !preserveBackup && TryDecode(File.ReadAllText(path), out _);
                File.Replace(temp, path, validPrimary ? path + ".bak" : null);
            }
            else File.Move(temp, path);
        }

#if UNITY_EDITOR
        public static void CheckSaveCompatibility()
        {
            // Fixed scratch location, independent of all player keys and save slots.
            string path=Path.Combine("Temp","FAH-AAAPass","roundtrip.json");
            var snapshot=new Snapshot { version=1, rotation=Quaternion.identity, health=400,maxStamina=100 };
            var legacy=JsonUtility.ToJson(snapshot);
            if(!TryDecode(legacy,out var decoded) || decoded.moon!=null) throw new InvalidDataException("Free roam decode");
            var initial = new Expedition(decoded.expedition);
            if (initial.Rank != 1 || !initial.Award(Milestone.Invasion,0) || !initial.Buy(1,1,()=>true))
                throw new InvalidDataException("Expedition migration");
            decoded.expedition = initial.Data;
            if (!TryDecode(JsonUtility.ToJson(decoded),out var slot)) throw new InvalidDataException("Expedition slot");
            var resumed = new Expedition(slot.expedition);
            if (resumed.Award(Milestone.Invasion,1) || resumed.Data.xp != 500 || !resumed.Has(1,1) || resumed.Has(0,1))
                throw new InvalidDataException("Expedition round trip");
            var completed = new CampaignState { invasion=true, prison=true, moon=true, hellraizer=true,
                naomiCrew=true, vossBriefed=true, suiteSeen=true, hasShadows=true, shadowsStage=4, evidence=true, moonLead=true };
            UpgradeCampaign(decoded, completed);
            if (!TryDecode(JsonUtility.ToJson(decoded),out var late) || !completed.Equals(late.campaign))
                throw new InvalidDataException("Campaign flags round trip");
            UpgradeCampaign(snapshot, default);
            if (!TryDecode(JsonUtility.ToJson(snapshot),out var early)) throw new InvalidDataException("Early slot");
            UpgradeCampaign(early, completed);
            if (!early.campaign.Equals(default(CampaignState))) throw new InvalidDataException("Early slot inherited progress");
            var original = progress;
            bool loaded = progressLoaded;
            try
            {
                progressLoaded = true;
                progress = late.campaign;
                if (!MissionTwoUnlocked || !MissionThreeUnlocked || !MissionThreeComplete)
                    throw new InvalidDataException("Completed campaign locked");
                progress = early.campaign;
                if (MissionTwoUnlocked || MissionThreeUnlocked || MissionThreeComplete || HomecomingMission.RewardsUnlocked)
                    throw new InvalidDataException("Later mission leaked into early slot");
            }
            finally { progress = original; progressLoaded = loaded; }
            WriteSnapshot(path,legacy,true);
            snapshot.moon=new MoonMission.Checkpoint {phase=MoonMission.Phase.MarketReturn,
                marsRotation=Quaternion.identity,ledgerReceived=true,giftReceived=true};
            snapshot.location="Moon"; snapshot.secondsPlayed=771;
            snapshot.expedition = resumed.Data;
            string market=JsonUtility.ToJson(snapshot);
            System.Threading.Tasks.Task.Run(()=>WriteSnapshot(path,market)).GetAwaiter().GetResult();
            if(File.ReadAllText(path+".bak")!=legacy || !TryDecode(File.ReadAllText(path),out decoded) ||
               decoded.secondsPlayed!=771 || decoded.location!="Moon" || decoded.moon?.phase!=MoonMission.Phase.MarketReturn)
                throw new InvalidDataException("Checkpoint round trip");
            File.WriteAllText(path,"{}");
            WriteSnapshot(path,market);
            if(File.ReadAllText(path+".bak")!=legacy || File.ReadAllText(path)!=market)
                throw new InvalidDataException("Backup preservation");

            string isolated = Path.Combine("Temp","FAH-AAAPass",Guid.NewGuid().ToString("N"));
            try
            {
                if (ReadSourceAt(isolated,()=>null,out _) != null ||
                    ReadSourceAt(isolated,()=>market,out _)?.moon?.IsAccepted != true)
                    throw new InvalidDataException("Empty or legacy checkpoint");
                File.WriteAllText(isolated+".bak",market);
                foreach (string primary in new string[] { null, "", "{", legacy })
                {
                    if (primary != null) File.WriteAllText(isolated,primary);
                    var read = ReadSourceAt(isolated,()=>null,out bool recovered);
                    if (recovered != (primary != legacy) || (read.moon?.IsAccepted == true) != recovered ||
                        (recovered && new Expedition(read.expedition).Points(1) != 1) ||
                        File.ReadAllText(isolated+".bak") != market ||
                        (primary == null ? File.Exists(isolated) : File.ReadAllText(isolated) != primary))
                        throw new InvalidDataException("Checkpoint recovery or read-only policy");
                }
                File.WriteAllText(isolated,"");
                File.WriteAllText(isolated+".bak","");
                bool rejected = false;
                try { ReadSourceAt(isolated,()=>market,out _); }
                catch (InvalidDataException) { rejected=true; }
                if (!rejected) throw new InvalidDataException("Invalid pair accepted");
            }
            finally
            {
                File.Delete(isolated);
                File.Delete(isolated+".bak");
            }
            Debug.Log("FAH isolated save compatibility and expedition checks passed.");
        }
#endif
        internal bool CanManageSaves => !GenesisLabMission.Active && ready && !resetting && !saveReadOnly && !homecomingRun && Player && !Player.IsDead;
        string SlotPath(int slot) => SavePath + ".slot" + slot;
        readonly Texture2D[] slotImages=new Texture2D[7];
        readonly string[] slotLabels=new string[7];
        readonly DateTime[] slotDates=new DateTime[7];
        internal Texture2D SlotImage(int slot)=>slotImages[slot];
        internal string SaveDescription(int slot)
        {
            try
            {
                string path = slot == 0 ? SavePath : slot == 6 ? SavePath + ".bak" : SlotPath(slot);
                var stamp=File.GetLastWriteTimeUtc(path);
                if(slotLabels[slot]!=null && stamp==slotDates[slot]) return slotLabels[slot];
                slotDates[slot]=stamp;
                if(slotImages[slot]) Destroy(slotImages[slot]);
                slotImages[slot]=null;
                if (!File.Exists(path)) return slotLabels[slot]="Empty";
                if (!TryDecode(File.ReadAllText(path), out var snapshot)) return slotLabels[slot]="Unreadable";
                if(!string.IsNullOrEmpty(snapshot.previewJpeg) && snapshot.previewJpeg.Length<65536)
                {
                    var image=new Texture2D(2,2);
                    try { if(image.LoadImage(Convert.FromBase64String(snapshot.previewJpeg))) slotImages[slot]=image; }
                    catch(FormatException) { }
                    if(!slotImages[slot]) Destroy(image);
                }
                string title=snapshot.campaignOnly ? "Campaign progress" : snapshot.moon!=null ? "Ghosts of the Moon / "+snapshot.moon.phase :
                    snapshot.orbitalPrisonCheckpoint==PrisonCarrierCheckpoint ? "Orbital Prison / Bridge" :
                    snapshot.orbitalPrisonCheckpoint==PrisonArrivalCheckpoint ? "Orbital Prison / Intake" : "Free roam";
                int minutes=(int)(snapshot.secondsPlayed/60);
                string duration=snapshot.secondsPlayed>0 ? $"{minutes/60}:{minutes%60:00}" : "—";
                return slotLabels[slot]=$"{title} · {snapshot.location} · {duration} · {stamp.ToLocalTime():MM-dd HH:mm}";
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is NotSupportedException)
            { return "Unavailable"; }
        }

        internal string ManualSave(int slot)
        {
            FlushPending();
            if (!CanManageSaves || slot < 0 || slot > 5) return "Saving unavailable in this mode.";
            try
            {
                string raw = JsonUtility.ToJson(Capture());
                if (!TryDecode(raw, out _)) return "Invalid snapshot; nothing changed.";
                WriteSnapshot(slot == 0 ? SavePath : SlotPath(slot), raw, slot == 0 && recoveredBackup);
                if (slot == 0) recoveredBackup = false;
                return "Game saved.";
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is NotSupportedException)
            { return "Save failed: " + ex.Message; }
        }

        internal string ManualLoad(int slot)
        {
            FlushPending();
            if (!CanManageSaves || slot < 0 || slot > 6) return "Loading unavailable in this mode.";
            try
            {
                string path = slot == 0 ? SavePath : slot == 6 ? SavePath + ".bak" : SlotPath(slot);
                if (!File.Exists(path) || !TryDecode(File.ReadAllText(path), out var snapshot))
                    return "No valid save in this slot.";
                UpgradeCampaign(snapshot, default);
                if (slot != 0) WriteSnapshot(SavePath, JsonUtility.ToJson(snapshot), slot == 6 || recoveredBackup);
                progress = snapshot.campaign;
                progressLoaded = true;
                resetting = true; // Prevent the outgoing scene from overwriting the selected save.
                requestedPrisonCheckpoint = snapshot.orbitalPrisonCheckpoint;
                requestedPrisonRecruits = snapshot.orbitalPrisonRecruits;
                Time.timeScale = 1f;
                SceneManager.LoadScene(gameObject.scene.name);
                return "Loading...";
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is NotSupportedException)
            { return "Load failed: " + ex.Message; }
        }

        void FlushPending()
        {
            var work=pendingWrite;
            pendingWrite=null;
            if(work==null) return;
            try { work.GetAwaiter().GetResult(); }
            catch(Exception error) { Debug.LogWarning("Autosave failed: "+error.Message); Notify("Save failed. Previous save retained."); }
        }

        System.Collections.IEnumerator CapturePreview()
        {
#if UNITY_EDITOR
            if (UnityEditor.SessionState.GetBool("FAH.CompanionRepair.Verification",false)) yield break;
#endif
            if(Application.isBatchMode || SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null) yield break;
            yield return new WaitForEndOfFrame();
            if(FieldTerminal.CapturesInput || MoonMission.CapturesInput || Screen.width<2 || Screen.height<2) yield break;
            var full=RenderTexture.GetTemporary(Screen.width,Screen.height,0);
            var scaled=RenderTexture.GetTemporary(160,90,0);
            var prior=RenderTexture.active;
            var preview=new Texture2D(160,90,TextureFormat.RGB24,false);
            try
            {
                ScreenCapture.CaptureScreenshotIntoRenderTexture(full);
                Graphics.Blit(full,scaled);
                RenderTexture.active=scaled;
                preview.ReadPixels(new Rect(0,0,160,90),0,0,false);
                lastPreview=Convert.ToBase64String(preview.EncodeToJPG(65));
            }
            finally
            {
                RenderTexture.active=prior;
                RenderTexture.ReleaseTemporary(scaled);RenderTexture.ReleaseTemporary(full);Destroy(preview);
            }
        }

        void Save() => WriteProgress(false);
        void WriteProgress(bool periodic)
        {
#if UNITY_EDITOR
            // Verification must block initialization/exit saves before the first editor update.
            if (UnityEditor.SessionState.GetBool("FAH.CompanionRepair.Verification", false)) return;
#endif
            if (GenesisLabMission.Active || !ready || resetting || saveReadOnly || !Player) return;
            try
            {
                string raw = JsonUtility.ToJson(Capture());
                if (!TryDecode(raw, out _)) throw new InvalidDataException("Invalid snapshot.");
                string path = SavePath;
                FlushPending();
                nextSave=Time.unscaledTime+SaveInterval;
                if(periodic && !recoveredBackup && Application.platform!=RuntimePlatform.WebGLPlayer)
                {
                    // Capture and JSON run on the game thread. Only immutable strings cross threads.
                    pendingWrite=System.Threading.Tasks.Task.Run(()=>WriteSnapshot(path,raw));
                    return;
                }
                WriteSnapshot(path, raw, recoveredBackup);
                recoveredBackup = false;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is NotSupportedException)
            {
                Debug.LogWarning("Save failed; previous progress retained: " + ex.Message, this);
                Notify("Save failed. Previous save retained.");
            }
        }

        Snapshot Capture()
        {
            var snapshot = new Snapshot
            {
                campaign = Progress, expedition = Build.Data,
                secondsPlayed=playTime, location=FAHFrameMeter.Zone, previewJpeg=lastPreview,
                position = Player.transform.position, rotation = Player.transform.rotation,
                campaignCheckpoint = CampaignCheckpoint, ship = CaptureShip?.Invoke(),
                health = health.CurrentHealth, stamina = Player.Stamina, maxStamina = Player.MaxStamina,
                recovery = Player.IsDead || returnAt >= 0f, equipped = weapons ? weapons.ActiveWeaponIndex : -1,
                scaledAtlantis = true,
                relocatedAtlantis = true,
                jetpack = Player.TryGetComponent<Jetpack>(out var jetpack) && jetpack.IsJetpackUnlocked
            };
            if (playerBedroom) playerBedroom.ExistingSaveLocation(ref snapshot.position, ref snapshot.rotation);
            Social.FamilyUnitInterior.ExistingSaveLocation(Player, ref snapshot.position, ref snapshot.rotation);
            MarsSandboard.SaveAnchor(ref snapshot.position, ref snapshot.rotation);
            if (MeridianTrafficCar.ActiveStolenVehicle is { } stolen && stolen)
            {
                snapshot.position = MountedVehicleCrew.GroundOutsideVehicle(stolen, stolen.TransformPoint(new Vector3(-2.2f,0,.2f)), Player.transform);
                snapshot.rotation = Quaternion.Euler(0f, stolen.eulerAngles.y, 0f);
            }
            if (Player.PickupSeat && Player.PickupSeat.GetComponentInParent<CombatPickupTruck>() is { } pickup)
                snapshot.position = pickup.PlayerExitPoint();
            else if (Player.PickupSeat && Player.PickupSeat.GetComponentInParent<MeridianStadium>() is { } stadium)
                snapshot.position = stadium.Aisle;
            if(TryGetComponent<FreeRoamEconomy>(out var economy)) snapshot.economy=economy.Data;
            if (Player.TryGetComponent<ShipPosterCollection>(out var posters)) snapshot.posters = posters.Data;
            if (snapshot.recovery) snapshot.equipped = Player.WeaponBeforeDefeat;
            bool savingDuringFlight = MarsInvasion.TryFlightSaveAnchor(out var flightReturn, out var flightFacing);
            if (savingDuringFlight)
            {
                snapshot.position = flightReturn;
                snapshot.rotation = flightFacing;
            }
            foreach (var item in vehicles)
            {
                if (!item.Value) continue;
                snapshot.vehicles.Add(new WorldPosition { id=item.Key, position=item.Value.position, rotation=item.Value.rotation });
                var v=item.Value;
                bool riding = v.TryGetComponent<FAHHoverbike>(out var bike) && bike.IsDriving ||
                    v.TryGetComponent<FAHPhoenixGTController>(out var car) && car.IsDriving ||
                    v.TryGetComponent<MarsTwoSeatRover>(out var rover) && rover.IsDriving;
                if (riding)
                {
                    snapshot.position = MountedVehicleCrew.GroundOutsideVehicle(v,v.TransformPoint(new Vector3(-2.8f,0f,0f)),Player.transform);
                    snapshot.rotation = Quaternion.Euler(0f,v.eulerAngles.y,0f);
                }
            }

            if (weapons)
            {
                int slot = 0;
                int original = snapshot.equipped;
                snapshot.equipped = -1;
                for (int i=0;i<9;i++)
                {
                    var weapon=weapons.GetWeaponAtSlotIndex(i);
                    if (!weapon) continue;
                    var entry=Array.Find(WeaponCatalog,x=>x.Prefab && x.Prefab.gameObject==weapon.SourcePrefab);
                    if (string.IsNullOrEmpty(entry.Id)) continue;
                    if (i==original) snapshot.equipped=slot;
                    snapshot.weapons.Add(new WeaponState { id=entry.Id,ammo=weapon.SavedAmmo,reserve=weapon.SavedReserve });
                    slot++;
                }
            }

            foreach(var entry in pickups) if(!entry.Value) snapshot.collected.Add(entry.Key);
            foreach(var ally in FindObjectsByType<MainHubFemaleSoldierCompanion>())
                if(ally.TryGetComponent<CompanionBedSleep>(out var activity) && (activity.HasCommandFocus || AtlantisApartment.IsVisiting(activity) || MarsInvasion.TryCarrierCrewSavePosition(ally, out _)) &&
                    !activity.VehicleSeated && !activity.IsSeparated && ally.TryGetComponent<Health>(out var hp))
                    snapshot.allies.Add(new AllyState { id=ally.name,position=MarsInvasion.TryCarrierCrewSavePosition(ally, out var crewPosition) ? crewPosition :
                        savingDuringFlight && IsMaxime(ally, activity) &&
                        (ally.transform.position - Player.transform.position).sqrMagnitude < 2500f
                        ? flightReturn + flightFacing * new Vector3(1.7f, 0f, -1.6f)
                        : AtlantisApartment.RegularPosition(activity),
                        health=hp.CurrentHealth,stamina=ally.Stamina });
            if (PrisonMission)
            {
                snapshot.orbitalPrisonCheckpoint = PrisonMission.OnRescueCarrier ? PrisonCarrierCheckpoint : PrisonArrivalCheckpoint;
                if (PrisonMission.OnRescueCarrier) snapshot.orbitalPrisonRecruits = PrisonMission.RecruitedGuardMask;
                snapshot.position = prisonReturnPosition;
                snapshot.rotation = prisonReturnRotation;
                snapshot.ship = null;
                // The checkpoint restarts the encounter instead of saving a defeat halfway through it.
                snapshot.recovery = false;
                if (Player.IsDead) snapshot.health = health.MaxHealth;
            }
            if (moonCheckpoint?.IsAccepted == true && !PrisonMission && (!MoonMission || !MoonMission.SavedCheckpoint.IsAccepted))
                snapshot.moon = moonCheckpoint;
            if (MoonMission && MoonMission.SavedCheckpoint?.IsAccepted == true)
            {
                snapshot.moon = MoonMission.SavedCheckpoint;
                snapshot.position = MoonMission.ReturnPosition;
                snapshot.rotation = MoonMission.ReturnRotation;
                snapshot.ship = null;
                snapshot.recovery = false;
                if (Player.IsDead) snapshot.health = health.MaxHealth;
            }
            return snapshot;
        }

        void RestoreSaved()
        {
#if UNITY_EDITOR
            // The mission integration runner uses an isolated campaign start. It must not
            // resume a real player's saved lunar checkpoint while testing the prison handoff.
            if (UnityEditor.SessionState.GetBool("FAH.Mission3.QA.Running", false) &&
                !UnityEditor.SessionState.GetBool("FAH.Mission3.QA.Running.menu", false)) return;
#endif
            Snapshot saved = null;
            try
            {
                saved = ReadSource(SaveKey, out recoveredBackup);
                BuildExpedition(saved?.expedition);
                if (recoveredBackup) Notify("Recovered previous save backup.");
                if (saved == null)
                {
                    if (SaveKey == DefaultSaveKey)
                    {
                        progress = LegacyProgress();
                        progressLoaded = true;
                        if (Array.Exists(LegacyKeys, PlayerPrefs.HasKey)) PersistCampaign();
                    }
                    return;
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or InvalidDataException)
            {
                Debug.LogWarning("Save read failed: " + ex.Message, this);
                saved = null;
            }
            if (saved == null)
            {
                Notify("Save unreadable. Autosave disabled to protect progress.");
                saveReadOnly = true;
                return;
            }
            if (SaveKey == DefaultSaveKey)
            {
                bool migrate = saved.version == 1;
                if (migrate) UpgradeCampaign(saved, LegacyProgress());
                progress = saved.campaign;
                progressLoaded = true;
                if (migrate) PersistCampaign();
                else ForgetLegacyProgress();
            }
            if (saved.campaignOnly) return;
            // JsonUtility can produce null collections from older or partially written saves.
            // Avoid crashing halfway through restoring a valid player snapshot.
            playTime=Mathf.Max(0,saved.secondsPlayed);
            saved.weapons ??= new List<WeaponState>();
            saved.vehicles ??= new List<WorldPosition>();
            saved.allies ??= new List<AllyState>();
            saved.collected ??= new List<string>();
            bool upgradeAtlantis = !saved.relocatedAtlantis && gameObject.scene.name == "Main_Scene";
            Vector3 RestorePosition(Vector3 position) => upgradeAtlantis
                ? AtlantisCityRuntime.UpgradeSavedPosition(position, saved.scaledAtlantis)
                : position;

            CampaignCheckpoint = saved.campaignCheckpoint;
            moonCheckpoint = MoonMission.Checkpoint.Restore(saved.moon, saved.position, saved.rotation);
            var armory = CityWeaponCatalog.Current;
            if (armory && saved.economy?.inventory != null)
                saved.economy.inventory.RemoveAll(item => item == null || armory.IsRetired(item.Item));
            if(TryGetComponent<FreeRoamEconomy>(out var economy)) economy.Restore(saved.economy);
            if (saved.posters != null || Player.GetComponent<ShipPosterCollection>())
                ShipPosterCollection.Ensure(Player, this).Restore(saved.posters);
            MarsInvasion.RestoreCarrierResidence();
            foreach(var item in saved.vehicles)
                if(vehicles.TryGetValue(item.id,out var vehicle))
                {
                    var position = RestorePosition(item.position);
                    vehicle.SetPositionAndRotation(position,item.rotation);
                    if(vehicle.TryGetComponent<Rigidbody>(out var body))
                    {
                        body.position=position;
                        body.rotation=item.rotation;
                    }
                }
            MovePlayer(saved.recovery?ClinicBed.position:RestorePosition(saved.position),saved.recovery?ClinicBed.rotation:saved.rotation);
            if (saved.ship != null && !saved.recovery) RestoreShip?.Invoke(saved.ship);
            float maximum=Mathf.Max(100f,saved.maxStamina);
            Player.RestoreFreeRoamVitals(saved.recovery?health.MaxHealth:Mathf.Max(1f,saved.health),
                saved.recovery?maximum:saved.stamina,maximum);
            if(saved.jetpack && Player.TryGetComponent<Jetpack>(out var jetpack) && !jetpack.IsJetpackUnlocked) jetpack.TryUnlock();

            if (weapons && saved.economy?.inventory != null)
            {
                for (int slot = 0; slot < 9; slot++)
                {
                    var starting = weapons.GetWeaponAtSlotIndex(slot);
                    if (!starting) continue;
                    var entry = Array.Find(WeaponCatalog, x => x.Prefab && x.Prefab.gameObject == starting.SourcePrefab);
                    if (!string.IsNullOrEmpty(entry.Id) && saved.economy.inventory.Exists(x => x.Item == entry.Id) &&
                        !saved.weapons.Exists(x => x.id == entry.Id)) weapons.RemoveWeapon(starting);
                }
            }

            WeaponController equipped=null;
            for(int i=0;i<saved.weapons.Count && weapons;i++)
            {
                var item=saved.weapons[i];
                var entry=Array.Find(WeaponCatalog,x=>x.Id==item.id);
                if(!entry.Prefab) continue;
                var instance=weapons.HasWeapon(entry.Prefab);
                if(!instance && weapons.AddWeapon(entry.Prefab)) instance=weapons.HasWeapon(entry.Prefab);
                if(!instance) continue;
                instance.RestoreAmmo(item.ammo,item.reserve);
                if(i==saved.equipped) equipped=instance;
            }
            if(equipped)
                for(int i=0;i<9;i++) if(weapons.GetWeaponAtSlotIndex(i)==equipped) { weapons.SwitchToWeaponIndex(i,true); break; }
            foreach(string key in saved.collected)
                if(pickups.TryGetValue(key,out var pickup)&&pickup) Destroy(pickup.gameObject);

            foreach(var ally in FindObjectsByType<MainHubFemaleSoldierCompanion>())
            {
                var state=saved.allies.Find(item=>item.id==ally.name);
                if (state != null && ally.TryGetComponent<Health>(out var hp))
                {
                    var agent=ally.GetComponent<UnityEngine.AI.NavMeshAgent>();
                    if(agent) agent.enabled=false;
                    ally.transform.position=state.health>0f?RestorePosition(state.position):ClinicBed.TransformPoint(new Vector3(2.1f,0f,1.1f));
                    hp.Restore(state.health>0f?state.health:hp.MaxHealth);
                    ally.RestoreStamina(state.stamina-ally.Stamina);
                    if(economy && economy.Data.ownAllyClothes && ally.TryGetComponent<CompanionBedSleep>(out var activity))
                        activity.ApplyPurchasedOutfit(economy.Data.allyOutfit);
                }
                if (economy && ally.TryGetComponent<CompanionBedSleep>(out var wardrobe))
                    economy.RestoreStoreAllyOutfit(wardrobe);
            }
        }

        void OnApplicationPause(bool paused) { if(paused) Save(); }
        void OnApplicationFocus(bool focused) { if(!focused) Save(); }
        void OnApplicationQuit() => Save();

        internal void Notify(string text) { message=text; messageUntil=Time.unscaledTime+4f; }

        void OnGUI()
        {
            if (RoseyKissCutscene.IsActive || PhotoMode.IsActive) return;
            if (FieldTerminal.Instance) FieldTerminal.Instance.DrawMountedMap();
            if (FieldTerminal.CapturesInput || MarsSandboard.Riding) return;
            if(Time.unscaledTime<messageUntil) ReadableGameText.DrawNotice(message,.68f);
            else if (ready && !resetting && !MoonMission && !PrisonMission && !homecomingRun && !Campaign &&
                     playTime<3600 && Time.timeScale>0 && !DialogueCloseUp.IsActive && !CompanionDialogue.Current)
            {
                string hint = (int)playTime switch
                {
                    >= 10 and < 17 => "Move with WASD or the left stick. Use the displayed button to interact.",
                    >= 60 and < 67 => "Field Command → Map & missions shows your next objective.",
                    >= 240 and < 248 => "Optional · Open Trails in Field Command to post discoveries from your journey.",
                    >= 600 and < 608 => "Optional · Visit the dock to fish or explore Europa’s reef and fill the field guide.",
                    >= 1400 and < 1408 => "Optional · Call your fighter from open ground to explore beyond Mars.",
                    >= 3000 and < 3008 => "Progress replays unlocked missions. Use Save & Load to preserve a separate slot.",
                    _ => null
                };
                if(hint!=null) ReadableGameText.DrawNotice(hint,.68f);
            }
            if(!ready || resetting || Campaign || homecomingRun || Time.timeScale>0f || Cursor.lockState==CursorLockMode.Locked)
            {
                confirmReset=false;
                return;
            }
            var button=new Rect(Screen.width-263f,Screen.height-52f,244f,34f);
            if(!confirmReset)
            {
                if(GUI.Button(button,"Reset free-roam progress…")) confirmReset=true;
                return;
            }
            if(GUI.Button(button,"Confirm reset and start fresh")) ResetProgress();
            if(GUI.Button(new Rect(button.x,button.y-38f,button.width,32f),"Cancel reset")) confirmReset=false;
        }

        void ResetProgress()
        {
            FlushPending();
            resetting=true;
            try
            {
                string path = SavePath;
                for (int slot = 1; slot <= 5; slot++)
                {
                    File.Delete(SlotPath(slot));
                    File.Delete(SlotPath(slot) + ".bak");
                    File.Delete(SlotPath(slot) + ".tmp");
                }
                File.Delete(path + ".tmp");
                File.Delete(path + ".bak");
                File.Delete(path);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is NotSupportedException)
            {
                resetting = false;
                Notify("Could not reset save files.");
                Debug.LogWarning("Save reset failed: " + ex.Message, this);
                return;
            }
            PlayerPrefs.DeleteKey(SaveKey);
            PlayerPrefs.DeleteKey("FarAwayHome.CompanionComputer.Roster.v1");
            progress = default;
            progressLoaded = true;
            ForgetLegacyProgress();
            foreach(var ally in FindObjectsByType<CompanionBedSleep>(FindObjectsInactive.Include))
                ClearAffection("FarAwayHome.Affection."+ally.gameObject.scene.name+"."+ally.name);
            for(int i=0;i<HomeCompanionComputer.SlotCount;i++) ClearAffection("FarAwayHome.Affection.Designer."+i);
            PlayerPrefs.Save();
            Time.timeScale=1f;
            SceneManager.LoadScene(gameObject.scene.name);
        }

        static void ClearAffection(string key)
        {
            PlayerPrefs.DeleteKey(key);
            PlayerPrefs.DeleteKey(key+".Separated");
            PlayerPrefs.DeleteKey(key+".Established");
        }
    }
}
