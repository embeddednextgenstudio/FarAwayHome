using UnityEngine;

namespace FarAwayHome.Gameplay
{
    /// <summary>A forward-flying, distance-parameterized approach followed by a level hover.</summary>
    public sealed class CarrierApproachPath
    {
        const int Samples = 64;
        readonly Vector3 start, firstControl, secondControl, end;
        readonly float[] distances = new float[Samples + 1];
        readonly float cruiseHeight;
        readonly Vector3 arrivalHeading;
        public float Length => distances[Samples];
        public Vector3 ArrivalHeading => arrivalHeading;

        public CarrierApproachPath(Vector3 origin, Vector3 forward, Vector3 hover)
        {
            start = origin;
            end = hover;
            Vector3 direct = Vector3.ProjectOnPlane(hover - origin, Vector3.up);
            float distance = direct.magnitude;
            cruiseHeight = Mathf.Max(origin.y, hover.y + (distance < 5f ? 0f : 108f));
            Vector3 initialHeading = Vector3.ProjectOnPlane(forward, Vector3.up).normalized;
            if (initialHeading.sqrMagnitude < .01f) initialHeading = Vector3.forward;
            if (distance < 3f) direct = initialHeading * 3f;
            direct.Normalize();
            // Make a curved reversal when the ship initially faces away from the destination.
            // A collinear U-turn would otherwise have a zero tangent and visually slide backwards.
            float alignment = Vector3.Dot(initialHeading, direct);
            Vector3 side = Vector3.Cross(Vector3.up, direct);
            float turnSide = Mathf.Sign(Vector3.Dot(initialHeading, side));
            if (Mathf.Abs(Vector3.Dot(initialHeading, side)) < .05f) turnSide = 1f;
            arrivalHeading = alignment < -.65f ? (direct - side * turnSide * .65f).normalized : direct;
            float lead = Mathf.Clamp(distance * .32f, 4f, 180f);
            if (distance < 3f) lead = 0f;
            firstControl = origin + initialHeading * lead;
            secondControl = hover - arrivalHeading * lead;
            Vector3 previous = HorizontalPoint(0f);
            for (int i = 1; i <= Samples; i++)
            {
                Vector3 point = HorizontalPoint(i / (float)Samples);
                distances[i] = distances[i - 1] + Vector3.Distance(previous, point);
                previous = point;
            }
        }

        Vector3 HorizontalPoint(float t)
        {
            float u = 1f - t;
            Vector3 point = u * u * u * start + 3f * u * u * t * firstControl +
                3f * u * t * t * secondControl + t * t * t * end;
            point.y = 0f;
            return point;
        }

        Vector3 HorizontalTangent(float t)
        {
            float u = 1f - t;
            Vector3 tangent = 3f * u * u * (firstControl - start) +
                6f * u * t * (secondControl - firstControl) + 3f * t * t * (end - secondControl);
            tangent.y = 0f;
            return tangent.sqrMagnitude > .0001f ? tangent.normalized : arrivalHeading;
        }

        float Parameter(float fraction)
        {
            if (Length < .01f) return fraction;
            float distance = Mathf.Clamp01(fraction) * Length;
            int index = System.Array.BinarySearch(distances, distance);
            if (index >= 0) return index / (float)Samples;
            index = Mathf.Clamp(~index, 1, Samples);
            return (index - 1 + Mathf.InverseLerp(distances[index - 1], distances[index], distance)) / Samples;
        }

        Vector3 Position(float distanceFraction)
        {
            Vector3 point = HorizontalPoint(Parameter(distanceFraction));
            point.y = distanceFraction < .30f
                ? Mathf.Lerp(start.y, cruiseHeight, Mathf.SmoothStep(0f,1f,distanceFraction / .30f))
                : Mathf.Lerp(cruiseHeight, end.y, Mathf.SmoothStep(0f,1f,(distanceFraction - .30f) / .70f));
            return point;
        }

        public void Sample(float timeFraction, out Vector3 position, out Quaternion rotation)
        {
            float time = Mathf.Clamp01(timeFraction);
            // Maintain initial forward speed and smoothly brake at the hover point.
            float fraction = time + time * time - time * time * time;
            position = Position(fraction);
            Vector3 heading = HorizontalTangent(Parameter(fraction));
            Vector3 delta = Position(Mathf.Min(1f, fraction + .006f)) - Position(Mathf.Max(0f, fraction - .006f));
            float horizontal = new Vector2(delta.x, delta.z).magnitude;
            float pitch = horizontal > .01f ? -Mathf.Atan2(delta.y, horizontal) * Mathf.Rad2Deg : 0f;
            float bank = -Vector3.SignedAngle(HorizontalTangent(Parameter(Mathf.Max(0f,fraction-.015f))),
                HorizontalTangent(Parameter(Mathf.Min(1f,fraction+.015f))), Vector3.up) * 1.5f;
            float level = Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.80f,1f,time));
            rotation = Quaternion.LookRotation(heading, Vector3.up) *
                Quaternion.Euler(Mathf.Lerp(Mathf.Clamp(pitch,-20f,20f),0f,level),0f,Mathf.Lerp(Mathf.Clamp(bank,-15f,15f),0f,level));
        }
    }
}
