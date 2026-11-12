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

        Transform pilot;
        Transform previousParent;
        Vector3 previousLocalPosition;
        Quaternion previousLocalRotation;
        PlayerCharacterController movement;
        CharacterController capsule;
        float nextShot;
        float nextToggle;

        void Update()
        {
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

            if (Input.GetMouseButton(0) && Time.time >= nextShot)
            {
                nextShot = Time.time + SecondsBetweenShots;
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
            nextToggle = Time.time + .6f;
        }

        void Exit()
        {
            pilot.SetParent(previousParent, true);
            pilot.position = transform.position + transform.right * 3.2f + Vector3.up * 1f;
            pilot.rotation = transform.rotation;
            if (capsule != null) capsule.enabled = true;
            if (movement != null) movement.enabled = true;
            pilot = null;
            nextToggle = Time.time + .6f;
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
