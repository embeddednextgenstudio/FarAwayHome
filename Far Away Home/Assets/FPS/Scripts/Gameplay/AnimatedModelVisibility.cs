using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace FarAwayHome.Gameplay
{
    // Moving models are deliberately excluded from static district cells. Budget their
    // rendering separately, per camera, without disabling AI, collisions or activities.
    [DefaultExecutionOrder(9000)]
    public sealed class AnimatedModelVisibility : MonoBehaviour
    {
        public float ActorDistance = 250;
        public float LargeModelDistance = 400;
        public float HologramDistance = 500;
        sealed class Group
        {
            public Transform Root;
            public float Range;
            public bool Hidden;
            public readonly List<SkinnedMeshRenderer> Renderers = new();
        }
        readonly Dictionary<Transform, Group> groups = new();
        readonly HashSet<SkinnedMeshRenderer> tracked = new();
        float nextDiscovery;
        public int TrackedModels => tracked.Count;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register() { SceneManager.sceneLoaded -= Loaded; SceneManager.sceneLoaded += Loaded; }
        static void Loaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name == "Main_Scene" && !FindAnyObjectByType<AnimatedModelVisibility>())
                new GameObject("Animated model visibility budget").AddComponent<AnimatedModelVisibility>();
        }
        void OnEnable() { RenderPipelineManager.beginCameraRendering += BeforeCamera; }
        void Start() { Discover(); }
        void Update() { if (Time.unscaledTime >= nextDiscovery) Discover(); }
        void Discover()
        {
            nextDiscovery = Time.unscaledTime + 2;
            foreach (var skin in FindObjectsByType<SkinnedMeshRenderer>())
            {
                // Respect other owners of forceRenderingOff, including lake wildlife.
                if (!skin || tracked.Contains(skin) || skin.forceRenderingOff || skin.GetComponentInParent<LakeResortWildlife>()) continue;
                if (skin.GetComponentInParent<InvasionTacticalCamera>() is { } view && view.OwnsAvatar(skin.transform)) continue;
                // UMA can replace a mesh before assigning its new skeleton. Do not ask
                // Unity to evaluate skinned world bounds during that intermediate state.
                if (!skin.sharedMesh || (skin.sharedMesh.bindposeCount > 0 && skin.bones.Length != skin.sharedMesh.bindposeCount)) continue;
                bool large = Vector3.Scale(skin.localBounds.size, skin.transform.lossyScale).sqrMagnitude > 64;
                var animator = skin.GetComponentInParent<Animator>();
                var root = animator ? animator.transform : skin.transform;
                if (!groups.TryGetValue(root, out var group))
                {
                    group = new Group { Root = root, Range = ActorDistance };
                    if (skin.GetComponentInParent<CityDanceHologram>()) group.Range = HologramDistance;
                    else if (large) group.Range = LargeModelDistance;
                    groups.Add(root, group);
                }
                else if (large && group.Range < LargeModelDistance)
                    group.Range = LargeModelDistance;
                tracked.Add(skin);
                group.Renderers.Add(skin);
                if (group.Hidden) skin.forceRenderingOff = true;
            }
            // Destroyed UMA wardrobe meshes must not accumulate in the discovery set.
            tracked.RemoveWhere(s => !s);
            var removed = new List<Transform>();
            foreach (var pair in groups)
            {
                pair.Value.Renderers.RemoveAll(s => !s);
                if (!pair.Key || pair.Value.Renderers.Count == 0) removed.Add(pair.Key);
            }
            foreach (var key in removed) groups.Remove(key);
        }
        void BeforeCamera(ScriptableRenderContext context, Camera camera)
        {
            if (!Application.isPlaying || !camera || camera.name == "WeaponCamera") return;
            Vector3 viewer = camera.transform.position;
            foreach (var group in groups.Values)
            {
                if (!group.Root) continue;
                bool hidden = (group.Root.position - viewer).sqrMagnitude > group.Range * group.Range;
                if (hidden == group.Hidden) continue;
                group.Hidden = hidden;
                foreach (var skin in group.Renderers) if (skin) skin.forceRenderingOff = hidden;
            }
        }
        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= BeforeCamera;
            foreach (var group in groups.Values)
            {
                group.Hidden = false;
                foreach (var skin in group.Renderers) if (skin) skin.forceRenderingOff = false;
            }
        }
    }
}
