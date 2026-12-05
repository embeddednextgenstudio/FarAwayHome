using System.Collections.Generic;
using TMPro;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FarAwayHome.Gameplay
{
    public sealed class SidonSurface : MonoBehaviour
    {
        // Existing ship saves and plotted routes use this key for the same sector.
        public const string SiteId = "sidon-valley";
        public static readonly Vector3 Landing = new(12800f,82f,11200f);
        const float Span = 700f, BaseOffset = 21f, VerticalSpan = 70f;
        const int HeightResolution = 129, PaintResolution = 128;
        static readonly Vector2 Lake = new(67f,110f);
        static SidonSurface instance;
        readonly List<Object> assets = new();
        PlayerCharacterController player;
        Camera surfaceCamera;
        Skybox cameraSky;
        Material previousSky;
        CameraClearFlags previousClear;
        bool createdSky, previousSkyEnabled;
        float nextCheck;

        public Material Sky { get; private set; }
        public Material Deck { get; private set; }
        public Material Accent { get; private set; }
        public Material OrbitSurface { get; private set; }

        public static bool Contains(Vector3 point) =>
            Mathf.Abs(point.x-Landing.x)<Span*.62f && Mathf.Abs(point.z-Landing.z)<Span*.62f;

        public static SidonSurface Ensure()
        {
            if(instance) return instance;
            if(SceneManager.GetActiveScene().name!="Main_Scene") return null;
            var panorama=Resources.Load<Texture2D>("Sidon/AlienLandscape");
            var stone=Resources.Load<Texture2D>("Sidon/ValleyStone");
            var panoramic=Shader.Find("Skybox/Panoramic");
            var lit=Shader.Find("Universal Render Pipeline/Lit");
            if(!panorama || !stone || !panoramic || !lit) return null;
            var root=new GameObject("Earth · Canopy Landing");
            root.transform.position=Landing;
            instance=root.AddComponent<SidonSurface>();
            instance.Build(panorama,stone,panoramic,lit);
            Physics.SyncTransforms();
            return instance;
        }

        static float TrailX(float z) => Mathf.Sin(z*.023f)*13f;
        static float LakeDistance(float x,float z) => new Vector2((x-Lake.x)/33f,(z-Lake.y)/47f).magnitude;
        static float Grid(int point,int count) => (point/(count-1f)-.5f)*Span;

        static float IndustryParcel(float x, float z)
        {
            if (!MarsInvasion.OnShadowsEarth) return 0f;
            float edge = Mathf.Max((Mathf.Abs(x + 126f) - 48f) / 18f, (Mathf.Abs(z) - 90f) / 22f);
            return 1f - Mathf.SmoothStep(0f, 1f, edge);
        }

        static float HeightAt(float x,float z)
        {
            float hills=(Mathf.PerlinNoise(x*.013f+71f,z*.013f+26f)-.46f)*16f+
                Mathf.PerlinNoise(x*.035f+9f,z*.035f+109f)*3.5f;
            float bank=Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.62f,1.32f,LakeDistance(x,z)));
            float height=Mathf.Lerp(-7.9f+hills*.17f,hills,bank);
            if(z>20f && z<190f)
                height=Mathf.Lerp(height,hills*.28f,1f-Mathf.SmoothStep(0f,1f,
                    Mathf.InverseLerp(2.5f,12f,Mathf.Abs(x-TrailX(z)))));
            height*=Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(29f,51f,new Vector2(x,z).magnitude));
            height += 19f * Mathf.Pow(Mathf.InverseLerp(226f, Span * .49f, Mathf.Max(Mathf.Abs(x), Mathf.Abs(z))), 2f);
            return Mathf.Lerp(height, 0f, IndustryParcel(x, z));
        }

        void Build(Texture2D panorama,Texture2D stone,Shader panoramic,Shader lit)
        {
            Sky=Own(new Material(panoramic) { name="Sidon panorama · Jungle Jim" });
            Sky.SetTexture("_MainTex",panorama);
            Sky.SetFloat("_Exposure",1f);
            Sky.SetFloat("_Mapping",1f);
            Sky.SetFloat("_ImageType",0f);
            Sky.SetFloat("_Rotation",28f);
            Sky.SetColor("_Tint",Color.grey);
            var terrestrial = Shader.Find("Skybox/Procedural");
            if (terrestrial)
            {
                Sky = Own(new Material(terrestrial) { name = "Canopy Landing blue sky" });
                Sky.SetFloat("_SunDisk", 0f);
                Sky.DisableKeyword("_SUNDISK_SIMPLE");
                Sky.DisableKeyword("_SUNDISK_HIGH_QUALITY");
                Sky.SetFloat("_AtmosphereThickness", 1.15f);
                Sky.SetFloat("_Exposure", 1.08f);
                Sky.SetColor("_SkyTint", new Color(.48f,.61f,.73f));
                Sky.SetColor("_GroundColor", new Color(.30f,.37f,.35f));
            }
            var data=Own(new TerrainData { name="Earth Canopy Landing surface",heightmapResolution=HeightResolution,
                alphamapResolution=PaintResolution,size=new Vector3(Span,VerticalSpan,Span) });
            var height=new float[HeightResolution,HeightResolution];
            for(int z=0;z<HeightResolution;z++)
                for(int x=0;x<HeightResolution;x++)
                    height[z,x]=(BaseOffset+HeightAt(Grid(x,HeightResolution),Grid(z,HeightResolution)))/VerticalSpan;
            data.SetHeights(0,0,height);
            data.terrainLayers=new[]
            {
                Layer(stone,"Valley moss",new Color(.53f,.62f,.34f),12f),
                Layer(stone,"Walking trail",new Color(.82f,.73f,.53f),9f),
                Layer(stone,"Earth valley stone",new Color(.46f,.51f,.49f),16f)
            };
            var weights=new float[PaintResolution,PaintResolution,3];
            for(int z=0;z<PaintResolution;z++)
            for(int x=0;x<PaintResolution;x++)
            {
                float a=Grid(x,PaintResolution),b=Grid(z,PaintResolution);
                float trail=b>-20f && b<184f ? 1f-Mathf.SmoothStep(0f,1f,
                    Mathf.InverseLerp(2f,6.5f,Mathf.Abs(a-TrailX(b)))) : 0f;
                float rock=Mathf.Clamp01((Mathf.PerlinNoise(a*.018f+80f,b*.018f+40f)-.49f)*1.8f);
                weights[z,x,2]=rock*(1f-trail);
                weights[z,x,1]=trail;
                weights[z,x,0]=1f-trail-weights[z,x,2];
            }
            data.SetAlphamaps(0,0,weights);
            var ground=Terrain.CreateTerrainGameObject(data);
            ground.name="Earth terrain and collision";
            ground.transform.SetParent(transform,false);
            ground.transform.localPosition=new Vector3(-Span*.5f,-BaseOffset,-Span*.5f);
            var terrain=ground.GetComponent<Terrain>();
            terrain.drawInstanced=true;
            terrain.heightmapPixelError=11f;
            var terrainShader=Shader.Find("Universal Render Pipeline/Terrain/Lit");
            if(terrainShader) terrain.materialTemplate=Own(new Material(terrainShader) { name="Earth terrain" });

            Deck=Paint(lit,"Survey outpost steel",new Color(.075f,.16f,.17f));
            OrbitSurface=Paint(lit,"Earth orbital surface",new Color(.37f,.60f,.38f));
            OrbitSurface.mainTexture=stone;
            Accent=Paint(lit,"Survey guidance lights",new Color(.17f,.75f,.66f));
            Accent.EnableKeyword("_EMISSION");
            Accent.SetColor("_EmissionColor",new Color(.10f,.45f,.39f));
            var water=Paint(lit,"Canopy Lake",new Color(.085f,.39f,.39f));
            water.SetFloat("_Smoothness",.91f);
            Shape(PrimitiveType.Cylinder,"Canopy Lake water",new Vector3(Lake.x,-2.45f,Lake.y),
                new Vector3(81f,.065f,115f),water,false);

            Sign("EARTH\nCANOPY LANDING",OnGround(12f,30f),2.7f);
            for(int i=0;i<8;i++)
            {
                float z=33f+i*17f;
                var at=OnGround(TrailX(z)-3.65f,z);
                Shape(PrimitiveType.Cube,"Trail marker",at+Vector3.up*.40f,new Vector3(.14f,.80f,.14f),Deck);
                Shape(PrimitiveType.Cube,"Trail marker light",at+Vector3.up*.81f,new Vector3(.21f,.12f,.21f),Accent,false);
            }
            // Grade the spur before the water, keeping the main trail and the landing rectangle clear.
            for(int i=0;i<4;i++)
            {
                var at=OnGround(13f+i*6.2f,86f+i*2.7f);
                Shape(PrimitiveType.Cube,"Lake spur marker",at+Vector3.up*.35f,new Vector3(.14f,.70f,.14f),Deck);
            }
            var lookout=OnGround(34f,98f)+Vector3.up*.32f;
            Shape(PrimitiveType.Cube,"Canopy Lake overlook",lookout+Vector3.down*.16f,new Vector3(8f,.32f,6f),Deck);
            Shape(PrimitiveType.Cube,"Lookout rail",lookout+new Vector3(3.9f,.65f,0),new Vector3(.14f,1.29f,5.9f),Deck);
            Sign("CANOPY LAKE",lookout+new Vector3(0,.08f,2.65f),2.15f);
            PlantValley(lit,stone);
        }

        static Vector3 OnGround(float x,float z) => new(x,HeightAt(x,z)+.02f,z);

        TerrainLayer Layer(Texture2D texture,string name,Color color,float tile) => Own(new TerrainLayer
        {
            name=name,diffuseTexture=texture,tileSize=Vector2.one*tile,
            diffuseRemapMax=new Vector4(color.r,color.g,color.b,1f),smoothness=.04f
        });

        void PlantValley(Shader lit,Texture2D stone)
        {
            var rock=Paint(lit,"Earth outcrop",new Color(.36f,.43f,.38f));
            rock.mainTexture=stone;
            var bark=Paint(lit,"Canopy bark",new Color(.29f,.21f,.13f));
            var green=Paint(lit,"Olive canopy",new Color(.39f,.50f,.17f));
            var teal=Paint(lit,"Blue-green canopy",new Color(.21f,.45f,.35f));
            var project = MarsInvasion.OnShadowsEarth ? Resources.Load<ShadowsWorldAssets>("ShadowsWorldAssets") : null;
            var treePrefab = project ? project.EarthTree : null;
            var canopy = treePrefab ? null : BuildCanopy();
            var treeMaterials = new Dictionary<Material, Material>();
            var random=new System.Random(6804);
            for(int i=0;i<112;i++)
            {
                float x=random.Next(-294,295),z=random.Next(-288,292);
                if(IndustryParcel(x,z) > .05f || x*x+z*z<48f*48f || LakeDistance(x,z)<1.28f ||
                   (z>14f && z<193f && Mathf.Abs(x-TrailX(z))<10f) ||
                   (x>4f && x<42f && z>77f && z<107f)) continue;
                var at=OnGround(x,z);
                float size=1.2f+(float)random.NextDouble()*4.3f;
                if(i%5==0)
                {
                    var boulder=Shape(PrimitiveType.Sphere,"Weathered boulder",at+Vector3.up*size*.15f,
                        new Vector3(size,size*.58f,size*.8f),rock);
                    boulder.localRotation=Quaternion.Euler(7f,i*37f,14f);
                    continue;
                }
                if (treePrefab)
                {
                    var imported = Instantiate(treePrefab, transform, false);
                    imported.name = "Canopy Landing fir";
                    var parts = imported.GetComponentsInChildren<Renderer>(true);
                    if (parts.Length > 0)
                    {
                        Bounds bounds = parts[0].bounds;
                        foreach (var part in parts) bounds.Encapsulate(part.bounds);
                        float scale = (6f + size * 1.9f) / Mathf.Max(.12f, bounds.size.y);
                        Vector3 bottom = bounds.center - transform.position - Vector3.up * bounds.extents.y;
                        imported.transform.localScale *= scale;
                        imported.transform.localRotation = Quaternion.Euler(0f, i * 79f, 0f);
                        imported.transform.localPosition = at - imported.transform.localRotation * (bottom * scale);
                        foreach (var part in parts)
                        {
                            part.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                            var slots = part.sharedMaterials;
                            for (int slot = 0; slot < slots.Length; slot++)
                            {
                                var original = slots[slot];
                                if (!original) continue;
                                if (!treeMaterials.TryGetValue(original, out var compatible))
                                {
                                    compatible = Own(new Material(lit) { name = original.name + " Canopy URP" });
                                    compatible.mainTexture = original.mainTexture;
                                    if (original.HasProperty("_Color")) compatible.color = original.GetColor("_Color");
                                    var normal = original.HasProperty("_BumpMap") ? original.GetTexture("_BumpMap") : null;
                                    if (normal)
                                    {
                                        compatible.SetTexture("_BumpMap", normal);
                                        compatible.EnableKeyword("_NORMALMAP");
                                    }
                                    if (original.name.Contains("Leaves"))
                                    {
                                        compatible.SetFloat("_AlphaClip", 1f);
                                        compatible.SetFloat("_Cutoff", .42f);
                                        compatible.SetFloat("_Cull", 0f);
                                        compatible.EnableKeyword("_ALPHATEST_ON");
                                        compatible.SetOverrideTag("RenderType", "TransparentCutout");
                                        compatible.renderQueue = 2450;
                                    }
                                    treeMaterials.Add(original, compatible);
                                }
                                slots[slot] = compatible;
                            }
                            part.sharedMaterials = slots;
                        }
                    }
                    continue;
                }

                var tree=new GameObject("Earth shade tree");
                tree.transform.SetParent(transform,false);
                tree.transform.localPosition=at;
                tree.transform.localRotation=Quaternion.Euler(0,i*79f,0);
                tree.transform.localScale=Vector3.one*(3.8f+size*1.36f);
                tree.AddComponent<MeshFilter>().sharedMesh=canopy;
                var view=tree.AddComponent<MeshRenderer>();
                view.sharedMaterials=new[]{bark,i%3==0?teal:green};
                view.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                var trunk=tree.AddComponent<CapsuleCollider>();
                trunk.center=new Vector3(0,.25f,0);
                trunk.radius=.095f;
                trunk.height=.50f;
            }
        }

        Mesh BuildCanopy()
        {
            var vertices=new List<Vector3>();
            var twigs=new List<int>();
            var leaves=new List<int>();
            void Tube(Vector3 start,Vector3 end,float r0,float r1)
            {
                Vector3 axis=(end-start).normalized;
                Vector3 side=Vector3.Cross(axis,Vector3.right).normalized;
                if(side.sqrMagnitude<.1f) side=Vector3.Cross(axis,Vector3.forward).normalized;
                Vector3 front=Vector3.Cross(axis,side).normalized;
                int first=vertices.Count;
                const int ring=6;
                for(int i=0;i<ring;i++)
                {
                    float angle=2f*Mathf.PI*i/ring;
                    Vector3 ray=side*Mathf.Cos(angle)+front*Mathf.Sin(angle);
                    vertices.Add(start+ray*r0);
                    vertices.Add(end+ray*r1);
                }
                for(int i=0;i<ring;i++)
                {
                    int a=first+2*i,b=first+2*((i+1)%ring);
                    twigs.AddRange(new[]{a,b,a+1,b,b+1,a+1});
                }
            }
            void Crown(Vector3 center,float spread,int seed)
            {
                const int ring=14;
                int start=vertices.Count;
                vertices.Add(center+Vector3.up*.14f);
                vertices.Add(center-Vector3.up*.07f);
                for(int i=0;i<ring;i++)
                {
                    float angle=2f*Mathf.PI*i/ring;
                    float radius=spread*(.91f+.09f*Mathf.Sin(i*4.7f+seed));
                    vertices.Add(center+new Vector3(Mathf.Cos(angle)*radius,.022f*Mathf.Cos(i*2.4f),Mathf.Sin(angle)*radius));
                }
                for(int i=0;i<ring;i++)
                {
                    int a=start+2+i,b=start+2+(i+1)%ring;
                    leaves.AddRange(new[]{start,b,a,start+1,a,b});
                }
            }
            Vector3 fork=new(.04f,.51f,.03f);
            Tube(new Vector3(0,-.06f,0),fork,.11f,.044f);
            Tube(fork,new Vector3(.02f,.93f,0),.049f,.017f);
            for(int i=0;i<5;i++)
            {
                float a=i*2f*Mathf.PI/5;
                var elbow=new Vector3(Mathf.Cos(a)*.21f,.68f,Mathf.Sin(a)*.21f);
                var tip=new Vector3(Mathf.Cos(a)*.39f,.82f+(i%3)*.035f,Mathf.Sin(a)*.39f);
                Tube(fork,elbow,.037f,.024f);
                Tube(elbow,tip,.025f,.01f);
                Crown(tip,.28f,i);
            }
            Crown(new Vector3(.02f,.98f,0),.49f,8);
            var mesh=Own(new Mesh { name="Earth tree canopy" });
            mesh.SetVertices(vertices);
            mesh.subMeshCount=2;
            mesh.SetTriangles(twigs,0);
            mesh.SetTriangles(leaves,1);
            mesh.RecalculateNormals();
            return mesh;
        }

        T Own<T>(T asset) where T:Object { assets.Add(asset); return asset; }
        Material Paint(Shader shader,string name,Color color) => Own(new Material(shader) { name=name,color=color });

        Transform Shape(PrimitiveType type,string label,Vector3 at,Vector3 size,Material material,bool solid=true)
        {
            var shape=GameObject.CreatePrimitive(type);
            shape.name=label;
            shape.transform.SetParent(transform,false);
            shape.transform.localPosition=at;
            shape.transform.localScale=size;
            shape.GetComponent<Renderer>().sharedMaterial=material;
            shape.GetComponent<Collider>().enabled=solid;
            return shape.transform;
        }

        void Sign(string label,Vector3 at,float size)
        {
            Shape(PrimitiveType.Cube,"Survey sign backing",at+Vector3.up*1.31f,new Vector3(3.6f,.82f,.13f),Deck);
            var sign=new GameObject(label).AddComponent<TextMeshPro>();
            sign.transform.SetParent(transform,false);
            sign.transform.localPosition=at+new Vector3(0,1.31f,-.079f);
            sign.rectTransform.sizeDelta=new Vector2(3.55f,.79f);
            sign.alignment=TextAlignmentOptions.Center;
            sign.fontSize=size;
            sign.color=new Color(.69f,.96f,.87f);
            sign.text=label;
        }

        void Update()
        {
            if(Time.unscaledTime<nextCheck) return;
            nextCheck=Time.unscaledTime+.16f;
            if(!player) player=FindAnyObjectByType<PlayerCharacterController>();
            var camera=player && Contains(player.transform.position) ? player.PlayerCamera : null;
            if(camera!=surfaceCamera)
            {
                RestoreCamera();
                if(camera) ApplyCamera(camera);
            }
            if(!camera || !player.isActiveAndEnabled || player.IsDead) return;
            var local=player.transform.position-Landing;
            if(Mathf.Abs(local.x)<Span*.48f && Mathf.Abs(local.z)<Span*.48f && local.y> -20f) return;
            var session=FindAnyObjectByType<FreeRoamSession>();
            if(!session) return;
            session.TravelOnMars(Landing+new Vector3(-13f,.1f,-4f),Quaternion.identity);
            session.Notify("Back at Canopy Landing on Earth.");
        }

        void ApplyCamera(Camera camera)
        {
            surfaceCamera=camera;
            previousClear=camera.clearFlags;
            cameraSky=camera.GetComponent<Skybox>();
            createdSky=!cameraSky;
            if(createdSky) cameraSky=camera.gameObject.AddComponent<Skybox>();
            previousSky=cameraSky.material;
            previousSkyEnabled=cameraSky.enabled;
            cameraSky.material=Sky;
            cameraSky.enabled=true;
            camera.clearFlags=CameraClearFlags.Skybox;
        }

        void RestoreCamera()
        {
            if(surfaceCamera) surfaceCamera.clearFlags=previousClear;
            if(cameraSky)
            {
                cameraSky.material=previousSky;
                cameraSky.enabled=!createdSky && previousSkyEnabled;
                if(createdSky) Destroy(cameraSky);
            }
            cameraSky=null;
            surfaceCamera=null;
        }

        void OnDestroy()
        {
            RestoreCamera();
            if(instance==this) instance=null;
            foreach(var asset in assets)
                if(asset)
                {
                    if(Application.isPlaying) Destroy(asset);
                    else DestroyImmediate(asset);
                }
        }
    }
}

