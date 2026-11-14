using UnityEngine;

namespace FarAwayHome.Gameplay
{
    /// <summary>Camera-proximity lift portal for prototype habitats; does not require input bindings.</summary>
    public sealed class FAHHabitatLiftPortal : MonoBehaviour
    {
        public Transform Destination;
        [Min(.5f)] public float ActivationRadius = 1.1f;
        [Min(1f)] public float CooldownSeconds = 3f;
        static float nextAllowedTime;
        void Update()
        {
            if (!Destination || Time.time < nextAllowedTime || !Camera.main) return;
            var cameraTransform = Camera.main.transform;
            if (Vector3.Distance(cameraTransform.position,transform.position) > ActivationRadius) return;
            var controller = cameraTransform.GetComponentInParent<CharacterController>();
            if (!controller) return; // Never teleport editor cameras, NPCs or loose scene cameras.
            Vector3 offset = Destination.position - cameraTransform.position;
            nextAllowedTime = Time.time + CooldownSeconds;
            bool enabledBefore = controller.enabled;
            controller.enabled = false;
            controller.transform.position += offset;
            controller.enabled = enabledBefore;
        }
    }
}
