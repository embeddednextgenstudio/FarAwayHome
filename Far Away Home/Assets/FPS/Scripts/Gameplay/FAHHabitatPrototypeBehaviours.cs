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
            float delta = Mathf.Max(.1f,OpenSpeed) * Time.deltaTime;
            if (LeftPanel) LeftPanel.localPosition = Vector3.MoveTowards(
                LeftPanel.localPosition,leftClosed + Vector3.left * (OpenDistance * .5f),open ? delta : delta);
            if (RightPanel) RightPanel.localPosition = Vector3.MoveTowards(
                RightPanel.localPosition,rightClosed + Vector3.right * (OpenDistance * .5f),delta);
            // Keep panel targets synchronized when closing.
            if (!open)
            {
                if (LeftPanel) LeftPanel.localPosition = Vector3.MoveTowards(LeftPanel.localPosition,leftClosed,delta);
                if (RightPanel) RightPanel.localPosition = Vector3.MoveTowards(RightPanel.localPosition,rightClosed,delta);
            }
        }
    }

    /// <summary>Decorative independent NPC idle. No player reference, AI controller or physics.</summary>
    public sealed class FAHHabitatAmbientNPC : MonoBehaviour
    {
        public float TurnAmplitude = 12f;
        public float TurnSpeed = .45f;
        public float IdleBob = .018f;
        Vector3 basePosition;
        Quaternion baseRotation;
        float phase;
        void Awake()
        {
            basePosition = transform.localPosition;
            baseRotation = transform.localRotation;
            phase = Random.Range(0f,6.28f);
        }
        void Update()
        {
            transform.localPosition = basePosition + Vector3.up * (Mathf.Sin(Time.time * 1.5f + phase) * IdleBob);
            transform.localRotation = baseRotation * Quaternion.Euler(0f,
                Mathf.Sin(Time.time * TurnSpeed + phase) * TurnAmplitude,0f);
        }
    }

    /// <summary>Subtle flicker for a few damaged interior lights.</summary>
    public sealed class FAHHabitatFlicker : MonoBehaviour
    {
        public Light TargetLight;
        public float FlickerProbabilityPerSecond = .25f;
        float baseline;
        float timer;
        void Awake() { if (TargetLight) baseline = TargetLight.intensity; }
        void Update()
        {
            if (!TargetLight) return;
            timer -= Time.deltaTime;
            if (timer <= 0f)
            {
                timer = Random.Range(.08f,.3f);
                bool dim = Random.value < FlickerProbabilityPerSecond * timer;
                TargetLight.intensity = dim ? baseline * Random.Range(.1f,.55f) : baseline;
            }
        }
    }
}
