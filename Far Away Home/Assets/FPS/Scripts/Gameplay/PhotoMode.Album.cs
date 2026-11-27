using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FarAwayHome.Gameplay
{
    public sealed partial class PhotoMode
    {
        const int AlbumCapacity = 10;
        const string LegacyImportKey = "FarAwayHome.Photos.ImportedLegacyScreenshot";
        internal static string PhotoFolder => Path.Combine(Application.persistentDataPath, "Photos");

        readonly List<string> m_Photos = new();
        Texture2D m_Preview;
        bool m_AlbumOpen;
        bool m_ConfirmDelete;
        int m_SelectedPhoto;
        int m_HeldBrowseDirection;

        static string NewPhotoPath(DateTime date)
        {
            string suffix = Guid.NewGuid().ToString("N").Substring(0, 6);
            return Path.Combine(PhotoFolder, $"Photo-{date:yyyyMMdd-HHmmss-fff}-{suffix}.png");
        }

        bool RefreshAlbum()
        {
            try
            {
                m_Photos.Clear();
                if (Directory.Exists(PhotoFolder))
                    m_Photos.AddRange(Directory.GetFiles(PhotoFolder, "Photo-*.png"));
                ImportLegacyPhoto();
                m_Photos.Sort((left, right) => StringComparer.Ordinal.Compare(right, left));
                return true;
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                ShowPhotoStatus("The photo album could not be opened.");
                Debug.LogWarning(error.Message, this);
                return false;
            }
        }

        void ImportLegacyPhoto()
        {
            if (m_Photos.Count >= AlbumCapacity || PlayerPrefs.GetInt(LegacyImportKey) != 0) return;
            string legacy = Path.Combine(Application.dataPath, "Screenshot.png");
            if (!File.Exists(legacy)) return;
            Directory.CreateDirectory(PhotoFolder);
            string imported = NewPhotoPath(File.GetLastWriteTime(legacy));
            File.Copy(legacy, imported);
            m_Photos.Add(imported);
            PlayerPrefs.SetInt(LegacyImportKey, 1);
            PlayerPrefs.Save();
        }

        int VisiblePhotos => Math.Min(m_Photos.Count, AlbumCapacity);

        void OpenAlbum()
        {
            RefreshAlbum();
            m_AlbumOpen = true;
            m_ConfirmDelete = false;
            m_HeldBrowseDirection = 0;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            SelectPhoto(0);
        }

        void CloseAlbum()
        {
            m_AlbumOpen = false;
            m_ConfirmDelete = false;
            ReleasePreview();
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        void SelectPhoto(int index)
        {
            m_ConfirmDelete = false;
            ReleasePreview();
            if (VisiblePhotos == 0) return;
            m_SelectedPhoto = Mathf.Clamp(index, 0, VisiblePhotos - 1);
            try
            {
                var image = File.ReadAllBytes(m_Photos[m_SelectedPhoto]);
                m_Preview = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!m_Preview.LoadImage(image, true)) throw new IOException("Invalid photo file.");
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is UnityException)
            {
                ReleasePreview();
                ShowPhotoStatus("This photo could not be opened.");
                Debug.LogWarning(error.Message, this);
            }
        }

        void ReleasePreview()
        {
            if (m_Preview) Destroy(m_Preview);
            m_Preview = null;
        }

        void UpdateAlbum(Keyboard keyboard, Gamepad pad, bool toggle)
        {
            float dpad = pad != null ? pad.dpad.ReadValue().x : 0f;
            float axis = Mathf.Abs(dpad) > .5f ? dpad : pad != null ? pad.leftStick.ReadValue().x : 0f;
            int held = axis < -.5f ? -1 : axis > .5f ? 1 : 0;
            int browse = held != m_HeldBrowseDirection ? held : 0;
            m_HeldBrowseDirection = held;

            bool cancel = keyboard?.escapeKey.wasPressedThisFrame == true || pad?.buttonEast.wasPressedThisFrame == true;
            if (toggle || cancel)
            {
                if (m_ConfirmDelete) m_ConfirmDelete = false;
                else if (cancel) Close();
                else CloseAlbum();
                return;
            }
            if (VisiblePhotos == 0) return;
            if (m_ConfirmDelete)
            {
                if ((keyboard != null && keyboard.enterKey.wasPressedThisFrame) ||
                    (pad != null && pad.buttonSouth.wasPressedThisFrame))
                    DeleteSelectedPhoto();
                return;
            }
            if ((keyboard != null && keyboard.deleteKey.wasPressedThisFrame) ||
                (pad != null && pad.buttonWest.wasPressedThisFrame))
            {
                m_ConfirmDelete = true;
                return;
            }
            if ((keyboard != null && keyboard.leftArrowKey.wasPressedThisFrame) ||
                (pad != null && pad.leftShoulder.wasPressedThisFrame))
                browse = -1;
            else if ((keyboard != null && keyboard.rightArrowKey.wasPressedThisFrame) ||
                     (pad != null && pad.rightShoulder.wasPressedThisFrame))
                browse = 1;
            if (browse != 0 && VisiblePhotos > 1)
                SelectPhoto((m_SelectedPhoto + browse + VisiblePhotos) % VisiblePhotos);
        }

        void DeleteSelectedPhoto()
        {
            if (!m_ConfirmDelete || VisiblePhotos == 0) return;
            try
            {
                File.Delete(m_Photos[m_SelectedPhoto]);
                RefreshAlbum();
                SelectPhoto(m_SelectedPhoto);
                ShowPhotoStatus("Photo deleted.");
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                m_ConfirmDelete = false;
                ShowPhotoStatus("This photo could not be deleted.");
                Debug.LogWarning(error.Message, this);
            }
        }

        void DrawAlbum()
        {
            float width = Mathf.Min(1040f, Screen.width - 44f);
            float height = Mathf.Min(760f, Screen.height - 44f);
            var box = new Rect((Screen.width - width) / 2f, (Screen.height - height) / 2f, width, height);
            GUI.Box(box, "");
            GUI.BeginGroup(box);
            string selected = VisiblePhotos == 0 ? "No photos" : $"Photo {m_SelectedPhoto + 1} of {VisiblePhotos}";
            GUI.Label(new Rect(20f, 10f, width - 180f, 28f), $"Photo album   {selected}   ·   {VisiblePhotos}/{AlbumCapacity} slots");
            if (GUI.Button(new Rect(width - 242f, 10f, 112f, 28f), "Back to camera")) CloseAlbum();
            if (GUI.Button(new Rect(width - 126f, 10f, 106f, 28f), "Resume game"))
            {
                Close();
                GUI.EndGroup();
                return;
            }

            var image = new Rect(20f, 48f, width - 40f, Mathf.Max(10f, height - 153f));
            GUI.Box(image, VisiblePhotos == 0 ? "No photos yet. Take a picture in Photo Mode to add one." :
                !m_Preview ? "Preview unavailable." : "");
            if (m_Preview) GUI.DrawTexture(image, m_Preview, ScaleMode.ScaleToFit, false);

            if (VisiblePhotos > 0 && !m_ConfirmDelete)
            {
                float slotWidth = Mathf.Min(42f, (width - 48f) / AlbumCapacity);
                for (int i = 0; i < VisiblePhotos; i++)
                {
                    var color = GUI.backgroundColor;
                    if (i == m_SelectedPhoto) GUI.backgroundColor = new Color(.62f, .86f, 1f);
                    if (GUI.Button(new Rect(20f + i * slotWidth, height - 94f, slotWidth - 3f, 29f), (i + 1).ToString("00")))
                        SelectPhoto(i);
                    GUI.backgroundColor = color;
                }
                if (GUI.Button(new Rect(width - 142f, height - 55f, 122f, 28f), "Delete photo")) m_ConfirmDelete = true;
            }

            if (m_ConfirmDelete)
            {
                GUI.Label(new Rect(20f, height - 54f, width - 245f, 28f), "Permanently delete this photo?");
                if (GUI.Button(new Rect(width - 215f, height - 55f, 90f, 28f), "Cancel")) m_ConfirmDelete = false;
                if (GUI.Button(new Rect(width - 115f, height - 55f, 95f, 28f), "Delete")) DeleteSelectedPhoto();
            }
            else
            {
                string footer = Time.unscaledTime < m_StatusUntil ? m_Status :
                    "← / →, D-pad, left stick, or LB / RB · Browse     Delete / X · Delete";
                GUI.Label(new Rect(20f, height - 54f, width - 170f, 28f), footer);
            }
            GUI.EndGroup();
        }
    }
}
