using UnityEngine;

namespace FarAwayHome.Gameplay
{
    /// <summary>Proximity sliding door. Only moves its own door panels, never the player.</summary>
    public sealed class FAHHabitatSlidingDoor : MonoBehaviour
    {
        public Transform LeftPanel;
        public Transform RightPanel;
        public float OpenDistance = 3.2f;
        public float DetectionRange = 3.5f;
        public float OpenSpeed = 3f;
        Vector3 leftClosed;
        AudioSource doorAudio;
        bool wasOpen;
        Vector3 rightClosed;
        void Awake()
        {
            if (LeftPanel) leftClosed = LeftPanel.localPosition;
            if (RightPanel) rightClosed = RightPanel.localPosition;
        }
        void Update()
        {
            var cam = Camera.main;
            bool open = cam && Vector3.Distance(cam.transform.position,transform.position) < DetectionRange;
            if (open != wasOpen)
            {
                SciFiSoundBank.PlayDoor(this, ref doorAudio, open, .56f, airlock: true);
                wasOpen = open;
            }
            float delta = Mathf.Max(.1f,OpenSpeed) * Time.deltaTime;
            if (LeftPanel) LeftPanel.localPosition = Vector3.MoveTowards(
                LeftPanel.localPosition,open ? leftClosed + Vector3.left * (OpenDistance * .5f) : leftClosed,delta);
            if (RightPanel) RightPanel.localPosition = Vector3.MoveTowards(
                RightPanel.localPosition,open ? rightClosed + Vector3.right * (OpenDistance * .5f) : rightClosed,delta);
        }
    }
}
