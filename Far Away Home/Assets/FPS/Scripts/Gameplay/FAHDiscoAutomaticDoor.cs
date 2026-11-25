using UnityEngine;

public sealed class FAHDiscoAutomaticDoor : MonoBehaviour
{
    public Transform leftPanel;
    public Transform rightPanel;
    public float openDistance = 4f;
    public float slideDistance = 1.05f;
    public float slideSpeed = 3f;
    public float holdSeconds = 1.5f;
    Vector3 leftClosed, rightClosed;
    float holdUntil;
    AudioSource doorAudio;
    bool wasOpen;
    void Awake()
    {
        if (leftPanel) leftClosed = leftPanel.localPosition;
        if (rightPanel) rightClosed = rightPanel.localPosition;
    }
    float nextVisitorCheck;
    bool visitorNearby;
    void Update()
    {
        if (!leftPanel || !rightPanel) return;
        bool nearby = false;
        var camera = Camera.main;
        if (camera && Vector3.Distance(camera.transform.position, transform.position) < openDistance)
            nearby = true;
        if (!nearby) nearby = FarAwayHome.LivingWorld.FAHLivingWorldAgent.HasDoorVisitor(transform.position, openDistance);
        if (Time.time >= nextVisitorCheck) { nextVisitorCheck = Time.time + .2f; visitorNearby = FarAwayHome.Gameplay.FAHDoorVisitors.IsNearby(transform.position, openDistance); }
        nearby |= visitorNearby;
        if (nearby) holdUntil = Time.time + holdSeconds;
        bool open = Time.time < holdUntil;
        if (open != wasOpen)
        {
            FarAwayHome.Gameplay.SciFiSoundBank.PlayDoor(this, ref doorAudio, open, .49f);
            wasOpen = open;
        }
        float step = slideSpeed * Time.deltaTime;
        leftPanel.localPosition = Vector3.MoveTowards(leftPanel.localPosition,
            leftClosed + Vector3.left * (open ? slideDistance : 0f), step);
        rightPanel.localPosition = Vector3.MoveTowards(rightPanel.localPosition,
            rightClosed + Vector3.right * (open ? slideDistance : 0f), step);
    }
}
