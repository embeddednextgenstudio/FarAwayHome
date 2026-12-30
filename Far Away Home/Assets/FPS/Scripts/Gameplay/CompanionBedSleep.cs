using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

namespace FarAwayHome.Gameplay
{
    /// <summary>
    /// Companion approaches a nearby bed, sleeps, and can be woken with E / Xbox X.
    /// Requires the companion's Sleeping Idle state (Tools > Far Away Home > Configure Companion Bed Sleep).
    /// </summary>
    [RequireComponent(typeof(MainHubFemaleSoldierCompanion))]
    public sealed partial class CompanionBedSleep : MonoBehaviour
    {
        internal static readonly System.Collections.Generic.HashSet<CompanionBedSleep> ActiveResidents = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetResidentRegistry() => ActiveResidents.Clear();

        [Header("Bed")]
        [Tooltip("Optional mattress marker; if unset, uses the nearest bed's SleepPoint child.")]
        public Transform SleepPoint;
        [Tooltip("Optional floor marker beside the bed; if unset, uses a nearby NavMesh point.")]
        public Transform ApproachPoint;
        [Tooltip("Raise the character root above the SleepPoint to keep the animation out of the mattress. Tune in Play Mode.")]
        public Vector3 LocalSleepOffset = new Vector3(0f, 0.65f, 0f);
        public Vector3 LocalSleepEulerAngles = Vector3.zero;
        [Min(0.5f)] public float SleepDetectionRadius = 2.5f;
        [Min(0.2f)] public float ArrivalDistance = 0.9f;
        [Min(0.5f)] public float WakeInteractionRadius = 3f;
        [Min(0.5f)] public float EnemySafetyRadius = 15f;

        [Header("Command Audio (optional MP3 / AudioClip)")]
        public AudioClip FollowCommandSound;
        public AudioClip RestCommandSound;
        public AudioClip WakeCommandSound;
        [Range(0f, 1f)] public float CommandVolume = 0.85f;
        [Tooltip("Optional AudioSource; if empty, one is created on the companion.")]
        public AudioSource CommandAudioSource;

        [Header("Animation")]
        public AnimationClip SleepingIdleClip;
        public string SleepingStateName = "Sleeping Idle";
        [Tooltip("Mute upper-body/weapon Animator layers while sleeping; restore on wake.")]
        public bool MuteOtherAnimatorLayersWhileSleeping = true;
        [Tooltip("Exact Base Layer state to play after waking. Matches the Main Hub companion controller.")]
        public string WakeLocomotionStateName = "Idle Walk Run Blend";
        [Min(0f)] public float CrossFadeSeconds = 0.15f;

        Animator m_Animator;
        NavMeshAgent m_Agent;
        MainHubFemaleSoldierCompanion m_Companion;
        MainHubCompanionAnimatorDriver m_Driver;
        PlayerInputHandler m_PlayerInput;
        CompanionDialogue m_Dialogue;
        Actor m_Actor;
        InputAction m_Interact;
        Transform m_Bed;
        Transform m_Approach;
        bool m_Approaching;
        bool m_Sleeping;
        bool m_WaitForExit;
        bool m_MenuOpen;
        int m_MenuSelection;
        InputAction m_OpenMenu;
        InputAction m_NavigateMenu;
        InputAction m_ConfirmMenu;
        InputAction m_CancelMenu;
        float m_NextMenuMove;
        bool m_CompanionWasEnabled;
        bool m_DriverWasEnabled;
        bool m_AgentWasEnabled;
        bool m_RootMotionWasEnabled;
        float[] m_AnimatorLayerWeights;
        float m_OriginalStoppingDistance;
        float m_NextScan;
        Vector3 m_WakePosition;
        Quaternion m_WakeRotation;
        bool m_HasWakePosition;
        Vector3 m_ApproachDestination;
        float m_ApproachStartedAt;
        GUIStyle m_TitleStyle;
        GUIStyle m_ButtonStyle;
        GUIStyle m_PanelStyle;

        void Awake()
        {
            if ((string.IsNullOrWhiteSpace(CompanionName) ||
                 string.Equals(CompanionName, "Soldier", System.StringComparison.OrdinalIgnoreCase)) &&
                MaximeVoice.IsMaxime(this))
                CompanionName = "Maxime";
            m_Animator = GetComponent<Animator>();
            m_UmaWardrobe = GetComponent<HomeUmaCompanion>();
            m_Agent = GetComponent<NavMeshAgent>();
            m_Companion = GetComponent<MainHubFemaleSoldierCompanion>();
            m_Driver = GetComponent<MainHubCompanionAnimatorDriver>();
            m_Actor = GetComponent<Actor>();
            m_Dialogue = GetComponent<CompanionDialogue>();
            if (m_Dialogue == null) m_Dialogue = gameObject.AddComponent<CompanionDialogue>();
            if (CommandAudioSource == null)
            {
                CommandAudioSource = GetComponent<AudioSource>();
                if (CommandAudioSource == null) CommandAudioSource = gameObject.AddComponent<AudioSource>();
            }

            m_Interact = new InputAction("CompanionInteract", InputActionType.Button);
            m_Interact.AddBinding("<Keyboard>/e");
            m_Interact.AddBinding("<Gamepad>/buttonWest"); // Xbox X
            m_OpenMenu = new InputAction("CompanionCommands", InputActionType.Button);
            m_OpenMenu.AddBinding("<Keyboard>/f");
            m_OpenMenu.AddBinding("<Gamepad>/dpad/up");
            m_NavigateMenu = new InputAction("CompanionCommandNavigate", InputActionType.Value);
            m_NavigateMenu.AddBinding("<Gamepad>/leftStick/y");
            m_NavigateMenu.AddBinding("<Gamepad>/dpad/down");
            m_NavigateMenu.AddBinding("<Keyboard>/downArrow");
            m_ConfirmMenu = new InputAction("CompanionCommandConfirm", InputActionType.Button);
            m_ConfirmMenu.AddBinding("<Keyboard>/enter");
            m_ConfirmMenu.AddBinding("<Gamepad>/buttonSouth");
            m_CancelMenu = new InputAction("CompanionCommandCancel", InputActionType.Button);
            m_CancelMenu.AddBinding("<Keyboard>/escape");
            m_CancelMenu.AddBinding("<Keyboard>/q");
            m_CancelMenu.AddBinding("<Gamepad>/buttonEast");
        }

        void OnEnable()
        {
            ActiveResidents.Add(this);
            if (GetComponent<CompanionCameraOverlay>() == null)
                gameObject.AddComponent<CompanionCameraOverlay>();
            m_Interact?.Enable();
            m_OpenMenu?.Enable();
            m_NavigateMenu?.Enable();
            m_ConfirmMenu?.Enable();
            m_CancelMenu?.Enable();
        }

        void Start()
        {
            HomeAmbienceSettings.Configure(this);
            if (IsSeparated)
            {
                gameObject.SetActive(false);
            }
            InitializeSecondaryMotion();
        }

        void OnDisable()
        {
            ActiveResidents.Remove(this);
            m_Interact?.Disable(); m_OpenMenu?.Disable(); m_NavigateMenu?.Disable(); m_ConfirmMenu?.Disable(); m_CancelMenu?.Disable();
            if (m_Approaching) CancelApproach();
            RestoreCompanionGaze();
            ClearBedHandOffsets();
            ResetSecondaryMotion();
            if (m_Sleeping) WakeUp();
            EndHomeVisit();
            if (s_CommandOwner == this) s_CommandOwner = null;
        }
        void OnDestroy() { DisposeSecondaryMotion(); DisposeStoreFit(); m_Interact?.Dispose(); m_OpenMenu?.Dispose(); m_NavigateMenu?.Dispose(); m_ConfirmMenu?.Dispose(); m_CancelMenu?.Dispose(); }

        internal bool VehicleSeated { get; private set; }

        internal void SetVehicleSeated(bool seated)
        {
            if (seated)
            {
                m_Dialogue?.Close();
                EndGesture();
                EndRomance();
                CloseShowerMenu();
                m_MenuOpen = false;
                if (m_Sleeping) WakeUp(false);
                if (m_Approaching) CancelApproach();
                RestoreCompanionGaze();
                ClearBedHandOffsets();
            }
            VehicleSeated = seated;
        }

        void Update()
        {
            if (VehicleSeated || InvasionTacticalCamera.IsControlledPartner(this) || RoseyKissCutscene.IsActive || LakeRaceIntroduction.IsActive) return;
            if (m_PlayerInput == null)
                m_PlayerInput = FindAnyObjectByType<PlayerInputHandler>();
            if (m_PlayerInput == null) return;
            ResolveMenuOwner();
            UpdateSuiteResidence();
            if (m_Suite && m_Suite.Shower && m_Suite.Shower.IsUsingStall(this)) return;
            if (!HasCommandFocus) return;
            UpdateHomeVisit();
            if (m_ShowerEnd > 0f)
            {
                if (CanUseShowerMenu())
                {
                    if (m_GestureStarted < 0f) UpdateCommandMenu();
                    if (m_MenuOpen) return;
                }
                else
                {
                    if (m_MenuPage == HomeMenuPage.Shower) CloseShowerMenu();
                    if (StopRoutineShowerForMenu()) return;
                }
                UpdateShowerInteraction();
                return;
            }
            if (m_RomanceStarted >= 0f || m_GestureStarted >= 0f) return;
            if (m_Dialogue == null || !m_Dialogue.IsOpen) UpdateCommandMenu();

            if (m_Sleeping)
            {
                if (m_PlayerInput.CanProcessInput() &&
                    Vector3.Distance(m_PlayerInput.transform.position, transform.position) <= WakeInteractionRadius &&
                    m_Interact.WasPressedThisFrame())
                    WakeUp();
                return;
            }

            if (Time.time >= m_NextScan)
            {
                m_NextScan = Time.time + 0.3f;
                if (m_Bed == null) FindNearestBed();
                if (m_Bed != null)
                {
                    float distance = Vector3.Distance(transform.position, m_Bed.position);
                    if (m_WaitForExit && distance > SleepDetectionRadius + 1.5f)
                        m_WaitForExit = false;

                    if (m_Approaching && (EnemiesNearby() || !m_PlayerInput.CanProcessInput()))
                        CancelApproach();
                    // Sleeping is command-driven; proximity alone never starts it.
                }
            }

            if (m_Approaching)
            {
                if (m_Agent == null || !m_Agent.enabled || !m_Agent.isOnNavMesh)
                {
                    CancelApproach();
                    return;
                }

                // The sampled NavMesh point is the actual destination, not the bed pivot.
                float distance = Vector3.Distance(transform.position, m_ApproachDestination);
                float remaining = m_Agent.remainingDistance;
                float threshold = Mathf.Max(ArrivalDistance, m_Agent.stoppingDistance + 0.15f);
                if (!m_Agent.pathPending &&
                    (distance <= threshold || (m_Agent.hasPath && remaining <= threshold) ||
                     (!m_Agent.hasPath && Time.time - m_ApproachStartedAt > 0.6f && distance <= threshold + 0.35f)))
                    BeginSleep(m_Bed);
                else if (Time.time - m_ApproachStartedAt > 20f)
                {
                    Debug.LogWarning("Companion could not reach the bed approach point. Place an ApproachPoint on the walkable floor beside the bed.", this);
                    CancelApproach();
                }
            }
        }

        void UpdateCommandMenu()
        {
            if(!OwnsCommandMenu()){m_MenuOpen=false;return;}
            if(!m_MenuOpen)DialogueCloseUp.End(this);
            if (!m_PlayerInput.CanProcessInput()) { m_MenuOpen = false; return; }
            if (!m_MenuOpen)
            {
                if (Keyboard.current?.qKey.wasPressedThisFrame == true || !InvasionTacticalCamera.QuickSelect && Gamepad.current?.dpad.up.wasPressedThisFrame == true)
                {
                    OpenPrimaryCommandMenu();
                }
                return;
            }
            if (m_CancelMenu.WasPressedThisFrame()) { m_MenuOpen = false; DialogueCloseUp.End(this); return; }
            if (Keyboard.current != null && Keyboard.current.upArrowKey.wasPressedThisFrame)
                m_MenuSelection = (m_MenuSelection + CommandCount - 1) % CommandCount;
            if (Keyboard.current != null && Keyboard.current.downArrowKey.wasPressedThisFrame)
                m_MenuSelection = (m_MenuSelection + 1) % CommandCount;
            if (Gamepad.current != null && Time.unscaledTime >= m_NextMenuMove)
            {
                float y = Gamepad.current.leftStick.ReadValue().y;
                if (Gamepad.current.dpad.up.wasPressedThisFrame || y > 0.6f)
                { m_MenuSelection = (m_MenuSelection + CommandCount - 1) % CommandCount; m_NextMenuMove = Time.unscaledTime + 0.25f; }
                if (Gamepad.current.dpad.down.wasPressedThisFrame || y < -0.6f)
                { m_MenuSelection = (m_MenuSelection + 1) % CommandCount; m_NextMenuMove = Time.unscaledTime + 0.25f; }
            }
            if (m_ConfirmMenu.WasPressedThisFrame())
            {
                m_MenuOpen = false;
                RunCommand(m_MenuSelection);
            }
        }

        internal void OpenUnifiedCommands() => OpenPrimaryCommandMenu();

        void OpenPrimaryCommandMenu()
        {
            if (CanUseShowerMenu())
            {
                OpenCommandPage(HomeMenuPage.Shower);
                return;
            }
            OpenCommandPage(HomeMenuPage.Commands);
        }

        void OpenCommandPage(HomeMenuPage page)
        {
            if(CompanionDialogue.Current!=null)return;
            s_MenuOwner=this;
            foreach(var other in ActiveResidents)if(other&&other!=this){other.m_MenuOpen=false;DialogueCloseUp.End(other);}
            DialogueCloseUp.Begin(this,transform);
            m_MenuPage = page;
            m_MenuOpen = true;
            m_MenuSelection = 0;
            m_NextMenuMove = Time.unscaledTime + .2f;
        }

        void OnGUI(){if(RoseyKissCutscene.IsActive||PhotoMode.IsActive||CompanionDialogue.Current||s_MenuOwner!=this)return;DrawHomeFeedback();if(!m_MenuOpen)return;
            float scale=Mathf.Clamp(Screen.height/900f,.65f,1.35f);int first=(m_MenuSelection/6)*6;int rows=Mathf.Min(6,CommandCount-first);float width=Mathf.Min(Screen.width*.44f,570*scale),height=(188+rows*52)*scale;var panel=new Rect(Screen.width-width-28*scale,(Screen.height-height)*.5f,width,height);
            m_TitleStyle??=new GUIStyle(GUI.skin.label){wordWrap=true,fontStyle=FontStyle.Bold};m_ButtonStyle??=new GUIStyle(GUI.skin.button){alignment=TextAnchor.MiddleLeft,wordWrap=true};m_TitleStyle.fontSize=Mathf.Max(17,Mathf.RoundToInt(22*scale));m_ButtonStyle.fontSize=Mathf.Max(16,Mathf.RoundToInt(20*scale));m_ButtonStyle.padding=new RectOffset(14,10,5,5);
            Color old=GUI.color;GUI.color=new Color(.015f,.03f,.055f,.98f);GUI.DrawTexture(panel,Texture2D.whiteTexture);GUI.color=new Color(.2f,.8f,1);GUI.DrawTexture(new Rect(panel.x,panel.y,4*scale,panel.height),Texture2D.whiteTexture);GUI.color=old;
            GUI.Label(new Rect(panel.x+18*scale,panel.y+12*scale,width-36*scale,40*scale),FAHQuality.Display(CompanionName).ToUpperInvariant(),m_TitleStyle);
            GUI.Label(new Rect(panel.x+18*scale,panel.y+50*scale,width-36*scale,55*scale),"↑ ↓ / stick · Choose   Enter / A · Select\nEsc / B / Q · Close    "+(first+1)+"–"+(first+rows)+" / "+CommandCount,m_TitleStyle);
            if(m_MenuPage==HomeMenuPage.Commands && (DismissCommandIndex<first || DismissCommandIndex>=first+rows) && GUI.Button(new Rect(panel.x+16*scale,panel.yMax-54*scale,width-32*scale,40*scale),DismissAllyLabel,m_ButtonStyle)){m_MenuOpen=false;DismissFromGroup();return;}
            string[] labels=m_AtHome?HomeCommands:FieldCommands;
            for(int row=0;row<rows;row++){int i=first+row;string label=m_MenuPage switch {HomeMenuPage.Massage=>MassageOptions[i].label,HomeMenuPage.RomanceAnimations=>RomanceOptions[i].label,HomeMenuPage.Shower=>ShowerOptions[i],_=>ActivityLabel(labels,i)};var bg=GUI.backgroundColor;if(i==m_MenuSelection)GUI.backgroundColor=new Color(.2f,.7f,1);if(GUI.Button(new Rect(panel.x+16*scale,panel.y+(122+row*52)*scale,width-32*scale,46*scale),(i==m_MenuSelection?"›  ":"   ")+label,m_ButtonStyle)){m_MenuSelection=i;m_MenuOpen=false;RunCommand(i);}GUI.backgroundColor=bg;}
        }

        void PlayCommandSound(AudioClip clip)
        {
            if (clip != null)
            {
                var source = MaximeVoice.PlayerSpeech;
                source.Stop();
                source.PlayOneShot(clip, CommandVolume);
            }
        }

        public void CommandFollow()
        {
            if(!FarAwayHome.Gameplay.CompanionRecruitmentRules.CanFollow(this,out var refusal))
            {ShowHomeMessage(refusal);return;}
            if (MarsInvasion.IsCarrierResident(this))
            {
                if (!CompanionRecruitmentRules.HasCapacity(out refusal))
                {
                    ShowHomeMessage(refusal);
                    return;
                }
                MarsInvasion.ResumeCarrierFollow(this);
            }
            PlayCommandSound(MaximeVoice.Player("Follow me"));
            if (m_Sleeping) WakeUp(false);
            if (m_Approaching) CancelApproach();
            m_WaitForExit = true;
        }

        public void CommandRest()
        {
            if (IsResting) return;
            if (m_AtHome)
            {
                PlayCommandSound(MaximeVoice.Player("Take some rest"));
                RestInHomeBed();
                return;
            }
            if (m_Sleeping || m_Approaching) return;
            PlayCommandSound(MaximeVoice.Player("Take some rest"));
            m_Bed = null;
            FindNearestBed();
            if (m_Bed == null) { Debug.LogWarning("No bed tagged 'bed' found.", this); return; }
            if (EnemiesNearby()) { Debug.Log("Companion cannot rest while enemies are nearby.", this); return; }
            m_WaitForExit = false;
            StartApproach();
        }

        void FindNearestBed()
        {
            GameObject[] beds;
            try { beds = GameObject.FindGameObjectsWithTag("bed"); }
            catch (UnityException) { return; }

            float best = float.PositiveInfinity;
            foreach (GameObject bed in beds)
            {
                float d = (bed.transform.position - transform.position).sqrMagnitude;
                if (d >= best) continue;
                best = d;
                m_Bed = bed.transform;
            }
        }

        bool EnemiesNearby() => EnemiesNearby(transform.position);

        bool EnemiesNearby(Vector3 position)
        {
            if (m_Actor == null) return false;
            var actors = ActiveSafetyActors();
            foreach (Actor actor in actors)
            {
                if (actor == null || !actor.gameObject.activeInHierarchy || actor == m_Actor || actor.Affiliation == m_Actor.Affiliation)
                    continue;
                if (EnemySafetyRadius < 0f || (actor.transform.position-position).sqrMagnitude > EnemySafetyRadius*EnemySafetyRadius)
                    continue;
                Health health = actor.GetComponent<Health>();
                if (health != null && health.CurrentHealth > 0f) return true;
            }
            return false;
        }

        void StartApproach()
        {
            if (m_Agent == null || !m_Agent.enabled || !m_Agent.isOnNavMesh || m_Bed == null)
                return;
            m_Approach = ApproachPoint != null ? ApproachPoint : m_Bed.Find("ApproachPoint");
            Vector3 target = m_Approach != null ? m_Approach.position : m_Bed.position;
            if (!NavMesh.SamplePosition(target, out NavMeshHit hit, 3f, NavMesh.AllAreas))
                return;
            NavMeshPath path = new NavMeshPath();
            if (!m_Agent.CalculatePath(hit.position, path) || path.status != NavMeshPathStatus.PathComplete)
                return;

            m_CompanionWasEnabled = m_Companion != null && m_Companion.enabled;
            if (m_Companion != null) m_Companion.enabled = false;
            m_ApproachDestination = hit.position;
            m_ApproachStartedAt = Time.time;
            m_OriginalStoppingDistance = m_Agent.stoppingDistance;
            m_Agent.stoppingDistance = Mathf.Min(m_Agent.stoppingDistance, 0.45f);
            m_Agent.isStopped = false;
            if (!m_Agent.SetPath(path))
            {
                if (m_Companion != null) m_Companion.enabled = m_CompanionWasEnabled;
                return;
            }
            m_Approaching = true;
        }

        void CancelApproach()
        {
            m_Approaching = false;
            if (m_Agent != null && m_Agent.enabled && m_Agent.isOnNavMesh)
                m_Agent.ResetPath();
            if (m_Agent != null && m_Agent.enabled) m_Agent.stoppingDistance = m_OriginalStoppingDistance;
            if (m_Companion != null) m_Companion.enabled = m_CompanionWasEnabled;
        }

        public void BeginSleep(Transform bed)
        {
            if (bed == null) return;
            Transform point = SleepPoint != null ? SleepPoint : bed.Find("SleepPoint");
            if (point == null) point = bed;
            if (BeginActivity(SleepingStateName, point.TransformPoint(LocalSleepOffset),
                point.rotation * Quaternion.Euler(LocalSleepEulerAngles)))
                HoldRestPose(null);
        }

        bool BeginActivity(string stateName, Vector3 position, Quaternion rotation)
        {
            if (m_Sleeping) return false;
            if (m_Animator == null || m_Animator.runtimeAnimatorController == null ||
                string.IsNullOrEmpty(stateName) ||
                !m_Animator.HasState(0, Animator.StringToHash(stateName)))
            {
                Debug.LogWarning("Companion Animator state is missing: " + stateName, this);
                if (m_Approaching) CancelApproach();
                m_WaitForExit = true;
                return false;
            }

            if (!m_Approaching)
            {
                if (m_Agent != null) m_OriginalStoppingDistance = m_Agent.stoppingDistance;
                m_CompanionWasEnabled = m_Companion != null && m_Companion.enabled;
                if (m_Companion != null) m_Companion.enabled = false;
            }
            m_Approaching = false;
            // Save the last walkable position BEFORE moving the character onto the mattress.
            m_WakePosition = m_Agent != null && m_Agent.enabled && m_Agent.isOnNavMesh
                ? m_Agent.nextPosition : transform.position;
            m_WakeRotation = transform.rotation;
            m_HasWakePosition = true;
            m_Sleeping = true;
            m_DriverWasEnabled = m_Driver != null && m_Driver.enabled;
            m_AgentWasEnabled = m_Agent != null && m_Agent.enabled;
            m_RootMotionWasEnabled = m_Animator.applyRootMotion;
            m_AnimatorLayerWeights = new float[m_Animator.layerCount];
            for (int layer = 1; layer < m_Animator.layerCount; layer++)
            {
                m_AnimatorLayerWeights[layer] = m_Animator.GetLayerWeight(layer);
                if (MuteOtherAnimatorLayersWhileSleeping)
                    m_Animator.SetLayerWeight(layer, 0f);
            }
            if (m_Driver != null) m_Driver.enabled = false;
            if (m_Agent != null && m_Agent.enabled)
            {
                if (m_Agent.isOnNavMesh) m_Agent.ResetPath();
                m_Agent.enabled = false;
                m_Agent.stoppingDistance = m_OriginalStoppingDistance;
            }

            transform.SetPositionAndRotation(position, rotation);
            m_Animator.applyRootMotion = false;
            // Enter the activity directly, avoiding a locomotion transition that
            // can leave an upright pose blended into the selected animation.
            m_Animator.Play(Animator.StringToHash(stateName), 0, 0f);
            m_Animator.Update(0f);
            return true;
        }

        public void WakeUp() { PlayCommandSound(MaximeVoice.Player("Wake up")); WakeUp(false); }

        void WakeUp(bool playSound)
        {
            if (!m_Sleeping) return;
            ReleaseRestPose();
            if (playSound) PlayCommandSound(MaximeVoice.Player("Wake up"));
            m_Sleeping = false;
            RestoreHomeWeapon();
            m_WaitForExit = true;

            // The sleep pose may put the root inside the mattress. Never sample the
            // NavMesh from that pose; return to the last valid floor position instead.
            Vector3 floorPosition = m_HasWakePosition ? m_WakePosition : transform.position;
            if (NavMesh.SamplePosition(floorPosition, out NavMeshHit hit, 2f, NavMesh.AllAreas))
                floorPosition = hit.position;
            transform.SetPositionAndRotation(floorPosition, m_WakeRotation);

            // Switch animation before re-enabling the follow driver/agent.
            m_Animator.applyRootMotion = m_RootMotionWasEnabled;
            if (m_AnimatorLayerWeights != null)
                for (int layer = 1; layer < m_Animator.layerCount && layer < m_AnimatorLayerWeights.Length; layer++)
                    m_Animator.SetLayerWeight(layer, m_AnimatorLayerWeights[layer]);
            int locomotionHash = Animator.StringToHash(WakeLocomotionStateName);
            if (!m_Animator.isActiveAndEnabled || !m_Animator.runtimeAnimatorController || UsesStaticModel)
            {
                // OnDisable also ends home poses. An inactive/generic animator cannot
                // report controller states; resume normally on its next activation.
            }
            else if (!string.IsNullOrEmpty(WakeLocomotionStateName) && m_Animator.HasState(0, locomotionHash))
            {
                m_Animator.Play(locomotionHash, 0, 0f);
                m_Animator.Update(0f);
            }
            else
            {
                Debug.LogWarning("Wake locomotion state '" + WakeLocomotionStateName +
                    "' was not found in Animator layer 0. Set Wake Locomotion State Name to the exact state name.", this);
            }

            if (m_Agent != null && m_AgentWasEnabled)
            {
                m_Agent.enabled = true;
                m_Agent.stoppingDistance = m_OriginalStoppingDistance;
                if (m_Agent.isOnNavMesh)
                {
                    m_Agent.Warp(floorPosition);
                    m_Agent.ResetPath();
                    m_Agent.isStopped = false;
                }
            }
            if (m_Driver != null) m_Driver.enabled = m_DriverWasEnabled;
            if (m_Companion != null) m_Companion.enabled = m_CompanionWasEnabled;
        }
    }
}
