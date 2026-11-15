using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace FarAwayHome.World
{
    /// <summary>Simple optional lift pad. Player or other tagged actors can use E while inside.</summary>
    [RequireComponent(typeof(BoxCollider))]
    public sealed class FAHVerticalCityLift : MonoBehaviour
    {
        public Transform Destination;
        public string ActorTag = "Player";
        public float ExitHeight = .25f;
        Transform actor;

        void Awake()
        {
            var trigger = GetComponent<BoxCollider>();
            trigger.isTrigger = true;
        }

        static bool PressedInteract()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame) return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(KeyCode.E);
#else
            return false;
#endif
        }

        void OnTriggerEnter(Collider other)
        {
            if (other.CompareTag(ActorTag)) actor = other.transform.root;
        }

        void OnTriggerExit(Collider other)
        {
            if (actor && (other.transform == actor || other.transform.IsChildOf(actor))) actor = null;
        }

        void Update()
        {
            if (!actor || !Destination || !PressedInteract()) return;
            var controller = actor.GetComponent<CharacterController>();
            if (controller) controller.enabled = false;
            var rb = actor.GetComponent<Rigidbody>();
            if (rb) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
            actor.position = Destination.position + Vector3.up * ExitHeight;
            if (controller) controller.enabled = true;
            actor = null;
        }
    }
}
