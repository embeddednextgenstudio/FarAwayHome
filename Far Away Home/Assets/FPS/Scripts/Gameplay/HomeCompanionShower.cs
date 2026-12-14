using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FarAwayHome.Gameplay
{
    public sealed partial class HomeCompanionShower : MonoBehaviour
    {
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int LegacyColor = Shader.PropertyToID("_Color");
        Renderer m_Status;
        AudioSource m_Water;
        AudioSource m_Valve;
        AudioClip m_ValveOpen;
        AudioClip m_ValveClose;
        Material m_GlassMaterial;
        Material m_DropletMaterial;
        ParticleSystem m_Stream;
        ParticleSystem m_BodySplash;
        ParticleSystem m_TraySplash;
        Transform m_Chest;
        CompanionRinseMotion m_Rinse;
        Transform m_DoorHinge;
        Transform m_Guest;
        bool m_DoorOpen;
        CompanionBedSleep m_Occupant;
        internal Transform StandingPoint { get; private set; }

        internal static HomeCompanionShower GetOrCreate(BoxCollider interior)
        {
            Transform home = interior.transform.parent;
            if (home == null) return null;
            var existing = home.GetComponentInChildren<HomeCompanionShower>();
            if (existing != null) return existing;

            // West of the bedroom partition, clear of the bed and entry path.
            return Create(home, new Vector3(-5.35f, 0f, -4.1f), "Companion Shower");
        }

        internal static HomeCompanionShower Create(Transform parent, Vector3 position, string label, bool showSign = true)
        {
            var stall = new GameObject(label);
            stall.transform.SetParent(parent, false);
            stall.transform.localPosition = position;
            var shower = stall.AddComponent<HomeCompanionShower>();
            shower.Build(showSign);
            return shower;
        }

        void Build(bool showSign)
        {
            var wall = new Color(.17f, .23f, .29f);
            var frame = new Color(.32f, .40f, .46f);
            Panel("Shower tray", new Vector3(0f, .07f, 0f), new Vector3(1.9f, .14f, 1.8f), frame);
            Panel("Left wall", new Vector3(-.90f, 1.20f, 0f), new Vector3(.10f, 2.4f, 1.8f), wall);
            Panel("Right wall", new Vector3(.90f, 1.20f, 0f), new Vector3(.10f, 2.4f, 1.8f), wall);
            Panel("Back wall", new Vector3(0f, 1.20f, -.85f), new Vector3(1.8f, 2.4f, .10f), wall);
            var door = Panel("Clear glass door", new Vector3(0f, 1.20f, .85f), new Vector3(1.8f, 2.4f, .035f),
                new Color(.62f, .85f, .9f, .13f));
            m_GlassMaterial = TransparentMaterial(door.sharedMaterial.shader, "Shower glass");
            m_GlassMaterial.renderQueue = (int)RenderQueue.Transparent + 25;
            m_GlassMaterial.SetFloat("_Smoothness", .82f);
            door.sharedMaterial = m_GlassMaterial;
            door.shadowCastingMode = ShadowCastingMode.Off;
            door.receiveShadows = false;
            m_DoorHinge = new GameObject("Glass door hinge").transform;
            m_DoorHinge.SetParent(transform, false);
            m_DoorHinge.localPosition = new Vector3(-.87f, 0f, .85f);
            door.transform.SetParent(m_DoorHinge, true);
            Panel("Ceiling", new Vector3(0f, 2.35f, 0f), new Vector3(1.9f, .10f, 1.8f), frame);
            Panel("Door frame left", new Vector3(-.83f, 1.2f, .91f), new Vector3(.10f, 2.4f, .06f), frame);
            Panel("Door frame right", new Vector3(.83f, 1.2f, .91f), new Vector3(.10f, 2.4f, .06f), frame);
            var handle = Panel("Door handle", new Vector3(.61f, 1.04f, .94f), new Vector3(.05f, .32f, .08f), frame);
            handle.transform.SetParent(m_DoorHinge, true);
            Panel("Shower head", new Vector3(0f, 2.22f, -.22f), new Vector3(.37f, .10f, .32f), frame);
            var fill = new GameObject("Shower fill").AddComponent<Light>();
            fill.transform.SetParent(transform, false);
            fill.transform.localPosition = new Vector3(0f, 2.08f, .62f);
            fill.type = LightType.Point;
            fill.color = new Color(.91f, .95f, 1f);
            fill.range = 2.8f;
            fill.intensity = 1.15f;
            fill.shadows = LightShadows.None;
            m_Status = Panel("Occupancy indicator", new Vector3(0f, 2.21f, .92f),
                new Vector3(.47f, .065f, .06f), ReadyColor);

            if (showSign)
            {
                var sign = new GameObject("Shower sign");
                sign.transform.SetParent(transform, false);
                sign.transform.localPosition = new Vector3(0f, 1.96f, .925f);
                sign.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                var label = sign.AddComponent<TextMesh>();
                label.text = "SHOWER";
                label.anchor = TextAnchor.MiddleCenter;
                label.characterSize = .09f;
                label.fontSize = 48;
                label.color = new Color(.85f, .93f, .97f);
            }

            StandingPoint = new GameObject("Standing point").transform;
            StandingPoint.SetParent(transform, false);
            StandingPoint.localPosition = new Vector3(0f, .14f, .22f);

            var particleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            m_DropletMaterial = TransparentMaterial(particleShader ? particleShader : door.sharedMaterial.shader, "Shower droplets");
            m_DropletMaterial.SetColor(BaseColor, new Color(.83f, .95f, 1f, .66f));
            m_Stream = MakeWater("Falling water", new Vector3(0f, 2.15f, .18f), Vector3.down,
                .39f, 4.5f, .017f, .24f, 9f, 370f, true);
            m_BodySplash = MakeWater("Shoulder splashes", new Vector3(0f, 1.50f, 0f), Vector3.up,
                .19f, .74f, .014f, .18f, 56f, 68f, false);
            m_TraySplash = MakeWater("Tray splashes", new Vector3(0f, .15f, 0f), Vector3.up,
                .21f, .67f, .015f, .27f, 60f, 85f, false);
            BuildShowerSupplies();

            m_Water = AddShowerAudio(new Vector3(0f, 1.25f, 0f), .7f);
            m_Water.loop = true;
            m_Water.clip = CreateWaterLoop();
            m_Valve = AddShowerAudio(new Vector3(0f, 1.1f, -.77f), .55f);
            m_ValveOpen = CreateValveSound(true);
            m_ValveClose = CreateValveSound(false);
        }

        static Color ReadyColor => new Color(.24f, .79f, .71f);

        AudioSource AddShowerAudio(Vector3 position, float volume)
        {
            var sound = new GameObject("Shower audio");
            sound.transform.SetParent(transform, false);
            sound.transform.localPosition = position;
            var source = sound.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.dopplerLevel = 0f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 1.5f;
            source.maxDistance = 8f;
            source.volume = volume;
            return source;
        }

        internal static Material TransparentMaterial(Shader shader, string label)
        {
            var material = new Material(shader) { name = label, renderQueue = (int)RenderQueue.Transparent };
            ConfigureTransparentMaterial(material);
            return material;
        }

        internal static Material CreateWetFabric(Material source)
        {
            Material material;
            if (source.HasProperty("_Surface"))
                material = new Material(source);
            else
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                if (!shader) return null;
                material = new Material(shader);
                if (source.HasProperty("_BaseMap"))
                {
                    material.SetTexture("_BaseMap", source.GetTexture("_BaseMap"));
                    material.SetTextureScale("_BaseMap", source.GetTextureScale("_BaseMap"));
                    material.SetTextureOffset("_BaseMap", source.GetTextureOffset("_BaseMap"));
                }
                if (source.HasProperty(BaseColor)) material.SetColor(BaseColor, source.GetColor(BaseColor));
            }
            material.name = source.name + " (wet fabric)";
            ConfigureTransparentMaterial(material);
            var color = material.GetColor(BaseColor);
            color.a *= .92f;
            material.SetColor(BaseColor, color);
            material.SetFloat("_Smoothness", .78f);
            material.renderQueue = (int)RenderQueue.Transparent + 5;
            return material;
        }

        static void ConfigureTransparentMaterial(Material material)
        {
            material.SetOverrideTag("RenderType", "Transparent");
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            material.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        }

        ParticleSystem MakeWater(string label, Vector3 position, Vector3 direction, float lifetime,
            float speed, float size, float radius, float angle, float rate, bool falling)
        {
            var emitter = new GameObject(label);
            emitter.transform.SetParent(transform, false);
            emitter.transform.localPosition = position;
            emitter.transform.localRotation = Quaternion.FromToRotation(Vector3.forward, direction);
            var particles = emitter.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particles.main;
            main.playOnAwake = false;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * .77f, lifetime);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * .78f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * .55f, size);
            main.gravityModifier = .7f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 220;
            var emission = particles.emission;
            emission.rateOverTime = rate;
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.radius = radius;
            shape.angle = angle;
            var renderer = particles.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = m_DropletMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.renderMode = falling ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
            renderer.lengthScale = falling ? 4f : 1f;
            renderer.velocityScale = falling ? .025f : 0f;
            return particles;
        }

        Renderer Panel(string label, Vector3 position, Vector3 scale, Color color)
        {
            var piece = GameObject.CreatePrimitive(PrimitiveType.Cube);
            piece.name = label;
            piece.transform.SetParent(transform, false);
            piece.transform.localPosition = position;
            piece.transform.localScale = scale;
            var renderer = piece.GetComponent<Renderer>();
            Tint(renderer, color);
            return renderer;
        }

        static void Tint(Renderer renderer, Color color)
        {
            var properties = new MaterialPropertyBlock();
            properties.SetColor(BaseColor, color);
            properties.SetColor(LegacyColor, color);
            renderer.SetPropertyBlock(properties);
        }

        const int SoundSampleRate = 24000;

        static AudioClip CreateWaterLoop()
        {
            const int seconds = 5;
            var samples = new float[SoundSampleRate * seconds];
            var random = new System.Random(1781);
            var noise = new float[samples.Length];
            for (int i = 0; i < noise.Length; i++)
                noise[i] = (float)random.NextDouble() * 2f - 1f;

            float low = 0f;
            float spray = 0f;
            // Prime the filters with the end of the same noise so the loop joins cleanly.
            for (int i = noise.Length - 512; i < noise.Length; i++)
            {
                low = Mathf.Lerp(low, noise[i], .024f);
                spray = Mathf.Lerp(spray, noise[i], .55f);
            }
            for (int i = 0; i < samples.Length; i++)
            {
                low = Mathf.Lerp(low, noise[i], .024f);
                spray = Mathf.Lerp(spray, noise[i], .55f);
                float phase = i * (2f * Mathf.PI / samples.Length);
                float pressure = .37f + .045f * Mathf.Sin(phase * 13f) + .028f * Mathf.Sin(phase * 29f);
                samples[i] = (spray - low) * pressure + low * .48f;
            }

            // Short, scattered drops hitting the tray sit underneath the spray.
            for (int drop = 0; drop < 240; drop++)
            {
                int start = random.Next(samples.Length);
                float tone = Mathf.Lerp(600f, 2100f, (float)random.NextDouble());
                float strength = Mathf.Lerp(.018f, .065f, (float)random.NextDouble());
                for (int i = 0; i < 360; i++)
                {
                    float t = i / (float)SoundSampleRate;
                    samples[(start + i) % samples.Length] +=
                        strength * Mathf.Sin(2f * Mathf.PI * tone * t) * Mathf.Exp(-t * 350f);
                }
            }

            return MakeAudioClip("Shower spray and splashes", samples);
        }

        static AudioClip CreateValveSound(bool opening)
        {
            var samples = new float[SoundSampleRate / 4];
            var random = new System.Random(opening ? 102 : 103);
            float rumble = 0f;
            for (int i = 0; i < samples.Length; i++)
            {
                float t = i / (float)SoundSampleRate;
                float noise = (float)random.NextDouble() * 2f - 1f;
                rumble = Mathf.Lerp(rumble, noise, .16f);
                float hit = Mathf.Min(1f, t * 850f) * Mathf.Exp(-t * 42f);
                float tone = Mathf.Sin(2f * Mathf.PI * (opening ? 185f : 125f) * t);
                samples[i] = (noise * .10f + rumble * .38f + tone * .12f) * hit;
            }
            return MakeAudioClip(opening ? "Shower valve open" : "Shower valve close", samples);
        }

        static AudioClip MakeAudioClip(string label, float[] samples)
        {
            var clip = AudioClip.Create(label, samples.Length, 1, SoundSampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        internal bool Reserve(CompanionBedSleep companion)
        {
            if (m_Occupant != null) return false;
            m_Occupant = companion;
            return true;
        }

        internal bool IsInsideStall(Vector3 worldPosition)
        {
            Vector3 local = transform.InverseTransformPoint(worldPosition);
            return Mathf.Abs(local.x) < .80f && local.z > -.80f && local.z < .74f &&
                   local.y > -.3f && local.y < 2.2f;
        }

        internal bool IsNearEntrance(Vector3 worldPosition)
        {
            Vector3 local = transform.InverseTransformPoint(worldPosition);
            return Mathf.Abs(local.x) < 1.06f && local.z >= .74f && local.z < 2.10f &&
                   local.y > -.3f && local.y < 2.2f;
        }

        internal bool OpenFor(Transform guest)
        {
            if (m_Occupant == null || m_Guest == guest || !IsNearEntrance(guest.position)) return false;
            m_Guest = guest;
            return true;
        }

        internal bool DoorOpen => m_DoorOpen;

        internal void RunWater(Animator animator, bool playValve = true)
        {
            Tint(m_Status, new Color(1f, .55f, .22f));
            if (animator && animator.avatar && animator.avatar.isValid && animator.isHuman)
            {
                m_Chest = animator.GetBoneTransform(HumanBodyBones.UpperChest) ??
                          animator.GetBoneTransform(HumanBodyBones.Chest);
                m_Rinse = new CompanionRinseMotion(animator);
            }
            LateUpdate();
            m_Stream.Play();
            m_BodySplash.Play();
            m_TraySplash.Play();
            if (playValve) m_Valve.PlayOneShot(m_ValveOpen);
            m_Water.Play();
        }

        void LateUpdate()
        {
            if (m_Occupant && m_Occupant.IsInSeatedPose) m_Rinse?.Restore();
            else m_Rinse?.Tick();
            FollowFoam();
            if (m_Chest != null)
                m_BodySplash.transform.position = m_Chest.position + transform.up * .18f;
            if (!m_DoorHinge) return;
            bool keepOpen = m_Guest && (IsInsideStall(m_Guest.position) || IsNearEntrance(m_Guest.position));
            if (!keepOpen) m_Guest = null;
            if (keepOpen == m_DoorOpen) return;
            m_DoorOpen = keepOpen;
            m_DoorHinge.localRotation = Quaternion.Euler(0f, keepOpen ? -105f : 0f, 0f);
        }

        internal void Release(CompanionBedSleep companion)
        {
            if (m_Occupant != companion) return;
            m_Occupant = null;
            StopWater();
        }

        internal void StopWater(bool playValve = true)
        {
            bool waterWasRunning = m_Water.isPlaying;
            m_Chest = null;
            m_Rinse?.Restore();
            m_Rinse = null;
            ClearShowerCare();
            m_Stream.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            m_BodySplash.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            m_TraySplash.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            m_Water.Stop();
            if (playValve && waterWasRunning && m_Valve.isActiveAndEnabled) m_Valve.PlayOneShot(m_ValveClose);
            Tint(m_Status, ReadyColor);
        }

        static void DestroyGenerated(Object value)
        {
            if (!value) return;
            if (Application.isPlaying) Destroy(value);
            else DestroyImmediate(value);
        }

        void OnDestroy()
        {
            if (m_Water) DestroyGenerated(m_Water.clip);
            DestroyGenerated(m_ValveOpen);
            DestroyGenerated(m_ValveClose);
            DestroyGenerated(m_GlassMaterial);
            DestroyGenerated(m_DropletMaterial);
        }
    }

    public sealed partial class CompanionBedSleep
    {
        HomeCompanionShower m_Shower;
        float m_ShowerEnd = -1f;
        int m_PreShowerUmaOutfit;
        bool m_PreShowerUmaShoes;
        readonly Dictionary<Renderer, (Material[] materials, bool enabled)> m_PreShowerClothes = new();
        System.Action m_ResumeFittedLingerie;

        void StartShower() => StartShowerCycle(60f);

        void StartShowerCycle(float duration)
        {
            if (!HomeCompanionComputer.DevelopmentUnlocked) return;
            if (!CanSpendTimeTogether() || !IsInsideHome(transform.position))
            {
                ShowHomeMessage("Both of you need to be safely inside the home.");
                return;
            }

            if (!m_Shower) m_Shower = HomeCompanionShower.GetOrCreate(HomeInterior);
            if (!m_Shower || !IsInsideHome(m_Shower.StandingPoint.position)) return;
            if (!m_Shower.Reserve(this))
            {
                ShowHomeMessage("The shower is occupied.");
                return;
            }

            if (!PlayHomeActivity("Home Standing Pose", m_Shower.StandingPoint))
            {
                m_Shower.Release(this);
                return;
            }
            m_ShowerEnd = Time.time + duration;
            PutOnShowerClothes();
            m_Shower.RunWater(m_Animator);
            ShowHomeMessage(CompanionName + " is taking a shower.");
        }

        void PutOnShowerClothes()
        {
            if (m_UmaWardrobe)
            {
                m_PreShowerUmaOutfit = m_UmaWardrobe.CurrentOutfit;
                m_PreShowerUmaShoes = m_UmaWardrobe.Shoes;
                m_UmaWardrobe.SetOutfit(4, false);
                return;
            }

            m_ResumeFittedLingerie ??= SuspendFittedLingerie();
            if (HomeTop && SkinToneBaseLayerTop)
            {
                SaveShowerClothes(HomeTop);
                HomeTop.sharedMaterial = SkinToneBaseLayerTop;
            }
            if (BaseLayerLowerBody && SkinToneBaseLayerShorts && HomePants && HomePants != HomeTop)
            {
                var materials = BaseLayerLowerBody.sharedMaterials;
                if (materials.Length >= 2)
                {
                    SaveShowerClothes(HomePants);
                    SaveShowerClothes(BaseLayerLowerBody);
                    materials[1] = SkinToneBaseLayerShorts;
                    BaseLayerLowerBody.sharedMaterials = materials;
                    BaseLayerLowerBody.enabled = true;
                    HomePants.enabled = false;
                }
            }
            else if (HomePants && HomePants != HomeTop && SkinToneBaseLayerPants)
            {
                SaveShowerClothes(HomePants);
                HomePants.sharedMaterial = SkinToneBaseLayerPants;
            }
            foreach (var footwear in new[] { HomeBoots, HomeSocks })
            {
                if (footwear == null) continue;
                foreach (var item in footwear)
                {
                    if (!item) continue;
                    SaveShowerClothes(item);
                    item.enabled = false;
                }
            }
        }

        void SaveShowerClothes(Renderer item)
        {
            if (!m_PreShowerClothes.ContainsKey(item))
                m_PreShowerClothes.Add(item, (item.sharedMaterials, item.enabled));
        }

        void UpdateShower()
        {
            if (m_AtHome && !m_Shower) m_Shower = HomeCompanionShower.GetOrCreate(HomeInterior);
            if (m_ShowerEnd < 0f) return;
            if (Time.time < m_ShowerEnd && CanSpendTimeTogether()) return;

            bool finished = Time.time >= m_ShowerEnd;
            WakeUp(false);
            if (finished) ShowHomeMessage(CompanionName + " finished showering.");
        }

        string ShowerPrompt()
        {
            if (m_ShowerEnd < 0f || !m_Shower || m_PlayerInput == null) return null;
            Vector3 position = m_PlayerInput.transform.position;
            if (m_Shower.IsInsideStall(position))
                return "Q / D-pad Up · Shower items and poses";
            if (!m_Shower.IsNearEntrance(position)) return null;
            return m_Shower.DoorOpen ? "Step into the shower" : "E / X · Join " + CompanionName;
        }

        void UpdateShowerInteraction()
        {
            if (!m_Shower || m_GestureStarted >= 0f || !m_PlayerInput.CanProcessInput() ||
                (m_Dialogue != null && m_Dialogue.IsOpen) || !m_Interact.WasPressedThisFrame()) return;

            Transform player = m_PlayerInput.transform;
            if (m_Shower.OpenFor(player))
            {
                m_ShowerEnd = Mathf.Max(m_ShowerEnd, Time.time + 30f);
                return;
            }

            if (m_Shower.IsInsideStall(player.position) && (player.position - transform.position).sqrMagnitude <= 1.21f &&
                BeginGesture(2.3f, touchShoulder: true))
                m_ShowerEnd = Mathf.Max(m_ShowerEnd, Time.time + 2.6f);
        }

        void ReleaseShower()
        {
            if (m_ShowerEnd < 0f) return;
            m_ShowerEnd = -1f;
            m_RoutineShower = false;
            CloseShowerMenu();
            EndGesture();
            if (m_Shower != null) m_Shower.Release(this);
            RestoreShowerClothes();
        }

        internal System.Action BeginCarrierShowerOutfit()
        {
            if (m_ShowerEnd >= 0f) return null;
            PutOnShowerClothes();
            return RestoreShowerClothes;
        }

        void RestoreShowerClothes()
        {
            if (m_UmaWardrobe) m_UmaWardrobe.SetOutfit(m_PreShowerUmaOutfit, m_PreShowerUmaShoes);
            foreach (var entry in m_PreShowerClothes)
            {
                if (!entry.Key) continue;
                entry.Key.sharedMaterials = entry.Value.materials;
                entry.Key.enabled = entry.Value.enabled;
            }
            m_PreShowerClothes.Clear();
            var resume = m_ResumeFittedLingerie;
            m_ResumeFittedLingerie = null;
            resume?.Invoke();
        }
    }
}
