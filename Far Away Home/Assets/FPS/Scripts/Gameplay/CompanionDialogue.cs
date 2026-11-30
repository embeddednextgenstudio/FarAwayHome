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

        [Header("Shared character dialogue / voice asset")]
        public CompanionDialogueProfile Profile;
        public void ApplyProfile(CompanionDialogueProfile profile){if(!profile||profile.Topics==null)return;Profile=profile;Topics=profile.Topics;if(Application.isPlaying && profile.GameplayLines!=null && profile.GameplayLines.Length>0 && !GetComponent<RoseyGameplayVoice>())gameObject.AddComponent<RoseyGameplayVoice>();}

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

        CursorLockMode savedCursor;bool savedCursorVisible;int openedFrame;
        public static CompanionDialogue Current {get;private set;}
        MainHubFemaleSoldierCompanion conversationFollower;bool followerEnabled;UnityEngine.AI.NavMeshAgent conversationAgent;bool agentWasStopped;
        public string SpeakerName=>GetComponent<CompanionBedSleep>()?.CompanionName??gameObject.name;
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
            if(Profile)ApplyProfile(Profile);
            if (VoiceSource == null)
            {
                VoiceSource = GetComponent<AudioSource>();
                if (VoiceSource == null) VoiceSource = gameObject.AddComponent<AudioSource>();
            }
            if (PlayerVoiceSource == null || PlayerVoiceSource == VoiceSource)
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
            if(IsOpen)return;
            if (Topics == null || Topics.Length == 0) return;
            if(Current&&Current!=this)Current.Close();
            GetComponent<CompanionBedSleep>()?.DismissCommandMenu();
            if(!DialogueCloseUp.Begin(this, transform))return;
            Current=this;IsOpen=true;openedFrame=Time.frameCount;savedCursor=Cursor.lockState;savedCursorVisible=Cursor.visible;Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
            conversationFollower=GetComponent<MainHubFemaleSoldierCompanion>();followerEnabled=conversationFollower&&conversationFollower.enabled;if(conversationFollower)conversationFollower.enabled=false;
            conversationAgent=GetComponent<UnityEngine.AI.NavMeshAgent>();if(conversationAgent&&conversationAgent.enabled&&conversationAgent.isOnNavMesh){agentWasStopped=conversationAgent.isStopped;conversationAgent.isStopped=true;}
            m_Topic = -1;
            m_Selection = 0;
            m_Subtitle = "What would you like to talk about?";
            m_SubtitleUntil = float.PositiveInfinity;
        }

        public void Close()
        {
            if(IsOpen){Cursor.lockState=savedCursor;Cursor.visible=savedCursorVisible;if(conversationAgent&&conversationAgent.enabled&&conversationAgent.isOnNavMesh)conversationAgent.isStopped=agentWasStopped;if(conversationFollower)conversationFollower.enabled=followerEnabled;}
            IsOpen = false;if(Current==this)Current=null;
            DialogueCloseUp.End(this);
            m_Topic = -1;
            m_Subtitle = null;
            if (m_ReplyRoutine != null) { StopCoroutine(m_ReplyRoutine); m_ReplyRoutine = null; }
            if (VoiceSource != null && VoiceSource.isPlaying) VoiceSource.Stop();
            if (PlayerVoiceSource != null && PlayerVoiceSource.isPlaying) PlayerVoiceSource.Stop();
        }

        void Update()
        {
            if (!IsOpen||Current!=this) return;
            if(!DialogueCloseUp.IsActive){Close();return;}
            if(openedFrame==Time.frameCount)return;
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
            if (m_Accept.WasPressedThisFrame()&&m_ReplyRoutine==null) Select(m_Selection);
        }

        public void SelectOption(int index){if(IsOpen)Select(index);}
        public string CurrentSubtitle=>m_Subtitle;

        void Select(int index)
        {
            if (m_Topic < 0)
            {
                if (m_ReplyRoutine != null) { StopCoroutine(m_ReplyRoutine); m_ReplyRoutine = null; }
                if (PlayerVoiceSource != null) PlayerVoiceSource.Stop();
                if (index < 0 || index >= Topics.Length || Topics[index] == null) return;
                m_Topic = index;
                m_Selection = 0;
                m_ReplyRoutine = StartCoroutine(SpeakTopic(Topics[index]));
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
            m_LipSync?.StopVoice();
            m_Subtitle = "YOU: " + choice.PlayerLine;
            m_SubtitleUntil = float.PositiveInfinity;
            var playerClip=MaximeVoice.Player(choice.PlayerLine,choice.PlayerVoice);
            if (playerClip != null && PlayerVoiceSource != null)
            {
                PlayerVoiceSource.PlayOneShot(playerClip, VoiceVolume);
                yield return new WaitForSecondsRealtime(playerClip.length + ReplyDelaySeconds);
            }
            else
            {
                // Give unvoiced player lines a brief moment on screen before the reply.
                yield return new WaitForSecondsRealtime(1.5f);
            }
            ShowLine(SpeakerName.ToUpperInvariant()+": " + choice.CompanionReply, choice.CompanionVoice);
            m_ReplyRoutine = null;
        }

        System.Collections.IEnumerator SpeakTopic(DialogueTopic topic)
        {
            if (VoiceSource != null) VoiceSource.Stop();
            m_LipSync?.StopVoice();
            var clip = MaximeVoice.Player(topic.Title);
            m_Subtitle = "YOU: " + topic.Title;
            m_SubtitleUntil = float.PositiveInfinity;
            if (clip && PlayerVoiceSource)
            {
                PlayerVoiceSource.PlayOneShot(clip, VoiceVolume);
                yield return new WaitForSecondsRealtime(clip.length + ReplyDelaySeconds);
            }
            else yield return new WaitForSecondsRealtime(.8f);
            ShowLine(topic.OpeningLine, topic.OpeningVoice);
            m_ReplyRoutine = null;
        }

        void ShowLine(string line, AudioClip clip)
        {
            if(MaximeVoice.IsMaxime(this)){string prefix=SpeakerName.ToUpperInvariant()+": ";clip=MaximeVoice.Resolve(line.StartsWith(prefix,StringComparison.Ordinal)?line.Substring(prefix.Length):line,clip);}
            m_Subtitle = line;
            m_SubtitleUntil = Time.unscaledTime + Mathf.Max(SubtitleSeconds,clip?clip.length+.2f:0);
            if (VoiceSource != null)
            {
                VoiceSource.Stop();
                m_LipSync.StopVoice();
                if (clip)
                {
                    if(clip.loadState!=AudioDataLoadState.Loaded)clip.LoadAudioData();
                    if (!m_LipSync) m_LipSync = GetComponent<CompanionAudioLipSync>() ?? gameObject.AddComponent<CompanionAudioLipSync>();
                    m_LipSync.enabled = true;
                    VoiceSource.clip = clip;
                    VoiceSource.loop = false;
                    VoiceSource.volume = VoiceVolume;
                    VoiceSource.Play();
                    m_LipSync.NotifyVoiceStarted(VoiceSource, clip);
                }
            }
        }

        const int DialoguePageSize = 6;
        readonly float[] choiceTops = new float[DialoguePageSize + 1];
        readonly string[] choiceLabels = new string[DialoguePageSize];
        readonly GUIContent measuredText = new();
        Vector2 choiceScroll;
        int scrolledSelection = -1, scrolledTopic = int.MinValue;

        void OnGUI()
        {
            if (PhotoMode.IsActive || !IsOpen || Current != this) return;

            float w = Screen.width, h = Screen.height;
            float unit = Mathf.Clamp(h / 720f, .72f, 1.6f);
            float width = Mathf.Min(w * .94f, 1200f * unit);
            float padding = 18f * unit;
            m_Label ??= new GUIStyle(GUI.skin.label)
            {
                wordWrap = true,
                richText = false,
                normal = { textColor = new Color(.96f, .98f, 1f) }
            };
            m_Box ??= new GUIStyle(m_Label)
            {
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(.57f, .92f, 1f) }
            };
            m_Button ??= new GUIStyle(GUI.skin.button)
            {
                alignment = TextAnchor.MiddleLeft,
                wordWrap = true,
                padding = new RectOffset(12, 9, 4, 4)
            };
            m_Label.fontSize = ReadableGameText.SubtitleFontSize(w, h);
            m_Box.fontSize = Mathf.Max(23, m_Label.fontSize - 2);
            m_Button.fontSize = Mathf.Max(18, m_Label.fontSize - 6);

            int count = m_Topic < 0 ? Topics.Length : Topics[m_Topic].Choices?.Length ?? 0;
            int first = m_Selection / DialoguePageSize * DialoguePageSize;
            int rows = Mathf.Clamp(count - first, 0, DialoguePageSize);
            float choiceWidth = width - padding * 2f - 19f;
            float gap = 5f * unit;
            for (int row = 0; row < rows; row++)
            {
                int i = first + row;
                string label = m_Topic < 0 ? Topics[i]?.Title : Topics[m_Topic].Choices[i]?.PlayerLine;
                choiceLabels[row] = (i == m_Selection ? "›  " : "   ") + label;
                measuredText.text = choiceLabels[row];
                choiceTops[row + 1] = choiceTops[row] + Mathf.Max(39f * unit, m_Button.CalcHeight(measuredText, choiceWidth) + 6f) + gap;
            }

            float headingHeight = m_Box.lineHeight + 12f * unit;
            measuredText.text = m_Subtitle ?? "";
            float subtitleHeight = m_Label.CalcHeight(measuredText, width - padding * 2f) + padding * .7f;
            const string hint = "↑ ↓ / stick · Choose     Enter / A · Select     Esc / B · Back";
            measuredText.text = hint;
            float hintHeight = m_Button.CalcHeight(measuredText, width - padding * 2f) + 5f;
            float listHeight = Mathf.Min(choiceTops[rows], Mathf.Max(35f, h * .84f - headingHeight - subtitleHeight - hintHeight - padding * 2f));
            float panelHeight = headingHeight + subtitleHeight + listHeight + hintHeight + padding * 1.5f;
            var panel = new Rect((w - width) * .5f, Mathf.Max(12f, h - panelHeight - padding), width, panelHeight);

            Color previous = GUI.color;
            GUI.color = new Color(.012f, .027f, .048f, .98f);
            GUI.DrawTexture(panel, Texture2D.whiteTexture);
            GUI.color = new Color(.24f, .82f, 1f);
            GUI.DrawTexture(new Rect(panel.x, panel.y, 4f * unit, panel.height), Texture2D.whiteTexture);
            GUI.color = previous;

            float top = panel.y + padding * .45f;
            GUI.Label(new Rect(panel.x + padding, top, width - padding * 2f - (count > DialoguePageSize ? 175f * unit : 0f),
                headingHeight), SpeakerName.ToUpperInvariant(), m_Box);
            if (count > DialoguePageSize)
            {
                int pages = (count + DialoguePageSize - 1) / DialoguePageSize;
                int page = first / DialoguePageSize;
                if (GUI.Button(new Rect(panel.xMax - 158f * unit, top, 38f * unit, headingHeight), "‹", m_Button))
                    m_Selection = ((page + pages - 1) % pages) * DialoguePageSize;
                GUI.Label(new Rect(panel.xMax - 111f * unit, top, 66f * unit, headingHeight),
                    $"{page + 1} / {pages}", m_Box);
                if (GUI.Button(new Rect(panel.xMax - 48f * unit, top, 38f * unit, headingHeight), "›", m_Button))
                    m_Selection = ((page + 1) % pages) * DialoguePageSize;
            }
            top += headingHeight;
            GUI.Label(new Rect(panel.x + padding, top, width - padding * 2f, subtitleHeight), m_Subtitle ?? "", m_Label);

            top += subtitleHeight;
            if (rows > 0)
            {
                bool topicChanged = scrolledTopic != m_Topic;
                if (topicChanged || scrolledSelection / DialoguePageSize != first / DialoguePageSize)
                    choiceScroll = Vector2.zero;
                if (topicChanged || scrolledSelection != m_Selection)
                {
                    int row = Mathf.Clamp(m_Selection - first, 0, rows - 1);
                    if (choiceTops[row] < choiceScroll.y) choiceScroll.y = choiceTops[row];
                    else if (choiceTops[row + 1] > choiceScroll.y + listHeight)
                        choiceScroll.y = Mathf.Max(0f, choiceTops[row + 1] - listHeight);
                    scrolledTopic = m_Topic;
                    scrolledSelection = m_Selection;
                }
                choiceScroll = GUI.BeginScrollView(new Rect(panel.x + padding, top, width - padding * 2f, listHeight),
                    choiceScroll, new Rect(0f, 0f, choiceWidth, choiceTops[rows]));
                int clicked = -1;
                for (int i = 0; i < rows; i++)
                {
                    Color background = GUI.backgroundColor;
                    if (first + i == m_Selection) GUI.backgroundColor = new Color(.2f, .7f, 1f);
                    bool enabled = GUI.enabled;
                    GUI.enabled = m_ReplyRoutine == null;
                    if (GUI.Button(new Rect(0f, choiceTops[i], choiceWidth, choiceTops[i + 1] - choiceTops[i] - gap),
                        choiceLabels[i], m_Button)) clicked = first + i;
                    GUI.enabled = enabled;
                    GUI.backgroundColor = background;
                }
                GUI.EndScrollView();
                if (clicked >= 0) { m_Selection = clicked; Select(clicked); }
            }

            var hintSize = m_Label.fontSize;
            m_Label.fontSize = m_Button.fontSize;
            GUI.Label(new Rect(panel.x + padding, top + listHeight + gap, width - padding * 2f, hintHeight), hint, m_Label);
            m_Label.fontSize = hintSize;
        }
    }
}
