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

        Transform rigRoot, leftUpper, rightUpper, leftForearm, rightForearm, leftWrist, rightWrist;
        Quaternion leftUpperRest, rightUpperRest, leftForearmRest, rightForearmRest;
        readonly List<Mesh> generatedMeshes = new List<Mesh>();
        readonly List<Material> generatedMaterials = new List<Material>();
        float scanBlend;
        bool ready;

        void Start()
        {
            if (!EnableRealHands || CharacterPrefab == null) return;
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
                return;
            }
            leftUpperRest = leftUpper.localRotation;
            rightUpperRest = rightUpper.localRotation;
            if (leftForearm != null) leftForearmRest = leftForearm.localRotation;
            if (rightForearm != null) rightForearmRest = rightForearm.localRotation;
            FarAwayHomeWeaponVisor visor = GetComponent<FarAwayHomeWeaponVisor>();
            if (visor != null) visor.UseProceduralHands = false;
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
            if (!ready || !EnableRealHands) return;
            rigRoot.localPosition = RigPosition;
            rigRoot.localEulerAngles = RigRotation;
            rigRoot.localScale = Vector3.one * RigScale;
            bool scan = Input.GetKey(KeyCode.Q) || Input.GetKey(KeyCode.JoystickButton2);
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
                SolveGrip(rightUpper, rightForearm, rightWrist, weapon.TransformPoint(RightHandGrip), GripStrength);
                SolveGrip(leftUpper, leftForearm, leftWrist, weapon.TransformPoint(LeftHandGrip), GripStrength * (1f - scanBlend));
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
