using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.Video;

namespace FarAwayHome.Story
{
    /// <summary>
    /// Plays the committed intro MP4, including its embedded audio.
    /// Place this on a GameObject in the menu scene and invoke PlayIntro from New Game.
    /// The onFinished event must be connected to the existing New Game flow.
    /// </summary>
    public sealed class OpeningVideoCinematic : MonoBehaviour
    {
        [Header("Video")]
        [SerializeField] VideoClip introVideo;
        [SerializeField] bool playOnStart;
        [SerializeField] bool pauseGameWhilePlaying = true;
        [SerializeField] bool showSkipButton = true;
        [Header("End of cinematic")]
        [SerializeField] UnityEvent onFinished = new UnityEvent();

        VideoPlayer player;
        AudioSource audioOutput;
        RenderTexture frame;
        bool playing;
        bool preparing;
        bool finishing;
        float previousTimeScale;
        bool hasPreviousTimeScale;

        void Awake()
        {
            player = GetComponent<VideoPlayer>();
            if (!player) player = gameObject.AddComponent<VideoPlayer>();
            audioOutput = GetComponent<AudioSource>();
            if (!audioOutput) audioOutput = gameObject.AddComponent<AudioSource>();
            audioOutput.playOnAwake = false;
            audioOutput.loop = false;
            audioOutput.spatialBlend = 0f;
            player.playOnAwake = false;
            player.isLooping = false;
            player.renderMode = VideoRenderMode.RenderTexture;
            player.audioOutputMode = VideoAudioOutputMode.AudioSource;
            player.controlledAudioTrackCount = 1;
            player.EnableAudioTrack(0, true);
            player.SetTargetAudioSource(0, audioOutput);
            player.prepareCompleted += OnPrepared;
            player.loopPointReached += OnVideoEnded;
            player.errorReceived += OnVideoError;
        }

        void Start()
        {
            if (playOnStart) PlayIntro();
        }

        public void PlayIntro()
        {
            if (playing || preparing || finishing) return;
            if (!introVideo)
            {
                Debug.LogError("Opening cinematic video is not assigned. Drag Assets/Intro story/intro_video_and_audio.mp4 into the Intro Video field.", this);
                return;
            }

            player.Stop();
            player.source = VideoSource.VideoClip;
            player.clip = introVideo;
            int width = (int)Math.Min(introVideo.width, 3840u);
            int height = (int)Math.Min(introVideo.height, 2160u);
            if (width <= 0 || height <= 0) { width = 1920; height = 1080; }
            ReleaseFrame();
            frame = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32);
            frame.Create();
            player.targetTexture = frame;
            preparing = true;
            playing = true;
            if (pauseGameWhilePlaying)
            {
                previousTimeScale = Time.timeScale;
                hasPreviousTimeScale = true;
                Time.timeScale = 0f;
            }
            player.Prepare();
        }

        void OnPrepared(VideoPlayer source)
        {
            if (!playing) return;
            preparing = false;
            source.Play();
        }

        void OnVideoEnded(VideoPlayer source)
        {
            FinishIntro();
        }

        void OnVideoError(VideoPlayer source, string message)
        {
            Debug.LogError("Opening cinematic playback failed: " + message, this);
            FinishIntro();
        }

        void Update()
        {
            if (!playing) return;
            if ((Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) ||
                (Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame))
                FinishIntro();
        }

        public void FinishIntro()
        {
            if (!playing || finishing) return;
            finishing = true;
            playing = false;
            preparing = false;
            player.Stop();
            RestoreTimeScale();
            ReleaseFrame();
            finishing = false;
            onFinished.Invoke();
        }

        void OnGUI()
        {
            if (!playing) return;
            int oldDepth = GUI.depth;
            Color oldColor = GUI.color;
            GUI.depth = -200;
            GUI.color = Color.black;
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            if (frame && !preparing)
            {
                GUI.color = Color.white;
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), frame, ScaleMode.ScaleToFit);
            }
            if (showSkipButton)
            {
                GUI.color = Color.white;
                if (GUI.Button(new Rect(Screen.width - 160, 16, 144, 40), "Skip cinematic"))
                    FinishIntro();
            }
            GUI.color = oldColor;
            GUI.depth = oldDepth;
        }

        void RestoreTimeScale()
        {
            if (!hasPreviousTimeScale) return;
            Time.timeScale = previousTimeScale;
            hasPreviousTimeScale = false;
        }

        void ReleaseFrame()
        {
            if (player) player.targetTexture = null;
            if (!frame) return;
            frame.Release();
            Destroy(frame);
            frame = null;
        }

        void OnDisable()
        {
            if (!playing && !preparing) return;
            playing = false;
            preparing = false;
            if (player) player.Stop();
            RestoreTimeScale();
            ReleaseFrame();
        }

        void OnDestroy()
        {
            if (player)
            {
                player.prepareCompleted -= OnPrepared;
                player.loopPointReached -= OnVideoEnded;
                player.errorReceived -= OnVideoError;
            }
            RestoreTimeScale();
            ReleaseFrame();
        }
    }
}
