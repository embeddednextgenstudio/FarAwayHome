using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FarAwayHome.Gameplay
{
    public sealed partial class HomeCompanionComputer
    {
        const string DevelopmentCode = "farawayhomeitsawonderfulworld";
        internal static bool DevelopmentUnlocked { get; private set; }
        bool m_ShowDevelopmentPrompt;
        string m_DevelopmentInput = "";
        const string DevelopmentLetters = "abcdefghijklmnopqrstuvwxyz";
        const int DevelopmentColumns = 7;
        int m_DevelopmentLetter;
        bool m_FocusDevelopmentInput;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetDevelopmentAccess() => DevelopmentUnlocked = false;

        bool IsModelAvailable(int index)
        {
            if (Models == null || index < 0 || index >= Models.Length) return false;
            var imported = Models[index].Imported;
            return HomeCompanionImports.IsCharacterAvailable(imported,DevelopmentUnlocked);
        }

        bool IsHologramDesign(HomeCompanionDesign design) =>
            design != null && Models != null && design.Model >= 0 && design.Model < Models.Length &&
            Models[design.Model].Imported?.HologramOnly == true;

        bool CanSummonDesign(HomeCompanionDesign design) => design != null && !IsHologramDesign(design) &&
            IsModelAvailable(design.Model) && (Models[design.Model].Imported?.PreviewOnly != true || DevelopmentUnlocked);

        void NormalizeAvailableDraft()
        {
            m_Draft.Normalize(m_SelectedSlot, Models.Length);
            if (!IsModelAvailable(m_Draft.Model))
                m_Draft.Model = Array.FindIndex(Models, preset => string.IsNullOrEmpty(preset.Imported?.Label));
            if (!DevelopmentUnlocked) m_Draft.Outfit = Mathf.Min(m_Draft.Outfit, 2);
        }

        bool UpdateDevelopmentPrompt()
        {
            var keyboard = Keyboard.current;
            var pad = Gamepad.current;
            if (!m_ShowDevelopmentPrompt)
            {
                bool keyboardShortcut = keyboard != null && (keyboard.f9Key.wasPressedThisFrame ||
                    (keyboard.ctrlKey.isPressed && keyboard.shiftKey.isPressed && keyboard.uKey.wasPressedThisFrame));
                bool controllerShortcut = pad != null && pad.leftShoulder.isPressed &&
                    pad.rightShoulder.isPressed && pad.buttonNorth.wasPressedThisFrame;
                return (keyboardShortcut || controllerShortcut) && OpenDevelopmentPrompt();
            }

            if (m_Close.WasPressedThisFrame() || (pad != null && pad.buttonEast.wasPressedThisFrame))
                CloseDevelopmentPrompt();
            else if (pad != null)
            {
                int horizontal = (pad.dpad.right.wasPressedThisFrame ? 1 : 0) - (pad.dpad.left.wasPressedThisFrame ? 1 : 0);
                int vertical = (pad.dpad.down.wasPressedThisFrame ? 1 : 0) - (pad.dpad.up.wasPressedThisFrame ? 1 : 0);
                m_DevelopmentLetter = (m_DevelopmentLetter + horizontal + vertical * DevelopmentColumns + DevelopmentLetters.Length)
                    % DevelopmentLetters.Length;
                if (pad.buttonSouth.wasPressedThisFrame) AppendDevelopmentLetter(m_DevelopmentLetter);
                if (pad.buttonWest.wasPressedThisFrame && m_DevelopmentInput.Length > 0)
                    m_DevelopmentInput = m_DevelopmentInput.Substring(0, m_DevelopmentInput.Length - 1);
                if (pad.startButton.wasPressedThisFrame) SubmitDevelopmentCode();
            }
            return true;
        }

        bool OpenDevelopmentPrompt()
        {
            if ((!Application.isEditor && !Debug.isDebugBuild) || DevelopmentUnlocked || m_ShowDevelopmentPrompt || m_PendingUma) return false;
            m_PickerRow = -1;
            m_ShowDevelopmentPrompt = true;
            m_DevelopmentInput = "";
            m_DevelopmentLetter = 0;
            m_FocusDevelopmentInput = true;
            return true;
        }

        void HandleDevelopmentGuiShortcut()
        {
            var input = Event.current;
            if (input.type != EventType.KeyDown || m_ShowDevelopmentPrompt) return;
            if ((input.keyCode == KeyCode.F9 || (input.control && input.shift && input.keyCode == KeyCode.U)) &&
                OpenDevelopmentPrompt()) input.Use();
        }

        void AppendDevelopmentLetter(int index)
        {
            if (m_DevelopmentInput.Length < 72) m_DevelopmentInput += DevelopmentLetters[index];
        }

        void SubmitDevelopmentCode()
        {
            bool allowed = TryDevelopmentCode(m_DevelopmentInput);
            CloseDevelopmentPrompt();
            if (allowed) SelectSlot(m_SelectedSlot);
            m_Status = allowed ? "Development options enabled for this session." : "Incorrect code.";
        }

        void CloseDevelopmentPrompt()
        {
            m_ShowDevelopmentPrompt = false;
            m_DevelopmentInput = "";
        }

        public static bool TryDevelopmentCode(string input)
        {
            if (!Application.isEditor && !Debug.isDebugBuild) return false;
            if (!string.Equals(input?.Trim(), DevelopmentCode, StringComparison.OrdinalIgnoreCase)) return false;
            DevelopmentUnlocked = true;
            return true;
        }

        void DrawDevelopmentPrompt()
        {
            if (!m_ShowDevelopmentPrompt) return;
            Fill(new Rect(0, 0, 1040, 594), new Color(0, 0, 0, .65f));
            Fill(new Rect(235, 96, 570, 409), Panel);
            GUI.Label(new Rect(262, 112, 510, 43), "Development access", m_TitleStyle);
            GUI.SetNextControlName("DevelopmentCode");
            m_DevelopmentInput = GUI.PasswordField(new Rect(262, 163, 516, 35), m_DevelopmentInput, '*', 72);
            if (m_FocusDevelopmentInput && Event.current.type == EventType.Repaint)
            {
                GUI.FocusControl("DevelopmentCode");
                m_FocusDevelopmentInput = false;
            }
            for (int i = 0; i < DevelopmentLetters.Length; i++)
            {
                var previous = GUI.backgroundColor;
                if (i == m_DevelopmentLetter) GUI.backgroundColor = Accent;
                if (GUI.Button(new Rect(262 + i % DevelopmentColumns * 74, 214 + i / DevelopmentColumns * 45, 66, 38),
                    DevelopmentLetters[i].ToString(), m_ButtonStyle)) AppendDevelopmentLetter(i);
                GUI.backgroundColor = previous;
            }
            GUI.Label(new Rect(262, 394, 516, 32), "D-pad · Select    A · Type    X · Delete    Menu · Unlock    B · Cancel", m_LabelStyle);
            bool enter = Event.current.type == EventType.KeyDown &&
                (Event.current.keyCode == KeyCode.Return || Event.current.keyCode == KeyCode.KeypadEnter);
            if (GUI.Button(new Rect(613, 441, 165, 40), "Unlock", m_ButtonStyle) || enter)
            {
                if (enter) Event.current.Use();
                SubmitDevelopmentCode();
            }
            else if (GUI.Button(new Rect(262, 441, 140, 40), "Cancel", m_ButtonStyle)) CloseDevelopmentPrompt();
        }
    }
}
