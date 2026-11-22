using System.Collections.Generic;
using UnityEngine;
using Unity.FPS.Game;

namespace FarAwayHome.Gameplay
{
    public sealed partial class CompanionBedSleep
    {
        static ActorsManager safetyManager;
        static Actor[] fallbackSafetyActors;
        static float nextSafetyManagerLookup, nextSafetyFallback;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetSafetyLookup()
        {
            safetyManager = null;
            fallbackSafetyActors = null;
            nextSafetyManagerLookup = nextSafetyFallback = 0;
        }

        static IReadOnlyList<Actor> ActiveSafetyActors()
        {
            // The existing manager registers spawns and removes destroyed actors.
            // Positions, affiliations, activation and health are still checked live.
            if (!safetyManager && Time.unscaledTime >= nextSafetyManagerLookup)
            {
                nextSafetyManagerLookup = Time.unscaledTime + .5f;
                safetyManager = FindAnyObjectByType<ActorsManager>();
            }
            if (safetyManager && safetyManager.Actors != null) return safetyManager.Actors;
            // Retain support for isolated scenes without the normal game manager.
            if (fallbackSafetyActors == null || Time.unscaledTime >= nextSafetyFallback)
            {
                nextSafetyFallback = Time.unscaledTime + .5f;
                fallbackSafetyActors = FindObjectsByType<Actor>();
            }
            return fallbackSafetyActors;
        }

#if UNITY_EDITOR
        public string VerifySafetyQueryBehaviour()
        {
            if (!m_Actor || EnemySafetyRadius <= 0) return "Safety fixture unavailable";
            var manager = FindAnyObjectByType<ActorsManager>();
            if (!manager || manager.Actors == null) return "No actor registry for fixture";
            var point = new Vector3(100000,100000,100000);
            bool empty = !EnemiesNearby(point);
            var fixture = new GameObject("Temporary safety-query verification");
            fixture.transform.position = point;
            var actor = fixture.AddComponent<Actor>();
            actor.Affiliation = m_Actor.Affiliation + 1;
            var health = fixture.AddComponent<Health>();
            health.MaxHealth = 100; health.CurrentHealth = 100;
            manager.Actors.Add(actor);
            try
            {
                bool live = EnemiesNearby(point);
                health.CurrentHealth = 0;
                bool dead = !EnemiesNearby(point);
                health.CurrentHealth = 100;
                fixture.SetActive(false);
                bool inactive = !EnemiesNearby(point);
                return "Safety query: empty="+empty+" live enemy="+live+" dead ignored="+dead+" inactive ignored="+inactive;
            }
            finally { manager.Actors.Remove(actor); DestroyImmediate(fixture); }
        }
#endif
    }
}
