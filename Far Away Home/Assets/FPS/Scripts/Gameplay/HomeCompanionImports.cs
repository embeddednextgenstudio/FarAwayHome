using System;
using System.Linq;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    public sealed class HomeCompanionImports : ScriptableObject
    {
        [Serializable]
        public sealed class Character
        {
            public string Label;
            public CompanionDialogueProfile DialogueProfile;
            public GameObject Model;
            public string ResourceName;
            public string Hair, Top, Bottom;
            public bool DevelopmentOnly, PreviewOnly;
            public bool Stationary, Seated;
            public bool HologramOnly;
            public Material[] HairColors, Tops, Bottoms;
        }

        [Serializable]
        public sealed class Voice
        {
            public string Label;
            public AudioClip Sample, Arrival, Wake;
            public AudioClip[] Pain;
        }

        public Character[] Characters;
        public Voice[] Voices;
        public static bool IsCharacterAvailable(Character character,bool developmentUnlocked) =>
            character == null || ((developmentUnlocked && (Application.isEditor || Debug.isDebugBuild)) ||
            (!character.DevelopmentOnly && !RestrictedIdentity(character.Label) && !RestrictedIdentity(character.ResourceName) &&
             (!character.Model || !RestrictedIdentity(character.Model.name))));

        internal static bool ReservedForStory(string value)
        {
            if(string.IsNullOrEmpty(value)) return false;
            var id=value.ToLowerInvariant();
            return id.Contains("maxime") || id.Contains("civilian_girl") || id.Contains("realistic-nude-female")
                || id.Contains("maximus") || id.Contains("valentine") || id.Contains("dr. voss")
                || id=="kai" || id=="gio" || id.StartsWith("gio ") || id.Contains("helixresidents/gio");
        }

        internal static bool RestrictedIdentity(string value) => !string.IsNullOrEmpty(value) &&
            value.IndexOf("Undressed", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    public sealed partial class HomeCompanionComputer
    {
        HomeCompanionImports m_Imports;
        AudioSource m_VoicePreview;
        string[] m_VoiceLabels = { "Quiet" };

        void LoadImports()
        {
            m_Imports = Resources.Load<HomeCompanionImports>("CompanionDesigner/Imported Options");
            if (!m_Imports || Models == null || Models.Length == 0) return;

            if (m_Imports.Voices != null && m_Imports.Voices.Length > 0)
                m_VoiceLabels = new[] { "Quiet" }.Concat(m_Imports.Voices.Select(voice => voice.Label)).ToArray();
            if (m_Imports.Characters == null) return;

            RuntimeAnimatorController controller = Models[0].Controller;
            Models = Models.Concat(m_Imports.Characters.Where(character => character != null && (character.Model || !string.IsNullOrEmpty(character.ResourceName)))
                .Select(character => new ModelPreset
                {
                    Label = character.Label, Model = character.Model, Imported = character, DialogueProfile=character.DialogueProfile,
                    Wardrobe = DefaultCompanion, Controller = controller
                })).ToArray();
        }

        static GameObject ImportedModel(ModelPreset preset) => preset.Model ? preset.Model :
            string.IsNullOrEmpty(preset.Imported?.ResourceName) ? null : Resources.Load<GameObject>(preset.Imported.ResourceName);

        HomeCompanionImports.Voice VoiceAt(int index)
        {
            return m_Imports && m_Imports.Voices != null && index > 0 && index <= m_Imports.Voices.Length
                ? m_Imports.Voices[index - 1]
                : null;
        }

        void PlayVoiceSample()
        {
            var voice = VoiceAt(m_Draft.Voice);
            if (voice == null || !voice.Sample) return;
            if (!m_VoicePreview)
            {
                m_VoicePreview = gameObject.AddComponent<AudioSource>();
                m_VoicePreview.playOnAwake = false;
                m_VoicePreview.spatialBlend = 0f;
            }
            m_VoicePreview.Stop();
            m_VoicePreview.clip = voice.Sample;
            m_VoicePreview.volume = .72f;
            m_VoicePreview.Play();
        }

        void DrawVoice()
        {
            if (m_VoiceLabels.Length < 2) return;
            if (GUI.Button(new Rect(669, 499, 222, 23), RowTitle(24, "Voice · " + m_VoiceLabels[m_Draft.Voice]), m_ButtonStyle))
                OpenPicker(24, "Voice reactions", m_Draft.Voice);
            bool previous = GUI.enabled;
            GUI.enabled = previous && m_Draft.Voice != 0;
            if (GUI.Button(new Rect(896, 499, 108, 23), RowTitle(25, "Sample"), m_ButtonStyle))
                PlayVoiceSample();
            GUI.enabled = previous;
        }
    }
}
