using System.Collections.Generic;
using FarAwayHome.Gameplay.Social;
using FarAwayHome.LivingWorld;
using Unity.FPS.Game;
using UnityEngine;
using UnityEngine.AI;

namespace FarAwayHome.Gameplay
{
    [DefaultExecutionOrder(260)]
    internal sealed class CivilianMedicalResponse : MonoBehaviour
    {
        readonly List<Behaviour> paused = new();
        Health health;
        Transform posed;
        Vector3 standingPosition, fallDirection, repairPoint;
        Quaternion standingRotation, downRotation;
        Mesh poseMesh;
        readonly List<Vector3> meshVertices = new();
        readonly List<Vector3> supportVertices = new();
        readonly Vector3[] surfaceContacts = new Vector3[5];
        Vector3 floorAnchor;
        float poseAt, lastFallBlend = -1f, hitAt = -10f, nextHitVolumeFit;
        bool hasFloor;
        CapsuleCollider hitVolume;
        AudioSource reactionVoice;
        CompanionRinseMotion.Joint hitChest;
        Vector3 recoilAxis;
        bool recovering, previousInvincible;
        float localTrust, touchedAt = -20f, rememberedAttackAt = -3f;
        CompanionRinseMotion.Limb firingArm;
        CompanionRinseMotion.Joint glanceHead;
        Vector3 incident;
        float glanceAt;
        Animator aimingAnimator;
        Transform sidearm;
        Vector3 aimPoint;
        float aimUntil;
        internal bool Downed { get; private set; }
        internal Vector3 TreatmentPoint => repairPoint;

        internal static CivilianMedicalResponse Attach(GameObject actor)
        {
            if (actor.TryGetComponent<CivilianMedicalResponse>(out var existing)) return existing;
            var response = actor.AddComponent<CivilianMedicalResponse>();
            response.Configure();
            return response;
        }

        internal static bool IsDowned(Transform actor) =>
            actor && actor.TryGetComponent<CivilianMedicalResponse>(out var response) && response.Downed;

        internal float Trust
        {
            get
            {
                if (!TryGetRelationship(out var world, out var identity)) return localTrust;
                foreach (var relation in world.Ledger.State.relationships)
                    if (relation.subject == identity.Id && relation.actor == "player") return relation.trust;
                return 0f;
            }
        }

        internal void KindConversation()
        {
            if (Downed || Time.time < touchedAt + 20f || TryGetRelationship(out _, out _)) return;
            touchedAt = Time.time;
            localTrust = Mathf.Min(40f, localTrust + 5f);
        }

        void Configure()
        {
            if (!TryGetComponent<Health>(out health))
            {
                health = gameObject.AddComponent<Health>();
                health.MaxHealth = 90f;
                health.Restore(health.MaxHealth);
            }
            if (!TryGetComponent<Damageable>(out _)) gameObject.AddComponent<Damageable>();
            // UMA may rebuild its capsule. Keep projectile targeting independent of its movement colliders.
            var target = new GameObject("Civilian projectile volume");
            target.transform.SetParent(transform, false);
            hitVolume = target.AddComponent<CapsuleCollider>();
            hitVolume.isTrigger = true;
            hitVolume.center = Vector3.up * .89f;
            hitVolume.height = 1.78f;
            hitVolume.radius = .32f;
            health.OnDamaged += RememberHit;
            health.OnDie += Fall;
        }

        void RememberHit(float amount, GameObject source)
        {
            if (!Downed) ReactToHit();
            if (!source) return;
            bool fromPlayer = source.GetComponentInParent<Unity.FPS.Gameplay.PlayerCharacterController>();
            if (!fromPlayer && !source.GetComponentInParent<MainHubFemaleSoldierCompanion>()) return;
            if (!TryGetRelationship(out var world, out var identity))
            {
                localTrust = Mathf.Max(-100f, localTrust - Mathf.Max(25f, amount));
                return;
            }
            if ((fromPlayer && GetComponent<SocialResidentActor>()) || Time.time < rememberedAttackAt + 3f) return;
            rememberedAttackAt = Time.time;
            world.Ledger.Record(identity.Id, "player", SocialAct.Aggression,
                fromPlayer ? "you attacked me" : "your companion attacked me");
            world.Save();
        }

        bool TryGetRelationship(out SocialWorld world, out SocialIdentity identity)
        {
            world = SocialWorld.Instance;
            return TryGetComponent(out identity) && world && world.Ledger != null &&
                !string.IsNullOrWhiteSpace(identity.Id) && identity.Id != "player";
        }

        CarInteractionMotion dutyMotion;
        Animator dutyRig;
        Collider dutyCapsule;
        Vector3 dutyAnchor;
        void Fall()
        {
            if (Downed) return;
            LowerSidearm();
            glanceHead?.Restore();
            glanceHead = null;
            hitChest?.Restore();
            hitChest = null;
            Downed = true;
            previousInvincible = health.Invincible;
            health.Invincible = true;
            // Cancel edge traversal while its agent can still return to a valid standing position.
            Pause(GetComponent<PedestrianEdgeHop>());
            foreach (var behaviour in GetComponents<MonoBehaviour>())
                if (behaviour is MarsUmaCivilian or MeridianStreetWalker or FAHLivingWorldAgent or
                    SocialResidentActor or PenalColonyActor or PedestrianLocomotion or TrafficDriver or ShadowsGroundedVisual)
                    Pause(behaviour);
            Pause(GetComponent<NavMeshAgent>());
            var animator = GetComponentInChildren<Animator>();
            if(GetComponent<PoliceResponder>() && animator)
            {
                var profile=Resources.Load<CityLocomotionProfile>("CityLocomotion");
                var gun=GetComponent<ImportedFPSWorldGun>();
                if(gun)gun.SetDuty(false);
                dutyAnchor=transform.position;
                dutyRig=animator;
                if(profile && profile.OfficerRise && profile.OfficerFall)
                    dutyMotion=CarInteractionMotion.PlayClip(gameObject,profile.OfficerFall);
                if(dutyMotion)
                {
                    dutyCapsule=GetComponent<CapsuleCollider>();
                    if(dutyCapsule)dutyCapsule.enabled=false;
                    hitVolume.enabled=false;
                    poseAt=Time.time;
                    repairPoint=dutyAnchor+Vector3.up*.35f;
                    EmergencyResponseRobot.Dispatch(transform,false,()=>this && Downed && !recovering,BeginRevival,
                        health.LastDamageSource && health.LastDamageSource.GetComponentInParent<Unity.FPS.Gameplay.PlayerCharacterController>());
                    return;
                }
            }
            Pause(animator);
            posed = VisualRoot(animator);
            standingPosition = posed.localPosition;
            standingRotation = posed.localRotation;
            floorAnchor = transform.position;
            hasFloor = CityStreet.LocalGround(transform, floorAnchor, .55f, 3f, out floorAnchor);
            CaptureSupportMesh();
            fallDirection = ChooseFallDirection();
            var axis = Vector3.Cross(Vector3.up, fallDirection);
            Quaternion down = Quaternion.AngleAxis(88f, axis) * posed.rotation;
            downRotation = posed.parent ? Quaternion.Inverse(posed.parent.rotation) * down : down;
            lastFallBlend = -1f;
            hitVolume.enabled = false;
            GroundFallPose(0f);
            poseAt = Time.time;
            NpcReactionNotes.Report(NpcReactionNotes.Event.CivilianDown, transform.position);
            var source = health.LastDamageSource;
            bool injuredByPlayer = source && source.GetComponentInParent<Unity.FPS.Gameplay.PlayerCharacterController>();
            EmergencyResponseRobot.Dispatch(transform, false, () => this && Downed && !recovering, BeginRevival, injuredByPlayer);
        }

        Transform VisualRoot(Animator animator)
        {
            if (!animator) return transform;
            var visual = animator.transform;
            while (visual != transform && visual.parent && visual.parent != transform) visual = visual.parent;
            foreach (var skin in GetComponentsInChildren<SkinnedMeshRenderer>())
                if (skin.enabled && skin.sharedMesh && !skin.transform.IsChildOf(visual)) return transform;
            return visual;
        }

        void CaptureSupportMesh()
        {
            supportVertices.Clear();
            if (!poseMesh) poseMesh = new Mesh { name = "Civilian ground contact sample" };
            foreach (var skin in posed.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!skin.enabled || !skin.sharedMesh) continue;
                skin.BakeMesh(poseMesh, false);
                poseMesh.GetVertices(meshVertices);
                Matrix4x4 toPoseSpace = posed.worldToLocalMatrix * skin.transform.localToWorldMatrix;
                foreach (var vertex in meshVertices) supportVertices.Add(toPoseSpace.MultiplyPoint3x4(vertex));
            }
            if (supportVertices.Count == 0)
            {
                supportVertices.Add(posed.InverseTransformPoint(transform.position));
                supportVertices.Add(posed.InverseTransformPoint(transform.position + Vector3.up * 1.72f));
            }
        }

        Vector3 ChooseFallDirection()
        {
            foreach (var direction in new[] { transform.right, -transform.right, -transform.forward, transform.forward })
            {
                var heading = Vector3.ProjectOnPlane(direction, Vector3.up).normalized;
                if (heading.sqrMagnitude < .5f) continue;
                bool blocked = false;
                foreach (var hit in Physics.SphereCastAll(floorAnchor + Vector3.up * .37f, .24f, heading, 1.45f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    if (!hit.transform.IsChildOf(transform)) { blocked = true; break; }
                if (!blocked) return heading;
            }
            return Vector3.right;
        }

        void GroundFallPose(float blend)
        {
            if (!posed || Mathf.Approximately(blend, lastFallBlend)) return;
            lastFallBlend = blend;
            posed.SetLocalPositionAndRotation(standingPosition, Quaternion.Slerp(standingRotation, downRotation, blend));
            if (hasFloor)
            {
                var matrix = posed.localToWorldMatrix;
                float lift = floorAnchor.y - LowestPoint(matrix, supportVertices).y;
                // Check several points along the body when the torso and feet end up on different curb levels.
                if (blend > .25f)
                {
                    for (int i = 0; i < surfaceContacts.Length; i++)
                        surfaceContacts[i].y = float.PositiveInfinity;
                    foreach (var vertex in supportVertices)
                    {
                        Vector3 point = matrix.MultiplyPoint3x4(vertex);
                        int band = Mathf.Clamp(Mathf.FloorToInt((Vector3.Dot(point - floorAnchor, fallDirection) + .42f) / .44f),
                            0, surfaceContacts.Length - 1);
                        if (point.y < surfaceContacts[band].y) surfaceContacts[band] = point;
                    }
                    foreach (var point in surfaceContacts)
                    {
                        if (float.IsPositiveInfinity(point.y)) continue;
                        var probe = new Vector3(point.x, floorAnchor.y, point.z);
                        if (CityStreet.LocalGround(transform, probe, .34f, .85f, out var contact))
                            lift = Mathf.Max(lift, contact.y - point.y);
                    }
                }
                posed.position += Vector3.up * (lift + .015f);
            }
            repairPoint = floorAnchor + fallDirection * (.72f * blend) + Vector3.up * .30f;
        }

        internal static Vector3 LowestPoint(Matrix4x4 matrix, IReadOnlyList<Vector3> vertices)
        {
            Vector3 lowest = matrix.MultiplyPoint3x4(vertices[0]);
            for (int i = 1; i < vertices.Count; i++)
            {
                Vector3 point = matrix.MultiplyPoint3x4(vertices[i]);
                if (point.y < lowest.y) lowest = point;
            }
            return lowest;
        }

        void Pause(Behaviour behaviour)
        {
            if (!behaviour || !behaviour.enabled) return;
            paused.Add(behaviour);
            behaviour.enabled = false;
        }

        void BeginRevival()
        {
            if(dutyMotion)
            {
                dutyMotion.Dispose();
                dutyMotion=CarInteractionMotion.PlayClip(gameObject,Resources.Load<CityLocomotionProfile>("CityLocomotion").OfficerRise);
            }
            recovering = true;
            poseAt = Time.time;
        }

        void LateUpdate()
        {
            if (!Downed)
            {
                if (Time.time >= nextHitVolumeFit) FitHitVolume();
                TickHitReaction();
                TickGlance();
                if (!sidearm) return;
                if (Time.time >= aimUntil) LowerSidearm();
                else PoseSidearm();
                return;
            }
            if(dutyMotion)
            {
                // Re-evaluate the animated contact bones on sloped decks rather than rotating a frozen mesh.
                transform.position=dutyAnchor;
                if(!dutyRig || !dutyRig.avatar || !dutyRig.isHuman)return;
                Vector3 lowest=dutyRig.GetBoneTransform(HumanBodyBones.Hips).position;
                foreach(var bone in supportBones)
                {
                    var joint=dutyRig.GetBoneTransform(bone);
                    if(joint && joint.position.y<lowest.y)lowest=joint.position;
                }
                if(Physics.Raycast(new Vector3(lowest.x,dutyAnchor.y+.65f,lowest.z),Vector3.down,out var h,1.8f,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)&&h.normal.y>.65f&&!h.rigidbody)
                    transform.position=dutyAnchor+Vector3.up*Mathf.Clamp(h.point.y+.085f-lowest.y,-.22f,.22f);
                if(!recovering || Time.time-poseAt<dutyMotion.Duration)return;
                dutyMotion.Dispose();
                dutyMotion=null;
                transform.position=dutyAnchor;
                if(dutyCapsule)dutyCapsule.enabled=true;
            }
            else
            {
            float progress = Mathf.Clamp01((Time.time - poseAt) / (recovering ? .65f : .44f));
            float fallen = Mathf.SmoothStep(0f, 1f, recovering ? 1f - progress : progress);
            GroundFallPose(fallen);
            if (!recovering || progress < 1f) return;
            }

            health.Restore(health.MaxHealth);
            health.Invincible = previousInvincible;
            hitVolume.enabled = true;
            supportVertices.Clear();
            Downed = recovering = false;
            for (int i = paused.Count - 1; i >= 0; i--)
                if (paused[i]) paused[i].enabled = true;
            paused.Clear();
        }

        static readonly HumanBodyBones[] supportBones={ HumanBodyBones.LeftFoot,HumanBodyBones.RightFoot,
            HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.Head,HumanBodyBones.Chest,
            HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm,HumanBodyBones.LeftHand, HumanBodyBones.RightHand };
        void FitHitVolume()
        {
            nextHitVolumeFit = Time.time + .22f;
            var animator = GetComponentInChildren<Animator>();
            if (!animator || !animator.avatar || !animator.avatar.isValid || !animator.isHuman) return;
            var head = animator.GetBoneTransform(HumanBodyBones.Head);
            var hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            if (!head || !hips) return;
            var hipPoint = transform.InverseTransformPoint(hips.position);
            float top = transform.InverseTransformPoint(head.position).y + .24f;
            var left = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            var right = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            float bottom = left && right ? Mathf.Min(transform.InverseTransformPoint(left.position).y,
                transform.InverseTransformPoint(right.position).y) - .08f : top - 1.7f;
            hitVolume.height = Mathf.Clamp(top - bottom, .65f, 2.1f);
            hitVolume.center = new Vector3(hipPoint.x, top - hitVolume.height * .5f, hipPoint.z);
        }

        void ReactToHit()
        {
            if (Time.time < hitAt + .15f) return;
            var animator = GetComponentInChildren<Animator>();
            if (!animator || !animator.avatar || !animator.avatar.isValid || !animator.isHuman) return;
            var chest = animator.GetBoneTransform(HumanBodyBones.UpperChest);
            if (!chest) chest = animator.GetBoneTransform(HumanBodyBones.Chest);
            if (!chest) return;
            hitChest?.Restore();
            hitChest = new CompanionRinseMotion.Joint(chest);
            recoilAxis = (transform.right + transform.forward * Random.Range(-.65f, .65f)).normalized;
            hitAt = Time.time;
        }

        internal float PlayReactionClip(AudioClip clip, float volume, bool interrupt)
        {
            if (!clip) return 0f;
            if (!reactionVoice)
            {
                var emitter = new GameObject("Civilian reaction voice");
                emitter.transform.SetParent(transform, false);
                emitter.transform.localPosition = Vector3.up * 1.48f;
                reactionVoice = CarrierSound.Emitter(emitter, 28f);
                reactionVoice.minDistance = 4f;
                reactionVoice.spatialBlend = .94f;
            }
            if (reactionVoice.isPlaying && !interrupt) return 0f;
            reactionVoice.Stop();
            reactionVoice.pitch = Random.Range(.94f, 1.06f);
            reactionVoice.PlayOneShot(clip, volume);
            return clip.length / reactionVoice.pitch;
        }

        void TickHitReaction()
        {
            if (hitChest == null) return;
            hitChest.Restore();
            float t = (Time.time - hitAt) / .31f;
            if (t >= 1f || !hitChest.Bone) { hitChest = null; return; }
            float angle = 17f * Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI);
            hitChest.SetWorldRotation(Quaternion.AngleAxis(angle, recoilAxis) * hitChest.Bone.rotation);
        }

        internal void NoticeIncident(Vector3 position)
        {
            var animator = GetComponentInChildren<Animator>();
            if (!animator || !animator.avatar || !animator.avatar.isValid || !animator.isHuman) return;
            var head = animator.GetBoneTransform(HumanBodyBones.Head);
            if (!head) return;
            glanceHead?.Restore();
            glanceHead = new CompanionRinseMotion.Joint(head);
            incident = position;
            glanceAt = Time.time;
        }

        void TickGlance()
        {
            if (glanceHead == null) return;
            glanceHead.Restore();
            float elapsed = Time.time - glanceAt;
            var head = glanceHead.Bone;
            if (elapsed >= 1.65f || !head || sidearm || DialogueCloseUp.IsActive)
            {
                glanceHead = null;
                return;
            }
            var direction = Vector3.ProjectOnPlane(incident - head.position, Vector3.up);
            if (direction.sqrMagnitude < .04f) return;
            float turn = Vector3.SignedAngle(transform.forward, direction, Vector3.up);
            float weight = Mathf.Min(Mathf.InverseLerp(0f, .22f, elapsed), Mathf.InverseLerp(1.65f, .95f, elapsed));
            glanceHead.SetWorldRotation(Quaternion.AngleAxis(Mathf.Clamp(turn, -48f, 48f) * weight, Vector3.up) * head.rotation);
        }

        internal void AimSidearm(Animator animator, Transform weapon, Vector3 target)
        {
            if (aimingAnimator != animator)
            {
                LowerSidearm();
                aimingAnimator = animator;
                firingArm = new CompanionRinseMotion.Limb(animator,
                    HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand);
            }
            sidearm = weapon;
            aimPoint = target;
            aimUntil = Time.time + .75f;
            PoseSidearm();
            weapon.gameObject.SetActive(true);
        }

        void PoseSidearm()
        {
            firingArm.Restore();
            var shoulder = firingArm.Upper.Bone;
            var hand = firingArm.End.Bone;
            if (!shoulder || !hand) return;
            Vector3 direction = (aimPoint - shoulder.position).normalized;
            Vector3 heading = Vector3.ProjectOnPlane(direction, Vector3.up);
            if (heading.sqrMagnitude > .025f) transform.rotation = Quaternion.LookRotation(heading);
            firingArm.Reach(shoulder.position + direction * .56f, -Vector3.up + transform.right * .24f, true);
            Vector3 shot = aimPoint - hand.position;
            if (shot.sqrMagnitude > .025f)
                sidearm.SetPositionAndRotation(hand.position, Quaternion.LookRotation(shot));
        }

        internal void LowerSidearm()
        {
            firingArm?.Restore();
            if (sidearm) sidearm.gameObject.SetActive(false);
            sidearm = null;
        }

        void OnDestroy()
        {
            if (poseMesh) Destroy(poseMesh);
            if (!health) return;
            health.OnDamaged -= RememberHit;
            health.OnDie -= Fall;
        }
    }
}
