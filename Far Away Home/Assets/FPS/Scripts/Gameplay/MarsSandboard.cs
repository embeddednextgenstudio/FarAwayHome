using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using Unity.FPS.Gameplay;

namespace FarAwayHome.Gameplay
{
    [DefaultExecutionOrder(1200)]
    internal sealed partial class MarsSandboard : MonoBehaviour
    {
        internal const string Destination = "Red Dunes";
        const int Length = 820, HalfWidth = 36;
        const float RailStart = 93, RailEnd = 120;
        static MarsSandboard course;
        internal static bool Riding => course && course.riding;
        readonly float[] elevations = new float[Length + 1];
        readonly List<Object> owned = new();
        FreeRoamSession session;
        PlayerCharacterController player;
        PlayerInputHandler input;
        PlayerWeaponsManager weapons;
        CharacterController motor;
        Transform board, rider;
        Animator rig;
        Camera view;
        readonly RaycastHit[] cameraHits = new RaycastHit[12];
        Material sand, metal, gold, blue;
        TrailRenderer track;
        ParticleSystem spray, grains, windSand;
        float dustBudget, grainBudget, landingImpact;
        bool riding, grinding, grounded;
        readonly Transform[] legs = new Transform[4];
        readonly Quaternion[] rest = new Quaternion[4];
        readonly Transform[] arms = new Transform[2];
        readonly Transform[] elbows = new Transform[2];
        readonly Quaternion[] armRest = new Quaternion[2];
        Transform head;
        Quaternion headRest;
        float speed, lateral, across, progress, height, vertical, trick, elapsed, resultUntil;
        int points, gates, nextGate;
        Vector3 cameraOffset, safePosition;
        Quaternion cameraRotation, safeRotation;
        float originalFov;
        bool weaponView;
        string result;
        readonly float[] gatePositions = { 34, 79, 144, 192, 239, 301, 370, 445, 516, 582, 651, 724, 803 };
        readonly float[] gateOffsets = { 0, 0, 0, -4, 5, 0, -5, 5, 0, -5, 5, -4, 0 };
        AudioSource score, wind, scrape, impacts;
        AudioClip landing;

        internal static bool Visit(FreeRoamSession owner)
        {
            if (!owner || !owner.Player || !owner.Player.isActiveAndEnabled || owner.Player.IsDead ||
                owner.Player.PickupSeat || MoonMission.AwayFromMars || FreeRoamSession.InNewEden ||
                OrbitalPrisonWalkthrough.CampaignTransportActive || owner.gameObject.scene.name != "Main_Scene" || Riding)
                return false;
            if (!course)
            {
                var terrain = GameObject.Find("FAH Mars Planetary Surroundings/Mars Hills and Mountain Ring");
                if (!terrain || !terrain.TryGetComponent<MeshCollider>(out var surface)) return false;
                var root = new GameObject("Red Dunes · sandboarding");
                course = root.AddComponent<MarsSandboard>();
                if (!course.Build(owner,surface)) { Destroy(root); course = null; return false; }
            }
            owner.TravelOnMars(course.Point(0,3) + Vector3.up*.14f, course.transform.rotation);
            owner.Player.ResetEarthGrounding();
            owner.Notify("Red Dunes · Walk to the board and interact to ride.");
            return true;
        }

        bool Build(FreeRoamSession owner, MeshCollider surface)
        {
            session = owner;
            player = owner.Player;
            input = player.GetComponent<PlayerInputHandler>();
            weapons = player.GetComponent<PlayerWeaponsManager>();
            motor = player.GetComponent<CharacterController>();
            view = player.PlayerCamera;
            if (!input || !weapons || !motor || !view || !CarrierSuiteConversation.ResolveMaximusAvatar(player)) return false;
            // Pick an open downhill strip outside the city and sample the actual Mars collider.
            float best = float.MinValue;
            Vector3 start = default, heading = default;
            var bounds = surface.bounds;
            foreach (var direction in new[]{Vector3.right,Vector3.forward,Vector3.back,Vector3.left})
            {
                var side = Vector3.Cross(Vector3.up,direction);
                foreach (float offset in new[]{-480f,-365f,365f,480f})
                {
                    Vector3 origin = bounds.center - direction*530f + side*offset;
                    float drop = 0, highest = float.MinValue, previous = float.MaxValue, uneven = 0;
                    bool usable = true;
                    for (int i=0;i<=Length;i+=10)
                    {
                        Vector3 point = origin + direction*i + side*Bend(i);
                        if (!surface.Raycast(new Ray(point+Vector3.up*700,Vector3.down),out var hit,1400)) { usable=false; break; }
                        if (i==0) drop=hit.point.y;
                        if (i>0) uneven+=Mathf.Abs(hit.point.y-previous);
                        previous=hit.point.y;
                        highest=Mathf.Max(highest,hit.point.y);
                        if (i==Length) drop-=hit.point.y;
                        if (Physics.Raycast(point+Vector3.up*700,Vector3.down,out var obstacle,1400,
                            Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) && obstacle.collider!=surface &&
                            obstacle.point.y>hit.point.y+2f) { usable=false; break; }
                    }
                    float rank = drop - .8f*uneven - Mathf.Abs(drop-145);
                    if (!usable || rank<=best) continue;
                    start=origin;
                    start.y=highest+2f;
                    heading=direction;
                    best=rank;
                }
            }
            if (best==float.MinValue) return false;
            transform.SetPositionAndRotation(start,Quaternion.LookRotation(heading));
            for (int i=0;i<=Length;i++)
            {
                float ground = float.MinValue;
                for (int j=-1;j<=1;j++)
                {
                    Vector3 p = transform.TransformPoint(new Vector3(Bend(i)+j*17,700,i));
                    if (surface.Raycast(new Ray(p,Vector3.down),out var hit,1400))
                        ground=Mathf.Max(ground,hit.point.y-start.y);
                }
                if (ground==float.MinValue) return false;
                elevations[i]=ground+1.2f;
            }
            // A continuous downhill envelope keeps the track above rough terrain.
            for (int i=Length-1;i>=0;i--)
                elevations[i]=Mathf.Max(elevations[i],elevations[i+1]+.105f);
            for (int i=1;i<=Length;i++)
                elevations[i]=Mathf.Max(elevations[i],elevations[i-1]-.54f);
            for (int pass=0;pass<6;pass++)
                for (int i=1;i<Length;i++)
                    elevations[i]=(elevations[i-1]+2*elevations[i]+elevations[i+1])*.25f;
            sand=Finish(new Color(.82f,.47f,.26f),.04f);
            metal=Finish(new Color(.085f,.12f,.15f),.55f);
            gold=Finish(new Color(1f,.52f,.09f),.26f);
            blue=Finish(new Color(.035f,.46f,.84f),.35f);
            BuildDunes(surface);
            ringSource = surface;
            BuildCourse();
            BuildAudio();
            Physics.SyncTransforms();
            return true;
        }

        Material Finish(Color color,float smoothness)
        {
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color=color };
            material.SetFloat("_Smoothness",smoothness);
            owned.Add(material);
            return material;
        }

        static readonly float[] Jumps = {55f,158f,220f,334f,472f,620f,757f};
        static float Bend(float z)
        {
            float t = Mathf.Max(0,z-45);
            return Mathf.SmoothStep(0,1,t/80f) * (45f*Mathf.Sin(t*.016f)+13f*Mathf.Sin(t*.029f));
        }

        Quaternion Heading(float z) => transform.rotation * Quaternion.Euler(0,
            Mathf.Atan2(Bend(z+1f)-Bend(z-1f),2f)*Mathf.Rad2Deg,0);

        float Surface(float x,float z)
        {
            z=Mathf.Clamp(z,0,Length);
            int i=Mathf.Min((int)z,Length-1);
            float slope=Mathf.Lerp(elevations[i],elevations[i+1],z-i);
            float bank = .004f*x*x + (2f*Bend(z)-Bend(z-1f)-Bend(z+1f))*x*7f;
            float pipe = Mathf.SmoothStep(0,1,(z-225)/35f)*Mathf.SmoothStep(0,1,(350-z)/30f);
            bank += pipe * Mathf.Pow(Mathf.Max(0,Mathf.Abs(x)-5f),2f)*.052f;
            float ridge = Mathf.SmoothStep(0,1,(z-510)/35f)*Mathf.SmoothStep(0,1,(610-z)/30f);
            bank += ridge * (3.4f*Mathf.Exp(-x*x/36f)-.005f*x*x);
            // A faster, narrower line on the right of the main descent.
            float shortcut = Mathf.SmoothStep(0,1,(z-365)/28f)*Mathf.SmoothStep(0,1,(465-z)/25f);
            bank -= shortcut * 2.4f*Mathf.Exp(-(x-12f)*(x-12f)/12f);
            bank += .32f*Mathf.Sin(z*.11f+x*.14f)*Mathf.Sin(z*.07f);
            float kick = 0;
            foreach (float jump in Jumps)
            {
                float delta = z-jump;
                float rise = jump==472f || jump==620f ? 5.2f : 2.6f;
                if (delta>-14 && delta<12)
                    kick += rise * Mathf.SmoothStep(0,1,delta<0 ? 1+delta/14f : 1-delta/12f);
            }
            return slope+bank+kick;
        }

        Vector3 Point(float x,float z) => transform.TransformPoint(new Vector3(x+Bend(z),Surface(x,z),z));

        void BuildDunes(MeshCollider terrain)
        {
            var texture = new Texture2D(256,256,TextureFormat.RGB24,true) { wrapMode=TextureWrapMode.Repeat, anisoLevel=4 };
            owned.Add(texture);
            var pixels = new Color[256*256];
            var rng = new System.Random(2230);
            var relief = new float[pixels.Length];
            for (int i=0;i<pixels.Length;i++)
            {
                float u=(i%256)*Mathf.PI/128, v=(i/256)*Mathf.PI/128;
                float phase=22*v+1.8f*Mathf.Sin(2*u+v)+.8f*Mathf.Sin(5*u-2*v);
                float waves=Mathf.Sin(phase)+.3f*Mathf.Sin(phase*2f);
                float grain=(float)rng.NextDouble();
                float variation=.5f+.5f*Mathf.Sin(3*u-2*v+Mathf.Sin(v*3f));
                relief[i]=waves*(.4f+.6f*variation)+grain*.16f;
                pixels[i]=Color.white*(.75f+.09f*variation+.06f*waves+.13f*grain);
            }
            texture.SetPixels(pixels);
            texture.Apply(true,true);
            sand.SetTexture("_BaseMap",texture);
            var normal = new Texture2D(256,256,TextureFormat.RGBA32,true,true) { anisoLevel=4 };
            owned.Add(normal);
            for (int i=0;i<pixels.Length;i++)
            {
                int row=i&~255;
                float dx=relief[row+((i+1)&255)]-relief[row+((i-1)&255)];
                float dy=relief[(i+256)&65535]-relief[(i-256)&65535];
                Vector3 n=new Vector3(-dx*.32f,-dy*.32f,1).normalized;
                pixels[i]=new Color(n.x*.5f+.5f,n.y*.5f+.5f,n.z*.5f+.5f,1);
            }
            normal.SetPixels(pixels);
            normal.Apply(true,true);
            sand.SetTexture("_BumpMap",normal);
            sand.EnableKeyword("_NORMALMAP");
            int columns=2*HalfWidth+1;
            var points = new Vector3[columns*(Length+1)];
            var uv = new Vector2[points.Length];
            var triangles = new int[Length*(columns-1)*6];
            int t=0;
            for (int z=0;z<=Length;z++)
                for (int x=-HalfWidth;x<=HalfWidth;x++)
                {
                    int i=z*columns+x+HalfWidth;
                    float y=Surface(x,z);
                    if (Mathf.Abs(x)>16 || z<5 || z>Length-10)
                    {
                        Vector3 ray = transform.TransformPoint(new Vector3(x+Bend(z),700,z));
                        if (terrain.Raycast(new Ray(ray,Vector3.down),out var hit,1400))
                        {
                            float edge = Mathf.InverseLerp(16,HalfWidth,Mathf.Abs(x));
                            float ends = Mathf.Max(Mathf.InverseLerp(5,0,z),Mathf.InverseLerp(Length-10,Length,z));
                            float blend = Mathf.SmoothStep(0,1,Mathf.Max(edge,ends));
                            y = Mathf.Lerp(y,hit.point.y-transform.position.y-.4f,blend);
                        }
                    }
                    points[i]=new Vector3(x+Bend(z),y,z);
                    uv[i]=new Vector2((x+Bend(z))/10f+.19f*Mathf.Sin(z*.05f),z/9f+.16f*Mathf.Sin(x*.18f+z*.035f));
                    if (x==HalfWidth || z==Length) continue;
                    triangles[t++]=i; triangles[t++]=i+columns; triangles[t++]=i+1;
                    triangles[t++]=i+1; triangles[t++]=i+columns; triangles[t++]=i+columns+1;
                }
            var mesh = new Mesh { name="Wind-cut sand" };
            owned.Add(mesh);
            mesh.vertices=points;
            mesh.uv=uv;
            mesh.triangles=triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            gameObject.AddComponent<MeshRenderer>().sharedMaterial=sand;
            gameObject.AddComponent<MeshCollider>().sharedMesh=mesh;
        }

        Transform Part(Transform parent,string label,Vector3 point,Vector3 size,Material finish,PrimitiveType shape=PrimitiveType.Cube)
        {
            var part=GameObject.CreatePrimitive(shape);
            part.name=label;
            part.transform.SetParent(parent,false);
            part.transform.localPosition=point;
            part.transform.localScale=size;
            part.GetComponent<Collider>().enabled=false;
            part.GetComponent<Renderer>().sharedMaterial=finish;
            return part.transform;
        }

        void BuildCourse()
        {
            board = new GameObject("Sandboard").transform;
            board.SetParent(transform,false);
            Part(board,"Board",Vector3.zero,new Vector3(.35f,.055f,1.56f),metal);
            foreach (int side in new[]{-1,1})
            {
                var tip=Part(board,"Upturned tip",new Vector3(0,.044f,.85f*side),new Vector3(.34f,.055f,.19f),gold);
                tip.localRotation=Quaternion.Euler(-side*24,0,0);
                Part(board,"Binding",new Vector3(0,.055f,.36f*side),new Vector3(.3f,.065f,.19f),blue);
            }
            board.position=Point(0,6)+Vector3.up*.1f;
            track=board.gameObject.AddComponent<TrailRenderer>();
            track.widthMultiplier=.34f;
            track.time=180f;
            track.minVertexDistance=.55f;
            track.startColor=new Color(.34f,.15f,.065f,.42f);
            track.endColor=Color.clear;
            track.emitting=false;
            BuildSandEffects();
            BuildDesert(ringSource);
            for (int index=0;index<gatePositions.Length;index++)
            {
                float gate=gatePositions[index];
                foreach (int side in new[]{-1,1})
                {
                    var foot=Point(gateOffsets[index]+side*6,gate);
                    Part(transform,"Gate pole",transform.InverseTransformPoint(foot)+Vector3.up*1.6f,
                        new Vector3(.07f,1.6f,.07f),metal,PrimitiveType.Cylinder);
                    var flag=Part(transform,"Gate flag",transform.InverseTransformPoint(foot)+new Vector3(side*.4f,2.85f,0),
                        new Vector3(.8f,.55f,.08f),side<0 ? blue : gold);
                    flags.Add(flag);
                    if (index>0 && index<gatePositions.Length-1 && index%3==0)
                        obstacles.Add(Point(side*11f,gate+9f));
                }
                if (gate==gatePositions[gatePositions.Length-1])
                    Part(transform,"Finish",transform.InverseTransformPoint(Point(0,gate))+Vector3.up*3.2f,
                        new Vector3(12,.55f,.12f),blue);
            }
            for (int z=(int)RailStart;z<RailEnd;z++)
            {
                Vector3 a=Point(0,z)+Vector3.up*.55f, b=Point(0,z+1)+Vector3.up*.55f;
                var rail=Part(transform,"Grind rail",transform.InverseTransformPoint((a+b)*.5f),
                    new Vector3(.18f,.14f,Vector3.Distance(a,b)+.02f),metal);
                rail.rotation=Quaternion.LookRotation(b-a);
                if (z%4==0) Part(transform,"Rail support",transform.InverseTransformPoint(a)-Vector3.up*.27f,
                    new Vector3(.1f,.55f,.1f),gold);
            }
            input.RegisterContextInteraction(this,board,"Ride sandboard",4f,60,
                ()=>!riding && !MoonMission.AwayFromMars && !player.IsDead,
                Mount,requiresFocus:false,useOnPress:true);
            BuildRace();
        }

        void BuildAudio()
        {
            AudioSource Channel(string name, bool loop, bool spatial=false)
            {
                var source=(spatial ? board.gameObject : gameObject).AddComponent<AudioSource>();
                source.playOnAwake=false;
                source.loop=loop;
                source.spatialBlend=spatial ? .72f : 0f;
                source.minDistance=5f;
                source.maxDistance=32f;
                source.dopplerLevel=0;
                source.volume=0;
                source.clip=Resources.Load<AudioClip>("RedDunes/"+name);
                return source;
            }
            score=Channel("Run",true);
            wind=Channel("Wind",true);
            impacts=Channel("Landing",false,true);
            landing=impacts.clip;
            scrape=Channel("Wind",true,true);
            scrape.gameObject.AddComponent<AudioHighPassFilter>().cutoffFrequency=670f;
            checkpointClip=Resources.Load<AudioClip>("FAHSoundFX/menu");
            crashClip=Resources.Load<AudioClip>("FAHSoundFX/impact");
        }

        void UpdateAudio(float dt)
        {
            bool music=GameMusic.Enabled;
            if (music && score.clip && !score.isPlaying) score.Play();
            if (!music && score.isPlaying) score.Stop();
            score.volume=Mathf.MoveTowards(score.volume,music ? .28f : 0f,dt*.65f);
            if (wind.clip && !wind.isPlaying) wind.Play();
            if (scrape.clip && !scrape.isPlaying) scrape.Play();
            float pace=speed/24f;
            float edge=Mathf.Clamp01(Mathf.Abs(edgeAngle)/40f);
            wind.volume=.07f+pace*.24f;
            wind.pitch=.78f+pace*.42f;
            scrape.volume=Mathf.MoveTowards(scrape.volume,grounded || grinding ? .05f+pace*.14f+edge*.21f : 0f,dt*2f);
            scrape.pitch=grinding ? 1.8f : 1.18f+edge*.55f;
            if (landingImpact>1f && landing)
            {
                impacts.volume=1f;
                impacts.pitch=Random.Range(.87f,1.05f);
                impacts.PlayOneShot(landing,Mathf.Clamp(landingImpact*.09f,.18f,.85f));
            }
        }

        void BuildSandEffects()
        {
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            var material = new Material(shader) { name = "Windblown sand" };
            owned.Add(material);
            material.SetFloat("_Surface", 1f);
            material.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            material.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            material.SetInt("_ZWrite", 0);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)RenderQueue.Transparent;
            var texture = new Texture2D(64,64,TextureFormat.RGBA32,true) { wrapMode = TextureWrapMode.Clamp };
            owned.Add(texture);
            var pixels = new Color[64*64];
            for (int y=0;y<64;y++)
                for (int x=0;x<64;x++)
                {
                    float radius = new Vector2((x-31.5f)/31.5f,(y-31.5f)/31.5f).magnitude;
                    float noise = Mathf.PerlinNoise(x*.21f,y*.21f);
                    float alpha = Mathf.SmoothStep(0,1,1-radius) * (.35f+noise);
                    pixels[y*64+x] = new Color(1,1,1,alpha);
                }
            texture.SetPixels(pixels);
            texture.Apply(true,true);
            material.SetTexture("_BaseMap",texture);
            spray = MakeSpray("Sand plume",material,300,.4f);
            grains = MakeSpray("Ejected grains",material,650,1f);
            var drift=MakeSpray("Windblown sand",material,105,0);
            drift.transform.SetParent(transform,false);
            var driftMain=drift.main;
            driftMain.startLifetime=2.2f;
            driftMain.startSize=new ParticleSystem.MinMaxCurve(.4f,1.6f);
            driftMain.startColor=new Color(.97f,.71f,.49f,.16f);
            driftMain.startSpeed=0;
            drift.Play();
            windSand=drift;
            var renderer = grains.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = .025f;
            renderer.lengthScale = 1.4f;
            var trackMaterial = new Material(material);
            owned.Add(trackMaterial);
            var groove = new Texture2D(1,32,TextureFormat.RGBA32,false) { wrapMode = TextureWrapMode.Clamp };
            owned.Add(groove);
            for (int y=0;y<32;y++)
                groove.SetPixel(0,y,new Color(1,1,1,Mathf.Sin(y*Mathf.PI/31f)));
            groove.Apply(false,true);
            trackMaterial.SetTexture("_BaseMap",groove);
            track.sharedMaterial=trackMaterial;
            track.shadowCastingMode=ShadowCastingMode.Off;
        }

        ParticleSystem MakeSpray(string label,Material material,int capacity,float gravity)
        {
            var source = new GameObject(label);
            source.transform.SetParent(board,false);
            var particles = source.AddComponent<ParticleSystem>();
            particles.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particles.main;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = gravity;
            main.maxParticles = capacity;
            var emission = particles.emission;
            emission.enabled = false;
            var shape = particles.shape;
            shape.enabled = false;
            var fade = new Gradient();
            fade.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
                new[]{new GradientAlphaKey(1,0),new GradientAlphaKey(.7f,.45f),new GradientAlphaKey(0,1)});
            var color = particles.colorOverLifetime;
            color.enabled = true;
            color.color = fade;
            var renderer = particles.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return particles;
        }

        void SpraySand(float dt)
        {
            float carve = Mathf.Clamp01(Mathf.Abs(edgeAngle)/38f);
            float impact = Mathf.Clamp01(landingImpact/9f);
            landingImpact = 0;
            dustBudget += (dt * speed * (.65f+carve*2.7f+slip*1.6f) + impact*18f)*sprayStrength;
            grainBudget += (dt * speed * (2f+carve*7f) + impact*56f)*sprayStrength;
            int clouds = Mathf.FloorToInt(dustBudget);
            int specks = Mathf.FloorToInt(grainBudget);
            dustBudget -= clouds;
            grainBudget -= specks;
            Vector3 tail = board.position - board.forward*.75f - board.up*.06f;
            for (int i=0;i<clouds+specks;i++)
            {
                bool fine = i < clouds;
                float side = Random.Range(-1f,1f);
                if (impact < .1f && carve > .1f) side = Mathf.Lerp(side,-Mathf.Sign(lateral),carve);
                float lift = .55f + carve*2.1f + impact*3f;
                var particle = new ParticleSystem.EmitParams
                {
                    position = tail + board.right*(side*.16f) + board.forward*Random.Range(-.15f,.23f),
                    velocity = board.forward*(speed*Random.Range(.05f,.24f)) +
                        board.right*(side*(1f+carve*5f+impact*4f)) + board.up*(lift*Random.Range(.35f,1.3f)),
                    startSize = fine ? Random.Range(.55f,1.6f) : Random.Range(.018f,.055f),
                    startLifetime = fine ? Random.Range(.6f,1.3f) : Random.Range(.15f,.44f),
                    startColor = fine ? new Color(.95f,.77f,.54f,.34f) : new Color(1f,.78f,.51f,.88f),
                    rotation = Random.Range(0f,360f)
                };
                (fine ? spray : grains).Emit(particle,1);
            }
        }

        void Mount()
        {
            if (riding || !player || !player.enabled || player.IsDead || !motor.enabled) return;
            if (!CarrierSuiteConversation.ResolveMaximusAvatar(player)) return;
            safePosition=player.transform.position;
            safeRotation=player.transform.rotation;
            cameraOffset=view.transform.localPosition;
            cameraRotation=view.transform.localRotation;
            originalFov=view.fieldOfView;
            weaponView=weapons.WeaponCamera && weapons.WeaponCamera.enabled;
            if (weapons.WeaponCamera) weapons.WeaponCamera.enabled=false;
            player.enabled=weapons.enabled=motor.enabled=false;
            input.SetMountedControl(this,GameplayControlContext.GroundVehicle);
            riding=true;
            BeginRace();
            grinding=false;
            grounded=true;
            points=gates=nextGate=0;
            across=height=vertical=lateral=trick=elapsed=0;
            progress=6;
            speed=8;
            track.Clear();
            track.emitting=false;
            dustBudget=grainBudget=landingImpact=0;
            spray.Play();
            grains.Play();
            RestoreRider();
        }

        float driftBudget;
        void UpdateWindSand()
        {
            if (!player || !windSand || Time.timeScale<=0) return;
            Vector3 local=transform.InverseTransformPoint(player.transform.position);
            if (local.z < -20 || local.z > Length+20 || Mathf.Abs(local.x-Bend(local.z))>HalfWidth+8) return;
            driftBudget+=Mathf.Min(.1f,Time.deltaTime)*36f;
            while (driftBudget>=1)
            {
                driftBudget--;
                float z=Mathf.Clamp(local.z+Random.Range(-6f,27f),6,Length-10);
                float x=Random.Range(-15f,15f);
                var particle=new ParticleSystem.EmitParams
                {
                    position=Point(x,z)+Vector3.up*Random.Range(.08f,.35f),
                    velocity=transform.right*Random.Range(2f,5f)+Vector3.up*.12f,
                    startSize=Random.Range(.5f,1.65f),
                    startLifetime=Random.Range(.8f,2.1f)
                };
                windSand.Emit(particle,1);
            }
        }

        void Update()
        {
            UpdateWindSand();
            StreamSand();
            AnimateCourse();
            if (!riding) return;
            if (!player || player.IsDead || !view || !session) { Dismount(false); return; }
            if (Time.timeScale<=0 || FieldTerminal.CapturesInput || PhotoMode.CapturesInput) return;
            var pad=Gamepad.current;
            var keys=Keyboard.current;
            if (keys?.tKey.wasPressedThisFrame==true || pad?.dpad.left.wasPressedThisFrame==true)
                GameMusic.Enabled=!GameMusic.Enabled;
            if (keys?.escapeKey.wasPressedThisFrame==true || pad?.buttonEast.wasPressedThisFrame==true)
            {
                Dismount(false);
                return;
            }
            if (keys?.rKey.wasPressedThisFrame==true || pad?.dpad.up.wasPressedThisFrame==true)
            {
                RestartRace();
                return;
            }
            if (crashing)
            {
                RecoverCrash();
                return;
            }
            // UMA may still be building the avatar after the player boards.
            if (!rig) return;
            Vector3 move=input.GetMoveInput();
            bool jump=input.GetJumpInputDown();
            bool tuck=keys?.leftCtrlKey.isPressed==true || pad?.leftStickButton.isPressed==true;
            bool grab=keys?.leftShiftKey.isPressed==true || pad?.rightShoulder.isPressed==true;
            bool drift=pad?.leftShoulder.isPressed==true;
            if (keys?.leftAltKey.isPressed==true) drift=true;
            SetStance(tuck,grab,drift);
            float dt=Mathf.Min(.08f,Time.deltaTime);
            int steps=Mathf.Max(1,Mathf.CeilToInt(dt*90));
            for (int i=0;i<steps && riding;i++)
            {
                Advance(dt/steps,move.x,move.z,jump && i==0);
                if (crashing) break;
            }
            if (!riding || crashing) return;
            PlaceBoard(dt);
            player.transform.position=board.position;
            track.emitting=grounded && !grinding;
            UpdateAudio(dt);
            if (track.emitting) SpraySand(dt);
            RecordRace();
        }

        void Advance(float dt,float steer,float throttle,bool jump)
        {
            StepRide(dt,steer,throttle,jump);
        }

        void LateUpdate()
        {
            if (!riding || !view || !board) return;
            if (!rig && rider)
            {
                rig=rider.GetComponentInChildren<Animator>();
                if (rig && rig.isHuman && rig.avatar && rig.avatar.isValid)
                {
                    rig.applyRootMotion=false;
                    rig.enabled=false;
                    head=rig.GetBoneTransform(HumanBodyBones.Head);
                    if (head) headRest=head.localRotation;
                    arms[0]=rig.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                    arms[1]=rig.GetBoneTransform(HumanBodyBones.RightUpperArm);
                    elbows[0]=rig.GetBoneTransform(HumanBodyBones.LeftLowerArm);
                    elbows[1]=rig.GetBoneTransform(HumanBodyBones.RightLowerArm);
                    for (int i=0;i<arms.Length;i++)
                        if (arms[i]) armRest[i]=arms[i].localRotation;
                    legs[0]=rig.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
                    legs[1]=rig.GetBoneTransform(HumanBodyBones.RightUpperLeg);
                    legs[2]=rig.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
                    legs[3]=rig.GetBoneTransform(HumanBodyBones.RightLowerLeg);
                    for (int i=0;i<legs.Length;i++)
                        if (legs[i]) rest[i]=legs[i].localRotation;
                }
                else rig=null;
            }
            if (crashing)
            {
                FollowCrash();
                return;
            }
            if (rig)
            {
                AnimateRider();
                // Look down the run and spread the arms for balance on turns and jumps.
                if (head)
                {
                    head.localRotation=headRest;
                    head.rotation=Quaternion.AngleAxis(-48f+lateral,board.up)*head.rotation;
                }
                for (int i=0;i<arms.Length;i++)
                {
                    if (!arms[i] || !elbows[i]) continue;
                    arms[i].localRotation=armRest[i];
                    float side=i==0 ? -1 : 1;
                    Vector3 reach=rider.right*side + rider.forward*.3f
                        + rider.up*((grounded ? -.65f : -.25f)-lateral*.035f*side);
                    if (grabbing && i==0) reach=board.position+board.right*.18f-arms[i].position;
                    arms[i].rotation=Quaternion.FromToRotation(elbows[i].position-arms[i].position,reach)*arms[i].rotation;
                }
                var hips=rig.GetBoneTransform(HumanBodyBones.Hips);
                var left=rig.GetBoneTransform(HumanBodyBones.LeftFoot);
                var right=rig.GetBoneTransform(HumanBodyBones.RightFoot);
                if (hips && left && right)
                {
                    float crouch=.72f+compression*.42f+tuckAmount*.52f+(grounded ? 0f : .12f);
                    for (int i=0;i<legs.Length;i++)
                    {
                        var bone=legs[i];
                        if (!bone) continue;
                        bone.localRotation=rest[i];
                        bone.rotation=Quaternion.AngleAxis((i<2 ? -32 : 47)*crouch,rider.right)*bone.rotation;
                    }
                    rider.position+=board.position+board.up*.085f-(left.position+right.position)*.5f;
                    FitFeet(left,right);
                }
            }
            Vector3 focus=board.position+Vector3.up*.94f;
            Vector3 forward=Heading(progress)*Vector3.forward;
            Vector3 desired=focus-forward*5.2f+Vector3.up*1.65f-transform.right*lateral*.04f;
            Vector3 ray=desired-focus;
            int hitCount=Physics.SphereCastNonAlloc(focus,.2f,ray.normalized,cameraHits,ray.magnitude,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            float distance=ray.magnitude;
            for (int i=0;i<hitCount;i++)
            {
                var hit=cameraHits[i];
                if (!hit.collider || hit.transform.IsChildOf(player.transform) || hit.transform.IsChildOf(board)) continue;
                distance=Mathf.Min(distance,hit.distance-.1f);
            }
            // A steep lip can intersect the trailing camera. Lift it clear of the rider.
            if (distance<3.2f) desired=focus-forward*2.7f+Vector3.up*3f;
            else desired=focus+ray.normalized*distance;
            FollowBoard(focus,forward,desired);
        }

        void Dismount(bool complete)
        {
            // Restore fog and hills before anything else.
            UpdateDesertHaze(false);
            if (!riding) return;
            riding=false;
            EndRace(complete);
            score.Stop();
            wind.Stop();
            scrape.Stop();
            impacts.Stop();
            score.volume=0;
            track.emitting=false;
            spray.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            grains.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            if (rider) Destroy(rider.gameObject);
            if (input) input.ClearMountedControl(this);
            if (view)
            {
                view.transform.SetLocalPositionAndRotation(cameraOffset,cameraRotation);
                view.fieldOfView=originalFov;
            }
            if (player)
            {
                player.transform.SetPositionAndRotation(Point(Mathf.Clamp(across,-12,12),progress)+Vector3.up*.18f,Heading(progress));
                player.enabled=true;
                player.ResetEarthGrounding();
            }
            if (motor) motor.enabled=true;
            if (weapons)
            {
                weapons.enabled=true;
                if (weapons.WeaponCamera) weapons.WeaponCamera.enabled=weaponView;
            }
            board.SetPositionAndRotation(Point(0,6)+Vector3.up*.1f,transform.rotation);
            if (!complete) result="Sandboard returned to the start";
            resultUntil=Time.unscaledTime+5;
        }

        internal static void SaveAnchor(ref Vector3 position,ref Quaternion rotation)
        {
            if (!Riding) return;
            position=course.safePosition;
            rotation=course.safeRotation;
        }

        void OnGUI()
        {
            DrawRaceHud();
        }

        void OnDisable() => Dismount(false);

        void OnDestroy()
        {
            if (course==this)
            {
                course=null;
                IsolatedTest=false;
            }
            foreach (var asset in owned) if (asset) Destroy(asset);
        }
    }
}

