using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FarAwayHome.Gameplay
{
    internal sealed class VehicleTeamTravel
    {
        const float EscortSpacing=10f;
        readonly RaycastHit[] obstacles=new RaycastHit[12];
        readonly Queue<Vector3> trail=new();
        Vector3 lastMark;
        internal Transform Leader { get; private set; }
        internal bool IsEscorting => Leader;

        internal static bool CommandPressed => Keyboard.current?.tKey.wasPressedThisFrame==true ||
            Gamepad.current?.buttonNorth.wasPressedThisFrame==true;
        internal static bool SoloHeld => Keyboard.current?.leftShiftKey.isPressed==true ||
            Gamepad.current?.leftShoulder.isPressed==true;

        internal void Follow(Transform leader)
        {
            Leader=leader;
            trail.Clear();
            lastMark=leader.position;
            trail.Enqueue(lastMark);
        }

        internal void Stop()
        {
            Leader=null;
            trail.Clear();
        }

        internal void Read(Transform vehicle,float speed,out float throttle,out float steer,out bool brake)
        {
            Vector3 target;
            if (Leader)
            {
                if ((lastMark-Leader.position).sqrMagnitude>25f)
                {
                    lastMark=Leader.position;
                    trail.Enqueue(lastMark);
                    if (trail.Count>50) trail.Dequeue();
                }
                while (trail.Count>1 && (trail.Peek()-vehicle.position).sqrMagnitude<41f)
                    trail.Dequeue();
                target=trail.Count>0 ? trail.Peek() : Leader.position;
                if (trail.Count<=1) target=Leader.position;
            }
            else if (!FieldTerminal.Instance || !FieldTerminal.Instance.TryVehicleWaypoint(vehicle.position,out target))
            { throttle=steer=0f;brake=true;return; }
            var delta=Vector3.ProjectOnPlane(target-vehicle.position,Vector3.up);
            float distance=delta.magnitude;
            float angle=Vector3.SignedAngle(vehicle.forward,delta,Vector3.up);
            steer=Mathf.Clamp(angle/37f,-1f,1f);
            brake=distance<(Leader && trail.Count<=1 ? EscortSpacing : 4f) ||
                Mathf.Abs(target.y-vehicle.position.y)>5f || Obstructed(vehicle,speed);
            throttle=brake ? 0f : Mathf.Lerp(.22f,.64f,1f-Mathf.Clamp01(Mathf.Abs(angle)/100f));
        }

        bool Obstructed(Transform vehicle,float speed)
        {
            Vector3 from=vehicle.position+Vector3.up*.95f+vehicle.forward*1.2f;
            float clearance=3.2f+speed*.4f;
            int hits=Physics.SphereCastNonAlloc(from,.57f,vehicle.forward,obstacles,clearance,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            for (int i=0;i<hits;i++)
                if (!obstacles[i].transform.IsChildOf(vehicle) && obstacles[i].normal.y<.60f) return true;
            return false;
        }

        internal static MainHubFemaleSoldierCompanion FindDriver(Vector3 from)
        {
            MainHubFemaleSoldierCompanion candidate=null;
            float nearest=100f;
            foreach (var resident in CompanionBedSleep.ActiveResidents)
            {
                if (!resident || !resident.CanSpeakGameplay || resident.IsInHomeBed) continue;
                var ally=resident.GetComponent<MainHubFemaleSoldierCompanion>();
                if (!MountedVehicleCrew.CanBoard(ally)) continue;
                float distance=(from-ally.transform.position).sqrMagnitude;
                if (distance>=nearest) continue;
                candidate=ally;
                nearest=distance;
            }
            return candidate;
        }

        internal static bool TryParking(Transform vehicle,int index,out Vector3 position)
        {
            float lane=index==0 ? 8f : 16f;
            for(int side=0;side<10;side++)
            {
                var offset=Quaternion.Euler(0,side*36f,0)*vehicle.right*lane;
                var point=vehicle.position+offset;
                if (!Physics.Raycast(point+Vector3.up*2f,Vector3.down,out var floor,5f,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) || floor.normal.y<.88f ||
                    Mathf.Abs(floor.point.y-vehicle.position.y)>1.65f) continue;
                if (Physics.CheckBox(floor.point+Vector3.up*.88f,new Vector3(1.25f,.72f,2.14f),
                    vehicle.rotation,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)) continue;
                position=floor.point+Vector3.up*.52f;
                return true;
            }
            position=default;
            return false;
        }

        internal static void ParkSoloFleet()
        {
            Physics.SyncTransforms();
            var car=GameObject.Find("FAH PHOENIX GT - Playable")?.GetComponent<FAHPhoenixGTController>();
            var hovercraft=GameObject.Find(CityVehicleShuttle.PlayerCraftName)?.GetComponent<FAHHoverbike>();
            for (int i=0;i<2;i++)
            {
                if (car && TryParking(car.transform,i,out var carPad))
                {
                    var solo=Object.Instantiate(car,carPad,car.transform.rotation);
                    solo.name="Phoenix GT · Solo "+(i+1);
                    solo.SoloVariant=true;
                    solo.PassengerSeat=default;
                    Physics.SyncTransforms();
                }
                if (hovercraft && TryParking(hovercraft.transform,i,out var hoverPad))
                {
                    var solo=Object.Instantiate(hovercraft,hoverPad,hovercraft.transform.rotation);
                    solo.name="Helix hovercraft · Solo "+(i+1);
                    solo.VehicleLabel="single-seat hovercraft";
                    solo.SoloVariant=true;
                    solo.PassengerSeat=default;
                    Physics.SyncTransforms();
                }
            }
        }
    }
}
