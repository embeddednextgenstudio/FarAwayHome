using TMPro;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FarAwayHome.Gameplay
{
    public sealed class OrbitalStationHub : MonoBehaviour
    {
        public const string SiteId = "orbital-relay";
        public static readonly Vector3 Dock = new(-12400f,620f,10500f);
        static OrbitalStationHub instance;
        static OrbitalStationHub mining;
        public static readonly Vector3 MiningDock=Dock+new Vector3(300,0,0);
        bool isMining;
        public static bool IsMining(Vector3 p)=>Mathf.Abs(p.x-MiningDock.x)<105&&Mathf.Abs(p.z-MiningDock.z)<115;
        PlayerCharacterController player;
        Camera stationCamera;
        Skybox cameraSky;
        Material originalSky, wall;
        CameraClearFlags originalClear;
        bool createdSky, originalSkyEnabled;
        float nextCheck;
        public Material Deck { get; private set; }
        public Material Trim { get; private set; }
        public Material Galaxy { get; private set; }

        public static bool Contains(Vector3 point) =>
            (Mathf.Abs(point.x-Dock.x)<105f && Mathf.Abs(point.z-Dock.z)<115f)||IsMining(point);

        public static OrbitalStationHub Ensure(bool mine=false)
        {
            if(mine&&mining)return mining;
            if(!mine&&instance)return instance;
            if(SceneManager.GetActiveScene().name!="Main_Scene") return null;
            var shader=Shader.Find("Universal Render Pipeline/Lit");
            var sky=Resources.Load<Material>("WorldAdditions/invasion-galaxy-sky");
            if(!shader || !sky) return null;
            var root=new GameObject(mine?"Abandoned Mining Station":"Orbital Station");
            root.transform.position=mine?MiningDock:Dock;
            var hub=root.AddComponent<OrbitalStationHub>();hub.isMining=mine;
            if(mine)mining=hub;else instance=hub;
            hub.Galaxy=sky;
            hub.Build(shader);
            Physics.SyncTransforms();
            return hub;
        }

        void Build(Shader shader)
        {
            Deck=new Material(shader){name="Orbital station deck",color=new Color(.16f,.22f,.27f)};
            wall=new Material(shader){name="Orbital hull",color=new Color(.065f,.10f,.14f)};
            Trim=new Material(shader){name="Orbital station running lights",color=new Color(.15f,.73f,.95f)};
            Trim.EnableKeyword("_EMISSION");
            Trim.SetColor("_EmissionColor",new Color(.12f,.57f,.75f));

            var airlock=new GameObject("Pressure chamber");
            airlock.transform.SetParent(transform,false);
            airlock.AddComponent<OrbitalAirlock>().Build(Deck,wall);
            Box("Connection to berth",new Vector3(0,-.25f,22f),new Vector3(9f,.5f,12f),Deck);
            Box("Observation concourse",new Vector3(0,-.3f,37f),new Vector3(35f,.6f,24f),Deck);
            Box("Concourse ceiling",new Vector3(0,4.5f,37f),new Vector3(35f,.38f,24f),wall);
            Box("Observation sill",new Vector3(0,.48f,48.9f),new Vector3(35f,.96f,.44f),wall);
            Box("Observation lintel",new Vector3(0,3.95f,48.9f),new Vector3(35f,.6f,.45f),wall);
            var barrier=Box("Observation window collision",new Vector3(0,2.42f,48.86f),new Vector3(35f,3.14f,.10f),wall);
            barrier.GetComponent<Renderer>().enabled=false;
            for(int i=-3;i<=3;i++)
            {
                Box("Window mullion",new Vector3(i*5.6f,2.4f,48.8f),new Vector3(.27f,4.8f,.37f),wall);
                Box("Window sill light",new Vector3(i*5.1f,.86f,48.64f),new Vector3(4.4f,.056f,.065f),Trim,false);
            }
            foreach(float side in new[]{-1f,1f})
            {
                Box("Concourse side hull",new Vector3(side*17.5f,2.3f,37f),new Vector3(.55f,4.6f,24f),wall);
                Box("Berth-side bulkhead",new Vector3(side*11f,2.3f,25.1f),new Vector3(13f,4.6f,.53f),wall);
                Box("Berth corridor rail",new Vector3(side*4.43f,.60f,21f),new Vector3(.18f,1.2f,8f),wall);
                Box("Upper concourse lighting",new Vector3(side*12f,4.25f,37f),new Vector3(.14f,.055f,22f),Trim,false);
                Box("Concourse bench",new Vector3(side*10.6f,.38f,44.5f),new Vector3(4.5f,.76f,1f),Deck);
                Box("Station communications mast",new Vector3(side*22f,10f,37f),new Vector3(1.2f,20f,1.2f),wall,false);
                Box("Mast beacon",new Vector3(side*22f,20.25f,37f),new Vector3(1.45f,.5f,1.45f),Trim,false);
            }
            var sign=new GameObject("Orbital Station identification").AddComponent<TextMeshPro>();
            sign.transform.SetParent(transform,false);
            sign.transform.localPosition=new Vector3(0,3.77f,24.77f);
            sign.rectTransform.sizeDelta=new Vector2(13f,.8f);
            sign.alignment=TextAlignmentOptions.Center;
            sign.fontSize=4f;
            sign.color=new Color(.65f,.93f,1f);
            sign.text=isMining?"KHEPRI MINING OUTPOST · OFFLINE":"ORBITAL STATION";
            if(isMining){
                SonyaRescue.Spawn(transform.position+new Vector3(0,.05f,45));
                for(int i=0;i<5;i++){Box("Ore storage crate",new Vector3(-12, .8f,30+i*3),new Vector3(3,1.6f,2),Deck);Box("Inactive processing machinery",new Vector3(12,1.5f,30+i*3),new Vector3(3,3,2),wall);}
                for(int i=0;i<4;i++){var emergency=new GameObject("Emergency beacon").AddComponent<Light>();emergency.transform.SetParent(transform,false);emergency.transform.localPosition=new Vector3(i%2==0?-8:8,3.8f,30+i*4);emergency.type=LightType.Point;emergency.color=new Color(1,.12f,.03f);emergency.range=9;emergency.intensity=2;}
            }
            var light=new GameObject("Concourse lighting").AddComponent<Light>();
            light.transform.SetParent(transform,false);
            light.transform.localPosition=new Vector3(0,3.9f,36f);
            light.type=LightType.Point;
            light.color=new Color(.70f,.84f,1f);
            light.range=21f;
            light.intensity=isMining?.35f:2.1f;
        }

        GameObject Box(string label,Vector3 at,Vector3 size,Material material,bool collides=true)
        {
            var part=GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name=label;
            part.transform.SetParent(transform,false);
            part.transform.localPosition=at;
            part.transform.localScale=size;
            part.GetComponent<Renderer>().sharedMaterial=material;
            part.GetComponent<Collider>().enabled=collides;
            return part;
        }

        void Update()
        {
            if(Time.unscaledTime<nextCheck) return;
            nextCheck=Time.unscaledTime+.14f;
            if(!player) player=FindAnyObjectByType<PlayerCharacterController>();
            var camera=player && (isMining?IsMining(player.transform.position):Contains(player.transform.position)&&!IsMining(player.transform.position)) ? player.PlayerCamera : null;
            if(camera!=stationCamera)
            {
                RestoreCamera();
                if(camera)
                {
                    stationCamera=camera;
                    originalClear=camera.clearFlags;
                    cameraSky=camera.GetComponent<Skybox>();
                    createdSky=!cameraSky;
                    if(createdSky) cameraSky=camera.gameObject.AddComponent<Skybox>();
                    originalSky=cameraSky.material;
                    originalSkyEnabled=cameraSky.enabled;
                    cameraSky.material=Galaxy;
                    cameraSky.enabled=true;
                    camera.clearFlags=CameraClearFlags.Skybox;
                }
            }
            if(!camera || !player.isActiveAndEnabled || player.IsDead || player.transform.position.y>Dock.y-9f) return;
            var session=FindAnyObjectByType<FreeRoamSession>();
            if(session) session.TravelOnMars(transform.position+new Vector3(0,.25f,35f),Quaternion.identity);
        }

        void RestoreCamera()
        {
            if(stationCamera) stationCamera.clearFlags=originalClear;
            if(cameraSky)
            {
                cameraSky.material=originalSky;
                cameraSky.enabled=!createdSky&&originalSkyEnabled;
                if(createdSky) Destroy(cameraSky);
            }
            stationCamera=null;
            cameraSky=null;
        }

        void OnDestroy()
        {
            RestoreCamera();
            if(instance==this) instance=null;if(mining==this)mining=null;
            foreach(var material in new[]{Deck, Trim, wall})
                if(material)
                {
                    if(Application.isPlaying) Destroy(material);
                    else DestroyImmediate(material);
                }
        }
    }
}
