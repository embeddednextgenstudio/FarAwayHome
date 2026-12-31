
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
        public float Target;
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
    bool suspended;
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
        if(!lamp || (lamp.name!="Local light" && lamp.name!="Service bank cyan illumination" && lamp.name!="Fitness ceiling light") || lamp.type==LightType.Directional||!lamp.enabled||!knownLights.Add(lamp))return;
        var entry=new LocalLight{Light=lamp,InitiallyEnabled=true,Brightness=lamp.intensity};
        if(fadeIn)
        {
            entry.Blend=entry.Applied=0;
            lamp.intensity=0;
            lamp.enabled=false;
        }
        lights.Add(entry);
        if (suspended) lamp.enabled=false;
    }
    void BeforeCamera(ScriptableRenderContext context, Camera camera)
    {
        if(!Application.isPlaying||!camera||camera.targetTexture||camera.name=="WeaponCamera")return;
        if(DisableBakedOcclusion)camera.useOcclusionCulling=false;
    }

    void DiscoverFixtures()
    {
        if(Time.unscaledTime>=nextLightScan){nextLightScan=Time.unscaledTime+3;
            lights.RemoveAll(entry=>!entry.Light);
            knownLights.RemoveWhere(lamp=>!lamp);
            foreach(var lamp in Object.FindObjectsByType<Light>())
                if(lamp.intensity>0)TrackLight(lamp,false);
        }
        // Lighting is updated once by the visibility tick, not for every camera.
    }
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
                renderer.forceRenderingOff=suspended || (CullStaticGeometry && cell.Hidden);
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
        // Hide only the registered static Mars cells. Keep gameplay roots and physics alive.
        bool away = FarAwayHome.Gameplay.FAHFrameMeter.SuspendMarsDistricts;
        if (away != suspended)
        {
            suspended = away;
            foreach (var cell in cells)
            {
                cell.Hidden = away;
                foreach (var renderer in cell.Renderers)
                    if (renderer) renderer.forceRenderingOff = away;
            }
            foreach (var entry in lights)
                if (entry.Light) entry.Light.enabled = !away && entry.InitiallyEnabled && entry.Blend > 0;
            next = 0;
        }
        if(suspended || Time.unscaledTime<next)return;
        next=Time.unscaledTime+.15f;
        bool combat=FarAwayHome.Gameplay.FAHFrameMeter.CombatVisibility;
        view=FarAwayHome.Gameplay.FAHFrameMeter.MissionCamera;
        if(!view)view=Camera.main;
        if(!view || !view.isActiveAndEnabled)
            foreach(var camera in Camera.allCameras)if(camera && camera.isActiveAndEnabled && !camera.targetTexture && camera.name!="WeaponCamera" && (!view || !view.isActiveAndEnabled || camera.depth>view.depth))view=camera;
        if(!view)return;
        if(DisableBakedOcclusion)view.useOcclusionCulling=false;
        var at=view.transform.position;
        bool inside=false;
        if(Interiors!=null)foreach(var interior in Interiors)if(interior&&interior.bounds.Contains(at)){inside=true;break;}
        foreach(var cell in cells)
        {
            var delta=cell.Center-at;
            if(!combat)delta.y=0;
            float distance=cell.Skyline?Mathf.Max(SkylineDistance,view.farClipPlane):(inside?55:DetailDistance);
            if(combat && !cell.Skyline)distance=Mathf.Min(distance,75f);
            // Keep the skyline, but discard whole cells beyond the view volume in orbit.
            if(combat && cell.Skyline)distance=Mathf.Min(distance,view.farClipPlane*1.75f+64);
            float edge=distance+28+(cell.Hidden?0:12);
            bool hidden=(CullStaticGeometry || combat) && delta.sqrMagnitude>edge*edge;
            if(hidden==cell.Hidden)continue;
            cell.Hidden=hidden;
            foreach(var renderer in cell.Renderers)
                if(renderer)renderer.forceRenderingOff=hidden;
        }
        DiscoverFixtures();
    }

    void SelectLights(Vector3 at)
    {
        float load=0;
        foreach(var entry in lights)
        {
            if(!entry.Light||!entry.InitiallyEnabled)continue;
            float distance=Vector3.Distance(entry.Light.transform.position,at);
            // Fixtures whose influence reaches the viewer stay at full power.
            entry.Distance=Mathf.Max(0,distance-entry.Light.range);
            entry.Target=entry.Light.gameObject.activeInHierarchy
                ? 1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(6,Mathf.Max(10,LightDistance),entry.Distance)) : 0;
            load+=entry.Target;
        }
        // A soft budget avoids the visible swap when two lamps trade rank.
        float pressure=Mathf.Clamp01(1-MaximumLocalLights/Mathf.Max(1f,load));
        foreach(var entry in lights)
            entry.Target*=1-pressure*Mathf.InverseLerp(3,18,entry.Distance);
    }
    void LateUpdate()
    {
        if(suspended || !view)return;
        SelectLights(view.transform.position);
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
            entry.Blend=Mathf.MoveTowards(entry.Blend,entry.Target,Mathf.Min(elapsed,.05f)*2);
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
        suspended=false;
        foreach(var cell in cells)
        {
            cell.Hidden=false;
            foreach(var renderer in cell.Renderers)
                if(renderer)renderer.forceRenderingOff=false;
        }
        foreach(var entry in lights)if(entry.Light)
        {
            if(entry.Applied>=0)entry.Light.intensity=entry.Brightness;
            entry.Light.enabled=entry.InitiallyEnabled;
            entry.Applied=-1;
            entry.Blend=1;
        }
    }
}
