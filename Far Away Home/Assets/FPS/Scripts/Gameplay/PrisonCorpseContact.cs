using System.Collections.Generic;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    [DefaultExecutionOrder(440)]
    internal sealed class PrisonCorpseContact : MonoBehaviour
    {
        Transform visual;
        Vector3 floor;
        SkinnedMeshRenderer[] skins;
        Mesh baked;
        readonly List<Vector3> vertices = new();
        float sampleAt, stopAt;

        internal static void Prepare(Transform actor)
        {
            if(!CityStreet.LocalGround(actor,actor.position,.35f,.85f,out var floor))floor=actor.position;
            Vector3 initial=actor.position;
            Vector3 forward=actor.forward;
            // Find a fall lane clear of nearby cabinets, walls and bars at torso height.
            foreach(var offset in new[]{Vector3.zero,actor.right*.45f,-actor.right*.45f,actor.forward*.45f,-actor.forward*.45f,
                actor.right*.85f,-actor.right*.85f,actor.forward*.85f,-actor.forward*.85f})
            {
                var start=initial+offset;
                if(!CityStreet.LocalGround(actor,start,.3f,.45f,out var contact))continue;
                foreach(float angle in new[]{0f,90f,-90f,180f,45f,-45f,135f,-135f})
                {
                    var heading=Quaternion.Euler(0,angle,0)*forward;
                    var low=contact+Vector3.up*.29f;
                    var high=contact+Vector3.up*.70f;
                    if(!Clear(actor,low,high,heading))continue;
                    actor.SetPositionAndRotation(contact,Quaternion.LookRotation(heading));
                    floor=contact;
                    goto Placed;
                }
            }
        Placed:
            var support=actor.gameObject.AddComponent<PrisonCorpseContact>();
            support.floor=floor;
            var animator=actor.GetComponentInChildren<Animator>(true);
            support.visual=animator?animator.transform:actor;
            while(support.visual!=actor && support.visual.parent && support.visual.parent!=actor)
                support.visual=support.visual.parent;
            support.skins=actor.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            support.baked=new Mesh {name="Prison fallen guard contact sample"};
            support.stopAt=Time.time+5f;
        }

        static bool Clear(Transform actor,Vector3 low,Vector3 high,Vector3 heading)
        {
            foreach(var hit in Physics.CapsuleCastAll(low,high,.20f,-heading,1.8f,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                if(hit.transform&&!hit.transform.IsChildOf(actor))return false;
            foreach(var shape in Physics.OverlapCapsule(low,high,.23f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                if(shape&&!shape.transform.IsChildOf(actor))return false;
            return true;
        }

        void LateUpdate()
        {
            if(!visual||Time.time<sampleAt)return;
            sampleAt=Time.time+.085f;
            float lowest=float.PositiveInfinity;
            foreach(var skin in skins)
            {
                if(!skin||!skin.enabled||!skin.sharedMesh)continue;
                skin.BakeMesh(baked,false);
                baked.GetVertices(vertices);
                foreach(var vertex in vertices)lowest=Mathf.Min(lowest,skin.transform.TransformPoint(vertex).y);
            }
            if(!float.IsPositiveInfinity(lowest))visual.position+=Vector3.up*(floor.y+.018f-lowest);
            if(Time.time>=stopAt)enabled=false;
        }
        void OnDestroy(){if(baked)Destroy(baked);}
    }
}
