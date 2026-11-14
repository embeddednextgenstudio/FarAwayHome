using UnityEngine;

// A standalone, effects-only behaviour. Does not access NPCs or game systems.
public sealed class FAHDinoClubLightMotion : MonoBehaviour
{
    public float speed = 1f;
    public float phase;
    public bool pulseOnly;
    public Vector3 targetLocal = Vector3.zero;
    Light source;
    float baseIntensity;

    void Awake()
    {
        source = GetComponent<Light>();
        if (source) baseIntensity = source.intensity;
    }

    void Update()
    {
        if (!source) return;
        float t = Time.time * speed + phase;
        source.intensity = baseIntensity * (pulseOnly ? .65f + .35f * Mathf.Sin(t * 2f) :
            .85f + .15f * Mathf.Sin(t * 1.6f));
        if (!pulseOnly)
        {
            Vector3 aim = targetLocal + new Vector3(Mathf.Sin(t) * 3f, 0f, Mathf.Cos(t * .8f) * 3f);
            Vector3 direction = aim - transform.localPosition;
            if (direction.sqrMagnitude > .001f)
                transform.localRotation = Quaternion.LookRotation(direction);
        }
    }
}
