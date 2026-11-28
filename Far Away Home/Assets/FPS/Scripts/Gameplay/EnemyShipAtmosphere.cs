using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FarAwayHome.Gameplay
{
    public sealed class EnemyShipAtmosphere : MonoBehaviour
    {
        readonly List<Light> lamps = new();
        readonly List<Renderer> lenses = new();
        readonly List<ParticleSystem> vents = new();
        Material steel, amber, vapor;
        Texture2D cloud;
        MaterialPropertyBlock block;
        float nextTick;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            SceneManager.sceneLoaded -= OnScene;
            SceneManager.sceneLoaded += OnScene;
            Attach();
        }
        static void OnScene(Scene scene, LoadSceneMode mode) => Attach();
        static void Attach()
        {
            var ship = GameObject.Find("FAH Giant Spaceship - Generated");
            if (ship && !ship.GetComponent<EnemyShipAtmosphere>())
                ship.AddComponent<EnemyShipAtmosphere>();
        }

        void Start()
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var particles = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (!lit || !particles) return;
            steel = new Material(lit) { color = new Color(.22f,.26f,.29f) };
            steel.SetFloat("_Metallic", .8f);
            steel.SetFloat("_Smoothness", .55f);
            amber = new Material(lit) { color = new Color(.85f,.28f,.045f) };
            amber.EnableKeyword("_EMISSION");
            amber.SetColor("_EmissionColor", new Color(2f,.45f,.04f));
            cloud = new Texture2D(64,64,TextureFormat.RGBA32,false);
            for(int y=0;y<64;y++) for(int x=0;x<64;x++)
            {
                float r = new Vector2((x-31.5f)/31.5f,(y-31.5f)/31.5f).magnitude;
                float a = Mathf.Pow(Mathf.Clamp01(1-r),1.6f) * (.65f+.35f*Mathf.PerlinNoise(x*.13f,y*.13f));
                cloud.SetPixel(x,y,new Color(1,1,1,a));
            }
            cloud.Apply();
            vapor = new Material(particles);
            vapor.SetTexture("_BaseMap",cloud);
            vapor.SetFloat("_Surface",1);
            vapor.SetFloat("_Blend",0);
            vapor.SetInt("_SrcBlend",(int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            vapor.SetInt("_DstBlend",(int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            vapor.SetInt("_ZWrite",0);
            vapor.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            vapor.renderQueue=3000;
            block = new MaterialPropertyBlock();
            if (name == "Earth carrier boarding deck")
            {
                for(int i=0;i<6;i++)
                {
                    float z=27f+i*12f;
                    for(int side=-1;side<=1;side+=2)
                        BuildVent(transform,new Vector3(side*5.25f,3.8f,z),true);
                }
                return;
            }
            foreach(Transform area in transform)
            {
                bool passage=area.name.StartsWith("Passage ");
                bool machinery=area.name=="Engineering" || area.name=="Reactor Core" || area.name=="Cargo Bay" || area.name=="Hangar";
                if(!passage && !machinery) continue;
                bool east=area.name.EndsWith(" East");
                Vector3 p=passage ? (east?new Vector3(0,5.8f,2.4f):new Vector3(2.4f,5.8f,0)) : new Vector3(8,5.8f,-9.8f);
                BuildVent(area,p,false);
            }
        }
        void BuildVent(Transform area,Vector3 p,bool carrier)
        {
                var root=new GameObject("Industrial atmosphere").transform;
                root.SetParent(area,false);
                root.localPosition=p;
                var pipe=Primitive(root,"Pressure pipe",PrimitiveType.Cylinder,Vector3.zero,new Vector3(.38f,1.8f,.38f),steel);
                pipe.localRotation=Quaternion.Euler(0,0,90);
                for(int i=-1;i<=1;i++)
                {
                    var flange=Primitive(root,"Pipe flange",PrimitiveType.Cylinder,new Vector3(i*1.35f,0,0),new Vector3(.54f,.10f,.54f),steel);
                    flange.localRotation=pipe.localRotation;
                }
                Primitive(root,"Vent nozzle",PrimitiveType.Cylinder,new Vector3(0,-.28f,0),new Vector3(.25f,.28f,.25f),steel);
                var lens=Primitive(root,"Warning lens",PrimitiveType.Cube,new Vector3(0,.65f,0),new Vector3(.48f,.18f,.32f),amber);
                lenses.Add(lens.GetComponent<Renderer>());
                var light=lens.gameObject.AddComponent<Light>();
                light.type=LightType.Point; light.color=new Color(1,.35f,.08f);
                light.range=carrier?12:5; light.intensity=0; light.shadows=LightShadows.None;
                lamps.Add(light);
                var emitter=new GameObject("Pressure steam");
                emitter.transform.SetParent(root,false);
                emitter.transform.localPosition=new Vector3(0,-.58f,0);
                emitter.transform.localRotation=Quaternion.Euler(90,0,0);
                var ps=emitter.AddComponent<ParticleSystem>();
                ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                var main=ps.main; main.loop=true; main.startLifetime=new ParticleSystem.MinMaxCurve(1.2f,2.6f);
                main.startSpeed=new ParticleSystem.MinMaxCurve(.5f,1.5f);
                main.startSize=carrier?new ParticleSystem.MinMaxCurve(.65f,1.15f):new ParticleSystem.MinMaxCurve(.22f,.55f);
                main.startColor=new Color(.8f,.87f,.92f,carrier?.72f:.35f);
                main.maxParticles=carrier?80:48; main.simulationSpace=ParticleSystemSimulationSpace.World;
                var emission=ps.emission; emission.rateOverTime=carrier?22:12;
                var shape=ps.shape; shape.shapeType=ParticleSystemShapeType.Cone; shape.angle=17; shape.radius=.08f;
                var size=ps.sizeOverLifetime; size.enabled=true; size.size=new ParticleSystem.MinMaxCurve(1,new AnimationCurve(new Keyframe(0,.4f),new Keyframe(1,2.4f)));
                var color=ps.colorOverLifetime; color.enabled=true;
                var gradient=new Gradient(); gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(1,.15f),new GradientAlphaKey(0,1)});
                color.color=new ParticleSystem.MinMaxGradient(gradient);
                var noise=ps.noise; noise.enabled=true; noise.strength=.22f;
                ps.GetComponent<ParticleSystemRenderer>().sharedMaterial=vapor;
                vents.Add(ps);
        }
        static Transform Primitive(Transform parent,string name,PrimitiveType type,Vector3 pos,Vector3 scale,Material material)
        {
            var obj=GameObject.CreatePrimitive(type); obj.name=name;
            obj.transform.SetParent(parent,false); obj.transform.localPosition=pos; obj.transform.localScale=scale;
            var collider=obj.GetComponent<Collider>(); collider.enabled=false; Destroy(collider);
            obj.GetComponent<Renderer>().sharedMaterial=material;
            return obj.transform;
        }
        void Update()
        {
            if(Time.time<nextTick)return;
            nextTick=Time.time+.12f;
            var cam=Camera.main;
            if(!cam)return;
            for(int i=0;i<lamps.Count;i++)
            {
                bool near=(cam.transform.position-lamps[i].transform.position).sqrMagnitude<625;
                float t=Time.time+i*3.71f;
                float pulse=Mathf.PerlinNoise(i*2.7f,t*2.1f);
                float power=pulse<.25f?.15f:.65f+pulse*.65f;
                lamps[i].enabled=near; lamps[i].intensity=power*(name=="Earth carrier boarding deck"?5f:1f);
                block.SetColor("_EmissionColor",new Color(2,.45f,.04f)*power);
                lenses[i].SetPropertyBlock(block);
                bool steam=near && Mathf.Repeat(t,9f)<5f;
                if(steam && !vents[i].isPlaying)vents[i].Play();
                else if(!steam && vents[i].isEmitting)vents[i].Stop(true,ParticleSystemStopBehavior.StopEmitting);
            }
        }
        void OnDestroy()
        {
            if(steel)Destroy(steel); if(amber)Destroy(amber); if(vapor)Destroy(vapor); if(cloud)Destroy(cloud);
        }
    }
}
