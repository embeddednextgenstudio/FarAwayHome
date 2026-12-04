using System.Collections.Generic;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    public sealed class VenuePatrons : MonoBehaviour
    {
        public GameObject[] Avatars;
        public Transform[] Seats;
        public Transform ServicePath;
        public AnimationClip Walk;
        public bool CampfireConversation;
        int conversation, turn;
        float nextLine, captionUntil, greetingUntil;
        string caption;
        static readonly string[][] CampfireLines = {
            new[]{"I never thought I would sit beside a lake on Mars.","Neither did I. My family back on Earth still thinks I live in a pressure suit.","Send them a picture of this place.","Maybe tomorrow. Tonight I just want to enjoy the fire."},
            new[]{"Anyone else love the sound of rain on the lake?","Only when I am not walking home in it.","At least the fire is keeping us warm.","We should bring something hot to drink next time."},
            new[]{"How was your shift today?","Long. I spent half of it fixing a faulty air circulation unit.","Sounds like you earned a night off.","That is exactly why I came here."},
            new[]{"Do you ever miss Earth?","Sometimes. Mostly the little things, like trees outside my window.","I miss the ocean. This lake comes pretty close, though.","Give Mars a few more years. We are building something good here."},
            new[]{"The city looks beautiful from here at night.","Funny how different it feels when you are not rushing to work.","We should make this a regular thing.","Agreed. Same place next week?"},
            new[]{"I heard the pilots have been busy lately.","I hope they all get home safely.","Everyone deserves a quiet evening once in a while.","Here is to quiet evenings."}
        };
        MountedVehicleCrew socialSpeaker;
        AudioSource campfireVoice;
        CompanionAudioLipSync campfireLip;
        void StopCampfireVoice()
        {
            if(campfireVoice)campfireVoice.Stop();
            if(campfireLip)campfireLip.StopVoice();
            campfireVoice=null;campfireLip=null;
        }
        float SpeakCampfire(MountedVehicleCrew speaker,int slot,string line)
        {
            StopCampfireVoice();
            string key;
            using(var sha=System.Security.Cryptography.SHA256.Create())
                key=System.BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(line))).Replace("-","").ToLowerInvariant();
            var clip=Resources.Load<AudioClip>("CampfireVoiceV2/"+slot+"/"+key);
            if(!clip)return 0;
            var actor=speaker.Driver;
            var host=actor.transform.Find("Campfire speech");
            if(!host)
            {
                host=new GameObject("Campfire speech").transform;
                host.SetParent(actor.transform,false);
                host.localPosition=Vector3.up*1.3f;
            }
            if(speaker.DriverHead)host.position=speaker.DriverHead.position;
            campfireVoice=host.GetComponent<AudioSource>();
            if(!campfireVoice)campfireVoice=host.gameObject.AddComponent<AudioSource>();
            campfireVoice.playOnAwake=false;campfireVoice.loop=false;
            campfireVoice.pitch = 1f;
            campfireVoice.dopplerLevel = 0f;
            campfireVoice.spatialBlend=1;campfireVoice.minDistance=2;campfireVoice.maxDistance=14;
            campfireVoice.rolloffMode=AudioRolloffMode.Linear;campfireVoice.volume=.85f;
            campfireLip=actor.GetComponentInChildren<CompanionAudioLipSync>(true);
            if(!campfireLip)campfireLip=actor.AddComponent<CompanionAudioLipSync>();
            campfireLip.enabled=true;
            campfireVoice.clip=clip;campfireVoice.Play();
            campfireLip.NotifyVoiceStarted(campfireVoice,clip);
            return clip.length;
        }
        internal Transform FindCampfireGuest(Vector3 from, float range)
        {
            if (!CampfireConversation || (campfireVoice && campfireVoice.isPlaying) || Time.unscaledTime < greetingUntil)
                return null;

            Transform guest = null;
            float closest = range * range;
            foreach (var patron in patrons)
            {
                if (!patron.Driver) continue;
                float distance = (patron.Driver.transform.position - from).sqrMagnitude;
                if (distance < 1.6f * 1.6f || distance >= closest) continue;
                closest = distance;
                guest = patron.Driver.transform;
            }
            return guest;
        }

        internal void PauseForResidentGreeting(float seconds)
        {
            greetingUntil = Time.unscaledTime + seconds;
            nextLine = Mathf.Max(nextLine, greetingUntil);
            caption = null;
        }

        void TickCampfire()
        {
            if (!CampfireConversation || Time.unscaledTime < greetingUntil) return;
            var camera=Camera.main;
            if(!camera || (camera.transform.position-transform.position).sqrMagnitude>144f || patrons.Count<2 || MarsInvasion.CapturesInput || PhotoMode.CapturesInput || DialogueCloseUp.IsActive)
            { StopCampfireVoice(); caption=null; nextLine=Time.unscaledTime+3f; return; }
            if(Time.unscaledTime<nextLine)return;
            var lines=CampfireLines[conversation];
            bool female = turn%2==1;
            var matching = patrons.FindAll(crew => {
                var avatar = crew.Driver ? crew.Driver.GetComponentInChildren<UMA.CharacterSystem.DynamicCharacterAvatar>(true) : null;
                string race = avatar ? avatar.activeRace.name : null;
                return !string.IsNullOrEmpty(race) && (race.IndexOf("female",System.StringComparison.OrdinalIgnoreCase)>=0)==female;
            });
            if(matching.Count==0){nextLine=Time.unscaledTime+3f; if(++turn>=lines.Length){turn=0;conversation=(conversation+1)%CampfireLines.Length;} return;}
            var speaker=matching[(turn/2)%matching.Count];
            if(!speaker.Driver){nextLine=Time.unscaledTime+2f;return;}
            socialSpeaker=speaker;
            string line=lines[turn];
            caption="Guest "+(patrons.IndexOf(speaker)+1)+": "+line;
            float duration=Mathf.Max(Mathf.Clamp(line.Length*.065f,3.2f,8f),SpeakCampfire(speaker,turn+1,line)+.2f);
            captionUntil=Time.unscaledTime+duration;
            nextLine=captionUntil+1.2f;
            if(++turn>=lines.Length){turn=0;conversation=(conversation+1)%CampfireLines.Length;nextLine+=18f;}
        }
        readonly Dictionary<MountedVehicleCrew,GameObject> snacks=new();
        readonly List<Material> snackMaterials=new();
        Material SnackMaterial(Color color)
        {
            var shader=Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m=new Material(shader);m.color=color;snackMaterials.Add(m);return m;
        }
        void SnackPart(Transform parent,PrimitiveType type,Vector3 position,Vector3 scale,Material material,float angle=0)
        {
            var go=GameObject.CreatePrimitive(type);go.transform.SetParent(parent,false);
            go.transform.localPosition=position;go.transform.localScale=scale;
            go.transform.localRotation=Quaternion.Euler(0,0,angle);
            go.GetComponent<Renderer>().sharedMaterial=material;
            var collider=go.GetComponent<Collider>();collider.enabled=false;Destroy(collider);
        }
        GameObject Snack(MountedVehicleCrew crew,bool banana)
        {
            if(snacks.TryGetValue(crew,out var existing)&&existing)return existing;
            if(!crew.Driver)return null;
            var animator=crew.Driver.GetComponentInChildren<Animator>();
            if(!animator||!animator.isHuman)return null;
            var hand=animator.GetBoneTransform(HumanBodyBones.RightHand);
            if(!hand)return null;
            var go=new GameObject(banana?"Peeled banana":"Marshmallow roasting stick");
            go.transform.SetParent(hand,false);
            var scale=hand.lossyScale;
            go.transform.localScale=new Vector3(1/Mathf.Max(.001f,Mathf.Abs(scale.x)),1/Mathf.Max(.001f,Mathf.Abs(scale.y)),1/Mathf.Max(.001f,Mathf.Abs(scale.z)));
            if(banana)
            {
                var fruit=SnackMaterial(new Color(.98f,.89f,.63f));var peel=SnackMaterial(new Color(.96f,.72f,.08f));
                SnackPart(go.transform,PrimitiveType.Capsule,new Vector3(0,.095f,0),new Vector3(.029f,.065f,.029f),fruit,-12);
                SnackPart(go.transform,PrimitiveType.Capsule,new Vector3(.026f,.035f,0),new Vector3(.017f,.039f,.014f),peel,38);
                SnackPart(go.transform,PrimitiveType.Capsule,new Vector3(-.026f,.035f,0),new Vector3(.017f,.039f,.014f),peel,-38);
            }
            else
            {
                SnackPart(go.transform,PrimitiveType.Cylinder,new Vector3(0,.12f,0),new Vector3(.009f,.15f,.009f),SnackMaterial(new Color(.32f,.17f,.07f)));
                SnackPart(go.transform,PrimitiveType.Capsule,new Vector3(0,.27f,0),new Vector3(.045f,.035f,.045f),SnackMaterial(new Color(.98f,.93f,.84f)));
            }
            snacks[crew]=go;return go;
        }
        readonly Dictionary<MountedVehicleCrew,int> snackBites=new();
        readonly Dictionary<MountedVehicleCrew,int> snackCycles=new();
        float nextSocialPose;
        void LateUpdate()
        {
            if(!CampfireConversation || Time.timeScale<=0 || Time.time<nextSocialPose)return;
            var camera=Camera.main;
            if(camera && (camera.transform.position-transform.position).sqrMagnitude>65f*65f)return;
            nextSocialPose=Time.time+1f/20f;
            bool talking=Time.unscaledTime<captionUntil && !string.IsNullOrEmpty(caption);
            for(int i=0;i<patrons.Count;i++)
            {
                var crew=patrons[i];
                float phase=Time.time+i*2.37f;
                float gesture=talking && crew==socialSpeaker ? .55f+.45f*Mathf.Sin(phase*1.3f) : .04f;
                Vector3 focus=talking && socialSpeaker!=null && socialSpeaker!=crew && socialSpeaker.DriverHead
                    ? socialSpeaker.DriverHead.position : transform.position+Vector3.up*.8f;
                bool banana=i%2==1;
                float snackTime=Mathf.Repeat(Time.time+i*9.7f,43f);
                bool eating=snackTime<8f && !(talking && crew==socialSpeaker);
                int cycle=Mathf.FloorToInt((Time.time+i*9.7f)/43f);
                if(!snackCycles.TryGetValue(crew,out int previousCycle)||previousCycle!=cycle)
                {snackCycles[crew]=cycle;snackBites[crew]=0;}
                float biteTime=snackTime<4f?snackTime:snackTime-4f;
                int biteIndex=snackTime<4f?1:2;
                float bite=eating?Mathf.SmoothStep(0,1,Mathf.Clamp01((biteTime-.5f)/.9f))*Mathf.SmoothStep(0,1,Mathf.Clamp01((2.5f-biteTime)/.7f)):0;
                var prop=eating?Snack(crew,banana):null;
                if(snacks.TryGetValue(crew,out var food)&&food)food.SetActive(eating);
                if(prop && prop.transform.childCount>(banana?0:1))
                {
                    var edible=prop.transform.GetChild(banana?0:1);
                    float remaining=1f-.22f*snackBites[crew];
                    edible.localScale=banana?new Vector3(.029f,.065f*remaining,.029f):new Vector3(.045f*remaining,.035f*remaining,.045f*remaining);
                    edible.localPosition=banana?new Vector3(0,.095f-.065f*(1-remaining),0):new Vector3(0,.27f,0);
                }
                crew.SocialPose(focus,eating?0:gesture,phase,0,prop?bite:0,banana);
                if(eating && prop && crew.SnackContact && biteTime>=1.55f && snackBites[crew]<biteIndex)
                    snackBites[crew]=biteIndex;
                if(crew.Driver)
                {
                    var lip=crew.Driver.GetComponentInChildren<CompanionAudioLipSync>(true);
                    if(!lip && eating)lip=crew.Driver.AddComponent<CompanionAudioLipSync>();
                    if(lip)
                    {
                        if(eating)lip.enabled=true;
                        bool chewing=eating && snackBites[crew]>=biteIndex && biteTime>1.55f;
                        float chew=crew.SnackContact && !chewing?.32f:.04f+.13f*(.5f+.5f*Mathf.Sin(snackTime*10f));
                        lip.SetGumMouth(eating && (crew.SnackContact||chewing)?chew:(float?)null);
                    }
                }
            }
        }
        void OnGUI()
        {
            if(!CampfireConversation || string.IsNullOrEmpty(caption) || Time.unscaledTime>=captionUntil || MarsInvasion.CapturesInput || PhotoMode.CapturesInput || DialogueCloseUp.IsActive)return;
            var style=new GUIStyle(GUI.skin.box){alignment=TextAnchor.MiddleCenter,wordWrap=true,fontSize=16};
            float width=Mathf.Min(Screen.width*.72f,780f);
            GUI.Box(new Rect((Screen.width-width)*.5f,Screen.height*.78f,width,54f),caption,style);
        }
        readonly List<MountedVehicleCrew> patrons=new();
        GameObject server;
        float nextCheck;
        LeisureVenue venue;

        void Awake()=>venue=GetComponentInChildren<LeisureVenue>();

        internal void BeginVisit()
        {
            if(patrons.Count==0)Spawn();
        }

        void Update()
        {
            if (Time.unscaledTime>=nextCheck)
            {
                nextCheck=Time.unscaledTime+.8f;
                var camera=Camera.main;
                float distance=camera?(camera.transform.position-transform.position).sqrMagnitude:100000f;
                bool attending=venue&&venue.InUse;
                if (patrons.Count == 0 && (CampfireConversation || attending || distance < 36f * 36f))
                    Spawn();
                else if (!CampfireConversation && !attending && distance > 47f * 47f && patrons.Count > 0)
                    Release();
            }
            foreach(var crew in patrons) crew.UpdateSeating();
            TickCampfire();
        }

        void Spawn()
        {
            if(Avatars==null || Avatars.Length==0 || Seats==null) return;
            for(int i=0;i<Seats.Length;i++)
            {
                if(!Seats[i])continue;
                var crew=new MountedVehicleCrew();
                crew.Board(Avatars[i%Avatars.Length],new VehicleSeatPose
                {
                    Seat=Seats[i],LeftHand=new Vector3(-.19f,.02f,.31f),RightHand=new Vector3(.16f,.03f,.31f),
                    LeftFoot=new Vector3(-.15f,-.55f,.36f),RightFoot=new Vector3(.15f,-.55f,.38f),Lean=5f
                },default,transform.position,playerDriver:false);
                if (CampfireConversation && crew.Driver)
                {
                    // These four seated avatars stay visible while the player circles the fire.
                    // UMA distance changes can rebuild the skinned mesh during a conversation.
                    foreach (var lod in crew.Driver.GetComponentsInChildren<UMA.Examples.UMASimpleLOD>(true))
                        lod.enabled = false;
                    foreach (var lod in crew.Driver.GetComponentsInChildren<LODGroup>(true))
                        lod.ForceLOD(0);
                }
                patrons.Add(crew);
            }
            if(ServicePath && Walk && Walk.isHumanMotion)
            {
                server=Instantiate(Avatars[0],ServicePath);
                server.name="Restaurant server";
                var visitor=server.AddComponent<ParkVisitor>();
                visitor.Park=ServicePath;visitor.Motion=Walk;visitor.Speed=.58f;
                visitor.PathRadii=new Vector2(1.15f,.45f);
            }
        }

        void Release()
        {
            StopCampfireVoice();
            foreach(var food in snacks.Values)if(food){food.SetActive(false);Destroy(food);}
            foreach(var crew in patrons)crew.Exit(transform,transform.position);
            patrons.Clear();socialSpeaker=null;
            snacks.Clear();snackBites.Clear();snackCycles.Clear();foreach(var material in snackMaterials)if(material)Destroy(material);snackMaterials.Clear();
            caption=null;turn=0;nextLine=Time.unscaledTime+4f;
            if(server)Destroy(server);
        }
        void OnDisable()=>Release();
    }
}
