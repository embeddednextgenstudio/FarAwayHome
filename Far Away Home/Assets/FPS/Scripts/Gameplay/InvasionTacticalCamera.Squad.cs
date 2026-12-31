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
        float coverStance, coverLean;
        Vector3 peekHome, peekGoal;
        bool peekingCorner, returningToCover;
        internal float OrbitYaw => orbitYaw;
        float switchUntil;
        string switchNotice;
        static InvasionTacticalCamera swapped;
        internal static bool PartnerDrivingPlayer => swapped && swapped.ControllingPartner;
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
        internal static bool BlocksFire => active && active.InCover && !active.CanFireFromCover;
        bool CanFireFromCover => input.GetAimInputHeld() && !player.IsCrouching &&
            (lowCover ? eyes.transform.position.y > cover.bounds.max.y + .05f :
                peekingCorner && !returningToCover && !WallAt(Feet));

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
            if (player.IsGrounded && !InCover && input.GetCrouchInputDown() && Time.time-dodgeStart>.85f)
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
            else player.SetCoverCrouch(!peek && crouchedBeforeCover);
            if (!peek) input.RequireFireRelease();
        }

        internal void ToggleView()
        {
            if (!CanUseView()) return;
            switchPending = false;
            switchNotice = null;
            if (thirdPerson)
            {
                transform.Rotate(0f, orbitYaw, 0f, Space.Self);
                LeaveCover();
                ReleaseCamera();
            }
            thirdPerson = !thirdPerson;
            orbitYaw = 0f;
            nextViewAttempt = 0f;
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

        internal bool TryCoverFromOrder() => thirdPerson && active == this && (InCover || TryCover());

        bool CoverCandidate(out RaycastHit hit)
        {
            Vector3 direction = Vector3.ProjectOnPlane(eyes.transform.forward, Vector3.up).normalized;
            Vector3 origin = Feet + Vector3.up * .74f;
            if (FindWall(origin, direction, 1.65f, out hit)) return true;
            if (FindWall(origin, Quaternion.AngleAxis(-45f, Vector3.up) * direction, 1.25f, out hit)) return true;
            return FindWall(origin, Quaternion.AngleAxis(45f, Vector3.up) * direction, 1.25f, out hit);
        }

        bool TryCover()
        {
            if (!CoverCandidate(out var hit)) return false;
            Vector3 origin = Feet + Vector3.up * .74f;
            Vector3 normal = Vector3.ProjectOnPlane(hit.normal, Vector3.up).normalized;
            Vector3 target = origin + normal * (capsule.radius + .08f - Vector3.Dot(origin - hit.point, normal));
            Vector3 delta = Vector3.ProjectOnPlane(target - origin, Vector3.up);
            if (delta.magnitude > 1.25f || !CityStreet.LocalGround(transform, Feet + delta, .26f, .35f, out _))
                return false;
            bool low = !FindWall(target + Vector3.up * .8f, -normal, capsule.radius + .25f, out _);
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
            peekingCorner = returningToCover = false;
            Vector3 tangent = Vector3.Cross(normal, Vector3.up);
            if (!WallAt(Feet + tangent * .65f)) shoulderSide = 1;
            else if (!WallAt(Feet - tangent * .65f)) shoulderSide = -1;
            player.StopCoverMomentum();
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
                if (!hit.collider || hit.distance >= nearest || hit.transform.IsChildOf(transform) ||
                    hit.rigidbody || hit.collider.GetComponentInParent<Actor>() ||
                    hit.collider.GetComponentInParent<Damageable>()) continue;
                nearest = hit.distance;
                wall = hit;
            }
            return wall.collider && Mathf.Abs(wall.normal.y) < .25f;
        }

        bool WallAt(Vector3 foot)
        {
            return FindWall(foot + Vector3.up * .74f, -wallNormal, capsule.radius + .38f, out var hit) &&
                Vector3.Dot(hit.normal, wallNormal) > .85f;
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
            Vector3 tangent = Vector3.Cross(wallNormal, Vector3.up);
            float lateral = Vector3.Dot(move, tangent);
            bool aiming = input.GetAimInputHeld();
            if (peekingCorner)
            {
                if (!aiming || lateral * shoulderSide < -.25f) returningToCover = true;
                Vector3 destination = returningToCover ? peekHome : peekGoal;
                Vector3 remaining = Vector3.ProjectOnPlane(destination - Feet, Vector3.up);
                if (remaining.sqrMagnitude < .001f)
                {
                    if (returningToCover) peekingCorner = returningToCover = false;
                    return Vector3.zero;
                }
                Vector3 step = Vector3.ClampMagnitude(remaining, 3.8f * Time.deltaTime);
                Vector3 before = Feet;
                capsule.Move(step);
                if (step.sqrMagnitude > .0001f && (Feet - before).sqrMagnitude < .00001f)
                {
                    if (returningToCover) LeaveCover();
                    else returningToCover = true;
                }
                return Vector3.zero;
            }
            if (Mathf.Abs(lateral) > .1f) shoulderSide = lateral < 0f ? -1 : 1;
            Vector3 edge = tangent * shoulderSide;
            if (aiming && !lowCover && !WallAt(Feet + edge * .55f))
            {
                Vector3 step = edge * .65f;
                if (CityStreet.LocalGround(transform, Feet + step, .25f, .32f, out _) &&
                    CityStreet.ClearBody(transform, Feet + step))
                {
                    peekHome = Feet;
                    peekGoal = Feet + step;
                    player.StopCoverMomentum();
                    peekingCorner = true;
                    return Vector3.zero;
                }
            }
            if (!WallAt(Feet))
            {
                LeaveCover();
                return move;
            }
            if (!WallAt(Feet + tangent * lateral * .14f))
            {
                player.StopCoverMomentum();
                return Vector3.zero;
            }
            return tangent * lateral * .64f;
        }

        void LeaveCover()
        {
            if (wallNormal == Vector3.zero) return;
            cover = null;
            peekingCorner = returningToCover = false;
            coverStance = coverLean = 0f;
            wallNormal = Vector3.zero;
            if (player && capsule && capsule.enabled) player.SetCoverCrouch(crouchedBeforeCover);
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
            if (!avatarAnimator || !avatarAnimator.isHuman) return;
            bool tucked = InCover && !CanFireFromCover;
            coverStance = Mathf.MoveTowards(coverStance, tucked ? 1f : 0f, Time.deltaTime * 7f);
            coverLean = Mathf.MoveTowards(coverLean, peekingCorner && !returningToCover ? shoulderSide : 0f,
                Time.deltaTime * 7f);
            if (InCover)
            {
                Vector3 tangent = Vector3.Cross(wallNormal, Vector3.up) * shoulderSide;
                Vector3 facing = lowCover ? tangent - wallNormal * .65f : wallNormal + tangent * .55f;
                avatar.transform.rotation = Quaternion.Slerp(player.transform.rotation,
                    Quaternion.LookRotation(facing, Vector3.up), coverStance);
                avatar.transform.position -= wallNormal * (.12f * coverStance);
                avatar.transform.rotation *= Quaternion.Euler(0f, 0f, -coverLean * 9f);
            }
            if (!player.IsCrouching && (!InCover || coverStance <= 0f)) return;
            var hips = avatarAnimator.GetBoneTransform(HumanBodyBones.Hips);
            if (!hips) return;
            float drop = player.IsCrouching ? .28f : 0f;
            if (InCover) drop = Mathf.Lerp(drop, lowCover ? .47f : .19f, coverStance);
            var body = avatar.transform;
            hips.position -= Vector3.up * drop + body.forward * (InCover ? .09f * coverStance : 0f);
            var spine = avatarAnimator.GetBoneTransform(HumanBodyBones.Spine);
            if (spine && InCover)
                spine.rotation = Quaternion.AngleAxis((lowCover ? 48f : 13f) * coverStance, body.right) * spine.rotation;
            BendLeg(leftLeg, leftSole, -1f);
            BendLeg(rightLeg, rightSole, 1f);
        }

        void BendLeg(CompanionRinseMotion.Limb leg, Transform sole, float side)
        {
            if (!sole || leg == null || !leg.End.Bone) return;
            Vector3 foot = leg.End.Bone.position;
            foot.y += Feet.y + soleClearance - sole.position.y;
            Vector3 outward = avatar.transform.right * side;
            if (InCover) foot += outward * (.09f * coverStance);
            leg.Reach(foot, avatar.transform.forward + outward * .35f, true);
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
            if (player.IsGrounded && !Dodging && (InCover || CoverCandidate(out _)))
            {
                string key = input.UsesGamepad ? "A" : "Space";
                string hint = !InCover ? $"{key} to take cover" :
                    lowCover ? $"Hold aim to peek   ·   {key} to leave" : $"Aim and move to the edge   ·   {key} to leave";
                GUI.Box(new Rect(Screen.width * .5f - 145f, Screen.height * .76f, 290f, 29f), hint);
            }
            if (Time.unscaledTime > selectorUntil && !InCover) return;
            float scale = Mathf.Clamp(Screen.height / 900f, .72f, 1.6f);
            var previous = GUI.color;
            float x = Screen.width - 210f * scale, y = Screen.height - 180f * scale;
            GUI.Label(new Rect(x - 155f * scale, y - 100f * scale, 310f * scale, 30f * scale),
                switchNotice ?? ((partner ? "MAXIME" : "MAXIMUS") + (InCover ? "  /  COVER" : "") +
                (input.UsesGamepad ? "  ·  Y Switch" : "  ·  X Switch")), GUI.skin.box);
            if (Time.unscaledTime > selectorUntil) return;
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
