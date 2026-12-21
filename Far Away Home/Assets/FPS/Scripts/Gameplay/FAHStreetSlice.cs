using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Animations;
using UnityEngine.Playables;
using System.Collections.Generic;

namespace FarAwayHome.Gameplay
{
    // Self-contained comparison. No campaign session or inventory is started.
    public sealed class FAHStreetSlice : MonoBehaviour
    {
        public Camera view;
        public Light sun;
        public static bool InDialogue {get;private set;}
        Transform detail, guard, contact;
        readonly List<Material> owned=new();
        readonly List<PlayableGraph> graphs=new();
        Material steel, road, glass, cyan, amber;
        int hits, stage, charge;
        float start, lastShot, hitTime;
        Vector3 home=new(0,1.58f,-7);
        Vector2 aim;
        bool before;
        FAHQuality.Tier original;
        Material Finish(Color tint,Texture albedo=null,Texture normal=null,float tile=1,bool glow=false)
        {
            var m=new Material(FAHQuality.Current.lit){color=tint,enableInstancing=true};
            if(albedo)m.mainTexture=albedo;
            if(normal){m.SetTexture("_BumpMap",normal);m.EnableKeyword("_NORMALMAP");}
            m.mainTextureScale=Vector2.one*tile;
            m.SetFloat("_Smoothness",.68f);
            if(glow){m.SetColor("_EmissionColor",tint*2.7f);m.EnableKeyword("_EMISSION");}
            owned.Add(m);return m;
        }
        void Box(Vector3 p,Vector3 s,Material m,bool extra=false)=>
            FAHMeridian.Piece(extra?detail:transform,"Transit architecture",p,s,m);
        void Sign(string line,Vector3 p,float size)
        {
            var t=new GameObject("District sign").AddComponent<TextMesh>();
            var shader=Resources.Load<Shader>("FAHDepthSign");
            var letters=t.GetComponent<MeshRenderer>();
            if(shader && letters.sharedMaterial)
            {
                var ink=new Material(shader){mainTexture=letters.sharedMaterial.mainTexture};
                owned.Add(ink);
                letters.sharedMaterial=ink;
            }
            t.transform.SetParent(detail,false);t.transform.position=p;
            t.characterSize=size;t.fontSize=72;t.anchor=TextAnchor.MiddleCenter;t.text=line;
            t.color=new Color(.75f,.98f,1);
        }
        Transform Actor(GameObject prefab,AnimationClip clip,Vector3 p)
        {
            if(!prefab) return null;
            var pivot=new GameObject(prefab.name).transform; pivot.SetParent(transform,false);
            pivot.gameObject.SetActive(false);
            var model=Instantiate(prefab,pivot,false);
            foreach(var b in model.GetComponentsInChildren<MonoBehaviour>(true)) b.enabled=false;
            foreach(var c in model.GetComponentsInChildren<Collider>(true)) c.enabled=false;
            foreach(var rb in model.GetComponentsInChildren<Rigidbody>(true)) rb.isKinematic=true;
            model.transform.localPosition=Vector3.zero;model.SetActive(true);
            pivot.gameObject.SetActive(true);
            var anim=model.GetComponentInChildren<Animator>();
            if(anim && clip && anim.avatar && anim.avatar.isHuman)
            {
                anim.applyRootMotion=false;
                var graph=PlayableGraph.Create("Avenue idle");
                var output=AnimationPlayableOutput.Create(graph,"Idle",anim);
                output.SetSourcePlayable(AnimationClipPlayable.Create(graph,clip));graph.Play();graphs.Add(graph);
            }
            Bounds box=default;
            foreach(var r in model.GetComponentsInChildren<Renderer>())
            {
                if(r is not (SkinnedMeshRenderer or MeshRenderer) || !r.enabled)continue;
                if(box.size==Vector3.zero) box=r.bounds; else box.Encapsulate(r.bounds);
            }
            float factor=1.8f/Mathf.Max(.1f,box.size.y);
            model.transform.localScale*=factor;model.transform.localPosition=-new Vector3(box.center.x,box.min.y,box.center.z)*factor;
            pivot.position=p;pivot.rotation=Quaternion.Euler(0,180,0);
            return pivot;
        }
        void Start()
        {
            original=FAHQuality.Level;before=FAHQuality.Enabled;
            var cast=Resources.Load<PenalColonyCast>("PenalColonyCast");
            if(!cast || !FAHQuality.Current.lit || !view){Debug.LogError("Street slice requires the cast, camera and URP Lit.");enabled=false;return;}
            detail=new GameObject("After").transform;detail.SetParent(transform,false);
            steel=Finish(new Color(.35f,.4f,.48f),cast.SteelAlbedo,cast.SteelNormal,3);
            road=Finish(new Color(.21f,.19f,.22f),cast.ConcreteAlbedo,cast.ConcreteNormal,8);
            glass=Finish(new Color(.045f,.085f,.13f));
            cyan=Finish(new Color(.036f,.88f,.95f),glow:true);
            amber=Finish(new Color(1,.32f,.082f),glow:true);
            Box(new(0,-.11f,14),new(60,.22f,70),road);
            Box(new(0,7,33),new(37,14,2),steel);
            for(int side=-1;side<=1;side+=2)
            {
                Box(new(side*5,.07f,10),new(3,.14f,54),steel);
                for(int i=0;i<6;i++)
                {
                    float z=i*8-9,h=12+((i*7+side+2)%5)*4;
                    Box(new(side*10,h*.5f,z),new(8,h,7.96f),steel);
                    Box(new(side*5.94f,2,z),new(.16f,3.8f,7.6f),glass,true);
                    Box(new(side*5.4f,4,z),new(1.6f,.2f,7.8f),glass,true);
                    for(int j=0;j<5;j++) Box(new(side*5.87f,4+j*1.7f,z),new(.25f,.082f,7.46f),side>0?amber:cyan,true);
                    Box(new(side*3.48f,.08f,z),new(.06f,.04f,7.9f),amber,true);
                    Box(new(side*.09f,.012f,z),new(.055f,.015f,4),steel,true);
                    for(int k=0;k<3;k++) Box(new(side*4.85f,.6f,z+k*1.35f),new(.19f,1,.19f),steel,true);
                }
                var lamp=new GameObject("Neon bounce").AddComponent<Light>();
                lamp.transform.SetParent(detail,false);lamp.transform.position=new Vector3(side*3,3,-2);
                lamp.color=side>0?amber.color:cyan.color;lamp.range=12;lamp.intensity=5;lamp.type=LightType.Point;
            }
            // Facade recesses and cable sag break the long perspective lines.
            var conduit=Finish(new Color(.07f,.09f,.12f));
            for(int span=0;span<3;span++)
            {
                var cable=new GameObject("Overhead service cable").AddComponent<LineRenderer>();
                cable.transform.SetParent(detail,false);
                cable.sharedMaterial=conduit;cable.widthMultiplier=.046f;cable.positionCount=17;
                for(int n=0;n<=16;n++)
                {
                    float x=n/8f-1;
                    cable.SetPosition(n,new Vector3(x*6,5.9f+x*x*1.35f,6+span*7+x*.65f));
                }
            }
            for(int side=-1;side<=1;side+=2)
            for(int bay=0;bay<5;bay++)
            {
                float z=bay*6-1;
                Box(new(side*5.7f,1.9f,z),new(.45f,3.8f,.72f),steel,true);
                Box(new(side*5.45f,2.1f,z),new(.1f,2.2f,.11f),side<0?cyan:amber,true);
                Box(new(side*5.15f,.5f,z+1.6f),new(.9f,.95f,1.6f),steel,true);
                Box(new(side*5.15f,1,z+1.6f),new(1,.1f,1.66f),glass,true);
            }
            Box(new(0,5,11),new(13,1.9f,.6f),glass);
            Sign("04    /    MERIDIAN    •    TRANSIT",new(0,5,10.64f),.088f);
            Box(new(0,4.1f,10.66f),new(12,.045f,.045f),cyan,true);
            for(int i=0;i<9;i++)Box(new(-3.2f+i*.8f,.012f,5),new(.4f,.02f,2),steel,true);
            var wear=Resources.Load<Shader>("FAHSurfaceWear");
            if(wear && wear.isSupported)
            {
                for(int i=0;i<4;i++)
                {
                    var mat=new Material(wear);mat.SetFloat("_Kind",i);owned.Add(mat);
                    for(int side=-1;side<=1;side+=2)
                    {
                        var mark=GameObject.CreatePrimitive(PrimitiveType.Quad);
                        mark.GetComponent<Collider>().enabled=false;
                        mark.transform.SetParent(detail,false);
                        var r=mark.GetComponent<Renderer>();r.sharedMaterial=mat;
                        r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                        mark.transform.position=i==2?new Vector3(side*5.82f,1.66f,1.5f):
                            new Vector3(side*(i==3?2.84f:1.75f),.006f,side>0?i*3-2:i*1.6f-4);
                        mark.transform.rotation=i==2?Quaternion.Euler(0,side*90,0):Quaternion.Euler(90,0,0);
                        mark.transform.localScale=i==3?new Vector3(.84f,1.24f,1):new Vector3(1.34f,2.1f,1);
                    }
                }
            }
            guard=Actor(cast.Guard,cast.GuardIdle,new(0,0,2));
            contact=Actor(cast.Mara,cast.CivilianIdle,new(-2,0,-1));
            if(!guard || !contact){Debug.LogError("Comparison cast missing.");enabled=false;return;}
            for(int side=-1;side<=1;side+=2)
            {
                float z=side<0?1.87f:2.27f;
                Box(new(side*3.93f,2.78f,z),new(2.42f,.78f,.11f),glass,true);
                Box(new(side*5.56f,2.78f,z),new(.84f,.12f,.1f),steel,true);
                Box(new(side*3.93f,3.15f,z-.07f),new(2.42f,.04f,.05f),side<0?cyan:amber,true);
            }
            Sign("KILN  •  17",new(-3.85f,2.78f,1.8f),.048f);
            Sign("HANGAR     →",new(3.95f,2.78f,2.2f),.048f);
            view.transform.position=home;
            Restart();
        }
        public void Restart()
        {
            hits=stage=charge=0;InDialogue=false;guard.gameObject.SetActive(true);
            aim=Vector2.zero;start=lastShot=Time.time;hitTime=-1;
            view.transform.SetPositionAndRotation(home,Quaternion.Euler(4,0,0));view.fieldOfView=55;
        }
        void Shoot(Vector2 point)
        {
            if(stage!=0 || !guard) return;
            var ray=view.ScreenPointToRay(point);
            var rel=guard.position+Vector3.up-ray.origin;
            if(Vector3.Dot(rel,ray.direction)>0 && Vector3.Cross(rel,ray.direction).magnitude<.64f)
            {
                hits++;hitTime=Time.time;
                if(hits>=3){stage=1;guard.gameObject.SetActive(false);}
            }
        }
        void Speak()
        {
            if(stage!=1)return;
            stage=2;InDialogue=true;start=Time.time;
        }
#if UNITY_EDITOR
        public void CheckEncounter()
        {
            Restart();
            for(int i=0;i<3;i++)Shoot(view.WorldToScreenPoint(guard.position+Vector3.up));
            Speak();
            if(stage!=2) Debug.LogError("Street encounter did not reach dialogue.");
        }
#endif
        void Update()
        {
            var k=Keyboard.current;if(k==null)return;
            if(k.tabKey.wasPressedThisFrame)FAHQuality.Enabled=!FAHQuality.Enabled;
            if(k.digit1Key.wasPressedThisFrame)FAHQuality.Level=FAHQuality.Tier.Low;
            if(k.digit2Key.wasPressedThisFrame)FAHQuality.Level=FAHQuality.Tier.Medium;
            if(k.digit3Key.wasPressedThisFrame)FAHQuality.Level=FAHQuality.Tier.High;
            if(k.digit4Key.wasPressedThisFrame)FAHQuality.Level=FAHQuality.Tier.Ultra;
            detail.gameObject.SetActive(FAHQuality.Enabled);
            if(k.rKey.wasPressedThisFrame)Restart();
            if(stage==0)
            {
                guard.position=new Vector3(Mathf.Sin((Time.time-start)*1.3f)*1.05f,0,2);
                if(Mouse.current!=null)
                {
                    var p=Mouse.current.position.ReadValue();
                    aim=new Vector2(p.x,p.y);
                    if(Mouse.current.leftButton.wasPressedThisFrame)
                    {
                        Shoot(aim);
                    }
                }
                if(Time.time-lastShot>4){charge++;lastShot=Time.time;}
                if(stage==0 && charge>=5)stage=3;
            }
            else if(stage==1 && k.eKey.wasPressedThisFrame)Speak();
            if(stage!=2)return;
            float t=Mathf.SmoothStep(0,1,(Time.time-start)/1.4f);
            view.transform.position=Vector3.Lerp(home,contact.position+new Vector3(.26f,1.55f,-1.7f),t);
            view.transform.LookAt(contact.position+Vector3.up*1.48f);view.fieldOfView=Mathf.Lerp(55,36,t);
            if(k.enterKey.wasPressedThisFrame || Time.time-start>8){InDialogue=false;stage=4;}
        }
        void OnGUI()
        {
            if(stage!=2)GUI.Box(new Rect(12,12,Mathf.Min(Screen.width-24,480),56),$"MARS   /   {(FAHQuality.Enabled?"AFTER":"BEFORE")}   •   {FAHQuality.Level}    |    Tab compare    1–4 tier    R reset\n"+
                (stage switch {0=>$"Click patrol   {hits}/3     •     Shield {5-charge}/5",1=>"E   /   Speak with Maxime",2=>"Enter   /   Skip",3=>"Shield lost   /   R to retry",_=>"Route secured   /   R to replay"}));
            if(stage==2)ReadableGameText.DrawSubtitle("The street is clear. Take the ledger to Voss before the next patrol arrives.",FAHQuality.Current.companion);
            if(stage==0 && Time.time-hitTime<.18f) GUI.Label(new Rect(aim.x-6,Screen.height-aim.y-10,30,30),"✦");
        }
        void OnDestroy()
        {
            InDialogue=false;FAHQuality.Enabled=before;FAHQuality.Level=original;
            foreach(var g in graphs)if(g.IsValid())g.Destroy();
            foreach(var m in owned)if(m)Destroy(m);
        }
    }
}
