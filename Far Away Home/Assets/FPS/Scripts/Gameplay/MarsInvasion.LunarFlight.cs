using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Unity.FPS.Gameplay;

namespace FarAwayHome.Gameplay
{
    internal sealed partial class MarsInvasion
    {
        enum LunarPhase { None, OrbitApproach, FinalApproach, EarthFreeFlight, Landed, OnFoot, Launch }

        static readonly Vector3 LunarSite = new(0f, 6000f, -12000f);
        static readonly Vector3 LunarTouchdown = LunarSite + new Vector3(0f, 2.8f, 105f);
        const float LunarFadeSeconds = 1.65f;
        const float LunarLandingSeconds = 8f;

        static int lunarSceneSequence;
        Scene lunarScene;
        GameObject lunarRoot;
        Material lunarRock, lunarMetal, lunarBeacon;
        Coroutine lunarBuild;
        LunarPhase lunarPhase;
        float lunarElapsed;
        bool lunarReady, landingBuildError;
        float landingBuildStartedAt;
        PlanetaryNavigation.Arrival landingBody;
        PlanetaryNavigation.Arrival ReadyLanding => lunarReady ? landingBody : PlanetaryNavigation.Arrival.None;
        bool LandingOnEarth => landingBody == PlanetaryNavigation.Arrival.Earth;
        string LandingLabel => LandingOnEarth ? "EARTH · MERIDIAN LANDING DISTRICT" : "LUNAR CRATER OUTPOST";
        Color landingOrbitSky;
        CameraClearFlags earthWalkOldClear;
        Color earthWalkOldColor;
        int earthWalkOldMask;
        bool earthWalkViewChanged;
        BoxCollider earthLandingDeck;
        Vector3 earthDisembarkPoint, earthLastGrounded, resolvedTouchdown;
        BoxCollider earthJetCollision;

        void EnableEarthJetCollision()
        {
            if (!earthJetCollision && TryGetModelBounds(freeJet, out var hull))
            {
                var physicalJet = new GameObject("Earth parked jet collision");
                physicalJet.transform.SetParent(freeJet, false);
                earthJetCollision = physicalJet.AddComponent<BoxCollider>();
                earthJetCollision.center = hull.center;
                earthJetCollision.size = hull.size * .92f;
            }
            if (earthJetCollision) earthJetCollision.enabled = true;
        }

        bool NearEarthJet()
        {
            if (!freeJet || !player) return false;
            Vector3 position = player.transform.position + Vector3.up;
            Vector3 nearest = earthJetCollision ? earthJetCollision.ClosestPoint(position) : freeJet.position;
            return (position - nearest).sqrMagnitude <= 25f;
        }

        bool TryRecallEarthJet()
        {
            if (!LandingOnEarth || lunarPhase != LunarPhase.OnFoot || !freeJet || !earthJetCollision ||
                CapturesInput || !player || player.IsDead || !player.IsGrounded || player.IsSwimming ||
                player.PickupSeat) return false;

            Vector3 forward = Vector3.ProjectOnPlane(player.transform.forward, Vector3.up).normalized;
            Bounds hull = earthJetCollision.bounds;
            Vector3 start = player.transform.position + Vector3.up * 1.5f;
            const int layers = Physics.DefaultRaycastLayers;
            if (Physics.Raycast(start, Vector3.up, 50f, layers, QueryTriggerInteraction.Ignore)) return false;
            Vector3 target = start + forward * (Mathf.Max(hull.extents.x, hull.extents.z) + 4f);
            if (!Physics.Raycast(target + Vector3.up * 5f, Vector3.down, out var ground, 12f, layers,
                    QueryTriggerInteraction.Ignore) || ground.normal.y < .94f) return false;

            Vector3 shift = ground.point + Vector3.up * .05f - new Vector3(hull.center.x, hull.min.y, hull.center.z);
            Vector3 center = hull.center + shift;
            Vector3 clearance = new Vector3(hull.extents.x, hull.extents.y + 2f, hull.extents.z);
            foreach (var obstacle in Physics.OverlapBox(center + Vector3.up * 2.2f, clearance,
                         Quaternion.identity, layers, QueryTriggerInteraction.Ignore))
                if (!obstacle.transform.IsChildOf(freeJet)) return false;
            if (Physics.BoxCast(center + Vector3.up * (hull.extents.y + 36f),
                    new Vector3(hull.extents.x, .1f, hull.extents.z), Vector3.down, Quaternion.identity,
                    34f, layers, QueryTriggerInteraction.Ignore)) return false;

            freeJet.position += shift;
            earthDisembarkPoint = player.transform.position;
            GetComponent<FreeRoamSession>()?.Notify("Jet recalled. Approach the hull to board or launch.");
            return true;
        }
        bool earthWeaponCameraWasEnabled, earthControlsCaptured;
        internal static bool PlayerInEarthCockpit => streetDirector && streetDirector.earthControlsCaptured;
        Camera earthWeaponCamera;

        internal static bool TryFlightSaveAnchor(out Vector3 position, out Quaternion rotation)
        {
            if (streetDirector && (streetDirector.lunarPhase == LunarPhase.OnFoot || streetDirector.carrierSurfaceWalk || streetDirector.aboardShip || streetDirector.shuttleOnDeck))
            {
                position = streetDirector.freeJetOrigin;
                rotation = streetDirector.freeJetFacing;
                return true;
            }
            position = default;
            rotation = Quaternion.identity;
            return false;
        }

        void CreateFreeOrbitEarth(Transform root)
        {
            shadowsAssets ??= Resources.Load<ShadowsWorldAssets>("ShadowsWorldAssets");
            var shader = Resources.Load<Shader>("ShadowsEarthOrbital");
            if (!shadowsAssets || !shadowsAssets.FreeEarthModel || !shadowsAssets.FreeEarthAlbedo || !shader)
            {
                CreateShadowsOrbitalEarth(root, PlanetaryNavigation.EarthOffset, 165f);
                return;
            }

            var globe = Instantiate(shadowsAssets.FreeEarthModel, root, false);
            globe.name = "Earth";
            globe.transform.localPosition = PlanetaryNavigation.EarthOffset;
            foreach (var behaviour in globe.GetComponentsInChildren<MonoBehaviour>(true))
                if (behaviour) behaviour.enabled = false;
            foreach (var shape in globe.GetComponentsInChildren<Collider>(true)) shape.enabled = false;
            var renderers = globe.GetComponentsInChildren<MeshRenderer>(true);
            MeshRenderer surface = null;
            foreach (var renderer in renderers)
                if (renderer.name.StartsWith("Planet")) { surface = renderer; break; }
            if (!surface || !surface.sharedMaterial)
            {
                globe.SetActive(false);
                Destroy(globe);
                CreateShadowsOrbitalEarth(root, PlanetaryNavigation.EarthOffset, 165f);
                return;
            }
            foreach (var renderer in renderers) renderer.enabled = renderer == surface;
            Bounds bounds = surface.bounds;
            float size = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
            globe.transform.localScale *= 165f / Mathf.Max(.001f, size);
            var material = new Material(shader) { name = "Planet Earth Free · Orbit" };
            material.SetTexture("_BaseMap", shadowsAssets.FreeEarthAlbedo);
            material.SetFloat("_UseColorMap", 1f);
            surface.sharedMaterial = material;
            freeOrbitAssets.Add(material);
        }
        Vector3 lunarOrbitEntry, lunarApproachStart, lunarLaunchStart;
        Quaternion lunarOrbitFacing;
        float lunarOrbitSpeed, lunarOrbitPitch, lunarOrbitYaw;

        void PrepareLunarSite(PlanetaryNavigation.Arrival body)
        {
            if (lunarScene.IsValid() || lunarBuild != null || landingBuildError) return;
            landingBody = body;
            landingBuildStartedAt = Time.unscaledTime;
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (!lit || !unlit) { landingBuildError = true; return; }
            lunarBuild = StartCoroutine(BuildLunarSite(lit, unlit));
        }

        IEnumerator BuildLunarSite(Shader lit, Shader unlit)
        {
            lunarScene = SceneManager.CreateScene($"{LandingLabel} · Flight {++lunarSceneSequence}");
            lunarRoot = new GameObject(LandingLabel);
            SceneManager.MoveGameObjectToScene(lunarRoot, lunarScene);
            lunarRoot.transform.position = LunarSite;
            lunarRoot.layer = OrbitalLayer;
            lunarRoot.SetActive(false);
            if (LandingOnEarth)
            {
                using var build = BuildEarthSurface();
                while (true)
                {
                    bool more;
                    try { more = build.MoveNext(); }
                    catch (System.Exception exception)
                    {
                        Debug.LogException(exception, this);
                        landingBuildError = true;
                        lunarBuild = null;
                        break;
                    }
                    if (!more) break;
                    yield return build.Current;
                }
                if (landingBuildError) yield break;
                lunarReady = true;
                lunarBuild = null;
                yield break;
            }

            lunarRock = new Material(lit) { color = new Color(.32f, .34f, .37f) };
            lunarMetal = new Material(lit) { color = new Color(.55f, .58f, .63f) };
            lunarBeacon = new Material(unlit) { color = new Color(.37f, .79f, 1f) };
            LunarBlock("Crater floor", new Vector3(0f, -5f, 0f), new Vector3(2400f, 10f, 2400f), lunarRock);
            LunarBlock("Landing strip", new Vector3(0f, .10f, 52f), new Vector3(23f, .20f, 185f), lunarMetal);
            yield return null;

            for (int batch = 0; batch < 4; batch++)
            {
                for (int i = 0; i < 10; i++)
                {
                    int index = batch * 10 + i;
                    float angle = index * Mathf.PI * 2f / 40f;
                    float variation = Mathf.PerlinNoise(index * .29f, 7.3f);
                    float radius = 685f + 150f * variation;
                    var point = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
                    float height = 55f + variation * 142f;
                    LunarBlock("Crater rim", point - Vector3.up * (height * .22f),
                        new Vector3(140f + variation * 105f, height * 2f, 126f + variation * 68f),
                        lunarRock, PrimitiveType.Sphere);
                }
                yield return null;
            }

            for (int i = 0; i < 4; i++)
            {
                float z = 78f + i * 22f;
                LunarBlock("Habitat module", new Vector3(37f, 3.2f, z), new Vector3(16f, 6.4f, 15f), lunarMetal);
                LunarBlock("Habitat windows", new Vector3(28.9f, 3.7f, z), new Vector3(.14f, 1.1f, 9.5f), lunarBeacon);
                LunarBlock("Habitat brace", new Vector3(37f, 6.6f, z), new Vector3(17f, .6f, 2.1f), lunarRock);
            }
            LunarBlock("Pressurized walkway", new Vector3(39f, 2.1f, 111f), new Vector3(6f, 4.2f, 64f), lunarMetal);
            var mast = LunarBlock("Relay mast", new Vector3(57f, 7.8f, 97f), new Vector3(1.7f, 15.6f, 1.7f), lunarMetal);
            LunarBlock("Relay antenna", new Vector3(57f, 15.8f, 97f), new Vector3(8f, .65f, 8f), lunarMetal, PrimitiveType.Cylinder);
            mast.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
            yield return null;

            for (int i = 0; i < 11; i++)
            {
                float z = -32f + i * 16f;
                LunarBlock("Runway edge light", new Vector3(-10.2f, .30f, z), new Vector3(.40f, .20f, 1.5f), lunarBeacon);
                LunarBlock("Runway edge light", new Vector3(10.2f, .30f, z), new Vector3(.40f, .20f, 1.5f), lunarBeacon);
            }
            LunarLight("Lunar sunlight", new Vector3(29f, -40f, 0f), Color.white, 2.1f);
            LunarLight("Lunar bounce", new Vector3(36f, 136f, 0f), new Color(.31f, .43f, .70f), .48f);
            lunarReady = true;
            lunarBuild = null;
        }

        GameObject LunarBlock(string label, Vector3 point, Vector3 size, Material material,
            PrimitiveType shape = PrimitiveType.Cube)
        {
            var block = GameObject.CreatePrimitive(shape);
            block.name = label;
            block.layer = OrbitalLayer;
            block.transform.SetParent(lunarRoot.transform, false);
            block.transform.localPosition = point;
            block.transform.localScale = size;
            block.GetComponent<Renderer>().sharedMaterial = material;
            var collider = block.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            return block;
        }

        void LunarLight(string label, Vector3 angles, Color color, float intensity)
        {
            var light = new GameObject(label).AddComponent<Light>();
            light.transform.SetParent(lunarRoot.transform, false);
            light.transform.localRotation = Quaternion.Euler(angles);
            light.type = LightType.Directional;
            light.color = color;
            light.intensity = intensity;
            light.cullingMask = 1 << OrbitalLayer;
        }

        void StartLunarApproach()
        {
            landingOrbitSky = cinema.backgroundColor;
            landingOrbitClear = cinema.clearFlags;
            lunarOrbitEntry = freeJet.position;
            lunarOrbitFacing = freeJet.rotation;
            lunarOrbitSpeed = freeJetSpeed;
            lunarOrbitPitch = freeJetPitch;
            lunarOrbitYaw = freeJetYaw;
            lunarPhase = LunarPhase.OrbitApproach;
            lunarElapsed = 0f;
        }

        void TickLunarFlight(Keyboard keys, Gamepad pad)
        {
            if (Time.timeScale <= 0f || PhotoMode.IsActive) return;
            bool abort = keys?.lKey.wasPressedThisFrame == true || pad?.dpad.up.wasPressedThisFrame == true;
            bool drop = keys?.fKey.wasPressedThisFrame == true || pad?.buttonWest.wasPressedThisFrame == true;
            bool approach = keys?.eKey.wasPressedThisFrame == true || pad?.buttonSouth.wasPressedThisFrame == true;
            lunarElapsed += Mathf.Min(.06f, Time.deltaTime);
            switch (lunarPhase)
            {
                case LunarPhase.OrbitApproach:
                    if (abort)
                    {
                        ReturnToLunarOrbit(false);
                        return;
                    }
                    Vector3 center = freeOrbit.GetComponent<PlanetaryNavigation>().SurfaceCenter(landingBody);
                    Vector3 next = lunarOrbitEntry + lunarOrbitFacing * Vector3.forward * (lunarElapsed * 55f);
                    Vector3 radial = next - center;
                    float minimum = LandingOnEarth ? 100f : 200f;
                    Vector3 outward = radial.sqrMagnitude > .01f ? radial.normalized : Vector3.up;
                    freeJet.position = radial.sqrMagnitude >= minimum * minimum ? next : center + outward * minimum;
                    SetLunarCamera();
                    if (lunarElapsed < LunarFadeSeconds) return;
                    freeOrbit.SetActive(false);
                    lunarRoot.SetActive(true);
                    resolvedTouchdown = LunarTouchdown;
                    if (LandingOnEarth)
                    {
                        Physics.SyncTransforms();
                        ResolveEarthTouchdown();
                        ApplyEarthSky(cinema);
                        CaptureEarthCockpitControls();
                    }
                    lunarApproachStart = LunarSite + new Vector3(0f, LandingOnEarth ? 240f : 132f, -510f);
                    freeJet.SetPositionAndRotation(lunarApproachStart, Quaternion.Euler(11f, 0f, 0f));
                    SetFreeFlightAudio(SciFiSoundBank.Get(SciFiSoundBank.Cue.Landing), .30f, spatialBlend: .55f);
                    lunarPhase = LunarPhase.FinalApproach;
                    lunarElapsed = 0f;
                    SetLunarCamera();
                    return;

                case LunarPhase.FinalApproach:
                    if (carrierPiloting && !abort && BeginCarrierLanding()) return;
                    if (abort) { StartLunarLaunch(); return; }
                    if (LandingOnEarth && drop && TryPlanetaryJetDrop(true)) return;
                    if (LandingOnEarth && approach)
                    {
                        lunarPhase = LunarPhase.EarthFreeFlight;
                        freeJetYaw = freeJet.eulerAngles.y;
                        freeJetPitch = Mathf.DeltaAngle(0f, freeJet.eulerAngles.x);
                        freeJetSpeed = 55f;
                        SetFreeFlightAudio(shipEngine, .14f, true, .55f);
                        return;
                    }
                    float t = Mathf.Clamp01(lunarElapsed / LunarLandingSeconds);
                    float distance = 1f - (1f - t) * (1f - t);
                    Vector3 point = Vector3.Lerp(lunarApproachStart, resolvedTouchdown, distance);
                    point.y = Mathf.Lerp(lunarApproachStart.y, resolvedTouchdown.y, Mathf.SmoothStep(0f, 1f, t));
                    freeJet.SetPositionAndRotation(point, Quaternion.Euler(Mathf.Lerp(11f, 0f, t), 0f, 0f));
                    SetLunarCamera();
                    if (t >= 1f)
                    {
                        SetFreeFlightAudio(null);
                        lunarPhase = LunarPhase.Landed;
                        lunarElapsed = 0f;
                        if (LandingOnEarth) EnableEarthJetCollision();
                        if (freeJet.TryGetComponent<FreeJetThrusters>(out var landedThrusters)) landedThrusters.Throttle = 0f;
                    }
                    return;

                case LunarPhase.EarthFreeFlight:
                    if (carrierPiloting && approach && BeginCarrierLanding()) return;
                    if (abort) { StartLunarLaunch(); return; }
                    if (drop && TryPlanetaryJetDrop(true)) return;
                    if (approach)
                    {
                        lunarApproachStart = freeJet.position;
                        lunarPhase = LunarPhase.FinalApproach;
                        lunarElapsed = 0f;
                        SetFreeFlightAudio(SciFiSoundBank.Get(SciFiSoundBank.Cue.Landing), .30f, spatialBlend: .55f);
                        return;
                    }
                    TickEarthJetSteering(keys, pad);
                    return;

                case LunarPhase.Landed:
                    if (LandingOnEarth && (keys?.fKey.wasPressedThisFrame == true || pad?.buttonWest.wasPressedThisFrame == true))
                        SetEarthWalk(true);
                    else if (keys?.eKey.wasPressedThisFrame == true || pad?.buttonSouth.wasPressedThisFrame == true)
                        StartLunarLaunch();
                    return;

                case LunarPhase.OnFoot:
                    var session = GetComponent<FreeRoamSession>();
                    // The copied terrain sits below the elevated spaceport. Only recover
                    // after a genuine fall beneath the lowest terrain, not while exploring.
                    if (player.IsGrounded && player.transform.position.y > LunarSite.y - 90f)
                        earthLastGrounded = player.transform.position;
                    else if (player.transform.position.y < LunarSite.y - 120f && session)
                    {
                        session.TravelOnMars(earthLastGrounded, player.transform.rotation);
                        player.ResetEarthGrounding();
                    }
                    if (NearEarthJet())
                    {
                        if (keys?.eKey.wasPressedThisFrame == true || pad?.buttonSouth.wasPressedThisFrame == true)
                        {
                            SetEarthWalk(false);
                            if (lunarPhase == LunarPhase.Landed) StartLunarLaunch();
                        }
                        else if (keys?.fKey.wasPressedThisFrame == true || pad?.buttonWest.wasPressedThisFrame == true)
                            SetEarthWalk(false);
                    }
                    return;

                case LunarPhase.Launch:
                    float climb = Mathf.Clamp01(lunarElapsed / 5.5f);
                    freeJet.SetPositionAndRotation(lunarLaunchStart + new Vector3(0f, 210f * climb * climb, 380f * climb),
                        Quaternion.Euler(-33f * climb, 0f, 0f));
                    SetLunarCamera();
                    if (climb >= 1f) ReturnToLunarOrbit(true);
                    return;
            }
        }

        void SetEarthWalk(bool walking, bool moveToDeck = true)
        {
            if (!player || !cinema || !player.PlayerCamera || !GetComponent<FreeRoamSession>()) return;
            if (walking && (!earthLandingDeck || !earthLandingDeck.enabled || !earthLandingDeck.gameObject.activeInHierarchy))
            {
                GetComponent<FreeRoamSession>().Notify("The Earth landing deck is unavailable. Stay in the jet.");
                return;
            }
            var view = player.PlayerCamera;
            var listener = cinema.GetComponent<AudioListener>();
            if (walking)
            {
                earthWalkOldMask = view.cullingMask;
                earthWalkOldClear = view.clearFlags;
                earthWalkOldColor = view.backgroundColor;
                earthWalkViewChanged = true;
                view.cullingMask |= 1 << OrbitalLayer;
                ApplyEarthSky(view);
                PhotoMode.CloseForCinematic();
                if (moveToDeck) MovePlayerOntoEarthDeck(GetComponent<FreeRoamSession>());
                ReleaseEarthCockpitControls();
            }
            else
            {
                CaptureEarthCockpitControls();
                RestoreEarthWalkView();
            }

            cinema.enabled = !walking;
            if (listener) listener.enabled = !walking;
            view.enabled = walking && playerViewEnabled;
            if (playerListener) playerListener.enabled = walking && listenerEnabled;
            if (screenCanvases != null)
                foreach (var canvas in screenCanvases) if (canvas) canvas.enabled = walking;
            CapturesInput = !walking;
            lunarPhase = walking ? LunarPhase.OnFoot : LunarPhase.Landed;
        }

        void ResolveEarthTouchdown()
        {
            if (!earthLandingDeck) return;
            Bounds deck = earthLandingDeck.bounds;
            Quaternion originalRotation = freeJet.rotation;
            freeJet.rotation = Quaternion.identity;
            float lowest = freeJet.position.y;
            bool foundHull = false;
            foreach (var renderer in freeJet.GetComponentsInChildren<Renderer>())
            {
                if (!renderer.enabled || renderer is not (MeshRenderer or SkinnedMeshRenderer)) continue;
                lowest = foundHull ? Mathf.Min(lowest, renderer.bounds.min.y) : renderer.bounds.min.y;
                foundHull = true;
            }
            float hullOffset = foundHull ? freeJet.position.y - lowest : .35f;
            freeJet.rotation = originalRotation;
            resolvedTouchdown = new Vector3(deck.center.x, deck.max.y + hullOffset + .05f, deck.center.z);
            earthDisembarkPoint = new Vector3(deck.center.x + Mathf.Clamp(deck.extents.x - 1f, 2f, 13f),
                deck.max.y + .08f, deck.center.z);
        }

        void MovePlayerOntoEarthDeck(FreeRoamSession session)
        {
            earthLastGrounded = earthDisembarkPoint;
            session.TravelOnMars(earthDisembarkPoint, Quaternion.identity);
            player.ResetEarthGrounding();
            if (player.TryGetComponent<PlayerInputHandler>(out var input)) input.RequireFireRelease();
            if (player.TryGetComponent<PlayerWeaponsManager>(out var weapons))
                weapons.GetActiveWeapon()?.CancelFiring();
        }

        void CaptureEarthCockpitControls()
        {
            if (!player || earthControlsCaptured) return;
            earthControlsCaptured = true;
            if (player.TryGetComponent<PlayerWeaponsManager>(out var weapons))
            {
                earthWeaponCamera = weapons.WeaponCamera;
                earthWeaponCameraWasEnabled = earthWeaponCamera && earthWeaponCamera.enabled;
                if (earthWeaponCamera) earthWeaponCamera.enabled = false;
                weapons.GetActiveWeapon()?.CancelFiring();
            }
            if (player.TryGetComponent<PlayerInputHandler>(out var input)) input.RequireFireRelease();
        }

        void ReleaseEarthCockpitControls()
        {
            if (!earthControlsCaptured) return;
            earthControlsCaptured = false;
            if (earthWeaponCamera) earthWeaponCamera.enabled = earthWeaponCameraWasEnabled;
            earthWeaponCamera = null;
            if (player && player.TryGetComponent<PlayerInputHandler>(out var input)) input.RequireFireRelease();
        }

        void RestoreEarthWalkView()
        {
            if (!earthWalkViewChanged) return;
            earthWalkViewChanged = false;
            if (!player || !player.PlayerCamera) return;
            var view = player.PlayerCamera;
            
            view.cullingMask = earthWalkOldMask;
            view.clearFlags = earthWalkOldClear;
            view.backgroundColor = earthWalkOldColor;
        }

        void StartLunarLaunch()
        {
            if (earthJetCollision) earthJetCollision.enabled = false;
            SetFreeFlightAudio(SciFiSoundBank.Get(SciFiSoundBank.Cue.Launch), .32f, spatialBlend: .55f);
            lunarLaunchStart = freeJet.position;
            lunarPhase = LunarPhase.Launch;
            lunarElapsed = 0f;
            if (freeJet.TryGetComponent<FreeJetThrusters>(out var thrusters)) thrusters.Throttle = .78f;
        }

        void ReturnToLunarOrbit(bool outbound)
        {
            freeOrbit.SetActive(true);
            UseOrbitFlightAudio();
            cinema.backgroundColor = landingOrbitSky;
            cinema.clearFlags = landingOrbitClear;

            if (outbound)
            {
                var nav = freeOrbit.GetComponent<PlanetaryNavigation>();
                Vector3 center = nav.SurfaceCenter(landingBody);
                Vector3 away = (lunarOrbitEntry - center).normalized;
                Quaternion heading = Quaternion.LookRotation(away);
                freeJet.SetPositionAndRotation(center + away * 510f, heading);
                freeJetYaw = heading.eulerAngles.y;
                freeJetPitch = Mathf.DeltaAngle(0f, heading.eulerAngles.x);
                freeJetSpeed = 68f;
            }
            else
            {
                freeJet.SetPositionAndRotation(lunarOrbitEntry, lunarOrbitFacing);
                freeJetYaw = lunarOrbitYaw;
                freeJetPitch = lunarOrbitPitch;
                freeJetSpeed = lunarOrbitSpeed;
            }
            SetLunarCamera();
            freeJetStart = Time.unscaledTime;
            ReleaseLunarSite();
        }

        void SetLunarCamera()
        {
            Vector3 offset = (-freeJet.forward * 20f + freeJet.right * 5f + Vector3.up * 7f) * (carrierPiloting ? 3.2f : 1f);
            cinema.transform.SetPositionAndRotation(freeJet.position + offset,
                Quaternion.LookRotation(freeJet.forward * 15f - offset));
            RefreshCarrierSensor();
        }

        void DrawLunarFlight()
        {
            float haze = lunarPhase switch
            {
                LunarPhase.OrbitApproach => Mathf.InverseLerp(.75f, LunarFadeSeconds, lunarElapsed),
                LunarPhase.FinalApproach => 1f - Mathf.Clamp01(lunarElapsed / .85f),
                LunarPhase.Launch => Mathf.InverseLerp(4.5f, 5.5f, lunarElapsed),
                _ => 0f
            };
            Color old = GUI.color;
            GUI.color = new Color(.047f, .064f, .095f, haze);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = old;
            string message = lunarPhase switch
            {
                LunarPhase.OrbitApproach => $"{LandingLabel} · Transfer · L / D-pad Up to abort",
                LunarPhase.FinalApproach when LandingOnEarth =>
                    "E / A · Take control     F / X · Jetpack exit",
                LunarPhase.FinalApproach => $"{LandingLabel} · Runway approach · L / D-pad Up to abort",
                LunarPhase.EarthFreeFlight => "F / X · Jetpack exit     E / A · Runway approach     L / D-pad Up · Orbit",
                LunarPhase.Landed => LandingOnEarth
                    ? $"{LandingLabel} · F / X to disembark · E / A to launch"
                    : $"{LandingLabel} · Landed · E / A to launch",
                LunarPhase.OnFoot => NearEarthJet() ? "F / X · Board jet     E / A · Launch" : null,
                _ => $"{LandingLabel} · Climbing back to orbit"
            };
            if (message != null) ReadableGameText.DrawNotice(message, .89f);
        }

        void ReleaseLunarSite()
        {
            if (earthWalkViewChanged)
            {
                RestoreEarthWalkView();
                if (player && !player.IsDead && GetComponent<FreeRoamSession>() is { } session)
                    session.TravelOnMars(freeJetOrigin, freeJetFacing);
            }
            ReleaseEarthCockpitControls();
            earthLandingDeck = null;
            lunarPhase = LunarPhase.None;
            lunarReady = false;
            landingBuildError = false;
            landingBody = PlanetaryNavigation.Arrival.None;
            if (lunarBuild != null) StopCoroutine(lunarBuild);
            lunarBuild = null;
            if (lunarRoot) lunarRoot.SetActive(false);
            if (lunarScene.IsValid() && lunarScene.isLoaded) SceneManager.UnloadSceneAsync(lunarScene);
            lunarScene = default;
            lunarRoot = null;
            if (lunarRock) Destroy(lunarRock);
            if (lunarMetal) Destroy(lunarMetal);
            if (lunarBeacon) Destroy(lunarBeacon);
            lunarRock = lunarMetal = lunarBeacon = null;
        }
    }
}
