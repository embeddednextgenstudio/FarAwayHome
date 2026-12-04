using Unity.FPS.Gameplay;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    [DefaultExecutionOrder(-110)]
    internal sealed class HelixDolphinStory : MonoBehaviour
    {
        PlayerCharacterController player;
        float nextSearch;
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
            }

            UpdateBeachWardrobe();
        }
    }
}
