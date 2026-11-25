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
        WaterActivityWardrobe beachClothing;
        CompanionBedSleep dressedAlly;
        float nextWardrobe;

        void UpdateBeachWardrobe()
        {
            if(Time.unscaledTime<nextWardrobe)return;
            nextWardrobe=Time.unscaledTime+.75f;
            var ally=CompanionBedSleep.CommandOwner;
            if(!ally)
                foreach(var candidate in CompanionBedSleep.ActiveResidents)
                {
                    if(!candidate || candidate.name!="MainHub_FemaleSoldier_Companion")continue;
                    ally=candidate;
                    break;
                }
            bool beach=player&&ally&&ally.isActiveAndEnabled&&!ally.IsSeparated&&
                (player.transform.position-transform.position).sqrMagnitude<25f*25f&&
                (ally.transform.position-transform.position).sqrMagnitude<28f*28f;
            if(beach&&ally==dressedAlly&&beachClothing!=null)return;
            beachClothing?.Dispose();beachClothing=null;dressedAlly=null;
            if(!beach)return;
            dressedAlly=ally;
            beachClothing=WaterActivityWardrobe.Acquire(ally.transform,true);
        }

        void OnDisable(){beachClothing?.Dispose();beachClothing=null;dressedAlly=null;}

        void Update()
        {
            if (!player && Time.unscaledTime >= nextSearch)
            {
                nextSearch = Time.unscaledTime + 1f;
                player = FindAnyObjectByType<PlayerCharacterController>();
                input = player ? player.GetComponent<PlayerInputHandler>() : null;
            }

            UpdateBeachWardrobe();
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
