
using UnityEngine;

public class LightFlicker : MonoBehaviour
{
    public Light flickerLight;

    public float minIntensity = 0.5f;
    public float maxIntensity = 2.0f;

    public float minWait = 0.05f;
    public float maxWait = 0.2f;

    private float timer;
    private float targetIntensity;

    void Start()
    {
        if (flickerLight == null)
            flickerLight = GetComponent<Light>();

        targetIntensity = flickerLight.intensity;
    }

    void Update()
    {
        timer -= Time.deltaTime;

        if (timer <= 0)
        {
            targetIntensity = Random.Range(
                minIntensity,
                maxIntensity
            );

            timer = Random.Range(minWait, maxWait);
        }

        flickerLight.intensity = Mathf.Lerp(
            flickerLight.intensity,
            targetIntensity,
            Time.deltaTime * 10f
        );
    }
}
