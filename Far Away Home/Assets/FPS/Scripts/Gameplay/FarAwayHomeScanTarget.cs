using UnityEngine;

namespace FarAwayHome.Gameplay
{
    public sealed class FarAwayHomeScanTarget : MonoBehaviour
    {
        public string Subject = "Unknown Anomaly";
        [TextArea(2, 5)] public string Description = "No research data available.";
        public string Classification = "Unclassified";
        public float ScanSeconds = 1.6f;
    }
}
