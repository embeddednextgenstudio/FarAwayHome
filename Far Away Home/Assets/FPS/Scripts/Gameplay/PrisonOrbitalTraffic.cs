using UnityEngine;

namespace FarAwayHome.Gameplay
{
    internal sealed class PrisonOrbitalTraffic : MonoBehaviour
    {
        Transform planet;
        Vector3 orbitNormal, orbitRight, orbitForward;
        float radius, phase, speed, excursion;
        internal void Bind(Transform body, float orbitRadius, float start, float degreesPerSecond, float tilt, float landing)
        {
            planet=body; radius=orbitRadius; phase=start; speed=degreesPerSecond; excursion=landing;
            orbitNormal=Quaternion.Euler(tilt,0,tilt*.38f)*Vector3.up;
            orbitRight=Vector3.Cross(orbitNormal,Vector3.forward).normalized;
            orbitForward=Vector3.Cross(orbitNormal,orbitRight).normalized;
            Update();
        }
        void Update()
        {
            if(!planet)return;
            phase+=speed*Mathf.Deg2Rad*Time.unscaledDeltaTime;
            Vector3 radial=orbitRight*Mathf.Cos(phase)+orbitForward*Mathf.Sin(phase);
            Vector3 tangent=-orbitRight*Mathf.Sin(phase)+orbitForward*Mathf.Cos(phase);
            float pulse=.5f+.5f*Mathf.Cos(phase*2f);
            float distance=radius-excursion*Mathf.Pow(pulse,4f);
            transform.SetPositionAndRotation(planet.position+radial*distance,
                Quaternion.LookRotation(tangent+radial*Mathf.Sin(phase*2f)*excursion/Mathf.Max(1f,radius),orbitNormal));
        }
    }

    internal sealed class PrisonCockpitParallax : MonoBehaviour
    {
        Vector3 origin;
        internal void Bind(){origin=transform.localPosition;enabled=false;}
        void Update()
        {
            origin+=new Vector3(-5.4f,.55f,1.1f)*Time.unscaledDeltaTime;
            transform.localPosition=origin;
            transform.localRotation=Quaternion.Euler(0,0,Mathf.Sin(Time.unscaledTime*.55f)*4.5f);
        }
    }
}
