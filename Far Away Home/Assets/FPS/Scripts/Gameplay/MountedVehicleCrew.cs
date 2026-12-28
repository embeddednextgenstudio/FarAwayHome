using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.AI;

namespace FarAwayHome.Gameplay
{
    [System.Serializable]
    public struct VehicleSeatPose
    {
        public Transform Seat;
        public Vector3 LeftHand, RightHand;
        public Vector3 LeftFoot, RightFoot;
        public float Lean;
        public bool SteeringWheel;
    }

    // Owns the temporary player visual and the companion's suspended on-foot systems.
    internal sealed class MountedVehicleCrew
    {
        GameObject m_Driver;
        VehicleSeatPose m_DriverSeat;
        VehicleSeatPose m_OriginalDriverSeat;
        internal bool AllyDriving { get; private set; }
        bool m_DriverPosed, m_StandingPassenger, m_PlayerDriver;
        bool m_WaitingForCarExit;
        float m_NextCarExitCheck;
        Transform m_ExitPlayer;
        Vector3 m_PassengerBoardingFoot;
        float m_StandingBoardedAt;
        Vector3 m_StandingApproach;
        Transform m_DriverHips, m_PassengerHips;
        Avatar m_DriverAvatar, m_PassengerAvatar;
        Animator m_DriverAnimator;
        VehicleSeatPose m_PassengerPose, m_RequestedPassengerSeat;
        Vector3 m_BoardingPosition;
        float m_BoardingRange=float.PositiveInfinity;
        float m_NextBoardingCheck, m_BoardingDeadline;
        MainHubFemaleSoldierCompanion m_InvitedPassenger;
        GameObject m_PassengerWeapon;
        bool m_WeaponWasVisible;
        Transform m_PassengerSeat;
        Vector3 m_PassengerLocalPosition;
        Quaternion m_PassengerLocalRotation;
        MainHubFemaleSoldierCompanion m_Passenger;
        CompanionBedSleep m_Home;
        MainHubCompanionAnimatorDriver m_AnimationDriver;
        NavMeshAgent m_Agent;
        Animator m_Animator;
        Transform m_OriginalParent;
        Collider[] m_Colliders;
        bool[] m_ColliderStates;
        bool m_AgentEnabled, m_PassengerEnabled, m_AnimationDriverEnabled, m_AnimatorEnabled;
        Transform m_Chest;
        Quaternion m_ChestRotation;
        CompanionRinseMotion.Limb[] m_Limbs;
        CompanionRinseMotion.Limb m_GunnerRightArm, m_GunnerLeftArm;
        Quaternion m_SeatedChestRotation;

        internal GameObject Driver => m_Driver;
        internal Transform DriverHead => m_DriverAnimator && m_DriverAnimator.isHuman &&
            m_DriverAnimator.avatar && m_DriverAnimator.avatar.isValid
                ? m_DriverAnimator.GetBoneTransform(HumanBodyBones.Head) : null;
        internal Transform Passenger => m_Passenger ? m_Passenger.transform : null;
        internal MainHubFemaleSoldierCompanion PassengerCompanion => m_Passenger;

        void RestoreGunnerPose()
        {
            if (m_GunnerRightArm == null) return;
            m_GunnerRightArm.Restore();
            m_GunnerLeftArm.Restore();
            if (m_Passenger) m_Passenger.ResetWeaponGrip();
            if (m_Chest) m_Chest.localRotation = m_SeatedChestRotation;
        }

        internal void AimSeatedPassenger(Vector3 direction, float kick = 0f)
        {
            if (!m_Passenger || !m_PassengerSeat || m_GunnerRightArm == null) return;
            RestoreGunnerPose();
            if (m_PassengerWeapon) m_PassengerWeapon.SetActive(direction.sqrMagnitude > .01f);
            if (direction.sqrMagnitude < .01f) return;
            var heading = Vector3.ProjectOnPlane(direction, Vector3.up).normalized;
            var seat = m_PassengerSeat;
            float angle = Vector3.SignedAngle(seat.forward, heading, Vector3.up);
            if (m_Chest) m_Chest.rotation = Quaternion.AngleAxis(Mathf.Clamp(angle * .85f, -82f, 82f), Vector3.up) * m_Chest.rotation;
            m_Passenger.PoseWeaponGrip(direction, seat.up, kick);
        }

        internal void Board(GameObject avatar, VehicleSeatPose driverSeat, VehicleSeatPose passengerSeat,
            Vector3 playerPosition, float boardingRange=float.PositiveInfinity, MainHubFemaleSoldierCompanion invitedPassenger=null,
            bool standingPassenger=false, bool playerDriver=true, PlayerCharacterController driverController=null)
        {
            m_BoardingRange=boardingRange;
            AllyDriving = false;
            m_WaitingForCarExit = false;
            m_ExitPlayer = null;
            m_OriginalDriverSeat = driverSeat;
            m_StandingPassenger = standingPassenger;
            m_InvitedPassenger=invitedPassenger;
            if (avatar && driverSeat.Seat)
            {
                m_Driver = Object.Instantiate(avatar, driverSeat.Seat);
                m_PlayerDriver = playerDriver;
                m_Driver.name = playerDriver ? "Mounted player" : "Mounted NPC";
                HeroCelLighting.Attach(m_Driver);
                if (playerDriver)
                    FAHPlayerSpacesuit.Attach(m_Driver,
                        driverController ? driverController : Object.FindAnyObjectByType<PlayerCharacterController>());
                m_DriverSeat = driverSeat;
                m_DriverPosed = false;
                m_DriverAnimator = m_Driver.GetComponentInChildren<Animator>();
                UpdateSeating();
            }

            m_RequestedPassengerSeat = passengerSeat;
            m_BoardingPosition = playerPosition;
            m_NextBoardingCheck = Time.unscaledTime + .3f;
            m_BoardingDeadline = Time.unscaledTime + 6f;
            TryBoardPassenger(passengerSeat, playerPosition);
        }

        internal bool SwapSeats()
        {
            if (!m_Driver || !m_Passenger || m_StandingPassenger || !m_OriginalDriverSeat.Seat ||
                !m_RequestedPassengerSeat.Seat || !m_Animator || !m_Animator.isHuman) return false;
            RestoreGunnerPose();
            if (m_Chest) m_Chest.localRotation=m_ChestRotation;
            AllyDriving = !AllyDriving;
            m_DriverSeat = AllyDriving ? m_RequestedPassengerSeat : m_OriginalDriverSeat;
            m_PassengerPose = AllyDriving ? m_OriginalDriverSeat : m_RequestedPassengerSeat;
            m_Driver.transform.SetParent(m_DriverSeat.Seat,true);
            var driverAnimator = m_Driver.GetComponentInChildren<Animator>();
            m_DriverPosed = ApplyPose(driverAnimator,m_Driver.transform,m_DriverSeat);
            m_PassengerSeat = m_PassengerPose.Seat;
            var passenger = m_Passenger.transform;
            passenger.SetParent(m_PassengerSeat,true);
            ApplyPose(m_Animator,passenger,m_PassengerPose,true);
            m_PassengerLocalPosition = passenger.localPosition;
            m_PassengerLocalRotation = passenger.localRotation;
            if (m_PassengerWeapon) m_PassengerWeapon.SetActive(false);
            return true;
        }

        void TryBoardPassenger(VehicleSeatPose passengerSeat, Vector3 playerPosition)
        {
            if (!passengerSeat.Seat || m_Passenger) return;
            var preferred = CompanionBedSleep.CommandOwner;
            if (m_InvitedPassenger) m_Passenger=m_InvitedPassenger;
            else if (preferred) m_Passenger = preferred.GetComponent<MainHubFemaleSoldierCompanion>();
            if (!CanBoard(m_Passenger, m_InvitedPassenger != null) || (m_Passenger.transform.position-playerPosition).sqrMagnitude>m_BoardingRange*m_BoardingRange)
            {
                m_Passenger = null;
                float nearest = float.PositiveInfinity;
                foreach (var candidate in Object.FindObjectsByType<MainHubFemaleSoldierCompanion>())
                {
                    if (!CanBoard(candidate)) continue;
                    float distance = (candidate.transform.position - playerPosition).sqrMagnitude;
                    if (distance >= nearest || distance>m_BoardingRange*m_BoardingRange) continue;
                    nearest = distance;
                    m_Passenger = candidate;
                }
            }
            if (!m_Passenger) return;

            m_Animator = m_Passenger.GetComponentInChildren<Animator>();
            m_Home = m_Passenger.GetComponent<CompanionBedSleep>();
            m_Home?.SetVehicleSeated(true);
            m_PassengerEnabled = m_Passenger.enabled;
            m_Passenger.enabled = false;
            m_Agent = m_Passenger.GetComponent<NavMeshAgent>();
            m_AgentEnabled = m_Agent && m_Agent.enabled;
            if (m_Agent) m_Agent.enabled = false;
            m_AnimationDriver = m_Passenger.GetComponent<MainHubCompanionAnimatorDriver>();
            m_AnimationDriverEnabled = m_AnimationDriver && m_AnimationDriver.enabled;
            if (m_AnimationDriver) m_AnimationDriver.enabled = false;

            m_Colliders = m_Passenger.GetComponentsInChildren<Collider>();
            m_ColliderStates = new bool[m_Colliders.Length];
            for (int i = 0; i < m_Colliders.Length; i++)
            {
                m_ColliderStates[i] = m_Colliders[i].enabled;
                m_Colliders[i].enabled = false;
            }

            m_OriginalParent = m_Passenger.transform.parent;
            m_PassengerBoardingFoot = m_Passenger.transform.position;
            m_Passenger.transform.SetParent(passengerSeat.Seat, true);
            m_AnimatorEnabled = m_Animator.enabled;
            m_PassengerPose = passengerSeat;
            m_PassengerAvatar = m_Animator.avatar;
            m_PassengerHips = m_Animator.GetBoneTransform(HumanBodyBones.Hips);
            if (m_StandingPassenger)
            {
                m_StandingApproach = Vector3.ClampMagnitude(m_Passenger.transform.localPosition, 1.55f);
                m_StandingBoardedAt = Time.time;
                m_Passenger.transform.SetLocalPositionAndRotation(m_StandingApproach, Quaternion.identity);
            }
            else ApplyPose(m_Animator, m_Passenger.transform, passengerSeat, true);
            m_PassengerSeat = passengerSeat.Seat;
            m_PassengerLocalPosition = m_StandingPassenger ? Vector3.zero : m_Passenger.transform.localPosition;
            m_PassengerLocalRotation = m_Passenger.transform.localRotation;
            m_PassengerWeapon = m_Passenger.VisibleWeapon;
            m_WeaponWasVisible = m_PassengerWeapon && m_PassengerWeapon.activeSelf;
            if (m_PassengerWeapon) m_PassengerWeapon.SetActive(m_StandingPassenger);
        }

        internal void UpdateSeating()
        {
            if (!m_Passenger && m_RequestedPassengerSeat.Seat && Time.unscaledTime >= m_NextBoardingCheck &&
                Time.unscaledTime < m_BoardingDeadline)
            {
                m_NextBoardingCheck = Time.unscaledTime + .3f;
                TryBoardPassenger(m_RequestedPassengerSeat, m_BoardingPosition);
            }
            if (m_Driver)
            {
                if (!m_DriverAnimator) m_DriverAnimator = m_Driver.GetComponentInChildren<Animator>();
                if (m_DriverAnimator && (!m_DriverPosed || !m_DriverHips ||
                    m_DriverAnimator.enabled || m_DriverAnimator.avatar != m_DriverAvatar))
                {
                    m_DriverAnimator.applyRootMotion = false;
                    m_DriverPosed = ApplyPose(m_DriverAnimator, m_Driver.transform, m_DriverSeat);
                    if (m_DriverPosed)
                    {
                        m_DriverAvatar = m_DriverAnimator.avatar;
                        m_DriverHips = m_DriverAnimator.GetBoneTransform(HumanBodyBones.Hips);
                        if (m_PlayerDriver) ConfigurePlayerVisual(m_Driver);
                    }
                    else m_DriverHips = null;
                }
                if (m_DriverHips)
                {
                    m_Driver.transform.localRotation = Quaternion.identity;
                    m_Driver.transform.position += m_DriverSeat.Seat.position - m_DriverHips.position;
                }
            }
            if (m_Passenger && m_PassengerSeat)
            {
                Transform actor = m_Passenger.transform;
                if (actor.parent != m_PassengerSeat) actor.SetParent(m_PassengerSeat, true);
                if (m_StandingPassenger)
                {
                    float progress = Mathf.Clamp01((Time.time - m_StandingBoardedAt) / .38f);
                    actor.localPosition = Vector3.Lerp(m_StandingApproach, m_PassengerLocalPosition, progress) +
                        Vector3.up * (Mathf.Sin(progress * Mathf.PI) * .36f);
                    return;
                }
                actor.SetLocalPositionAndRotation(m_PassengerLocalPosition, m_PassengerLocalRotation);
                if (m_Animator && m_Animator.avatar && m_Animator.isHuman &&
                    (m_Animator.avatar != m_PassengerAvatar || !m_PassengerHips || m_Animator.enabled))
                {
                    ApplyPose(m_Animator, actor, m_PassengerPose, true);
                    m_PassengerAvatar = m_Animator.avatar;
                    m_PassengerHips = m_Animator.GetBoneTransform(HumanBodyBones.Hips);
                }
                if (m_PassengerHips) actor.position += m_PassengerSeat.position - m_PassengerHips.position;
            }
        }

        internal bool SnackContact {get;private set;}
        Transform snackLipBone;
        internal void SocialPose(Vector3 focus, float talk, float phase, float stand, float snack=0f, bool banana=false)
        {
            SnackContact=false;
            if(m_PlayerDriver || !m_Driver || !m_DriverAnimator || !m_DriverPosed)return;
            var seat=m_DriverSeat.Seat;
            var pose=m_DriverSeat;
            float wave=Mathf.Sin(phase*2.7f);
            pose.Lean+=Mathf.Sin(phase*.8f)*2f+talk*3f;
            pose.RightHand+=new Vector3(.10f*talk*wave,.23f*talk*(.65f+.35f*wave),.10f*talk);
            pose.LeftHand+=new Vector3(-.06f*talk,.10f*talk*(.5f+.5f*Mathf.Sin(phase*1.9f)),0);
            if(snack>0f)pose.RightHand=Vector3.Lerp(pose.RightHand,new Vector3(.20f,.23f,.47f),snack);
            if(!ApplyPose(m_DriverAnimator,m_Driver.transform,pose))return;
            var head=DriverHead;
            Quaternion initialHead=head?head.rotation:Quaternion.identity;
            if(head)
            {
                var direction=focus-head.position;
                if(direction.sqrMagnitude>.01f)
                {
                    float yaw=Mathf.Clamp(Vector3.SignedAngle(seat.forward,Vector3.ProjectOnPlane(direction,Vector3.up),Vector3.up),-55f,55f);
                    head.rotation=Quaternion.AngleAxis(yaw*.75f,seat.up)*head.rotation;
                    head.rotation=Quaternion.AngleAxis(Mathf.Sin(phase*1.6f)*2f,seat.right)*head.rotation;
                }
            }
            if(head)
            {
                var arm=new CompanionRinseMotion.Limb(m_DriverAnimator,HumanBodyBones.RightUpperArm,HumanBodyBones.RightLowerArm,HumanBodyBones.RightHand);
                if(!arm.End.Bone)return;
                Quaternion turn=head.rotation*Quaternion.Inverse(initialHead);
                Vector3 forward=turn*seat.forward, up=turn*seat.up;
                if(!snackLipBone)
                {
                    foreach(var bone in head.GetComponentsInChildren<Transform>(true))
                    {
                        string n=bone.name.ToLowerInvariant().Replace("_","").Replace(" ","");
                        if(n.Contains("lip") && (n.Contains("upper")||n.Contains("up")) &&
                            !n.Contains("left")&&!n.Contains("right")&&!n.EndsWith("l")&&!n.EndsWith("r"))
                        {snackLipBone=bone;break;}
                    }
                }
                var jaw=m_DriverAnimator.GetBoneTransform(HumanBodyBones.Jaw);
                Vector3 mouth=snackLipBone?snackLipBone.position+forward*.018f:
                    jaw?jaw.position+forward*.085f+up*.015f:head.position-up*.065f+forward*.105f;
                var hand=arm.End.Bone;
                var prop=hand.Find(banana?"Peeled banana":"Marshmallow roasting stick");
                if(prop)
                {
                    if(!prop.gameObject.activeSelf)return;
                    // Grip in anatomical palm space, independent of imported bone axes.
                    var middle=m_DriverAnimator.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
                    var thumb=m_DriverAnimator.GetBoneTransform(HumanBodyBones.RightThumbProximal);
                    if(!middle || !thumb)return;
                    Vector3 fingers=(middle.position-hand.position).normalized;
                    Vector3 across=Vector3.ProjectOnPlane(thumb.position-hand.position,fingers).normalized;
                    Vector3 palm=Vector3.Cross(fingers,across).normalized;
                    if(Vector3.Dot(palm,-seat.up)<0)palm=-palm;
                    prop.position=Vector3.Lerp(hand.position,middle.position,.72f)+palm*.022f;
                    prop.rotation=Quaternion.LookRotation(fingers,across);
                    // Align the actual food axis, not the avatar's finger axis.
                    float tipHeight=banana && prop.childCount>0?prop.GetChild(0).localPosition.y+prop.GetChild(0).localScale.y*.7f:.27f;
                    Vector3 tipLocal=new Vector3(0,tipHeight,0);
                    Vector3 tip=prop.TransformPoint(tipLocal);
                    Vector3 axis=tip-prop.position;
                    Quaternion orientation=Quaternion.FromToRotation(axis.normalized,(up*.94f-forward*.34f).normalized)*hand.rotation;
                    Vector3 offset=orientation*Quaternion.Inverse(hand.rotation)*(tip-hand.position);
                    arm.Reach(Vector3.Lerp(hand.position,mouth-offset,snack),-seat.up+seat.right,true,Quaternion.Slerp(hand.rotation,orientation,snack));
                    // Correct residual error from scaled avatar hierarchies.
                    CurlSnackFingers(m_DriverAnimator,prop.position);
                    if(snack>.95f)
                    {
                        for(int pass=0;pass<2;pass++)
                            arm.Reach(hand.position+mouth-prop.TransformPoint(tipLocal),-seat.up+seat.right,true,hand.rotation);
                        SnackContact=Vector3.Distance(prop.TransformPoint(tipLocal),mouth)<.045f;
                    }
                }
            }
        }

        static void CurlSnackFingers(Animator animator,Vector3 grip)
        {
            HumanBodyBones[] starts={HumanBodyBones.RightIndexProximal,HumanBodyBones.RightMiddleProximal,HumanBodyBones.RightRingProximal,HumanBodyBones.RightLittleProximal};
            foreach(var start in starts)
            {
                for(int j=0;j<2;j++)
                {
                    var bone=animator.GetBoneTransform((HumanBodyBones)((int)start+j));
                    var child=animator.GetBoneTransform((HumanBodyBones)((int)start+j+1));
                    if(!bone || !child)continue;
                    Vector3 along=child.position-bone.position;
                    Vector3 toward=grip-bone.position;
                    if(along.sqrMagnitude<.000001f || toward.sqrMagnitude<.000001f)continue;
                    bone.rotation=Quaternion.RotateTowards(Quaternion.identity,Quaternion.FromToRotation(along,toward),j==0?48f:65f)*bone.rotation;
                }
            }
        }

        internal static void ConfigurePlayerVisual(GameObject rider)
        {
            foreach (var collider in rider.GetComponentsInChildren<Collider>()) collider.enabled = false;
            MaximusDialogueIdle.Attach(rider, false);
            MaximusLook.Attach(rider);
            var properties = new MaterialPropertyBlock();
            foreach (var skin in rider.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var materials = skin.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    var material = materials[i];
                    if (!material) continue;
                    properties.Clear();
                    if (material.shader.name == "Shader Graphs/UMA3_HairShader_URP")
                    {
                        properties.SetColor("_BaseColor", new Color(.018f,.019f,.022f));
                        properties.SetColor("_RootColor", new Color(.008f,.009f,.012f));
                        properties.SetColor("_Tip_Color", new Color(.025f,.027f,.032f));
                        properties.SetColor("_SpecularTint", new Color(.04f,.045f,.055f));
                    }
                    else if (material.name.Contains("male_jacket_hive"))
                    {
                        var economy = FreeRoamEconomy.Instance;
                        properties.SetColor("_Color", FreeRoamEconomy.PlayerJacketColor(economy && economy.Data.playerOutfit == 1
                            ? new Color(.18f,.40f,.43f) : new Color(.055f,.085f,.13f)));
                    }
                    else continue;
                    skin.SetPropertyBlock(properties, i);
                }
            }
        }

        internal static bool CanBoard(MainHubFemaleSoldierCompanion companion, bool invited=false)
        {
            if (!companion || !companion.gameObject.activeInHierarchy) return false;
            if (!companion.TryGetComponent<Health>(out var health) || health.CurrentHealth <= 0f) return false;
            if (companion.TryGetComponent<CompanionBedSleep>(out var home) &&
                (!home.isActiveAndEnabled || (!invited && !home.HasCommandFocus) || home.IsSeparated || home.VehicleSeated)) return false;
            if (!companion.enabled && !home && !invited) return false;
            var animator = companion.GetComponentInChildren<Animator>();
            return animator && animator.isHuman && animator.avatar && animator.avatar.isValid;
        }

        internal bool ApplyPose(Animator animator, Transform root, VehicleSeatPose pose, bool restoreOnExit = false)
        {
            if (!animator || !animator.isHuman || !animator.avatar || !animator.avatar.isValid) return false;
            var hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            if (!hips) return false;

            animator.enabled = false;
            root.SetPositionAndRotation(pose.Seat.position, pose.Seat.rotation);
            if (!restoreOnExit)
            {
                using var handler = new HumanPoseHandler(animator.avatar, animator.transform);
                var neutral = new HumanPose();
                handler.GetHumanPose(ref neutral);
                System.Array.Clear(neutral.muscles, 0, neutral.muscles.Length);
                neutral.bodyRotation = Quaternion.identity;
                handler.SetHumanPose(ref neutral);
            }
            root.position += pose.Seat.position - hips.position;
            var chest = animator.GetBoneTransform(HumanBodyBones.Spine);
            var chestRotation = chest ? chest.localRotation : Quaternion.identity;
            if (chest) chest.rotation = Quaternion.AngleAxis(pose.Lean, pose.Seat.right) * chest.rotation;
            var seat = pose.Seat;
            var limbs = new[]
            {
                new CompanionRinseMotion.Limb(animator, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand),
                new CompanionRinseMotion.Limb(animator, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand),
                new CompanionRinseMotion.Limb(animator, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot),
                new CompanionRinseMotion.Limb(animator, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot)
            };
            Vector3 fingers = pose.SteeringWheel ? seat.up : seat.forward;
            Vector3 palm = pose.SteeringWheel ? seat.forward : -seat.up;
            limbs[0].Reach(seat.TransformPoint(pose.LeftHand), -seat.up - seat.right, true,
                HandOrientation(animator, limbs[0].End.Bone, true, fingers, palm));
            limbs[1].Reach(seat.TransformPoint(pose.RightHand), -seat.up + seat.right, true,
                HandOrientation(animator, limbs[1].End.Bone, false, fingers, palm));
            limbs[2].Reach(seat.TransformPoint(pose.LeftFoot), seat.forward + seat.up - seat.right * .40f, true);
            limbs[3].Reach(seat.TransformPoint(pose.RightFoot), seat.forward + seat.up + seat.right * .40f, true);
            if (restoreOnExit)
            {
                m_Limbs = limbs;
                m_Chest = chest;
                m_ChestRotation = chestRotation;
                m_SeatedChestRotation = chest ? chest.localRotation : Quaternion.identity;
                m_GunnerRightArm = new CompanionRinseMotion.Limb(animator, HumanBodyBones.RightUpperArm,
                    HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand);
                m_GunnerLeftArm = new CompanionRinseMotion.Limb(animator, HumanBodyBones.LeftUpperArm,
                    HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand);
            }
            animator.enabled = false;
            return true;
        }

        internal static Quaternion? HandOrientation(Animator animator, Transform hand, bool left, Vector3 fingers, Vector3 palm)
        {
            if (!hand) return null;
            Transform middle = animator.GetBoneTransform(left ? HumanBodyBones.LeftMiddleProximal : HumanBodyBones.RightMiddleProximal);
            Transform thumb = animator.GetBoneTransform(left ? HumanBodyBones.LeftThumbProximal : HumanBodyBones.RightThumbProximal);
            if (!middle || !thumb) return null;
            Vector3 along = middle.position - hand.position;
            Vector3 normal = Vector3.Cross(along, thumb.position - hand.position) * (left ? -1f : 1f);
            if (along.sqrMagnitude < .00001f || normal.sqrMagnitude < .00000001f) return null;
            Quaternion aim = Quaternion.FromToRotation(along, fingers);
            float roll = Vector3.SignedAngle(Vector3.ProjectOnPlane(aim * normal, fingers), palm, fingers);
            return Quaternion.AngleAxis(roll, fingers) * aim * hand.rotation;
        }

        void ClearPoseReferences()
        {
            m_Chest = null;
            m_Limbs = null;
            m_GunnerRightArm = m_GunnerLeftArm = null;
        }

        internal bool TryCarPassengerExit(Transform vehicle, Vector3? driverFoot, out Vector3 foot)
        {
            foot = default;
            if (!m_Passenger) return true;
            var seat = m_PassengerSeat;
            float side = CarDoorTransfer.Side(vehicle, seat);
            return CarDoorTransfer.TryExitFoot(vehicle, seat, side, m_Passenger.transform, null, out foot, out _, driverFoot);
        }

        internal void UpdateCarPassengerExit(Transform vehicle, bool force = false)
        {
            if (!m_WaitingForCarExit || !m_Passenger || (!force && Time.time < m_NextCarExitCheck)) return;
            m_NextCarExitCheck = Time.time + .30f;
            if (TryCarPassengerExit(vehicle, m_ExitPlayer ? m_ExitPlayer.position : null, out var foot))
                Exit(vehicle, foot, verifiedPassengerGround: true);
            else if (force)
                Exit(vehicle, m_PassengerBoardingFoot, verifiedPassengerGround: true);
        }

        internal void Exit(Transform vehicle, Vector3 destination, bool verifiedPassengerGround = false,
            bool waitForPassenger = false, Transform exitPlayer = null)
        {
            AllyDriving=false;
            m_RequestedPassengerSeat = default;
            if (m_Driver && Application.isPlaying) Object.Destroy(m_Driver);
            m_Driver = null;
            m_DriverHips = null;
            m_DriverAnimator = null;
            m_DriverAvatar = null;
            if (!m_Passenger) return;
            m_WaitingForCarExit = waitForPassenger;
            m_ExitPlayer = waitForPassenger ? exitPlayer : null;
            if (waitForPassenger)
            {
                m_NextCarExitCheck = Time.time + .18f;
                return;
            }
            var actor = m_Passenger.transform;
            RestoreGunnerPose();
            if (m_Limbs != null)
                foreach (var limb in m_Limbs) limb.Restore();
            if (m_Chest) m_Chest.localRotation = m_ChestRotation;
            ClearPoseReferences();

            actor.SetParent(m_OriginalParent, true);
            Vector3 ground = verifiedPassengerGround ? destination : Ground(vehicle, destination, actor);
            Quaternion facing = Quaternion.Euler(0f, vehicle.eulerAngles.y, 0f);
            if (verifiedPassengerGround) m_Passenger.ArriveWithPlayer(ground, facing);
            else actor.SetPositionAndRotation(ground, facing);
            if (m_Animator)
            {
                m_Animator.enabled = m_AnimatorEnabled;
                if (m_AnimatorEnabled && m_Animator.runtimeAnimatorController)
                {
                    m_Animator.Rebind();
                    m_Animator.Update(0f);
                }
            }
            if (m_AnimationDriver)
            {
                m_AnimationDriver.ResetAfterVehicleExit();
                m_AnimationDriver.enabled = m_AnimationDriverEnabled;
            }
            for (int i = 0; i < m_Colliders.Length; i++)
                if (m_Colliders[i]) m_Colliders[i].enabled = m_ColliderStates[i];
            if (!verifiedPassengerGround && m_Agent && m_AgentEnabled &&
                NavMesh.SamplePosition(ground, out NavMeshHit hit, .7f, m_Agent.areaMask))
            {
                actor.position = hit.position;
                m_Agent.enabled = true;
            }
            if (m_PassengerWeapon) m_PassengerWeapon.SetActive(m_WeaponWasVisible);
            m_PassengerWeapon = null;
            m_PassengerSeat = null;
            if (m_Home) m_Home.SetVehicleSeated(false);
            m_Passenger.enabled = m_PassengerEnabled;
            m_Passenger = null;
        }

        internal static Vector3 GroundOutsideVehicle(Transform vehicle, Vector3 hint, Transform actor)
        {
            float halfWidth = .8f;
            Vector3 right = vehicle.right;
            foreach (var renderer in vehicle.GetComponentsInChildren<MeshRenderer>())
            {
                var bounds = renderer.bounds;
                float extent = Mathf.Abs(right.x) * bounds.extents.x + Mathf.Abs(right.y) * bounds.extents.y +
                    Mathf.Abs(right.z) * bounds.extents.z;
                halfWidth = Mathf.Max(halfWidth, Mathf.Abs(Vector3.Dot(bounds.center - vehicle.position,right)) + extent);
            }
            Vector3 local = vehicle.InverseTransformPoint(hint);
            float side = local.x < 0f ? -1f : 1f;
            float width = Mathf.Max(Mathf.Abs(local.x), halfWidth + .85f);
            Vector3 best = Ground(vehicle, vehicle.TransformPoint(new Vector3(width*side,local.y,local.z)), actor);
            for (int i=0;i<4;i++)
            {
                float lateral = i < 3 ? width*side : -width*side;
                float depth = local.z + (i == 1 ? -1.65f : i == 2 ? 1.65f : 0f);
                Vector3 point = Ground(vehicle,vehicle.TransformPoint(new Vector3(lateral,local.y,depth)),actor);
                if (!Physics.CheckCapsule(point + Vector3.up*.36f,point + Vector3.up*1.53f,.34f,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)) return point;
            }
            return best;
        }

        internal static Vector3 Ground(Transform vehicle, Vector3 point, Transform actor)
        {
            float nearest = float.PositiveInfinity;
            Vector3 result = point;
            foreach (var hit in Physics.RaycastAll(point + Vector3.up * 2f, Vector3.down, 7f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (hit.transform.IsChildOf(vehicle) || (actor && hit.transform.IsChildOf(actor)) ||
                    hit.normal.y < .55f || hit.distance >= nearest) continue;
                nearest = hit.distance;
                result = hit.point + Vector3.up * .04f;
            }
            return result;
        }
    }
}
