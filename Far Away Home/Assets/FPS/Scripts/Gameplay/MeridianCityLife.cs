using UnityEngine;
using UnityEngine.AI;
using Unity.FPS.Gameplay;

namespace FarAwayHome.Gameplay
{
    [DefaultExecutionOrder(-100)]
    public sealed class MeridianCityLife : MonoBehaviour
    {
        public NavMeshData Navigation;
        NavMeshDataInstance instance;
        bool populated;
        void OnEnable()
        {
            if(Navigation) instance=NavMesh.AddNavMeshData(Navigation);
        }
        void Start()
        {
            if(populated)return;
            var session=FindAnyObjectByType<FreeRoamSession>();
            if(session)MainHubGuard.PopulateMeridian(session,transform,transform.position);
            populated=true;
        }
        void OnDisable()
        {
            if(instance.valid)instance.Remove();
        }
    }

}
