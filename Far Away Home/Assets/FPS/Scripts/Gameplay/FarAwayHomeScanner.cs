using System.Collections.Generic;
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

    /// <summary>Original exploration scanner. Hold Q to scan what the player is looking at.</summary>
    public sealed class FarAwayHomeScanner : MonoBehaviour
    {
        public Camera ViewCamera;
        public float ScanDistance = 75f;
        public KeyCode ScanKey = KeyCode.Q;
        public LayerMask ScanLayers = ~0;
        readonly HashSet<FarAwayHomeScanTarget> catalogued = new HashSet<FarAwayHomeScanTarget>();
        FarAwayHomeScanTarget target;
        float progress;
        string lastResult = "Aim at alien wildlife, plants or technology. Hold Q to scan.";
        float messageUntil;

        void Update()
        {
            if (ViewCamera == null) ViewCamera = Camera.main;
            if (ViewCamera == null) return;
            if (!Input.GetKey(ScanKey)) { target = null; progress = 0f; return; }

            Ray ray = new Ray(ViewCamera.transform.position, ViewCamera.transform.forward);
            FarAwayHomeScanTarget found = null;
            // Trigger volumes on flowers and wildlife are intentional scanner targets.
            // Sort by proximity so nearby vegetation is not hidden by distant terrain.
            RaycastHit[] hits = Physics.SphereCastAll(ray, .65f, ScanDistance, ScanLayers, QueryTriggerInteraction.Collide);
            float closest = float.MaxValue;
            foreach (RaycastHit hit in hits)
            {
                FarAwayHomeScanTarget candidate = hit.collider.GetComponentInParent<FarAwayHomeScanTarget>();
                if (candidate != null && hit.distance < closest)
                {
                    closest = hit.distance;
                    found = candidate;
                }
            }

            if (found != target) { target = found; progress = 0f; }
            if (target == null) { lastResult = "No scannable subject in sight."; messageUntil = Time.time + .3f; return; }
            if (catalogued.Contains(target))
            {
                lastResult = target.Subject + " — already catalogued. " + target.Description;
                messageUntil = Time.time + 1f;
                return;
            }
            progress += Time.deltaTime / Mathf.Max(.2f, target.ScanSeconds);
            if (progress < 1f) return;
            catalogued.Add(target);
            lastResult = target.Subject + " [" + target.Classification + "] — " + target.Description;
            messageUntil = Time.time + 9f;
            progress = 0f;
        }

        void OnGUI()
        {
            if (ViewCamera == null) return;
            bool scanning = Input.GetKey(ScanKey);
            if (!scanning && Time.time > messageUntil) return;
            float width = Mathf.Min(440f, Screen.width * .48f);
            Rect panel = new Rect(16f, Screen.height * .27f, width, 96f);
            GUI.Box(panel, "EXPLORATION VISOR  |  " + catalogued.Count + " SCANS");
            string description = target != null && scanning
                ? target.Subject + "\n" + target.Classification + "\nScan " + Mathf.RoundToInt(progress * 100f) + "%"
                : lastResult;
            GUI.Label(new Rect(panel.x + 12f, panel.y + 24f, panel.width - 24f, 66f), description);
        }
    }
}
