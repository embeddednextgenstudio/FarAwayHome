using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
using Unity.FPS.Gameplay;

namespace FarAwayHome.Gameplay
{
    [DefaultExecutionOrder(100)]
    public sealed class CompanionResidenceRooms : MonoBehaviour
    {
        [Serializable] public sealed class Room
        {
            public Transform Sleep,Activity,Wait;
            public BoxCollider Mattress;
            public TMPro.TextMeshPro Nameplate;
        }
        public Room[] Bedrooms;
        public BoxCollider Interior;
        public Transform[] CommonSpots;
        public NavMeshData Navigation;
        public Transform LowerLift,UpperLift;
        public bool SecondCity;
        readonly Dictionary<CompanionBedSleep,int> assigned=new();
        readonly Dictionary<CompanionBedSleep,float> nextSocial=new();
        NavMeshDataInstance nav;
        NavMeshLinkInstance link;
        float next;
        PlayerCharacterController player;
        void OnEnable()
        {
            if(Navigation)nav=NavMesh.AddNavMeshData(Navigation);
            if(LowerLift&&UpperLift)
                link=NavMesh.AddLink(new NavMeshLinkData
                {
                    startPosition=LowerLift.position,endPosition=UpperLift.position,
                    agentTypeID=0,bidirectional=true,width=.7f,costModifier=5
                });
        }
        void OnDisable()
        {
            if(nav.valid)nav.Remove();
            if(link.valid)link.Remove();
        }
        void Update()
        {
            if(CarrierPrivateSuite.Active || Time.time<next)return;
            next=Time.time+.65f;
            if(!player)player=FindAnyObjectByType<PlayerCharacterController>();
            if(!player||!Interior||Bedrooms==null||Bedrooms.Length==0)return;
            bool useSecond=player.transform.position.x>500;
            if(useSecond!=SecondCity)return;
            var companions=CompanionBedSleep.ActiveResidents
                .Where(c=>c&&c.gameObject.activeInHierarchy&&!c.IsSeparated)
                .OrderBy(c=>c.name,StringComparer.Ordinal).ToArray();
            foreach(var ally in companions)
            {
                if (AtlantisApartment.IsVisiting(ally)) continue;
                if(!assigned.TryGetValue(ally,out int index))
                {
                    var used=new HashSet<int>(assigned.Where(p=>p.Key).Select(p=>p.Value));
                    int saved=PlayerPrefs.GetInt("FarAwayHome.Bedroom."+ally.name,-1);
                    index=saved>=0&&saved<Bedrooms.Length&&Bedrooms[saved]!=null&&!used.Contains(saved)?saved:
                        Enumerable.Range(0,Bedrooms.Length).Where(i=>Bedrooms[i]!=null&&!used.Contains(i)).DefaultIfEmpty(-1).First();
                    if(index<0)continue;
                    assigned[ally]=index;
                    PlayerPrefs.SetInt("FarAwayHome.Bedroom."+ally.name,index);
                    PlayerPrefs.Save();
                }
                if (index < 0 || index >= Bedrooms.Length || Bedrooms[index] == null)
                {
                    assigned.Remove(ally);
                    continue;
                }
                var room=Bedrooms[index];
                ally.SetResidence(Interior,room.Wait,room.Sleep,room.Activity);
                ally.AssignedHomeMattress=room.Mattress;
                var fixedPose=ally.GetComponent<PoseAwareResident>();
                if(!fixedPose&&ally.UsesStaticModel)fixedPose=ally.gameObject.AddComponent<PoseAwareResident>();
                if(fixedPose){fixedPose.PlaceOnBed(room.Mattress);ally.SetGuestSpot(ally.transform.position,ally.transform.rotation,false);}
                string label=ally.CompanionName+"  /  "+(index+1).ToString("00");
                if(room.Nameplate&&room.Nameplate.text!=label)room.Nameplate.text=label;
                if(!nextSocial.ContainsKey(ally))nextSocial[ally]=Time.time+25+index*8;
                if(Time.time>=nextSocial[ally])
                {
                    nextSocial[ally]=Time.time+UnityEngine.Random.Range(65,110);
                    int gathering=(Mathf.FloorToInt(Time.time/120)%2)*Bedrooms.Length;
                    var social=CommonSpots!=null&&CommonSpots.Length>index+gathering?CommonSpots[index+gathering]:null;
                    if(social&&Interior.bounds.Contains(player.transform.position))
                        ally.TryVisitCommonRoom(social);
                }
            }
        }
    }
}
