using UnityEngine;

namespace FarAwayHome.LivingWorld
{
    /// <summary>Optional local simulation clock. Does not change sky, lighting, or game time.</summary>
    public sealed class FAHLivingWorldClock : MonoBehaviour
    {
        [Range(0f,24f)] public float StartingHour = 12f;
        [Min(.01f)] public float GameMinutesPerRealSecond = .5f;
        public bool AdvanceTime = true;
        [Tooltip("Optional read-only link to the Mars day/night controller.")]
        public Gameplay.MarsDayNightWeather WorldTimeSource;
        [SerializeField, Range(0f,24f)] float currentHour = 12f;
        public float Hour => WorldTimeSource ? WorldTimeSource.TimeOfDay : currentHour;
        public bool IsNight => Hour < 7f || Hour >= 19f;

        void Awake() { currentHour = StartingHour % 24f; }
        void Update()
        {
            if (AdvanceTime && !WorldTimeSource)
                currentHour = Mathf.Repeat(currentHour + Time.deltaTime * GameMinutesPerRealSecond / 60f,24f);
        }
        public void SetHour(float hour) { currentHour = Mathf.Repeat(hour,24f); }
    }
}
