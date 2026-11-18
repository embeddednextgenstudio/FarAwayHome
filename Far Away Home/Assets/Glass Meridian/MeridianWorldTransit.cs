using UnityEngine;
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
    float nextSectorCheck;
    float nextUse;

    void Start()
    {
        player = FindAnyObjectByType<PlayerCharacterController>();
        if (player)
        {
            actor = player.GetComponent<CharacterController>();
            input = player.GetComponent<PlayerInputHandler>();
        }
        UpdateSector();
    }

    void Update()
    {
        prompt = null;
        if (!player || !actor) return;
        if (Time.unscaledTime >= nextSectorCheck)
        {
            nextSectorCheck = Time.unscaledTime + .35f;
            UpdateSector();
        }
        if (!actor.enabled || player.IsDead || !input || !input.CanProcessInput() ||
            Time.timeScale <= 0 || Time.unscaledTime < nextUse) return;
        var cam = player.PlayerCamera;
        if (!cam || !Physics.Raycast(cam.transform.position, cam.transform.forward,
            out var hit, 3.2f, ~0, QueryTriggerInteraction.Ignore)) return;
        bool toCity = hit.transform == HubPanel;
        if (!toCity && hit.transform != MeridianPanel) return;
        prompt = toCity ? "Take shuttle to Glass Meridian" : "Return to the original city";
        if (Keyboard.current?.eKey.wasPressedThisFrame == true ||
            Gamepad.current?.buttonWest.wasPressedThisFrame == true) Travel(toCity);
    }

    public bool Travel(bool toCity)
    {
        var arrival = toCity ? MeridianArrival : HubArrival;
        if (!actor || !actor.enabled || !arrival || !City) return false;
        if (toCity && !City.activeSelf) City.SetActive(true);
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
        var offset = actor.transform.position - City.transform.position;
        offset.y = 0;
        bool near = offset.sqrMagnitude <= ActivateDistance*ActivateDistance;
        if(City.activeSelf != near) City.SetActive(near);
    }

    void OnGUI()
    {
        if (prompt != null) GUI.Box(new Rect((Screen.width-340)*.5f,Screen.height*.71f,340,32),"E / X    "+prompt);
    }
}
