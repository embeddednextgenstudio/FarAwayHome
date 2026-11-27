using Unity.FPS.Gameplay;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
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
        PenalColonyActor avatarMotion;
        Vector3 lastPosition;
        float nextRigProbe;

        internal static Camera WorldView => active ? active.chase : null;
        internal void TrackPlayer(PlayerCharacterController actor) => player = actor;
        internal void Suspend() => Release();

        void LateUpdate()
        {
            bool third = MarsInvasion.ViewControlActive && MarsInvasion.SelectedView == MarsInvasion.MissionView.ThirdPerson;
            if (!third || !player || player.IsDead || !player.isActiveAndEnabled || player.PickupSeat ||
                MarsInvasion.CapturesInput || DialogueCloseUp.IsActive || PhotoMode.IsActive)
            {
                Release();
                return;
            }
            if (active != this)
            {
                if (FieldTerminal.CapturesInput || Time.timeScale <= 0f) return;
                if (!input) input = player.GetComponent<PlayerInputHandler>();
                if (!input || !input.CanProcessInput() || input.ActivityCapturesInput) return;
                Engage();
            }
            if (active != this) return;
            FramePlayer();
            if (avatar)
            {
                Vector3 position = player.transform.position;
                avatar.transform.SetPositionAndRotation(position, player.transform.rotation);
                if (avatarMotion && avatarAnimator)
                    avatarMotion.SetLocomotion(Vector3.ProjectOnPlane(position - lastPosition, Vector3.up).magnitude /
                        Mathf.Max(Time.deltaTime, .001f));
                else if (Time.unscaledTime >= nextRigProbe)
                {
                    nextRigProbe = Time.unscaledTime + .25f;
                    var animator = avatar.GetComponentInChildren<Animator>();
                    var clips = Resources.Load<CityLocomotionProfile>("CityLocomotion");
                    if (animator && animator.isHuman && animator.avatar && animator.avatar.isValid && clips)
                    {
                        if (avatarMotion) Destroy(avatarMotion);
                        avatarAnimator = animator;
                        avatarMotion = avatar.AddComponent<PenalColonyActor>();
                        avatarMotion.Bind(animator, clips.Idle, clips.Walk, null);
                    }
                }
                lastPosition = position;
            }
        }

        void Engage()
        {
            if (active && active != this) active.Release();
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
            chase.farClipPlane = Mathf.Min(eyes.farClipPlane, 160f);
            var weapons = player.GetComponent<PlayerWeaponsManager>();
            weapon = weapons ? weapons.WeaponCamera : null;
            weaponEnabled = weapon && weapon.enabled;
            if (weapon && weapon != eyes) weapon.enabled = false;
            eyes.cullingMask = 0;
            FramePlayer();
            chase.enabled = true;
            active = this;
            ShowAvatar();
        }

        void ShowAvatar()
        {
            if (!avatar)
            {
                var activities = player.GetComponent<PlayerCompanionActivities>();
                if (!activities) activities = FindAnyObjectByType<PlayerCompanionActivities>();
                if (!activities || !activities.Avatar) return;
                var display = new GameObject("Maximus Third Person Visual");
                display.transform.SetParent(transform);
                display.SetActive(false);
                var model = Instantiate(activities.Avatar, display.transform, false);
                model.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                foreach (var behavior in model.GetComponentsInChildren<MonoBehaviour>(true))
                    if (behavior && behavior.GetType().Namespace?.StartsWith("UMA", System.StringComparison.Ordinal) != true)
                        behavior.enabled = false;
                foreach (var collider in model.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
                foreach (var body in model.GetComponentsInChildren<Rigidbody>(true))
                {
                    body.isKinematic = true;
                    body.detectCollisions = false;
                }
                foreach (var listener in model.GetComponentsInChildren<AudioListener>(true)) listener.enabled = false;
                foreach (var camera in model.GetComponentsInChildren<Camera>(true)) camera.enabled = false;
                avatar = display;
            }
            avatar.transform.SetPositionAndRotation(player.transform.position, player.transform.rotation);
            lastPosition = player.transform.position;
            avatar.SetActive(true);
        }

        void FramePlayer()
        {
            Vector3 focus = player.transform.position + Vector3.up * 1.58f;
            Quaternion facing = eyes.transform.rotation;
            Vector3 shoulder = player.transform.right * .7f;
            Vector3 desired = focus + shoulder - (facing * Vector3.forward) * 4.3f + Vector3.up * .45f;
            if (Physics.Linecast(focus, desired, out var hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                !hit.transform.IsChildOf(player.transform))
                desired = Vector3.MoveTowards(hit.point, focus, .2f);
            chase.fieldOfView = eyes.fieldOfView;
            chase.transform.SetPositionAndRotation(desired, facing);
        }

        void Release()
        {
            if (active != this) return;
            active = null;
            if (eyes) eyes.cullingMask = worldMask;
            if (weapon && weapon != eyes) weapon.enabled = weaponEnabled;
            if (chase) chase.enabled = false;
            if (avatarMotion) Destroy(avatarMotion);
            avatarMotion = null;
            avatarAnimator = null;
            if (avatar) avatar.SetActive(false);
        }

        void OnDisable() => Release();
    }
}
