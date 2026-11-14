using UnityEngine;

namespace FarAwayHome.Gameplay
{
    /// <summary>
    /// Paired floor-level proximity teleport pad. This is not a moving elevator.
    /// Works only for the Camera.main player's CharacterController.
    /// </summary>
    public sealed class FAHHabitatLiftPortal : MonoBehaviour
    {
        public Transform Destination;
        [Min(.5f)] public float ActivationRadius = 1.6f;
        [Min(.25f)] public float FloorTolerance = 1.1f;
        [Min(1f)] public float CooldownSeconds = 2.5f;
        static float nextAllowedTime;

        void Update()
        {
            if (!Destination || Time.time < nextAllowedTime || !Camera.main) return;
            Transform cameraTransform = Camera.main.transform;
            CharacterController controller = cameraTransform.GetComponentInParent<CharacterController>();
            if (!controller || !controller.enabled) return;

            // Compare feet to the floor marker, not the camera to a point in mid-air.
            Vector3 feet = controller.transform.position +
                controller.center * controller.transform.lossyScale.y -
                Vector3.up * controller.height * .5f * controller.transform.lossyScale.y;
            Vector2 playerXZ = new Vector2(feet.x,feet.z);
            Vector2 padXZ = new Vector2(transform.position.x,transform.position.z);
            if (Vector2.Distance(playerXZ,padXZ) > ActivationRadius) return;
            if (Mathf.Abs(feet.y - transform.position.y) > FloorTolerance) return;

            // Move the entire player root by the exact difference between pad positions.
            // The relative camera offset stays unchanged and floor height is preserved.
            Vector3 displacement = Destination.position - transform.position;
            nextAllowedTime = Time.time + CooldownSeconds;
            controller.enabled = false;
            controller.transform.position += displacement;
            controller.enabled = true;
        }
    }
}
