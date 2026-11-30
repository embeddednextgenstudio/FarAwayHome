using UnityEngine;
using UnityEngine.InputSystem;
namespace FarAwayHome.Gameplay {
 public sealed class PlanetaryNavigation:MonoBehaviour {
  int target;float approachTime;bool armed;
  readonly string[] names={"Mars","Phobos","Deimos","Mars Orbital Station","Khepri abandoned mining outpost","Earth"};
  Vector3 MarsCenter=>transform.TransformPoint(new Vector3(0,-650,1150));
  Vector3 Position(int i){if(i==0)return MarsCenter;var t=transform.Find(names[i]);return t?t.position:transform.position;}
  public bool Tick(Transform jet,Keyboard keys,Gamepad pad,float dt){
   if(Time.timeScale<=0||PhotoMode.IsActive)return false;
   if(keys?.nKey.wasPressedThisFrame==true||pad?.dpad.right.wasPressedThisFrame==true){target=(target+1)%names.Length;armed=false;approachTime=0;}
   if(keys?.lKey.wasPressedThisFrame==true||pad?.dpad.up.wasPressedThisFrame==true){armed=!armed;approachTime=0;}
   Vector3 delta=MarsCenter-jet.position;
   bool approach=target==0&&armed&&delta.magnitude<680&&Vector3.Dot(jet.forward,delta.normalized)>.75f;
   approachTime=approach?approachTime+dt:0;
   return approachTime>=1.2f;
  }
  public void Draw(Transform jet){
   Vector3 d=Position(target)-jet.position;var local=jet.InverseTransformDirection(d.normalized);float bearing=Mathf.Atan2(local.x,local.z)*Mathf.Rad2Deg;
   float altitude=Mathf.Max(0,Vector3.Distance(jet.position,MarsCenter)-525);
   string status=target==0?(armed?"ENTRY ARMED · approach Mars nose first":"L / D-pad up: arm entry"):target==5?"Distant destination · jump drive not installed":"Approach waypoint";
   GUI.Box(new Rect(12,155,300,92),names[target]+" · "+d.magnitude.ToString("0")+" m\nBearing "+bearing.ToString("0")+"° · Mars altitude "+altitude.ToString("0")+" m\n"+status+"\nN / D-pad right: next destination");
  }
 }
}
