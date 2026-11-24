using System.Collections.Generic;
using UMA;
using UMA.CharacterSystem;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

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

        internal static void Attach(GameObject actor)
        {
            if (!actor.TryGetComponent<HeroCelLighting>(out _)) actor.AddComponent<HeroCelLighting>();
        }

        void OnEnable()
        {
            avatar = GetComponentInChildren<DynamicCharacterAvatar>(true);
            if (avatar) avatar.OnCharacterUpdated += Refresh;
            Refresh(null);
            if (Heroes.Count == 0)
            {
                var shader = Resources.Load<Shader>("HeroCelLighting");
                if (shader && shader.isSupported) material = CoreUtils.CreateEngineMaterial(shader);
                RenderPipelineManager.beginCameraRendering += BeginCamera;
            }
            Heroes.Add(this);
        }

        void Refresh(UMAData _) => GetComponentsInChildren(true, skins);

        void OnDisable()
        {
            if (avatar) avatar.OnCharacterUpdated -= Refresh;
            Heroes.Remove(this);
            if (Heroes.Count != 0) return;
            RenderPipelineManager.beginCameraRendering -= BeginCamera;
            CoreUtils.Destroy(material);
            material = null;
        }

        static void BeginCamera(ScriptableRenderContext context, Camera camera)
        {
            if (!material || camera.cameraType != CameraType.Game) return;
            var cameraData = camera.GetUniversalAdditionalCameraData();
            cameraData.scriptableRenderer?.EnqueuePass(Pass);
        }

        sealed class CelPass : ScriptableRenderPass
        {
            sealed class DrawData { public readonly List<SkinnedMeshRenderer> visible = new(); }

            public CelPass() { renderPassEvent = RenderPassEvent.AfterRenderingOpaques; }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                var targets = frame.Get<UniversalResourceData>();
                var camera = frame.Get<UniversalCameraData>().camera;
                GeometryUtility.CalculateFrustumPlanes(camera, Frustum);
                using var builder = graph.AddRasterRenderPass<DrawData>("Hero cel lighting", out var data);
                data.visible.Clear();
                foreach (var hero in Heroes)
                foreach (var skin in hero.skins)
                {
                    if (skin && skin.enabled && !skin.forceRenderingOff && skin.gameObject.activeInHierarchy &&
                        skin.shadowCastingMode != ShadowCastingMode.ShadowsOnly && skin.sharedMesh &&
                        (camera.cullingMask & (1 << skin.gameObject.layer)) != 0 &&
                        GeometryUtility.TestPlanesAABB(Frustum, skin.bounds)) data.visible.Add(skin);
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
