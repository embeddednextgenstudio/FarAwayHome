using System.Collections.Generic;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FarAwayHome.Gameplay
{
    internal sealed partial class InvasionTacticalCamera
    {
        bool thirdPerson;
        internal bool ThirdPersonRequested => thirdPerson;
        bool switchPending;
        float orbitYaw;
        Vector3 dodgeDirection;
        float dodgeStart = -10f;
        const float DodgeDuration = .42f;
        internal bool Dodging => active == this && Time.time - dodgeStart < DodgeDuration;
        bool sliding, slideToCover;
        bool restoreStanding;
        float leanAmount;
        internal float OrbitYaw => orbitYaw;
        float switchUntil;
        string switchNotice;
        static InvasionTacticalCamera swapped;
        internal bool ControllingPartner => partnerModel;
        internal static bool IsControlledPartner(Component subject) => swapped && swapped.partner && subject &&
            subject.transform.IsChildOf(swapped.partner.transform);
        int shoulderSide = 1;
        int jumpFrame = -1;
        float selectorUntil;
        Vector3 wallNormal;
        Collider cover;
        bool lowCover, crouchedBeforeCover;
        MainHubFemaleSoldierCompanion partner;
        GameObject partnerModel;
        PenalColonyActor partnerMotion;
        Transform partnerGun;
        Vector3 partnerLast;
        readonly List<Renderer> hidden = new();
        int maximusSlot = -1, maximeSlot = -1;

        internal bool InCover => cover;
        internal bool ConsumedJump => jumpFrame == Time.frameCount;
        internal static bool QuickSelect => active && active.thirdPerson && active.CanUseView();
        internal static bool BlocksFire => active && active.InCover && !active.input.GetAimInputHeld();

        internal void ReadSquadControls()
        {
            if (!CanUseView() || input.IsRebinding) return;
            var keys = Keyboard.current;
            var pad = Gamepad.current;
            if (keys?.zKey.wasPressedThisFrame == true) ToggleView();
            if (keys?.xKey.wasPressedThisFrame == true) RequestSwitch();
            if (switchPending)
            {
                if (!player.IsGrounded) switchUntil += Time.unscaledDeltaTime;
                if (Time.unscaledTime > switchUntil)
                {
                    switchPending = false;
                    switchNotice = partnerModel ? "Move closer to open ground" : "Maxime must be on foot, free and within 25 m";
                    selectorUntil = Time.unscaledTime + 2f;
                }
                else if ((active == this || partnerModel && !thirdPerson) && player.IsGrounded)
                {
                    LeaveCover();
                    if (partnerModel) EndPartnerControl(true);
                    else StartPartnerControl();
                }
            }
            if (!thirdPerson || active != this) return;
            if (player.IsGrounded && input.GetCrouchInputDown() && Time.time-dodgeStart>.85f)
            {
                var move=input.GetMoveInput();
                bool sidestep=Mathf.Abs(move.x)>.65f && Mathf.Abs(move.z)<.55f;
                bool slide=!InCover && move.z>.65f && input.GetSprintInputHeld();
                if (sidestep || slide)
                {
                    LeaveCover();
                    sliding=slide;
                    restoreStanding=slide && !player.IsCrouching;
                    if (slide) player.SetCoverCrouch(true);
                    dodgeDirection=Quaternion.Euler(0,orbitYaw,0)*(slide?transform.forward:transform.right*Mathf.Sign(move.x));
                    dodgeStart=Time.time;
                    slideToCover=slide;
                }
            }
            if (slideToCover && (!Dodging || !player.IsGrounded))
            {
                slideToCover=false;
                if (restoreStanding) player.SetCoverCrouch(false);
                if (player.IsGrounded) TryCover();
            }
            if (keys?.leftAltKey.wasPressedThisFrame == true || pad?.leftStickButton.wasPressedThisFrame == true && input.GetAimInputHeld())
                shoulderSide = -shoulderSide;
            if (input.GetSelectWeaponInput() > 0) selectorUntil = Time.unscaledTime + 2f;
            if (!player.IsGrounded || !cover && wallNormal != Vector3.zero) LeaveCover();
            if (!player.IsGrounded) return;
            if (input.GetJumpInputDown() && !Dodging)
            {
                if (InCover)
                {
                    LeaveCover();
                    jumpFrame = Time.frameCount;
                }
                else if (TryCover()) jumpFrame = Time.frameCount;
            }
            if (!InCover) return;
            bool peek = input.GetAimInputHeld();
            if (lowCover) player.SetCoverCrouch(!peek);
            if (!peek) input.RequireFireRelease();
        }

        internal void ToggleView()
        {
            if (!CanUseView()) return;
            switchPending = false;
            switchNotice = null;
            thirdPerson = !thirdPerson;
            orbitYaw = 0f;
            selectorUntil = Time.unscaledTime + 3f;
        }

        internal void RequestSwitch()
        {
            if (!CanUseView()) return;
            if (!partnerModel) thirdPerson = true;
            switchPending = true;
            switchUntil = Time.unscaledTime + (active == this || partnerModel ? 1.5f : 20f);
            switchNotice = null;
        }

        internal float UpdateOrbit(float yaw, Vector3 movement)
        {
            if (active != this || !thirdPerson)
            {
                orbitYaw = 0f;
                transform.Rotate(0f, yaw, 0f, Space.Self);
                return 0f;
            }
            orbitYaw = Mathf.DeltaAngle(0f, orbitYaw + yaw);
            bool aiming = input.GetAimInputHeld() || input.GetFireInputHeld();
            if (aiming || InCover || movement.sqrMagnitude > .01f)
            {
                float turn = aiming || InCover ? orbitYaw : Mathf.MoveTowards(0f, orbitYaw, 540f * Time.deltaTime);
                transform.Rotate(0f, turn, 0f, Space.Self);
                orbitYaw -= turn;
            }
            return orbitYaw;
        }

        internal bool TryCoverFromOrder() => active == this && (InCover || TryCover());

        bool TryCover()
        {
            Vector3 direction = Vector3.ProjectOnPlane(eyes.transform.forward, Vector3.up).normalized;
            Vector3 origin = Feet + Vector3.up * .74f;
            if (!FindWall(origin, direction, 1.65f, out var hit)) return false;
            Vector3 normal = Vector3.ProjectOnPlane(hit.normal, Vector3.up).normalized;
            Vector3 target = hit.point + normal * (capsule.radius + .08f);
            Vector3 delta = Vector3.ProjectOnPlane(target - origin, Vector3.up);
            if (delta.magnitude > 1.25f || !CityStreet.LocalGround(transform, Feet + delta, .26f, .35f, out _))
                return false;
            bool low = !FindWall(origin + Vector3.up * .8f, direction, hit.distance + .2f, out _);
            crouchedBeforeCover = player.IsCrouching;
            if (low && !player.SetCoverCrouch(true)) return false;
            capsule.Move(delta);
            if (Vector3.Distance(Feet + Vector3.up * .74f, target) > .3f)
            {
                player.SetCoverCrouch(crouchedBeforeCover);
                return false;
            }
            cover = hit.collider;
            wallNormal = normal;
            lowCover = low;
            return true;
        }

        bool FindWall(Vector3 origin, Vector3 direction, float distance, out RaycastHit wall)
        {
            wall = default;
            float nearest = distance;
            int count = Physics.RaycastNonAlloc(origin, direction, shoulderHits, distance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var hit = shoulderHits[i];
                if (!hit.collider || hit.distance >= nearest || hit.transform.IsChildOf(transform)) continue;
                nearest = hit.distance;
                wall = hit;
            }
            return wall.collider && !wall.rigidbody && Mathf.Abs(wall.normal.y) < .25f &&
                !wall.collider.GetComponentInParent<Actor>() && !wall.collider.GetComponentInParent<Damageable>();
        }

        internal Vector3 ConstrainMovement(Vector3 move)
        {
            if (Dodging && player.IsGrounded) return dodgeDirection;
            if (!InCover) return move;
            if (Vector3.Dot(move, wallNormal) > .65f)
            {
                LeaveCover();
                return move;
            }
            Vector3 along = Vector3.ProjectOnPlane(move, wallNormal);
            Vector3 probe = Feet + Vector3.up * .74f + along * .12f;
            if (!FindWall(probe, -wallNormal, capsule.radius + .38f, out var hit) ||
                Vector3.Dot(hit.normal, wallNormal) < .85f)
            {
                if (input.GetAimInputHeld() && !lowCover)
                {
                    // Allow a short step around the end of a tall wall while aiming.
                    var edge = Feet + Vector3.up * .74f - along.normalized * (capsule.radius + .22f);
                    return FindWall(edge, -wallNormal, capsule.radius + .38f, out _) ? along * .42f : Vector3.zero;
                }
                LeaveCover();
                return move;
            }
            return along * .64f;
        }

        void LeaveCover()
        {
            if (wallNormal == Vector3.zero) return;
            cover = null;
            wallNormal = Vector3.zero;
            if (player && capsule && capsule.enabled && lowCover) player.SetCoverCrouch(crouchedBeforeCover);
            lowCover = false;
        }

        internal Vector3 DodgeVelocity(Vector3 normalVelocity)
        {
            if (!Dodging || !player.IsGrounded) return normalVelocity;
            float t=(Time.time-dodgeStart)/DodgeDuration;
            return dodgeDirection * Mathf.Lerp(sliding?10f:7.5f,2f,t);
        }

        void PoseDodge()
        {
            if (!Dodging) return;
            float t=(Time.time-dodgeStart)/DodgeDuration;
            float lean=Mathf.Sin(t*Mathf.PI)*Vector3.Dot(dodgeDirection,avatar.transform.right);
            ApplyEvadePose(avatar.transform,lean,sliding ? Mathf.Sin(t*Mathf.PI) : 0f);
        }

        internal static void ApplyEvadePose(Transform body,float lean,float slide)
        {
            body.rotation *= Quaternion.Euler(8f*Mathf.Abs(lean)+slide*15f,0,-24f*lean);
            body.position -= Vector3.up*(.15f*Mathf.Abs(lean)+.08f*slide);
        }

        void PoseCover()
        {
            leanAmount=Mathf.MoveTowards(leanAmount,InCover && !lowCover && input.GetAimInputHeld() ? shoulderSide : 0,
                Time.deltaTime*6f);
            if (Mathf.Abs(leanAmount)>.01f) avatar.transform.rotation *= Quaternion.Euler(0,0,-leanAmount*12f);
            if (!player.IsCrouching || !avatarAnimator || !avatarAnimator.isHuman) return;
            var hips = avatarAnimator.GetBoneTransform(HumanBodyBones.Hips);
            if (!hips) return;
            hips.position -= Vector3.up * .28f;
            BendLeg(HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, leftSole);
            BendLeg(HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, rightSole);
        }

        void BendLeg(HumanBodyBones thigh, HumanBodyBones shin, HumanBodyBones foot, Transform sole)
        {
            PenalColonyActor.SolveLeg(avatarAnimator.GetBoneTransform(thigh), avatarAnimator.GetBoneTransform(shin),
                avatarAnimator.GetBoneTransform(foot), sole, Feet.y + soleClearance);
        }

        void StartPartnerControl()
        {
            if (!player.IsGrounded || !avatar || !avatarMotion) return;
            var missionAlly = MarsInvasion.MissionPartner(player);
            foreach (var ally in FindObjectsByType<MainHubFemaleSoldierCompanion>())
            {
                if (missionAlly ? ally != missionAlly : !MaximeVoice.IsMaxime(ally) || !ally.isActiveAndEnabled) continue;
                if (ally.TryGetComponent<CompanionBedSleep>(out var activity) &&
                    (!activity.IsPhotoAvailable || !activity.CanSpeakGameplay)) continue;
                if (!ally.TryGetComponent<Health>(out var health) || health.CurrentHealth <= 0 ||
                    (transform.position - ally.transform.position).sqrMagnitude > 625f) continue;
                var rig = ally.GetComponent<Animator>();
                if (!rig || !rig.isHuman || !rig.avatar || !rig.avatar.isValid) continue;
                if (!CityStreet.LocalGround(ally.transform, ally.transform.position, .8f, 1.25f, out var foot)) continue;
                if (!CityStreet.ClearBody(ally.transform, foot) && !FindOpenFoot(ally.transform, foot, out foot)) continue;
                var visual = CompanionCinematicVisual.Create(ally.gameObject);
                partner = ally;
                swapped = this;
                partnerModel = avatar;
                partnerMotion = avatarMotion;
                partnerLast = Feet;
                foreach (var renderer in ally.GetComponentsInChildren<Renderer>())
                {
                    if (renderer.forceRenderingOff) continue;
                    renderer.forceRenderingOff = true;
                    hidden.Add(renderer);
                }
                var heading = ally.transform.rotation;
                ally.ArriveWithPlayer(Feet, transform.rotation);
                player.TransferControl(foot, Quaternion.Euler(0, heading.eulerAngles.y, 0));
                SetPlayerVisual(visual);
                switchPending = false;
                orbitYaw = 0f;
                maximusSlot = weapons.ActiveWeaponIndex;
                RestoreSlot(maximeSlot);
                selectorUntil = Time.unscaledTime + 2f;
                return;
            }
        }

        static bool FindOpenFoot(Transform actor, Vector3 origin, out Vector3 foot)
        {
            for (int i = 0; i < 8; i++)
            {
                var sample = origin + Quaternion.Euler(0, i * 45f, 0) * Vector3.forward * .65f;
                if (CityStreet.LocalGround(actor, sample, .3f, .4f, out foot) && CityStreet.ClearBody(actor, foot))
                    return true;
            }
            foot = origin;
            return false;
        }

        void SetPlayerVisual(GameObject visual)
        {
            if (jetpack) jetpack.ShowThirdPersonPack(null, null);
            if (heldGun) Destroy(heldGun.gameObject);
            heldGun = heldMuzzle = null;
            shownWeapon = null;
            avatar = visual;
            avatar.transform.SetParent(transform, true);
            avatarMotion = avatar.GetComponent<PenalColonyActor>();
            avatarAnimator = null;
            bodyRenderer = null;
            nextRigProbe = 0;
            currentBoomDistance = 0;
            lastPosition = Feet;
        }

        void RestoreSlot(int slot)
        {
            if (slot >= 0 && weapons.GetWeaponAtSlotIndex(slot)) weapons.SwitchToWeaponIndex(slot, true);
        }

        void UpdatePartner()
        {
            if (!partnerModel || !partner) return;
            if (!partnerModel.activeSelf) partnerModel.SetActive(true);
            var position = partner.transform.position;
            partnerModel.transform.SetPositionAndRotation(position, partner.transform.rotation);
            var pilot = partnerModel.GetComponentInChildren<Animator>();
            if (pilot && pilot.transform != partnerModel.transform)
                pilot.transform.SetPositionAndRotation(position, partner.transform.rotation);
            if (partnerMotion) partnerMotion.SetLocomotion(Vector3.Distance(position, partnerLast) / Mathf.Max(.001f, Time.deltaTime));
            partnerLast = position;
            if (!partnerGun)
            {
                if (!pilot || !pilot.isHuman) return;
                var hand = pilot.GetBoneTransform(HumanBodyBones.RightHand);
                if (!hand) return;
                partnerGun = new GameObject("Maximus · partner weapon").transform;
                partnerGun.SetParent(hand, false);
                var gun = weapons.GetWeaponAtSlotIndex(maximusSlot);
                if (gun) FAHArmoryPresentation.Build(partnerGun, gun.WeaponName);
            }
            partnerGun.rotation = Quaternion.LookRotation(partner.transform.forward, Vector3.up);
            partnerGun.position = partnerGun.parent.position - partnerGun.rotation * FAHArmoryPresentation.HandGrip;
        }

        void EndPartnerControl(bool exchange)
        {
            LeaveCover();
            if (exchange && partner && player && capsule.enabled && player.IsGrounded)
            {
                var position = partner.transform.position;
                if (!CityStreet.LocalGround(partner.transform, position, .8f, 1.25f, out position)) return;
                if (!CityStreet.ClearBody(partner.transform, position) && !FindOpenFoot(partner.transform, position, out position)) return;
                var heading = partner.transform.rotation;
                partner.ArriveWithPlayer(Feet, transform.rotation);
                player.TransferControl(position, Quaternion.Euler(0, heading.eulerAngles.y, 0));
            }
            switchPending = false;
            orbitYaw = 0f;
            foreach (var renderer in hidden) if (renderer) renderer.forceRenderingOff = false;
            hidden.Clear();
            if (partnerGun) Destroy(partnerGun.gameObject);
            partnerGun = null;
            if (avatar) Destroy(avatar);
            SetPlayerVisual(partnerModel);
            partnerModel = null;
            partner = null;
            partnerMotion = null;
            if (weapons)
            {
                maximeSlot = weapons.ActiveWeaponIndex;
                if (exchange) RestoreSlot(maximusSlot);
            }
            selectorUntil = Time.unscaledTime + 2f;
        }

        void OnGUI()
        {
            if (active != this || !QuickSelect || Event.current.type != EventType.Repaint) return;
            if (Time.unscaledTime > selectorUntil && !InCover) return;
            float scale = Mathf.Clamp(Screen.height / 900f, .72f, 1.6f);
            var previous = GUI.color;
            float x = Screen.width - 210f * scale, y = Screen.height - 180f * scale;
            GUI.Label(new Rect(x - 155f * scale, y - 100f * scale, 310f * scale, 30f * scale),
                switchNotice ?? ((partner ? "MAXIME" : "MAXIMUS") + (InCover ? "  /  COVER" : "") +
                (input.UsesGamepad ? "  ·  Y Switch" : "  ·  X Switch")), GUI.skin.box);
            for (int i = 0; i < 4; i++)
            {
                var weapon = weapons.GetWeaponAtSlotIndex(i);
                float dx = i == 0 ? -88f : i == 1 ? 88f : 0f;
                float dy = i == 2 ? 36f : i == 3 ? -36f : 0f;
                GUI.color = weapons.ActiveWeaponIndex == i ? new Color(.22f, .96f, 1f) : Color.white;
                string label = input.UsesGamepad ? (i == 0 ? "←" : i == 1 ? "→" : i == 2 ? "↓" : "↑") : (i + 1).ToString();
                GUI.Box(new Rect(x + (dx - 65f) * scale, y + (dy - 16f) * scale, 130f * scale, 32f * scale),
                    label + "  " + (weapon ? weapon.WeaponName : "—"));
            }
            GUI.color = previous;
        }
    }
}
