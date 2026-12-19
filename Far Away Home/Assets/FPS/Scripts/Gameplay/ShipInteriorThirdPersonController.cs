using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace FarAwayHome.Gameplay
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class ShipInteriorThirdPersonController : MonoBehaviour
    {
        [SerializeField] RuntimeAnimatorController locomotion;
        [SerializeField] float walkSpeed = 2f;
        [SerializeField] float sprintSpeed = 4.5f;
        [SerializeField] float jumpHeight = .65f;

        CharacterController motor;
        Animator animator;
        Avatar generatedAvatar;
        Camera followCamera;
        Transform previewShip;
        readonly RaycastHit[] cameraHits = new RaycastHit[24];
        float yaw, pitch = 12f, verticalSpeed, speed;
        CursorLockMode previousLock;
        bool previousCursorVisible;

        internal static bool TryStartPreview(Scene scene, Transform ship)
        {
#if UNITY_EDITOR
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name != "Maximus_Alternative_Character" || !root.activeInHierarchy) continue;
                var controller = root.GetComponent<ShipInteriorThirdPersonController>();
                if (!controller) controller = root.AddComponent<ShipInteriorThirdPersonController>();
                controller.previewShip = ship;
                if (!controller.locomotion)
                    controller.locomotion = UnityEditor.AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(
                        "Assets/Survo_Assets/Unity Companion License/StarterAssets/ThirdPersonController/Character/Animations/StarterAssetsThirdPerson.controller");
                return true;
            }
#endif
            return false;
        }

        void Start()
        {
            motor = GetComponent<CharacterController>();
            var renderers = GetComponentsInChildren<SkinnedMeshRenderer>();
            float feet = transform.position.y;
            float top = feet + 1.8f;
            if (renderers.Length > 0)
            {
                feet = float.PositiveInfinity;
                top = float.NegativeInfinity;
                foreach (var skin in renderers)
                {
                    feet = Mathf.Min(feet, skin.bounds.min.y);
                    top = Mathf.Max(top, skin.bounds.max.y);
                }
            }

            // The imported model's pivot can be above its feet.
            motor.height = Mathf.Clamp(top - feet, 1.55f, 2.2f);
            motor.radius = .29f;
            motor.center = Vector3.up * (feet - transform.position.y + motor.height * .5f) / transform.lossyScale.y;
            motor.stepOffset = .24f;
            motor.minMoveDistance = 0f;

            animator = GetComponent<Animator>();
            if (!animator) animator = gameObject.AddComponent<Animator>();
            if (!animator.avatar || !animator.avatar.isValid || !animator.avatar.isHuman)
            {
                generatedAvatar = HelixResidentDialogue.BuildMakeHumanAvatar(
                    gameObject, GetComponentsInChildren<Transform>(true), normalizeLegStance: true);
                if (generatedAvatar && generatedAvatar.isValid && generatedAvatar.isHuman)
                    animator.avatar = generatedAvatar;
            }

            if (locomotion && animator.avatar && animator.avatar.isValid && animator.avatar.isHuman)
                animator.runtimeAnimatorController = locomotion;
            else
            {
                Debug.LogWarning("Maximus third-person movement is available, but the humanoid locomotion rig could not be bound.", this);
                animator = null;
            }
            if (animator)
            {
                animator.applyRootMotion = false;
                animator.fireEvents = false;
            }

            yaw = transform.eulerAngles.y;
            var cameraObject = new GameObject("Maximus Third Person Camera");
            SceneManager.MoveGameObjectToScene(cameraObject, gameObject.scene);
            cameraObject.tag = "MainCamera";
            followCamera = cameraObject.AddComponent<Camera>();
            followCamera.nearClipPlane = .05f;
            followCamera.farClipPlane = 450f;
            if (previewShip) { CarrierCommandDeck.Install(previewShip); previewShip.gameObject.AddComponent<CarrierViewport>().Connect(followCamera); }
            if (!FindAnyObjectByType<AudioListener>()) cameraObject.AddComponent<AudioListener>();

            previousLock = Cursor.lockState;
            previousCursorVisible = Cursor.visible;
            LockCursor();
        }

        static void LockCursor()
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        void Update()
        {
            var keys = Keyboard.current;
            var mouse = Mouse.current;
            var pad = Gamepad.current;
            if (keys?.escapeKey.wasPressedThisFrame == true)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            else if (mouse?.leftButton.wasPressedThisFrame == true) LockCursor();

            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            Vector2 look = (pad?.rightStick.ReadValue() ?? Vector2.zero) * (125f * dt);
            if (Cursor.lockState == CursorLockMode.Locked)
                look += (mouse?.delta.ReadValue() ?? Vector2.zero) * .12f;
            yaw += look.x;
            pitch = Mathf.Clamp(pitch - look.y, -40f, 65f);

            Vector2 input = pad?.leftStick.ReadValue() ?? Vector2.zero;
            if (keys != null && Cursor.lockState == CursorLockMode.Locked)
            {
                input.x += (keys.dKey.isPressed ? 1f : 0f) - (keys.aKey.isPressed ? 1f : 0f);
                input.y += (keys.wKey.isPressed ? 1f : 0f) - (keys.sKey.isPressed ? 1f : 0f);
            }
            input = Vector2.ClampMagnitude(input, 1f);
            bool sprint = keys?.leftShiftKey.isPressed == true || pad?.leftStickButton.isPressed == true;
            speed = Mathf.MoveTowards(speed, (sprint ? sprintSpeed : walkSpeed) * input.magnitude, 18f * dt);

            Vector3 direction = Quaternion.Euler(0f, yaw, 0f) * new Vector3(input.x, 0f, input.y);
            if (direction.sqrMagnitude > .001f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction), 720f * dt);

            const float gravity = 22f;
            bool grounded = motor.isGrounded;
            bool jump = grounded && (pad?.buttonSouth.wasPressedThisFrame == true ||
                (Cursor.lockState == CursorLockMode.Locked && keys?.spaceKey.wasPressedThisFrame == true));
            if (grounded && verticalSpeed < 0f) verticalSpeed = -2f;
            if (jump) verticalSpeed = Mathf.Sqrt(2f * gravity * jumpHeight);
            verticalSpeed = Mathf.Max(verticalSpeed - gravity * dt, -40f);

            var collision = motor.Move((direction.normalized * speed + Vector3.up * verticalSpeed) * dt);
            if ((collision & CollisionFlags.Above) != 0 && verticalSpeed > 0f) verticalSpeed = 0f;

            if (!animator) return;
            animator.SetFloat("Speed", speed, .1f, dt);
            animator.SetFloat("MotionSpeed", 1f);
            animator.SetBool("Grounded", motor.isGrounded);
            animator.SetBool("Jump", !motor.isGrounded && verticalSpeed > 0f);
            animator.SetBool("FreeFall", !motor.isGrounded && verticalSpeed < -2f);
        }

        void LateUpdate()
        {
            if (!followCamera) return;
            var target = transform.TransformPoint(motor.center) + Vector3.up * .32f;
            var rotation = Quaternion.Euler(pitch, yaw, 0f);
            var direction = rotation * Vector3.back;
            float distance = ClearCameraDistance(target, direction);
            if (distance < 1.65f)
            {
                // In a narrow corridor or against a wall, try looking down from either side.
                TryCameraAngle(target, Quaternion.Euler(32f, yaw + 55f, 0f) * Vector3.back, ref direction, ref distance);
                TryCameraAngle(target, Quaternion.Euler(32f, yaw - 55f, 0f) * Vector3.back, ref direction, ref distance);
                TryCameraAngle(target, Quaternion.Euler(68f, yaw, 0f) * Vector3.back, ref direction, ref distance);
            }

            followCamera.transform.SetPositionAndRotation(
                target + direction * distance, Quaternion.LookRotation(-direction));
        }

        void TryCameraAngle(Vector3 target, Vector3 candidate, ref Vector3 direction, ref float distance)
        {
            float clearance = ClearCameraDistance(target, candidate);
            if (clearance <= distance + .1f) return;
            direction = candidate;
            distance = clearance;
        }

        float ClearCameraDistance(Vector3 target, Vector3 direction)
        {
            float distance = 2.7f;
            int count = Physics.SphereCastNonAlloc(target, .16f, direction, cameraHits, distance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var hit = cameraHits[i];
                if (!hit.transform.IsChildOf(transform))
                    distance = Mathf.Min(distance, Mathf.Max(.1f, hit.distance - .05f));
            }

            return distance;
        }

        void OnDestroy()
        {
            if (followCamera)
            {
                Cursor.lockState = previousLock;
                Cursor.visible = previousCursorVisible;
                Destroy(followCamera.gameObject);
            }
            if (generatedAvatar) Destroy(generatedAvatar);
        }
    }
}
