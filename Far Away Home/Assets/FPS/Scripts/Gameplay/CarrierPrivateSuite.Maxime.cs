using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FarAwayHome.Gameplay
{
    internal sealed partial class CarrierPrivateSuite
    {
        PlayerCharacterController traveler;
        CarrierSuiteConversation briefingConversation;
        Transform intercomPoint;
        MainHubFemaleSoldierCompanion guest, knownMaxime, dressedGuest;
        CompanionBedSleep guestProfile;
        System.Action restoreOutfit;
        GameObject storedWeapon;
        bool weaponWasActive, guestWasEnabled, guestWasCarrierResident;
        float nextFind, nextArrival, nextOutfitAttempt, intercomMessageUntil;
        const string EntranceLine = "Can't wait to see what you have in store for tonight.";
        string intercomMessage;
        bool wasHosting, saidEntranceLine;
        float entranceSubtitleUntil;
        CompanionAudioLipSync entranceLip;
        internal MainHubFemaleSoldierCompanion SuiteGuest => guest;
        internal CarrierLeisure Leisure { get; set; }
        internal bool IsHosting => traveler && traveler.isActiveAndEnabled && !traveler.IsDead &&
            Access && Access.IsInside(traveler.transform.position);

        internal void StagePreviewGuest(MainHubFemaleSoldierCompanion ally)
        {
            briefingConversation.PreviewMode = true;
            guest = knownMaxime = ally;
            guestWasEnabled = ally.enabled;
            ally.enabled = false;
        }

        internal void RestartPreview() => briefingConversation.RestartPreview();

        void Update()
        {
            if (!Access || !traveler || CarrierSuiteShower.CapturesInput || RoseyKissCutscene.IsActive ||
                PhotoMode.CapturesInput) return;
            if (briefingConversation && briefingConversation.PreviewMode)
            {
                if (guest)
                {
                    UpdateSuiteWardrobe();
                    briefingConversation.TryStart(guest);
                }
                return;
            }
            if (Time.time >= nextFind)
            {
                nextFind = Time.time + 2.5f;
                if (!Available(knownMaxime) || (IsHosting && !knownMaxime.gameObject.activeInHierarchy))
                    knownMaxime = FindMaxime();
            }

            UpdateSuiteWardrobe();

            if (!IsHosting)
            {
                if (wasHosting) Access.ClearGuestClearance();
                wasHosting = saidEntranceLine = false;
                entranceSubtitleUntil = 0f;
                ReleaseCompany();
                nextArrival = 0f;
                return;
            }

            wasHosting = true;
            var selected = CompanionBedSleep.CommandOwner;
            if (selected && !selected.IsSeparated && !selected.VehicleSeated &&
                selected.TryGetComponent<MainHubFemaleSoldierCompanion>(out var visitor) &&
                !FreeRoamSession.IsMaxime(visitor, selected))
            {
                if (guest) ReleaseCompany();
                if (!selected.IsResting && !Access.IsInside(visitor.transform.position) &&
                    !CarrierSuiteAccess.CapturesInput && Time.timeScale > 0f &&
                    Access.RequestAllyAccess(visitor, false, requirePortrait: true))
                {
                    visitor.ArriveWithPlayer(GuestMark.position, GuestMark.rotation);
                }
                return;
            }
            if (guest && !Available(guest)) ReleaseCompany();
            if (guest && Access.IsInside(guest.transform.position))
            {
                guest.enabled = false;
                SpeakEntrance(guest);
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
                if (!Access.RequestAllyAccess(companion, fromInside: false, requirePortrait: true)) return;
                Vector3 arrival = transform.TransformPoint(new Vector3(-7.65f, .05f, .90f));
                Vector3 facePlayer = Vector3.ProjectOnPlane(traveler.transform.position - arrival, transform.up);
                Quaternion facing = facePlayer.sqrMagnitude > .05f ? Quaternion.LookRotation(facePlayer, transform.up) : transform.rotation;
                companion.ArriveWithPlayer(arrival, facing);
            }

            UpdateSuiteWardrobe();
            SpeakEntrance(companion);
        }

        void SpeakEntrance(MainHubFemaleSoldierCompanion companion)
        {
            if (briefingConversation && briefingConversation.TryStart(companion))
            {
                saidEntranceLine = true;
                entranceSubtitleUntil = 0f;
                return;
            }
            if (briefingConversation && briefingConversation.Pending) return;
            if (saidEntranceLine || !Access.HasGuestClearance(companion) || CarrierSuiteAccess.CapturesInput || Time.timeScale <= 0f) return;
            saidEntranceLine = true;
            var clip = MaximeVoice.Resolve(EntranceLine, null);
            companion.PlaySuiteLine(clip);
            entranceLip = companion.GetComponent<CompanionAudioLipSync>();
            if (entranceLip) entranceLip.BeginSuiteExpression(SuiteExpression.Pleased, clip ? clip.length : 4f);
            entranceSubtitleUntil = Time.unscaledTime + (clip ? Mathf.Max(clip.length + .25f, 3f) : 4f);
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
            var resident = knownMaxime && knownMaxime.gameObject.activeInHierarchy &&
                ((briefingConversation && briefingConversation.PreviewMode) || Available(knownMaxime)) &&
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
            if (entranceLip) entranceLip.EndSuiteExpression();
            entranceLip = null;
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
            if (IsHosting && !PhotoMode.IsActive && Time.unscaledTime < entranceSubtitleUntil)
                ReadableGameText.DrawNotice("MAXIME  ·  " + EntranceLine, .86f);
            if (!CanUseIntercom() || (guest && Access.IsInside(guest.transform.position)) ||
                (CompanionBedSleep.CommandOwner && !MaximeVoice.IsMaxime(CompanionBedSleep.CommandOwner))) return;
            ReadableGameText.DrawNotice(Time.unscaledTime < intercomMessageUntil
                ? intercomMessage
                : "E / X  ·  Call Maxime to the private suite", .78f);
        }

        void OnDisable()
        {
            if (Active == this) Active = null;
            EndVisit();
        }
    }
}
