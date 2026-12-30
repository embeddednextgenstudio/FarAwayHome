using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    public sealed partial class CityDanceHologram : MonoBehaviour
    {
        public HomeCompanionComputer.ModelPreset Model;
        public FAHClubDanceProfile Dances;
        public Shader ProjectionShader;
        public float Scale = 1;
        public int Seed;

        [Header("Dance Rotation")]
        public bool RotateWhileDancing = true;
        public float RotationSpeed = 25f;
        public bool PingPongRotation = false;
        [Range(0f, 180f)]
        public float PingPongAngle = 45f;

        [Header("Disco Body Zone Highlights")]
        public bool EnableBodyHighlights = true;
        [ColorUsage(true, true)] public Color ChestColor = new Color(1f, 0.1f, 0.2f, 1f);   // Red
        [ColorUsage(true, true)] public Color HipsColor  = new Color(1f, 0.05f, 0.15f, 1f); // Red
        [ColorUsage(true, true)] public Color LegsColor  = new Color(1f, 0.9f, 0.1f, 1f);   // Yellow
        [ColorUsage(true, true)] public Color HandsColor = new Color(0.1f, 0.5f, 1f, 1f);   // Blue

        [Tooltip("How far (in meters) the glow spreads from each bone.")]
        [Range(0.05f, 1.0f)] public float ZoneRadius = 0.28f;
        [Tooltip("Overall brightness multiplier for the disco highlights.")]
        [Range(0f, 5f)] public float HighlightIntensity = 1.8f;
        [Tooltip("Pulse speed of the disco glow.")]
        public float DiscoPulseSpeed = 4.0f;

        public bool IsDeveloperVariant { get; private set; }

        GameObject figure;
        Animator cachedAnimator;
        HomeCompanionAppearance appearance;
        FAHClubDancePlayback playback;
        readonly Dictionary<Material, Material> projections = new();
        bool initialized;

        Vector3 baseLocalScale;
        Quaternion baseLocalRotation;
        float spinAngle;

        // Cached bone transforms
        Transform chestBone, hipsBone, leftLegBone, rightLegBone, leftHandBone, rightHandBone;
        readonly Vector4[] prevPositions = new Vector4[6];

        // Shader property IDs (faster than strings in Update)
        static readonly int ZonePosID = Shader.PropertyToID("_ZonePositions");
        static readonly int ZoneColID = Shader.PropertyToID("_ZoneColors");
        static readonly int ZoneRadiusID = Shader.PropertyToID("_ZoneRadius");
        static readonly int ZoneIntensityID = Shader.PropertyToID("_ZoneIntensity");

        readonly Vector4[] zonePositions = new Vector4[6];
        readonly Vector4[] zoneColors = new Vector4[6];

        void Start()
        {
            if (Model == null || !Model.Model || !Model.Wardrobe || !ProjectionShader) return;

            var staging = new GameObject("Hologram setup");
            staging.SetActive(false);

            figure = Instantiate(Model.Model, staging.transform, false);
            foreach (var script in figure.GetComponentsInChildren<MonoBehaviour>(true)) DestroyImmediate(script);
            foreach (var c in figure.GetComponentsInChildren<Collider>(true)) DestroyImmediate(c);

            figure.SetActive(false);
            figure.transform.SetParent(transform, false);

            if (name == "Exterior visible effects" ||
                (transform.parent && transform.parent.name.EndsWith("public hologram", System.StringComparison.OrdinalIgnoreCase)))
            {
                figure.transform.localRotation = Quaternion.Euler(0f, 180f, 0f) * figure.transform.localRotation;
            }

            baseLocalRotation = figure.transform.localRotation;
            baseLocalScale = figure.transform.localScale;
            spinAngle = Seed * 37f;

            appearance = new HomeCompanionAppearance(figure.transform, Model, null);
            ApplyWardrobe();

            cachedAnimator = figure.GetComponentInChildren<Animator>(true);
            if (cachedAnimator)
            {
                cachedAnimator.fireEvents = false;
                cachedAnimator.applyRootMotion = false;
                CacheBodyBones();
            }

            figure.SetActive(true);
            InitializeGuide(cachedAnimator);

            if (cachedAnimator && FAHClubDancePlayback.CanPlay(Dances))
                playback = new FAHClubDancePlayback(cachedAnimator, Dances, Seed, Time.time);

            Destroy(staging);
            initialized = true;
        }

        void CacheBodyBones()
        {
            if (!cachedAnimator || !cachedAnimator.isHuman) return;

            chestBone = cachedAnimator.GetBoneTransform(HumanBodyBones.UpperChest)
                        ?? cachedAnimator.GetBoneTransform(HumanBodyBones.Chest);
            hipsBone = cachedAnimator.GetBoneTransform(HumanBodyBones.Hips);
            leftLegBone = cachedAnimator.GetBoneTransform(HumanBodyBones.LeftLowerLeg)
                          ?? cachedAnimator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            rightLegBone = cachedAnimator.GetBoneTransform(HumanBodyBones.RightLowerLeg)
                           ?? cachedAnimator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            leftHandBone = cachedAnimator.GetBoneTransform(HumanBodyBones.LeftHand);
            rightHandBone = cachedAnimator.GetBoneTransform(HumanBodyBones.RightHand);
        }

        void ApplyWardrobe()
        {
            IsDeveloperVariant = HomeCompanionComputer.DevelopmentUnlocked;
            appearance.Apply(new HomeCompanionDesign { Height = 1, Build = 1, Outfit = IsDeveloperVariant ? 4 : 0 }, true, null);
            figure.transform.localScale = baseLocalScale * (Scale / 0.83f);

            foreach (var renderer in figure.GetComponentsInChildren<Renderer>(true))
            {
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.sharedMaterials = renderer.sharedMaterials.Select(Project).ToArray();
            }
        }

        Material Project(Material source)
        {
            if (!source) return null;
            if (projections.TryGetValue(source, out var material)) return material;

            material = new Material(ProjectionShader) { name = source.name + " holographic projection" };
            var texture = source.HasProperty("_BaseMap") ? source.GetTexture("_BaseMap") :
                          source.HasProperty("_MainTex") ? source.GetTexture("_MainTex") : null;
            if (texture) material.SetTexture("_BaseMap", texture);
            projections[source] = material;
            return material;
        }

        void Update()
        {
            if (!initialized) return;

            if (IsDeveloperVariant != HomeCompanionComputer.DevelopmentUnlocked)
                ApplyWardrobe();

            UpdateGuide();
            playback?.Tick(Time.time);
            UpdateRotation();
            UpdateBodyHighlights();
        }

        void UpdateRotation()
        {
            if (!RotateWhileDancing || !figure) return;

            if (PingPongRotation)
            {
                float wave = Mathf.Sin((Time.time + Seed) * (RotationSpeed * Mathf.Deg2Rad));
                figure.transform.localRotation = baseLocalRotation * Quaternion.Euler(0f, wave * PingPongAngle, 0f);
            }
            else
            {
                spinAngle = Mathf.Repeat(spinAngle + RotationSpeed * Time.deltaTime, 360f);
                figure.transform.localRotation = baseLocalRotation * Quaternion.Euler(0f, spinAngle, 0f);
            }
        }

        void UpdateBodyHighlights()
        {
            if (!EnableBodyHighlights || projections.Count == 0) return;

            Transform[] bones = { chestBone, hipsBone, leftLegBone, rightLegBone, leftHandBone, rightHandBone };
            Color[] colors = { ChestColor, HipsColor, LegsColor, LegsColor, HandsColor, HandsColor };

            float dt = Mathf.Max(Time.deltaTime, 0.0001f);

            for (int i = 0; i < 6; i++)
            {
                if (bones[i] == null)
                {
                    zonePositions[i] = new Vector4(9999f, 9999f, 9999f, 0f);
                    zoneColors[i] = Vector4.zero;
                    continue;
                }

                Vector3 pos = bones[i].position;
                Vector3 prev = prevPositions[i];
                float speed = (prev == Vector3.zero) ? 0f : (pos - prev).magnitude / dt;
                prevPositions[i] = pos;

                // Combine a rhythmic disco pulse with extra brightness when that body part moves fast
                float pulse = 0.65f + 0.35f * Mathf.Sin(Time.time * DiscoPulseSpeed + i * 1.1f);
                float motionBoost = Mathf.Clamp01(speed * 0.4f);
                float strength = Mathf.Clamp01(pulse * 0.7f + motionBoost * 0.8f);

                zonePositions[i] = new Vector4(pos.x, pos.y, pos.z, strength);
                zoneColors[i] = colors[i];
            }

            foreach (var mat in projections.Values)
            {
                if (!mat) continue;
                mat.SetVectorArray(ZonePosID, zonePositions);
                mat.SetVectorArray(ZoneColID, zoneColors);
                mat.SetFloat(ZoneRadiusID, ZoneRadius * Scale);
                mat.SetFloat(ZoneIntensityID, HighlightIntensity);
            }
        }

        void OnDisable()
        {
            StopGuide();
            playback?.Dispose();
            playback = null;
        }

        void OnEnable()
        {
            if (!initialized || !figure) return;
            if (IsPublicGuide && !Guides.Contains(this)) Guides.Add(this);
            if (cachedAnimator && FAHClubDancePlayback.CanPlay(Dances))
                playback = new FAHClubDancePlayback(cachedAnimator, Dances, Seed, Time.time);
        }

        void OnDestroy()
        {
            playback?.Dispose();
            foreach (var material in projections.Values)
                if (material) Destroy(material);
        }
    }
}