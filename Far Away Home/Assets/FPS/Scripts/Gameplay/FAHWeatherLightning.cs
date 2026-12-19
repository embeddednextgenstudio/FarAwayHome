using UnityEngine;
using UnityEngine.Rendering;

namespace FarAwayHome.Gameplay
{
    /// <summary>Short-lived, world-space lightning branches synchronized with the storm flash.</summary>
    internal sealed class FAHWeatherLightning
    {
        readonly GameObject root;
        readonly Material material;
        readonly LineRenderer[] branches = new LineRenderer[3];

        public FAHWeatherLightning(Transform parent)
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (!shader) return;
            material = new Material(shader) { name = "Lightning discharge" };
            root = new GameObject("Distant storm lightning");
            root.transform.SetParent(parent, false);
            for (int i = 0; i < branches.Length; i++)
            {
                var line = new GameObject(i == 0 ? "Lightning channel" : "Fork").AddComponent<LineRenderer>();
                line.transform.SetParent(root.transform, false);
                line.useWorldSpace = true;
                line.sharedMaterial = material;
                line.shadowCastingMode = ShadowCastingMode.Off;
                line.receiveShadows = false;
                line.startWidth = i == 0 ? .42f : .19f;
                line.endWidth = i == 0 ? .18f : .04f;
                line.enabled = false;
                branches[i] = line;
            }
        }

        public void Strike(Transform viewer)
        {
            if (!root || !viewer) return;
            Vector3 direction = Vector3.ProjectOnPlane(viewer.forward, Vector3.up).normalized;
            if (direction.sqrMagnitude < .01f) direction = Vector3.forward;
            direction = Quaternion.Euler(0, Random.Range(-65f, 65f), 0) * direction;
            Vector3 foot = viewer.position + direction * Random.Range(240f, 460f);
            if (Physics.Raycast(foot + Vector3.up * 180f, Vector3.down, out var hit, 400f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) foot.y = hit.point.y;
            else foot.y -= 25f;
            Vector3 top = foot + Vector3.up * Random.Range(135f, 240f) + Random.insideUnitSphere * 24f;
            var channel = new Vector3[14];
            for (int i = 0; i < channel.Length; i++)
            {
                float t = (float)i / (channel.Length - 1);
                channel[i] = Vector3.Lerp(top, foot, t) + Random.insideUnitSphere * Mathf.Sin(t * Mathf.PI) * 13f;
            }
            branches[0].positionCount = channel.Length;
            branches[0].SetPositions(channel);
            for (int i = 1; i < branches.Length; i++)
            {
                Vector3 from = channel[3 + i * 2];
                Vector3 to = from + Quaternion.Euler(0, i == 1 ? -65f : 65f, 0) * direction * 38f + Vector3.down * 55f;
                var points = new Vector3[7];
                for (int j = 0; j < points.Length; j++)
                {
                    float t = (float)j / (points.Length - 1);
                    points[j] = Vector3.Lerp(from, to, t) + Random.insideUnitSphere * Mathf.Sin(t * Mathf.PI) * 8f;
                }
                branches[i].positionCount = points.Length;
                branches[i].SetPositions(points);
            }
        }

        public void Show(float flash)
        {
            if (!root) return;
            bool visible = flash > .10f;
            foreach (var line in branches) line.enabled = visible;
            material.SetColor("_BaseColor", new Color(.73f, .86f, 1f) * (1f + flash * 3f));
        }

        public void Dispose()
        {
            if (root) Object.Destroy(root);
            if (material) Object.Destroy(material);
        }
    }
}
