using System;
using System.Linq;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace FarAwayHome.Gameplay
{
    internal sealed class InvasionCombatMotion : MonoBehaviour
    {
        // Prison and lunar patrols use the same armor, avatar, animation graph and sight rules.
        internal static InvasionCombatMotion BindGuard(Transform root, GameObject model, PenalColonyCast cast,
            System.Collections.Generic.Dictionary<Material, Material> surfaces)
        {
            PenalColonyCampaign.UseUrpArmor(model,surfaces);
            foreach (var collider in model.GetComponentsInChildren<Collider>(true)) collider.enabled=false;
            var combat=Attach(root.gameObject,model.transform);
            var animator=model.GetComponentInChildren<Animator>(true);
            if (animator && animator.isHuman && !root.GetComponent<FAHHumanCombatImpact>())
                root.gameObject.AddComponent<FAHHumanCombatImpact>().Configure(animator,false,false,false);
            if (combat && combat.HasRig) return combat;
            if (combat) { combat.enabled=false; Destroy(combat); }
            var rig=model.GetComponentInChildren<Animator>(true);
            if (rig && rig.isHuman && cast && cast.GuardIdle && cast.GuardWalk)
                root.gameObject.AddComponent<PenalColonyActor>().Bind(rig,cast.GuardIdle,cast.GuardWalk,cast.Footstep,groundFeet:true);
            return null;
        }

        internal const float AlertMemory=6f, AcquireTime=.16f, GuardInterval=1.05f;
        internal static bool InGuardView(Transform body, Vector3 aim, float distance, bool alerted, float range) =>
            distance<=range && (alerted || distance<5f || Vector3.Dot(body.forward,aim)>.52f);

        internal static bool ClearSight(Transform body, Transform target, Vector3 origin, Vector3 aim, float distance, RaycastHit[] hits)
        {
            int count=Physics.RaycastNonAlloc(origin,aim,hits,Mathf.Max(0,distance-.08f),
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            for (int i=0;i<count;i++)
            {
                var hit=hits[i].transform;
                if (hit && !hit.IsChildOf(body) && !hit.IsChildOf(target)) return false;
            }
            return count<hits.Length;
        }

        internal enum Pose { Aim, Walk, Left, Right, Shoot, Reload, Fall, Back, Run }
        static readonly string[] ClipPaths =
        {
            "Anims_Inplace/Soldier@Rifle_Aiming_Idle",
            "Anims_Inplace/Soldier@Rifle_Aiming_Walk_F",
            "Anims_Inplace/Soldier@Rifle_Aiming_Walk_L",
            "Anims_Inplace/Soldier@Rifle_Aiming_Walk_R",
            "Anims_Partial/Soldier@Rifle_Aiming_Shoot",
            "Anims_Partial/Soldier@Rifle_Reload",
            "Anims_Actions/Soldier@Death_A",
            "Anims_Inplace/Soldier@Rifle_Aiming_Walk_B",
            "Anims_Inplace/Soldier@Rifle_Run_F"
        };
        static AnimationClip[] clips;
        PlayableGraph graph;
        AnimationMixerPlayable mixer;
        AnimationMixerPlayable upperActions;
        AnimationLayerMixerPlayable layers;
        AvatarMask upperMask;
        AnimationClipPlayable[] nodes;
        Animator animator;
        Avatar generatedAvatar;
        Transform visual;
        Vector3 restingPosition;
        Quaternion restingRotation;
        Transform leftThigh, leftShin, leftFoot, leftToe, rightThigh, rightShin, rightFoot, rightToe;
        float contactOffset, groundY, nextGroundProbe;
        bool takingLowCover;
        float coverBlend;
        internal void SetCoverPose(bool crouch) => takingLowCover = crouch;
        Pose pose, movementPose;
        float actionUntil, recoil, impact, charge, movingUntil;
        bool fallen, previousFireEvents, ownsAnimationEvents;
        internal bool HasRig => graph.IsValid();
        internal float FilmSpeed { get; set; } = 1f;

        internal static InvasionCombatMotion Attach(GameObject host, Transform model = null)
        {
            var motion = host.AddComponent<InvasionCombatMotion>();
            motion.Initialize(model);
            if (model || motion.HasRig) return motion;
            Destroy(motion);
            return null;
        }

        void Initialize(Transform model)
        {
            visual = model;
            if (visual)
            {
                restingPosition = visual.localPosition;
                restingRotation = visual.localRotation;
            }
            animator = (model ? model : transform).GetComponentInChildren<Animator>(true);
            if (!animator && model && model.GetComponentInChildren<SkinnedMeshRenderer>())
                BindSoldierRig(model);
            if (!animator || !animator.avatar || !animator.avatar.isValid || !animator.isHuman) return;
            if (!animator.hasTransformHierarchy)
                AnimatorUtility.DeoptimizeTransformHierarchy(animator.gameObject);
            leftThigh = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            leftShin = animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            leftFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            leftToe = animator.GetBoneTransform(HumanBodyBones.LeftToes);
            rightThigh = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            rightShin = animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            rightFoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            rightToe = animator.GetBoneTransform(HumanBodyBones.RightToes);

            clips ??= ClipPaths.Select(path => Resources.LoadAll<AnimationClip>("Space_Soldier/Meshes/" + path)
                .FirstOrDefault(clip => clip.isHumanMotion)).ToArray();
            if (clips.Take((int)Pose.Fall + 1).Any(clip => !clip)) return;
            animator.applyRootMotion = false;
            // Combat cues are driven by the encounter. Imported clips target the original soldier prefab.
            previousFireEvents = animator.fireEvents;
            animator.fireEvents = false;
            ownsAnimationEvents = true;
            graph = PlayableGraph.Create("Invasion combat");
            graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            mixer = AnimationMixerPlayable.Create(graph, clips.Length);
            upperActions = AnimationMixerPlayable.Create(graph, 2);
            layers = AnimationLayerMixerPlayable.Create(graph, 2);
            graph.Connect(mixer, 0, layers, 0);
            graph.Connect(upperActions, 0, layers, 1);
            layers.SetInputWeight(0, 1f);
            upperMask = new AvatarMask();
            for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++)
                upperMask.SetHumanoidBodyPartActive((AvatarMaskBodyPart)i, true);
            upperMask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Root, false);
            upperMask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftLeg, false);
            upperMask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightLeg, false);
            upperMask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftFootIK, false);
            upperMask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightFootIK, false);
            layers.SetLayerMaskFromAvatarMask(1, upperMask);
            nodes = new AnimationClipPlayable[clips.Length];
            for (int i = 0; i < nodes.Length; i++)
            {
                nodes[i] = AnimationClipPlayable.Create(graph, clips[i] ? clips[i] : clips[(int)Pose.Walk]);
                nodes[i].SetApplyFootIK(false);
                if (i == (int)Pose.Shoot || i == (int)Pose.Reload)
                    graph.Connect(nodes[i], 0, upperActions, i - (int)Pose.Shoot);
                else graph.Connect(nodes[i], 0, mixer, i);
            }
            AnimationPlayableOutput.Create(graph, "Combat pose", animator).SetSourcePlayable(layers);
            mixer.SetInputWeight(0, 1f);
            graph.Play();
        }

        void BindSoldierRig(Transform model)
        {
            var bones = model.GetComponentsInChildren<Transform>(true);
            if (!Array.Exists(bones, bone => bone.name == "Pelvis")) return;
            var map = new (string Human, string Bone)[]
            {
                ("Hips", "Pelvis"), ("Spine", "Stomach"), ("Chest", "Chest"), ("Neck", "Neck"), ("Head", "Head"),
                ("LeftShoulder", "Shoulder1.L"), ("RightShoulder", "Shoulder1.R"),
                ("LeftUpperArm", "Arm0.L"), ("RightUpperArm", "Arm0.R"),
                ("LeftLowerArm", "Arm1.L"), ("RightLowerArm", "Arm1.R"),
                ("LeftHand", "Hand0.L"), ("RightHand", "Hand0.R"),
                ("LeftUpperLeg", "Leg0.L"), ("RightUpperLeg", "Leg0.R"),
                ("LeftLowerLeg", "Leg1.L"), ("RightLowerLeg", "Leg1.R"),
                ("LeftFoot", "Foot0.L"), ("RightFoot", "Foot0.R"),
                ("LeftToes", "Foot1.L"), ("RightToes", "Foot1.R")
            };
            var description = new HumanDescription
            {
                human = map.Where(pair => Array.Exists(bones, bone => bone.name == pair.Bone))
                    .Select(pair => new HumanBone { humanName = pair.Human, boneName = pair.Bone,
                        limit = new HumanLimit { useDefaultValues = true } }).ToArray(),
                skeleton = bones.Select(bone => new SkeletonBone { name = bone.name,
                    position = bone.localPosition, rotation = bone.localRotation, scale = bone.localScale }).ToArray(),
                armStretch = .05f, legStretch = .05f, upperArmTwist = .5f, lowerArmTwist = .5f,
                upperLegTwist = .5f, lowerLegTwist = .5f
            };
            generatedAvatar = AvatarBuilder.BuildHumanAvatar(model.gameObject, description);
            if (!generatedAvatar || !generatedAvatar.isValid || !generatedAvatar.isHuman) return;
            animator = model.gameObject.AddComponent<Animator>();
            animator.avatar = generatedAvatar;
        }

        internal void Step(Pose direction)
        {
            movingUntil = Time.time + .12f;
            movementPose = direction;
            if (!fallen && Time.time >= actionUntil) pose = direction;
        }

        internal void Charge() => charge = 1f;
        Vector3 hitDirection = Vector3.back;
        FAHEnemyCombatReactions reactions;
        internal void Flinch() => Flinch(.12f,Vector3.back);
        internal void Flinch(float fraction,Vector3 direction)
        {
            float variation = 1f+.075f*Mathf.Sin(transform.position.x*.37f + Time.time*21f);
            impact=Mathf.Clamp((.28f+fraction*4f)*variation,.28f,2.1f);
            hitDirection=direction;
            if (!reactions) reactions=GetComponent<FAHEnemyCombatReactions>();
        }

        internal void BeginRagdoll() => StartCoroutine(RagdollAfterFall());

        System.Collections.IEnumerator RagdollAfterFall()
        {
            if (HasRig) yield return new WaitForSeconds(.4f);
            if (!animator || !animator.avatar || !animator.avatar.isValid || !animator.isHuman ||
                !animator.GetBoneTransform(HumanBodyBones.Hips))
            {
                StopGraph();
                if (animator) animator.enabled = false;
                yield break;
            }
            StopGraph();
            var bodies = ReleaseRagdoll(animator, transform.TransformDirection(hitDirection)*Mathf.Clamp(impact+1f,1f,3f));
            enabled = false;
            yield return new WaitForSeconds(7f);
            foreach (var body in bodies.Values)
            {
                if (!body) continue;
                body.isKinematic = true;
                if (body.TryGetComponent<SphereCollider>(out var shape)) shape.isTrigger = true;
            }
        }

        internal static System.Collections.Generic.Dictionary<Transform,Rigidbody> ReleaseRagdoll(Animator animator, Vector3 velocity)
        {
            var bones = new[]{ HumanBodyBones.Hips,HumanBodyBones.Chest,HumanBodyBones.Head,
                HumanBodyBones.LeftUpperArm,HumanBodyBones.LeftLowerArm,HumanBodyBones.RightUpperArm,HumanBodyBones.RightLowerArm,
                HumanBodyBones.LeftUpperLeg,HumanBodyBones.LeftLowerLeg,HumanBodyBones.RightUpperLeg,HumanBodyBones.RightLowerLeg };
            var bodies=new System.Collections.Generic.Dictionary<Transform,Rigidbody>();
            animator.enabled=false;
            foreach(var id in bones)
            {
                var joint=animator.GetBoneTransform(id);
                if (!joint || Mathf.Abs(joint.lossyScale.x) <= .0001f) continue;
                var body = joint.GetComponent<Rigidbody>();
                if (body && !body.detectCollisions) continue;
                if (!body) body = joint.gameObject.AddComponent<Rigidbody>();
                if (!body) continue;
                body.mass=id==HumanBodyBones.Hips ? 7f : 2f;
                body.isKinematic=false;
                var collider=joint.gameObject.AddComponent<SphereCollider>();
                collider.radius=(id==HumanBodyBones.Hips || id==HumanBodyBones.Chest ? .15f : .085f) / Mathf.Abs(joint.lossyScale.x);
                var ancestor=joint.parent;
                while(ancestor && !bodies.ContainsKey(ancestor)) ancestor=ancestor.parent;
                if(ancestor)
                {
                    var link=joint.gameObject.AddComponent<CharacterJoint>();
                    link.connectedBody=bodies[ancestor];
                    link.enableProjection=true;
                    link.enableCollision=false;
                }
                bodies[joint]=body;
                body.AddForce(velocity,ForceMode.VelocityChange);
            }
            return bodies;
        }
        internal void Fire()
        {
            charge = 0f;
            recoil = 1f;
            Action(Pose.Shoot, .20f);
        }

        internal void Reload() => Action(Pose.Reload, .8f);
        internal void Fall()
        {
            fallen = true;
            Action(Pose.Fall, float.PositiveInfinity);
        }

        void Action(Pose next, float duration)
        {
            pose = next;
            actionUntil = Time.time + duration / FilmSpeed;
            if (!HasRig) return;
            var node = nodes[(int)next];
            node.SetTime(0);
            node.SetSpeed(1);
        }

        void LateUpdate()
        {
            Pose locomotion = Time.time < movingUntil ? movementPose : Pose.Aim;
            if (!fallen && Time.time >= actionUntil) pose = locomotion;
            float dt = Time.deltaTime * FilmSpeed;
            if (HasRig)
            {
                layers.SetSpeed(FilmSpeed);
                bool upper = pose is Pose.Shoot or Pose.Reload;
                int active = (int)(fallen ? Pose.Fall : locomotion);
                float blend = 1f - Mathf.Exp(-13f * dt);
                for (int i = 0; i < nodes.Length; i++)
                {
                    if (i == (int)Pose.Shoot || i == (int)Pose.Reload) continue;
                    mixer.SetInputWeight(i, Mathf.Lerp(mixer.GetInputWeight(i), i == active ? 1f : 0f, blend));
                }
                if (upper)
                {
                    upperActions.SetInputWeight(0, pose == Pose.Shoot ? 1f : 0f);
                    upperActions.SetInputWeight(1, pose == Pose.Reload ? 1f : 0f);
                    ClampAction(nodes[(int)pose]);
                }
                float actionBlend = 1f - Mathf.Exp(-(upper ? 45f : 19f) * dt);
                layers.SetInputWeight(1, fallen ? 0f : Mathf.Lerp(layers.GetInputWeight(1), upper ? 1f : 0f, actionBlend));
                if (fallen) ClampAction(nodes[active]);
                else
                {
                    var clip = nodes[active];
                    float length = clip.GetAnimationClip().length;
                    if (length > 0f && clip.GetTime() >= length) clip.SetTime(clip.GetTime() % length);
                }
                if (visual && !fallen && !PinprickCompression.IsCompressing(gameObject))
                {
                    GroundBody(dt);
                    PoseLowCover(dt);
                }
            }

            float stagger = reactions && reactions.Interrupted ? .7f + reactions.ExecutionPose : 0f;
            if (HasRig && !fallen && (impact > .02f || stagger>0))
            {
                var chest = animator.GetBoneTransform(HumanBodyBones.Chest);
                if (chest) chest.rotation = (Quaternion.AngleAxis((hitDirection.z*13f*impact-16f*stagger), transform.right) * Quaternion.AngleAxis(-hitDirection.x*14f*impact, transform.forward)) * chest.rotation;
            }
            else if (!HasRig && visual)
            {
                float stride = Time.time < movingUntil ? Mathf.Sin(Time.time * 12f) : 0f;
                float roll = fallen ? 90f : stride * 4f + hitDirection.x * impact * 13f + stagger * 10f;
                float pitch = charge * 6f - recoil * 12f + hitDirection.z * impact * 10f - stagger * 14f;
                var target = restingRotation * Quaternion.Euler(pitch, 0f, roll);
                visual.localRotation = Quaternion.Slerp(visual.localRotation, target, 1f - Mathf.Exp(-12f * dt));
                var offset = fallen ? Vector3.up * .3f : Vector3.up * (Mathf.Abs(stride) * .08f) - Vector3.forward * (recoil * .15f);
                visual.localPosition = Vector3.Lerp(visual.localPosition, restingPosition + offset, 1f - Mathf.Exp(-14f * dt));
                if (fallen && Quaternion.Angle(visual.localRotation, target) < .1f) enabled = false;
            }
            recoil = Mathf.MoveTowards(recoil, 0f, dt * 5f);
            impact = Mathf.MoveTowards(impact, 0f, dt * 4f);
            charge = Mathf.MoveTowards(charge, 0f, dt * 1.1f);
        }

        void PoseLowCover(float dt)
        {
            if (!takingLowCover && coverBlend <= 0f) return;
            coverBlend = Mathf.MoveTowards(coverBlend, takingLowCover ? 1f : 0f, dt * 7f);
            var hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            var spine = animator.GetBoneTransform(HumanBodyBones.Spine);
            if (!hips || !spine) return;
            hips.position -= (Vector3.up * .39f + transform.forward * .08f) * coverBlend;
            spine.rotation = Quaternion.AngleAxis(47f * coverBlend, transform.right) * spine.rotation;
            PenalColonyActor.SolveLeg(leftThigh, leftShin, leftFoot, leftToe ? leftToe : leftFoot,
                groundY + (leftToe ? .028f : .07f), .45f);
            PenalColonyActor.SolveLeg(rightThigh, rightShin, rightFoot, rightToe ? rightToe : rightFoot,
                groundY + (rightToe ? .028f : .07f), .45f);
        }

        static void ClampAction(AnimationClipPlayable clip)
        {
            double length = clip.GetAnimationClip().length;
            if (clip.GetTime() < length) return;
            clip.SetTime(Math.Max(0, length - .001));
            clip.SetSpeed(0);
        }

        void GroundBody(float delta)
        {
            if (!leftFoot || !rightFoot) return;
            if (Time.time >= nextGroundProbe)
            {
                nextGroundProbe = Time.time + .08f;
                groundY = CityStreet.LocalGround(transform, transform.position, .22f, .4f, out var floor)
                    ? floor.y : transform.position.y;
            }
            Transform leftSole = leftToe ? leftToe : leftFoot;
            Transform rightSole = rightToe ? rightToe : rightFoot;
            float leftFloor = groundY + (leftToe ? .028f : .07f);
            float rightFloor = groundY + (rightToe ? .028f : .07f);
            float leftLift = leftFloor - Mathf.Min(leftSole.position.y, leftFoot.position.y - .035f);
            float rightLift = rightFloor - Mathf.Min(rightSole.position.y, rightFoot.position.y - .035f);
            Vector3 rest = visual.parent ? visual.parent.TransformPoint(restingPosition) : restingPosition;
            float appliedOffset = visual.position.y - rest.y;
            float correction = appliedOffset + Mathf.Min(leftLift, rightLift);
            if (Mathf.Max(leftLift, rightLift) > .15f)
                correction = Mathf.Max(correction, appliedOffset + Mathf.Max(leftLift, rightLift) - .12f);
            float next = Mathf.Lerp(contactOffset, Mathf.Clamp(correction, -.18f, .60f), 1f - Mathf.Exp(-delta * 24f));
            // Correct large penetrations this frame. Smooth the release when the pose stands up again.
            if (Mathf.Min(leftLift, rightLift) > .09f) next = Mathf.Max(next, Mathf.Min(.60f, correction));
            visual.position += Vector3.up * (next - appliedOffset);
            contactOffset = next;
            PenalColonyActor.SolveLeg(leftThigh, leftShin, leftFoot, leftSole, leftFloor);
            PenalColonyActor.SolveLeg(rightThigh, rightShin, rightFoot, rightSole, rightFloor);
        }

        internal void HoldRigForBrawl()
        {
            StopGraph();
            enabled = false;
        }

        internal void Release()
        {
            StopGraph();
            Destroy(this);
        }

        void StopGraph()
        {
            if (graph.IsValid()) graph.Destroy();
            if (upperMask) Destroy(upperMask);
            upperMask = null;
            if (ownsAnimationEvents && animator) animator.fireEvents = previousFireEvents;
            ownsAnimationEvents = false;
        }

        void OnDestroy()
        {
            StopGraph();
            if (generatedAvatar) Destroy(generatedAvatar);
        }
    }
}
