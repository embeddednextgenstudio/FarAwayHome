using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

namespace FarAwayHome.Story
{
    public sealed class StoryOpeningIntro : MonoBehaviour
    {
        [SerializeField] TextAsset narration;
        [SerializeField] Texture2D[] paragraphImages;
        [SerializeField] AudioSource voice;
        [SerializeField] AudioClip[] paragraphVoice;
        [SerializeField] AudioSource music;
        [SerializeField] float wordsPerMinute = 135;
        [SerializeField] bool playOnStart;
        [SerializeField] UnityEvent onFinished = new UnityEvent();
        [SerializeField] AudioClip fullNarration;
        [SerializeField] float[] paragraphStartSeconds;
        float[] starts;
        bool continuous;
        string[] paragraphs;
        int index;
        float elapsed, duration;
        bool playing, title;
        GUIStyle style;
        void Start() { if (playOnStart) PlayIntro(); }
        public void PlayIntro()
        {
            var asset = narration ? narration : Resources.Load<TextAsset>("Story/OpeningNarration");
            if (!asset) { Debug.LogError("Opening narration missing", this); return; }
            paragraphs = asset.text.Replace("\r\n","\n").Split(new[]{"\n\n"}, StringSplitOptions.RemoveEmptyEntries);
            if (paragraphs.Length == 0) return;
            index = 0; title = false; playing = true;
            if (music)
            {
                music.mute = !FarAwayHome.Gameplay.GameMusic.Enabled;
                if (FarAwayHome.Gameplay.GameMusic.Enabled) music.Play();
                else music.Stop();
            }
            var clip = fullNarration ? fullNarration : Resources.Load<AudioClip>("Story/OpeningVoice");
            continuous = clip != null;
            if (continuous)
            {
                if (!voice) voice = gameObject.AddComponent<AudioSource>();
                voice.playOnAwake = false; voice.loop = false; voice.spatialBlend = 0;
                voice.clip = clip;
                starts = new float[paragraphs.Length + 1];
                float total = 0;
                for (int i = 0; i < paragraphs.Length; i++)
                { starts[i] = total; total += paragraphs[i].Split(new[]{' ','\n'},StringSplitOptions.RemoveEmptyEntries).Length + 2; }
                for (int i = 0; i < paragraphs.Length; i++) starts[i] *= clip.length / total;
                if (paragraphStartSeconds != null && paragraphStartSeconds.Length == paragraphs.Length)
                {
                    bool valid = paragraphStartSeconds[0] == 0;
                    for (int i = 1; i < paragraphs.Length; i++) valid &= paragraphStartSeconds[i] > paragraphStartSeconds[i-1] && paragraphStartSeconds[i] < clip.length;
                    if (valid) Array.Copy(paragraphStartSeconds, starts, paragraphs.Length);
                }
                starts[paragraphs.Length] = clip.length;
                elapsed = 0; duration = starts[1]; voice.Play();
            }
            else BeginParagraph();
        }
        void BeginParagraph()
        {
            elapsed = 0;
            duration = Mathf.Max(3, paragraphs[index].Split(new[]{' ','\n'},StringSplitOptions.RemoveEmptyEntries).Length * 60f / Mathf.Max(60,wordsPerMinute));
            if (voice)
            {
                voice.Stop();
                if (paragraphVoice != null && index < paragraphVoice.Length && paragraphVoice[index])
                { voice.clip = paragraphVoice[index]; voice.Play(); duration = voice.clip.length + .4f; }
            }
        }
        void Update()
        {
            if (!playing) return;
            if ((Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) ||
                (Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame)) { Finish(); return; }
            if (continuous && !title)
            {
                if (!voice.isPlaying) { title = true; elapsed = 0; duration = 5; return; }
                float t = voice.time;
                while (index + 1 < paragraphs.Length && t >= starts[index+1]) index++;
                elapsed = t - starts[index]; duration = starts[index+1] - starts[index];
                return;
            }
            elapsed += Time.unscaledDeltaTime;
            if (elapsed < duration) return;
            if (title) { Finish(); return; }
            if (++index < paragraphs.Length) BeginParagraph();
            else { title = true; elapsed = 0; duration = 5; if (voice) voice.Stop(); }
        }
        public void Finish()
        {
            if (!playing) return;
            playing = false;
            if (voice) voice.Stop();
            if (music) music.Stop();
            onFinished.Invoke();
        }
        void OnGUI()
        {
            if (!playing) return;
            var oldDepth = GUI.depth; var oldColor = GUI.color;
            GUI.depth = -100;
            GUI.color = Color.black;
            GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),Texture2D.whiteTexture);
            GUI.color = Color.white;
            if (!title && paragraphImages != null && index < paragraphImages.Length && paragraphImages[index])
                GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),paragraphImages[index],ScaleMode.ScaleAndCrop);
            if (style == null) style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, wordWrap = true, normal = { textColor = Color.white } };
            style.fontSize = Mathf.Clamp(Screen.height / (title ? 13 : 30), 14, 80);
            var alpha = Mathf.Clamp01(Mathf.Min(elapsed * 2,(duration-elapsed)*2));
            if (!title) { GUI.color = new Color(0,0,0,.8f); GUI.DrawTexture(new Rect(0,Screen.height*.64f,Screen.width,Screen.height*.36f),Texture2D.whiteTexture); }
            GUI.color = new Color(1,1,1,alpha);
            GUI.Label(new Rect(Screen.width*.1f,title?0:Screen.height*.65f,Screen.width*.8f,title?Screen.height:Screen.height*.28f),title?"FAR AWAY HOME":paragraphs[index],style);
            GUI.color = Color.white;
            if (GUI.Button(new Rect(Screen.width-145,12,133,36),"Skip intro")) Finish();
            GUI.color = oldColor; GUI.depth = oldDepth;
        }
        void OnDisable() { playing = false; if (voice) voice.Stop(); if (music) music.Stop(); }
    }
}
