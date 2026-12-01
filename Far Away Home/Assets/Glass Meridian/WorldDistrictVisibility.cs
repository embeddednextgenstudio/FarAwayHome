
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public sealed class WorldDistrictVisibility : MonoBehaviour
{
    public GameObject[] Environments;
    public bool CullStaticGeometry=false;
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
    readonly Dictionary<(Vector3Int,bool),Cell> dictionary=new();
    readonly HashSet<Renderer> seen=new();
    readonly HashSet<Light> knownLights=new();
    readonly List<LocalLight> lights=new();
    Camera view;
    float next;
    float nextLightScan;
    public bool DisableBakedOcclusion=true;
    void OnEnable(){RenderPipelineManager.beginCameraRendering+=BeforeCamera;FarAwayHome.Gameplay.CityFacadeBatches.BatchCreated+=RegisterBatch;}
    void BeforeCamera(ScriptableRenderContext context, Camera camera)
    {
        if(!Application.isPlaying||!camera||camera.targetTexture||camera.name=="WeaponCamera")return;
        if(DisableBakedOcclusion)camera.useOcclusionCulling=false;
        if(camera!=Camera.main)return;
        if(Time.unscaledTime>=nextLightScan){nextLightScan=Time.unscaledTime+3;
            foreach(var lamp in Object.FindObjectsByType<Light>(FindObjectsInactive.Include)){
                if(lamp.type==LightType.Directional||!knownLights.Add(lamp))continue;
                lights.Add(new LocalLight{Light=lamp,InitiallyEnabled=lamp.enabled});
            }
        }
        // Lighting is updated once by the visibility tick, not for every camera.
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
        foreach(var root in Environments)
        {
            if(!root)continue;
            foreach(var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                RegisterRenderer(renderer);
            }
            foreach(var lamp in root.GetComponentsInChildren<Light>(true))
                if(lamp.type!=LightType.Directional&&knownLights.Add(lamp))
                    lights.Add(new LocalLight{Light=lamp,InitiallyEnabled=lamp.enabled});
        }
    }
    void RegisterBatch(MeshRenderer renderer)
    {
        if(Environments==null)return;
        foreach(var root in Environments)if(root&&renderer.transform.IsChildOf(root.transform)){RegisterRenderer(renderer);return;}
    }
    void RegisterRenderer(MeshRenderer renderer)
    {
                if(!renderer.enabled||!seen.Add(renderer))return;
                // Cells are fixed in world space: moving vehicles and actors must not
                // inherit visibility from the cell where they started the session.
                if(renderer.GetComponentInParent<Rigidbody>() ||
                    renderer.GetComponentInParent<CharacterController>() ||
                    renderer.GetComponentInParent<UnityEngine.AI.NavMeshAgent>() ||
                    renderer.GetComponentInParent<Animator>())return;
                if(renderer.bounds.size.x>64||renderer.bounds.size.z>64)return;
                bool buildingShell = renderer.name is "Street facade" or "Rear wall" or "Side wall" or
                    "Entry header" or "Window center" or "Floor slab" or "Service podium roof" or
                    "Crown cap" or "Foundation";
                bool skyline=buildingShell || renderer.bounds.size.y>12 || IsArchitecture(renderer.transform) || IsOpaqueStructure(renderer) ||
                    IsBuildingEnvelope(renderer) ||
                    renderer.name=="Batched facade detail" ||
                    renderer.transform.parent&&renderer.transform.parent.name=="Batched facade";
                var coord=Vector3Int.FloorToInt(renderer.bounds.center/32f);
                if(!dictionary.TryGetValue((coord,skyline),out var cell))
                {
                    cell=new Cell{Center=((Vector3)coord+Vector3.one*.5f)*32,Skyline=skyline};
                    dictionary[(coord,skyline)]=cell;cells.Add(cell);
                }
                cell.Renderers.Add(renderer);
                renderer.forceRenderingOff=CullStaticGeometry && cell.Hidden;
    }
    // Conservative classification: opaque city geometry must not disappear
    // while decorative facade overlays remain visible.
    static bool IsOpaqueStructure(MeshRenderer renderer)
    {
        var b=renderer.bounds.size;
        if(Mathf.Max(b.x,b.y,b.z)<2f)return false;
        foreach(var material in renderer.sharedMaterials)
            if(material && material.renderQueue<=2500)return true;
        return false;
    }
    static bool IsArchitecture(Transform t)
    {
        for(;t;t=t.parent)
        {
            string n=t.name;
            if(n=="FAH_SciFi_ArchitectureV2" || n=="FAH_Procedural_Skyscraper_District" ||
                n=="North Facade" || n=="South Facade" || n=="East Facade" || n=="West Facade")
                return true;
        }
        return false;
    }
    static bool IsBuildingEnvelope(Renderer renderer)
    {
        string n=renderer.name.ToLowerInvariant();
        return n.Contains("facade") || n.Contains("façade") || n.Contains("cladding") ||
            n.Contains("curtainwall") || n.Contains("curtain wall") || n.Contains("exterior") ||
            n.Contains("glazing") || n.Contains("building shell") || n.Contains("wall panel");
    }
    void Update()
    {
        if(Time.unscaledTime<next)return;
        next=Time.unscaledTime+.45f;
        view=Camera.main;
        if(!view || !view.isActiveAndEnabled)
            foreach(var camera in Camera.allCameras)if(camera && camera.isActiveAndEnabled && !camera.targetTexture && camera.name!="WeaponCamera" && (!view || !view.isActiveAndEnabled || camera.depth>view.depth))view=camera;
        if(!view)return;
        if(DisableBakedOcclusion)view.useOcclusionCulling=false;
        var at=view.transform.position;
        bool inside=false;
        if(Interiors!=null)foreach(var interior in Interiors)if(interior&&interior.bounds.Contains(at)){inside=true;break;}
        foreach(var cell in cells)
        {
            var delta=cell.Center-at;delta.y=0;
            float distance=cell.Skyline?Mathf.Max(SkylineDistance,view.farClipPlane):(inside?55:DetailDistance);
            bool hidden=CullStaticGeometry && delta.sqrMagnitude>(distance+23)*(distance+23);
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
        FarAwayHome.Gameplay.CityFacadeBatches.BatchCreated-=RegisterBatch;
        foreach(var cell in cells)foreach(var renderer in cell.Renderers)
            if(renderer)renderer.forceRenderingOff=false;
        foreach(var entry in lights)if(entry.Light)entry.Light.enabled=entry.InitiallyEnabled;
    }
}
