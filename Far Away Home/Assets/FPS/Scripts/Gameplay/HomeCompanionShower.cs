using UnityEngine;

namespace FarAwayHome.Gameplay
{
    public sealed class HomeCompanionShower : MonoBehaviour
    {
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int LegacyColor = Shader.PropertyToID("_Color");
        Renderer m_Status;
        AudioSource m_Water;
        CompanionBedSleep m_Occupant;
        internal Transform StandingPoint { get; private set; }

        internal static HomeCompanionShower GetOrCreate(BoxCollider interior)
        {
            Transform home = interior.transform.parent;
            if (home == null) return null;
            var existing = home.GetComponentInChildren<HomeCompanionShower>();
            if (existing != null) return existing;

            var stall = new GameObject("Companion Shower");
            stall.transform.SetParent(home, false);
            // West of the bedroom partition, clear of the bed and entry path.
            stall.transform.localPosition = new Vector3(-5.35f, 0f, -4.1f);
            var shower = stall.AddComponent<HomeCompanionShower>();
            shower.Build();
            return shower;
        }

        void Build()
        {
            var wall = new Color(.17f, .23f, .29f);
            var frame = new Color(.32f, .40f, .46f);
            Panel("Shower tray", new Vector3(0f, .07f, 0f), new Vector3(1.9f, .14f, 1.8f), frame);
            Panel("Left wall", new Vector3(-.90f, 1.20f, 0f), new Vector3(.10f, 2.4f, 1.8f), wall);
            Panel("Right wall", new Vector3(.90f, 1.20f, 0f), new Vector3(.10f, 2.4f, 1.8f), wall);
            Panel("Back wall", new Vector3(0f, 1.20f, -.85f), new Vector3(1.8f, 2.4f, .10f), wall);
            Panel("Opaque privacy door", new Vector3(0f, 1.20f, .85f), new Vector3(1.8f, 2.4f, .10f), wall);
            Panel("Ceiling", new Vector3(0f, 2.35f, 0f), new Vector3(1.9f, .10f, 1.8f), frame);
            Panel("Door frame left", new Vector3(-.83f, 1.2f, .91f), new Vector3(.10f, 2.4f, .06f), frame);
            Panel("Door frame right", new Vector3(.83f, 1.2f, .91f), new Vector3(.10f, 2.4f, .06f), frame);
            Panel("Door handle", new Vector3(.61f, 1.04f, .94f), new Vector3(.05f, .32f, .08f), frame);
            Panel("Shower head", new Vector3(0f, 2.22f, -.24f), new Vector3(.37f, .10f, .32f), frame);
            m_Status = Panel("Occupancy indicator", new Vector3(0f, 2.21f, .92f),
                new Vector3(.47f, .065f, .06f), ReadyColor);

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

            StandingPoint = new GameObject("Standing point").transform;
            StandingPoint.SetParent(transform, false);
            StandingPoint.localPosition = new Vector3(0f, .14f, 0f);
            StandingPoint.localRotation = Quaternion.Euler(0f, 180f, 0f);

            m_Water = gameObject.AddComponent<AudioSource>();
            m_Water.playOnAwake = false;
            m_Water.loop = true;
            m_Water.spatialBlend = 1f;
            m_Water.volume = .32f;
            m_Water.minDistance = 1.3f;
            m_Water.maxDistance = 7f;
            m_Water.clip = CreateWaterLoop();
        }

        static Color ReadyColor => new Color(.24f, .79f, .71f);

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

        static AudioClip CreateWaterLoop()
        {
            const int sampleRate = 24000;
            var samples = new float[sampleRate * 2];
            var random = new System.Random(1781);
            float low = 0f;
            float spray = 0f;
            for (int i = 0; i < samples.Length; i++)
            {
                float noise = (float)random.NextDouble() * 2f - 1f;
                low = Mathf.Lerp(low, noise, .028f);
                spray = Mathf.Lerp(spray, noise, .48f);
                float edge = Mathf.Clamp01(Mathf.Min(i, samples.Length - 1 - i) / 96f);
                samples[i] = (spray - low) * .15f * edge;
            }
            var clip = AudioClip.Create("Shower water", samples.Length, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        internal bool Reserve(CompanionBedSleep companion)
        {
            if (m_Occupant != null) return false;
            m_Occupant = companion;
            return true;
        }

        internal void RunWater()
        {
            Tint(m_Status, new Color(1f, .55f, .22f));
            m_Water.Play();
        }

        internal void Release(CompanionBedSleep companion)
        {
            if (m_Occupant != companion) return;
            m_Occupant = null;
            m_Water.Stop();
            Tint(m_Status, ReadyColor);
        }

        void OnDestroy()
        {
            if (m_Water != null && m_Water.clip != null) Destroy(m_Water.clip);
        }
    }

    public sealed partial class CompanionBedSleep
    {
        HomeCompanionShower m_Shower;
        float m_ShowerEnd = -1f;

        void StartShower()
        {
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
            m_ShowerEnd = Time.time + 12f;
            m_Shower.RunWater();
            ShowHomeMessage(CompanionName + " is taking a private shower.");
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

        void ReleaseShower()
        {
            if (m_ShowerEnd < 0f) return;
            m_ShowerEnd = -1f;
            if (m_Shower != null) m_Shower.Release(this);
        }
    }
}
