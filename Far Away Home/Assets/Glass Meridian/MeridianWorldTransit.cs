using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using Unity.FPS.Gameplay;

public sealed class MeridianWorldTransit : MonoBehaviour
{
    public GameObject City;
    public Transform HubPanel;
    public Transform MeridianPanel;
    public Transform HubArrival;
    public Transform MeridianArrival;
    public float ActivateDistance = 425;
    CharacterController actor;
    PlayerCharacterController player;
    PlayerInputHandler input;
    string prompt;
    FarAwayHome.SpaceTravel.FAHSpaceTravelManager shipTravel;
    FarAwayHome.Gameplay.FreeRoamSession session;
    bool OpeningInProgress => session && session.OpeningInProgress;
    float nextSectorCheck;
    float nextUse;
    float nextAgentCheck;
    readonly List<NavMeshAgent> waitingForNavMesh = new();

    void Awake()
    {
        if (City) HoldCityAgents(onlyOffMesh: City.activeInHierarchy);
    }

    bool CanUseTransit => actor && actor.enabled && actor.gameObject.activeInHierarchy;

    void Start()
    {
        BindPlayer();
        shipTravel = FindAnyObjectByType<FarAwayHome.SpaceTravel.FAHSpaceTravelManager>();
        session = FindAnyObjectByType<FarAwayHome.Gameplay.FreeRoamSession>();
        UpdateSector();
    }

    void BindPlayer()
    {
        player = FindAnyObjectByType<PlayerCharacterController>(FindObjectsInactive.Include);
        if (player)
        {
            actor = player.GetComponent<CharacterController>();
            input = player.GetComponent<PlayerInputHandler>();
        }
    }

    void Update()
    {
        prompt = null;
        if (!player || !actor) BindPlayer();
        if (!player || !actor) return;
        if (Time.unscaledTime >= nextSectorCheck)
        {
            nextSectorCheck = Time.unscaledTime + .35f;
            UpdateSector();
        }
        if (!CanUseTransit || player.IsDead || !input || !input.CanProcessInput() ||
            Time.timeScale <= 0 || Time.unscaledTime < nextUse) return;
        var cam = player.PlayerCamera;
        if (!cam || !Physics.Raycast(cam.transform.position, cam.transform.forward,
            out var hit, 3.2f, ~0, QueryTriggerInteraction.Ignore)) return;
        bool toCity = hit.transform == HubPanel;
        if (!toCity && hit.transform != MeridianPanel) return;
        if (!toCity && OpeningInProgress)
        {
            prompt = "Finish Homecoming in Glass Meridian first";
            return;
        }
        prompt = toCity ? "Take shuttle to Glass Meridian" : "Take shuttle to the Colony Hub";
        if (Keyboard.current?.eKey.wasPressedThisFrame == true ||
            Gamepad.current?.buttonWest.wasPressedThisFrame == true) Travel(toCity);
    }

    public bool Travel(bool toCity)
    {
        var arrival = toCity ? MeridianArrival : HubArrival;
        if (!CanUseTransit || !arrival || !City || (!toCity && OpeningInProgress)) return false;
        if (toCity) SetCityActive(true);
        var position = arrival.position;
        var center = position + actor.center;
        float radius = actor.radius*.90f;
        float half = Mathf.Max(0,actor.height*.5f-radius);
        if (Physics.CheckCapsule(center+Vector3.up*half,center-Vector3.up*half,radius,
            ~0,QueryTriggerInteraction.Ignore)) return false;
        actor.enabled = false;
        actor.transform.SetPositionAndRotation(position,arrival.rotation);
        player.CharacterVelocity = Vector3.zero;
        actor.enabled = true;
        nextUse = Time.unscaledTime + 1f;
        UpdateSector();
        return true;
    }

    void UpdateSector()
    {
        if (!City || !actor) return;
        var subject = actor.transform;
        if (shipTravel && shipTravel.AtHelm && shipTravel.ExteriorShip)
            subject = shipTravel.ExteriorShip;
        else if (!actor.gameObject.activeInHierarchy)
        {
            // Mounted vehicles suspend the on-foot actor at its boarding position.
            var view = Camera.main;
            if (!view) return;
            var orbit = view.GetComponent<FarAwayHome.Gameplay.MarsRoverOrbitCamera>();
            subject = orbit && orbit.Target ? orbit.Target : view.transform;
        }

        var offset = subject.position - City.transform.position;
        offset.y = 0;
        bool near = offset.sqrMagnitude <= ActivateDistance*ActivateDistance;
        // Keep the integrated city and its roads visible throughout the continuous Mars map.
        // Distance only gates navigation recovery, never the entire sector hierarchy.
        SetCityActive(true);
        if (!near || waitingForNavMesh.Count == 0 || Time.unscaledTime < nextAgentCheck) return;
        nextAgentCheck = Time.unscaledTime + 1f;
        RestoreCityAgents();
    }

    void SetCityActive(bool active)
    {
        if (City.activeSelf == active) return;
        // A streamed-in sector registers its navigation surfaces when it becomes active.
        HoldCityAgents(onlyOffMesh: false);
        City.SetActive(active);
        if (active) nextAgentCheck = 0f;
    }

    void HoldCityAgents(bool onlyOffMesh)
    {
        foreach (var agent in City.GetComponentsInChildren<NavMeshAgent>(true))
        {
            if (!agent.enabled || (onlyOffMesh && agent.isOnNavMesh)) continue;
            agent.enabled = false;
            waitingForNavMesh.Add(agent);
        }
    }

    void RestoreCityAgents()
    {
        for (int i = waitingForNavMesh.Count - 1; i >= 0; i--)
        {
            var agent = waitingForNavMesh[i];
            if (!agent || agent.enabled)
            {
                waitingForNavMesh.RemoveAt(i);
                continue;
            }
            if (!agent.gameObject.activeInHierarchy) continue;
            var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
            var feet = agent.transform.position - Vector3.up * agent.baseOffset;
            if (!NavMesh.SamplePosition(feet, out var surface, 1f, filter)) continue;
            agent.transform.position = surface.position + Vector3.up * agent.baseOffset;
            agent.enabled = true;
            waitingForNavMesh.RemoveAt(i);
        }
    }

    void OnGUI()
    {
        if (prompt != null) GUI.Box(new Rect((Screen.width-340)*.5f,Screen.height*.71f,340,32),"E / X    "+prompt);
    }
}
