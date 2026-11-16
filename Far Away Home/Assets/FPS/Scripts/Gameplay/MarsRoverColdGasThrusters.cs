using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace FarAwayHome.Gameplay
{
    /// <summary>Arcade cold-gas assist for the kinematic terrain-following rover, not Rigidbody flight.</summary>
    [RequireComponent(typeof(MarsTwoSeatRover))]
    public sealed class MarsRoverColdGasThrusters : MonoBehaviour
    {
        public float MaxPressure = 100f;
        public float RechargePerSecond = 15f;
        public float BoostDrainPerSecond = 24f;
        public float BoostMultiplier = 1.85f;
        public float HopCost = 38f;
        public float HopPeakHeight = 3.2f;
        public float HopDuration = 1.1f;
        public float DodgeCost = 22f;
        public float DodgeSpeed = 8f;
        public ParticleSystem[] Nozzles;
        public AudioSource GasAudio;

        public float Pressure { get; private set; }
        public float HopHeight { get; private set; }
        public float ForwardBoostMultiplier { get; private set; } = 1f;
        public float LateralSpeed { get; private set; }
        MarsTwoSeatRover rover;
        float hopTime = -1f;
        float dodgeRemaining;
        float dodgeDirection;
        bool previousHop;
        bool previousLeft;
        bool active;

        void Awake()
        {
            rover = GetComponent<MarsTwoSeatRover>();
            Pressure = MaxPressure;
        }

        static bool Key(KeyCode code)
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null)
            {
                switch (code)
                {
                    case KeyCode.Space: return Keyboard.current.spaceKey.isPressed;
                    case KeyCode.LeftShift: return Keyboard.current.leftShiftKey.isPressed;
                    case KeyCode.Q: return Keyboard.current.qKey.isPressed;
                    case KeyCode.E: return Keyboard.current.eKey.isPressed;
                }
            }
#endif
            return Input.GetKey(code);
        }

        void Update()
        {
            bool driving = rover != null && rover.IsDriving;
            bool hop = Key(KeyCode.Space);
            bool left = Key(KeyCode.Q);
#if ENABLE_INPUT_SYSTEM
            if (Gamepad.current != null)
            {
                hop |= Gamepad.current.buttonSouth.isPressed;
                left |= Gamepad.current.buttonEast.isPressed;
            }
#endif
            if (driving)
            {
                if (hop && !previousHop && hopTime < 0f && Pressure >= HopCost)
                {
                    Pressure -= HopCost;
                    hopTime = 0f;
                }
                // E is reserved for exiting the rover: Q only dodges left.
                if (left && !previousLeft && Pressure >= DodgeCost)
                {
                    Pressure -= DodgeCost;
                    dodgeDirection = -1f;
                    dodgeRemaining = .32f;
                }
            }
            previousHop = hop;
            previousLeft = left;
            bool boostHeld = Key(KeyCode.LeftShift);
#if ENABLE_INPUT_SYSTEM
            if (Gamepad.current != null) boostHeld |= Gamepad.current.leftShoulder.isPressed;
#endif
            bool boost = driving && boostHeld && Pressure > 0f;
            if (boost)
                Pressure = Mathf.Max(0f, Pressure - BoostDrainPerSecond * Time.deltaTime);
            else
                Pressure = Mathf.Min(MaxPressure, Pressure + RechargePerSecond * Time.deltaTime);
            ForwardBoostMultiplier = boost ? BoostMultiplier : 1f;
            if (driving && hopTime >= 0f)
            {
                hopTime += Time.deltaTime;
                HopHeight = Mathf.Sin(Mathf.Clamp01(hopTime / HopDuration) * Mathf.PI) * HopPeakHeight;
                if (hopTime >= HopDuration) { hopTime = -1f; HopHeight = 0f; }
            }
            else { hopTime = -1f; HopHeight = 0f; }
            if (driving && dodgeRemaining > 0f)
            {
                dodgeRemaining = Mathf.Max(0f, dodgeRemaining - Time.deltaTime);
                LateralSpeed = dodgeDirection * DodgeSpeed * (dodgeRemaining / .32f);
            }
            else { dodgeRemaining = 0f; LateralSpeed = 0f; }
            active = boost || (driving && (HopHeight > .05f || dodgeRemaining > 0f));
            if (Nozzles != null)
                foreach (var nozzle in Nozzles)
                    if (nozzle != null)
                    {
                        var emission = nozzle.emission;
                        emission.enabled = active;
                    }
            if (GasAudio != null)
            {
                GasAudio.volume = Mathf.MoveTowards(GasAudio.volume, active ? .45f : 0f, Time.deltaTime * 2f);
                if (active && !GasAudio.isPlaying && GasAudio.clip != null) GasAudio.Play();
                if (!active && GasAudio.isPlaying && GasAudio.volume <= .001f) GasAudio.Stop();
            }
        }

        void OnGUI()
        {
            if (FarAwayHome.Gameplay.PhotoMode.IsActive) return;
            if (rover == null || !rover.IsDriving) return;
            GUI.Box(new Rect(12, Screen.height - 132, 226, 72),
                "COLD GAS  " + Mathf.CeilToInt(Pressure) + "%\nShift/LB BOOST   Space/A HOP   Q/B DODGE");
        }
    }
}
