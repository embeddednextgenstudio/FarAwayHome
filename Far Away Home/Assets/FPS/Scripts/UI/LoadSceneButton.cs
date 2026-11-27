using Unity.FPS.Game;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.Video;

namespace Unity.FPS.UI
{
    public class LoadSceneButton : MonoBehaviour
    {
        public string SceneName = "";
        public VideoClip OpeningVideo;
        private bool cinematicActive;
        private VideoPlayer video;
        private float prepareDeadline;

        private InputAction m_SubmitAction;
        
        void Start()
        {
            m_SubmitAction = InputSystem.actions?.FindAction("UI/Submit");
            if (m_SubmitAction != null && !m_SubmitAction.enabled) m_SubmitAction.Enable();
        }
        
        void Update()
        {
            if (cinematicActive)
            {
                if ((Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) ||
                    (Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame) ||
                    (!video.isPrepared && Time.realtimeSinceStartup > prepareDeadline))
                    CompleteOpening();
                return;
            }
            if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == gameObject
                && m_SubmitAction != null && m_SubmitAction.WasPressedThisFrame())
            {
                LoadTargetScene();
            }
        }

        public void LoadTargetScene()
        {
            if (cinematicActive) return;
            if (!OpeningVideo) { SceneManager.LoadScene(SceneName); return; }
            cinematicActive = true;
            video = gameObject.AddComponent<VideoPlayer>();
            video.playOnAwake = false;
            video.isLooping = false;
            video.clip = OpeningVideo;
            video.renderMode = VideoRenderMode.APIOnly;
            video.audioOutputMode = VideoAudioOutputMode.Direct;
            video.controlledAudioTrackCount = 1;
            video.EnableAudioTrack(0, true);
            video.prepareCompleted += p => { if (cinematicActive) p.Play(); };
            video.loopPointReached += p => CompleteOpening();
            video.errorReceived += (p, error) => { Debug.LogWarning(error); CompleteOpening(); };
            prepareDeadline = Time.realtimeSinceStartup + 20f;
            video.Prepare();
        }

        void OnGUI()
        {
            if (!cinematicActive) return;
            GUI.depth = -10000;
            GUI.color = Color.black;
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
            if (video && video.texture && video.isPrepared)
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), video.texture, ScaleMode.ScaleToFit);
            if (GUI.Button(new Rect(Screen.width - 160, 16, 144, 40), "Skip cinematic"))
                CompleteOpening();
        }

        private void CompleteOpening()
        {
            if (!cinematicActive) return;
            cinematicActive = false;
            if (video) video.Stop();
            SceneManager.LoadScene(SceneName);
        }
    }
}