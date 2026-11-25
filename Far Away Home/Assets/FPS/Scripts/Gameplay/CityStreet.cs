using UnityEngine;

namespace FarAwayHome.Gameplay
{
    internal static class CityStreet
    {
        internal static readonly Vector3[] Centers =
        {
            new(21f,-11.73f,-96f), new(1040f,-5.83f,-55f)
        };

        internal static readonly Vector3[] ParkCenters =
        {
            new(85f,-12.58f,-88f), new(1312f,-5.32f,-47f)
        };

        internal static int District(Vector3 point) => point.x < 500f ? 0 : 1;

        internal static bool Ground(Vector3 requested, float rise, out Vector3 point)
        {
            point = default;
            if (!Physics.Raycast(requested+Vector3.up*rise,Vector3.down,out var hit,rise+1.45f,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) ||
                hit.normal.y < .73f || Mathf.Abs(hit.point.y-requested.y)>1.45f ||
                hit.collider.attachedRigidbody) return false;
            point=hit.point+Vector3.up*.04f;
            return true;
        }

        internal static bool OpenPoint(Vector3 requested, out Vector3 point)
        {
            return Ground(requested,2.05f,out point) && !PrivateResidence.Contains(point) &&
                !Physics.CheckCapsule(point+Vector3.up*.51f,point+Vector3.up*1.43f,.25f,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
        }

        internal static bool Step(Transform actor, Vector3 toward, float amount)
        {
            var offset=Vector3.ProjectOnPlane(toward-actor.position,Vector3.up);
            if(offset.sqrMagnitude<.01f)return true;
            var stride=Vector3.ClampMagnitude(offset,amount);
            if(Physics.SphereCast(actor.position+Vector3.up*.61f,.22f,stride.normalized,out var hit,
                   stride.magnitude+.11f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) &&
                !hit.transform.IsChildOf(actor)) return false;
            if(!Ground(actor.position+stride,.62f,out var grounded) ||
                Mathf.Abs(grounded.y-actor.position.y)>.24f ||
                PrivateResidence.Crosses(actor.position, grounded)) return false;
            actor.SetPositionAndRotation(grounded,Quaternion.LookRotation(stride));
            return true;
        }
    }
}
