using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Unity.FPS.Gameplay;

namespace FarAwayHome.Gameplay
{
    // Decorative replacement only: the existing ten bedrooms, fixtures, media,
    // phone, lifts and gameplay anchors remain owned by their existing systems.
    public sealed class HomeEnvironmentUpgrade : MonoBehaviour
    {
        public GameObject LoungeFurniture,GrassClump;
        public int FurnishedHomes {get;private set;}
        readonly List<(Transform room,GameObject additions)> homes=new();
        PlayerCharacterController player;
        Material planterMaterial;
        float next;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Register()
        {
            SceneManager.sceneLoaded-=Loaded;SceneManager.sceneLoaded+=Loaded;
            Loaded(SceneManager.GetActiveScene(),LoadSceneMode.Single);
        }
        static void Loaded(Scene scene,LoadSceneMode mode)
        {
            if(scene.name!="Main_Scene"||FindAnyObjectByType<HomeEnvironmentUpgrade>())return;
            var prefab=Resources.Load<GameObject>("HomeEnvironmentUpgrade");
            if(prefab)Instantiate(prefab).name="Home lounge and sheltered planting upgrade";
        }
        void Update()
        {
            if(Time.unscaledTime<next)return;
            next=Time.unscaledTime+1;
            if(!player)player=FindAnyObjectByType<PlayerCharacterController>();
            if(!player)return;
            if(Time.timeSinceLevelLoad<45)
                foreach(var home in FindObjectsByType<CompanionResidenceRooms>())
                {
                    var room=home.transform.Find("Large shared rooms/Shared living room");
                    if(room&&!room.Find("Furnished lounge upgrade"))Build(room);
                }
            foreach(var home in homes)
                if(home.room&&home.additions)
                    home.additions.SetActive((home.room.position-player.transform.position).sqrMagnitude<100*100);
        }
        void Build(Transform room)
        {
            if(!LoungeFurniture)return;
            var group=new GameObject("Furnished lounge upgrade");group.transform.SetParent(room,false);
            var furniture=Instantiate(LoungeFurniture,group.transform,false);
            var renderers=furniture.GetComponentsInChildren<Renderer>();var bounds=renderers[0].bounds;
            foreach(var renderer in renderers)bounds.Encapsulate(renderer.bounds);
            if(renderers.Length>200||bounds.size.y>3.6f){Destroy(group);Debug.LogWarning("Lounge asset rejected: room size or renderer budget exceeded.");return;}
            furniture.transform.localPosition=new Vector3(1,.02f,0);
            foreach(var child in room.GetComponentsInChildren<Transform>())
                if(child.parent==room&&(child.name=="Sofa"||child.name=="Shared table"))child.gameObject.SetActive(false);
            foreach(var collider in furniture.GetComponentsInChildren<BoxCollider>())
                if(collider.name.Contains("sofa_base")&&collider.bounds.size.sqrMagnitude>3)
                {
                    var obstacle=collider.gameObject.AddComponent<NavMeshObstacle>();
                    obstacle.shape=NavMeshObstacleShape.Box;obstacle.center=collider.center;obstacle.size=collider.size;obstacle.carving=true;
                }
            // Small irrigated beds flank the sheltered side of the shared room.
            // No grass blankets the Martian desert, roads or bedroom circulation.
            if(GrassClump)
                for(int i=0;i<3;i++)Planter(group.transform,new Vector3(-3+i*3,0,6.9f),i);
            homes.Add((room,group));FurnishedHomes++;
        }
        void Planter(Transform parent,Vector3 at,int index)
        {
            if(!planterMaterial)
            {planterMaterial=new Material(Shader.Find("Universal Render Pipeline/Lit"));planterMaterial.color=new Color(.12f,.16f,.17f);planterMaterial.SetFloat("_Smoothness",.3f);planterMaterial.enableInstancing=true;}
            var frame=GameObject.CreatePrimitive(PrimitiveType.Cube);frame.name="Irrigated grass planter "+(index+1);frame.transform.SetParent(parent,false);
            frame.transform.localPosition=at+Vector3.up*.12f;frame.transform.localScale=new Vector3(2.2f,.24f,1.2f);frame.GetComponent<Renderer>().sharedMaterial=planterMaterial;
            for(int x=0;x<4;x++)for(int z=0;z<2;z++)
            {
                var grass=Instantiate(GrassClump,parent,false);
                grass.transform.localPosition=at+new Vector3(-.75f+x*.5f,.24f,-.25f+z*.5f);
                grass.transform.localRotation=Quaternion.Euler(0,(index*73+x*41+z*117)%360,0);
            }
        }
        void OnDestroy(){if(planterMaterial)Destroy(planterMaterial);}
    }
}
