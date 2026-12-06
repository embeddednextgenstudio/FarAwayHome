using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace FarAwayHome.Gameplay
{
    internal sealed class LakeFishing : MonoBehaviour
    {
        const float Range = 2.2f;
        const float CastSeconds = .65f;
        const float BiteSeconds = 1.8f;
        const float ReelSeconds = 1.05f;

        enum Phase { Ready, Casting, Waiting, Bite, Reeling }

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

        internal void Configure(LakeWaves waves) => lake = waves;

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
                        Advance(Phase.Bite, BiteSeconds);
                        InterfaceAudio.Play(InterfaceAudio.Cue.Navigate);
                        break;
                    case Phase.Bite:
                        Finish("The fish got away.");
                        return;
                    case Phase.Reeling:
                        if (economy.TryKeepLakeCatch())
                        {
                            InterfaceAudio.Play(InterfaceAudio.Cue.Confirm);
                            Finish("Caught a Lake Helix fish · Added to inventory");
                        }
                        else Finish("The fish slipped free.");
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
                () => CanFish() && phase != Phase.Reeling, Use, requiresFocus: false);
        }

        bool CanFish() => lake && session && session.CanManageSaves && economy && player &&
            player.isActiveAndEnabled && player.IsGrounded && !player.IsSwimming && !player.PickupSeat &&
            Time.timeScale > 0f && !FieldTerminal.CapturesInput && !PhotoMode.CapturesInput &&
            !DialogueCloseUp.IsActive && !LeisureVenue.IsActive && !PlayerCompanionActivities.IsActive &&
            !MarsInvasion.CapturesInput && !MarsInvasion.PreventsRest(transform.position);

        bool InRange() => (player.transform.position - transform.position).sqrMagnitude <= Range * Range;

        void Use()
        {
            if (!CanFish() || !InRange()) return;
            switch (phase)
            {
                case Phase.Ready:
                    if (!EnsureTackle()) return;
                    notice = null;
                    castPoint = lake.ClampToWater(transform.position + transform.forward * Random.Range(9f, 12f)
                        + transform.right * Random.Range(-1.3f, 1.3f), .89f);
                    rod.enabled = line.enabled = true;
                    bobber.gameObject.SetActive(true);
                    Advance(Phase.Casting, CastSeconds);
                    DrawTackle();
                    break;
                case Phase.Waiting:
                    Finish("Too early. Wait for the float to dip.");
                    break;
                case Phase.Bite:
                    if (Time.time < deadline) Advance(Phase.Reeling, ReelSeconds);
                    else Finish("The fish got away.");
                    break;
            }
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
            if (line) line.enabled = false;
            if (bobber) bobber.gameObject.SetActive(false);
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
            bobber.localScale = new Vector3(.14f, .24f, .14f);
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
            bool hooked = phase is Phase.Bite or Phase.Reeling;
            if (hooked) tip.y -= .21f + .08f * Mathf.Sin(elapsed * 17f);
            rod.SetPosition(0, grip);
            rod.SetPosition(1, Vector3.Lerp(grip, tip, .60f) + Vector3.up * .10f);
            rod.SetPosition(2, tip);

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
            else if (phase == Phase.Reeling)
            {
                target = Vector3.Lerp(water, grip, Mathf.SmoothStep(0f, 1f, elapsed / ReelSeconds));
            }

            bobber.position = target;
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
                _ when Time.unscaledTime < noticeUntil => notice,
                _ when input.OwnsContextInteraction(this) => $"{key} · Cast line",
                _ => null
            };
            if (!string.IsNullOrEmpty(caption)) ReadableGameText.DrawNotice(caption, .79f);
        }
    }
}
