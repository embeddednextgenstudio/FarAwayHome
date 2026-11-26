using System;
using System.Collections.Generic;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    /// <summary>
    /// Optional real skinned first-person arms extracted from the project's Futuristic Girl.
    /// Keeps the original skinning, materials, hand and finger bones. No primitive hands.
    /// </summary>
    public sealed class FarAwayHomeRealHands : MonoBehaviour
    {
        [Header("Existing rigged character")]
        public GameObject CharacterPrefab;
        public Transform WeaponVisual;
        public bool EnableRealHands = true;
        public bool InteractionOnly;
        [Tooltip("Use this rig only for a player-owned weapon and position the shoulders relative to its grip.")]
        public bool PlayerWeaponOnly;
        public Vector3 WeaponShoulderAnchor = new Vector3(-.16f, -.30f, -.32f);
        [Header("Suit Materials")]
        public bool OverrideSuitMaterials = true;
        public Material SuitMaterialOverride;
        public Color SuitColor = new Color(.19f, .26f, .33f, 1f);
        public bool PreserveOriginalTextures = true;
        [Header("First-person rig placement")]
        public Vector3 RigPosition = new Vector3(0f, -1.12f, .22f);
        public Vector3 RigRotation = new Vector3(0f, 180f, 0f);
        [Range(.2f, 2f)] public float RigScale = .85f;
        [Header("Arm pose (degrees)")]
        public Vector3 LeftUpperArmEuler = new Vector3(-48f, -12f, -45f);
        public Vector3 RightUpperArmEuler = new Vector3(-48f, 12f, 45f);
        public Vector3 LeftForearmEuler = new Vector3(-38f, 0f, -12f);
        public Vector3 RightForearmEuler = new Vector3(-38f, 0f, 12f);
        [Range(.1f, .95f)] public float MinimumArmWeight = .45f;
        [Header("Scan gesture")]
        public float LeftScanRaise = 34f;
        [Header("Weapon grip targets")]
        public bool UseGripTargets = true;
        public Vector3 RightHandGrip = new Vector3(.12f, -.08f, -.06f);
        public Vector3 LeftHandGrip = new Vector3(-.17f, -.04f, .27f);
        [Range(1, 16)] public int GripIterations = 8;
        [Range(0f, 1f)] public float GripStrength = 1f;
        public bool ShowGripTargets = true;
        [Header("Elbow and wrist")]
        public Vector3 RightElbowHint = new Vector3(.48f, -.48f, -.20f);
        public Vector3 LeftElbowHint = new Vector3(-.48f, -.48f, -.20f);
        [Range(0f, 1f)] public float ElbowHintStrength = .7f;
        public bool OrientWrists = true;
        public Vector3 RightWristEuler;
        public Vector3 LeftWristEuler;
        [Header("Player grip orientation in weapon space")]
        public Vector3 RightFingerDirection = new Vector3(-1f, .50f, .28f);
        public Vector3 RightPalmDirection = Vector3.forward;
        public Vector3 LeftFingerDirection = new Vector3(.75f, .67f, .25f);
        public Vector3 LeftPalmDirection = Vector3.up;
        [Range(0f, 1f)] public float WristOrientationStrength = .65f;
        [Header("Finger curl")]
        public bool CurlFingers = true;
        [Range(0f, 90f)] public float FingerCurlDegrees = 58f;
        public Vector3 FingerCurlAxis = Vector3.right;
        [Header("Natural grip shaping")]
        [Range(0f, 1.5f)] public float IndexFingerCurl = .80f;
        [Range(0f, 1.5f)] public float MiddleFingerCurl = 1.1f;
        [Range(0f, 1.5f)] public float RingFingerCurl = 1.2f;
        [Range(0f, 1.5f)] public float LittleFingerCurl = 1.25f;
        [Range(0f, 90f)] public float ThumbCurlDegrees = 26f;
        public Vector3 ThumbCurlAxis = Vector3.forward;
        [Range(0f, 1f)] public float GripBlendSpeed = .2f;

        Transform rigRoot, leftUpper, rightUpper, leftForearm, rightForearm, leftWrist, rightWrist;
        Quaternion leftUpperRest, rightUpperRest, leftForearmRest, rightForearmRest;
        readonly List<Mesh> generatedMeshes = new List<Mesh>();
        readonly List<Material> generatedMaterials = new List<Material>();
        float scanBlend;
        bool ready;
        readonly List<Transform> leftFingers = new List<Transform>();
        readonly List<Transform> rightFingers = new List<Transform>();
        readonly List<Quaternion> leftFingerRest = new List<Quaternion>();
        readonly List<Quaternion> rightFingerRest = new List<Quaternion>();
        readonly List<float> leftFingerMultiplier = new List<float>();
        readonly List<float> rightFingerMultiplier = new List<float>();
        readonly List<bool> leftFingerIsThumb = new List<bool>();
        readonly List<bool> rightFingerIsThumb = new List<bool>();
        float rightCurlBlend, leftCurlBlend;
        Transform leftMiddle, rightMiddle;
        Quaternion leftWristRest, rightWristRest;
        Vector3 leftPalmNormal, rightPalmNormal;

        bool initialized;
        void Start() { EnsureInitialized(); }
        internal bool EnsureInitialized()
        {
            if (initialized) return ready;
            if (!EnableRealHands || CharacterPrefab == null) return false;
            if (PlayerWeaponOnly)
            {
                var weapon = GetComponent<Unity.FPS.Game.WeaponController>();
                if (weapon == null || weapon.Owner == null ||
                    !weapon.Owner.TryGetComponent<Unity.FPS.Gameplay.PlayerWeaponsManager>(out _))
                    return false;
            }
            initialized = true;
            Transform parent = WeaponVisual != null ? WeaponVisual : transform;
            GameObject clone = Instantiate(CharacterPrefab, parent);
            clone.name = "FAH Real Skinned FPS Arms";
            rigRoot = clone.transform;
            rigRoot.localPosition = RigPosition;
            rigRoot.localEulerAngles = RigRotation;
            rigRoot.localScale = Vector3.one * RigScale;

            // Disable animation: these bones are posed explicitly to avoid a walk cycle
            // overriding the FPS grip. Keep bones, skinned meshes and materials intact.
            foreach (Animator animator in clone.GetComponentsInChildren<Animator>(true))
                animator.enabled = false;
            foreach (Collider collider in clone.GetComponentsInChildren<Collider>(true))
                collider.enabled = false;
            foreach (Behaviour behaviour in clone.GetComponentsInChildren<Behaviour>(true))
                if (!(behaviour is Animator) && !(behaviour is SkinnedMeshRenderer))
                    behaviour.enabled = false;

            int visible = 0;
            foreach (Renderer renderer in clone.GetComponentsInChildren<Renderer>(true))
            {
                SkinnedMeshRenderer skin = renderer as SkinnedMeshRenderer;
                if (skin == null || skin.sharedMesh == null)
                {
                    renderer.enabled = false;
                    continue;
                }
                Mesh arms = ExtractArmTriangles(skin);
                if (arms == null)
                {
                    skin.enabled = false;
                    continue;
                }
                generatedMeshes.Add(arms);
                skin.sharedMesh = arms;
                RepairUnsupportedMaterials(skin);
                skin.updateWhenOffscreen = true;
                if (InteractionOnly || PlayerWeaponOnly) skin.gameObject.layer = gameObject.layer;
                skin.enabled = true;
                visible++;
            }
            leftUpper = FindBone(clone.transform, "arm_stretch.l");
            rightUpper = FindBone(clone.transform, "arm_stretch.r");
            leftWrist = FindBone(clone.transform, "hand.l");
            rightWrist = FindBone(clone.transform, "hand.r");
            leftForearm = FindBone(clone.transform, "forearm_stretch.l");
            rightForearm = FindBone(clone.transform, "forearm_stretch.r");
            ready = visible > 0 && leftUpper != null && rightUpper != null;
            if (!ready)
            {
                Debug.LogWarning("FAH Real Hands: character rig/arm geometry not compatible. Keeping procedural fallback.");
                clone.SetActive(false);
                FarAwayHomeWeaponVisor fallback = GetComponent<FarAwayHomeWeaponVisor>();
                if (fallback != null) fallback.UseProceduralHands = true;
                return false;
            }
            leftUpperRest = leftUpper.localRotation;
            rightUpperRest = rightUpper.localRotation;
            if (leftForearm != null) leftForearmRest = leftForearm.localRotation;
            if (rightForearm != null) rightForearmRest = rightForearm.localRotation;
            CacheFingers(clone.transform);
            if (InteractionOnly || PlayerWeaponOnly)
            {
                leftMiddle = FindMiddleFinger(leftFingers, leftWrist);
                rightMiddle = FindMiddleFinger(rightFingers, rightWrist);
                leftPalmNormal = PalmNormal(leftFingers, leftWrist, leftMiddle, -1f);
                rightPalmNormal = PalmNormal(rightFingers, rightWrist, rightMiddle, 1f);
                if (leftWrist != null) leftWristRest = leftWrist.localRotation;
                if (rightWrist != null) rightWristRest = rightWrist.localRotation;
            }
            if (InteractionOnly) clone.SetActive(false);
            FarAwayHomeWeaponVisor visor = GetComponent<FarAwayHomeWeaponVisor>();
            if (visor != null) visor.UseProceduralHands = false;
            return ready;
        }

        void RepairUnsupportedMaterials(SkinnedMeshRenderer skin)
        {
            // Force a pipeline-compatible shader even if a legacy shader reports supported.
            Material[] originals = skin.sharedMaterials;
            Material[] replacements = new Material[originals.Length];
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("HDRP/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            if (shader == null && SuitMaterialOverride == null)
            {
                Debug.LogWarning("FAH Real Hands: no suit shader available; assign Suit Material Override.");
                return;
            }
            for (int i = 0; i < originals.Length; i++)
            {
                Material original = originals[i];
                if (!OverrideSuitMaterials && original != null && original.shader != null && original.shader.isSupported)
                {
                    replacements[i] = original;
                    continue;
                }
                Material material = SuitMaterialOverride != null ? new Material(SuitMaterialOverride) : new Material(shader);
                material.name = "FAH FPS Suit - Runtime " + i;
                if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", SuitColor);
                if (material.HasProperty("_Color")) material.SetColor("_Color", SuitColor);
                if (PreserveOriginalTextures && original != null)
                {
                    Texture texture = original.HasProperty("_BaseMap") ? original.GetTexture("_BaseMap") : null;
                    if (texture == null && original.HasProperty("_MainTex")) texture = original.GetTexture("_MainTex");
                    if (texture != null)
                    {
                        if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", texture);
                        if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", texture);
                    }
                }
                replacements[i] = material;
                generatedMaterials.Add(material);
            }
            skin.sharedMaterials = replacements;
        }

        static Transform FindBone(Transform root, string name)
        {
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
                if (string.Equals(child.name, name, StringComparison.OrdinalIgnoreCase))
                    return child;
            return null;
        }

        Mesh ExtractArmTriangles(SkinnedMeshRenderer skin)
        {
            Mesh source = skin.sharedMesh;
            if (!source.isReadable)
            {
                Debug.LogWarning("FAH Real Hands: enable Read/Write on Futuristic_Girl FBX to extract arm meshes.");
                return null;
            }
            BoneWeight[] weights = source.boneWeights;
            if (weights == null || weights.Length != source.vertexCount) return null;
            Transform[] bones = skin.bones;
            bool[] selectedBones = new bool[bones.Length];
            int armBoneCount = 0;
            for (int i = 0; i < bones.Length; i++)
            {
                string name = bones[i] != null ? bones[i].name.ToLowerInvariant() : "";
                bool arm = name.Contains("shoulder") || name.Contains("arm_") ||
                           name.Contains("forearm") || name.Contains("hand.") ||
                           name.Contains("thumb") || name.Contains("index") ||
                           name.Contains("middle") || name.Contains("ring") ||
                           name.Contains("pinky") || name.Contains("little");
                selectedBones[i] = arm;
                if (arm) armBoneCount++;
            }
            if (armBoneCount == 0) return null;
            bool[] armVertex = new bool[weights.Length];
            for (int i = 0; i < weights.Length; i++)
            {
                BoneWeight w = weights[i];
                float amount = 0f;
                if (w.boneIndex0 < bones.Length && selectedBones[w.boneIndex0]) amount += w.weight0;
                if (w.boneIndex1 < bones.Length && selectedBones[w.boneIndex1]) amount += w.weight1;
                if (w.boneIndex2 < bones.Length && selectedBones[w.boneIndex2]) amount += w.weight2;
                if (w.boneIndex3 < bones.Length && selectedBones[w.boneIndex3]) amount += w.weight3;
                armVertex[i] = amount >= MinimumArmWeight;
            }
            Mesh result = Instantiate(source);
            result.name = source.name + " - FPS Arms Only";
            int kept = 0;
            for (int sub = 0; sub < result.subMeshCount; sub++)
            {
                int[] tris = source.GetTriangles(sub);
                List<int> armTris = new List<int>();
                for (int i = 0; i + 2 < tris.Length; i += 3)
                    if (armVertex[tris[i]] && armVertex[tris[i + 1]] && armVertex[tris[i + 2]])
                    {
                        armTris.Add(tris[i]);
                        armTris.Add(tris[i + 1]);
                        armTris.Add(tris[i + 2]);
                    }
                kept += armTris.Count;
                result.SetTriangles(armTris, sub, false);
            }
            if (kept > 0) { result.RecalculateBounds(); return result; }
            Destroy(result);
            return null;
        }

        void LateUpdate()
        {
            if (!ready || !EnableRealHands || InteractionOnly) return;
            rigRoot.localPosition = RigPosition;
            rigRoot.localEulerAngles = RigRotation;
            rigRoot.localScale = Vector3.one * RigScale;
            var grabber = PlayerWeaponOnly ? GetComponentInParent<TwoHandGrabber>() : null;
            if (grabber && grabber.GrapplingMode)
            {
                leftUpper.localRotation = leftUpperRest * Quaternion.Euler(LeftUpperArmEuler);
                rightUpper.localRotation = rightUpperRest * Quaternion.Euler(RightUpperArmEuler);
                if (leftForearm) leftForearm.localRotation = leftForearmRest;
                if (rightForearm) rightForearm.localRotation = rightForearmRest;
                if (leftWrist) leftWrist.localRotation = leftWristRest;
                if (rightWrist) rightWrist.localRotation = rightWristRest;
                var player = grabber.GetComponent<Unity.FPS.Gameplay.PlayerCharacterController>();
                if (player && player.PlayerCamera)
                {
                    var cam = player.PlayerCamera.transform;
                    rigRoot.position += cam.TransformPoint(new Vector3(0f, -.38f, -.025f)) - (leftUpper.position + rightUpper.position) * .5f;
                    SolveGrip(leftUpper, leftForearm, leftWrist, grabber.Left.IsHeld ? grabber.Left.WorldPoint : grabber.HandPosition(true), GripStrength);
                    SolveGrip(rightUpper, rightForearm, rightWrist, grabber.Right.IsHeld ? grabber.Right.WorldPoint : grabber.HandPosition(false), GripStrength);
                    PoseFingers(leftFingers, leftFingerRest, leftFingerMultiplier, leftFingerIsThumb, grabber.Left.IsHeld ? 1f : .15f);
                    PoseFingers(rightFingers, rightFingerRest, rightFingerMultiplier, rightFingerIsThumb, grabber.Right.IsHeld ? 1f : .15f);
                    return;
                }
            }
            bool scan = !PlayerWeaponOnly && (Input.GetKey(KeyCode.Q) || Input.GetKey(KeyCode.JoystickButton2));
            scanBlend = Mathf.MoveTowards(scanBlend, scan ? 1f : 0f, Time.deltaTime * 3f);
            leftUpper.localRotation = leftUpperRest *
                Quaternion.Euler(LeftUpperArmEuler + new Vector3(-LeftScanRaise * scanBlend, 0f, 0f));
            rightUpper.localRotation = rightUpperRest * Quaternion.Euler(RightUpperArmEuler);
            if (leftForearm != null)
                leftForearm.localRotation = leftForearmRest * Quaternion.Euler(LeftForearmEuler);
            if (rightForearm != null)
                rightForearm.localRotation = rightForearmRest * Quaternion.Euler(RightForearmEuler);
            if (UseGripTargets)
            {
                Transform weapon = WeaponVisual != null ? WeaponVisual : transform;
                if (PlayerWeaponOnly)
                {
                    if (leftWrist) leftWrist.localRotation = leftWristRest;
                    if (rightWrist) rightWrist.localRotation = rightWristRest;
                    Vector3 shoulders = (leftUpper.position + rightUpper.position) * .5f;
                    rigRoot.position += weapon.TransformPoint(WeaponShoulderAnchor) - shoulders;
                }
                SolveGrip(rightUpper, rightForearm, rightWrist, weapon.TransformPoint(RightHandGrip), GripStrength);
                SolveGrip(leftUpper, leftForearm, leftWrist, weapon.TransformPoint(LeftHandGrip), GripStrength * (1f - scanBlend));
                ApplyElbowPole(rightUpper, rightForearm, rightWrist, weapon.TransformPoint(RightElbowHint));
                ApplyElbowPole(leftUpper, leftForearm, leftWrist, weapon.TransformPoint(LeftElbowHint));
                if (PlayerWeaponOnly)
                {
                    AimHand(rightWrist, rightMiddle, rightPalmNormal,
                        weapon.TransformDirection(RightFingerDirection), weapon.TransformDirection(RightPalmDirection));
                    AimHand(leftWrist, leftMiddle, leftPalmNormal,
                        weapon.TransformDirection(LeftFingerDirection), weapon.TransformDirection(LeftPalmDirection), 1f - scanBlend);
                }
                else if (OrientWrists)
                {
                    if (rightWrist != null)
                        rightWrist.rotation = Quaternion.Slerp(rightWrist.rotation,
                            weapon.rotation * Quaternion.Euler(RightWristEuler), WristOrientationStrength);
                    if (leftWrist != null)
                        leftWrist.rotation = Quaternion.Slerp(leftWrist.rotation,
                            weapon.rotation * Quaternion.Euler(LeftWristEuler),
                            WristOrientationStrength * (1f - scanBlend));
                }
            }
            float smoothing = Mathf.Clamp01(Time.deltaTime / Mathf.Max(.02f, GripBlendSpeed));
            rightCurlBlend = Mathf.Lerp(rightCurlBlend, 1f, smoothing);
            leftCurlBlend = Mathf.Lerp(leftCurlBlend, 1f - scanBlend, smoothing);
            PoseFingers(rightFingers, rightFingerRest,
                rightFingerMultiplier, rightFingerIsThumb, rightCurlBlend);
            PoseFingers(leftFingers, leftFingerRest,
                leftFingerMultiplier, leftFingerIsThumb, leftCurlBlend);
        }

        internal void PoseInteraction(Vector3 leftTarget, Vector3 rightTarget, float reach, bool bothHands,
            Vector3 leftPalm, Vector3 rightPalm, Vector3 fingerDirection)
        {
            if (!ready || !InteractionOnly) return;

            rigRoot.localPosition = RigPosition;
            rigRoot.localEulerAngles = RigRotation;
            rigRoot.localScale = Vector3.one * RigScale;
            leftUpper.localRotation = leftUpperRest * Quaternion.Euler(LeftUpperArmEuler);
            rightUpper.localRotation = rightUpperRest * Quaternion.Euler(RightUpperArmEuler);
            if (leftForearm != null) leftForearm.localRotation = leftForearmRest * Quaternion.Euler(LeftForearmEuler);
            if (rightForearm != null) rightForearm.localRotation = rightForearmRest * Quaternion.Euler(RightForearmEuler);

            if (leftWrist) leftWrist.localRotation = leftWristRest;
            if (rightWrist) rightWrist.localRotation = rightWristRest;

            Vector3 shoulders = (leftUpper.position + rightUpper.position) * .5f;
            rigRoot.position += transform.TransformPoint(new Vector3(0f, -.38f, -.025f)) - shoulders;
            ReachFor(leftUpper, leftForearm, leftWrist, leftMiddle, leftPalmNormal, leftTarget, leftPalm, fingerDirection, -1f, bothHands ? reach : 0f);
            ReachFor(rightUpper, rightForearm, rightWrist, rightMiddle, rightPalmNormal, rightTarget, rightPalm, fingerDirection, 1f, reach);
            PoseFingers(leftFingers, leftFingerRest, leftFingerMultiplier, leftFingerIsThumb, .19f);
            PoseFingers(rightFingers, rightFingerRest, rightFingerMultiplier, rightFingerIsThumb, .19f);
            rigRoot.gameObject.SetActive(true);
        }

        internal float LeftGrabError { get; private set; }
        internal float RightGrabError { get; private set; }
        internal bool PoseGrabInteraction(Vector3 leftTarget, Vector3 rightTarget, bool leftHeld, bool rightHeld)
        {
            if (!InteractionOnly || !EnsureInitialized()) return false;
            if (!leftWrist || !rightWrist || !leftForearm || !rightForearm) return false;
            rigRoot.gameObject.SetActive(true);
            PoseInteraction(leftTarget, rightTarget, 1f, true, transform.forward, transform.forward, transform.up);
            // Explicit world-space solve after the rig is active. Keep the free hand
            // in its guard pose; held hands track their own contact independently.
            if (leftHeld) SolveContact(leftUpper, leftForearm, leftWrist, leftMiddle, leftPalmNormal, leftTarget, -1f);
            if (rightHeld) SolveContact(rightUpper, rightForearm, rightWrist, rightMiddle, rightPalmNormal, rightTarget, 1f);
            LeftGrabError = leftHeld ? Vector3.Distance(leftWrist.position, leftTarget) : 0f;
            RightGrabError = rightHeld ? Vector3.Distance(rightWrist.position, rightTarget) : 0f;
            PoseFingers(leftFingers, leftFingerRest, leftFingerMultiplier, leftFingerIsThumb, leftHeld ? 1f : .15f);
            PoseFingers(rightFingers, rightFingerRest, rightFingerMultiplier, rightFingerIsThumb, rightHeld ? 1f : .15f);
            return true;
        }

        void SolveContact(Transform shoulder, Transform elbow, Transform wrist, Transform middle,
            Vector3 palmNormal, Vector3 target, float side)
        {
            // Two-bone analytic IK, with a camera-relative elbow pole.
            Vector3 origin = shoulder.position;
            float upper = Vector3.Distance(origin, elbow.position);
            float lower = Vector3.Distance(elbow.position, wrist.position);
            Vector3 delta = target - origin;
            if (upper < .001f || lower < .001f || delta.sqrMagnitude < .000001f) return;
            Vector3 axis = delta.normalized;
            float distance = Mathf.Clamp(delta.magnitude, Mathf.Abs(upper - lower) + .001f, upper + lower - .001f);
            Vector3 pole = Vector3.ProjectOnPlane(transform.right * side - transform.up, axis).normalized;
            if (pole.sqrMagnitude < .001f) pole = Vector3.Cross(axis, transform.forward).normalized;
            float along = (upper * upper - lower * lower + distance * distance) / (2f * distance);
            float bend = Mathf.Sqrt(Mathf.Max(0f, upper * upper - along * along));
            Vector3 elbowGoal = origin + axis * along + pole * bend;
            shoulder.rotation = Quaternion.FromToRotation(elbow.position - origin, elbowGoal - origin) * shoulder.rotation;
            Vector3 wristGoal = origin + axis * distance;
            elbow.rotation = Quaternion.FromToRotation(wrist.position - elbow.position, wristGoal - elbow.position) * elbow.rotation;
            AimHand(wrist, middle, palmNormal, transform.up, axis);
        }

        internal void HideInteraction()
        {
            if (InteractionOnly && rigRoot != null) rigRoot.gameObject.SetActive(false);
        }

        static Vector3 PalmNormal(List<Transform> fingers, Transform wrist, Transform middle, float side)
        {
            if (!wrist || !middle) return Vector3.zero;
            Transform thumb = fingers.Find(bone => bone.parent == wrist &&
                bone.name.IndexOf("thumb", StringComparison.OrdinalIgnoreCase) >= 0);
            if (!thumb) return Vector3.zero;
            return wrist.InverseTransformDirection(
                Vector3.Cross(middle.position - wrist.position, thumb.position - wrist.position).normalized * side);
        }

        static void AimHand(Transform wrist, Transform middle, Vector3 palmNormal,
            Vector3 direction, Vector3 palmDirection, float weight = 1f)
        {
            if (!middle || !wrist || weight <= 0f) return;
            Vector3 fingers = (middle.position - wrist.position).normalized;
            Quaternion aim = Quaternion.FromToRotation(fingers, direction);
            Vector3 normal = Vector3.ProjectOnPlane(aim * wrist.TransformDirection(palmNormal), direction);
            Vector3 desired = Vector3.ProjectOnPlane(palmDirection, direction);
            if (normal.sqrMagnitude > .001f && desired.sqrMagnitude > .001f)
                aim = Quaternion.AngleAxis(Vector3.SignedAngle(normal, desired, direction), direction) * aim;
            wrist.rotation = Quaternion.Slerp(wrist.rotation, aim * wrist.rotation, weight);
        }

        static Transform FindMiddleFinger(List<Transform> fingers, Transform wrist)
        {
            return fingers.Find(bone => bone.parent == wrist &&
                bone.name.IndexOf("middle", StringComparison.OrdinalIgnoreCase) >= 0);
        }

        void ReachFor(Transform shoulder, Transform elbow, Transform wrist, Transform middle,
            Vector3 palmNormal, Vector3 contact, Vector3 palmDirection, Vector3 fingerDirection, float side, float reach)
        {
            if (elbow == null || wrist == null) return;
            Vector3 rest = transform.TransformPoint(new Vector3(.29f * side, -.54f, .24f));
            Vector3 goal = Vector3.Lerp(rest, contact, reach);
            SolveGrip(shoulder, elbow, wrist, goal, 1f);
            ApplyElbowPole(shoulder, elbow, wrist, transform.TransformPoint(new Vector3(.46f * side, -.58f, .07f)));

            if (middle != null)
            {
                Vector3 direction = Vector3.Lerp(transform.up, fingerDirection.normalized, reach).normalized;
                AimHand(wrist, middle, palmNormal, direction, palmDirection, Mathf.Lerp(.35f, 1f, reach));
            }
        }

        void ApplyElbowPole(Transform shoulder, Transform elbow, Transform wrist, Vector3 pole)
        {
            if (shoulder == null || elbow == null || wrist == null || ElbowHintStrength <= 0f) return;
            Vector3 axis = wrist.position - shoulder.position;
            if (axis.sqrMagnitude < .000001f) return;
            axis.Normalize();
            Vector3 current = Vector3.ProjectOnPlane(elbow.position - shoulder.position, axis);
            Vector3 desired = Vector3.ProjectOnPlane(pole - shoulder.position, axis);
            if (current.sqrMagnitude < .000001f || desired.sqrMagnitude < .000001f) return;
            float angle = Vector3.SignedAngle(current, desired, axis) * ElbowHintStrength;
            shoulder.rotation = Quaternion.AngleAxis(angle, axis) * shoulder.rotation;
        }

        void CacheFingers(Transform character)
        {
            foreach (Transform bone in character.GetComponentsInChildren<Transform>(true))
            {
                string name = bone.name.ToLowerInvariant();
                bool thumb = name.Contains("thumb");
                bool finger = thumb || name.Contains("index") || name.Contains("middle") ||
                              name.Contains("ring") || name.Contains("pinky") || name.Contains("little");
                if (!finger) continue;
                float multiplier = name.Contains("index") ? IndexFingerCurl :
                                   name.Contains("middle") ? MiddleFingerCurl :
                                   name.Contains("ring") ? RingFingerCurl : LittleFingerCurl;
                // Finger bones are generally named with a .l / .r suffix on this rig.
                // Don't rotate the hand bone itself; only actual finger joints.
                if (name.EndsWith(".l"))
                {
                    leftFingers.Add(bone);
                    leftFingerRest.Add(bone.localRotation);
                    leftFingerMultiplier.Add(multiplier);
                    leftFingerIsThumb.Add(thumb);
                }
                else if (name.EndsWith(".r"))
                {
                    rightFingers.Add(bone);
                    rightFingerRest.Add(bone.localRotation);
                    rightFingerMultiplier.Add(multiplier);
                    rightFingerIsThumb.Add(thumb);
                }
            }
            if (leftFingers.Count == 0 || rightFingers.Count == 0)
                Debug.LogWarning("FAH Real Hands: no named finger joints found on one or both hands; check character bone naming.");
        }

        void PoseFingers(List<Transform> bones, List<Quaternion> rest,
            List<float> multipliers, List<bool> thumbs, float amount)
        {
            if (!CurlFingers) amount = 0f;
            Vector3 fingerAxis = FingerCurlAxis.sqrMagnitude > .0001f
                ? FingerCurlAxis.normalized : Vector3.right;
            Vector3 thumbAxis = ThumbCurlAxis.sqrMagnitude > .0001f
                ? ThumbCurlAxis.normalized : Vector3.forward;
            for (int i = 0; i < bones.Count; i++)
            {
                if (bones[i] == null) continue;
                bool thumb = thumbs[i];
                float angle = thumb ? ThumbCurlDegrees : FingerCurlDegrees * multipliers[i];
                Quaternion bend = Quaternion.AngleAxis(angle * Mathf.Clamp01(amount),
                    thumb ? thumbAxis : fingerAxis);
                bones[i].localRotation = rest[i] * bend;
            }
        }

        void SolveGrip(Transform shoulder, Transform elbow, Transform wrist, Vector3 target, float weight)
        {
            if (shoulder == null || elbow == null || wrist == null || weight <= .001f) return;
            for (int iteration = 0; iteration < GripIterations; iteration++)
            {
                RotateJointToward(elbow, wrist, target, weight);
                RotateJointToward(shoulder, wrist, target, weight);
                if ((wrist.position - target).sqrMagnitude < .0001f) break;
            }
        }

        static void RotateJointToward(Transform joint, Transform wrist, Vector3 target, float weight)
        {
            Vector3 current = wrist.position - joint.position;
            Vector3 desired = target - joint.position;
            if (current.sqrMagnitude < .000001f || desired.sqrMagnitude < .000001f) return;
            Quaternion rotation = Quaternion.FromToRotation(current, desired);
            joint.rotation = Quaternion.Slerp(Quaternion.identity, rotation, Mathf.Clamp01(weight)) * joint.rotation;
        }

        void OnDrawGizmosSelected()
        {
            if (!ShowGripTargets) return;
            Transform weapon = WeaponVisual != null ? WeaponVisual : transform;
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(weapon.TransformPoint(RightHandGrip), .045f);
            Gizmos.color = Color.magenta;
            Gizmos.DrawWireSphere(weapon.TransformPoint(LeftHandGrip), .045f);
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(weapon.TransformPoint(RightElbowHint), .055f);
            Gizmos.DrawWireSphere(weapon.TransformPoint(LeftElbowHint), .055f);
        }

        void OnDestroy()
        {
            foreach (Mesh mesh in generatedMeshes)
                if (mesh != null) Destroy(mesh);
            foreach (Material material in generatedMaterials)
                if (material != null) Destroy(material);
        }
    }
}
