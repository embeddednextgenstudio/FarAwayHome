using Unity.FPS.Gameplay;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    public sealed class ShipDeckSystems : MonoBehaviour
    {
        sealed class Door
        {
            public Transform frame;
            public Transform left;
            public Transform right;
            public Vector3 leftClosed;
            public Vector3 rightClosed;
            public float opening;
            public float keepOpenUntil;
            public bool targetOpen;
            public AudioSource sound;
        }

        Door[] doors;
        Door airlockInner, airlockOuter, pressurizedSide, nextSide;
        TMPro.TextMeshPro pressureDisplay;
        float pressureStarted = -1f;
        PlayerCharacterController player;
        MainHubFemaleSoldierCompanion[] allies;
        Transform planetaryChart;
        float refreshAt;

        void Awake()
        {
            var frames = transform.Find("Automatic Doors");
            doors = new Door[frames.childCount];
            for (int i = 0; i < frames.childCount; i++)
            {
                var frame = frames.GetChild(i);
                var left = frame.Find("Left");
                var right = frame.Find("Right");
                doors[i] = new Door
                {
                    frame = frame, left = left, right = right, sound = CarrierSound.Emitter(frame.gameObject, 13f),
                    leftClosed = left.localPosition, rightClosed = right.localPosition
                };
                if (frame.name == "Airlock inner") airlockInner = doors[i];
                else if (frame.name == "Airlock outer") airlockOuter = doors[i];
            }
            planetaryChart = transform.Find("Operations Hub/Planetary Chart");
            if (planetaryChart)
                foreach (var collider in planetaryChart.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            var gauge = transform.Find("Boarding Airlock/Pressure readout");
            if (gauge) pressureDisplay = gauge.GetComponent<TMPro.TextMeshPro>();
            pressurizedSide = airlockOuter;
        }

        void Update()
        {
            if (Time.time >= refreshAt)
            {
                refreshAt = Time.time + .5f;
                if (!player) player = FindAnyObjectByType<PlayerCharacterController>();
                allies = FindObjectsByType<MainHubFemaleSoldierCompanion>();
            }

            if (airlockInner != null && airlockOuter != null && player)
                TickAirlockPressure(player.transform.position);

            foreach (var door in doors)
            {
                bool playerNear = player && InDoorArea(door, player.transform.position, 3f);
                bool allyNear = false, doorwayOccupied = false;
                if (allies != null)
                    foreach (var ally in allies)
                    {
                        if (!ally) continue;
                        allyNear |= InDoorArea(door, ally.transform.position, 3f);
                        doorwayOccupied |= InDoorArea(door, ally.transform.position, .65f);
                    }

                var linked = door == airlockInner ? airlockOuter : door == airlockOuter ? airlockInner : null;
                bool blocked = linked != null && (linked.opening > 0f || door != pressurizedSide || pressureStarted >= 0f);
                bool yieldToOtherDoor = linked != null && player && !playerNear && !doorwayOccupied &&
                    InDoorArea(linked, player.transform.position, 3f);
                bool near = !yieldToOtherDoor && (playerNear || allyNear);
                if (near && !blocked) door.keepOpenUntil = Time.time + 1.1f;
                if (blocked || yieldToOtherDoor) door.keepOpenUntil = 0f;
                bool targetOpen = !blocked && (near || Time.time < door.keepOpenUntil);
                if (targetOpen != door.targetOpen)
                {
                    door.targetOpen = targetOpen;
                    door.sound.Stop();
                    door.sound.pitch = targetOpen ? 1.08f : .91f;
                    door.sound.PlayOneShot(CarrierSound.Motor, .62f);
                }
                float previous = door.opening;
                door.opening = Mathf.MoveTowards(previous, targetOpen ? 1f : 0f, 2.8f * Time.deltaTime);
                if (previous != door.opening && (door.opening == 0f || door.opening == 1f))
                    door.sound.PlayOneShot(CarrierSound.Latch, door.opening == 0f ? .63f : .36f);
                float slide = Mathf.SmoothStep(0f, 1.65f, door.opening);
                door.left.localPosition = door.leftClosed - Vector3.right * slide;
                door.right.localPosition = door.rightClosed + Vector3.right * slide;
            }

            if (planetaryChart) planetaryChart.Rotate(Vector3.up, 8f * Time.deltaTime, Space.Self);
        }

        void TickAirlockPressure(Vector3 position)
        {
            if (pressureStarted >= 0f)
            {
                if (Time.time - pressureStarted >= 6f)
                {
                    pressurizedSide = nextSide;
                    pressureStarted = -1f;
                }
            }
            else
            {
                var other = pressurizedSide == airlockInner ? airlockOuter : airlockInner;
                if (pressurizedSide.opening <= 0f && InDoorArea(other, position, 3f) &&
                    !InDoorArea(pressurizedSide, position, .9f))
                {
                    nextSide = other;
                    pressureStarted = Time.time;
                    if (pressureDisplay) SciFiSoundBank.PlayAt(pressureDisplay, SciFiSoundBank.Cue.PressureRelease, .67f, 15f);
                }
            }

            if (pressureDisplay)
                pressureDisplay.text = OrbitalAirlock.PressureReadout(pressureStarted >= 0f ? Time.time - pressureStarted : -1f);
        }

        void OnGUI()
        {
            if (!player || airlockInner == null || airlockOuter == null) return;
            var chamber = airlockInner.frame.InverseTransformPoint(player.transform.position);
            if (Mathf.Abs(chamber.x) > 3.3f || chamber.z > 0f || chamber.z < -7f) return;
            string message = pressureStarted >= 0f
                ? "AIRLOCK   ·   Equalizing pressure  " + Mathf.Clamp01((Time.time - pressureStarted) / 6f).ToString("P0")
                : pressurizedSide == airlockInner ? "AIRLOCK   ·   Inner door ready" : "AIRLOCK   ·   Approach the inner door to cycle pressure";
            ReadableGameText.DrawNotice(message, .77f);
        }

        static bool InDoorArea(Door door, Vector3 position, float depth)
        {
            var point = door.frame.InverseTransformPoint(position);
            return Mathf.Abs(point.x) < 2.1f && Mathf.Abs(point.z) < depth && point.y > -.8f && point.y < 2.8f;
        }
    }
}
