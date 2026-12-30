using UnityEngine;
using System.Linq;
using UnityEngine.Animations;
using UnityEngine.Playables;
using System.Collections.Generic;

namespace FarAwayHome.Gameplay
{
    // A private miniature set. Only the shot clock slows down, leaving menu input and audio live.
    public sealed partial class TitleAssault : MonoBehaviour
    {
        public GameObject maxime, guard, pistol;
        public Mesh fighterMesh;
        public Material fighterMaterial;
        public bool Poster { get; private set; }
        public bool CastReady => cast.All(actor => actor.rig && actor.muzzle && actor.graph.IsValid());
        public AnimationClip run, aim, fall;
        public AudioClip shot, reply;
        public RenderTexture Frame { get; private set; }
        public float Elapsed { get; private set; }
        const int Layer = 30;
        const float Exterior = 22f;
        readonly List<Material> paint = new();
        readonly List<PlayableGraph> graphs = new();
        Camera lens;
        Transform corridor, space, carrier;
        readonly Transform[] jets = new Transform[4];
        readonly Actor[] cast = new Actor[4];
        readonly List<Round> rounds = new();
        Material black, gold, neon, steel, flash, red;
        Light key, rim, burst, fill;
        AudioSource sound;
        float started;

        internal class Actor
        {
            public Transform root, muzzle, head, arm, elbow, hand;
            public Animator rig;
            public PlayableGraph graph;
            public AnimationClipPlayable clip;
            public Vector3 eyes;
            public CompanionRinseMotion.Limb firing, balance;
            public Quaternion wrist;
            public Quaternion freeWrist;
            public Transform chest;
            public Quaternion chestRest, headRest;
            public Vector3 anchor;
            public SkinnedMeshRenderer[] armor;
            public readonly List<(Transform bone,Vector3 position,Quaternion rotation)> stance=new();
            public readonly List<(Transform bone, Quaternion closed)> fingers = new();
        }

        internal class Round
        {
            public int owner, target;
            public float time;
            public Transform tracer, wake, flare;
            public Vector3 start, end;
            public Vector3? pipeTarget;
            public bool hitPipe;
            public Transform[] chips;
        }

        Material Paint(Color color, bool glow = false)
        {
            var m = new Material(Shader.Find(glow ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit"));
            m.color = color;
            if (!glow)
            {
                m.SetFloat("_Metallic", .35f);
                m.SetFloat("_Smoothness", .56f);
            }
            paint.Add(m);
            return m;
        }

        Transform Node(Transform parent, string label, GameObject prefab = null)
        {
            var item = prefab ? Instantiate(prefab, parent, false) : new GameObject(label);
            item.name = label;
            item.transform.SetParent(parent, false);
            foreach (var child in item.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = Layer;
            return item.transform;
        }

        Transform Shape(Transform parent, Vector3 position, Vector3 size, Material material, PrimitiveType type = PrimitiveType.Cube)
        {
            var part = GameObject.CreatePrimitive(type);
            Destroy(part.GetComponent<Collider>());
            part.layer = Layer;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localScale = size;
            part.GetComponent<Renderer>().sharedMaterial = material;
            return part.transform;
        }

        Light Lamp(Color color, float power, LightType type)
        {
            var light = Node(transform, "Film light").gameObject.AddComponent<Light>();
            light.type = type;
            light.color = color;
            light.intensity = power;
            light.cullingMask = 1 << Layer;
            light.range = 5;
            return light;
        }

        void Awake()
        {
            started=Time.unscaledTime;
            Frame = new RenderTexture(1600, 900, 24) { antiAliasing = 2 };
            lens = Node(transform, "Assault camera").gameObject.AddComponent<Camera>();
            lens.targetTexture = Frame;
            lens.cullingMask = 1 << Layer;
            lens.clearFlags = CameraClearFlags.SolidColor;
            lens.backgroundColor = new Color(.002f,.004f,.009f);
            lens.nearClipPlane = .035f;
            lens.farClipPlane = 2000;
            sound = gameObject.AddComponent<AudioSource>();
            sound.spatialBlend = 0;
            sound.playOnAwake=false;
            black = Paint(new Color(.018f,.024f,.033f));
            black.SetFloat("_Smoothness",.68f);
            black.SetFloat("_Metallic",.17f);
            gold = Paint(new Color(.63f,.44f,.24f));
            steel = Paint(new Color(.17f,.23f,.27f));
            neon = Paint(new Color(.08f,.96f,1f),true);
            flash = Paint(new Color(1f,.73f,.32f),true);
            red = Paint(new Color(1f,.13f,.04f),true);
            key = Lamp(new Color(.87f,.95f,1f),1.15f,LightType.Directional);
            key.transform.rotation = Quaternion.Euler(32,191,0);
            key.shadows = LightShadows.Soft;
            rim = Lamp(new Color(.09f,.94f,1f),3.25f,LightType.Directional);
            rim.transform.rotation = Quaternion.Euler(19,-28,0);
            burst = Lamp(new Color(1f,.51f,.21f),0,LightType.Point);
            fill = Lamp(new Color(.65f,.84f,1f),.85f,LightType.Point);
            corridor = Node(transform,"Carrier interior");
            var deck = Node(corridor,"Deck",Resources.Load<GameObject>("WorldAdditions/InvasionCarrier/CarrierCorridor"));
            deck.localPosition = Vector3.up*.084f;
            foreach (var r in deck.GetComponentsInChildren<Renderer>())
            {
                var slots = r.sharedMaterials;
                for (int i=0;i<slots.Length;i++)
                    slots[i] = slots[i].name.Contains("Light") ? neon : slots[i].name.Contains("Deck") ? black : steel;
                r.sharedMaterials = slots;
            }
            DressCorridor();
            for (int i=0;i<13;i++)
            {
                float z = i*2.4f-4;
                foreach (int side in new[]{-1,1})
                {
                    Shape(corridor,new Vector3(side*2.45f,1.8f,z),new Vector3(.3f,3.6f,.4f),black);
                    Shape(corridor,new Vector3(side*2.28f,1.8f,z),new Vector3(.035f,3.4f,.12f),neon);
                    Shape(corridor,new Vector3(side*1.94f,.01f,z),new Vector3(.08f,.02f,2.1f),neon);
                }
                Shape(corridor,new Vector3(0,3.5f,z),new Vector3(5,.16f,.45f),black);
                ceilingLights.Add(Shape(corridor,new Vector3(0,3.41f,z),new Vector3(3,.025f,.14f),neon).GetComponent<Renderer>());
            }
            corridor.gameObject.SetActive(false);
            for (int i=0;i<4;i++)
            {
                var model = i==0 ? InvasionTransportAsset.LoadTandem().MountedPlayerAvatar : i==1 ? maxime : guard;
                var actor = cast[i] = new Actor {root=Node(corridor,i==0?"Maximus":i==1?"Maxime":"Interceptor",model)};
                foreach (var script in actor.root.GetComponentsInChildren<MonoBehaviour>(true))
                    if (script && script.GetType().Namespace?.StartsWith("UMA")!=true) script.enabled=false;
                foreach (var agent in actor.root.GetComponentsInChildren<UnityEngine.AI.NavMeshAgent>(true)) agent.enabled=false;
                foreach (var col in actor.root.GetComponentsInChildren<Collider>()) col.enabled=false;
                actor.root.localPosition = new Vector3(i%2==0?-.68f:.68f,0,i<2?-i*.4f:8.3f+i*2.4f);
                actor.root.localRotation = Quaternion.Euler(0,i<2?0:180,0);
            }
            corridor.gameObject.SetActive(true);
            MaximusLook.Attach(cast[0].root.gameObject);
            var glow=new Material(Resources.Load<Shader>("IntroMenu/ShotWake"));
            glow.color=new Color(1,.32f,.06f,1);
            paint.Add(glow);
            foreach (var cue in new[]{(0,2,3.2f),(2,0,4.7f),(1,3,7.4f),(0,2,10.6f),(3,1,13f),(1,3,16.3f),
                (2,0,3.86f),(3,1,6.12f),(2,0,9.24f),(3,1,12.36f)})
            {
                var round = new Round {owner=cue.Item1,target=cue.Item2,time=cue.Item3,
                    tracer=Shape(corridor,Vector3.zero,Vector3.one,cue.Item1<2?flash:red),chips=new Transform[14]};
                round.tracer.gameObject.SetActive(false);
                round.wake=Shape(corridor,Vector3.zero,Vector3.one,glow,PrimitiveType.Quad);
                round.flare=Shape(corridor,Vector3.zero,Vector3.one,glow,PrimitiveType.Quad);
                round.wake.gameObject.SetActive(false);
                round.flare.gameObject.SetActive(false);
                foreach (var index in System.Linq.Enumerable.Range(0,round.chips.Length))
                {
                    round.chips[index]=Shape(corridor,Vector3.zero,Vector3.one, index%3==0?steel:glow,PrimitiveType.Quad);
                    round.chips[index].gameObject.SetActive(false);
                }
                rounds.Add(round);
            }
            rounds[6].pipeTarget=new Vector3(-2.08f,2.83f,3.25f);
            rounds[7].pipeTarget=new Vector3(2.08f,2.83f,4.75f);
            rounds[8].pipeTarget=new Vector3(-2.08f,2.83f,6.56f);
            rounds[9].pipeTarget=new Vector3(2.08f,2.83f,8.52f);
            SetupWater();
            BuildOrbit();
        }

        void Bind(Actor actor, int index, AnimationClip motion)
        {
            if (actor.graph.IsValid()) actor.graph.Destroy();
            actor.graph = PlayableGraph.Create("Title · "+actor.root.name);
            actor.graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            actor.clip = AnimationClipPlayable.Create(actor.graph,motion);
            var output = AnimationPlayableOutput.Create(actor.graph,"Pose",actor.rig);
            output.SetSourcePlayable(actor.clip);
            actor.graph.Play();
            graphs.Add(actor.graph);
        }

        bool Prepare(Actor actor, int index)
        {
            if (actor.muzzle) return true;
            var rig = actor.root.GetComponentInChildren<Animator>();
            if (!rig || !rig.isHuman) return false;
            foreach(var child in actor.root.GetComponentsInChildren<Transform>(true)) child.gameObject.layer=Layer;
            actor.rig=rig;
            rig.runtimeAnimatorController=null;
            rig.applyRootMotion=false;
            rig.cullingMode=AnimatorCullingMode.AlwaysAnimate;
            actor.head=rig.GetBoneTransform(HumanBodyBones.Head);
            actor.arm=rig.GetBoneTransform(HumanBodyBones.RightUpperArm);
            actor.elbow=rig.GetBoneTransform(HumanBodyBones.RightLowerArm);
            actor.hand=rig.GetBoneTransform(HumanBodyBones.RightHand);
            actor.chest=rig.GetBoneTransform(HumanBodyBones.Chest);
            if(index==0)
                foreach(var bone in rig.GetComponentsInChildren<Transform>())
                    actor.stance.Add((bone,bone.localPosition,bone.localRotation));
            Bind(actor,index,index<2?run:aim);
            if (index>=2)
            {
                actor.armor=actor.root.GetComponentsInChildren<SkinnedMeshRenderer>();
                actor.muzzle=Node(actor.root,"Rifle barrel");
                actor.muzzle.localPosition=new Vector3(.18f,1.35f,.83f);
                return true;
            }
            foreach(var r in actor.root.GetComponentsInChildren<Renderer>())
            {
                var slots=r.sharedMaterials;
                for(int i=0;i<slots.Length;i++)
                {
                    string name=(r.name+" "+slots[i].name).ToLowerInvariant();
                    if(name.Contains("jacket")||name.Contains("pant")||name.Contains("shirt")||name.Contains("boot")||name.Contains("trouser"))
                        slots[i]=black;
                }
                r.sharedMaterials=slots;
            }
            var eye=rig.GetBoneTransform(HumanBodyBones.LeftEye);
            var glasses=Node(actor.head,"Smoked lenses");
            glasses.rotation=actor.root.rotation;
            glasses.position=(eye?eye.position:actor.head.position+Vector3.up*.105f);
            glasses.position=new Vector3(actor.head.position.x,glasses.position.y,actor.head.position.z+(index==0?.127f:.097f));
            glasses.localScale=Vector3.one/actor.head.lossyScale.x;
            foreach(int side in new[]{-1,1})
            {
                Shape(glasses,new Vector3(side*.037f,0,0),new Vector3(.071f,.038f,.015f),black,PrimitiveType.Sphere);
                Shape(glasses,new Vector3(side*.037f,.014f,.006f),new Vector3(.052f,.002f,.002f),steel);
                Shape(glasses,new Vector3(side*.073f,.006f,-.05f),new Vector3(.004f,.005f,.1f),black);
            }
            Shape(glasses,Vector3.zero,new Vector3(.024f,.005f,.011f),gold);
            actor.eyes=actor.head.InverseTransformPoint(glasses.position);
            actor.firing=new CompanionRinseMotion.Limb(actor.arm,actor.elbow,actor.hand);
            if(index==0)
            {
                var cuff=Shape(actor.elbow,Vector3.zero,Vector3.one,black,PrimitiveType.Cylinder);
                var axis=actor.hand.position-actor.elbow.position;
                cuff.position=actor.elbow.position+axis*.67f;
                cuff.rotation=Quaternion.FromToRotation(Vector3.up,axis);
                cuff.localScale=new Vector3(.102f,axis.magnitude*.33f,.102f)/actor.elbow.lossyScale.x;
                var lining=Shape(actor.arm,Vector3.zero,Vector3.one,black,PrimitiveType.Capsule);
                axis=actor.elbow.position-actor.arm.position;
                lining.position=actor.arm.position+axis*.25f;
                lining.rotation=Quaternion.FromToRotation(Vector3.up,axis);
                lining.localScale=new Vector3(.18f,axis.magnitude*.54f,.18f)/actor.arm.lossyScale.x;
                var inset=Shape(actor.chest,Vector3.zero,Vector3.one,black,PrimitiveType.Sphere);
                inset.position=actor.arm.position-Vector3.up*.12f-actor.root.right*.047f+actor.root.forward*.074f;
                inset.localScale=new Vector3(.145f,.14f,.155f)/actor.chest.lossyScale.x;
            }
            return BindSidearm(actor,pistol);
        }

        internal static bool BindSidearm(Actor actor, GameObject pistol)
        {
            var rig=actor.rig;
            if (!rig || !rig.isHuman || !pistol) return false;
            actor.arm=rig.GetBoneTransform(HumanBodyBones.RightUpperArm);
            actor.elbow=rig.GetBoneTransform(HumanBodyBones.RightLowerArm);
            actor.hand=rig.GetBoneTransform(HumanBodyBones.RightHand);
            if (!actor.arm || !actor.elbow || !actor.hand) return false;
            actor.firing=new CompanionRinseMotion.Limb(actor.arm,actor.elbow,actor.hand);
            actor.balance=new CompanionRinseMotion.Limb(rig,HumanBodyBones.LeftUpperArm,HumanBodyBones.LeftLowerArm,HumanBodyBones.LeftHand);
            var knuckle=rig.GetBoneTransform(HumanBodyBones.LeftMiddleProximal);
            var indexKnuckle=rig.GetBoneTransform(HumanBodyBones.LeftIndexProximal);
            var pinky=rig.GetBoneTransform(HumanBodyBones.LeftLittleProximal);
            var free=actor.balance.End.Bone;
            var handFrame=knuckle && indexKnuckle && pinky ?
                Quaternion.LookRotation(knuckle.position-free.position,indexKnuckle.position-pinky.position) : actor.root.rotation;
            actor.freeWrist=Quaternion.Inverse(handFrame)*free.rotation;
            var middle=rig.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
            var first=rig.GetBoneTransform(HumanBodyBones.RightIndexProximal);
            var little=rig.GetBoneTransform(HumanBodyBones.RightLittleProximal);
            var palm=middle ? middle.position : actor.hand.position+actor.root.forward*.08f;
            var forward=(palm-actor.hand.position).normalized;
            var up=first && little ? first.position-little.position : Vector3.up;
            var frame=Quaternion.LookRotation(forward,up);
            actor.wrist=Quaternion.Inverse(frame)*actor.hand.rotation;
            actor.muzzle=new GameObject("Sidearm").transform;
            actor.muzzle.SetParent(actor.hand, false);
            actor.muzzle.rotation=frame;
            actor.muzzle.position=Vector3.Lerp(actor.hand.position,palm,.82f)+frame*new Vector3(-.012f,.018f,0);
            actor.muzzle.localScale=Vector3.one/actor.hand.lossyScale.x;
            var weapon=Instantiate(pistol, actor.muzzle, false);
            weapon.transform.localPosition=new Vector3(0,-.074f,-.044f);
            foreach (var child in actor.muzzle.GetComponentsInChildren<Transform>(true))
                child.gameObject.layer=actor.root.gameObject.layer;
            for(int finger=0;finger<5;finger++)
            for(int segment=0;segment<3;segment++)
            {
                var bone=rig.GetBoneTransform((HumanBodyBones)((int)HumanBodyBones.RightThumbProximal+finger*3+segment));
                if(!bone || bone.childCount==0) continue;
                var curl=finger==0 ? 24f : finger==1 ? -24f : segment==0 ? -62f : -76f;
                var axis=finger==0 ? frame*Vector3.right : frame*Vector3.up;
                var closed=Quaternion.AngleAxis(curl, bone.InverseTransformDirection(axis))*bone.localRotation;
                actor.fingers.Add((bone,closed));
            }
            return true;
        }

        void BuildOrbit()
        {
            space=Node(transform,"Low Mars orbit");
            space.gameObject.SetActive(false);
            carrier=Node(space,"Carrier",Resources.Load<GameObject>("WorldAdditions/InvasionCarrier/Spaceship4"));
            var hullTexture=Resources.Load<Texture2D>("WorldAdditions/InvasionCarrier/HullBase");
            var hullPaint=Paint(Color.white);
            hullPaint.mainTexture=hullTexture;
            foreach(var r in carrier.GetComponentsInChildren<Renderer>(true)) r.sharedMaterial=hullPaint;
            var bounds=carrier.GetComponentInChildren<Renderer>(true).bounds;
            foreach(var r in carrier.GetComponentsInChildren<Renderer>(true)) bounds.Encapsulate(r.bounds);
            carrier.localScale=Vector3.one*(36f/bounds.size.z);
            carrier.localPosition=-bounds.center*carrier.localScale.x;
            var mars=Node(space,"Mars",Resources.Load<GameObject>("WorldAdditions/invasion-mars"));
            var planet=new Material(Resources.Load<Shader>("IntroMenu/OrbitMars"));
            paint.Add(planet);
            planet.SetTexture("_BaseMap",Resources.Load<Texture2D>("MarsTravel/MarsSurface"));
            mars.GetComponentInChildren<Renderer>().sharedMaterial=planet;
            mars.localPosition=new Vector3(435,65,820);
            mars.localScale=Vector3.one*66;
            for(int i=0;i<jets.Length;i++)
            {
                jets[i]=Node(space,"Fighter");
                var hull=Node(jets[i],"Interceptor hull");
                hull.gameObject.AddComponent<MeshFilter>().sharedMesh=fighterMesh;
                hull.gameObject.AddComponent<MeshRenderer>().sharedMaterial=fighterMaterial;
                hull.localRotation=Quaternion.Euler(-90,0,0)*Quaternion.Euler(0,0,-90);
                hull.localScale=Vector3.one*24f;
                hull.localPosition=-(hull.localRotation*(fighterMesh.bounds.center*24f));
                FitThrusters(jets[i],i);
            }
            var stars = starMesh = new Mesh();
            var points = new Vector3[10500];
            var random = new System.Random(2230);
            for(int i=0;i<points.Length;i++)
            {
                float angle=(float)random.NextDouble()*Mathf.PI*2;
                float y=(float)random.NextDouble()*2-1;
                float radius=Mathf.Sqrt(1-y*y);
                points[i]=new Vector3(radius*Mathf.Cos(angle),y,radius*Mathf.Sin(angle))*1450;
            }
            stars.vertices=points;
            stars.SetIndices(System.Linq.Enumerable.Range(0,points.Length).ToArray(),MeshTopology.Points,0);
            var field=Node(space,"Stars").gameObject;
            field.AddComponent<MeshFilter>().sharedMesh=stars;
            field.AddComponent<MeshRenderer>().sharedMaterial=Paint(new Color(.83f,.88f,1f),true);
        }

        public bool Advance(float dt)
        {
            if(!CastReady && Elapsed<.1f)
            {
                for(int i=0;i<cast.Length;i++) Prepare(cast[i],i);
                if(!CastReady && Time.unscaledTime-started<5f) return true;
            }
            Elapsed+=dt;
            if(Elapsed>=30) return false;
            if(Elapsed>=Exterior)
            {
                if(!space.gameObject.activeSelf)
                {
                    corridor.gameObject.SetActive(false);
                    space.gameObject.SetActive(true);
                    key.transform.rotation=Quaternion.Euler(25,112,0);
                    rim.intensity=.32f;
                    burst.intensity=0;
                    fill.intensity=0;
                }
                float t=Elapsed-Exterior;
                for(int i=0;i<exhaust.Count;i++)
                {
                    var trail=exhaust[i];
                    float length=2.65f+.25f*Mathf.Sin(t*17+i/4);
                    trail.localScale=new Vector3(.56f,length,1);
                    trail.localPosition=new Vector3(trail.localPosition.x,.04f,-2.14f-length*.43f);
                }
                space.Find("Mars").localRotation=Quaternion.Euler(0,20+t*.52f,0);
                float retreat=Mathf.SmoothStep(0,1,t/7);
                lens.fieldOfView=47;
                lens.transform.position=new Vector3(-38*retreat,2+14*retreat,-19-61*retreat);
                lens.transform.LookAt(new Vector3(12*retreat,6*retreat,0));
                for(int i=0;i<jets.Length;i++)
                {
                    float pass=t-3.1f-i*.55f;
                    float side=i%2==0?1:-1;
                    float arc=pass*.76f;
                    jets[i].position=new Vector3(side*(pass*10-13),5+i*2+Mathf.Sin(arc)*2,-49+pass*4);
                    jets[i].rotation=Quaternion.LookRotation(new Vector3(side*10,Mathf.Cos(arc)*1.52f,4))*Quaternion.Euler(0,0,side*Mathf.Sin(arc)*22);
                }
                foreach(var round in rounds)
                {
                    if(round.pipeTarget.HasValue) continue;
                    float s=t-2.85f-rounds.IndexOf(round)*.62f;
                    if(s<0||s>.25f)
                    {
                        round.wake.gameObject.SetActive(false);
                        round.tracer.gameObject.SetActive(false);
                        continue;
                    }
                    if(s<dt) sound.PlayOneShot(reply,.32f);
                    var bolt=round.tracer;
                    if(bolt.parent!=space) bolt.SetParent(space,false);
                    bolt.gameObject.SetActive(true);
                    var fighter=jets[round.owner];
                    var opponent=jets[round.owner^1];
                    var source=fighter.position+fighter.forward*2.25f;
                    var target=opponent.position+opponent.forward*1.6f;
                    bolt.position=Vector3.Lerp(source,target,s*4);
                    bolt.rotation=Quaternion.LookRotation(target-source);
                    bolt.localScale=new Vector3(.11f,.11f,3.8f);
                    round.wake.SetParent(space,false);
                    round.wake.gameObject.SetActive(true);
                    round.wake.position=bolt.position-bolt.forward*1.4f;
                    round.wake.rotation=Quaternion.LookRotation(lens.transform.position-round.wake.position,bolt.forward);
                    round.wake.localScale=new Vector3(.84f,6.6f,1);
                    burst.transform.position=bolt.position;
                    burst.intensity=4;
                }
                return true;
            }
            return true;
        }

        readonly List<Vector3> samples=new();
        Mesh baked;

        float LowestPoint(Actor actor)
        {
            if(!baked) baked=new Mesh();
            float lowest=float.PositiveInfinity;
            foreach(var part in actor.armor)
            {
                part.BakeMesh(baked);
                baked.GetVertices(samples);
                var matrix=part.localToWorldMatrix;
                foreach(var vertex in samples)
                    lowest=Mathf.Min(lowest,matrix.m10*vertex.x+matrix.m11*vertex.y+matrix.m12*vertex.z+matrix.m13);
            }
            return lowest;
        }

        void Ground(Actor actor)
        {
            float lowest=LowestPoint(actor);
            if(float.IsFinite(lowest)) actor.root.position+=Vector3.up*(.025f-lowest);
        }

        public float PosterBootHeight => LowestPoint(cast[0]);

        public void ShowPoster()
        {
            Poster=true;
            idleClock=0;
            foreach(var drops in splashes.Values)
                foreach(var drop in drops) drop.gameObject.SetActive(false);
            sound.Stop();
            space.gameObject.SetActive(false);
            corridor.gameObject.SetActive(true);
            foreach(var round in rounds)
            {
                round.tracer.gameObject.SetActive(false);
                round.wake.gameObject.SetActive(false);
                round.flare.gameObject.SetActive(false);
                foreach(var chip in round.chips) chip.gameObject.SetActive(false);
            }
            key.transform.rotation=Quaternion.Euler(17,188,0);
            rim.intensity=3.8f;
            rim.transform.rotation=Quaternion.Euler(22f,35f,0f);
            burst.intensity=0;
            fill.intensity=1.9f;
            lens.fieldOfView=33;
            lens.transform.position=new Vector3(0,1.48f,3.45f);
            lens.transform.LookAt(new Vector3(0,1.54f,0));
            fill.transform.position=new Vector3(.35f,2.1f,1.3f);
            BuildLiveCable();
            PreparePosterWater();
            for(int i=0;i<cast.Length;i++)
            {
                var actor=cast[i];
                if(i>=2) { actor.root.gameObject.SetActive(false); continue; }
                if(!Prepare(actor,i)) continue;
                if(i==0)
                {
                    actor.graph.Destroy();
                    actor.rig.enabled=false;
                    foreach(var joint in actor.stance)
                        joint.bone.SetLocalPositionAndRotation(joint.position,joint.rotation);
                }
                else
                {
                    Bind(actor,i,Resources.Load<PenalColonyCast>("PenalColonyCast").CivilianIdle);
                    actor.clip.SetTime(.2f);
                    actor.graph.Evaluate(0);
                }
                actor.armor=actor.root.GetComponentsInChildren<SkinnedMeshRenderer>();
                foreach(var skin in actor.armor)
                    skin.updateWhenOffscreen=true;
                actor.root.SetLocalPositionAndRotation(new Vector3(i==0?-.92f:-.37f,0,i==0?.52f:-.48f),
                    Quaternion.Euler(0,i==0?13f:8f,0));
                actor.root.position+=new Vector3(actor.root.position.x-actor.head.position.x,0,actor.root.position.z-actor.head.position.z);
                if(i==0)
                {
                    // The raised tread at the title mark is 3 cm above the deck datum.
                    float sole=LowestPoint(actor);
                    if(float.IsFinite(sole)) actor.root.position+=Vector3.up*(DeckHeight-sole);
                }
                actor.anchor=actor.root.position;
                if(actor.chest) actor.chestRest=actor.chest.localRotation;
                actor.headRest=actor.head.localRotation;
            }
        }

        internal static void AimSidearm(Actor actor, Vector3 target, float kick)
        {
                var direction=(target-actor.arm.position).normalized+Vector3.up*kick;
                float reach=Vector3.Distance(actor.arm.position,actor.elbow.position)+Vector3.Distance(actor.elbow.position,actor.hand.position);
                actor.firing.Reach(actor.arm.position+direction.normalized*reach*.95f,actor.root.right*.45f-Vector3.up,true,
                    Quaternion.LookRotation(direction)*actor.wrist);
                foreach(var finger in actor.fingers) finger.bone.localRotation=finger.closed;
        }

        internal static void DrawRound(Round r, Transform camera, float age, float flight)
        {
            var start=r.start;
            var end=r.end;
                var dir=(end-start).normalized;
                r.tracer.position=Vector3.Lerp(start,end,age/flight);
                r.tracer.rotation=Quaternion.LookRotation(dir);
                r.tracer.localScale=new Vector3(.025f,.025f,.095f);
                r.wake.position=r.tracer.position-dir*.48f;
                r.wake.rotation=Quaternion.LookRotation(camera.position-r.wake.position,dir);
                r.wake.localScale=new Vector3(.13f,1.22f,1);
                r.flare.position=age<.2f?start:end;
                r.flare.rotation=camera.rotation;
                r.flare.localScale=Vector3.one*(age<.2f?.64f:1.05f);
        }

        void LateUpdate()
        {
            if(Poster)
            {
                AnimatePoster();
                return;
            }
            if(Elapsed>=Exterior || Elapsed<=0) return;
            float time=Elapsed;
            float distance=time*.53f;
            if(time>17f) distance=9.01f+.53f*(1-Mathf.Exp(-(time-17f)));
            AnimateDeck(time);
            for(int i=0;i<cast.Length;i++)
            {
                var actor=cast[i];
                if(!Prepare(actor,i)) continue;
                float death=time-(i==2?11.2f:16.9f);
                if(i>=2 && death>=0 && actor.clip.GetAnimationClip()!=fall) Bind(actor,i,fall);
                float pose=i<2?Mathf.Repeat(distance/4.5f+i*.53f,run.length):death<0?time*.26f:Mathf.Min(fall.length-.01f,death*.46f);
                actor.clip.SetTime(pose);
                actor.graph.Evaluate(0);
                if(i>=2)
                {
                    Ground(actor);
                    if(death>0) SpreadStain(actor,death);
                    continue;
                }
                actor.root.localPosition=new Vector3((i==0?-.68f:.68f)+Mathf.Sin(time*.73f+i)*.15f,0,distance-i*.46f);
                var target=cast[i+2].root.position+Vector3.up*1.35f;
                float kick=0;
                foreach(var r in rounds)
                    if(r.owner==i && time>=r.time && time<r.time+.65f) kick=Mathf.Sin((time-r.time)*4.8f)*.16f;
                AimSidearm(actor,target,kick);
                var swing=Mathf.Sin(pose/run.length*Mathf.PI*2);
                FreeArm(actor,swing,false);
            }
            burst.intensity=0;
            foreach(var r in rounds)
            {
                float age=time-r.time;
                float flight=r.pipeTarget.HasValue ? .42f : r.owner==2 ? 1.15f : .6f;
                r.tracer.gameObject.SetActive(age>=0 && age<flight);
                r.wake.gameObject.SetActive(age>=0 && age<flight);
                r.flare.gameObject.SetActive(age>=0 && (age<.2f || age>=flight && age<flight+.28f));
                if(age<0 || age>1.5f)
                {
                    foreach(var chip in r.chips) chip.gameObject.SetActive(false);
                    if(splashes.TryGetValue(r,out var drops))
                        for(int i=1;i<drops.Length;i++) drops[i].gameObject.SetActive(false);
                    continue;
                }
                var shooter=cast[r.owner];
                if(!shooter.muzzle) continue;
                if(age<Time.unscaledDeltaTime) sound.PlayOneShot(r.owner<2?shot:reply,.74f);
                if(age<Time.unscaledDeltaTime)
                {
                    r.start=shooter.muzzle.position+shooter.muzzle.forward*.15f;
                    r.end=cast[r.target].root.position+Vector3.up*1.35f;
                    if(r.owner>=2) r.end+=new Vector3(r.target==0?-.76f:.76f,0,-2);
                    if(r.pipeTarget.HasValue) r.end=r.pipeTarget.Value;
                }
                if(r.pipeTarget.HasValue && !r.hitPipe)
                    CheckPipeImpact(r,Mathf.Clamp01(age/flight));
                var start=r.start;
                var end=r.end;
                if(r.owner<2) Impact(r,age-flight);
                DrawRound(r, lens.transform, age, flight);
                if(age<.17f || age>=flight && age<flight+.22f)
                {
                    burst.transform.position=age<.17f?start:end;
                    burst.intensity=5;
                }
                for(int j=0;j<r.chips.Length;j++)
                {
                    float life=age-flight;
                    var chip=r.chips[j];
                    chip.gameObject.SetActive(life>=0 && life<.86f);
                    if(life<0) continue;
                    chip.position=end+new Vector3(Mathf.Sin(j*7)*1.5f,Mathf.Cos(j*5)*1.1f,-.7f)*life-Vector3.up*life*life;
                    chip.localScale=new Vector3(.036f,.27f,1)*(1-life/.9f);
                    chip.rotation=Quaternion.LookRotation(lens.transform.position-chip.position,chip.position-end);
                }
            }
            var focus=new Vector3(0,1.3f,distance);
            var eye=focus+new Vector3(1.7f,.4f,3.8f-time*.27f);
            float fov=48;
            if(time>=5.1f && time<5.85f)
            {
                focus=Vector3.Lerp(rounds[1].tracer.position,cast[0].head.position,.28f);
                eye=focus+new Vector3(1.65f,.12f,.25f);
                fov=55;
            }
            else if(time>=3 && time<6)
            {
                focus=cast[0].head?cast[0].head.TransformPoint(cast[0].eyes):focus;
                eye=focus+new Vector3(-.48f,.05f,1.35f);
                fov=34;
            }
            else if(time>=6 && time<10)
            {
                focus=cast[1].root.position+Vector3.up*1.44f;
                eye=focus+new Vector3(1.4f,.12f,2.4f-(time-6)*.23f);
                fov=37;
            }
            else if(time>=10 && time<14)
            {
                eye=focus+new Vector3(-1.25f,.28f,-1.65f);
                focus=cast[2].root.position+Vector3.up*1.3f;
            }
            else if(time>=14 && time<19)
            {
                eye=focus+new Vector3(1.86f,-.6f,2.8f);
                fov=53;
            }
            else if(time>=19)
            {
                eye=focus+new Vector3(0,.18f,3.8f+(time-19)*2.1f);
                fov=45;
            }
            lens.fieldOfView=fov;
            lens.transform.position=eye;
            lens.transform.LookAt(focus);
            fill.transform.position=eye+Vector3.up*.25f;
            fill.intensity=time>=3 && time<6 ? 1.65f : .65f;
            UpdateWater(time);
        }

        Mesh starMesh;

        void OnDestroy()
        {
            foreach(var graph in graphs) if(graph.IsValid()) graph.Destroy();
            foreach(var material in paint) Destroy(material);
            if(Frame) Destroy(Frame);
            if(starMesh) Destroy(starMesh);
            if(baked) Destroy(baked);
            ReleaseWater();
        }
    }
}

