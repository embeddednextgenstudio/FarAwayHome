using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
using UMA;
using UMA.CharacterSystem;

namespace FarAwayHome.Gameplay.Social
{
    public sealed class SocialResidentActor : MonoBehaviour
    {
        public string ResidentId;
        public Transform Home, Entrance, Work, Leisure;
        public string CurrentActivity {get;private set;}="At home";
        public Vector3 Destination {get;private set;}
        public bool HasCompletePath {get;private set;}
        public Animator Body {get;private set;}
        public AudioSource Voice {get;private set;}
        public CompanionAudioLipSync Lips {get;private set;}
        public ResidentProfile Profile => familyProfile ?? SocialResidents.Find(ResidentId);
        ResidentProfile familyProfile;
        public bool AtHome=>Home&&(transform.position-Home.position).sqrMagnitude<2.5f;
        public bool ForceHome;
        SocialWorld world;
        NavMeshAgent agent;
        NavMeshPath path;
        DynamicCharacterAvatar avatar;
        PenalColonyActor motion;
        GameObject visual;
        bool customized, ready;
        bool customizePending,bindPending;
        int applyAfterFrame;
        float nextRoute;
        float nextProgress;
        Vector3 progressPosition;
        int stalledChecks;
        float callUntil;
        Transform handset;
        CompanionRinseMotion.Limb phoneArm;
        float photographUntil;
        readonly Dictionary<Material,Material> materials=new();
        public void Initialize(SocialWorld owner,string id,Transform home,Transform entrance,Transform work,Transform leisure,
            ResidentProfile customProfile = null, GameObject customModel = null, bool female = false)
        {
            world=owner;ResidentId=id;familyProfile=customProfile;Home=home;Entrance=entrance;Work=work;Leisure=leisure;
            var identity=gameObject.AddComponent<SocialIdentity>();identity.Id=id;identity.DisplayName=Profile.Name;identity.Resident=this;identity.Female=female;
            var capsule=gameObject.AddComponent<CapsuleCollider>();capsule.center=Vector3.up*.9f;capsule.height=1.8f;capsule.radius=.28f;
            var health=gameObject.AddComponent<Unity.FPS.Game.Health>();health.MaxHealth=100;
            gameObject.AddComponent<Unity.FPS.Game.Damageable>();
            health.OnDamaged+=(amount,source)=>world.ObserveDamage(identity,source);
            CivilianMedicalResponse.Attach(gameObject);
            agent=gameObject.AddComponent<NavMeshAgent>();agent.enabled=false;agent.radius=.38f;agent.obstacleAvoidanceType=ObstacleAvoidanceType.HighQualityObstacleAvoidance;agent.height=1.85f;agent.speed=1.7f;agent.acceleration=4;agent.angularSpeed=180;agent.autoRepath=true;agent.avoidancePriority=25+SocialLedger.StableHash(id)%50;agent.stoppingDistance=.5f;
            path=new NavMeshPath();Voice=gameObject.AddComponent<AudioSource>();Voice.playOnAwake=false;Voice.spatialBlend=1;Voice.minDistance=2;Voice.maxDistance=18;Voice.volume=.8f;
            var model = customModel;
            if (!model)
            {
                int slot = System.Array.FindIndex(SocialResidents.All, profile => profile.Id == ResidentId);
                var population = FindAnyObjectByType<MarsUmaPopulation>();
                model = slot >= 0 && slot % 3 != 0 ? ResortHumanMotion.PopulationModel(population, false, slot / 3) : owner.MaleModel;
                if (!model) model = owner.MaleModel;
            }
            visual=Instantiate(model,transform,false);visual.name=Profile.Name+" · resident model";
            visual.transform.localScale=Vector3.one*Mathf.Clamp(visual.transform.localScale.x,.90f,.95f);
            HeroCelLighting.Attach(visual);
            ImportedFPSLibrary.RemoveAuthoringCameras(visual);
            foreach(var c in visual.GetComponentsInChildren<Collider>(true))c.enabled=false;
            avatar=visual.GetComponent<DynamicCharacterAvatar>();
            if(avatar)avatar.OnCharacterUpdated+=Built;
            else BindBody();
            GoTo(home.position,"At home");
            if (familyProfile == null) ResidentDog.Attach(this, world);
        }
        void Built(UMAData data)
        {
            // UMA is still completing its generation transaction inside this callback.
            // Queue work; rebuilding or replacing its Animator here invalidates generator state.
            applyAfterFrame=Time.frameCount+2;
            if(!customized)
            {
                customized=true;
                customizePending=true;
            }
            else bindPending=true;
        }
        void Customize()
        {
            int seed=SocialLedger.StableHash(ResidentId);
            var dna=avatar.GetDNA();
            foreach(string key in new[]{"headWidth","noseWidth","noseSize","jawsSize","eyeSize","chinPronounced",
                "upperWeight","lowerWeight","upperMuscle","lowerMuscle","neckThickness","height","lipsSize","cheekSize","earSize"})
                if(dna.TryGetValue(key,out var setter))setter.Set(key=="height"?.42f:.31f+(SocialLedger.StableHash(ResidentId+key)%39)/100f);
            Color[] skin={new(.88f,.70f,.59f),new(.63f,.43f,.30f),new(.37f,.22f,.14f),new(.76f,.55f,.40f)};
            avatar.SetColorValue("Skin",skin[seed%skin.Length]);
            avatar.SetColorValue("Hair",Color.Lerp(new Color(.025f,.02f,.015f),new Color(.42f,.27f,.12f),(seed%6)/5f));
            bindPending=false;avatar.BuildCharacter(true,true);
        }
        void BindBody()
        {
            Body=visual.GetComponentInChildren<Animator>();if(!Body||!Body.isHuman)return;
            if(motion)Destroy(motion);
            motion=gameObject.AddComponent<PenalColonyActor>();
            motion.Bind(Body,world.Locomotion.Idle,world.Locomotion.Walk,null, groundFeet: true);
            Body.cullingMode=AnimatorCullingMode.CullUpdateTransforms;
            Body.fireEvents=false;Body.applyRootMotion=false;
            if(!Lips)Lips=visual.AddComponent<CompanionAudioLipSync>();
            Lips.VoiceSource=Voice;Lips.AudioSensitivity=7;Lips.MaxJawDegrees=10;
            foreach(var t in visual.GetComponentsInChildren<Transform>(true))
                if(t.name.ToLowerInvariant().Contains("jaw")&&!t.name.ToLowerInvariant().Contains("upper")){Lips.Jaw=t;break;}
            int index=System.Array.FindIndex(SocialResidents.All,x=>x.Id==ResidentId);
            var block=new MaterialPropertyBlock();
            foreach(var r in visual.GetComponentsInChildren<Renderer>(true))
            {
                r.gameObject.layer=0;
                if(!r.name.Contains("UMA"))continue;
                // Avatar skin/hair are DNA/color driven; retain the outfit's authored textures.
                for(int m=0;m<r.sharedMaterials.Length;m++)
                {
                    string n=r.sharedMaterials[m]?r.sharedMaterials[m].name.ToLowerInvariant():"";
                    if(!(n.Contains("jacket")||n.Contains("shirt")))continue;
                    block.Clear();block.SetColor("_BaseColor",Color.HSVToRGB(index < 0 ? (SocialLedger.StableHash(ResidentId) % 17) / 17f : index/10f,.32f,.75f));r.SetPropertyBlock(block,m);
                }
            }
            ready=true;
            if(Body.GetBoneTransform(HumanBodyBones.RightHand))phoneArm=new CompanionRinseMotion.Limb(Body,HumanBodyBones.RightUpperArm,HumanBodyBones.RightLowerArm,HumanBodyBones.RightHand);
        }
        public void Speak(string line,AudioClip clip=null,bool phone=false)
        {
            world.Subtitle(Profile.Name+": "+line,6);
            if(clip&&Voice){Voice.spatialBlend=phone?0:1;Voice.clip=clip;Voice.Play();if(Lips)Lips.NotifyVoiceStarted(Voice,clip);}
        }
        public void GoTo(Vector3 point,string activity)
        {if(CivilianEvacuation.IsAlarmed(transform)||PrivateResidence.Contains(point))return;if((Destination-point).sqrMagnitude<.04f&&CurrentActivity==activity)return;Destination=point;CurrentActivity=activity;nextRoute=0;if(agent.enabled&&agent.isOnNavMesh)agent.isStopped=false;}
        public void SetCalling(float seconds)
        {
            callUntil=Time.time+seconds;
            EnsureHandset();
        }
        internal void SetPhotographing()
        {
            if(Time.time<callUntil) return;
            photographUntil=Time.time+2.1f;
            EnsureHandset();
        }
        void EnsureHandset()
        {
            if(!handset&&Body)
            {
                var hand=Body.GetBoneTransform(HumanBodyBones.RightHand);if(!hand)return;
                var phone=GameObject.CreatePrimitive(PrimitiveType.Cube);phone.name="Resident phone";Destroy(phone.GetComponent<Collider>());
                handset=phone.transform;handset.SetParent(hand,false);handset.localPosition=new Vector3(0,.06f,.015f);handset.localScale=new Vector3(.055f,.115f,.012f);
            }
        }
        void Update()
        {
            if (FarAwayHome.Gameplay.MarsInvasion.RemoteBattle) return;
            if(CityStreet.Hopping(transform))return;
            if(Time.frameCount>=applyAfterFrame)
            {
                if(customizePending){customizePending=false;Customize();}
                else if(bindPending){bindPending=false;BindBody();}
            }
            phoneArm?.Restore();
            if(!world||!Home)return;
            if (CivilianEvacuation.Tick(transform, agent, out float escapeSpeed))
            {
                CurrentActivity = escapeSpeed > .1f ? "Fleeing the attack" : "Sheltering";
                callUntil = photographUntil = 0f;
                if (ready && motion) motion.SetLocomotion(escapeSpeed);
                nextRoute = 0f;
                return;
            }
            if (PrivateResidence.MoveOutside(transform, agent)) nextRoute = 0;
            if(agent.enabled && agent.isOnNavMesh && Time.time>=nextProgress)
            {
                nextProgress=Time.time+1f;
                bool moving=agent.hasPath && !agent.pathPending && !agent.isStopped && agent.remainingDistance>agent.stoppingDistance+.4f;
                stalledChecks=moving && (transform.position-progressPosition).sqrMagnitude<.04f?stalledChecks+1:0;
                progressPosition=transform.position;
                if(stalledChecks>=1 && CityStreet.AssistAgent(transform,agent)){stalledChecks=0;return;}
                if(stalledChecks>=3){agent.ResetPath();stalledChecks=0;nextRoute=Time.time+1.5f;}
            }
            if(Time.time>=nextRoute)
            {
                nextRoute=Time.time+2;
                bool far=world.Player&&(world.Player.transform.position-transform.position).sqrMagnitude>22500;
                if(far)
                {
                    if(agent.enabled)agent.enabled=false;
                    // Only off-screen schedule resolution may reposition an actor.
                    HasCompletePath=NavMesh.SamplePosition(Destination,out var distant,1.5f,NavMesh.AllAreas);
                    if(HasCompletePath && !PrivateResidence.Contains(distant.position)) transform.position=distant.position;
                }
                else if(NavMesh.SamplePosition(transform.position,out var start,2,NavMesh.AllAreas)&&NavMesh.SamplePosition(Destination,out var goal,1.5f,NavMesh.AllAreas))
                {
                    if(PrivateResidence.Contains(start.position) || PrivateResidence.Contains(goal.position)) return;
                    if(!agent.enabled){transform.position=start.position;agent.enabled=true;}
                    if(agent.isOnNavMesh)
                    {
                        HasCompletePath=agent.CalculatePath(goal.position,path)&&path.status==NavMeshPathStatus.PathComplete;
                        if(HasCompletePath && !PrivateResidence.Crosses(path) && !agent.isStopped && (!agent.hasPath || (agent.destination-goal.position).sqrMagnitude>.25f)) agent.SetPath(path);
                    }
                }
                bool visible=!far;
                foreach(var r in visual.GetComponentsInChildren<Renderer>(true))r.enabled=visible;
                if(Body)Body.cullingMode=AnimatorCullingMode.CullUpdateTransforms;
            }
            if(ready&&motion)motion.SetLocomotion(agent.enabled&&agent.isOnNavMesh?agent.velocity.magnitude:0);
        }
        void LateUpdate()
        {
            if (FarAwayHome.Gameplay.MarsInvasion.RemoteBattle) return;
            // Some reused clips key the avatar root's local Y. Navigation owns the wrapper;
            // keep those animation curves from lifting the rendered body off the floor.
            if(visual)visual.transform.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
            bool calling=Time.time<callUntil;
            bool photographing=Time.time<photographUntil;
            if(handset)handset.gameObject.SetActive(calling||photographing);
            if((!calling&&!photographing)||!Body||phoneArm==null)return;
            var head=Body.GetBoneTransform(HumanBodyBones.Head);
            if(!head)return;
            if(calling) phoneArm.Reach(head.position+transform.right*.17f-transform.forward*.02f,transform.right-Vector3.up,true);
            else phoneArm.Reach(head.position+transform.forward*.37f+transform.right*.16f-Vector3.up*.13f,transform.right,true);
        }
        public void PauseForConversation(bool pause)
        {if(agent&&agent.enabled&&agent.isOnNavMesh)agent.isStopped=pause;}
        void OnDestroy()
        {
            if(avatar)avatar.OnCharacterUpdated-=Built;
            foreach(var m in materials.Values)if(m)Destroy(m);
        }
    }
}
