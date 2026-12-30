using System;
using Unity.FPS.Game;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    public sealed partial class FreeRoamSession
    {
        internal const string MoonCompleteKey = "FAH.Campaign.GhostsOfTheMoon.Complete";
        internal const string HellraizerKey = "FAH.Campaign.GhostsOfTheMoon.Hellraizer";
        internal const string HellraizerId = "mission03-hellraizer";
        public static bool MissionThreeComplete => Progress.moon;
        public static bool MissionThreeUnlocked => MissionTwoComplete ||
            Progress.moonLead || MissionThreeComplete ||
            Progress.hellraizer;
        internal MoonMission MoonMission { get; private set; }
        internal bool VossMeetingPending { get; set; }
        static bool moonRequested;
        MoonMission.Checkpoint moonCheckpoint;
        WeaponController hellraizerTemplate;

        public static bool HasMoonCheckpoint()
        {
            string path = SavePathFor(DefaultSaveKey);
            try
            {
                return System.IO.File.Exists(path) && TryDecode(System.IO.File.ReadAllText(path), out var save) &&
                    save.moon?.IsAccepted == true;
            }
            catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException)
            {
                return false;
            }
        }

        public static void RequestMissionThree()
        {
            moonRequested = true;
            requestedPrisonCheckpoint = requestedPrisonRecruits = 0;
        }

        public static void TrackMoonReplayLoad(AsyncOperation load) => MoonReplayPresentation.Track(load);
        public static void BeginMoonReplayPresentation() => MoonReplayPresentation.Show();

        internal bool CanLaunchMoon => MissionThreeUnlocked && CanLaunchOrbitalPrison &&
            gameObject.scene.name == "Main_Scene";

        void InitializeMoonWeapon()
        {
            if (gameObject.scene.name != "Main_Scene" || !CityWeaponCatalog.Current) return;
            var holder = new GameObject("Hellraizer weapon template");
            holder.transform.SetParent(transform, false);
            holder.SetActive(false);
            hellraizerTemplate = Instantiate(CityWeaponCatalog.Current.MissionCarbine, holder.transform);
            hellraizerTemplate.gameObject.SetActive(true);
            hellraizerTemplate.WeaponName = "Hellraizer";
            hellraizerTemplate.UsesCleanPresentation = true;
            hellraizerTemplate.HasPhysicalBullets = false;
            hellraizerTemplate.AutomaticReload = true;
            hellraizerTemplate.EnergyReloadDuration = 0;
            hellraizerTemplate.MaxAmmo = 6;
            hellraizerTemplate.AmmoReloadDelay = 1.5f;
            hellraizerTemplate.AmmoReloadRate = 4;
            hellraizerTemplate.DelayBetweenShots = .28f;
            hellraizerTemplate.ShootType = WeaponShootType.Automatic;
            hellraizerTemplate.UseContinuousShootSound = false;
            hellraizerTemplate.ShotVariations = Array.Empty<AudioClip>();
            hellraizerTemplate.BulletsPerShot = 1;
            hellraizerTemplate.BulletSpreadAngle = 0;
            hellraizerTemplate.ProjectilePrefab = holder.AddComponent<HellraizerPulse>();
            Array.Resize(ref WeaponCatalog, WeaponCatalog.Length + 1);
            WeaponCatalog[WeaponCatalog.Length - 1] = new WeaponEntry { Id = HellraizerId, Prefab = hellraizerTemplate };
        }

        void RestoreMoonMission()
        {
            if (Progress.hellraizer || moonCheckpoint?.giftReceived == true) GrantHellraizer(false);
            if (!MissionThreeUnlocked || gameObject.scene.name != "Main_Scene")
            {
                MoonReplayPresentation.Close();
                return;
            }
            if (moonRequested || moonCheckpoint != null)
            {
                // Wait for the campaign player's initial camera, equipment and scene travel restoration.
                StartCoroutine(ResumeMoonAfterInitialization());
            }
            else PrisonVossOutpost.Build(gameObject.scene, Player, this);
        }

        System.Collections.IEnumerator ResumeMoonAfterInitialization()
        {
            yield return null;
            float deadline = Time.unscaledTime + 10f;
            while (!CanLaunchMoon && !MoonMission && !PrisonMission && MissionThreeUnlocked)
            {
                if (Time.unscaledTime >= deadline)
                {
                    MoonReplayPresentation.Close();
                    Notify("Ghosts of the Moon will resume when you are ready on foot.");
                    deadline = float.PositiveInfinity;
                }
                yield return null;
            }
            try
            {
                if (CanLaunchMoon)
                {
                    // The title Progress row explicitly starts the story. Normal world loading
                    // resumes the saved phase, even when it is already the return flight.
                    if (moonRequested) LaunchMissionThreeFromProgress();
                    else StartMoonMission(moonCheckpoint);
                }
                else if (!MoonMission)
                {
                    moonRequested = false;
                    Notify("Mission 03 is ready in Progress when the current activity ends.");
                }
            }
            finally { MoonReplayPresentation.Close(); }
        }

        internal void LaunchMissionThreeFromProgress() => StartMoonMission(null, true);
        internal void MeetVossAtOutpost() => StartMoonMission(null, false);

        void StartMoonMission(MoonMission.Checkpoint resume, bool incomingCall = false)
        {
            if (!CanLaunchMoon)
            {
                Notify("Complete Mission 2 and finish the current activity before starting Ghosts of the Moon.");
                return;
            }
            moonRequested = false;
            VossMeetingPending = false;
            var entrance = PrisonVossOutpost.Build(gameObject.scene, Player, this);
            if (!entrance) { Notify("Voss's outpost is unavailable."); return; }
            PhotoMode.CloseForCinematic();
            if (resume == null && !incomingCall && Vector3.Distance(Player.transform.position, entrance.position) > 25f)
            {
                Vector3 point = entrance.position - entrance.forward * 3f;
                if (CityStreet.LocalGround(Player.transform, point, 4f, 8f, out var surface)) point = surface;
                TravelOnMars(point, Quaternion.LookRotation(Vector3.forward));
            }
            MoonMission = gameObject.AddComponent<MoonMission>();
            MoonMission.Begin(this, entrance, resume, incomingCall);
            if (resume != null) moonCheckpoint = null;
        }

        internal bool GrantHellraizer(bool equip)
        {
            if (!hellraizerTemplate || !weapons) return false;
            var existing = weapons.HasWeapon(hellraizerTemplate);
            var inventory = TryGetComponent<FreeRoamEconomy>(out var economy) ? economy.Data.inventory : null;
            var stored = inventory?.Find(item => item != null && item.Item == HellraizerId);
            if (!existing && (stored == null || equip && string.IsNullOrEmpty(stored.Holder)))
            {
                if (weapons.AddWeapon(hellraizerTemplate))
                {
                    existing = weapons.HasWeapon(hellraizerTemplate);
                    if (existing && stored != null)
                    {
                        existing.RestoreAmmo(stored.Ammo, stored.Reserve);
                        inventory.Remove(stored);
                    }
                }
                else if (stored == null && inventory != null)
                {
                    inventory.Add(new FieldTerminal.InventoryItem { Item = HellraizerId, Ammo = hellraizerTemplate.MaxAmmo });
                    if (equip) Notify("Hellraizer added to your backpack. Store a carried weapon to equip it.");
                }
            }
            if (!existing && inventory?.Exists(item => item != null && item.Item == HellraizerId) != true)
            {
                Notify("Free a weapon slot to collect Hellraizer.");
                return false;
            }
            Progress.hellraizer = true;
            if (equip && existing)
                for (int i = 0; i < 9; i++)
                    if (weapons.GetWeaponAtSlotIndex(i) == existing) { weapons.SwitchToWeaponIndex(i, true); break; }
            return true;
        }

        internal void MoveMoonPlayer(Vector3 point, Quaternion rotation)
        {
            MovePlayer(point, rotation);
            Player.CharacterVelocity = Vector3.zero;
            Physics.SyncTransforms();
            Player.ResetEarthGrounding();
        }

        internal void EndMoonMission(MoonMission mission, bool complete)
        {
            if (MoonMission != mission) return;
            MoonMission = null;
            if (complete || mission.SavedCheckpoint.IsAccepted) moonCheckpoint = null;
            if (complete)
            {
                Progress.moon = true;
                Progress.naomiCrew = true;
                Notify("Mission 03 complete · Naomi joined your crew. Dr. Voss joined Engineering.");
                CarrierCrewContact.CallNaomi(this, out _);
            }
            SaveNow();
        }
    }

    // The title scene is unloaded before the campaign player is positioned at Voss's
    // outpost. Keep a single opaque presentation alive through that handoff.
    internal sealed class MoonReplayPresentation : MonoBehaviour
    {
        static MoonReplayPresentation active;
        float opened;
        GUIStyle style;
        Material approach;
        Texture2D lunarMap;
        AsyncOperation load;
        float loadedAt;
        static readonly string[] Notes =
        {
            "Kai brought a lead back from prison. Dr. Voss is tracing the shipments from her research outpost on Mars.",
            "Three pilots, three fighters. Look for the lunar projection beside the middle craft and use Interact to board.",
            "Lunar customs patrols the approach. Bluff to keep a low profile or fight through and expect heavier security.",
            "On the Moon, hold Jump to engage your suit thrusters. Release early to leave enough room to land.",
            "The pressure gate connects the apron to the market. Kai knows a weapons dealer there who can read the shipment records."
        };

        internal static void Track(AsyncOperation operation)
        {
            if (active) active.load = operation;
        }

        void Awake()
        {
            lunarMap = Resources.Load<Texture2D>("LunarAlbedo");
            var shader = Resources.Load<Shader>("LunarApproach");
            if (lunarMap && shader && shader.isSupported) approach = new Material(shader);
        }

        void OnDestroy()
        {
            if (approach) Destroy(approach);
        }

        internal static void Show()
        {
            if (active) return;
            active = new GameObject("Moon replay loading presentation").AddComponent<MoonReplayPresentation>();
            active.opened = Time.realtimeSinceStartup;
            DontDestroyOnLoad(active.gameObject);
        }

        internal static void Close()
        {
            if (!active) return;
            float now = Time.realtimeSinceStartup;
            Debug.Log($"Moon replay ready in {now-active.opened:F2}s" +
                (active.loadedAt > 0 ? $" · Mars scene {active.loadedAt-active.opened:F2}s · session {now-active.loadedAt:F2}s" : ""));
            active.gameObject.SetActive(false);
            Destroy(active.gameObject);
            active = null;
        }

        void Update()
        {
            if (load != null && !load.isDone) return;
            if (loadedAt == 0 && load != null) loadedAt = Time.realtimeSinceStartup;
            if (Time.realtimeSinceStartup - (loadedAt > 0 ? loadedAt : opened) > 90f) Close();
        }

        void OnGUI()
        {
            int previousDepth = GUI.depth;
            GUI.depth = -10000;
            var old = GUI.color;
            var screen = new Rect(0,0,Screen.width,Screen.height);
            GUI.color = Color.white;
            if (approach && Event.current.type == EventType.Repaint)
            {
                approach.SetFloat("_Elapsed", Time.realtimeSinceStartup - opened);
                approach.SetFloat("_Aspect", screen.width / screen.height);
                Graphics.DrawTexture(screen, lunarMap, approach);
            }
            else if (!approach)
            {
                GUI.color = Color.black;
                GUI.DrawTexture(screen, Texture2D.whiteTexture);
                GUI.color = Color.white;
            }
            style ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, normal = { textColor = Color.white } };
            float elapsed = Time.realtimeSinceStartup - opened;
            float x = screen.width*.065f, y = screen.height*.59f;
            float width = screen.width*.47f;
            style.wordWrap = true;
            style.fontSize = Mathf.Clamp(Mathf.RoundToInt(screen.width*.026f), 16, 54);
            GUI.Label(new Rect(x,y,width,style.fontSize*1.6f),"Ghosts of the Moon",style);
            y += style.fontSize*1.9f;
            style.fontSize = Mathf.Clamp(Mathf.RoundToInt(screen.width*.013f), 11, 25);
            int note = (int)(elapsed/7f)%Notes.Length;
            GUI.color = new Color(.83f,.90f,.96f);
            GUI.Label(new Rect(x,y,width,style.fontSize*4.8f), Notes[note],style);
            y += style.fontSize*5.2f;
            GUI.color = new Color(.48f,.89f,1);
            string stage = load == null ? "PREPARING FLIGHT RECORD" :
                load.isDone ? "CONNECTING TO DR. VOSS" :
                load.progress >= .9f ? "INITIALIZING MARS COLONY" : "LOADING VOSS RESEARCH OUTPOST";
            GUI.Label(new Rect(x,y,width,style.fontSize*1.6f),stage,style);
            y += style.fontSize*2f;
            GUI.color = new Color(.17f,.29f,.35f);
            GUI.DrawTexture(new Rect(x,y,width,3),Texture2D.whiteTexture);
            GUI.color = new Color(.35f,.86f,1);
            GUI.DrawTexture(new Rect(x+width*.84f*Mathf.PingPong(elapsed*.44f,1f),y,width*.16f,3),Texture2D.whiteTexture);
            GUI.color = old;
            GUI.depth = previousDepth;
        }
    }
}
