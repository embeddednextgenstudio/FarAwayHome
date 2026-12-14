using UnityEngine;
using UnityEngine.InputSystem;

namespace FarAwayHome.Gameplay
{
    public sealed partial class FieldTerminal
    {
        int posterRow;
        string posterNotice;

        void OpenPosters()
        {
            posterRow = 0;
            posterNotice = null;
            SetPage(Page.Posters);
        }

        void UpdatePosterSelection(Keyboard keyboard, Gamepad gamepad)
        {
            int change = (keyboard?.downArrowKey.wasPressedThisFrame == true || gamepad?.dpad.down.wasPressedThisFrame == true ? 2 : 0)
                - (keyboard?.upArrowKey.wasPressedThisFrame == true || gamepad?.dpad.up.wasPressedThisFrame == true ? 2 : 0)
                + (keyboard?.rightArrowKey.wasPressedThisFrame == true || gamepad?.dpad.right.wasPressedThisFrame == true ? 1 : 0)
                - (keyboard?.leftArrowKey.wasPressedThisFrame == true || gamepad?.dpad.left.wasPressedThisFrame == true ? 1 : 0);
            posterRow = Mathf.Clamp(posterRow + change, 0, ShipPosterCollection.Catalog.Length - 1);
            if (keyboard?.enterKey.wasPressedThisFrame == true || gamepad?.buttonSouth.wasPressedThisFrame == true)
                ChoosePoster(posterRow);
        }

        void ChoosePoster(int index)
        {
            posterRow = index;
            var design = ShipPosterCollection.Catalog[index];
            var collection = Player.GetComponent<ShipPosterCollection>();
            if (!collection || !collection.Has(design.Id))
            {
                posterNotice = "Look for this poster in Orbital Prison.";
                return;
            }
            if (collection.IsMounted(design.Id))
            {
                posterNotice = "Aim at the poster on your ship and interact to take it down.";
                return;
            }
            if (!collection.SelectForPlacement(design.Id))
            {
                posterNotice = "Board your ship to hang this poster.";
                return;
            }
            SetPage(Page.Closed);
        }

        void DrawPosters()
        {
            var collection = Player.GetComponent<ShipPosterCollection>();
            GUI.Label(new Rect(34, 79, 925, 45),
                "Collect prints in Orbital Prison. Choose a print aboard your ship to hang it.", body);
            var catalog = ShipPosterCollection.Catalog;
            for (int i = 0; i < catalog.Length; i++)
            {
                var design = catalog[i];
                float x = 35 + (i % 2) * 466;
                float y = 131 + (i / 2) * 210;
                var area = new Rect(x, y, 447, 190);
                GUI.Box(area, GUIContent.none);
                bool owned = collection && collection.Has(design.Id);
                var artwork = owned ? collection.TextureFor(design) : null;
                if (artwork) GUI.DrawTexture(new Rect(x + 13, y + 11, 104, 168), artwork, ScaleMode.ScaleToFit);
                GUI.Label(new Rect(x + 130, y + 21, 299, 68), design.Title, i == posterRow ? selected : body);
                string action = !owned ? "Uncollected" : collection.IsMounted(design.Id) ? "Hanging on ship" : "Choose poster";
                if (GUI.Button(new Rect(x + 130, y + 102, 295, 53), action, i == posterRow ? selected : button))
                    ChoosePoster(i);
            }
            GUI.Label(new Rect(35, 560, 933, 53), posterNotice ??
                "Arrows / D-pad · Select     Enter / A · Choose     Esc / B · Back", body);
        }
    }
}
