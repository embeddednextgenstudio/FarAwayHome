using System.Collections.Generic;
using System.Linq;
using System.Collections;
using Unity.FPS.Gameplay;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    public sealed class MeridianSecondHome : MonoBehaviour
    {
        public Transform OriginalHome;
        public Transform SecondHome;
        public BoxCollider SecondInterior;
        public Transform Wait, Sleep, Activity;
        readonly Dictionary<CompanionBedSleep,Setup> original=new();
        float next;
        bool atMeridian;
        PlayerCharacterController player;
        struct Setup
        {
            public BoxCollider Interior;
            public Transform Wait,Sleep,Activity;
        }
        IEnumerator Start()
        {
            yield return new WaitForSeconds(2f);
            if(!OriginalHome||!SecondHome)yield break;
            Vector3 offset=SecondHome.position-OriginalHome.position;
            foreach(var arcade in FindObjectsByType<HomeArcade>(FindObjectsInactive.Include))
            {
                if(arcade.RacingCabinet||(arcade.transform.position-OriginalHome.position).sqrMagnitude>18*18)continue;
                var duplicate=Instantiate(arcade.gameObject,SecondHome,true);
                duplicate.name="Meridian Stellar Run Arcade";
                duplicate.transform.position+=offset;
            }
            foreach(var station in FindObjectsByType<FreeRoamShop>(FindObjectsInactive.Include))
            {
                if(station.Station!=FreeRoamShop.Kind.Cook&&station.Station!=FreeRoamShop.Kind.Solar)continue;
                if((station.transform.position-OriginalHome.position).sqrMagnitude>18*18)continue;
                var duplicate=Instantiate(station.gameObject,SecondHome,true);
                duplicate.name="Meridian "+station.name;
                duplicate.transform.position+=offset;
            }
            HomeCompanionShower.GetOrCreate(SecondInterior);
        }

        void Update()
        {
            if(CarrierPrivateSuite.Active || Time.time<next)return;
            next=Time.time+.5f;
            if(OriginalHome&&SecondHome&&OriginalHome.GetComponent<CompanionResidenceRooms>()&&SecondHome.GetComponent<CompanionResidenceRooms>())return;
            if(!player)player=FindAnyObjectByType<PlayerCharacterController>();
            if(!player||!OriginalHome||!SecondHome)return;
            bool local=(player.transform.position-SecondHome.position).sqrMagnitude<
                (player.transform.position-OriginalHome.position).sqrMagnitude;
            Transform OriginalAnchor(Transform anchor)
            {
                if(!anchor||!anchor.IsChildOf(SecondHome))return anchor;
                return OriginalHome.GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t.name==anchor.name);
            }
            if(OriginalHome.GetComponent<CompanionResidenceRooms>()&&SecondHome.GetComponent<CompanionResidenceRooms>())return;
            foreach(var ally in FindObjectsByType<CompanionBedSleep>(FindObjectsInactive.Include))
            {
                if (AtlantisApartment.IsVisiting(ally)) continue;
                if(!original.ContainsKey(ally))original[ally]=new Setup{Interior=OriginalAnchor(ally.HomeInterior?ally.HomeInterior.transform:null)?.GetComponent<BoxCollider>(),Wait=OriginalAnchor(ally.HomeWaitAnchor),Sleep=OriginalAnchor(ally.HomeSleepAnchor),Activity=OriginalAnchor(ally.HomeActivityAnchor)};
                if(local)
                {
                    ally.SetResidence(SecondInterior,Wait,Sleep,Activity);
                }
                else if(atMeridian)
                {
                    var old=original[ally];
                    ally.SetResidence(old.Interior,old.Wait,old.Sleep,old.Activity);
                }
            }
            atMeridian=local;
        }
    }
}
