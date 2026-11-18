using UnityEngine;
using UnityEngine.AI;

namespace FarAwayHome.Gameplay
{
    public sealed class ResidenceAutomaticDoor : MonoBehaviour
    {
        public FAHModularSlidingDoor Door;
        void OnTriggerStay(Collider other)
        {
            if(Door&&(other.GetComponentInParent<CharacterController>()||
                other.GetComponentInParent<NavMeshAgent>()))Door.RequestOpen();
        }
    }
}
