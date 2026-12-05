using BirichStudio.ProceduralSpace;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    [DefaultExecutionOrder(10000)]
    internal sealed class OrbitalProceduralSky : MonoBehaviour
    {
        const string ResourcePath = "OrbitalSky/Mars Orbit Background";
        const float FrameHeight = 17f, Padding = 1.06f;
        static readonly int OrbitFrame = Shader.PropertyToID("_FAHOrbitFrame");

        Camera target;
        Renderer screen;
        MaterialPropertyBlock properties;

        internal static bool TryCreate(Transform orbit, Camera camera, int layer)
        {
            if (!camera) return false;
            var prefab = Resources.Load<GameObject>(ResourcePath);
            if (!prefab || !prefab.TryGetComponent<SpaceBackground>(out _) ||
                !prefab.TryGetComponent<SpaceCameraFit>(out _) ||
                !prefab.TryGetComponent<MeshRenderer>(out var prefabRenderer) ||
                !prefabRenderer.sharedMaterial || !prefabRenderer.sharedMaterial.shader ||
                !prefabRenderer.sharedMaterial.shader.isSupported)
                return false;

            var instance = Instantiate(prefab, orbit, false);
            instance.layer = layer;
            var fit = instance.GetComponent<SpaceCameraFit>();
            fit.enabled = false;
            fit.TargetCamera = camera;

            var sky = instance.AddComponent<OrbitalProceduralSky>();
            sky.target = camera;
            sky.screen = instance.GetComponent<MeshRenderer>();
            sky.screen.allowOcclusionWhenDynamic = false;
            sky.properties = new MaterialPropertyBlock();
            instance.SetActive(true);
            sky.LateUpdate();
            return true;
        }

        void LateUpdate()
        {
            if (!target || !screen) return;
            var cameraTransform = target.transform;
            float depth = Mathf.Lerp(target.nearClipPlane, target.farClipPlane, .985f);
            float height = target.orthographic ? target.orthographicSize * 2f :
                2f * depth * Mathf.Tan(target.fieldOfView * .5f * Mathf.Deg2Rad);
            float aspect = Mathf.Max(.01f, target.aspect);
            transform.SetPositionAndRotation(cameraTransform.position + cameraTransform.forward * depth,
                cameraTransform.rotation);
            transform.localScale = new Vector3(height * aspect * Padding, height * Padding, 1f);

            Vector3 offset = cameraTransform.position - transform.parent.position;
            Vector3 heading = cameraTransform.forward;
            var pan = new Vector2(offset.x + offset.z * .35f, offset.y - offset.z * .2f) * .008f;
            pan += new Vector2(heading.x + heading.z * .45f, heading.y - heading.z * .2f) * 9f;
            screen.GetPropertyBlock(properties);
            properties.SetVector(OrbitFrame, new Vector4(FrameHeight * aspect * Padding, FrameHeight * Padding, pan.x, pan.y));
            screen.SetPropertyBlock(properties);
        }
    }
}
