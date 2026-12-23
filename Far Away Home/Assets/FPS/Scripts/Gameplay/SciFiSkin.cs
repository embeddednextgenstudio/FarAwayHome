using UnityEngine;

namespace FarAwayHome.Gameplay
{
    // Restyles the default IMGUI skin, so menus, boxes and buttons match the conversation panel.
    // Delete this file to get the old look back.
    [DefaultExecutionOrder(-10000)] // style the skin before the menus copy it
    public sealed class SciFiSkin : MonoBehaviour
    {
        static Texture2D box, button, hover, pressed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            var host = new GameObject("Sci-fi UI skin");
            DontDestroyOnLoad(host);
            host.AddComponent<SciFiSkin>();
        }

        // A 16px tile: dark fill, thin frame and a bright bar on the left (kept sharp by the style border).
        static Texture2D Tile(Color fill, Color frame, int bar)
        {
            var texture = new Texture2D(16, 16, TextureFormat.RGBA32, false)
            { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                {
                    Color c = fill;
                    if (y == 0 || y == 15 || x == 15) c = frame;
                    if (x < bar) c = new Color(0.25f, 0.95f, 1f, 1f);
                    texture.SetPixel(x, y, c);
                }
            texture.Apply();
            return texture;
        }

        static void Apply(GUIStyleState state, Texture2D background, Color text)
        {
            state.background = background;
            state.scaledBackgrounds = System.Array.Empty<Texture2D>(); // or high-DPI screens keep the grey art
            state.textColor = text;
        }

        void OnGUI()
        {
            var skin = GUI.skin;
            if (box && skin.box.normal.background == box) return;
            if (!box)
            {
                box = Tile(new Color(0.015f, 0.04f, 0.07f, 0.9f), new Color(0.25f, 0.95f, 1f, 0.45f), 3);
                button = Tile(new Color(0.05f, 0.12f, 0.17f, 0.95f), new Color(0.25f, 0.95f, 1f, 0.25f), 2);
                hover = Tile(new Color(0.08f, 0.36f, 0.44f, 0.95f), new Color(0.25f, 0.95f, 1f, 0.9f), 4);
                pressed = Tile(new Color(0.15f, 0.62f, 0.7f, 1f), Color.white, 4);
            }

            if (DialogueUI.Font) skin.font = DialogueUI.Font;
            var pale = new Color(0.86f, 0.97f, 1f);

            Apply(skin.box.normal, box, pale);
            skin.box.border = new RectOffset(4, 2, 2, 2);
            Apply(skin.button.normal, button, pale);
            Apply(skin.button.hover, hover, Color.white);
            Apply(skin.button.focused, hover, Color.white);
            Apply(skin.button.active, pressed, Color.white);
            skin.button.border = new RectOffset(5, 2, 2, 2);
            Apply(skin.textArea.normal, button, pale);
            skin.textArea.border = new RectOffset(3, 2, 2, 2);
            skin.label.normal.textColor = pale;
        }
    }
}
