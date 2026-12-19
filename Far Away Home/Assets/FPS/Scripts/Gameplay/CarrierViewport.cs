using UnityEngine;

namespace FarAwayHome.Gameplay
{
    internal sealed class CarrierViewport : MonoBehaviour
    {
        static CarrierViewport activeOwner;
        Camera viewportCamera;
        Skybox cameraSky;
        Material previousSky;
        CameraClearFlags previousClear;
        Color previousBackground;
        float previousFar;
        bool addedSky, previousSkyEnabled;
        GameObject flatBackdrop;
        bool flatBackdropWasActive;
        internal static bool Active => activeOwner;

        internal void Connect(Camera viewer)
        {
            if (!viewer) return;
            if (activeOwner) activeOwner.Disconnect();
            activeOwner = this;
            viewportCamera = viewer;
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

        internal void ShowSpace()
        {
            if (!viewportCamera) return;
            viewportCamera.farClipPlane = 400f;
            viewportCamera.backgroundColor = new Color(.004f,.007f,.018f);
            viewportCamera.clearFlags = cameraSky && cameraSky.material ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            if (cameraSky) cameraSky.enabled = true;
        }
        void Disconnect()
        {
            if (activeOwner != this) return;
            activeOwner = null;
            if (viewportCamera)
            {
                viewportCamera.clearFlags = previousClear;
                viewportCamera.backgroundColor = previousBackground;
                viewportCamera.farClipPlane = previousFar;
            }
            if (cameraSky)
            {
                cameraSky.material = previousSky;
                cameraSky.enabled = !addedSky && previousSkyEnabled;
                if (addedSky && Application.isPlaying) Destroy(cameraSky);
            }
            if (flatBackdrop) flatBackdrop.SetActive(flatBackdropWasActive);
            viewportCamera = null;
            cameraSky = null;
            flatBackdrop = null;
        }

        void OnDisable() => Disconnect();
    }
}
