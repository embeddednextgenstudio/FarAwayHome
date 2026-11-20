using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public sealed class WorldDistrictVisibility : MonoBehaviour
{
    public GameObject[] Environments;
    public float DetailDistance=135;
    public float SkylineDistance=580;
    public float LightDistance=48;
    public int MaximumLocalLights=12;
    public BoxCollider[] Interiors;
    sealed class Cell
    {
        public Vector3 Center;
        public bool Skyline;
        public readonly List<Renderer> Renderers=new();
        public bool Hidden;
    }
    sealed class LocalLight
    {
        public Light Light;
        public float Distance;
        public bool InitiallyEnabled;
    }
    readonly List<Cell> cells=new();
    readonly List<LocalLight> lights=new();
    Camera view;
    float next;
    float nextLightScan;
    void OnEnable(){RenderPipelineManager.beginCameraRendering+=BeforeCamera;}
    void BeforeCamera(ScriptableRenderContext context, Camera camera)
    {
        if(!Application.isPlaying)return;
        if(Time.unscaledTime>=nextLightScan){nextLightScan=Time.unscaledTime+3;
            foreach(var lamp in Object.FindObjectsByType<Light>(FindObjectsInactive.Include)){
                if(lamp.type==LightType.Directional||lights.Exists(e=>e.Light==lamp))continue;
                lights.Add(new LocalLight{Light=lamp,InitiallyEnabled=lamp.enabled});
            }
        }
        ApplyLights(camera.transform.position);
    }
    void ApplyLights(Vector3 at)
    {
        nearbyLights.Clear();
        foreach(var entry in lights){
            if(!entry.Light||!entry.InitiallyEnabled)continue;
            entry.Distance=(entry.Light.transform.position-at).sqrMagnitude;
            if(entry.Light.gameObject.activeInHierarchy&&entry.Distance<LightDistance*LightDistance)nearbyLights.Add(entry);
            else entry.Light.enabled=false;
        }
        nearbyLights.Sort((a,b)=>a.Distance.CompareTo(b.Distance));
        for(int i=0;i<nearbyLights.Count;i++)nearbyLights[i].Light.enabled=i<Mathf.Clamp(MaximumLocalLights,1,32);
    }
    readonly List<LocalLight> nearbyLights=new();
    void Start()
    {
        var dictionary=new Dictionary<(Vector3Int,bool),Cell>();
        var seen=new HashSet<Renderer>();
        foreach(var root in Environments)
        {
            if(!root)continue;
            foreach(var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if(!renderer.enabled||!seen.Add(renderer))continue;
                // Cells are fixed in world space: moving vehicles and actors must not
                // inherit visibility from the cell where they started the session.
                if(renderer.GetComponentInParent<Rigidbody>() ||
                    renderer.GetComponentInParent<CharacterController>() ||
                    renderer.GetComponentInParent<UnityEngine.AI.NavMeshAgent>() ||
                    renderer.GetComponentInParent<Animator>())continue;
                if(renderer.bounds.size.x>64||renderer.bounds.size.z>64)continue;
                bool skyline=renderer.bounds.size.y>12 ||
                    renderer.name=="Batched facade detail" ||
                    renderer.transform.parent&&renderer.transform.parent.name=="Batched facade";
                var coord=Vector3Int.FloorToInt(renderer.bounds.center/32f);
                if(!dictionary.TryGetValue((coord,skyline),out var cell))
                {
                    cell=new Cell{Center=((Vector3)coord+Vector3.one*.5f)*32,Skyline=skyline};
                    dictionary[(coord,skyline)]=cell;cells.Add(cell);
                }
                cell.Renderers.Add(renderer);
            }
            foreach(var lamp in root.GetComponentsInChildren<Light>(true))
                if(lamp.type!=LightType.Directional)
                    lights.Add(new LocalLight{Light=lamp,InitiallyEnabled=lamp.enabled});
        }
    }
    void Update()
    {
        if(Time.unscaledTime<next)return;
        next=Time.unscaledTime+.45f;
        if(!view||!view.isActiveAndEnabled)view=Camera.main;
        if(!view)return;
        var at=view.transform.position;
        bool inside=false;
        if(Interiors!=null)foreach(var interior in Interiors)if(interior&&interior.bounds.Contains(at)){inside=true;break;}
        foreach(var cell in cells)
        {
            var delta=cell.Center-at;delta.y=0;
            float distance=cell.Skyline?(inside?340:SkylineDistance):(inside?55:DetailDistance);
            bool hidden=delta.sqrMagnitude>(distance+23)*(distance+23);
            if(hidden==cell.Hidden)continue;
            cell.Hidden=hidden;
            foreach(var renderer in cell.Renderers)
                if(renderer)renderer.forceRenderingOff=hidden;
        }
        nearbyLights.Clear();
        foreach(var entry in lights)
        {
            if(!entry.Light||!entry.InitiallyEnabled)continue;
            entry.Distance=(entry.Light.transform.position-at).sqrMagnitude;
            if(entry.Light.gameObject.activeInHierarchy&&entry.Distance<LightDistance*LightDistance)
                nearbyLights.Add(entry);
            else entry.Light.enabled=false;
        }
        nearbyLights.Sort((a,b)=>a.Distance.CompareTo(b.Distance));
        for(int i=0;i<nearbyLights.Count;i++)
            nearbyLights[i].Light.enabled=i<MaximumLocalLights;
    }
    void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering-=BeforeCamera;
        foreach(var cell in cells)foreach(var renderer in cell.Renderers)
            if(renderer)renderer.forceRenderingOff=false;
        foreach(var entry in lights)if(entry.Light)entry.Light.enabled=entry.InitiallyEnabled;
    }
}
