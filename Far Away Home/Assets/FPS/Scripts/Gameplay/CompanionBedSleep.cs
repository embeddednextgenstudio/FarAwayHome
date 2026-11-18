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
            m_OpenMenu.AddBinding("<Keyboard>/q");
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
        }

        void OnDisable()
        {
            ActiveResidents.Remove(this);
            RemoveHomeVisitor();
            m_Interact?.Disable(); m_OpenMenu?.Disable(); m_NavigateMenu?.Disable(); m_ConfirmMenu?.Disable(); m_CancelMenu?.Disable();
            if (m_Approaching) CancelApproach();
            RestoreCompanionGaze();
            ClearBedHandOffsets();
            if (m_Sleeping) WakeUp();
            EndHomeVisit();
            if (s_CommandOwner == this) s_CommandOwner = null;
        }
        void OnDestroy() { m_Interact?.Dispose(); m_OpenMenu?.Dispose(); m_NavigateMenu?.Dispose(); m_ConfirmMenu?.Dispose(); m_CancelMenu?.Dispose(); }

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
            if (VehicleSeated) return;
            if (m_PlayerInput == null)
                m_PlayerInput = FindAnyObjectByType<PlayerInputHandler>();
            if (m_PlayerInput == null) return;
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
            if (!m_PlayerInput.CanProcessInput()) { m_MenuOpen = false; return; }
            // D-pad Up opens the menu only when closed. Once open, it navigates.
            // Q can still toggle the menu from the keyboard.
            bool keyboardToggle = Keyboard.current != null && Keyboard.current.qKey.wasPressedThisFrame;
            if (keyboardToggle)
            {
                m_MenuOpen = !m_MenuOpen;
                if (m_MenuOpen) OpenPrimaryCommandMenu();
                return;
            }
            if (!m_MenuOpen)
            {
                if (Gamepad.current != null && Gamepad.current.dpad.up.wasPressedThisFrame)
                {
                    OpenPrimaryCommandMenu();
                }
                return;
            }
            if (m_CancelMenu.WasPressedThisFrame()) { m_MenuOpen = false; return; }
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

        void OpenPrimaryCommandMenu()
        {
            if (CanUseShowerMenu())
            {
                OpenCommandPage(HomeMenuPage.Shower);
                return;
            }
            OpenCommandPage(m_VisitorDiscovered && m_HomeVisitor && !m_HomeVisitor.IsConfronted
                ? HomeMenuPage.Relationship : HomeMenuPage.Commands);
        }

        void OpenCommandPage(HomeMenuPage page)
        {
            m_MenuPage = page;
            m_MenuOpen = true;
            m_MenuSelection = 0;
            m_NextMenuMove = Time.unscaledTime + .2f;
        }

        void OnGUI()
        {
            if (FarAwayHome.Gameplay.PhotoMode.IsActive) return;
            if (!HasCommandFocus) return;
            DrawHomeFeedback();
            if (!m_MenuOpen) return;
            float rowHeight = m_AtHome ? 46f : 72f;
            float scale = Mathf.Clamp((Screen.height - 20f) / (106f + CommandCount * rowHeight), 0.25f, 1.6f);
            float width = Mathf.Min(Screen.width - 24f, 580f * scale);
            float height = (106f + CommandCount * rowHeight) * scale;
            Rect panel = new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height);
            if (m_PanelStyle == null)
            {
                m_PanelStyle = new GUIStyle(GUI.skin.box) { fontSize = 26, alignment = TextAnchor.UpperCenter, fontStyle = FontStyle.Bold };
                m_TitleStyle = new GUIStyle(GUI.skin.label) { fontSize = 20, alignment = TextAnchor.MiddleCenter };
                m_ButtonStyle = new GUIStyle(GUI.skin.button) { fontSize = 26, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            }
            m_PanelStyle.fontSize = Mathf.RoundToInt(28f * scale);
            m_TitleStyle.fontSize = Mathf.RoundToInt(19f * scale);
            m_ButtonStyle.fontSize = Mathf.RoundToInt(26f * scale);
            string title = m_MenuPage switch
            {
                HomeMenuPage.Relationship => " · RELATIONSHIP",
                HomeMenuPage.Massage => " · MASSAGE",
                HomeMenuPage.RomanceAnimations => " · ROMANCE",
                HomeMenuPage.Shower => " · SHOWER",
                _ => " COMMANDS"
            };
            GUI.Box(panel, CompanionName.ToUpperInvariant() + title, m_PanelStyle);
            string subtitle = m_MenuPage switch
            {
                HomeMenuPage.Relationship => "She admits she was unfaithful while you were away.",
                HomeMenuPage.Massage => MassageStatus,
                HomeMenuPage.Shower => $"{Mathf.CeilToInt(Mathf.Max(0f, m_ShowerEnd - Time.time))} seconds remaining  ·  Enter / A to select",
                _ => "Q / D-pad Up: Open    |    Enter / A: Select"
            };
            GUI.Label(new Rect(panel.x + 12f, panel.y + 49f * scale, width - 24f, 34f * scale), subtitle, m_TitleStyle);
            string[] labels = m_AtHome ? HomeCommands : FieldCommands;
            for (int i = 0; i < CommandCount; i++)
            {
                Rect button = new Rect(panel.x + 24f * scale, panel.y + (95f + i * rowHeight) * scale,
                    width - 48f * scale, (rowHeight - 6f) * scale);
                Color previous = GUI.backgroundColor;
                if (i == m_MenuSelection) GUI.backgroundColor = new Color(0.35f, 0.8f, 1f);
                string label = m_MenuPage switch
                {
                    HomeMenuPage.Relationship => RelationshipOptions[i],
                    HomeMenuPage.Massage => MassageOptions[i].label,
                    HomeMenuPage.RomanceAnimations => RomanceOptions[i].label,
                    HomeMenuPage.Shower => ShowerOptions[i],
                    _ => ActivityLabel(labels, i)
                };
                bool clicked = GUI.Button(button, (i == m_MenuSelection ? "▶  " : "     ") + label, m_ButtonStyle);
                GUI.backgroundColor = previous;
                if (clicked)
                {
                    m_MenuSelection = i;
                    m_MenuOpen = false;
                    RunCommand(i);
                    break;
                }
            }
        }

        void PlayCommandSound(AudioClip clip)
        {
            if (clip != null && CommandAudioSource != null)
                CommandAudioSource.PlayOneShot(clip, CommandVolume);
        }

        public void CommandFollow()
        {
            PlayCommandSound(FollowCommandSound);
            if (m_Sleeping) WakeUp(false);
            if (m_Approaching) CancelApproach();
            m_WaitForExit = true;
        }

        public void CommandRest()
        {
            if (m_AtHome) { PlayHomeActivity(SleepingStateName, HomeSleepAnchor); return; }
            if (m_Sleeping || m_Approaching) return;
            PlayCommandSound(RestCommandSound);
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
            Actor[] actors = FindObjectsByType<Actor>(FindObjectsSortMode.None);
            foreach (Actor actor in actors)
            {
                if (actor == null || actor == m_Actor || actor.Affiliation == m_Actor.Affiliation)
                    continue;
                Health health = actor.GetComponent<Health>();
                if (health != null && health.CurrentHealth > 0f &&
                    Vector3.Distance(actor.transform.position, position) <= EnemySafetyRadius)
                    return true;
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
            BeginActivity(SleepingStateName, point.TransformPoint(LocalSleepOffset),
                point.rotation * Quaternion.Euler(LocalSleepEulerAngles));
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

        public void WakeUp() { WakeUp(true); }

        void WakeUp(bool playSound)
        {
            if (!m_Sleeping) return;
            if (playSound) PlayCommandSound(WakeCommandSound);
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
            if (!string.IsNullOrEmpty(WakeLocomotionStateName) && m_Animator.HasState(0, locomotionHash))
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
