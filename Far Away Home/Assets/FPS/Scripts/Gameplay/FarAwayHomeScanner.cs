using System;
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

    /// <summary>Original exploration visor: V toggles visor, Q scans, controller Y toggles and X scans.</summary>
    public sealed class FarAwayHomeScanner : MonoBehaviour
    {
        public Camera ViewCamera;
        public float ScanDistance = 85f;
        public KeyCode ScanKey = KeyCode.Q;
        public KeyCode ToggleVisorKey = KeyCode.V;
        public KeyCode ControllerToggleKey = KeyCode.JoystickButton3;
        public KeyCode ControllerScanKey = KeyCode.JoystickButton2;
        public LayerMask ScanLayers = ~0;

        public float ScanProgress => Mathf.Clamp01(progress);
        public int ScanCount => catalogued.Count;

        readonly HashSet<UnityEngine.Object> catalogued = new HashSet<UnityEngine.Object>();
        FarAwayHomeScanTarget target;
        UnityEngine.Object currentIdentity;
        string currentName;
        string currentClass;
        string currentDescription;
        float progress;
        bool visorActive;
        string lastResult = "Aim at a subject and hold Q / Xbox X to scan.";
        float messageUntil;

        static bool MenuHasFocus => FieldTerminal.CapturesInput || Cursor.lockState != CursorLockMode.Locked;

        void Update()
        {
            if (MenuHasFocus)
            {
                progress = 0f;
                currentIdentity = null;
                return;
            }

            if (Input.GetKeyDown(ToggleVisorKey) || Input.GetKeyDown(ControllerToggleKey))
                visorActive = !visorActive;

            // Camera.main may switch when entering/exiting the Assault Mech.
            Camera main = Camera.main;
            if (main != null && main.isActiveAndEnabled) ViewCamera = main;
            if (ViewCamera == null || !ViewCamera.isActiveAndEnabled) return;

            bool scanning = Input.GetKey(ScanKey) || Input.GetKey(ControllerScanKey);
            if (!visorActive && !scanning)
            {
                progress = 0f;
                currentIdentity = null;
                return;
            }

            FarAwayHomeScanTarget found = null;
            UnityEngine.Object identity = null;
            string subject = null, classification = null, description = null;
            Ray ray = new Ray(ViewCamera.transform.position, ViewCamera.transform.forward);
            RaycastHit[] hits = Physics.SphereCastAll(ray, .5f, ScanDistance,
                ScanLayers, QueryTriggerInteraction.Collide);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            foreach (RaycastHit hit in hits)
            {
                if (hit.collider == null || hit.collider.transform.IsChildOf(transform)) continue;
                // Ignore triggers without a registered scan target.
                FarAwayHomeScanTarget candidate = hit.collider.GetComponentInParent<FarAwayHomeScanTarget>();
                if (candidate == null && hit.collider.isTrigger) continue;
                if (candidate != null)
                {
                    found = candidate;
                    identity = candidate;
                    subject = candidate.Subject;
                    classification = candidate.Classification;
                    description = candidate.Description;
                    break;
                }

                // Generic fallback: scan any visible collider, including characters,
                // machines, rocks and terrain. Named targets override this with authored lore.
                Transform root = hit.collider.transform;
                while (root.parent != null && root.parent != transform &&
                       root.parent.GetComponent<FarAwayHomeScanTarget>() == null &&
                       root.parent.GetComponent<Animator>() == null &&
                       root.parent.GetComponent<CharacterController>() == null &&
                       root.parent.name != "FAH Alien Ecosystem")
                {
                    if (root.parent.GetComponent<Renderer>() == null &&
                        root.parent.GetComponent<Collider>() == null) break;
                    root = root.parent;
                }
                Animator character = hit.collider.GetComponentInParent<Animator>();
                if (character != null && !character.transform.IsChildOf(transform))
                    root = character.transform;

                identity = root.gameObject;
                subject = root.name.Replace("(Clone)", "").Trim();
                string lower = subject.ToLowerInvariant();
                if (character != null || lower.Contains("human") || lower.Contains("soldier") ||
                    lower.Contains("asuna") || lower.Contains("npc") || lower.Contains("companion"))
                {
                    classification = "LIFEFORM / PERSONNEL";
                    description = "Humanoid lifeform detected. Biological and affiliation details require further field research.";
                }
                else if (lower.Contains("plant") || lower.Contains("flower") || lower.Contains("frond") ||
                         lower.Contains("vegetation") || lower.Contains("tree"))
                {
                    classification = "XENOBOTANY";
                    description = "Plant-like specimen. Observe its structure, habitat and potential bioluminescence.";
                }
                else if (lower.Contains("bird") || lower.Contains("bee") || lower.Contains("wildlife") ||
                         lower.Contains("alien") || lower.Contains("creature"))
                {
                    classification = "XENOFAUNA";
                    description = "Unidentified organism. Behavioral and environmental adaptation data pending.";
                }
                else if (lower.Contains("mars") || lower.Contains("terrain") || lower.Contains("planet") ||
                         lower.Contains("rock"))
                {
                    classification = "PLANETARY GEOLOGY";
                    description = "Surface geological sample. Detailed mineral composition is not yet available.";
                }
                else
                {
                    classification = "TECHNOLOGY / ENVIRONMENT";
                    description = "Environmental object detected. Detailed technical records are not yet available.";
                }
                break;
            }

            if (identity != currentIdentity) { currentIdentity = identity; progress = 0f; }
            target = found;
            currentName = subject;
            currentClass = classification;
            currentDescription = description;

            if (!scanning) return;
            if (identity == null)
            {
                lastResult = "NO TARGET — aim at a visible object or creature.";
                messageUntil = Time.time + .3f;
                return;
            }
            if (catalogued.Contains(identity))
            {
                lastResult = subject + " [" + classification + "] — " + description;
                messageUntil = Time.time + 2f;
                return;
            }
            progress += Time.deltaTime / Mathf.Max(.2f, target != null ? target.ScanSeconds : 1.5f);
            if (progress < 1f) return;
            catalogued.Add(identity);
            lastResult = subject + " [" + classification + "] — " + description;
            messageUntil = Time.time + 10f;
            progress = 0f;
        }

        void OnGUI()
        {
            if (MenuHasFocus || PhotoMode.IsActive) return;
            bool scanning = Input.GetKey(ScanKey) || Input.GetKey(ControllerScanKey);
            if (!visorActive && !scanning && Time.time > messageUntil) return;
            float width = Mathf.Min(510f, Screen.width * .56f);
            float height = 156f;
            Rect panel = new Rect(16f, Screen.height * .25f, width, height);
            GUI.Box(panel, "EXPLORATION VISOR   |   " + catalogued.Count + " CATALOGUED");
            GUIStyle title = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, fontSize = 15 };
            title.normal.textColor = new Color(.35f, .95f, 1f);
            GUIStyle body = new GUIStyle(GUI.skin.label) { wordWrap = true };
            string subject = currentIdentity != null ? currentName : "NO TARGET";
            GUI.Label(new Rect(panel.x + 14f, panel.y + 24f, width - 28f, 24f), subject, title);
            GUI.Label(new Rect(panel.x + 14f, panel.y + 50f, width - 28f, 20f),
                currentIdentity != null ? currentClass : "Aim at a plant, person, creature or object.");
            string details = scanning && currentIdentity != null && !catalogued.Contains(currentIdentity)
                ? "SCANNING " + Mathf.RoundToInt(progress * 100f) + "%"
                : (currentIdentity != null ? currentDescription : lastResult);
            GUI.Label(new Rect(panel.x + 14f, panel.y + 74f, width - 28f, 58f), details, body);
            GUI.Label(new Rect(panel.x + 14f, panel.y + 135f, width - 28f, 18f),
                "V / Xbox Y: visor    •    Hold Q / Xbox X: scan");
        }
    }
}
