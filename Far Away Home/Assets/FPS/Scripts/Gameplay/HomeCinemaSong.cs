using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.Video;
using Unity.FPS.Gameplay;

namespace FarAwayHome.Gameplay
{
    // One decoder feeds both home screens. No dependency on a pre-existing VideoPlayer.
    public sealed class HomeCinemaSong : MonoBehaviour
    {
        public VideoClip Song;
        public VideoClip[] Clips;
        readonly List<VideoClip> playlist = new();
        int clipIndex;
        readonly List<Transform> screens = new();
        readonly List<GameObject> projections = new();
        VideoPlayer video;
        AudioSource speaker;
        RenderTexture texture;
        Material material;
        PlayerCharacterController player;
        float nextScan, nextProximity;
        int scansRemaining = 6;
        bool nearby, paused, preparing, failed, prompt;
        GUIStyle tvStyle;
        public VideoPlayer Playback => video;
        public AudioSource Speaker => speaker;
        public int ScreenCount => screens.Count;
        public bool Nearby => nearby;
        public int ClipCount => playlist.Count;
        public int CurrentClipIndex => clipIndex;
        public string CurrentTitle => playlist.Count > 0 ? playlist[clipIndex].name : "No clip available";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register() { SceneManager.sceneLoaded -= Loaded; SceneManager.sceneLoaded += Loaded; }
        static void Loaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != "Main_Scene" || FindAnyObjectByType<HomeCinemaSong>()) return;
            var prefab = Resources.Load<HomeCinemaSong>("HomeCinemaSong");
            if (prefab) Instantiate(prefab);
        }

        void Start()
        {
            name = "Home cinema · Social Engineering";
            texture = new RenderTexture(640, 360, 0) { name = "Shared home cinema movie" };
            texture.Create();
            var previous = RenderTexture.active;
            RenderTexture.active = texture;
            GL.Clear(false, true, Color.black);
            RenderTexture.active = previous;
            material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            material.SetTexture("_BaseMap", texture);
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Cull", 0); // Visible from either side of the thin media wall.
            speaker = gameObject.AddComponent<AudioSource>();
            speaker.mute = !MarsScore.MusicEnabled;
            speaker.playOnAwake = false;
            speaker.spatialBlend = 1;
            speaker.rolloffMode = AudioRolloffMode.Linear;
            speaker.minDistance = 5;
            speaker.maxDistance = 25;
            speaker.dopplerLevel = 0;
            speaker.volume = .28f;
            video = gameObject.AddComponent<VideoPlayer>();
            video.playOnAwake = false;
            video.source = VideoSource.VideoClip;
            if (Song) playlist.Add(Song);
            if (Clips != null) foreach (var clip in Clips) if (clip && !playlist.Contains(clip)) playlist.Add(clip);
            video.clip = playlist.Count > 0 ? playlist[0] : null;
            video.isLooping = playlist.Count == 1;
            video.waitForFirstFrame = true;
            video.skipOnDrop = true;
            video.renderMode = VideoRenderMode.RenderTexture;
            video.targetTexture = texture;
            video.audioOutputMode = VideoAudioOutputMode.AudioSource;
            RouteAudio();
            video.prepareCompleted += Ready;
            video.errorReceived += Error;
            video.loopPointReached += Finished;
            Scan();
        }

        void Scan()
        {
            foreach (string homeName in new[] { "FAH_ReadyMade_PlayerHome", "Glass Meridian Player Home" })
            {
                var home = GameObject.Find(homeName);
                if (!home) continue;
                foreach (var renderer in home.GetComponentsInChildren<Renderer>(true))
                {
                    if (renderer.name != "Media wall" || screens.Contains(renderer.transform)) continue;
                    var wall = renderer.transform;
                    screens.Add(wall);
                    var old = wall.GetComponent<VideoPlayer>();
                    if (old) { old.Stop(); old.enabled = false; }
                    var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    quad.name = "Social Engineering · home cinema screen";
                    quad.transform.SetParent(wall, false);
                    quad.transform.localPosition = new Vector3(-.525f, 0, 0);
                    quad.transform.localRotation = Quaternion.Euler(0, 90, 0);
                    var scale = wall.lossyScale;
                    float height = Mathf.Abs(scale.y) * .97f;
                    float width = Mathf.Min(Mathf.Abs(scale.z) * .97f, height * 16 / 9);
                    quad.transform.localScale = new Vector3(width / Mathf.Abs(scale.z), width * 9 / 16 / Mathf.Abs(scale.y), 1);
                    Destroy(quad.GetComponent<Collider>());
                    var face = quad.GetComponent<Renderer>();
                    face.sharedMaterial = material;
                    face.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    face.receiveShadows = false;
                    projections.Add(quad);
                }
            }
            // Retry only during startup for the runtime-created second home.
            scansRemaining = screens.Count >= 2 ? 0 : scansRemaining - 1;
            nextScan = Time.unscaledTime + 2;
        }

        void Update()
        {
            if (scansRemaining > 0 && Time.unscaledTime >= nextScan) Scan();
            if (!player) player = FindAnyObjectByType<PlayerCharacterController>();
            if (!player || playlist.Count == 0) return;
            if (Time.unscaledTime >= nextProximity)
            {
                nextProximity = Time.unscaledTime + .5f;
                Transform nearest = null;
                float distance = 25 * 25;
                foreach (var screen in screens)
                {
                    if (!screen || !screen.gameObject.activeInHierarchy) continue;
                    float d = (screen.position - player.transform.position).sqrMagnitude;
                    if (d < distance) { distance = d; nearest = screen; }
                }
                nearby = nearest;
                var view = player.PlayerCamera;
                prompt = nearby && distance < 8 * 8 && view && Vector3.Dot(view.transform.forward, (nearest.position-view.transform.position).normalized) > .85f;
                if (nearby)
                {
                    speaker.transform.position = nearest.position;
                    if (!paused && !failed) PlayOrPrepare();
                }
                else if (video.isPlaying) video.Pause();
            }
            var input = player.GetComponent<PlayerInputHandler>();
            bool controls = prompt && !FieldTerminal.CapturesInput && !PhotoMode.CapturesInput && player.enabled && input.CanProcessInput() && !input.ActivityCapturesInput;
            if (controls && (Keyboard.current?.leftBracketKey.wasPressedThisFrame == true || Gamepad.current?.leftShoulder.wasPressedThisFrame == true)) PreviousClip();
            else if (controls && (Keyboard.current?.rightBracketKey.wasPressedThisFrame == true || Gamepad.current?.rightShoulder.wasPressedThisFrame == true)) NextClip();
            else if (controls && (Keyboard.current?.eKey.wasPressedThisFrame == true || Gamepad.current?.buttonWest.wasPressedThisFrame == true))
            {
                if (video.isPlaying) { paused = true; video.Pause(); }
                else { paused = false; failed = false; PlayOrPrepare(); }
            }
        }

        void PlayOrPrepare()
        {
            if (video.isPlaying) return;
            if (video.isPrepared) video.Play();
            else if (!preparing) { preparing = true; video.Prepare(); }
        }
        void RouteAudio()
        {
            video.controlledAudioTrackCount = 1;
            if (video.clip && video.clip.audioTrackCount > 0)
            {
                video.EnableAudioTrack(0, true);
                video.SetTargetAudioSource(0, speaker);
            }
        }
        public bool SelectClip(int index)
        {
            if (!video || index < 0 || index >= playlist.Count) return false;
            clipIndex = index;
            video.Stop();
            preparing = failed = paused = false;
            video.clip = playlist[index];
            video.isLooping = playlist.Count == 1;
            RouteAudio();
            if (nearby) PlayOrPrepare();
            return true;
        }
        public bool NextClip() => playlist.Count > 0 && SelectClip((clipIndex + 1) % playlist.Count);
        public bool PreviousClip() => playlist.Count > 0 && SelectClip((clipIndex + playlist.Count - 1) % playlist.Count);
        void Finished(VideoPlayer source) { if (playlist.Count > 1) NextClip(); }
        void Ready(VideoPlayer source) { preparing = false; if (nearby && !paused) source.Play(); }
        void Error(VideoPlayer source, string message)
        {
            failed = true; preparing = false;
            Debug.LogWarning("Home cinema couldn't play Social Engineering: " + message, this);
        }
        void OnGUI()
        {
            if (!prompt || FieldTerminal.CapturesInput || PhotoMode.CapturesInput) return;
            tvStyle ??= new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleCenter, wordWrap = true };
            tvStyle.fontSize = Mathf.Clamp(Mathf.RoundToInt(Screen.height / 60f), 14, 18);
            float width = Mathf.Min(740, Screen.width - 24);
            string action = failed ? "Retry" : preparing ? "Loading" : video.isPlaying ? "Pause" : "Play";
            GUI.Box(new Rect((Screen.width - width) * .5f, Screen.height * .72f, width, 60),
                "E / X · " + action + "   " + (clipIndex+1) + "/" + playlist.Count + " · " + CurrentTitle + "\n[ / ]  or  Xbox LB / RB · Previous / next clip", tvStyle);
        }
        void OnDisable() { if (video) video.Pause(); }
        void OnDestroy()
        {
            foreach (var projection in projections) if (projection) Destroy(projection);
            if (texture) { texture.Release(); Destroy(texture); }
            if (material) Destroy(material);
        }
    }
}
