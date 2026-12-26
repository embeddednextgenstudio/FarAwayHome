using UnityEngine;

namespace FarAwayHome.Gameplay
{
    [DisallowMultipleComponent]
    public sealed class MeridianSphere : MonoBehaviour
    {
        public enum Expression { Happy, Sad, Crying, Snow }

        [SerializeField] Renderer display;
        static readonly int Mood = Shader.PropertyToID("_Mood");
        MaterialPropertyBlock properties;
        FAHRegionalPrecipitation weather;
        float nextPoll;
        int previous = -1;

        public static Expression SelectExpression(bool attack, FAHRegionalPrecipitation.WeatherMode mode)
        {
            if (attack) return Expression.Crying;
            switch (mode)
            {
                case FAHRegionalPrecipitation.WeatherMode.Rain:
                case FAHRegionalPrecipitation.WeatherMode.Thunderstorm:
                    return Expression.Sad;
                case FAHRegionalPrecipitation.WeatherMode.Snow:
                    return Expression.Snow;
                default:
                    return Expression.Happy;
            }
        }

        void OnEnable()
        {
            nextPoll = 0;
            previous = -1;
        }

        void Update()
        {
            if (!display || Time.unscaledTime < nextPoll) return;
            nextPoll = Time.unscaledTime + .2f;
            if (!weather || !weather.isActiveAndEnabled)
            {
                weather = null;
                foreach (var candidate in FindObjectsByType<FAHRegionalPrecipitation>(FindObjectsInactive.Exclude))
                {
                    if (candidate.isActiveAndEnabled && !candidate.EarthRegion && candidate.gameObject.scene == gameObject.scene)
                    {
                        weather = candidate;
                        break;
                    }
                }
            }

            var mode = weather ? weather.Mode : FAHRegionalPrecipitation.WeatherMode.Clear;
            int current = (int)SelectExpression(MarsInvasion.StreetBattleAt(display.bounds.center), mode);
            if (current == previous) return;
            properties ??= new MaterialPropertyBlock();
            display.GetPropertyBlock(properties);
            properties.SetFloat(Mood, current);
            display.SetPropertyBlock(properties);
            previous = current;
        }
    }
}
