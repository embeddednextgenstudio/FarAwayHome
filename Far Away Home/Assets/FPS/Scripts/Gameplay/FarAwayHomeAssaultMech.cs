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
                if (Input.GetKeyDown(KeyCode.E) && Time.time > nextToggle)
                {
                    GameObject player = GameObject.FindGameObjectWithTag("Player");
                    if (player != null && Vector3.Distance(player.transform.position, transform.position) < EnterDistance)
                        Enter(player.transform);
                }
                return;
            }

            if (Input.GetKeyDown(KeyCode.E) && Time.time > nextToggle) { Exit(); return; }

            float throttle = Input.GetAxisRaw("Vertical");
            float steer = Input.GetAxisRaw("Horizontal");
            transform.Rotate(Vector3.up, steer * TurnSpeed * Time.deltaTime, Space.World);
            transform.position += transform.forward * (throttle * MoveSpeed * Time.deltaTime);
            UpdateMechAnimation(Mathf.Abs(throttle) + Mathf.Abs(steer) * .35f);

            if (Input.GetMouseButton(0) && Time.time >= nextShot)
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
            if (pilot != null)
            {
                GUI.Box(new Rect(Screen.width * .34f, Screen.height - 105f, Screen.width * .32f, 65f),
                    "ASSAULT MECH  |  ARMOR " + Mathf.RoundToInt(Armor) +
                    "\nWASD: DRIVE  •  LEFT CLICK: CANNON  •  E: EXIT");
            }
            else
            {
                GameObject player = GameObject.FindGameObjectWithTag("Player");
                if (player != null && Vector3.Distance(player.transform.position, transform.position) < EnterDistance)
                    GUI.Box(new Rect(Screen.width*.40f, Screen.height*.68f, Screen.width*.20f, 40f),
                        "E  |  ENTER ASSAULT MECH");
            }
        }
    }
}
