using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FarAwayHome.Gameplay
{
    [DefaultExecutionOrder(-110)]
    internal sealed class HelixDolphinStory : MonoBehaviour
    {
        PlayerCharacterController player;
        PlayerInputHandler input;
        float nextSearch, arrivedAt;
        bool watched, near;

        void Update()
        {
            if (!player && Time.unscaledTime >= nextSearch)
            {
                nextSearch = Time.unscaledTime + 1f;
                player = FindAnyObjectByType<PlayerCharacterController>();
                input = player ? player.GetComponent<PlayerInputHandler>() : null;
            }

            near = player && player.isActiveAndEnabled && !player.IsDead && !player.IsSwimming &&
                (player.transform.position - transform.position).sqrMagnitude <= 49f &&
                Time.timeScale > 0f && input && input.CanProcessInput() && !input.ActivityCapturesInput;
            if (!near)
            {
                arrivedAt = 0f;
                return;
            }

            if (arrivedAt <= 0f) arrivedAt = Time.unscaledTime;
            bool requested = Keyboard.current?.eKey.wasPressedThisFrame == true ||
                Gamepad.current?.buttonWest.wasPressedThisFrame == true;
            if (requested || (!watched && Time.unscaledTime - arrivedAt >= .75f))
            {
                watched = true;
                AnimeStoryPlayback.TryPlay(gameObject.scene, "HelixDolphins");
            }
        }

        void OnGUI()
        {
            if (near && watched && !AnimeStoryPlayback.IsActive)
                GUI.Box(new Rect((Screen.width - 260f) * .5f, Screen.height * .72f, 260f, 34f),
                    "E / X  ·  Watch the dolphins");
        }
    }
}
