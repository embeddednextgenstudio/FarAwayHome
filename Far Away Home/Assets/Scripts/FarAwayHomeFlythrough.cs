using UnityEngine;

/// <summary>Preview/record a cinematic flythrough of the actual ship. Disabled until manually activated.</summary>
[DisallowMultipleComponent]
public sealed class FarAwayHomeFlythrough : MonoBehaviour
{
    public Transform[] Waypoints;
    [Min(1f)] public float Duration = 22f;
    public bool PlayOnEnable = true;
    public bool Loop;
    public bool HideOtherCameras = true;
    public bool FreezeGameTime;
    Camera m_Camera;
    Camera[] m_Others;
    bool[] m_OtherStates;
    float m_Elapsed;
    float m_PreviousTimeScale;
    bool m_Running;

    void OnEnable()
    {
        m_Camera = GetComponent<Camera>();
        if (PlayOnEnable) Begin();
    }

    public void Begin()
    {
        if (Waypoints == null || Waypoints.Length < 2)
        {
            Debug.LogWarning("Flythrough needs at least two waypoints.", this);
            return;
        }
        m_Elapsed = 0f;
        m_Running = true;
        if (HideOtherCameras)
        {
            m_Others = FindObjectsOfType<Camera>();
            m_OtherStates = new bool[m_Others.Length];
            for (int i = 0; i < m_Others.Length; i++)
            {
                m_OtherStates[i] = m_Others[i].enabled;
                if (m_Others[i] != m_Camera) m_Others[i].enabled = false;
            }
        }
        if (FreezeGameTime)
        {
            m_PreviousTimeScale = Time.timeScale;
            Time.timeScale = 0f;
        }
    }

    void Update()
    {
        if (!m_Running) return;
        m_Elapsed += Time.unscaledDeltaTime;
        float progress = Mathf.Clamp01(m_Elapsed / Mathf.Max(1f, Duration));
        float segment = progress * (Waypoints.Length - 1);
        int index = Mathf.Min(Mathf.FloorToInt(segment), Waypoints.Length - 2);
        float t = Mathf.SmoothStep(0f, 1f, segment - index);
        Transform a = Waypoints[index], b = Waypoints[index + 1];
        if (a != null && b != null)
        {
            transform.position = Vector3.Lerp(a.position, b.position, t);
            transform.rotation = Quaternion.Slerp(a.rotation, b.rotation, t);
        }
        if (progress >= 1f)
        {
            if (Loop) m_Elapsed = 0f;
            else End();
        }
    }

    public void End()
    {
        m_Running = false;
        if (m_Others != null)
            for (int i = 0; i < m_Others.Length; i++)
                if (m_Others[i] != null && m_Others[i] != m_Camera)
                    m_Others[i].enabled = m_OtherStates[i];
        m_Others = null;
        if (FreezeGameTime) Time.timeScale = m_PreviousTimeScale;
        if (m_Camera != null) m_Camera.enabled = false;
    }

    void OnDisable()
    {
        if (m_Running) End();
    }
}
