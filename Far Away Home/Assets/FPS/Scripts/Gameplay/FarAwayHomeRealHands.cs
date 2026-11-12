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

        Transform rigRoot, leftUpper, rightUpper, leftForearm, rightForearm;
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
            // Magenta in URP generally indicates a missing/incompatible shader.
            // Only replace materials whose shader is actually unsupported.
            Material[] materials = skin.sharedMaterials;
            bool changed = false;
            Shader urp = Shader.Find("Universal Render Pipeline/Lit");
            if (urp == null) return;
            for (int i = 0; i < materials.Length; i++)
            {
                Material original = materials[i];
                if (original == null || original.shader == null || !original.shader.isSupported)
                {
                    Material repaired = new Material(urp);
                    repaired.name = (original != null ? original.name : "Suit") + " (URP Runtime)";
                    Color color = new Color(.18f, .23f, .3f);
                    Texture texture = null;
                    if (original != null)
                    {
                        if (original.HasProperty("_BaseColor")) color = original.GetColor("_BaseColor");
                        else if (original.HasProperty("_Color")) color = original.GetColor("_Color");
                        if (original.HasProperty("_BaseMap")) texture = original.GetTexture("_BaseMap");
                        else if (original.HasProperty("_MainTex")) texture = original.GetTexture("_MainTex");
                    }
                    repaired.SetColor("_BaseColor", color);
                    if (texture != null) repaired.SetTexture("_BaseMap", texture);
                    materials[i] = repaired;
                    generatedMaterials.Add(repaired);
                    changed = true;
                }
            }
            if (changed) skin.sharedMaterials = materials;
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
