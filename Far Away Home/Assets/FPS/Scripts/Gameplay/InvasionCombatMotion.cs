using System;
using System.Linq;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace FarAwayHome.Gameplay
{
    internal sealed class InvasionCombatMotion : MonoBehaviour
    {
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
        AnimationClipPlayable[] nodes;
        Animator animator;
        Avatar generatedAvatar;
        Transform visual;
        Vector3 restingPosition;
        Quaternion restingRotation;
        Transform leftThigh, leftShin, leftFoot, leftToe, rightThigh, rightShin, rightFoot, rightToe;
        float contactOffset, groundY, nextGroundProbe;
        Pose pose;
        float actionUntil, recoil, impact, charge, movingUntil;
        bool fallen, previousFireEvents, ownsAnimationEvents;
        internal bool HasRig => graph.IsValid();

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
            if (!animator || !animator.isHuman) return;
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
            nodes = new AnimationClipPlayable[clips.Length];
            for (int i = 0; i < nodes.Length; i++)
            {
                nodes[i] = AnimationClipPlayable.Create(graph, clips[i] ? clips[i] : clips[(int)Pose.Walk]);
                nodes[i].SetApplyFootIK(false);
                graph.Connect(nodes[i], 0, mixer, i);
            }
            AnimationPlayableOutput.Create(graph, "Combat pose", animator).SetSourcePlayable(mixer);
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
            if (!fallen && Time.time >= actionUntil) pose = direction;
        }

        internal void Charge() => charge = 1f;
        Vector3 hitDirection = Vector3.back;
        FAHEnemyCombatReactions reactions;
        internal void Flinch() => Flinch(.12f,Vector3.back);
        internal void Flinch(float fraction,Vector3 direction)
        {
            impact=Mathf.Clamp(.65f+fraction*4f,.65f,2.1f);
            hitDirection=direction;
            if (!reactions) reactions=GetComponent<FAHEnemyCombatReactions>();
        }

        internal void BeginRagdoll() => StartCoroutine(RagdollAfterFall());

        System.Collections.IEnumerator RagdollAfterFall()
        {
            yield return new WaitForSeconds(.4f);
            if (!animator || !animator.isHuman || !HasRig) yield break;
            var bones = new[]{ HumanBodyBones.Hips,HumanBodyBones.Chest,HumanBodyBones.Head,
                HumanBodyBones.LeftUpperArm,HumanBodyBones.LeftLowerArm,HumanBodyBones.RightUpperArm,HumanBodyBones.RightLowerArm,
                HumanBodyBones.LeftUpperLeg,HumanBodyBones.LeftLowerLeg,HumanBodyBones.RightUpperLeg,HumanBodyBones.RightLowerLeg };
            var bodies=new System.Collections.Generic.Dictionary<Transform,Rigidbody>();
            graph.Destroy();
            animator.enabled=false;
            foreach(var id in bones)
            {
                var joint=animator.GetBoneTransform(id);
                if (!joint || joint.lossyScale.x <= .0001f) continue;
                var body=joint.GetComponent<Rigidbody>();
                if (!body) body=joint.gameObject.AddComponent<Rigidbody>();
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
                }
                bodies[joint]=body;
                body.AddForce(transform.TransformDirection(hitDirection)*Mathf.Clamp(impact+1f,1f,3f),ForceMode.VelocityChange);
            }
            yield return new WaitForSeconds(7f);
            foreach(var body in bodies.Values) if(body) body.isKinematic=true;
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
            actionUntil = Time.time + duration;
            if (!HasRig) return;
            var node = nodes[(int)next];
            node.SetTime(0);
            node.SetSpeed(1);
        }

        void LateUpdate()
        {
            if (!fallen && Time.time >= actionUntil && Time.time >= movingUntil) pose = Pose.Aim;
            float dt = Time.deltaTime;
            if (HasRig)
            {
                int active = (int)pose;
                float blend = 1f - Mathf.Exp(-(pose == Pose.Shoot ? 45f : 13f) * dt);
                for (int i = 0; i < nodes.Length; i++)
                    mixer.SetInputWeight(i, Mathf.Lerp(mixer.GetInputWeight(i), i == active ? 1f : 0f, blend));
                var clip = nodes[active];
                double length = clip.GetAnimationClip().length;
                if (clip.GetTime() >= length)
                {
                    if (active <= (int)Pose.Right || pose == Pose.Back || pose == Pose.Run) clip.SetTime(clip.GetTime() % length);
                    else { clip.SetTime(Math.Max(0, length - .001)); clip.SetSpeed(0); }
                }
                if (visual && !fallen) GroundBody(dt);
            }

            float stagger = reactions && reactions.Interrupted ? .7f + reactions.ExecutionPose : 0f;
            if (HasRig && !fallen && (impact > .02f || stagger>0))
            {
                var chest = animator.GetBoneTransform(HumanBodyBones.Chest);
                if (chest) chest.rotation = (Quaternion.AngleAxis((hitDirection.z*13f*impact-16f*stagger), transform.right) * Quaternion.AngleAxis(-hitDirection.x*14f*impact, transform.forward)) * chest.rotation;
            }
            else if (!HasRig && visual && !(fallen && animator && !animator.enabled))
            {
                float stride = Time.time < movingUntil ? Mathf.Sin(Time.time * 12f) : 0f;
                float roll = fallen ? 78f : stride * 4f + hitDirection.x * impact * 13f + stagger * 10f;
                float pitch = charge * 6f - recoil * 12f + hitDirection.z * impact * 10f - stagger * 14f;
                var target = restingRotation * Quaternion.Euler(pitch, 0f, roll);
                visual.localRotation = Quaternion.Slerp(visual.localRotation, target, 1f - Mathf.Exp(-12f * dt));
                var offset = fallen ? Vector3.up * .32f : Vector3.up * (Mathf.Abs(stride) * .08f) - Vector3.forward * (recoil * .15f);
                visual.localPosition = Vector3.Lerp(visual.localPosition, restingPosition + offset, 1f - Mathf.Exp(-14f * dt));
            }
            recoil = Mathf.MoveTowards(recoil, 0f, dt * 5f);
            impact = Mathf.MoveTowards(impact, 0f, dt * 4f);
            charge = Mathf.MoveTowards(charge, 0f, dt * 1.1f);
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
            float correction = contactOffset + Mathf.Min(leftLift, rightLift);
            if (Mathf.Max(leftLift, rightLift) > .15f)
                correction = Mathf.Max(correction, contactOffset + Mathf.Max(leftLift, rightLift) - .12f);
            float next = Mathf.Lerp(contactOffset, Mathf.Clamp(correction, -.18f, .60f), 1f - Mathf.Exp(-delta * 24f));
            visual.position += Vector3.up * (next - contactOffset);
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
