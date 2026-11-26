using System;
using System.Collections.Generic;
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
            public Animator Actor { get; internal set; }
            public bool IsHeld => Anchor != null && (Actor != null || Collider != null);
            public Vector3 WorldPoint => Anchor ? Anchor.TransformPoint(LocalPoint) : Vector3.zero;
            internal void Clear() { Actor = null; Collider = null; Body = null; Anchor = null; BodyPart = null; LocalPoint = Vector3.zero; }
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
        string lastAttempt = "None";
        FarAwayHomeRealHands interactionHands;
        bool handsShown;
        string handStatus = "idle";
        FarAwayHomeRealHands ownedHands;
        Camera hiddenWeaponCamera;
        bool weaponCameraWasEnabled;
        Camera view;
        bool demoSpawned;
        public bool GrapplingMode { get; private set; }
        bool triggersArmed = true;
        readonly List<Transform> parts = new List<Transform>();
        readonly List<string> labels = new List<string>();
        Collider target;
        Animator targetActor;
        int selected;
        public bool HasContext => target && parts.Count > 0;
        public bool CapturesSelection => (HasContext || GrapplingMode) && (Gamepad.current != null && (Gamepad.current.dpad.up.isPressed || Gamepad.current.dpad.down.isPressed || Gamepad.current.dpad.left.isPressed || Gamepad.current.dpad.right.isPressed));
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
                if (Left.IsHeld || Right.IsHeld) lastAttempt = "Released: " + status;
                Release(true);
                Release(false);
                if (GrapplingMode) SetMode(false);
                target = null; parts.Clear(); labels.Clear();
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
            if (!(HasContext && (leftPressed || rightPressed || (pad != null && (pad.dpad.left.wasPressedThisFrame || pad.dpad.right.wasPressedThisFrame))))) RefreshTarget();
            if (pad == null || (!pad.leftTrigger.isPressed && !pad.rightTrigger.isPressed)) triggersArmed = true;
            if (HasContext)
            {
                if (pad != null)
                {
                    if (pad.dpad.up.wasPressedThisFrame) selected = (selected + parts.Count - 1) % parts.Count;
                    if (pad.dpad.down.wasPressedThisFrame) selected = (selected + 1) % parts.Count;
                    leftPressed |= pad.dpad.left.wasPressedThisFrame;
                    rightPressed |= pad.dpad.right.wasPressedThisFrame;
                }
                if (keyboard != null)
                {
                    if (keyboard[Key.PageUp].wasPressedThisFrame) selected = (selected + parts.Count - 1) % parts.Count;
                    if (keyboard[Key.PageDown].wasPressedThisFrame) selected = (selected + 1) % parts.Count;
                    Key[] numbers = { Key.Numpad1, Key.Numpad2, Key.Numpad3, Key.Numpad4, Key.Numpad5, Key.Numpad6, Key.Numpad7, Key.Numpad8, Key.Numpad9 };
                    for (int i = 0; i < numbers.Length && i < parts.Count; i++)
                        if (keyboard[numbers[i]].wasPressedThisFrame) selected = i;
                }
            }
            else if (pad != null && GrapplingMode)
            {
                leftPressed |= Left.IsHeld && pad.dpad.left.wasPressedThisFrame;
                rightPressed |= Right.IsHeld && pad.dpad.right.wasPressedThisFrame;
            }
            if (!GrapplingMode && (leftPressed || rightPressed)) SetMode(true);
            if (leftPressed) { Toggle(true); status = Left.IsHeld ? "Left grip acquired" : "Left grip free / no target"; }
            if (rightPressed) { Toggle(false); status = Right.IsHeld ? "Right grip acquired" : "Right grip free / no target"; }
            if (spawnPressed && !demoSpawned)
                SpawnTestProps();
            Validate(Left, true);
            Validate(Right, false);
            if (GrapplingMode && !Left.IsHeld && !Right.IsHeld) SetMode(false);
        }

        void RefreshTarget()
        {
            Collider next = null;
            Animator actor = null;
            var hits = Physics.RaycastAll(view.transform.position, view.transform.forward, GrabRange, GrabbableLayers, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, (a,b) => a.distance.CompareTo(b.distance));
            foreach (var hit in hits)
            {
                if (hit.collider.transform.IsChildOf(transform)) continue;
                actor = hit.collider.GetComponentInParent<Animator>();
                if (!actor) actor = hit.collider.transform.root.GetComponentInChildren<Animator>();
                if (actor && !actor.isHuman) actor = null;
                if (actor || hit.rigidbody || hit.collider.GetComponentInParent<GrabBodyPart>()) next = hit.collider;
                break;
            }
            // Rays cannot hit a collider containing the camera. Prefer nearby humanoids
            // in front of the player (including overlapping colliders) as a fallback.
            if (!next || !actor)
            {
                float best = float.PositiveInfinity;
                foreach (var c in Physics.OverlapSphere(view.transform.position, 1.65f, GrabbableLayers, QueryTriggerInteraction.Collide))
                {
                    if (!c || c.transform.IsChildOf(transform)) continue;
                    var candidate = c.GetComponentInParent<Animator>();
                    if (!candidate)
                    {
                        for (Transform parent = c.transform; parent && !candidate; parent = parent.parent)
                        {
                            candidate = parent.GetComponentInChildren<Animator>();
                            if (parent == c.transform.root) break;
                        }
                    }
                    if (!candidate || !candidate.isHuman || !candidate.avatar || !candidate.avatar.isValid || candidate.transform.IsChildOf(transform)) continue;
                    Vector3 delta = c.ClosestPoint(view.transform.position) - view.transform.position;
                    if (delta.sqrMagnitude > .04f && Vector3.Dot(delta.normalized, view.transform.forward) < -.15f) continue;
                    float score = delta.sqrMagnitude;
                    if (score >= best) continue;
                    best = score; next = c; actor = candidate;
                }
            }
            if (next && actor && actor == targetActor && parts.Count > 0) { target = next; return; }
            if (next == target && actor == targetActor) return;
            target = next; targetActor = actor; selected = 0; parts.Clear(); labels.Clear();
            if (!target) return;
            if (actor)
            {
                AddBone(actor, HumanBodyBones.Head, "Head");
                AddBone(actor, HumanBodyBones.Chest, "Chest");
                AddBone(actor, HumanBodyBones.LeftUpperArm, "Left upper arm");
                AddBone(actor, HumanBodyBones.RightUpperArm, "Right upper arm");
                AddBone(actor, HumanBodyBones.LeftLowerArm, "Left forearm");
                AddBone(actor, HumanBodyBones.RightLowerArm, "Right forearm");
                AddBone(actor, HumanBodyBones.LeftHand, "Left wrist");
                AddBone(actor, HumanBodyBones.RightHand, "Right wrist");
                AddBone(actor, HumanBodyBones.Hips, "Hips");
                AddBone(actor, HumanBodyBones.LeftUpperLeg, "Left thigh");
                AddBone(actor, HumanBodyBones.RightUpperLeg, "Right thigh");
                AddBone(actor, HumanBodyBones.LeftLowerLeg, "Left shin");
                AddBone(actor, HumanBodyBones.RightLowerLeg, "Right shin");
                AddBone(actor, HumanBodyBones.LeftFoot, "Left ankle");
                AddBone(actor, HumanBodyBones.RightFoot, "Right ankle");
            }
            if (parts.Count == 0) { parts.Add(target.transform); labels.Add(target.name); }
        }

        void AddBone(Animator actor, HumanBodyBones bone, string label)
        {
            if (!actor.avatar || !actor.avatar.isValid) return;
            Transform t = actor.GetBoneTransform(bone);
            if (t) { parts.Add(t); labels.Add(label); }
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
            if (grip.IsHeld) { Release(left); lastAttempt = "Released " + (left ? "left" : "right"); }
            else { lastAttempt = "No valid target"; if (TryGrab(left)) lastAttempt = "Holding " + grip.BodyPart; }
        }

        public bool TryGrab(bool left)
        {
            if (!view) view = player ? player.PlayerCamera : null;
            if (!view) return false;
            Grip grip = left ? Left : Right;
            if (grip.IsHeld) return false;

            if (HasContext && targetActor && selected < parts.Count && parts[selected])
            {
                Transform bone = parts[selected];
                if (Vector3.Distance(view.transform.position, bone.position) > GrabRange + .75f) { lastAttempt = "Selected limb out of reach"; return false; }
                grip.Collider = target;
                grip.Anchor = bone;
                grip.LocalPoint = Vector3.zero;
                grip.Actor = targetActor;
                // Animated bones follow the existing rig; do not apply prop spring forces.
                grip.Body = null;
                grip.BodyPart = labels[selected];
                GrabStarted?.Invoke(left, grip);
                return true;
            }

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
            if (ReferenceEquals(grip.Anchor, null)) return;
            grip.Clear();
            GrabReleased?.Invoke(left);
        }

        void Validate(Grip grip, bool left)
        {
            if (ReferenceEquals(grip.Collider, null)) return;
            if (!grip.Anchor || (!grip.Actor && !grip.Collider))
            {
                lastAttempt = "Released: target destroyed";
                Release(left);
                return;
            }
            // NPC grips use distance to the player, not the moving camera hand offset.
            float distance = Vector3.Distance(grip.WorldPoint, grip.Actor ? transform.position : HandPosition(left));
            float limit = grip.Actor ? Mathf.Max(5f, BreakDistance) : BreakDistance;
            if (distance > limit)
            {
                lastAttempt = "Released: distance " + distance.ToString("F2") + " / " + limit.ToString("F2");
                Release(left);
            }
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
            if (delta.sqrMagnitude > BreakDistance * BreakDistance) { lastAttempt = "Released: prop spring distance"; Release(left); return; }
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

        void LateUpdate()
        {
            if (!GrapplingMode || !view) { RestoreGrabVisuals(); return; }
            if (!interactionHands)
            {
                foreach (var rig in view.GetComponents<FarAwayHomeRealHands>())
                    if (rig.InteractionOnly && rig.CharacterPrefab && rig.EnableRealHands) { interactionHands = rig; break; }
                if (!interactionHands)
                {
                    foreach (var source in GetComponentsInChildren<FarAwayHomeRealHands>(true))
                    {
                        if (!source.CharacterPrefab || !source.EnableRealHands) continue;
                        ownedHands = view.gameObject.AddComponent<FarAwayHomeRealHands>();
                        ownedHands.CharacterPrefab = source.CharacterPrefab;
                        ownedHands.InteractionOnly = true;
                        ownedHands.SuitMaterialOverride = source.SuitMaterialOverride;
                        ownedHands.SuitColor = source.SuitColor;
                        ownedHands.OverrideSuitMaterials = source.OverrideSuitMaterials;
                        ownedHands.PreserveOriginalTextures = source.PreserveOriginalTextures;
                        ownedHands.RigScale = source.RigScale;
                        ownedHands.MinimumArmWeight = source.MinimumArmWeight;
                        interactionHands = ownedHands;
                        break;
                    }
                }
            }
            if (!interactionHands) { handsShown = false; handStatus = "no configured hand prefab"; return; }
            handsShown = interactionHands.PoseGrabInteraction(
                Left.IsHeld ? ContactPoint(Left) : HandPosition(true),
                Right.IsHeld ? ContactPoint(Right) : HandPosition(false), Left.IsHeld, Right.IsHeld);
            handStatus = handsShown ? "visible | wrist error L/R: " + interactionHands.LeftGrabError.ToString("F2") + "/" + interactionHands.RightGrabError.ToString("F2") + "m" : "rig initialization failed";
            if (handsShown && !hiddenWeaponCamera)
            {
                var weapons = GetComponent<PlayerWeaponsManager>();
                if (weapons && weapons.WeaponCamera && weapons.WeaponCamera != view)
                {
                    hiddenWeaponCamera = weapons.WeaponCamera;
                    weaponCameraWasEnabled = hiddenWeaponCamera.enabled;
                    hiddenWeaponCamera.enabled = false;
                }
            }
        }

        Vector3 ContactPoint(Grip grip)
        {
            Vector3 point = grip.WorldPoint;
            if (!grip.Actor) return point;
            // Keep wrist just outside the animated bone instead of inside the mesh.
            Vector3 towardCamera = (view.transform.position - point).normalized;
            return point + towardCamera * .09f;
        }

        void RestoreGrabVisuals()
        {
            if (handsShown && interactionHands) interactionHands.HideInteraction();
            handsShown = false;
            if (hiddenWeaponCamera) hiddenWeaponCamera.enabled = weaponCameraWasEnabled;
            hiddenWeaponCamera = null;
        }

        void OnDisable() { Release(true); Release(false); RestoreGrabVisuals(); }
        void OnDestroy() { if (ownedHands) Destroy(ownedHands); }
        void OnGUI()
        {
            if (!ShowDebugHud || !enabled) return;
            GUI.Label(new Rect(12, 96, 900, 24), "Grab mode: " + (GrapplingMode ? "ON" : "OFF") + " | " + status + " | Xbox: " + (Gamepad.current != null ? "connected" : "not detected"));
            GUI.Label(new Rect(12, 120, 650, 24), "Two-Hand Grab: " + LeftGrabKey + " = left / " + RightGrabKey + " = right / " + SpawnTestPropsKey + " = test props / PgUp/PgDn = select");
            GUI.Label(new Rect(12, 144, 650, 24), "Xbox: D-pad up/down select, left/right grab or release");
            if (HasContext && view && parts[selected])
            {
                Vector3 screen = view.WorldToScreenPoint(parts[selected].position);
                if (screen.z > 0)
                {
                    var old = GUI.color;
                    GUI.color = Color.yellow;
                    GUI.Box(new Rect(screen.x - 18, Screen.height - screen.y - 18, 36, 36), "+");
                    GUI.color = old;
                }
                GUI.Box(new Rect(Screen.width * .5f - 190, Screen.height * .68f, 380, 86),
                    "GRAB: " + labels[selected] + " (" + (selected + 1) + "/" + parts.Count + ")\nD-pad up/down or PgUp/PgDn: select\nD-pad left/right or Insert/Home: grab");
            }
            GUI.Label(new Rect(12, 216, 900, 24), "Nearby target: " + (HasContext ? target.name + " / " + labels[selected] : "none") + " | D-pad L/R: " + (Gamepad.current != null ? Gamepad.current.dpad.left.isPressed + "/" + Gamepad.current.dpad.right.isPressed : "no pad"));
            GUI.Label(new Rect(12, 192, 900, 24), "Last grip: " + lastAttempt + " | Interaction hands: " + (handStatus));
            GUI.Label(new Rect(12, 168, 650, 24), "Left: " + (Left.IsHeld ? Left.BodyPart + " [" + (Left.Collider ? Left.Collider.name : "bone") + "]" : "free") +
                "    Right: " + (Right.IsHeld ? Right.BodyPart + " [" + (Right.Collider ? Right.Collider.name : "bone") + "]" : "free"));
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
