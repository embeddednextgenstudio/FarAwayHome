using System.Collections;
using System.IO;
using FarAwayHome.Gameplay;
using UnityEngine.Video;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>Lightweight cinematic studio splash and keyboard/controller-friendly main menu.</summary>
[DisallowMultipleComponent]
public sealed class FarAwayHomeCinematicIntro : MonoBehaviour
{
    [Header("Branding (assign your provided logo images in the Inspector)")]
    public Texture2D EmbeddedNextgenLogo;
    public Texture2D NovaTrinityLogo;
    [Header("Navigation")]
    public string StartScene = "Main_Scene";
    public float FirstLogoSeconds = 3f;
    public float SecondLogoSeconds = 3f;
    public float TitleRevealSeconds = 2f;
    [Header("Studio intro MP4 (replaces both static logos when installed)")]
    [Tooltip("MP4 filename without extension in StreamingAssets/Branding. If absent, the original logos are shown.")]
    public string StudioIntroFileName = "ENX_Studio_Intro";
    [Min(0.1f)] public float StudioIntroSeconds = 12f;
    public bool AllowSkip = true;

    [Header("Optional recorded flythrough behind title and Press Start")]
    public VideoClip FlythroughVideo;
    float LogoEnd => m_UseStudioVideo ? StudioIntroSeconds : FirstLogoSeconds + SecondLogoSeconds;
    VideoPlayer m_StudioVideo;
    Texture2D m_StudioMark;
    Texture2D m_StudioDial, m_PosterTitle;
    float m_PosterTime;
    bool m_GamepadPrompt;
    int m_NextFilm;
    readonly string[] m_Films = { "IntroMenu/TitleAssault" };
    bool m_UseStudioVideo;
    bool m_StudioPrepared;
    bool m_StudioFinished;
    float m_StudioPrepareDeadline;
    VideoPlayer m_Video;
    AudioSource m_TitleMusic;
    AudioSource m_StudioSound;
    bool m_UseTitleLoop;
    bool m_TitleLoopStarted;
    Texture2D m_White;
    Texture2D m_EndlessFloor;
    GUIStyle m_Title, m_Subtitle, m_Prompt, m_Small;
    Texture2D m_MenuShade;
    static readonly Color MenuCyan = new(.28f, .91f, 1f);
    static readonly Color MenuAmber = new(1f, .66f, .32f);
    float m_Elapsed;
    TitleAssault m_Assault;
    bool m_AssaultPlayed;
    bool m_Menu;
    bool m_ModeSelection, m_ChapterMenu, m_EuropaSelected;
    int ProgressEntries => Chapters.Length + 3;
    int m_ChapterIndex;
    FreeRoamSession.MissionChapter m_Chapter;
    static readonly (FreeRoamSession.MissionChapter chapter, string label)[] Chapters =
    {
        (FreeRoamSession.MissionChapter.StreetBattle, "Glass Meridian street battle"),
        (FreeRoamSession.MissionChapter.BreachGates, "XR-7 Tandem and breach gates"),
        (FreeRoamSession.MissionChapter.Airstrip, "Airstrip and city air defense"),
        (FreeRoamSession.MissionChapter.Orbit, "Orbital dogfight"),
        (FreeRoamSession.MissionChapter.Carrier, "Carrier boarding and reactor"),
        (FreeRoamSession.MissionChapter.Recovery, "Crash site and flight recorder"),
        (FreeRoamSession.MissionChapter.Epilogue, "Home epilogue and shower")
    };
    bool m_Loading;
    bool m_MoonReplay, m_MoonCheckpoint;
    bool m_Homecoming;
    void Awake()
    {
        // The studio video may not have a frame yet. Never expose the default sky behind it.
        if (gameObject.scene.name == "IntroMenu")
        {
            foreach (var root in gameObject.scene.GetRootGameObjects())
            foreach (var camera in root.GetComponentsInChildren<Camera>(true))
            {
                if (!camera.CompareTag("MainCamera")) continue;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(.006f, .018f, .044f, 1f);
            }
        }
        // Hidden template menus still receive keyboard and controller Submit events.
        foreach (var root in gameObject.scene.GetRootGameObjects())
        {
            foreach (var menu in root.GetComponentsInChildren<Unity.FPS.UI.MenuNavigation>(true)) menu.enabled = false;
            foreach (var load in root.GetComponentsInChildren<Unity.FPS.UI.LoadSceneButton>(true))
            {
                load.enabled = false;
                if (load.TryGetComponent<UnityEngine.UI.Button>(out var button)) button.interactable = false;
            }
        }
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        m_White = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        m_White.SetPixel(0, 0, Color.white);
        m_White.Apply();
        m_White.hideFlags = HideFlags.DontSave;
        m_MenuShade = CreateMenuShade();
        m_Elapsed = 0f;
        // Never play the branding animation when returning directly to chapter selection.
        bool returningToChapters = FreeRoamSession.ConsumeChapterMenuRequest();
        if (!returningToChapters) BeginStudioIntro();
        if (returningToChapters)
        {
            m_StudioFinished = m_Menu = m_ModeSelection = m_ChapterMenu = true;
            m_Elapsed = LogoEnd + TitleRevealSeconds;
        }
        m_EndlessFloor = Resources.Load<Texture2D>("IntroMenu/EndlessFloor");
        string titlePath = Path.Combine(Application.streamingAssetsPath, "Branding", "FarAwayHomeTitle.mp4");
        m_UseTitleLoop = titlePath.Contains("://") || File.Exists(titlePath);
        if (m_UseTitleLoop || (!m_EndlessFloor && FlythroughVideo))
        {
            m_Video = gameObject.AddComponent<VideoPlayer>();
            m_Video.playOnAwake = false;
            m_Video.isLooping = true;
            m_Video.renderMode = VideoRenderMode.APIOnly;
            m_Video.audioOutputMode = VideoAudioOutputMode.None;
            m_Video.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
            m_Video.waitForFirstFrame = true;
            if (m_UseTitleLoop)
            {
                m_Video.source = VideoSource.Url;
                m_Video.url = titlePath;
                m_Video.errorReceived += OnTitleLoopError;
            }
            else
            {
                m_Video.clip = FlythroughVideo;
                m_Video.Play();
            }
        }

        var music = Resources.Load<AudioClip>("TitleIntoTheAbyss");
        if (music)
        {
            m_TitleMusic = gameObject.AddComponent<AudioSource>();
            m_TitleMusic.playOnAwake = false;
            m_TitleMusic.clip = music;
            m_TitleMusic.loop = true;
            m_TitleMusic.spatialBlend = 0f;
        }
    }

    void OnTitleLoopError(VideoPlayer player, string message)
    {
        player.errorReceived -= OnTitleLoopError;
        player.Stop();
        m_UseTitleLoop = false;
        Debug.LogWarning($"Title video unavailable: {message}", this);
        if (!m_EndlessFloor && FlythroughVideo)
        {
            player.source = VideoSource.VideoClip;
            player.clip = FlythroughVideo;
            player.Play();
        }
    }

    void UpdateTitleMedia()
    {
        if (!m_StudioFinished || m_Loading) return;
        if (m_StudioSound && m_StudioSound.enabled)
        {
            m_StudioSound.Stop();
            m_StudioSound.enabled = false;
        }
        if (m_UseTitleLoop && !m_TitleLoopStarted && (!m_Assault || m_ModeSelection))
        {
            m_TitleLoopStarted = true;
            m_Video.Play();
        }
        if (!m_TitleMusic || !m_Menu) return;
        if (!m_TitleMusic.isPlaying)
        {
            m_TitleMusic.volume = 0f;
            m_TitleMusic.Play();
        }
        m_TitleMusic.volume = Mathf.MoveTowards(m_TitleMusic.volume, .7f, Time.unscaledDeltaTime * .6f);
    }

    void OnDisable()
    {
        EndAssault();
        if (m_TitleMusic) m_TitleMusic.Stop();
        if (m_UseTitleLoop && m_Video)
        {
            m_Video.Pause();
            m_TitleLoopStarted = false;
        }
    }

    void EndAssault()
    {
        if (!m_Assault) return;
        m_Assault.gameObject.SetActive(false);
        Destroy(m_Assault.gameObject);
        m_Assault = null;
    }

    void StartFilm()
    {
        m_AssaultPlayed = true;
        if (m_StudioVideo)
        {
            m_StudioVideo.Stop();
            m_StudioVideo.audioOutputMode = VideoAudioOutputMode.None;
        }
        if (m_StudioSound)
        {
            m_StudioSound.Stop();
            m_StudioSound.mute = true;
            m_StudioSound.enabled = false;
        }
        if (m_TitleMusic) m_TitleMusic.Stop();
        if (m_Video) m_Video.Pause();
        m_TitleLoopStarted = false;
        m_PosterTime = 0;
        m_Menu = false;
        var sequence = Resources.Load<TitleAssault>(m_Films[m_NextFilm]);
        m_NextFilm = (m_NextFilm + 1) % m_Films.Length;
        if (sequence) m_Assault = Instantiate(sequence);
    }

    void OnDestroy()
    {
        if (m_Video != null) m_Video.errorReceived -= OnTitleLoopError;
        if (m_StudioVideo != null)
        {
            m_StudioVideo.prepareCompleted -= OnStudioPrepared;
            m_StudioVideo.errorReceived -= OnStudioError;
            m_StudioVideo.Stop();
        }
        if (m_White != null) Destroy(m_White);
        if (m_MenuShade != null) Destroy(m_MenuShade);
    }

    void Update()
    {
        if (m_UseStudioVideo && !m_StudioPrepared && !m_StudioFinished)
        {
            if (Time.realtimeSinceStartup > m_StudioPrepareDeadline) FailStudioIntro("video preparation timed out");
            else return; // Give the decoder time to prepare; never cut off the first frames.
        }
        m_Elapsed += Time.unscaledDeltaTime;
        if (Keyboard.current?.anyKey.wasPressedThisFrame == true || Mouse.current?.leftButton.wasPressedThisFrame == true)
            m_GamepadPrompt = false;
        if (Gamepad.current != null && (Gamepad.current.buttonSouth.wasPressedThisFrame ||
            Gamepad.current.startButton.wasPressedThisFrame || Gamepad.current.leftStick.ReadValue().sqrMagnitude > .2f))
            m_GamepadPrompt = true;
        if (!m_StudioFinished && m_Elapsed >= LogoEnd)
        {
            if (m_StudioVideo) m_StudioVideo.Stop();
            m_StudioFinished = true;
        }
        if (m_StudioFinished && !m_Menu && !m_AssaultPlayed)
        {
            StartFilm();
        }
        if (m_Assault && !m_Assault.Poster)
        {
            var keys = Keyboard.current;
            var controller = Gamepad.current;
            bool skip = AllowSkip && (keys?.enterKey.wasPressedThisFrame == true ||
                keys?.spaceKey.wasPressedThisFrame == true || controller?.buttonSouth.wasPressedThisFrame == true ||
                controller?.startButton.wasPressedThisFrame == true);
            if (!skip && m_Assault.Advance(Time.unscaledDeltaTime))
            {
                m_Elapsed = LogoEnd;
                return;
            }
            m_Assault.ShowPoster();
            m_Elapsed = LogoEnd + TitleRevealSeconds;
            m_Menu = true;
            m_PosterTime = 0;
            UpdateTitleMedia();
            return;
        }
        if (m_Assault && m_Assault.Poster && !m_ModeSelection && !m_Loading)
        {
            m_PosterTime += Time.unscaledDeltaTime;
            if (m_PosterTime >= 20f && Keyboard.current?.anyKey.wasPressedThisFrame != true &&
                Gamepad.current?.buttonSouth.wasPressedThisFrame != true && Gamepad.current?.startButton.wasPressedThisFrame != true)
            {
                EndAssault();
                StartFilm();
                return;
            }
        }
        UpdateTitleMedia();
        float introEnd = LogoEnd + TitleRevealSeconds;
        if (m_Elapsed >= introEnd) m_Menu = true;
        var keyboard = Keyboard.current;
        var pad = Gamepad.current;
        if (m_ChapterMenu && !m_Loading)
        {
            UpdateChapterMenu(keyboard, pad);
            return;
        }
        if (m_ModeSelection && !m_Loading)
        {
            if (keyboard?.digit2Key.wasPressedThisFrame == true || pad?.rightShoulder.wasPressedThisFrame == true)
            {
                LaunchOrbitalPrison();
                return;
            }
            if (keyboard?.escapeKey.wasPressedThisFrame == true || pad?.buttonEast.wasPressedThisFrame == true)
            {
                m_ModeSelection = false;
                return;
            }
            if (keyboard?.upArrowKey.wasPressedThisFrame == true || pad?.dpad.up.wasPressedThisFrame == true)
            {
                m_EuropaSelected = true;
                InterfaceAudio.Play(InterfaceAudio.Cue.Navigate);
            }
            if (keyboard?.downArrowKey.wasPressedThisFrame == true || pad?.dpad.down.wasPressedThisFrame == true)
            {
                OpenChapterMenu();
                return;
            }
            if (keyboard?.leftArrowKey.wasPressedThisFrame == true || pad?.dpad.left.wasPressedThisFrame == true)
                { if (m_Homecoming) InterfaceAudio.Play(InterfaceAudio.Cue.Navigate); m_Homecoming = false; m_EuropaSelected = false; }
            if (keyboard?.rightArrowKey.wasPressedThisFrame == true || pad?.dpad.right.wasPressedThisFrame == true)
                { if (!m_Homecoming) InterfaceAudio.Play(InterfaceAudio.Cue.Navigate); m_Homecoming = true; m_EuropaSelected = false; }
        }
        bool confirm = (keyboard != null && (keyboard.enterKey.wasPressedThisFrame ||
            keyboard.numpadEnterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame)) ||
            (pad != null && (pad.buttonSouth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame));
        if (!confirm) return;
        if (!m_Menu)
        {
            if (AllowSkip)
            {
                m_Elapsed = introEnd; m_Menu = true;
            }
        }
        else if (m_ModeSelection)
        {
            if (m_EuropaSelected) OpenEuropa();
            else StartGame();
        }
        else OpenModeSelection();
    }

    void OpenEuropa()
    {
        if (m_Loading) return;
        m_Loading = true;
        if (m_TitleMusic) m_TitleMusic.Stop();
        if (m_Video) m_Video.Stop();
        InterfaceAudio.Play(InterfaceAudio.Cue.Confirm);
        EuropaDive.Launch();
    }

    void OpenChapterMenu()
    {
        m_MoonCheckpoint = FreeRoamSession.HasMoonCheckpoint();
        m_ChapterMenu = true;
        m_EuropaSelected = false;
        InterfaceAudio.Play(InterfaceAudio.Cue.Confirm);
    }

    void UpdateChapterMenu(Keyboard keyboard, Gamepad pad)
    {
        if (keyboard?.escapeKey.wasPressedThisFrame == true || pad?.buttonEast.wasPressedThisFrame == true)
        {
            m_ChapterMenu = false;
            return;
        }

        int direction = 0;
        if (keyboard?.upArrowKey.wasPressedThisFrame == true || pad?.dpad.up.wasPressedThisFrame == true) direction--;
        if (keyboard?.downArrowKey.wasPressedThisFrame == true || pad?.dpad.down.wasPressedThisFrame == true) direction++;
        if (direction != 0)
        {
            m_ChapterIndex = (m_ChapterIndex + direction + ProgressEntries) % ProgressEntries;
            InterfaceAudio.Play(InterfaceAudio.Cue.Navigate);
        }

        if (keyboard?.enterKey.wasPressedThisFrame == true || keyboard?.numpadEnterKey.wasPressedThisFrame == true ||
            keyboard?.spaceKey.wasPressedThisFrame == true || pad?.buttonSouth.wasPressedThisFrame == true)
            StartChapter(m_ChapterIndex);
    }

    void StartChapter(int index)
    {
        if (index == Chapters.Length) { LaunchOrbitalPrison(); return; }
        if (index == Chapters.Length + 1)
        {
            if (m_Loading || !FreeRoamSession.MissionThreeUnlocked) return;
            m_Homecoming = false;
            m_MoonReplay = true;
            m_Chapter = FreeRoamSession.MissionChapter.FullMission;
            FreeRoamSession.RequestMissionThree();
            LoadSelectedMode();
            return;
        }
        if (index == Chapters.Length + 2)
        {
            if (m_Loading) return;
            m_Loading = true;
            InterfaceAudio.Play(InterfaceAudio.Cue.Confirm);
            FreeRoamSession.LaunchCarrierCutscenePreview();
            return;
        }
        m_Chapter = Chapters[index].chapter;
        m_Homecoming = true;
        StartGame();
    }

    void OpenModeSelection()
    {
        m_ModeSelection = true;
        EndAssault();
        InterfaceAudio.Play(InterfaceAudio.Cue.Confirm);
    }

    void StartGame()
    {
        if (m_Loading) return;
        if (!Application.CanStreamedLevelBeLoaded(StartScene))
        {
            Debug.LogError("Far Away Home intro: scene '" + StartScene + "' is not in Build Settings.");
            return;
        }

        LoadSelectedMode();
    }

    string StudioIntroPath()
    {
        if (string.IsNullOrWhiteSpace(StudioIntroFileName)) return null;
        string name = Path.GetFileNameWithoutExtension(StudioIntroFileName.Trim());
        if (string.IsNullOrEmpty(name) || name == "." || name == "..") return null;
        return Path.Combine(Application.streamingAssetsPath, "Branding", name + ".mp4");
    }

    void BeginStudioIntro()
    {
        m_GamepadPrompt = Gamepad.current != null;
        m_PosterTitle = Resources.Load<Texture2D>("IntroMenu/PosterTitle");
        m_StudioDial = Resources.Load<Texture2D>("IntroMenu/ENXDial");
        if (StudioIntroFileName == "ENX_Studio_Intro")
            m_StudioMark = Resources.Load<Texture2D>("IntroMenu/ENXMark");
        // The animated mark replaces the studio movie, including its embedded score.
        if (m_StudioMark && m_StudioDial)
        {
            m_UseStudioVideo = true;
            m_StudioPrepared = true;
            return;
        }
        string path = StudioIntroPath();
        if (string.IsNullOrEmpty(path) || (!path.Contains("://") && !File.Exists(path))) return;
        m_UseStudioVideo = true;
        m_StudioPrepared = false;
        m_StudioVideo = gameObject.AddComponent<VideoPlayer>();
        m_StudioVideo.playOnAwake = false;
        m_StudioVideo.isLooping = false;
        m_StudioVideo.source = VideoSource.Url;
        m_StudioVideo.url = path;
        m_StudioVideo.renderMode = VideoRenderMode.APIOnly;
        // Route only the first studio track through Unity. Retire this channel
        // before starting title music, including the skip path.
        m_StudioSound = gameObject.AddComponent<AudioSource>();
        m_StudioSound.playOnAwake = false;
        m_StudioSound.spatialBlend = 0;
        m_StudioVideo.audioOutputMode = VideoAudioOutputMode.AudioSource;
        m_StudioVideo.controlledAudioTrackCount = 1;
        m_StudioVideo.EnableAudioTrack(0, true);
        m_StudioVideo.SetTargetAudioSource(0, m_StudioSound);
        m_StudioVideo.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
        m_StudioVideo.waitForFirstFrame = true;
        m_StudioVideo.prepareCompleted += OnStudioPrepared;
        m_StudioVideo.errorReceived += OnStudioError;
        m_StudioPrepareDeadline = Time.realtimeSinceStartup + 20f;
        m_StudioVideo.Prepare();
    }

    void OnStudioPrepared(VideoPlayer player)
    {
        if (!m_UseStudioVideo) return;
        if (m_StudioFinished || m_Loading || !isActiveAndEnabled) return;
        m_StudioPrepared = true;
        m_Elapsed = 0f;
        player.Play();
    }

    void OnStudioError(VideoPlayer player, string error) { FailStudioIntro(error); }

    void FailStudioIntro(string error)
    {
        if (!m_UseStudioVideo) return;
        Debug.LogWarning("Far Away Home studio intro video failed; using original logos: " + error, this);
        m_UseStudioVideo = false;
        m_StudioPrepared = false;
        m_Elapsed = 0f;
        if (m_StudioVideo != null)
        {
            m_StudioVideo.prepareCompleted -= OnStudioPrepared;
            m_StudioVideo.errorReceived -= OnStudioError;
            m_StudioVideo.Stop();
            Destroy(m_StudioVideo);
            m_StudioVideo = null;
        }
    }

    void LaunchOrbitalPrison()
    {
        if (m_Loading) return;
        if (!FreeRoamSession.MissionTwoUnlocked) { OpenChapterMenu(); m_ChapterIndex = Chapters.Length; return; }
        m_Homecoming = false;
        m_Chapter = FreeRoamSession.MissionChapter.FullMission;
        FreeRoamSession.RequestOrbitalPrison();
        LoadSelectedMode();
    }

    void LoadSelectedMode()
    {
        InterfaceAudio.Play(InterfaceAudio.Cue.Confirm);
        PenalColonyCampaign.Selected = false;
        Time.timeScale = 1f;
        FreeRoamSession.RequestHomecoming(m_Homecoming, m_Chapter);
        m_Loading = true;
        StartCoroutine(LoadGame());
    }

    IEnumerator LoadGame()
    {
        if (m_TitleMusic) m_TitleMusic.Stop();
        if (m_MoonReplay)
        {
            // Release the video decoder before starting the large Mars scene load.
            if (m_Video) { m_Video.Stop(); m_Video.clip = null; m_Video.url = string.Empty; }
            FreeRoamSession.BeginMoonReplayPresentation();
            yield return null;
            var loading = SceneManager.LoadSceneAsync(StartScene,LoadSceneMode.Single);
            FreeRoamSession.TrackMoonReplayLoad(loading);
            yield return loading;
            yield break;
        }
        if (m_Video)
        {
            m_Video.Stop();
            m_Video.clip = null;
            m_Video.url = string.Empty;
        }

        // Release the menu video decoder before the Mars scene starts allocating graphics resources.
        bool opening = m_Homecoming && m_Chapter == FreeRoamSession.MissionChapter.FullMission;
        if (opening) MissionOneLoading.Begin();
        yield return null;
        var operation = SceneManager.LoadSceneAsync(StartScene, LoadSceneMode.Single);
        if (opening) MissionOneLoading.Track(operation);
        yield return operation;
    }

    void EnsureStyles()
    {
        if (m_Title != null) return;
        m_Title = Style(72, FontStyle.Bold, Color.white);
        m_Subtitle = Style(27, FontStyle.Normal, new Color(.47f, .88f, 1f));
        m_Prompt = Style(36, FontStyle.Bold, Color.white);
        m_Small = Style(22, FontStyle.Normal, new Color(.65f, .83f, .95f));
    }

    static GUIStyle Style(int size, FontStyle weight, Color color)
    {
        GUIStyle s = new GUIStyle(GUI.skin.label);
        s.alignment = TextAnchor.MiddleCenter;
        s.fontSize = size;
        s.fontStyle = weight;
        s.normal.textColor = color;
        s.wordWrap = true;
        return s;
    }

    void Fill(Rect rect, Color color)
    {
        Color previous = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, m_White);
        GUI.color = previous;
    }

    void CenterLogo(Texture2D logo, string fallback, float opacity, float width, float height)
    {
        if (opacity <= 0f) return;
        Color previous = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, opacity);
        if (logo != null)
        {
            float ratio = (float)logo.width / Mathf.Max(1, logo.height);
            float w = Mathf.Min(width, height * ratio);
            float h = w / ratio;
            GUI.DrawTexture(new Rect((Screen.width - w) / 2f, (Screen.height - h) / 2f, w, h), logo, ScaleMode.ScaleToFit, true);
        }
        else
        {
            GUI.Label(new Rect(0, Screen.height * .39f, Screen.width, Screen.height * .22f), fallback, m_Title);
        }
        GUI.color = previous;
    }

    static float Fade(float t, float duration)
    {
        if (t < 0f || t >= duration) return 0f;
        return Mathf.Clamp01(t / .55f) * Mathf.Clamp01((duration - t) / .55f);
    }

    void OnGUI()
    {
        // The persistent lunar presentation owns the entire scene handoff.
        if (m_Loading && m_MoonReplay) return;
        EnsureStyles();
        float w = Screen.width, h = Screen.height;
        Fill(new Rect(0, 0, w, h), new Color(.006f, .018f, .044f));
        if (m_Assault)
        {
            if (m_Assault.Frame) GUI.DrawTexture(new Rect(0,0,w,h), m_Assault.Frame, ScaleMode.ScaleAndCrop);
            float opacity = m_Assault.Poster ? Mathf.Clamp01(1-m_PosterTime/.65f) :
                Mathf.Max(Mathf.Clamp01(1-m_Assault.Elapsed/.45f),Mathf.Clamp01((m_Assault.Elapsed-29.4f)/.6f));
            if (m_Assault.Poster)
            {
                for(int i=0;i<32;i++)
                    Fill(new Rect(w*i*.015f,0,w*.015f,h),new Color(.002f,.025f,.03f,.88f*Mathf.Clamp01((32-i)/10f)));
                if (m_PosterTitle) GUI.DrawTexture(new Rect(w*.01f,h*.255f,w*.43f,h*.32f),m_PosterTitle,ScaleMode.ScaleToFit);
                m_Prompt.fontSize = Mathf.Clamp(Mathf.RoundToInt(h*.036f),16,48);
                m_Small.fontSize = Mathf.Clamp(Mathf.RoundToInt(h*.023f),12,32);
                if (MenuButton(new Rect(w*.115f,h*.64f,w*.22f,h*.075f),"PRESS START",m_Prompt,MenuCyan,true)) OpenModeSelection();
                GUI.Label(new Rect(w*.025f,h*.73f,w*.4f,h*.06f),m_GamepadPrompt ? "A  /  MENU" : "ENTER  /  SPACE",m_Small);
            }
            Fill(new Rect(0,0,w,h),new Color(0,0,0,opacity));
            return;
        }
        float logoEnd = FirstLogoSeconds + SecondLogoSeconds;
        if (m_EndlessFloor && m_Elapsed >= logoEnd)
        {
            DrawCorridor(w, h, m_Elapsed - logoEnd);
        }
        else if (!m_UseTitleLoop && m_Video != null && m_Video.texture != null)
        {
            GUI.DrawTexture(new Rect(0, 0, w, h), m_Video.texture, ScaleMode.ScaleAndCrop);
            Fill(new Rect(0, 0, w, h), new Color(0f, .015f, .04f, .44f));
        }
        // The studio movie takes the place of BOTH static splash logos.
        if (m_UseStudioVideo && m_Elapsed < LogoEnd)
        {
            Fill(new Rect(0, 0, w, h), Color.black);
            if (m_StudioMark)
            {
                float fade = Mathf.Clamp01(Mathf.Min(m_Elapsed * 3f, (LogoEnd - m_Elapsed) * 2f));
                float size = Mathf.Min(w,h) * Mathf.Lerp(.83f,.94f,Mathf.SmoothStep(0f,1f,m_Elapsed/LogoEnd));
                var previous = GUI.color;
                GUI.color = new Color(1,1,1,fade);
                if (m_StudioDial)
                {
                    var matrix = GUI.matrix;
                    GUIUtility.RotateAroundPivot(m_Elapsed*42f,new Vector2(w*.5f,h*.5f));
                    GUI.DrawTexture(new Rect((w-size)*.5f,(h-size)*.5f,size,size),m_StudioDial);
                    GUI.matrix = matrix;
                }
                GUI.DrawTexture(new Rect((w-size)*.5f,(h-size)*.5f,size,size),m_StudioMark);
                GUI.color = previous;
            }
            else if (m_StudioPrepared && m_StudioVideo != null && m_StudioVideo.texture != null)
                GUI.DrawTexture(new Rect(0, 0, w, h), m_StudioVideo.texture, ScaleMode.ScaleToFit);
            return;
        }
        // Subtle deterministic star field and cyan horizon; no shaders, assets or particles required.
        for (int i = 0; (!m_EndlessFloor || m_Elapsed < logoEnd) && i < 85; i++)
        {
            float x = Mathf.Repeat(i * 191.17f + 37f, w);
            float y = Mathf.Repeat(i * 83.31f + 17f, h);
            float a = .15f + .32f * (.5f + .5f * Mathf.Sin(Time.unscaledTime * .7f + i));
            Fill(new Rect(x, y, i % 9 == 0 ? 2f : 1f, i % 9 == 0 ? 2f : 1f), new Color(.5f, .85f, 1f, a));
        }
        if (!m_EndlessFloor || m_Elapsed < logoEnd)
            Fill(new Rect(0, h * .81f, w, 1f), new Color(.12f, .62f, .95f, .4f));
        float t = m_Elapsed;
        if (t < FirstLogoSeconds)
        {
            CenterLogo(EmbeddedNextgenLogo, "EMBEDDED-NEXTGEN", Fade(t, FirstLogoSeconds), w * .48f, h * .55f);
            return;
        }
        t -= FirstLogoSeconds;
        if (t < SecondLogoSeconds)
        {
            CenterLogo(NovaTrinityLogo, "NOVA TRINITY\nSOLUTIONS", Fade(t, SecondLogoSeconds), w * .48f, h * .55f);
            return;
        }
        t -= SecondLogoSeconds;
        float titleAlpha = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / Mathf.Max(.1f, TitleRevealSeconds)));
        var screen = new Rect(0f, 0f, w, h);
        bool showTitleLoop = m_UseTitleLoop && m_Video.isPrepared && m_Video.texture != null && !m_ModeSelection;
        if (showTitleLoop)
        {
            Fill(screen, new Color(.015f, .021f, .048f));
            GUI.DrawTexture(screen, m_Video.texture, ScaleMode.ScaleToFit);
        }
        else
        {
            GUI.DrawTexture(screen, m_MenuShade);
            DrawMenuFrame(new Rect(w * .045f, h * .065f, w * .91f, h * .87f), titleAlpha);

            Color old = GUI.color;
            GUI.color = new Color(.90f, .97f, 1f, titleAlpha);
            m_Title.fontSize = Mathf.RoundToInt(Mathf.Clamp(Mathf.Min(w * .082f, h * .16f), 25f, 136f));
            GUI.Label(new Rect(w * .07f, h * .205f, w * .86f, h * .23f), "FAR AWAY HOME", m_Title);
            GUI.color = new Color(MenuCyan.r, MenuCyan.g, MenuCyan.b, titleAlpha);
            GUI.Label(new Rect(w * .1f, h * .429f, w * .8f, h * .065f), "M A R S   C O L O N Y", m_Subtitle);
            GUI.color = old;
            float rule = w * .195f * titleAlpha;
            Fill(new Rect(w * .5f - rule, h * .421f, rule * 2f, 1f), new Color(.28f, .91f, 1f, .55f * titleAlpha));
        }
        if (!m_Menu) return;

        if (m_Loading)
        {
            var loading = new GUIStyle(m_Prompt) { alignment = TextAnchor.MiddleCenter, wordWrap = false,
                fontSize = Mathf.Clamp(Mathf.RoundToInt(Mathf.Min(w*.03f,h*.05f)),12,38) };
            float y = h * (showTitleLoop ? .76f : .63f);
            GUI.Label(new Rect(0,y,w,loading.fontSize*1.65f),
                "LOADING MARS", loading);
            return;
        }

        m_Prompt.fontSize = Mathf.RoundToInt(Mathf.Clamp(w * .035f, 23f, 48f));
        m_Small.fontSize = Mathf.RoundToInt(Mathf.Clamp(w * .021f, 17f, 30f));
        if (!m_ModeSelection)
        {
            var start = showTitleLoop
                ? new Rect(w * .39f, h * .785f, w * .22f, h * .06f)
                : new Rect(w * .34f, h * .63f, w * .32f, h * .105f);
            if (showTitleLoop)
                m_Prompt.fontSize = Mathf.RoundToInt(Mathf.Clamp(h * .027f, 16f, 30f));
            if (MenuButton(start, "PRESS START", m_Prompt, MenuCyan, true)) OpenModeSelection();
            GUI.Label(new Rect(w * .08f, h * (showTitleLoop ? .85f : .81f), w * .84f, h * .12f),
                "ENTER / A / START", m_Small);
            return;
        }

        if (m_ChapterMenu)
        {
            DrawChapterMenu(w, h);
            return;
        }

        DrawMode(new Rect(w * .085f, h * .61f, w * .395f, h * .16f), "FREE ROAM", false);
        DrawMode(new Rect(w * .52f, h * .61f, w * .395f, h * .16f), "INVASION\nMISSION 01", true);
        var chapters = new Rect(w * .085f, h * .80f, w * .395f, h * .075f);
        var europa = new Rect(w * .52f, h * .80f, w * .395f, h * .075f);
        if (MenuButton(europa, "EUROPA DIVE", m_Small, MenuCyan, m_EuropaSelected)) OpenEuropa();
        if (MenuButton(chapters, "PROGRESS", m_Small, MenuAmber)) OpenChapterMenu();
        var prison = new Rect(w * .085f, h * .888f, w * .83f, h * .067f);
        string prisonLabel = !FreeRoamSession.MissionTwoUnlocked ? "MISSION 02 · COMPLETE INVASION TO UNLOCK" :
            FreeRoamSession.MissionTwoComplete ? "REPLAY MISSION 02 · ORBITAL PRISON" : "MISSION 02 · ORBITAL PRISON";
        if (MenuButton(prison, prisonLabel, m_Small, MenuAmber)) LaunchOrbitalPrison();
        GUI.Label(new Rect(w * .08f, h * .949f, w * .84f, h * .05f),
            "← / → Mars modes · ↑ Europa · ↓ Progress · Enter / A Confirm · 2 / RB Mission 02", m_Small);
    }

    void DrawChapterMenu(float w, float h)
    {
        Fill(new Rect(0f, 0f, w, h), new Color(.008f, .021f, .034f, .93f));
        DrawMenuFrame(new Rect(w * .045f, h * .055f, w * .91f, h * .89f), 1f);
        GUI.Label(new Rect(w * .1f, h * .055f, w * .8f, h * .135f), "PROGRESS", m_Prompt);
        for (int i = 0; i < ProgressEntries; i++)
        {
            var row = new Rect(w * .18f, h * (.17f + .063f * i), w * .64f, h * .059f);
            string label = i < Chapters.Length ? Chapters[i].label : i == Chapters.Length
                ? FreeRoamSession.MissionTwoUnlocked
                    ? (FreeRoamSession.MissionTwoComplete ? "Replay Mission 02 · Orbital Prison" : "Mission 02 · Orbital Prison")
                    : "Mission 02 · Complete Invasion to unlock"
                : i == Chapters.Length + 1
                    ? FreeRoamSession.MissionThreeUnlocked
                        ? (FreeRoamSession.MissionThreeComplete || m_MoonCheckpoint ? "Replay Mission 03 · Ghosts of the Moon" : "Mission 03 · Ghosts of the Moon")
                        : "Mission 03 · Complete Mission 02 to unlock"
                    : "Dev Preview · Carrier private-room cutscene";
            if (MenuButton(row, label, m_Small, i < Chapters.Length ? MenuCyan : MenuAmber, i == m_ChapterIndex))
                StartChapter(i);
        }
        var back = new Rect(w * .33f, h * .82f, w * .34f, h * .064f);
        if (MenuButton(back, "Back", m_Small, MenuCyan)) m_ChapterMenu = false;
        GUI.Label(new Rect(w * .06f, h * .90f, w * .88f, h * .07f),
            "↑ / ↓ or D-pad to select   ·   Enter / A to start   ·   Esc / B to go back", m_Small);
    }

    void DrawCorridor(float width, float height, float elapsed)
    {
        float zoom = 1f + .045f * (.5f - .5f * Mathf.Cos(elapsed * .16f));
        float fade = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / .75f));
        var previous = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, fade);
        GUI.DrawTexture(new Rect(width * (1f - zoom) * .5f, height * (1f - zoom) * .5f,
            width * zoom, height * zoom), m_EndlessFloor, ScaleMode.ScaleAndCrop);
        GUI.color = previous;
        Fill(new Rect(0, 0, width, height), new Color(.006f, .015f, .042f, .40f));
        Fill(new Rect(0, height * .58f, width, height * .42f), new Color(.004f, .01f, .027f, .30f));
    }

    static Texture2D CreateMenuShade()
    {
        const int height = 128;
        var shade = new Texture2D(1, height, TextureFormat.RGBA32, false)
        {
            name = "Title screen gradient",
            hideFlags = HideFlags.DontSave,
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
        var pixels = new Color[height];
        for (int i = 0; i < height; i++)
        {
            float y = i / (height - 1f);
            float edge = Mathf.Pow(Mathf.Abs(y * 2f - 1f), 1.8f);
            pixels[i] = new Color(.008f, .019f, .032f, Mathf.Lerp(.18f, .88f, edge));
        }
        shade.SetPixels(pixels);
        shade.Apply(false, true);
        return shade;
    }

    void DrawMenuFrame(Rect rect, float alpha)
    {
        float arm = Mathf.Clamp(rect.width * .035f, 16f, 70f);
        Color color = new(MenuCyan.r, MenuCyan.g, MenuCyan.b, .47f * alpha);
        for (int corner = 0; corner < 4; corner++)
        {
            bool right = (corner & 1) != 0;
            bool bottom = (corner & 2) != 0;
            float x = right ? rect.xMax : rect.xMin;
            float y = bottom ? rect.yMax : rect.yMin;
            Fill(new Rect(right ? x - arm : x, y, arm, 1f), color);
            Fill(new Rect(x, bottom ? y - arm * .62f : y, 1f, arm * .62f), color);
        }
    }

    bool MenuButton(Rect rect, string label, GUIStyle style, Color accent, bool selected = false)
    {
        bool highlighted = selected || rect.Contains(Event.current.mousePosition);
        Color border = new(accent.r, accent.g, accent.b, highlighted ? .75f : .25f);
        Fill(rect, border);
        var panel = Rect.MinMaxRect(rect.xMin + 1f, rect.yMin + 1f, rect.xMax - 1f, rect.yMax - 1f);
        Color tint = Color.Lerp(new Color(.016f, .045f, .069f, .96f), accent, highlighted ? .16f : .045f);
        tint.a = .96f;
        Fill(panel, tint);
        if (highlighted)
            Fill(new Rect(rect.xMin, rect.yMin + rect.height * .22f, 3f, rect.height * .56f), accent);
        return GUI.Button(rect, label, style);
    }

    void DrawMode(Rect rect, string label, bool homecoming)
    {
        var accent = homecoming ? MenuAmber : MenuCyan;
        if (!MenuButton(rect, label, m_Prompt, accent, !m_EuropaSelected && m_Homecoming == homecoming)) return;
        m_Homecoming = homecoming;
        StartGame();
    }
}
