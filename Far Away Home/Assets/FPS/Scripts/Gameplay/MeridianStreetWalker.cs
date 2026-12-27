using UnityEngine;
using UnityEngine.AI;
namespace FarAwayHome.Gameplay
{
    public sealed class MeridianStreetWalker : MonoBehaviour
    {
        public Vector3 StartLocal, EndLocal;
        public AnimationClip Idle, Walk;
        public enum Occupation { Resident, Jogger, Social, Technician }
        public Occupation Role;
        public float WalkSpeed=1.5f;
        public MeridianStreetWalker ConversationPartner;
        NavMeshAgent nav;
        NavMeshPath route;
        PenalColonyActor animation;
        bool outbound=true;
        float pause, next;
        void Start()
        {
            CivilianMedicalResponse.Attach(gameObject);
            nav=GetComponent<NavMeshAgent>();
            route = new NavMeshPath();
            if (!nav) { enabled = false; return; }
            var animator=GetComponentInChildren<Animator>();
            if(animator)animator.fireEvents=false;
            animation=gameObject.AddComponent<PenalColonyActor>();
            animation.Bind(animator,Idle,Walk,null, groundFeet: true);
            if(animator)animator.cullingMode=AnimatorCullingMode.CullCompletely;
            nav.speed=Role==Occupation.Jogger?3.2f:WalkSpeed;
            nav.stoppingDistance=.25f;
            nav.autoRepath=true;
            Choose();
        }
        void Choose()
        {
            if(!nav || !nav.isActiveAndEnabled || !nav.isOnNavMesh || route == null || !transform.parent)return;
            var destination = transform.parent.TransformPoint(outbound ? EndLocal : StartLocal);
            if (!PrivateResidence.Contains(destination) && nav.CalculatePath(destination, route) &&
                route.status == NavMeshPathStatus.PathComplete && !PrivateResidence.Crosses(route))
                nav.SetPath(route);
        }
        void Update()
        {
            if (FarAwayHome.Gameplay.MarsInvasion.RemoteBattle) return;
            if (CivilianEvacuation.Tick(transform, nav, out float escapeSpeed))
            {
                animation?.SetLocomotion(escapeSpeed);
                return;
            }
            if (nav && nav.isActiveAndEnabled && PrivateResidence.MoveOutside(transform, nav)) Choose();
            if(!nav || !nav.isActiveAndEnabled || !nav.isOnNavMesh || !animation)return;
            animation.SetLocomotion(nav.velocity.magnitude);
            if(Time.time<next)return;
            next=Time.time+.2f;
            var camera=Camera.main;
            bool nearby=camera&&(camera.transform.position-transform.position).sqrMagnitude<170*170;
            nav.isStopped=!nearby||Time.time<pause;
            if(Role==Occupation.Social && ConversationPartner && Time.time<pause)
            {
                var face=ConversationPartner.transform.position-transform.position;face.y=0;
                if(face.sqrMagnitude>.1f)transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(face),120*Time.deltaTime);
            }
            if(!nearby||nav.pathPending||nav.remainingDistance>.5f||Time.time<pause)return;
            outbound=!outbound;pause=Time.time+(Role==Occupation.Jogger?.3f:Role==Occupation.Technician?Random.Range(14f,25f):Random.Range(4f,10f));Choose();
        }
    }

}
