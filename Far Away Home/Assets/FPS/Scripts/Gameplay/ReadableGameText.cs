using UnityEngine;

namespace FarAwayHome.Gameplay
{
    public static class ReadableGameText
    {
        static readonly GUIContent Caption = new();
        static readonly GUIContent Speaker = new();
        static GUIStyle textStyle, speakerStyle, compactStyle;
        static readonly GUIContent CompactCaption = new();
        static GUISkin compactSkin;
        static GUISkin skin;

        public static int SubtitleFontSize(float width, float height) =>
            Mathf.RoundToInt(Mathf.Clamp(Mathf.Min(height * .029f, width * .034f), 18f, 42f));

        public static void DrawSubtitle(string text, string speaker = null, float bottom = .86f) =>
            DrawCaption(text, speaker, bottom, true);

        public static void DrawNotice(string text, float top) => DrawCaption(text, null, top, false);

        public static void DrawCompactSubtitle(string text, string speaker, float bottom)
        {
            if (string.IsNullOrWhiteSpace(text) || Event.current.type != EventType.Repaint) return;
            if (compactStyle == null || compactSkin != GUI.skin)
            {
                compactSkin = GUI.skin;
                compactStyle = new GUIStyle(compactSkin.label)
                {
                    alignment = TextAnchor.UpperCenter,
                    fontStyle = FontStyle.Bold,
                    wordWrap = true
                };
            }
            var style = compactStyle;
            style.fontSize = Mathf.Clamp(Mathf.RoundToInt(Screen.height * .026f), 15, 30);
            var content = CompactCaption;
            content.text = string.IsNullOrWhiteSpace(speaker) ? text : speaker + "  ·  " + text;
            float width = Screen.width * .74f;
            float height = style.CalcHeight(content, width);
            var position = new Rect((Screen.width - width) * .5f, Screen.height * bottom - height, width, height + 4f);
            style.normal.textColor = new Color(0f,0f,0f,.88f);
            for (int i = -1; i <= 1; i += 2)
                GUI.Label(new Rect(position.x + i, position.y + 2f, position.width, position.height), content, style);
            style.normal.textColor = new Color(.97f,.99f,1f);
            GUI.Label(position, content, style);
        }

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
            float horizontalPadding = fontSize * .42f;
            float verticalPadding = fontSize * .16f;
            float width = Mathf.Min(w * .72f, Mathf.Max(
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
            if (subtitle)
            {
                GUI.color = new Color(.008f, .018f, .030f, .42f);
                GUI.DrawTexture(new Rect(x, y, width, height), Texture2D.whiteTexture);
            }
            else
            {
                textStyle.normal.textColor = new Color(0f, 0f, 0f, .86f);
                GUI.color = Color.white;
                GUI.Label(new Rect(x + horizontalPadding + 1f, y + verticalPadding + 2f, innerWidth, captionHeight), Caption, textStyle);
                textStyle.normal.textColor = new Color(.98f, .99f, 1f);
            }
            GUI.color = Color.white;
            if (hasSpeaker)
                GUI.Label(new Rect(x + horizontalPadding, y + verticalPadding, innerWidth, speakerHeight), Speaker, speakerStyle);
            GUI.Label(new Rect(x + horizontalPadding, y + verticalPadding + speakerHeight, innerWidth, captionHeight), Caption, textStyle);
            GUI.color = color;
            GUI.depth = depth;
        }
    }
}
