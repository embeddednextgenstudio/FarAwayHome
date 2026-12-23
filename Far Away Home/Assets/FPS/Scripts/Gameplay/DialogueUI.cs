using UnityEngine;

namespace FarAwayHome.Gameplay
{
    // The sci-fi conversation panel. The font lives at Assets/Resources/Rajdhani-SemiBold.ttf.
    public static class DialogueUI
    {
        static readonly Color Cyan = new(0.25f, 0.95f, 1f), Ink = new(0.015f, 0.04f, 0.07f, 0.92f);
        static Font font;
        static GUIStyle title, option, reply, hint;
        static int drawnFrame = -10;

        public static bool IsOpen => Time.frameCount - drawnFrame <= 1;
        public static Font Font => font ? font : font = Resources.Load<Font>("Rajdhani-SemiBold");

        static GUIStyle Style(int size, Color color, bool wrap = false)
        {
            var style = new GUIStyle(GUI.skin.label) { fontSize = size, wordWrap = wrap, clipping = TextClipping.Overflow };
            if (Font) style.font = Font;
            style.padding = new RectOffset(0, 0, 0, 0);
            style.alignment = TextAnchor.MiddleLeft;
            style.normal.textColor = color;
            return style;
        }

        static void Fill(float x, float y, float w, float h, Color color)
        {
            var old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(new Rect(x, y, w, h), Texture2D.whiteTexture);
            GUI.color = old;
        }

        public static void Draw(string speaker, string[] questions, int selected, string answer)
        {
            drawnFrame = Time.frameCount;
            if (title == null)
            {
                title = Style(34, Cyan);
                option = Style(28, Color.white);
                reply = Style(28, new Color(0.86f, 0.97f, 1f), true);
                hint = Style(20, new Color(0.5f, 0.72f, 0.8f));
            }

            // Laid out for 1920x1080, with a floor so small windows stay readable.
            float scale = Mathf.Max(0.6f, Mathf.Min(Screen.width / 1920f, Screen.height / 1080f));
            var matrix = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(Vector3.one * scale);

            float width = Mathf.Min(880f, Screen.width / scale - 40f), inner = width - 64f;
            var text = new GUIContent(answer);
            float answerHeight = Mathf.Max(64f, reply.CalcHeight(text, inner - 40f) + 24f);
            float height = 72f + questions.Length * 46f + answerHeight + 62f;
            float x = (Screen.width / scale - width) * 0.5f;
            float y = Screen.height / scale - height - 28f;

            Fill(x, y, width, height, Ink);
            Fill(x, y, width, 3f, Cyan);
            Fill(x, y + height - 2f, width, 2f, Cyan * new Color(1, 1, 1, 0.4f));
            foreach (float side in new[] { x - 6f, x + width + 2f }) // bracket rails
            {
                Fill(side, y, 4f, 46f, Cyan);
                Fill(side, y + height - 46f, 4f, 46f, Cyan);
            }

            float blink = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 4f);
            Fill(x + 24f, y + 30f, 10f, 10f, Cyan * new Color(1, 1, 1, blink));
            GUI.Label(new Rect(x + 46f, y + 14f, inner, 42f), speaker.ToUpperInvariant(), title);
            Fill(x + 32f, y + 62f, inner, 1f, Cyan * new Color(1, 1, 1, 0.35f));

            float row = y + 72f;
            for (int i = 0; i < questions.Length; i++, row += 46f)
            {
                bool active = i == selected;
                if (active)
                {
                    Fill(x + 24f, row + 2f, width - 48f, 42f, new Color(0.1f, 0.55f, 0.65f, 0.38f));
                    Fill(x + 24f, row + 2f, 6f, 42f, Cyan);
                }
                option.normal.textColor = active ? Color.white : new Color(0.62f, 0.76f, 0.82f);
                GUI.Label(new Rect(x + 46f, row + 2f, inner - 20f, 42f), questions[i], option);
            }

            Fill(x + 32f, row + 10f, inner, answerHeight, new Color(0.06f, 0.12f, 0.17f, 0.95f));
            Fill(x + 32f, row + 10f, 3f, answerHeight, new Color(1f, 0.7f, 0.24f));
            GUI.Label(new Rect(x + 52f, row + 10f, inner - 40f, answerHeight), text, reply);
            GUI.Label(new Rect(x + 32f, y + height - 40f, inner, 30f),
                "UP / DOWN  choose      ENTER / A  speak      ESC / B  close", hint);
            GUI.matrix = matrix;
        }
    }
}
