using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace FarAwayHome.Gameplay
{
    internal sealed class StingerFollowCamera : MonoBehaviour
    {
        Camera feed;
        RenderTexture image;
        GUIStyle caption;
        float nextCapture;

        internal void Initialize(PlayerWeaponsManager weapons)
        {
            var player = weapons.GetComponent<PlayerCharacterController>();
            if (!player || !player.PlayerCamera)
            {
                Destroy(this);
                return;
            }

            var rig = new GameObject("Stinger missile camera");
            rig.transform.SetParent(transform, false);
            feed = rig.AddComponent<Camera>();
            feed.CopyFrom(player.PlayerCamera);
            feed.depth = player.PlayerCamera.depth - 1f;
            feed.cullingMask &= ~weapons.FpsWeaponLayer.value;
            feed.rect = new Rect(0f, 0f, 1f, 1f);
            feed.nearClipPlane = .08f;
            feed.fieldOfView = 65f;
            feed.allowHDR = false;
            feed.allowMSAA = false;
            feed.useOcclusionCulling = false;

            var cameraData = feed.GetUniversalAdditionalCameraData();
            cameraData.renderShadows = false;
            cameraData.renderPostProcessing = false;
            cameraData.requiresColorTexture = false;
            cameraData.requiresDepthTexture = false;

            int width = InvasionGraphicsBudget.Reduced ? 256 : 384;
            image = new RenderTexture(width, width * 9 / 16, 16, RenderTextureFormat.ARGB32)
            {
                name = "Stinger camera feed",
                antiAliasing = 1
            };
            if (!image.Create())
            {
                feed.enabled = false;
                Destroy(this);
                return;
            }
            feed.targetTexture = image;
            LateUpdate();
        }

        void LateUpdate()
        {
            if (!feed) return;
            bool visible = !PhotoMode.IsActive && !FieldTerminal.CapturesInput && !MarsInvasion.CapturesInput;
            feed.enabled = visible && (!InvasionGraphicsBudget.Reduced || Time.unscaledTime >= nextCapture);
            if (!feed.enabled) return;
            nextCapture = Time.unscaledTime + .075f;

            var point = transform.position;
            Vector3 offset = -transform.forward * 3.2f + Vector3.up * .8f;
            if (Physics.Raycast(point, offset.normalized, out var obstacle, offset.magnitude,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                offset = offset.normalized * Mathf.Max(.12f, obstacle.distance - .12f);
            Vector3 focus = point + transform.forward * 11f;
            feed.transform.SetPositionAndRotation(point + offset, Quaternion.LookRotation(focus - point - offset));
        }

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || !feed || !image || !image.IsCreated() ||
                PhotoMode.IsActive || FieldTerminal.CapturesInput || MarsInvasion.CapturesInput) return;
            float width = Mathf.Min(Screen.width * .26f, Screen.height * .44f);
            float height = width * .5625f;
            var frame = new Rect(Screen.width - width - 18f, Screen.height * .39f, width, height);
            GUI.Box(new Rect(frame.x - 3f, frame.y - 23f, width + 6f, height + 26f), GUIContent.none);
            GUI.DrawTexture(frame, image);
            caption ??= new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleLeft,
                fontStyle = FontStyle.Bold
            };
            GUI.Label(new Rect(frame.x + 5f, frame.y - 22f, width - 10f, 21f), "STINGER  ·  LIVE", caption);
        }

        void OnDestroy()
        {
            if (feed)
            {
                feed.enabled = false;
                feed.targetTexture = null;
                Destroy(feed.gameObject);
            }
            if (!image) return;
            image.Release();
            Destroy(image);
        }
    }
}
