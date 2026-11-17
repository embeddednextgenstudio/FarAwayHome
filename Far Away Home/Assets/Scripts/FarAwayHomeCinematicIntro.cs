using System.Collections;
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
    public bool AllowSkip = true;

    [Header("Optional recorded flythrough behind title and Press Start")]
    public VideoClip FlythroughVideo;
    VideoPlayer m_Video;
    Texture2D m_White;
    GUIStyle m_Title, m_Subtitle, m_Prompt, m_Small;
    float m_Elapsed;
    bool m_Menu;
    bool m_Loading;

    void Awake()
    {
        m_White = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        m_White.SetPixel(0, 0, Color.white);
        m_White.Apply();
        m_White.hideFlags = HideFlags.DontSave;
        m_Elapsed = 0f;
        if (FlythroughVideo != null)
        {
            m_Video = gameObject.AddComponent<VideoPlayer>();
            m_Video.playOnAwake = false;
            m_Video.isLooping = true;
            m_Video.renderMode = VideoRenderMode.APIOnly;
            m_Video.audioOutputMode = VideoAudioOutputMode.None;
            m_Video.clip = FlythroughVideo;
            m_Video.Play();
        }
    }

    void OnDestroy()
    {
        if (m_White != null) Destroy(m_White);
    }

    void Update()
    {
        m_Elapsed += Time.unscaledDeltaTime;
        float introEnd = FirstLogoSeconds + SecondLogoSeconds + TitleRevealSeconds;
        if (m_Elapsed >= introEnd) m_Menu = true;
        var keyboard = Keyboard.current;
        var pad = Gamepad.current;
        bool confirm = (keyboard != null && (keyboard.enterKey.wasPressedThisFrame ||
            keyboard.numpadEnterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame)) ||
            (pad != null && (pad.buttonSouth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame));
        if (!confirm) return;
        if (!m_Menu)
        {
            if (AllowSkip) { m_Elapsed = introEnd; m_Menu = true; }
        }
        else StartGame(true);
    }

    void StartGame(bool campaign)
    {
        if (m_Loading) return;
        if (!Application.CanStreamedLevelBeLoaded(StartScene))
        {
            Debug.LogError("Far Away Home intro: scene '" + StartScene + "' is not in Build Settings.");
            return;
        }
        PenalColonyCampaign.Selected = campaign;
        m_Loading = true;
        StartCoroutine(LoadFreeRoam());
    }

    IEnumerator LoadFreeRoam()
    {
        // Give the menu a frame to display loading feedback before the scene activates.
        yield return null;
        SceneManager.LoadScene(StartScene);
    }

    void EnsureStyles()
    {
        if (m_Title != null) return;
        m_Title = Style(72, FontStyle.Bold, Color.white);
        m_Subtitle = Style(22, FontStyle.Normal, new Color(.47f, .88f, 1f));
        m_Prompt = Style(26, FontStyle.Bold, Color.white);
        m_Small = Style(15, FontStyle.Normal, new Color(.65f, .83f, .95f));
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
        EnsureStyles();
        float w = Screen.width, h = Screen.height;
        Fill(new Rect(0, 0, w, h), new Color(.006f, .018f, .044f));
        if (m_Video != null && m_Video.texture != null)
        {
            GUI.DrawTexture(new Rect(0, 0, w, h), m_Video.texture, ScaleMode.ScaleAndCrop);
            Fill(new Rect(0, 0, w, h), new Color(0f, .015f, .04f, .44f));
        }
        // Subtle deterministic star field and cyan horizon; no shaders, assets or particles required.
        for (int i = 0; i < 85; i++)
        {
            float x = Mathf.Repeat(i * 191.17f + 37f, w);
            float y = Mathf.Repeat(i * 83.31f + 17f, h);
            float a = .15f + .32f * (.5f + .5f * Mathf.Sin(Time.unscaledTime * .7f + i));
            Fill(new Rect(x, y, i % 9 == 0 ? 2f : 1f, i % 9 == 0 ? 2f : 1f), new Color(.5f, .85f, 1f, a));
        }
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
        float titleAlpha = Mathf.Clamp01(t / Mathf.Max(.1f, TitleRevealSeconds));
        Color old = GUI.color;
        GUI.color = new Color(1, 1, 1, titleAlpha);
        m_Title.fontSize = Mathf.RoundToInt(Mathf.Clamp(w * .058f, 30f, 92f));
        GUI.Label(new Rect(w * .07f, h * .26f, w * .86f, h * .20f), "FAR AWAY HOME", m_Title);
        GUI.Label(new Rect(w * .1f, h * .45f, w * .8f, h * .07f), "MARS COLONY  ·  OPEN WORLD", m_Subtitle);
        GUI.color = old;
        if (!m_Menu) return;

        float pulse = .7f + .3f * Mathf.Sin(Time.unscaledTime * 2.7f);
        Fill(new Rect(w * .34f, h * .64f, w * .32f, h * .085f), new Color(.02f, .19f, .29f, .78f));
        Fill(new Rect(w * .34f, h * .64f, w * .32f, 2f), new Color(.2f, .9f, 1f, pulse));
        GUI.color = new Color(1f, 1f, 1f, pulse);
        var start = new Rect(w * .34f, h * .64f, w * .32f, h * .085f);
        if (m_Loading)
            GUI.Label(start, "LOADING MARS", m_Prompt);
        else
        {
            string campaignLabel = PenalColonyCampaign.HasCheckpoint ? "CONTINUE CAMPAIGN" : "START CAMPAIGN";
            if (GUI.Button(start, campaignLabel, m_Prompt)) StartGame(true);
            var freeRoam = new Rect(start.x, start.yMax + 5, start.width, start.height);
            if (GUI.Button(freeRoam, "FREE ROAM", m_Prompt)) StartGame(false);
        }
        GUI.color = Color.white;
        if (!m_Loading)
            GUI.Label(new Rect(w * .1f, h * .83f, w * .8f, h * .06f), "ENTER / SPACE / CONTROLLER A  ·  CAMPAIGN", m_Small);
    }
}
