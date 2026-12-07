using Unity.FPS.Gameplay;
using UnityEngine.Rendering;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    // Binds the supplied static astronaut to the humanoid that already drives the player visual.
    [DefaultExecutionOrder(1100)]
    internal sealed class FAHPlayerSpacesuit : MonoBehaviour
    {
        static readonly HumanBodyBones[] Joints =
        {
            HumanBodyBones.Hips, HumanBodyBones.Chest, HumanBodyBones.Head,
            HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand,
            HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand,
            HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot,
            HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot
        };

        // Joint locations in the original suit's standing pose, as fractions of its height.
        static readonly Vector3[] Rest =
        {
            new(0,.465f,0), new(0,.66f,0), new(0,.802f,0),
            new(-.139f,.738f,0), new(-.225f,.60f,.007f), new(-.273f,.495f,.019f),
            new(.139f,.738f,0), new(.225f,.60f,.007f), new(.273f,.495f,.019f),
            new(-.084f,.438f,0), new(-.101f,.267f,.014f), new(-.104f,.072f,.008f),
            new(.084f,.438f,0), new(.101f,.267f,.014f), new(.104f,.072f,.008f)
        };

        static readonly int[] DirectionJoint = { 1, 2, -1, 4, 5, -1, 7, 8, -1, 10, 11, -1, 13, 14, -1 };
        static GameObject source;
        readonly Transform[] rig = new Transform[Joints.Length];
        readonly Transform[] suit = new Transform[Joints.Length];
        Renderer[] original;
        SkinnedMeshRenderer[] fitted;
        Material[] materials;
        Animator animator;
        PlayerCharacterController player;
        bool suitVisible;
        bool[] originalRenderingState;
        float retryAt;

        internal static bool ShouldWear(PlayerCharacterController player) =>
            (player && player.RequiresSpacesuit) ||
            (FreeRoamEconomy.Instance && FreeRoamEconomy.Instance.Data.playerOutfit == FreeRoamEconomy.EvaSuit);

        internal static void Attach(GameObject visual, PlayerCharacterController player)
        {
            if (visual && !visual.GetComponent<FAHPlayerSpacesuit>())
                visual.AddComponent<FAHPlayerSpacesuit>().player = player;
        }

        void LateUpdate()
        {
            if (!ShouldWear(player))
            {
                if (fitted != null) SetSuitVisible(false);
                return;
            }

            if (fitted == null)
            {
                if (Time.unscaledTime < retryAt) return;
                retryAt = Time.unscaledTime + .2f;
                if (!TryFit()) return;
            }

            UpdateJoints();
            SetSuitVisible(true);
        }

        void SetSuitVisible(bool visible)
        {
            if (suitVisible == visible) return;
            suitVisible = visible;
            foreach (var renderer in fitted)
                if (renderer) renderer.enabled = visible;
            for (int i = 0; i < original.Length; i++)
            {
                var renderer = original[i];
                if (!renderer) continue;
                if (visible) originalRenderingState[i] = renderer.forceRenderingOff;
                renderer.forceRenderingOff = visible || originalRenderingState[i];
            }
        }

        bool TryFit()
        {
            animator = GetComponentInChildren<Animator>(true);
            if (!animator || !animator.avatar || !animator.avatar.isValid || !animator.isHuman) return false;
            for (int i = 0; i < Joints.Length; i++)
            {
                rig[i] = animator.GetBoneTransform(Joints[i]);
                if (!rig[i] && Joints[i] == HumanBodyBones.Chest)
                    rig[i] = animator.GetBoneTransform(HumanBodyBones.Spine);
                if (!rig[i]) return false;
            }
            if (!source) source = Resources.Load<GameObject>("Astronaut");
            if (!source) return false;
            var pieces = source.GetComponentsInChildren<MeshFilter>(true);
            if (pieces.Length == 0) return false;
            foreach (var piece in pieces)
                if (!piece.sharedMesh || !piece.sharedMesh.isReadable) return false;

            var body = pieces[0];
            foreach (var piece in pieces)
                if (piece.sharedMesh.vertexCount > body.sharedMesh.vertexCount) body = piece;
            var sourceBounds = ModelBounds(body);
            if (sourceBounds.size.y < .01f) return false;
            float depthDirection = 1f;
            foreach (var piece in pieces)
                if (piece != body && ModelBounds(piece).center.z > sourceBounds.center.z)
                    depthDirection = -1f;
            float height = (Vector3.Distance(rig[0].position, rig[2].position) +
                            Vector3.Distance(rig[9].position, rig[10].position) +
                            Vector3.Distance(rig[10].position, rig[11].position) + .24f) /
                           Mathf.Max(.001f, transform.lossyScale.y);
            original = GetComponentsInChildren<SkinnedMeshRenderer>(true);
            originalRenderingState = new bool[original.Length];

            var bindPoses = new Matrix4x4[Joints.Length];
            for (int i = 0; i < suit.Length; i++)
            {
                suit[i] = new GameObject("Suit " + Joints[i]).transform;
                suit[i].SetParent(transform, false);
                bindPoses[i] = Matrix4x4.Translate(-Rest[i] * height);
            }
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var converted = new System.Collections.Generic.Dictionary<Material, Material>();
            fitted = new SkinnedMeshRenderer[pieces.Length];
            for (int i = 0; i < pieces.Length; i++)
            {
                var piece = pieces[i];
                var mesh = Instantiate(piece.sharedMesh);
                mesh.name = "Fitted astronaut " + piece.name;
                Matrix4x4 toModel = source.transform.worldToLocalMatrix * piece.transform.localToWorldMatrix;
                var vertices = mesh.vertices;
                var normals = mesh.normals;
                var weights = new BoneWeight[vertices.Length];
                for (int j = 0; j < vertices.Length; j++)
                {
                    Vector3 p = toModel.MultiplyPoint3x4(vertices[j]);
                    p = new Vector3(p.x * depthDirection, p.y - sourceBounds.min.y, p.z * depthDirection)
                        / sourceBounds.size.y;
                    vertices[j] = p * height;
                    weights[j] = piece == body ? Weights(p) : Blend(1, 1, 0f);
                    if (j < normals.Length)
                    {
                        Vector3 n = toModel.MultiplyVector(normals[j]).normalized;
                        normals[j] = new Vector3(n.x * depthDirection, n.y, n.z * depthDirection);
                    }
                }
                mesh.vertices = vertices;
                mesh.normals = normals;
                mesh.boneWeights = weights;
                mesh.bindposes = bindPoses;
                mesh.RecalculateBounds();
                var part = new GameObject(piece == body ? "Player EVA suit" : "EVA equipment");
                part.transform.SetParent(transform, false);
                var skinned = part.AddComponent<SkinnedMeshRenderer>();
                skinned.sharedMesh = mesh;
                skinned.bones = suit;
                skinned.localBounds = new Bounds(Vector3.up * (height * .5f), Vector3.one * height * 2f);
                skinned.updateWhenOffscreen = true;
                var assigned = piece.GetComponent<MeshRenderer>().sharedMaterials;
                for (int j = 0; lit && j < assigned.Length; j++)
                {
                    var material = assigned[j];
                    if (!material) continue;
                    if (!converted.TryGetValue(material, out var replacement))
                    {
                        replacement = new Material(lit) { name = material.name, color = material.color };
                        if (material.name.Contains("Visor"))
                        {
                            replacement.SetFloat("_Metallic", .78f);
                            replacement.SetFloat("_Smoothness", .83f);
                        }
                        converted.Add(material, replacement);
                    }
                    assigned[j] = replacement;
                }
                skinned.sharedMaterials = assigned;
                fitted[i] = skinned;
            }
            materials = new Material[converted.Count];
            converted.Values.CopyTo(materials, 0);
            return true;
        }

        static Bounds ModelBounds(MeshFilter part)
        {
            Matrix4x4 matrix = source.transform.worldToLocalMatrix * part.transform.localToWorldMatrix;
            var bounds = part.sharedMesh.bounds;
            var result = new Bounds(matrix.MultiplyPoint3x4(bounds.center), Vector3.zero);
            for (int x = -1; x <= 1; x += 2)
                for (int y = -1; y <= 1; y += 2)
                    for (int z = -1; z <= 1; z += 2)
                        result.Encapsulate(matrix.MultiplyPoint3x4(bounds.center +
                            Vector3.Scale(bounds.extents, new Vector3(x, y, z))));
            return result;
        }

        static BoneWeight Weights(Vector3 p)
        {
            if (p.y > .74f && Mathf.Abs(p.x) < .153f)
                return Blend(1, 2, Mathf.InverseLerp(.75f, .815f, p.y));

            float side = Mathf.Abs(p.x);
            float sleeve = Mathf.InverseLerp(.123f, .173f, side);
            if (sleeve > 0f && p.y > .427f)
            {
                int arm = p.x < 0f ? 3 : 6;
                float armLength = Vector3.Dot(p - Rest[arm], (Rest[arm + 2] - Rest[arm]).normalized);
                if (sleeve < 1f) return Blend(1, arm, sleeve);
                if (armLength < .175f)
                    return Blend(arm, arm + 1, Mathf.InverseLerp(.110f, .175f, armLength));
                return Blend(arm + 1, arm + 2, Mathf.InverseLerp(.232f, .287f, armLength));
            }
            if (p.y > .455f) return Blend(0, 1, Mathf.InverseLerp(.49f, .66f, p.y));
            int leg = p.x < 0f ? 9 : 12;
            if (p.y > .352f) return Blend(leg, 0, Mathf.InverseLerp(.352f, .455f, p.y));
            if (p.y > .245f) return Blend(leg + 1, leg, Mathf.InverseLerp(.245f, .303f, p.y));
            return Blend(leg + 2, leg + 1, Mathf.InverseLerp(.075f, .122f, p.y));
        }

        static BoneWeight Blend(int first, int second, float weight) => new BoneWeight
        {
            boneIndex0 = weight > .5f ? second : first,
            boneIndex1 = weight > .5f ? first : second,
            weight0 = Mathf.Max(weight, 1f - weight),
            weight1 = Mathf.Min(weight, 1f - weight)
        };

        void UpdateJoints()
        {
            for (int i = 0; i < suit.Length; i++)
            {
                int child = DirectionJoint[i];
                Quaternion rotation = Quaternion.identity;
                if (child >= 0)
                    rotation = Quaternion.FromToRotation(Rest[child] - Rest[i],
                        transform.InverseTransformDirection(rig[child].position - rig[i].position));
                else if (i is 5 or 8)
                    rotation = suit[i - 1].localRotation;
                else if (i == 2)
                    rotation = suit[1].localRotation;
                suit[i].SetLocalPositionAndRotation(transform.InverseTransformPoint(rig[i].position), rotation);
            }
        }

        void OnDisable()
        {
            if (fitted != null) SetSuitVisible(false);
        }

        void OnDestroy()
        {
            if (fitted != null)
                foreach (var renderer in fitted)
                    if (renderer) Destroy(renderer.sharedMesh);
            if (materials != null)
                foreach (var material in materials)
                    if (material) Destroy(material);
        }
    }

    // Remains on the weapon socket so the gloves follow recoil, aiming and melee swings.
    internal sealed class FAHFirstPersonSpacesuit : MonoBehaviour
    {
        PlayerWeaponsManager weapons;
        PlayerCharacterController player;
        Material shell, glove;
        static readonly Color SuitSleeveColor = new(.78f, .73f, .64f);
        static readonly Color StandardSleeveColor = new(.39f, .35f, .32f);
        static readonly Color JacketSleeveColor = new(.18f, .40f, .43f);

        internal static void Attach(PlayerWeaponsManager manager)
        {
            if (!manager.WeaponParentSocket) return;
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader || !shader.isSupported) return;

            var root = new GameObject("EVA sleeves and gloves");
            root.transform.SetParent(manager.WeaponParentSocket, false);
            var sleeves = root.AddComponent<FAHFirstPersonSpacesuit>();
            sleeves.weapons = manager;
            sleeves.player = manager.GetComponentInParent<PlayerCharacterController>();
            sleeves.shell = new Material(shader) { color = StandardSleeveColor };
            sleeves.glove = new Material(shader) { color = new Color(.095f, .105f, .115f) };
            int layer = Mathf.RoundToInt(Mathf.Log(manager.FpsWeaponLayer.value, 2));
            if (layer is < 0 or > 31) layer = manager.WeaponParentSocket.gameObject.layer;
            sleeves.Arm("Right", new Vector3(.105f, -.205f, -.26f),
                new Vector3(.015f, -.078f, .025f), layer);
            sleeves.Arm("Left", new Vector3(-.25f, -.205f, -.19f),
                new Vector3(-.064f, -.059f, .215f), layer);
        }

        void Arm(string side, Vector3 elbow, Vector3 wrist, int layer)
        {
            Vector3 axis = wrist - elbow;
            Quaternion rotation = Quaternion.FromToRotation(Vector3.up, axis);
            Part(side + " EVA sleeve", (wrist + elbow) * .5f, rotation,
                new Vector3(.122f, axis.magnitude * .50f, .115f), shell, layer);
            Part(side + " EVA cuff", wrist - axis.normalized * .035f, rotation,
                new Vector3(.105f, .045f, .106f), glove, layer);
            Part(side + " EVA glove", wrist + Vector3.forward * .026f, rotation,
                new Vector3(.089f, .058f, .082f), glove, layer);
        }

        void Part(string label, Vector3 position, Quaternion rotation, Vector3 scale, Material material, int layer)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            part.name = label;
            part.layer = layer;
            part.transform.SetParent(transform, false);
            part.transform.SetLocalPositionAndRotation(position, rotation);
            part.transform.localScale = scale;
            var shape = part.GetComponent<Collider>();
            shape.enabled = false;
            Destroy(shape);
            var renderer = part.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        void LateUpdate()
        {
            var economy = FreeRoamEconomy.Instance;
            shell.color = FAHPlayerSpacesuit.ShouldWear(player) ? SuitSleeveColor :
                economy && economy.Data.playerOutfit == FreeRoamEconomy.FieldJacket ? JacketSleeveColor : StandardSleeveColor;
            bool visible = weapons && weapons.WeaponCamera && weapons.WeaponCamera.isActiveAndEnabled &&
                weapons.GetActiveWeapon();
            foreach (Transform part in transform)
                if (part.gameObject.activeSelf != visible) part.gameObject.SetActive(visible);
        }

        void OnDestroy()
        {
            if (shell) Destroy(shell);
            if (glove) Destroy(glove);
        }
    }
}
