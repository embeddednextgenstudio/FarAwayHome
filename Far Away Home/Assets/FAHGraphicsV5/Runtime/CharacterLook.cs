using UnityEngine;
using System.Collections.Generic;

namespace FAH.GraphicsV5
{
 // Opt-in on character roots only. Handles renderers created or replaced after spawn.
 [DisallowMultipleComponent]
 public sealed class CharacterLook : MonoBehaviour
 {
  [SerializeField] Material referenceLook;
  [SerializeField] float refreshSeconds=2f;
  readonly Dictionary<Material,Material> copies=new Dictionary<Material,Material>();
  readonly Dictionary<Material,Material> originals=new Dictionary<Material,Material>();
  float next;
  public void Configure(Material reference) { referenceLook=reference; }
  void OnEnable() { next=0; }
  void LateUpdate()
  {
   if(Time.unscaledTime<next) return;
   next=Time.unscaledTime+Mathf.Max(0.5f,refreshSeconds);
   Refresh();
  }
  void Refresh()
  {
   if(!referenceLook || !referenceLook.shader || referenceLook.shader.name!="FAH/Anime V5/Opaque") return;
   foreach(var renderer in GetComponentsInChildren<SkinnedMeshRenderer>(true))
   {
    var mats=renderer.sharedMaterials;
    bool changed=false;
    for(int i=0;i<mats.Length;i++)
    {
     var src=mats[i];
     if(!src || !src.shader || src.shader.name!="Universal Render Pipeline/Lit" ||
        src.GetFloat("_Surface")!=0 || src.GetFloat("_AlphaClip")!=0 || src.renderQueue>2500) continue;
     if(!copies.TryGetValue(src,out var dst) || !dst)
     {
      dst=new Material(referenceLook);
      dst.name=src.name+" (FAH V5.1 runtime)";
      dst.SetTexture("_BaseMap",src.GetTexture("_BaseMap"));
      dst.SetTextureScale("_BaseMap",src.GetTextureScale("_BaseMap"));
      dst.SetTextureOffset("_BaseMap",src.GetTextureOffset("_BaseMap"));
      dst.SetColor("_BaseColor",src.GetColor("_BaseColor"));
      copies[src]=dst; originals[dst]=src;
     }
     else
     {
      dst.SetTexture("_BaseMap",src.GetTexture("_BaseMap"));
      dst.SetTextureScale("_BaseMap",src.GetTextureScale("_BaseMap"));
      dst.SetTextureOffset("_BaseMap",src.GetTextureOffset("_BaseMap"));
      dst.SetColor("_BaseColor",src.GetColor("_BaseColor"));
     }
     mats[i]=dst; changed=true;
    }
    if(changed) renderer.sharedMaterials=mats;
   }
  }
  void OnDisable()
  {
   foreach(var renderer in GetComponentsInChildren<SkinnedMeshRenderer>(true))
   {
    var mats=renderer.sharedMaterials; bool changed=false;
    for(int i=0;i<mats.Length;i++)
     if(mats[i] && originals.TryGetValue(mats[i],out var src)) { mats[i]=src; changed=true; }
    if(changed) renderer.sharedMaterials=mats;
   }
   foreach(var m in copies.Values) if(m) Destroy(m);
   copies.Clear(); originals.Clear();
  }
 }
}
