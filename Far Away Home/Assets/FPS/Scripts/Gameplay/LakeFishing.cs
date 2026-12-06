using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace FarAwayHome.Gameplay
{
    internal sealed partial class LakeFishing : MonoBehaviour
    {
        const float Range = 2.2f;
        const float CastSeconds = .65f;
        const float BiteSeconds = 2.4f;
        const float ReelSeconds = 1.05f;

        enum Phase { Ready, Casting, Waiting, Bite, Reeling, Catch }
        static LakeFishing spot;

        LakeWaves lake;
        FreeRoamSession session;
        FreeRoamEconomy economy;
        PlayerCharacterController player;
        PlayerInputHandler input;
        LineRenderer rod, line;
        Transform bobber;
        Material material, floatMaterial;
        Vector3 castPoint;
        Phase phase;
        float started, deadline, nextBind, noticeUntil;
        string notice;

        internal void Configure(LakeWaves waves, GameObject[] fish, AnimationClip[] swim)
        {
            lake = waves;
            fishModels = fish;
            fishAnimations = swim;
            spot = this;
        }

        internal static bool ReservesInteraction(LakeWaves waves, Vector3 position) =>
            spot && spot.isActiveAndEnabled && spot.lake == waves && spot.CanFish() &&
            (spot.phase != Phase.Ready || spot.player.IsGrounded) &&
            (position - spot.transform.position).sqrMagnitude <= Range * Range;

        void Update()
        {
            if (!input && Time.unscaledTime >= nextBind)
            {
                nextBind = Time.unscaledTime + 1f;
                BindPlayer();
            }
            if (phase == Phase.Ready) return;
            if (!CanFish() || !InRange() ||
                Keyboard.current?.escapeKey.wasPressedThisFrame == true ||
                Gamepad.current?.buttonEast.wasPressedThisFrame == true)
            {
                ResetCast();
                return;
            }

            if (Time.time >= deadline)
            {
                switch (phase)
                {
                    case Phase.Casting:
                        Advance(Phase.Waiting, Random.Range(2.6f, 6f));
                        break;
                    case Phase.Waiting:
                        SignalBite();
                        break;
                    case Phase.Bite:
                        Finish("The fish got away.");
                        return;
                    case Phase.Reeling:
                        if (economy.TryKeepLakeCatch())
                        {
                            InterfaceAudio.Play(InterfaceAudio.Cue.Confirm);
                            Advance(Phase.Catch, 2.25f);
                        }
                        else Finish("The fish slipped free.");
                        return;
                    case Phase.Catch:
                        ResetCast();
                        return;
                }
            }

            DrawTackle();
        }

        void BindPlayer()
        {
            session = FindAnyObjectByType<FreeRoamSession>();
            if (!session || session.gameObject.scene != gameObject.scene) return;
            if (!session.TryGetComponent(out economy)) return;
            player = session.Player;
            if (!player || !player.TryGetComponent(out input)) return;
            input.RegisterContextInteraction(this, transform, "Fish at Lake Helix", Range, 25,
                () => CanFish() && (phase != Phase.Ready || player.IsGrounded) &&
                    phase is not (Phase.Reeling or Phase.Catch), Use, requiresFocus: false);
        }

        bool CanFish() => lake && session && session.CanManageSaves && economy && player &&
            player.isActiveAndEnabled && !player.IsSwimming && !player.PickupSeat &&
            Time.timeScale > 0f && !FieldTerminal.CapturesInput && !PhotoMode.CapturesInput &&
            !DialogueCloseUp.IsActive && !LeisureVenue.IsActive && !LakeRaceIntroduction.IsActive &&
            !PlayerCompanionActivities.IsActive &&
            !MarsInvasion.CapturesInput && !MarsInvasion.PreventsRest(transform.position);

        bool InRange() => (player.transform.position - transform.position).sqrMagnitude <= Range * Range;

        void Use()
        {
            if (!CanFish() || !InRange() || (phase == Phase.Ready && !player.IsGrounded)) return;
            if (phase == Phase.Waiting && Time.time >= deadline) SignalBite();
            switch (phase)
            {
                case Phase.Ready:
                    if (!EnsureTackle()) return;
                    notice = null;
                    castPoint = lake.ClampToWater(transform.position + transform.forward * Random.Range(9f, 12f)
                        + transform.right * Random.Range(-1.3f, 1.3f), .89f);
                    rod.enabled = !rodDisplay;
                    if (rodDisplay) rodDisplay.gameObject.SetActive(true);
                    line.enabled = true;
                    bobber.gameObject.SetActive(true);
                    hook.gameObject.SetActive(true);
                    Advance(Phase.Casting, CastSeconds);
                    DrawTackle();
                    break;
                case Phase.Waiting:
                    Finish("Too early. Wait for the float to dip.");
                    break;
                case Phase.Bite:
                    if (Time.time < deadline)
                    {
                        PrepareCatchVisual();
                        Advance(Phase.Reeling, ReelSeconds);
                    }
                    else Finish("The fish got away.");
                    break;
            }
        }

        void SignalBite()
        {
            Advance(Phase.Bite, BiteSeconds);
            InterfaceAudio.Play(InterfaceAudio.Cue.Navigate);
        }

        void Advance(Phase next, float seconds)
        {
            phase = next;
            started = Time.time;
            deadline = started + seconds;
        }

        void Finish(string message)
        {
            ResetCast();
            notice = message;
            noticeUntil = Time.unscaledTime + 3f;
        }

        void ResetCast()
        {
            phase = Phase.Ready;
            if (rod) rod.enabled = false;
            if (rodDisplay) rodDisplay.gameObject.SetActive(false);
            if (line) line.enabled = false;
            if (bobber) bobber.gameObject.SetActive(false);
            if (hook) hook.gameObject.SetActive(false);
            ClearCatchVisual();
        }

        bool EnsureTackle()
        {
            if (bobber) return true;
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (!shader)
            {
                Finish("Fishing tackle is unavailable.");
                return false;
            }

            material = new Material(shader) { name = "Helix fishing tackle", color = Color.white };
            floatMaterial = new Material(shader) { name = "Helix fishing float", color = new Color(1f, .34f, .09f) };
            rod = MakeLine("Rod", 3, .035f, .018f, new Color(.56f, .74f, .78f));
            line = MakeLine("Fishing line", 3, .018f, .009f, new Color(.83f, .94f, 1f));
            var model = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            model.name = "Fishing float";
            model.GetComponent<Collider>().enabled = false;
            Destroy(model.GetComponent<Collider>());
            model.GetComponent<MeshRenderer>().sharedMaterial = floatMaterial;
            bobber = model.transform;
            bobber.SetParent(transform, false);
            bobber.localScale = new Vector3(.095f, .20f, .095f);
            BuildHook();
            BuildRodDisplay();
            return true;
        }

        LineRenderer MakeLine(string label, int points, float start, float end, Color color)
        {
            var handle = new GameObject(label);
            handle.transform.SetParent(transform, false);
            var renderer = handle.AddComponent<LineRenderer>();
            renderer.sharedMaterial = material;
            renderer.positionCount = points;
            renderer.useWorldSpace = true;
            renderer.startWidth = start;
            renderer.endWidth = end;
            renderer.startColor = renderer.endColor = color;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return renderer;
        }

        void DrawTackle()
        {
            Vector3 grip = transform.TransformPoint(new Vector3(.36f, .91f, .25f));
            Vector3 tip = grip + transform.forward * 1.62f + Vector3.up * .74f;
            float elapsed = Time.time - started;
            bool hooked = phase is Phase.Bite or Phase.Reeling or Phase.Catch;
            if (hooked) tip.y -= .21f + .08f * Mathf.Sin(elapsed * 17f);
            if (rodDisplay) tip = PoseRodDisplay(grip, tip, elapsed);
            else
            {
                rod.SetPosition(0, grip);
                rod.SetPosition(1, Vector3.Lerp(grip, tip, .60f) + Vector3.up * .10f);
                rod.SetPosition(2, tip);
            }

            Vector3 water = castPoint;
            water.y = lake.HeightAt(water) + .09f;
            Vector3 target = water;
            if (phase == Phase.Casting)
            {
                float progress = Mathf.Clamp01(elapsed / CastSeconds);
                target = Vector3.Lerp(tip, water, progress) + Vector3.up * (1.7f * Mathf.Sin(progress * Mathf.PI));
            }
            else if (phase == Phase.Bite)
            {
                target.y -= .14f + .09f * Mathf.Sin(elapsed * 19f);
            }
            else if (phase is Phase.Reeling or Phase.Catch)
            {
                Vector3 landing = grip + transform.forward * .76f + Vector3.up * .15f;
                float progress = phase == Phase.Catch ? 1f : Mathf.SmoothStep(0f, 1f, elapsed / ReelSeconds);
                target = Vector3.Lerp(water, landing, progress);
            }

            bobber.position = target;
            hook.SetPositionAndRotation(target - Vector3.up * .16f,
                transform.rotation * Quaternion.Euler(0f, 17f * Mathf.Sin(Time.time * 4f), 0f));
            PoseCatchVisual(elapsed);
            line.SetPosition(0, tip);
            line.SetPosition(1, Vector3.Lerp(tip, target, .54f) - Vector3.up * (hooked ? .035f : .23f));
            line.SetPosition(2, target);
        }

        void OnDisable()
        {
            ResetCast();
            notice = null;
        }

        void OnDestroy()
        {
            if (material) Destroy(material);
            if (floatMaterial) Destroy(floatMaterial);
            ReleaseTackle();
        }

        void OnGUI()
        {
            if (!input || !CanFish() || !InRange()) return;
            string key = input.BindingName(UnifiedControl.Interact, input.UsesGamepad);
            string caption = phase switch
            {
                Phase.Casting => "Casting…",
                Phase.Waiting => "Watch the float. Wait for a bite.",
                Phase.Bite => $"{key} · Hook the fish!",
                Phase.Reeling => "Reeling in…",
                Phase.Catch => "Caught a Lake Helix fish · Added to inventory",
                _ when Time.unscaledTime < noticeUntil => notice,
                _ when input.OwnsContextInteraction(this) => $"{key} · Cast line",
                _ => null
            };
            if (!string.IsNullOrEmpty(caption)) ReadableGameText.DrawNotice(caption, .79f);
        }
    }
}
