using System.Collections.Generic;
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
        [SerializeField] Transform[] rig = new Transform[Joints.Length];
        readonly Transform[] suit = new Transform[Joints.Length];
        Renderer[] original;
        SkinnedMeshRenderer[] fitted;
        Material[] materials;
        Animator animator;
        PlayerCharacterController player;
        bool suitVisible;
        internal bool HideLifeSupport;
        bool[] originalRenderingState;
        float retryAt;
        SkinnedMeshRenderer underlayer;
        bool openHelmet;
        bool permitClosedHelmetFallback;
        float bootSoleOffset;
        Color flightFabric, flightTrim;
        Mesh[] civilianMeshes, faceMeshes;
        bool[] retainFace;

        internal static bool ShouldWear(PlayerCharacterController player) =>
            (player && player.RequiresSpacesuit) ||
            (FreeRoamEconomy.Instance && FreeRoamEconomy.Instance.Data.playerOutfit == FreeRoamEconomy.EvaSuit);

        internal static void Attach(GameObject visual, PlayerCharacterController player)
        {
            if (visual && !visual.GetComponent<FAHPlayerSpacesuit>())
                visual.AddComponent<FAHPlayerSpacesuit>().player = player;
        }

        internal static void AttachOpenHelmet(GameObject visual, Color fabric, Color trim, bool permitClosedFallback = false)
        {
            var suit = visual.AddComponent<FAHPlayerSpacesuit>();
            suit.openHelmet = true;
            suit.permitClosedHelmetFallback = permitClosedFallback;
            suit.flightFabric = fabric;
            suit.flightTrim = trim;
        }

        void LateUpdate()
        {
            if (!openHelmet && !permitClosedHelmetFallback && !ShouldWear(player))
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
            if (permitClosedHelmetFallback && transform.parent)
            {
                // Lunar companion roots follow the walkable surface. The suit soles are lower
                // than the rig's toe markers, and imported bind poses can offset the entire avatar.
                float floor = transform.parent.position.y;
                float ankle = Mathf.Min(rig[11].position.y,rig[14].position.y);
                transform.position += Vector3.up * (floor + bootSoleOffset - ankle);
            }
            SetSuitVisible(true);
        }

        void SetSuitVisible(bool visible)
        {
            if (suitVisible == visible) return;
            suitVisible = visible;
            foreach (var renderer in fitted)
                if (renderer) renderer.enabled = visible && !(HideLifeSupport && renderer.name == "EVA equipment");
            if (underlayer) underlayer.enabled = visible;
            for (int i = 0; i < original.Length; i++)
            {
                var renderer = original[i];
                if (!renderer) continue;
                if (visible) originalRenderingState[i] = renderer.forceRenderingOff;
                bool retain = openHelmet && retainFace[i];
                renderer.forceRenderingOff = (visible && !retain) || originalRenderingState[i];
                if (retain && faceMeshes[i] && renderer is SkinnedMeshRenderer skin)
                    skin.sharedMesh = visible ? faceMeshes[i] : civilianMeshes[i];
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
            bootSoleOffset = Rest[11].y * height * Mathf.Abs(transform.lossyScale.y);
            original = GetComponentsInChildren<SkinnedMeshRenderer>(true);
            originalRenderingState = new bool[original.Length];
            float collarLimit = 0f;
            Vector3 shoulderCenter = default;
            Transform neckBone = null;
            if (openHelmet)
            {
                shoulderCenter = GetShoulderCenter();
                neckBone = animator.GetBoneTransform(HumanBodyBones.Neck);
                Vector3 neck = neckBone ? neckBone.position : Vector3.Lerp(shoulderCenter, rig[2].position, .54f);
                Vector3 seal = Vector3.Lerp(neck, rig[2].position, .45f);
                float bodyScale = Vector3.Distance(rig[3].position, rig[6].position) / .35f;
                // Keep the head above the seal without leaving broad patches of the old shoulders.
                if (!TryPrepareExposedFace(seal - transform.up * (.022f * bodyScale)))
                {
                    // Exposed lunar characters still need a fitted pressure suit if the
                    // imported face cannot be safely separated from the body mesh.
                    if (!permitClosedHelmetFallback)
                    {
                        enabled = false;
                        return false;
                    }
                    openHelmet = false;
                    Debug.LogWarning("Pressure suit face separation unavailable; using the closed helmet for " + name,this);
                }
                else
                {
                    Vector3 collar = Vector3.Lerp(shoulderCenter, neck, .47f);
                    collarLimit = Rest[1].y +
                        transform.InverseTransformVector(collar - OpenSuitChestPosition()).y / height;
                }
            }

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
                var keep = openHelmet ? new bool[vertices.Length] : null;
                for (int j = 0; j < vertices.Length; j++)
                {
                    Vector3 p = toModel.MultiplyPoint3x4(vertices[j]);
                    p = new Vector3(p.x * depthDirection, p.y - sourceBounds.min.y, p.z * depthDirection)
                        / sourceBounds.size.y;
                    var weight = piece == body ? Weights(p, openHelmet) : Blend(1, 1, 0f);
                    if (openHelmet)
                    {
                        // Cut the helmet in the source pose, then fit the remaining garment to this actor.
                        keep[j] = p.y < (piece == body ? .829f : .804f);
                        Vector3 seam = Rest[weight.boneIndex0] * weight.weight0 + Rest[weight.boneIndex1] * weight.weight1;
                        p.x = Mathf.Lerp(seam.x, p.x, .78f);
                        p.z = Mathf.Lerp(seam.z, p.z, piece == body ? .83f : .68f);
                        float collarBlend = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.68f, .823f, p.y));
                        p.y -= .024f * collarBlend;
                        if (weight.boneIndex0 == 1 && weight.weight0 >= .99f && p.y > collarLimit)
                            p.y = collarLimit + (p.y - collarLimit) * .24f;
                    }
                    vertices[j] = p * height;
                    weights[j] = weight;
                    if (j < normals.Length)
                    {
                        Vector3 n = toModel.MultiplyVector(normals[j]).normalized;
                        normals[j] = new Vector3(n.x * depthDirection, n.y, n.z * depthDirection);
                    }
                }
                if (openHelmet) KeepSuitTriangles(mesh, keep);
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
                        if (openHelmet || permitClosedHelmetFallback)
                        {
                            if (material.name.StartsWith("01") || material.name.StartsWith("02"))
                                replacement.color = flightFabric;
                            else if (material.name.StartsWith("03") || material.name.StartsWith("09"))
                                replacement.color = flightTrim;
                        }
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
            var fittedMaterials = new List<Material>(converted.Values);
            if (openHelmet && lit)
            {
                var fabric = new Material(lit) { name = "Flight suit pressure fabric",
                    color = Color.Lerp(flightFabric, new Color(.13f, .16f, .17f), .48f) };
                fabric.SetFloat("_Smoothness", .14f);
                underlayer = BuildPressureUnderlayer(shoulderCenter, neckBone, fabric);
                fittedMaterials.Add(fabric);
            }
            materials = fittedMaterials.ToArray();
            return true;
        }

        SkinnedMeshRenderer BuildPressureUnderlayer(Vector3 shoulders, Transform neckBone, Material material)
        {
            // A continuous pressure garment bridges the trimmed helmet opening and the original face.
            Vector3 up = transform.up;
            Vector3 forward = transform.forward;
            float halfShoulders = Vector3.Distance(rig[3].position, rig[6].position) * .5f;
            float scale = halfShoulders / .175f;
            Vector3 neck = neckBone ? neckBone.position : Vector3.Lerp(shoulders, rig[2].position, .54f);
            Vector3 seal = Vector3.Lerp(neck, rig[2].position, .45f);
            // Allow clearance over the flared neck of the separate Mara head.
            bool wideSeal=permitClosedHelmetFallback && System.Array.Exists(original,r=>r && r.name=="head_01");
            const int around = 24;
            var rings = new (Vector3 Center, float Width, float Depth, BoneWeight Weight)[]
            {
                (shoulders - up * (.33f * scale), .090f, .075f, Blend(0, 0, 0)),
                (shoulders - up * (.23f * scale) + forward * (.016f * scale), .132f, .105f, Blend(0, 0, 0)),
                (shoulders - up * (.112f * scale) + forward * (.012f * scale), .151f, .097f, Blend(0, 0, 0)),
                (shoulders - up * (.047f * scale) + forward * (.006f * scale), .166f, .083f, Blend(0, 1, .10f)),
                (Vector3.Lerp(shoulders, neck, .47f), .102f, wideSeal ? .09f : .069f, Blend(0, 1, .40f)),
                (neck, wideSeal ? .081f : .070f, wideSeal ? .078f : .060f, Blend(1, 1, 0)),
                (seal, .056f, .052f, Blend(1, 2, .40f)),
                (seal + up * (.017f * scale), .044f, .039f, Blend(1, 2, .55f)),
            };

            var vertices = new List<Vector3>(rings.Length * around + 2);
            var triangles = new List<int>((rings.Length - 1) * around * 6 + around * 6);
            var weights = new List<BoneWeight>(vertices.Capacity);
            for (int ring = 0; ring < rings.Length; ring++)
            {
                var profile = rings[ring];
                for (int j = 0; j < around; j++)
                {
                    float angle = j * (2f * Mathf.PI / around);
                    Vector3 rim = transform.right * (Mathf.Cos(angle) * profile.Width) +
                        forward * (Mathf.Sin(angle) * profile.Depth);
                    vertices.Add(transform.InverseTransformPoint(profile.Center + rim * scale));
                    weights.Add(profile.Weight);
                    if (ring == 0) continue;
                    int bottom = (ring - 1) * around;
                    int next = (j + 1) % around;
                    triangles.Add(bottom + j);
                    triangles.Add(bottom + around + j);
                    triangles.Add(bottom + next);
                    triangles.Add(bottom + next);
                    triangles.Add(bottom + around + j);
                    triangles.Add(bottom + around + next);
                }
            }

            // Close both ends so the garment has no visible interior from close camera angles.
            int lowerCap = vertices.Count;
            int upperCap = lowerCap + 1;
            int topRing = (rings.Length - 1) * around;
            vertices.Add(transform.InverseTransformPoint(rings[0].Center));
            vertices.Add(transform.InverseTransformPoint(rings[^1].Center));
            weights.Add(rings[0].Weight);
            weights.Add(rings[^1].Weight);
            for (int j = 0; j < around; j++)
            {
                int next = (j + 1) % around;
                triangles.Add(lowerCap);
                triangles.Add(j);
                triangles.Add(next);
                triangles.Add(upperCap);
                triangles.Add(topRing + next);
                triangles.Add(topRing + j);
            }

            var mesh = new Mesh { name = "Continuous flight underlayer" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            var bones = new[] { rig[1], neckBone ? neckBone : rig[1], rig[2] };
            var bindPoses = new Matrix4x4[bones.Length];
            for (int i = 0; i < bones.Length; i++)
                bindPoses[i] = bones[i].worldToLocalMatrix * transform.localToWorldMatrix;
            mesh.bindposes = bindPoses;
            mesh.boneWeights = weights.ToArray();

            var part = new GameObject("Flight suit · closed neck and shoulders");
            part.transform.SetParent(transform, false);
            var renderer = part.AddComponent<SkinnedMeshRenderer>();
            renderer.sharedMesh = mesh;
            renderer.sharedMaterial = material;
            renderer.bones = bones;
            renderer.localBounds = mesh.bounds;
            renderer.updateWhenOffscreen = true;
            return renderer;
        }

        bool TryPrepareExposedFace(Vector3 facePlane)
        {
            civilianMeshes = new Mesh[original.Length];
            faceMeshes = new Mesh[original.Length];
            retainFace = new bool[original.Length];
            Vector3 up = transform.up;
            var baked = new Mesh();
            bool faceFound = false, unreadableFace = false;
            bool combinedHead = permitClosedHelmetFallback &&
                System.Array.Exists(original, r => r is SkinnedMeshRenderer body && body && body.sharedMesh && body.sharedMesh.name == "generic_base");
            bool separateHead = permitClosedHelmetFallback &&
                System.Array.Exists(original, r => r && r.name == "head_01" && r.enabled && r.gameObject.activeInHierarchy);
            for (int i = 0; i < original.Length; i++)
            {
                if (original[i] is not SkinnedMeshRenderer skin || !skin.sharedMesh ||
                    !skin.enabled || !skin.gameObject.activeInHierarchy || skin.forceRenderingOff)
                    continue;
                string meshName = skin.sharedMesh.name;
                // Mara has a separate head and facial parts. Slicing these by a world-space
                // collar plane can discard the face while leaving just the hair visible.
                if (separateHead)
                {
                    retainFace[i] = skin.name is "head_01" or "eye_left" or "eye_right" or "eyelashes_left"
                        or "eyelashes_right" or "hair" or "teeth_down" or "teeth_up" or "tongue";
                    faceFound |= skin.name == "head_01";
                    continue;
                }
                if (combinedHead)
                {
                    if (meshName != "generic_base")
                    {
                        retainFace[i] = skin.name is "eyebrow006" or "eyelashes01" or "high-poly"
                            or "teeth_base" or "tongue01" or "short04";
                        continue;
                    }
                    // MakeHuman's body and face share a skin. Bone membership stays stable
                    // across importer scales, retargeting and the current walk animation.
                    if (!skin.sharedMesh.isReadable) continue;
                    var bones = skin.bones;
                    var neck = System.Array.Find(bones, bone => bone && bone.name == "neck01");
                    if (!neck) continue;
                    var facial = System.Array.ConvertAll(bones, bone => bone && bone.IsChildOf(neck));
                    var weights = skin.sharedMesh.boneWeights;
                    if (weights.Length != skin.sharedMesh.vertexCount) continue;
                    var mask = System.Array.ConvertAll(weights, weight => facial[weight.boneIndex0]);
                    var head = Instantiate(skin.sharedMesh);
                    head.name = "Kai · head and neck";
                    if (!KeepSuitTriangles(head,mask))
                    {
                        ReleaseGenerated(head);
                        continue;
                    }
                    civilianMeshes[i] = skin.sharedMesh;
                    faceMeshes[i] = head;
                    retainFace[i] = faceFound = true;
                    continue;
                }
                if (meshName.Contains("worksuit", System.StringComparison.OrdinalIgnoreCase) ||
                    meshName.Contains("casualsuit", System.StringComparison.OrdinalIgnoreCase))
                    continue;

                skin.BakeMesh(baked);
                var posed = baked.vertices;
                if (posed.Length != skin.sharedMesh.vertexCount) continue;
                var keep = new bool[posed.Length];
                int above = 0;
                for (int v = 0; v < posed.Length; v++)
                {
                    keep[v] = Vector3.Dot(skin.transform.TransformPoint(posed[v]) - facePlane, up) >= 0f;
                    if (keep[v]) above++;
                }
                if (above == 0) continue;
                if (above == posed.Length)
                {
                    retainFace[i] = true;
                    faceFound |= meshName.Contains("face", System.StringComparison.OrdinalIgnoreCase) ||
                        skin.name.Contains("face", System.StringComparison.OrdinalIgnoreCase);
                    continue;
                }
                // Some rigs share one mesh between the face and torso. Keep the head
                // triangles and blend shapes on the original renderer in that case.
                if (!skin.sharedMesh.isReadable)
                {
                    unreadableFace = true;
                    continue;
                }
                var headOnly = Instantiate(skin.sharedMesh);
                headOnly.name = "Exposed face · " + skin.sharedMesh.name;
                if (!KeepSuitTriangles(headOnly, keep))
                {
                    ReleaseGenerated(headOnly);
                    continue;
                }
                retainFace[i] = true;
                faceFound = true;
                civilianMeshes[i] = skin.sharedMesh;
                faceMeshes[i] = headOnly;
            }
            ReleaseGenerated(baked);
            return faceFound && !unreadableFace;
        }

        static bool KeepSuitTriangles(Mesh mesh, bool[] keep)
        {
            bool any = false;
            for (int part = 0; part < mesh.subMeshCount; part++)
            {
                int[] indices = mesh.GetTriangles(part);
                var visible = new List<int>(indices.Length);
                for (int i = 0; i < indices.Length; i += 3)
                {
                    if (!keep[indices[i]] || !keep[indices[i + 1]] || !keep[indices[i + 2]]) continue;
                    visible.Add(indices[i]);
                    visible.Add(indices[i + 1]);
                    visible.Add(indices[i + 2]);
                }
                any |= visible.Count > 0;
                mesh.SetTriangles(visible, part, false);
            }
            return any;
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

        static BoneWeight Weights(Vector3 p, bool openHelmet)
        {
            if (p.y > .74f && Mathf.Abs(p.x) < .153f)
                return openHelmet ? Blend(1, 1, 0f) : Blend(1, 2, Mathf.InverseLerp(.75f, .815f, p.y));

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

        Vector3 GetShoulderCenter() => (rig[3].position + rig[6].position) * .5f;

        Vector3 OpenSuitChestPosition()
        {
            // Different humanoid avatars map Chest to different spine joints. The
            // armored breastplate sits at a consistent distance below their shoulders.
            return Vector3.Lerp(rig[0].position, GetShoulderCenter(), .74f);
        }

        void UpdateJoints()
        {
            Vector3 hipsToChest = openHelmet ? OpenSuitChestPosition() : rig[1].position;
            for (int i = 0; i < suit.Length; i++)
            {
                Vector3 joint = i == 1 ? hipsToChest : rig[i].position;
                int child = DirectionJoint[i];
                Quaternion rotation = Quaternion.identity;
                if (child >= 0)
                    rotation = Quaternion.FromToRotation(Rest[child] - Rest[i],
                        transform.InverseTransformDirection((child == 1 ? hipsToChest : rig[child].position) - joint));
                else if (i is 5 or 8)
                    rotation = suit[i - 1].localRotation;
                else if (i == 2)
                    rotation = suit[1].localRotation;
                suit[i].SetLocalPositionAndRotation(transform.InverseTransformPoint(joint), rotation);
            }
        }

        void OnDisable()
        {
            if (fitted != null) SetSuitVisible(false);
        }

        static void ReleaseGenerated(Object asset)
        {
            if (Application.isPlaying) Destroy(asset);
            else DestroyImmediate(asset);
        }

#if UNITY_EDITOR
        internal bool PreviewFit()
        {
            if (Application.isPlaying) return false;
            LateUpdate();
            return suitVisible;
        }
#endif

        void OnDestroy()
        {
            if (fitted != null)
                foreach (var renderer in fitted)
                    if (renderer) ReleaseGenerated(renderer.sharedMesh);
            if (underlayer) ReleaseGenerated(underlayer.sharedMesh);
            if (faceMeshes != null)
                foreach (var mesh in faceMeshes)
                    if (mesh) ReleaseGenerated(mesh);
            if (materials != null)
                foreach (var material in materials)
                    if (material) ReleaseGenerated(material);
        }
    }

    // Remains on the weapon socket so the gloves follow recoil, aiming and melee swings.
    internal sealed class FAHFirstPersonSpacesuit : MonoBehaviour
    {
        PlayerWeaponsManager weapons;
        PlayerCharacterController player;
        Material shell, glove;
        static readonly Color SuitSleeveColor = new(.78f, .73f, .64f);
        static readonly Color StandardSleeveColor = new(.055f, .085f, .13f);
        static readonly Color JacketSleeveColor = new(.18f, .40f, .43f);

        internal static void Attach(PlayerWeaponsManager manager)
        {
            if (!manager.WeaponParentSocket) return;
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader || !shader.isSupported) return;

            var brushed=FAHQuality.Enabled && FAHQuality.Level>=FAHQuality.Tier.Medium ? Resources.Load<Shader>("FAHBrushed") : null;
            if(brushed && brushed.isSupported)shader=brushed;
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
                economy && economy.Data.playerOutfit == FreeRoamEconomy.FieldJacket
                    ? FreeRoamEconomy.PlayerJacketColor(JacketSleeveColor) : StandardSleeveColor;
            var equipped = weapons ? weapons.GetActiveWeapon() : null;
            bool visible = equipped && weapons.WeaponCamera && weapons.WeaponCamera.isActiveAndEnabled &&
                (!equipped.TryGetComponent<ImportedFPSWeapon>(out var animated) || !animated.HasHands);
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
