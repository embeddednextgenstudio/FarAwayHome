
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
        public float Brightness;
        public float Blend = 1f;
        public bool Selected;
        public float Applied = -1f;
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
    void OnEnable()
    {
        FarAwayHome.Gameplay.LakeResortWorld.TowerLightCreated+=RegisterFixture;
        RenderPipelineManager.beginCameraRendering+=BeforeCamera;
        FarAwayHome.Gameplay.CityFacadeBatches.BatchCreated+=RegisterBatch;
    }

    void RegisterFixture(Light lamp) => TrackLight(lamp,true);

    void TrackLight(Light lamp,bool fadeIn)
    {
        if(!lamp||lamp.type==LightType.Directional||!lamp.enabled||!knownLights.Add(lamp))return;
        var entry=new LocalLight{Light=lamp,InitiallyEnabled=true,Brightness=lamp.intensity};
        if(fadeIn)
        {
            entry.Blend=entry.Applied=0;
            lamp.intensity=0;
            lamp.enabled=false;
        }
        lights.Add(entry);
    }
    void BeforeCamera(ScriptableRenderContext context, Camera camera)
    {
        if(!Application.isPlaying||!camera||camera.targetTexture||camera.name=="WeaponCamera")return;
        if(DisableBakedOcclusion)camera.useOcclusionCulling=false;
        if(camera!=Camera.main)return;
        if(Time.unscaledTime>=nextLightScan){nextLightScan=Time.unscaledTime+3;
            lights.RemoveAll(entry=>!entry.Light);
            knownLights.RemoveWhere(lamp=>!lamp);
            foreach(var lamp in Object.FindObjectsByType<Light>())
                if(lamp.intensity>0)TrackLight(lamp,true);
        }
        // Lighting is updated once by the visibility tick, not for every camera.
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
                TrackLight(lamp,false);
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
        next=Time.unscaledTime+.15f;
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
        SelectLights(at);
    }

    void SelectLights(Vector3 at)
    {
        nearbyLights.Clear();
        foreach(var entry in lights)
        {
            if(!entry.Light||!entry.InitiallyEnabled)continue;
            float distance=Vector3.Distance(entry.Light.transform.position,at);
            // Retain a light until another is appreciably closer.
            entry.Distance=distance-(entry.Selected?5f:0f);
            entry.Selected=false;
            if(entry.Light.gameObject.activeInHierarchy&&entry.Distance<LightDistance&&
                (entry.Brightness>0||entry.Light.intensity>0))
                nearbyLights.Add(entry);
        }
        nearbyLights.Sort((a,b)=>a.Distance.CompareTo(b.Distance));
        for(int i=0;i<nearbyLights.Count;i++)
            nearbyLights[i].Selected=i<MaximumLocalLights;
    }
    void LateUpdate()
    {
        if(!view)return;
        FadeLights(Time.unscaledDeltaTime);
    }

    void FadeLights(float elapsed)
    {
        foreach(var entry in lights)
        {
            var lamp=entry.Light;
            if(!lamp||!entry.InitiallyEnabled)continue;
            if(entry.Applied<0||!Mathf.Approximately(lamp.intensity,entry.Applied))
                entry.Brightness=lamp.intensity;
            float target=entry.Selected?1f:0f;
            entry.Blend=Mathf.MoveTowards(entry.Blend,target,elapsed*1.6f);
            entry.Applied=entry.Brightness*Mathf.SmoothStep(0,1,entry.Blend);
            lamp.intensity=entry.Applied;
            lamp.enabled=entry.Blend>0;
        }
    }
    void OnDisable()
    {
        FarAwayHome.Gameplay.LakeResortWorld.TowerLightCreated-=RegisterFixture;
        RenderPipelineManager.beginCameraRendering-=BeforeCamera;
        FarAwayHome.Gameplay.CityFacadeBatches.BatchCreated-=RegisterBatch;
        foreach(var cell in cells)foreach(var renderer in cell.Renderers)
            if(renderer)renderer.forceRenderingOff=false;
        foreach(var entry in lights)if(entry.Light)
        {
            if(entry.Applied>=0)entry.Light.intensity=entry.Brightness;
            entry.Light.enabled=entry.InitiallyEnabled;
            entry.Applied=-1;
            entry.Blend=1;
        }
    }
}
