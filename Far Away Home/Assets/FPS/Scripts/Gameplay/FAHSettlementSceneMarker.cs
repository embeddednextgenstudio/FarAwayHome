using UnityEngine;

/// <summary>Editor-only gizmo label for prototype settlements; no runtime behavior.</summary>
public sealed class FAHSettlementSceneMarker : MonoBehaviour
{
    public string LocationName = "Settlement";

#if UNITY_EDITOR
    void OnDrawGizmos()
    {
        UnityEditor.Handles.color = Color.cyan;
        UnityEditor.Handles.Label(transform.position, LocationName);
        Gizmos.color = new Color(.1f,.8f,1f,.65f);
        Gizmos.DrawWireSphere(transform.position, 2f);
    }
#endif
}
