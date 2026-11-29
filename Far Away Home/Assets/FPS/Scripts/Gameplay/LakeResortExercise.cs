using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using Unity.FPS.Gameplay;
namespace FarAwayHome.Gameplay {
public sealed class LakeResortExercise : MonoBehaviour {
 public enum Use { Workout, Relax, Wash }
 public Use Activity;public string Label="Squat circuit";public Transform Partner,ViewPoint;public GameObject Avatar;
 public bool UsePatronSeat;
 MountedVehicleCrew seatedCrew;
 public static bool IsActive {get;private set;}
 PlayerCharacterController player;PlayerInputHandler input;Camera view;Vector3 cameraPosition;Quaternion cameraRotation;GameObject visual,weapons;bool weaponsActive,ownsActivity;float started,next;bool near;GUIStyle style;
 ResortHumanMotion playerMotion,allyMotion;readonly List<Behaviour> disabled=new();readonly List<Collider> disabledColliders=new();CompanionBedSleep ally;Vector3 allyPosition;Quaternion allyRotation;
 void Update(){if(!player&&Time.unscaledTime>=next){next=Time.unscaledTime+1;player=FindAnyObjectByType<PlayerCharacterController>();if(player){input=player.GetComponent<PlayerInputHandler>();view=player.PlayerCamera;}}
 if(!player)return;if(ownsActivity){seatedCrew?.UpdateSeating();if(PhotoMode.CapturesInput)return;if(player.IsDead||Keyboard.current?.escapeKey.wasPressedThisFrame==true||Gamepad.current?.buttonEast.wasPressedThisFrame==true){End();return;}if(Time.timeScale>0&&!PhotoMode.CapturesInput)player.RecoverFromCompanionRest(Time.deltaTime*(Activity==Use.Workout?.3f:1),false);return;}
 near=player.enabled&&!IsActive&&(player.transform.position-transform.position).sqrMagnitude<2.8f*2.8f;
 if(near&&input&&input.CanProcessInput()&&!PhotoMode.CapturesInput&&!LeisureVenue.IsActive&&!PlayerCompanionActivities.IsActive&&
 (Keyboard.current?.eKey.wasPressedThisFrame==true||Gamepad.current?.buttonWest.wasPressedThisFrame==true))Begin();}
 public bool Begin(){if(visual||IsActive||!player||!Avatar||player.IsDead||player.IsSwimming||!player.enabled)return false;
 IsActive=ownsActivity=true;started=Time.time;cameraPosition=view.transform.localPosition;cameraRotation=view.transform.localRotation;player.enabled=false;player.CharacterVelocity=Vector3.zero;PhotoMode.BeginMounted(view,player);
 var manager=player.GetComponent<PlayerWeaponsManager>();weapons=manager&&manager.WeaponCamera?manager.WeaponCamera.gameObject:null;weaponsActive=weapons&&weapons.activeSelf;if(weapons)weapons.SetActive(false);
 if(UsePatronSeat){
 seatedCrew=new MountedVehicleCrew();seatedCrew.Board(Avatar,new VehicleSeatPose{Seat=transform,LeftHand=new Vector3(-.19f,.02f,.31f),RightHand=new Vector3(.16f,.03f,.31f),LeftFoot=new Vector3(-.15f,-.55f,.36f),RightFoot=new Vector3(.15f,-.55f,.38f),Lean=5f},default,transform.position);
 visual=seatedCrew.Driver;if(!visual){End();return false;}ResortHumanMotion.PrepareVisual(visual);
 foreach(var skin in visual.GetComponentsInChildren<SkinnedMeshRenderer>(true))skin.updateWhenOffscreen=true;
 return true;}
 visual=Instantiate(Avatar,transform.position,transform.rotation);visual.name="Resort player activity";HeroCelLighting.Attach(visual);ResortHumanMotion.PrepareVisual(visual);
 playerMotion=visual.AddComponent<ResortHumanMotion>();playerMotion.Seated=Activity==Use.Relax;playerMotion.Exercise=Activity==Use.Workout;
 if(Partner){float distance=18*18;foreach(var candidate in CompanionBedSleep.ActiveResidents){if(!candidate||candidate.VehicleSeated||candidate.IsSeparated||candidate.GetComponent<PoolActorSwimmer>())continue;float d=(candidate.transform.position-player.transform.position).sqrMagnitude;if(d<distance){distance=d;ally=candidate;}}
 if(ally){ally.WakeUp();allyPosition=ally.transform.position;allyRotation=ally.transform.rotation;
 foreach(var b in ally.GetComponents<Behaviour>())if(b.enabled&&(b is NavMeshAgent||b is CompanionBedSleep||b is MainHubFemaleSoldierCompanion||b is MainHubCompanionAnimatorDriver)){disabled.Add(b);b.enabled=false;}
 foreach(var c in ally.GetComponentsInChildren<Collider>())if(c.enabled){disabledColliders.Add(c);c.enabled=false;}
 ally.transform.SetPositionAndRotation(Partner.position,Partner.rotation);allyMotion=ally.gameObject.AddComponent<ResortHumanMotion>();allyMotion.Seated=Activity==Use.Relax;allyMotion.Exercise=Activity==Use.Workout;allyMotion.Phase=.5f;}}
 return true;}
 void LateUpdate(){if(!visual||!view||PhotoMode.CapturesInput)return;seatedCrew?.UpdateSeating();view.transform.SetPositionAndRotation(ViewPoint.position,Quaternion.LookRotation(transform.position+Vector3.up-ViewPoint.position));}
 public void End(){if(!ownsActivity)return;ownsActivity=false;PhotoMode.EndMounted(view);if(playerMotion)playerMotion.Restore();if(allyMotion){allyMotion.Restore();Destroy(allyMotion);}if(ally){ally.transform.SetPositionAndRotation(allyPosition,allyRotation);foreach(var c in disabledColliders)if(c)c.enabled=true;foreach(var b in disabled)if(b){if(b is NavMeshAgent a){if(NavMesh.SamplePosition(allyPosition,out var h,1.5f,a.areaMask)){ally.transform.position=h.position;a.enabled=true;}}else b.enabled=true;}}
 disabled.Clear();disabledColliders.Clear();ally=null;if(seatedCrew!=null){seatedCrew.Exit(transform,transform.position);seatedCrew=null;}else Destroy(visual);visual=null;if(view)view.transform.SetLocalPositionAndRotation(cameraPosition,cameraRotation);if(weapons)weapons.SetActive(weaponsActive);if(player){player.CharacterVelocity=Vector3.zero;player.enabled=true;}IsActive=false;}
 void OnDisable(){End();}
 void OnGUI(){if(FieldTerminal.CapturesInput||PhotoMode.CapturesInput||Time.timeScale<=0||(!near&&!visual))return;style??=new GUIStyle(GUI.skin.box){fontSize=18,alignment=TextAnchor.MiddleCenter};string text=visual?Label+" · "+Mathf.FloorToInt(Time.time-started)+" s · Esc / B finish": "E / X · "+Label+" · nearby ally can join";GUI.Box(new Rect((Screen.width-650)*.5f,Screen.height*.8f,650,38),text,style);}
}
}
