using System.Collections.Generic;
using UnityEngine;
namespace FarAwayHome.Gameplay
{
    // One mesh per effect, fixed geometry, no per-frame particle simulation.
    internal sealed class FAHWeatherCards
    {
        readonly GameObject root;
        readonly Material fog, rain, snow;
        readonly Mesh fogMesh, rainMesh, snowMesh;
        readonly MeshRenderer fogRenderer, rainRenderer, snowRenderer;
        readonly List<Light> localLights=new();
        readonly List<MeshRenderer> lightCards=new();
        readonly List<Material> lightMaterials=new();
        readonly Light[] mistSources=new Light[8];
        readonly float[] mistBlend=new float[8];
        Mesh localMistMesh;
        float nextLightScan;
        public bool Valid => root && fog && rain && snow;
        public FAHWeatherCards(Transform owner)
        {
            var shader=Resources.Load<Shader>("FAHWeatherCards");
            if(!shader || !shader.isSupported)return;
            root=new GameObject("FAH deterministic weather cards");
            root.transform.SetParent(owner,false);
            fog=new Material(shader); rain=new Material(shader); snow=new Material(shader);
            rain.SetVector("_Motion",new Vector4(2,17,0,1));
            snow.SetVector("_Motion",new Vector4(.6f,2,1,1));
            fogMesh=BuildFog(); rainMesh=BuildPrecipitation(false); snowMesh=BuildPrecipitation(true);
            fogRenderer=Attach("20 fog cards",fogMesh,fog);
            rainRenderer=Attach("Batched rain",rainMesh,rain);
            snowRenderer=Attach("Batched snow",snowMesh,snow);
            localMistMesh=BuildLocalMist();
            root.SetActive(false);
        }
        MeshRenderer Attach(string name,Mesh mesh,Material material)
        {
            var go=new GameObject(name);go.transform.SetParent(root.transform,false);
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var r=go.AddComponent<MeshRenderer>();r.sharedMaterial=material;
            r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows=false; r.lightProbeUsage=UnityEngine.Rendering.LightProbeUsage.Off;
            return r;
        }
        static Mesh BuildFog()
        {
            var v=new List<Vector3>();var c=new List<Color>();var t=new List<int>();
            for(int i=0;i<20;i++)
            {
                float angle=i*2.399963f;
                var center=new Vector3(Mathf.Cos(angle)*(5+i%5*3),-2+(i%3)*1.5f,Mathf.Sin(angle)*(5+i%5*3));
                var right=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*8;
                int start=v.Count;v.Add(center);c.Add(new Color(1,1,1,.16f));
                for(int j=0;j<12;j++)
                {
                    float a=j*Mathf.PI/6;
                    v.Add(center+right*Mathf.Cos(a)+Vector3.up*3.5f*Mathf.Sin(a));
                    c.Add(new Color(1,1,1,0));
                    t.Add(start);t.Add(start+1+j);t.Add(start+1+(j+1)%12);
                }
            }
            var m=new Mesh{name="20 vertex fog cards"};m.SetVertices(v);m.SetColors(c);m.SetTriangles(t,0);m.RecalculateBounds();return m;
        }
        static Mesh BuildLocalMist()
        {
            var v=new List<Vector3>();var c=new List<Color>();var t=new List<int>();
            for(int axis=0;axis<3;axis++)
            {
                var right=Quaternion.Euler(0,axis*60,0)*Vector3.right;
                int start=v.Count;v.Add(Vector3.zero);c.Add(new Color(1,1,1,.22f));
                for(int j=0;j<16;j++)
                {
                    float a=j*Mathf.PI/8;
                    v.Add(right*Mathf.Cos(a)+Vector3.up*Mathf.Sin(a));
                    c.Add(new Color(1,1,1,0));
                    t.Add(start);t.Add(start+1+j);t.Add(start+1+(j+1)%16);
                }
            }
            var m=new Mesh{name="Local vertex mist"};m.SetVertices(v);m.SetColors(c);m.SetTriangles(t,0);m.RecalculateBounds();return m;
        }
        void UpdateLocalMist(Transform target,float amount,float rainAmount)
        {
            if(Time.time>=nextLightScan)
            {
                nextLightScan=Time.time+3f;
                localLights.Clear();
                foreach(var light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                    if(light && light.enabled && light.type==LightType.Point && light.range>=3 &&
                        !light.name.Contains("flash") && light.name!="Muzzle light" &&
                        light.name!="Skybreaker light" && light.name!="Kiln light" &&
                        light.name!="Pod impact flare" && light.name!="Earth weapon charging" &&
                        (light.transform.position-target.position).sqrMagnitude<1600)
                        localLights.Add(light);
                localLights.Sort((a,b)=>(a.transform.position-target.position).sqrMagnitude.CompareTo((b.transform.position-target.position).sqrMagnitude));
            }
            int count=Mathf.Min(mistSources.Length,localLights.Count);
            while(lightCards.Count<count)
            {
                var material=new Material(fog);lightMaterials.Add(material);
                lightCards.Add(Attach("Local illuminated mist",localMistMesh,material));
            }
            for(int i=0;i<lightCards.Count;i++)
            {
                var card=lightCards[i];
                var light=mistSources[i];
                int sourceIndex=light?localLights.IndexOf(light):-1;
                bool keep=sourceIndex>=0 && sourceIndex<count && light.isActiveAndEnabled;
                mistBlend[i]=Mathf.MoveTowards(mistBlend[i],keep?1f:0f,Time.deltaTime*2.5f);
                if(!keep && mistBlend[i]<=0f)
                {
                    light=null;
                    for(int j=0;j<count;j++)
                    {
                        var candidate=localLights[j];
                        if(!candidate||!candidate.isActiveAndEnabled||System.Array.IndexOf(mistSources,candidate)>=0)continue;
                        light=candidate;
                        break;
                    }
                    mistSources[i]=light;
                }
                card.enabled=light && mistBlend[i]>0f && amount>.01f;
                if(!card.enabled)continue;
                bool campfire=light.name.ToLowerInvariant().Contains("campfire");
                float radius=Mathf.Clamp(light.range*.55f,1.5f,6f);
                card.transform.position=light.transform.position+Vector3.up*(campfire?.6f:0);
                card.transform.rotation=Quaternion.identity;
                card.transform.localScale=campfire?new Vector3(radius*.55f,radius*.8f,radius*.55f):Vector3.one*radius;
                Color tint=Color.Lerp(light.color,Color.white,campfire?.55f:.12f);
                tint.a=mistBlend[i]*amount*Mathf.Clamp01(light.intensity*.5f)*(campfire?Mathf.Lerp(.3f,.9f,rainAmount):.65f);
                tint.a*=Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(radius*.7f,radius*1.6f,
                    Vector3.Distance(target.position,light.transform.position)));
                lightMaterials[i].SetColor("_Tint",tint);
            }
        }
        static float Seq(int i,float k)=>Mathf.Repeat((i+1)*k,1);
        static Mesh BuildPrecipitation(bool flakes)
        {
            int count=flakes?480:1000;
            var v=new List<Vector3>();var c=new List<Color>();var uv=new List<Vector2>();var corners=new List<Vector2>();var t=new List<int>();
            for(int i=0;i<count;i++)
            {
                var p=new Vector3(Seq(i,.6180339f)*36-18,Seq(i,.41421356f)*24-12,Seq(i,.7320508f)*36-18);
                float size=flakes?Mathf.Lerp(.022f,.041f,Seq(i,.381966f)):1f;
                float w=flakes?size:.012f,h=flakes?size:.24f;
                for(int axis=0;axis<2;axis++)
                {
                    var right=(axis==0?Vector3.right:Vector3.forward)*w;
                    var up=Vector3.up*h+(flakes?Vector3.zero:Vector3.right*.025f);
                    int n=v.Count;
                    v.Add(p-right-up);v.Add(p+right-up);v.Add(p+right+up);v.Add(p-right+up);
                    for(int j=0;j<4;j++){uv.Add(new Vector2(p.x,p.y));c.Add(new Color((p.z+18)/36,1,1,flakes?.65f:.36f));}
                    corners.Add(new Vector2(-1,-1));corners.Add(new Vector2(1,-1));corners.Add(new Vector2(1,1));corners.Add(new Vector2(-1,1));
                    t.Add(n);t.Add(n+1);t.Add(n+2);t.Add(n);t.Add(n+2);t.Add(n+3);
                }
            }
            var m=new Mesh{name=flakes?"Deterministic snow":"Deterministic rain"};
            m.SetVertices(v);m.SetColors(c);m.SetUVs(0,uv);m.SetUVs(1,corners);m.SetTriangles(t,0);m.bounds=new Bounds(Vector3.zero,new Vector3(40,28,40));return m;
        }
        public void Update(Transform target,float rainAmount,float snowAmount,float dustAmount=0)
        {
            if(!Valid)return;
            float amount=Mathf.Max(dustAmount,Mathf.Max(rainAmount,snowAmount));
            root.SetActive(target && amount>.005f);
            if(!root.activeSelf)return;
            root.transform.position=target.position+Vector3.up*3;
            root.transform.rotation=Quaternion.identity;
            fogRenderer.enabled=amount>.005f;rainRenderer.enabled=rainAmount>.005f;snowRenderer.enabled=snowAmount>.005f;
            Color tint=Color.Lerp(RenderSettings.fogColor,new Color(.65f,.73f,.8f),.35f);
            if(dustAmount>0)tint=RenderSettings.fogColor;
            tint.a=amount;fog.SetColor("_Tint",tint);
            UpdateLocalMist(target,amount,rainAmount);
            rain.SetColor("_Tint",new Color(.72f,.8f,.86f,rainAmount));
            snow.SetColor("_Tint",new Color(.9f,.95f,1,snowAmount));
        }
        public void Dispose()
        {
            if(root){root.SetActive(false);Object.Destroy(root);}
            foreach(var m in new[]{fog,rain,snow})if(m)Object.Destroy(m);
            foreach(var m in lightMaterials)if(m)Object.Destroy(m);
            if(localMistMesh)Object.Destroy(localMistMesh);
            foreach(var m in new[]{fogMesh,rainMesh,snowMesh})if(m)Object.Destroy(m);
        }
    }
}
