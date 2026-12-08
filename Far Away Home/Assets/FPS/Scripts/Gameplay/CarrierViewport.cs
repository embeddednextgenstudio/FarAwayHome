using UnityEngine;

namespace FarAwayHome.Gameplay
{
    internal sealed class CarrierViewport : MonoBehaviour
    {
        Camera observer, outside;
        Transform carrier, belt;
        RenderTexture target;
        Material glass;
        Transform panel;
        static CarrierViewport previewOwner;
        Camera previewCamera;
        Skybox cameraSky;
        Material previousSky;
        CameraClearFlags previousClear;
        Color previousBackground;
        float previousFar;
        bool addedSky, previousSkyEnabled;
        GameObject flatBackdrop;
        bool flatBackdropWasActive;
        internal static bool PreviewActive => previewOwner;

        internal void ConnectPreview(Camera viewer)
        {
            if (!viewer) return;
            if (previewOwner) previewOwner.DisconnectPreview();
            previewOwner = this;
            previewCamera = viewer;
            previousClear = viewer.clearFlags;
            previousBackground = viewer.backgroundColor;
            previousFar = viewer.farClipPlane;
            viewer.clearFlags = CameraClearFlags.SolidColor;
            viewer.backgroundColor = new Color(.004f, .007f, .018f);
            // Keep the authored planets in view and clip the surface scene beyond the carrier.
            viewer.farClipPlane = 400f;

            var panorama = Resources.Load<Material>("WorldAdditions/invasion-galaxy-sky");
            if (panorama && panorama.shader.isSupported)
            {
                cameraSky = viewer.GetComponent<Skybox>();
                addedSky = !cameraSky;
                if (addedSky) cameraSky = viewer.gameObject.AddComponent<Skybox>();
                previousSky = cameraSky.material;
                previousSkyEnabled = cameraSky.enabled;
                cameraSky.material = panorama;
                cameraSky.enabled = true;
                viewer.clearFlags = CameraClearFlags.Skybox;
            }

            var board = transform.Find("Parallax space outside the bridge/Space background");
            if (board)
            {
                flatBackdrop = board.gameObject;
                flatBackdropWasActive = flatBackdrop.activeSelf;
                flatBackdrop.SetActive(false);
            }
        }

        void DisconnectPreview()
        {
            if (previewOwner != this) return;
            previewOwner = null;
            if (previewCamera)
            {
                previewCamera.clearFlags = previousClear;
                previewCamera.backgroundColor = previousBackground;
                previewCamera.farClipPlane = previousFar;
            }
            if (cameraSky)
            {
                cameraSky.material = previousSky;
                cameraSky.enabled = !addedSky && previousSkyEnabled;
                if (addedSky && Application.isPlaying) Destroy(cameraSky);
            }
            if (flatBackdrop) flatBackdrop.SetActive(flatBackdropWasActive);
            previewCamera = null;
            cameraSky = null;
            flatBackdrop = null;
        }

        void OnDisable() => DisconnectPreview();

        internal void Connect(Camera viewer, Transform orbitCarrier, Transform asteroidField, int orbitLayer)
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (!shader || !viewer || !orbitCarrier || !asteroidField) return;

            observer = viewer;
            carrier = orbitCarrier;
            belt = asteroidField;
            target = new RenderTexture(1280, 352, 24) { name = "Carrier bridge live orbit" };
            glass = new Material(shader);
            glass.SetTexture("_BaseMap", target);

            panel = GameObject.CreatePrimitive(PrimitiveType.Quad).transform;
            panel.name = "Live orbital viewport";
            panel.SetParent(transform, false);
            panel.localPosition = new Vector3(0f, 2.53f, 14.76f);
            panel.localScale = new Vector3(10.24f, 2.68f, 1f);
            Destroy(panel.GetComponent<Collider>());
            var renderer = panel.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = glass;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            var cameraObject = new GameObject("Exterior bridge optical camera");
            cameraObject.transform.SetParent(transform, false);
            outside = cameraObject.AddComponent<Camera>();
            outside.cullingMask = 1 << orbitLayer;
            outside.clearFlags = CameraClearFlags.SolidColor;
            outside.backgroundColor = new Color(.004f, .007f, .018f);
            outside.nearClipPlane = .3f;
            outside.farClipPlane = 7000f;
            outside.targetTexture = target;
            outside.depth = viewer.depth - 2f;

            var backdrop = transform.Find("Parallax space outside the bridge");
            if (backdrop) backdrop.gameObject.SetActive(false);
            LateUpdate();
        }

        void LateUpdate()
        {
            if (!outside || !observer || !carrier || !belt) return;
            Vector3 eye = transform.InverseTransformPoint(observer.transform.position) - panel.localPosition;
            outside.enabled = eye.z < -.35f && eye.z > -22f && Mathf.Abs(eye.x) < 11f && Mathf.Abs(eye.y) < 7f;
            if (!outside.enabled) return;

            Vector3 origin = carrier.position + Vector3.up * 90f;
            Vector3 targetPoint = belt.TransformPoint(FreeOrbitAsteroids.Center);
            var toward = targetPoint - origin;
            if (toward.sqrMagnitude < 2500f) toward = carrier.forward;
            var orientation = Quaternion.LookRotation(toward, Vector3.up);
            outside.transform.SetPositionAndRotation(origin + orientation * (eye * 2f), orientation);

            float n = outside.nearClipPlane;
            float factor = n / -eye.z;
            outside.projectionMatrix = Matrix4x4.Frustum((-5.12f - eye.x) * factor, (5.12f - eye.x) * factor,
                (-1.34f - eye.y) * factor, (1.34f - eye.y) * factor, n, outside.farClipPlane);
        }

        void OnDestroy()
        {
            if (outside) outside.targetTexture = null;
            if (target) { target.Release(); Destroy(target); }
            if (glass) Destroy(glass);
        }
    }
}
