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
    public sealed partial class PhotoMode : MonoBehaviour
    {
        const float FlightRadius = 24f;
        static PhotoMode s_Open, s_Mounted;
        Camera m_MountedCamera;
        PlayerCharacterController m_MountedDriver;
        static int s_ClosedFrame = -1;

        internal static bool IsActive => s_Open != null;

        internal static void OpenFromMenu(PlayerCharacterController actor)
        {
            if (!actor) return;
            var mode = s_Mounted;
            if (!mode)
            {
                mode = actor.GetComponent<PhotoMode>();
                if (!mode) mode = actor.gameObject.AddComponent<PhotoMode>();
            }
            mode.RequestMenuOpen();
        }

        internal static void CloseForCinematic()
        {
            if (s_Open) s_Open.Close();
        }
        internal static bool TryGetCompanionGazeTarget(out Vector3 position, out bool enabled)
        {
            position = s_Open && s_Open.m_View ? s_Open.m_View.transform.position : Vector3.zero;
            enabled = s_Open && s_Open.m_View && s_Open.m_CompanionsLookAtCamera;
            return s_Open;
        }

        public static bool CapturesInput => IsActive || s_ClosedFrame == Time.frameCount;
        internal static bool OwnsLightingCamera(Camera camera) => s_Open && !s_Open.m_AlbumOpen && s_Open.m_View == camera;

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
        bool m_CompanionsLookAtCamera = true;
        bool m_Capturing;
        float m_CaptureStarted;
        string m_Status;
        float m_StatusUntil;
        Coroutine m_Capture;
        GUIStyle m_Text;

        internal static void BeginMounted(Camera camera, PlayerCharacterController driver)
        {
            if (!camera || !driver) return;
            EndMounted(s_Mounted ? s_Mounted.m_MountedCamera : null);
            var mode = camera.GetComponent<PhotoMode>();
            if (!mode) mode = camera.gameObject.AddComponent<PhotoMode>();
            mode.m_MountedCamera = camera;
            mode.m_MountedDriver = driver;
            s_Mounted = mode;
        }

        internal static void EndMounted(Camera camera)
        {
            if (!s_Mounted || s_Mounted.m_MountedCamera != camera) return;
            s_Mounted.Close();
            s_Mounted.m_MountedCamera = null;
            s_Mounted.m_MountedDriver = null;
            s_Mounted = null;
        }

        bool DriverUnavailable => m_MountedCamera ? !m_MountedDriver || m_MountedDriver.IsDead : !m_Player || m_Player.IsDead;

        void Awake()
        {
            m_Player = GetComponent<PlayerCharacterController>();
            m_Input = GetComponent<PlayerInputHandler>();
        }

        int m_MenuOpenFrame = -1;

        void RequestMenuOpen()
        {
            m_MenuOpenFrame = Time.frameCount + 2;
        }

        void Update()
        {
            if (FreeRoamSession.InvasionLaunchRequested || MarsInvasion.PresentationOwnsInput)
            {
                if (s_Open == this) Close();
                return;
            }
            if (LakeRaceIntroduction.IsActive) return;
            if (s_Mounted ? s_Mounted != this : !m_Player) return;
            if (m_MenuOpenFrame >= 0 && Time.frameCount >= m_MenuOpenFrame)
            {
                m_MenuOpenFrame = -1;
                Open();
                if (s_Open != this) Debug.LogWarning("Picture Mode: menu request blocked by current gameplay state.", this);
                return;
            }
            var keyboard = Keyboard.current;
            var pad = Gamepad.current;
            // A bare right-stick click opens Picture Mode.
            bool toggle = pad != null && pad.rightStickButton.wasPressedThisFrame;
            if (s_Open != this)
            {
                if (toggle && !FieldTerminal.CapturesInput && (m_MountedCamera || !PlayerInputHandler.IsWeaponBashChordDown)) Open();
                return;
            }

            bool album = (keyboard != null && keyboard.gKey.wasPressedThisFrame) ||
                         (pad != null && (pad.buttonNorth.wasPressedThisFrame || pad.selectButton.wasPressedThisFrame));
            if (m_AlbumOpen)
            {
                if (toggle || !m_View || DriverUnavailable) Close();
                else UpdateAlbum(keyboard, pad, album);
                return;
            }

            if (toggle || (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) ||
                (pad != null && pad.buttonEast.wasPressedThisFrame) || !m_View || DriverUnavailable ||
                (Application.isFocused && Cursor.lockState != CursorLockMode.Locked))
            {
                Close();
                return;
            }
            if (m_Capturing && Time.unscaledTime >= m_CaptureStarted + 4f)
            {
                StopCoroutine(m_Capture);
                m_Capture = null;
                m_Capturing = false;
                ShowPhotoStatus("Capture timed out. Keep the game view open and try again.");
            }
            if (!m_Capturing && (keyboard?.kKey.wasPressedThisFrame == true || pad?.dpad.right.wasPressedThisFrame == true))
            {
                ToggleAllyEditor();
                return;
            }
            if (m_AllyEditorOpen)
            {
                if (m_GroupAnchor) m_GroupPlayer.UpdateSeating();
                if (!m_Capturing)
                {
                    UpdateAllyEditor(keyboard, pad);
                    if (Mouse.current?.leftButton.wasPressedThisFrame == true ||
                        keyboard?.enterKey.wasPressedThisFrame == true || pad?.buttonSouth.wasPressedThisFrame == true)
                        BeginCapture(false);
                }
                return;
            }
            if (album && !m_Capturing)
            {
                OpenAlbum();
                return;
            }
            if (!m_Capturing && keyboard?.f10Key.wasPressedThisFrame == true)
                HeroCelLighting.NaturalLighting = !HeroCelLighting.NaturalLighting;
            if (keyboard != null && keyboard.hKey.wasPressedThisFrame)
                m_HideControls = !m_HideControls;

            if ((keyboard != null && keyboard.lKey.wasPressedThisFrame) ||
                (pad != null && pad.leftStickButton.wasPressedThisFrame))
                m_CompanionsLookAtCamera = !m_CompanionsLookAtCamera;

            if ((keyboard != null && keyboard.bKey.wasPressedThisFrame) ||
                (pad != null && pad.dpad.left.wasPressedThisFrame)) ToggleGroup();
            if (m_GroupAnchor) m_GroupPlayer.UpdateSeating();
            var mouse = Mouse.current;
            MoveCamera(keyboard, mouse, pad);
            if (!m_Capturing && ((mouse != null && mouse.leftButton.wasPressedThisFrame) ||
                (keyboard != null && keyboard.enterKey.wasPressedThisFrame) ||
                (pad != null && pad.buttonSouth.wasPressedThisFrame)))
                BeginCapture(false);
        }

        void Open()
        {
            if (IsActive || DriverUnavailable || FieldTerminal.CapturesInput || FreeRoamSession.InvasionLaunchRequested || MarsInvasion.PresentationOwnsInput ||
                (!m_MountedCamera && (!m_Input || !m_Input.CanProcessInput() || m_Input.ActivityCapturesInput)) ||
                Time.timeScale <= 0f || DialogueCloseUp.IsActive || CompanionBedSleep.IsRomanceActive)
                return;

            m_View = m_MountedCamera ? m_MountedCamera : m_Player.PlayerCamera;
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

        public static bool CaptureFromPauseMenu()
        {
            var mode = s_Mounted;
            if (!mode)
                foreach (var candidate in FindObjectsByType<PhotoMode>(FindObjectsSortMode.None))
                    if (candidate.m_Player) { mode = candidate; break; }
            if (!mode)
            {
                var actor = FindAnyObjectByType<PlayerCharacterController>();
                if (!actor) return false;
                mode = actor.gameObject.AddComponent<PhotoMode>();
            }
            mode.RequestMenuOpen();
            return true;
        }

        void BeginCapture(bool openAlbumAfter)
        {
            if (m_Capturing) return;
            if (!RefreshAlbum()) return;
            if (m_Photos.Count >= AlbumCapacity)
            {
                ShowPhotoStatus("Album full (10/10). Delete a photo to make room.");
                if (openAlbumAfter) OpenAlbum();
                return;
            }
            m_Capturing = true;
            m_CaptureStarted = Time.unscaledTime;
            m_Capture = StartCoroutine(SavePhoto(openAlbumAfter));
        }

        IEnumerator SavePhoto(bool openAlbumAfter)
        {
            yield return new WaitForEndOfFrame();
            Texture2D frame = null;
            try
            {
                frame = ScreenCapture.CaptureScreenshotAsTexture();
                FAHRealisticSound.Play("photo",Vector3.zero,.4f,false);
                if (!frame) throw new IOException("The current frame could not be captured.");
                Directory.CreateDirectory(PhotoFolder);
                File.WriteAllBytes(NewPhotoPath(DateTime.Now), frame.EncodeToPNG());
                if (RefreshAlbum())
                    ShowPhotoStatus($"Saved to album ({VisiblePhotos}/{AlbumCapacity}) · G / Y to open");
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is UnityException)
            {
                ShowPhotoStatus("Photo could not be saved.");
                Debug.LogWarning(m_Status + " " + error.Message, this);
            }
            finally
            {
                if (frame) Destroy(frame);
                m_Capturing = false;
                m_Capture = null;
            }
            if (openAlbumAfter) OpenAlbum();
        }

        void ShowPhotoStatus(string status)
        {
            m_Status = status;
            m_StatusUntil = Time.unscaledTime + 5f;
        }

        void OnGUI()
        {
            if (s_Open != this || m_Capturing) return;
            if (m_AlbumOpen)
            {
                DrawAlbum();
                return;
            }
            bool showStatus = m_Status != null && Time.unscaledTime < m_StatusUntil;
            if (m_HideControls && !showStatus && !m_AllyEditorOpen) return;
            m_Text ??= new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleCenter, wordWrap = true, fontSize = 17 };
            float width = Mathf.Min(930f, Screen.width - 32f);
            var panel = new Rect((Screen.width - width) * .5f, Screen.height - 121f, width, 105f);
            string status = showStatus ? m_Status : "";
            if (m_AllyEditorOpen && m_GroupGuests.Count > 0)
            {
                GUI.Box(panel, AllyEditorHelp(), m_Text);
                return;
            }
            if (m_HideControls)
            {
                GUI.Box(new Rect(panel.x, Screen.height - 54f, panel.width, 38f), status, m_Text);
                return;
            }
            if (showStatus) status += "\n";
            GUI.Box(panel, status +
                "WASD / left stick · Move    Mouse / right stick · Look    Space, Ctrl / triggers · Elevate\n" +
                "Wheel / D-pad · Zoom    Click / A · Take photo    G / Y · Album\n" +
                $"K / D-pad Right · Ally controls    B / D-pad Left · Group pose    L / L3 · Gaze {(m_CompanionsLookAtCamera ? "on" : "off")}\nH · Hide controls    F10 · Natural lighting {(HeroCelLighting.NaturalLighting ? "on" : "off")}    Esc / B / R3 · Exit", m_Text);
        }

        void OnDisable()
        {
            if (s_Mounted == this) EndMounted(m_MountedCamera);
            else Close();
        }

        void Close()
        {
            if (s_Open != this) return;
            ClearGroup();
            if (m_AlbumOpen) CloseAlbum();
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
