using UnityEngine;
using UnityEngine.Rendering;

namespace FarAwayHome.Gameplay
{
    // One plume field is shared by the visible emitters. R/G store velocity, B heat, and A smoke.
    internal sealed class FAHFluidFire : MonoBehaviour
    {
        const float StepTime = 1f / 30f;
        static readonly int FluidState = Shader.PropertyToID("_FluidState");
        static readonly int SimTime = Shader.PropertyToID("_SimTime");
        static readonly int StepSize = Shader.PropertyToID("_StepSize");
        static readonly int Plume = Shader.PropertyToID("_Plume");
        static Material solver, display;
        static RenderTexture state, next;
        static Mesh quad;
        static float accumulator, clock;
        static int users, updatedFrame = -1;

        MeshRenderer plumeRenderer;

        internal static bool TryAttach(Transform parent, Vector3 position, float width, float height, float smoke,
            float duration = 0f)
        {
            if (!EnsureResources()) return false;
            var plume = new GameObject("Fluid fire plume");
            plume.transform.SetParent(parent, false);
            plume.transform.SetPositionAndRotation(position + Vector3.up * (height * .5f), Quaternion.identity);
            plume.transform.localScale = new Vector3(width, height, width);
            plume.AddComponent<MeshFilter>().sharedMesh = quad;
            var renderer = plume.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = display;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            var properties = new MaterialPropertyBlock();
            float phase = Mathf.Repeat(Vector3.Dot(position, new Vector3(.73f, .29f, .41f)), 1f);
            properties.SetVector(Plume, new Vector4(smoke, phase, 0f, 0f));
            renderer.SetPropertyBlock(properties);
            plume.AddComponent<FAHFluidFire>().plumeRenderer = renderer;
            users++;
            if (duration > 0f) Destroy(plume, duration);
            return true;
        }

        static bool EnsureResources()
        {
            if (state && next && state.IsCreated() && next.IsCreated() && display) return true;
            if (users != 0 || !SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBHalf)) return false;
            var simulationShader = Resources.Load<Shader>("FluidFireSimulation");
            var displayShader = Resources.Load<Shader>("FluidFirePlume");
            if (!simulationShader || !displayShader || !simulationShader.isSupported || !displayShader.isSupported)
                return false;

            state = CreateField();
            next = CreateField();
            if (!(state.Create() && next.Create()))
            {
                ReleaseResources();
                return false;
            }

            solver = new Material(simulationShader);
            display = new Material(displayShader);
            quad = new Mesh { name = "Fluid plume billboard" };
            quad.vertices = new[]
            {
                new Vector3(-.5f, -.5f), new Vector3(.5f, -.5f), new Vector3(-.5f, .5f), new Vector3(.5f, .5f)
            };
            quad.uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one };
            quad.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            // Include the full extent of the quad as it rotates in the vertex shader.
            quad.bounds = new Bounds(Vector3.zero, Vector3.one * 1.1f);

            var previous = RenderTexture.active;
            RenderTexture.active = state;
            GL.Clear(false, true, Color.clear);
            RenderTexture.active = previous;
            display.SetTexture(FluidState, state);
            return true;
        }

        static RenderTexture CreateField() => new RenderTexture(128, 192, 0, RenderTextureFormat.ARGBHalf,
            RenderTextureReadWrite.Linear)
        {
            name = "Fluid fire field",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        void LateUpdate()
        {
            if (!plumeRenderer || !plumeRenderer.isVisible || !state || !next || !solver ||
                Time.deltaTime <= 0f || updatedFrame == Time.frameCount) return;

            updatedFrame = Time.frameCount;
            accumulator = Mathf.Min(accumulator + Time.deltaTime, StepTime * 2f);
            var previous = RenderTexture.active;
            while (accumulator >= StepTime)
            {
                clock += StepTime;
                accumulator -= StepTime;
                solver.SetFloat(SimTime, clock);
                solver.SetFloat(StepSize, StepTime);
                Graphics.Blit(state, next, solver, 0);
                (state, next) = (next, state);
            }
            RenderTexture.active = previous;
            display.SetTexture(FluidState, state);
        }

        void OnDestroy()
        {
            if (--users == 0) ReleaseResources();
        }

        static void ReleaseResources()
        {
            if (state) { state.Release(); Destroy(state); }
            if (next) { next.Release(); Destroy(next); }
            if (solver) Destroy(solver);
            if (display) Destroy(display);
            if (quad) Destroy(quad);
            state = next = null;
            solver = display = null;
            quad = null;
            accumulator = clock = 0f;
            updatedFrame = -1;
        }
    }
}
