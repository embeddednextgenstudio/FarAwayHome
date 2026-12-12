using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace FarAwayHome.Gameplay
{
    internal sealed class CarrierInspectionCamera : MonoBehaviour
    {
        const string InteriorPath = "Assets/ShipInterior.unity";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void StartStandalonePreview()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != InteriorPath) return;
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name != "Ship Interior") continue;
                if (!ShipInteriorThirdPersonController.TryStartPreview(scene, root.transform))
                {
                    foreach (var camera in FindObjectsByType<Camera>())
                        if (camera.isActiveAndEnabled && camera.targetTexture == null && camera.targetDisplay == 0) return;
                    CreateCamera(root.transform);
                }
                CarrierRecreation.InstallOnShip(root.transform, null);
                CarrierSharedShower.Install(root.transform);
                CarrierChartHolograms.Install(root.transform);
                CarrierPrivateSuite.Install(root.transform, null);
                CarrierCrewContact.BoardAll(root.transform, root.transform, null);
                return;
            }
        }

        static Camera CreateCamera(Transform ship)
        {
            var rig = new GameObject("Ship interior preview camera");
            rig.transform.SetParent(ship, false);
            var helm = ship.Find("Helm");
            if (helm)
                rig.transform.SetPositionAndRotation(
                    helm.TransformPoint(new Vector3(0f, 1.55f, -3.4f)), helm.rotation);
            else
                rig.transform.localPosition = Vector3.up * 1.65f;
            rig.tag = "MainCamera";
            var camera = rig.AddComponent<Camera>();
            camera.nearClipPlane = .04f;
            camera.fieldOfView = 65f;
            bool hasListener = false;
            foreach (var listener in FindObjectsByType<AudioListener>())
                if (listener.isActiveAndEnabled) { hasListener = true; break; }
            if (!hasListener) rig.AddComponent<AudioListener>();

            rig.AddComponent<CarrierInspectionCamera>();
            ship.gameObject.AddComponent<CarrierViewport>().Connect(camera);
            return camera;
        }

        void Update()
        {
            var mouse = Mouse.current;
            if (mouse?.rightButton.isPressed == true)
            {
                Vector2 look = mouse.delta.ReadValue() * .14f;
                Vector3 angles = transform.eulerAngles;
                float pitch = Mathf.Clamp(Mathf.DeltaAngle(0f, angles.x) - look.y, -85f, 85f);
                transform.rotation = Quaternion.Euler(pitch, angles.y + look.x, 0f);
            }

            var keys = Keyboard.current;
            if (keys == null) return;
            Vector3 direction =
                transform.right * ((keys.dKey.isPressed ? 1f : 0f) - (keys.aKey.isPressed ? 1f : 0f)) +
                transform.forward * ((keys.wKey.isPressed ? 1f : 0f) - (keys.sKey.isPressed ? 1f : 0f)) +
                Vector3.up * ((keys.eKey.isPressed ? 1f : 0f) - (keys.qKey.isPressed ? 1f : 0f));
            float speed = keys.leftShiftKey.isPressed ? 12f : 4f;
            transform.position += Vector3.ClampMagnitude(direction, 1f) * (speed * Time.unscaledDeltaTime);
        }
    }
}
