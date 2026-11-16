using UnityEngine;

/// <summary>Non-invasive Play Mode test checklist overlay.</summary>
public sealed class FAHTestLabInstructions : MonoBehaviour
{
    void OnGUI()
    {
        if (FarAwayHome.Gameplay.PhotoMode.IsActive) return;
        GUI.Box(new Rect(12, 12, 480, 91), "FAR AWAY HOME - GAMEPLAY TEST LAB");
        GUI.Label(new Rect(24, 39, 460, 22), "Arquivo: [G] Follow / Stay    [H] Come");
        GUI.Label(new Rect(24, 61, 460, 22), "Walk to the flamethrower pickup; hold Fire to test flame.");
        GUI.Label(new Rect(24, 82, 460, 22), "Check Unity Console for errors and warnings.");
    }
}
