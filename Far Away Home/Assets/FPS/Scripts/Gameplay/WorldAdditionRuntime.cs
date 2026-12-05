using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using Unity.FPS.Gameplay;
namespace FarAwayHome.Gameplay
{
    // Additive presentation: preserve existing buildings, missions, actors and saved progression.
    public sealed class WorldAdditionRuntime:MonoBehaviour
    {
        sealed class Slot{public string Key,Slug;public Vector3 Point;public Quaternion Rotation;public GameObject Model;public bool Furniture;}
        readonly List<Slot> slots=new();
        readonly Dictionary<string,GameObject> loaded=new();
        readonly Dictionary<string,ResourceRequest> pending=new();
        WorldAdditionCatalog catalog;
        Camera view;
        float next;
        int scans;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]static void Register(){SceneManager.sceneLoaded-=Loaded;SceneManager.sceneLoaded+=Loaded;}
        static void Loaded(Scene scene,LoadSceneMode mode)
        {
            if(scene.name!="Main_Scene"|| FreeRoamSession.ShadowsLaunchRequested || FindAnyObjectByType<WorldAdditionRuntime>())return;
            var catalog=Resources.Load<WorldAdditionCatalog>("WorldAdditions/Catalog");if(!catalog)return;
            var root=new GameObject("World additions · nearby assets");root.AddComponent<WorldAdditionRuntime>().catalog=catalog;root.AddComponent<ClubAssetDressing>();
        }
        void Add(string key,string slug,Vector3 position,Quaternion rotation,bool furniture=false)
        {
            if(slots.Any(s=>s.Key==key)||!catalog.Items.Any(i=>i.Slug==slug))return;
            slots.Add(new Slot{Key=key,Slug=slug,Point=position,Rotation=rotation,Furniture=furniture});
        }
        void Club(string key,Vector3 floor,Quaternion rotation)
        {
            Add(key+" floor","animated-dance-floor-neon-lights",floor+Vector3.up*.025f,rotation);
            Add(key+" disco ball","disco-ball",floor+Vector3.up*3.05f,rotation);
            Add(key+" light sculpture","disco-flux",floor+rotation*new Vector3(0,0,4.6f),rotation);
            Add(key+" service cache","simple-sci-fi-wall-panel",floor+rotation*new Vector3(6,0,-6),rotation);
            Add(key+" noodle kiosk","cyberpunk-noodle-kiosk-environment-prop",floor+rotation*new Vector3(-8,0,-7),rotation);
        }
        void Discover()
        {
            var station = GameObject.Find("FAH Mission 01 - Research Station");
            if (station)
                Add("Homecoming research interiors", "homecoming-station-interiors", station.transform.position, station.transform.rotation);
            var nightclub=GameObject.Find("FAH_NeonDisco_Building");if(nightclub)Club("Colony nightclub",nightclub.transform.position,nightclub.transform.rotation);
            var terminal=FindAnyObjectByType<FieldTerminal>();
            if(terminal&&terminal.Locations!=null)
            {var location=terminal.Locations.FirstOrDefault(l=>l.Point&&!string.IsNullOrEmpty(l.Name)&&l.Name.IndexOf("Glass Meridian Nightclub",StringComparison.OrdinalIgnoreCase)>=0);if(location.Point)Club("Meridian nightclub",location.Point.position,location.Point.rotation);}
            var lake=FindAnyObjectByType<LakeWaves>();
            if(lake)
            {
                var p=lake.transform.position;
                Add("Helix resort loungers and changing cabin", "lets-go-to-the-beach-beach-themed-diorama",
                    Ground(p + new Vector3(-115, 0f, -25), p.y), Quaternion.identity);
                Add("Helix phoenix","phoenix-bird",p+new Vector3(-135,9,25),Quaternion.identity);
                Add("Helix cliff","peak-cliff-mountain-rock",p+new Vector3(-185,-.2f,75),Quaternion.Euler(0,15,0));
            }
            foreach(var range in FindObjectsByType<BotTrainingRange>())if(range.Console)
                Add("Range monitor "+range.GetEntityId(),"monitoring-station",Ground(range.Console.position+range.Console.right*2.7f,range.transform.position.y),range.Console.rotation);
            foreach(var range in FindObjectsByType<BotTrainingRange>())if(range.Console)
                Add("Range Earth display "+range.GetEntityId(),"scifi-display-earth",Ground(range.Console.position-range.Console.right*2.7f,range.transform.position.y),range.Console.rotation);
            foreach(var computer in FindObjectsByType<HomeCompanionComputer>())if(computer.ArrivalPoint)
            {
                var arrival=computer.ArrivalPoint;string key="Residence "+computer.GetEntityId();
                Add(key+" Slingshot","2018-polaris-slingshot-grand-touring-le",Ground(arrival.position+arrival.right*8-arrival.forward*5,arrival.position.y),arrival.rotation);
            }
        }
        static Vector3 Ground(Vector3 point,float fallback)
        {
            foreach(var hit in Physics.RaycastAll(point+Vector3.up*3,Vector3.down,6,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore).OrderBy(h=>h.distance))
                if(hit.normal.y>.7f&&Mathf.Abs(hit.point.y-fallback)<.6f&&!hit.collider.GetComponentInParent<Unity.FPS.Game.Actor>()){point.y=hit.point.y+.02f;return point;}
            point.y=fallback;return point;
        }
        void Update()
        {
            if(Time.unscaledTime<next)return;next=Time.unscaledTime+.5f;
            if(!catalog)catalog=Resources.Load<WorldAdditionCatalog>("WorldAdditions/Catalog");if(!catalog)return;
            if(scans++<20)Discover();view=Camera.main;if(!view)return;
            foreach(var pair in pending.Where(p=>p.Value.isDone).ToArray()){loaded[pair.Key]=pair.Value.asset as GameObject;pending.Remove(pair.Key);}
            foreach(var slot in slots)
            {
                float distance=(view.transform.position-slot.Point).sqrMagnitude;bool near=distance<160*160;
                if(distance<220*220&&!slot.Model)
                {
                    var item=catalog.Items.First(i=>i.Slug==slot.Slug);string path=slot.Furniture?item.FurnishingsResource:item.Resource;
                    if(string.IsNullOrEmpty(path))continue;
                    if(!loaded.TryGetValue(path,out var prefab))
                    {
                        if(!pending.TryGetValue(path,out var request)){if(pending.Count==0)pending[path]=Resources.LoadAsync<GameObject>(path);continue;}
                        if(!request.isDone)continue;prefab=request.asset as GameObject;pending.Remove(path);loaded[path]=prefab;
                    }
                    if(!prefab)continue;
                    slot.Model=Instantiate(prefab,slot.Point,slot.Rotation,transform);slot.Model.name=slot.Key;
                    var panel=slot.Model.GetComponent<WorldHackPanel>();if(panel)panel.PersistentId=slot.Key;
                    else if (slot.Slug == "monitoring-station")
                        WorldHackPanel.RegisterDevice(slot.Model, slot.Key, WorldHackTerminal.Device.Computer);
                    slot.Model.SetActive(near);break;
                }
                if(slot.Model&&slot.Model.activeSelf!=near)slot.Model.SetActive(near);
            }
        }
        public int RegisteredPlacements=>slots.Count;
    }
}
