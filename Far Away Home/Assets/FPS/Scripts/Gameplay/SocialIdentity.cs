using UnityEngine;

namespace FarAwayHome.Gameplay.Social
{
    public sealed class SocialIdentity : MonoBehaviour
    {
        public string Id, DisplayName;
        public bool Female;
        public SocialResidentActor Resident;
        public bool Available
        {
            get
            {
                if(!isActiveAndEnabled)return false;
                var health=GetComponent<Unity.FPS.Game.Health>();
                if(health&&health.CurrentHealth<=0)return false;
                var ally=GetComponent<CompanionBedSleep>();
                return !ally || ally.IsPhotoAvailable&&ally.CanSpeakGameplay;
            }
        }
    }
}
