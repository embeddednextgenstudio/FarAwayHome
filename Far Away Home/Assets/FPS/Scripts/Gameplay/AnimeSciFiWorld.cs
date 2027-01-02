using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace FarAwayHome.Gameplay
{
    public sealed class AnimeSciFiWorld : MonoBehaviour
    {
        const string ResourceName = "AnimeSciFiWorld";
        const int NodeBudget = 900;
        static readonly string[] ScreenNames = { "screen", "billboard", "projection", "display", "television" };
        static readonly string[] SoilNames = { "shore sediment", "regolith", "ground", "terrain" };
        static readonly string[] GroundNames = { "regolith", "basalt", "sandstone", "sediment", "asphalt", "paving", "soil", "terrain", "mineral sand", "park grass" };
        static readonly string[] SurfaceExemptions =
        {
            "screen", "billboard", "projection", "display", "video", "hologram", "glass", "lens", "gauge",
            "decal", "warning flash", "thruster", "engine flame", "water",
            // These materials use PBR reflection probes or detail normals supplied by gameplay.
            "asphalt", "compositeroad", "wet road", "cut & weave", "store fabric", "phoenix gt"
        };
        readonly Stack<Transform> remaining = new();
        readonly List<GameObject> roots = new();
        readonly List<Material> slots = new();
        readonly Dictionary<(Material Source, int Profile), Material> variants = new();
        readonly List<(Material Source, int Profile)> retired = new();
        readonly HashSet<Material> untouched = new();
        Shader cel;
        float nextSweep;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Install()
        {
            SceneManager.sceneLoaded -= Loaded;
            SceneManager.sceneLoaded += Loaded;
        }

        internal static void Loaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name is not ("Main_Scene" or "MainScene" or "IntroMenu")) return;
            if (scene.name == "Main_Scene" && FreeRoamSession.ShadowsLaunchRequested) return;
            var shader = Resources.Load<Shader>(ResourceName);
            if (!shader || !shader.isSupported) return;
            var root = new GameObject("Anime sci-fi world materials");
            SceneManager.MoveGameObjectToScene(root, scene);
            root.AddComponent<AnimeSciFiWorld>().cel = shader;
        }

        void Update()
        {
            if (!cel) return;
            if (remaining.Count == 0)
            {
                if (Time.unscaledTime < nextSweep) return;
                StartSweep();
            }
            AdvanceSweep();
            if (remaining.Count == 0) nextSweep = Time.unscaledTime + 8f;
        }

        void StartSweep()
        {
            foreach (var pair in variants)
                if (!pair.Key.Source) retired.Add(pair.Key);
            foreach (var source in retired)
            {
                if (variants[source]) Destroy(variants[source]);
                variants.Remove(source);
            }
            retired.Clear();
            untouched.RemoveWhere(material => !material);
            gameObject.scene.GetRootGameObjects(roots);
            for (int i = roots.Count - 1; i >= 0; i--) remaining.Push(roots[i].transform);
            roots.Clear();
        }

        void AdvanceSweep()
        {
            double deadline = Time.realtimeSinceStartupAsDouble + .0016;
            for (int count = 0; count < NodeBudget && remaining.Count > 0; count++)
            {
                var node = remaining.Pop();
                if (node)
                {
                    for (int child = node.childCount - 1; child >= 0; child--)
                        remaining.Push(node.GetChild(child));
                    if (node.TryGetComponent<Renderer>(out var renderer)) Style(renderer);
                }
                if ((count & 31) == 31 && Time.realtimeSinceStartupAsDouble >= deadline) break;
            }
        }

        void Style(Renderer renderer)
        {
            if (renderer.GetComponentInParent<TitleAssault>(true)) return;
            if (renderer is not MeshRenderer && renderer is not SkinnedMeshRenderer) return;
            if (renderer is SkinnedMeshRenderer && renderer.GetComponentInParent<HeroCelLighting>(true)) return;
            // Static billboards and projector screens can carry live textures supplied by other systems.
            string label = renderer.name;
            if (Contains(label, ScreenNames)) return;
            bool facade = label is "Tower core" or "Crown cap" or "Service podium roof" or "Tower structural frame";
            bool window = label is "Occupied window" or "Side window" ||
                (label is "Sodium" or "Verdigris" or "Orchid" && renderer.transform.parent &&
                 renderer.transform.parent.name == "Batched facade");
            renderer.GetSharedMaterials(slots);
            bool changed = false;
            for (int i = 0; i < slots.Count; i++)
            {
                var source = slots[i];
                if (!source || untouched.Contains(source) || source.shader == cel) continue;
                int profile = window ? 2 : facade ? 1 : 0;
                var key = (source, profile);
                if (!variants.TryGetValue(key, out var material))
                {

                    if (!Eligible(source))
                    {
                        untouched.Add(source);
                        continue;
                    }
                    material = CreateVariant(source, cel, profile);
                    variants.Add(key, material);
                }
                slots[i] = material;
                changed = true;
            }
            if (changed) renderer.SetSharedMaterials(slots);
            slots.Clear();
        }

        public static bool Eligible(Material material)
        {
            if (!material || !material.shader) return false;
            string shader = material.shader.name;
            bool lit = shader is "Universal Render Pipeline/Lit" or "Universal Render Pipeline/Simple Lit";
            bool paintedSoil = shader == "Universal Render Pipeline/Unlit" &&
                Contains(material.name, SoilNames);
            if ((!lit && !paintedSoil) || material.renderQueue >= (int)RenderQueue.Transparent) return false;
            if (material.HasProperty("_Surface") && material.GetFloat("_Surface") > .5f) return false;
            return material.name == "Ion glass" || !Contains(material.name, SurfaceExemptions);
        }

        public static Material CreateVariant(Material source, Shader shader, int profile = 0)
        {
            var material = new Material(shader)
            {
                name = source.name + " · Anime sci-fi",
                renderQueue = source.renderQueue,
                enableInstancing = source.enableInstancing,
                doubleSidedGI = source.doubleSidedGI
            };
            CopyMap(source, material, "_BaseMap");
            CopyMap(source, material, "_EmissionMap");
            if (source.HasProperty("_BaseColor")) material.SetColor("_BaseColor", source.GetColor("_BaseColor"));
            if (source.HasProperty("_EmissionColor")) material.SetColor("_EmissionColor", source.GetColor("_EmissionColor"));
            foreach (string key in SurfaceFloats)
                if (source.HasProperty(key)) material.SetFloat(key, source.GetFloat(key));
            if (source.IsKeywordEnabled("_ALPHATEST_ON") ||
                (source.HasProperty("_AlphaClip") && source.GetFloat("_AlphaClip") > .5f))
                material.EnableKeyword("_ALPHATEST_ON");
            if (source.IsKeywordEnabled("_EMISSION")) material.EnableKeyword("_EMISSION");
            bool ground = Contains(source.name, GroundNames);
            material.SetFloat("_GroundStyle", ground ? 1f : 0f);
            material.SetFloat("_FacadeStyle", profile);
            return material;
        }

        static readonly string[] SurfaceFloats = { "_Cull", "_Cutoff", "_Metallic", "_Smoothness" };
        static bool Contains(string text, string[] fragments)
        {
            foreach (var word in fragments)
                if (text.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        static void CopyMap(Material source, Material destination, string key)
        {
            if (!source.HasProperty(key) || !source.GetTexture(key)) return;
            destination.SetTexture(key, source.GetTexture(key));
            destination.SetTextureScale(key, source.GetTextureScale(key));
            destination.SetTextureOffset(key, source.GetTextureOffset(key));
        }

        void OnDestroy()
        {
            foreach (var material in variants.Values)
                if (material) Destroy(material);
            variants.Clear();
        }
    }
}
