using System;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

namespace FarAwayHome.Gameplay
{
    [DisallowMultipleComponent]
    public sealed partial class HomeCompanionComputer : MonoBehaviour
    {
        public const int SlotCount = 10;
        const string RosterKey = "FarAwayHome.CompanionComputer.Roster.v1";
        const int PreviewLayer = 2;

        [Serializable]
        public sealed class ModelPreset
        {
            public string Label;
            public CompanionDialogueProfile DialogueProfile;
            public GameObject Model;
            public CompanionBedSleep Wardrobe;
            public SkinnedMeshRenderer Hair;
            public Material[] HairColors;
            public RuntimeAnimatorController Controller;
            public bool Uma;
            public HomeCompanionImports.Character Imported;
        }

        [Serializable]
        sealed class Roster
        {
            public HomeCompanionDesign[] Slots = new HomeCompanionDesign[SlotCount];
        }

        public ModelPreset[] Models;
        public CompanionBedSleep DefaultCompanion;
        public Transform ScreenPoint;
        public Transform HologramPoint;
        public Transform ArrivalPoint;
        public Material HologramMaterial;
        [Min(1f)] public float InteractionDistance = 3.2f;

        static HomeCompanionComputer s_Open;
        static int s_ClosedFrame = -1;
        public static bool CapturesInput => s_Open != null || s_ClosedFrame == Time.frameCount;

        static readonly string[] HairColors = { "Black", "Brown", "Red", "Blonde", "White" };
        static readonly string[] Outfits = { "Uniform", "Casual", "Sleepwear", "Base layer", "Skin-tone base layer" };
        static readonly Color Panel = new Color(.035f, .065f, .096f, .98f);
        static readonly Color Accent = new Color(.35f, .84f, 1f);
        static readonly Color Muted = new Color(.69f, .79f, .84f);

        Roster m_Roster;
        HomeCompanionDesign m_Draft;
        int m_SelectedSlot;
        int m_PreviewModel = -1;
        int m_ControllerRow = -1;
        GameObject m_Preview;
        HomeCompanionAppearance m_Appearance;
        RenderTexture m_PreviewTexture;
        Camera m_PreviewCamera;
        Transform m_Staging;
        PlayerInputHandler m_Player;
        Camera m_PlayerCamera;
        InputAction m_Use, m_Close;
        CursorLockMode m_OldLock;
        bool m_OldCursor;
        bool m_ShowPrompt, m_OpenedFromMenu;
        bool m_ColorPreview;
        string m_Status;
        public string StatusMessage=>m_Status;
        CompanionBedSleep m_Live, m_ReturnCompanion;
        readonly System.Collections.Generic.Dictionary<int, CompanionBedSleep> m_HomeVisitors = new();
        readonly System.Collections.Generic.Dictionary<int,int> m_GuestSpots = new();
        bool m_PhoneSummon;
        int m_InvitedSlot;
        internal const int DesignerGuestLimit = 10;

        internal string SavedContact(int slot)
        {
            var design = m_Roster?.Slots[slot];
            return design != null && design.Saved && CanSummonDesign(design) &&
                !CompanionBedSleep.IsDesignerSlotSeparated(slot) ? design.Name : null;
        }

        public bool InviteSavedContact(int slot, out string message)
        {
            if (slot < 0 || slot >= SlotCount || string.IsNullOrEmpty(SavedContact(slot)))
            { message = "Contact unavailable."; return false; }
            if (m_HomeVisitors.TryGetValue(slot,out var visitor) && visitor)
            { message = visitor.CompanionName + " is already visiting."; return true; }
            if(!CompanionRecruitmentRules.HasCapacity(out message))return false;
            if(m_PendingUma){message="A companion is still being created. Please wait.";return false;}
            if(!ArrivalPoint){message="This home has no visitor arrival point.";return false;}
            if(VisitorCount()>=DesignerGuestLimit){message="Ten visitors are active at this home. Dismiss one first.";return false;}
            var player = FindAnyObjectByType<PlayerInputHandler>();
            if (!player) { message = "Phone unavailable while driving."; return false; }
            m_Player = player;
            if (!CompanionBedSleep.CommandOwner && DefaultCompanion) DefaultCompanion.SelectForCommands();
            StartSummon(m_Roster.Slots[slot].Copy(),slot,true);
            message = "Invitation accepted. Meet them at home.";
            return true;
        }

        int VisitorCount()
        {
            int count=0;
            foreach(var visitor in m_HomeVisitors.Values) if(visitor&&visitor.isActiveAndEnabled&&!visitor.IsSeparated)count++;
            return count;
        }

        internal CompanionBedSleep VisitorAt(int slot) => m_HomeVisitors.TryGetValue(slot,out var visitor)&&visitor&&visitor.isActiveAndEnabled&&!visitor.IsSeparated ? visitor : null;
        public bool DismissVisitor(CompanionBedSleep visitor)
        {
            int found=-1;foreach(var pair in m_HomeVisitors)if(pair.Value==visitor){found=pair.Key;break;}
            if(found<0)return false;DismissContact(found);return true;
        }
        internal void DismissContact(int slot)
        {
            if (!m_HomeVisitors.TryGetValue(slot,out var visitor) || !visitor) return;
            if (CompanionBedSleep.CommandOwner == visitor && DefaultCompanion) DefaultCompanion.SelectForCommands();
            if (m_Live == visitor) m_Live = null;
            visitor.gameObject.SetActive(false);
            m_HomeVisitors.Remove(slot);
            m_GuestSpots.Remove(slot);
            Destroy(visitor.gameObject);
        }

        GUIStyle m_TitleStyle;
        GUIStyle m_LabelStyle;
        GUIStyle m_ButtonStyle;
        GUIStyle m_SlotStyle;
        GUIStyle m_ValueStyle;

        bool IsOpen => s_Open == this;

        void Awake()
        {
            m_Use = new InputAction("Use companion computer", InputActionType.Button, "<Keyboard>/e");
            m_Use.AddBinding("<Gamepad>/buttonWest");
            m_Close = new InputAction("Close companion computer", InputActionType.Button, "<Keyboard>/escape");
            m_Close.AddBinding("<Gamepad>/buttonEast");

            var stage = new GameObject("Inactive companion setup");
            stage.transform.SetParent(transform, false);
            stage.SetActive(false);
            m_Staging = stage.transform;
            SetUpControllerActions();
            LoadUmaSettings();
            LoadImports();
            LoadRoster();
        }

        void OnEnable()
        {
            m_Use?.Enable();
            m_Close?.Enable();
            m_ControllerActions?.Enable();
        }

        void OnDisable()
        {
            CloseTerminal();
            m_Use?.Disable();
            m_Close?.Disable();
            m_ControllerActions?.Disable();
        }

        void OnDestroy()
        {
            m_Use?.Dispose();
            m_Close?.Dispose();
            m_ControllerActions?.Dispose();
            foreach(var guest in m_HomeVisitors.Values) if(guest)Destroy(guest.gameObject);
            RemovePreview();
            if (m_PreviewTexture) Destroy(m_PreviewTexture);
        }

        void Update()
        {
            if (m_PhoneSummon && m_PendingUma) UpdatePendingUma();
            if (IsOpen)
            {
                if (m_OpenedFromMenu ? (!m_Player || MarsInvasion.CapturesInput ||
                    MarsInvasion.PreventsRest(m_Player.transform.position)) : !PlayerIsInside())
                    CloseTerminal();
                else if (UpdateDevelopmentPrompt()) return;
                else if (m_Close.WasPressedThisFrame())
                {
                    if (m_PickerRow >= 0) m_PickerRow = -1;
                    else CloseTerminal();
                }
                else if (m_PendingUma && !m_PhoneSummon)
                    UpdatePendingUma();

                return;
            }

            if (!m_Player)
            {
                m_Player = FindAnyObjectByType<PlayerInputHandler>();
                if (m_Player && m_Player.TryGetComponent(out PlayerCharacterController controller))
                    m_PlayerCamera = controller.PlayerCamera;
            }

            m_ShowPrompt = CanOpen();
            if (m_ShowPrompt && m_Use.WasPressedThisFrame()) OpenTerminal();
        }

        bool PlayerIsInside()
        {
            if (!m_Player || !DefaultCompanion || !DefaultCompanion.HomeInterior) return false;
            var volume = DefaultCompanion.HomeInterior;
            var local = volume.transform.InverseTransformPoint(m_Player.transform.position);
            return new Bounds(volume.center, volume.size).Contains(local);
        }

        bool CanOpen()
        {
            if (CapturesInput || !m_Player || !m_Player.CanProcessInput() || !m_PlayerCamera ||
                !ScreenPoint || !HologramPoint || !HologramMaterial || Models == null || Models.Length == 0 ||
                DialogueCloseUp.IsActive || CompanionBedSleep.IsRomanceActive || !PlayerIsInside())
                return false;

            if ((m_Player.transform.position - transform.position).sqrMagnitude > InteractionDistance * InteractionDistance)
                return false;
            Vector3 view = m_PlayerCamera.WorldToViewportPoint(ScreenPoint.position);
            return view.z > 0f && Mathf.Abs(view.x - .5f) < .28f && Mathf.Abs(view.y - .5f) < .34f;
        }

        internal bool OpenFromPlayerMenu(PlayerCharacterController actor)
        {
            if (!actor || actor.IsDead || CapturesInput || !HologramPoint || !HologramMaterial ||
                Models == null || Models.Length == 0 || MarsInvasion.PreventsRest(actor.transform.position)) return false;
            m_Player = actor.GetComponent<PlayerInputHandler>();
            m_PlayerCamera = actor.PlayerCamera;
            if (!m_Player || !m_PlayerCamera) return false;
            OpenTerminal(true);
            return IsOpen;
        }

        void OpenTerminal(bool fromMenu = false)
        {
            if (!fromMenu && !CanOpen()) return;
            m_OpenedFromMenu = fromMenu;
            LoadRoster();
            m_OldLock = Cursor.lockState;
            m_OldCursor = Cursor.visible;
            s_Open = this;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            m_ColorPreview = false;
            m_FacePreview = false;
            m_PreviewYaw = 0f;
            m_UmaTab = 0;
            m_PickerRow = -1;
            m_ControllerRow = -1;
            SelectSlot(m_SelectedSlot);
        }

        void CloseTerminal()
        {
            if (!IsOpen) return;
            CancelPendingUma();
            CloseDevelopmentPrompt();
            s_Open = null;
            m_OpenedFromMenu = false;
            s_ClosedFrame = Time.frameCount;
            Cursor.lockState = m_OldLock;
            Cursor.visible = m_OldCursor;
            if (m_PreviewCamera) m_PreviewCamera.enabled = false;
            if (m_VoicePreview) m_VoicePreview.Stop();
            RemovePreview();
        }

        void LoadRoster()
        {
            string json = PlayerPrefs.GetString(RosterKey, "");
            if (!string.IsNullOrEmpty(json))
            {
                try { m_Roster = JsonUtility.FromJson<Roster>(json); }
                catch (ArgumentException) { }
            }

            var loaded = m_Roster?.Slots;
            m_Roster = new Roster();
            if (loaded != null) Array.Copy(loaded, m_Roster.Slots, Mathf.Min(SlotCount, loaded.Length));
        }

        void SelectSlot(int slot)
        {
            m_SelectedSlot = Mathf.Clamp(slot, 0, SlotCount - 1);
            var selected = m_Roster.Slots[m_SelectedSlot];
            m_Draft = selected?.Saved == true ? selected.Copy() : new HomeCompanionDesign();
            NormalizeAvailableDraft();
            m_Draft.Voice = Mathf.Clamp(m_Draft.Voice, 0, m_VoiceLabels.Length - 1);
            m_Status = selected?.Saved == true && !IsModelAvailable(selected.Model)
                ? "Choose a character and save to replace the previous model."
                : null;
            RefreshPreview();
        }

        void SaveCurrent()
        {
            if (!CanSummonDesign(m_Draft)) { m_Status = "This companion is locked."; return; }
            NormalizeAvailableDraft();
            m_Draft.Voice = Mathf.Clamp(m_Draft.Voice, 0, m_VoiceLabels.Length - 1);
            m_Draft.Saved = true;
            m_Roster.Slots[m_SelectedSlot] = m_Draft.Copy();
#if UNITY_EDITOR
            if (!UnityEditor.SessionState.GetBool("FAH.CompanionRepair.Verification", false))
#endif
            {
                PlayerPrefs.SetString(RosterKey, JsonUtility.ToJson(m_Roster));
                PlayerPrefs.Save();
            }
            m_Status = $"Saved in slot {m_SelectedSlot + 1:00}.";
        }

        void RemovePreview()
        {
            if (m_Preview)
            {
                m_Preview.SetActive(false);
                Destroy(m_Preview);
            }
            m_Preview = null;
            m_Appearance = null;
            m_UmaPreview = null;
            m_PreviewModel = -1;
        }


        void RefreshPreview()
        {
            NormalizeAvailableDraft();
            if (m_Draft.Model != m_PreviewModel || !m_Preview)
            {
                RemovePreview();
                var preset = Models[m_Draft.Model];
                var model=ImportedModel(preset);
                if(!model){m_Status="This model could not be loaded.";return;}
                m_Preview = Instantiate(model, HologramPoint);
                m_Preview.name = "Companion Hologram";
                m_Preview.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.Euler(0f, m_PreviewYaw, 0f));
                if (preset.Uma)
                {
                    m_UmaPreview = m_Preview.AddComponent<HomeUmaCompanion>();
                    m_UmaPreview.Configure(m_UmaSettings, preset.Controller, true);
                }
                else
                {
                    m_Appearance = new HomeCompanionAppearance(m_Preview.transform, preset, GlassesPrefab);
                }
                foreach (Transform child in m_Preview.GetComponentsInChildren<Transform>(true))
                    child.gameObject.layer = PreviewLayer;
                if (IsHologramDesign(m_Draft))
                {
                    foreach (var resident in m_Preview.GetComponentsInChildren<PoseAwareResident>(true))
                        resident.enabled = false;
                    foreach (var animator in m_Preview.GetComponentsInChildren<Animator>(true))
                        animator.enabled = false;
                }
                m_PreviewModel = m_Draft.Model;
            }

            Material material = m_ColorPreview && !IsHologramDesign(m_Draft) ? null : HologramMaterial;
            if (m_UmaPreview) m_UmaPreview.Queue(m_Draft, material);
            else m_Appearance.Apply(m_Draft, true, material);
            SetupPreviewCamera();
        }

        void SetupPreviewCamera()
        {
            if (!m_PreviewCamera)
            {
                m_PreviewTexture = new RenderTexture(420, 500, 24, RenderTextureFormat.ARGB32)
                    { name = "Companion Computer Preview" };
                var cameraObject = new GameObject("Companion preview camera");
                cameraObject.transform.SetParent(transform, false);
                m_PreviewCamera = cameraObject.AddComponent<Camera>();
                m_PreviewCamera.cullingMask = 1 << PreviewLayer;
                m_PreviewCamera.clearFlags = CameraClearFlags.SolidColor;
                m_PreviewCamera.backgroundColor = new Color(.025f, .065f, .10f);
                m_PreviewCamera.orthographic = true;
                m_PreviewCamera.orthographicSize = .99f;
                m_PreviewCamera.nearClipPlane = .1f;
                m_PreviewCamera.farClipPlane = 3.4f;
                m_PreviewCamera.allowHDR = false;
                m_PreviewCamera.allowMSAA = false;
                m_PreviewCamera.targetTexture = m_PreviewTexture;
            }

            m_PreviewCamera.orthographicSize = m_FacePreview ? .30f : .99f;
            float height = m_FacePreview ? (IsUmaDraft ? 1.46f : 1.48f) * m_Draft.Height : .84f;
            Vector3 target = HologramPoint.position + Vector3.up * height;
            Vector3 offset = HologramPoint.forward * 2.2f + HologramPoint.right * .42f + Vector3.up * .1f;
            m_PreviewCamera.transform.SetPositionAndRotation(target + offset, Quaternion.LookRotation(-offset));
            m_PreviewCamera.enabled = true;
        }

        void Summon()
        {
            if (!ArrivalPoint || !m_Draft.Saved || !PlayerIsInside() || m_PendingUma) return;
            if (CompanionBedSleep.IsDesignerSlotSeparated(m_SelectedSlot))
            {
                m_Status = "You separated from this companion. Choose another slot.";
                return;
            }

            if (m_HomeVisitors.TryGetValue(m_SelectedSlot,out var present) && present)
            { DismissContact(m_SelectedSlot); }
            if (VisitorCount() >= DesignerGuestLimit) { m_Status="Guest spots are full. Dismiss a visitor first."; return; }
            if(!CompanionRecruitmentRules.HasCapacity(out m_Status))return;
            StartSummon(m_Draft.Copy(),m_SelectedSlot,false);
        }

        void StartSummon(HomeCompanionDesign design,int slot,bool phone)
        {
            if (!CanSummonDesign(design)) return;
            if(!CompanionRecruitmentRules.HasCapacity(out m_Status))return;
            m_PhoneSummon=phone;
            m_InvitedSlot=slot;
            design.Outfit = Mathf.Clamp(design.Outfit, 0, DevelopmentUnlocked ? 4 : 2);
            design.Normalize(slot,Models.Length);
            var preset = Models[design.Model];
            var model=ImportedModel(preset);
            if(!model){m_Status="This model could not be loaded.";return;}
            var go = Instantiate(model, m_Staging);
            go.name = design.Name;
            if (preset.Uma)
            {
                BeginUmaSummon(go, preset, design);
                return;
            }

            try
            {
                var appearance = new HomeCompanionAppearance(go.transform, preset, GlassesPrefab);
                appearance.Apply(design, false, null);
                FinishSummon(go, preset, design, appearance);
                m_Status=design.Name+(preset.Imported?.Stationary==true ? " arrived at their assigned bedroom bed." : " arrived. Use their commands to talk, follow or rest.");
            }
            catch(Exception exception)
            {
                Destroy(go);m_Status="Summoning failed. Your saved design is safe; please try again.";
                Debug.LogException(exception,this);
            }
        }

        void FinishSummon(GameObject go, ModelPreset preset, HomeCompanionDesign design,
            HomeCompanionAppearance appearance)
        {
            // UMA may finish asynchronously after another home or street invitation.
            if(!CompanionRecruitmentRules.HasCapacity(out m_Status)){Destroy(go);return;}
            var follower = go.AddComponent<MainHubFemaleSoldierCompanion>();
            follower.AllowUnarmed = true;
            var agent = go.GetComponent<NavMeshAgent>();
            agent.radius = .26f * design.Build;
            agent.height = 1.75f * design.Height;
            agent.speed = 3.8f;
            agent.angularSpeed = 420f;
            agent.acceleration = 12f;
            agent.enabled = false;

            var health = go.GetComponent<Health>();
            health.MaxHealth = 100f;
            health.CurrentHealth = health.MaxHealth;


            var animator = go.GetComponent<Animator>();
            bool staticModel = preset.Imported?.PreviewOnly == true || preset.Imported?.Stationary == true;
            if(preset.Imported?.Stationary==true)
            {
                follower.enabled=false;
                AnimationClip poseIdle=null;
                PoseAwareResident pose=null;
                foreach(var marker in go.GetComponentsInChildren<PoseAwareResident>(true)){if(marker.IdleAnimation)poseIdle=marker.IdleAnimation;if(marker.transform==go.transform && !pose)pose=marker;else marker.enabled=false;}
                if(!pose)pose=go.AddComponent<PoseAwareResident>();
                pose.enabled=true;
                pose.Seated=preset.Imported.Seated;pose.CharacterName=design.Name;pose.IdleAnimation=poseIdle;
            }
            var actor = go.GetComponent<Actor>();
            if (staticModel)
            {
                animator.runtimeAnimatorController = null;
                var aim = new GameObject("Chest target").transform;
                aim.SetParent(go.transform, false);
                aim.localPosition = new Vector3(0f, 1.2f, 0f);
                actor.AimPoint = aim;
                if (!go.GetComponent<Collider>())
                {
                    var capsule = go.AddComponent<CapsuleCollider>();
                    capsule.center = Vector3.up * .85f;
                    capsule.height = 1.7f;
                    capsule.radius = .26f;
                }
            }
            else
            {
                actor.AimPoint = animator.GetBoneTransform(HumanBodyBones.Chest);
                go.AddComponent<MainHubCompanionAnimatorDriver>();
            }
            if(!go.GetComponent<Collider>())
            {
                var capsule=go.AddComponent<CapsuleCollider>();capsule.height=1.75f*design.Height;
                capsule.center=Vector3.up*(capsule.height*.5f);capsule.radius=.26f*design.Build;
            }
            if(!go.GetComponentInChildren<Damageable>(true))go.AddComponent<Damageable>();
            if (m_Player.TryGetComponent(out Actor playerActor)) actor.Affiliation = playerActor.Affiliation;
            var companion = go.AddComponent<CompanionBedSleep>();
            companion.UsesStaticModel = staticModel;
            if (appearance != null) appearance.ConfigureWardrobe(companion);
            else companion.CopyHomeSetup(preset.Wardrobe);
            companion.CompanionName = design.Name;
            if(preset.DialogueProfile)
            {
                var dialogue=go.GetComponent<CompanionDialogue>();
                if(!dialogue)dialogue=go.AddComponent<CompanionDialogue>();
                dialogue.ApplyProfile(preset.DialogueProfile);
            }
            companion.SetAffectionSlot(m_InvitedSlot);
            var voice = VoiceAt(design.Voice);
            if (voice != null)
            {
                companion.WakeCommandSound = voice.Wake;
                follower.HitVoiceClips = voice.Pain;
            }
            if (!staticModel && preset.Wardrobe.TryGetComponent(out CompanionBedHair bedHair))
            {
                var hair = go.AddComponent<CompanionBedHair>();
                hair.Mattress = bedHair.Mattress;
                hair.Clearance = bedHair.Clearance;
            }

            var selected = CompanionBedSleep.CommandOwner;
            m_ReturnCompanion = selected && selected != m_Live ? selected :
                m_ReturnCompanion ? m_ReturnCompanion : DefaultCompanion;
            companion.AlternateCompanion = m_ReturnCompanion;

            int guestSpot=0;
            foreach(var existing in m_GuestSpots)
                if(existing.Value==0 && VisitorAt(existing.Key)) {guestSpot=1;break;}
            m_GuestSpots[m_InvitedSlot]=guestSpot;
            Vector3 position = ArrivalPoint.position + ArrivalPoint.right * (guestSpot==0 ? 0f : -1.35f);
            bool onMesh = NavMesh.SamplePosition(position, out NavMeshHit hit, .45f, NavMesh.AllAreas);
            if (onMesh) position = hit.position;
            go.transform.SetPositionAndRotation(position, ArrivalPoint.rotation);
            bool fromPhone=m_PhoneSummon;
            m_PhoneSummon=false;
            if (!fromPhone) CloseTerminal();
            go.transform.SetParent(null, true);
            agent.enabled = onMesh && preset.Imported?.Stationary != true;
            if (!fromPhone) companion.SelectForCommands();
            companion.ArriveFromDesigner(design.Outfit);
            companion.SetGuestSpot(position, ArrivalPoint.rotation, fromPhone);
            if (voice != null && voice.Arrival && go.TryGetComponent(out AudioSource arrival))
                arrival.PlayOneShot(voice.Arrival, .56f);

            m_HomeVisitors[m_InvitedSlot]=companion;
            m_Live = companion;
        }

        public void SummonSelectedVisitor()=>SaveAndSummon();
#if UNITY_EDITOR
        // Exercise the real invitation path without rewriting a player's saved roster.
        public GameObject SummonForVerification(HomeCompanionDesign design)
        {
            if(!Application.isPlaying)throw new InvalidOperationException("Verification summon requires Play mode.");
            if(m_HomeVisitors.TryGetValue(-1,out var previous)&&previous)Destroy(previous.gameObject);
            m_HomeVisitors.Remove(-1);
            StartSummon(design,-1,true);
            return m_HomeVisitors.TryGetValue(-1,out var visitor)&&visitor?visitor.gameObject:null;
        }
#endif
        void SaveAndSummon()
        {
            if (m_PendingUma) return;
            if (!CanSummonDesign(m_Draft)) { m_Status = "This companion is locked."; return; }
            SaveCurrent();
            Summon();
        }

        void Dismiss()
        {
            var visitor=VisitorAt(m_SelectedSlot);if(!visitor)visitor=m_Live;
            if(!visitor)visitor=CompanionBedSleep.CommandOwner;
            if(!visitor||!visitor.isActiveAndEnabled)
            {
                visitor=null;float nearest=float.MaxValue;
                foreach(var candidate in CompanionBedSleep.ActiveResidents)
                {if(!candidate||!candidate.isActiveAndEnabled||candidate.IsSeparated)continue;
                 float distance=(candidate.transform.position-transform.position).sqrMagnitude;
                 if(distance<nearest){nearest=distance;visitor=candidate;}}
            }
            if(!visitor){m_Status="No active companions to dismiss.";return;}
            string dismissedName=visitor.CompanionName;
            int slot=-1;
            foreach(var item in m_HomeVisitors)if(item.Value==visitor){slot=item.Key;break;}
            if(slot>=0)DismissContact(slot);else visitor.DismissFromGroup();
            m_Status = dismissedName+" dismissed. Active allies: "+CompanionRecruitmentRules.ActiveCount+" / 10.";
        }

        void TogglePreview()
        {
            m_ColorPreview = !m_ColorPreview;
            RefreshPreview();
        }

        void OnGUI()
        {
            if (FarAwayHome.Gameplay.PhotoMode.IsActive) return;
            if (!IsOpen)
            {
                if (m_ShowPrompt && !CapturesInput)
                    GUI.Box(new Rect((Screen.width - 330f) / 2f, Screen.height * .64f, 330f, 30f),
                        "E / X  ·  Companion computer");
                return;
            }

            HandleDevelopmentGuiShortcut();
            InitStyles();
            float scale = Mathf.Min((Screen.width - 20f) / 1040f, (Screen.height - 20f) / 594f, 1.35f);
            var oldMatrix = GUI.matrix;
            int oldDepth = GUI.depth;
            GUI.matrix = Matrix4x4.TRS(
                new Vector3((Screen.width - 1040f * scale) / 2f, (Screen.height - 594f * scale) / 2f),
                Quaternion.identity, new Vector3(scale, scale, 1f));
            GUI.depth = -50;

            Fill(new Rect(0, 0, 1040, 594), Panel);
            Fill(new Rect(0, 0, 1040, 3), Accent);
            GUI.Label(new Rect(22, 15, 650, 45), "Companion computer", m_TitleStyle);
            if (FieldTerminal.Instance && GUI.Button(new Rect(802, 20, 125, 37), "Browser", m_ButtonStyle))
            {
                CloseTerminal();
                FieldTerminal.Instance.OpenCommerceBrowser();
                GUI.matrix = oldMatrix;
                GUI.depth = oldDepth;
                return;
            }
            if (GUI.Button(new Rect(940, 20, 78, 37), "Close", m_ButtonStyle))
            {
                CloseTerminal();
                GUI.matrix = oldMatrix;
                GUI.depth = oldDepth;
                return;
            }

            bool oldEnabled = GUI.enabled;
            GUI.enabled = oldEnabled && !m_PendingUma && m_PickerRow < 0 && !m_ShowDevelopmentPrompt;
            DrawSlots();
            DrawSettings();
            DrawPreview();
            DrawVoice();
            DrawActions();
            GUI.enabled = oldEnabled;
            DrawPicker();
            DrawDevelopmentPrompt();
            GUI.matrix = oldMatrix;
            GUI.depth = oldDepth;

        }

        void DrawSlots()
        {
            GUI.Label(new Rect(23, 79, 196, 25), RowTitle(0, "Saved companions"), m_LabelStyle);
            for (int i = 0; i < SlotCount; i++)
            {
                var profile = m_Roster.Slots[i];
                string name = profile?.Saved == true ? (IsModelAvailable(profile.Model) ? profile.Name : "Replace locked model") : "Empty";
                Color previous = GUI.backgroundColor;
                if (i == m_SelectedSlot) GUI.backgroundColor = Accent;
                if (GUI.Button(new Rect(23, 110 + 40 * i, 206, 36),
                    $"{i + 1:00}   {name}", m_SlotStyle))
                    SelectSlot(i);
                GUI.backgroundColor = previous;
            }
        }

        void DrawSettings()
        {
            Fill(new Rect(244, 78, 1, 428), new Color(.18f, .33f, .40f));
            GUI.Label(new Rect(264, 79, 375, 25), "Name", m_LabelStyle);
            m_Draft.Name = GUI.TextField(new Rect(264, 109, 220, 35), m_Draft.Name ?? "", 24, m_ValueStyle);
            if (GUI.Button(new Rect(492, 109, 139, 35), RowTitle(10, m_Draft.Glasses ? "Glasses" : "No glasses"), m_ButtonStyle))
                ToggleGlasses();
            Choice(1, "Character", Models[m_Draft.Model].Label, 153, m_Draft.Model);
            if (IsUmaDraft)
            {
                DrawUmaSettings();
                return;
            }
            Choice(2, "Hair color", HairColors[m_Draft.HairColor], 233, m_Draft.HairColor);
            Slider(3, "Height", 297, ref m_Draft.Height, .88f, 1.12f);
            Slider(4, "Build", 361, ref m_Draft.Build, .84f, 1.16f);
            Choice(5, "Outfit", Outfits[m_Draft.Outfit], 425, m_Draft.Outfit);
        }

        void Choice(int row, string title, string value, float top, int index)
        {
            GUI.Label(new Rect(264, top, 367, 24), RowTitle(row, title), m_LabelStyle);
            if (GUI.Button(new Rect(264, top + 25, 367, 31), value + "  ▾", m_ButtonStyle))
                OpenPicker(row, title, index);
        }

        void Slider(int row, string title, float top, ref float value, float low, float high)
        {
            GUI.Label(new Rect(264, top, 275, 24), RowTitle(row, title), m_LabelStyle);
            GUI.Label(new Rect(556, top, 75, 24), $"{Mathf.RoundToInt(value * 100f)}%", m_ValueStyle);
            float changed = GUI.HorizontalSlider(new Rect(264, top + 30, 367, 24), value, low, high);
            if (Mathf.Approximately(changed, value)) return;
            value = changed;
            RefreshPreview();
        }

        void DrawPreview()
        {
            var box = new Rect(653, 78, 365, 428);
            Fill(box, new Color(.06f, .12f, .18f));
            if (m_PreviewTexture) GUI.DrawTexture(new Rect(654, 79, 363, 383), m_PreviewTexture, ScaleMode.ScaleToFit, false);
            if (m_UmaPreview && !m_UmaPreview.Ready)
                GUI.Label(new Rect(676, 411, 310, 29), "Updating UMA preview…", m_LabelStyle);
            bool fixedHologram = IsHologramDesign(m_Draft);
            GUI.Label(new Rect(670, 86, 215, 29),
                fixedHologram ? "Fixed hologram" : m_ColorPreview ? "Color preview" : "Hologram preview", m_LabelStyle);
            if (GUI.Button(new Rect(669, 466, 72, 31), RowTitle(18, "Turn"), m_ButtonStyle)) TurnPreview();
            if (GUI.Button(new Rect(748, 466, 94, 31), RowTitle(19, m_FacePreview ? "Full view" : "Face"), m_ButtonStyle))
                ToggleFacePreview();
            if (!fixedHologram && GUI.Button(new Rect(850, 466, 154, 31),
                RowTitle(6, m_ColorPreview ? "Hologram view" : "Color view"), m_ButtonStyle))
                TogglePreview();
        }

        void DrawActions()
        {
            Fill(new Rect(22, 524, 996, 1), new Color(.18f, .33f, .40f));
            bool fixedHologram = IsHologramDesign(m_Draft);
            GUI.Label(new Rect(23, 540, 373, 36), fixedHologram ? "Fixed pose for viewing." :
                m_Status ?? "Choose a slot to save or summon.", m_LabelStyle);

            if (GUI.Button(new Rect(422, 538, 176, 40), RowTitle(9, "Dismiss visitor"), m_ButtonStyle)) Dismiss();
            bool previousEnabled = GUI.enabled;
            GUI.enabled = previousEnabled && !fixedHologram;
            if (GUI.Button(new Rect(609, 538, 148, 40), RowTitle(7, "Save slot"), m_ButtonStyle)) SaveCurrent();

            Color previous = GUI.backgroundColor;
            GUI.backgroundColor = Accent;
            if (GUI.Button(new Rect(770, 538, 248, 40), RowTitle(8, "Save & summon"), m_ButtonStyle))
                SaveAndSummon();
            GUI.enabled = previousEnabled;
            GUI.backgroundColor = previous;
        }


        string RowTitle(int row, string title) => m_ControllerRow == row ? "›  " + title : title;

        void InitStyles()
        {
            if (m_TitleStyle != null) return;
            m_TitleStyle = new GUIStyle(GUI.skin.label) { fontSize = 30, fontStyle = FontStyle.Bold };
            m_TitleStyle.normal.textColor = Color.white;
            m_LabelStyle = new GUIStyle(GUI.skin.label) { fontSize = 17, alignment = TextAnchor.MiddleLeft };
            m_LabelStyle.normal.textColor = Muted;
            m_ButtonStyle = new GUIStyle(GUI.skin.button) { fontSize = 17, fontStyle = FontStyle.Bold };
            m_SlotStyle = new GUIStyle(m_ButtonStyle) { alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip };
            m_ValueStyle = new GUIStyle(GUI.skin.textField) { fontSize = 18, alignment = TextAnchor.MiddleCenter };
        }

        static void Fill(Rect rect, Color color)
        {
            var previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;
        }
    }
}
