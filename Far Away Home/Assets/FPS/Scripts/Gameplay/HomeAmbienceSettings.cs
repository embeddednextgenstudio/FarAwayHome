using UnityEngine;

namespace FarAwayHome.Gameplay
{
    public sealed class HomeAmbienceSettings : ScriptableObject
    {
        public AudioClip DanceMusic;
        public GameObject VisitorPrefab;
        public AnimationClip ResidentIdle;
        public AnimationClip ResidentSeated;
        public AnimationClip ResidentKissA;
        public AnimationClip ResidentKissB;

        static HomeAmbienceSettings s_Settings;
        internal static HomeAmbienceSettings Current => s_Settings ? s_Settings :
            (s_Settings = Resources.Load<HomeAmbienceSettings>("Home Ambience"));

        internal static void Configure(CompanionBedSleep companion)
        {
            if (!companion.HomeInterior) return;
            var settings = Current;
            if (settings)
            {
                if (!companion.HomeDanceMusic) companion.HomeDanceMusic = settings.DanceMusic;
                if (!companion.HomeVisitorPrefab) companion.HomeVisitorPrefab = settings.VisitorPrefab;
            }

            Transform home = companion.HomeInterior.transform.parent;
            if (!home || home.Find("Companion home lighting")) return;
            var fills = new GameObject("Companion home lighting").transform;
            fills.SetParent(home, false);
            foreach (var light in home.GetComponentsInChildren<Light>(true))
            {
                if (light.name != "Interior Light") continue;
                bool bedroom = home.InverseTransformPoint(light.transform.position).x < 0f;
                light.color = bedroom ? new Color(.82f, .90f, 1f) : new Color(1f, .85f, .71f);
                light.intensity = bedroom ? 2.8f : 2.35f;
            }
            AddFill(fills, home, "Bedroom companion fill", new Vector3(-4.10f, 2.05f, .68f), new Color(1f, .90f, .82f), 1.65f, 4.2f);
            AddFill(fills, home, "Companion computer fill", new Vector3(4.50f, 1.90f, -2.40f), new Color(.88f, .94f, 1f), 1.28f, 3.7f);
        }

        static void AddFill(Transform fills, Transform home, string name, Vector3 position, Color color, float intensity, float range)
        {
            if (home.Find(name)) return;
            var go = new GameObject(name);
            go.transform.SetParent(fills, false);
            go.transform.localPosition = position;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = LightShadows.None;
        }
    }
}
