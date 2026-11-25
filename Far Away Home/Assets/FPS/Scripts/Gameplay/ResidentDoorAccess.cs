using UnityEngine;
using UnityEngine.AI;

namespace FarAwayHome.Gameplay.Social
{
    // A short, bidirectional threshold link joins the existing interior and street NavMeshes.
    public sealed class ResidentDoorAccess : MonoBehaviour
    {
        public Transform Panel, Resident;
        public Vector3 Inside, Outside;
        NavMeshLinkInstance link;
        Collider doorCollider;
        Vector3 original;
        bool held, colliderWasEnabled;
        float nextLink;
        AudioSource doorAudio;
        void Start(){if(Panel)doorCollider=Panel.GetComponent<Collider>();}
        void Update()
        {
            if(link.valid||Time.time<nextLink)return;
            nextLink=Time.time+3;
            if(NavMesh.SamplePosition(Inside,out var a,2,NavMesh.AllAreas)&&NavMesh.SamplePosition(Outside,out var b,2,NavMesh.AllAreas))
                link=NavMesh.AddLink(new NavMeshLinkData{startPosition=a.position,endPosition=b.position,width=1.2f,bidirectional=true,costModifier=-1,agentTypeID=0,area=0});
        }
        void LateUpdate()
        {
            if(!Panel||!Resident)return;
            bool near=(Resident.position-transform.position).sqrMagnitude<20;
            if(near)
            {
                if (!held)
                {
                    original=Panel.localPosition;
                    colliderWasEnabled=doorCollider&&doorCollider.enabled;
                    held=true;
                    SciFiSoundBank.PlayDoor(this,ref doorAudio,true,.39f);
                }
                Panel.localPosition=original+Vector3.right*2.45f;
                if(doorCollider)doorCollider.enabled=false;
            }
            else if (held)
            {
                Restore();
                SciFiSoundBank.PlayDoor(this,ref doorAudio,false,.39f);
            }
        }
        void Restore(){if(!held)return;if(Panel)Panel.localPosition=original;if(doorCollider)doorCollider.enabled=colliderWasEnabled;held=false;}
        void OnDisable(){Restore();if(link.valid)link.Remove();}
    }
}
