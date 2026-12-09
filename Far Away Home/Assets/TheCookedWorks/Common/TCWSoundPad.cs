using UnityEngine;
using UnityEngine.UI;

namespace TheCookedWorks
{
    /// <summary>
    /// A button that plays one named sound of a sound set when it is clicked. The demo scenes are made of these pads:
    /// click a pad to hear the sound (a different variant each time), click a loop pad to start and stop the loop.
    /// </summary>
    [AddComponentMenu("The Cooked Works/Sound Pad")]
    [RequireComponent(typeof(Button))]
    public class TCWSoundPad : MonoBehaviour
    {
        /// <summary>The player that plays the sound.</summary>
        public TCWSoundPlayer player;

        /// <summary>The set the sound comes from.</summary>
        public TCWSoundSet set;

        /// <summary>Name of the sound, for example "coin".</summary>
        public string soundName;

        /// <summary>Optional graphic that lights up while a loop plays.</summary>
        public Graphic loopIndicator;

        void Awake()
        {
            GetComponent<Button>().onClick.AddListener(Press);
            if (loopIndicator != null) loopIndicator.enabled = false;
        }

        void Press()
        {
            if (player == null || set == null) return;
            player.Toggle(set, soundName);
        }

        void Update()
        {
            if (loopIndicator != null && player != null)
                loopIndicator.enabled = player.IsLooping(set, soundName);
        }
    }
}
