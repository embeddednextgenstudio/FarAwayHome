using UnityEngine;
namespace FarAwayHome.Gameplay {
 public sealed class OrbitalDustVisual:MonoBehaviour {
 Material material;Texture2D texture;
 public void Build(Vector3 center){
 var shader=Shader.Find("Universal Render Pipeline/Particles/Unlit");if(!shader)return;
 texture=new Texture2D(128,128,TextureFormat.RGBA32,false);
 for(int y=0;y<128;y++)for(int x=0;x<128;x++){float u=(x-63.5f)/63.5f,v=(y-63.5f)/63.5f;float edge=Mathf.Clamp01(1-u*u-v*v);float noise=Mathf.PerlinNoise(x*.035f,y*.035f)*.7f+Mathf.PerlinNoise(x*.09f,y*.09f)*.3f;texture.SetPixel(x,y,new Color(.22f,.53f,.72f,edge*edge*noise*.035f));}texture.Apply();
 material=new Material(shader);material.SetTexture("_BaseMap",texture);material.SetFloat("_Surface",1);material.SetFloat("_SrcBlend",(float)UnityEngine.Rendering.BlendMode.SrcAlpha);material.SetFloat("_DstBlend",(float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);material.SetFloat("_ZWrite",0);material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");material.renderQueue=3000;
 var o=new GameObject("Khepri dust banks");o.transform.SetParent(transform,false);o.transform.localPosition=center;var ps=o.AddComponent<ParticleSystem>();ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);var main=ps.main;main.loop=false;main.startLifetime=100000;main.startSpeed=0;main.startSize=new ParticleSystem.MinMaxCurve(90,240);main.maxParticles=40;main.simulationSpace=ParticleSystemSimulationSpace.Local;var emission=ps.emission;emission.enabled=false;var shape=ps.shape;shape.enabled=false;var renderer=ps.GetComponent<ParticleSystemRenderer>();renderer.sharedMaterial=material;renderer.renderMode=ParticleSystemRenderMode.Billboard;renderer.sortMode=ParticleSystemSortMode.Distance;ps.Play();var rng=new System.Random(87);for(int i=0;i<24;i++){var e=new ParticleSystem.EmitParams{position=new Vector3((float)(rng.NextDouble()-.5)*600,(float)(rng.NextDouble()-.5)*280,(float)(rng.NextDouble()-.5)*420),startSize=90+(float)rng.NextDouble()*150,startLifetime=100000};ps.Emit(e,1);}
 }
 void OnDestroy(){if(material)Destroy(material);if(texture)Destroy(texture);}
 }
}
