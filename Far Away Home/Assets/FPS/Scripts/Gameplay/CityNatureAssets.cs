using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FarAwayHome.Gameplay
{
    internal sealed class CityNatureAssets : ScriptableObject
    {
        internal const string ResourcePath = "All Nature City Effects";
        public Shader ParticleShader, MeshShader;
        public GameObject Bee, Fly, Butterfly, Leaf, Fluff, Fire, Fog, Rain, Snow, Snowstorm;
        public AudioClip SparrowSong, SparrowSongAlternate;
        static readonly Dictionary<(Material, Shader), Material> converted = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetMaterials()
        {
            foreach (var material in converted.Values)
                if (material) Destroy(material);
            converted.Clear();
        }

        internal static CityNatureAssets Load() => Resources.Load<CityNatureAssets>(ResourcePath);

        internal GameObject Spawn(GameObject prefab, Transform parent, Vector3 localPosition)
        {
            if (!prefab || !ParticleShader || !ParticleShader.isSupported) return null;
            var instance = Instantiate(prefab, parent, false);
            instance.transform.localPosition = localPosition;
            foreach (var light in instance.GetComponentsInChildren<Light>(true)) light.enabled = false;
            foreach (var renderer in instance.GetComponentsInChildren<Renderer>(true))
            {
                var shader = renderer is ParticleSystemRenderer ? ParticleShader : MeshShader;
                if (!shader || !shader.isSupported) continue;
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                    if (materials[i]) materials[i] = ConvertMaterial(materials[i], shader, renderer is ParticleSystemRenderer);
                renderer.sharedMaterials = materials;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
            return instance;
        }

        internal void PrepareBird(lb_Bird bird, string species)
        {
            if (species == "lb_sparrow")
            {
                if (SparrowSong) bird.song1 = SparrowSong;
                if (SparrowSongAlternate) bird.song2 = SparrowSongAlternate;
            }
            if (bird.TryGetComponent<AudioSource>(out var voice))
            {
                voice.playOnAwake = false;
                voice.spatialBlend = 1f;
                voice.volume = .35f;
                voice.maxDistance = 32f;
            }
            if (!MeshShader || !MeshShader.isSupported) return;
            foreach (var renderer in bird.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                    if (materials[i] && materials[i].shader &&
                        !materials[i].shader.name.StartsWith("Universal Render Pipeline/"))
                        materials[i] = ConvertMaterial(materials[i], MeshShader, false);
                renderer.sharedMaterials = materials;
            }
        }

        internal static Material ConvertMaterial(Material source, Shader shader, bool particle)
        {
            if (source.shader == shader) return source;
            if (converted.TryGetValue((source, shader), out var cached) && cached) return cached;
            var material = new Material(shader) { name = source.name + " (City URP)" };
            if (source.HasProperty("_MainTex")) material.SetTexture("_BaseMap", source.GetTexture("_MainTex"));
            if (source.HasProperty("_Color")) material.SetColor("_BaseColor", source.GetColor("_Color"));
            material.SetFloat("_Cull", (float)CullMode.Off);
            if (particle)
            {
                material.renderQueue = (int)RenderQueue.Transparent;
                material.SetOverrideTag("RenderType", "Transparent");
                material.SetFloat("_Surface", 1f);
                material.SetFloat("_ZWrite", 0f);
                material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                bool additive = (source.shader && source.shader.name.IndexOf("additive", System.StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (source.HasProperty("_DstBlend") && source.GetFloat("_DstBlend") == (float)BlendMode.One);
                material.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            }
            else
            {
                material.SetFloat("_AlphaClip", 1f);
                material.SetFloat("_Cutoff", .25f);
                material.EnableKeyword("_ALPHATEST_ON");
            }
            converted[(source, shader)] = material;
            return material;
        }

        internal static bool AttachFire(Transform parent)
        {
            var assets = Load();
            if (!assets) return false;
            var fire = assets.Spawn(assets.Fire, parent, Vector3.up * .22f);
            return fire != null;
        }
    }
}
