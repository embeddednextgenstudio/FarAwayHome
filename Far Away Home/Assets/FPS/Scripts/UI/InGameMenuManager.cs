using FarAwayHome.Gameplay;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Unity.FPS.UI
{
    [DefaultExecutionOrder(-50)]
    public class InGameMenuManager : MonoBehaviour
    {
        [Tooltip("Root GameObject of the menu used to toggle its activation")]
        public GameObject MenuRoot;

        [Tooltip("Master volume when menu is open")] [Range(0.001f, 1f)]
        public float VolumeWhenMenuOpen = 0.5f;

        [Tooltip("Slider component for look sensitivity")]
        public Slider LookSensitivitySlider;

        [Tooltip("Toggle component for shadows")]
        public Toggle ShadowsToggle;

        [Tooltip("Toggle component for invincibility")]
        public Toggle InvincibilityToggle;

        [Tooltip("Toggle component for framerate display")]
        public Toggle FramerateToggle;

        [Tooltip("GameObject for the controls")]
        public GameObject ControlImage;

        PlayerInputHandler m_PlayerInputsHandler;
        Health m_PlayerHealth;
        FramerateCounter m_FramerateCounter;
        float m_VolumeBeforePause = 1f;
        
        private InputAction m_SubmitAction;
        private InputAction m_CancelAction;
        private InputAction m_NavigateAction;
        private InputAction m_MenuAction;

        void Start()
        {
            FieldTerminal.OpenOptionsRequested += OpenOptionsFromPlayerMenu;
            m_PlayerInputsHandler = FindAnyObjectByType<PlayerInputHandler>();
            DebugUtility.HandleErrorIfNullFindObject<PlayerInputHandler, InGameMenuManager>(m_PlayerInputsHandler,
                this);

            m_PlayerHealth = m_PlayerInputsHandler.GetComponent<Health>();
            DebugUtility.HandleErrorIfNullGetComponent<Health, InGameMenuManager>(m_PlayerHealth, this, gameObject);

            m_FramerateCounter = FindAnyObjectByType<FramerateCounter>();
            DebugUtility.HandleErrorIfNullFindObject<FramerateCounter, InGameMenuManager>(m_FramerateCounter, this);

            ResizePauseLabels();
            MenuRoot.SetActive(false);

            LookSensitivitySlider.value = m_PlayerInputsHandler.LookSensitivity;
            LookSensitivitySlider.onValueChanged.AddListener(OnMouseSensitivityChanged);

            ShadowsToggle.isOn = QualitySettings.shadows != ShadowQuality.Disable;
            ShadowsToggle.onValueChanged.AddListener(OnShadowsChanged);

            InvincibilityToggle.isOn = m_PlayerHealth.Invincible;
            InvincibilityToggle.onValueChanged.AddListener(OnInvincibilityChanged);

            FramerateToggle.isOn = m_FramerateCounter.UIText.gameObject.activeSelf;
            FramerateToggle.onValueChanged.AddListener(OnFramerateCounterChanged);

            m_SubmitAction = InputSystem.actions.FindAction("UI/Submit");
            m_CancelAction = InputSystem.actions.FindAction("UI/Cancel");
            m_NavigateAction = InputSystem.actions.FindAction("UI/Navigate");
            m_MenuAction = InputSystem.actions.FindAction("UI/Menu");
            
            m_SubmitAction.Enable();
            m_CancelAction.Enable();
            m_NavigateAction.Enable();
            m_MenuAction.Enable();
        }

        bool confirmNightmare;
        string nightmareNotice;
        static readonly string[] WeatherChoices={"Automatic","Clear","Rain","Snow","Thunderstorm"};
        void OnGUI()
        {
            if(!MenuRoot || !MenuRoot.activeInHierarchy || (ControlImage && ControlImage.activeSelf))return;
            float scale=Screen.height/1080f;
            var old=GUI.matrix;
            var oldDepth=GUI.depth;
            GUI.depth=-100;
            GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));
            float width=Mathf.Min(900f,Screen.width/scale*.60f);
            GUILayout.BeginArea(new Rect(40f,Screen.height/scale*.60f,width,150f),GUI.skin.box);
            int selected=FAHRegionalPrecipitation.WeatherOverride;
            GUILayout.Label("WEATHER  /  "+WeatherChoices[selected].ToUpperInvariant());
            GUILayout.BeginHorizontal();
            for(int i=0;i<WeatherChoices.Length;i++)
            {
                var oldColor=GUI.backgroundColor;
                if(selected==i)GUI.backgroundColor=Color.cyan;
                if(GUILayout.Button(WeatherChoices[i],GUILayout.Height(46f)))
                    FAHRegionalPrecipitation.SetWeatherOverride(i);
                GUI.backgroundColor=oldColor;
            }
            GUILayout.EndHorizontal();
            GUILayout.Label("Manual weather applies immediately. Automatic restores the normal cycle.");
            GUILayout.EndArea();
            GUILayout.BeginArea(new Rect(40f,Screen.height/scale*.60f+155f,width,180f),GUI.skin.box);
            GUILayout.Label("STORY SCENES / DEVELOPMENT PREVIEW");
            if(!confirmNightmare)
            {
                if(GUILayout.Button("Maxime's Nightmare",GUILayout.Height(40)))confirmNightmare=true;
            }
            else
            {
                GUILayout.Label("Content warning: trauma and suicidal thoughts. Escape / B skips the scene.");
                GUILayout.BeginHorizontal();
                if(GUILayout.Button("Play scene"))
                {
                    confirmNightmare=false;
                    SetPauseMenuActivation(false);
                    if(!MaximeNightmare.Play()){SetPauseMenuActivation(true);nightmareNotice="Available in free roam when Maxime has a home bed.";}
                }
                if(GUILayout.Button("Cancel"))confirmNightmare=false;
                GUILayout.EndHorizontal();
            }
            if(!string.IsNullOrEmpty(nightmareNotice))GUILayout.Label(nightmareNotice);
            GUILayout.EndArea();
            GUI.depth=oldDepth;
            GUI.matrix=old;
        }

        void ResizePauseLabels()
        {
            if (!MenuRoot) return;
            foreach (var label in MenuRoot.GetComponentsInChildren<TMPro.TextMeshProUGUI>(true))
            {
                float originalSize = label.fontSize;
                if (originalSize >= 34f) continue;
                if (label.text == "Framerate Counter") label.text = "Frame rate";
                float targetSize = originalSize <= 18f ? 21f : 36f;
                label.fontSize = targetSize;
                float width = label.rectTransform.rect.width;
                if (width <= 1f) continue;
                float preferred = label.GetPreferredValues(label.text.Trim(), float.PositiveInfinity, float.PositiveInfinity).x;
                if (preferred > width)
                    label.fontSize = Mathf.Max(originalSize, targetSize * width / preferred);
            }
        }

        void Update()
        {
            if (FarAwayHome.Gameplay.Social.SocialWorld.CapturesInput ||
                HomeCompanionComputer.CapturesInput || PhotoMode.CapturesInput || FieldTerminal.CapturesInput ||
                FieldTerminal.ClosedThisFrame || m_PlayerInputsHandler.ControlContext == GameplayControlContext.RadialMenu ||
                m_PlayerInputsHandler.ActivityCapturesInput) return;

            // Lock cursor when clicking outside of menu
            if (!MenuRoot.activeSelf && Mouse.current?.leftButton.wasPressedThisFrame == true)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }

            if (!FieldTerminal.Instance && Keyboard.current?.escapeKey.wasPressedThisFrame == true)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }

            if ((!FieldTerminal.Instance && m_MenuAction.WasPressedThisFrame()) ||
                (MenuRoot.activeSelf && (m_CancelAction.WasPressedThisFrame() ||
                    m_PlayerInputsHandler.Pressed(UnifiedControl.Hub))))
            {
                if (ControlImage.activeSelf)
                {
                    ControlImage.SetActive(false);
                    return;
                }

                SetPauseMenuActivation(!MenuRoot.activeSelf);

            }

            if (m_NavigateAction.ReadValue<Vector2>().y != 0)
            {
                if (EventSystem.current.currentSelectedGameObject == null)
                {
                    EventSystem.current.SetSelectedGameObject(null);
                    LookSensitivitySlider.Select();
                }
            }
        }

        void OpenOptionsFromPlayerMenu() => SetPauseMenuActivation(true);

        void OnDestroy() => FieldTerminal.OpenOptionsRequested -= OpenOptionsFromPlayerMenu;

        public void ClosePauseMenu()
        {
            SetPauseMenuActivation(false);
        }

        void SetPauseMenuActivation(bool active)
        {
            if (MenuRoot.activeSelf == active) return;
            MenuRoot.SetActive(active);

            if (MenuRoot.activeSelf)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                Time.timeScale = 0f;
                m_VolumeBeforePause = AudioUtility.GetMasterVolume();
                AudioUtility.SetMasterVolume(m_VolumeBeforePause * VolumeWhenMenuOpen);

                EventSystem.current.SetSelectedGameObject(null);
                InterfaceAudio.Play(InterfaceAudio.Cue.Navigate);
            }
            else
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
                Time.timeScale = 1f;
                AudioUtility.SetMasterVolume(m_VolumeBeforePause);
                InterfaceAudio.Play(InterfaceAudio.Cue.Close);
            }

        }

        void OnMouseSensitivityChanged(float newValue)
        {
            m_PlayerInputsHandler.LookSensitivity = newValue;
        }

        void OnShadowsChanged(bool newValue)
        {
            QualitySettings.shadows = newValue ? ShadowQuality.All : ShadowQuality.Disable;
        }

        void OnInvincibilityChanged(bool newValue)
        {
            m_PlayerHealth.Invincible = newValue;
        }

        void OnFramerateCounterChanged(bool newValue)
        {
            m_FramerateCounter.UIText.gameObject.SetActive(newValue);
        }

        public void OnShowControlButtonClicked(bool show)
        {
            ControlImage.SetActive(show);
        }
    }
}
