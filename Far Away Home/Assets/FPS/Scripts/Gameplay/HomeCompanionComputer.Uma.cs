using System;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;

namespace FarAwayHome.Gameplay
{
    public sealed partial class HomeCompanionComputer
    {
        static readonly string[] UmaPresets =
        {
            "Neutral", "Young adult (25+)", "Curvy", "Full-figured",
            "Mature (50)", "Homemaker", "Glam mature"
        };
        static readonly string[] UmaHair = { "Curved bob", "Updo", "Long swept", "Pulled back" };
        static readonly string[] UmaFaces = { "Soft oval", "Round", "Angular", "Narrow", "Mature" };

        HomeUmaCompanionSettings m_UmaSettings;
        HomeUmaCompanion m_UmaPreview;
        HomeUmaCompanion m_PendingUma;
        HomeCompanionDesign m_PendingUmaDesign;
        float m_UmaDeadline;
        bool m_FacePreview;
        float m_PreviewYaw;

        bool IsUmaDraft => m_Draft != null && Models[m_Draft.Model].Uma;
        GameObject GlassesPrefab => m_UmaSettings ? m_UmaSettings.Glasses : null;

        void LoadUmaSettings()
        {
            m_UmaSettings = Resources.Load<HomeUmaCompanionSettings>("CompanionDesigner/UMA Options");
            if (!m_UmaSettings || !m_UmaSettings.FemaleModel || Models == null || Models.Length == 0) return;
            if (Models.Any(preset => preset.Uma)) return;

            var preset = new ModelPreset
            {
                Label = "Custom human",
                Model = m_UmaSettings.FemaleModel,
                Wardrobe = DefaultCompanion,
                Controller = Models[0].Controller,
                Uma = true
            };
            Array.Resize(ref Models, Models.Length + 1);
            Models[Models.Length - 1] = preset;
        }

        void BeginUmaSummon(GameObject go, ModelPreset preset, HomeCompanionDesign design)
        {
            var agent = go.AddComponent<NavMeshAgent>();
            agent.enabled = false;
            m_PendingUma = go.AddComponent<HomeUmaCompanion>();
            m_PendingUma.Configure(m_UmaSettings, preset.Controller, false);
            m_PendingUma.Queue(design, null);
            m_PendingUmaDesign = design;
            m_UmaDeadline = Time.unscaledTime + 24f;
            m_Status = "Building UMA companion…";
            go.transform.SetPositionAndRotation(ArrivalPoint.position - Vector3.up * 18f, ArrivalPoint.rotation);
            go.transform.SetParent(transform, true);
        }

        void UpdatePendingUma()
        {
            if (m_PendingUma.Ready)
            {
                GameObject go = m_PendingUma.gameObject;
                var design = m_PendingUmaDesign;
                m_PendingUma = null;
                m_PendingUmaDesign = null;
                FinishSummon(go, Models[design.Model], design, null);
                return;
            }
            if (Time.unscaledTime < m_UmaDeadline) return;

            CancelPendingUma();
            m_Status = "UMA build timed out. Your slot is saved.";
        }

        void CancelPendingUma()
        {
            if (m_PendingUma) Destroy(m_PendingUma.gameObject);
            m_PendingUma = null;
            m_PendingUmaDesign = null;
        }

        void ApplyUmaPreset(int next)
        {
            var preset = next switch
            {
                1 => (1.01f, .94f, .45f, .49f, .69f, .38f, 0, 2, 3, 1),
                2 => (1.00f, 1.07f, .76f, .84f, .52f, .51f, 1, 2, 1, 3),
                3 => (1.02f, 1.14f, .84f, .79f, .49f, .55f, 1, 0, 0, 2),
                4 => (.98f, 1.00f, .57f, .62f, .41f, .64f, 4, 1, 4, 4),
                5 => (.99f, 1.03f, .57f, .61f, .53f, .48f, 0, 3, 1, 4),
                6 => (1.04f, 1.06f, .73f, .77f, .46f, .65f, 4, 2, 2, 4),
                _ => (1f, 1f, .5f, .5f, .5f, .5f, 0, 0, 0, 0)
            };
            m_Draft.UmaPreset = next;
            (m_Draft.Height, m_Draft.Build, m_Draft.Chest, m_Draft.Glutes, m_Draft.Eyes, m_Draft.Jaw,
                m_Draft.UmaFace, m_Draft.UmaHair, m_Draft.HairColor, m_Draft.Outfit) = preset;
            RefreshPreview();
        }

        void AdjustUmaSlider(ref float value, int direction)
        {
            value = Mathf.Clamp(value + .045f * direction, .12f, 1f);
            RefreshPreview();
        }

        void DrawUmaSettings()
        {
            string[] names = { "Look", "Body", "Wardrobe" };
            for (int i = 0; i < names.Length; i++)
            {
                Color previous = GUI.backgroundColor;
                if (m_UmaTab == i) GUI.backgroundColor = Accent;
                if (GUI.Button(new Rect(264 + i * 123, 213, 121, 32), RowTitle(22, names[i]), m_ButtonStyle))
                    m_UmaTab = i;
                GUI.backgroundColor = previous;
            }

            if (m_UmaTab == 0)
            {
                Choice(20, "Appearance preset", UmaLooks[m_Draft.UmaLook], 254, m_Draft.UmaLook);
                Choice(21, "Skin tone", UmaSkinTones[m_Draft.UmaSkin], 316, m_Draft.UmaSkin);
                Choice(12, "Hairstyle", UmaHair[m_Draft.UmaHair], 378, m_Draft.UmaHair);
                Choice(2, "Hair color", HairColors[m_Draft.HairColor], 440, m_Draft.HairColor);
                return;
            }

            if (m_UmaTab == 2)
            {
                Choice(5, "Outfit", m_UmaSettings.Outfits[m_Draft.Outfit].Label, 254,
                    m_Draft.Outfit);
                if (GUI.Button(new Rect(264, 325, 367, 39),
                    RowTitle(23, m_Draft.Headscarf ? "Headscarf on" : "Headscarf off"), m_ButtonStyle))
                    ToggleHeadscarf();
                return;
            }

            if (GUI.Button(new Rect(264, 252, 367, 30),
                RowTitle(11, "Body preset · " + UmaPresets[m_Draft.UmaPreset] + "  ▾"), m_ButtonStyle))
                OpenPicker(11, "Body preset", m_Draft.UmaPreset);
            CompactSlider(3, "Height", 288, ref m_Draft.Height, .88f, 1.12f);
            CompactSlider(4, "Build", 314, ref m_Draft.Build, .84f, 1.16f);
            CompactSlider(13, "Chest", 340, ref m_Draft.Chest, .12f, 1f);
            CompactSlider(14, "Glutes", 366, ref m_Draft.Glutes, .12f, 1f);
            CompactSlider(15, "Eye size", 392, ref m_Draft.Eyes, .12f, 1f);
            CompactSlider(16, "Jaw size", 418, ref m_Draft.Jaw, .12f, 1f);
            Choice(17, "Face shape", UmaFaces[m_Draft.UmaFace], 442, m_Draft.UmaFace);
        }

        void CompactSlider(int row, string label, float y, ref float value, float minimum, float maximum)
        {
            GUI.Label(new Rect(264, y, 130, 27), RowTitle(row, label), m_LabelStyle);
            float updated = GUI.HorizontalSlider(new Rect(388, y + 8, 190, 20), value, minimum, maximum);
            GUI.Label(new Rect(584, y, 47, 25), $"{Mathf.RoundToInt(value * 100f)}%", m_ValueStyle);
            if (Mathf.Approximately(value, updated)) return;
            value = updated;
            RefreshPreview();
        }

        void TurnPreview()
        {
            m_PreviewYaw = (m_PreviewYaw + 90f) % 360f;
            if (m_Preview) m_Preview.transform.localRotation = Quaternion.Euler(0f, m_PreviewYaw, 0f);
        }

        void ToggleFacePreview()
        {
            m_FacePreview = !m_FacePreview;
            if (m_FacePreview)
            {
                m_PreviewYaw = 0f;
                if (m_Preview) m_Preview.transform.localRotation = Quaternion.identity;
            }
            SetupPreviewCamera();
        }
    }
}
