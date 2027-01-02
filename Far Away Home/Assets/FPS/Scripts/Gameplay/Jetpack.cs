
using Unity.FPS.Game;
using UnityEngine;
using UnityEngine.Events;

namespace Unity.FPS.Gameplay
{
    [RequireComponent(typeof(AudioSource))]
    [RequireComponent(typeof(PlayerCharacterController))]
    [RequireComponent(typeof(PlayerInputHandler))]
    public class Jetpack : MonoBehaviour
    {
        [Header("References")]
        public AudioSource AudioSource;
        public ParticleSystem[] JetpackVfx;

        [Header("Unlock")]
        public bool IsJetpackUnlockedAtStart = false;

        [Header("Flight")]
        [Min(0f)] public float JetpackAcceleration = 14f;
        [Min(0f)] public float MaxAscentSpeed = 11f;
        [Min(0f)] public float MaxDescentSpeed = 16f;

        [Tooltip("How quickly thrust reaches full power")]
        [Min(0.01f)] public float ThrustResponse = 0.12f;

        [Tooltip("How quickly thrust fades when released")]
        [Min(0.01f)] public float ThrustRelease = 0.18f;

        [Range(0f, 1f)]
        public float JetpackDownwardVelocityCancelingFactor = 0.65f;

        [Header("Fuel")]
        [Min(0.01f)] public float ConsumeDuration = 3f;
        [Min(0.01f)] public float RefillDurationGrounded = 2f;
        [Min(0.01f)] public float RefillDurationInTheAir = 6f;
        [Min(0f)] public float RefillDelay = 1.25f;

        [Range(0.01f, 1f)]
        public float MinimumFuelToRestart = 0.15f;

        [Header("Audio")]
        public AudioClip JetpackSfx;
        [Range(0f, 1f)] public float EngineVolume = 0.75f;
        public float IdlePitch = 0.85f;
        public float FullThrustPitch = 1.2f;
        [Min(0.01f)] public float AudioResponse = 0.12f;

        [Header("VFX")]
        [Min(0f)] public float MaxEmissionRate = 65f;
        [Min(0.01f)] public float VfxResponse = 0.12f;

        [Header("Events")]
        public UnityEvent OnFuelEmpty;
        public UnityEvent OnJetpackStarted;
        public UnityEvent OnJetpackStopped;

        PlayerCharacterController m_Player;
        PlayerInputHandler m_Input;

        bool m_CanUseJetpack;
        bool m_IsThrusting;
        bool m_FuelDepleted;
        public bool DuringJetDrop { get; private set; }
        GameObject m_DropModel;
        Material m_DropShell;
        Material m_DropThrusters;
        Transform thirdPersonChest;
        FarAwayHome.Gameplay.FreeJetThrusters backpackExhaust;

        internal void ShowThirdPersonPack(Transform chest, Transform body)
        {
            if (!chest && !thirdPersonChest) return;
            if (!m_DropModel) BuildDropModel();
            if (!m_DropModel) return;
            var pack = m_DropModel.transform;
            if (chest)
            {
                if (thirdPersonChest != chest)
                {
                    thirdPersonChest = chest;
                    m_DropModel.SetActive(true);
                    if (!backpackExhaust)
                    {
                        backpackExhaust = m_DropModel.AddComponent<FarAwayHome.Gameplay.FreeJetThrusters>();
                        backpackExhaust.Backpack = true;
                    }
                }
                var spine = chest.parent;
                var up = spine ? (chest.position - spine.position).normalized : body.up;
                if (Vector3.Dot(up, body.up) < .6f) up = body.up;
                var rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(body.forward, up), up);
                pack.SetPositionAndRotation(chest.position + rotation * new Vector3(0, .035f, -.205f), rotation);
                return;
            }
            thirdPersonChest = null;
            if (backpackExhaust) backpackExhaust.Throttle = 0f;
            pack.SetLocalPositionAndRotation(new Vector3(0f, 1.26f, -.34f), Quaternion.identity);
            m_DropModel.SetActive(DuringJetDrop);
        }

        internal void BeginJetDrop()
        {
            DuringJetDrop = true;
            if (!m_DropModel) BuildDropModel();
            if (m_DropModel) m_DropModel.SetActive(true);
            m_CanUseJetpack = true;
            m_FuelDepleted = false;
            CurrentFillRatio = 1f;
        }

        internal void EndJetDrop()
        {
            DuringJetDrop = false;
            if (m_DropModel && !thirdPersonChest) m_DropModel.SetActive(false);
        }

        void BuildDropModel()
        {
            var prefab = Resources.Load<GameObject>("PlanetaryJetpack/Jetpack");
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!prefab || !shader) return;

            m_DropModel = Instantiate(prefab, transform, false);
            m_DropModel.name = "Planetary descent jetpack";
            m_DropModel.transform.SetLocalPositionAndRotation(new Vector3(0f, 1.26f, -.34f), Quaternion.identity);
            m_DropShell = new Material(shader);
            m_DropShell.mainTexture = Resources.Load<Texture2D>("PlanetaryJetpack/backpack35wg_baseColor");
            m_DropThrusters = new Material(shader);
            m_DropThrusters.mainTexture = Resources.Load<Texture2D>("PlanetaryJetpack/WEP_Bazooka_D_baseColor");
            foreach (var renderer in m_DropModel.GetComponentsInChildren<MeshRenderer>())
                renderer.sharedMaterial = renderer.name.StartsWith("Thruster") ? m_DropThrusters : m_DropShell;
        }

        void OnDestroy()
        {
            if (m_DropShell) Destroy(m_DropShell);
            if (m_DropThrusters) Destroy(m_DropThrusters);
        }

        float m_LastTimeOfUse;
        float m_JumpHeldAt = -1f;
        float m_Thrust;
        float m_ThrustVelocity;
        float m_VisualThrust;
        float m_VisualVelocity;
        float m_AudioVelocity;

        float[] m_BaseEmissionRates;

        public float CurrentFillRatio { get; private set; } = 1f;
        public bool IsJetpackUnlocked { get; private set; }
        public bool IsThrusting => m_IsThrusting;
        public float ThrustAmount => m_Thrust;

        public UnityAction<bool> OnUnlockJetpack;

        public bool IsPlayergrounded() => m_Player.IsGrounded;

        void Awake()
        {
            m_Player = GetComponent<PlayerCharacterController>();
            m_Input = GetComponent<PlayerInputHandler>();

            if (!AudioSource)
                AudioSource = GetComponent<AudioSource>();

            AudioSource.playOnAwake = false;
            AudioSource.loop = true;
            AudioSource.clip = JetpackSfx;
            AudioSource.volume = 0f;
            AudioSource.pitch = IdlePitch;

            if (JetpackVfx == null)
                JetpackVfx = new ParticleSystem[0];

            m_BaseEmissionRates = new float[JetpackVfx.Length];

            for (int i = 0; i < JetpackVfx.Length; i++)
            {
                if (!JetpackVfx[i]) continue;

                var emission = JetpackVfx[i].emission;
                m_BaseEmissionRates[i] =
                    emission.rateOverTimeMultiplier;

                emission.rateOverTimeMultiplier = 0f;
                // Distance emission also runs during walking, cutscenes and warps.
                emission.rateOverDistance = 0f;
                emission.enabled = true;
                var main = JetpackVfx[i].main;
                main.playOnAwake = false;
                JetpackVfx[i].Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        void Start()
        {
            IsJetpackUnlocked |= IsJetpackUnlockedAtStart;
            CurrentFillRatio = 1f;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            UpdateActivation();
            UpdateFuel(dt);
            UpdateFlight(dt);
            UpdatePresentation(dt);
        }

        void UpdateActivation()
        {
            // A single held jump transitions directly into EVA thrust on liftoff.
            if (m_Player.LunarEVA)
            {
                m_JumpHeldAt = -1f;
                m_CanUseJetpack = !m_Player.IsGrounded && !m_Player.IsDead && m_Player.enabled;
                return;
            }
            if(m_Input.GetJumpInputHeld())
            {
                if(m_JumpHeldAt<0f) m_JumpHeldAt=Time.unscaledTime;
            }
            else m_JumpHeldAt=-1f;

            if (m_Player.IsGrounded)
            {
                m_CanUseJetpack = false;
            }
            else if (!m_Player.HasJumpedThisFrame && (m_Input.GetJumpInputDown() ||
                     (m_JumpHeldAt>=0f && Time.unscaledTime-m_JumpHeldAt>=m_Input.HoldDuration)))
            {
                m_CanUseJetpack = true;
            }
        }

        void UpdateFuel(float dt)
        {
            if (!IsJetpackUnlocked && !DuringJetDrop && !m_Player.LunarEVA) return;

            // Fuel exhaustion requires a minimum refill
            // before the engine can restart.
            if (m_FuelDepleted &&
                CurrentFillRatio >= MinimumFuelToRestart)
            {
                m_FuelDepleted = false;
            }

            if (m_IsThrusting) return;

            if (Time.time - m_LastTimeOfUse < RefillDelay)
                return;

            float duration = m_Player.IsGrounded
                ? RefillDurationGrounded
                : RefillDurationInTheAir;

            CurrentFillRatio = Mathf.MoveTowards(
                CurrentFillRatio,
                1f,
                dt / Mathf.Max(0.01f, duration));
        }

        void UpdateFlight(float dt)
        {
            bool wantsThrust =
                (IsJetpackUnlocked || DuringJetDrop || m_Player.LunarEVA) &&
                m_CanUseJetpack &&
                m_Input.GetJumpInputHeld() &&
                !m_FuelDepleted &&
                CurrentFillRatio > 0f;

            if (wantsThrust)
            {
                m_LastTimeOfUse = Time.time;

                CurrentFillRatio = Mathf.Max(
                    0f,
                    CurrentFillRatio -
                    dt / Mathf.Max(0.01f, DuringJetDrop ? Mathf.Max(ConsumeDuration, 15f) : ConsumeDuration));

                if (CurrentFillRatio <= 0f)
                {
                    m_FuelDepleted = true;
                    OnFuelEmpty?.Invoke();
                }
            }

            bool previousThrusting = m_IsThrusting;
            m_IsThrusting = wantsThrust;

            if (m_IsThrusting && !previousThrusting)
                OnJetpackStarted?.Invoke();

            if (!m_IsThrusting && previousThrusting)
                OnJetpackStopped?.Invoke();

            float target = wantsThrust ? 1f : 0f;
            float response = wantsThrust
                ? ThrustResponse
                : ThrustRelease;

            m_Thrust = Mathf.SmoothDamp(
                m_Thrust,
                target,
                ref m_ThrustVelocity,
                response,
                Mathf.Infinity,
                dt);

            m_Thrust = Mathf.Clamp01(m_Thrust);

            if (m_Thrust <= 0.001f) return;

            Vector3 velocity = m_Player.CharacterVelocity;

            // Counter gravity only while producing thrust.
            float acceleration =
                JetpackAcceleration +
                m_Player.MovementGravity;

            // Smoothly compensate downward movement.
            if (velocity.y < 0f)
            {
                float downwardSpeed = -velocity.y;

                float recoveryAcceleration =
                    downwardSpeed *
                    JetpackDownwardVelocityCancelingFactor;

                acceleration += recoveryAcceleration;
            }

            velocity.y += acceleration * m_Thrust * dt;

            // Cap ascent speed. Do not forcibly cancel
            // a faster fall when thrust is released.
            if (velocity.y > MaxAscentSpeed)
                velocity.y = MaxAscentSpeed;

            m_Player.CharacterVelocity = velocity;
        }

        void UpdatePresentation(float dt)
        {
            m_VisualThrust = Mathf.SmoothDamp(
                m_VisualThrust,
                m_Thrust,
                ref m_VisualVelocity,
                VfxResponse,
                Mathf.Infinity,
                dt);

            m_VisualThrust = Mathf.Clamp01(m_VisualThrust);
            if (thirdPersonChest && backpackExhaust) backpackExhaust.Throttle = m_VisualThrust;

            // Progressive particle emission.
            for (int i = 0; i < JetpackVfx.Length; i++)
            {
                if (!JetpackVfx[i]) continue;

                var emission = JetpackVfx[i].emission;

                float baseRate = m_BaseEmissionRates[i] > 0f
                    ? m_BaseEmissionRates[i]
                    : MaxEmissionRate;

                var trail = JetpackVfx[i];
                if (m_VisualThrust > .025f && m_Player.enabled && !m_Player.IsDead && !thirdPersonChest)
                {
                    emission.rateOverTimeMultiplier = baseRate * m_VisualThrust;
                    if (!trail.isPlaying) trail.Play();
                }
                else if (trail.isPlaying || trail.particleCount > 0)
                    trail.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }

            // Smooth engine volume.
            float targetVolume =
                m_Thrust * EngineVolume;

            AudioSource.volume = Mathf.SmoothDamp(
                AudioSource.volume,
                targetVolume,
                ref m_AudioVelocity,
                AudioResponse,
                Mathf.Infinity,
                dt);

            AudioSource.pitch = Mathf.Lerp(
                IdlePitch,
                FullThrustPitch,
                m_Thrust);

            if (JetpackSfx && m_Thrust > 0.01f)
            {
                if (!AudioSource.isPlaying)
                    AudioSource.Play();
            }
            else if (AudioSource.isPlaying &&
                     AudioSource.volume < 0.01f)
            {
                AudioSource.Stop();
            }
        }

        public bool TryUnlock()
        {
            if (IsJetpackUnlocked)
                return false;

            IsJetpackUnlocked = true;
            m_LastTimeOfUse = Time.time;

            OnUnlockJetpack?.Invoke(true);
            return true;
        }

        void OnDisable()
        {
            ShowThirdPersonPack(null, null);
            EndJetDrop();
            m_IsThrusting = false;
            m_Thrust = 0f;
            m_ThrustVelocity = 0f;

            if (AudioSource)
                AudioSource.Stop();

            if (JetpackVfx == null) return;

            foreach (var vfx in JetpackVfx)
            {
                if (vfx)
                    vfx.Stop(true,
                        ParticleSystemStopBehavior
                        .StopEmittingAndClear);
            }
        }
    }
}
