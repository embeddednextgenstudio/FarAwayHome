using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FarAwayHome.Exploration
{
    // Standalone greybox exploration slice. Does not modify existing scenes or player systems.
    public sealed class PlanetExpeditionPrototype : MonoBehaviour
    {
        sealed class World
        {
            public string Name, Biome, Grazer, Predator;
            public Color Ground, Sky;
            public float Gravity;
            public World(string n,string b,string g,string p,Color ground,Color sky,float gravity)
            { Name=n; Biome=b; Grazer=g; Predator=p; Ground=ground; Sky=sky; Gravity=gravity; }
        }
        static readonly World[] Worlds = {
            new World("Mars","Red desert","Dust hopper","Dune stalker",new Color(.65f,.26f,.12f),new Color(.65f,.42f,.32f),3.7f),
            new World("Viridia","Rainforest","Leafback","Canopy hunter",new Color(.12f,.4f,.16f),new Color(.3f,.6f,.45f),9f),
            new World("Cryon","Glacier","Frost grazer","Ice prowler",new Color(.7f,.85f,.95f),new Color(.5f,.7f,.9f),7f),
            new World("Pelagia","Island coast","Shell crawler","Reef hunter",new Color(.75f,.68f,.42f),new Color(.2f,.65f,.9f),8f),
            new World("Ignara","Volcanic","Ash beetle","Ember hunter",new Color(.23f,.16f,.14f),new Color(.8f,.3f,.15f),11f),
            new World("Lumora","Luminous forest","Glow grazer","Night glider",new Color(.13f,.12f,.32f),new Color(.12f,.08f,.3f),6f),
            new World("Titanis","Giant ecosystem","Titan grazer","Giant stalker",new Color(.3f,.5f,.18f),new Color(.4f,.65f,.5f),12f),
            new World("Zephyria","High plateau","Cloud runner","Wind hunter",new Color(.5f,.6f,.5f),new Color(.55f,.8f,.95f),2.8f),
            new World("Mycelon","Fungal forest","Spore grazer","Cap lurker",new Color(.45f,.25f,.42f),new Color(.45f,.3f,.6f),8f),
            new World("Aurelia","Grassland","Goldhorn","Plains hunter",new Color(.65f,.58f,.18f),new Color(.8f,.7f,.4f),9f),
            new World("Noctara","Twilight","Dusk crawler","Shade stalker",new Color(.2f,.2f,.3f),new Color(.18f,.15f,.35f),7f),
            new World("Crystallis","Crystal valley","Shard grazer","Prism hunter",new Color(.4f,.65f,.75f),new Color(.4f,.55f,.8f),5f)
        };
        sealed class Animal { public Transform Body; public bool Predator; public Vector3 Home; public string Species; }
        readonly List<Animal> animals = new List<Animal>();
        readonly HashSet<string> discoveries = new HashSet<string>();
        readonly List<Material> materials = new List<Material>();
        GameObject landscape;
        CharacterController walker;
        Camera view;
        int planet;
        float yaw,pitch,vertical,health=100,scanTime;
        Animal scanning;
        bool atlas=true;
        string message="Choose a destination.";
        void Start()
        {
            walker=gameObject.AddComponent<CharacterController>();
            walker.height=1.8f; walker.center=Vector3.up*.9f;
            view=new GameObject("Expedition Camera").AddComponent<Camera>();
            view.transform.SetParent(transform,false); view.transform.localPosition=Vector3.up*1.6f;
            view.clearFlags=CameraClearFlags.SolidColor;
            view.gameObject.AddComponent<AudioListener>();
            LoadWorld(0);
        }
        Material Paint(Color c)
        {
            var shader=Shader.Find("Universal Render Pipeline/Lit");
            if(!shader) shader=Shader.Find("Standard");
            var m=new Material(shader); m.color=c; materials.Add(m); return m;
        }
        GameObject Shape(PrimitiveType type,Vector3 position,Vector3 scale,Material material)
        {
            var o=GameObject.CreatePrimitive(type); o.transform.SetParent(landscape.transform);
            o.transform.position=position; o.transform.localScale=scale;
            o.GetComponent<Renderer>().sharedMaterial=material; return o;
        }
        void LoadWorld(int index)
        {
            if(landscape) { landscape.SetActive(false); Destroy(landscape); }
            foreach(var m in materials) Destroy(m);
            materials.Clear(); animals.Clear(); scanning=null; scanTime=0;
            planet=index; var w=Worlds[index]; var rng=new System.Random(812+index);
            landscape=new GameObject(w.Name+" prototype terrain");
            var ground=Paint(w.Ground); var rock=Paint(w.Ground*.65f);
            var plant=Paint(Color.Lerp(w.Ground,Color.green,.4f));
            var prey=Paint(new Color(.35f,.85f,.6f)); var hunter=Paint(new Color(.9f,.35f,.2f));
            Shape(PrimitiveType.Cube,new Vector3(0,-.5f,0),new Vector3(180,1,180),ground);
            for(int i=0;i<85;i++)
            {
                float x=rng.Next(-80,81),z=rng.Next(-80,81);
                if(x*x+z*z<100) continue;
                float h=rng.Next(2,12)*(index==6?2f:1f);
                bool flora=index==1||index==5||index==6||index==8||index==9;
                Shape(flora?PrimitiveType.Cylinder:PrimitiveType.Cube,new Vector3(x,h*.5f,z),
                    new Vector3(flora?1.5f:4,h,flora?1.5f:4),flora?plant:rock);
                if(flora) Shape(PrimitiveType.Sphere,new Vector3(x,h,z),Vector3.one*h*.65f,plant);
            }
            for(int i=0;i<12;i++)
            {
                bool hostile=i>=9;
                Vector3 p=new Vector3(rng.Next(-65,66),0,rng.Next(-65,66));
                if(p.sqrMagnitude<225) p+=Vector3.forward*20;
                float size=index==6?3f:1.2f;
                var body=Shape(PrimitiveType.Capsule,p+Vector3.up*size*.5f,new Vector3(size,size*.5f,size*1.5f),hostile?hunter:prey);
                Destroy(body.GetComponent<Collider>());
                animals.Add(new Animal{Body=body.transform,Home=body.transform.position,Predator=hostile,Species=hostile?w.Predator:w.Grazer});
            }
            walker.enabled=false; transform.position=new Vector3(0,.1f,0); walker.enabled=true;
            yaw=pitch=vertical=0; health=100; view.backgroundColor=w.Sky;
            message="Find and scan both species. Avoid predators.";
        }
        void Update()
        {
            var k=Keyboard.current; var mouse=Mouse.current;
            if(k==null) return;
            if(k.tabKey.wasPressedThisFrame||k.escapeKey.wasPressedThisFrame) atlas=!atlas;
            Cursor.lockState=atlas?CursorLockMode.None:CursorLockMode.Locked; Cursor.visible=atlas;
            if(atlas) return;
            float dt=Time.deltaTime;
            if(mouse!=null) { yaw+=mouse.delta.ReadValue().x*.12f; pitch=Mathf.Clamp(pitch-mouse.delta.ReadValue().y*.12f,-80,80); }
            transform.rotation=Quaternion.Euler(0,yaw,0); view.transform.localRotation=Quaternion.Euler(pitch,0,0);
            Vector3 input=new Vector3((k.dKey.isPressed?1:0)-(k.aKey.isPressed?1:0),0,(k.wKey.isPressed?1:0)-(k.sKey.isPressed?1:0));
            if(walker.isGrounded) { vertical=-1; if(k.spaceKey.wasPressedThisFrame) vertical=5; }
            vertical-=Worlds[planet].Gravity*dt;
            walker.Move((transform.TransformDirection(input.normalized)*(k.leftShiftKey.isPressed?8:4)+Vector3.up*vertical)*dt);
            if(Mathf.Abs(transform.position.x)>87||Mathf.Abs(transform.position.z)>87||transform.position.y< -5) { walker.enabled=false; transform.position=new Vector3(0,1,0); walker.enabled=true; vertical=0; }
            Animal target=null; float nearest=12;
            foreach(var a in animals)
            {
                Vector3 delta=transform.position-a.Body.position; delta.y=0; float d=delta.magnitude;
                Vector3 wander=a.Home+new Vector3(Mathf.Sin(Time.time*.25f+a.Home.x)*7,0,Mathf.Cos(Time.time*.2f+a.Home.z)*7);
                Vector3 move=a.Predator&&d<14?delta:!a.Predator&&d<6?-delta:wander-a.Body.position; move.y=0;
                if(move.sqrMagnitude>.1f) { a.Body.position+=move.normalized*dt*(a.Predator&&d<14?4:2); a.Body.rotation=Quaternion.LookRotation(move); }
                if(a.Predator&&d<2) health-=18*dt;
                Vector3 sight=a.Body.position-view.transform.position;
                if(d<nearest&&Vector3.Dot(view.transform.forward,sight.normalized)>.92f&&!Physics.Linecast(view.transform.position,a.Body.position)) { nearest=d; target=a; }
            }
            if(target!=scanning) { scanning=target; scanTime=0; }
            if(scanning!=null&&k.eKey.isPressed)
            {
                scanTime+=dt;
                if(scanTime>=2) { if(discoveries.Add(planet+":"+scanning.Species)) message="Discovered "+scanning.Species+"!"; scanTime=2; }
            } else scanTime=0;
            if(health<=0) { LoadWorld(planet); message="Rescued at landing site. Discoveries retained."; }
        }
        void OnGUI()
        {
            GUI.Box(new Rect(12,12,350,105),Worlds[planet].Name+" | "+Worlds[planet].Biome+"\nHealth: "+Mathf.CeilToInt(health)+" | Species: "+discoveries.Count+"/24\n"+message+"\nWASD / mouse / Space / Shift / hold E to scan / Tab atlas");
            if(!atlas)
            {
                GUI.Label(new Rect(Screen.width/2-5,Screen.height/2-10,20,20),"+");
                if(scanning!=null) GUI.Label(new Rect(Screen.width/2-120,Screen.height/2+25,240,40),"Hold E: "+scanning.Species+" "+Mathf.RoundToInt(scanTime*50)+"%");
                return;
            }
            GUILayout.BeginArea(new Rect(12,125,Mathf.Min(440,Screen.width-24),Screen.height-135),GUI.skin.box);
            GUILayout.Label("EXPEDITION ATLAS — select landing site");
            for(int i=0;i<Worlds.Length;i++)
            {
                int count=(discoveries.Contains(i+":"+Worlds[i].Grazer)?1:0)+(discoveries.Contains(i+":"+Worlds[i].Predator)?1:0);
                if(GUILayout.Button(Worlds[i].Name+" — "+Worlds[i].Biome+" ("+count+"/2)")) { LoadWorld(i); atlas=false; }
            }
            if(GUILayout.Button("Resume expedition")) atlas=false;
            GUILayout.EndArea();
        }
        void OnDestroy() { foreach(var m in materials) Destroy(m); Cursor.lockState=CursorLockMode.None; Cursor.visible=true; }
    }
}
