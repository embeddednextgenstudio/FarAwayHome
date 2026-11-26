using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Unity.FPS.Gameplay;

namespace FarAwayHome.Gameplay
{
    /// <summary>
    /// Independent left/right grips for props and NPC hit colliders. Physics is applied only
    /// to existing non-kinematic rigidbodies; NPC animation / AI is never forcibly disabled.
    /// Future MMA moves can query each hand's Grip or subscribe to grip events.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    [DisallowMultipleComponent]
    public sealed class TwoHandGrabber : MonoBehaviour
    {
        [Serializable]
        public sealed class Grip
        {
            public Collider Collider { get; internal set; }
            public Rigidbody Body { get; internal set; }
            public Transform Anchor { get; internal set; }
            public string BodyPart { get; internal set; }
            public Vector3 LocalPoint { get; internal set; }
            public bool IsHeld => Collider != null && Anchor != null;
            public Vector3 WorldPoint => Anchor ? Anchor.TransformPoint(LocalPoint) : Vector3.zero;
            internal void Clear() { Collider = null; Body = null; Anchor = null; BodyPart = null; LocalPoint = Vector3.zero; }
        }

        [Header("Reach / physics")]
        [Min(0.5f)] public float GrabRange = 3f;
        [Min(0.25f)] public float BreakDistance = 3.5f;
        [Min(0f)] public float Spring = 65f;
        [Min(0f)] public float Damping = 13f;
        [Min(1f)] public float MaximumForce = 240f;
        public LayerMask GrabbableLayers = ~0;
        [Header("Hand positions relative to camera")]
        public Vector3 LeftHandOffset = new Vector3(-.28f, -.26f, .85f);
        public Vector3 RightHandOffset = new Vector3(.28f, -.26f, .85f);
        [Header("Main_Scene testing")]
        public bool ShowDebugHud = true;
        public Key LeftGrabKey = Key.Insert;
        public Key RightGrabKey = Key.Home;
        public Key SpawnTestPropsKey = Key.End;

        public readonly Grip Left = new Grip();
        public readonly Grip Right = new Grip();
        public event Action<bool, Grip> GrabStarted; // true = left hand
        public event Action<bool> GrabReleased;

        PlayerCharacterController player;
        string status = "Initializing";
        Camera view;
        bool demoSpawned;
        public bool GrapplingMode { get; private set; }
        bool stickChord, triggersArmed = true;
        public bool SuppressWeapons => GrapplingMode || !triggersArmed;
        void SetMode(bool active)
        {
            GrapplingMode = active;
            triggersArmed = false;
            if (!active) { Release(true); Release(false); }
        }

        void Awake()
        {
            player = GetComponent<PlayerCharacterController>();
            view = player ? player.PlayerCamera : null;
        }

        void Update()
        {
            status = BlockReason();
            if (status != null)
            {
                Release(true);
                Release(false);
                if (GrapplingMode) SetMode(false);
                return;
            }
            if (!view) view = player.PlayerCamera;
            if (!view) { status = "Waiting for player camera"; return; }
            status = "Ready";
            var keyboard = Keyboard.current;
            var pad = Gamepad.current;
            bool leftPressed = keyboard != null && keyboard[LeftGrabKey].wasPressedThisFrame;
            bool rightPressed = keyboard != null && keyboard[RightGrabKey].wasPressedThisFrame;
            bool spawnPressed = keyboard != null && keyboard[SpawnTestPropsKey].wasPressedThisFrame;
            bool chord = pad != null && pad.leftStickButton.isPressed && pad.rightStickButton.isPressed;
            bool modeToggle = (chord && !stickChord) || (keyboard != null && keyboard[Key.PageUp].wasPressedThisFrame);
            stickChord = chord;
            if (modeToggle) SetMode(!GrapplingMode);
            if (pad == null || (!pad.leftTrigger.isPressed && !pad.rightTrigger.isPressed)) triggersArmed = true;
            if (GrapplingMode && triggersArmed && pad != null)
            {
                leftPressed |= pad.leftTrigger.wasPressedThisFrame;
                rightPressed |= pad.rightTrigger.wasPressedThisFrame;
                spawnPressed |= pad.leftStickButton.isPressed && pad.rightStickButton.isPressed && pad.buttonSouth.wasPressedThisFrame;
            }
            if (!GrapplingMode && (leftPressed || rightPressed)) SetMode(true);
            if (!GrapplingMode) { leftPressed = rightPressed = false; }
            if (leftPressed) { Toggle(true); status = Left.IsHeld ? "Left grip acquired" : "Left grip free / no target"; }
            if (rightPressed) { Toggle(false); status = Right.IsHeld ? "Right grip acquired" : "Right grip free / no target"; }
            if (spawnPressed && !demoSpawned)
                SpawnTestProps();
            Validate(Left, true);
            Validate(Right, false);
        }

        string BlockReason()
        {
            if (!player) return "Player missing";
            if (player.IsDead) return "Player dead";
            if (player.PickupSeat || player.IsSwimming) return "Vehicle or swimming";
            if (Time.timeScale <= 0f) return "Paused (time scale is zero)";
            if (PhotoMode.CapturesInput || DialogueCloseUp.IsActive || AnimeStoryPlayback.IsActive || LakeRaceIntroduction.IsActive || RoseyKissCutscene.IsActive) return "Cutscene or photo mode";
            return null;
        }

        public void Toggle(bool left)
        {
            Grip grip = left ? Left : Right;
            if (grip.IsHeld) Release(left);
            else TryGrab(left);
        }

        public bool TryGrab(bool left)
        {
            if (!view) view = player ? player.PlayerCamera : null;
            if (!view) return false;
            Grip grip = left ? Left : Right;
            if (grip.IsHeld) return false;

            RaycastHit[] hits = Physics.RaycastAll(view.transform.position, view.transform.forward,
                GrabRange, GrabbableLayers, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (RaycastHit hit in hits)
            {
                if (hit.collider.transform.IsChildOf(transform)) continue;
                // Ignore scenery: a prop needs a rigidbody, and a character needs a
                // humanoid Animator (or an explicit GrabBodyPart marker).
                GrabBodyPart marker = hit.collider.GetComponentInParent<GrabBodyPart>();
                Animator actor = hit.collider.GetComponentInParent<Animator>();
                Rigidbody body = hit.rigidbody ? hit.rigidbody : hit.collider.GetComponentInParent<Rigidbody>();
                if (marker == null && (actor == null || !actor.isHuman) && body == null) break;
                if (body && body.transform.IsChildOf(transform)) continue;

                grip.Collider = hit.collider;
                grip.Body = body;
                grip.Anchor = body ? body.transform : hit.collider.transform;
                grip.LocalPoint = grip.Anchor.InverseTransformPoint(hit.point);
                grip.BodyPart = marker ? marker.PartName :
                    actor ? InferBodyPart(hit.collider.transform, actor.transform) : "Object";
                GrabStarted?.Invoke(left, grip);
                return true;
            }
            return false;
        }

        public void Release(bool left)
        {
            Grip grip = left ? Left : Right;
            if (ReferenceEquals(grip.Collider, null)) return;
            grip.Clear();
            GrabReleased?.Invoke(left);
        }

        void Validate(Grip grip, bool left)
        {
            if (ReferenceEquals(grip.Collider, null)) return;
            if (!grip.Collider || !grip.Anchor ||
                Vector3.Distance(grip.WorldPoint, HandPosition(left)) > BreakDistance)
                Release(left);
        }

        void FixedUpdate()
        {
            ApplyGrip(Left, true);
            ApplyGrip(Right, false);
        }

        void ApplyGrip(Grip grip, bool left)
        {
            if (!grip.IsHeld || !grip.Body || grip.Body.isKinematic) return;
            Vector3 point = grip.WorldPoint;
            Vector3 delta = HandPosition(left) - point;
            if (delta.sqrMagnitude > BreakDistance * BreakDistance) { Release(left); return; }
            Vector3 velocity = grip.Body.GetPointVelocity(point);
            Vector3 force = Vector3.ClampMagnitude(delta * Spring - velocity * Damping, MaximumForce);
            grip.Body.AddForceAtPosition(force, point, ForceMode.Force);
        }

        public Vector3 HandPosition(bool left)
        {
            Transform reference = view ? view.transform : transform;
            return reference.TransformPoint(left ? LeftHandOffset : RightHandOffset);
        }

        static string InferBodyPart(Transform hit, Transform root)
        {
            // This is a label only, based on the hit collider hierarchy.
            // Add GrabBodyPart to exact limb colliders for reliable MMA targeting.
            for (Transform t = hit; t && t != root.parent; t = t.parent)
            {
                string n = t.name.ToLowerInvariant();
                if (n.Contains("head") || n.Contains("neck")) return "Head/Neck";
                if (n.Contains("hand") || n.Contains("wrist")) return "Hand/Wrist";
                if (n.Contains("forearm") || n.Contains("lowerarm")) return "Forearm";
                if (n.Contains("upperarm") || n.Contains("shoulder")) return "Upper arm";
                if (n.Contains("foot") || n.Contains("ankle")) return "Foot/Ankle";
                if (n.Contains("calf") || n.Contains("shin") || n.Contains("lowerleg")) return "Lower leg";
                if (n.Contains("thigh") || n.Contains("upperleg")) return "Thigh";
                if (n.Contains("spine") || n.Contains("chest") || n.Contains("hips")) return "Torso/Hips";
                if (t == root) break;
            }
            return "Body";
        }

        void SpawnTestProps()
        {
            demoSpawned = true;
            for (int i = 0; i < 3; i++)
            {
                GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cube.name = "TwoHandGrab Test Prop " + (i + 1);
                cube.transform.position = view.transform.position +
                    view.transform.forward * (2f + .35f * i) +
                    view.transform.right * (i - 1) * .65f;
                cube.transform.localScale = Vector3.one * (.28f + i * .12f);
                Rigidbody rb = cube.AddComponent<Rigidbody>();
                rb.mass = 1f + i;
                rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
            }
        }

        void OnDisable() { Release(true); Release(false); }
        void OnGUI()
        {
            if (!ShowDebugHud || !enabled) return;
            GUI.Label(new Rect(12, 96, 900, 24), "Grab mode: " + (GrapplingMode ? "ON" : "OFF") + " | " + status + " | Xbox: " + (Gamepad.current != null ? "connected" : "not detected"));
            GUI.Label(new Rect(12, 120, 650, 24), "Two-Hand Grab: " + LeftGrabKey + " = left / " + RightGrabKey + " = right / " + SpawnTestPropsKey + " = test props / PageUp = mode");
            GUI.Label(new Rect(12, 144, 650, 24), "Xbox: LS + RS = mode / LT = left / RT = right");
            GUI.Label(new Rect(12, 168, 650, 24), "Left: " + (Left.IsHeld ? Left.BodyPart + " [" + Left.Collider.name + "]" : "free") +
                "    Right: " + (Right.IsHeld ? Right.BodyPart + " [" + Right.Collider.name + "]" : "free"));
        }

        // Main_Scene can test grabbing without serializing changes into a huge Unity scene.
        // In other scenes attach this component explicitly to the player when ready for MMA.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void InstallMainScene()
        {
            SceneManager.sceneLoaded += (_, __) => AttachIfMainScene();
            AttachIfMainScene();
        }

        static void AttachIfMainScene()
        {
            if (!string.Equals(SceneManager.GetActiveScene().name, "Main_Scene", StringComparison.OrdinalIgnoreCase))
                return;
            PlayerCharacterController controller = FindAnyObjectByType<PlayerCharacterController>();
            if (controller && !controller.GetComponent<TwoHandGrabber>())
                controller.gameObject.AddComponent<TwoHandGrabber>();
        }
    }

}
