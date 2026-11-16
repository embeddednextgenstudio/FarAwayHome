using FarAwayHome.Gameplay;
using UnityEngine;
using UnityEngine.UI;

namespace Unity.FPS.UI
{
    public class TakeScreenshot : MonoBehaviour
    {
        public RawImage PreviewImage;
        InGameMenuManager m_Menu;

        void Awake()
        {
            m_Menu = GetComponent<InGameMenuManager>();
            if (PreviewImage) PreviewImage.enabled = false;
        }

        public void OnTakeScreenshotButtonPressed()
        {
            if (!m_Menu) return;
            m_Menu.ClosePauseMenu();
            if (!PhotoMode.CaptureFromPauseMenu())
                Debug.LogWarning("Photo Mode is not available in the current view.", this);
        }
    }
}
