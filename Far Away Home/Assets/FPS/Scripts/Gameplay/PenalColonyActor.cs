using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace FarAwayHome.Gameplay
{
    internal sealed class PenalColonyActor : MonoBehaviour
    {
        PlayableGraph graph;
        AnimationMixerPlayable mixer;
        AnimationClipPlayable idle, walk, run;
        float weight;
        float footstepTimer, motion;
        AudioSource speaker;
        AudioClip footstep;
        internal float FootstepVolume { get; set; } = .52f;
        Transform hips, leftSole, rightSole;
        Transform spine;
        float shelterBlend, duckUntil, nextDuck;
        bool sheltering;
        internal bool IndependentFeet;
        Transform leftThigh,leftShin,leftFoot,rightThigh,rightShin,rightFoot;
        float leftGround,rightGround;
        bool leftValid,rightValid;
        float soleClearance;
        float groundCorrection;
        float nextGroundSample;
        float groundHeight;
        bool groundValid;
        internal bool HasFooting => hips && leftSole && rightSole;

        internal bool CalibrateFooting(float meshFloor)
        {
            if (!HasFooting) return false;
            float lowestSole = Mathf.Min(leftSole.position.y, rightSole.position.y);
            soleClearance = Mathf.Max(0f, lowestSole - meshFloor + .006f);
            return true;
        }

        void BindFooting(Animator animator)
        {
            hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            spine = animator.GetBoneTransform(HumanBodyBones.Spine);
            leftThigh=animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            leftShin=animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            leftFoot=animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            rightThigh=animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            rightShin=animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            rightFoot=animator.GetBoneTransform(HumanBodyBones.RightFoot);
            var leftToe = animator.GetBoneTransform(HumanBodyBones.LeftToes);
            var rightToe = animator.GetBoneTransform(HumanBodyBones.RightToes);
            bool hasToes = leftToe && rightToe;
            leftSole = hasToes ? leftToe : animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            rightSole = hasToes ? rightToe : animator.GetBoneTransform(HumanBodyBones.RightFoot);
            soleClearance = hasToes ? .024f : .065f;
        }

        void LateUpdate()
        {
            if (!hips || !leftSole || !rightSole) return;
            if(IndependentFeet && CityStreet.Hopping(transform)){groundCorrection=0;return;}
            if(IndependentFeet && Camera.main && (Camera.main.transform.position-transform.position).sqrMagnitude<900f)
            {
                if(Time.time>=nextGroundSample)
                {
                    nextGroundSample=Time.time+.08f;
                    leftValid=CityStreet.LocalGround(transform,leftSole.position,.25f,.45f,out var l);
                    rightValid=CityStreet.LocalGround(transform,rightSole.position,.25f,.45f,out var r);
                    leftGround=l.y-.025f;rightGround=r.y-.025f;
                }
                float ld=leftValid?leftGround+soleClearance-leftSole.position.y:0;
                float rd=rightValid?rightGround+soleClearance-rightSole.position.y:0;
                float pelvis=Mathf.Clamp(Mathf.Min(ld,rd),-.16f,.12f);
                groundCorrection=Mathf.Lerp(groundCorrection,pelvis,1-Mathf.Exp(-Time.deltaTime*14));
                hips.position+=Vector3.up*groundCorrection;
                if(leftValid)SolveLeg(leftThigh,leftShin,leftFoot,leftSole,leftGround+soleClearance);
                if(rightValid)SolveLeg(rightThigh,rightShin,rightFoot,rightSole,rightGround+soleClearance);
                return;
            }
            if(Time.time>=nextGroundSample)
            {
                nextGroundSample=Time.time+.10f;
                groundValid=CityStreet.LocalGround(transform,transform.position,.35f,.45f,out var floor);
                groundHeight=groundValid?floor.y-.025f:transform.position.y;
            }
            float difference=groundHeight+soleClearance-Mathf.Min(leftSole.position.y,rightSole.position.y);
            groundCorrection=Mathf.Lerp(groundCorrection,Mathf.Clamp(difference,-.35f,.35f),1f-Mathf.Exp(-Time.deltaTime*18f));
            hips.position+=Vector3.up*groundCorrection;
            bool duck = sheltering || Time.time < duckUntil;
            if (!duck && shelterBlend <= 0f) return;
            shelterBlend = Mathf.MoveTowards(shelterBlend, duck ? 1f : 0f, Time.deltaTime * 6f);
            hips.position -= Vector3.up * (.24f * shelterBlend);
            if (spine)
                spine.rotation = Quaternion.AngleAxis(38f * shelterBlend, transform.right) * spine.rotation;
            SolveLeg(leftThigh, leftShin, leftFoot, leftSole, groundHeight + soleClearance);
            SolveLeg(rightThigh, rightShin, rightFoot, rightSole, groundHeight + soleClearance);
        }

        internal static void SolveLeg(Transform thigh,Transform shin,Transform foot,Transform sole,float floor, float maxLift = .25f)
        {
            if(!thigh || !shin || !foot || !sole)return;
            float lift=floor-sole.position.y;
            if(lift<=.005f)return; // preserve the animated swing phase
            Vector3 a=thigh.position,b=shin.position,c=foot.position;
            float upper=Vector3.Distance(a,b),lower=Vector3.Distance(b,c);
            Vector3 target=c+Vector3.up*Mathf.Min(lift,maxLift);
            Vector3 axis=target-a;float distance=axis.magnitude;
            if(distance<.001f || upper<.001f || lower<.001f)return;
            axis/=distance;distance=Mathf.Clamp(distance,Mathf.Abs(upper-lower)+.001f,upper+lower-.001f);
            Vector3 bend=Vector3.ProjectOnPlane(b-a,axis).normalized;
            if(bend.sqrMagnitude<.01f)bend=Vector3.ProjectOnPlane(thigh.forward,axis).normalized;
            if(bend.sqrMagnitude<.01f)return;
            float along=(upper*upper-lower*lower+distance*distance)/(2*distance);
            Vector3 knee=a+axis*along+bend*Mathf.Sqrt(Mathf.Max(0,upper*upper-along*along));
            Quaternion rotation=foot.rotation;
            thigh.rotation=Quaternion.FromToRotation(b-a,knee-a)*thigh.rotation;
            shin.rotation=Quaternion.FromToRotation(foot.position-shin.position,a+axis*distance-shin.position)*shin.rotation;
            foot.rotation=rotation;
        }

        internal void Bind(Animator animator, AnimationClip stand, AnimationClip stride, AudioClip step, bool groundFeet = false)
        {
            if (animator && !animator.GetComponentInParent<HeroCelLighting>(true)) HeroCelLighting.Attach(animator.gameObject);
            if (!animator || !stand || !stride) return;
            if (animator.isHuman && (!stand.isHumanMotion || !stride.isHumanMotion))
            {
                var fallback = Resources.Load<CityLocomotionProfile>("CityLocomotion");
                if (fallback)
                {
                    if (!stand.isHumanMotion) stand = fallback.Idle;
                    if (!stride.isHumanMotion) stride = fallback.Walk ? fallback.Walk : fallback.Run;
                }
                // Generic bone-position curves cannot be retargeted to another human skeleton.
                if (!stand || !stride || !stand.isHumanMotion || !stride.isHumanMotion) return;
            }
            if (groundFeet && animator.isHuman && animator.avatar && animator.avatar.isValid) BindFooting(animator);
            animator.runtimeAnimatorController = null;
            animator.applyRootMotion = false;
            // This graph owns footstep timing. Its shared locomotion clips may have player-only events.
            animator.fireEvents = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            graph = PlayableGraph.Create(name);
            graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            var locomotion = animator.isHuman ? Resources.Load<CityLocomotionProfile>("CityLocomotion") : null;
            var sprint = locomotion ? locomotion.Run : null;
            bool canRun = sprint && sprint.isHumanMotion;
            mixer = AnimationMixerPlayable.Create(graph, canRun ? 3 : 2);
            idle = AnimationClipPlayable.Create(graph, stand);
            walk = AnimationClipPlayable.Create(graph, stride);
            graph.Connect(idle, 0, mixer, 0);
            graph.Connect(walk, 0, mixer, 1);
            if (canRun)
            {
                run = AnimationClipPlayable.Create(graph, sprint);
                graph.Connect(run, 0, mixer, 2);
            }
            mixer.SetInputWeight(0, 1f);
            AnimationPlayableOutput.Create(graph, "Campaign animation", animator).SetSourcePlayable(mixer);
            footstep = step;
            if (step) speaker = PenalColonyCampaign.SpatialSound(gameObject);
            graph.Play();
        }

        internal void MoveTowards(Vector3 destination, float speed)
        {
            Vector3 delta = destination - transform.localPosition;
            delta.y = 0f;
            motion = delta.sqrMagnitude > .003f ? speed : 0f;
            if (motion == 0f) return;
            transform.localRotation = Quaternion.RotateTowards(transform.localRotation,
                Quaternion.LookRotation(delta), 330f * Time.deltaTime);
            transform.localPosition = Vector3.MoveTowards(transform.localPosition, destination, speed * Time.deltaTime);
        }

        internal void SetLocomotion(float speed) => motion = speed;
        internal void SetShelterPose(bool value) => sheltering = value;

        internal void ReactToNearMiss()
        {
            if (Time.time < nextDuck) return;
            duckUntil = Time.time + .4f;
            nextDuck = Time.time + 2f;
        }

        internal void Hold() => SetLocomotion(0f);

        float gait;
        void Update()
        {
            if (!graph.IsValid()) return;
            gait=Mathf.Lerp(gait,motion,1f-Mathf.Exp(-14f*Time.deltaTime));
            weight = Mathf.MoveTowards(weight, Mathf.SmoothStep(0,1,Mathf.InverseLerp(.025f,.48f,gait)), Time.deltaTime * 6f);
            mixer.SetInputWeight(0, 1f - weight);
            float sprintWeight = run.IsValid() ? Mathf.InverseLerp(2.5f, 4.2f, gait) * weight : 0f;
            mixer.SetInputWeight(1, weight - sprintWeight);
            if (run.IsValid())
            {
                mixer.SetInputWeight(2, sprintWeight);
                run.SetSpeed(Mathf.Clamp(gait/4.2f,.74f,1.42f));
                Loop(run);
            }
            Loop(idle);
            walk.SetSpeed(Mathf.Clamp(gait/1.6f,.28f,1.65f));
            Loop(walk);
            if (!speaker || motion<.1f || weight < .55f) { footstepTimer = .1f; return; }
            footstepTimer -= Time.deltaTime;
            if (footstepTimer > 0f) return;
            footstepTimer = Mathf.Clamp(.76f / Mathf.Max(.1f,gait), .29f, .85f);
            speaker.pitch = Random.Range(.88f, 1.04f);
            speaker.PlayOneShot(footstep, FootstepVolume);
        }

        static void Loop(AnimationClipPlayable clip)
        {
            if (clip.GetTime() >= clip.GetAnimationClip().length)
                clip.SetTime(clip.GetTime() % clip.GetAnimationClip().length);
        }

        void OnEnable() { if (graph.IsValid()) graph.Play(); }
        void OnDisable() { if (graph.IsValid()) graph.Stop(); }
        void OnDestroy() { if (graph.IsValid()) graph.Destroy(); }
    }
}
