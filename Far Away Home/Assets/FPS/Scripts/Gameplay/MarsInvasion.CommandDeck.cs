using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FarAwayHome.Gameplay
{
    internal sealed partial class MarsInvasion
    {
        CarrierCommandDeck commandDeck;
        Transform pilotedHull;
        Renderer[] shuttleRenderers;
        bool[] shuttleRendererStates;
        bool carrierPiloting, carrierCockpit;
        RenderTexture bridgeVideo;
        Camera bridgeFeed, helmWeaponCamera;
        bool helmWeaponCameraEnabled;
        Material flightDisplay;
        Material previousFlightDisplay;
        const float CarrierFlightLength=42f;

        bool BeginCarrierPilot()
        {
            if(!commandDeck||!freeJet||!cinema||!player||!commandDeck.PilotSeat||player.PickupSeat)return false;
            if(!pilotedHull)
            {
                shuttleRenderers=freeJet.GetComponentsInChildren<Renderer>(true);
                shuttleRendererStates=new bool[shuttleRenderers.Length];
                for(int i=0;i<shuttleRenderers.Length;i++)shuttleRendererStates[i]=shuttleRenderers[i].enabled;
                pilotedHull=MakeCarrierHull(freeJet,CarrierFlightLength/Mathf.Max(.001f,Mathf.Abs(freeJet.lossyScale.z)));
                if(!pilotedHull)return false;
                if(TryGetModelBounds(pilotedHull,out var bounds))
                    pilotedHull.localPosition-=pilotedHull.localRotation*Vector3.Scale(bounds.center,pilotedHull.localScale);
                foreach(var collider in pilotedHull.GetComponentsInChildren<Collider>(true))collider.enabled=false;
                SetRenderLayer(pilotedHull,freeJet.gameObject.layer);
                foreach(var renderer in shuttleRenderers)if(renderer)renderer.enabled=false;
                if(travelCarrier)
                {
                    freeJet.SetPositionAndRotation(travelCarrier.position,travelCarrier.rotation);
                    travelCarrier.gameObject.SetActive(false);
                    carrierHullGuard=null;
                }
                freeJetYaw=freeJet.eulerAngles.y;freeJetPitch=Mathf.DeltaAngle(0f,freeJet.eulerAngles.x);
                freeJetSpeed=0;
            }
            if(!player.EnterPickupSeat(commandDeck.PilotSeat,true))return false;
            if(parkedShuttleCollider)parkedShuttleCollider.enabled=false;
            if(hangarService)hangarService.SetShuttleParked(false,null);
            carrierPiloting=true;
            if (LandingOnEarth && lunarPhase != LunarPhase.None) CaptureEarthCockpitControls();
            SetShipWalkView(false);
            SetFreeFlightAudio(shipEngine,.25f,true,.55f);
            SetLunarCamera();
            // Exterior chase view is default; V switches to the actual seated helm and its live sensor screen.
            GetComponent<FreeRoamSession>()?.Notify("Carrier helm engaged. V: seated bridge view · I: leave helm.");
            return true;
        }

        bool TickCarrierPilot(Keyboard keys,Gamepad pad,bool controls)
        {
            if(!carrierPiloting)return false;
            if(!controls)return false;
            if(keys?.vKey.wasPressedThisFrame==true || pad?.rightStickButton.wasPressedThisFrame==true)
                SetCarrierCockpit(!carrierCockpit);
            if(keys?.iKey.wasPressedThisFrame==true || pad?.buttonNorth.wasPressedThisFrame==true)
            {
                ParkCarrierAtHelm();
                return true;
            }
            bool land = keys?.eKey.wasPressedThisFrame == true || pad?.buttonSouth.wasPressedThisFrame == true;
            if (land && !freeInSpace && lunarPhase == LunarPhase.None)
            {
                BeginCarrierLanding();
                return true;
            }
            bool drop = keys?.fKey.wasPressedThisFrame == true || pad?.buttonWest.wasPressedThisFrame == true;
            if (drop && (!freeInSpace || lunarPhase!=LunarPhase.None))
            {
                GetComponent<FreeRoamSession>()?.Notify("Land the carrier at the spaceport before disembarking.");
                return true;
            }
            return false;
        }

        void ParkCarrierAtHelm()
        {
            SetCarrierCockpit(false);
            ReleaseEarthCockpitControls();
            carrierPiloting=false;
            if(player&&player.PickupSeat==commandDeck.PilotSeat)player.LeavePickupSeat(shipHelm.position);
            SetFreeFlightAudio(null);
            SetShipWalkView(true);
        }

        void SetCarrierCockpit(bool enabled)
        {
            if(enabled==carrierCockpit)return;
            if(enabled)
            {
                if(!commandDeck||!commandDeck.FlightScreen||!player||!cinema)return;
                bridgeVideo=new RenderTexture(1024,576,16,RenderTextureFormat.DefaultHDR){name="Carrier live forward sensor"};bridgeVideo.Create();
                var feed=new GameObject("Live carrier sensor camera");feed.transform.SetParent(freeJet,false);bridgeFeed=feed.AddComponent<Camera>();bridgeFeed.CopyFrom(cinema);
                bridgeFeed.targetTexture=bridgeVideo;bridgeFeed.depth=-100;bridgeFeed.enabled=true;
                previousFlightDisplay=commandDeck.FlightScreen.sharedMaterial;
                flightDisplay=new Material(Shader.Find("Universal Render Pipeline/Unlit")){name="Live carrier flight video"};flightDisplay.SetTexture("_BaseMap",bridgeVideo);
                commandDeck.FlightScreen.sharedMaterial=flightDisplay;
                if(player.TryGetComponent<PlayerWeaponsManager>(out var weapons)){helmWeaponCamera=weapons.WeaponCamera;helmWeaponCameraEnabled=helmWeaponCamera&&helmWeaponCamera.enabled;if(helmWeaponCamera)helmWeaponCamera.enabled=false;}
                cinema.enabled=false;
                player.PlayerCamera.enabled=true;
                player.PlayerCamera.clearFlags=CameraClearFlags.Skybox;
                player.PlayerCamera.farClipPlane=400;
                carrierCockpit=true;
            }
            else
            {
                carrierCockpit=false;
                if(helmWeaponCamera)helmWeaponCamera.enabled=helmWeaponCameraEnabled;helmWeaponCamera=null;
                if(player&&player.PlayerCamera)player.PlayerCamera.enabled=false;
                if(cinema)cinema.enabled=true;
                if(commandDeck&&commandDeck.FlightScreen)commandDeck.FlightScreen.sharedMaterial=previousFlightDisplay;
                if(bridgeFeed){bridgeFeed.enabled=false;Destroy(bridgeFeed.gameObject);} bridgeFeed=null;
                if(bridgeVideo){bridgeVideo.Release();Destroy(bridgeVideo);} bridgeVideo=null;
                if(flightDisplay)Destroy(flightDisplay);flightDisplay=null;previousFlightDisplay=null;
            }
        }

        void RefreshCarrierSensor()
        {
            if(carrierPiloting&&commandDeck&&freeJet)commandDeck.UpdateFlightTelemetry(freeJetSpeed,freeJet.position.y-freeJetOrigin.y,freeInSpace&&lunarPhase==LunarPhase.None);
            if(!carrierCockpit||!bridgeFeed||!freeJet||!cinema)return;
            bridgeFeed.cullingMask=cinema.cullingMask;bridgeFeed.clearFlags=cinema.clearFlags;bridgeFeed.backgroundColor=cinema.backgroundColor;bridgeFeed.farClipPlane=cinema.farClipPlane;
            bridgeFeed.transform.SetPositionAndRotation(freeJet.position+freeJet.forward*25f+freeJet.up*4f,freeJet.rotation);
        }

        void ReleaseCarrierPilot()
        {
            if(!pilotedHull&&!carrierPiloting)return;
            ReleaseCarrierLanding();
            SetCarrierCockpit(false);
            carrierPiloting=false;
            if(player&&commandDeck&&player.PickupSeat==commandDeck.PilotSeat)player.LeavePickupSeat(shipHelm.position);
            if(pilotedHull){pilotedHull.gameObject.SetActive(false);Destroy(pilotedHull.gameObject);pilotedHull=null;}
            if(shuttleRenderers!=null)for(int i=0;i<shuttleRenderers.Length;i++)if(shuttleRenderers[i])shuttleRenderers[i].enabled=shuttleRendererStates[i];
            shuttleRenderers=null;shuttleRendererStates=null;
            if(travelCarrier&&freeInSpace&&freeJet&&lunarPhase==LunarPhase.None)
            {
                Vector3 shipPosition=freeJet.position;
                travelCarrier.SetPositionAndRotation(shipPosition,freeJet.rotation);
                freeJet.position=shipPosition+freeJet.forward*175f;
                travelCarrier.gameObject.SetActive(true);
                carrierHullGuard=travelCarrier;
            }
            else if(travelCarrier){travelCarrier.gameObject.SetActive(true);carrierHullGuard=travelCarrier;}
        }
    }
}
