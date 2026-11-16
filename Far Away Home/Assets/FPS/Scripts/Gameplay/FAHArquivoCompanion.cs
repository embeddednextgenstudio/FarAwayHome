using UnityEngine;
using Unity.FPS.Gameplay;

/// <summary>Test-stage Arquivo companion. Uses no NavMesh or external packages.</summary>
public sealed class FAHArquivoCompanion : MonoBehaviour
{
    public Transform Player;
    public Transform Visual;
    public float FollowDistance = 3.5f;
    public float MinimumCameraDistance = 2.5f;
    public float MaximumVisualHeight = 0.85f;
    public float MoveSpeed = 3.6f;
    public float TurnSpeed = 8f;
    public float ScanRadius = 12f;
    public LayerMask ObstacleMask = ~0;
    public KeyCode ToggleFollowKey = KeyCode.G;
    public KeyCode ComeKey = KeyCode.H;
    public bool Follow = true;
    public bool EnableDebugMessages = true;

    Vector3 m_VisualStart;
    float m_NextScan;
    float m_NextSound;
    AudioSource m_Audio;
    bool m_Moving;
    bool m_Alert;
    float m_BaseY;
    Renderer[] m_Renderers;
    Camera m_PlayerCamera;

    void Awake()
    {
        if (!Player)
        {
            var player = FindFirstObjectByType<PlayerCharacterController>();
            if (player) Player = player.transform;
        }
        m_Audio = gameObject.AddComponent<AudioSource>();
        m_Audio.spatialBlend = 1f;
        m_Audio.playOnAwake = false;
        m_Audio.volume = .2f;
        m_BaseY = transform.position.y;
        if (Visual) m_VisualStart = Visual.localPosition;
        m_Renderers = GetComponentsInChildren<Renderer>(true);
        m_PlayerCamera = Player ? Player.GetComponentInChildren<Camera>() : null;
        MakeVisualSafe();
    }

    void Update()
    {
        if (Input.GetKeyDown(ToggleFollowKey))
        {
            Follow = !Follow;
            Chirp(Follow ? 740f : 420f);
            if (EnableDebugMessages) Debug.Log("Arquivo: " + (Follow ? "FOLLOW" : "STAY"));
        }
        if (Input.GetKeyDown(ComeKey))
        {
            Follow = true;
            Chirp(900f);
            if (EnableDebugMessages) Debug.Log("Arquivo: COME");
        }
        if (!Player) return;
        Vector3 cameraPosition = m_PlayerCamera ? m_PlayerCamera.transform.position : Player.position + Vector3.up * 1.6f;
        Vector3 away = transform.position - cameraPosition;
        away.y = 0f;
        float cameraDistance = away.magnitude;
        if (cameraDistance < MinimumCameraDistance)
        {
            Vector3 safeDirection = cameraDistance > .01f ? away.normalized : -Player.forward;
            safeDirection.y = 0f;
            if (safeDirection.sqrMagnitude < .01f) safeDirection = Vector3.back;
            transform.position += safeDirection.normalized * (MinimumCameraDistance - cameraDistance);
        }
        Vector3 delta = Player.position - transform.position;
        delta.y = 0f;
        float distance = delta.magnitude;
        m_Moving = Follow && distance > Mathf.Max(FollowDistance, MinimumCameraDistance + .5f);
        if (m_Moving)
        {
            Vector3 direction = delta.normalized;
            Vector3 origin = transform.position + Vector3.up * .55f;
            RaycastHit hit;
            if (Physics.SphereCast(origin, .3f, direction, out hit, 1.4f, ObstacleMask, QueryTriggerInteraction.Ignore)
                && !hit.transform.IsChildOf(Player) && !hit.transform.IsChildOf(transform))
            {
                Vector3 side = Vector3.Cross(Vector3.up, direction);
                Vector3 candidate = Vector3.ProjectOnPlane(direction + side * 1.7f, Vector3.up).normalized;
                if (Physics.Raycast(origin, candidate, 1.2f, ObstacleMask, QueryTriggerInteraction.Ignore))
                    candidate = Vector3.ProjectOnPlane(direction - side * 1.7f, Vector3.up).normalized;
                direction = candidate;
            }
            transform.position += direction * Mathf.Min(MoveSpeed * Time.deltaTime, distance - Mathf.Max(FollowDistance, MinimumCameraDistance + .5f));
            if (direction.sqrMagnitude > .01f)
                transform.rotation = Quaternion.Slerp(transform.rotation,
                    Quaternion.LookRotation(direction), TurnSpeed * Time.deltaTime);
        }
        // Placeholder body bob only; leg animation requires inspecting the imported FBX rig.
        if (Visual) Visual.localPosition = m_VisualStart +
            Vector3.up * (m_Moving ? Mathf.Abs(Mathf.Sin(Time.time * 9f)) * .025f : Mathf.Sin(Time.time * 1.8f) * .006f);
        if (Time.time >= m_NextScan)
        {
            m_NextScan = Time.time + .65f;
            bool found = false;
            foreach (var target in FindObjectsByType<Unity.FPS.Game.Damageable>(FindObjectsSortMode.None))
            {
                if (!target || target.transform.IsChildOf(transform) || target.transform.IsChildOf(Player)) continue;
                if ((target.transform.position - transform.position).sqrMagnitude <= ScanRadius * ScanRadius)
                { found = true; break; }
            }
            if (found && !m_Alert)
            {
                Chirp(1100f);
                if (EnableDebugMessages) Debug.Log("Arquivo: nearby damageable detected");
            }
            m_Alert = found;
        }
    }

    void MakeVisualSafe()
    {
        if (!Visual) return;
        foreach (var t in Visual.GetComponentsInChildren<Transform>(true))
            t.gameObject.layer = 2;
        foreach (var collider in Visual.GetComponentsInChildren<Collider>(true))
            collider.enabled = false;
        foreach (var rb in Visual.GetComponentsInChildren<Rigidbody>(true))
        {
            rb.isKinematic = true;
            rb.detectCollisions = false;
        }
        var renderers = Visual.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0) return;
        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
        if (bounds.size.y > MaximumVisualHeight && bounds.size.y > .0001f)
            Visual.localScale *= MaximumVisualHeight / bounds.size.y;
    }

    void Chirp(float frequency)
    {
        if (Time.time < m_NextSound) return;
        m_NextSound = Time.time + .3f;
        const int rate = 22050;
        int count = rate / 8;
        float[] samples = new float[count];
        for (int i = 0; i < count; i++)
        {
            float t = (float)i / rate;
            float envelope = Mathf.Sin(Mathf.PI * i / count);
            samples[i] = Mathf.Sin(2f * Mathf.PI * (frequency * t + 350f * t * t)) * envelope * .22f;
        }
        var clip = AudioClip.Create("Arquivo Test Chirp", count, 1, rate, false);
        clip.SetData(samples, 0);
        m_Audio.PlayOneShot(clip);
        Destroy(clip, 1f);
    }

    void OnGUI()
    {
        if (FarAwayHome.Gameplay.PhotoMode.IsActive) return;
        if (!Player) return;
        GUI.Label(new Rect(16, 110, 450, 25),
            "ARQUIVO: " + (Follow ? (m_Moving ? "FOLLOWING" : "WAITING NEARBY") : "STAY") +
            (m_Alert ? "  |  THREAT DETECTED" : "") + "   [G] Follow/Stay  [H] Come");
    }
}
