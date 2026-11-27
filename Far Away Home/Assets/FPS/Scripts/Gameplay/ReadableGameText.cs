using UnityEngine;

namespace FarAwayHome.Gameplay
{
    public static class ReadableGameText
    {
        static readonly GUIContent Caption = new();
        static readonly GUIContent Speaker = new();
        static GUIStyle textStyle, speakerStyle;
        static GUISkin skin;

        public static int SubtitleFontSize(float width, float height) =>
            Mathf.RoundToInt(Mathf.Clamp(Mathf.Min(height * .039f, width * .038f), 22f, 52f));

        public static void DrawSubtitle(string text, string speaker = null, float bottom = .86f) =>
            DrawCaption(text, speaker, bottom, true);

        public static void DrawNotice(string text, float top) => DrawCaption(text, null, top, false);

        static void DrawCaption(string text, string speaker, float anchor, bool subtitle)
        {
            if (string.IsNullOrWhiteSpace(text) || Event.current.type != EventType.Repaint) return;
            if (skin != GUI.skin || textStyle == null)
            {
                skin = GUI.skin;
                textStyle = new GUIStyle(skin.label)
                {
                    alignment = TextAnchor.UpperCenter,
                    wordWrap = true,
                    richText = false,
                    padding = new RectOffset(0, 0, 0, 0),
                    normal = { textColor = new Color(.98f, .99f, 1f) }
                };
                speakerStyle = new GUIStyle(textStyle)
                {
                    fontStyle = FontStyle.Bold,
                    normal = { textColor = new Color(.56f, .90f, 1f) }
                };
            }

            float w = Screen.width, h = Screen.height;
            int fontSize = SubtitleFontSize(w, h);
            if (!subtitle) fontSize = Mathf.Max(18, Mathf.RoundToInt(fontSize * .76f));
            textStyle.fontSize = fontSize;
            speakerStyle.fontSize = Mathf.RoundToInt(fontSize * .86f);
            Caption.text = text;
            Speaker.text = speaker;
            bool hasSpeaker = !string.IsNullOrWhiteSpace(speaker);
            float horizontalPadding = fontSize * .64f;
            float verticalPadding = fontSize * .28f;
            float width = Mathf.Min(w * .85f, Mathf.Max(
                textStyle.CalcSize(Caption).x, hasSpeaker ? speakerStyle.CalcSize(Speaker).x : 0f) + 2 * horizontalPadding);
            float innerWidth = Mathf.Max(1f, width - 2 * horizontalPadding);
            float captionHeight = textStyle.CalcHeight(Caption, innerWidth) + 3f;
            float speakerHeight = hasSpeaker ? speakerStyle.CalcHeight(Speaker, innerWidth) + fontSize * .1f : 0f;
            float height = captionHeight + speakerHeight + 2 * verticalPadding;
            float x = (w - width) * .5f;
            float y = Mathf.Clamp(h * anchor - (subtitle ? height : 0f), 12f, Mathf.Max(12f, h - height - 12f));

            var color = GUI.color;
            int depth = GUI.depth;
            GUI.depth = -50;
            GUI.color = new Color(.008f, .018f, .030f, .94f);
            GUI.DrawTexture(new Rect(x, y, width, height), Texture2D.whiteTexture);
            GUI.color = Color.white;
            if (hasSpeaker)
                GUI.Label(new Rect(x + horizontalPadding, y + verticalPadding, innerWidth, speakerHeight), Speaker, speakerStyle);
            GUI.Label(new Rect(x + horizontalPadding, y + verticalPadding + speakerHeight, innerWidth, captionHeight), Caption, textStyle);
            GUI.color = color;
            GUI.depth = depth;
        }
    }
}
