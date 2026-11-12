using UnityEngine;

namespace FarAwayHome.Gameplay
{
    /// <summary>Cheap deterministic ambient motion for a single alien pollinator or gliding bird.</summary>
    public sealed class MarsAlienWildlife : MonoBehaviour
    {
        public enum Species { Pollinator, DinoBird }
        public Species Type;
        public Vector3 Home;
        public float Radius = 2f;
        public float Speed = 1f;
        public float Phase;
        public Transform LeftWing;
        public Transform RightWing;
        public float VisibilityDistance = 110f;

        Renderer[] visuals;
        Transform viewer;
        float nextVisibilityCheck;

        void Awake()
        {
            visuals = GetComponentsInChildren<Renderer>(true);
            Home = transform.position;
        }

        void Update()
        {
            if (Time.time >= nextVisibilityCheck)
            {
                nextVisibilityCheck = Time.time + 0.6f + Mathf.Repeat(Phase, 0.4f);
                if (viewer == null && Camera.main != null) viewer = Camera.main.transform;
                if (viewer != null)
                {
                    bool show = (viewer.position - Home).sqrMagnitude <= VisibilityDistance * VisibilityDistance;
                    foreach (Renderer r in visuals)
                        if (r != null) r.enabled = show;
                }
            }
            if (viewer != null && (viewer.position - Home).sqrMagnitude > VisibilityDistance * VisibilityDistance)
                return;

            float t = Time.time * Speed + Phase;
            if (Type == Species.Pollinator)
            {
                transform.position = Home + new Vector3(
                    Mathf.Sin(t * 1.3f) * Radius,
                    Mathf.Sin(t * 2.4f) * 0.24f,
                    Mathf.Cos(t * 1.1f) * Radius);
                transform.rotation = Quaternion.Euler(0f, t * 42f * Mathf.Rad2Deg, 0f);
                if (LeftWing != null) LeftWing.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 19f) * 42f);
                if (RightWing != null) RightWing.localRotation = Quaternion.Euler(0f, 0f, -Mathf.Sin(t * 19f) * 42f);
            }
            else
            {
                float a = t * 0.32f;
                transform.position = Home + new Vector3(
                    Mathf.Cos(a) * Radius, Mathf.Sin(t * 0.7f) * 1.1f, Mathf.Sin(a) * Radius);
                Vector3 tangent = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a));
                transform.rotation = Quaternion.LookRotation(tangent, Vector3.up);
                float flap = Mathf.Sin(t * 4.5f) * 24f;
                if (LeftWing != null) LeftWing.localRotation = Quaternion.Euler(0f, 0f, flap);
                if (RightWing != null) RightWing.localRotation = Quaternion.Euler(0f, 0f, -flap);
            }
        }
    }
}
