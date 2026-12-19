using System.Collections;
using System.Collections.Generic;
using UnityEngine.SceneManagement;
using Unity.FPS.Game;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    internal sealed partial class MarsInvasion
    {
        Transform travelCarrier, carrierShuttleDeck, hangarLeft, hangarRight, hangarAirlock, hangarArrival;
        Transform hatchLeft, hatchRight;
        const float HangarDoorZ = -46f;
        const float PilotShotSeconds = 2.4f;
        const float ExteriorShotSeconds = 4.2f;
        const float ExteriorAngleCut = .58f;
        const float DepartureBaySeconds = 2.65f;
        Scene carrierHangarScene;
        Coroutine carrierHangarBuild;
        Transform carrierPortrait, carrierPilot, carrierPilotHead;
        Vector3 carrierOrbitEntry;
        Bounds carrierExteriorBounds;
        Quaternion carrierOrbitFacing;
        float carrierBayShotAt;
        float carrierFlightFov, carrierFlightNear;
        bool carrierHangarReady;
        AudioSource hatchAudio;
        float hatchOpening;
        bool hatchWasRequested;
        Material shuttleDeckMaterial, shuttleMarkerMaterial, hangarStructureMaterial, hangarPanelMaterial;
        CarrierHangarService hangarService;
        BoxCollider parkedShuttleCollider;
        Vector3 shuttleApproachOrigin;
        Quaternion shuttleApproachFacing;
        float shuttleApproachTime, shuttleTouchdownHeight;
        bool shuttleDocking, shuttleLaunching, shuttleOnDeck, shuttleNeedsCrewRepair;
        AudioSource hangarDoorSound;
        float previousHangarOpening;
        int hangarDoorDirection;

        readonly List<(MainHubFemaleSoldierCompanion ally, Vector3 position, Quaternion rotation)> carrierCrew = new();

        bool BeginCarrierDocking()
        {
            if (!EnsureTravelCarrier())
            {
                GetComponent<FreeRoamSession>()?.Notify("Carrier unavailable.");
                return false;
            }
            shuttleApproachOrigin = freeJet.position;
            shuttleApproachFacing = freeJet.rotation;
            freeJet.rotation = Quaternion.identity;
            float lowest = float.PositiveInfinity;
            foreach (var renderer in freeJet.GetComponentsInChildren<Renderer>())
                if (renderer.enabled && renderer is MeshRenderer or SkinnedMeshRenderer)
                    lowest = Mathf.Min(lowest, renderer.bounds.min.y);
            shuttleTouchdownHeight = float.IsPositiveInfinity(lowest) ? .5f : Mathf.Max(.12f, freeJet.position.y - lowest + .06f);
            freeJet.rotation = shuttleApproachFacing;
            if (parkedShuttleCollider) parkedShuttleCollider.enabled = false;
            carrierOrbitEntry = freeJet.position;
            carrierOrbitFacing = freeJet.rotation;
            carrierBayShotAt = -1f;
            if (!carrierHangarReady && carrierHangarBuild == null)
                carrierHangarBuild = StartCoroutine(BuildCarrierHangar());
            carrierFlightFov = cinema.fieldOfView;
            carrierFlightNear = cinema.nearClipPlane;
            PrepareCarrierPortrait();
            shuttleApproachTime = 0f;
            shuttleNeedsCrewRepair = freeAsteroids && freeAsteroids.BeginCarrierShieldService();
            SetFreeFlightAudio(null);
            shuttleDocking = true;
            return true;
        }

        bool EnsureTravelCarrier()
        {
            if (travelCarrier) return true;
            var carrierRoot = new GameObject("Crew carrier").transform;
            carrierRoot.SetParent(freeOrbit.transform, false);
            carrierRoot.localPosition = new Vector3(-505f, 160f, -620f);
            var hull = MakeCarrierHull(carrierRoot, 255f);
            if (!hull)
            {
                Destroy(carrierRoot.gameObject);
                return false;
            }
            foreach (var collider in hull.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            SetRenderLayer(carrierRoot, OrbitalLayer);
            travelCarrier = carrierRoot;
            carrierHullGuard = hull;
            if (pilotedHull) { carrierRoot.gameObject.SetActive(false); carrierHullGuard = null; }
            if (!TryGetModelBounds(carrierRoot, out carrierExteriorBounds))
                carrierExteriorBounds = new Bounds(Vector3.zero, new Vector3(110f, 60f, 255f));
            return true;
        }

        IEnumerator BuildCarrierHangar()
        {
            yield return null;
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            if (!lit || !unlit)
            {
                carrierHangarBuild = null;
                yield break;
            }

            shuttleDeckMaterial = HangarSurface("ServiceDeck", lit, new Color(.13f, .17f, .22f), new Vector2(12f, 18f));
            hangarPanelMaterial = HangarSurface("PressureWall", lit, new Color(.19f, .24f, .29f), new Vector2(10f, 3f));
            freeOrbitAssets.Add(hangarPanelMaterial);
            shuttleMarkerMaterial = new Material(unlit) { color = new Color(.38f, .89f, 1f) };
            freeOrbitAssets.Add(shuttleDeckMaterial);
            freeOrbitAssets.Add(shuttleMarkerMaterial);
            hangarStructureMaterial = new Material(lit) { color = new Color(.26f, .32f, .37f) };
            freeOrbitAssets.Add(hangarStructureMaterial);

            carrierHangarScene = SceneManager.CreateScene("Carrier Flight Deck");
            carrierShuttleDeck = new GameObject("Shuttle flight deck").transform;
            SceneManager.MoveGameObjectToScene(carrierShuttleDeck.gameObject, carrierHangarScene);
            carrierShuttleDeck.position = travelCarrier.position + new Vector3(16000f, 0f, 0f);
            carrierShuttleDeck.gameObject.SetActive(false);
            CarrierDeckBlock("Load-bearing hangar deck", new Vector3(0f, -1.15f, 0f), new Vector3(58f, 2.3f, 94f), shuttleDeckMaterial, true);
            CarrierDeckBlock("Hangar pressure roof", new Vector3(0f, 23f, 0f), new Vector3(58f, 2f, 94f), hangarPanelMaterial, true);
            CarrierDeckBlock("Hangar aft bulkhead port", new Vector3(-4.95f, 11f, 46f), new Vector3(48.10f, 22f, 2f), hangarPanelMaterial, true);
            CarrierDeckBlock("Hangar aft bulkhead starboard", new Vector3(26.25f, 11f, 46f), new Vector3(5.5f, 22f, 2f), hangarPanelMaterial, true);
            CarrierDeckBlock("Hangar bulkhead above airlock", new Vector3(21.3f, 13.5f, 46f), new Vector3(4.4f, 17f, 2f), hangarPanelMaterial, true);
            CarrierDeckBlock("Airlock rear seal", new Vector3(21.3f, 2.5f, 47.15f), new Vector3(4.4f, 5f, .45f), hangarStructureMaterial, true);
            foreach (int side in new[] { -1, 1 })
            {
                CarrierDeckBlock("Hangar side pressure wall", new Vector3(side * 28f, 11f, 0f), new Vector3(2f, 22f, 94f), hangarPanelMaterial, true);
                CarrierDeckBlock("Hull tie-in", new Vector3(side * 22f, -5.35f, 0f), new Vector3(5f, 10f, 75f), shuttleDeckMaterial, true);
                CarrierDeckBlock("Flight door pocket", new Vector3(side * 32f, 11f, -46f), new Vector3(8f, 22f, 4f), hangarPanelMaterial, true);
                for (int i = -3; i <= 3; i++)
                {
                    CarrierDeckBlock("Taxiway marker", new Vector3(side * 13f, .08f, i * 11f),
                        new Vector3(.35f, .10f, 1.65f), shuttleMarkerMaterial);
                    CarrierDeckBlock("Hangar frame rib", new Vector3(side * 26.65f, 10.9f, i * 11f),
                        new Vector3(.65f, 21.8f, .68f), hangarStructureMaterial);
                    CarrierDeckBlock("Overhead service beam", new Vector3(side * 13.5f, 21.6f, i * 11f),
                        new Vector3(27f, .66f, .68f), hangarStructureMaterial);
                    CarrierDeckBlock("Side maintenance sill", new Vector3(side * 26.7f, .53f, i * 11f),
                        new Vector3(.68f, 1.06f, 10.5f), hangarStructureMaterial);
                    CarrierDeckBlock("Ceiling fixture", new Vector3(side * 14f, 21.8f, i * 11f),
                        new Vector3(5.5f, .12f, .36f), shuttleMarkerMaterial);
                }
            }

            yield return null;
            hangarLeft = CarrierDeckBlock("Port hangar door", Vector3.zero, new Vector3(27f, 22f, 1.7f), hangarPanelMaterial, true);
            hangarRight = CarrierDeckBlock("Starboard hangar door", Vector3.zero, new Vector3(27f, 22f, 1.7f), hangarPanelMaterial, true);
            var doorEmitter = new GameObject("Hangar door motor audio").transform;
            doorEmitter.SetParent(carrierShuttleDeck, false);
            doorEmitter.localPosition = new Vector3(0f, 7f, HangarDoorZ);
            hangarDoorSound = CarrierSound.Emitter(doorEmitter.gameObject, 105f);
            previousHangarOpening = 0f;
            hangarDoorDirection = 0;
            SetHangarDoor(0f);
            hatchLeft = CarrierDeckBlock("Airlock port sliding leaf", new Vector3(20.20f, 2.47f, 44.7f),
                new Vector3(2.22f, 4.94f, .48f), hangarPanelMaterial, true);
            hatchRight = CarrierDeckBlock("Airlock starboard sliding leaf", new Vector3(22.40f, 2.47f, 44.7f),
                new Vector3(2.22f, 4.94f, .48f), hangarPanelMaterial, true);
            hatchAudio = CarrierSound.Emitter(hatchLeft.gameObject, 26f);
            hatchOpening = 0f;
            hatchWasRequested = false;
            CarrierDeckBlock("Airlock header", new Vector3(21.3f, 5.12f, 44.35f),
                new Vector3(4.4f, .23f, .25f), shuttleMarkerMaterial);
            hangarAirlock = CarrierDeckBlock("Airlock interaction", new Vector3(21.3f, .12f, 42.55f),
                new Vector3(2.8f, .025f, 2.4f), shuttleMarkerMaterial);
            hangarArrival = CarrierDeckBlock("Shuttle disembark point", new Vector3(16f, .12f, 1f),
                new Vector3(2.1f, .025f, 2.1f), shuttleMarkerMaterial);
            var safety = new Material(unlit) { color = new Color(1f, .52f, .17f) };
            freeOrbitAssets.Add(safety);
            for (int i = 0; i < 13; i++)
                CarrierDeckBlock("Airlock walkway marker", new Vector3(21.3f, .025f, 4f + i * 2.85f),
                    new Vector3(.21f, .035f, 1.45f), safety);
            AddHangarSign("CARRIER AIRLOCK", new Vector3(21.3f, 5.68f, 44.27f));
            foreach (int z in new[] { -32, 0, 33 })
            {
                var lamp = new GameObject("Hangar area lighting").AddComponent<Light>();
                lamp.transform.SetParent(carrierShuttleDeck, false);
                lamp.transform.localPosition = new Vector3(0f, 18f, z);
                lamp.type = LightType.Point;
                lamp.range = 38f;
                lamp.intensity = 75f;
                lamp.color = new Color(.83f,.92f,1f);
                lamp.cullingMask = (1 << OrbitalLayer) | 1;
            }
            carrierShuttleDeck.gameObject.SetActive(true);
            hangarService = carrierShuttleDeck.gameObject.AddComponent<CarrierHangarService>();
            hangarService.Install(OrbitalLayer, hangarStructureMaterial);
            carrierHangarReady = true;
            carrierHangarBuild = null;
        }

        void AddHangarSign(string caption, Vector3 at)
        {
            var shader = Shader.Find("FarAwayHome/Ship/Depth Tested Sign");
            if (!shader) return;
            var text = new GameObject(caption).AddComponent<TextMesh>();
            text.gameObject.layer = OrbitalLayer;
            text.transform.SetParent(carrierShuttleDeck, false);
            text.transform.localPosition = at;
            text.text = caption;
            text.anchor = TextAnchor.MiddleCenter;
            text.fontSize = 48;
            text.characterSize = .20f;
            text.color = new Color(.81f,.96f,1f);
            var visual = text.GetComponent<MeshRenderer>();
            var texture = text.font ? text.font.material.mainTexture : visual.sharedMaterial.mainTexture;
            var signage = new Material(shader);
            signage.mainTexture = texture;
            visual.sharedMaterial = signage;
            freeOrbitAssets.Add(signage);
        }

        static Material HangarSurface(string resource, Shader fallback, Color color, Vector2 tiles)
        {
            var source = Resources.Load<Material>("CarrierHangar/" + resource);
            if (!source) return new Material(fallback) { color = color };
            var material = new Material(source);
            material.SetTextureScale("_BaseMap", tiles);
            material.color = resource == "PressureWall" ? new Color(.69f,.74f,.79f) : new Color(.78f,.81f,.84f);
            if (resource == "ServiceDeck")
            {
                material.SetFloat("_BumpScale", .32f);
                material.SetFloat("_Smoothness", .20f);
                material.SetFloat("_SpecularHighlights", 0f);
                material.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            }
            return material;
        }

        Transform CarrierDeckBlock(string label, Vector3 offset, Vector3 size, Material material, bool solid = false)
        {
            var part = new GameObject(label).transform;
            part.SetParent(carrierShuttleDeck, false);
            part.localPosition = offset;
            var surface = GameObject.CreatePrimitive(PrimitiveType.Cube);
            surface.transform.SetParent(part, false);
            surface.transform.localScale = size;
            surface.layer = OrbitalLayer;
            surface.GetComponent<Renderer>().sharedMaterial = material;
            surface.GetComponent<Collider>().enabled = false;
            if (solid) part.gameObject.AddComponent<BoxCollider>().size = size;
            return part;
        }

        void SetHangarDoor(float open)
        {
            float extent = Mathf.Lerp(13.45f, 39.8f, Mathf.SmoothStep(0f, 1f, open));
            hangarLeft.localPosition = new Vector3(-extent, 11f, HangarDoorZ);
            hangarRight.localPosition = new Vector3(extent, 11f, HangarDoorZ);


            if (hangarDoorSound && !Mathf.Approximately(previousHangarOpening, open))
            {
                int direction = open > previousHangarOpening ? 1 : -1;
                if (hangarDoorDirection != direction)
                {
                    hangarDoorDirection = direction;
                    hangarDoorSound.pitch = direction > 0 ? .68f : .57f;
                    hangarDoorSound.PlayOneShot(CarrierSound.Motor, .95f);
                }
                if (open == 0f || open == 1f)
                    hangarDoorSound.PlayOneShot(CarrierSound.Latch, .84f);
            }
            previousHangarOpening = open;
        }

        void PrepareCarrierPortrait()
        {
            var activities = player ? player.GetComponent<PlayerCompanionActivities>() : null;
            if (!activities) activities = FindAnyObjectByType<PlayerCompanionActivities>();
            var prefab = activities ? activities.Avatar : null;
            if (!prefab)
            {
                var bike = InvasionTransportAsset.LoadTandem();
                prefab = bike ? bike.MountedPlayerAvatar : null;
            }
            if (!prefab) return;

            carrierPortrait = new GameObject("Interceptor cockpit portrait").transform;
            carrierPortrait.SetParent(freeOrbit.transform, false);
            carrierPortrait.localPosition = new Vector3(13000f, 0f, 0f);
            carrierPortrait.gameObject.SetActive(false);
            var cockpit = Resources.Load<GameObject>("WorldAdditions/invasion-wasp-cockpit");
            if (cockpit)
            {
                var set = Instantiate(cockpit, carrierPortrait, false).transform;
                set.localPosition = new Vector3(0f, 1.04f, 0f);
                SetRenderLayer(set, OrbitalLayer);
            }
            carrierPilot = Instantiate(prefab, carrierPortrait, false).transform;
            carrierPilot.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            carrierPilotHead = null;
            foreach (var behaviour in carrierPilot.GetComponentsInChildren<MonoBehaviour>(true))
                if (behaviour && behaviour.GetType().Namespace?.StartsWith("UMA", System.StringComparison.Ordinal) != true)
                    behaviour.enabled = false;
            foreach (var animator in carrierPilot.GetComponentsInChildren<Animator>(true))
                animator.applyRootMotion = false;
            foreach (var component in carrierPilot.GetComponentsInChildren<Collider>(true)) component.enabled = false;
            foreach (var component in carrierPilot.GetComponentsInChildren<AudioSource>(true)) component.enabled = false;
            foreach (var component in carrierPilot.GetComponentsInChildren<AudioListener>(true)) component.enabled = false;
            foreach (var component in carrierPilot.GetComponentsInChildren<Camera>(true)) component.enabled = false;
            foreach (var body in carrierPilot.GetComponentsInChildren<Rigidbody>(true))
            {
                body.useGravity = false;
                body.isKinematic = true;
                body.detectCollisions = false;
            }
            SetRenderLayer(carrierPilot, OrbitalLayer);
            AddPortraitLight(new Vector3(-.75f, 2.2f, .9f), new Color(.57f, .83f, 1f), 5f);
            AddPortraitLight(new Vector3(.75f, 1.65f, -.75f), new Color(1f, .56f, .32f), 4f);
            carrierPortrait.gameObject.SetActive(true);
        }

        void AddPortraitLight(Vector3 offset, Color color, float intensity)
        {
            var lamp = new GameObject("Cockpit instrument lighting").AddComponent<Light>();
            lamp.transform.SetParent(carrierPortrait, false);
            lamp.transform.localPosition = offset;
            lamp.type = LightType.Point;
            lamp.range = 3f;
            lamp.color = color;
            lamp.intensity = intensity;
            lamp.cullingMask = 1 << OrbitalLayer;
        }

        void FramePilot(float progress)
        {
            if (carrierPilot && !carrierPilotHead)
            {
                // UMA can finish creating the portrait rig after the shot starts.
                var animator = carrierPilot.GetComponentInChildren<Animator>();
                if (animator && animator.avatar && animator.avatar.isValid && animator.isHuman)
                {
                    carrierPilotHead = animator.GetBoneTransform(HumanBodyBones.Head);
                    if (carrierPilotHead)
                    {
                        animator.applyRootMotion = false;
                        animator.enabled = false;
                        foreach (var collider in carrierPilot.GetComponentsInChildren<Collider>(true))
                            collider.enabled = false;
                        SetRenderLayer(carrierPilot, OrbitalLayer);
                    }
                }
            }

            if (!carrierPilotHead)
            {
                var offset = freeJet.right * 5.5f + freeJet.forward * 7f + Vector3.up * 2.4f;
                cinema.transform.SetPositionAndRotation(carrierOrbitEntry + offset, Quaternion.LookRotation(-offset));
                return;
            }

            // The camera and Maximus share the cockpit seat anchor for the entire shot.
            Vector3 headrest = carrierPortrait.TransformPoint(new Vector3(0f, 1.67f, 0f));
            carrierPilot.position += headrest - carrierPilotHead.position;
            Vector3 eyes = headrest + carrierPortrait.up * .08f;
            cinema.fieldOfView = 43f;
            cinema.nearClipPlane = .035f;
            Vector3 offsetFromFace = new(Mathf.Lerp(.37f, .19f, progress), .045f, .82f);
            cinema.transform.SetPositionAndRotation(eyes + offsetFromFace,
                Quaternion.LookRotation(-offsetFromFace + Vector3.down * .07f));
        }

        void FrameCarrierFlyby(float progress, bool departing)
        {
            Vector3 forward = travelCarrier.forward;
            Vector3 side = travelCarrier.right;
            Vector3 up = travelCarrier.up;
            Vector3 center = travelCarrier.TransformPoint(carrierExteriorBounds.center);
            float stern = carrierExteriorBounds.extents.z;
            Vector3 approach = center - forward * (stern + 32f) - side * 35f;
            Vector3 distant = center - forward * (stern + 250f) - side * 78f + up * 28f;
            Vector3 position = Vector3.Lerp(departing ? approach : distant, departing ? distant : approach, progress);
            Quaternion facing = Quaternion.LookRotation(departing ? distant - approach : approach - distant);
            freeJet.SetPositionAndRotation(position, facing);
            bool approachAngle = !departing && progress >= ExteriorAngleCut;
            Vector3 camera;
            Vector3 focus;
            if (approachAngle)
            {
                float angleTime = Mathf.InverseLerp(ExteriorAngleCut, 1f, progress);
                camera = position - forward * 31f - side * Mathf.Lerp(18f, 9f, angleTime) + up * 8f;
                focus = Vector3.Lerp(position, center, .13f);
            }
            else
            {
                camera = center - side * Mathf.Lerp(335f, 240f, progress)
                    - forward * Mathf.Lerp(202f, 340f, progress) + up * Mathf.Lerp(105f, 58f, progress);
                focus = Vector3.Lerp(center, position, .25f);
            }
            cinema.transform.SetPositionAndRotation(camera, Quaternion.LookRotation(focus - camera));
        }

        float CarrierCutFade()
        {
            const float cut = .32f;
            if (shuttleDocking)
            {
                if (carrierBayShotAt >= 0f)
                    return 1f - Mathf.Clamp01((shuttleApproachTime - carrierBayShotAt) / .48f);
                float fromFirstCut = Mathf.Abs(shuttleApproachTime - PilotShotSeconds);
                float firstFade = 1f - Mathf.Clamp01(fromFirstCut / cut);
                float lastFade = Mathf.InverseLerp(PilotShotSeconds + ExteriorShotSeconds - cut,
                    PilotShotSeconds + ExteriorShotSeconds, shuttleApproachTime);
                float angleFade = 1f - Mathf.Clamp01(Mathf.Abs(shuttleApproachTime -
                    PilotShotSeconds - ExteriorShotSeconds * ExteriorAngleCut) / .16f);
                return Mathf.Max(firstFade, Mathf.Max(angleFade, lastFade));
            }
            if (shuttleLaunching)
                return 1f - Mathf.Clamp01(Mathf.Abs(shuttleApproachTime - DepartureBaySeconds) / .42f);
            return 0f;
        }

        string CarrierFlightStatus()
        {
            if (shuttleLaunching) return "Shuttle departing";
            if (shuttleApproachTime < PilotShotSeconds) return "Docking clearance received";
            if (carrierBayShotAt < 0f) return "Approaching carrier";
            return "Touching down in hangar";
        }

        bool TickCarrierShuttle()
        {
            if (!shuttleDocking && !shuttleLaunching) return false;
            if (Time.timeScale <= 0f || PhotoMode.IsActive) return true;
            float previousTime = shuttleApproachTime;
            shuttleApproachTime += Mathf.Min(.06f, Time.deltaTime);
            var exhaust = freeJet.GetComponent<FreeJetThrusters>();
            if (shuttleDocking)
            {
                if (shuttleApproachTime < PilotShotSeconds)
                {
                    FramePilot(shuttleApproachTime / PilotShotSeconds);
                    return true;
                }
                if (carrierPortrait)
                {
                    Destroy(carrierPortrait.gameObject);
                    carrierPortrait = carrierPilot = carrierPilotHead = null;
                }
                cinema.fieldOfView = carrierFlightFov;
                cinema.nearClipPlane = carrierFlightNear;
                float exteriorTime = shuttleApproachTime - PilotShotSeconds;
                if (exteriorTime < ExteriorShotSeconds || !carrierHangarReady)
                {
                    FrameCarrierFlyby(Mathf.Clamp01(exteriorTime / ExteriorShotSeconds), false);
                    if (exteriorTime >= ExteriorShotSeconds && carrierHangarBuild == null && !carrierHangarReady)
                    {
                        shuttleDocking = false;
                        if (freeAsteroids) freeAsteroids.EndCarrierShieldService(false);
                        freeJet.SetPositionAndRotation(carrierOrbitEntry, carrierOrbitFacing);
                        FrameCarrierShuttle();
                        UseOrbitFlightAudio();
                        GetComponent<FreeRoamSession>()?.Notify("Carrier hangar unavailable.");
                    }
                    return true;
                }

                if (carrierBayShotAt < 0f)
                {
                    carrierBayShotAt = shuttleApproachTime;
                    SetFreeFlightAudio(SciFiSoundBank.Get(SciFiSoundBank.Cue.Landing), .48f, spatialBlend: .65f);
                    SetHangarDoor(0f);
                }
                float descent = Mathf.Clamp01((shuttleApproachTime - carrierBayShotAt) / 3.25f);
                var deck = carrierShuttleDeck;
                var position = new Vector3(0f, shuttleTouchdownHeight + 3.6f * (1f - Mathf.SmoothStep(0f, 1f, descent)),
                    Mathf.Lerp(-26f, 0f, Mathf.SmoothStep(0f, 1f, descent)));
                freeJet.SetPositionAndRotation(deck.TransformPoint(position), deck.rotation);
                if (exhaust) exhaust.Throttle = Mathf.Lerp(.38f, 0f, descent);
                Vector3 deckCamera = deck.TransformPoint(new Vector3(14f, 3.2f, -4f));
                cinema.transform.SetPositionAndRotation(deckCamera,
                    Quaternion.LookRotation(freeJet.position + deck.up - deckCamera));
                if (descent < 1f) return true;
                shuttleDocking = false;
                SetFreeFlightAudio(null);
                DisembarkInHangar();
                return true;
            }

            if (shuttleApproachTime < DepartureBaySeconds)
            {
                float lift = Mathf.SmoothStep(0f, 1f, shuttleApproachTime / DepartureBaySeconds);
                var deck = carrierShuttleDeck;
                Quaternion reverse = deck.rotation * Quaternion.Euler(0f, 180f, 0f);
                freeJet.SetPositionAndRotation(shuttleApproachOrigin + Vector3.up * (lift * 3f) - deck.forward * (lift * 16f),
                    Quaternion.Slerp(shuttleApproachFacing, reverse, lift));
                SetHangarDoor(Mathf.Clamp01(shuttleApproachTime / 2f));
                if (exhaust) exhaust.Throttle = lift * .55f;
                FrameCarrierShuttle();
                return true;
            }

            if (previousTime < DepartureBaySeconds)
                UseOrbitFlightAudio();
            float escape = Mathf.Clamp01((shuttleApproachTime - DepartureBaySeconds) / 3.15f);
            FrameCarrierFlyby(escape, true);
            if (exhaust) exhaust.Throttle = Mathf.Lerp(.55f, .95f, escape);
            if (escape < 1f) return true;
            SetHangarDoor(0f);
            shuttleLaunching = false;
            freeJetYaw = freeJet.eulerAngles.y;
            freeJetPitch = Mathf.DeltaAngle(0f, freeJet.eulerAngles.x);
            freeJetSpeed = 55f;
            freeJetStart = Time.unscaledTime;
            return true;
        }

        void FrameCarrierShuttle()
        {
            var offset = freeJet.right * 8f - freeJet.forward * 12f + Vector3.up * 4f;
            cinema.transform.SetPositionAndRotation(freeJet.position + offset,
                Quaternion.LookRotation(freeJet.forward * 14f - offset));
        }

        void ReleaseCarrierHangar()
        {
            if (carrierHangarBuild != null) StopCoroutine(carrierHangarBuild);
            carrierHangarBuild = null;
            carrierHangarReady = false;
            if (carrierHangarScene.IsValid() && carrierHangarScene.isLoaded)
                SceneManager.UnloadSceneAsync(carrierHangarScene);
            carrierHangarScene = default;
            if (carrierPortrait) Destroy(carrierPortrait.gameObject);
            carrierPortrait = carrierPilot = carrierPilotHead = null;
        }

        void TickHangarAirlock(bool requested)
        {
            if (!hatchLeft || !hatchRight) return;
            if (requested != hatchWasRequested)
            {
                hatchWasRequested = requested;
                hatchAudio.PlayOneShot(CarrierSound.Motor, .70f);
            }

            hatchOpening = Mathf.MoveTowards(hatchOpening, requested ? 1f : 0f, 1.3f * Time.deltaTime);
            float slide = Mathf.SmoothStep(0f, 2.20f, hatchOpening);
            hatchLeft.localPosition = new Vector3(20.20f - slide, 2.47f, 44.7f);
            hatchRight.localPosition = new Vector3(22.40f + slide, 2.47f, 44.7f);
        }

        void DisembarkInHangar()
        {
            var session = GetComponent<FreeRoamSession>();
            if (!session || !player || !hangarArrival)
            {
                BeginCarrierUndocking();
                return;
            }
            shipReturnPosition = player.transform.position;
            shipReturnRotation = player.transform.rotation;
            shuttleOnDeck = true;
            if (!parkedShuttleCollider && TryGetModelBounds(freeJet, out var hull))
            {
                var physicalShuttle = new GameObject("Parked shuttle collision");
                physicalShuttle.transform.SetParent(freeJet, false);
                parkedShuttleCollider = physicalShuttle.AddComponent<BoxCollider>();
                parkedShuttleCollider.center = hull.center;
                parkedShuttleCollider.size = hull.size * .90f;
            }
            if (parkedShuttleCollider) parkedShuttleCollider.enabled = true;
            if (hangarService)
            {
                hangarService.SetShuttleParked(true, freeJet);
                hangarService.StartCrewVisit(freeAsteroids, shuttleNeedsCrewRepair);
            }
            else if (freeAsteroids) freeAsteroids.EndCarrierShieldService(false);
            session.TravelOnMars(hangarArrival.position, carrierShuttleDeck.rotation);
            player.ResetEarthGrounding();
            SetShipWalkView(true);
        }

        void BeginCarrierUndocking()
        {
            if (!carrierShuttleDeck || !freeJet) return;
            shuttleApproachOrigin = freeJet.position;
            shuttleApproachFacing = freeJet.rotation;
            shuttleApproachTime = 0f;
            if (parkedShuttleCollider) parkedShuttleCollider.enabled = false;
            if (hangarService) hangarService.SetShuttleParked(false, null);
            if (freeAsteroids) freeAsteroids.EndCarrierShieldService(false);
            shuttleLaunching = true;
            SetFreeFlightAudio(SciFiSoundBank.Get(SciFiSoundBank.Cue.Launch), .50f, spatialBlend: .65f);
        }
        void BringCarrierCrew(Transform interior, Vector3 departure)
        {
            var stations = interior.Find("Crew Arrival");
            if (!stations) return;
            var candidates = new List<MainHubFemaleSoldierCompanion>();
            bool reserveForMaxime = false;
            foreach (var resident in CompanionBedSleep.ActiveResidents)
            {
                if (!resident || resident.IsSeparated || resident.VehicleSeated ||
                    !resident.TryGetComponent<MainHubFemaleSoldierCompanion>(out var ally) || !ally.isActiveAndEnabled ||
                    !ally.TryGetComponent<Health>(out var health) || health.CurrentHealth <= 0f) continue;
                if (FreeRoamSession.IsMaxime(ally, resident)) reserveForMaxime = true;
                else if ((ally.transform.position - departure).sqrMagnitude <= 1600f) candidates.Add(ally);
            }
            candidates.Sort((a, b) => (a.transform.position - departure).sqrMagnitude.CompareTo(
                (b.transform.position - departure).sqrMagnitude));
            // Maxime boards through the shared travel handoff and still counts toward capacity.
            foreach (var ally in candidates)
            {
                if (carrierCrew.Count >= Mathf.Min(stations.childCount, CompanionRecruitmentRules.MaximumCompanions) - (reserveForMaxime ? 1 : 0)) break;
                var station = stations.GetChild(carrierCrew.Count);
                carrierCrew.Add((ally, ally.transform.position, ally.transform.rotation));
                ally.ArriveWithPlayer(station.position, station.rotation);
            }
        }

        internal static bool IsCarrierResident(CompanionBedSleep companion) =>
            companion && FreeRoamEconomy.Instance && FreeRoamEconomy.Instance.Data.maximeStaysOnCarrier &&
            companion.TryGetComponent<MainHubFemaleSoldierCompanion>(out var ally) && FreeRoamSession.IsMaxime(ally, companion);

        static bool TryGetIndependentMaxime(out MainHubFemaleSoldierCompanion companion)
        {
            companion = null;
            if (!FreeRoamEconomy.Instance || !FreeRoamEconomy.Instance.Data.maximeStaysOnCarrier) return false;
            foreach (var actor in FindObjectsByType<MainHubFemaleSoldierCompanion>(FindObjectsInactive.Include))
                if (actor.TryGetComponent<CompanionBedSleep>(out var activity) &&
                    !activity.IsSeparated && IsCarrierResident(activity))
                {
                    companion = actor;
                    return true;
                }
            return false;
        }

        static MainHubFemaleSoldierCompanion stowedCarrierResident;

        internal static void StowCarrierResident(MainHubFemaleSoldierCompanion companion)
        {
            stowedCarrierResident = companion;
            companion.gameObject.SetActive(false);
        }

        internal static void RestoreCarrierResidence()
        {
            if (TryGetIndependentMaxime(out var companion) && (!streetDirector || !streetDirector.aboardShip))
                StowCarrierResident(companion);
            else if (stowedCarrierResident && !IsCarrierResident(stowedCarrierResident.GetComponent<CompanionBedSleep>()))
            {
                if (stowedCarrierResident.TryGetComponent<CompanionBedSleep>(out var activity) && !activity.IsSeparated)
                    stowedCarrierResident.gameObject.SetActive(true);
                stowedCarrierResident = null;
            }
        }

        internal static bool CanKeepMaximeAboard(CompanionBedSleep activity) =>
            streetDirector && streetDirector.aboardShip && streetDirector.carrierLeisure &&
            activity && activity.TryGetComponent<MainHubFemaleSoldierCompanion>(out var ally) &&
            FreeRoamSession.IsMaxime(ally, activity);

        internal static bool TryKeepMaximeAboard(CompanionBedSleep activity)
        {
            var director = streetDirector;
            var economy = FreeRoamEconomy.Instance;
            if (!CanKeepMaximeAboard(activity) || !economy) return false;
            var ally = activity.GetComponent<MainHubFemaleSoldierCompanion>();
            if (IsCarrierResident(activity)) return true;
            if (director.carrierFitness) director.carrierFitness.Release();
            economy.Data.maximeStaysOnCarrier = true;
            director.carrierLeisure.StartLeisure(ally);
            director.GetComponent<FreeRoamSession>()?.Notify("Maxime is staying aboard the carrier.");
            economy.Commit();
            return true;
        }

        internal static void ResumeCarrierFollow(CompanionBedSleep activity)
        {
            if (!IsCarrierResident(activity) || !streetDirector || !streetDirector.carrierLeisure) return;
            streetDirector.carrierLeisure.Release(stow: false);
            stowedCarrierResident = null;
            FreeRoamEconomy.Instance.Data.maximeStaysOnCarrier = false;
            FreeRoamEconomy.Instance.Commit();
        }

        void ReturnCarrierCrew()
        {
            foreach (var member in carrierCrew)
                if (member.ally) member.ally.ArriveWithPlayer(member.position, member.rotation);
            carrierCrew.Clear();
        }

        internal static bool TryCarrierCrewSavePosition(MainHubFemaleSoldierCompanion ally, out Vector3 position)
        {
            if (streetDirector)
                foreach (var member in streetDirector.carrierCrew)
                    if (member.ally == ally)
                    {
                        position = member.position;
                        return true;
                    }
            position = default;
            return false;
        }
    }
}
