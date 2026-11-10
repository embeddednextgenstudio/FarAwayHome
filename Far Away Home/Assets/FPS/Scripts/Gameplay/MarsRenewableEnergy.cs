using UnityEngine;

namespace FarAwayHome.Gameplay
{
    /// <summary>Lightweight visual operation of a Mars wind turbine and solar array.</summary>
    public sealed class MarsRenewableEnergy : MonoBehaviour
    {
        public Transform Rotor;
        [Min(0f)] public float RotorDegreesPerSecond = 42f;
        public bool SpinRotor = true;
        public Transform SolarPivot;
        public Light Sun;
        public bool TrackSun = true;
        [Range(0f,80f)] public float MaxSolarTilt = 55f;
        [Min(0f)] public float TrackingSpeed = 18f;

        void Update()
        {
            if (Rotor != null && SpinRotor)
                Rotor.Rotate(Vector3.forward, RotorDegreesPerSecond * Time.deltaTime, Space.Self);
            if (SolarPivot == null || !TrackSun) return;
            if (Sun == null)
            {
                if (RenderSettings.sun != null) Sun = RenderSettings.sun;
                else return;
            }
            // The array is built with its panel face normal along local +Y.
            // Limit the angle so it never flips below the horizon.
            Vector3 toSun = -Sun.transform.forward;
            float tilt = Mathf.Clamp(Mathf.Atan2(toSun.z, Mathf.Max(.1f,toSun.y))
                * Mathf.Rad2Deg,-MaxSolarTilt,MaxSolarTilt);
            Quaternion target = Quaternion.Euler(tilt,0f,0f);
            SolarPivot.localRotation = Quaternion.RotateTowards(
                SolarPivot.localRotation,target,TrackingSpeed*Time.deltaTime);
        }
    }
}
