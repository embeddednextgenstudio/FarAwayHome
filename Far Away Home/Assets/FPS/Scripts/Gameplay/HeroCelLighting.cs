using System.Collections.Generic;
using UMA;
using UMA.CharacterSystem;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace FarAwayHome.Gameplay
{
    // One depth-tested overlay keeps wardrobe materials, UMA atlases and facial animation intact.
    [DisallowMultipleComponent]
    public sealed class HeroCelLighting : MonoBehaviour
    {
        static readonly List<HeroCelLighting> Heroes = new();
        static readonly Plane[] Frustum = new Plane[6];
        static readonly CelPass Pass = new();
        static Material material;
        readonly List<SkinnedMeshRenderer> skins = new();
        DynamicCharacterAvatar avatar;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void RegisterScenes()
        {
            SceneManager.sceneLoaded -= StyleScene;
            SceneManager.sceneLoaded += StyleScene;
        }

        static void StyleScene(Scene scene, LoadSceneMode mode)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var actor in root.GetComponentsInChildren<DynamicCharacterAvatar>(true))
                    if (!actor.GetComponentInParent<HeroCelLighting>(true)) Attach(actor.gameObject);
                foreach (var animator in root.GetComponentsInChildren<Animator>(true))
                    if (animator.isHuman && !animator.GetComponentInParent<HeroCelLighting>(true) &&
                        animator.GetComponentInChildren<SkinnedMeshRenderer>(true)) Attach(animator.gameObject);
            }
        }

        internal static void Attach(GameObject actor)
        {
            if (!actor.TryGetComponent<HeroCelLighting>(out _)) actor.AddComponent<HeroCelLighting>();
        }

        void OnEnable()
        {
            avatar = GetComponentInChildren<DynamicCharacterAvatar>(true);
            if (avatar)
            {
                avatar.OnCharacterUpdated += Refresh;
                avatar.OnCharacterUpdated += CheckHairAfterBuild;
            }
            Refresh(null);
            if (Heroes.Count == 0)
            {
                var shader = Resources.Load<Shader>("HeroCelLighting");
                if (shader && shader.isSupported) material = CoreUtils.CreateEngineMaterial(shader);
                RenderPipelineManager.beginCameraRendering += BeginCamera;
            }
            Heroes.Add(this);
        }

        void Refresh(UMAData _)
        {
            GetComponentsInChildren(true, skins);
            NormalizeSeparateHair();
        }

        internal void TrackSkinnedMesh(SkinnedMeshRenderer renderer)
        {
            if (!skins.Contains(renderer)) skins.Add(renderer);
        }

        void NormalizeSeparateHair()
        {
            var properties = new MaterialPropertyBlock();
            foreach (var renderer in skins)
            {
                if (!renderer) continue;
                var slots = renderer.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                {
                    var material = slots[i];
                    if (!material || (!IsHair(renderer.name) && !IsHair(material.name))) continue;
                    renderer.GetPropertyBlock(properties, i);
                    bool changed = false;
                    foreach (int id in HairTintProperties)
                    {
                        if (!material.HasProperty(id)) continue;
                        Color original = properties.HasColor(id) ? properties.GetColor(id) : material.GetColor(id);
                        Color natural = NaturalColor(original);
                        if (natural == original) continue;
                        properties.SetColor(id, natural);
                        changed = true;
                    }
                    if (changed) renderer.SetPropertyBlock(properties, i);
                }
            }
        }

        static readonly int[] HairTintProperties =
        {
            Shader.PropertyToID("_BaseColor"), Shader.PropertyToID("_Color"),
            Shader.PropertyToID("_RootColor"), Shader.PropertyToID("_Tip_Color")
        };

        void Start()
        {
            if (avatar) NormalizeUmaHair();
            Refresh(null);
        }

        void CheckHairAfterBuild(UMAData _) => NormalizeUmaHair();

        void NormalizeUmaHair()
        {
            bool dirty = false;
            foreach (var color in avatar.ActiveColors)
            {
                if (color == null || string.IsNullOrEmpty(color.name) || color.channelMask == null ||
                    color.channelMask.Length == 0 || !IsHair(color.name)) continue;
                Color old = color.color;
                Color replacement = NaturalColor(old);
                if (old == replacement) continue;
                color.color = replacement;
                var actual = avatar.umaData?.umaRecipe?.sharedColors;
                if (actual != null)
                    foreach (var slot in actual)
                        if (slot != null && slot.name == color.name) slot.color = replacement;
                dirty = true;
            }
            if (dirty) avatar.UpdateColors(true);
        }

        static bool IsHair(string name) =>
            name.IndexOf("hair", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
            name.IndexOf("brow", System.StringComparison.OrdinalIgnoreCase) >= 0;

        internal static Color NaturalColor(Color color)
        {
            Color.RGBToHSV(color, out float hue, out float saturation, out float value);
            if (saturation < .17f || hue < .18f || hue > .96f) return color;
            return new Color(.052f, .035f, .026f, color.a) * new Color(Mathf.Max(1, value), Mathf.Max(1, value), Mathf.Max(1, value), 1f);
        }

        void OnDisable()
        {
            if (avatar)
            {
                avatar.OnCharacterUpdated -= Refresh;
                avatar.OnCharacterUpdated -= CheckHairAfterBuild;
            }
            Heroes.Remove(this);
            if (Heroes.Count != 0) return;
            RenderPipelineManager.beginCameraRendering -= BeginCamera;
            CoreUtils.Destroy(material);
            material = null;
        }

        static void BeginCamera(ScriptableRenderContext context, Camera camera)
        {
            if (!material || camera.cameraType != CameraType.Game || IndustrialArtDirection.Active) return;
            var cameraData = camera.GetUniversalAdditionalCameraData();
            cameraData.scriptableRenderer?.EnqueuePass(Pass);
        }

        sealed class CelPass : ScriptableRenderPass
        {
            static readonly HashSet<SkinnedMeshRenderer> SeenSkins = new();
            sealed class DrawData { public readonly List<SkinnedMeshRenderer> visible = new(); }

            public CelPass() { renderPassEvent = RenderPassEvent.AfterRenderingOpaques; }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                var targets = frame.Get<UniversalResourceData>();
                var camera = frame.Get<UniversalCameraData>().camera;
                GeometryUtility.CalculateFrustumPlanes(camera, Frustum);
                using var builder = graph.AddRasterRenderPass<DrawData>("Hero cel lighting", out var data);
                data.visible.Clear();
                SeenSkins.Clear();
                foreach (var hero in Heroes)
                foreach (var skin in hero.skins)
                {
                    if (skin && skin.enabled && !skin.forceRenderingOff && skin.gameObject.activeInHierarchy &&
                        skin.shadowCastingMode != ShadowCastingMode.ShadowsOnly && skin.sharedMesh &&
                        (camera.cullingMask & (1 << skin.gameObject.layer)) != 0 &&
                        GeometryUtility.TestPlanesAABB(Frustum, skin.bounds) && SeenSkins.Add(skin)) data.visible.Add(skin);
                }
                builder.SetRenderAttachment(targets.activeColorTexture, 0, AccessFlags.ReadWrite);
                builder.SetRenderAttachmentDepth(targets.activeDepthTexture, AccessFlags.Read);
                builder.SetRenderFunc(static (DrawData draw, RasterGraphContext ctx) =>
                {
                    foreach (var skin in draw.visible)
                        for (int i = 0; i < skin.sharedMesh.subMeshCount; ++i)
                            ctx.cmd.DrawRenderer(skin, material, i, 0);
                });
            }
        }
    }
}
