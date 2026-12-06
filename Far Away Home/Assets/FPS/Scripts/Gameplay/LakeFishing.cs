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
        const float FightLimit = 32f;

        enum Phase { Ready, Aiming, Casting, Waiting, Bite, Reeling, Landing, Catch }
        static readonly System.Collections.Generic.List<LakeFishing> Spots = new();
        static LakeFishing activeSpot;
        int fishingZone, lure, species;
        LakeJetSki fishingBoat;
        float weight, reelProgress, tension, runPhase, castStrength;
        bool journal;
        bool fishRunning;
        static readonly string[] Lures = { "All-purpose spinner", "Shallow fly", "Deep-water jig" };

        LakeWaves lake;
        FreeRoamSession session;
        FreeRoamEconomy economy;
        PlayerCharacterController player;
        PlayerInputHandler input;
        LineRenderer rod, line, ripple;
        float splashAt = float.NegativeInfinity;
        Vector3 splashPoint;
        Transform bobber;
        Material material, floatMaterial;
        Vector3 castPoint;
        Phase phase;
        float started, deadline, nextBind, noticeUntil;
        string notice;

        internal void Configure(LakeWaves waves, GameObject[] fish, AnimationClip[] swim, int zone = 0)
        {
            lake = waves;
            fishModels = fish;
            fishAnimations = swim;
            fishingZone = zone;
            if (!Spots.Contains(this)) Spots.Add(this);
        }

        internal void ConfigureBoat(LakeJetSki boat) => fishingBoat = boat;
        internal void UseFromBoat() => Use();

        internal static bool ReservesInteraction(LakeWaves waves, Vector3 position)
        {
            foreach (var spot in Spots)
                if (spot && !spot.fishingBoat && spot.isActiveAndEnabled && spot.lake == waves && spot.CanFish() &&
                    (spot.phase != Phase.Ready || spot.player.IsGrounded) &&
                    (position - spot.transform.position).sqrMagnitude <= Range * Range)
                    return true;
            return false;
        }

        void Update()
        {
            if ((!input || (!fishingBoat && !input.isActiveAndEnabled)) && Time.unscaledTime >= nextBind)
            {
                nextBind = Time.unscaledTime + 1f;
                BindPlayer();
            }

            if (Time.timeScale <= 0f) return;
            bool available = CanFish();
            if (!available || !InRange())
            {
                if (available && phase == Phase.Catch) ResolveCatch(FishingDisposition.Release);
                else if (phase != Phase.Ready) ResetCast();
                journal = false;
                return;
            }

            if (phase == Phase.Ready)
            {
                if (!HasFishingFocus()) { journal = false; return; }
                if (Keyboard.current?.jKey.wasPressedThisFrame == true || Gamepad.current?.dpad.left.wasPressedThisFrame == true)
                    journal = !journal;
                if (input.Pressed(UnifiedControl.Gadget)) lure = (lure + 1) % Lures.Length;
                return;
            }

            bool cancel = Keyboard.current?.escapeKey.wasPressedThisFrame == true ||
                Gamepad.current?.buttonEast.wasPressedThisFrame == true;
            if (phase == Phase.Catch && cancel) { ResolveCatch(FishingDisposition.Release); return; }
            if (cancel) { ResetCast(); return; }

            if (phase == Phase.Aiming && (!input.Held(UnifiedControl.Interact) || Time.time >= deadline))
                CastLine();

            if (phase == Phase.Reeling)
            {
                TickFight();
                if (phase == Phase.Ready) return;
            }

            if (Time.time >= deadline)
            {
                switch (phase)
                {
                    case Phase.Casting:
                        Splash();
                        Advance(Phase.Waiting, Random.Range(2.4f, 6.4f));
                        break;
                    case Phase.Waiting:
                        SignalBite();
                        break;
                    case Phase.Bite:
                        Finish("The fish got away.");
                        return;
                    case Phase.Landing:
                        Advance(Phase.Catch, float.PositiveInfinity);
                        InterfaceAudio.Play(InterfaceAudio.Cue.Confirm);
                        break;
                }
            }

            if (phase == Phase.Catch && input.Pressed(UnifiedControl.Gadget))
            {
                ResolveCatch(FishingDisposition.Sell);
                return;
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
            if (fishingBoat) return;
            input.RegisterContextInteraction(this, transform, "Fish at Lake Helix", Range, 25,
                () => CanFish() && (phase != Phase.Ready || player.IsGrounded) &&
                    phase is Phase.Ready or Phase.Waiting or Phase.Bite or Phase.Catch, Use, requiresFocus: false, useOnPress: true);
        }

        bool CanFish() => lake && session && session.CanManageSaves && economy && player &&
            (activeSpot == null || activeSpot == this) && (fishingBoat ? fishingBoat.FishingMode :
                player.isActiveAndEnabled && !player.IsSwimming && !player.PickupSeat) &&
            Time.timeScale > 0f && !FieldTerminal.CapturesInput && !PhotoMode.CapturesInput &&
            !DialogueCloseUp.IsActive && !LeisureVenue.IsActive && !LakeRaceIntroduction.IsActive &&
            !PlayerCompanionActivities.IsActive &&
            !MarsInvasion.CapturesInput && !MarsInvasion.PreventsRest(transform.position);

        bool InRange() => fishingBoat ? fishingBoat.FishingMode :
            (player.transform.position - transform.position).sqrMagnitude <= Range * Range;
        bool HasFishingFocus() => fishingBoat ? fishingBoat.FishingMode : input.OwnsContextInteraction(this);

        void Use()
        {
            if (!CanFish() || !InRange() || (phase == Phase.Ready && !fishingBoat && !player.IsGrounded)) return;
            if (phase == Phase.Waiting && Time.time >= deadline) SignalBite();
            switch (phase)
            {
                case Phase.Ready:
                    if (!EnsureTackle()) return;
                    activeSpot = this;
                    journal = false;
                    notice = null;
                    reelProgress = tension = castStrength = 0f;
                    rod.enabled = !rodDisplay;
                    if (rodDisplay) rodDisplay.gameObject.SetActive(true);
                    line.enabled = true;
                    bobber.gameObject.SetActive(true);
                    hook.gameObject.SetActive(true);
                    Advance(Phase.Aiming, 1.35f);
                    DrawTackle();
                    break;
                case Phase.Waiting:
                    Finish("Too early. Wait for the float to dip.");
                    break;
                case Phase.Bite:
                    if (Time.time >= deadline) { Finish("The fish got away."); break; }
                    PrepareCatchVisual();
                    tension = .32f;
                    runPhase = Random.Range(0f, 6.28f);
                    Advance(Phase.Reeling, FightLimit);
                    break;
                case Phase.Catch:
                    ResolveCatch(FishingDisposition.Keep);
                    break;
            }
        }

        void CastLine()
        {
            castStrength = Mathf.Clamp01((Time.time - started) / 1.35f);
            var camera = fishingBoat ? fishingBoat.ChaseCamera : player.PlayerCamera;
            Vector3 view = camera ? Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up) : transform.forward;
            var direction = view.sqrMagnitude > .01f
                ? Vector3.RotateTowards(transform.forward, view.normalized, .64f, 0f) : transform.forward;
            castPoint = lake.ClampToWater(transform.position + direction * Mathf.Lerp(7f, 23f, castStrength), .94f);
            PickCatch();
            Advance(Phase.Casting, CastSeconds);
        }

        void PickCatch()
        {
            float roll = Random.value;
            float deep = Mathf.Clamp01(castStrength + fishingZone * .13f + (lure == 2 ? .18f : 0f) - (lure == 1 ? .17f : 0f));
            species = roll < (.035f + deep * .07f) ? 3 :
                roll < (.18f + deep * .28f) ? 2 : roll < (.53f + deep * .15f) ? 1 : 0;
            var fish = HelixCatch.Species[species];
            weight = Mathf.Round(Random.Range(fish.MinKg, fish.MaxKg) * 100f) * .01f;
        }

        void TickFight()
        {
            float elapsed = Time.time - started;
            var fish = HelixCatch.Species[species];
            fishRunning = Mathf.Sin(elapsed * fish.RunSpeed + runPhase) > .27f;
            bool reeling = input.Held(UnifiedControl.Interact);
            float dt = Time.deltaTime;
            tension = Mathf.Clamp01(tension + dt * (reeling
                ? fishRunning ? .30f + species * .026f : .155f
                : fishRunning ? -.37f : -.21f));
            reelProgress = Mathf.Clamp01(reelProgress + dt * (reeling
                ? (fishRunning ? .08f : .21f) / fish.Strength
                : fishRunning ? -.027f : 0f));

            if (tension >= 1f) { Finish("The line snapped. Ease off when the fish runs."); return; }
            if (Time.time >= deadline) { Finish("The fish threw the hook."); return; }
            if (reelProgress >= 1f) Advance(Phase.Landing, ReelSeconds);
        }

        void ResolveCatch(FishingDisposition disposition)
        {
            if (!economy.RecordHelixCatch(species, weight, disposition, out int credits, out bool prize))
            {
                Finish("Catch could not be recorded.");
                return;
            }

            string outcome = disposition switch
            {
                FishingDisposition.Keep => "Added to inventory",
                FishingDisposition.Sell => $"Sold for {credits - (prize ? HelixCatch.DerbyReward : 0)} credits",
                _ => "Released"
            };
            Finish(outcome + (prize ? $" · Daily derby won (+{HelixCatch.DerbyReward} credits)" : ""));
        }

        void SignalBite()
        {
            Splash();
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

        internal void ResetCast()
        {
            phase = Phase.Ready;
            if (activeSpot == this) activeSpot = null;
            if (rod) rod.enabled = false;
            if (rodDisplay) rodDisplay.gameObject.SetActive(false);
            if (line) line.enabled = false;
            if (ripple) ripple.enabled = false;
            splashAt = float.NegativeInfinity;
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
            ripple = MakeLine("Float splash ring", 24, .025f, .025f, Color.white);
            ripple.loop = true;
            ripple.enabled = false;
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

        void Splash()
        {
            splashAt = Time.time;
            splashPoint = castPoint;
        }

        void DrawRipple()
        {
            float age = (Time.time - splashAt) / .86f;
            ripple.enabled = age < 1f;
            if (!ripple.enabled) return;
            var shade = new Color(.82f, .95f, 1f, 1f - age);
            ripple.startColor = ripple.endColor = shade;
            float radius = Mathf.Lerp(.14f, 1.15f, age);
            for (int i = 0; i < ripple.positionCount; i++)
            {
                float angle = 2f * Mathf.PI * i / ripple.positionCount;
                Vector3 p = splashPoint + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
                p.y = lake.HeightAt(p) + .043f;
                ripple.SetPosition(i, p);
            }
        }

        void DrawTackle()
        {
            DrawRipple();
            Vector3 grip = transform.TransformPoint(new Vector3(.36f, .91f, .25f));
            Vector3 tip = grip + transform.forward * 1.62f + Vector3.up * .74f;
            float elapsed = Time.time - started;
            bool hooked = phase is Phase.Bite or Phase.Reeling or Phase.Landing or Phase.Catch;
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
            if (phase == Phase.Aiming) target = tip - Vector3.up * .32f;
            else if (phase == Phase.Casting)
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
                target = lake.ClampToWater(Vector3.Lerp(water, transform.position + transform.forward * 3f, reelProgress)
                    + transform.right * (fishRunning ? 1.25f : .3f) * Mathf.Sin(elapsed * 3.2f));
                target.y = lake.HeightAt(target) + .05f;
            }
            else if (phase is Phase.Landing or Phase.Catch)
            {
                Vector3 nearWater = lake.ClampToWater(transform.position + transform.forward * 3f);
                nearWater.y = lake.HeightAt(nearWater);
                Vector3 landing = grip + transform.forward * .76f + Vector3.up * .15f;
                float progress = phase == Phase.Catch ? 1f : Mathf.SmoothStep(0f, 1f, elapsed / ReelSeconds);
                target = Vector3.Lerp(nearWater, landing, progress);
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
            Spots.Remove(this);
            if (material) Destroy(material);
            if (floatMaterial) Destroy(floatMaterial);
            ReleaseTackle();
        }

        void OnGUI()
        {
            if (!input || !CanFish() || !InRange() || Event.current.type != EventType.Repaint) return;
            string key = input.BindingName(UnifiedControl.Interact, input.UsesGamepad);
            string gadget = input.BindingName(UnifiedControl.Gadget, input.UsesGamepad);
            string cancel = input.UsesGamepad ? "B / Circle" : "Esc";
            if (phase == Phase.Ready && journal && HasFishingFocus())
            {
                DrawFishingJournal();
                return;
            }

            string caption = phase switch
            {
                Phase.Aiming => $"{key} · Release to cast",
                Phase.Casting => "Casting…",
                Phase.Waiting => "Watch the float",
                Phase.Bite => $"{key} · Set the hook!",
                Phase.Reeling => fishRunning ? "Fish running · Ease off" : $"Hold {key} to reel",
                Phase.Landing => "Landing the catch…",
                Phase.Catch => $"{HelixCatch.Species[species].Name} · {weight:0.00} kg\n" +
                    $"{key} Keep  ·  {gadget} Sell ({HelixCatch.SaleValue(species, weight)} cr)  ·  {cancel} Release",
                _ when Time.unscaledTime < noticeUntil => notice,
                _ when HasFishingFocus() => $"Hold {key} to cast · {gadget} {Lures[lure]} · " +
                    (input.UsesGamepad ? "D-pad ← Journal" : "J Journal"),
                _ => null
            };
            if (!string.IsNullOrEmpty(caption)) ReadableGameText.DrawNotice(caption, .79f);
            if (phase == Phase.Aiming) FishingBar("Cast power", Mathf.Clamp01((Time.time - started) / 1.35f), .71f, Color.cyan);
            if (phase == Phase.Reeling)
            {
                FishingBar("Line tension", tension, .66f, tension > .76f ? new Color(1f, .29f, .22f) : Color.yellow);
                FishingBar("Reel progress", reelProgress, .72f, Color.cyan);
            }
        }

        void DrawFishingJournal()
        {
            var progress = economy.HelixFishing;
            int day = economy.HarvestDay;
            int today = progress.derbyDay == day ? progress.derbyCatches : 0;
            string text = $"LAKE HELIX FISHING JOURNAL\n{progress.total} landed · {progress.released} released\n" +
                $"Daily derby · {Mathf.Min(today, HelixCatch.DerbyTarget)}/{HelixCatch.DerbyTarget} catches · {HelixCatch.DerbyReward} credits";
            foreach (var fish in HelixCatch.Species)
            {
                var record = progress.Find(fish.Id);
                text += record == null ? $"\n{fish.Name} · Undiscovered" : $"\n{fish.Name} · {record.caught} caught · Best {record.bestKg:0.00} kg";
            }
            ReadableGameText.DrawNotice(text, .31f);
        }

        static void FishingBar(string label, float value, float y, Color fill)
        {
            float width = Mathf.Min(Screen.width * .42f, 330f);
            var rect = new Rect((Screen.width - width) * .5f, Screen.height * y, width, 18f);
            var color = GUI.color;
            GUI.color = new Color(.02f, .06f, .08f, .9f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = fill;
            GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width * value, rect.height), Texture2D.whiteTexture);
            GUI.color = color;
            GUI.Label(new Rect(rect.x + 6f, rect.y - 1f, rect.width, 22f), label);
        }
    }
}
