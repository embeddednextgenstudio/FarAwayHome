using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace FarAwayHome.Gameplay
{
    public sealed partial class PhotoMode
    {
        sealed class GroupGuest
        {
            public CompanionBedSleep Guest;
            public Animator Animator;
            public bool AnimatorEnabled, AgentEnabled, WasStopped;
            public NavMeshAgent Agent;
            public Vector3 Position;
            public Quaternion Rotation;
            public HumanPose Pose;
        }

        readonly List<GroupGuest> m_GroupGuests = new();
        readonly MountedVehicleCrew m_GroupPlayer = new();
        Transform m_GroupAnchor;
        readonly Collider[] m_GroupHits = new Collider[24];

        internal static bool IsStaged(CompanionBedSleep guest)
        {
            if (!s_Open) return false;
            foreach (var item in s_Open.m_GroupGuests) if (item.Guest == guest) return true;
            return false;
        }

        void ToggleGroup()
        {
            if (m_GroupAnchor) { ClearGroup(); ShowPhotoStatus("Group pose cleared."); return; }
            if (m_MountedCamera || PlayerCompanionActivities.IsActive || LeisureVenue.IsActive || HomeArcade.IsActive)
            {
                ShowPhotoStatus("Start a group photo while standing on foot.");
                return;
            }
            var session=FindAnyObjectByType<PlayerCompanionActivities>();
            if (!session || !session.Avatar) { ShowPhotoStatus("Player photo avatar unavailable."); return; }

            Vector3 front=Vector3.ProjectOnPlane(m_View.transform.forward,Vector3.up).normalized;
            if (front.sqrMagnitude<.01f) front=m_Player.transform.forward;
            Vector3 right=Vector3.Cross(Vector3.up,front);
            Vector3 original=m_Player.transform.position;
            var group=new GameObject("Temporary photo group");
            m_GroupAnchor=group.transform;
            Vector3 center=FindGroupFloor(original + front*.47f);
            if (!ClearGroupSpot(center))
            {
                Destroy(group);
                m_GroupAnchor=null;
                ShowPhotoStatus("Move to an open spot and try the group pose again.");
                return;
            }
            Quaternion facing=Quaternion.LookRotation(-front);
            var driver=new GameObject("Player portrait marker").transform;
            driver.SetParent(m_GroupAnchor);
            driver.SetPositionAndRotation(center+Vector3.up*.96f,facing);
            m_GroupPlayer.Board(session.Avatar,new VehicleSeatPose
            {
                Seat=driver,LeftHand=new Vector3(-.27f,.03f,.04f),RightHand=new Vector3(.27f,.02f,.05f),
                LeftFoot=new Vector3(-.16f,-.88f,.015f),RightFoot=new Vector3(.16f,-.88f,.05f)
            },default,original);

            var candidates=new List<CompanionBedSleep>(FindObjectsByType<CompanionBedSleep>());
            candidates.Sort((a,b)=>(a.transform.position-original).sqrMagnitude.CompareTo((b.transform.position-original).sqrMagnitude));
            Vector3[] places={right*.77f,-right*.77f,right*1.50f,-right*1.50f};
            foreach (var guest in candidates)
            {
                if (m_GroupGuests.Count>=3) break;
                if (!guest.isActiveAndEnabled || guest.VehicleSeated || guest.IsSeparated ||
                    (guest.transform.position-original).sqrMagnitude>40f*40f ||
                    !guest.TryGetComponent<Unity.FPS.Game.Health>(out var health) || health.CurrentHealth<=0f ||
                    !FindPhotoAnimator(guest, out var animator)) continue;
                int index=m_GroupGuests.Count;
                for(int spot=index;spot<places.Length;spot++)
                {
                    Vector3 point=FindGroupFloor(center+places[spot]);
                    if(!ClearGroupSpot(point))continue;
                    places[spot]=places[index];places[index]=point-center;
                    StageGuest(guest,animator,point,facing);
                    break;
                }
            }
            Vector3 eye=center-front*3.75f+Vector3.up*1.58f;
            m_View.transform.position=LimitCameraMovement(m_View.transform.position,eye);
            Quaternion rotation=Quaternion.LookRotation(center+Vector3.up*1.14f-m_View.transform.position);
            m_Yaw=rotation.eulerAngles.y;
            m_Pitch=Mathf.DeltaAngle(0f,rotation.eulerAngles.x);
            m_View.fieldOfView=52f;
            ShowPhotoStatus($"Group pose · Player + {m_GroupGuests.Count} · B / D-pad Left to clear");
        }

        void StageGuest(CompanionBedSleep guest,Animator animator,Vector3 point,Quaternion facing)
        {
            var actor=guest.transform;
            var item=new GroupGuest{Guest=guest,Animator=animator,AnimatorEnabled=animator.enabled,Position=actor.position,Rotation=actor.rotation};
            item.Agent=guest.GetComponent<NavMeshAgent>();
            item.AgentEnabled=item.Agent&&item.Agent.enabled;
            if(item.AgentEnabled)
            {
                item.WasStopped=item.Agent.isOnNavMesh&&item.Agent.isStopped;
                item.Agent.enabled=false;
            }
            using var handler=new HumanPoseHandler(animator.avatar,animator.transform);
            handler.GetHumanPose(ref item.Pose);
            var neutral=new HumanPose{bodyPosition=item.Pose.bodyPosition,bodyRotation=Quaternion.identity,
                muscles=new float[HumanTrait.MuscleCount]};
            string[] muscles=HumanTrait.MuscleName;
            for(int i=0;i<muscles.Length;i++)
            {
                string name=muscles[i];
                if(name.Contains("Arm Down-Up")) neutral.muscles[i]=-.74f;
                else if(name.Contains("Forearm Stretch")) neutral.muscles[i]=-.10f;
            }
            animator.enabled=false;
            actor.SetPositionAndRotation(point,facing);
            handler.SetHumanPose(ref neutral);
            var footL=animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            var footR=animator.GetBoneTransform(HumanBodyBones.RightFoot);
            if(footL&&footR)actor.position+=Vector3.up*(point.y+.067f-Mathf.Min(footL.position.y,footR.position.y));
            m_GroupGuests.Add(item);
        }

        Vector3 FindGroupFloor(Vector3 point)
        {
            if (Physics.Raycast(point+Vector3.up*.65f,Vector3.down,out var hit,1.6f,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) && hit.normal.y>.45f) point.y=hit.point.y+.025f;
            return point;
        }

        bool ClearGroupSpot(Vector3 point, Transform ignored = null)
        {
            int count=Physics.OverlapCapsuleNonAlloc(point+Vector3.up*.34f,point+Vector3.up*1.57f,.27f,
                m_GroupHits,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            for(int i=0;i<count;i++)
            {
                Transform hit=m_GroupHits[i].transform;
                if(hit.IsChildOf(m_Player.transform) || (ignored && hit.IsChildOf(ignored)))continue;
                if(hit.GetComponentInParent<CompanionBedSleep>() is CompanionBedSleep guest && !IsStaged(guest))continue;
                return false;
            }
            return true;
        }

        void ClearGroup()
        {
            if (!m_GroupAnchor) return;
            m_EditCompanion = false;
            m_PosedCompanion = null;
            foreach(var item in m_GroupGuests)
            {
                if(!item.Guest)continue;
                item.Guest.transform.SetPositionAndRotation(item.Position,item.Rotation);
                if(item.Animator && item.Animator.avatar)
                {
                    using var handler=new HumanPoseHandler(item.Animator.avatar,item.Animator.transform);
                    handler.SetHumanPose(ref item.Pose);
                    item.Animator.enabled=item.AnimatorEnabled;
                }
                if(item.AgentEnabled && item.Agent && NavMesh.SamplePosition(item.Position,out var nav,.30f,item.Agent.areaMask))
                {
                    item.Agent.enabled=true;
                    if(item.Agent.isOnNavMesh){item.Agent.Warp(nav.position);item.Agent.isStopped=item.WasStopped;}
                }
            }
            m_GroupGuests.Clear();
            m_GroupPlayer.Exit(m_GroupAnchor,m_GroupAnchor.position);
            Destroy(m_GroupAnchor.gameObject);
            m_GroupAnchor=null;
        }
    }
}
