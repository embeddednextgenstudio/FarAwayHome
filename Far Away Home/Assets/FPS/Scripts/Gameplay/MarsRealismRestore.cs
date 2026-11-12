using UnityEngine;

/// <summary>Editor-created original material references for reversible Mars visuals.</summary>
[DisallowMultipleComponent]
public sealed class MarsRealismRestore : MonoBehaviour
{
    public bool Captured;
    public MeshRenderer TerrainRenderer;
    public Material PreviousTerrain;
    public MeshRenderer FloorRenderer;
    public Material PreviousFloor;
    public Material PreviousSky;
}
