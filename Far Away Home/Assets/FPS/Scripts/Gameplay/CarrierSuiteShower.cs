using UMA.CharacterSystem;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace FarAwayHome.Gameplay
{
    internal sealed class CarrierSuiteShower : MonoBehaviour
    {
        const float WaterStarts = .65f;
        const float WaterStops = 7.5f;
        const float Duration = 11f;
        readonly System.Collections.Generic.Queue<MainHubFemaleSoldierCompanion> waiting = new();
        static CarrierSuiteShower active;
        internal static bool CapturesInput => active;
        internal bool IsUsingStall(CompanionBedSleep profile) => guest && guest.gameObject == profile.gameObject;
        CarrierPrivateSuite suite;
        PlayerCharacterController traveler;
        HomeCompanionShower shower;
        Transform subject;
        MainHubFemaleSoldierCompanion guest;
        Vector3 guestPosition;
        Quaternion guestRotation;
        System.Action restoreClothes;
        bool waterStarted, waterStopped;
        bool guestWasEnabled;
        AudioSource roomTone;
        Camera view;
        GameObject hub, weaponView;
        bool hubWasActive, weaponsWereActive;
        Vector3 cameraPosition;
        Quaternion cameraRotation;
        float fov, nearClip, started;
        ParticleSystem steam, condensation;
        Material mistMaterial;
        Texture2D mistTexture;
        Light backlight;

        internal void Install(CarrierPrivateSuite room, PlayerCharacterController player, HomeCompanionShower stall)
        {
            suite = room;
            traveler = player;
            shower = stall;
            var lamp = new GameObject("Cool shower backlight").AddComponent<Light>();
            lamp.transform.SetParent(transform, false);
            lamp.transform.localPosition = new Vector3(.35f, 1.97f, -.68f);
            lamp.type = LightType.Point;
            lamp.range = 2.5f;
            lamp.color = new Color(.40f, .78f, .92f);
            lamp.intensity = 4.1f;
            lamp.enabled = false;
            backlight = lamp;
            BuildSteam();
            BuildSound();
        }

        bool CanStart()
        {
            if (active || guest || !suite || !suite.IsHosting || !traveler || !traveler.PlayerCamera ||
                !traveler.PlayerCamera.isActiveAndEnabled || Time.timeScale <= 0f ||
                CarrierSuiteAccess.CapturesInput || CarrierSuiteConversation.CapturesInput) return false;
            Vector3 local = transform.InverseTransformPoint(traveler.transform.position);
            if (Mathf.Abs(local.x) > 1.22f || local.z < .88f || local.z > 2.4f || Mathf.Abs(local.y) > 1f)
                return false;
            var input = traveler.GetComponent<PlayerInputHandler>();
            return input && input.CanProcessInput() && !input.ActivityCapturesInput;
        }

        void Update()
        {
            var keys = Keyboard.current;
            var pad = Gamepad.current;
            if (guest)
            {
                if (!suite.IsHosting || traveler.IsDead || RoseyKissCutscene.IsActive)
                {
                    waiting.Clear();
                    FinishGuest();
                }
                else if (Time.time >= started + Duration)
                {
                    FinishGuest();
                    NextGuest();
                }
                return;
            }
            if (active == this)
            {
                if (!suite.IsHosting || !subject || !view || traveler.IsDead ||
                    keys?.escapeKey.wasPressedThisFrame == true || pad?.buttonEast.wasPressedThisFrame == true)
                    End(false);
                else if (Time.unscaledTime >= started + Duration) End();
                return;
            }
            if (CanStart() && (keys?.eKey.wasPressedThisFrame == true || pad?.buttonWest.wasPressedThisFrame == true))
                Begin();
        }

        void Begin()
        {
            if (!shower.StandingPoint) return;
            Quaternion facing = Quaternion.LookRotation(transform.forward, transform.up);
            var prefab = CarrierSuiteConversation.ResolveMaximusAvatar(traveler);
            if (!prefab) return;
            subject = CarrierSuiteConversation.StageMaximus(prefab, transform, shower.StandingPoint.position,
                facing, "Maximus · carrier shower", StripMaximusWardrobe);

            view = traveler.PlayerCamera;
            cameraPosition = view.transform.localPosition;
            cameraRotation = view.transform.localRotation;
            fov = view.fieldOfView;
            nearClip = view.nearClipPlane;
            view.nearClipPlane = .035f;
            traveler.CharacterVelocity = Vector3.zero;
            hub = GameObject.Find("GameHUD");
            hubWasActive = hub && hub.activeSelf;
            if (hubWasActive) hub.SetActive(false);
            var guns = traveler.GetComponent<PlayerWeaponsManager>();
            weaponView = guns && guns.WeaponCamera ? guns.WeaponCamera.gameObject : null;
            weaponsWereActive = weaponView && weaponView.activeSelf;
            if (weaponsWereActive) weaponView.SetActive(false);

            active = this;
            started = Time.unscaledTime;
            backlight.enabled = true;
            waterStarted = waterStopped = false;
            roomTone.Play();
        }

        void LateUpdate()
        {
            if (active != this || !view || !subject) return;
            float age = Time.unscaledTime - started;
            if (!waterStarted && age >= WaterStarts)
            {
                waterStarted = true;
                shower.RunWater(null, false);
                if (steam) steam.Play();
                if (condensation) condensation.Play();
            }
            if (!waterStopped && age >= WaterStops)
            {
                waterStopped = true;
                shower.StopWater(false);
                if (steam) steam.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                if (condensation) condensation.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(age / Duration));
            subject.position = shower.StandingPoint.position + transform.up * (.08f + .012f * Mathf.Sin(age * 1.4f));
            var animator = subject.GetComponentInChildren<Animator>();
            var head = animator && animator.avatar && animator.avatar.isHuman && animator.avatar.isValid
                ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
            float eyeHeight = head ? transform.InverseTransformPoint(head.position).y + .09f : 1.76f;
            Vector3 camera = new(Mathf.Lerp(.30f, .05f, t), eyeHeight, Mathf.Lerp(1.95f, 1.22f, t));
            Vector3 target = new(0f, eyeHeight - .025f, .22f);
            view.fieldOfView = Mathf.Lerp(27f, 30f, t);
            view.transform.SetPositionAndRotation(transform.TransformPoint(camera),
                Quaternion.LookRotation(transform.TransformVector(target - camera), transform.up));
        }

        void NextGuest()
        {
            while (waiting.Count > 0)
            {
                var ally = waiting.Dequeue();
                if (!ally || !ally.TryGetComponent<CompanionBedSleep>(out var profile) ||
                    !profile.isActiveAndEnabled || profile.IsSeparated || profile.VehicleSeated ||
                    profile.IsResting || !suite.Access.IsInside(ally.transform.position) ||
                    !ally.TryGetComponent<Unity.FPS.Game.Health>(out var health) || health.CurrentHealth <= 0f ||
                    !shower.Reserve(profile)) continue;
                if (suite.Leisure) suite.Leisure.PrepareSuiteArrival(ally);
                guest = ally;
                guestWasEnabled = ally.enabled;
                ally.enabled = false;
                guestPosition = ally.transform.position;
                guestRotation = ally.transform.rotation;
                var wardrobe = ally.GetComponent<HomeUmaCompanion>();
                restoreClothes = wardrobe ? wardrobe.BeginCarrierShower() : profile.BeginCarrierShowerOutfit();
                ally.ArriveWithPlayer(shower.StandingPoint.position, transform.rotation);
                shower.RunWater(ally.GetComponent<Animator>());
                started = Time.time;
                return;
            }
        }

        void FinishGuest()
        {
            if (!guest) return;
            if (shower) shower.Release(guest.GetComponent<CompanionBedSleep>());
            restoreClothes?.Invoke();
            restoreClothes = null;
            guest.ArriveWithPlayer(guestPosition, guestRotation);
            guest.enabled = guestWasEnabled;
            guest = null;
        }

        void End(bool continueWithCrew = true)
        {
            if (active != this) return;
            active = null;
            if (shower) shower.StopWater(false);
            if (steam) steam.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (condensation) condensation.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (backlight) backlight.enabled = false;
            if (roomTone) roomTone.Stop();
            if (subject)
            {
                subject.gameObject.SetActive(false);
                Destroy(subject.gameObject);
            }
            subject = null;
            if (view)
            {
                view.transform.SetLocalPositionAndRotation(cameraPosition, cameraRotation);
                view.fieldOfView = fov;
                view.nearClipPlane = nearClip;
            }
            if (hub && hubWasActive) hub.SetActive(true);
            if (weaponView && weaponsWereActive) weaponView.SetActive(true);
            view = null;
            if (!continueWithCrew || !suite.IsHosting || traveler.IsDead) return;
            var selected = CompanionBedSleep.CommandOwner;
            if (selected && suite.Access.IsInside(selected.transform.position) &&
                selected.TryGetComponent<MainHubFemaleSoldierCompanion>(out var primary))
                waiting.Enqueue(primary);
            foreach (var profile in CompanionBedSleep.ActiveResidents)
                if (profile && profile != selected && suite.Access.IsInside(profile.transform.position) &&
                    profile.TryGetComponent<MainHubFemaleSoldierCompanion>(out var ally))
                    waiting.Enqueue(ally);
            NextGuest();
        }

        static void StripMaximusWardrobe(GameObject actor)
        {
            var avatar = actor.GetComponentInChildren<DynamicCharacterAvatar>(true);
            if (!avatar) return;
            avatar.preloadWardrobeRecipes.loadDefaultRecipes = false;
            avatar.preloadWardrobeRecipes.recipes.RemoveAll(recipe =>
                !recipe._recipeName.Contains("Hair_", System.StringComparison.OrdinalIgnoreCase) &&
                !recipe._recipeName.StartsWith("Beard_", System.StringComparison.OrdinalIgnoreCase));
        }

        void BuildSound()
        {
            roomTone = gameObject.AddComponent<AudioSource>();
            roomTone.playOnAwake = false;
            roomTone.loop = true;
            roomTone.volume = .35f;
            roomTone.clip = MakeSound("Shower ventilation", 2f, time =>
                .085f * Mathf.Sin(time * 2f * Mathf.PI * 59f) +
                .029f * Mathf.Sin(time * 2f * Mathf.PI * 118f));
        }

        static AudioClip MakeSound(string name, float duration, System.Func<float, float> sample)
        {
            const int rate = 24000;
            var samples = new float[Mathf.RoundToInt(duration * rate)];
            for (int i = 0; i < samples.Length; i++) samples[i] = sample((float)i / rate);
            var clip = AudioClip.Create(name, samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        void BuildSteam()
        {
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (!shader) return;
            mistTexture = new Texture2D(32, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color[32 * 32];
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 32; x++)
                {
                    float radius = new Vector2((x - 15.5f) / 15.5f, (y - 15.5f) / 15.5f).magnitude;
                    pixels[y * 32 + x] = new Color(1f, 1f, 1f, Mathf.Pow(Mathf.Max(0f, 1f - radius), 1.7f));
                }
            mistTexture.SetPixels(pixels);
            mistTexture.Apply(false, true);

            mistMaterial = new Material(shader) { name = "Carrier shower vapor" };
            mistMaterial.SetTexture("_BaseMap", mistTexture);
            mistMaterial.SetFloat("_Surface", 1f);
            mistMaterial.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mistMaterial.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            mistMaterial.SetFloat("_ZWrite", 0f);
            mistMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mistMaterial.renderQueue = (int)RenderQueue.Transparent + 10;

            var source = new GameObject("Rising shower vapor");
            source.SetActive(false);
            source.transform.SetParent(transform, false);
            source.transform.SetLocalPositionAndRotation(new Vector3(0f, .73f, .28f), Quaternion.Euler(-90f, 0f, 0f));
            steam = source.AddComponent<ParticleSystem>();
            var main = steam.main;
            main.playOnAwake = false;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.1f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(.17f, .43f);
            main.startSize = new ParticleSystem.MinMaxCurve(.42f, .88f);
            main.startColor = new Color(.62f, .77f, .82f, .30f);
            main.maxParticles = 100;
            var emission = steam.emission;
            emission.rateOverTime = 39f;
            var shape = steam.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 22f;
            shape.radius = .48f;
            var lifetime = steam.colorOverLifetime;
            lifetime.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, .2f), new GradientAlphaKey(0f, 1f) });
            lifetime.color = fade;
            source.GetComponent<ParticleSystemRenderer>().sharedMaterial = mistMaterial;
            source.SetActive(true);

            var glass = new GameObject("Shower glass condensation");
            glass.SetActive(false);
            glass.transform.SetParent(transform, false);
            glass.transform.SetLocalPositionAndRotation(new Vector3(0f, 1.97f, .878f), Quaternion.Euler(90f, 0f, 0f));
            condensation = glass.AddComponent<ParticleSystem>();
            var drops = condensation.main;
            drops.playOnAwake = false;
            drops.loop = true;
            drops.startLifetime = new ParticleSystem.MinMaxCurve(1.7f, 3f);
            drops.startSpeed = new ParticleSystem.MinMaxCurve(.09f, .22f);
            drops.startSize = new ParticleSystem.MinMaxCurve(.018f, .04f);
            drops.startColor = new Color(.73f, .88f, .96f, .6f);
            var dropEmission = condensation.emission;
            dropEmission.rateOverTime = 27f;
            var dropShape = condensation.shape;
            dropShape.shapeType = ParticleSystemShapeType.Box;
            dropShape.scale = new Vector3(1.47f, .004f, .25f);
            var dropRenderer = glass.GetComponent<ParticleSystemRenderer>();
            dropRenderer.sharedMaterial = mistMaterial;
            dropRenderer.renderMode = ParticleSystemRenderMode.Stretch;
            dropRenderer.lengthScale = 3.2f;
            dropRenderer.velocityScale = .4f;
            glass.SetActive(true);
        }

        void OnDisable()
        {
            waiting.Clear();
            FinishGuest();
            End(false);
        }

        void OnDestroy()
        {
            if (roomTone && roomTone.clip) Destroy(roomTone.clip);
            if (mistMaterial) Destroy(mistMaterial);
            if (mistTexture) Destroy(mistTexture);
        }

        void OnGUI()
        {
            if (active != this)
            {
                if (CanStart()) ReadableGameText.DrawNotice("E / X  ·  Take a shower", .78f);
                return;
            }
            float width = Screen.width, height = Screen.height;
            Color before = GUI.color;
            GUI.color = Color.black;
            GUI.DrawTexture(new Rect(0, 0, width, height * .11f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(0, height * .89f, width, height * .11f), Texture2D.whiteTexture);
            GUI.color = before;
        }
    }
}
