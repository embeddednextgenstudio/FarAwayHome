using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using FarAwayHome.Gameplay;

namespace FarAwayHome.SpaceTravel
{
    /// <summary>
    /// Spaceport travel state machine. The ship interior remains walkable during orbit;
    /// the external model and camera fly-through are optional scene references.
    /// </summary>
    public sealed partial class FAHSpaceTravelManager : MonoBehaviour
    {
        public enum FlightState { Docked, Launching, InOrbit, Landing, Hypertravel }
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
        public bool IsBusy => State is FlightState.Launching or FlightState.Landing or FlightState.Hypertravel;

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
            RepairSceneBindings();
            CurrentPort = FirstSpaceport;
            PositionExteriorAtPort(CurrentPort);
        }

        bool deckNavigationReady;
        void PrepareDeckNavigation()
        {
            if (deckNavigationReady || !InteriorRoot || !Companion) return;
            var agent = Companion.GetComponent<NavMeshAgent>();
            if (!agent) return;
            var surface = InteriorRoot.GetComponent<Unity.AI.Navigation.NavMeshSurface>();
            if (!surface) surface = InteriorRoot.gameObject.AddComponent<Unity.AI.Navigation.NavMeshSurface>();
            if (!surface.navMeshData)
            {
                surface.agentTypeID = agent.agentTypeID;
                surface.collectObjects = Unity.AI.Navigation.CollectObjects.Children;
                surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
                surface.BuildNavMesh();
            }
            deckNavigationReady = surface.navMeshData != null;
        }

        public bool Board(FAHSpaceport port)
        {
            if (IsBusy || State != FlightState.Docked || port == null || port != CurrentPort || Aboard || Player == null || InteriorArrival == null)
                return false;
            PrepareDeckNavigation();
            Aboard = true;
            if(navigationHolograms) MoveParty(navigationHolograms.Approach,navigationHolograms.transform.rotation);
            else MoveParty(InteriorArrival.position, InteriorArrival.rotation);
            return true;
        }

        public void BoardForFlight(FAHSpaceport port)
        {
            if (!Board(port)) return;
            if (pilotStation) MoveParty(pilotStation.position,pilotStation.rotation);
            Launch();
        }

        public void Launch()
        {
            if (!Aboard || IsBusy || State != FlightState.Docked || ExteriorShip == null) return;
            EngageHelm();
            if (!AtHelm) return;
            emergencyReturn = false;
            StartCoroutine(LaunchSequence());
        }

        IEnumerator LaunchSequence()
        {
            State = FlightState.Launching;
            PlayShipCue(SciFiSoundBank.Cue.Launch,.48f);
            Vector3 start = ExteriorShip.position;
            Quaternion heading = ExteriorShip.rotation;
            bool cinematicDeparture = CurrentPort && (CurrentPort == sidonPort || CurrentPort == europaPort);
            if (cinematicDeparture)
            {
                Quaternion climb = heading * Quaternion.Euler(-32f, 0f, 0f);
                yield return Approach(start + Vector3.up * 145f + ExteriorShip.forward * 110f, climb, .65f);
            }
            yield return Approach(start + Vector3.up * OrbitHeight + (heading * Vector3.forward) * 540f, heading);
            State = FlightState.InOrbit;
            PlayShipCue(SciFiSoundBank.Cue.Orbit,.39f);
            if (landAfterLaunch)
            {
                landAfterLaunch = false;
                var port = NavigationPort(plottedLanding);
                if (port && port.LandingAnchor && port.PlayerArrival)
                {
                    Land(port);
                    yield break;
                }
            }
            BeginOrbitalPatrol();
        }

        public void RequestPickup(FAHSpaceport port)
        {
            if (Aboard || State != FlightState.Docked || !ExteriorShip || !port || !port.LandingAnchor || port == CurrentPort) return;
            StartCoroutine(Ferry(port));
        }

        IEnumerator Ferry(FAHSpaceport port)
        {
            State = FlightState.Launching;
            PlayShipCue(SciFiSoundBank.Cue.Launch,.48f);
            yield return Approach(ExteriorShip.position + Vector3.up * 120f, ExteriorShip.rotation);
            State = FlightState.Landing;
            if (TravelSector(CurrentPort)!=TravelSector(port))
                ExteriorShip.SetPositionAndRotation(port.TouchdownPoint+Vector3.up*OrbitHeight,port.LandingAnchor.rotation);
            PlayShipCue(SciFiSoundBank.Cue.Landing,.49f);
            yield return Approach(port.TouchdownPoint + Vector3.up * 120f, port.LandingAnchor.rotation);
            yield return Approach(port.TouchdownPoint + Vector3.up * keelHeight, port.LandingAnchor.rotation);
            CurrentPort = port;
            State = FlightState.Docked;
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
            EndOrbitalPatrol();
            EngageHelm();
            bool interplanetary = TravelSector(CurrentPort) != TravelSector(destination);
            bool cinematicLanding = destination == sidonPort || destination == europaPort;
            if (interplanetary && (cinematicLanding || CurrentPort == sidonPort || CurrentPort == europaPort))
                yield return Hypertravel();

            State = FlightState.Landing;
            approachPort = destination;
            if (interplanetary)
            {
                SetOrbitalView(false);
                ExteriorShip.SetPositionAndRotation(destination.TouchdownPoint + Vector3.up * OrbitHeight -
                    destination.LandingAnchor.forward * 150f,destination.LandingAnchor.rotation);
                if (AtHelm) UpdateCamera();
                PlayShipCue(SciFiSoundBank.Cue.Orbit,.43f);
                yield return new WaitForSeconds(.65f);
            }
            PlayShipCue(SciFiSoundBank.Cue.Landing,.49f);
            Quaternion runway = destination.LandingAnchor.rotation;
            Vector3 final = destination.TouchdownPoint + Vector3.up * keelHeight;
            if (cinematicLanding)
            {
                var intercept = destination.TouchdownPoint + Vector3.up * 160f - destination.LandingAnchor.forward * 300f;
                yield return Approach(intercept, runway * Quaternion.Euler(12f, 0f, 0f));
                yield return Approach(final + Vector3.up * 12f - destination.LandingAnchor.forward * 44f, runway, .72f);
                yield return Approach(final, runway, .52f);
            }
            else
            {
                yield return Approach(destination.TouchdownPoint + Vector3.up * 160f, runway);
                yield return Approach(final, runway);
            }
            ReleaseHelm();
            CurrentPort = destination;
            approachPort = null;
            State = FlightState.Docked;
            if (PortId(destination) == plottedLanding) plottedLanding = null;
            bool disembark=hologramArrival==destination;
            hologramArrival=null;
            if (disembark && destination != europaPort) Disembark();
            if (navigationSession) navigationSession.SaveNow();
            if (destination == europaPort) BeginEuropaDive();
        }

        public void Disembark()
        {
            if (State != FlightState.Docked || CurrentPort == null || CurrentPort.PlayerArrival == null) return;
            if (!Aboard) return;
            Aboard = false;
            MoveParty(CurrentPort.BoardingArrival, CurrentPort.PlayerArrival.rotation);
        }

        internal void RefreshDockingPose(FAHSpaceport port)
        {
            if (port == CurrentPort && State == FlightState.Docked) PositionExteriorAtPort(port);
        }

        void PositionExteriorAtPort(FAHSpaceport port)
        {
            if (ExteriorShip == null || port == null || port.LandingAnchor == null) return;
            ExteriorShip.SetPositionAndRotation(port.TouchdownPoint + Vector3.up * keelHeight, port.LandingAnchor.rotation);
        }

        void MoveParty(Vector3 arrival, Quaternion facing)
        {
            if (Player != null) TeleportActor(Player, arrival, facing);
            if (Companion != null) TeleportActor(Companion, arrival + facing * new Vector3(2f, 0f, -1f), facing);
        }

        static void TeleportActor(Transform actor, Vector3 position, Quaternion rotation)
        {
            var controller = actor.GetComponent<CharacterController>();
            bool restoreController = controller && controller.enabled;
            if (restoreController) controller.enabled = false;
            var agent = actor.GetComponent<NavMeshAgent>();
            bool restoreAgent = agent && agent.enabled;
            if (restoreAgent) agent.enabled = false;
            actor.SetPositionAndRotation(position, rotation);
            if (agent)
            {
                var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
                if (NavMesh.SamplePosition(position, out var hit, 2f, filter))
                {
                    actor.position = hit.position;
                    agent.enabled = true;
                    agent.Warp(hit.position);
                }
            }
            if (restoreController) controller.enabled = true;
        }
    }
}
