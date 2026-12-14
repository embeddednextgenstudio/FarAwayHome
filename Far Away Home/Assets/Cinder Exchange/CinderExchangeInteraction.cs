using FarAwayHome.Gameplay;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FarAwayHome.World
{
    public sealed class CinderExchangeInteraction : MonoBehaviour
    {
        public enum Use { Door, Radio, Television, Bed, Shower, Toilet, Lift }
        public Use Kind;
        public GameObject Panel;
        public GameObject ActiveVisual;
        public AudioSource Speaker;
        public Transform Destination;
        bool active;
        AudioSource doorSound;
        Vector3 closedPosition;
        string status;
        float statusUntil;
        CinderExchangeInteraction target;
        Camera view;
        PlayerInputHandler playerInput;

        void Awake()
        {
            if (Panel) closedPosition = Panel.transform.localPosition;
            if (ActiveVisual) ActiveVisual.SetActive(false);
            if (!DistrictInput) enabled = false;
        }

        public string Prompt => Kind switch
        {
            Use.Door => active ? "Close door" : "Open door",
            Use.Radio => active ? "Turn radio off" : "Turn radio on",
            Use.Television => active ? "Turn TV off" : "Turn TV on",
            Use.Shower => active ? "Stop shower" : "Start shower",
            Use.Bed => "Rest",
            Use.Toilet => "Use toilet",
            _ => "Take lift"
        };

        public void OpenForStoreVisitor()
        {
            if (Kind == Use.Door && !active) Activate(null);
        }

        public bool Activate(CharacterController actor)
        {
            switch (Kind)
            {
                case Use.Door:
                    if (!Panel) return false;
                    if (active && actor && Vector3.Distance(actor.bounds.center, transform.position + Vector3.up) < 1.45f)
                        return false;
                    active = !active;
                    SciFiSoundBank.PlayDoor(this,ref doorSound,active,.51f);
                    Panel.transform.localPosition = closedPosition + (active ? Vector3.left * 2.45f : Vector3.zero);
                    return true;
                case Use.Radio:
                case Use.Television:
                case Use.Shower:
                    active = !active;
                    if (ActiveVisual) ActiveVisual.SetActive(active);
                    if (Speaker) { if (active) Speaker.Play(); else Speaker.Stop(); }
                    return true;
                case Use.Lift:
                    if (!actor || !Destination) return false;
                    SciFiSoundBank.PlayAt(Destination,SciFiSoundBank.Cue.Lift,.46f,14f);
                    actor.enabled = false;
                    actor.transform.position = Destination.position;
                    actor.enabled = true;
                    return true;
                case Use.Bed:
                    var health = actor ? actor.GetComponent<Health>() : null;
                    if (health) health.Heal(health.MaxHealth * .25f);
                    return actor;
                default:
                    if (Speaker) Speaker.Play();
                    return true;
            }
        }

        // Only the district root owns input. Fixtures are queried through their existing colliders.
        public bool DistrictInput;
        public float DistrictRange = 75f;

        void Update()
        {
            if (!DistrictInput) return;
            target = null;
            if (Time.timeScale <= 0) return;
            if (!view || !view.isActiveAndEnabled) view = Camera.main;
            if (!view || (view.transform.position - transform.position).sqrMagnitude > DistrictRange * DistrictRange) return;
            if (!playerInput) playerInput = FindAnyObjectByType<PlayerInputHandler>();
            if (!playerInput || !playerInput.CanProcessInput()) return;
            var actor = playerInput.GetComponent<CharacterController>();
            if (!actor || !actor.enabled) return;
            if (!Physics.Raycast(view.transform.position, view.transform.forward, out var hit, 3.1f, ~0, QueryTriggerInteraction.Ignore))
                return;
            target = hit.collider.GetComponentInParent<CinderExchangeInteraction>();
            if (!target || target == this) return;
            if (Keyboard.current?.eKey.wasPressedThisFrame != true &&
                Gamepad.current?.buttonWest.wasPressedThisFrame != true) return;
            if (!target.Activate(actor))
                status = target.Kind == Use.Door ? "Step clear of the door." : "Unavailable.";
            else
                status = target.Kind == Use.Bed ? "Rest complete."
                    : target.Kind == Use.Toilet ? "Toilet used." : null;
            statusUntil = Time.unscaledTime + 2f;
        }

        void OnGUI()
        {
            if (!DistrictInput || Time.timeScale <= 0) return;
            string message = Time.unscaledTime < statusUntil && status != null ? status :
                target && target != this ?  "E / X  " + target.Prompt : null;
            if (message != null)
                GUI.Box(new Rect((Screen.width - 300) * .5f, Screen.height * .74f, 300, 34), message);
        }
    }
}
