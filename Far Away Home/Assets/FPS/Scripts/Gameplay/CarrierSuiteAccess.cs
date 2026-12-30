using Unity.FPS.Gameplay;
using Unity.FPS.Game;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FarAwayHome.Gameplay
{
    internal sealed class CarrierSuiteAccess : MonoBehaviour
    {
        const float DoorX = -4.9f;
        const float ScanDuration = 2.45f;
        static CarrierSuiteAccess activeScan;
        internal static bool CapturesInput => activeScan;
        Transform left, right, readerLight;
        PlayerCharacterController player;
        MainHubFemaleSoldierCompanion maxime, portraitGuest, clearedGuest;
        bool portraitGuestWasEnabled;
        float companionPortraitRetry;
        Camera view;
        GameObject portrait, hud, weaponView;
        bool hudWasActive, weaponsWereActive;
        Vector3 cameraPosition;
        Quaternion cameraRotation;
        float cameraFov, nearClip, scanStart, maximeScanEnds, openUntil, opening, nextCompanionCheck;
        float scanSide;
        AudioSource sound;
        Material indicator;
        static readonly Color LockedColor = new(1f, .29f, .16f);
        static readonly Color ScanColor = new(.28f, .80f, 1f);
        static readonly Color GrantedColor = new(.24f, 1f, .65f);

        internal void Install(PlayerCharacterController traveler, Transform first, Transform second, Transform light, Material status)
        {
            player = traveler;
            left = first;
            right = second;
            readerLight = light;
            indicator = status;
            sound = SciFiSoundBank.Emitter(gameObject, 1.5f, 12f);
            SetIndicator(LockedColor);
        }

        bool AtReader(Vector3 world)
        {
            var p = transform.InverseTransformPoint(world);
            return Mathf.Abs(p.x - DoorX) > .40f && Mathf.Abs(p.x - DoorX) < 2.3f &&
                Mathf.Abs(p.y) < .75f && Mathf.Abs(p.z) < 2.60f;
        }

        internal bool IsInside(Vector3 world)
        {
            Vector3 local = transform.InverseTransformPoint(world);
            return local.x < DoorX && local.x > -16.7f && Mathf.Abs(local.z) < 5.4f &&
                local.y > -.5f && local.y < 4.3f;
        }

        static bool CanScan(MainHubFemaleSoldierCompanion ally) =>
            ally && ally.isActiveAndEnabled && ally.TryGetComponent<CompanionBedSleep>(out var profile) &&
            !profile.IsSeparated && !profile.VehicleSeated && !profile.IsResting &&
            ally.TryGetComponent<Health>(out var health) && health.CurrentHealth > 0f;

        internal bool RequestAllyAccess(MainHubFemaleSoldierCompanion ally, bool fromInside, bool requirePortrait = false)
        {
            if (!CanScan(ally)) return false;
            if (opening > .94f && Time.time < openUntil && (!requirePortrait || clearedGuest == ally)) return true;
            if (clearedGuest == ally && Time.time < openUntil) return false;
            if (requirePortrait && (Time.unscaledTime < companionPortraitRetry || !player.PlayerCamera)) return false;
            if (maximeScanEnds > 0f || activeScan) return false;
            if (!AtReader(ally.transform.position) || IsInside(ally.transform.position) != fromInside)
            {
                float side = fromInside ? -1f : 1f;
                ally.ArriveWithPlayer(transform.TransformPoint(new Vector3(DoorX + side * 1.20f, .04f, 0f)),
                    Quaternion.LookRotation(-transform.right * side, transform.up));
            }
            if (requirePortrait && !fromInside && clearedGuest != ally)
                BeginScan(ally);
            else StartAllyScan(ally);
            return false;
        }

        void StartAllyScan(MainHubFemaleSoldierCompanion ally)
        {
            if (!CanScan(ally) || !AtReader(ally.transform.position)) return;
            maxime = ally;
            maximeScanEnds = Time.time + 1.35f;
            InterfaceAudio.Play(InterfaceAudio.Cue.Confirm);
        }

        void Update()
        {
            if (!player || !left || !right || PhotoMode.CapturesInput) return;
            var keys = Keyboard.current;
            var pad = Gamepad.current;
            if (activeScan == this)
            {
                if (!view || player.IsDead || !player.isActiveAndEnabled || Time.timeScale <= 0f ||
                    keys?.escapeKey.wasPressedThisFrame == true || pad?.buttonEast.wasPressedThisFrame == true)
                    FinishScan(false);
                else if (Time.unscaledTime >= scanStart + ScanDuration) FinishScan(true);
            }
            else if (CanUseReader() && opening < .02f &&
                (keys?.eKey.wasPressedThisFrame == true || pad?.buttonWest.wasPressedThisFrame == true))
                BeginScan();

            if (!activeScan && opening < .02f && maximeScanEnds <= 0f &&
                Time.time >= nextCompanionCheck && AtReader(player.transform.position))
            {
                nextCompanionCheck = Time.time + .6f;
                bool playerInside = IsInside(player.transform.position);
                foreach (var ally in FindObjectsByType<MainHubFemaleSoldierCompanion>())
                {
                    if (!ally.isActiveAndEnabled || !AtReader(ally.transform.position) ||
                        IsInside(ally.transform.position) == playerInside) continue;
                    StartAllyScan(ally);
                    if (maximeScanEnds > 0f) break;
                }
            }
            if (maximeScanEnds > 0f && Time.time >= maximeScanEnds)
            {
                if (CanScan(maxime) && AtReader(maxime.transform.position))
                {
                    clearedGuest = maxime;
                    Authorize();
                }
                maximeScanEnds = 0f;
            }
            if (opening > 0f && (InDoorway(player.transform.position) ||
                (maxime && InDoorway(maxime.transform.position))))
                openUntil = Mathf.Max(openUntil, Time.time + 1f);

            float previous = opening;
            opening = Mathf.MoveTowards(opening, Time.time < openUntil ? 1f : 0f, Time.deltaTime * 1.85f);
            if (previous == 1f && opening < 1f) Play(SciFiSoundBank.Cue.DoorClose);
            float slide = Mathf.SmoothStep(0f, 2.08f, opening);
            left.localPosition = new Vector3(DoorX, 1.50f, -1.02f - slide);
            right.localPosition = new Vector3(DoorX, 1.50f, 1.02f + slide);
            SetIndicator(activeScan == this || maximeScanEnds > 0f ? ScanColor : opening > 0f ? GrantedColor : LockedColor);
        }

        bool InDoorway(Vector3 world)
        {
            var p = transform.InverseTransformPoint(world);
            return Mathf.Abs(p.x - DoorX) < 1f && Mathf.Abs(p.y) < 2f && Mathf.Abs(p.z) < 2.02f;
        }

        bool CanUseReader()
        {
            if (!player || !player.isActiveAndEnabled || player.IsDead || !player.PlayerCamera ||
                !player.PlayerCamera.isActiveAndEnabled || !player.IsGrounded || Time.timeScale <= 0f || !AtReader(player.transform.position)) return false;
            var input = player.GetComponent<PlayerInputHandler>();
            return input && input.CanProcessInput() && !input.ActivityCapturesInput;
        }

        internal bool HasGuestClearance(MainHubFemaleSoldierCompanion guest) => clearedGuest == guest;
        internal void ClearGuestClearance() => clearedGuest = null;

        void BeginScan(MainHubFemaleSoldierCompanion guest = null)
        {
            view = player.PlayerCamera;
            activeScan = this;
            scanStart = Time.unscaledTime;
            portraitGuest = guest;
            scanSide = IsInside(guest ? guest.transform.position : player.transform.position) ? -1f : 1f;
            if (guest)
            {
                portraitGuestWasEnabled = guest.enabled;
                guest.enabled = false;
                guest.ArriveWithPlayer(transform.TransformPoint(new Vector3(DoorX + scanSide * 1.43f, .04f, 0f)),
                    Quaternion.LookRotation(-transform.right * scanSide, transform.up));
            }
            cameraPosition = view.transform.localPosition;
            cameraRotation = view.transform.localRotation;
            cameraFov = view.fieldOfView;
            nearClip = view.nearClipPlane;
            player.CharacterVelocity = Vector3.zero;
            hud = GameObject.Find("GameHUD");
            hudWasActive = hud && hud.activeSelf;
            if (hudWasActive) hud.SetActive(false);
            var guns = player.GetComponent<PlayerWeaponsManager>();
            weaponView = guns && guns.WeaponCamera ? guns.WeaponCamera.gameObject : null;
            weaponsWereActive = weaponView && weaponView.activeSelf;
            if (weaponsWereActive) weaponView.SetActive(false);
            if (!guest) SpawnPortrait();
            InterfaceAudio.Play(InterfaceAudio.Cue.Confirm);
        }

        void SpawnPortrait()
        {
            var activities = player.GetComponent<PlayerCompanionActivities>();
            var prefab = activities ? activities.Avatar : null;
            if (!prefab)
            {
                var bike = InvasionTransportAsset.LoadTandem();
                prefab = bike ? bike.MountedPlayerAvatar : null;
            }
            if (!prefab) return;
            var stage = new GameObject("Captain retina scan portrait");
            stage.transform.SetParent(transform, false);
            stage.SetActive(false);
            portrait = stage;
            Vector3 position = new(DoorX + scanSide * 1.43f, .015f, 0f);
            stage.transform.SetLocalPositionAndRotation(position, Quaternion.Euler(0, -scanSide * 90f, 0));
            var actor = Instantiate(prefab, stage.transform, false);
            actor.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            foreach (var behaviour in actor.GetComponentsInChildren<MonoBehaviour>(true))
                if (behaviour.GetType().Namespace?.StartsWith("UMA", System.StringComparison.Ordinal) != true) behaviour.enabled = false;
            foreach (var col in actor.GetComponentsInChildren<Collider>(true)) col.enabled = false;
            foreach (var cam in actor.GetComponentsInChildren<Camera>(true)) cam.enabled = false;
            foreach (var listener in actor.GetComponentsInChildren<AudioListener>(true)) listener.enabled = false;
            foreach (var source in actor.GetComponentsInChildren<AudioSource>(true)) source.enabled = false;
            foreach (var animator in actor.GetComponentsInChildren<Animator>(true))
            {
                animator.applyRootMotion = false;
                animator.runtimeAnimatorController = null;
            }
            foreach (var rigid in actor.GetComponentsInChildren<Rigidbody>(true))
            {
                rigid.isKinematic = true;
                rigid.detectCollisions = false;
            }
            foreach (var mesh in actor.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                mesh.updateWhenOffscreen = true;
                mesh.forceRenderingOff = false;
            }
            var key = new GameObject("Retinal scanner light").AddComponent<Light>();
            key.transform.SetParent(stage.transform, false);
            key.transform.localPosition = new Vector3(.18f, 1.65f, .42f);
            key.range = 2.8f;
            key.intensity = 3.2f;
            key.color = ScanColor;
            stage.SetActive(true);
        }

        void LateUpdate()
        {
            if (activeScan != this || !view) return;
            float t = Mathf.Clamp01((Time.unscaledTime - scanStart) / ScanDuration);
            Vector3 center = transform.TransformPoint(new Vector3(DoorX + scanSide * 1.43f, 1.64f, 0f));
            var subject = portraitGuest ? portraitGuest.gameObject : portrait;
            var animator = subject ? subject.GetComponentInChildren<Animator>() : null;
            if (animator && animator.avatar && animator.avatar.isValid && animator.isHuman)
            {
                var head = animator.GetBoneTransform(HumanBodyBones.Head);
                var l = animator.GetBoneTransform(HumanBodyBones.LeftEye);
                var r = animator.GetBoneTransform(HumanBodyBones.RightEye);
                if (l && r) center = (l.position + r.position) * .5f;
                else if (head) center = head.position + transform.up * .075f;
            }
            if (!subject)
            {
                Vector3 target = transform.TransformPoint(new Vector3(DoorX + scanSide * .20f, 1.51f, 2.07f));
                Vector3 eye = target + transform.right * scanSide * .72f - transform.forward * .50f;
                view.fieldOfView = 42f;
                view.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(target - eye, transform.up));
                return;
            }
            Vector3 angle = -transform.right * scanSide * Mathf.Lerp(.70f, .40f, t) +
                transform.forward * Mathf.Lerp(.26f, .075f, t) + transform.up * .025f;
            view.nearClipPlane = .025f;
            view.fieldOfView = 35f;
            view.transform.SetPositionAndRotation(center + angle, Quaternion.LookRotation(-angle, transform.up));
        }

        void FinishScan(bool authorized)
        {
            if (activeScan != this) return;
            activeScan = null;
            if (view)
            {
                view.transform.SetLocalPositionAndRotation(cameraPosition, cameraRotation);
                view.fieldOfView = cameraFov;
                view.nearClipPlane = nearClip;
            }
            if (hud && hudWasActive) hud.SetActive(true);
            if (weaponView && weaponsWereActive) weaponView.SetActive(true);
            if (portrait)
            {
                portrait.SetActive(false);
                Destroy(portrait);
            }
            var guest = portraitGuest;
            portraitGuest = null;
            if (guest)
            {
                guest.enabled = portraitGuestWasEnabled;
                if (authorized) clearedGuest = guest;
                else companionPortraitRetry = Time.unscaledTime + 4f;
            }
            if (!authorized) return;
            Authorize();
            if (guest || scanSide < 0f) return;
            foreach (var ally in FindObjectsByType<MainHubFemaleSoldierCompanion>())
            {
                if (!CanScan(ally) || IsInside(ally.transform.position) ||
                    (ally.transform.position - player.transform.position).sqrMagnitude > 36f) continue;
                BeginScan(ally);
                break;
            }
        }

        void Authorize()
        {
            openUntil = Time.time + 6f;
            Play(SciFiSoundBank.Cue.Unlock);
            Play(SciFiSoundBank.Cue.DoorOpen);
        }

        void Play(SciFiSoundBank.Cue cue)
        {
            var clip = SciFiSoundBank.Get(cue);
            if (sound && clip) sound.PlayOneShot(clip, .7f);
        }

        void SetIndicator(Color color)
        {
            if (!indicator) return;
            indicator.SetColor("_EmissionColor", color * 2.1f);
            indicator.color = color;
            if (readerLight) readerLight.localScale = new Vector3(.64f, activeScan == this || maximeScanEnds > 0f ? .21f : .07f, .11f);
        }

        void OnDisable() => FinishScan(false);

        void OnGUI()
        {
            if (activeScan == this)
            {
                float t = Mathf.Clamp01((Time.unscaledTime - scanStart) / ScanDuration);
                float width = Screen.width, height = Screen.height;
                Color before = GUI.color;
                GUI.color = Color.black;
                GUI.DrawTexture(new Rect(0, 0, width, height * .11f), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(0, height * .89f, width, height * .11f), Texture2D.whiteTexture);
                GUI.color = t > .82f ? GrantedColor : new Color(.30f, .86f, 1f, .65f);
                GUI.DrawTexture(new Rect(width * .36f, height * Mathf.Lerp(.30f, .65f, t), width * .28f, 2f), Texture2D.whiteTexture);
                GUI.color = before;
                string subject = portraitGuest ? portraitGuest.GetComponent<CompanionBedSleep>().CompanionName.ToUpperInvariant() : "MAXIMUS";
                ReadableGameText.DrawNotice((t > .82f ? "IDENTITY CONFIRMED  ·  " : "RETINAL SCAN  ·  ") + subject, .93f);
            }
            else if (CanUseReader() && opening < .02f)
                ReadableGameText.DrawNotice(maximeScanEnds > 0f && maxime ?
                    "RETINAL SCAN  ·  " + maxime.GetComponent<CompanionBedSleep>().CompanionName.ToUpperInvariant() :
                    "E / X  ·  Scan eyes to unlock", .76f);
        }
    }
}
