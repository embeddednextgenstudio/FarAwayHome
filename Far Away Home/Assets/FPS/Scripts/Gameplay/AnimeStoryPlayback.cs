using System;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.Video;

namespace FarAwayHome.Gameplay
{
    public sealed class AnimeStoryPlayback : MonoBehaviour
    {
        static AnimeStoryPlayback active;
        public static bool IsActive => active;
        VideoPlayer film;
        Action completed;
        CursorLockMode previousLock;
        bool previousCursor, previousAudioPause, skipRequested, finished;
        float previousTimeScale, deadline;

        public static bool TryPlay(Scene scene, string fileName, Action completed = null)
        {
            if (active || !scene.IsValid() || !scene.isLoaded || Time.timeScale <= 0f) return false;
            string path = Application.streamingAssetsPath + "/Homecoming/" + fileName + ".mp4";
            if (!path.Contains("://") && !File.Exists(path)) return false;
            var root = new GameObject(fileName + " · anime cutscene");
            SceneManager.MoveGameObjectToScene(root, scene);
            var playback = root.AddComponent<AnimeStoryPlayback>();
            active = playback;
            playback.Prepare(path, completed);
            return true;
        }

        public static void Cancel(Action owner)
        {
            if (owner == null || !active || active.completed != owner) return;
            active.completed = null;
            active.Finish();
        }

        void Prepare(string path, Action callback)
        {
            completed = callback;
            previousLock = Cursor.lockState;
            previousCursor = Cursor.visible;
            previousTimeScale = Time.timeScale;
            previousAudioPause = AudioListener.pause;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            Time.timeScale = 0f;
            AudioListener.pause = true;

            var audio = gameObject.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.ignoreListenerPause = true;
            audio.spatialBlend = 0f;
            film = gameObject.AddComponent<VideoPlayer>();
            film.playOnAwake = false;
            film.source = VideoSource.Url;
            film.url = path;
            film.renderMode = VideoRenderMode.APIOnly;
            film.audioOutputMode = VideoAudioOutputMode.AudioSource;
            film.controlledAudioTrackCount = 1;
            film.EnableAudioTrack(0, true);
            film.SetTargetAudioSource(0, audio);
            film.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
            film.prepareCompleted += Prepared;
            film.loopPointReached += Ended;
            film.errorReceived += Failed;
            deadline = Time.realtimeSinceStartup + 4f;
            film.Prepare();
        }

        void Prepared(VideoPlayer player)
        {
            deadline = Time.realtimeSinceStartup + Mathf.Clamp((float)player.length + 2f, 5f, 25f);
            player.Play();
        }

        void Ended(VideoPlayer _) => Finish();
        void Failed(VideoPlayer _, string message)
        {
            Debug.LogWarning("Anime cutscene playback failed: " + message, this);
            skipRequested = true;
        }

        void Update()
        {
            var keyboard = Keyboard.current;
            var pad = Gamepad.current;
            if (skipRequested || Time.realtimeSinceStartup >= deadline ||
                keyboard?.escapeKey.wasPressedThisFrame == true || pad?.buttonEast.wasPressedThisFrame == true ||
                pad?.startButton.wasPressedThisFrame == true)
                Finish();
        }

        void OnGUI()
        {
            if (finished) return;
            int depth = GUI.depth;
            GUI.depth = -10000;
            var screen = new Rect(0f, 0f, Screen.width, Screen.height);
            GUI.DrawTexture(screen, Texture2D.blackTexture);
            if (film && film.texture)
                GUI.DrawTexture(screen, film.texture, ScaleMode.ScaleToFit);
            if (GUI.Button(new Rect(screen.width - 120f, screen.height - 47f, 104f, 32f), "Skip"))
                skipRequested = true;
            GUI.depth = depth;
        }

        void Finish(bool destroy = true)
        {
            if (finished || active != this) return;
            finished = true;
            active = null;
            if (film)
            {
                film.prepareCompleted -= Prepared;
                film.loopPointReached -= Ended;
                film.errorReceived -= Failed;
                film.Stop();
            }
            Time.timeScale = previousTimeScale;
            AudioListener.pause = previousAudioPause;
            Cursor.lockState = previousLock;
            Cursor.visible = previousCursor;
            var callback = completed;
            completed = null;
            if (destroy)
            {
                Destroy(gameObject);
                callback?.Invoke();
            }
        }

        void OnDisable() => Finish(false);
    }
}
