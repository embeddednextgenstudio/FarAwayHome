using System;
using System.Linq;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    [Serializable]
    public sealed class HomeCompanionDesign
    {
        public string Name;
        public int Model;
        public int HairColor;
        public int Outfit;
        public float Height = 1f;
        public float Build = 1f;
        public bool Saved;
        public bool Glasses;
        public int Voice;
        public int UmaPreset;
        public int UmaHair;
        public int UmaFace;
        public int UmaLook;
        public int UmaSkin;
        public bool Headscarf;
        public int ShapeVersion;
        public float Chest = .5f;
        public float Glutes = .5f;
        public float Eyes = .5f;
        public float Jaw = .5f;

        static float ClampShape(float value) => float.IsNaN(value) ? .5f : Mathf.Clamp(value, .12f, 1f);

        public HomeCompanionDesign Copy() => (HomeCompanionDesign)MemberwiseClone();

        public void Normalize(int slot, int modelCount)
        {
            Name = string.IsNullOrWhiteSpace(Name) ? $"Companion {slot + 1:00}" : Name.Trim();
            if (Name.Length > 24) Name = Name.Substring(0, 24);
            Model = Mathf.Clamp(Model, 0, modelCount - 1);
            HairColor = Mathf.Clamp(HairColor, 0, 4);
            Outfit = Mathf.Clamp(Outfit, 0, 4);
            Voice = Mathf.Max(0, Voice);
            Height = float.IsNaN(Height) || Height <= 0f ? 1f : Mathf.Clamp(Height, .88f, 1.12f);
            Build = float.IsNaN(Build) || Build <= 0f ? 1f : Mathf.Clamp(Build, .84f, 1.16f);
            if (ShapeVersion == 0)
            {
                Chest = Glutes = Eyes = Jaw = .5f;
                ShapeVersion = 1;
            }
            UmaPreset = Mathf.Clamp(UmaPreset, 0, 6);
            UmaHair = Mathf.Clamp(UmaHair, 0, 3);
            UmaFace = Mathf.Clamp(UmaFace, 0, 4);
            UmaLook = Mathf.Clamp(UmaLook, 0, 5);
            UmaSkin = Mathf.Clamp(UmaSkin, 0, 7);
            Chest = ClampShape(Chest);
            Glutes = ClampShape(Glutes);
            Eyes = ClampShape(Eyes);
            Jaw = ClampShape(Jaw);
        }
    }

    internal sealed class HomeCompanionAppearance
    {
        readonly Transform m_Template;
        readonly Transform m_Root;
        readonly CompanionBedSleep m_Wardrobe;
        readonly Vector3 m_ImportedScale;
        readonly SkinnedMeshRenderer m_Hair;
        readonly Material[] m_HairColors;
        readonly Renderer m_Top;
        readonly Renderer m_Pants;
        readonly Renderer[] m_Boots;
        readonly Renderer[] m_SoftFootwear;
        readonly SkinnedMeshRenderer m_LowerBody;
        readonly Renderer[] m_Renderers;
        readonly Material[][] m_OriginalMaterials;
        readonly HomeCompanionGlasses m_Glasses;
        readonly HomeCompanionImports.Character m_Imported;
        MaterialPropertyBlock m_HairTint;

        public HomeCompanionAppearance(Transform root, HomeCompanionComputer.ModelPreset preset, GameObject glasses)
        {
            m_Root = root;
            m_Wardrobe = preset.Wardrobe;
            m_Template = m_Wardrobe.transform;
            m_Imported = preset.Imported != null && (preset.Imported.Model || !string.IsNullOrEmpty(preset.Imported.ResourceName)) ? preset.Imported : null;
            m_ImportedScale = m_Imported?.DevelopmentOnly == true ? root.localScale : Vector3.one;
            if (m_Imported != null)
            {
                var renderers = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                m_Hair = renderers.FirstOrDefault(item => item.name == m_Imported.Hair);
                m_HairColors = m_Imported.HairColors;
                m_Top = renderers.FirstOrDefault(item => item.name == m_Imported.Top);
                m_Pants = renderers.FirstOrDefault(item => item.name == m_Imported.Bottom);
                m_Boots = Array.Empty<Renderer>();
                m_SoftFootwear = Array.Empty<Renderer>();
            }
            else
            {
                m_Hair = Map(preset.Hair.transform).GetComponent<SkinnedMeshRenderer>();
                m_HairColors = preset.HairColors;
                m_Top = MapRenderer(m_Wardrobe.HomeTop);
                m_Pants = MapRenderer(m_Wardrobe.HomePants);
                m_Boots = m_Wardrobe.HomeBoots.Select(MapRenderer).ToArray();
                m_SoftFootwear = m_Wardrobe.HomeSocks.Select(CopySkin).Cast<Renderer>().ToArray();
                m_LowerBody = CopySkin(m_Wardrobe.BaseLayerLowerBody);
            }
            m_Renderers = root.GetComponentsInChildren<Renderer>(true);
            foreach(var renderer in m_Renderers)
                if((renderer.name.IndexOf("EyeOcclusion",StringComparison.OrdinalIgnoreCase)>=0 || renderer.name.IndexOf("TearLine",StringComparison.OrdinalIgnoreCase)>=0) &&
                    renderer.sharedMaterials.All(material=>!material || material.HasProperty("_BaseMap") && !material.GetTexture("_BaseMap")))
                    renderer.forceRenderingOff=true;

            m_OriginalMaterials = m_Renderers.Select(renderer => renderer.sharedMaterials).ToArray();

            var animator = root.GetComponent<Animator>();
            // Asuna still uses her nightclub controller on a fresh save.
            animator.runtimeAnimatorController = m_Imported?.PreviewOnly == true || m_Imported?.Stationary == true ? null :
                preset.Controller ? preset.Controller : m_Template.GetComponent<Animator>().runtimeAnimatorController;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            m_Glasses = new HomeCompanionGlasses(animator, glasses);
        }

        Transform Map(Transform source)
        {
            if (source == m_Template) return m_Root;
            if (source == null || !source.IsChildOf(m_Template)) return null;
            var parent = Map(source.parent);
            return parent ? parent.Find(source.name) : null;
        }

        Renderer MapRenderer(Renderer source)
        {
            var mapped = source != null ? Map(source.transform) : null;
            return mapped != null ? mapped.GetComponent<Renderer>() : null;
        }

        SkinnedMeshRenderer CopySkin(Renderer source)
        {
            if (!source || !(source is SkinnedMeshRenderer skin)) return null;
            var parent = Map(skin.transform.parent);
            var bones = skin.bones.Select(Map).ToArray();
            if (!parent || bones.Any(bone => !bone)) return null;

            var go = new GameObject(skin.name);
            go.transform.SetParent(parent, false);
            go.transform.SetLocalPositionAndRotation(skin.transform.localPosition, skin.transform.localRotation);
            go.transform.localScale = skin.transform.localScale;
            var replica = go.AddComponent<SkinnedMeshRenderer>();
            replica.sharedMesh = skin.sharedMesh;
            replica.sharedMaterials = skin == m_Wardrobe.BaseLayerLowerBody
                ? m_Wardrobe.DefaultBaseLayerMaterials
                : skin.sharedMaterials;
            replica.rootBone = Map(skin.rootBone);
            replica.bones = bones;
            replica.localBounds = skin.localBounds;
            replica.enabled = false;
            return replica;
        }

        public void Apply(HomeCompanionDesign design, bool forPreview, Material hologram)
        {
            float scale = forPreview ? .83f : 1f;
            m_Root.localScale = Vector3.Scale(m_ImportedScale, new Vector3(design.Build, design.Height, design.Build)) * scale;
            for (int i = 0; i < m_Renderers.Length; i++)
                m_Renderers[i].sharedMaterials = m_OriginalMaterials[i];

            if (m_Hair && m_HairColors != null && design.HairColor < m_HairColors.Length && m_HairColors[design.HairColor])
            {
                Material color = m_HairColors[design.HairColor];
                if (m_Imported != null && m_Hair.sharedMaterials.Length > 1)
                {
                    m_HairTint ??= new MaterialPropertyBlock();
                    m_HairTint.SetColor("_BaseColor", color.color);
                    m_Hair.SetPropertyBlock(hologram ? null : m_HairTint);
                }
                else m_Hair.sharedMaterial = color;
            }

            if (forPreview) ApplyOutfit(design.Outfit);

            m_Glasses.Apply(design.Glasses, m_Root.gameObject.layer, hologram);
            if (!hologram) return;
            foreach (Renderer renderer in m_Renderers)
                renderer.sharedMaterials = renderer.sharedMaterials.Select(material =>
                    material && material.shader && material.shader.name == "FarAwayHome/Omitted Submesh"
                        ? material : hologram).ToArray();
        }

        static Material MaterialAt(Material[] materials,int index)=>materials!=null&&index>=0&&index<materials.Length?materials[index]:null;
        void ApplyOutfit(int outfit)
        {
            if (m_Imported != null)
            {
                if (m_Top && MaterialAt(m_Imported.Tops,outfit)) m_Top.sharedMaterial = MaterialAt(m_Imported.Tops,outfit);
                if (m_Pants && MaterialAt(m_Imported.Bottoms,outfit)) m_Pants.sharedMaterial = MaterialAt(m_Imported.Bottoms,outfit);
                return;
            }
            bool baseLayer = outfit >= 3 && m_LowerBody != null;
            bool softerShoes = outfit >= 2 && !baseLayer && m_SoftFootwear.Any(item => item);
            if (m_LowerBody)
            {
                m_LowerBody.enabled = baseLayer;
                if (outfit == 4 && m_Wardrobe.SkinToneBaseLayerShorts)
                {
                    Material[] materials = m_LowerBody.sharedMaterials;
                    if (materials.Length > 1)
                    {
                        materials[1] = m_Wardrobe.SkinToneBaseLayerShorts;
                        m_LowerBody.sharedMaterials = materials;
                    }
                }
            }
            if (m_Pants != m_Top && m_Pants) m_Pants.enabled = !baseLayer;

            foreach (var boot in m_Boots) if (boot) boot.enabled = !baseLayer && !softerShoes;
            foreach (var soft in m_SoftFootwear) if (soft) soft.enabled = softerShoes;

            Material top = null, pants = null;
            switch (outfit)
            {
                case 1: top = m_Wardrobe.CasualTop; pants = m_Wardrobe.CasualPants; break;
                case 2: top = m_Wardrobe.SleepwearTop; pants = m_Wardrobe.SleepwearPants; break;
                case 3: top = m_Wardrobe.BaseLayerTop; break;
                case 4: top = m_Wardrobe.SkinToneBaseLayerTop; break;
            }
            if (m_Top && top) m_Top.sharedMaterial = top;
            if (m_Pants != m_Top && m_Pants && pants) m_Pants.sharedMaterial = pants;
        }

        public void ConfigureWardrobe(CompanionBedSleep companion)
        {
            companion.CopyHomeSetup(m_Wardrobe);
            companion.HomeTop = m_Top;
            companion.HomePants = m_Pants;
            companion.HomeBoots = m_Boots.Where(renderer => renderer).ToArray();
            companion.HomeSocks = m_SoftFootwear.Where(renderer => renderer).ToArray();
            companion.BaseLayerLowerBody = m_LowerBody;
            if (m_Imported != null)
            {
                companion.ConfigureImportedPose(m_Hair);
                companion.CasualTop = MaterialAt(m_Imported.Tops,1);
                companion.CasualPants = MaterialAt(m_Imported.Bottoms,1);
                companion.SleepwearTop = MaterialAt(m_Imported.Tops,2);
                companion.SleepwearPants = MaterialAt(m_Imported.Bottoms,2);
                companion.BaseLayerTop = MaterialAt(m_Imported.Tops,3);
                companion.BaseLayerPants = MaterialAt(m_Imported.Bottoms,3);
                companion.SkinToneBaseLayerTop = MaterialAt(m_Imported.Tops,4);
                companion.SkinToneBaseLayerPants = MaterialAt(m_Imported.Bottoms,4);
                return;
            }
            companion.CasualTop = m_Wardrobe.CasualTop;
            companion.CasualPants = m_Wardrobe.CasualPants;
            companion.SleepwearTop = m_Wardrobe.SleepwearTop;
            companion.SleepwearPants = m_Wardrobe.SleepwearPants;
            companion.BaseLayerTop = m_Wardrobe.BaseLayerTop;
            companion.SkinToneBaseLayerTop = m_Wardrobe.SkinToneBaseLayerTop;
            companion.SkinToneBaseLayerShorts = m_Wardrobe.SkinToneBaseLayerShorts;
        }
    }
}
