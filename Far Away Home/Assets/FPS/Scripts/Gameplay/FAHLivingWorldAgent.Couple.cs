using UnityEngine;

namespace FarAwayHome.LivingWorld
{
    public sealed partial class FAHLivingWorldAgent
    {
        bool m_WithCouple;
        internal Animator ResidentAnimator => animator;
        internal bool AvailableForCouple => startedRoutine && isActiveAndEnabled && !socialWithPlayer &&
            Time.time >= dangerUntil && !(CanNavigate && nav.isOnOffMeshLink);

        internal void TakeCoupleControl(bool control)
        {
            if (m_WithCouple == control) return;
            m_WithCouple = control;
            StopWalking();
            EndConversation();
            if (control) return;
            currentZone = null;
            nextRoutineTick = 0f;
            nextRouteRetry = 0f;
            BindToWalkableGround();
        }

        internal bool WalkForCouple(Vector3 destinationPoint)
        {
            if (!CanNavigate) BindToWalkableGround();
            return CanNavigate && Follow(destinationPoint, 1.35f, null);
        }

        internal void SetCouplePose(Vector3 position, Quaternion rotation)
        {
            StopWalking();
            if (nav != null && nav.enabled) nav.enabled = false;
            bound = false;
            transform.SetPositionAndRotation(position, rotation);
        }

        internal void WalkLocallyForCouple(Vector3 destinationPoint)
        {
            if (nav != null && nav.enabled)
            {
                StopWalking();
                nav.enabled = false;
                bound = false;
            }
            Vector3 direction = Vector3.ProjectOnPlane(destinationPoint - transform.position, Vector3.up);
            if (direction.sqrMagnitude < .05f) return;
            Vector3 step = Vector3.ClampMagnitude(direction, WalkSpeed * Time.deltaTime);
            if (step.sqrMagnitude < .000001f) return;
            if (Physics.Raycast(transform.position + Vector3.up * .9f, direction.normalized, .42f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return;
            var next = transform.position + step;
            if (Physics.Raycast(next + Vector3.up, Vector3.down, out var ground, 2.1f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) next.y = ground.point.y;
            transform.SetPositionAndRotation(next, Quaternion.LookRotation(direction));
            SetWalking(true);
        }
    }
}
