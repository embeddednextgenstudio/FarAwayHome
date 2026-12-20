using System;
using Unity.FPS.Game;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    public sealed partial class FreeRoamSession
    {
        const string MoonCompleteKey = "FAH.Campaign.GhostsOfTheMoon.Complete";
        const string HellraizerKey = "FAH.Campaign.GhostsOfTheMoon.Hellraizer";
        internal const string HellraizerId = "mission03-hellraizer";
        public static bool MissionThreeComplete => PlayerPrefs.GetInt(MoonCompleteKey) == 1;
        public static bool MissionThreeUnlocked => MissionTwoComplete ||
            PlayerPrefs.GetInt(MarsInvasion.ShadowsCompleteKey) == 1 || MissionThreeComplete ||
            PlayerPrefs.GetInt(HellraizerKey) == 1;
        internal MoonMission MoonMission { get; private set; }
        static bool moonRequested;
        MoonMission.Checkpoint moonCheckpoint;
        WeaponController hellraizerTemplate;

        public static void RequestMissionThree()
        {
            moonRequested = true;
            requestedPrisonCheckpoint = requestedPrisonRecruits = 0;
        }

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
            if (PlayerPrefs.GetInt(HellraizerKey) == 1 || moonCheckpoint?.giftReceived == true) GrantHellraizer(false);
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
            while (!CanLaunchMoon && Time.unscaledTime < deadline && Player && !Player.IsDead)
                yield return null;
            try
            {
                if (CanLaunchMoon)
                {
                    moonRequested = false;
                    LaunchMissionThreeFromProgress();
                }
                else Notify("Mission 03 is ready in Progress when the current activity ends.");
            }
            finally { MoonReplayPresentation.Close(); }
        }

        internal void LaunchMissionThreeFromProgress()
        {
            if (!CanLaunchMoon)
            {
                Notify("Complete Mission 2 and finish the current activity before starting Ghosts of the Moon.");
                return;
            }
            moonRequested = false;
            var entrance = PrisonVossOutpost.Build(gameObject.scene, Player, this);
            if (!entrance) { Notify("Voss's outpost is unavailable."); return; }
            PhotoMode.CloseForCinematic();
            if (moonCheckpoint == null && Vector3.Distance(Player.transform.position, entrance.position) > 25f)
            {
                Vector3 point = entrance.position - entrance.forward * 3f;
                if (CityStreet.LocalGround(Player.transform, point, 4f, 8f, out var surface)) point = surface;
                TravelOnMars(point, Quaternion.LookRotation(Vector3.forward));
            }
            MoonMission = gameObject.AddComponent<MoonMission>();
            MoonMission.Begin(this, entrance, moonCheckpoint);
            moonCheckpoint = null;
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
            PlayerPrefs.SetInt(HellraizerKey, 1);
            PlayerPrefs.Save();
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
            moonCheckpoint = null;
            if (complete)
            {
                PlayerPrefs.SetInt(MoonCompleteKey, 1);
                PlayerPrefs.Save();
                Notify("Mission 03 complete · Ghosts of the Moon · Ledger archived.");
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
            Destroy(active.gameObject);
            active = null;
        }

        void Update()
        {
            if (Time.realtimeSinceStartup-opened > 90f) Close();
        }

        void OnGUI()
        {
            int previousDepth = GUI.depth;
            GUI.depth = -10000;
            var old = GUI.color;
            GUI.color = new Color(.015f,.025f,.045f);
            GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),Texture2D.whiteTexture);
            GUI.color = Color.white;
            style ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 26, normal = { textColor = Color.white } };
            GUI.Label(new Rect(0,Screen.height*.43f,Screen.width,60),"VOSS RESEARCH OUTPOST  ·  MARS",style);
            GUI.Label(new Rect(0,Screen.height*.50f,Screen.width,60),"Preparing the lunar investigation",style);
            GUI.color = old;
            GUI.depth = previousDepth;
        }
    }
}
