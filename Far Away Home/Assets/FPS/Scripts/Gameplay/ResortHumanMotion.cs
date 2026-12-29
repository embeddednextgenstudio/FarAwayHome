using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
namespace FarAwayHome.Gameplay
{
    [DefaultExecutionOrder(350)]
    public sealed class ResortHumanMotion : MonoBehaviour
    {
        public bool Seated,Exercise=true;
        internal bool Cardio, HandWeights, NormalizeHeight;
        internal bool Spectating, SpectatorCheering;
        internal bool MarketGesture, CounterLean, Sweeping;
        Transform broom, brush;
        internal Material EquipmentMaterial;
        internal AnimationClip ActivityClip;
        internal bool FloorExercise;
        ActivityClipPlayback clipPlayback;
        float clipTime;
        Transform barbell;
        readonly System.Collections.Generic.List<GameObject> handheldWeights = new();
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
            if(HomeCompanionImports.ReservedForStory(label)) return null;
            var options = Resources.Load<HomeCompanionImports>("CompanionDesigner/Imported Options");
            if (!options || options.Characters == null) return null;
            foreach (var entry in options.Characters)
                if (entry != null && HomeCompanionImports.IsCharacterAvailable(entry, false) && entry.Label == label && !HomeCompanionImports.ReservedForStory(entry.ResourceName) && !entry.PreviewOnly && !entry.HologramOnly && !entry.Stationary)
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
                if (!model || HomeCompanionImports.ReservedForStory(model.name) || HomeCompanionImports.RestrictedIdentity(model.name)) continue;
                var avatar = model.GetComponentInChildren<UMA.CharacterSystem.DynamicCharacterAvatar>(true);
                string race = avatar ? avatar.activeRace.name : null;
                if (!string.IsNullOrEmpty(race) &&
                    (race.IndexOf("female", System.StringComparison.OrdinalIgnoreCase) >= 0) == female)
                    matches.Add(model);
            }
            return matches.Count == 0 ? null : matches[(int)((uint)index % (uint)matches.Count)];
        }

        internal static void EnablePatronDialogue(GameObject actor, int index, bool female, string name = null, bool? voiceFemaleOverride = null)
        {
            var speech = actor.AddComponent<MarsUmaCivilian>();
            speech.PassiveDialogue = true;
            speech.DialogueFemale = female;
            speech.DialogueVoiceFemaleOverride = voiceFemaleOverride;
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
                if (!behaviour) continue;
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
            handheldWeights.Add(grip.gameObject);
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
            // A domain reload can preserve the ready flag but discard the native pose handler.
            if (ready && (handler == null || pose.muscles == null))
            {
                handler?.Dispose();
                handler = null;
                ready = false;
            }
            if(!ready)
            {
                if(Time.time<next)return;
                next=Time.time+.5f;
                animator=GetComponentInChildren<Animator>();
                if(!animator||!animator.isHuman||!animator.avatar||!animator.avatar.isValid)return;
                wasEnabled=animator.enabled;animator.Rebind();animator.Update(0);
                if (NormalizeHeight) FitStandingRig(animator, animator.transform);
                if (ActivityClip)
                    clipPlayback = new ActivityClipPlayback(animator, ActivityClip);
                if (HandWeights)
                {
                    leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
                    rightHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
                    if (clipPlayback != null && leftHand && rightHand)
                    {
                        barbell = new GameObject("Training barbell").transform;
                        barbell.SetParent(transform, false);
                        WeightPart(barbell, Vector3.zero, new Vector3(1.47f, .036f, .036f));
                        WeightPart(barbell, Vector3.right * .63f, new Vector3(.10f, .32f, .32f));
                        WeightPart(barbell, Vector3.left * .63f, new Vector3(.10f, .32f, .32f));
                    }
                    else
                    {
                        AddWeight(leftHand);
                        AddWeight(rightHand);
                    }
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
                animator.enabled = clipPlayback != null;
                ready = true;
            }
            if(Time.unscaledTime>=nextDistance)
            {
                nextDistance=Time.unscaledTime+.5f;
                var camera=Camera.main;nearby=!camera||(camera.transform.position-basePosition).sqrMagnitude<75*75;
            }
            if(!nearby)return;
            if (clipPlayback != null)
            {
                TickImportedExercise();
                return;
            }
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
                if (Spectating)
                {
                    float look=Mathf.Sin((Time.time+Phase)*.48f);
                    float clap=(1-Mathf.Cos((Time.time+Phase)*7f))*.5f;
                    if(name.Contains("Head Turn")) v=look*.12f;
                    if(name.Contains("Spine Front-Back")) v=.07f+look*.045f;
                    if(name.Contains("Arm Down-Up")) v=SpectatorCheering?-.10f:-.68f;
                    if(name.Contains("Arm Front-Back")) v=SpectatorCheering? .48f+clap*.16f:.03f;
                    if(name.Contains("Forearm Stretch")) v=SpectatorCheering?-.54f-clap*.21f:-.28f;
                }
                if (MarketGesture)
                {
                    float gesture = Mathf.Pow(Mathf.Max(0, Mathf.Sin((Time.time + Phase) * (.55f + .18f * Mathf.Cos(Phase)))), 4);
                    if (name.Contains("Head Turn")) v = .17f * Mathf.Sin(Time.time*.57f + Phase);
                    if (name.Contains("Head Nod Down-Up")) v = .08f + .11f * gesture;
                    if (name.Contains("Spine Front-Back")) v = Seated ? .13f + .07f * cycle : .04f * cycle;
                    if (name.StartsWith("Right", System.StringComparison.Ordinal))
                    {
                        if (name.Contains("Arm Front-Back")) v = .1f + .24f * gesture;
                        if (name.Contains("Forearm Stretch")) v = -.26f - .43f * gesture;
                    }
                }
                if(Sweeping)
                {
                    float stroke=Mathf.Sin(Time.time*3.1f+.35f*Mathf.Sin(Time.time));
                    if(name.Contains("Spine Front-Back")) v=.23f+.04f*stroke;
                    if(name.Contains("Spine Twist")) v=.18f*stroke;
                    if(name.Contains("Head Nod Down-Up")) v=.26f;
                    if(name.Contains("Right Arm Front-Back")) v=.32f+.17f*stroke;
                    if(name.Contains("Right Forearm Stretch")) v=-.16f+.13f*stroke;
                }
                if(CounterLean)
                {
                    if(name.Contains("Spine Front-Back")) v=.29f+.035f*cycle;
                    if(name.Contains("Arm Front-Back")) v=.34f+.055f*cycle;
                    if(name.Contains("Forearm Stretch")) v=-.36f+.045f*cycle;
                }
                if(Exercise && !Seated && !Cardio && !HandWeights && name.Contains("Arm Front-Back")) v=.08f+cycle*.18f;
                pose.muscles[i]=v;
            }
            // HumanPose body positions depend on the imported avatar. Ground the
            // evaluated feet (or seat the pelvis) at the activity's world anchor.
            transform.SetPositionAndRotation(basePosition,baseRotation);
            handler.SetHumanPose(ref pose);
            if(animator.transform!=transform)animator.transform.localPosition=Vector3.zero;
            if (MarketGesture && hips && leftFoot && rightFoot)
            {
                var forward = baseRotation * Vector3.forward;
                var side = baseRotation * Vector3.right;
                var seat = basePosition + Vector3.up * .15f;
                if (Seated) transform.position += seat - hips.position;
                for (int i = 0; i < 2; i++)
                {
                    var leg = i == 0 ? leftLeg : rightLeg;
                    var thigh = leg.Upper.Bone;
                    var knee = leg.Lower.Bone;
                    var ankle = leg.End.Bone;
                    var length = Vector3.Distance(thigh.position, knee.position)
                        + Vector3.Distance(knee.position, ankle.position);
                    var offset = Vector3.Dot(thigh.position - hips.position, side);
                    var target = Seated
                        ? thigh.position + forward * (length * .48f) - Vector3.up * (length * .48f)
                        : thigh.position - Vector3.up * (length * .995f) + side * (offset * .25f);
                    leg.Reach(target, forward, true);
                    var toe = animator.GetBoneTransform(i == 0 ? HumanBodyBones.LeftToes : HumanBodyBones.RightToes);
                    if (toe && (toe.position - ankle.position).sqrMagnitude > .0001f)
                    {
                        var footDirection = forward + side * (i == 0 ? -.09f : .09f) - Vector3.up * .26f;
                        ankle.rotation = Quaternion.FromToRotation(toe.position - ankle.position, footDirection) * ankle.rotation;
                    }
                }
                if (!Seated)
                    transform.position += Vector3.up * (basePosition.y + .065f - Mathf.Min(leftFoot.position.y, rightFoot.position.y));
                if(Sweeping)
                {
                    var grip=animator.GetBoneTransform(HumanBodyBones.RightHand);
                    if(!grip) return;
                    if(!broom)
                    {
                        broom=new GameObject("Broom shaft").transform;
                        brush=new GameObject("Brush").transform;
                        broom.SetParent(transform,false);
                        brush.SetParent(transform,false);
                        WeightPart(broom,Vector3.zero,new Vector3(.025f,1,.025f));
                        WeightPart(brush,Vector3.zero,new Vector3(.43f,.09f,.1f));
                    }
                    float t=Time.time*3.1f+.35f*Mathf.Sin(Time.time);
                    var tip=basePosition+forward*(.75f+.16f*Mathf.Cos(t))+side*(.18f+.36f*Mathf.Sin(t))+Vector3.up*.05f;
                    var shaft=grip.position-tip;
                    broom.SetPositionAndRotation(tip+shaft*.63f,Quaternion.FromToRotation(Vector3.up,shaft));
                    broom.localScale=new Vector3(1,shaft.magnitude*1.26f,1);
                    brush.SetPositionAndRotation(tip,baseRotation*Quaternion.Euler(0,20*Mathf.Sin(t),0));
                }
            }
            else if(Seated&&hips)transform.position+=basePosition+Vector3.up*.08f-hips.position;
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
        void TickImportedExercise()
        {
            transform.SetPositionAndRotation(basePosition, baseRotation);
            clipTime += Time.deltaTime;
            clipPlayback.Sample(0, clipTime + Phase);
            if (leftFoot && rightFoot)
            {
                float lowest = Mathf.Min(leftFoot.position.y, rightFoot.position.y);
                if (FloorExercise && hips) lowest = Mathf.Min(lowest, hips.position.y - .10f);
                transform.position += Vector3.up * (basePosition.y - lowest + .04f);
            }

            if (!barbell || !leftHand || !rightHand) return;
            Vector3 axis = rightHand.position - leftHand.position;
            if (axis.sqrMagnitude > .0001f)
                barbell.SetPositionAndRotation((leftHand.position + rightHand.position) * .5f,
                    Quaternion.FromToRotation(Vector3.right, axis));
        }

        public void Restore()
        {
            ClearHandWeights();
            if(!ready)return;
            clipPlayback?.Dispose();
            clipPlayback = null;
            if (barbell) Destroy(barbell.gameObject);
            handler.SetHumanPose(ref original);transform.SetPositionAndRotation(basePosition,baseRotation);
            if(animator)animator.enabled=wasEnabled;
            handler.Dispose();handler=null;ready=false;
        }
        void ClearHandWeights()
        {
            foreach (var weight in handheldWeights)
                if (weight)
                {
                    weight.SetActive(false);
                    Destroy(weight);
                }
            handheldWeights.Clear();
        }

        void OnDestroy()
        {
            ClearHandWeights();
            clipPlayback?.Dispose();
            if (barbell) Destroy(barbell.gameObject);
            // The skeleton may already be destroyed. Only release the handler on teardown.
            if(handler!=null){handler.Dispose();handler=null;}
            ready=false;
        }
    }

    // Activity scripts place the actor. Imported clips only supply the humanoid pose.
    internal sealed class ActivityClipPlayback
    {
        readonly Animator animator;
        readonly bool rootMotion, enabled, fireEvents;
        readonly AnimatorCullingMode culling;
        readonly AnimationClip[] clips;
        readonly AnimationClipPlayable[] nodes;
        PlayableGraph graph;
        AnimationMixerPlayable mixer;

        internal ActivityClipPlayback(Animator animator, params AnimationClip[] clips)
        {
            this.animator = animator;
            this.clips = clips;
            rootMotion = animator.applyRootMotion;
            enabled = animator.enabled;
            fireEvents = animator.fireEvents;
            animator.fireEvents = false;
            culling = animator.cullingMode;
            animator.enabled = true;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            graph = PlayableGraph.Create("NPC activity clips");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            mixer = AnimationMixerPlayable.Create(graph, clips.Length);
            AnimationPlayableOutput.Create(graph, "NPC activity pose", animator).SetSourcePlayable(mixer);
            nodes = new AnimationClipPlayable[clips.Length];
            for (int i = 0; i < clips.Length; i++)
            {
                if (!clips[i]) continue;
                nodes[i] = AnimationClipPlayable.Create(graph, clips[i]);
                nodes[i].SetApplyFootIK(false);
                nodes[i].SetSpeed(0);
                graph.Connect(nodes[i], 0, mixer, i);
            }
            graph.Play();
        }

        internal static AnimationClip Load(string path)
        {
            foreach (var clip in Resources.LoadAll<AnimationClip>(path))
                if (clip.humanMotion && !clip.legacy && clip.length > 0f &&
                    !clip.name.StartsWith("__preview__", System.StringComparison.Ordinal)) return clip;
            return null;
        }

        internal void Sample(int index, float seconds, int blendIndex = -1, float blend = 0f, bool loop = true)
        {
            for (int i = 0; i < clips.Length; i++)
            {
                if (!clips[i]) continue;
                float weight = i == index ? 1f - blend : i == blendIndex ? blend : 0f;
                mixer.SetInputWeight(i, weight);
                if (weight <= 0f) continue;
                float time = loop ? Mathf.Repeat(seconds, clips[i].length) :
                    Mathf.Clamp(seconds, 0f, Mathf.Max(0f, clips[i].length - .001f));
                nodes[i].SetTime(time);
            }
            graph.Evaluate(0f);
        }

        internal void Dispose()
        {
            if (!graph.IsValid()) return;
            graph.Destroy();
            if (!animator) return;
            animator.applyRootMotion = rootMotion;
            animator.cullingMode = culling;
            animator.enabled = enabled;
            animator.fireEvents = fireEvents;
        }
    }
}
