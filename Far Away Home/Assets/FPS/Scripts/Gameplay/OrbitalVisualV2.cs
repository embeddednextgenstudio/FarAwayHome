using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using System.Collections.Generic;
namespace FarAwayHome.Gameplay {
 public sealed class OrbitalVisualV2:MonoBehaviour {
 readonly List<Material> materials=new();VolumeProfile profile;UniversalAdditionalCameraData data;bool oldPost;LayerMask oldMask;
 public void Setup(Camera camera,int layer,Transform station,Transform mine){
 if(camera){data=camera.GetUniversalAdditionalCameraData();oldPost=data.renderPostProcessing;oldMask=data.volumeLayerMask;data.renderPostProcessing=true;data.volumeLayerMask=1<<layer;}
 var volume=gameObject.AddComponent<Volume>();volume.isGlobal=true;volume.priority=100;profile=ScriptableObject.CreateInstance<VolumeProfile>();volume.sharedProfile=profile;
 var bloom=profile.Add<Bloom>(true);bloom.threshold.Override(1.05f);bloom.intensity.Override(.65f);bloom.scatter.Override(.65f);
 var color=profile.Add<ColorAdjustments>(true);color.contrast.Override(12);color.saturation.Override(-8);
 var tone=profile.Add<Tonemapping>(true);tone.mode.Override(TonemappingMode.ACES);
 Dress(station);Dress(mine);
 }
 void Dress(Transform root){if(!root)return;var shader=Shader.Find("Universal Render Pipeline/Lit");if(!shader)return;
 foreach(var r in root.GetComponentsInChildren<MeshRenderer>()){if(r.name.Contains("navigation light"))continue;var src=r.sharedMaterials;for(int i=0;i<src.Length;i++){var old=src[i];if(!old)continue;var m=new Material(shader);materials.Add(m);var tex=old.HasProperty("_BaseMap")?old.GetTexture("_BaseMap"):old.HasProperty("_MainTex")?old.GetTexture("_MainTex"):null;if(tex)m.SetTexture("_BaseMap",tex);m.SetColor("_BaseColor",new Color(.32f,.36f,.40f));m.SetFloat("_Metallic",.48f);m.SetFloat("_Smoothness",.43f);if(old.HasProperty("_BumpMap")&&old.GetTexture("_BumpMap")){m.SetTexture("_BumpMap",old.GetTexture("_BumpMap"));m.EnableKeyword("_NORMALMAP");}src[i]=m;}r.sharedMaterials=src;}
 }
 static void Line(Rect r,Color c){var old=GUI.color;GUI.color=c;GUI.DrawTexture(r,Texture2D.whiteTexture);GUI.color=old;}
 public static void DrawHUD(Transform jet,float speed,float shield,Transform station,Transform mine){
 float w=Screen.width,h=Screen.height;var c=new Color(.32f,.88f,.95f,.85f);var old=GUI.color;GUI.color=c;
 GUI.Label(new Rect(24,h*.65f,180,25),"SHIELDS  "+shield.ToString("0")+"%");GUI.Label(new Rect(w-200,h*.65f,180,25),"VELOCITY  "+speed.ToString("0")+" m/s");
 GUI.color=old;Line(new Rect(24,h*.65f+26,140,4),new Color(.1f,.2f,.25f,.8f));Line(new Rect(24,h*.65f+26,140*Mathf.Clamp01(shield/100),4),c);
 Line(new Rect(w*.5f-22,h*.5f,14,1),c);Line(new Rect(w*.5f+8,h*.5f,14,1),c);Line(new Rect(w*.5f,h*.5f-22,1,14),c);Line(new Rect(w*.5f,h*.5f+8,1,14),c);
 var radar=new Rect(w-164,h-185,140,105);Line(radar,new Color(.02f,.08f,.12f,.72f));Line(new Rect(radar.center.x,radar.y,1,radar.height),c*.5f);Line(new Rect(radar.x,radar.center.y,radar.width,1),c*.5f);
 foreach(var target in new[]{station,mine}){if(!target)continue;var p=jet.InverseTransformDirection(target.position-jet.position);var q=Vector2.ClampMagnitude(new Vector2(p.x,p.z)/850f,1);Line(new Rect(radar.center.x+q.x*60-3,radar.center.y-q.y*44-3,6,6),target==mine?new Color(1,.65f,.2f):c);}
 GUI.Label(new Rect(radar.x,radar.y-22,140,22),"ORBITAL RADAR");
 }
 void OnDestroy(){if(data){data.renderPostProcessing=oldPost;data.volumeLayerMask=oldMask;}if(profile)Destroy(profile);foreach(var m in materials)if(m)Destroy(m);}
 }
}
