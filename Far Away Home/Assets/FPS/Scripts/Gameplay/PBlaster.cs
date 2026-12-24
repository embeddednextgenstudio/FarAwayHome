using System.Collections.Generic;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace FarAwayHome.Gameplay
{
    /// <summary>
    /// P-Blaster: stores the ally as particles and restores them where you aim.
    /// Y or hold RB = draw/holster, Fire = absorb or restore, R or tap RB = ally follows again.
    /// Installs itself at runtime, so no scene or prefab setup is needed.
    /// </summary>
    public sealed partial class PBlaster : MonoBehaviour
    {
        enum State { Ready, Absorbing, Stored, Restoring }

        const float Range = 30f, StreamTime = .9f, AllyRadius = .3f, AllyHeight = 1.75f;
        const float WalkSpeed = 2.2f, SwitchSearch = 8f;
        const float ShoulderHold = .45f;
        float shoulderDownAt = -1f;
        bool shoulderUsed;

        PlayerInputHandler input;
        PlayerWeaponsManager weapons;
        PlayerCharacterController player;
        ActorsManager actors;

        MainHubFemaleSoldierCompanion ally;
        MainHubCompanionAnimatorDriver driver;
        Animator animator;
        Health health;
        Actor actor;

        State state;
        bool equipped, holding, wasInvincible, driverWasEnabled, landingValid;
        float timer, animatorSpeed = 1f;
        Vector3 landing, origin, remaining, expected, velocity, lastAllyPosition;
        Quaternion originRotation;
        string message = "";
        float messageUntil;

        // Recorded sequence
        readonly List<(int hash, float time)> layers = new List<(int, float)>();
        readonly List<(AnimatorControllerParameter p, float value)> parameters =
            new List<(AnimatorControllerParameter, float)>();
        readonly List<Renderer> hidden = new List<Renderer>();
        readonly List<Collider> disabledColliders = new List<Collider>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            var host = new GameObject("P-Blaster");
            DontDestroyOnLoad(host);
            host.AddComponent<PBlaster>();
        }

        void Update()
        {
            var keyboard = Keyboard.current;
            var pad = Gamepad.current;

            // Controller: hold RB to draw or holster, tap RB to call the ally back.
            bool hold = false, tap = false;
            if (pad != null)
            {
                var shoulder = pad.rightShoulder;
                if (shoulder.wasPressedThisFrame) { shoulderDownAt = Time.unscaledTime; shoulderUsed = false; }
                if (!shoulderUsed && shoulderDownAt >= 0f)
                {
                    if (shoulder.isPressed && Time.unscaledTime - shoulderDownAt >= ShoulderHold) hold = shoulderUsed = true;
                    else if (shoulder.wasReleasedThisFrame) tap = shoulderUsed = true;
                }
            }
            bool toggle = hold || keyboard != null && keyboard.yKey.wasPressedThisFrame;
            bool release = tap || keyboard != null && keyboard.rKey.wasPressedThisFrame;

            if (!equipped)
            {
                if (toggle) Equip();
                return;
            }

            if (!player || !ally || player.IsDead || weapons.enabled ||
                input.ControlContext is not (GameplayControlContext.OnFoot or GameplayControlContext.Combat))
            {
                Holster();
                return;
            }

            if (toggle) { Holster(); return; }
            AnimateGun();

            landingValid = state == State.Stored && TryFindLanding(out landing);

            if (state == State.Ready && holding && release) Release();
            else if (input.GetFireInputDown())
            {
                if (state == State.Ready) TryAbsorb();
                else if (state == State.Stored) TryRestore();
            }
        }

        void LateUpdate()
        {
            if (state == State.Absorbing || state == State.Restoring) AnimateStream();
            if (!ally) return;

            if (state == State.Ready && holding)
            {
                // Something else moved the ally (travel, cutscene): give control back.
                if ((ally.transform.position - expected).sqrMagnitude > 9f) Release();
                else ContinueSequence();
            }
            else if (state == State.Ready)
            {
                var step = (ally.transform.position - lastAllyPosition) / Mathf.Max(Time.deltaTime, .001f);
                step.y = 0f;
                velocity = step.magnitude < 12f ? Vector3.Lerp(velocity, step, 8f * Time.deltaTime) : Vector3.zero;
                lastAllyPosition = ally.transform.position;
            }
        }

        // ---------- Equip ----------

        void Equip()
        {
            input = FindAnyObjectByType<PlayerInputHandler>();
            if (!input || !input.CanProcessInput() || input.ActivityCapturesInput ||
                input.ControlContext != GameplayControlContext.OnFoot) return;
            player = input.GetComponent<PlayerCharacterController>();
            weapons = input.GetComponent<PlayerWeaponsManager>();
            if (!player || !weapons || !weapons.enabled) return;

            if (!holding || !ally)
            {
                holding = false;
                ally = null;
                float nearest = float.MaxValue;
                foreach (var candidate in FindObjectsByType<MainHubFemaleSoldierCompanion>(FindObjectsSortMode.None))
                {
                    float d = (candidate.transform.position - player.transform.position).sqrMagnitude;
                    if (candidate.isActiveAndEnabled && d < nearest) { nearest = d; ally = candidate; }
                }
                if (!ally) { Say("No ally nearby"); return; }
                driver = ally.GetComponent<MainHubCompanionAnimatorDriver>();
                animator = ally.GetComponentInChildren<Animator>();
                health = ally.GetComponent<Health>();
                actor = ally.GetComponent<Actor>();
                lastAllyPosition = ally.transform.position;
                velocity = Vector3.zero;
            }
            actors = FindAnyObjectByType<ActorsManager>();

            var weapon = weapons.GetActiveWeapon();
            if (weapon) { weapon.CancelFiring(); weapon.ShowWeapon(false); }
            weapons.enabled = false;
            BuildGun();
            equipped = true;
        }

        void Holster()
        {
            if (state != State.Ready) CancelStorage();
            equipped = false;
            DestroyGun();
            if (!weapons) return;
            weapons.enabled = true;
            var weapon = weapons.GetActiveWeapon();
            if (weapon) weapon.ShowWeapon(true);
            if (input) input.RequireFireRelease();
        }

        // ---------- Absorb ----------

        void TryAbsorb()
        {
            var eye = player.PlayerCamera.transform;
            Vector3 chest = ally.transform.position + Vector3.up;
            Vector3 toAlly = chest - eye.position;
            bool aimed = toAlly.magnitude <= Range && Vector3.Dot(eye.forward, toAlly) > 0f &&
                         Vector3.Cross(eye.forward, toAlly).magnitude < .8f;
            if (!aimed || !ally.isActiveAndEnabled && !holding || health.CurrentHealth <= 0f)
            {
                Say("Aim at your ally");
                return;
            }
            if (Cast(eye.position, toAlly.normalized, toAlly.magnitude - .4f, out _))
            {
                Say("No clear shot");
                return;
            }

            Record();
            SampleShape();

            ally.enabled = false;
            driverWasEnabled = driver && (driver.enabled || holding);
            if (driver) driver.enabled = false;
            var agent = ally.GetComponent<UnityEngine.AI.NavMeshAgent>();
            if (agent && agent.enabled) { if (agent.isOnNavMesh) agent.ResetPath(); agent.enabled = false; }
            if (animator) { animatorSpeed = animator.speed; animator.speed = 0f; }
            wasInvincible = health.Invincible;
            health.Invincible = true;
            if (actors && actor) actors.Actors.Remove(actor);

            hidden.Clear();
            foreach (var r in ally.GetComponentsInChildren<Renderer>())
                if (r.enabled) { r.enabled = false; hidden.Add(r); }
            disabledColliders.Clear();
            foreach (var c in ally.GetComponentsInChildren<Collider>())
                if (c.enabled) { c.enabled = false; disabledColliders.Add(c); }

            holding = false;
            state = State.Absorbing;
            timer = 0f;
        }

        void Record()
        {
            origin = ally.transform.position;
            originRotation = ally.transform.rotation;
            if (!holding)
            {
                var agent = ally.GetComponent<UnityEngine.AI.NavMeshAgent>();
                remaining = velocity.magnitude < .3f ? Vector3.zero
                    : agent && agent.enabled && agent.hasPath ? agent.destination - origin
                    : velocity * 1.5f;
                remaining.y = 0f;
                remaining = Vector3.ClampMagnitude(remaining, 4f);
            }

            layers.Clear();
            parameters.Clear();
            if (!animator || !animator.runtimeAnimatorController) return;
            for (int i = 0; i < animator.layerCount; i++)
            {
                var info = animator.GetCurrentAnimatorStateInfo(i);
                layers.Add((info.fullPathHash, info.normalizedTime));
            }
            foreach (var p in animator.parameters)
            {
                if (p.type == AnimatorControllerParameterType.Float) parameters.Add((p, animator.GetFloat(p.nameHash)));
                else if (p.type == AnimatorControllerParameterType.Int) parameters.Add((p, animator.GetInteger(p.nameHash)));
                else if (p.type == AnimatorControllerParameterType.Bool) parameters.Add((p, animator.GetBool(p.nameHash) ? 1f : 0f));
            }
        }

        // ---------- Restore ----------

        void TryRestore()
        {
            if (!landingValid) { Say("Not enough room there"); return; }
            // Keep the recorded movement relative to the new spot.
            ally.ArriveWithPlayer(landing, originRotation);
            state = State.Restoring;
            timer = 0f;
        }

        void FinishRestore()
        {
            ShowAlly();
            if (animator)
            {
                animator.speed = animatorSpeed;
                foreach (var (p, value) in parameters)
                {
                    if (p.type == AnimatorControllerParameterType.Float) animator.SetFloat(p.nameHash, value);
                    else if (p.type == AnimatorControllerParameterType.Int) animator.SetInteger(p.nameHash, (int)value);
                    else animator.SetBool(p.nameHash, value > .5f);
                }
                for (int i = 0; i < layers.Count; i++) animator.Play(layers[i].hash, i, layers[i].time);
            }
            if (driver) driver.enabled = driverWasEnabled;
            holding = true; // stays here until R, so the player can use the position
            expected = ally.transform.position;
            state = State.Ready;
            Say("Ally restored. Press R or tap RB to call her back");
        }

        void CancelStorage()
        {
            if (ally)
            {
                ally.ArriveWithPlayer(origin, originRotation);
                ShowAlly();
                if (animator) animator.speed = animatorSpeed;
                if (driver) driver.enabled = driverWasEnabled;
                ally.enabled = true;
            }
            ClearEffects();
            holding = false;
            state = State.Ready;
        }

        void ShowAlly()
        {
            foreach (var r in hidden) if (r) r.enabled = true;
            foreach (var c in disabledColliders) if (c) c.enabled = true;
            health.Invincible = wasInvincible;
            if (actors && actor && !actors.Actors.Contains(actor)) actors.Actors.Add(actor);
        }

        void Release()
        {
            holding = false;
            velocity = Vector3.zero;
            lastAllyPosition = ally.transform.position;
            ally.enabled = true;
            Say("Ally is following you");
        }

        /// <summary>Finish the recorded movement, then walk to a switch in sight.</summary>
        void ContinueSequence()
        {
            var t = ally.transform;
            var target = PBlasterSwitch.Nearest(t.position, SwitchSearch);
            Vector3 toGo = remaining;
            bool toSwitch = toGo.sqrMagnitude < .01f && target && !target.Activated;
            if (toSwitch) toGo = target.transform.position - t.position;
            toGo.y = 0f;
            if (toSwitch && toGo.magnitude < .8f) { target.Activate(); return; }
            if (toGo.sqrMagnitude < .01f) return;

            float length = Mathf.Min(WalkSpeed * Time.deltaTime, toGo.magnitude);
            Vector3 direction = toGo.normalized;
            Vector3 next = t.position + direction * length;
            bool blocked = Physics.CapsuleCast(t.position + Vector3.up * .6f, t.position + Vector3.up * 1.45f,
                AllyRadius, direction, length + .05f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (blocked || !Cast(next + Vector3.up * .5f, Vector3.down, 1f, out var floor))
            {
                remaining = Vector3.zero;
                return;
            }
            next.y = floor.point.y;
            t.position = expected = next;
            t.rotation = Quaternion.RotateTowards(t.rotation, Quaternion.LookRotation(direction), 420f * Time.deltaTime);
            if (!toSwitch) remaining -= direction * length;
        }

        // ---------- Aiming ----------

        bool TryFindLanding(out Vector3 point)
        {
            point = default;
            var eye = player.PlayerCamera.transform;
            if (!Cast(eye.position, eye.forward, Range, out var hit)) return false;
            if (hit.normal.y < .6f) // aimed at a wall: step off it and find the floor
            {
                Vector3 off = hit.point + hit.normal * (AllyRadius + .2f);
                if (!Cast(off, Vector3.down, 4f, out hit) || hit.normal.y < .6f) return false;
            }
            point = hit.point;
            return !Physics.CheckCapsule(point + Vector3.up * (AllyRadius + .1f),
                point + Vector3.up * (AllyHeight - AllyRadius), AllyRadius,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        /// <summary>Nearest solid hit, ignoring the player and the ally.</summary>
        bool Cast(Vector3 from, Vector3 direction, float distance, out RaycastHit nearest)
        {
            nearest = default;
            float best = float.MaxValue;
            foreach (var hit in Physics.RaycastAll(from, direction, Mathf.Max(0f, distance),
                         Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (hit.distance >= best || hit.transform.IsChildOf(player.transform) ||
                    ally && hit.transform.IsChildOf(ally.transform)) continue;
                best = hit.distance;
                nearest = hit;
            }
            return best < float.MaxValue;
        }

        // ---------- HUD ----------

        void Say(string text)
        {
            message = text;
            messageUntil = Time.time + 2.5f;
        }

        void OnGUI()
        {
            var style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 18 };
            if (Time.time < messageUntil)
                GUI.Label(new Rect(0, Screen.height * .7f, Screen.width, 30), message, style);
            if (!equipped) return;
            GUI.color = state != State.Stored ? Color.cyan : landingValid ? Color.green : Color.red;
            GUI.Label(new Rect(Screen.width * .5f - 20, Screen.height * .5f - 15, 40, 30), "◎", style);
            GUI.color = Color.white;
        }
    }
}
