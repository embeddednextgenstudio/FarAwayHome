using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Unity.FPS.Gameplay;
using TMPro;

namespace FarAwayHome.Gameplay
{
    public sealed class BeachConcert : MonoBehaviour
    {
        public AudioClip[] Songs;
        public GameObject SingerModel, AudienceModel, MaleAudienceModel;
        public FAHClubDanceProfile SingerDances, CrowdDances;
        [Range(4,12)] public int AudienceCount = 10;
        public float ActivationDistance = 100;
        public AudioSource Music { get; private set; }
        public int SongIndex { get; private set; }
        public int LeadSinger { get; private set; }
        public int AudienceSpawned { get; private set; }
        public bool Performing => actors && actors.activeSelf;
        public string TrackTitle => SongIndex == 0 ? "All Eyes on Me" : "Girlpower";
        LakeWaves lake;
        PlayerCharacterController player;
        GameObject actors;
        BeachConcertActor[] singers;
        Transform console;
        TextMeshPro title;
        AudioSource applause;
        float nextRange, started, nextApplause;
        bool prompt, pausedByRange;
        Material steel, black, cyan, gold;
        readonly List<Object> owned = new();
        readonly List<NavMeshDataInstance> navigation = new();
        readonly List<NavMeshLinkInstance> links = new();
        CompanionBedSleep homeTemplate;
        RuntimeAnimatorController companionController;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register() { SceneManager.sceneLoaded -= Loaded; SceneManager.sceneLoaded += Loaded; }
        internal static void Loaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != "Main_Scene" || FreeRoamSession.ShadowsLaunchRequested ||  FindAnyObjectByType<BeachConcert>()) return;
            var prefab = Resources.Load<BeachConcert>("HelixBeachConcert");
            if (prefab) Instantiate(prefab);
        }
        void Start()
        {
            lake = FindAnyObjectByType<LakeWaves>();
            if (!lake) { Destroy(gameObject); return; }
            name = "Helix Shore Sessions · Beach Concert";
            transform.SetParent(lake.transform, false);
            transform.localPosition = new Vector3(-122, .5f, 45);
            steel = Material("Stage alloy", new Color(.1f,.15f,.18f), .6f);
            black = Material("Stage charcoal", new Color(.025f,.03f,.04f));
            cyan = Material("Stage cyan", new Color(.08f,.7f,.8f), 0, true);
            gold = Material("Stage gold", new Color(.95f,.55f,.08f), 0, true);
            BuildStage();
            Music = gameObject.AddComponent<AudioSource>();
            Music.mute = !MarsScore.MusicEnabled;
            Music.playOnAwake = false; Music.spatialBlend = 1; Music.volume = .45f;
            Music.minDistance = 12; Music.maxDistance = 90; Music.dopplerLevel = 0;
            Music.rolloffMode = AudioRolloffMode.Linear;
            applause = gameObject.AddComponent<AudioSource>();
            applause.playOnAwake = false; applause.spatialBlend = 1; applause.minDistance = 8; applause.maxDistance = 55; applause.volume = .2f;
            applause.clip = CreateApplause();
            homeTemplate = FindObjectsByType<CompanionBedSleep>().FirstOrDefault(c => c.name == "MainHub_FemaleSoldier_Companion") ?? FindAnyObjectByType<CompanionBedSleep>();
            if (homeTemplate) companionController = homeTemplate.GetComponentInChildren<Animator>()?.runtimeAnimatorController;
            RegisterLocation(); BakeNavigation();
        }
        Material Material(string n, Color color, float metal = 0, bool emissive = false)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = n };
            m.SetColor("_BaseColor", color); m.SetFloat("_Metallic", metal); m.SetFloat("_Smoothness", .38f);
            if (emissive) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", color); }
            owned.Add(m); return m;
        }
        GameObject Box(string n, Vector3 p, Vector3 size, Material material, bool solid = true)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.name = n;
            g.transform.SetParent(transform, false); g.transform.localPosition = p; g.transform.localScale = size;
            g.GetComponent<Renderer>().sharedMaterial = material;
            if (!solid) Destroy(g.GetComponent<Collider>());
            return g;
        }
        void Label(string text, Vector3 p, float size)
        {
            var g = new GameObject(text); g.transform.SetParent(transform, false); g.transform.localPosition = p;
            var label = g.AddComponent<TextMeshPro>(); label.text = text; label.fontSize = size;
            label.alignment = TextAlignmentOptions.Center; label.color = new Color(.65f,.95f,1);
            label.textWrappingMode = TextWrappingModes.NoWrap; label.rectTransform.sizeDelta = new Vector2(18,3);
        }
        void BuildStage()
        {
            Box("Concert deck", new Vector3(0,.1f,0), new Vector3(18,.5f,8), steel);
            Box("Concert backdrop", new Vector3(0,2.8f,3.7f), new Vector3(18,5,.25f), black);
            Box("Canopy", new Vector3(0,5.5f,0), new Vector3(19,.2f,9), steel);
            for (int side=-1;side<=1;side+=2)
            {
                Box("Truss column",new Vector3(side*8.6f,2.8f,-3.5f),new Vector3(.25f,5.4f,.25f),steel);
                Box("PA speaker stack",new Vector3(side*7.6f,1.35f,-2.7f),new Vector3(1.1f,2,.85f),black);
                for(int i=0;i<3;i++) Box("Speaker grille",new Vector3(side*7.6f,.7f+i*.55f,-3.14f),new Vector3(.8f,.36f,.03f),steel,false);
                Box("Stage edge marker",new Vector3(side*8.8f,.43f,0),new Vector3(.08f,.06f,8),cyan,false);
            }
            Box("Stage front light strip",new Vector3(0,.43f,-3.9f),new Vector3(17,.06f,.08f),gold,false);
            // All lighting is local, without dynamic shadows or expensive laser volumes.
            for(int i=0;i<2;i++)
            {
                var g=new GameObject("Performer spotlight"); g.transform.SetParent(transform,false);
                g.transform.localPosition=new Vector3(i==0?-4:4,4.7f,-2);
                g.transform.LookAt(transform.TransformPoint(new Vector3(i==0?-3:3,1.2f,0)));
                var light=g.AddComponent<Light>();light.type=LightType.Spot;light.range=10;light.spotAngle=60;light.intensity=3;light.color=i==0?new Color(.4f,.8f,1):new Color(1,.7f,.3f);light.shadows=LightShadows.None;
            }
            Label("HELIX SHORE SESSIONS",new Vector3(0,4.45f,3.52f),7);
            Label("VESPER VALE   ×   NOVA SOL",new Vector3(0,3.45f,3.5f),4.5f);
            var board=new GameObject("Now performing");board.transform.SetParent(transform,false);board.transform.localPosition=new Vector3(0,2.6f,3.48f);
            title=board.AddComponent<TextMeshPro>();title.fontSize=3;title.alignment=TextAlignmentOptions.Center;title.rectTransform.sizeDelta=new Vector2(16,2);title.text="ALL EYES ON ME / GIRLPOWER";
            // Connect the original dock to the concert without cutting across the swim beach.
            var path = Box("North shore promenade", new Vector3(-8,.02f,-23), new Vector3(4,.24f,46), steel);
            var boardwalk = LakeResortWorld.CreateLakeSurface("Boardwalk", .19f, owned);
            LakeResortWorld.AddBoardwalkTop(path.transform, boardwalk, owned, false);
            console=Box("Concert song selector",new Vector3(-8,.95f,-8),new Vector3(.9f,1.5f,.45f),black).transform;
            Label("E / X · NEXT SONG",new Vector3(-8,2.1f,-8.3f),2);
        }
        void RegisterLocation()
        {
            var phone=FindAnyObjectByType<FieldTerminal>();if(!phone)return;
            var point=new GameObject("Concert arrival").transform;point.SetParent(transform,false);point.transform.SetLocalPositionAndRotation(new Vector3(-8,.22f,-23), Quaternion.identity);
            var list=new List<FieldTerminal.Location>(phone.Locations??System.Array.Empty<FieldTerminal.Location>());
            list.Add(new FieldTerminal.Location{Name="Helix Beach Concert",Point=point});phone.Locations=list.ToArray();
        }
        void SpawnActors()
        {
            actors=new GameObject("Concert performers and audience");actors.transform.SetParent(transform,false);
            singers=new BeachConcertActor[2];
            // Prefer known dressed companion models over UMA fallback models for the stage.
            var leadSingerModel = ResortHumanMotion.ClothedModel("Joy") ?? ResortHumanMotion.ClothedModel("Molly") ?? SingerModel;
            var population = FindAnyObjectByType<MarsUmaPopulation>();
            var women = new[]
            {
                ResortHumanMotion.ClothedModel("Molly"), ResortHumanMotion.ClothedModel("Adventurer 3"),
                ResortHumanMotion.ClothedModel("Gloria"), ResortHumanMotion.ClothedModel("Johannah"),
                ResortHumanMotion.ClothedModel("Adventurer 2"), ResortHumanMotion.ClothedModel("Heidi"),
                ResortHumanMotion.ClothedModel("Abena"), ResortHumanMotion.ClothedModel("Anne")
            };
            for(int i=0;i<1;i++) singers[i]=SpawnActor(leadSingerModel,
                new Vector3(i==0?-3:3,.36f,0),Quaternion.Euler(0,180,0),i==0?"Vesper Vale":"Nova Sol",true,i,true);
            var booked=new System.Collections.Generic.HashSet<GameObject>{leadSingerModel};
            int femaleIndex = 0;
            for(int i=0;i<AudienceCount;i++)
            {
                bool female = i % 3 != 0;
                if(i==4) continue;
                var prefab = female ? (femaleIndex<women.Length ? women[femaleIndex++] : null) :
                    (MaleAudienceModel ? MaleAudienceModel : ResortHumanMotion.PopulationModel(population, false, i / 3));
                if(!female && (!prefab || booked.Contains(prefab)))
                    prefab=ResortHumanMotion.PopulationModel(population,false,i/3);
                if(!prefab || HomeCompanionImports.ReservedForStory(prefab.name) || !booked.Add(prefab)) continue;
                string label = prefab && (prefab.name == "Joy" || prefab.name == "Molly")
                    ? prefab.name : "Shore fan " + (i + 1).ToString("00");
                var actor=SpawnActor(prefab,new Vector3((i%4-1.5f)*2.1f,-.12f,-13.5f-(i/4)*2.8f),Quaternion.identity,
                    label,false,i,female);
                if(actor)AudienceSpawned++;
            }
        }
        bool TryAudienceGround(Vector3 nominal, out Vector3 point)
        {
            point = nominal;
            float best = float.PositiveInfinity;
            foreach (var hit in Physics.RaycastAll(nominal + Vector3.up * .9f, Vector3.down, 2.4f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (hit.normal.y < .75f || hit.rigidbody || (actors && hit.transform.IsChildOf(actors.transform))) continue;
                float difference = Mathf.Abs(hit.point.y - nominal.y);
                if (difference >= best) continue;
                best = difference;
                point = hit.point + Vector3.up * .025f;
            }
            return best < float.PositiveInfinity;
        }

        BeachConcertActor SpawnActor(GameObject prefab, Vector3 at, Quaternion facing, string characterName, bool singer, int index, bool female)
        {
            if(!prefab)return null;
            var wrapper=new GameObject(characterName);wrapper.SetActive(false);wrapper.transform.SetParent(actors.transform,false);wrapper.transform.localPosition=at;wrapper.transform.localRotation=facing;
            if (!singer && TryAudienceGround(wrapper.transform.position, out var ground))
                wrapper.transform.position = ground;
            var visual=Instantiate(prefab,wrapper.transform,false);visual.name=characterName+" visual";
            ResortHumanMotion.PrepareVisual(visual);
            var animator=visual.GetComponentInChildren<Animator>(true);
            foreach(var renderer in visual.GetComponentsInChildren<Renderer>(true))
            {
                renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                if(singer)
                {
                    Color? tint=renderer.name.Contains("Camisole")?(index==0?new Color(.09f,.08f,.13f):new Color(.95f,.68f,.08f)):
                        renderer.name.Contains("Shorts")?new Color(.08f,.08f,.1f):renderer.name.Contains("Hair")?(index==0?new Color(.12f,.09f,.15f):new Color(.84f,.65f,.34f)):(Color?)null;
                    if(tint.HasValue){var block=new MaterialPropertyBlock();renderer.GetPropertyBlock(block);block.SetColor("_BaseColor",tint.Value);block.SetColor("_Color",tint.Value);renderer.SetPropertyBlock(block);}
                }
                else if(renderer.name.Contains("Camisole")||renderer.name.Contains("shirt"))
                {
                    var colors=new[]{new Color(.15f,.55f,.55f),new Color(.65f,.16f,.3f),new Color(.45f,.25f,.65f),new Color(.85f,.65f,.2f)};
                    var block=new MaterialPropertyBlock();renderer.GetPropertyBlock(block);block.SetColor("_BaseColor",colors[index%colors.Length]);renderer.SetPropertyBlock(block);
                }
            }
            var body=wrapper.AddComponent<CapsuleCollider>();body.height=1.8f;body.radius=.28f;body.center=Vector3.up*.9f;
            var motion=wrapper.AddComponent<BeachConcertActor>();motion.Owner=this;motion.Animator=animator;motion.Singer=singer;motion.SingerIndex=index;motion.Seed=713+index*19;motion.Dances=singer?SingerDances:CrowdDances;
            if (!singer) ResortHumanMotion.EnablePatronDialogue(wrapper, index, female,
                characterName is "Joy" or "Molly" ? characterName : null);
            if(female&&homeTemplate&&companionController)
            {
                var recruit=wrapper.AddComponent<MeridianRecruitable>();recruit.HomeTemplate=homeTemplate;recruit.CompanionController=companionController;recruit.ResidentId="Helix "+characterName;
                recruit.Role=singer?MeridianRecruitable.RecruitmentRole.Performer:MeridianRecruitable.RecruitmentRole.EventAudience;
            }
            wrapper.SetActive(true);return motion;
        }
        public GameObject CreateMicrophone(Transform parent)
        {
            var mic=GameObject.CreatePrimitive(PrimitiveType.Capsule);mic.name="Handheld vocal microphone";mic.transform.SetParent(parent,false);mic.transform.localScale=new Vector3(.045f,.105f,.045f);mic.GetComponent<Renderer>().sharedMaterial=black;Destroy(mic.GetComponent<Collider>());return mic;
        }
        public bool NextSong()
        {
            if (!Music || Songs == null || Songs.Length == 0) return false;
            for (int offset = 1; offset <= Songs.Length; offset++)
            {
                int index = (SongIndex + offset) % Songs.Length;
                if (!Songs[index]) continue;
                SongIndex = index;
                PlaySong();
                return true;
            }
            return false;
        }

        bool SingerAvailable(int index) =>
            singers != null && index >= 0 && index < singers.Length && singers[index] &&
            singers[index].gameObject.activeInHierarchy;

        void SelectLead(int preferred)
        {
            LeadSinger = SingerAvailable(preferred) ? preferred
                : singers == null ? -1 : System.Array.FindIndex(singers, singer => singer && singer.gameObject.activeInHierarchy);
        }

        void PlaySong()
        {
            if (!Music || Songs == null || SongIndex < 0 || SongIndex >= Songs.Length) return;
            if (!Songs[SongIndex])
            {
                NextSong();
                return;
            }
            Music.clip = Songs[SongIndex];
            Music.loop = false;
            Music.Play();
            started = Time.unscaledTime;
            SelectLead(SongIndex % 2);
            if (title) title.text = "NOW LIVE · " + TrackTitle.ToUpperInvariant();
            if (applause && Performing) applause.Play();
            nextApplause = Time.time + 6f;
        }

        void Update()
        {
            if(!lake||!Music)return;if(!player)player=FindAnyObjectByType<PlayerCharacterController>();if(!player)return;
            if(Time.unscaledTime>=nextRange)
            {
                nextRange=Time.unscaledTime+.5f;
                var camera=player.PlayerCamera;
                bool near=camera&&(camera.transform.position-transform.position).sqrMagnitude<ActivationDistance*ActivationDistance;
                if(near&&!actors){SpawnActors();PlaySong();}
                if(actors&&actors.activeSelf!=near)
                {
                    actors.SetActive(near);
                    if(near){if(pausedByRange)Music.UnPause();pausedByRange=false;}
                    else{Music.Pause();if(applause)applause.Stop();pausedByRange=true;}
                }
                prompt=near&&console&&player.enabled&&(player.transform.position-console.position).sqrMagnitude<12;
                if (!SingerAvailable(LeadSinger)) SelectLead(0);
            }
            if(!Performing)return;
            if(!Music.isPlaying&&!pausedByRange&&Music.clip&&Music.clip.loadState==AudioDataLoadState.Loaded&&Time.unscaledTime-started>2)NextSong();
            if(applause&&Time.time>=nextApplause){nextApplause=Time.time+Random.Range(18,30);applause.Play();}
            if(prompt&&!FieldTerminal.CapturesInput&&!PhotoMode.CapturesInput&&player.TryGetComponent<PlayerInputHandler>(out var input)&&input.CanProcessInput()&&
                (Keyboard.current?.eKey.wasPressedThisFrame==true||Gamepad.current?.buttonWest.wasPressedThisFrame==true))NextSong();
        }
        AudioClip CreateApplause()
        {
            const int rate=22050;var clip=AudioClip.Create("Original layered concert applause",rate*3,1,rate,false);var data=new float[rate*3];var random=new System.Random(912);
            for(int clap=0;clap<130;clap++){int start=random.Next(data.Length-rate/12);float gain=.04f+(float)random.NextDouble()*.06f;float smooth=0;for(int i=0;i<rate/12;i++){float noise=(float)(random.NextDouble()*2-1);smooth=smooth*.4f+noise*.6f;data[start+i]+=smooth*Mathf.Exp(-i/(rate*.009f))*gain;}}
            for(int i=0;i<data.Length;i++)data[i]=Mathf.Clamp(data[i],-.8f,.8f);clip.SetData(data,0);owned.Add(clip);return clip;
        }
        void BakeNavigation()
        {
            var sources=new List<NavMeshBuildSource>();foreach(var c in GetComponentsInChildren<BoxCollider>())if(c.enabled)sources.Add(new NavMeshBuildSource{shape=NavMeshBuildSourceShape.Box,transform=c.transform.localToWorldMatrix*Matrix4x4.Translate(c.center),size=c.size});
            var basin=lake.transform.Find("Martian lake shore and basin");var mesh=basin?basin.GetComponent<MeshCollider>():null;if(mesh)sources.Add(new NavMeshBuildSource{shape=NavMeshBuildSourceShape.Mesh,transform=basin.localToWorldMatrix,sourceObject=mesh.sharedMesh});
            var settings=NavMesh.GetSettingsByIndex(0);settings.overrideVoxelSize=true;settings.voxelSize=.18f;var data=NavMeshBuilder.BuildNavMeshData(settings,sources,new Bounds(transform.position+new Vector3(0,2,-20),new Vector3(32,12,60)),Vector3.zero,Quaternion.identity);
            if(data){owned.Add(data);navigation.Add(NavMesh.AddNavMeshData(data));links.Add(NavMesh.AddLink(new NavMeshLinkData{startPosition=lake.transform.TransformPoint(new Vector3(-123,.72f,-4)),endPosition=lake.transform.TransformPoint(new Vector3(-130,.69f,10)),width=2,bidirectional=true,agentTypeID=settings.agentTypeID,costModifier=-1}));}
        }
        void OnGUI(){if(prompt&&!FieldTerminal.CapturesInput&&!PhotoMode.CapturesInput)GUI.Box(new Rect((Screen.width-560)*.5f,Screen.height*.74f,560,36),"HELIX SHORE SESSIONS · "+TrackTitle+" · E / X next song");}
        void OnDisable(){if(Music)Music.Pause();if(applause)applause.Stop();}
        void OnDestroy(){foreach(var link in links)NavMesh.RemoveLink(link);foreach(var nav in navigation)if(nav.valid)nav.Remove();foreach(var item in owned)if(item)Destroy(item);}
    }
}
