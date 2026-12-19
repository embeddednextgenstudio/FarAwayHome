using System;
using System.Collections.Generic;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    public sealed partial class CompanionBedSleep
    {
        internal const int StoreTraining = 3, StoreSkirt = 4, StorePlum = 5, StoreIvory = 6;
        internal const int StoreSlateJacket = 7, StoreRussetJacket = 8, StoreSageJacket = 9;
        internal string WardrobeName => MaximeVoice.IsMaxime(this) ? "Maxime" : CompanionName;
        internal int WornStoreFit => m_UmaWardrobe ? m_UmaWardrobe.CurrentOutfit : storeOutfit;

        readonly Dictionary<(Material Source, Color Tint, bool Jacket), Material> storeFabrics = new();
        [SerializeField, Range(8f, 64f)] float storeFabricDetailTiling = 24f;
        readonly Dictionary<(Material Source, Color Tint), Material> lingerieFabrics = new();
        Material shopOriginalTop, shopOriginalPants;
        Material[] storeLowerMaterials;
        bool storePantsVisible, storeLowerVisible, storeRemovedBoots;
        SkinnedMeshRenderer storeSkirt;
        SkinnedMeshRenderer fittedLingerie;
        readonly List<(Renderer Part, bool Enabled)> lingerieHidden = new();
        int storeOutfit;

        static readonly Color TrainingCloth = new(.31f, .36f, .45f);
        static readonly Color SkirtCloth = new(.65f, .40f, .46f);
        static readonly Color PlumCloth = new(.49f, .25f, .42f);
        static readonly Color IvoryCloth = new(.91f, .85f, .73f);
        static readonly Color LingerieSkin = new Color32(163, 134, 109, 255);

        internal bool CanWearStoreOutfit(int choice)
        {
            if (m_UmaWardrobe) return m_UmaWardrobe.CanWearStoreOutfit(choice);
            if (!HomeTop || !HomePants) return false;
            bool separate = HomePants != HomeTop;
            bool fittedShorts = separate && BaseLayerLowerBody && BaseLayerLowerBody.sharedMesh &&
                BaseLayerLowerBody.sharedMaterials.Length >= 2 && BaseLayerLowerBody.sharedMaterials[1];
            return choice switch
            {
                0 => true,
                1 => CasualTop && (!separate || CasualPants),
                StoreTraining => separate && BaseLayerTop && CasualPants,
                StoreSkirt => fittedShorts && CasualTop && (storeSkirt || TrySkirtRig(out _, out _, out _, out _, out _)),
                StorePlum or StoreIvory => fittedShorts && FittedLingerieMesh,
                StoreSlateJacket or StoreRussetJacket or StoreSageJacket => separate && HomeTop.sharedMaterial,
                _ => false,
            };
        }

        internal bool ApplyPurchasedOutfit(int choice)
        {
            if (VehicleSeated || IsSeparated || !CanWearStoreOutfit(choice)) return false;
            if (m_UmaWardrobe)
            {
                m_UmaWardrobe.SetOutfit(choice, shoes: choice != StorePlum && choice != StoreIvory);
                return true;
            }
            if (choice == StoreSkirt && !storeSkirt && !CreateStoreSkirt()) return false;
            if (choice is StorePlum or StoreIvory && !fittedLingerie && !CreateFittedLingerie()) return false;

            if (m_WearingHomeClothes) RestoreUniform();
            else RestoreBaseLayer();
            RestoreStoreFit();
            if (choice == 0) return true;

            shopOriginalTop = HomeTop.sharedMaterial;
            shopOriginalPants = HomePants.sharedMaterial;
            storeOutfit = choice;
            switch (choice)
            {
                case 1:
                    HomeTop.sharedMaterial = CasualTop;
                    if (HomePants != HomeTop) HomePants.sharedMaterial = CasualPants;
                    break;
                case StoreTraining:
                    HomeTop.sharedMaterial = StoreFabric(BaseLayerTop, TrainingCloth);
                    HomePants.sharedMaterial = StoreFabric(CasualPants, TrainingCloth);
                    break;
                case StoreSkirt:
                    HomeTop.sharedMaterial = CasualTop;
                    ShowFittedShorts();
                    storeSkirt.enabled = true;
                    break;
                case StorePlum:
                case StoreIvory:
                    Color tone = choice == StorePlum ? PlumCloth : IvoryCloth;
                    ShowFittedLingerie(tone);
                    storeRemovedBoots = !m_BootsOff && HomeBoots != null && HomeBoots.Length > 0;
                    if (storeRemovedBoots)
                    {
                        RemoveBoots();
                        SetSocksVisible(false);
                    }
                    break;
                case StoreSlateJacket:
                case StoreRussetJacket:
                case StoreSageJacket:
                    Color jacket = choice == StoreSlateJacket ? new Color(.22f, .33f, .49f) :
                        choice == StoreRussetJacket ? new Color(.60f, .27f, .16f) : new Color(.30f, .44f, .35f);
                    HomeTop.sharedMaterial = StoreFabric(shopOriginalTop, jacket, true);
                    break;
            }
            return true;
        }

        static Mesh fittedLingerieMesh;

        Mesh FittedLingerieMesh
        {
            get
            {
                if (!BaseLayerLowerBody) return null;
                var baseMesh = OriginalHipMesh(BaseLayerLowerBody);
                if (!baseMesh || baseMesh.name != "Fitted Lower Body and Base Layer Shorts") return null;
                if (!fittedLingerieMesh) fittedLingerieMesh = Resources.Load<Mesh>("CutAndWeaveFittedLingerie");
                return fittedLingerieMesh && fittedLingerieMesh.bindposeCount == baseMesh.bindposeCount
                    ? fittedLingerieMesh : null;
            }
        }

        bool CreateFittedLingerie()
        {
            var mesh = FittedLingerieMesh;
            if (!mesh) return false;
            var bones = OriginalHipBones(BaseLayerLowerBody);
            if (bones.Length != mesh.bindposeCount) return false;
            var model = new GameObject("Cut & Weave fitted lingerie") { layer = BaseLayerLowerBody.gameObject.layer };
            model.transform.SetParent(BaseLayerLowerBody.transform, false);
            fittedLingerie = model.AddComponent<SkinnedMeshRenderer>();
            fittedLingerie.sharedMesh = mesh;
            fittedLingerie.bones = bones;
            fittedLingerie.rootBone = BaseLayerLowerBody.rootBone;
            fittedLingerie.localBounds = mesh.bounds;
            fittedLingerie.enabled = false;
            AddHipSkin(fittedLingerie);
            GetComponentInParent<HeroCelLighting>()?.TrackSkinnedMesh(fittedLingerie);
            return true;
        }

        void ShowFittedLingerie(Color tone)
        {
            var original = BaseLayerLowerBody.sharedMaterials;
            fittedLingerie.sharedMaterials = new[] { LingerieFabric(original[0], LingerieSkin),
                LingerieFabric(original[1], tone), LingerieFabric(original[1], Color.Lerp(tone, Color.white, .12f)) };
            foreach (var renderer in new[] { HomeTop, HomePants, BaseLayerLowerBody })
            {
                // Per-camera distance culling owns forceRenderingOff and can clear it mid-frame.
                lingerieHidden.Add((renderer, renderer.enabled));
                renderer.enabled = false;
            }
            fittedLingerie.enabled = true;
        }

        Material LingerieFabric(Material source, Color tint)
        {
            if (lingerieFabrics.TryGetValue((source, tint), out var fabric)) return fabric;
            fabric = new Material(source) { name = source.name + " (Cut & Weave fitted)", color = tint };
            fabric.SetFloat("_Smoothness", .16f);
            fabric.SetFloat("_SpecularHighlights", 0f);
            fabric.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            fabric.SetFloat("_EnvironmentReflections", 0f);
            fabric.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            lingerieFabrics.Add((source, tint), fabric);
            return fabric;
        }

        System.Action SuspendFittedLingerie()
        {
            if (!fittedLingerie || !fittedLingerie.enabled) return null;
            fittedLingerie.enabled = false;
            foreach (var entry in lingerieHidden)
                if (entry.Part) entry.Part.enabled = entry.Enabled;
            return () =>
            {
                if (!fittedLingerie || storeOutfit is not (StorePlum or StoreIvory)) return;
                foreach (var entry in lingerieHidden)
                    if (entry.Part) entry.Part.enabled = false;
                fittedLingerie.enabled = true;
            };
        }

        Material StoreFabric(Material source, Color tint, bool jacket = false)
        {
            if (storeFabrics.TryGetValue((source, tint, jacket), out var fabric)) return fabric;
            var cloth = Resources.Load<Material>("FAHStoreFabric");
            bool useCloth = cloth && (jacket || !source.HasProperty("_DetailNormalMap"));
            fabric = new Material(useCloth ? cloth : source) { name = source.name + " (Cut & Weave)", color = tint };
            if (useCloth && !jacket && source.HasProperty("_BaseMap"))
            {
                fabric.SetTexture("_BaseMap",source.GetTexture("_BaseMap"));
                fabric.SetTextureScale("_BaseMap",source.GetTextureScale("_BaseMap"));
                fabric.SetTextureOffset("_BaseMap",source.GetTextureOffset("_BaseMap"));
            }
            if (fabric.HasProperty("_BumpScale")) fabric.SetFloat("_BumpScale", .22f);
            if (fabric.HasProperty("_Smoothness")) fabric.SetFloat("_Smoothness", .28f);
            if (fabric.HasProperty("_DetailNormalMap") && fabric.GetTexture("_DetailNormalMap"))
            {
                fabric.SetTextureScale("_DetailAlbedoMap", Vector2.one * storeFabricDetailTiling);
                fabric.SetTextureScale("_DetailNormalMap", Vector2.one * storeFabricDetailTiling);
                fabric.SetFloat("_DetailNormalMapScale", .18f);
            }
            storeFabrics.Add((source, tint, jacket), fabric);
            return fabric;
        }

        void ShowFittedShorts()
        {
            storeLowerMaterials = BaseLayerLowerBody.sharedMaterials;
            storePantsVisible = HomePants.enabled;
            storeLowerVisible = BaseLayerLowerBody.enabled;
            HomePants.enabled = false;
            BaseLayerLowerBody.enabled = true;
        }

        void RestoreStoreFit()
        {
            if (storeOutfit == 0) return;
            if (storeSkirt) storeSkirt.enabled = false;
            if (fittedLingerie) fittedLingerie.enabled = false;
            foreach (var entry in lingerieHidden)
                if (entry.Part) entry.Part.enabled = entry.Enabled;
            lingerieHidden.Clear();
            if (storeLowerMaterials != null && BaseLayerLowerBody)
            {
                BaseLayerLowerBody.sharedMaterials = storeLowerMaterials;
                BaseLayerLowerBody.enabled = storeLowerVisible;
                if (HomePants) HomePants.enabled = storePantsVisible;
            }
            storeLowerMaterials = null;
            if (HomeTop && shopOriginalTop) HomeTop.sharedMaterial = shopOriginalTop;
            if (HomePants && HomePants != HomeTop && shopOriginalPants) HomePants.sharedMaterial = shopOriginalPants;
            if (storeRemovedBoots && m_BootsOff) RestoreBoots();
            storeRemovedBoots = false;
            storeOutfit = 0;
        }

        // Build the skirt in the existing fitted mesh's bind pose and keep the live humanoid rig.
        bool TrySkirtRig(out int hips, out int left, out int right, out float length, out Vector3 legUp)
        {
            hips = left = right = -1;
            length = 0;
            legUp = default;
            if (!BaseLayerLowerBody || !BaseLayerLowerBody.sharedMesh || !m_Animator || !m_Animator.isHuman) return false;
            var bones = BaseLayerLowerBody.bones;
            var poses = BaseLayerLowerBody.sharedMesh.bindposes;
            if (bones.Length != poses.Length) return false;
            int Index(HumanBodyBones bone) => Array.IndexOf(bones, m_Animator.GetBoneTransform(bone));
            hips = Index(HumanBodyBones.Hips);
            left = Index(HumanBodyBones.LeftUpperLeg);
            right = Index(HumanBodyBones.RightUpperLeg);
            int knee = Index(HumanBodyBones.LeftLowerLeg);
            if (hips < 0 || left < 0 || right < 0 || knee < 0) return false;
            var top = poses[left].inverse.MultiplyPoint3x4(Vector3.zero);
            legUp = top - poses[knee].inverse.MultiplyPoint3x4(Vector3.zero);
            length = legUp.magnitude;
            return length > .1f;
        }

        bool CreateStoreSkirt()
        {
            if (!TrySkirtRig(out int hips, out int left, out int right, out float length, out var legUp)) return false;
            var poses = BaseLayerLowerBody.sharedMesh.bindposes;
            Vector3 Joint(int index) => poses[index].inverse.MultiplyPoint3x4(Vector3.zero);
            var middle = (Joint(left) + Joint(right)) * .5f;
            var across = (Joint(right) - Joint(left)).normalized;
            Vector3 up = Vector3.ProjectOnPlane(legUp, across).normalized;
            if (up.sqrMagnitude < .5f) up = Vector3.up;
            var depth = Vector3.Cross(across, up).normalized;
            float hipsWidth = Vector3.Distance(Joint(left), Joint(right)) * .5f;
            const int around = 40, rings = 6;
            var points = new Vector3[rings * (around + 1)];
            var uv = new Vector2[points.Length];
            var weights = new BoneWeight[points.Length];
            var indices = new List<int>((rings - 1) * around * 6);
            for (int ring = 0; ring < rings; ring++)
            for (int spoke = 0; spoke <= around; spoke++)
            {
                float t = ring / (rings - 1f), u = spoke / (float)around;
                float angle = u * Mathf.PI * 2f, side = Mathf.Cos(angle);
                float fold = Mathf.Sin(angle * 10f) * length * (.012f + t * .031f);
                int vertex = ring * (around + 1) + spoke;
                points[vertex] = middle + up * (length * Mathf.Lerp(.32f, -1.02f, t)) +
                    across * side * (hipsWidth + length * (.20f + .27f * t) + fold) +
                    depth * Mathf.Sin(angle) * (length * (.30f + .15f * t) + fold);
                uv[vertex] = new Vector2(u, 1f - t);
                weights[vertex] = new BoneWeight { boneIndex0 = hips, weight0 = 1f - t * .45f,
                    boneIndex1 = side < 0 ? left : right, weight1 = t * .45f };
                if (ring == rings - 1 || spoke == around) continue;
                int below = vertex + around + 1;
                indices.Add(vertex); indices.Add(vertex + 1); indices.Add(below);
                indices.Add(vertex + 1); indices.Add(below + 1); indices.Add(below);
            }
            var mesh = new Mesh { name = "Cut & Weave fitted skirt", vertices = points, uv = uv,
                bindposes = poses, boneWeights = weights, triangles = indices.ToArray() };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var model = new GameObject("Cut & Weave fitted skirt") { layer = BaseLayerLowerBody.gameObject.layer };
            model.transform.SetParent(BaseLayerLowerBody.transform, false);
            storeSkirt = model.AddComponent<SkinnedMeshRenderer>();
            storeSkirt.sharedMesh = mesh;
            storeSkirt.bones = BaseLayerLowerBody.bones;
            storeSkirt.rootBone = BaseLayerLowerBody.rootBone;
            var bounds = BaseLayerLowerBody.localBounds;
            bounds.Expand(length * .4f);
            storeSkirt.localBounds = bounds;
            var fabric = StoreFabric(BaseLayerLowerBody.sharedMaterials[1], SkirtCloth);
            fabric.SetFloat("_Cull", 0);
            storeSkirt.sharedMaterial = fabric;
            storeSkirt.enabled = false;
            return true;
        }

        void DisposeStoreFit()
        {
            if (storeSkirt && storeSkirt.sharedMesh) Destroy(storeSkirt.sharedMesh);
            foreach (var fabric in storeFabrics.Values)
                if (fabric) Destroy(fabric);
            foreach (var fabric in lingerieFabrics.Values)
                if (fabric) Destroy(fabric);
        }
    }
}
