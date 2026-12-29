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
            Mathf.RoundToInt(Mathf.Clamp(Mathf.Min(height * .029f, width * .034f), 18f, 42f));

        // Producers submit during repaint. The late HUD shows the highest priority
        // live request once, independent of the order Unity visits OnGUI methods.
        struct Request { public string text, speaker; public int priority; }
        static Request pending, displayed;
        static int submitted=-1;
        public static void DrawSubtitle(string text, string speaker = null, float bottom = .86f) =>
            Submit(text,speaker,3);
        public static void DrawNotice(string text, float top) => Submit(text,null,1);
        public static void DrawCompactSubtitle(string text, string speaker, float bottom) =>
            Submit(text,speaker,2);

        static void Submit(string text,string speaker,int priority)
        {
            if (Event.current.type!=EventType.Repaint || string.IsNullOrWhiteSpace(text)) return;
            if (submitted!=Time.frameCount) { submitted=Time.frameCount; pending=default; }
            if (priority<=pending.priority) return;
            pending=new Request{text=text,speaker=FAHQuality.Display(speaker),priority=priority};
        }
        internal static void BeginFrame()
        {
            // OnGUI ordering can differ from Update ordering. Freeze the preceding
            // repaint's winner before any producers write the next batch.
            displayed=submitted==Time.frameCount-1 ? pending : default;
        }
        internal static void Flush()
        {
            if (Event.current.type!=EventType.Repaint || displayed.priority==0 ||
                FieldTerminal.CapturesInput || PhotoMode.IsActive || CompanionDialogue.Current ||
                MoonMission.CinematicActive || (MoonMission.CapturesInput && !MoonMission.InFlight)) return;
            DrawCaption(displayed.text,displayed.speaker,displayed.priority>1 ? .91f : .68f,true);
        }

        public static Rect Objective(int w,int h) => new Rect(18,Mathf.Clamp(h*.13f,76,110),Mathf.Min(380,w*.40f),70);
        public static Rect Marker(float x,float y,float width,float height,int w,int h)
        {
            float left=Mathf.Clamp(x-width/2,10,Mathf.Max(10,w-width-10));
            float top=Mathf.Clamp(y-height/2,60,Mathf.Max(60,h*.64f-height));
            var obj=Objective(w,h);
            if(left<obj.xMax+10 && top<obj.yMax+92) left=obj.xMax+10;
            return new Rect(Mathf.Min(left,w-width-10),top,width,height);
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

            if (DialogueUI.Font) textStyle.font = speakerStyle.font = DialogueUI.Font;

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
