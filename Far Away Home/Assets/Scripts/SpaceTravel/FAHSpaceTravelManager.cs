using System.Collections;
using UnityEngine;
using UnityEngine.AI;

namespace FarAwayHome.SpaceTravel
{
    /// <summary>
    /// Two-port travel state machine. The ship interior remains walkable during orbit;
    /// the external model and camera fly-through are optional scene references.
    /// </summary>
    public sealed class FAHSpaceTravelManager : MonoBehaviour
    {
        public enum FlightState { Docked, Launching, InOrbit, Landing }
        [Header("Assign in the Unity scene")]
        public FAHSpaceport FirstSpaceport;
        public FAHSpaceport SecondSpaceport;
        public Transform InteriorRoot;
        public Transform InteriorArrival;
        public Transform OrbitAnchor;
        public Transform Player;
        public Transform Companion;
        public Transform ExteriorShip;
        [Min(0.1f)] public float TransitionSeconds = 3.5f;
        public FlightState State { get; private set; } = FlightState.Docked;
        public FAHSpaceport CurrentPort { get; private set; }
        public bool IsBusy => State == FlightState.Launching || State == FlightState.Landing;

        void Awake()
        {
            if (Player == null)
            {
                GameObject tagged = GameObject.FindGameObjectWithTag("Player");
                if (tagged != null) Player = tagged.transform;
            }
            if (Companion == null)
            {
                var ally = FindObjectOfType<FarAwayHome.Gameplay.MainHubFemaleSoldierCompanion>();
                if (ally != null) Companion = ally.transform;
            }
            if (InteriorRoot != null && OrbitAnchor != null)
                InteriorRoot.position = OrbitAnchor.position;
            CurrentPort = FirstSpaceport;
            PositionExteriorAtPort(CurrentPort);
        }

        public bool Board(FAHSpaceport port)
        {
            if (IsBusy || State != FlightState.Docked || port == null || port != CurrentPort || InteriorArrival == null)
                return false;
            MoveParty(InteriorArrival.position, InteriorArrival.rotation);
            return true;
        }

        public void Launch()
        {
            if (IsBusy || State != FlightState.Docked || InteriorArrival == null || Player == null) return;
            // Require player inside the ship before launching.
            if (Vector3.Distance(Player.position, InteriorArrival.position) > 140f) return;
            StartCoroutine(LaunchSequence());
        }

        IEnumerator LaunchSequence()
        {
            State = FlightState.Launching;
            if (ExteriorShip != null)
            {
                Vector3 start = ExteriorShip.position;
                for (float t = 0; t < TransitionSeconds; t += Time.deltaTime)
                {
                    ExteriorShip.position = Vector3.Lerp(start, start + Vector3.up * 120f, Mathf.Clamp01(t / TransitionSeconds));
                    yield return null;
                }
                ExteriorShip.gameObject.SetActive(false);
            }
            else yield return new WaitForSeconds(TransitionSeconds);
            State = FlightState.InOrbit;
            Debug.Log("FAH: Orbit reached. Player and ally may explore the ship interior.");
        }

        public void LandAtFirstPort() => Land(FirstSpaceport);
        public void LandAtSecondPort() => Land(SecondSpaceport);

        public void Land(FAHSpaceport destination)
        {
            if (State != FlightState.InOrbit || destination == null || destination.LandingAnchor == null) return;
            StartCoroutine(LandingSequence(destination));
        }

        IEnumerator LandingSequence(FAHSpaceport destination)
        {
            State = FlightState.Landing;
            PositionExteriorAtPort(destination);
            if (ExteriorShip != null)
            {
                ExteriorShip.gameObject.SetActive(true);
                Vector3 end = ExteriorShip.position;
                Vector3 start = end + Vector3.up * 120f;
                ExteriorShip.position = start;
                for (float t = 0; t < TransitionSeconds; t += Time.deltaTime)
                {
                    ExteriorShip.position = Vector3.Lerp(start, end, Mathf.Clamp01(t / TransitionSeconds));
                    yield return null;
                }
                ExteriorShip.position = end;
            }
            else yield return new WaitForSeconds(TransitionSeconds);
            CurrentPort = destination;
            State = FlightState.Docked;
        }

        public void Disembark()
        {
            if (State != FlightState.Docked || CurrentPort == null || CurrentPort.PlayerArrival == null) return;
            MoveParty(CurrentPort.PlayerArrival.position, CurrentPort.PlayerArrival.rotation);
        }

        void PositionExteriorAtPort(FAHSpaceport port)
        {
            if (ExteriorShip == null || port == null || port.LandingAnchor == null) return;
            ExteriorShip.SetPositionAndRotation(port.LandingAnchor.position, port.LandingAnchor.rotation);
        }

        void MoveParty(Vector3 arrival, Quaternion facing)
        {
            if (Player != null) TeleportActor(Player, arrival, facing);
            if (Companion != null) TeleportActor(Companion, arrival + facing * new Vector3(2f, 0f, -1f), facing);
        }

        static void TeleportActor(Transform actor, Vector3 position, Quaternion rotation)
        {
            var controllers = actor.GetComponentsInChildren<CharacterController>();
            foreach (var controller in controllers) controller.enabled = false;
            NavMeshAgent agent = actor.GetComponent<NavMeshAgent>();
            bool agentEnabled = agent != null && agent.enabled;
            if (agentEnabled)
            {
                agent.ResetPath();
                agent.enabled = false;
            }
            actor.SetPositionAndRotation(position, rotation);
            if (agentEnabled)
            {
                agent.enabled = true;
                NavMeshHit hit;
                if (NavMesh.SamplePosition(position, out hit, 5f, NavMesh.AllAreas))
                    agent.Warp(hit.position);
                else
                {
                    // Avoid an off-mesh agent trying to navigate from the old scene location.
                    agent.enabled = false;
                    Debug.LogWarning("FAH: Companion arrival is outside baked NavMesh. Rebuild navigation near this anchor.");
                }
            }
            foreach (var controller in controllers) controller.enabled = true;
        }
    }
}
