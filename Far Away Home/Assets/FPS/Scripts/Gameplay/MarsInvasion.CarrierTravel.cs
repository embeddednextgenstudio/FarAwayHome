using System.Collections.Generic;
using Unity.FPS.Game;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    internal sealed partial class MarsInvasion
    {
        Transform travelCarrier, carrierShuttleDeck, hangarLeft, hangarRight, hangarAirlock, hangarArrival;
        Transform hatchLeft, hatchRight;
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
            freeJet.rotation = carrierShuttleDeck.rotation;
            float lowest = float.PositiveInfinity;
            foreach (var renderer in freeJet.GetComponentsInChildren<Renderer>())
                if (renderer.enabled && renderer is MeshRenderer or SkinnedMeshRenderer)
                    lowest = Mathf.Min(lowest, renderer.bounds.min.y);
            shuttleTouchdownHeight = float.IsPositiveInfinity(lowest) ? .5f : Mathf.Max(.12f, freeJet.position.y - lowest + .06f);
            freeJet.rotation = shuttleApproachFacing;
            if (parkedShuttleCollider) parkedShuttleCollider.enabled = false;
            shuttleApproachTime = 0f;
            shuttleNeedsCrewRepair = freeAsteroids && freeAsteroids.BeginCarrierShieldService();
            shuttleDocking = true;
            return true;
        }

        bool EnsureTravelCarrier()
        {
            if (travelCarrier && carrierShuttleDeck) return true;
            var carrierRoot = new GameObject("Crew carrier").transform;
            carrierRoot.SetParent(freeOrbit.transform, true);
            carrierRoot.SetPositionAndRotation(freeJet.position + freeJet.forward * 288f + freeJet.right * 64f,
                Quaternion.Euler(0f, freeJet.eulerAngles.y, 0f));
            var hull = MakeCarrierHull(carrierRoot, 255f);
            if (!hull)
            {
                Destroy(carrierRoot.gameObject);
                return false;
            }

            var renderers = hull.GetComponentsInChildren<MeshRenderer>();
            if (renderers.Length == 0)
            {
                Destroy(carrierRoot.gameObject);
                return false;
            }
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            foreach (var collider in hull.GetComponentsInChildren<Collider>(true)) collider.enabled = false;

            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            if (!lit || !unlit)
            {
                Destroy(carrierRoot.gameObject);
                return false;
            }

            shuttleDeckMaterial = HangarSurface("ServiceDeck", lit, new Color(.13f, .17f, .22f), new Vector2(12f, 18f));
            hangarPanelMaterial = HangarSurface("PressureWall", lit, new Color(.19f, .24f, .29f), new Vector2(10f, 3f));
            freeOrbitAssets.Add(hangarPanelMaterial);
            shuttleMarkerMaterial = new Material(unlit) { color = new Color(.38f, .89f, 1f) };
            freeOrbitAssets.Add(shuttleDeckMaterial);
            freeOrbitAssets.Add(shuttleMarkerMaterial);
            hangarStructureMaterial = new Material(lit) { color = new Color(.26f, .32f, .37f) };
            freeOrbitAssets.Add(hangarStructureMaterial);

            carrierShuttleDeck = new GameObject("Shuttle flight deck").transform;
            carrierShuttleDeck.SetParent(carrierRoot, false);
            var deckCenter = bounds.center;
            deckCenter.y = bounds.max.y + .15f;
            carrierShuttleDeck.position = deckCenter;
            SetRenderLayer(carrierRoot, OrbitalLayer);
            CarrierDeckBlock("Load-bearing hangar deck", new Vector3(0f, -1.15f, 0f), new Vector3(58f, 2.3f, 94f), shuttleDeckMaterial, true);
            CarrierDeckBlock("Hangar pressure roof", new Vector3(0f, 23f, 0f), new Vector3(58f, 2f, 94f), hangarPanelMaterial, true);
            CarrierDeckBlock("Hangar aft bulkhead port", new Vector3(-4.95f, 11f, 46f), new Vector3(48.10f, 22f, 2f), hangarPanelMaterial, true);
            CarrierDeckBlock("Hangar aft bulkhead starboard", new Vector3(26.25f, 11f, 46f), new Vector3(5.5f, 22f, 2f), hangarPanelMaterial, true);
            CarrierDeckBlock("Hangar bulkhead above airlock", new Vector3(21.3f, 13.5f, 46f), new Vector3(4.4f, 17f, 2f), hangarPanelMaterial, true);
            CarrierDeckBlock("Airlock rear seal", new Vector3(21.3f, 2.5f, 47.15f), new Vector3(4.4f, 5f, .45f), hangarStructureMaterial, true);
            foreach (int side in new[] { -1, 1 })
            {
                CarrierDeckBlock("Hangar side pressure wall", new Vector3(side * 28f, 11f, 0f), new Vector3(2f, 22f, 94f), hangarPanelMaterial, true);
                CarrierDeckBlock("Hull tie-in", new Vector3(side * 22f, -5.35f, 0f), new Vector3(5f, 10f, 75f), shuttleDeckMaterial);
                CarrierDeckBlock("Flight door pocket", new Vector3(side * 32f, 11f, -46f), new Vector3(8f, 22f, 4f), hangarPanelMaterial);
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

            hangarLeft = CarrierDeckBlock("Port hangar door", Vector3.zero, new Vector3(27f, 22f, 1.7f), hangarPanelMaterial, true);
            hangarRight = CarrierDeckBlock("Starboard hangar door", Vector3.zero, new Vector3(27f, 22f, 1.7f), hangarPanelMaterial, true);
            var doorEmitter = new GameObject("Hangar door motor audio").transform;
            doorEmitter.SetParent(carrierShuttleDeck, false);
            doorEmitter.localPosition = new Vector3(0f, 4f, -44f);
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
            hangarService = carrierShuttleDeck.gameObject.AddComponent<CarrierHangarService>();
            hangarService.Install(OrbitalLayer, hangarStructureMaterial);
            travelCarrier = carrierRoot;
            carrierHullGuard = hull;
            return true;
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
            hangarLeft.localPosition = new Vector3(-extent, 11f, -46f);
            hangarRight.localPosition = new Vector3(extent, 11f, -46f);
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

        bool TickCarrierShuttle()
        {
            if (!shuttleDocking && !shuttleLaunching) return false;
            if (Time.timeScale <= 0f || PhotoMode.IsActive) return true;
            shuttleApproachTime += Time.deltaTime;
            var exhaust = freeJet.GetComponent<FreeJetThrusters>();
            var deck = carrierShuttleDeck;
            if (shuttleDocking)
            {
                float t = Mathf.Clamp01(shuttleApproachTime / 10f);
                var staging = deck.position - deck.forward * 92f + Vector3.up * (shuttleTouchdownHeight + 4f);
                var touchdown = deck.position + Vector3.up * shuttleTouchdownHeight;
                Vector3 position = t < .40f
                    ? Vector3.Lerp(shuttleApproachOrigin, staging, Mathf.SmoothStep(0f, 1f, t / .40f))
                    : Vector3.Lerp(staging, touchdown, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.40f, .82f, t)));
                SetHangarDoor(Mathf.Min(Mathf.InverseLerp(.12f, .40f, t), 1f - Mathf.InverseLerp(.82f, 1f, t)));
                freeJet.SetPositionAndRotation(position, Quaternion.Slerp(shuttleApproachFacing, deck.rotation, Mathf.Clamp01(t * 3f)));
                if (exhaust) exhaust.Throttle = Mathf.Lerp(.64f, 0f, Mathf.InverseLerp(.4f, .82f, t));
                FrameCarrierShuttle(t >= .67f);
                if (t >= 1f)
                {
                    shuttleDocking = false;
                    SciFiSoundBank.PlayAt(freeJet, SciFiSoundBank.Cue.Landing, .63f, 45f);
                    DisembarkInHangar();
                }
            }
            else
            {
                float t = Mathf.Clamp01(shuttleApproachTime / 6f);
                SetHangarDoor(Mathf.Min(Mathf.InverseLerp(0f, .23f, t), 1f - Mathf.InverseLerp(.82f, 1f, t)));
                float forward = Mathf.InverseLerp(.23f, 1f, t);
                freeJet.SetPositionAndRotation(shuttleApproachOrigin - deck.forward * (forward * forward * 174f) +
                    Vector3.up * (forward * 10f), deck.rotation * Quaternion.Euler(0f, 180f, 0f));
                if (exhaust) exhaust.Throttle = Mathf.Lerp(0f, .95f, forward);
                FrameCarrierShuttle(forward < .55f);
                if (t >= 1f)
                {
                    shuttleLaunching = false;
                    freeJetYaw = freeJet.eulerAngles.y;
                    freeJetPitch = 0f;
                    freeJetSpeed = 55f;
                    freeJetStart = Time.unscaledTime;
                }
            }
            return true;
        }

        void FrameCarrierShuttle(bool inside)
        {
            var offset = inside ? freeJet.right * 8f - freeJet.forward * 13f + Vector3.up * 5f :
                freeJet.right * 22f - freeJet.forward * 33f + Vector3.up * 12f;
            cinema.transform.SetPositionAndRotation(freeJet.position + offset,
                Quaternion.LookRotation(freeJet.forward * 16f - offset));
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
            shuttleApproachTime = 0f;
            if (parkedShuttleCollider) parkedShuttleCollider.enabled = false;
            if (hangarService) hangarService.SetShuttleParked(false, null);
            if (freeAsteroids) freeAsteroids.EndCarrierShieldService(false);
            shuttleLaunching = true;
            SciFiSoundBank.PlayAt(freeJet, SciFiSoundBank.Cue.Launch, .58f, 60f);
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
