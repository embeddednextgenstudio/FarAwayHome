using UnityEngine;

/// <summary>Serialized metadata for one nightclub laser ray.</summary>
[RequireComponent(typeof(LineRenderer))]
public sealed class FAHDiscoLaserBeam : MonoBehaviour
{
    public int Bank;
    public int Index;
    public int Count;
    public Color BeamColor = Color.cyan;
}
