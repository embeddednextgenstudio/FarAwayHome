using UnityEngine;
namespace FarAwayHome.Gameplay {
 public sealed class OrbitalTraffic:MonoBehaviour {
  readonly Transform[] ships=new Transform[8]; readonly Vector3[] centers=new Vector3[8]; readonly float[] angles=new float[8]; readonly float[] radii=new float[8];
  public void Build(Transform station,Transform mine,int layer){
   var prefab=Resources.Load<GameObject>("WorldAdditions/invasion-human-fighter");
   if(!prefab)prefab=Resources.Load<GameObject>("WorldAdditions/invasion-artifacts-fighter");
   if(!prefab)return;
   for(int i=0;i<ships.Length;i++){
    var o=Instantiate(prefab,transform,false);o.name=i<4?"Mars civilian flight "+i:"Orbital patrol "+i;
    foreach(var c in o.GetComponentsInChildren<Collider>(true))c.enabled=false;
    foreach(var t in o.GetComponentsInChildren<Transform>(true))t.gameObject.layer=layer;
    ships[i]=o.transform;centers[i]=i<4&&station?station.localPosition:i>=4&&mine?mine.localPosition+Vector3.up*160:Vector3.up*180;
    radii[i]=i<4?230+i*35:210+i*22;angles[i]=i*1.73f;
    Pose(i);o.AddComponent<FreeJetThrusters>().Throttle=.55f;
   }
  }
  void Pose(int i){float a=angles[i],r=radii[i];var p=centers[i]+new Vector3(Mathf.Cos(a)*r,80+i*18+Mathf.Sin(a*2)*35,Mathf.Sin(a)*r);var tangent=new Vector3(-Mathf.Sin(a)*r,70*Mathf.Cos(a*2),Mathf.Cos(a)*r);ships[i].localPosition=p;ships[i].localRotation=Quaternion.LookRotation(tangent)*Quaternion.Euler(0,0,-12);}
  void Update(){for(int i=0;i<ships.Length;i++)if(ships[i]){angles[i]+=Time.deltaTime*(28+i*3)/radii[i];Pose(i);}}
 }
}
