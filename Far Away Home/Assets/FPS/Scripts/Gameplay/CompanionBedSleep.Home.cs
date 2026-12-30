using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.AI;

namespace FarAwayHome.Gameplay
{
    public sealed partial class CompanionBedSleep
    {
        static readonly string[] FieldCommands = { "Follow me", "Take some rest", "Wake up", "Talk" };
        static readonly string[] HomeCommands =
        {
            "Change out of uniform", "Follow me", "Sleep in bed", "Wake up", "Talk", "Dance",
            "Standing pose", "Kneeling pose", "Take off boots / Put them on", "Make love",
            "Give casual clothes", "Change back into uniform", "Kiss", "French kiss", "Touch her shoulder",
            "Change to base layer", "Skin-tone base layer", "Take a shower", "Chew gum",
            "Portrait pose", "Seated pose", "Alternate seated pose", "Crouch pose", "Give massage", "Romance animations", "Plan a child together"
        };

        [Header("Player home")]
        public BoxCollider HomeInterior;
        public Transform HomeWaitAnchor;
        public string CompanionName = "Soldier";
        public CompanionBedSleep AlternateCompanion;
        public Transform HomeSleepAnchor;
        public Transform HomeActivityAnchor;
        public AudioClip HomeDanceMusic;
        public GameObject HomeVisitorPrefab;
        public Renderer[] HomeBoots;
        public Renderer[] HomeSocks;
        public Renderer HomeTop;
        public Renderer HomePants;
        public Material CasualTop;
        public Material CasualPants;
        public Material SleepwearTop;
        public Material SleepwearPants;
        public Material BaseLayerTop;
        public Material BaseLayerPants;
        public Material SkinToneBaseLayerPants;
        public Material SkinToneBaseLayerTop;
        public Material SkinToneBaseLayerShorts;
        public SkinnedMeshRenderer BaseLayerLowerBody;

        Material[] m_DefaultBaseLayerMaterials;
        bool m_WearingBaseLayer;
        bool m_PantsWereVisible;
        bool m_BaseLayerRemovedBoots;

        Material m_UniformTop;
        Material m_UniformPants;
        bool m_WearingHomeClothes;
        HomeUmaCompanion m_UmaWardrobe;
        CompanionGum m_Gum;

        internal bool IsAtHomeForVoice => HomeInterior && IsInsideHome(transform.position);
        internal bool CanSpeakGameplay => (!m_Sleeping || (m_HomeActivity && !IsInHomeBed)) && !IsSeparated && !m_MenuOpen && m_RomanceStarted<0 && m_GestureStarted<0 && m_ImportedRomanceEnds<0 && m_ShowerEnd<0;
        bool m_AtHome;
        bool m_HomeActivity;
        bool m_BootsOff;
        bool[] m_BootVisibility;
        GameObject m_StowedWeapon;
        float m_RomanceStarted = -1f;
        float m_GestureStarted = -1f;
        float m_GestureDuration;
        bool m_TouchShoulder;
        bool m_ShowTongue;
        float m_MessageUntil;
        string m_HomeMessage;

        internal static bool IsRomanceActive { get; private set; }
        internal bool IsInHomeBed
        {
            get
            {
                if (!m_HomeActivity || !m_Sleeping || !m_Animator) return false;
                if (IsResting) return true;
                var state = m_Animator.GetCurrentAnimatorStateInfo(0);
                return state.IsName(SleepingStateName) || state.IsName(LyingDownState);
            }
        }

        internal System.Action BeginSuiteBaseLayer()
        {
            if (m_UmaWardrobe) return m_UmaWardrobe.BeginSuiteBaseLayer();
            if (!HomeTop || !HomePants) return null;
            bool separate = HomeTop != HomePants;
            bool useLowerBody = separate && BaseLayerLowerBody;
            bool useBaseLayer = BaseLayerTop && (!separate || useLowerBody || BaseLayerPants);
            var topMaterial = useBaseLayer ? BaseLayerTop : SleepwearTop;
            var pantsMaterial = useBaseLayer ? BaseLayerPants : SleepwearPants;
            if (!topMaterial || (separate && !(useBaseLayer && useLowerBody) && !pantsMaterial)) return null;

            var top = HomeTop;
            var pants = HomePants;
            var lowerBody = BaseLayerLowerBody;
            var oldTop = top.sharedMaterial;
            var oldPants = pants.sharedMaterial;
            var resumeLingerie = SuspendFittedLingerie();
            bool oldPantsVisible = pants.enabled;
            bool lowerWasVisible = lowerBody && lowerBody.enabled;
            var footwear = new System.Collections.Generic.List<(Renderer renderer, bool visible)>();
            if (HomeBoots != null)
                foreach (var boot in HomeBoots)
                    if (boot) { footwear.Add((boot, boot.enabled)); boot.enabled = false; }
            if (HomeSocks != null)
                foreach (var sock in HomeSocks)
                    if (sock) { footwear.Add((sock, sock.enabled)); sock.enabled = false; }

            top.sharedMaterial = topMaterial;
            if (separate)
            {
                if (useBaseLayer && useLowerBody)
                {
                    pants.enabled = false;
                    lowerBody.enabled = true;
                }
                else
                {
                    pants.sharedMaterial = pantsMaterial;
                    pants.enabled = true;
                    if (lowerBody) lowerBody.enabled = false;
                }
            }

            return () =>
            {
                if (top) top.sharedMaterial = oldTop;
                if (pants && separate)
                {
                    pants.sharedMaterial = oldPants;
                    pants.enabled = oldPantsVisible;
                }
                if (lowerBody) lowerBody.enabled = lowerWasVisible;
                foreach (var item in footwear)
                    if (item.renderer) item.renderer.enabled = item.visible;
                resumeLingerie?.Invoke();
            };
        }

        internal System.Action BeginWaterOutfit()
        {
            if(m_UmaWardrobe)return m_UmaWardrobe.BeginWaterOutfit();
            if (!HomeTop || !HomePants || HomeTop == HomePants) return null;
            if ((!fittedLingerie || !fittedLingerie.enabled) && (!HomeTop.enabled || !HomePants.enabled)) return null;
            // Use a fitted outfit only. Swapping another character's swimsuit mesh can expose the base body.
            Material safeTop=BaseLayerLowerBody==null&&BaseLayerTop&&BaseLayerPants?BaseLayerTop:CasualTop;
            Material safePants=BaseLayerLowerBody==null&&BaseLayerTop&&BaseLayerPants?BaseLayerPants:CasualPants;
            if(!safeTop||!safePants)return null;
            var top=HomeTop;var pants=HomePants;
            var oldTop=top.sharedMaterial;var oldPants=pants.sharedMaterial;
            var resumeLingerie = SuspendFittedLingerie();
            top.sharedMaterial=safeTop;pants.sharedMaterial=safePants;
            return ()=>{
                if(top&&top.sharedMaterial==safeTop)top.sharedMaterial=oldTop;
                if(pants&&pants.sharedMaterial==safePants)pants.sharedMaterial=oldPants;
                resumeLingerie?.Invoke();
            };
        }

        internal System.Action BeginCarrierPoolOutfit()
        {
            if (m_UmaWardrobe) return m_UmaWardrobe.BeginWaterOutfit(true);
            // The fitted athlete base layer is authored for this rig and preserves body coverage.
            var restore = BeginSuiteBaseLayer();
            if (restore == null) return null;
            var lower = BaseLayerLowerBody;
            var oldLower = lower ? lower.sharedMaterials : null;
            bool skirtVisible = storeSkirt && storeSkirt.enabled;
            if (storeSkirt) storeSkirt.enabled = false;
            var swimColor = new Color(.07f, .29f, .41f);
            if (HomeTop && HomeTop.sharedMaterial)
                HomeTop.sharedMaterial = StoreFabric(HomeTop.sharedMaterial, swimColor);
            if (lower && lower.enabled && oldLower.Length > 1 && oldLower[1])
            {
                var materials = (Material[])oldLower.Clone();
                materials[1] = StoreFabric(oldLower[1], swimColor);
                lower.sharedMaterials = materials;
            }
            else if (HomePants && HomePants != HomeTop && HomePants.sharedMaterial)
                HomePants.sharedMaterial = StoreFabric(HomePants.sharedMaterial, swimColor);
            return () =>
            {
                if (lower && oldLower != null) lower.sharedMaterials = oldLower;
                if (storeSkirt) storeSkirt.enabled = skirtVisible;
                restore();
            };
        }

        internal bool ActivityMenuOpen => m_MenuOpen;
        internal BoxCollider ActivityMattress => HomeInterior ? FindHomeMattress() : null;
        internal bool IsInSeatedPose
        {
            get
            {
                if (!m_HomeActivity || !m_Animator) return false;
                var state = m_Animator.GetCurrentAnimatorStateInfo(0);
                return state.IsName("Home Seated Pose") || state.IsName("Home Alternate Seated Pose") || state.IsName("Home Seated Idle");
            }
        }

        static CompanionBedSleep s_CommandOwner;
        internal static CompanionBedSleep CommandOwner => s_CommandOwner;
        internal Material[] DefaultBaseLayerMaterials =>
            m_DefaultBaseLayerMaterials ?? (BaseLayerLowerBody ? BaseLayerLowerBody.sharedMaterials : null);

        internal void CopyHomeSetup(CompanionBedSleep template)
        {
            HomeInterior = template.HomeInterior;
            AssignedHomeMattress = template.AssignedHomeMattress;
            HomeWaitAnchor = template.HomeWaitAnchor;
            HomeSleepAnchor = template.HomeSleepAnchor;
            HomeActivityAnchor = template.HomeActivityAnchor;
            HomeDanceMusic = template.HomeDanceMusic;
            SleepPoint = template.SleepPoint;
            ApproachPoint = template.ApproachPoint;
            SleepingIdleClip = template.SleepingIdleClip;
            SleepingStateName = template.SleepingStateName;
            WakeLocomotionStateName = template.WakeLocomotionStateName;
            LocalSleepOffset = template.LocalSleepOffset;
            LocalSleepEulerAngles = template.LocalSleepEulerAngles;
        }

        string ActivityLabel(string[] labels, int index)
        {
            if (index == DismissCommandIndex) return DismissAllyLabel;
            if (index >= ActivityCommandCount) return "Switch to " + AlternateCompanion.CompanionName;
            index = DisplayedCommandIndex(index);
            if (m_AtHome && index == 14 && CanReachFromBehind()) return "Touch shoulder from behind";
            if (m_AtHome && index == 12 && (m_Suite || CompanionName == "Naomi")) return "Kiss · 30-second scene";
            if (!m_AtHome || !m_UmaWardrobe) return labels[index];
            return index switch
            {
                0 => "Change into loungewear",
                8 => "Shoes on / off",
                11 => "Change back into fieldwear",
                15 => "Tank & leggings",
                16 => "Skirt & T-shirt",
                _ => labels[index]
            };
        }

        internal void ArriveFromDesigner(int outfit)
        {
            m_AtHome = true;
            if (m_UmaWardrobe)
            {
                SetUmaOutfit(outfit);
                return;
            }
            switch (outfit)
            {

                case 1: GiveOutfit(CasualTop, CasualPants, "She arrives in casual clothes."); break;
                case 2: ChangeIntoSleepwear(); break;
                case 3: ChangeIntoBaseLayer(); break;
                case 4: ChangeIntoBaseLayer(skinTone: true); break;
            }
        }
        Vector3? m_GuestSpot;
        Quaternion m_GuestFacing;
        internal bool IsPhotoAvailable => !m_Sleeping && !VehicleSeated && !IsSeparated;

        internal void SetGuestSpot(Vector3 position, Quaternion rotation, bool waiting)
        {
            m_GuestSpot=position;
            m_GuestFacing=rotation;
            if (!waiting) return;
            if (m_Companion) m_Companion.enabled=false;
            if (m_Agent) m_Agent.enabled=false;
            transform.SetPositionAndRotation(position,rotation);
        }

        internal bool HasCommandFocus => s_CommandOwner == null || s_CommandOwner == this;
        bool CanSwitchCompanion => AlternateCompanion != null && AlternateCompanion.isActiveAndEnabled && !AlternateCompanion.IsSeparated;
        internal bool UsesStaticModel { get; set; }
        static readonly int[] StaticHomeCommands = { 1, 4 };
        static readonly int[] StaticFieldCommands = { 0, 3 };
        static readonly int[] PublicHomeCommands = { 0, 1, 2, 3, 4, 5, 6, 7, 8, 10, 11, 12, 18, 19, 20, 21, 22, 25 };
        int ActivityCommandCount => UsesStaticModel ? StaticHomeCommands.Length :
            !m_AtHome ? FieldCommands.Length :
            HomeCompanionComputer.DevelopmentUnlocked ? HomeCommands.Length : PublicHomeCommands.Length;
        int DisplayedCommandIndex(int index)
        {
            if (UsesStaticModel) return (m_AtHome ? StaticHomeCommands : StaticFieldCommands)[index];
            return m_AtHome && !HomeCompanionComputer.DevelopmentUnlocked ? PublicHomeCommands[index] : index;
        }
        int CommandCount => m_MenuPage switch
        {
            HomeMenuPage.Massage => MassageOptions.Length,
            HomeMenuPage.RomanceAnimations => RomanceOptions.Length,
            HomeMenuPage.Shower => ShowerOptions.Length,
            _ => ActivityCommandCount + (CanSwitchCompanion ? 1 : 0) + 1
        };

        internal void SelectForCommands()
        {
            if (!isActiveAndEnabled || IsSeparated || s_CommandOwner == this) return;

            CompanionBedSleep previous = s_CommandOwner != null ? s_CommandOwner : AlternateCompanion;
            if (previous != null && previous != this && previous.isActiveAndEnabled)
                previous.PauseForAlternate();
            s_CommandOwner = this;

            if (m_Companion != null) m_Companion.enabled = !m_Sleeping && !UsesStaticModel && !MarsInvasion.IsCarrierResident(this);
            if (m_Agent != null && m_Agent.enabled && m_Agent.isOnNavMesh)
                m_Agent.isStopped = false;
        }

        void PauseForAlternate()
        {
            m_Dialogue?.Close();
            if (IsResting) return;
            EndHomeVisit();
            if (m_Sleeping) WakeUp(false);
            if (m_Approaching) CancelApproach();
            if (m_Companion != null) m_Companion.enabled = false;

            if (m_Agent != null && m_Agent.enabled && m_Agent.isOnNavMesh)
            {
                m_Agent.ResetPath();
                m_Agent.isStopped = true;
            }

            if (m_GuestSpot.HasValue && HomeInterior && IsInsideHome(transform.position))
            {
                if (m_Agent) m_Agent.enabled=false;
                transform.SetPositionAndRotation(m_GuestSpot.Value,m_GuestFacing);
                return;
            }
            if (HomeInterior == null || HomeWaitAnchor == null || !IsInsideHome(transform.position))
                return;

            if (m_Agent != null && m_Agent.enabled &&
                NavMesh.SamplePosition(HomeWaitAnchor.position, out NavMeshHit hit, .8f, NavMesh.AllAreas) &&
                m_Agent.Warp(hit.position))
            {
                transform.rotation = HomeWaitAnchor.rotation;
                return;
            }

            if (m_Agent != null) m_Agent.enabled = false;
            transform.SetPositionAndRotation(HomeWaitAnchor.position, HomeWaitAnchor.rotation);
        }

        void UpdateHomeVisit()
        {
            if (HomeInterior == null || HomeSleepAnchor == null || HomeActivityAnchor == null)
                return;

            bool inside = IsInsideHome(m_PlayerInput.transform.position) &&
                (!m_Suite || IsInsideHome(transform.position));
            if (inside != m_AtHome)
            {
                m_AtHome = inside;
                m_MenuOpen = false;
                if (inside && !UsesStaticModel && !IsResting)
                    PlayHomeActivity("Home Standing Pose", HomeWaitAnchor);
                else if (!inside)
                    EndHomeVisit();
            }

            if (m_WearingHomeClothes && !IsInsideHome(transform.position)) RestoreUniform();

            if (UsesStaticModel) return;
            UpdateShower();
            UpdateGesture();
            UpdateImportedRomance();
            if (!IsResting && !m_Suite) UpdateHomeRoutine();
            if (m_Gum && m_Gum.IsChewing && (!m_HomeActivity || !CanSpendTimeTogether() || !IsInsideHome(transform.position) ||
                (m_Dialogue != null && m_Dialogue.IsOpen)))
                m_Gum.StopChewing();
            if (m_RomanceStarted < 0f) return;
            if (!m_PlayerInput.CanProcessInput() || !CanSpendTimeTogether())
            {
                EndRomance();
                return;
            }
            if (Time.unscaledTime - m_RomanceStarted < 2.5f) return;

            EndRomance();
            RecordPartnerAttention();
            var player = m_PlayerInput.GetComponent<PlayerCharacterController>();
            if (player != null)
                ShowHomeMessage(player.RewardCompanionIntimacy()
                    ? "Maximum stamina increased by 25. Stamina restored."
                    : "Stamina restored.");
        }

        void RunCommand(int command)
        {
            if (!HasCommandFocus || command < 0 || command >= CommandCount) return;
            DialogueCloseUp.End(this);
            HomeMenuPage page = m_MenuPage;
            m_MenuPage = HomeMenuPage.Commands;
            if (page != HomeMenuPage.Commands && !HomeCompanionComputer.DevelopmentUnlocked) return;
            switch (page)
            {
                case HomeMenuPage.Massage: StartMassage(MassageOptions[command].area); return;
                case HomeMenuPage.RomanceAnimations: PlayImportedRomance(command); return;
                case HomeMenuPage.Shower: RunShowerCommand(command); return;
            }
            if(command==DismissCommandIndex){DismissFromGroup();return;}
            InterruptHomeRoutine();
            if (m_ShowerEnd > 0f)
            {
                ShowHomeMessage("The shower is occupied.");
                return;
            }
            if (m_Gum) m_Gum.StopChewing();
            if (CanSwitchCompanion && command == ActivityCommandCount)
            {
                AlternateCompanion.SelectForCommands();
                return;
            }

            command = DisplayedCommandIndex(command);
            if (m_AtHome && command == 0)
            {
                ChangeIntoSleepwear();
                return;
            }

            switch (m_AtHome ? command - 1 : command)
            {
                case 0: CommandFollow(); break;
                case 1: CommandRest(); break;
                case 2: WakeUp(); break;
                case 3:
                    m_Dialogue?.Open();
                    break;

                case 4:
                    StartHomeDance();
                    break;
                case 5: PlayHomeActivity("Home Standing Pose", HomeActivityAnchor); break;
                case 6: PlayHomeActivity("Home Kneeling Pose", HomeActivityAnchor); break;
                case 7: ToggleBoots(); break;
                case 8: StartRomance(); break;
                case 9:
                    if (m_UmaWardrobe) SetUmaOutfit(1);
                    else GiveOutfit(CasualTop, CasualPants, "She changes into casual clothes.");
                    break;
                case 10: RestoreUniform(); ShowHomeMessage("She puts her uniform back on."); break;
                case 11:
                    if (!StartCinematicRoseyKiss() && CompanionName != "Naomi") StartGesture(2.1f);
                    break;
                case 12: StartGesture(4.1f, showTongue: true); break;
                case 13: StartGesture(2.3f, touchShoulder: true); break;
                case 14: ChangeIntoBaseLayer(); break;
                case 15: ChangeIntoBaseLayer(skinTone: true); break;
                case 16: StartShower(); break;
                case 17: ChewGum(); break;
                case 18: PlayHomeActivity("Home Portrait Pose", HomeActivityAnchor); break;
                case 19: PlaySeatedPose("Home Seated Pose"); break;
                case 20: PlaySeatedPose("Home Alternate Seated Pose"); break;
                case 21: PlayHomeActivity("Home Crouch Pose", HomeActivityAnchor); break;
                case 22: OpenMassageMenu(); break;
                case 23: OpenCommandPage(HomeMenuPage.RomanceAnimations); break;
                case 24: PlanFamilyChild(); break;
            }
        }

        void ChewGum()
        {
            if (!CanSpendTimeTogether() || !IsInsideHome(transform.position) ||
                !PlayHomeActivity("Home Standing Pose", HomeActivityAnchor))
                return;

            if (!m_Gum) m_Gum = gameObject.AddComponent<CompanionGum>();
            m_Gum.StartChewing(m_Animator);
        }

        bool PlaySeatedPose(string state)
        {
            if (!PlayHomeActivity(state, HomeActivityAnchor)) return false;
            var hips = m_Animator.isHuman && m_Animator.avatar && m_Animator.avatar.isValid
                ? m_Animator.GetBoneTransform(HumanBodyBones.Hips)
                : null;
            if (!hips) return true;

            var mattress = m_PoseMattress;
            if (!mattress) return true;
            Bounds bounds = mattress.bounds;
            Vector3 forward = -mattress.transform.forward;
            Vector3 edge = new Vector3(bounds.center.x, bounds.max.y + SeatedPelvisClearance, bounds.min.z + .035f);
            transform.rotation = Quaternion.LookRotation(forward);
            transform.position += edge - hips.position;
            SetSeatedSupport(edge.y);
            return true;
        }

        FAHModularSlidingDoor m_BedroomDoor, m_StreetDoor;
        bool m_FoundHomeDoors;
        BoxCollider m_ExitMattress;
        Vector3 m_ActivityPosition, m_SharedSleepShift;
        internal void SetSharedSleepShift(Vector3 shift) => m_SharedSleepShift = shift;
        float m_SeatRootY;
        float m_SeatHipY = float.NegativeInfinity;
        BoxCollider m_PoseMattress;
        Renderer m_PosePillow;
        CompanionRinseMotion.Limb m_LeftArm, m_RightArm, m_LeftLeg, m_RightLeg;
        Transform m_PoseHead, m_PoseHips, m_LeftToe, m_RightToe;
        Avatar m_PoseAvatar;
        bool m_ImportedPose;
        float SeatedPelvisClearance => (m_ImportedPose ? .22f : .205f) * transform.lossyScale.y;

        internal void ConfigureImportedPose(SkinnedMeshRenderer hair)
        {
            m_ImportedPose = true;
            if (hair) hair.updateWhenOffscreen = true;
        }

        internal bool TryGetHomeExit(Vector3 playerPosition, out Vector3 destination)
        {
            destination = default;
            if (!HomeInterior || !HomeInterior.transform.parent || IsInsideHome(playerPosition)) return false;
            Vector3 position = transform.position;
            if (!m_FoundHomeDoors)
            {
                foreach (var door in HomeInterior.transform.parent.GetComponentsInChildren<FAHModularSlidingDoor>())
                {
                    if (door.transform.parent.name == "Bedroom Door Orientation") m_BedroomDoor = door;
                    else if (!m_StreetDoor) m_StreetDoor = door;
                }
                m_ExitMattress = FindHomeMattress();
                m_FoundHomeDoors = true;
            }

            if (!IsInsideHome(position) && (!m_StreetDoor ||
                (position - m_StreetDoor.transform.position).sqrMagnitude > 9f ||
                Vector3.Dot(position - m_StreetDoor.transform.position, m_StreetDoor.transform.forward) < -.8f))
                return false;
            if (m_BedroomDoor &&
                Vector3.Dot(position - m_BedroomDoor.transform.position, m_BedroomDoor.transform.forward) < .75f)
            {
                if (TryGetBedExitWaypoint(position, out destination)) return true;
                destination = DoorWaypoint(m_BedroomDoor, position, m_BedroomDoor.transform.forward, .66f, 1.05f);
                return true;
            }

            if (!m_StreetDoor) return false;
            destination = DoorWaypoint(m_StreetDoor, position, -m_StreetDoor.transform.forward, 1.1f, 1.4f);
            return true;
        }

        bool TryGetBedExitWaypoint(Vector3 position, out Vector3 waypoint)
        {
            waypoint = default;
            if (!m_ExitMattress) return false;
            Transform bed = m_ExitMattress.transform;
            Vector3 right = bed.right;
            Vector3 forward = bed.forward;
            Vector3 fromBed = position - bed.position;
            float width = m_ExitMattress.size.x * Mathf.Abs(bed.lossyScale.x) * .5f;
            float length = m_ExitMattress.size.z * Mathf.Abs(bed.lossyScale.z) * .5f;
            float side = Vector3.Dot(fromBed, right);
            float depth = Vector3.Dot(fromBed, forward);
            float aisle = width + 1.48f;
            float foot = -length - .92f;
            if (side >= aisle - .26f) return false;

            if (side < -width && depth > foot + .26f)
                waypoint = bed.position + right * Mathf.Min(side, -width - .72f) + forward * foot;
            else if (depth <= -length - .55f || side <= -width)
                waypoint = bed.position + right * aisle + forward * foot;
            else
                return false;
            waypoint.y = m_BedroomDoor.transform.position.y;
            return true;
        }

        static Vector3 DoorWaypoint(FAHModularSlidingDoor door, Vector3 position, Vector3 exitDirection, float approachDistance, float exitDistance)
        {
            Transform doorway = door.transform;
            if ((position - doorway.position).sqrMagnitude < 16f) door.RequestOpen();
            float depth = Vector3.Dot(position - doorway.position, exitDirection);
            float lateral = Mathf.Abs(Vector3.Dot(position - doorway.position, doorway.right));
            return doorway.position + exitDirection * (depth < 0f && lateral > .38f ? -approachDistance : exitDistance);
        }

        void SetSeatedSupport(float hipY)
        {
            m_SeatRootY = transform.position.y;
            m_SeatHipY = hipY;
        }

        void ClearBedHandOffsets()
        {
            m_LeftArm?.Restore();
            m_RightArm?.Restore();
            m_LeftLeg?.Restore();
            m_RightLeg?.Restore();
        }

        void ApplyHomePoseClearance()
        {
            ClearBedHandOffsets();
            if (!m_HomeActivity && !m_ImportedPose) return;
            if (!m_Animator || !m_Animator.avatar || !m_Animator.avatar.isValid || !m_Animator.isHuman) return;
            if (m_PoseAvatar != m_Animator.avatar || !m_PoseHead)
            {
                m_PoseAvatar = m_Animator.avatar;
                m_PoseHead = m_Animator.GetBoneTransform(HumanBodyBones.Head);
                m_PoseHips = m_Animator.GetBoneTransform(HumanBodyBones.Hips);
                m_LeftToe = m_Animator.GetBoneTransform(HumanBodyBones.LeftToes);
                m_RightToe = m_Animator.GetBoneTransform(HumanBodyBones.RightToes);
                m_LeftArm = new CompanionRinseMotion.Limb(m_Animator, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand);
                m_RightArm = new CompanionRinseMotion.Limb(m_Animator, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand);
                m_LeftLeg = new CompanionRinseMotion.Limb(m_Animator, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot);
                m_RightLeg = new CompanionRinseMotion.Limb(m_Animator, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot);
            }

            if (IsInHomeBed && m_PoseMattress)
            {
                if (m_PoseHead && !m_RomanceMattress)
                {
                    Vector3 sleepAnchor = m_ActivityPosition + m_SharedSleepShift;
                    Vector3 head = m_PoseHead.position + sleepAnchor - transform.position;
                    float lift = SurfaceLift(head, m_PoseMattress.bounds, m_ImportedPose ? .15f : .095f);
                    if (m_PosePillow) lift = Mathf.Max(lift, SurfaceLift(head, m_PosePillow.bounds, .10f));
                    transform.position = sleepAnchor + Vector3.up * Mathf.Min(lift, .28f);
                }
                if (m_PosePillow)
                {
                    Bounds pillow = m_PosePillow.bounds;
                    ClearLimbSurface(m_LeftLeg, pillow, .10f, transform.forward, true);
                    ClearLimbSurface(m_RightLeg, pillow, .10f, transform.forward, true);
                }
                return;
            }

            if (IsInSeatedPose)
            {
                bool shower = m_ShowerEnd > 0f && m_Shower;
                Collider surface = shower ? m_Shower.Bench : m_PoseMattress;
                if (!surface) return;
                if (m_PoseHips && !float.IsNegativeInfinity(m_SeatHipY))
                {
                    float hipAtAnchor = m_PoseHips.position.y + m_SeatRootY - transform.position.y;
                    float lift = Mathf.Clamp(m_SeatHipY - hipAtAnchor, 0f, .20f);
                    Vector3 position = transform.position;
                    position.y = m_SeatRootY + lift;
                    transform.position = position;
                }
                Bounds top = surface.bounds;
                ClearLimbSurface(m_LeftArm, top, .105f, -transform.right, true);
                ClearLimbSurface(m_RightArm, top, .105f, transform.right, true);
                if (shower)
                {
                    ClearLimbSurface(m_LeftLeg, top, .105f, transform.forward, true);
                    ClearLimbSurface(m_RightLeg, top, .105f, transform.forward, true);
                }
                return;
            }

            if (m_ImportedPose && (!m_Sleeping || (m_HomeActivity && m_ShowerEnd <= 0f &&
                m_Animator.GetCurrentAnimatorStateInfo(0).IsName("Home Standing Pose"))))
            {
                GroundImportedFoot(m_LeftLeg, m_LeftToe);
                GroundImportedFoot(m_RightLeg, m_RightToe);
            }
        }

        static float SurfaceLift(Vector3 point, Bounds surface, float clearance)
        {
            if (Mathf.Abs(point.x - surface.center.x) > surface.extents.x + clearance ||
                Mathf.Abs(point.z - surface.center.z) > surface.extents.z + clearance ||
                point.y < surface.min.y - .23f) return 0f;
            return Mathf.Max(0f, surface.max.y + clearance - point.y);
        }

        static void ClearLimbSurface(CompanionRinseMotion.Limb limb, Bounds surface, float clearance,
            Vector3 pole, bool includeLowerJoint = false)
        {
            if (!limb.End.Bone || !limb.Lower.Bone) return;
            Vector3 point = limb.End.Bone.position;
            float lift = SurfaceLift(point, surface, clearance);
            if (includeLowerJoint)
                lift = Mathf.Max(lift, SurfaceLift(limb.Lower.Bone.position, surface, clearance) * 1.3f);
            if (lift > .001f) limb.Reach(point + Vector3.up * lift, pole);
        }

        void GroundImportedFoot(CompanionRinseMotion.Limb leg, Transform toe)
        {
            if (!leg.End.Bone) return;
            Vector3 ankle = leg.End.Bone.position;
            float sole = toe ? Mathf.Min(ankle.y - .055f, toe.position.y - .038f) : ankle.y - .075f;
            float lift = transform.position.y + .012f - sole;
            if (lift > .001f && lift <= .28f)
                leg.Reach(ankle + Vector3.up * lift, transform.forward);
        }

        bool IsInsideHome(Vector3 position)
        {
            Vector3 local = HomeInterior.transform.InverseTransformPoint(position) - HomeInterior.center;
            Vector3 half = HomeInterior.size * 0.5f;
            return Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.y) <= half.y &&
                   Mathf.Abs(local.z) <= half.z;
        }

        void ChangeIntoSleepwear()
        {
            if (m_UmaWardrobe)
            {
                SetUmaOutfit(2);
                return;
            }
            if (GiveOutfit(SleepwearTop, SleepwearPants, "She changes out of her uniform into sleepwear.") &&
                !m_BootsOff && HomeBoots != null && HomeBoots.Length > 0)
                RemoveBoots();
        }

        void ChangeIntoBaseLayer(bool skinTone = false)
        {
            if (!HomeCompanionComputer.DevelopmentUnlocked) return;
            if (m_UmaWardrobe)
            {
                SetUmaOutfit(skinTone ? 4 : 3);
                return;
            }
            Material coveredPants = skinTone ? SkinToneBaseLayerPants : BaseLayerPants;
            if (BaseLayerLowerBody == null && HomeTop != null && (HomeTop == HomePants || coveredPants != null))
            {
                Material outfit = skinTone ? SkinToneBaseLayerTop : BaseLayerTop;
                if (GiveOutfit(outfit, coveredPants, "She changes into her base layer.") &&
                    !m_BootsOff && HomeBoots != null && HomeBoots.Length > 0)
                    RemoveBoots();
                return;
            }
            if (HomePants == null || BaseLayerLowerBody == null) return;
            if (skinTone && (SkinToneBaseLayerShorts == null || BaseLayerLowerBody.sharedMaterials.Length < 2))
                return;

            Material top = skinTone ? SkinToneBaseLayerTop : BaseLayerTop;
            string message = skinTone
                ? "She changes into the skin-tone base layer."
                : "She changes into her base layer.";
            if (!GiveOutfit(top, HomePants.sharedMaterial, message)) return;

            if (skinTone)
            {
                m_DefaultBaseLayerMaterials = BaseLayerLowerBody.sharedMaterials;
                var materials = (Material[])m_DefaultBaseLayerMaterials.Clone();
                materials[1] = SkinToneBaseLayerShorts;
                BaseLayerLowerBody.sharedMaterials = materials;
            }

            m_PantsWereVisible = HomePants.enabled;
            HomePants.enabled = false;
            m_BaseLayerRemovedBoots = !m_BootsOff && HomeBoots != null && HomeBoots.Length > 0;
            if (m_BaseLayerRemovedBoots) RemoveBoots();
            SetSocksVisible(false);
            BaseLayerLowerBody.enabled = true;
            m_WearingBaseLayer = true;
        }

        void RestoreBaseLayer()
        {
            if (!m_WearingBaseLayer) return;

            if (BaseLayerLowerBody != null)
            {
                BaseLayerLowerBody.enabled = false;
                if (m_DefaultBaseLayerMaterials != null)
                    BaseLayerLowerBody.sharedMaterials = m_DefaultBaseLayerMaterials;
            }
            m_DefaultBaseLayerMaterials = null;
            if (HomePants != null) HomePants.enabled = m_PantsWereVisible;
            if (m_BaseLayerRemovedBoots) RestoreBoots();

            else if (m_BootsOff) SetSocksVisible(true);
            m_WearingBaseLayer = false;
        }

        bool GiveOutfit(Material top, Material pants, string message)
        {
            if (!CanSpendTimeTogether() || !IsInsideHome(transform.position))
            {
                ShowHomeMessage("Both of you need to be inside the home to change clothes.");
                return false;
            }
            if (HomeTop == null || HomePants == null || top == null || (HomePants != HomeTop && pants == null)) return false;

            RestoreBaseLayer();
            RestoreStoreFit();
            if (!m_WearingHomeClothes)
            {
                m_UniformTop = HomeTop.sharedMaterial;
                m_UniformPants = HomePants.sharedMaterial;
            }

            HomeTop.sharedMaterial = top;
            if (HomePants != HomeTop) HomePants.sharedMaterial = pants;
            m_WearingHomeClothes = true;
            ShowHomeMessage(message);
            return true;
        }

        void SetUmaOutfit(int outfit)
        {
            if (!CanSpendTimeTogether() || !IsInsideHome(transform.position))
            {
                ShowHomeMessage("Both of you need to be inside the home to change clothes.");
                return;
            }

            m_UmaWardrobe.SetOutfit(outfit);
            m_WearingHomeClothes = outfit != 0;
            ShowHomeMessage("She changes her outfit.");
        }

        void RestoreUniform()
        {
            if (m_UmaWardrobe)
            {
                m_UmaWardrobe.SetOutfit(0);
                m_WearingHomeClothes = false;
                return;
            }
            RestoreBaseLayer();
            RestoreStoreFit();
            if (!m_WearingHomeClothes) return;
            if (HomeTop != null) HomeTop.sharedMaterial = m_UniformTop;
            if (HomePants != null && HomePants != HomeTop) HomePants.sharedMaterial = m_UniformPants;
            m_WearingHomeClothes = false;
            RestoreBoots();
        }

        float confirmChildUntil = -1f;

        void PlanFamilyChild()
        {
            var world = Social.SocialWorld.Instance;
            if (!world || !HomeInterior || !HomeActivityAnchor || !CanSpendTimeTogether() ||
                !IsInsideHome(transform.position) || !IsInsideHome(m_PlayerInput.transform.position) || IsSeparated)
            {
                ShowHomeMessage("Talk to your partner at home to plan a family.");
                return;
            }
            if (Affection < 25 && PlayerPrefs.GetInt(AffectionKey + ".Established") == 0)
            {
                ShowHomeMessage("I'd like us to spend more time together first.");
                return;
            }
            if (Time.unscaledTime > confirmChildUntil)
            {
                confirmChildUntil = Time.unscaledTime + 18f;
                ShowHomeMessage("Choose Plan a child together again to confirm.");
                return;
            }
            confirmChildUntil = -1f;
            world.PlanFamilyChild(this, out var message);
            ShowHomeMessage(message);
        }

        bool CanSpendTimeTogether()
        {
            Health health = GetComponent<Health>();
            return m_AtHome && health != null && health.CurrentHealth > 0f && !EnemiesNearby(HomeActivityAnchor.position);
        }

        bool PlayHomeActivity(string state, Transform anchor, bool inPlace = false)
        {
            if (anchor == null || !CanSpendTimeTogether())
            {
                ShowHomeMessage("She can spend time with you once it's safe.");
                return false;
            }

            int stateHash = Animator.StringToHash(state);
            if (m_Animator == null || !m_Animator.HasState(0, stateHash)) return false;
            if (state != "Home Dance") StopHomeMusic();
            ClearImportedRomance();

            ClearBedHandOffsets();
            m_PoseMattress = FindHomeMattress();
            m_PosePillow = m_PoseMattress ? m_PoseMattress.transform.parent.Find("Pillow")?.GetComponent<Renderer>() : null;
            Vector3 position = inPlace ? transform.position : anchor.position;
            m_ActivityPosition = position;
            m_SharedSleepShift = Vector3.zero;
            m_SeatHipY = float.NegativeInfinity;
            Quaternion rotation = inPlace ? transform.rotation : anchor.rotation;
            ReleaseRestPose();
            if (m_HomeActivity)
            {
                transform.SetPositionAndRotation(position, rotation);
                m_Animator.Play(stateHash, 0, 0f);
                m_Animator.Update(0f);
                return true;
            }

            if (m_Sleeping) WakeUp(false);
            if (m_Approaching) CancelApproach();

            if (!BeginActivity(state, position, rotation)) return false;
            if (!IsInsideHome(m_WakePosition))
            {
                m_WakePosition = HomeActivityAnchor.position;
                m_WakeRotation = HomeActivityAnchor.rotation;
            }
            m_HomeActivity = true;
            m_StowedWeapon = m_Companion ? m_Companion.VisibleWeapon : null;
            if (m_StowedWeapon != null) m_StowedWeapon.SetActive(false);
            return true;
        }

        void RestoreHomeWeapon()
        {
            ReleaseRestPose();
            ClearBedHandOffsets();
            ReleaseShower();
            StopHomeMusic();
            ClearImportedRomance();
            if (m_StowedWeapon != null) m_StowedWeapon.SetActive(true);
            m_StowedWeapon = null;
            m_HomeActivity = false;
        }

        void ToggleBoots()
        {
            if (m_UmaWardrobe)
            {
                if (CanSpendTimeTogether() && IsInsideHome(transform.position))
                {
                    m_UmaWardrobe.ToggleShoes();
                    ShowHomeMessage(m_UmaWardrobe.Shoes ? "She puts her shoes on." : "She takes her shoes off.");
                }
                return;
            }
            if (m_WearingBaseLayer)
            {
                ShowHomeMessage("Choose another outfit to put the boots back on.");
                return;

            }
            if (!CanSpendTimeTogether() || HomeBoots == null || HomeBoots.Length == 0) return;
            Vector3 distance = transform.position - m_PlayerInput.transform.position;
            if (distance.sqrMagnitude > 16f)
            {
                ShowHomeMessage("Move closer to your companion.");
                return;
            }

            if (m_BootsOff)
            {
                RestoreBoots();
                ShowHomeMessage("She puts her boots back on.");
                return;
            }

            RemoveBoots();
            ShowHomeMessage("She takes off her boots.");
        }

        void RemoveBoots()
        {
            m_BootVisibility = new bool[HomeBoots.Length];
            for (int i = 0; i < HomeBoots.Length; i++)
            {
                if (HomeBoots[i] == null) continue;
                m_BootVisibility[i] = HomeBoots[i].enabled;
                HomeBoots[i].enabled = false;
            }
            SetSocksVisible(true);
            m_BootsOff = true;
        }

        void RestoreBoots()
        {
            if (!m_BootsOff) return;
            for (int i = 0; i < HomeBoots.Length; i++)
                if (HomeBoots[i] != null) HomeBoots[i].enabled = m_BootVisibility[i];
            SetSocksVisible(false);
            m_BootsOff = false;
        }

        void SetSocksVisible(bool visible)
        {
            if (HomeSocks == null) return;
            foreach (Renderer sock in HomeSocks)
                if (sock != null) sock.enabled = visible;
        }

        void StartGesture(float duration, bool touchShoulder = false, bool showTongue = false)
        {
            if (!HomeCompanionComputer.DevelopmentUnlocked) return;
            if (!CanSpendTimeTogether() || !IsInsideHome(transform.position)) return;
            if (Vector3.Distance(m_PlayerInput.transform.position, transform.position) > 3f)
            {
                ShowHomeMessage("Move closer to your companion.");
                return;
            }

            bool fromBehind = touchShoulder && CanReachFromBehind();
            if (PlayHomeActivity("Home Standing Pose", HomeActivityAnchor, inPlace: fromBehind))
                BeginGesture(duration, touchShoulder, showTongue, fromBehind);
        }

        bool StartCinematicRoseyKiss()
        {
            if (CompanionName == "Naomi" && (!FreeRoamSession.MissionThreeComplete || !m_AtHome))
            {
                ShowHomeMessage("Meet Naomi in your bedroom after Mission 3.");
                return false;
            }
            if (IsResting) WakeUp(false);
            if (!RoseyKissCutscene.CanUseCompanion(this) || !CanSpendTimeTogether() || !IsInsideHome(transform.position))
            {
                ShowHomeMessage("Wait until Naomi is ready and you’re both safely inside.");
                return false;
            }
            EndGesture();
            if (!PlayHomeActivity("Home Standing Pose", HomeActivityAnchor, inPlace: !IsInHomeBed && !IsInSeatedPose)) return false;
            m_MenuOpen = false;
            if (RoseyKissCutscene.TryBegin(this)) return true;
            ShowHomeMessage("Move closer to Naomi and finish any current activity.");
            return false;
        }

        internal void CompleteCinematicKiss() => RecordPartnerAttention();

        bool CanReachFromBehind()
        {
            if (m_PlayerInput == null || IsInHomeBed || IsInSeatedPose) return false;
            Vector3 offset = m_PlayerInput.transform.position - transform.position;
            if (Mathf.Abs(offset.y) > .6f) return false;
            Vector3 horizontal = Vector3.ProjectOnPlane(offset, Vector3.up);
            return horizontal.sqrMagnitude <= 2.56f && Vector3.Dot(transform.forward, horizontal.normalized) < -.55f;
        }

        bool BeginGesture(float duration, bool touchShoulder, bool showTongue = false, bool fromBehind = false,
            CompanionMassageArea massage = CompanionMassageArea.None)
        {
            if (!DialogueCloseUp.Begin(this, transform, gesture: true, touchShoulder: touchShoulder,
                showTongue: showTongue, fromBehind: fromBehind, massage: massage))
                return false;

            m_GestureDuration = duration;
            m_TouchShoulder = touchShoulder;
            m_ShowTongue = showTongue;
            m_MassageArea = massage;
            m_GestureStarted = Time.unscaledTime;
            return true;
        }

        void UpdateGesture()
        {
            if (m_GestureStarted < 0f) return;

            float elapsed = Time.unscaledTime - m_GestureStarted;
            if (!m_PlayerInput.CanProcessInput() || !DialogueCloseUp.IsActive || !CanSpendTimeTogether())
            {
                EndGesture();
                return;
            }
            if (elapsed >= m_GestureDuration)
            {
                bool showerCare = m_ShowerCare != ShowerCare.None;
                bool massage = m_MassageArea != CompanionMassageArea.None;
                bool kissing = !massage && !m_TouchShoulder;
                if (showerCare && m_Shower) m_Shower.CompleteCare(m_ShowerCare, m_Animator);
                EndGesture();
                if (showerCare) return;
                if (massage) RewardMassage();
                else if (kissing) RecordPartnerAttention();
                return;
            }

            float lean = Mathf.Clamp01(Mathf.Min(elapsed, m_GestureDuration - elapsed) / 0.8f);
            float mouth = m_ShowTongue
                ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((elapsed - .34f) / .42f)) *
                  Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((m_GestureDuration - elapsed - .75f) / .4f))
                : 0f;
            DialogueCloseUp.SetLean(this, Mathf.SmoothStep(0f, 1f, lean), mouth, elapsed);
        }

        void EndGesture()
        {
            if (m_GestureStarted < 0f) return;
            m_GestureStarted = -1f;
            m_MassageArea = CompanionMassageArea.None;
            if (m_ShowerCare != ShowerCare.None && m_Shower) m_Shower.HideCareItem();
            m_ShowerCare = ShowerCare.None;
            DialogueCloseUp.End(this);
        }

        void StartRomance()
        {
            if (!HomeCompanionComputer.DevelopmentUnlocked) return;
            if (!CanSpendTimeTogether()) return;
            if (!m_WearingHomeClothes)
            {
                ShowHomeMessage("Ask her to change out of her uniform first.");
                return;
            }
            if (Vector3.Distance(m_PlayerInput.transform.position, HomeSleepAnchor.position) > 3f)
            {
                ShowHomeMessage("Move closer to the bed.");
                return;
            }

            if (!PlayHomeActivity(SleepingStateName, HomeSleepAnchor)) return;
            m_RomanceStarted = Time.unscaledTime;
            IsRomanceActive = true;
        }

        void EndRomance()
        {
            if (m_RomanceStarted < 0f) return;
            m_RomanceStarted = -1f;
            IsRomanceActive = false;
        }

        internal void EndResidenceVisit() => EndHomeVisit();
        internal bool DanceAtResidence(Transform point) => HomeInterior && CanSpeakGameplay &&
            PlayHomeActivity("Home Dance",point);

        internal void EndHomeVisit()
        {
            InterruptHomeRoutine();
            StopHomeMusic();
            if (m_Gum) m_Gum.StopChewing();
            m_MenuPage = HomeMenuPage.Commands;
            EndGesture();
            EndRomance();

            if (m_HomeActivity) WakeUp(false);
            RestoreBoots();
            RestoreUniform();
            m_AtHome = false;
            m_MenuOpen = false;
            m_MessageUntil = 0f;
        }

        void ShowHomeMessage(string message)
        {
            m_HomeMessage = message;
            m_MessageUntil = Time.unscaledTime + 3f;
        }

        void DrawHomeFeedback()
        {
            if (m_RomanceStarted >= 0f)
            {
                float elapsed = Time.unscaledTime - m_RomanceStarted;
                float opacity = Mathf.Clamp01(Mathf.Min(elapsed, 2.5f - elapsed) / 0.4f);
                DrawFade(opacity);
                return;
            }

            if (m_GestureStarted >= 0f)
            {
                float elapsed = Time.unscaledTime - m_GestureStarted;
                float contact = Mathf.Min(elapsed, m_GestureDuration - elapsed);
                if (!m_TouchShoulder && m_MassageArea == CompanionMassageArea.None)
                    DrawFade(Mathf.Clamp01((contact - (m_ShowTongue ? 1.25f : .67f)) / .18f));
                return;
            }

            if (!m_AtHome || m_MenuOpen || m_PlayerInput == null ||
                !m_PlayerInput.CanProcessInput() || (m_Dialogue != null && m_Dialogue.IsOpen)) return;
            string message = ShowerPrompt() ?? HomeRoutinePrompt() ?? (Time.unscaledTime < m_MessageUntil
                ? m_HomeMessage
                : "Q / D-pad Up · Companion activities");
            float width = Mathf.Min(400f, Screen.width);
            GUI.Box(new Rect((Screen.width - width) * 0.5f, Screen.height - 100f, width, 29f), message);
        }

        static void DrawFade(float opacity)
        {
            Color color = GUI.color;
            int depth = GUI.depth;
            GUI.depth = -100;
            GUI.color = new Color(0f, 0f, 0f, opacity);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = color;
            GUI.depth = depth;
        }
    }
}


