using UnityEngine;

/// <summary>Animates a visible decorative beam around the nightclub dance floor.</summary>
public sealed class FAHClubVisibleBeamMotion : MonoBehaviour
{
    public Transform ClubRoot;
    public float Speed = 1f;
    public float Phase;
    public float Radius = 4f;
    public float IntensityPulse = .3f;
    public Vector3 AimCenter = Vector3.zero;
    Renderer beamRenderer;
    Color initialColor;

    void Awake()
    {
        beamRenderer = GetComponentInChildren<Renderer>();
        if (beamRenderer && beamRenderer.material.HasProperty("_BaseColor"))
            initialColor = beamRenderer.material.GetColor("_BaseColor");
        else if (beamRenderer && beamRenderer.material.HasProperty("_Color"))
            initialColor = beamRenderer.material.color;
        else initialColor = Color.white;
    }

    void Update()
    {
        if (!ClubRoot) return;
        float t = Time.time * Mathf.Max(.05f, Speed) + Phase;
        Vector3 localTarget = AimCenter + new Vector3(Mathf.Sin(t) * Radius, .05f,
            Mathf.Cos(t * .77f) * Radius);
        Vector3 direction = ClubRoot.TransformPoint(localTarget) - transform.position;
        if (direction.sqrMagnitude > .001f)
            transform.rotation = Quaternion.LookRotation(direction);
        if (beamRenderer)
        {
            float pulse = 1f - IntensityPulse + IntensityPulse * (.5f + .5f * Mathf.Sin(t * 2.7f));
            var mat = beamRenderer.material;
            Color c = new Color(initialColor.r,initialColor.g,initialColor.b,initialColor.a*pulse);
            if(mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor",c);
            if(mat.HasProperty("_Color")) mat.SetColor("_Color",c);
        }
    }
}
