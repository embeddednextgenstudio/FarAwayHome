using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    /// <summary>Driveable heavy mech prototype. E enter/exit, WASD move, mouse fire.</summary>
    public sealed class FarAwayHomeAssaultMech : MonoBehaviour
    {
        public Transform Cockpit;
        public float EnterDistance = 5f;
        public float MoveSpeed = 7f;
        public float TurnSpeed = 80f;
        public float CannonRange = 140f;
        public float CannonDamage = 55f;
        public float SecondsBetweenShots = .75f;
        public float Armor = 500f;
        [Header("Third Person Camera")]
        public Vector3 ChaseOffset = new Vector3(0f, 5.5f, -10f);
        public float CameraFollowSharpness = 7f;
        [Header("Imported Mech Animation")]
        public Animator MechAnimator;
        public string MovingParameter = "Moving";
        public string SpeedParameter = "Speed";
        public string ShootingTrigger = "Shoot";

        [Header("Ground Following")]
        public LayerMask GroundLayers = ~0;
        [Min(.1f)] public float GroundProbeHeight = 5f;
        [Min(1f)] public float GroundProbeDistance = 18f;
        [Min(0f)] public float GroundClearance = .08f;
        [Min(0f)] public float MaxStepUp = 1.5f;
        [Range(0f, 70f)] public float MaxSlopeDegrees = 42f;
        [Min(.1f)] public float GroundSnapSpeed = 16f;
        [Min(0f)] public float Gravity = 20f;
        float groundOffset;
        float verticalSpeed;
        bool groundOffsetInitialized;

        [Header("Mech Footsteps")]
        public AudioClip FootstepClip;
        [Range(0f, 1f)] public float FootstepVolume = .7f;
        [Min(.2f)] public float FootstepInterval = .6f;
        [Header("Xbox Controls (Legacy Input Manager)")]
        public KeyCode ControllerInteract = KeyCode.JoystickButton0; // Xbox A
        public KeyCode ControllerFire = KeyCode.JoystickButton5; // Xbox RB
        public string OptionalTriggerAxis = "MechFireTrigger";
        [Range(.1f, .95f)] public float TriggerThreshold = .6f;

        AudioSource footstepSource;
        float nextFootstep;
        bool triggerAxisAvailable = true;

        void Awake()
        {
            footstepSource = GetComponent<AudioSource>();
            if (footstepSource == null) footstepSource = gameObject.AddComponent<AudioSource>();
            footstepSource.playOnAwake = false;
            footstepSource.spatialBlend = .85f;
            footstepSource.minDistance = 3f;
            footstepSource.maxDistance = 50f;
            if (FootstepClip == null) FootstepClip = CreateMechanicalStep();
        }

        // Procedural fallback: audible heavy footsteps without requiring an imported WAV.
        static AudioClip CreateMechanicalStep()
        {
            const int sampleRate = 22050;
            const int count = 6615;
            float[] samples = new float[count];
            uint noise = 23456789u;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)sampleRate;
                float impact = Mathf.Exp(-t * 24f);
                float hydraulic = Mathf.Exp(-Mathf.Max(0f, t - .065f) * 19f);
                noise = noise * 1664525u + 1013904223u;
                float hiss = ((noise >> 16) / 32768f - 1f);
                samples[i] = Mathf.Clamp(
                    Mathf.Sin(2f * Mathf.PI * (69f * t - 26f * t * t)) * impact * .55f +
                    hiss * impact * .19f +
                    Mathf.Sin(2f * Mathf.PI * 175f * t) * hydraulic * .10f,
                    -1f, 1f);
            }
            AudioClip clip = AudioClip.Create("FAH Mech Hydraulic Footstep", count, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        bool InteractPressed() => Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(ControllerInteract);

        bool FireHeld()
        {
            if (Input.GetMouseButton(0) || Input.GetKey(ControllerFire)) return true;
            if (!triggerAxisAvailable || string.IsNullOrEmpty(OptionalTriggerAxis)) return false;
            try { return Input.GetAxisRaw(OptionalTriggerAxis) > TriggerThreshold; }
            catch (System.ArgumentException) { triggerAxisAvailable = false; return false; }
        }

        void PlayWalkingFootsteps(float throttle, float steer)
        {
            bool walking = Mathf.Abs(throttle) > .15f || Mathf.Abs(steer) > .4f;
            if (!walking) { nextFootstep = Time.time; return; }
            if (Time.time < nextFootstep) return;
            nextFootstep = Time.time + Mathf.Max(.2f, FootstepInterval);
            if (FootstepClip != null && footstepSource != null)
                footstepSource.PlayOneShot(FootstepClip, FootstepVolume);
        }

        Transform pilot;
        Transform previousParent;
        Vector3 previousLocalPosition;
        Quaternion previousLocalRotation;
        PlayerCharacterController movement;
        CharacterController capsule;
        float nextShot;
        float nextToggle;
        Camera chaseCamera;
        Camera playerCamera;
        AudioListener playerAudio;
        bool originalCameraEnabled;
        bool originalAudioEnabled;

        void Update()
        {
            if (MechAnimator == null) MechAnimator = GetComponentInChildren<Animator>(true);
            if (pilot == null)
            {
                if (InteractPressed() && Time.time > nextToggle)
                {
                    GameObject player = GameObject.FindGameObjectWithTag("Player");
                    if (player != null && Vector3.Distance(player.transform.position, transform.position) < EnterDistance)
                        Enter(player.transform);
                }
                return;
            }

            if (InteractPressed() && Time.time > nextToggle) { Exit(); return; }

            float throttle = Input.GetAxisRaw("Vertical");
            float steer = Input.GetAxisRaw("Horizontal");
            transform.Rotate(Vector3.up, steer * TurnSpeed * Time.deltaTime, Space.World);
            Vector3 delta = transform.forward * (throttle * MoveSpeed * Time.deltaTime);
            MoveWithGround(delta);
            UpdateMechAnimation(Mathf.Abs(throttle) + Mathf.Abs(steer) * .35f);
            PlayWalkingFootsteps(throttle, steer);

            if (FireHeld() && Time.time >= nextShot)
            {
                nextShot = Time.time + SecondsBetweenShots;
                if (HasParameter(ShootingTrigger, AnimatorControllerParameterType.Trigger))
                    MechAnimator.SetTrigger(ShootingTrigger);
                Camera camera = Camera.main;
                if (camera == null) return;
                Ray ray = new Ray(camera.transform.position, camera.transform.forward);
                if (Physics.Raycast(ray, out RaycastHit hit, CannonRange, ~0, QueryTriggerInteraction.Ignore))
                {
                    Damageable damageable = hit.collider.GetComponentInParent<Damageable>();
                    if (damageable != null && damageable.transform.root != pilot.root)
                        damageable.InflictDamage(CannonDamage, false, gameObject);
                }
            }
        }

        bool ProbeGround(Vector3 position, out RaycastHit nearest)
        {
            Vector3 start = position + Vector3.up * GroundProbeHeight;
            RaycastHit[] hits = Physics.RaycastAll(start, Vector3.down,
                GroundProbeHeight + GroundProbeDistance, GroundLayers, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            nearest = default(RaycastHit);
            bool found = false;
            foreach (RaycastHit hit in hits)
            {
                if (hit.collider == null || hit.collider.transform.IsChildOf(transform) ||
                    (pilot != null && hit.collider.transform.IsChildOf(pilot)) ||
                    hit.normal.y < Mathf.Cos(MaxSlopeDegrees * Mathf.Deg2Rad))
                    continue;
                if (hit.distance < best)
                {
                    best = hit.distance;
                    nearest = hit;
                    found = true;
                }
            }
            return found;
        }

        void MoveWithGround(Vector3 horizontalDelta)
        {
            Vector3 start = transform.position;
            if (!groundOffsetInitialized && ProbeGround(start, out RaycastHit initialGround))
            {
                // Keep the mech model's current feet-to-root offset, but do not preserve
                // an accidental large floating gap from initial scene placement.
                groundOffset = Mathf.Clamp(start.y - initialGround.point.y, GroundClearance, 2f);
                groundOffsetInitialized = true;
            }

            Vector3 candidate = start + horizontalDelta;
            if (ProbeGround(candidate, out RaycastHit ground))
            {
                float desiredY = ground.point.y + (groundOffsetInitialized ? groundOffset : GroundClearance);
                if (desiredY - start.y > MaxStepUp && horizontalDelta.sqrMagnitude > .00001f)
                {
                    candidate.x = start.x;
                    candidate.z = start.z;
                    if (ProbeGround(candidate, out RaycastHit currentGround))
                        desiredY = currentGround.point.y + (groundOffsetInitialized ? groundOffset : GroundClearance);
                }
                float smooth = 1f - Mathf.Exp(-GroundSnapSpeed * Time.deltaTime);
                candidate.y = Mathf.Lerp(start.y, desiredY, smooth);
                verticalSpeed = 0f;
            }
            else
            {
                verticalSpeed -= Gravity * Time.deltaTime;
                candidate.y += verticalSpeed * Time.deltaTime;
            }
            transform.position = candidate;
        }

        void Enter(Transform player)
        {
            if (Cockpit == null) return;
            pilot = player;
            previousParent = pilot.parent;
            previousLocalPosition = pilot.localPosition;
            previousLocalRotation = pilot.localRotation;
            movement = pilot.GetComponent<PlayerCharacterController>();
            capsule = pilot.GetComponent<CharacterController>();
            if (movement != null) movement.enabled = false;
            if (capsule != null) capsule.enabled = false;
            pilot.SetParent(Cockpit, false);
            pilot.localPosition = Vector3.zero;
            pilot.localRotation = Quaternion.identity;
            playerCamera = pilot.GetComponentInChildren<Camera>(true);
            if (playerCamera != null)
            {
                originalCameraEnabled = playerCamera.enabled;
                playerAudio = playerCamera.GetComponent<AudioListener>();
                originalAudioEnabled = playerAudio != null && playerAudio.enabled;
                playerCamera.enabled = false;
                if (playerAudio != null) playerAudio.enabled = false;
            }
            GameObject cameraObject = new GameObject("Assault Mech - Third Person Camera");
            chaseCamera = cameraObject.AddComponent<Camera>();
            chaseCamera.tag = "MainCamera";
            if (playerCamera != null)
            {
                chaseCamera.fieldOfView = playerCamera.fieldOfView;
                chaseCamera.cullingMask = playerCamera.cullingMask;
                chaseCamera.clearFlags = playerCamera.clearFlags;
            }
            cameraObject.AddComponent<AudioListener>();
            UpdateChaseCamera(true);
            UpdateMechAnimation(0f);
            nextToggle = Time.time + .6f;
            groundOffsetInitialized = false;
            verticalSpeed = 0f;
        }

        void Exit()
        {
            pilot.SetParent(previousParent, true);
            pilot.position = transform.position + transform.right * 3.2f + Vector3.up * 1f;
            pilot.rotation = transform.rotation;
            if (chaseCamera != null)
            {
                Destroy(chaseCamera.gameObject);
                chaseCamera = null;
            }
            if (playerCamera != null) playerCamera.enabled = originalCameraEnabled;
            if (playerAudio != null) playerAudio.enabled = originalAudioEnabled;
            if (capsule != null) capsule.enabled = true;
            if (movement != null) movement.enabled = true;
            pilot = null;
            if (footstepSource != null) footstepSource.Stop();
            UpdateMechAnimation(0f);
            nextToggle = Time.time + .6f;
        }

        void LateUpdate()
        {
            if (pilot != null) UpdateChaseCamera(false);
        }

        void UpdateChaseCamera(bool immediate)
        {
            if (chaseCamera == null) return;
            Vector3 desired = transform.TransformPoint(ChaseOffset);
            Vector3 focus = transform.TransformPoint(new Vector3(0f, 2.5f, 0f));
            Vector3 direction = desired - focus;
            if (Physics.SphereCast(focus, .25f, direction.normalized, out RaycastHit hit,
                    direction.magnitude, ~0, QueryTriggerInteraction.Ignore)
                && !hit.transform.IsChildOf(transform) && (pilot == null || !hit.transform.IsChildOf(pilot)))
                desired = hit.point - direction.normalized * .35f;
            chaseCamera.transform.position = immediate ? desired :
                Vector3.Lerp(chaseCamera.transform.position, desired, 1f - Mathf.Exp(-CameraFollowSharpness * Time.deltaTime));
            chaseCamera.transform.rotation = Quaternion.LookRotation(focus - chaseCamera.transform.position, Vector3.up);
        }

        bool HasParameter(string name, AnimatorControllerParameterType type)
        {
            if (MechAnimator == null || MechAnimator.runtimeAnimatorController == null) return false;
            foreach (AnimatorControllerParameter p in MechAnimator.parameters)
                if (p.name == name && p.type == type) return true;
            return false;
        }

        void UpdateMechAnimation(float speed)
        {
            if (MechAnimator == null || MechAnimator.runtimeAnimatorController == null) return;
            if (HasParameter(MovingParameter, AnimatorControllerParameterType.Bool))
                MechAnimator.SetBool(MovingParameter, speed > .05f);
            if (HasParameter(SpeedParameter, AnimatorControllerParameterType.Float))
                MechAnimator.SetFloat(SpeedParameter, Mathf.Clamp01(speed));
        }

        void OnDisable()
        {
            if (pilot != null) Exit();
        }

        void OnGUI()
        {
            if (FarAwayHome.Gameplay.PhotoMode.IsActive) return;
            if (pilot != null)
            {
                GUI.Box(new Rect(Screen.width * .34f, Screen.height - 105f, Screen.width * .32f, 65f),
                    "ASSAULT MECH  |  ARMOR " + Mathf.RoundToInt(Armor) +
                    "\nWASD / LEFT STICK: DRIVE  •  MOUSE / RB: CANNON  •  E / A: EXIT");
            }
            else
            {
                GameObject player = GameObject.FindGameObjectWithTag("Player");
                if (player != null && Vector3.Distance(player.transform.position, transform.position) < EnterDistance)
                    GUI.Box(new Rect(Screen.width*.40f, Screen.height*.68f, Screen.width*.20f, 40f),
                        "E / XBOX A  |  ENTER ASSAULT MECH");
            }
        }
    }
}
