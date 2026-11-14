using UnityEngine;

/// <summary>Animated, decorative nightclub laser lines. Does not affect physics or gameplay.</summary>
public sealed class FAHDiscoLaserShow : MonoBehaviour
{
    [Header("Laser show")]
    public bool ShowEnabled = true;
    [Range(0.1f, 3f)] public float Speed = 0.75f;
    [Range(0.1f, 2f)] public float Spread = 1f;
    [Range(0f, 3f)] public float Brightness = 1f;
    [Range(0.01f, 0.12f)] public float BeamWidth = 0.035f;

    [Header("Stage geometry")]
    public float FloorHalfWidth = 10f;
    public float FloorHalfDepth = 9f;
    public float StageDepth = 6.4f;
    public float ProjectorHeight = 4.6f;

    LineRenderer[] beams;
    Color[] baseColors;
    int[] banks;
    int[] indexes;
    int[] counts;

    void Awake() { Cache(); }

    void OnEnable() { Cache(); }

    void Cache()
    {
        var all = GetComponentsInChildren<FAHDiscoLaserBeam>(true);
        beams = new LineRenderer[all.Length];
        baseColors = new Color[all.Length];
        banks = new int[all.Length];
        indexes = new int[all.Length];
        counts = new int[all.Length];
        for (int i = 0; i < all.Length; i++)
        {
            beams[i] = all[i].GetComponent<LineRenderer>();
            baseColors[i] = all[i].BeamColor;
            banks[i] = all[i].Bank;
            indexes[i] = all[i].Index;
            counts[i] = Mathf.Max(1, all[i].Count);
        }
    }

    void Update()
    {
        if (beams == null || beams.Length == 0) Cache();
        float time = Time.time * Speed;
        for (int i = 0; i < beams.Length; i++)
        {
            var line = beams[i];
            if (!line) continue;
            line.enabled = ShowEnabled && Brightness > 0f;
            if (!line.enabled) continue;
            int bank = banks[i];
            float normalized = counts[i] <= 1 ? 0f : indexes[i] / (float)(counts[i] - 1) * 2f - 1f;
            bool main = bank < 2;
            float originX = bank == 0 ? -5f : bank == 1 ? 5f : bank == 2 ? -5.5f : 5.5f;
            Vector3 origin = new Vector3(originX, ProjectorHeight, StageDepth);
            float wave = Mathf.Sin(time * (main ? .92f : .67f) + bank * 1.8f);
            float fan = normalized * Spread * (main ? 4.2f : 6f);
            float endX = Mathf.Clamp(originX * -.32f + fan + wave * (main ? 3f : 4f),
                -FloorHalfWidth + 1.2f, FloorHalfWidth - 1.2f);
            float endZ = Mathf.Clamp(-2.3f + Mathf.Cos(time * .57f + bank) * 1.6f
                + normalized * (main ? 1.2f : 2.8f), -FloorHalfDepth + 1.5f, FloorHalfDepth - 1.5f);
            // Aim over dancers rather than directly into the player's eye line.
            float endY = main ? 2.1f + .65f * Mathf.Sin(time * .8f + normalized * 2f) : 3.2f;
            line.SetPosition(0, origin);
            line.SetPosition(1, new Vector3(endX, endY, endZ));
            line.startWidth = BeamWidth * (main ? 1f : .72f);
            line.endWidth = BeamWidth * (main ? .7f : .5f);
            float pulse = .7f + .3f * (.5f + .5f * Mathf.Sin(time * 1.9f + i * .38f));
            Color c = baseColors[i] * (Brightness * pulse);
            c.a = Mathf.Clamp01(baseColors[i].a * Brightness);
            line.startColor = c;
            line.endColor = c;
        }
    }
}

/// <summary>Serialized metadata for a single laser ray.</summary>
[RequireComponent(typeof(LineRenderer))]
public sealed class FAHDiscoLaserBeam : MonoBehaviour
{
    public int Bank;
    public int Index;
    public int Count;
    public Color BeamColor = Color.cyan;
}
