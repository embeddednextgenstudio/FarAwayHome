using UnityEngine;

namespace FarAwayHome.LivingWorld
{
    /// <summary>Optional local simulation clock. Does not change sky, lighting, or game time.</summary>
    public sealed class FAHLivingWorldClock : MonoBehaviour
    {
        [Range(0f,24f)] public float StartingHour = 12f;
        [Min(.01f)] public float GameMinutesPerRealSecond = .5f;
        public bool AdvanceTime = true;
        [SerializeField, Range(0f,24f)] float currentHour = 12f;
        public float Hour => currentHour;
        public bool IsNight => currentHour < 7f || currentHour >= 19f;

        void Awake() { currentHour = StartingHour % 24f; }
        void Update()
        {
            if (AdvanceTime)
                currentHour = Mathf.Repeat(currentHour + Time.deltaTime * GameMinutesPerRealSecond / 60f,24f);
        }
        public void SetHour(float hour) { currentHour = Mathf.Repeat(hour,24f); }
    }
}
