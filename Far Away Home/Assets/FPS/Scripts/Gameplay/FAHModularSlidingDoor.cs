using UnityEngine;

public sealed class FAHModularSlidingDoor : MonoBehaviour
{
    public Transform leftPanel;
    public Transform rightPanel;
    public AudioClip openClip;
    public AudioClip closeClip;
    [Min(.5f)] public float triggerDistance = 3.5f;
    [Min(.1f)] public float slideDistance = .9f;
    [Min(.1f)] public float speed = 2.8f;
    [Min(0f)] public float holdTime = 1.25f;
    Vector3 leftHome, rightHome;
    AudioSource audioSource;
    float openUntil;
    bool wasOpen;

    void Awake()
    {
        if (leftPanel) leftHome = leftPanel.localPosition;
        if (rightPanel) rightHome = rightPanel.localPosition;
        audioSource = GetComponent<AudioSource>();
    }

    public void RequestOpen() => openUntil = Time.time + Mathf.Max(.1f, holdTime);

    float nextVisitorCheck;
    bool visitorNearby;
    void Update()
    {
        if (!leftPanel || !rightPanel) return;
        var cam = Camera.main;
        if (cam && Vector3.Distance(cam.transform.position, transform.position +
            transform.up * 1.4f) < triggerDistance)
            RequestOpen();
        if (Time.time >= nextVisitorCheck) { nextVisitorCheck = Time.time + .2f; visitorNearby = FarAwayHome.Gameplay.FAHDoorVisitors.IsNearby(transform.position, triggerDistance); }
        if (visitorNearby) RequestOpen();
        bool opening = Time.time < openUntil;
        if (opening != wasOpen)
        {
            if (audioSource)
            {
                var clip = opening ? openClip : closeClip;
                if (clip) audioSource.PlayOneShot(clip);
            }
            wasOpen = opening;
        }
        float delta = speed * Time.deltaTime;
        leftPanel.localPosition = Vector3.MoveTowards(leftPanel.localPosition,
            leftHome + Vector3.left * (opening ? slideDistance : 0f), delta);
        rightPanel.localPosition = Vector3.MoveTowards(rightPanel.localPosition,
            rightHome + Vector3.right * (opening ? slideDistance : 0f), delta);
    }
}
