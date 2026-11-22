using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FarAwayHome.Gameplay
{
    public sealed partial class HomeCompanionComputer
    {
        static readonly int[] StockOrder = { 0, 1, 10, 2, 3, 4, 5, 18, 19, 6, 24, 25, 7, 8, 9 };
        static readonly int[] LookOrder = { 0, 1, 10, 22, 20, 21, 12, 2, 18, 19, 6, 24, 25, 7, 8, 9 };
        static readonly int[] BodyOrder = { 0, 1, 10, 22, 11, 3, 4, 13, 14, 15, 16, 17, 18, 19, 6, 24, 25, 7, 8, 9 };
        static readonly int[] WardrobeOrder = { 0, 1, 10, 22, 5, 23, 18, 19, 6, 24, 25, 7, 8, 9 };
        static readonly string[] UmaLooks = { "Custom", "Black", "White", "Asian", "Latina", "Middle Eastern" };
        static readonly string[] UmaSkinTones =
            { "Default", "Porcelain", "Light", "Golden", "Olive", "Warm brown", "Rich brown", "Deep brown" };

        InputActionMap m_ControllerActions;
        int m_UmaTab;
        int m_PickerRow = -1;
        string m_PickerTitle;
        string[] m_PickerOptions;
        int m_PickerSelection;

        void SetUpControllerActions()
        {
            m_ControllerActions = new InputActionMap("Companion computer");
            BindController("Up", "<Gamepad>/dpad/up", -1, 0, false);
            BindController("Down", "<Gamepad>/dpad/down", 1, 0, false);
            BindController("Left", "<Gamepad>/dpad/left", 0, -1, false);
            BindController("Right", "<Gamepad>/dpad/right", 0, 1, false);
            BindController("Accept", "<Gamepad>/buttonSouth", 0, 0, true);
        }

        void BindController(string name, string path, int vertical, int horizontal, bool accept)
        {
            var input = m_ControllerActions.AddAction(name, InputActionType.Button, path);
            input.performed += _ => NavigateController(vertical, horizontal, accept);
        }

        void NavigateController(int vertical, int horizontal, bool accept)
        {
            if (!IsOpen || m_PendingUma || m_ShowDevelopmentPrompt) return;

            if (m_PickerRow >= 0)
            {
                if (vertical != 0)
                {
                    m_PickerSelection = (m_PickerSelection + vertical + m_PickerOptions.Length) % m_PickerOptions.Length;
                    m_PickerScroll.y = Mathf.Clamp(m_PickerScroll.y, m_PickerSelection * 40f - 310f, m_PickerSelection * 40f);
                }
                if (accept) Pick(m_PickerSelection);
                return;
            }

            int[] order = !IsUmaDraft ? StockOrder : m_UmaTab == 1 ? BodyOrder : m_UmaTab == 2 ? WardrobeOrder : LookOrder;
            int position = System.Array.IndexOf(order, m_ControllerRow);
            if (vertical != 0)
                m_ControllerRow = order[position < 0 ? 0 : (position + vertical + order.Length) % order.Length];

            if (horizontal != 0)
            {
                if (m_ControllerRow < 0) m_ControllerRow = 0;
                switch (m_ControllerRow)
                {
                    case 0: SelectSlot((m_SelectedSlot + horizontal + SlotCount) % SlotCount); break;
                    case 3: m_Draft.Height = Mathf.Clamp(m_Draft.Height + .02f * horizontal, .88f, 1.12f); RefreshPreview(); break;
                    case 4: m_Draft.Build = Mathf.Clamp(m_Draft.Build + .02f * horizontal, .84f, 1.16f); RefreshPreview(); break;
                    case 13: AdjustUmaSlider(ref m_Draft.Chest, horizontal); break;
                    case 14: AdjustUmaSlider(ref m_Draft.Glutes, horizontal); break;
                    case 15: AdjustUmaSlider(ref m_Draft.Eyes, horizontal); break;
                    case 16: AdjustUmaSlider(ref m_Draft.Jaw, horizontal); break;
                    case 22: m_UmaTab = (m_UmaTab + horizontal + 3) % 3; break;
                }
            }

            if (!accept) return;
            switch (m_ControllerRow)
            {
                case 1: OpenPicker(1, "Character", m_Draft.Model); break;
                case 2: OpenPicker(2, "Hair color", m_Draft.HairColor); break;
                case 5: OpenPicker(5, "Outfit", m_Draft.Outfit); break;
                case 6: TogglePreview(); break;
                case 7: SaveCurrent(); break;
                case 8: SaveAndSummon(); break;
                case 9: Dismiss(); break;
                case 10: ToggleGlasses(); break;
                case 11: OpenPicker(11, "Body preset", m_Draft.UmaPreset); break;
                case 12: OpenPicker(12, "Hairstyle", m_Draft.UmaHair); break;
                case 17: OpenPicker(17, "Face shape", m_Draft.UmaFace); break;
                case 18: TurnPreview(); break;
                case 19: ToggleFacePreview(); break;
                case 20: OpenPicker(20, "Appearance preset", m_Draft.UmaLook); break;
                case 21: OpenPicker(21, "Skin tone", m_Draft.UmaSkin); break;
                case 22: m_UmaTab = (m_UmaTab + 1) % 3; break;
                case 23: ToggleHeadscarf(); break;

                case 24: OpenPicker(24, "Voice reactions", m_Draft.Voice); break;
                case 25: PlayVoiceSample(); break;
            }
        }

        int[] m_PickerModels;
        Vector2 m_PickerScroll;

        void OpenPicker(int row, string title, int selected)
        {
            m_PickerScroll = Vector2.zero;
            m_PickerModels = row == 1 ? Enumerable.Range(0, Models.Length).Where(IsModelAvailable).ToArray() : null;
            m_PickerOptions = row switch
            {
                1 => m_PickerModels.Select(index => Models[index].Imported?.PreviewOnly == true || Models[index].Imported?.Stationary == true ?
                    Models[index].Label + " · Fixed pose" : Models[index].Label).ToArray(),
                2 => HairColors,
                5 => (IsUmaDraft ? m_UmaSettings.Outfits.Select(outfit => outfit.Label) : Outfits)
                    .Take(DevelopmentUnlocked ? 5 : 3).ToArray(),
                11 => UmaPresets,
                12 => UmaHair,
                17 => UmaFaces,
                20 => UmaLooks,
                21 => UmaSkinTones,
                24 => m_VoiceLabels,
                _ => null
            };
            if (m_PickerOptions == null) return;
            m_PickerRow = row;
            m_PickerTitle = title;
            m_PickerSelection = Mathf.Clamp(row == 1 ? System.Array.IndexOf(m_PickerModels, selected) : selected,
                0, m_PickerOptions.Length - 1);
        }

        void Pick(int index)
        {
            int row = m_PickerRow;
            m_PickerRow = -1;
            switch (row)
            {
                case 1:
                    m_Draft.Model = m_PickerModels[index];
                    var imported=Models[m_Draft.Model].Imported;
                    if(imported!=null&&(string.IsNullOrWhiteSpace(m_Draft.Name)||m_Draft.Name.StartsWith("Companion ")))
                        m_Draft.Name=imported.Label.Split('·')[0].Trim();
                    break;
                case 2: m_Draft.HairColor = index; break;
                case 5: m_Draft.Outfit = index; break;
                case 11: ApplyUmaPreset(index); return;
                case 12: m_Draft.UmaHair = index; break;
                case 17: m_Draft.UmaFace = index; break;
                case 20: ApplyUmaLook(index); return;
                case 21: m_Draft.UmaSkin = index; break;
                case 24: m_Draft.Voice = index; return;
                default: return;
            }
            RefreshPreview();
        }

        void DrawPicker()
        {
            if (m_PickerRow < 0) return;
            float listHeight = Mathf.Min(350, m_PickerOptions.Length * 40);
            float height = 104 + listHeight;
            Fill(new Rect(0, 0, 1040, 594), new Color(0f, 0f, 0f, .60f));
            Fill(new Rect(263, 76, 514, height), Panel);
            Fill(new Rect(263, 76, 514, 3), Accent);
            GUI.Label(new Rect(282, 91, 465, 39), m_PickerTitle, m_TitleStyle);

            m_PickerScroll = GUI.BeginScrollView(new Rect(280, 138, 481, listHeight), m_PickerScroll,
                new Rect(0, 0, 457, m_PickerOptions.Length * 40));
            int picked = -1;
            for (int i = 0; i < m_PickerOptions.Length; i++)
            {
                Color previous = GUI.backgroundColor;
                if (i == m_PickerSelection) GUI.backgroundColor = Accent;
                bool chosen = GUI.Button(new Rect(0, i * 40, 451, 35), m_PickerOptions[i], m_ButtonStyle);
                GUI.backgroundColor = previous;
                if (chosen) picked = i;
            }
            GUI.EndScrollView();
            if (picked >= 0) { Pick(picked); return; }

            if (GUI.Button(new Rect(657, 145 + listHeight, 101, 28), "Back", m_ButtonStyle))
                m_PickerRow = -1;
        }

        void ToggleGlasses()
        {
            m_Draft.Glasses = !m_Draft.Glasses;
            RefreshPreview();
        }

        void ToggleHeadscarf()
        {
            m_Draft.Headscarf = !m_Draft.Headscarf;
            RefreshPreview();
        }

        void ApplyUmaLook(int index)
        {
            m_Draft.UmaLook = index;
            (m_Draft.UmaSkin, m_Draft.UmaFace, m_Draft.UmaHair, m_Draft.HairColor) = index switch
            {
                1 => (7, 2, 1, 0),
                2 => (2, 0, 0, 3),
                3 => (3, 3, 2, 0),
                4 => (5, 1, 2, 1),
                5 => (4, 4, 3, 1),
                _ => (0, 0, 0, 0)
            };
            RefreshPreview();
        }
    }
}
