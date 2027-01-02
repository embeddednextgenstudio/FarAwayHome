using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace FarAwayHome.Gameplay
{
    /// <summary>Third-person rover chase camera: right-stick orbit or right-mouse drag.</summary>
    [RequireComponent(typeof(Camera))]
    public sealed class MarsRoverOrbitCamera : MonoBehaviour
    {
        public Transform Target;
        [Min(2f)] public float Distance = 9f;
        [Min(1f)] public float Height = 2.6f;
        [Min(10f)] public float MouseSensitivity = 110f;
        [Min(10f)] public float StickSensitivity = 125f;
        [Range(-10f,35f)] public float Pitch = 13f;
        public float MinPitch = -5f;
        public float MaxPitch = 65f;
        [Min(1f)] public float FollowSpeed = 12f;
        public LayerMask ObstacleLayers = ~0;
        public bool FollowVehicleHeading;
        public float StartingYawOffset;
        readonly RaycastHit[] hits = new RaycastHit[24];
        float yaw, pitch;
        float heading, boom, lastObstruction;
        bool initialized;

        void OnEnable()
        {
            initialized = false;
            pitch = Pitch;
        }
        void LateUpdate()
        {
            if (Target == null || PhotoMode.IsActive || Time.timeScale <= 0f) return;
            if (!initialized)
            {
                yaw = StartingYawOffset + (FollowVehicleHeading ? 0f : Target.eulerAngles.y);
                heading = FollowVehicleHeading ? Target.eulerAngles.y : 0f;
                boom = Distance;
                lastObstruction = float.NegativeInfinity;
                initialized = true;
                transform.position = Target.position + Vector3.up * Height - Target.forward * Distance;
            }
            float horizontal = 0f;
            float vertical = 0f;
#if ENABLE_INPUT_SYSTEM
            if (Gamepad.current != null)
            {
                Vector2 stick = Gamepad.current.rightStick.ReadValue();
                horizontal += stick.x * StickSensitivity * Time.unscaledDeltaTime;
                vertical += stick.y * StickSensitivity * Time.unscaledDeltaTime;
            }
            if (Mouse.current != null && Mouse.current.rightButton.isPressed)
            {
                Vector2 delta = Mouse.current.delta.ReadValue();
                horizontal += delta.x * MouseSensitivity * .012f;
                vertical += delta.y * MouseSensitivity * .012f;
            }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetMouseButton(1))
            {
                horizontal += Input.GetAxis("Mouse X") * MouseSensitivity * Time.unscaledDeltaTime;
                vertical += Input.GetAxis("Mouse Y") * MouseSensitivity * Time.unscaledDeltaTime;
            }
#endif
            yaw += horizontal;
            pitch = Mathf.Clamp(pitch - vertical, MinPitch, MaxPitch);
            float blend = 1f - Mathf.Exp(-FollowSpeed * Time.unscaledDeltaTime);
            heading = Mathf.LerpAngle(heading, FollowVehicleHeading ? Target.eulerAngles.y : 0f, blend);
            Quaternion orbit = Quaternion.Euler(pitch, yaw + heading, 0f);
            Vector3 focus = Target.position + Vector3.up * Height;
            Vector3 desired = focus - orbit * Vector3.forward * Distance;
            Vector3 ray = desired-focus;
            // Ignore trigger colliders and prevent the camera clipping into the world.
            int count = Physics.SphereCastNonAlloc(focus, .25f, ray.normalized, hits, ray.magnitude,
                ObstacleLayers, QueryTriggerInteraction.Ignore);
            float distance = ray.magnitude;
            for (int i = 0; i < count; i++)
                if (hits[i].distance > 0f && !hits[i].transform.IsChildOf(Target))
                    distance = Mathf.Min(distance, Mathf.Max(.45f, hits[i].distance - .25f));
            // Follow translation exactly. Only a physical obstruction shortens the boom.
            if (distance < boom - .0001f)
            {
                boom = distance;
                lastObstruction = Time.unscaledTime;
            }
            else if (Time.unscaledTime - lastObstruction > .12f)
                boom = Mathf.Lerp(boom,distance,blend);
            transform.SetPositionAndRotation(focus - orbit * Vector3.forward * boom,orbit);
        }
    }
}
