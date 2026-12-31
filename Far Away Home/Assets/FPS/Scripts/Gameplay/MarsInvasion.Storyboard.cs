using UnityEngine;

namespace FarAwayHome.Gameplay
{
    internal sealed partial class MarsInvasion
    {
        [SerializeField] bool storyboardPresentation = true;
        [SerializeField, Range(0f, 1f)] float storyboardImpactMotion = .7f;

        // These windows annotate the existing mission timeline. They never advance it.
        static readonly (string Id, Phase Stage, float Start, float Duration, string Title)[] Storyboard =
        {
            ("INV-01", Phase.Cutscene, 0f, 2.8f, "MARS ORBIT"),
            ("INV-01B", Phase.Cutscene, HighwayAt, 2.5f, "MERIDIONAL EXPRESSWAY"),
            ("INV-02", Phase.Cutscene, OpeningStreetAt, 2.2f, "THE CITY BELOW"),
            ("INV-03", Phase.Cutscene, OpeningStreetAt + 2.35f, 2f, "FIRST IMPACT"),
            ("INV-04", Phase.Cutscene, OpeningStreetAt + 4.5f, 2.3f, "THE HUMAN THREAT"),
            ("INV-05", Phase.Battle, 0f, 2.4f, "HOLD THE STREET"),
            ("INV-06", Phase.Patrol, 0f, 2.4f, "REINFORCEMENTS"),
            ("INV-07", Phase.Portals, 0f, 2.6f, "THE BREACH GATES"),
            ("INV-08", Phase.Portals, 2.8f, 2.2f, "DESTROY THE CORES"),
            ("INV-09", Phase.Disarm, 0f, 2.1f, "THE COMMANDER"),
            ("INV-10", Phase.Brawl, 0f, 2.1f, "THE BRAWL"),
            ("INV-11", Phase.HoverIntro, 0f, 2.35f, "MERIDIAN RUN"),
            ("INV-12", Phase.Launching, 0f, 2.8f, "SCRAMBLE"),
            ("INV-13", Phase.Dogfight, 0f, 2.4f, "SKY BECOMES WAR"),
            ("INV-14", Phase.Boarding, 0f, 3.4f, "BOARD THE CARRIER"),
            ("INV-15", Phase.Victory, 0f, 2.7f, "FALSE VICTORY"),
            ("INV-16", Phase.Debrief, 0f, 2.8f, "THE SIGNAL"),
        };

        [SerializeField] bool previewStoryboardDialogue;

        static readonly string[] StoryboardVoiceKeys =
        {
            "earth_civil_war_reveal", "janet_launch", "janet_victory", "janet_debrief"
        };

        static readonly string[] StoryboardVoicePreview =
        {
            "Left flank! They're pushing the civilians!",
            "I've got your wing, Maxim.",
            "Commander down. Let's take these birds back to Mars.",
            "That wreck's still transmitting. This was only the first attack."
        };

        float storyboardPhaseStarted;
        GUIStyle storyboardTitleStyle;

        void DrawStoryboardBeat()
        {
            if (Event.current.type != EventType.Repaint || FieldTerminal.CapturesInput || PhotoMode.IsActive) return;
            float elapsed = Time.unscaledTime - storyboardPhaseStarted;
            if (phase == Phase.Cutscene && elapsed > 3f)
                ReadableGameText.DrawNotice("Enter / A · Skip opening", .16f);

            foreach (var beat in Storyboard)
            {
                if (beat.Stage != phase) continue;
                bool dropship = beat.Id == "INV-06";
                if (dropship && !reinforcementsIncoming) continue;
                float age = dropship ? Time.time - dropBegan : elapsed - beat.Start;
                if (age < 0f || age >= beat.Duration) continue;

                float alpha = Mathf.Clamp01(Mathf.Min(age * 8f, (beat.Duration - age) * 4f));
                DrawStoryboardCard(beat.Title, alpha);
                break;
            }
        }

        void DrawStoryboardCard(string title, float alpha)
        {
            float width = Screen.width, height = Screen.height;
            float scale = Mathf.Clamp(Mathf.Min(width / 1280f, height / 720f), .55f, 2f);
            storyboardTitleStyle ??= new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold };
            storyboardTitleStyle.fontSize = Mathf.RoundToInt(24f * scale);
            float cardWidth = storyboardTitleStyle.CalcSize(new GUIContent(title)).x + 32f * scale;
            var card = new Rect(width * .045f, height * .63f, Mathf.Min(cardWidth, width * .9f), 44f * scale);
            var tint = GUI.color;
            GUI.color = new Color(.035f, .046f, .061f, .91f * alpha);
            GUI.DrawTexture(card, Texture2D.whiteTexture);
            GUI.color = new Color(1f, .39f, .19f, alpha);
            GUI.DrawTexture(new Rect(card.x, card.y, 3f * scale, card.height), Texture2D.whiteTexture);
            GUI.color = new Color(1f, 1f, 1f, alpha);
            card.xMin += 14f * scale;
            card.yMin += 5f * scale;
            GUI.Label(card, title, storyboardTitleStyle);
            GUI.color = tint;
        }
    }
}
