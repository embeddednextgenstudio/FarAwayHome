using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FarAwayHome.Gameplay
{
    internal sealed partial class CarrierPrivateSuite
    {
        PlayerCharacterController traveler;
        Transform intercomPoint;
        MainHubFemaleSoldierCompanion guest, knownMaxime, dressedGuest;
        CompanionBedSleep guestProfile;
        System.Action restoreOutfit;
        GameObject storedWeapon;
        bool weaponWasActive, guestWasEnabled, guestWasCarrierResident;
        float nextFind, nextArrival, nextOutfitAttempt, intercomMessageUntil;
        string intercomMessage;
        internal CarrierLeisure Leisure { get; set; }
        internal bool IsHosting => traveler && traveler.isActiveAndEnabled && !traveler.IsDead &&
            Access && Access.IsInside(traveler.transform.position);

        void Update()
        {
            if (!Access || !traveler) return;
            if (Time.time >= nextFind)
            {
                nextFind = Time.time + 2.5f;
                if (!Available(knownMaxime) || (IsHosting && !knownMaxime.gameObject.activeInHierarchy))
                    knownMaxime = FindMaxime();
            }

            UpdateSuiteWardrobe();

            if (!IsHosting)
            {
                ReleaseCompany();
                nextArrival = 0f;
                return;
            }

            if (guest && !Available(guest)) ReleaseCompany();
            if (guest && Access.IsInside(guest.transform.position))
            {
                guest.enabled = false;
                return;
            }

            var keyboard = Keyboard.current;
            var gamepad = Gamepad.current;
            bool called = CanUseIntercom() &&
                (keyboard?.eKey.wasPressedThisFrame == true || gamepad?.buttonWest.wasPressedThisFrame == true);
            if (called)
            {
                knownMaxime = FindMaxime();
                nextArrival = 0f;
                intercomMessage = knownMaxime ? "Calling Maxime to the private suite" : "Maxime is unavailable";
                intercomMessageUntil = Time.unscaledTime + 2.4f;
            }

            if (Time.time < nextArrival || Time.timeScale <= 0f || CarrierSuiteAccess.CapturesInput ||
                DialogueCloseUp.IsActive || PhotoMode.CapturesInput) return;
            nextArrival = Time.time + .22f;
            var companion = guest ? guest : knownMaxime;
            if (!Available(companion)) return;
            if (!guest)
            {
                guest = companion;
                guestProfile = companion.GetComponent<CompanionBedSleep>();
                guestWasEnabled = companion.enabled;
                guestWasCarrierResident = MarsInvasion.IsCarrierResident(guestProfile);
            }
            companion.enabled = false;
            if (!companion.gameObject.activeSelf) companion.gameObject.SetActive(true);
            if (!Access.IsInside(companion.transform.position))
            {
                if (Leisure) Leisure.PrepareSuiteArrival(companion);
                if (!Access.RequestMaximeAccess(companion, fromInside: false)) return;
                Vector3 arrival = transform.TransformPoint(new Vector3(-7.65f, .05f, .90f));
                Vector3 facePlayer = Vector3.ProjectOnPlane(traveler.transform.position - arrival, transform.up);
                Quaternion facing = facePlayer.sqrMagnitude > .05f ? Quaternion.LookRotation(facePlayer, transform.up) : transform.rotation;
                companion.ArriveWithPlayer(arrival, facing);
            }

            UpdateSuiteWardrobe();
        }

        static bool Available(MainHubFemaleSoldierCompanion actor)
        {
            return actor && actor.TryGetComponent<CompanionBedSleep>(out var profile) &&
                !profile.IsSeparated && !profile.VehicleSeated && FreeRoamSession.IsMaxime(actor, profile) &&
                actor.TryGetComponent<Health>(out var health) && health.CurrentHealth > 0f;
        }

        MainHubFemaleSoldierCompanion FindMaxime()
        {
            MainHubFemaleSoldierCompanion nearest = null;
            float best = float.PositiveInfinity;
            foreach (var actor in FindObjectsByType<MainHubFemaleSoldierCompanion>(FindObjectsInactive.Include))
            {
                if (!Available(actor)) continue;
                float rank = (actor.transform.position - transform.position).sqrMagnitude;
                if (rank >= best) continue;
                best = rank;
                nearest = actor;
            }
            return nearest;
        }

        void UpdateSuiteWardrobe()
        {
            var resident = knownMaxime && knownMaxime.gameObject.activeInHierarchy && Available(knownMaxime) &&
                Access.IsInside(knownMaxime.transform.position) ? knownMaxime : null;
            if (resident != dressedGuest)
            {
                RestoreSuiteWardrobe();
                dressedGuest = resident;
            }
            if (!resident) return;

            if (restoreOutfit == null && Time.time >= nextOutfitAttempt)
            {
                restoreOutfit = resident.GetComponent<CompanionBedSleep>().BeginSuiteBaseLayer();
                nextOutfitAttempt = Time.time + 1f;
            }
            var gun = resident.VisibleWeapon;
            if (gun != storedWeapon)
            {
                RestoreWeapon();
                storedWeapon = gun;
                weaponWasActive = gun && gun.activeSelf;
            }
            if (storedWeapon && storedWeapon.activeSelf) storedWeapon.SetActive(false);
        }

        void RestoreWeapon()
        {
            if (storedWeapon) storedWeapon.SetActive(weaponWasActive);
            storedWeapon = null;
        }

        void RestoreSuiteWardrobe()
        {
            restoreOutfit?.Invoke();
            restoreOutfit = null;
            nextOutfitAttempt = 0f;
            RestoreWeapon();
            dressedGuest = null;
        }

        void ReleaseCompany()
        {
            if (guest)
                guest.enabled = guestWasEnabled || (guestWasCarrierResident && !MarsInvasion.IsCarrierResident(guestProfile));
            guest = null;
            guestProfile = null;
        }

        internal void EndVisit()
        {
            ReleaseCompany();
            RestoreSuiteWardrobe();
        }

        bool CanUseIntercom()
        {
            if (!IsHosting || !intercomPoint || CarrierSuiteAccess.CapturesInput || Time.timeScale <= 0f ||
                (traveler.transform.position - intercomPoint.position).sqrMagnitude > 2.65f * 2.65f)
                return false;
            var input = traveler.GetComponent<PlayerInputHandler>();
            return input && input.CanProcessInput() && !input.ActivityCapturesInput;
        }

        void OnGUI()
        {
            if (!CanUseIntercom() || (guest && Access.IsInside(guest.transform.position))) return;
            ReadableGameText.DrawNotice(Time.unscaledTime < intercomMessageUntil
                ? intercomMessage
                : "E / X  ·  Call Maxime to the private suite", .78f);
        }

        void OnDisable() => EndVisit();
    }
}
