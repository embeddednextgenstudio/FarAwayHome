using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FarAwayHome.Gameplay
{
    /// <summary>Optional, inspector-editable companion conversations with subtitles and voice clips.</summary>
    public sealed class CompanionDialogue : MonoBehaviour
    {
        [Serializable]
        public class DialogueChoice
        {
            public string PlayerLine = "How are you feeling?";
            public AudioClip PlayerVoice;
            [TextArea(2, 4)] public string CompanionReply = "I'm doing alright. Thanks for asking.";
            public AudioClip CompanionVoice;
        }

        [Serializable]
        public class DialogueTopic
        {
            public string Title = "How are you?";
            public AudioClip OpeningVoice;
            [TextArea(2, 4)] public string OpeningLine = "What's on your mind?";
            public DialogueChoice[] Choices = { new DialogueChoice() };
        }

        [Header("Conversations — edit text and drag MP3 clips into voice slots")]
        public DialogueTopic[] Topics =
        {
            new DialogueTopic
            {
                Title = "How are you feeling?",
                OpeningLine = "It's been a long day. How are you holding up?",
                Choices = new[]
                {
                    new DialogueChoice { PlayerLine = "Are you alright?", CompanionReply = "I'm tired, but I'm still with you." },
                    new DialogueChoice { PlayerLine = "We can rest soon.", CompanionReply = "I'd appreciate that. Just say when." }
                }
            },
            new DialogueTopic
            {
                Title = "Is this place safe?",
                OpeningLine = "I haven't seen anything move, but we should stay alert.",
                Choices = new[]
                {
                    new DialogueChoice { PlayerLine = "Keep watching.", CompanionReply = "Understood. I'll keep my eyes open." },
                    new DialogueChoice { PlayerLine = "I think we're safe.", CompanionReply = "I hope you're right." }
                }
            },
            new DialogueTopic
            {
                Title = "About taking a rest",
                OpeningLine = "That bed looks a lot more comfortable than the floor.",
                Choices = new[]
                {
                    new DialogueChoice { PlayerLine = "Get some sleep soon.", CompanionReply = "Thanks. I could use a break." },
                    new DialogueChoice { PlayerLine = "Not yet. Stay ready.", CompanionReply = "Got it. I'm ready when you are." }
                }
            },
            new DialogueTopic
            {
                Title = "Our mission",
                OpeningLine = "We've come this far. We can't give up now.",
                Choices = new[]
                {
                    new DialogueChoice { PlayerLine = "We'll finish this together.", CompanionReply = "Together. You can count on me." },
                    new DialogueChoice { PlayerLine = "Any advice?", CompanionReply = "Keep moving, watch your corners, and don't waste your ammunition." }
                }
            }
        };

        [Header("Audio")]
        public AudioSource VoiceSource;
        [Tooltip("Optional separate source for the male player voice. If empty, one is created automatically.")]
        public AudioSource PlayerVoiceSource;
        [Min(0f)] public float ReplyDelaySeconds = 0.2f;
        [Range(0f, 1f)] public float VoiceVolume = 0.9f;
        [Min(1f)] public float SubtitleSeconds = 5f;

        public bool IsOpen { get; private set; }
        CompanionAudioLipSync m_LipSync;
        Coroutine m_ReplyRoutine;
        int m_Topic = -1;
        int m_Selection;
        string m_Subtitle;
        float m_SubtitleUntil;
        float m_NextMove;
        GUIStyle m_Box, m_Button, m_Label;
        InputAction m_Up, m_Down, m_Accept, m_Back;

        void Awake()
        {
            if (VoiceSource == null)
            {
                VoiceSource = GetComponent<AudioSource>();
                if (VoiceSource == null) VoiceSource = gameObject.AddComponent<AudioSource>();
            }
            if (PlayerVoiceSource == null)
            {
                PlayerVoiceSource = gameObject.AddComponent<AudioSource>();
                PlayerVoiceSource.playOnAwake = false;
                PlayerVoiceSource.spatialBlend = 0f; // Player speech is heard directly.
            }
            // Lip sync follows the existing female voice MP3 source automatically.
            m_LipSync = GetComponent<CompanionAudioLipSync>();
            if (!m_LipSync) m_LipSync = gameObject.AddComponent<CompanionAudioLipSync>();
            m_LipSync.VoiceSource = VoiceSource;
            m_Up = new InputAction("DialogueUp", InputActionType.Button, "<Keyboard>/upArrow");
            m_Up.AddBinding("<Gamepad>/dpad/up");
            m_Down = new InputAction("DialogueDown", InputActionType.Button, "<Keyboard>/downArrow");
            m_Down.AddBinding("<Gamepad>/dpad/down");
            m_Accept = new InputAction("DialogueAccept", InputActionType.Button, "<Keyboard>/enter");
            m_Accept.AddBinding("<Gamepad>/buttonSouth");
            m_Back = new InputAction("DialogueBack", InputActionType.Button, "<Keyboard>/escape");
            m_Back.AddBinding("<Gamepad>/buttonEast");
        }

        void OnEnable() { m_Up?.Enable(); m_Down?.Enable(); m_Accept?.Enable(); m_Back?.Enable(); }
        void OnDisable() { Close(); m_Up?.Disable(); m_Down?.Disable(); m_Accept?.Disable(); m_Back?.Disable(); }
        void OnDestroy() { m_Up?.Dispose(); m_Down?.Dispose(); m_Accept?.Dispose(); m_Back?.Dispose(); }

        public void Open()
        {
            if (Topics == null || Topics.Length == 0) return;
            IsOpen = true;
            DialogueCloseUp.Begin(this, transform);
            m_Topic = -1;
            m_Selection = 0;
            m_Subtitle = "What would you like to talk about?";
            m_SubtitleUntil = float.PositiveInfinity;
        }

        public void Close()
        {
            IsOpen = false;
            DialogueCloseUp.End(this);
            m_Topic = -1;
            m_Subtitle = null;
            if (m_ReplyRoutine != null) { StopCoroutine(m_ReplyRoutine); m_ReplyRoutine = null; }
            if (VoiceSource != null && VoiceSource.isPlaying) VoiceSource.Stop();
            if (PlayerVoiceSource != null && PlayerVoiceSource.isPlaying) PlayerVoiceSource.Stop();
        }

        void Update()
        {
            if (!IsOpen) return;
            if (m_Back.WasPressedThisFrame())
            {
                if (m_Topic >= 0) { if (m_ReplyRoutine != null) { StopCoroutine(m_ReplyRoutine); m_ReplyRoutine = null; } if (PlayerVoiceSource != null) PlayerVoiceSource.Stop(); m_Topic = -1; m_Selection = 0; ShowLine("What else would you like to ask?", null); }
                else Close();
                return;
            }
            int count = m_Topic < 0 ? Topics.Length : (Topics[m_Topic].Choices == null ? 0 : Topics[m_Topic].Choices.Length);
            if (count == 0) { if (m_Accept.WasPressedThisFrame()) { m_Topic = -1; m_Selection = 0; } return; }
            if (m_Up.WasPressedThisFrame()) m_Selection = (m_Selection + count - 1) % count;
            if (m_Down.WasPressedThisFrame()) m_Selection = (m_Selection + 1) % count;
            if (Gamepad.current != null && Time.unscaledTime >= m_NextMove)
            {
                float y = Gamepad.current.leftStick.ReadValue().y;
                if (y > 0.65f) { m_Selection = (m_Selection + count - 1) % count; m_NextMove = Time.unscaledTime + 0.25f; }
                if (y < -0.65f) { m_Selection = (m_Selection + 1) % count; m_NextMove = Time.unscaledTime + 0.25f; }
            }
            if (m_Accept.WasPressedThisFrame()) Select(m_Selection);
        }

        void Select(int index)
        {
            if (m_Topic < 0)
            {
                if (m_ReplyRoutine != null) { StopCoroutine(m_ReplyRoutine); m_ReplyRoutine = null; }
                if (PlayerVoiceSource != null) PlayerVoiceSource.Stop();
                if (index < 0 || index >= Topics.Length || Topics[index] == null) return;
                m_Topic = index;
                m_Selection = 0;
                ShowLine(Topics[index].OpeningLine, Topics[index].OpeningVoice);
            }
            else
            {
                DialogueChoice[] choices = Topics[m_Topic].Choices;
                if (choices == null || index < 0 || index >= choices.Length || choices[index] == null) return;
                if (m_ReplyRoutine != null) StopCoroutine(m_ReplyRoutine);
                m_ReplyRoutine = StartCoroutine(PlayExchange(choices[index]));
            }
        }

        IEnumerator PlayExchange(DialogueChoice choice)
        {
            if (VoiceSource != null) VoiceSource.Stop();
            if (PlayerVoiceSource != null) PlayerVoiceSource.Stop();
            m_Subtitle = "YOU: " + choice.PlayerLine;
            m_SubtitleUntil = float.PositiveInfinity;
            if (choice.PlayerVoice != null && PlayerVoiceSource != null)
            {
                PlayerVoiceSource.PlayOneShot(choice.PlayerVoice, VoiceVolume);
                yield return new WaitForSecondsRealtime(choice.PlayerVoice.length + ReplyDelaySeconds);
            }
            else
            {
                // Give unvoiced player lines a brief moment on screen before the reply.
                yield return new WaitForSecondsRealtime(1.5f);
            }
            ShowLine("COMPANION: " + choice.CompanionReply, choice.CompanionVoice);
            m_ReplyRoutine = null;
        }

        void ShowLine(string line, AudioClip clip)
        {
            m_Subtitle = line;
            m_SubtitleUntil = Time.unscaledTime + SubtitleSeconds;
            if (VoiceSource != null)
            {
                VoiceSource.Stop();
                m_LipSync.StopVoice();
                if (clip)
                {
                    VoiceSource.PlayOneShot(clip, VoiceVolume);
                    m_LipSync.NotifyVoiceStarted(VoiceSource, clip);
                }
            }
        }

        void OnGUI()
        {
            if (FarAwayHome.Gameplay.PhotoMode.IsActive) return;
            if (!IsOpen) return;
            float scale = Mathf.Clamp(Screen.height / 690f, .78f, 1.65f);
            float width = Mathf.Min(Screen.width - 20f, 760f * scale);
            float rowHeight = 59f * scale;
            int count = m_Topic < 0 ? Topics.Length : (Topics[m_Topic].Choices == null ? 0 : Topics[m_Topic].Choices.Length);
            float height = Mathf.Min(Screen.height - 20f, 165f * scale + count * rowHeight);
            Rect panel = new Rect((Screen.width - width) * 0.5f, Screen.height - height - 20f * scale, width, height);
            if (m_Box == null)
            {
                m_Box = new GUIStyle(GUI.skin.box) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft, wordWrap = true };
                m_Button = new GUIStyle(GUI.skin.button) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft, wordWrap = true };
                m_Label = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, wordWrap = true };
            }
            m_Box.fontSize = Mathf.Max(22,Mathf.RoundToInt(30f * scale));
            m_Button.fontSize = Mathf.Max(17,Mathf.RoundToInt(21f * scale));
            m_Button.padding = new RectOffset(15,10,4,4);
            m_Label.fontSize = Mathf.Max(16,Mathf.RoundToInt(20f * scale));
            Color tint=GUI.color;
            GUI.color=new Color(.019f,.048f,.080f,.97f);
            GUI.DrawTexture(panel,Texture2D.whiteTexture);
            GUI.color=new Color(.25f,.81f,1f);
            GUI.DrawTexture(new Rect(panel.x,panel.y,5f*scale,panel.height),Texture2D.whiteTexture);
            GUI.color=tint;
            GUI.Label(new Rect(panel.x+20f,panel.y+7f,width-40f,43f*scale),m_Topic < 0 ? "Talk to companion" : Topics[m_Topic].Title,m_Box);
            string subtitle = Time.unscaledTime <= m_SubtitleUntil ? m_Subtitle : "";
            GUI.Label(new Rect(panel.x + 16f, panel.y + 42f * scale, width - 32f, 70f * scale), subtitle, m_Label);
            float y = panel.y + 118f * scale;
            for (int i = 0; i < count; i++)
            {
                string label = m_Topic < 0 ? Topics[i]?.Title : Topics[m_Topic].Choices[i]?.PlayerLine;
                Color previous = GUI.backgroundColor;
                if (i == m_Selection) GUI.backgroundColor = new Color(0.35f, 0.8f, 1f);
                if (GUI.Button(new Rect(panel.x + 15f, y + i * rowHeight, width - 30f, rowHeight - 5f),
                    (i == m_Selection ? "›  " : "    ") + label, m_Button))
                { m_Selection = i; Select(i); }
                GUI.backgroundColor = previous;
            }
            GUI.Label(new Rect(panel.x + 15f, panel.yMax - 30f * scale, width - 30f, 27f * scale),
                "Enter / A: Select     Esc / B: Back", m_Label);
        }
    }
}
