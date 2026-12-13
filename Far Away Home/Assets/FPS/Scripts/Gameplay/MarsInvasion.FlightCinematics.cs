using UnityEngine;

namespace FarAwayHome.Gameplay
{
    /// <summary>
    /// Connects FlightCommsBackdrop, FighterDeathSequence and FlightChaosDirector to the existing mission.
    /// Everything here is additive: it reuses Speak, PlayEnemySound, EmitFlightBlast and the existing materials and
    /// audio, and never changes hull values, targets, phases or saves.
    /// Drop this file next to the other MarsInvasion.*.cs partials (Assets/FPS/Scripts/Gameplay).
    /// </summary>
    internal sealed partial class MarsInvasion
    {
        [Header("Mission 01 flight cinematics")]
        [SerializeField] bool cinematicCrashes = true;
        [SerializeField] bool ambientBattle = true;
        [Tooltip("Optional pilot scream. Subtitles and radio lines play without it.")]
        [SerializeField] AudioClip pilotScream;

        readonly FlightChaosDirector flightChaos = new FlightChaosDirector();
        Transform flightEffects;
        FighterDeathSequence commanderCrash;
        float shakeScale = 1f;

        /// <summary>Maxime's jet while a flight phase is running, otherwise null. Used by the comms portrait.</summary>
        internal static Transform WingmanJet
        {
            get
            {
                var director = streetDirector;
                if (!director || !director.mayJet || !director.mayJet.gameObject.activeInHierarchy) return null;
                return director.phase is Phase.Launching or Phase.Ascent or Phase.Dogfight or Phase.OrbitCruise
                    ? director.mayJet : null;
            }
        }

        internal static Material CommsStreakMaterial
        {
            get
            {
                if (!streetDirector || !streetDirector.EnsureIncidentParticleMaterials()) return null;
                return streetDirector.flameMaterial;
            }
        }

        internal static Transform FlightCommsWingman(Transform subject) =>
            streetDirector && streetDirector.may == subject ? WingmanJet : null;

        internal static bool FlightCommsInOrbit => streetDirector && streetDirector.orbitalView;

        internal static float FlightImpactMotion => streetDirector ? streetDirector.storyboardImpactMotion : 0f;

        Transform FlightEffectRoot()
        {
            if (flightEffects) return flightEffects;
            flightEffects = new GameObject("Mission flight cinematic effects").transform;
            flightEffects.SetParent(orbit ? orbit.transform : group.transform, false);
            return flightEffects;
        }

        void ClearFlightCinematics()
        {
            flightChaos.End();
            if (flightEffects) Destroy(flightEffects.gameObject);
            flightEffects = null;
            commanderCrash = null;
        }

        // ---- camera shake that reaches the cockpit / chase camera (the old ImpactShake only reached the opening) ----
        Vector3 FlightShake()
        {
            float elapsed = Time.unscaledTime - lastImpact;
            const float duration = .7f;
            if (elapsed >= duration) return Vector3.zero;
            float intensity = .16f * shakeScale * storyboardImpactMotion * Mathf.Pow(1f - elapsed / duration, 2f);
            return new Vector3(Mathf.Sin(elapsed * 109f), Mathf.Cos(elapsed * 146f), 0f) * intensity;
        }

        void AddFlightShake(float strength)
        {
            shakeScale = Mathf.Clamp(strength * 1.5f, .15f, 1.5f);
            lastImpact = Time.unscaledTime;
        }

        // ---- cinematic crash for enemy fighters --------------------------------------------------------------------
        bool PlayCinematicDeath(Transform target, bool boss)
        {
            if (!cinematicCrashes || !target || target == leadJet || target == carrierHull ||
                !cinema || !EnsureIncidentParticleMaterials()) return false;
            int layer = urbanSortie ? target.gameObject.layer : OrbitalLayer;
            Vector3 worldVelocity = target == enemyJet && target.parent
                ? target.parent.TransformVector(enemyVelocity)
                : Vector3.zero; // the sequence falls back to forward * 30
            if (!pilotScream) pilotScream = Resources.Load<AudioClip>("InvasionDialogue/FlightPilotScream");
            var crash = FighterDeathSequence.Begin(target, worldVelocity, boss, urbanSortie,
                DeathKit(boss, layer, FlightEffectRoot()), cinema);
            if (boss && target == enemyJet) commanderCrash = crash;
            return crash;
        }

        FighterDeathSequence.Kit DeathKit(bool boss, int layer, Transform effects) => new FighterDeathSequence.Kit
        {
            Parent = effects,
            Flame = flameMaterial,
            Smoke = smokeMaterial,
            Explosion = shipExplosion ? shipExplosion : boss ? commanderDeath : soldierDeath,
            Scream = pilotScream,
            Blast = (at, scale) => { if (effects) EmitFlightBlast(effects, at, layer, scale); },
            Shake = AddFlightShake,
            Radio = SpeakFlightRadio,
            Sound = (clip, at, volume, pitch) => PlayEnemySound(clip, at, volume, pitch, .45f),
        };

        // ---- ambient battle ----------------------------------------------------------------------------------------
        void BeginFlightChaos(float intensity)
        {
            if (!ambientBattle || !EnsureIncidentParticleMaterials()) return;
            int layer = urbanSortie ? 0 : OrbitalLayer;
            var effects = FlightEffectRoot();
            flightChaos.Begin(new FlightChaosDirector.Kit
            {
                Parent = effects,
                Layer = layer,
                Flame = flameMaterial,
                Smoke = smokeMaterial,
                Explosion = shipExplosion ? shipExplosion : soldierDeath,
                Cannon = shipCannon,
                Blast = (at, scale) => { if (effects) EmitFlightBlast(effects, at, layer, scale); },
                Shake = AddFlightShake,
                Radio = SpeakFlightRadio,
                Sound = (clip, at, volume, pitch) => PlayEnemySound(clip, at, volume, pitch, .45f),
                PlayerJet = () => leadJet,
                RadioBusy = () => Time.unscaledTime < subtitleUntil,
                Gravity = urbanSortie ? 13f : 0f,
            }, InvasionGraphicsBudget.Reduced ? intensity * .65f : intensity);
        }

        void SpeakFlightRadio(string speaker, string line)
        {
            if (Time.unscaledTime >= subtitleUntil) Speak(null, speaker, line);
        }

        /// <summary>Call from SetPhase(next).</summary>
        void UpdateFlightChaosForPhase(Phase next)
        {
            switch (next)
            {
                case Phase.Launching: BeginFlightChaos(.5f); break;
                case Phase.Dogfight: BeginFlightChaos(1f); break;
                case Phase.Ascent: BeginFlightChaos(.7f); break;
                case Phase.Boarding: flightChaos.End(); break;
                default: ClearFlightCinematics(); break;
            }
        }
    }
}
