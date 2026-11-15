using UnityEngine;

public sealed class FAHDiscoRoofLaserMotion : MonoBehaviour
{
    public float speed = .5f;
    public float phase;
    Quaternion initial;
    void Awake() { initial = transform.localRotation; }
    void Update()
    {
        float t = Time.time * speed + phase;
        transform.localRotation = initial * Quaternion.Euler(
            Mathf.Sin(t * .73f) * 17f,
            Mathf.Sin(t) * 48f,
            0f);
    }
}
