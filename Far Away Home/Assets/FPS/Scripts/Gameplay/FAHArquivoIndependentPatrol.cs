using UnityEngine;

/// <summary>Standalone, non-physical patrol for the original procedural Arquivo NPC.</summary>
[DisallowMultipleComponent]
public sealed class FAHArquivoIndependentPatrol : MonoBehaviour
{
    public float PatrolRadius = 3f;
    public float WalkSpeed = 0.8f;
    public float TurnSpeed = 130f;
    public float WaitMin = 1.5f;
    public float WaitMax = 4f;
    public float ArrivalDistance = .35f;
    public bool PatrolEnabled = true;
    public bool AnimateLegs = true;
    public bool ServoSounds = true;

    Vector3 m_Home;
    Vector3 m_Target;
    float m_WaitUntil;
    float m_NextChirp;
    bool m_Walking;
    Transform[] m_Legs;
    Quaternion[] m_LegRest;
    Transform m_Visual;
    AudioSource m_Audio;

    void Awake()
    {
        m_Home = transform.position;
        m_Visual = transform.Find("Arquivo NPC Visual - Original");
        m_Audio = GetComponent<AudioSource>();
        if (!m_Audio)
            m_Audio = gameObject.AddComponent<AudioSource>();
        m_Audio.playOnAwake = false;
        m_Audio.spatialBlend = 1f;
        m_Audio.volume = .08f;
        m_Audio.maxDistance = 9f;
        if (m_Visual)
        {
            var legs = new System.Collections.Generic.List<Transform>();
            foreach (var t in m_Visual.GetComponentsInChildren<Transform>(true))
                if (t.name.EndsWith("upper leg")) legs.Add(t);
            m_Legs = legs.ToArray();
            m_LegRest = new Quaternion[m_Legs.Length];
            for (int i = 0; i < m_Legs.Length; i++) m_LegRest[i] = m_Legs[i].localRotation;
        }
        else
        {
            m_Legs = new Transform[0];
            m_LegRest = new Quaternion[0];
            Debug.LogWarning("Arquivo NPC: original visual not found. Patrol will still work.", this);
        }
        ChooseNextTarget();
    }

    void Update()
    {
        m_Walking = false;
        if (PatrolEnabled && Time.time >= m_WaitUntil)
        {
            Vector3 offset = m_Target - transform.position;
            offset.y = 0f;
            if (offset.magnitude <= ArrivalDistance)
            {
                m_WaitUntil = Time.time + Random.Range(WaitMin, WaitMax);
                ChooseNextTarget();
            }
            else
            {
                // Rotate first; avoid sudden sideways movement.
                Quaternion targetRotation = Quaternion.LookRotation(offset.normalized, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRotation, TurnSpeed * Time.deltaTime);
                if (Vector3.Angle(transform.forward, offset) < 28f)
                {
                    Vector3 step = transform.forward * Mathf.Min(WalkSpeed * Time.deltaTime, offset.magnitude);
                    Vector3 candidate = transform.position + step;
                    // Keep the NPC near its starting height and avoid walking into walls.
                    RaycastHit wall;
                    if (Physics.SphereCast(transform.position + Vector3.up * .32f, .24f,
                        transform.forward, out wall, .5f, Physics.DefaultRaycastLayers,
                        QueryTriggerInteraction.Ignore))
                    {
                        m_WaitUntil = Time.time + Random.Range(WaitMin, WaitMax);
                        ChooseNextTarget();
                    }
                    else
                    {
                        transform.position = new Vector3(candidate.x, m_Home.y, candidate.z);
                        m_Walking = true;
                    }
                }
            }
        }
        if (AnimateLegs)
        {
            for (int i = 0; i < m_Legs.Length; i++)
            {
                if (!m_Legs[i]) continue;
                float phase = (i % 2 == 0 ? 0f : Mathf.PI);
                float angle = m_Walking ? Mathf.Sin(Time.time * 7f + phase) * 13f : 0f;
                m_Legs[i].localRotation = m_LegRest[i] * Quaternion.Euler(angle, 0f, 0f);
            }
        }
        if (ServoSounds && m_Walking && Time.time >= m_NextChirp)
        {
            m_NextChirp = Time.time + 1.1f;
            Chirp();
        }
    }

    void ChooseNextTarget()
    {
        Vector2 circle = Random.insideUnitCircle * Mathf.Max(.5f, PatrolRadius);
        m_Target = m_Home + new Vector3(circle.x, 0f, circle.y);
    }

    void Chirp()
    {
        const int rate = 16000;
        const int length = 1100;
        float[] data = new float[length];
        for (int i = 0; i < length; i++)
        {
            float t = (float)i / rate;
            float env = 1f - (float)i / length;
            data[i] = Mathf.Sin(2f * Mathf.PI * (230f * t + 600f * t * t)) * env * .14f;
        }
        var clip = AudioClip.Create("Arquivo Servo Chirp", length, 1, rate, false);
        clip.SetData(data, 0);
        m_Audio.PlayOneShot(clip);
        Destroy(clip, .4f);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(Application.isPlaying ? m_Home : transform.position, PatrolRadius);
    }
}
