using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TheCookedWorks
{
    /// <summary>
    /// Gives a uGUI button (or any Selectable) its sounds: hover, click and, for a button that is not interactable,
    /// the disabled sound. The names match the sounds of every Softline UI Sounds theme, so switching the sound set of
    /// the player changes the whole interface at once. Leave a name empty to skip that sound.
    /// </summary>
    [AddComponentMenu("The Cooked Works/Button Sound")]
    [RequireComponent(typeof(Selectable))]
    public class TCWButtonSound : MonoBehaviour, IPointerEnterHandler, IPointerClickHandler, ISubmitHandler
    {
        /// <summary>The player to use. When empty, <see cref="TCWSoundPlayer.Main"/> is used.</summary>
        public TCWSoundPlayer player;

        /// <summary>Played when the pointer enters the button.</summary>
        public string hoverSound = "button_hover";

        /// <summary>Played when the button is clicked (or submitted with the keyboard or a gamepad).</summary>
        public string clickSound = "button_click";

        /// <summary>Played instead of the click sound when the button is not interactable.</summary>
        public string disabledSound = "button_disabled";

        Selectable _selectable;

        void Awake()
        {
            _selectable = GetComponent<Selectable>();
        }

        TCWSoundPlayer P
        {
            get { return player != null ? player : TCWSoundPlayer.Main; }
        }

        void Play(string soundName)
        {
            var p = P;
            if (p == null || string.IsNullOrEmpty(soundName) || p.soundSet == null || !p.soundSet.Contains(soundName)) return;
            p.Play(soundName);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (_selectable != null && _selectable.IsInteractable()) Play(hoverSound);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            Click();
        }

        public void OnSubmit(BaseEventData eventData)
        {
            Click();
        }

        void Click()
        {
            Play(_selectable != null && !_selectable.IsInteractable() ? disabledSound : clickSound);
        }
    }
}
