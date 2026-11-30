using UnityEngine;
using System.Collections.Generic;
namespace FarAwayHome.Gameplay {
 public static class OrbitalBackdrop {
 public static void AddAtmosphere(Transform planet,List<Object> assets){
 var shader=Shader.Find("FarAwayHome/OrbitalAtmosphere");if(!shader)return;
 var rs=planet.GetComponentsInChildren<Renderer>();if(rs.Length==0)return;Bounds b=rs[0].bounds;foreach(var r in rs)b.Encapsulate(r.bounds);
 var o=GameObject.CreatePrimitive(PrimitiveType.Sphere);o.name="Mars atmospheric rim";o.transform.position=b.center;o.transform.localScale=b.size*1.025f;o.transform.SetParent(planet,true);Object.Destroy(o.GetComponent<Collider>());
 var m=new Material(shader);m.SetColor("_Tint",new Color(.38f,.65f,1f,.65f));o.GetComponent<Renderer>().sharedMaterial=m;assets.Add(m);
 }
 public static void AddNebula(Transform root,List<Object> assets){
 var shader=Shader.Find("FarAwayHome/OrbitalNebula");if(!shader)return;var m=new Material(shader);assets.Add(m);
 var o=GameObject.CreatePrimitive(PrimitiveType.Sphere);o.name="Distant nebula sky";o.transform.SetParent(root,false);o.transform.localScale=Vector3.one*4400;Object.Destroy(o.GetComponent<Collider>());o.GetComponent<Renderer>().sharedMaterial=m;
 }
 }
}
