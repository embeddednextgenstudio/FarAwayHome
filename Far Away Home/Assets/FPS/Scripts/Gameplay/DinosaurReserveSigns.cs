using UnityEngine;

namespace FarAwayHome.Gameplay
{
    public sealed class DinosaurReserveSigns : MonoBehaviour
    {
        [Min(1f)] public float ReadDistance = 42f;
        Renderer[] signs;
        float nextRefresh;

        void Awake()
        {
            var labels = GetComponentsInChildren<TextMesh>(true);
            signs = new Renderer[labels.Length];
            for (int i=0;i<labels.Length;i++)
            {
                signs[i] = labels[i].GetComponent<Renderer>();
                if (signs[i]) signs[i].enabled = false;
            }
        }

        void LateUpdate()
        {
            if (Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + .16f;
            var camera = Camera.main;
            foreach (var label in signs)
            {
                if (!label) continue;
                Vector3 direction = camera ? camera.transform.position - label.transform.position : Vector3.zero;
                label.enabled = camera && direction.sqrMagnitude <= ReadDistance * ReadDistance &&
                    Vector3.Dot(direction,-label.transform.forward) > 0f;
            }
        }
    }
}
