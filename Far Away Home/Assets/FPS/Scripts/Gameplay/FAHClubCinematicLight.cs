using UnityEngine;

/// <summary>Self-contained nightclub light motion, no dependencies on gameplay or dancers.</summary>
[RequireComponent(typeof(Light))]
public sealed class FAHClubCinematicLight : MonoBehaviour
{
    public enum Pattern { Sweep, Orbit, Pulse, Strobe }
    public Pattern pattern = Pattern.Sweep;
    public float speed = 1f;
    public float phase;
    public float sweepRadius = 5f;
    public float intensityMultiplier = 1f;
    public Vector3 aimCenterLocal = Vector3.zero;
    public Transform clubRoot;
    Light lamp;
    float initialIntensity;

    void Awake()
    {
        lamp = GetComponent<Light>();
        initialIntensity = lamp.intensity;
    }

    void Update()
    {
        if (!lamp) return;
        float t = Time.time * Mathf.Max(.01f, speed) + phase;
        float wave = .5f + .5f * Mathf.Sin(t * 2.2f);
        switch (pattern)
        {
            case Pattern.Pulse:
                lamp.intensity = initialIntensity * intensityMultiplier * (.28f + .72f * wave);
                break;
            case Pattern.Strobe:
                lamp.intensity = initialIntensity * intensityMultiplier *
                    (Mathf.Sin(t * 12f) > .84f ? 1f : .04f);
                break;
            default:
                lamp.intensity = initialIntensity * intensityMultiplier * (.65f + .35f * wave);
                if (clubRoot)
                {
                    float x = pattern == Pattern.Orbit ? Mathf.Cos(t) * sweepRadius :
                        Mathf.Sin(t) * sweepRadius;
                    float z = pattern == Pattern.Orbit ? Mathf.Sin(t) * sweepRadius :
                        Mathf.Cos(t * .64f) * sweepRadius;
                    Vector3 worldTarget = clubRoot.TransformPoint(aimCenterLocal + new Vector3(x, 0f, z));
                    Vector3 direction = worldTarget - transform.position;
                    if (direction.sqrMagnitude > .01f)
                        transform.rotation = Quaternion.LookRotation(direction);
                }
                break;
        }
    }
}
