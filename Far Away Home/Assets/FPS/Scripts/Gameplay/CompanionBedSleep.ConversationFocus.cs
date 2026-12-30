using UnityEngine;
using UnityEngine.InputSystem;
using Unity.FPS.Gameplay;
namespace FarAwayHome.Gameplay {
public sealed partial class CompanionBedSleep {
 static CompanionBedSleep s_MenuOwner;static int menuResolveFrame=-1;
 internal void DismissCommandMenu(){m_MenuOpen=false;DialogueCloseUp.End(this);}
 bool OwnsCommandMenu(){ResolveMenuOwner();return s_MenuOwner==this&&!CompanionDialogue.Current&&Camera.main&&Camera.main.GetComponentInParent<PlayerCharacterController>();}
 static void ResolveMenuOwner(){if(menuResolveFrame==Time.frameCount)return;menuResolveFrame=Time.frameCount;
  bool open=Keyboard.current?.qKey.wasPressedThisFrame==true||!InvasionTacticalCamera.QuickSelect&&Gamepad.current?.dpad.up.wasPressedThisFrame==true;
  if(!open||HomePoolGame.IsAnyActive||LeisureVenue.IsActive||PlayerCompanionActivities.IsActive||CompanionDialogue.Current||PhotoMode.IsActive||DialogueCloseUp.HasInteraction)return;
  if(s_MenuOwner&&s_MenuOwner.m_MenuOpen)return;
  var view=Camera.main;if(!view||!view.GetComponentInParent<PlayerCharacterController>())return;
  CompanionBedSleep best=null;float score=float.MaxValue;
  foreach(var candidate in ActiveResidents){if(!candidate||!candidate.isActiveAndEnabled||candidate.IsSeparated||candidate.VehicleSeated)continue;var delta=candidate.transform.position+Vector3.up*1.45f-view.transform.position;float dist=delta.magnitude;if(dist>8)continue;float angle=Vector3.Angle(view.transform.forward,delta);float rank=dist+angle*.10f;if(rank>=score)continue;score=rank;best=candidate;}
  if(best){if(s_MenuOwner&&s_MenuOwner!=best)s_MenuOwner.DismissCommandMenu();s_MenuOwner=best;best.SelectForCommands();}
 }
}
}
