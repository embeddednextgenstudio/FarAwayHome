using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    [DefaultExecutionOrder(1000)]
    internal sealed class InvasionTacticalCamera : MonoBehaviour
    {
        static InvasionTacticalCamera active;
        PlayerCharacterController player;
        Camera chase, eyes, weapon;
        int worldMask;
        bool weaponEnabled;
        GameObject avatar;
        PlayerInputHandler input;
        Animator avatarAnimator;
        PlayerWeaponsManager weapons;
        WeaponController shownWeapon;
        Transform heldGun, heldMuzzle;
        CompanionRinseMotion.Limb rightArm, leftArm;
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
        internal void TrackPlayer(PlayerCharacterController actor)
        {
            player = actor;
            capsule = actor.GetComponent<CharacterController>();
            weapons = actor.GetComponent<PlayerWeaponsManager>();
        }
        internal void Suspend() => HideView();

        void Update()
        {
            rightArm?.Restore();
            leftArm?.Restore();
        }

        void LateUpdate()
        {
            bool third = MarsInvasion.ViewControlActive && MarsInvasion.SelectedView == MarsInvasion.MissionView.ThirdPerson;
            if (!third || !player || player.IsDead || !player.isActiveAndEnabled || player.PickupSeat ||
                MarsInvasion.CapturesInput || DialogueCloseUp.IsActive || PhotoMode.IsActive)
            {
                HideView();
                return;
            }
            if (active != this)
            {
                if (FieldTerminal.CapturesInput || Time.timeScale <= 0f) return;
                if (!input) input = player.GetComponent<PlayerInputHandler>();
                if (!input || !input.CanProcessInput() || input.ActivityCapturesInput) return;
            }

            // The rider prefab builds its UMA mesh asynchronously. Keep the first-person
            // camera and weapon visible until there is a body for the chase camera.
            if (!avatar || !avatar.activeSelf) ShowAvatar();
            if (!avatar) return;
            Vector3 position = Feet;
            avatar.transform.SetPositionAndRotation(position, player.transform.rotation);
            if (bodyRenderer && (!bodyRenderer.enabled || !bodyRenderer.gameObject.activeInHierarchy)) bodyRenderer = null;
            if ((!bodyRenderer || !avatarAnimator || avatarAnimator.avatar != avatarRig) &&
                Time.unscaledTime >= nextRigProbe)
            {
                nextRigProbe = Time.unscaledTime + .1f;
                PrepareAvatar();
            }
            if (!bodyRenderer)
            {
                ReleaseCamera();
                lastPosition = position;
                return;
            }

            // Align the animated soles to the controller after animation evaluation.
            // Correct the whole visual, leaving the skeleton pose and gameplay capsule alone.
            if (leftSole && rightSole)
            {
                float lowestSole = Mathf.Min(leftSole.position.y, rightSole.position.y);
                avatar.transform.position += Vector3.up * (position.y + soleClearance - lowestSole);
            }
            if (active != this) Engage();
            if (active != this) return;
            UpdateHeldGun();
            FramePlayer();
            int outfit = FreeRoamEconomy.Instance ? FreeRoamEconomy.Instance.Data.playerOutfit : 0;
            string clothing = FreeRoamEconomy.Instance ? FreeRoamEconomy.Instance.Data.wornPlayerClothing : null;
            if (outfit != visibleOutfit || clothing != visibleClothing)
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
                var rig = new GameObject("Invasion Third Person Camera");
                rig.transform.SetParent(transform);
                chase = rig.AddComponent<Camera>();
            }
            chase.CopyFrom(eyes);
            chase.depth = eyes.depth + 10f;
            chase.cullingMask = worldMask | 1;
            chase.useOcclusionCulling = false;
            chase.targetTexture = null;
            chase.nearClipPlane = .05f;
            chase.farClipPlane = Mathf.Min(eyes.farClipPlane, 160f);
            weapon = weapons ? weapons.WeaponCamera : null;
            weaponEnabled = weapon && weapon.enabled;
            if (weapon && weapon != eyes) weapon.enabled = false;
            eyes.cullingMask = 0;
            FramePlayer();
            chase.enabled = true;
            active = this;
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
            var rotation = Quaternion.LookRotation(facing, avatar.transform.up);
            var gripPoint = rightArm.Upper.Bone.position + facing * .37f - avatar.transform.up * .19f - bodyRight * .05f;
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
            Vector3 shoulder = Vector3.Cross(Vector3.up, forward) * .72f;
            float height = Mathf.Clamp(1.25f - facing.y * 2.1f, .42f, 3.25f);
            Vector3 boom = -forward * 4.65f + Vector3.up * height;
            Vector3 offset = FitCameraOffset(focus, boom + shoulder);
            // A wall or prop behind one shoulder can shorten the boom into the player.
            // Try the other shoulder and then a high view before using the short boom.
            if (offset.sqrMagnitude < 2.25f)
            {
                Vector3 opposite = FitCameraOffset(focus, boom - shoulder);
                if (opposite.sqrMagnitude > offset.sqrMagnitude) offset = opposite;
            }
            if (offset.sqrMagnitude < 2.25f)
            {
                Vector3 raised = FitCameraOffset(focus, Vector3.up * 2.7f - forward * .75f + shoulder);
                if (raised.sqrMagnitude > offset.sqrMagnitude) offset = raised;
            }

            Vector3 at = focus + offset;
            chase.fieldOfView = eyes.fieldOfView;
            Vector3 aim = focus + facing * Mathf.Min(1.45f, offset.magnitude * .32f);
            chase.transform.SetPositionAndRotation(at, Quaternion.LookRotation(aim - at));
            Vector3 bodyInView = chase.WorldToViewportPoint(focus);
            if (bodyInView.z <= chase.nearClipPlane || bodyInView.x < .2f || bodyInView.x > .8f ||
                bodyInView.y < .25f || bodyInView.y > .75f)
                chase.transform.rotation = Quaternion.LookRotation(focus - at);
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
            ReleaseCamera();
            visibleOutfit = -1;
            bodyRenderer = null;
            if (avatar) avatar.SetActive(false);
        }

        void OnDisable() => HideView();
    }
}
