using UnityEngine;
namespace FarAwayHome.Gameplay
{
    // Keep the civilian instance and its routine. Dismissing a street recruit
    // returns that person to the world instead of deleting the contact's history.
    public sealed class RecruitedCompanionOrigin : MonoBehaviour
    {
        public MeridianRecruitable Source;
        public void LeaveGroup()
        {
            if(!Source)return;
            Source.ReturnToCivilianLife();
            gameObject.SetActive(false);
            Destroy(gameObject);
        }
    }
}
