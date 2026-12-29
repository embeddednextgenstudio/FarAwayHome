using System.Collections.Generic;
using System.Linq;
using UMA;
using UMA.CharacterSystem;
using UnityEngine;
using UnityEngine.Rendering;

namespace FarAwayHome.Gameplay
{
    [DefaultExecutionOrder(500)]
    [RequireComponent(typeof(DynamicCharacterAvatar), typeof(Animator))]
    internal sealed class HomeUmaCompanion : MonoBehaviour
    {
        static readonly Color[] HairColors =
        {
            new Color(.10f,.08f,.08f), new Color(.32f,.19f,.11f), new Color(.64f,.24f,.13f),
            new Color(.88f,.73f,.46f), new Color(.84f,.86f,.89f)
        };

        static readonly Color[] SkinPalette =
        {
            Color.white, new Color(.95f,.80f,.71f), new Color(.86f,.66f,.54f),
            new Color(.78f,.56f,.37f), new Color(.66f,.47f,.31f),
            new Color(.52f,.33f,.22f), new Color(.38f,.22f,.15f), new Color(.25f,.13f,.09f)
        };

        HomeUmaCompanionSettings m_Settings;
        DynamicCharacterAvatar m_Avatar;
        Animator m_Animator;
        HomeCompanionGlasses m_Glasses;
        HomeCompanionGlasses m_Headscarf;
        UMATextRecipe[] m_CoveredTops;
        UMATextRecipe m_OriginalTopUnderlayer, m_OriginalBottomUnderlayer;
        bool m_StoreUnderlayers;
        readonly List<Material> m_RenderMaterials = new List<Material>();
        Color m_DefaultSkin;
        bool m_ReadSkin;
        HomeCompanionDesign m_Design;
        bool m_Naomi;
        internal bool IsNaomi => m_Naomi;

        internal void UseNaomiWardrobe()
        {
            if (m_Naomi) return;
            m_Naomi = true;
            m_Avatar.OnCharacterBegun += DressNaomi;
        }

        static void DressNaomi(UMAData data)
        {
            void Apply(int tile, string finish)
            {
                var slot = data.umaRecipe.GetSlot("UMA30_Body_UDIM" + tile + "_slot");
                var overlay = Resources.Load<OverlayDataAsset>("Naomi/Naomi" + finish);
                if (slot != null && overlay && !slot.hasOverlay(overlay.overlayName))
                    slot.AddOverlay(new OverlayData(overlay));
            }
            Apply(1001, "Makeup");
            Apply(1002, "Jacket");
            Apply(1004, "Trousers");
        }
        Material m_Hologram;
        SkinnedMeshRenderer[] m_Shown;
        Material[][] m_OriginalMaterials;
        Material[][] m_AssignedMaterials;
        SkinnedMeshRenderer[] m_LastRendererSet;
        int m_PresentFrame;
        bool m_RestorePose;
        bool m_Preview;
        bool m_HideUntilReady;
        bool m_Shoes = true;
        bool m_CarrierShower;
        bool m_Generated;
        bool m_Queued;
        bool m_Building;
        bool m_HadDesign;
        bool m_ApplyPresentation;
        float m_BuildAt;
        int m_Pose;
        float m_PoseTime;

        public bool Ready => m_HadDesign && !m_Queued && !m_Building && !m_ApplyPresentation && m_Animator.isHuman;
        public bool Shoes => m_Shoes;
        internal int CurrentOutfit => m_Design?.Outfit ?? 0;
        internal bool CanWearStoreOutfit(int index) => m_Design != null && m_Settings &&
            index >= 0 && m_Settings.Outfits != null && index < m_Settings.Outfits.Length &&
            m_Settings.Outfits[index] is { } outfit && outfit.Top && outfit.Bottom;

        public void Configure(HomeUmaCompanionSettings settings, RuntimeAnimatorController controller, bool preview, bool hideUntilReady = false)
        {
            m_Settings = settings;
            m_Preview = preview;
            m_HideUntilReady = hideUntilReady;
            m_Avatar = GetComponent<DynamicCharacterAvatar>();
            m_Animator = GetComponent<Animator>();
            m_Glasses = new HomeCompanionGlasses(m_Animator, settings.Glasses);
            m_Headscarf = new HomeCompanionGlasses(m_Animator, settings.Headscarf, scarf: true);
            m_CoveredTops = new UMATextRecipe[settings.Outfits.Length];
            m_Avatar.raceAnimationControllers.defaultAnimationController = controller;
            m_Avatar.animationController = controller;
            m_Avatar.RecreateAnimatorOnRaceChange = false;
            m_Animator.runtimeAnimatorController = controller;
            m_Animator.applyRootMotion = false;
            m_Animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        }

        void OnEnable()
        {
            var avatar = GetComponent<DynamicCharacterAvatar>();
            avatar.OnCharacterUpdated += CharacterUpdated;
            if (m_HadDesign) SchedulePresentation();
        }

        void OnDisable()
        {
            var avatar = GetComponent<DynamicCharacterAvatar>();
            if (avatar) avatar.OnCharacterUpdated -= CharacterUpdated;
            RestoreMaterials();
        }

        void OnDestroy()
        {
            if (m_Naomi && m_Avatar) m_Avatar.OnCharacterBegun -= DressNaomi;
            if (m_CoveredTops != null)
                foreach (var recipe in m_CoveredTops) if (recipe) Destroy(recipe);
        }

        public void Queue(HomeCompanionDesign design, Material hologram)
        {
            m_Design = design.Copy();
            m_Hologram = hologram;
            float scale = m_Preview ? .83f : 1f;
            transform.localScale = new Vector3(design.Build, design.Height, design.Build) * scale;
            RequestBuild();
        }

        public void SetOutfit(int outfit, bool shoes = true)
        {
            if (m_Design == null || (m_Design.Outfit == outfit && m_Shoes == shoes)) return;
            m_Design.Outfit = outfit;
            m_Shoes = shoes;
            RequestBuild();
        }

        internal System.Action BeginSuiteBaseLayer()
        {
            const int baseLayer = 3;
            const int sleepwear = 2;
            if (m_Design == null || m_Settings == null) return null;
            bool HasOutfit(int index) => m_Settings.Outfits != null && m_Settings.Outfits.Length > index &&
                m_Settings.Outfits[index] != null && m_Settings.Outfits[index].Top && m_Settings.Outfits[index].Bottom;
            int choice = HasOutfit(baseLayer) ? baseLayer : HasOutfit(sleepwear) ? sleepwear : -1;
            if (choice < 0) return null;
            int previous = CurrentOutfit;
            bool shoes = Shoes;
            SetOutfit(choice, false);
            return () => { if (this) SetOutfit(previous, shoes); };
        }

        internal System.Action BeginCarrierShower()
        {
            if (m_Design == null || m_CarrierShower) return null;
            m_CarrierShower = true;
            RequestBuild();
            return () =>
            {
                if (!this) return;
                m_CarrierShower = false;
                RequestBuild();
            };
        }

        internal System.Action BeginWaterOutfit(bool carrierPool = false)
        {
            if (m_Design==null||m_Settings==null||m_Settings.Outfits==null)return null;
            if (carrierPool)
            {
                var swimsuit = WaterActivityWardrobe.BeginUmaSwimsuit(transform);
                if (swimsuit != null) return swimsuit;
            }
            int best=-1,score=0;
            for(int i=0;i<m_Settings.Outfits.Length;i++)
            {
                var outfit=m_Settings.Outfits[i];
                if(outfit==null||!outfit.Top||!outfit.Bottom||string.IsNullOrEmpty(outfit.Label))continue;
                string label=outfit.Label.ToLowerInvariant();
                int rank=label.Contains("bikini")||label.Contains("swim") ? 3 : label.Contains("tank") ? 2 : label=="loungewear"?1:0;
                if(rank<=score)continue;
                best=i;score=rank;
            }
            if(best<0)return null;
            int previous=m_Design.Outfit;
            bool previousShoes=m_Shoes;
            SetOutfit(best,false);
            return ()=>{if(this)SetOutfit(previous,previousShoes);};
        }

        public void ToggleShoes()
        {
            if (m_Design != null) SetOutfit(m_Design.Outfit, !m_Shoes);
        }

        void RequestBuild()
        {
            m_Queued = true;
            m_BuildAt = Time.unscaledTime + .14f;
        }

        void Update()
        {
            if (m_Generated && m_Queued && !m_Building && !m_ApplyPresentation &&
                Time.unscaledTime >= m_BuildAt)
                Build();
        }

        void LateUpdate()
        {
            var renderers = m_Avatar.GetRenderers();
            if (m_HadDesign && !m_Building && !ReferenceEquals(renderers, m_LastRendererSet))
                SchedulePresentation();
            if (!m_ApplyPresentation || Time.frameCount < m_PresentFrame) return;

            m_ApplyPresentation = false;
            if (m_RestorePose && m_Pose != 0 && m_Animator.HasState(0, m_Pose))
            {
                m_Animator.Play(m_Pose, 0, m_PoseTime);
                m_Animator.Update(0f);
            }
            m_RestorePose = false;
            Present();
        }

        void SchedulePresentation()
        {
            if (!m_ApplyPresentation) m_PresentFrame = Time.frameCount + 1;
            m_ApplyPresentation = true;
        }

        void CharacterUpdated(UMAData data)
        {
            var renderers = data.GetRenderers();
            if (renderers == null || renderers.Length == 0 || !renderers.Any(skin => skin && skin.sharedMesh))
                return;

            RemoveStaleRenderers(renderers);
            m_Generated = true;
            if (m_Building)
            {
                m_RestorePose = true;
                m_Building = false;
                m_HadDesign = true;
            }

            if (m_HadDesign)
                SchedulePresentation();
            else if (m_Preview || m_HideUntilReady)
                foreach (var skin in renderers) if (skin) skin.enabled = false;
        }

        void RemoveStaleRenderers(SkinnedMeshRenderer[] live)
        {
            // Only the renderers registered by the current UMA build belong to this outfit.
            foreach (var renderer in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (renderer.transform.parent != transform ||
                    !renderer.name.StartsWith("UMARenderer", System.StringComparison.Ordinal) ||
                    System.Array.IndexOf(live, renderer) >= 0) continue;
                renderer.enabled = false;
                if (renderer.transform.childCount == 0) Destroy(renderer.gameObject);
            }
        }

        void Build()
        {
            m_Queued = false;
            m_Building = true;
            RestoreMaterials();
            if (m_Animator.isInitialized)
            {
                var state = m_Animator.GetCurrentAnimatorStateInfo(0);
                m_Pose = state.fullPathHash;
                m_PoseTime = state.normalizedTime;
            }

            var outfit = m_Settings.Outfits[m_Design.Outfit];
            bool lingerie = m_Design.Outfit is CompanionBedSleep.StorePlum or CompanionBedSleep.StoreIvory;
            if (lingerie && !m_StoreUnderlayers)
            {
                m_OriginalTopUnderlayer = m_Avatar.GetWardrobeItem("TopUnderlayer");
                m_OriginalBottomUnderlayer = m_Avatar.GetWardrobeItem("BottomUnderlayer");
                m_StoreUnderlayers = true;
            }
            if (m_StoreUnderlayers)
            {
                m_Avatar.ClearSlot("TopUnderlayer");
                m_Avatar.ClearSlot("BottomUnderlayer");
                if (!lingerie)
                {
                    if (m_OriginalTopUnderlayer) m_Avatar.SetSlot(m_OriginalTopUnderlayer);
                    if (m_OriginalBottomUnderlayer) m_Avatar.SetSlot(m_OriginalBottomUnderlayer);
                    m_StoreUnderlayers = false;
                }
            }
            m_Avatar.ClearSlot("Chest");
            m_Avatar.ClearSlot("Legs");
            m_Avatar.ClearSlot("Feet");
            m_Avatar.ClearSlot("Hair");
            if (m_Naomi)
            {
                m_Avatar.ClearSlot("TopUnderlayer");
                m_Avatar.ClearSlot("BottomUnderlayer");
            }
            else if (!m_CarrierShower)
            {
                m_Avatar.SetSlot(CoveredTop(outfit, m_Design.Outfit));
                m_Avatar.SetSlot(outfit.Bottom);
                if (m_Shoes) m_Avatar.SetSlot(m_Settings.Shoes);
            }
            if (!m_Design.Headscarf) m_Avatar.SetSlot(m_Settings.Hair[m_Design.UmaHair]);
            if (!m_ReadSkin)
            {
                var color = m_Avatar.GetColor("Skin");
                m_DefaultSkin = color != null ? color.color : Color.white;
                m_ReadSkin = true;
            }
            m_Avatar.SetColorValue("Skin", m_Design.UmaSkin == 0 ? m_DefaultSkin : SkinPalette[m_Design.UmaSkin]);
            m_Avatar.SetColorValue("Hair", HairColors[m_Design.HairColor]);
            ApplyDNA(m_Avatar.GetDNA(), m_Design);
            m_Avatar.BuildCharacter(true, true);
        }

        UMATextRecipe CoveredTop(HomeUmaCompanionSettings.Outfit outfit, int index)
        {
            if (outfit.Coverage == null || outfit.Coverage.Length == 0) return outfit.Top;
            if (m_CoveredTops[index]) return m_CoveredTops[index];

            var clone = Instantiate(outfit.Top);
            clone.name = outfit.Top.name;
            clone.MeshHideAssets = outfit.Top.MeshHideAssets == null ? new List<MeshHideAsset>() :
                new List<MeshHideAsset>(outfit.Top.MeshHideAssets);
            clone.MeshHideAssets.AddRange(outfit.Coverage);
            m_CoveredTops[index] = clone;
            return clone;
        }

        static void ApplyDNA(Dictionary<string, DnaSetter> dna, HomeCompanionDesign design)
        {
            void Set(string key, float value)
            {
                if (dna.TryGetValue(key, out DnaSetter setter)) setter.Set(value);
            }

            float weight = Mathf.InverseLerp(.84f, 1.16f, design.Build);
            Set("upperWeight", Mathf.Lerp(.36f, .70f, weight));
            Set("lowerWeight", Mathf.Lerp(.36f, .73f, weight));
            Set("breastSize", design.Chest);
            Set("gluteusSize", design.Glutes);
            float chestBoost = Mathf.InverseLerp(.7f, 1f, design.Chest);
            float hipBoost = Mathf.InverseLerp(.7f, 1f, design.Glutes);
            Set("breastWidth", Mathf.Lerp(.5f, .76f, chestBoost));
            Set("chestSize", Mathf.Lerp(.5f, .69f, chestBoost));
            Set("legsSize", Mathf.Lerp(.5f, .63f, hipBoost));
            Set("eyeSize", design.Eyes);
            Set("jawsSize", design.Jaw);

            var face = design.UmaFace switch
            {
                1 => (.64f, .69f, .45f, .53f), // Round
                2 => (.51f, .42f, .59f, .68f), // Angular
                3 => (.35f, .46f, .34f, .56f), // Narrow
                4 => (.55f, .43f, .62f, .58f), // Mature
                _ => (.49f, .54f, .48f, .49f)  // Oval
            };
            Set("headWidth", face.Item1);
            Set("cheekSize", face.Item2);
            Set("noseWidth", face.Item3);
            Set("chinPronounced", face.Item4);
        }

        void Present()
        {
            RestoreMaterials();
            m_LastRendererSet = m_Avatar.GetRenderers();
            if (m_LastRendererSet == null) return;
            RemoveStaleRenderers(m_LastRendererSet);
            m_Shown = m_LastRendererSet.Where(skin => skin).ToArray();
            m_OriginalMaterials = new Material[m_Shown.Length][];
            m_AssignedMaterials = new Material[m_Shown.Length][];
            for (int i = 0; i < m_Shown.Length; i++)
            {
                var skin = m_Shown[i];
                if (m_Preview)
                {
                    skin.gameObject.layer = gameObject.layer;
                    skin.updateWhenOffscreen = true;
                    skin.enabled = true;
                }
                m_OriginalMaterials[i] = skin.sharedMaterials;
                m_AssignedMaterials[i] = m_OriginalMaterials[i]
                    .Select(material => m_Hologram ? m_Hologram : CompatibleMaterial(material)).ToArray();
                skin.sharedMaterials = m_AssignedMaterials[i];
            }
            m_Glasses.Apply(m_Design.Glasses, gameObject.layer, m_Hologram);
            m_Headscarf.Apply(m_Design.Headscarf, gameObject.layer, m_Hologram);
        }

        Material CompatibleMaterial(Material source)
        {
            if (!m_Settings.CompatibleMaterial) return source;
            var surface = new Material(m_Settings.CompatibleMaterial);
            m_RenderMaterials.Add(surface);
            if (!source) return surface;
            surface.name = source.name + " (Designer URP)";

            if (source.HasProperty("_BaseMap")) surface.SetTexture("_BaseMap", source.GetTexture("_BaseMap"));
            if (source.HasProperty("_BumpMap") && source.GetTexture("_BumpMap"))
            {
                surface.SetTexture("_BumpMap", source.GetTexture("_BumpMap"));
                surface.EnableKeyword("_NORMALMAP");
            }
            bool hair = source.name.IndexOf("Hair", System.StringComparison.OrdinalIgnoreCase) >= 0;
            bool lashes = source.name.IndexOf("Eyelashes", System.StringComparison.OrdinalIgnoreCase) >= 0;
            surface.SetColor("_BaseColor", hair ? Color.Lerp(HairColors[m_Design.HairColor], Color.white, .2f) : Color.white);
            if (m_Naomi)
            {
                bool suit = source.name.Contains("UDIM1002") || source.name.Contains("UDIM1004");
                surface.SetFloat("_Smoothness", suit ? .57f : .26f);
                surface.SetFloat("_Metallic", suit ? .12f : 0f);
                if (hair || lashes)
                {
                    surface.SetColor("_BaseColor", new Color(.075f,.058f,.049f));
                    surface.SetFloat("_Smoothness", .14f);
                    surface.DisableKeyword("_EMISSION");
                }
                if (source.name.Contains("Fem_Eyes"))
                    surface.SetColor("_BaseColor", new Color(.83f,.77f,.7f));
            }
            if (hair || lashes)
            {
                surface.SetFloat("_AlphaClip", 1f);
                surface.SetFloat("_Cutoff", .27f);
                surface.SetFloat("_Cull", 0f);
                surface.EnableKeyword("_ALPHATEST_ON");
                surface.renderQueue = (int)RenderQueue.AlphaTest;
            }
            return surface;
        }

        void RestoreMaterials()
        {
            if (m_Shown != null)
            {
                for (int i = 0; i < m_Shown.Length; i++)
                {
                    var skin = m_Shown[i];
                    if (!skin) continue;
                    var current = skin.sharedMaterials;
                    bool restored = false;
                    for (int slot = 0; slot < current.Length && slot < m_AssignedMaterials[i].Length; slot++)
                    {
                        if (current[slot] != m_AssignedMaterials[i][slot]) continue;
                        current[slot] = m_OriginalMaterials[i][slot];
                        restored = true;
                    }
                    if (restored) skin.sharedMaterials = current;
                }
            }
            m_Shown = null;
            m_OriginalMaterials = null;
            m_AssignedMaterials = null;
            foreach (var material in m_RenderMaterials) if (material) Destroy(material);
            m_RenderMaterials.Clear();
        }
    }
}
