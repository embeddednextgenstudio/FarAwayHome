using UnityEngine;
namespace FAH.Racing
{
 public sealed partial class HyperRace
 {
  GameObject cockpitRoot;
  TextMesh cockpitSpeed,cockpitLap;
  Material cockpitMetal,cockpitBlue,cockpitScreen;
  void UpdateCockpit(Racer pilot)
  {
   if(!raceCamera)return;
   if(!cockpitRoot && cockpit)
   {
    var shader=Shader.Find("Universal Render Pipeline/Lit");if(!shader)return;
    if(!cockpitMetal){cockpitMetal=Mat(shader,new Color(.045f,.055f,.065f));cockpitMetal.SetFloat("_Metallic",.7f);cockpitMetal.SetFloat("_Smoothness",.65f);cockpitBlue=Glow(shader,new Color(.06f,.55f,.85f));cockpitScreen=Mat(shader,new Color(.025f,.09f,.12f));}
    cockpitRoot=new GameObject("Onboard cockpit");cockpitRoot.transform.SetParent(raceCamera.transform,false);
    raceCamera.nearClipPlane=.04f;
    void Part(string n,Vector3 p,Vector3 size,Quaternion q,Material m)
    {
     var o=GameObject.CreatePrimitive(PrimitiveType.Cube);o.name=n;o.transform.SetParent(cockpitRoot.transform,false);o.transform.localPosition=p;o.transform.localRotation=q;o.transform.localScale=size;o.GetComponent<Renderer>().sharedMaterial=m;o.GetComponent<Collider>().enabled=false;Destroy(o.GetComponent<Collider>());
    }
    Part("Dashboard",new Vector3(0,-.61f,1.05f),new Vector3(2.4f,.42f,.35f),Quaternion.identity,cockpitMetal);
    for(int i=0;i<24;i++)
    {
     float a=Mathf.PI*i/24,b=Mathf.PI*(i+1)/24;
     Vector3 p=new Vector3(Mathf.Cos(a)*1.13f,Mathf.Sin(a)*.95f-.15f,1.05f),q=new Vector3(Mathf.Cos(b)*1.13f,Mathf.Sin(b)*.95f-.15f,1.05f);
     Part("Canopy frame",(p+q)*.5f,new Vector3(.085f,.085f,Vector3.Distance(p,q)+.02f),Quaternion.LookRotation(q-p),cockpitMetal);
    }
    foreach(int side in new[]{-1,1})
    {
     Part("Side console",new Vector3(side*.82f,-.43f,.85f),new Vector3(.43f,.16f,.48f),Quaternion.Euler(12,0,side*12),cockpitMetal);
     Part("Console accent",new Vector3(side*.82f,-.34f,.78f),new Vector3(.3f,.025f,.26f),Quaternion.identity,cockpitBlue);
    }
    Part("Telemetry panel",new Vector3(0,-.38f, .86f),new Vector3(.67f,.27f,.045f),Quaternion.identity,cockpitScreen);
    TextMesh Display(string n,Vector3 p,float size)
    {
     var t=new GameObject(n).AddComponent<TextMesh>();t.transform.SetParent(cockpitRoot.transform,false);t.transform.localPosition=p;t.anchor=TextAnchor.MiddleCenter;t.alignment=TextAlignment.Center;t.fontSize=64;t.characterSize=size;t.color=new Color(.55f,.95f,1);return t;
    }
    cockpitSpeed=Display("Speed",new Vector3(0,-.34f,.83f),.0028f);
    cockpitLap=Display("Lap and boost",new Vector3(0,-.43f,.83f),.0015f);
   }
   if(cockpitRoot)cockpitRoot.SetActive(cockpit);
   if(cockpit && cockpitSpeed){cockpitSpeed.text=$"{pilot.speed*3.6f:000} KM/H";cockpitLap.text=$"LAP {Mathf.Min(Laps,pilot.gates/Gates+1)}/{Laps}   BOOST {pilot.energy*100:00}%";}
  }
 }
}
