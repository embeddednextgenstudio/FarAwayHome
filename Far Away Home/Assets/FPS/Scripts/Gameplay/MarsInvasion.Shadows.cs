using System.Collections.Generic;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

namespace FarAwayHome.Gameplay
{
    internal sealed partial class MarsInvasion
    {
        internal const string ShadowsCheckpointKey = "FAH.Mission02.Checkpoint";
        internal const string ShadowsEvidenceKey = "FAH.Mission02.Evidence";
        internal const string ShadowsCompleteKey = "FAH.Mission02.MoonLead";


        enum ShadowsStage
        {
            Rooftop, Travel, Outpost, Briefing, EarthTransit, NewEden, Infiltration, Rescue,
            Kron, Hangar, Atmosphere, Orbit, MarsTransit, Debrief, Moon, Complete
        }

        static readonly (string Speaker, string Caption)[] ShadowsComms =
        {
            ("Maxime", "It's strange how quiet everything gets after something terrible happens."),
            ("Maximus", "Yesterday the sky was full of enemy ships. Today you can almost pretend it never happened."),
            ("Maxime", "The search team found Daniel's ID tag in the rubble. They're still looking for him."),
            ("Maximus", "Then we keep looking, too."),
            ("Maxime", "We left Earth to build something better. Why does war always follow us?"),
            ("Maximus", "I've seen people run into burning buildings to save strangers. Violence is something we're capable of. It isn't all we are."),
            ("Dr. Voss", "Maximus, Maxime, come to my outpost. I've traced the ships that attacked Meridian."),
            ("Maxime", "If they really came from Earth, why attack people who used to live there?"),
            ("Maximus", "Maybe they stopped seeing us as people. That doesn't mean we have to do the same."),
            ("Dr. Voss", "You're approaching the research base. Park outside the pressure door. The mechs know you're with me."),
            ("Maxime", "Those mechs are ours?"),
            ("Dr. Voss", "Mars defense units. They protect the people here. They only return fire if Earth forces attack."),
            ("Dr. Voss", "The flight recorder links the ships that attacked us to a pirate fleet operating out of Earth."),
            ("Dr. Voss", "My informant Kai traced it to New Eden. Find him, recover his intelligence, and get him home."),
            ("Maximus", "Find Kai, get the truth, get out. Understood."),
            ("Maxime", "I remember pictures of Earth when I was little. Blue oceans. Green forests."),
            ("Dr. Voss", "Kai's last signal came from New Eden, in Earth's industrial belt. The people there need our help."),
            ("Mechanic", "Kai fixed our water pumps. The pirates took him two nights ago. Check the old logistics center."),
            ("Mechanic", "If you go after them, keep the fighting away from the market. Families are sheltering here."),
            ("Maxime", "Too many guards. I'll cover the outside. Stay low and find Kai."),
            ("Kai", "Voss sent you? Good timing. They moved my data to the records room. We need it before we go."),
            ("", ""), // Reserved cue 21.
            ("", ""), // Reserved cue 22.
            ("Kai", "That's my jet. I knew they'd keep it. Too valuable to scrap."),
            ("Maxime", "Multiple contacts. They're coming after Kai!"),
            ("Maximus", "Stay together. Nobody gets left behind."),
            ("Kai", "Captain Kron. He controls the pirate network that attacked Mars."),
            ("Kai", "There's a rumor he visited a colony on Earth's Moon. I couldn't verify it before I was captured."),
            ("Maxime", "Then we follow the lead. If Kron is using that colony, I want proof before we make a move."),
            ("", ""), // Reserved cue 29.
        };

        ShadowsStage shadowsStage;
        Transform shadowsTarget, shadowsVoss, shadowsKai, shadowsMechanic;
        Transform shadowsRoof, shadowsOutpost, shadowsEarth, shadowsDepot, shadowsCell, shadowsData;
        Transform shadowsEvidence, shadowsHangar, shadowsFuel, shadowsApron, shadowsKaiJet;
        readonly List<Material> shadowsMaterials = new();
        GameObject shadowsMarsWorld, shadowsEarthWorld;
        FAHHoverbike shadowsBike;
        Transform shadowsWingBike;
        VehicleSeatPose shadowsWingSeat;
        readonly MountedVehicleCrew shadowsWingCrew = new();

        Vector3 shadowsCheckpoint;
        Quaternion shadowsFacing;
        int shadowsCue, shadowsCueEnd;
        float shadowsStageStart, shadowsNextLine;
        bool shadowsUsedCheckpoint, shadowsHaveData, shadowsHaveEvidence, shadowsKaiFree, shadowsRecoveryPending;
        bool shadowsEarthActive, shadowsHoldAlly;
        string shadowsObjective;
        Jetpack shadowsJetpack;
        float shadowsOriginalFlightFuel;

        void BeginShadowsOfEarth()
        {
            if (!PrepareOpeningActors())
                throw new System.InvalidOperationException("Mission 02 requires Maximus, Maxime, and the player camera.");

            group = new GameObject("Mission 02 - Shadows of Earth");
            group.transform.SetParent(transform, false);
            battleStart = Ground(Opening);
            raidCenter = battleStart;

            attackers = System.Array.Empty<Combatant>();
            EquipMissionCarbine();
            if (player.TryGetComponent(out shadowsJetpack))
            {
                shadowsOriginalFlightFuel = shadowsJetpack.ConsumeDuration;
                shadowsJetpack.TryUnlock();
                shadowsJetpack.ConsumeDuration = Mathf.Max(shadowsOriginalFlightFuel, 55f);
            }
            BuildShadowsMars();

            shadowsHaveEvidence = FreeRoamSession.Progress.evidence;
            var checkpoint = (ShadowsStage)FreeRoamSession.Progress.shadowsStage;
            shadowsUsedCheckpoint = checkpoint is ShadowsStage.Outpost or ShadowsStage.NewEden or
                ShadowsStage.Infiltration or ShadowsStage.Hangar or ShadowsStage.Debrief;
            if (checkpoint == ShadowsStage.Outpost)
            {
                ArriveShadowsOutpost();
                return;
            }
            if (checkpoint is ShadowsStage.NewEden or ShadowsStage.Infiltration or ShadowsStage.Hangar)
            {
                EnterShadowsEarth();
                if (checkpoint == ShadowsStage.NewEden) shadowsUsedCheckpoint = false;
                if (checkpoint == ShadowsStage.Infiltration) BeginShadowsInfiltration();
                if (checkpoint == ShadowsStage.Hangar)
                {
                    BeginShadowsInfiltration();
                    shadowsKaiFree = shadowsHaveData = true;
                    shadowsCell.gameObject.SetActive(false);
                    if (shadowsKai) shadowsKai.gameObject.SetActive(true);
                    BeginShadowsHangar();
                }
                return;
            }
            if (checkpoint == ShadowsStage.Debrief)
            {
                shadowsKaiFree = shadowsHaveData = true;
                ArriveShadowsDebrief();
                return;
            }

            SetShadowsCheckpoint(shadowsRoof.position, Quaternion.LookRotation(Vector3.right));
            MovePlayer(shadowsCheckpoint, shadowsFacing);
            PlaceShadowsCompanion(shadowsRoof.position - Vector3.forward * 1.4f, Vector3.right);
            TakeCamera();
            SetShadowsStage(ShadowsStage.Rooftop, null, "Listen to Maxime", 0, 7);
        }

        GameObject shadowsTravelMarkers;
        bool shadowsAllyAirborne;
        Transform shadowsAllyThrusters;
        internal bool ShadowsDriving => ShadowsActive && phase == Phase.Shadows &&
            shadowsStage == ShadowsStage.Travel && shadowsBike && shadowsBike.IsDriving;
        internal bool UsesShadowsWaypoint => ShadowsActive && phase == Phase.Shadows && !cinema && shadowsTarget;

        internal bool UsesShadowsHovercraft(FAHHoverbike bike) => ShadowsActive && bike == shadowsBike;

        bool CarrierVisitStage => ShadowsActive && phase == Phase.Shadows && shadowsStage == ShadowsStage.EarthTransit;
        bool CanVisitCarrierAfterBriefing => CarrierVisitStage && !cinema;

        internal static bool CarrierConversationUnlocked =>
            FreeRoamSession.Progress.vossBriefed ||
            FreeRoamSession.Progress.shadowsStage >= (int)ShadowsStage.NewEden ||
            FreeRoamSession.Progress.moonLead;

        bool ShadowsActive => chapter == FreeRoamSession.MissionChapter.ShadowsOfEarth;

        bool ShadowsEscortActive => ShadowsActive && phase == Phase.Dogfight;

        void SetShadowsStage(ShadowsStage stage, Transform target, string objective, int firstLine = 0, int endLine = 0)
        {
            if (shadowsStage == ShadowsStage.Outpost && stage != ShadowsStage.Outpost)
                ClearResidentDefense();
            shadowsStage = stage;
            shadowsTarget = target;
            shadowsObjective = objective;
            shadowsStageStart = Time.unscaledTime;
            shadowsCue = firstLine;
            shadowsCueEnd = endLine;
            shadowsNextLine = shadowsStageStart + .45f;
            StopStoryDialogue();
            activeSpeaker = activeSubtitle = null;
            subtitleUntil = 0f;
            SetPhase(Phase.Shadows);
        }

        void SetShadowsCheckpoint(Vector3 position, Quaternion facing)
        {
            shadowsCheckpoint = position;
            shadowsFacing = facing;
        }

        void SaveShadowsCheckpoint(ShadowsStage stage)
        {
            FreeRoamSession.Progress.hasShadows = true;
            FreeRoamSession.Progress.shadowsStage = (int)stage;
            FreeRoamSession.Progress.evidence = shadowsHaveEvidence;
            FreeRoamSession.PersistCampaign();
        }

        void TickShadowsOfEarth()
        {
            if (!player) return;
            if (player.IsDead)
            {
                shadowsRecoveryPending = true;
                return;
            }
            if (shadowsRecoveryPending)
            {
                ReleaseShadowsWingSeat();
                shadowsRecoveryPending = false;
                shadowsAlert = 0f;
                ClearShadowsPursuit();
                PlaceShadowsCompanion(shadowsCheckpoint - shadowsFacing * Vector3.right * 2f, shadowsFacing * Vector3.forward);
            }
            if (Time.timeScale <= 0f || FieldTerminal.CapturesInput || PhotoMode.IsActive) return;
            if (!cinema && shadowsVoss && NearShadows(shadowsVoss, 8f))
                Face(shadowsVoss, player.transform.position);
            if (shadowsEarthActive && !cinema && player.transform.position.y < NewEdenOrigin.y - 12f)
            {
                MovePlayer(shadowsCheckpoint, shadowsFacing);
                PlaceShadowsCompanion(shadowsCheckpoint + Vector3.left * 2f, Vector3.forward);
                if (shadowsKaiFree && shadowsKai) shadowsKai.position = shadowsCheckpoint + Vector3.right * 2f;
                ClearShadowsPursuit();
            }

            var keys = Keyboard.current;
            var pad = Gamepad.current;
            bool interact = keys?.eKey.wasPressedThisFrame == true || pad?.buttonWest.wasPressedThisFrame == true;
            bool skip = keys?.enterKey.wasPressedThisFrame == true || pad?.buttonSouth.wasPressedThisFrame == true;
            if (shadowsStage is ShadowsStage.Infiltration or ShadowsStage.Rescue &&
                (keys?.hKey.wasPressedThisFrame == true || pad?.dpad.down.wasPressedThisFrame == true))
            {
                shadowsHoldAlly = !shadowsHoldAlly;
                Announce(shadowsHoldAlly ? "Maxime is holding position" : "Maxime is following");
            }
            float age = Time.unscaledTime - shadowsStageStart;
            bool ready = (shadowsStage != ShadowsStage.Travel || CanPlayShadowsTravelCue()) &&
                TickShadowsComms();
            bool advance = ready || (skip && age > .9f);
            switch (shadowsStage)
            {
                case ShadowsStage.Rooftop:
                    FrameShadowsRooftop(age);
                    if (advance) BeginShadowsTravel();
                    break;
                case ShadowsStage.Travel:
                    TickShadowsTravel(ready);
                    if (shadowsStage != ShadowsStage.Travel) break;
                    if (Vector3.ProjectOnPlane(ShadowsGroundPoint - shadowsOutpost.position, Vector3.up)
                        .sqrMagnitude <= 110f * 110f) BuildShadowsOutpost();
                    if (!ready || ShadowsDriving || !player.IsGrounded) break;
                    if (AtShadowsLandingPad()) ArriveShadowsOutpost(true);
                    else if ((ShadowsGroundPoint - shadowsOutpost.position).sqrMagnitude <= 15f * 15f &&
                             Mathf.Abs(ShadowsGroundPoint.y - shadowsOutpost.position.y) <= 3f)
                        ArriveShadowsOutpost();
                    break;
                case ShadowsStage.Outpost:
                    TickShadowsCompanion();
                    TickShadowsBaseDefense();
                    if (ready && interact && NearShadows(shadowsVoss, 4f)) BeginShadowsBriefing();
                    break;
                case ShadowsStage.Briefing:
                    Face(shadowsVoss, cinema.transform.position);
                    FrameShadows(shadowsVoss.position + Vector3.up * 1.45f,
                        shadowsVoss.position + new Vector3(.65f, 1.7f, -3.1f), 42f);
                    if (advance)
                    {
                        ReleaseCamera();
                        FreeRoamSession.Progress.vossBriefed = true;
                        FreeRoamSession.PersistCampaign();
                        SetShadowsStage(ShadowsStage.EarthTransit, shadowsApron, "Board the interceptor at the outpost hangar");
                    }
                    break;
                case ShadowsStage.EarthTransit:
                    if (cinema)
                    {
                        if (skip && age > .9f) EnterShadowsEarth();
                        else if (shadowsEarthApproach)
                        {
                            if (TickShadowsEarthApproach()) EnterShadowsEarth();
                        }
                        else
                        {
                            TickShadowsTransit(age, false);
                            if (ready && age >= 7f) StartShadowsEarthApproach();
                        }
                    }
                    else
                    {
                        TickShadowsCompanion();
                        bool carrierVisit = keys?.rKey.wasPressedThisFrame == true || pad?.dpad.right.wasPressedThisFrame == true;
                        if (NearShadows(shadowsApron, 6f) && interact) StartShadowsTransit(false);
                        else if (NearShadows(shadowsApron, 9f) && carrierVisit)
                            FastFlight(player, CarrierSite);
                    }
                    break;
                case ShadowsStage.NewEden:
                    TickShadowsCompanion();
                    if (NearShadows(shadowsMechanic, 4f) && interact)
                    {
                        BeginShadowsInfiltration();
                        SetShadowsDialogue(17, 20);
                    }
                    else if (interact && !shadowsWaterRepaired && NearShadows(shadowsFuel, 3f))
                        RepairShadowsWaterPump();
                    break;
                case ShadowsStage.Infiltration:
                    TickShadowsGuards();
                    TickShadowsCompanion();
                    if (interact && NearShadows(shadowsEvidence, 3f) && !shadowsHaveEvidence)
                        TakeShadowsEvidence();
                    else if (interact && NearShadows(shadowsCell, 4f)) RescueShadowsKai();
                    else if (interact) TrySubdueShadowsGuard();
                    break;
                case ShadowsStage.Rescue:
                    TickShadowsGuards();
                    TickShadowsCompanion();
                    TickShadowsKai();
                    if (interact && NearShadows(shadowsEvidence, 3f) && !shadowsHaveEvidence)
                        TakeShadowsEvidence();
                    else if (interact && NearShadows(shadowsData, 3.5f))
                    {
                        shadowsHaveData = true;
                        BeginShadowsHangar();
                    }
                    else if (interact) TrySubdueShadowsGuard();
                    break;
                case ShadowsStage.Hangar:
                    TickShadowsCompanion();
                    TickShadowsKai();
                    if (interact && NearShadows(shadowsHangar, 7f)) BeginShadowsAirEscape();
                    break;
                case ShadowsStage.MarsTransit:
                    TickShadowsTransit(age, true);
                    if (age >= 7f || (skip && age > .9f)) ArriveShadowsDebrief();
                    break;
                case ShadowsStage.Debrief:
                    if (cinema)
                    {
                        FrameShadows(shadowsKai.position + Vector3.up * 1.48f,
                            shadowsKai.position + new Vector3(.7f, 1.68f, -3.45f), 48f);
                        if (advance) CompleteShadowsOfEarth();
                    }
                    else if (interact && NearShadows(shadowsVoss, 4.5f)) BeginShadowsDebriefScene();
                    break;
            }
        }

        Vector3 ShadowsGroundPoint => shadowsBike && shadowsBike.IsDriving
            ? shadowsBike.transform.position : player.transform.position;

        bool NearShadows(Transform target, float meters) => target &&
            (target.position - ShadowsGroundPoint).sqrMagnitude <= meters * meters;

        void SetShadowsDialogue(int first, int end)
        {
            shadowsCue = first;
            shadowsCueEnd = end;
            shadowsNextLine = Time.unscaledTime + .5f;
        }

        bool TickShadowsComms()
        {
            float now = Time.unscaledTime;
            if (now < shadowsNextLine || now < subtitleUntil) return false;
            if (shadowsCue >= shadowsCueEnd) return true;
            int index = shadowsCue++;
            var line = ShadowsComms[index];
            var audio = Resources.Load<AudioClip>($"InvasionDialogue/shadows_{index:00}");
            Transform actor = line.Speaker switch
            {
                "Maxime" => may, "Kai" => shadowsKai, "Mechanic" => shadowsMechanic,
                "Dr. Voss" when shadowsStage is ShadowsStage.Outpost or ShadowsStage.Briefing or ShadowsStage.Debrief => shadowsVoss,
                _ => null
            };
            Speak(null, line.Speaker, line.Caption, ally: line.Speaker == "Maxime", actor: actor, recordedTake: audio);
            shadowsNextLine = subtitleUntil + .22f;
            return false;
        }

        void FrameShadowsRooftop(float age)
        {
            var focus = shadowsRoof.position + Vector3.up * 1.14f - Vector3.forward * .7f;
            Vector3 offset = age < 4f ? new Vector3(-8f, 4.6f, -6.3f) : new Vector3(3.7f, 1.1f, 4.5f);
            FrameShadows(focus, focus + offset, age < 4f ? 65f : 49f);
        }

        void FrameShadows(Vector3 focus, Vector3 cameraPoint, float fov)
        {
            if (!cinema) return;
            Vector3 delta = cameraPoint - focus;
            if (Physics.Raycast(focus, delta.normalized, out var obstruction, delta.magnitude,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                cameraPoint = focus + delta.normalized * Mathf.Max(.65f, obstruction.distance - .18f);
            cinema.fieldOfView = fov;
            cinema.transform.SetPositionAndRotation(cameraPoint, Quaternion.LookRotation(focus - cameraPoint));
        }

        void PlaceShadowsCompanion(Vector3 point, Vector3 direction)
        {
            if (!may) return;
            if (mayAgent) mayAgent.enabled = false;
            if (mayAI) mayAI.enabled = false;
            may.SetPositionAndRotation(point, Quaternion.LookRotation(Vector3.ProjectOnPlane(direction, Vector3.up)));
            BeginMayCombatMotion();
        }

        void TickShadowsCompanion()
        {
            if (!may || !player || (shadowsBike && shadowsBike.IsDriving) ||
                (may.TryGetComponent<CompanionBedSleep>(out var home) && home.VehicleSeated) ||
                (shadowsHoldAlly && shadowsStage is ShadowsStage.Infiltration or ShadowsStage.Rescue)) return;
            FollowShadowsActor(may, player.transform.position, 6f, 3.5f, mayCombatMotion);
        }

        void TickShadowsKai()
        {
            if (!shadowsKaiFree || !shadowsKai) return;
            Vector3 target = player.transform.position + player.transform.right;
            float pace = (target - shadowsKai.position).sqrMagnitude > 7f * 7f ? 3.7f : 1.65f;
            FollowShadowsActor(shadowsKai, target, pace, 2.4f, null);
        }

        void FollowShadowsActor(Transform actor, Vector3 target, float speed, float gap, InvasionCombatMotion motion)
        {
            var locomotion = actor.GetComponent<PenalColonyActor>();
            if (locomotion) locomotion.Hold();
            Vector3 delta = Vector3.ProjectOnPlane(target - actor.position, Vector3.up);
            float distance = delta.magnitude;
            if (distance < gap) return;
            Vector3 next = actor.position + delta.normalized * Mathf.Min(distance - gap, speed * Time.deltaTime);
            if (distance > 22f)
            {
                Vector3 safe = Ground(target - delta.normalized * gap);
                if (!Physics.CheckCapsule(safe + Vector3.up * .45f, safe + Vector3.up * 1.5f, .3f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) actor.position = safe;
                return;
            }
            if (Physics.SphereCast(actor.position + Vector3.up * .9f, .25f, delta.normalized, out _,
                Mathf.Max(.26f, (next - actor.position).magnitude), Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore)) return;
            Quaternion heading = Quaternion.LookRotation(delta);
            actor.rotation = Quaternion.RotateTowards(actor.rotation, heading, 450f * Time.deltaTime);
            if (Quaternion.Angle(actor.rotation, heading) > 24f) return;
            if (!CityStreet.LocalGround(actor, next, .43f, .85f, out var foot)) return;
            actor.position = foot;
            if (locomotion) locomotion.SetLocomotion(speed);
            if (motion) motion.Step(InvasionCombatMotion.Pose.Run);
        }

        void BeginShadowsTravel()
        {
            ReleaseCamera();
            Physics.SyncTransforms();
            if (!TryFindShadowsDeparture(out var road, out var heading))
            {
                Debug.LogWarning("Mission 02: No clear access lane. Using outpost transport.", this);
                ArriveShadowsOutpost();
                Announce("Outpost transport · Voss's pressure door");
                return;
            }

            Vector3 direction = heading * Vector3.forward;
            CityStreet.LocalGround(group.transform, road - direction * 3f, 1.2f, 1.2f, out var foot);
            CityStreet.LocalGround(group.transform, road + heading * Vector3.right * 3f, 1.2f, 1.2f, out var wing);
            MovePlayer(foot, heading);
            SetShadowsCheckpoint(foot, heading);
            PlaceShadowsCompanion(wing, direction);
            var prefab = InvasionTransportAsset.LoadTandem();
            if (prefab)
            {
                shadowsBike = Instantiate(prefab, road + Vector3.up * prefab.HoverHeight,
                    heading, shadowsMarsWorld.transform);
                shadowsBike.TopSpeed = Mathf.Max(shadowsBike.TopSpeed, 22f);
                shadowsBike.ConfigureInvasionBoarding(this, player.GetComponent<PlayerInputHandler>());
            }
            if (prefab)
            {
                shadowsWingBike = InvasionTransportAsset.BuildTandemShell(prefab, shadowsMarsWorld.transform, "Maxime's hovercraft");
                shadowsWingBike.SetPositionAndRotation(may.position + heading * new Vector3(3.2f, 1f, 1.8f), heading);
                shadowsWingSeat = InvasionTransportAsset.CopySeat(prefab, prefab.DriverSeat, shadowsWingBike);
            }
            SetShadowsStage(ShadowsStage.Travel, shadowsBike ? shadowsBike.transform : shadowsOutpost,
                shadowsBike ? "Board the hovercraft at the ground-level pickup" : "Reach Voss's research base", 7, 10);
        }

        bool CanPlayShadowsTravelCue()
        {
            if (shadowsCue == 7)
            {
                // Start the exchange once the player sets out. Small moves around the pickup
                // should leave time to board, and altitude alone does not count as departure.
                float departureDistance = ShadowsDriving ? 6f : 20f;
                return Vector3.ProjectOnPlane(ShadowsGroundPoint - shadowsCheckpoint, Vector3.up)
                    .sqrMagnitude >= departureDistance * departureDistance || AtShadowsLandingPad();
            }

            // Give Voss time to call in before the parking or landing handoff.
            return shadowsCue != 9 || AtShadowsLandingPad() ||
                Vector3.ProjectOnPlane(ShadowsGroundPoint - shadowsOutpost.position, Vector3.up)
                    .sqrMagnitude <= 40f * 40f;
        }

        void TickShadowsTravel(bool dialogueFinished)
        {
            if (!ShadowsDriving)
            {
                ReleaseShadowsWingSeat(resumeMotion: true);
                TickShadowsAirApproach();
                if (shadowsAllyAirborne && !player.IsGrounded)
                {
                    shadowsTarget = shadowsApron;
                    shadowsObjective = "Land at Voss's outpost";
                }
                else if (shadowsBike &&
                    Vector3.ProjectOnPlane(player.transform.position - shadowsBike.transform.position, Vector3.up)
                        .sqrMagnitude < 12f * 12f)
                {
                    shadowsTarget = shadowsBike.transform;
                    shadowsObjective = "Board the hovercraft";
                }
                else
                {
                    shadowsTarget = shadowsOutpost;
                    shadowsObjective = "Voss's pressure door";
                }
                if (!shadowsAllyAirborne) TickShadowsCompanion();
                return;
            }
            if (shadowsAllyThrusters) shadowsAllyThrusters.gameObject.SetActive(false);
            shadowsAllyAirborne = false;
            var rider = shadowsBike.transform;
            var routePoint = shadowsVossRoute[shadowsVossRouteStep];
            if (Vector3.ProjectOnPlane(rider.position - routePoint.position, Vector3.up).sqrMagnitude <= 9f * 9f)
            {
                if (shadowsVossRouteStep < shadowsVossRoute.Length - 1)
                    routePoint = shadowsVossRoute[++shadowsVossRouteStep];
                else if (dialogueFinished)
                {
                    ArriveShadowsOutpost(viaRoad: true);
                    return;
                }
            }
            shadowsTarget = routePoint;
            shadowsObjective = shadowsVossRouteStep == shadowsVossRoute.Length - 1
                ? "Park outside Voss's base" : "Follow the beacons to Voss's base";
            if (!shadowsWingBike) return;
            if (!shadowsWingCrew.PassengerCompanion && shadowsWingSeat.Seat && MountedVehicleCrew.CanBoard(mayAI, invited: true))
            {
                EndMayCombatMotion();
                shadowsWingCrew.Board(null, default, shadowsWingSeat, may.position, invitedPassenger: mayAI);
            }
            Vector3 target = rider.position - rider.forward * 8f + rider.right * 3.5f;
            if (CityStreet.LocalGround(shadowsWingBike, target, .7f, 3f, out var foot)) target.y = foot.y + 1.15f;
            if ((target - shadowsWingBike.position).sqrMagnitude > 55f * 55f)
                shadowsWingBike.position = target;
            Vector3 delta = target - shadowsWingBike.position;
            if (delta.sqrMagnitude > .6f)
            {
                float pace = Mathf.Clamp(delta.magnitude * 2f, 5f, 27f);
                Vector3 next = Vector3.MoveTowards(shadowsWingBike.position, target, pace * Time.deltaTime);
                Vector3 step = next - shadowsWingBike.position;
                if (!Physics.SphereCast(shadowsWingBike.position, .45f, step.normalized, out _,
                    step.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    shadowsWingBike.position = next;
                Vector3 travel = Vector3.ProjectOnPlane(delta, Vector3.up);
                var heading = travel.sqrMagnitude > 1f ? Quaternion.LookRotation(travel) : rider.rotation;
                shadowsWingBike.rotation = Quaternion.RotateTowards(shadowsWingBike.rotation, heading, 105f * Time.deltaTime);
            }
            shadowsWingCrew.UpdateSeating();
        }

        void ReleaseShadowsWingSeat(bool resumeMotion = false)
        {
            if (!shadowsWingBike || !shadowsWingCrew.PassengerCompanion) return;
            shadowsWingCrew.Exit(shadowsWingBike, shadowsWingBike.TransformPoint(new Vector3(1.7f, -.7f, -.35f)));
            if (resumeMotion) BeginMayCombatMotion();
        }

        void TickShadowsAirApproach()
        {
            if (!may || !shadowsJetpack) return;
            if (shadowsJetpack.IsThrusting) shadowsAllyAirborne = true;
            if (!shadowsAllyAirborne) return;

            if (!shadowsAllyThrusters)
            {
                shadowsAllyThrusters = ShadowsMarker(may, "Maxime's flight pack exhaust", new Vector3(0f, .8f, -.25f));
                for (int side = -1; side <= 1; side += 2)
                {
                    ShadowsPart(shadowsAllyThrusters, "Thruster plume", new Vector3(side * .16f, 0f, -.045f),
                        new Vector3(.075f, .55f, .075f), shadowsSignal, false, PrimitiveType.Capsule);
                }
            }

            var target = player.transform.position - player.transform.right * 2.8f - player.transform.forward * 3f;
            if (player.IsGrounded) target = Ground(target);
            else target.y += .35f;
            Vector3 step = Vector3.ClampMagnitude(target - may.position, 16f * Time.deltaTime);
            var torso = may.position + Vector3.up * .94f;
            if (step.sqrMagnitude > .00001f && !Physics.SphereCast(torso, .34f, step.normalized,
                out _, step.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                may.position += step;
            Face(may, player.transform.position + player.transform.forward * 8f);
            if (player.IsGrounded && Mathf.Abs(target.y - may.position.y) < .3f) shadowsAllyAirborne = false;
            shadowsAllyThrusters.gameObject.SetActive(shadowsAllyAirborne);
        }

        void ArriveShadowsOutpost(bool viaLandingPad = false, bool viaRoad = false)
        {
            BuildShadowsOutpost();
            if (shadowsBike && shadowsBike.IsDriving) shadowsBike.Exit();
            if (shadowsTravelMarkers) shadowsTravelMarkers.SetActive(false);
            if (shadowsAllyThrusters) shadowsAllyThrusters.gameObject.SetActive(false);
            shadowsAllyAirborne = false;
            ReleaseShadowsWingSeat();
            if (shadowsWingBike) shadowsWingBike.gameObject.SetActive(false);
            Vector3 foot = viaLandingPad || viaRoad ? Ground(player.transform.position) :
                Ground(shadowsOutpost.position + Vector3.back * 5f);
            if (!viaLandingPad && CityStreet.LocalGround(player.transform, foot, 6f, 4f, out var approach))
                foot = approach;
            MovePlayer(foot, Quaternion.identity);
            Vector3 companionFoot = foot + Vector3.left * 2f;
            PlaceShadowsCompanion(CityStreet.LocalGround(player.transform, companionFoot, 3f, 7f, out var companionGround)
                ? companionGround : Ground(companionFoot), Vector3.forward);
            SetShadowsCheckpoint(foot, Quaternion.identity);
            SaveShadowsCheckpoint(ShadowsStage.Outpost);
            int firstLine = shadowsUsedCheckpoint || shadowsStage == ShadowsStage.Travel ? 10 : 9;
            SetShadowsStage(ShadowsStage.Outpost, shadowsVoss, "Enter the research base and report to Dr. Voss", firstLine, 12);
            if (shadowsUsedCheckpoint) Announce("MISSION 02 · Checkpoint restored");
            shadowsUsedCheckpoint = false;
        }

        void BeginShadowsBriefing()
        {
            TakeCamera();
            SetShadowsStage(ShadowsStage.Briefing, shadowsVoss, "Voss's flight-recorder briefing", 12, 15);
        }

        void TakeShadowsEvidence()
        {
            shadowsHaveEvidence = true;
            shadowsEvidence.gameObject.SetActive(false);
            FreeRoamSession.Progress.evidence = true;
            FreeRoamSession.PersistCampaign();
            Announce("Optional evidence recovered · Pirate supply records");
        }

        void CompleteShadowsOfEarth()
        {
            ReleaseCamera();
            FreeRoamSession.Progress.hasShadows = false;
            FreeRoamSession.Progress.shadowsStage = 0;
            FreeRoamSession.Progress.evidence = false;
            FreeRoamSession.Progress.moonLead = true;
            FreeRoamSession.PersistCampaign();
            SetShadowsStage(ShadowsStage.Complete, null, null);
            ResumeMarsAfterShadows();
        }

        void ResumeMarsAfterShadows()
        {
            Vector3 arrival = shadowsApron ? shadowsApron.position : player.transform.position;
            Quaternion facing = Quaternion.LookRotation(Vector3.forward);
            EndMayCombatMotion();
            ReleaseShadows();
            group = null;
            if (mission)
            {
                mission.enabled = false;
                if (mission.TryGetComponent<HomecomingWaypointHUD>(out var hud)) hud.enabled = false;
            }
            mission = null;
            shadowsEarthActive = false;
            chapter = FreeRoamSession.MissionChapter.FullMission;
            MovePlayer(arrival, facing);
            player.ResetEarthGrounding();
            if (may)
            {
                if (mayAI)
                {
                    mayAI.ArriveWithPlayer(arrival + Vector3.left * 2f, facing);
                    mayAI.enabled = mayAIEnabled;
                }
                else may.SetPositionAndRotation(arrival + Vector3.left * 2f, facing);
            }
            SetPhase(Phase.Patrol);
            nextRaid = Time.time + 95f;
            var session = GetComponent<FreeRoamSession>();
            if (session) session.ResumeFreeRoamAfterShadows();
        }

        bool ShadowsObjective(out Transform point, out string label)
        {
            point = shadowsTarget;
            label = shadowsObjective;
            return point && !cinema;
        }

        void DrawShadowsMission()
        {
            if (FieldTerminal.CapturesInput || PhotoMode.IsActive) return;
            DrawVoiceCaption();
            if (HasStoryCaption || CarrierSuiteConversation.CapturesInput) return;
            if (CanVisitCarrierAfterBriefing && !freeJet && NearShadows(shadowsApron, 9f))
                ReadableGameText.DrawNotice("R / D-pad Right · Visit the carrier", .80f);
            if (cinema)
            {
                if (Time.unscaledTime - shadowsStageStart > .9f)
                    ReadableGameText.DrawNotice("Enter / A · Skip", .15f);
                return;
            }
            bool canInteract = NearShadows(shadowsTarget, shadowsStage == ShadowsStage.Hangar ? 7f : 4.5f) &&
                shadowsStage is ShadowsStage.Outpost or ShadowsStage.NewEden or ShadowsStage.Infiltration or
                    ShadowsStage.Rescue or ShadowsStage.Hangar or ShadowsStage.Debrief or ShadowsStage.EarthTransit;
            if (!canInteract) DrawInvasionWaypoint(showLabel: Time.unscaledTime - shadowsStageStart < 5f);
            if (shadowsStage is ShadowsStage.Infiltration or ShadowsStage.Rescue && shadowsAlert > .12f)
                ReadableGameText.DrawNotice(shadowsAlert >= .99f ? "Pirates alerted" : $"Suspicion {Mathf.CeilToInt(shadowsAlert * 100f)}%", .29f);
            if (Time.unscaledTime < announcementUntil && !string.IsNullOrEmpty(announcement))
                ReadableGameText.DrawNotice(announcement, .60f);
            if (canInteract)
                ReadableGameText.DrawNotice("E / X · " + shadowsObjective, .73f);
            else if (shadowsStage == ShadowsStage.NewEden && !shadowsWaterRepaired && NearShadows(shadowsFuel, 3f))
                ReadableGameText.DrawNotice("E / X · Repair the market water pump", .73f);
            else if (shadowsStage is ShadowsStage.Infiltration or ShadowsStage.Rescue)
            {
                if (!shadowsHaveEvidence && NearShadows(shadowsEvidence, 3f))
                    ReadableGameText.DrawNotice("E / X · Recover pirate supply records", .73f);
                else if (FindShadowsTakedown() != null)
                    ReadableGameText.DrawNotice("E / X · Silent takedown", .73f);
            }
        }
    }
}
