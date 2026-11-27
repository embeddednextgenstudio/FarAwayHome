using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FarAwayHome.Gameplay
{
    internal sealed class InvasionTacticalCamera : MonoBehaviour
    {
        static InvasionTacticalCamera active;
        const float FieldOfView = 49f;
        static readonly Vector3 Offset = new(0f, 20f, -12f);
        static readonly Quaternion Rotation = Quaternion.LookRotation(-Offset);
        static readonly Quaternion CameraSpace = Quaternion.Inverse(Rotation);
        static readonly float HalfViewportSlope = Mathf.Tan(FieldOfView * .5f * Mathf.Deg2Rad);
        PlayerCharacterController player;
        Camera overhead, eyes, weapon;
        int worldMask;
        bool weaponEnabled;
        bool crowd;
        Vector3 aim;
        Vector2 mousePosition;
        GameObject avatar;
        PlayerInputHandler input;
        Animator avatarAnimator;
        PenalColonyActor avatarMotion;
        Vector3 lastPosition;
        float nextRigProbe;

        bool twinStick;
        internal static bool Controls(PlayerCharacterController actor) => active && active.player == actor && active.twinStick;
        internal bool CrowdViewRequested => crowd;
        internal static Camera WorldView => active ? active.overhead : null;
        internal void TrackPlayer(PlayerCharacterController actor) => player = actor;
        internal void Suspend() => Release();

        internal void UpdateCrowd(PlayerCharacterController actor, int people, int attackers)
        {
            player = actor;
            crowd = ShouldUseOverhead(crowd, people, attackers);

        }

        internal static bool ShouldUseOverhead(bool overheadActive, int people, int attackers) =>
            overheadActive ? people >= 8 && attackers >= 4 : people >= 12 && attackers >= 5;

        internal static bool InCrowdFrame(Vector3 relativePosition, float aspect)
        {
            Vector3 screen = CameraSpace * (relativePosition - Vector3.up - Offset);
            float halfHeight = screen.z * HalfViewportSlope;
            return screen.z > 0f && Mathf.Abs(screen.y) < halfHeight && Mathf.Abs(screen.x) < halfHeight * aspect;
        }

        void LateUpdate()
        {
            bool third = MarsInvasion.ViewControlActive && MarsInvasion.SelectedView == MarsInvasion.MissionView.ThirdPerson;
            twinStick = MarsInvasion.ViewControlActive ? MarsInvasion.SelectedView == MarsInvasion.MissionView.TwinStick ||
                (MarsInvasion.SelectedView == MarsInvasion.MissionView.Auto && crowd) : crowd;
            if ((!third && !twinStick) || !player || player.IsDead || !player.isActiveAndEnabled || player.PickupSeat ||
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
            if (!overhead)
            {
                var rig = new GameObject("Invasion Overhead Camera");
                rig.transform.SetParent(transform);
                overhead = rig.AddComponent<Camera>();
            }
            overhead.CopyFrom(eyes);
            overhead.depth = eyes.depth + 10f;
            overhead.fieldOfView = FieldOfView;
            overhead.farClipPlane = Mathf.Min(eyes.farClipPlane, 160f);
            var weapons = player.GetComponent<PlayerWeaponsManager>();
            weapon = weapons ? weapons.WeaponCamera : null;
            weaponEnabled = weapon && weapon.enabled;
            if (weapon && weapon != eyes) weapon.enabled = false;
            eyes.cullingMask = 0;
            FramePlayer();
            aim = player.transform.position + player.transform.forward * 8f + Vector3.up * 1.3f;
            var initial = overhead.WorldToScreenPoint(aim);
            mousePosition = new Vector2(initial.x, initial.y);
            overhead.enabled = true;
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
                var display = new GameObject("Maximus Overhead Visual");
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
            Vector3 focus = player.transform.position + Vector3.up * (twinStick ? 1f : 1.58f);
            if (twinStick)
            {
                overhead.fieldOfView = FieldOfView;
                overhead.transform.SetPositionAndRotation(focus + Offset, Rotation);
                return;
            }
            Quaternion facing = eyes.transform.rotation;
            Vector3 shoulder = player.transform.right * .7f;
            Vector3 desired = focus + shoulder - (facing * Vector3.forward) * 4.3f + Vector3.up * .45f;
            if (Physics.Linecast(focus, desired, out var hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                !hit.transform.IsChildOf(player.transform))
                desired = Vector3.MoveTowards(hit.point, focus, .2f);
            overhead.fieldOfView = eyes.fieldOfView;
            overhead.transform.SetPositionAndRotation(desired, facing);
        }

        internal static bool Aim(PlayerCharacterController actor)
        {
            if (!Controls(actor)) return false;
            active.UpdateAim();
            return true;
        }

        void UpdateAim()
        {
            if (!input || !input.CanProcessInput() || input.ActivityCapturesInput) return;
            Vector3 origin = player.transform.position + Vector3.up * 1.3f;
            Vector2 right = Gamepad.current?.rightStick.ReadValue() ?? Vector2.zero;
            Vector2 delta = Mouse.current?.delta.ReadValue() ?? Vector2.zero;
            if (right.sqrMagnitude > .07f)
            {
                aim = origin + new Vector3(right.x, 0f, right.y).normalized * 9f;
                Vector3 projected = overhead.WorldToScreenPoint(aim);
                mousePosition = new Vector2(projected.x, projected.y);
            }
            else if (delta.sqrMagnitude > .001f)
            {
                mousePosition += delta;
                var bounds = overhead.pixelRect;
                mousePosition.x = Mathf.Clamp(mousePosition.x, bounds.xMin + 8f, bounds.xMax - 8f);
                mousePosition.y = Mathf.Clamp(mousePosition.y, bounds.yMin + 8f, bounds.yMax - 8f);
                var plane = new Plane(Vector3.up, origin);
                var ray = overhead.ScreenPointToRay(mousePosition);
                if (plane.Raycast(ray, out float depth)) aim = ray.GetPoint(depth);
            }
            else
            {
                aim = origin + player.transform.forward * 9f;
            }
            Vector3 heading = Vector3.ProjectOnPlane(aim - origin, Vector3.up);
            if (heading.sqrMagnitude > .02f) player.transform.rotation = Quaternion.LookRotation(heading);
        }

        internal void ResetCrowd()
        {
            crowd = false;
            Release();
        }

        void Release()
        {
            if (active != this) return;
            active = null;
            if (eyes) eyes.cullingMask = worldMask;
            if (weapon && weapon != eyes) weapon.enabled = weaponEnabled;
            if (overhead) overhead.enabled = false;
            if (avatarMotion) Destroy(avatarMotion);
            avatarMotion = null;
            avatarAnimator = null;
            if (avatar) avatar.SetActive(false);
        }

        void OnDisable() => ResetCrowd();

        void OnGUI()
        {
            if (active != this || !twinStick || !overhead || FieldTerminal.CapturesInput || Cursor.lockState != CursorLockMode.Locked) return;
            var point = overhead.WorldToScreenPoint(aim);
            var at = new Vector2(point.x, Screen.height - point.y);
            Color previous = GUI.color;
            GUI.color = new Color(.45f, 1f, .86f);
            var feet = overhead.WorldToScreenPoint(player.transform.position);
            GUI.DrawTexture(new Rect(feet.x - 10f, Screen.height - feet.y + 3f, 20f, 2f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(at.x - 11f, at.y - 1f, 6f, 2f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(at.x + 5f, at.y - 1f, 6f, 2f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(at.x - 1f, at.y - 11f, 2f, 6f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(at.x - 1f, at.y + 5f, 2f, 6f), Texture2D.whiteTexture);
            GUI.color = previous;
        }
    }
}
