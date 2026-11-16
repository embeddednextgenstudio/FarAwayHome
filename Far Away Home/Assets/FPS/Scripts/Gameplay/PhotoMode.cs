using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FarAwayHome.Gameplay
{
    [DefaultExecutionOrder(-150)]
    [DisallowMultipleComponent]
    public sealed class PhotoMode : MonoBehaviour
    {
        const float FlightRadius = 24f;
        static PhotoMode s_Open;
        static int s_ClosedFrame = -1;

        internal static bool IsActive => s_Open != null;
        public static bool CapturesInput => IsActive || s_ClosedFrame == Time.frameCount;

        readonly List<Canvas> m_HiddenCanvases = new();
        readonly RaycastHit[] m_CameraHits = new RaycastHit[16];
        PlayerCharacterController m_Player;
        PlayerInputHandler m_Input;
        Camera m_View;
        GameObject m_WeaponView;
        bool m_WeaponViewWasVisible;
        Vector3 m_OriginalLocalPosition;
        Quaternion m_OriginalLocalRotation;
        Vector3 m_Origin;
        float m_OriginalFov;
        float m_OriginalTimeScale;
        float m_Pitch;
        float m_Yaw;
        bool m_HideControls;
        bool m_Capturing;
        string m_Status;
        float m_StatusUntil;
        Coroutine m_Capture;
        GUIStyle m_Text;

        void Awake()
        {
            m_Player = GetComponent<PlayerCharacterController>();
            m_Input = GetComponent<PlayerInputHandler>();
        }

        void Update()
        {
            var keyboard = Keyboard.current;
            var pad = Gamepad.current;
            bool toggle = (keyboard != null && keyboard.f10Key.wasPressedThisFrame) ||
                          (pad != null && pad.rightStickButton.wasPressedThisFrame);
            if (s_Open != this)
            {
                if (toggle) Open();
                return;
            }

            if (toggle || (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) ||
                (pad != null && pad.buttonEast.wasPressedThisFrame) || !m_View || m_Player.IsDead ||
                (Application.isFocused && Cursor.lockState != CursorLockMode.Locked))
            {
                Close();
                return;
            }
            if ((keyboard != null && keyboard.hKey.wasPressedThisFrame) ||
                (pad != null && pad.buttonNorth.wasPressedThisFrame))
                m_HideControls = !m_HideControls;

            var mouse = Mouse.current;
            MoveCamera(keyboard, mouse, pad);
            if (!m_Capturing && ((mouse != null && mouse.leftButton.wasPressedThisFrame) ||
                (keyboard != null && keyboard.enterKey.wasPressedThisFrame) ||
                (pad != null && pad.buttonSouth.wasPressedThisFrame)))
            {
                m_Capturing = true;
                m_Capture = StartCoroutine(SavePhoto());
            }
        }

        void Open()
        {
            if (IsActive || !m_Player || m_Player.IsDead || !m_Input || !m_Input.CanProcessInput() ||
                Time.timeScale <= 0f || DialogueCloseUp.IsActive || CompanionBedSleep.IsRomanceActive)
                return;

            m_View = m_Player.PlayerCamera;
            if (!m_View || !m_View.isActiveAndEnabled) return;

            s_Open = this;
            m_OriginalLocalPosition = m_View.transform.localPosition;
            m_OriginalLocalRotation = m_View.transform.localRotation;
            m_OriginalFov = m_View.fieldOfView;
            m_Origin = m_View.transform.position;
            Vector3 angles = m_View.transform.eulerAngles;
            m_Yaw = angles.y;
            m_Pitch = Mathf.DeltaAngle(0f, angles.x);
            m_OriginalTimeScale = Time.timeScale;
            Time.timeScale = 0f;
            m_Status = null;
            m_HideControls = false;

            var weapons = GetComponent<PlayerWeaponsManager>();
            m_WeaponView = weapons && weapons.WeaponCamera && weapons.WeaponCamera != m_View
                ? weapons.WeaponCamera.gameObject : null;
            m_WeaponViewWasVisible = m_WeaponView && m_WeaponView.activeSelf;
            if (m_WeaponViewWasVisible) m_WeaponView.SetActive(false);

            foreach (var canvas in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (!canvas.enabled || canvas.rootCanvas.renderMode == RenderMode.WorldSpace) continue;
                m_HiddenCanvases.Add(canvas);
            }
            foreach (var canvas in m_HiddenCanvases) canvas.enabled = false;
        }

        void MoveCamera(Keyboard keyboard, Mouse mouse, Gamepad pad)
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, .06f);
            Vector2 look = mouse != null ? mouse.delta.ReadValue() * .11f : Vector2.zero;
            if (pad != null) look += pad.rightStick.ReadValue() * (110f * dt);
            m_Yaw = Mathf.Repeat(m_Yaw + look.x, 360f);
            m_Pitch = Mathf.Clamp(m_Pitch - look.y, -85f, 85f);
            Transform view = m_View.transform;
            view.rotation = Quaternion.Euler(m_Pitch, m_Yaw, 0f);

            Vector2 move = pad != null ? pad.leftStick.ReadValue() : Vector2.zero;
            float rise = pad != null ? pad.rightTrigger.ReadValue() - pad.leftTrigger.ReadValue() : 0f;
            bool fast = pad != null && pad.leftStickButton.isPressed;
            if (keyboard != null)
            {
                move.x += (keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f);
                move.y += (keyboard.wKey.isPressed ? 1f : 0f) - (keyboard.sKey.isPressed ? 1f : 0f);
                rise += (keyboard.spaceKey.isPressed ? 1f : 0f) - (keyboard.ctrlKey.isPressed ? 1f : 0f);
                fast |= keyboard.shiftKey.isPressed;
            }
            Vector3 movement = view.right * move.x + view.forward * move.y + Vector3.up * rise;
            Vector3 desired = view.position + Vector3.ClampMagnitude(movement, 1f) * (fast ? 9f : 3f) * dt;
            desired = m_Origin + Vector3.ClampMagnitude(desired - m_Origin, FlightRadius);
            view.position = LimitCameraMovement(view.position, desired);

            float wheel = mouse != null ? mouse.scroll.ReadValue().y : 0f;
            float zoom = Mathf.Approximately(wheel, 0f) ? 0f : Mathf.Sign(wheel);
            if (pad != null) zoom += (pad.dpad.up.wasPressedThisFrame ? 1f : 0f) - (pad.dpad.down.wasPressedThisFrame ? 1f : 0f);
            m_View.fieldOfView = Mathf.Clamp(m_View.fieldOfView - 4f * zoom, 20f, 95f);
        }

        Vector3 LimitCameraMovement(Vector3 from, Vector3 desired)
        {
            Vector3 delta = desired - from;
            float distance = delta.magnitude;
            if (distance < .0001f) return from;
            Vector3 direction = delta / distance;
            int count = Physics.SphereCastNonAlloc(from, .11f, direction, m_CameraHits, distance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var hit = m_CameraHits[i];
                if (!hit.transform || hit.transform.IsChildOf(transform)) continue;
                distance = Mathf.Min(distance, Mathf.Max(0f, hit.distance - .025f));
            }
            return from + direction * distance;
        }

        IEnumerator SavePhoto()
        {
            yield return new WaitForEndOfFrame();
            Texture2D frame = null;
            try
            {
                frame = ScreenCapture.CaptureScreenshotAsTexture();
                if (!frame) throw new IOException("The current frame could not be captured.");
                string folder = Path.Combine(Application.persistentDataPath, "Photos");
                Directory.CreateDirectory(folder);
                string suffix = Guid.NewGuid().ToString("N").Substring(0, 6);
                string filename = $"Photo-{DateTime.Now:yyyyMMdd-HHmmss}-{suffix}.png";
                File.WriteAllBytes(Path.Combine(folder, filename), frame.EncodeToPNG());
                m_Status = "Saved to Photos / " + filename;
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is UnityException)
            {
                m_Status = "Photo could not be saved.";
                Debug.LogWarning(m_Status + " " + error.Message, this);
            }
            finally
            {
                if (frame) Destroy(frame);
                m_StatusUntil = Time.unscaledTime + 4f;
                m_Capturing = false;
                m_Capture = null;
            }
        }

        void OnGUI()
        {
            if (s_Open != this || m_Capturing || m_HideControls) return;
            m_Text ??= new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleCenter, wordWrap = true, fontSize = 14 };
            float width = Mathf.Min(720f, Screen.width - 32f);
            var panel = new Rect((Screen.width - width) * .5f, Screen.height - 96f, width, 80f);
            string status = m_Status != null && Time.unscaledTime < m_StatusUntil ? m_Status + "\n" : "";
            GUI.Box(panel, status +
                "WASD / left stick · Move    Mouse / right stick · Look    Space, Ctrl / triggers · Elevate\n" +
                "Wheel / D-pad up and down · Zoom    Click / A · Take photo    H / Y · Hide controls    F10 / R3 · Exit", m_Text);
        }

        void OnDisable() => Close();

        void Close()
        {
            if (s_Open != this) return;
            s_Open = null;
            s_ClosedFrame = Time.frameCount;
            if (m_Capture != null) StopCoroutine(m_Capture);
            m_Capture = null;
            m_Capturing = false;

            if (m_View)
            {
                m_View.transform.localPosition = m_OriginalLocalPosition;
                m_View.transform.localRotation = m_OriginalLocalRotation;
                m_View.fieldOfView = m_OriginalFov;
            }
            if (m_WeaponViewWasVisible && m_WeaponView) m_WeaponView.SetActive(true);
            foreach (var canvas in m_HiddenCanvases)
                if (canvas) canvas.enabled = true;
            m_HiddenCanvases.Clear();
            Time.timeScale = m_OriginalTimeScale;
        }
    }
}
