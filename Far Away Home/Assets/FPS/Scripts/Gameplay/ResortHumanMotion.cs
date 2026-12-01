using UnityEngine;
namespace FarAwayHome.Gameplay
{
    [DefaultExecutionOrder(350)]
    public sealed class ResortHumanMotion : MonoBehaviour
    {
        public bool Seated,Exercise=true;
        internal bool Cardio, HandWeights, NormalizeHeight;
        internal Material EquipmentMaterial;
        Transform leftHand, rightHand;
        public float Phase;
        Animator animator;
        bool wasEnabled,ready,nearby=true;
        HumanPoseHandler handler;
        HumanPose original,pose;
        Transform leftFoot,rightFoot,hips;
        CompanionRinseMotion.Limb leftLeg,rightLeg;
        Vector3 basePosition;
        Quaternion baseRotation;
        float nextDistance,next;
        public float GroundingError {get;private set;}
        internal static GameObject ClothedModel(string label)
        {
            var options = Resources.Load<HomeCompanionImports>("CompanionDesigner/Imported Options");
            if (!options || options.Characters == null) return null;
            foreach (var entry in options.Characters)
                if (entry != null && HomeCompanionImports.IsCharacterAvailable(entry, false) && entry.Label == label && !entry.PreviewOnly && !entry.HologramOnly && !entry.Stationary)
                    return entry.Model ? entry.Model : string.IsNullOrEmpty(entry.ResourceName)
                        ? null : Resources.Load<GameObject>(entry.ResourceName);
            return null;
        }

        internal static GameObject PopulationModel(MarsUmaPopulation population, bool female, int index)
        {
            if (!population || population.CharacterPrefabs == null) return null;
            var matches = new System.Collections.Generic.List<GameObject>();
            foreach (var model in population.CharacterPrefabs)
            {
                if (!model || HomeCompanionImports.RestrictedIdentity(model.name)) continue;
                var avatar = model.GetComponentInChildren<UMA.CharacterSystem.DynamicCharacterAvatar>(true);
                string race = avatar ? avatar.activeRace.name : null;
                if (!string.IsNullOrEmpty(race) &&
                    (race.IndexOf("female", System.StringComparison.OrdinalIgnoreCase) >= 0) == female)
                    matches.Add(model);
            }
            return matches.Count == 0 ? null : matches[(int)((uint)index % (uint)matches.Count)];
        }

        internal static void EnablePatronDialogue(GameObject actor, int index, bool female, string name = null)
        {
            var speech = actor.AddComponent<MarsUmaCivilian>();
            speech.PassiveDialogue = true;
            speech.DialogueFemale = female;
            speech.DialogueName = name;
            speech.CityDistrict = CityStreet.District(actor.transform.position);
            speech.Role = (MarsUmaCivilian.CivilianRole)(index % 5);
            speech.RandomOffset = 713 + index;
        }

        internal static void FitStandingRig(Animator body, Transform visual)
        {
            var head = body.GetBoneTransform(HumanBodyBones.Head);
            var left = body.GetBoneTransform(HumanBodyBones.LeftFoot);
            var right = body.GetBoneTransform(HumanBodyBones.RightFoot);
            if (!head || !left || !right) return;
            float height = head.position.y - Mathf.Min(left.position.y, right.position.y);
            if (height > .1f && (height < 1.29f || height > 1.86f))
                visual.localScale *= 1.54f / height;
        }

        public static void PrepareVisual(GameObject visual)
        {
            HeroCelLighting.Attach(visual);
            ImportedFPSLibrary.RemoveAuthoringCameras(visual);
            foreach(var behaviour in visual.GetComponentsInChildren<MonoBehaviour>(true))
            {
                string ns=behaviour.GetType().Namespace??"";
                if(!ns.StartsWith("UMA")&&!(behaviour is ResortHumanMotion) && !(behaviour is HeroCelLighting))behaviour.enabled=false;
            }
            foreach(var agent in visual.GetComponentsInChildren<UnityEngine.AI.NavMeshAgent>(true))agent.enabled=false;
            foreach(var collider in visual.GetComponentsInChildren<Collider>(true))collider.enabled=false;
            foreach(var audio in visual.GetComponentsInChildren<AudioSource>(true))audio.enabled=false;
        }
        void AddWeight(Transform hand)
        {
            if (!hand) return;
            var grip = new GameObject("Handheld dumbbell").transform;
            grip.SetParent(hand, false);
            grip.localPosition = new Vector3(0f, .055f, .035f);
            var scale = hand.lossyScale;
            grip.localScale = new Vector3(1f / Mathf.Max(.001f, Mathf.Abs(scale.x)),
                1f / Mathf.Max(.001f, Mathf.Abs(scale.y)), 1f / Mathf.Max(.001f, Mathf.Abs(scale.z)));
            WeightPart(grip, Vector3.zero, new Vector3(.27f, .035f, .035f));
            WeightPart(grip, Vector3.right * .119f, new Vector3(.055f, .125f, .125f));
            WeightPart(grip, Vector3.left * .119f, new Vector3(.055f, .125f, .125f));
        }

        void WeightPart(Transform grip, Vector3 offset, Vector3 size)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.transform.SetParent(grip, false);
            part.transform.localPosition = offset;
            part.transform.localScale = size;
            if (EquipmentMaterial) part.GetComponent<Renderer>().sharedMaterial = EquipmentMaterial;
            Destroy(part.GetComponent<Collider>());
        }

        void LateUpdate()
        {
            if(!ready)
            {
                if(Time.time<next)return;
                next=Time.time+.5f;
                animator=GetComponentInChildren<Animator>();
                if(!animator||!animator.isHuman||!animator.avatar||!animator.avatar.isValid)return;
                wasEnabled=animator.enabled;animator.Rebind();animator.Update(0);
                if (NormalizeHeight) FitStandingRig(animator, animator.transform);
                if (HandWeights)
                {
                    leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
                    rightHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
                    AddWeight(leftHand);
                    AddWeight(rightHand);
                }
                handler=new HumanPoseHandler(animator.avatar,animator.transform);
                handler.GetHumanPose(ref original);
                pose=original;pose.muscles=(float[])original.muscles.Clone();
                // Imported rider clips can leave a large root translation in the
                // sampled pose. Activities supply their own grounded body origin.
                pose.bodyPosition=original.bodyPosition;
                pose.bodyRotation=original.bodyRotation;
                leftFoot=animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                rightFoot=animator.GetBoneTransform(HumanBodyBones.RightFoot);
                hips=animator.GetBoneTransform(HumanBodyBones.Hips);
                leftLeg=new CompanionRinseMotion.Limb(animator,HumanBodyBones.LeftUpperLeg,HumanBodyBones.LeftLowerLeg,HumanBodyBones.LeftFoot);
                rightLeg=new CompanionRinseMotion.Limb(animator,HumanBodyBones.RightUpperLeg,HumanBodyBones.RightLowerLeg,HumanBodyBones.RightFoot);
                basePosition=transform.position;baseRotation=transform.rotation;
                if(!Seated&&Physics.Raycast(basePosition+Vector3.up*.45f,Vector3.down,out var floor,1.2f,~0,QueryTriggerInteraction.Ignore))basePosition.y=floor.point.y;
                animator.enabled=false;ready=true;
            }
            if(Time.unscaledTime>=nextDistance)
            {
                nextDistance=Time.unscaledTime+.5f;
                var camera=Camera.main;nearby=!camera||(camera.transform.position-basePosition).sqrMagnitude<75*75;
            }
            if(!nearby)return;
            float cycle=(1-Mathf.Cos((Time.time+Phase)*1.7f))*.5f;
            float bend=Seated?.48f:0;
            for(int i=0;i<pose.muscles.Length;i++)
            {
                string name=HumanTrait.MuscleName[i];float v=0;
                if(name.Contains("Upper Leg Front-Back"))v=bend;
                if(name.Contains("Lower Leg Stretch"))v=-bend*.9f;
                if(name.Contains("Arm Down-Up"))v=-.7f;
                if(name.Contains("Arm Front-Back"))v=Exercise?.08f:0;
                if(name.Contains("Forearm Stretch"))v=Exercise?-.12f:-.15f;
                if (Cardio)
                {
                    float step = Mathf.Sin((Time.time + Phase) * 8.3f) *
                        (name.StartsWith("Left", System.StringComparison.Ordinal) ? 1f : -1f);
                    if (name.Contains("Upper Leg Front-Back")) v = step * .46f;
                    else if (name.Contains("Lower Leg Stretch")) v = -.25f + Mathf.Min(0f, step) * .45f;
                    else if (name.Contains("Arm Front-Back")) v = step * -.37f;
                    else if (name.Contains("Forearm Stretch")) v = -.58f;
                }
                else if (HandWeights && name.Contains("Forearm Stretch"))
                    v = -.10f - cycle * .32f;
                if(Exercise && !Seated && !Cardio && !HandWeights && name.Contains("Arm Front-Back")) v=.08f+cycle*.18f;
                pose.muscles[i]=v;
            }
            // HumanPose body positions depend on the imported avatar. Ground the
            // evaluated feet (or seat the pelvis) at the activity's world anchor.
            transform.SetPositionAndRotation(basePosition,baseRotation);
            handler.SetHumanPose(ref pose);
            if(animator.transform!=transform)animator.transform.localPosition=Vector3.zero;
            if(Seated&&hips)transform.position+=basePosition+Vector3.up*.08f-hips.position;
            else if(leftFoot&&rightFoot)
            {
                Vector3 feet=(leftFoot.position+rightFoot.position)*.5f;
                feet.y=Mathf.Min(leftFoot.position.y,rightFoot.position.y)-.065f;
                transform.position+=basePosition-feet;
                if(Exercise&&!Cardio&&!HandWeights&&hips)
                {
                    Vector3 plantedLeft=leftFoot.position,plantedRight=rightFoot.position;
                    var leftRotation=leftFoot.rotation;var rightRotation=rightFoot.rotation;
                    hips.position-=Vector3.up*(cycle*.28f)+transform.forward*(cycle*.08f);
                    leftLeg.Reach(plantedLeft,transform.forward,true,leftRotation);
                    rightLeg.Reach(plantedRight,transform.forward,true,rightRotation);
                }
                GroundingError=Mathf.Abs(Mathf.Min(leftFoot.position.y,rightFoot.position.y)-.065f-basePosition.y);
            }
        }
        public void Restore()
        {
            if(!ready)return;
            handler.SetHumanPose(ref original);transform.SetPositionAndRotation(basePosition,baseRotation);
            if(animator)animator.enabled=wasEnabled;
            handler.Dispose();handler=null;ready=false;
        }
        void OnDestroy()
        {
            // The skeleton may already be destroyed. Only release the handler on teardown.
            if(handler!=null){handler.Dispose();handler=null;}
            ready=false;
        }
    }
}
