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
            "Portrait pose", "Seated pose", "Alternate seated pose", "Crouch pose", "Give massage", "Romance animations"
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
                var state = m_Animator.GetCurrentAnimatorStateInfo(0);
                return state.IsName(SleepingStateName) || state.IsName(LyingDownState);
            }
        }
        bool IsInSeatedPose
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
            HomeWaitAnchor = template.HomeWaitAnchor;
            HomeSleepAnchor = template.HomeSleepAnchor;
            HomeActivityAnchor = template.HomeActivityAnchor;
            HomeDanceMusic = template.HomeDanceMusic;
            HomeVisitorPrefab = template.HomeVisitorPrefab;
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
            if (index >= labels.Length) return "Switch to " + AlternateCompanion.CompanionName;
            if (m_AtHome && index == 14 && CanReachFromBehind()) return "Touch shoulder from behind";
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
        internal bool HasCommandFocus => s_CommandOwner == null || s_CommandOwner == this;
        bool CanSwitchCompanion => AlternateCompanion != null && AlternateCompanion.isActiveAndEnabled && !AlternateCompanion.IsSeparated;
        int ActivityCommandCount => m_AtHome ? HomeCommands.Length : FieldCommands.Length;
        int CommandCount => m_MenuPage switch
        {
            HomeMenuPage.Relationship => RelationshipOptions.Length,
            HomeMenuPage.Massage => MassageOptions.Length,
            HomeMenuPage.RomanceAnimations => RomanceOptions.Length,
            HomeMenuPage.Shower => ShowerOptions.Length,
            _ => ActivityCommandCount + (CanSwitchCompanion ? 1 : 0)
        };

        internal void SelectForCommands()
        {
            if (!isActiveAndEnabled || IsSeparated || s_CommandOwner == this) return;

            CompanionBedSleep previous = s_CommandOwner != null ? s_CommandOwner : AlternateCompanion;
            if (previous != null && previous != this && previous.isActiveAndEnabled)
                previous.PauseForAlternate();
            s_CommandOwner = this;

            if (m_Companion != null) m_Companion.enabled = true;
            if (m_Agent != null && m_Agent.enabled && m_Agent.isOnNavMesh)
                m_Agent.isStopped = false;
        }

        void PauseForAlternate()
        {
            m_Dialogue?.Close();
            RemoveHomeVisitor();
            EndHomeVisit();
            if (m_Sleeping) WakeUp(false);
            if (m_Approaching) CancelApproach();
            if (m_Companion != null) m_Companion.enabled = false;

            if (m_Agent != null && m_Agent.enabled && m_Agent.isOnNavMesh)
            {
                m_Agent.ResetPath();
                m_Agent.isStopped = true;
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

            bool inside = IsInsideHome(m_PlayerInput.transform.position);
            if (inside != m_AtHome)
            {
                m_AtHome = inside;
                m_MenuOpen = false;
                if (inside)
                    PlayHomeActivity(SleepingStateName, HomeSleepAnchor);
                else
                    EndHomeVisit();
            }

            if (m_WearingHomeClothes && !IsInsideHome(transform.position)) RestoreUniform();

            UpdateRelationshipVisit(inside);
            UpdateShower();
            UpdateGesture();
            UpdateImportedRomance();
            UpdateHomeRoutine();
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
            HomeMenuPage page = m_MenuPage;
            m_MenuPage = HomeMenuPage.Commands;
            switch (page)
            {
                case HomeMenuPage.Relationship: ResolveHomeVisitor(command); return;
                case HomeMenuPage.Massage: StartMassage(MassageOptions[command].area); return;
                case HomeMenuPage.RomanceAnimations: PlayImportedRomance(command); return;
                case HomeMenuPage.Shower: RunShowerCommand(command); return;
            }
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
                    if (m_Dialogue != null && m_Dialogue.IsOpen) RecordFriendlyAttention();
                    break;

                case 4:
                    if (StartHomeDance()) RecordFriendlyAttention();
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
                case 11: StartGesture(2.1f); break;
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

            var mattress = FindHomeMattress();
            if (!mattress) return true;
            Bounds bounds = mattress.bounds;
            Vector3 forward = -mattress.transform.forward;
            Vector3 edge = new Vector3(bounds.center.x, bounds.max.y + .09f, bounds.min.z + .10f);
            transform.rotation = Quaternion.LookRotation(forward);
            transform.position += edge - hips.position;
            return true;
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
            if (!m_WearingHomeClothes) return;
            if (HomeTop != null) HomeTop.sharedMaterial = m_UniformTop;
            if (HomePants != null && HomePants != HomeTop) HomePants.sharedMaterial = m_UniformPants;
            m_WearingHomeClothes = false;
            RestoreBoots();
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

            Vector3 position = inPlace ? transform.position : anchor.position;
            Quaternion rotation = inPlace ? transform.rotation : anchor.rotation;
            if (m_HomeActivity)
            {
                transform.SetPositionAndRotation(position, rotation);
                m_Animator.Play(stateHash, 0, 0f);
                m_Animator.Update(0f);
                return true;
            }

            if (m_Sleeping) WakeUp(false);
            if (m_Approaching) CancelApproach();

            Vector3 floor = inPlace ? position : HomeActivityAnchor.position;
            if (NavMesh.SamplePosition(floor, out NavMeshHit hit, 1.2f, NavMesh.AllAreas))
                floor = hit.position;

            if (!BeginActivity(state, position, rotation)) return false;
            m_WakePosition = floor;
            m_WakeRotation = inPlace ? rotation : HomeActivityAnchor.rotation;
            m_HomeActivity = true;
            m_StowedWeapon = m_Companion.VisibleWeapon;
            if (m_StowedWeapon != null) m_StowedWeapon.SetActive(false);
            return true;
        }

        void RestoreHomeWeapon()
        {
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

        void EndHomeVisit()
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
            string message = RelationshipPrompt() ?? ShowerPrompt() ?? HomeRoutinePrompt() ?? (Time.unscaledTime < m_MessageUntil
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


