using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace FarAwayHome.Gameplay
{
    [DefaultExecutionOrder(1000)]
    internal sealed partial class InvasionTacticalCamera : MonoBehaviour
    {
        static InvasionTacticalCamera active;
        PlayerCharacterController player;
        Camera chase, eyes, weapon;
        int worldMask;
        bool weaponEnabled;
        float currentBoomDistance;
        float nextViewAttempt;
        Skybox chaseSky;
        GameObject avatar;
        PlayerInputHandler input;
        Animator avatarAnimator;
        PlayerWeaponsManager weapons;
        WeaponController shownWeapon;
        Transform heldGun, heldMuzzle;
        CompanionRinseMotion.Limb rightArm, leftArm;
        CompanionRinseMotion.Limb leftLeg, rightLeg;
        Jetpack jetpack;
        float flightPose;
        Avatar avatarRig;
        Transform leftSole, rightSole;
        float soleClearance;
        PenalColonyActor avatarMotion;
        Vector3 lastPosition;
        float nextRigProbe;
        int visibleOutfit = -1;
        string visibleClothing;
        CharacterController capsule;
        Renderer bodyRenderer;
        readonly RaycastHit[] shoulderHits = new RaycastHit[16];
        readonly RaycastHit[] aimHits = new RaycastHit[32];

        Vector3 Feet
        {
            get
            {
                Vector3 point = player.transform.position;
                if (capsule && capsule.enabled) point.y = capsule.bounds.min.y + .03f;
                return point;
            }
        }

        internal static Camera WorldView => active ? active.chase : null;
        internal static Transform VisualMuzzle(WeaponController equipped) =>
            active && active.shownWeapon == equipped && active.heldGun && active.heldGun.gameObject.activeInHierarchy
                ? active.heldMuzzle : null;

        internal bool OwnsAvatar(Transform visual) => avatar && visual.IsChildOf(avatar.transform);
        internal static InvasionTacticalCamera Install(PlayerCharacterController actor)
        {
            if (!actor) return null;
            if (!actor.TryGetComponent<InvasionTacticalCamera>(out var view))
                view = actor.gameObject.AddComponent<InvasionTacticalCamera>();
            view.TrackPlayer(actor);
            return view;
        }
        internal void TrackPlayer(PlayerCharacterController actor)
        {
            if (!actor) return;
            player = actor;
            capsule = actor.GetComponent<CharacterController>();
            weapons = actor.GetComponent<PlayerWeaponsManager>();
            input = actor.GetComponent<PlayerInputHandler>();
            jetpack = actor.GetComponent<Jetpack>();
        }
        internal void Suspend()
        {
            if (partnerModel) EndPartnerControl(false);
            HideView();
        }

        void Update()
        {
            rightArm?.Restore();
            leftArm?.Restore();
            leftLeg?.Restore();
            rightLeg?.Restore();
        }

        bool CanUseView() => player && player.isActiveAndEnabled && !player.IsDead && !player.PickupSeat &&
            !player.IsSwimming && capsule && capsule.enabled && player.PlayerCamera && player.PlayerCamera.isActiveAndEnabled &&
            !MarsInvasion.CapturesInput && !DialogueCloseUp.IsActive && !PhotoMode.IsActive &&
            Time.timeScale > 0f && input && input.CanProcessInput() && !input.ActivityCapturesInput;

        void LateUpdate()
        {
            if (!thirdPerson || !CanUseView())
            {
                HideView();
                return;
            }
            if (Time.unscaledTime < nextViewAttempt) return;

            // The rider prefab builds its UMA mesh asynchronously. Keep the first-person
            // camera and weapon visible until there is a body for the chase camera.
            if (!avatar || !avatar.activeSelf) ShowAvatar();
            if (!avatar) return;
            Vector3 position = Feet;
            avatar.transform.SetPositionAndRotation(position, player.transform.rotation);
            UpdatePartner();
            if (bodyRenderer && (!bodyRenderer.enabled || !bodyRenderer.gameObject.activeInHierarchy)) bodyRenderer = null;
            if ((!bodyRenderer || !avatarAnimator || avatarAnimator.avatar != avatarRig) &&
                Time.unscaledTime >= nextRigProbe)
            {
                nextRigProbe = Time.unscaledTime + .1f;
                PrepareAvatar();
            }
            if (!bodyRenderer || !avatarAnimator || !avatarAnimator.avatar || !avatarAnimator.avatar.isValid)
            {
                ReleaseCamera();
                lastPosition = position;
                return;
            }

            // Locomotion clips can move the nested UMA root independently of its display.
            // Keep the visual driven by the controller, including during mission warps.
            if (avatarAnimator.transform != avatar.transform)
                avatarAnimator.transform.SetPositionAndRotation(position, player.transform.rotation);
            // Align the animated soles to the controller after animation evaluation.
            // Correct the whole visual, leaving the skeleton pose and gameplay capsule alone.
            if (leftSole && rightSole)
            {
                float lowestSole = Mathf.Min(leftSole.position.y, rightSole.position.y);
                avatar.transform.position += Vector3.up * (position.y + soleClearance - lowestSole);
            }
            PoseCover();
            PoseFlight();
            if (active != this) Engage();
            if (active != this) return;
            UpdateHeldGun();
            FramePlayer();
            if (active != this) return;
            int outfit = FreeRoamEconomy.Instance ? FreeRoamEconomy.Instance.Data.playerOutfit : 0;
            string clothing = FreeRoamEconomy.Instance ? FreeRoamEconomy.Instance.Data.wornPlayerClothing : null;
            if (!partner && (outfit != visibleOutfit || clothing != visibleClothing))
            {
                MountedVehicleCrew.ConfigurePlayerVisual(avatar);
                visibleOutfit = outfit;
                visibleClothing = clothing;
            }
            if (avatarMotion)
                avatarMotion.SetLocomotion(Vector3.ProjectOnPlane(position - lastPosition, Vector3.up).magnitude /
                    Mathf.Max(Time.deltaTime, .001f));
            lastPosition = position;
        }

        void PrepareAvatar()
        {
            foreach (var renderer in avatar.GetComponentsInChildren<Renderer>())
            {
                renderer.gameObject.layer = 0;
                if (!renderer.enabled) continue;
                if (renderer is SkinnedMeshRenderer skin)
                {
                    if (!skin.sharedMesh || skin.sharedMesh.vertexCount == 0 ||
                        (skin.sharedMesh.bindposeCount > 0 && skin.sharedMesh.bindposeCount != skin.bones.Length)) continue;
                    skin.updateWhenOffscreen = true;
                    if (!bodyRenderer || skin.localBounds.size.sqrMagnitude > bodyRenderer.localBounds.size.sqrMagnitude)
                        bodyRenderer = skin;
                }
                else if (!bodyRenderer && renderer.TryGetComponent<MeshFilter>(out var filter) && filter.sharedMesh)
                    bodyRenderer = renderer;
            }
            if (!bodyRenderer) return;
            var animator = avatar.GetComponentInChildren<Animator>();
            if (!animator || !animator.isHuman || !animator.avatar || !animator.avatar.isValid) return;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.applyRootMotion = false;
            var clips = Resources.Load<CityLocomotionProfile>("CityLocomotion");
            if (animator == avatarAnimator && animator.avatar == avatarRig) return;
            if (avatarMotion) Destroy(avatarMotion);
            avatarAnimator = animator;
            avatarRig = animator.avatar;
            rightArm = new CompanionRinseMotion.Limb(animator, HumanBodyBones.RightUpperArm,
                HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand);
            leftArm = new CompanionRinseMotion.Limb(animator, HumanBodyBones.LeftUpperArm,
                HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand);
            leftLeg = new CompanionRinseMotion.Limb(animator, HumanBodyBones.LeftUpperLeg,
                HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot);
            rightLeg = new CompanionRinseMotion.Limb(animator, HumanBodyBones.RightUpperLeg,
                HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot);
            leftSole = animator.GetBoneTransform(HumanBodyBones.LeftToes);
            rightSole = animator.GetBoneTransform(HumanBodyBones.RightToes);
            soleClearance = .024f;
            if (!leftSole || !rightSole)
            {
                leftSole = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                rightSole = animator.GetBoneTransform(HumanBodyBones.RightFoot);
                soleClearance = .065f;
            }
            if (!clips) return;
            avatarMotion = avatar.AddComponent<PenalColonyActor>();
            avatarMotion.Bind(animator, clips.Idle, clips.Walk, null);
        }

        void Engage()
        {
            if (active && active != this) active.HideView();
            eyes = player.PlayerCamera;
            if (!eyes || !eyes.isActiveAndEnabled) return;
            worldMask = eyes.cullingMask;
            if (!chase)
            {
                var rig = new GameObject("Experimental Third Person Camera");
                rig.transform.SetParent(transform);
                chase = rig.AddComponent<Camera>();
                chase.enabled = false;
                chaseSky = rig.AddComponent<Skybox>();
            }
            chase.CopyFrom(eyes);
            chase.depth = eyes.depth + 10f;
            chase.cullingMask = worldMask | 1;
            chase.useOcclusionCulling = false;
            chase.targetTexture = null;
            chase.nearClipPlane = .05f;
            chase.farClipPlane = eyes.farClipPlane;
            var sourceData = eyes.GetUniversalAdditionalCameraData();
            var chaseData = chase.GetUniversalAdditionalCameraData();
            chaseData.renderPostProcessing = sourceData.renderPostProcessing;
            chaseData.requiresColorTexture = sourceData.requiresColorTexture;
            chaseData.requiresDepthTexture = sourceData.requiresDepthTexture;
            chaseData.volumeLayerMask = sourceData.volumeLayerMask;
            chaseData.volumeTrigger = sourceData.volumeTrigger;
            chaseData.antialiasing = sourceData.antialiasing;
            var sourceSky = eyes.GetComponent<Skybox>();
            chaseSky.material = sourceSky ? sourceSky.material : null;
            chaseSky.enabled = sourceSky && sourceSky.enabled;
            weapon = weapons ? weapons.WeaponCamera : null;
            weaponEnabled = weapon && weapon.enabled;
            if (weapon && weapon != eyes) weapon.enabled = false;
            eyes.cullingMask = 0;
            active = this;
            currentBoomDistance = 0;
            FramePlayer();
            if (active == this) chase.enabled = true;
        }

        void ShowAvatar()
        {
            if (!avatar)
            {
                var activities = player.GetComponent<PlayerCompanionActivities>();
                if (!activities) activities = FindAnyObjectByType<PlayerCompanionActivities>();
                var prefab = activities ? activities.Avatar : null;
                if (!prefab)
                {
                    var bike = InvasionTransportAsset.LoadTandem();
                    prefab = bike ? bike.MountedPlayerAvatar : null;
                }
                if (!prefab) return;
                var display = new GameObject("Maximus Third Person Visual");
                display.transform.SetParent(transform, false);
                display.SetActive(false);
                var model = Instantiate(prefab, display.transform, false);
                model.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                model.SetActive(true);
                foreach (var behavior in model.GetComponentsInChildren<MonoBehaviour>(true))
                    if (behavior && behavior.GetType().Namespace?.StartsWith("UMA", System.StringComparison.Ordinal) != true)
                        behavior.enabled = false;
                foreach (var collider in model.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
                foreach (var body in model.GetComponentsInChildren<Rigidbody>(true))
                {
                    body.useGravity = false;
                    body.isKinematic = true;
                    body.detectCollisions = false;
                }
                foreach (var animator in model.GetComponentsInChildren<Animator>(true)) animator.applyRootMotion = false;
                foreach (var listener in model.GetComponentsInChildren<AudioListener>(true)) listener.enabled = false;
                foreach (var camera in model.GetComponentsInChildren<Camera>(true)) camera.enabled = false;
                FAHPlayerSpacesuit.Attach(display, player);
                avatar = display;
            }
            avatar.transform.SetPositionAndRotation(Feet, player.transform.rotation);
            lastPosition = Feet;
            nextRigProbe = 0f;
            avatar.SetActive(true);
        }

        void PoseFlight()
        {
            if (!jetpack) jetpack = player.GetComponent<Jetpack>();
            if (!jetpack || !avatarAnimator.isHuman) return;
            bool equipped = jetpack.IsJetpackUnlocked || player.LunarEVA || jetpack.DuringJetDrop;
            var chest = avatarAnimator.GetBoneTransform(HumanBodyBones.Chest);
            if (!chest) chest = avatarAnimator.GetBoneTransform(HumanBodyBones.Spine);
            jetpack.ShowThirdPersonPack(equipped ? chest : null, avatar.transform);
            float target = equipped && !player.IsGrounded ? 1f : 0f;
            flightPose = Mathf.MoveTowards(flightPose, target, Time.deltaTime * 6f);
            if (flightPose <= 0f) return;
            var velocity = player.CharacterVelocity;
            var forward = avatar.transform.forward;
            var right = avatar.transform.right;
            float pitch = Mathf.Clamp(Vector3.Dot(velocity, forward) * 1.8f, -10f, 18f);
            float bank = Mathf.Clamp(-Vector3.Dot(velocity, right) * 2f, -15f, 15f);
            avatar.transform.rotation *= Quaternion.Euler(pitch * flightPose, 0, bank * flightPose);
            float lift = Mathf.Clamp01(jetpack.ThrustAmount);
            PoseFlightLeg(leftLeg, .12f + lift * .13f, .24f);
            PoseFlightLeg(rightLeg, .05f + lift * .08f, .15f);
        }

        void PoseFlightLeg(CompanionRinseMotion.Limb leg, float lift, float trail)
        {
            if (!leg.Upper.Bone || !leg.End.Bone) return;
            Vector3 target = leg.End.Bone.position + avatar.transform.up * lift - avatar.transform.forward * trail;
            leg.Reach(Vector3.Lerp(leg.End.Bone.position, target, flightPose), avatar.transform.forward, true);
        }

        void UpdateHeldGun()
        {
            if (rightArm == null || !rightArm.Upper.Bone || !rightArm.End.Bone) return;
            var equipped = weapons ? weapons.GetActiveWeapon() : null;
            if (shownWeapon != equipped)
            {
                if (heldGun)
                {
                    heldGun.gameObject.SetActive(false);
                    Destroy(heldGun.gameObject);
                }
                heldGun = heldMuzzle = null;
                shownWeapon = equipped;
                if (equipped)
                {
                    heldGun = new GameObject("Third-person " + equipped.WeaponName).transform;
                    heldGun.SetParent(avatar.transform, false);
                    heldMuzzle = new GameObject("Visual muzzle").transform;
                    heldMuzzle.SetParent(heldGun, false);
                    heldMuzzle.localPosition = FAHArmoryPresentation.Build(heldGun, equipped.WeaponName);
                }
            }
            if (!heldGun || !equipped) return;
            bool visible = equipped.WeaponRoot && equipped.WeaponRoot.activeInHierarchy;
            if (heldGun.gameObject.activeSelf != visible) heldGun.gameObject.SetActive(visible);
            if (!visible) return;

            var facing = eyes.transform.forward;
            var bodyRight = avatar.transform.right;
            if (Mathf.Abs(orbitYaw) > .1f && !input.GetAimInputHeld())
                facing = (avatar.transform.forward - avatar.transform.up * .18f).normalized;
            bool tucked = InCover && !input.GetAimInputHeld();
            if (tucked) facing = (avatar.transform.forward - Vector3.up * .74f - bodyRight * .36f).normalized;
            var rotation = Quaternion.LookRotation(facing, avatar.transform.up);
            var gripPoint = rightArm.Upper.Bone.position + facing * (tucked ? .25f : .37f) -
                avatar.transform.up * .19f - bodyRight * .05f;
            rightArm.Reach(gripPoint, bodyRight - avatar.transform.up, true);
            heldGun.SetPositionAndRotation(rightArm.End.Bone.position - rotation * FAHArmoryPresentation.HandGrip, rotation);
            leftArm?.Reach(heldGun.TransformPoint(0f, -.085f, .13f), -bodyRight - avatar.transform.up, true);
        }

        void FramePlayer()
        {
            Vector3 feet = Feet;
            float bodyCenter = Mathf.Clamp(bodyRenderer.bounds.center.y - feet.y, .75f, 1.25f);
            Vector3 focus = feet + Vector3.up * bodyCenter;
            Vector3 facing = eyes.transform.forward;
            Vector3 forward = Vector3.ProjectOnPlane(facing, Vector3.up);
            forward = forward.sqrMagnitude > .01f ? forward.normalized : player.transform.forward;
            bool aiming = weapons && weapons.IsAiming;
            float shoulderOffset = Mathf.Lerp(aiming ? .58f : .76f, 0f, Mathf.InverseLerp(15f, 75f, Mathf.Abs(orbitYaw)));
            Vector3 shoulder = Vector3.Cross(Vector3.up, forward) * shoulderOffset * shoulderSide;
            float height = Mathf.Clamp(.76f - facing.y * 1.5f, .32f, 2.4f);
            Vector3 boom = -forward * (aiming ? 1.4f : 2.15f) + Vector3.up * height;
            if (InCover)
            {
                focus = feet + Vector3.up * (player.IsCrouching ? .8f : 1.15f);
                boom = -forward * (aiming ? 1.5f : 2.1f) + Vector3.up * (aiming ? .64f : .85f);
            }
            Vector3 offset = FitCameraOffset(focus, boom + shoulder);
            // A wall or prop behind one shoulder can shorten the boom into the player.
            // Try the other shoulder and then a high view before using the short boom.
            if (offset.sqrMagnitude < 1.15f)
            {
                Vector3 opposite = FitCameraOffset(focus, boom - shoulder);
                if (opposite.sqrMagnitude > offset.sqrMagnitude) offset = opposite;
            }
            if (offset.sqrMagnitude < 1.15f)
            {
                Vector3 raised = FitCameraOffset(focus, Vector3.up * 2.7f - forward * .75f + shoulder);
                if (raised.sqrMagnitude > offset.sqrMagnitude) offset = raised;
            }

            // Pull in instantly when blocked; ease outward once the corridor is clear.
            float safeDistance = offset.magnitude;
            if (safeDistance < .85f)
            {
                // Prevent a wall from forcing the chase camera inside the avatar.
                nextViewAttempt = Time.unscaledTime + .3f;
                HideView();
                return;
            }
            currentBoomDistance = currentBoomDistance <= 0f ? safeDistance :
                Mathf.Min(safeDistance, Mathf.Lerp(currentBoomDistance, safeDistance, 1f - Mathf.Exp(-8f * Time.unscaledDeltaTime)));
            Vector3 at = focus + offset.normalized * currentBoomDistance;
            chase.fieldOfView = Mathf.Clamp(eyes.fieldOfView, 42f, 64f);
            chase.farClipPlane = eyes.farClipPlane;
            chase.clearFlags = eyes.clearFlags;
            chase.backgroundColor = eyes.backgroundColor;
            var sourceSky = eyes.GetComponent<Skybox>();
            chaseSky.material = sourceSky ? sourceSky.material : null;
            chaseSky.enabled = sourceSky && sourceSky.enabled;

            // Keep the reticle on the same target as the gameplay eye ray.
            float range = Mathf.Min(eyes.farClipPlane, 250f);
            int hitCount = Physics.RaycastNonAlloc(eyes.transform.position, facing, aimHits, range,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hitCount; i++)
            {
                var hit = aimHits[i];
                if (hit.collider && !hit.transform.IsChildOf(player.transform) && !OwnsAvatar(hit.transform))
                    range = Mathf.Min(range, hit.distance);
            }
            Vector3 aim = eyes.transform.position + facing * Mathf.Max(.2f, range);
            Vector3 direction = aim - at;
            if (direction.sqrMagnitude < .01f) direction = facing;
            chase.transform.SetPositionAndRotation(at, Quaternion.LookRotation(direction, Vector3.up));
        }

        Vector3 FitCameraOffset(Vector3 focus, Vector3 desired)
        {
            float distance = desired.magnitude;
            Vector3 direction = desired / distance;
            int count = Physics.SphereCastNonAlloc(focus, .16f, direction, shoulderHits, distance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var hit = shoulderHits[i];
                if (!hit.collider || hit.transform.IsChildOf(player.transform) || OwnsAvatar(hit.transform)) continue;
                distance = Mathf.Min(distance, Mathf.Max(.16f, hit.distance - .13f));
            }
            return direction * distance;
        }

        void ReleaseCamera()
        {
            if (active != this) return;
            active = null;
            if (eyes) eyes.cullingMask = worldMask;
            if (weapon && weapon != eyes) weapon.enabled = weaponEnabled;
            if (chase) chase.enabled = false;
        }

        void HideView()
        {
            if (jetpack) jetpack.ShowThirdPersonPack(null, null);
            LeaveCover();
            if (partnerModel && (!thirdPerson || !player || player.IsDead || !partner ||
                (!partner.isActiveAndEnabled && MarsInvasion.MissionPartner(player) != partner)))
                EndPartnerControl(false);
            ReleaseCamera();
            visibleOutfit = -1;
            bodyRenderer = null;
            if (avatar) avatar.SetActive(false);
            if (partnerModel) partnerModel.SetActive(false);
        }

        void OnDisable()
        {
            if (partnerModel) EndPartnerControl(false);
            HideView();
        }

    }
}
