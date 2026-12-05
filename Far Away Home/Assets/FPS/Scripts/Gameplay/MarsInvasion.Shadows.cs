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
            ("Dr. Voss", "You're approaching the western gate. Try not to hit anything expensive."),
            ("Maxime", "Is that a dinosaur?"),
            ("Dr. Voss", "A reconstructed sauropod. It's a sanctuary. After everything we've lost, I thought we ought to preserve something."),
            ("Dr. Voss", "The flight recorder links the ships that attacked us to a pirate fleet operating out of Earth."),
            ("Dr. Voss", "My informant Kai traced it to New Eden. Find him, recover his intelligence, and get him home."),
            ("Maximus", "Find Kai, get the truth, get out. Understood."),
            ("Maxime", "I remember pictures of Earth when I was little. Blue oceans. Green forests."),
            ("Dr. Voss", "Kai's last signal came from the industrial district. The people down there aren't your enemy."),
            ("Mechanic", "Kai fixed our water pumps. The pirates took him two nights ago. Check the old logistics center."),
            ("Mechanic", "If you go after them, keep the fighting away from the market. Families are sheltering here."),
            ("Maxime", "Too many guards. I'll cover the outside. Stay low and find Kai."),
            ("Kai", "Voss sent you? I thought the old man had forgotten about me. My data's in their records room. We need it before we go."),
            ("Lieutenant", "The informant has escaped. Two outsiders helped him. We believe they're from Mars."),
            ("Captain Kron", "A frightened settlement pays tribute. A destroyed one pays nothing. Recover the data. Leave the settlement alone for now."),
            ("Kai", "That's my jet. I knew they'd keep it. Too valuable to scrap."),
            ("Maxime", "Multiple contacts. They're coming after Kai!"),
            ("Maximus", "Stay together. Nobody gets left behind."),
            ("Kai", "Captain Kron. He controls the pirate network that attacked Mars."),
            ("Kai", "There's a rumor he visited a colony on Earth's Moon. I couldn't verify it before I was captured."),
            ("Maxime", "Then we follow the lead. If Kron is using that colony, I want proof before we make a move."),
            ("Captain Kron", "Prepare the next shipment. We have work to do."),
        };

        ShadowsStage shadowsStage;
        Transform shadowsTarget, shadowsVoss, shadowsKai, shadowsMechanic, shadowsKron, shadowsLieutenant;
        Transform shadowsRoof, shadowsOutpost, shadowsEarth, shadowsDepot, shadowsCell, shadowsData;
        Transform shadowsEvidence, shadowsHangar, shadowsFuel, shadowsApron, shadowsMoon, shadowsKaiJet;
        readonly List<Material> shadowsMaterials = new();
        GameObject shadowsMarsWorld, shadowsEarthWorld, shadowsKronWorld;
        FAHHoverbike shadowsBike;
        Transform shadowsWingBike;

        Vector3 shadowsCheckpoint;
        Quaternion shadowsFacing;
        int shadowsCue, shadowsCueEnd;
        float shadowsStageStart, shadowsNextLine;
        bool shadowsUsedCheckpoint, shadowsHaveData, shadowsHaveEvidence, shadowsKaiFree, shadowsRecoveryPending;
        bool shadowsEarthActive, shadowsHoldAlly;
        string shadowsObjective;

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
            if (player.TryGetComponent<Jetpack>(out var jetpack)) jetpack.TryUnlock();
            BuildShadowsMars();

            shadowsHaveEvidence = PlayerPrefs.GetInt(ShadowsEvidenceKey) == 1;
            var checkpoint = (ShadowsStage)PlayerPrefs.GetInt(ShadowsCheckpointKey, 0);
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
        internal bool ShadowsDriving => ShadowsActive && phase == Phase.Shadows &&
            shadowsStage == ShadowsStage.Travel && shadowsBike && shadowsBike.IsDriving;
        internal bool UsesShadowsWaypoint => ShadowsActive && phase == Phase.Shadows && !cinema && shadowsTarget;
        internal bool UsesShadowsAccessLane(Vector3 target) => ShadowsDriving && shadowsTarget &&
            (target - shadowsTarget.position).sqrMagnitude < .01f;
        internal bool UsesShadowsHovercraft(FAHHoverbike bike) => ShadowsActive && bike == shadowsBike;

        bool ShadowsActive => chapter == FreeRoamSession.MissionChapter.ShadowsOfEarth;

        bool ShadowsEscortActive => ShadowsActive && phase == Phase.Dogfight;

        void SetShadowsStage(ShadowsStage stage, Transform target, string objective, int firstLine = 0, int endLine = 0)
        {
            shadowsStage = stage;
            shadowsTarget = target;
            shadowsObjective = objective;
            shadowsStageStart = Time.unscaledTime;
            shadowsCue = firstLine;
            shadowsCueEnd = endLine;
            shadowsNextLine = shadowsStageStart + .45f;
            StopStoryDialogue();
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
            PlayerPrefs.SetInt(ShadowsCheckpointKey, (int)stage);
            PlayerPrefs.SetInt(ShadowsEvidenceKey, shadowsHaveEvidence ? 1 : 0);
            PlayerPrefs.Save();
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
                shadowsRecoveryPending = false;
                shadowsAlert = 0f;
                ClearShadowsPursuit();
                PlaceShadowsCompanion(shadowsCheckpoint - shadowsFacing * Vector3.right * 2f, shadowsFacing * Vector3.forward);
            }
            if (Time.timeScale <= 0f || FieldTerminal.CapturesInput || PhotoMode.IsActive) return;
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
            bool ready = TickShadowsComms();
            bool advance = ready || (skip && age > .9f);
            switch (shadowsStage)
            {
                case ShadowsStage.Rooftop:
                    FrameShadowsRooftop(age);
                    if (advance) BeginShadowsTravel();
                    break;
                case ShadowsStage.Travel:
                    if (keys?.enterKey.wasPressedThisFrame == true || pad?.selectButton.wasPressedThisFrame == true)
                    {
                        ArriveShadowsOutpost();
                        break;
                    }
                    TickShadowsTravel();
                    if ((ShadowsGroundPoint - shadowsOutpost.position).sqrMagnitude <= 110f * 110f) BuildShadowsOutpost();
                    if ((ShadowsGroundPoint - shadowsOutpost.position).sqrMagnitude <= 22f * 22f)
                        ArriveShadowsOutpost();
                    break;
                case ShadowsStage.Outpost:
                    TickShadowsCompanion();
                    if (interact && NearShadows(shadowsVoss, 4f)) BeginShadowsBriefing();
                    break;
                case ShadowsStage.Briefing:
                    FrameShadows(shadowsVoss.position + Vector3.up * 1.45f,
                        shadowsVoss.position + new Vector3(-3.55f, 1.7f, -3f), 44f);
                    if (advance)
                    {
                        ReleaseCamera();
                        SetShadowsStage(ShadowsStage.EarthTransit, shadowsApron, "Board the interceptor at the outpost hangar");
                    }
                    break;
                case ShadowsStage.EarthTransit:
                    if (cinema)
                    {
                        TickShadowsTransit(age, false);
                        if ((ready && age >= 7f) || (skip && age > .9f)) EnterShadowsEarth();
                    }
                    else
                    {
                        TickShadowsCompanion();
                        if (NearShadows(shadowsApron, 6f) && interact) StartShadowsTransit(false);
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
                        StartShadowsKronScene();
                    }
                    else if (interact) TrySubdueShadowsGuard();
                    break;
                case ShadowsStage.Kron:
                    FrameShadows(shadowsKron.position + Vector3.up * 1.55f,
                        shadowsKron.position + new Vector3(-2.2f, 1.65f, -2.9f), 42f);
                    if (advance) BeginShadowsHangar();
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
                            shadowsKai.position + new Vector3(3.55f, 1.68f, -2.7f), 48f);
                        if (advance) BeginShadowsMoonTeaser();
                    }
                    else if (interact && NearShadows(shadowsVoss, 4.5f)) BeginShadowsDebriefScene();
                    break;
                case ShadowsStage.Moon:
                    if (shadowsMoon)
                    {
                        shadowsMoon.Rotate(Vector3.up, Time.unscaledDeltaTime * 12f, Space.World);
                        FrameShadows(shadowsMoon.position, shadowsMoon.position + new Vector3(-2.2f, .32f, -4.6f), 42f);
                    }
                    if (ready && age >= 5f || skip && age > 1f) CompleteShadowsOfEarth();
                    break;
                case ShadowsStage.Complete:
                    if (interact || skip) FreeRoamSession.ReturnToMissionMenu();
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
                "Captain Kron" => shadowsKron, "Lieutenant" => shadowsLieutenant,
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
                (shadowsHoldAlly && shadowsStage is ShadowsStage.Infiltration or ShadowsStage.Rescue)) return;
            FollowShadowsActor(may, player.transform.position, 6f, 3.5f, mayCombatMotion);
        }

        void TickShadowsKai()
        {
            if (shadowsKaiFree && shadowsKai)
                FollowShadowsActor(shadowsKai, player.transform.position + player.transform.right, 5.7f, 2.4f, null);
        }

        void FollowShadowsActor(Transform actor, Vector3 target, float speed, float gap, InvasionCombatMotion motion)
        {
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
            actor.position = Ground(next);
            Face(actor, target);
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
                Announce("Outpost transport · Voss's western gate");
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
            var hover = Resources.Load<GameObject>("WorldAdditions/free-cyberpunk-hovercar");
            if (hover)
            {
                shadowsWingBike = Fighter(hover, shadowsMarsWorld.transform, "Maxime's hovercraft");
                foreach (var shape in shadowsWingBike.GetComponentsInChildren<Collider>(true)) shape.enabled = false;
                foreach (var body in shadowsWingBike.GetComponentsInChildren<Rigidbody>(true))
                { body.isKinematic = true; body.detectCollisions = false; }
                shadowsWingBike.SetPositionAndRotation(may.position + Vector3.up, heading);
            }
            SetShadowsStage(ShadowsStage.Travel, shadowsBike ? shadowsBike.transform : shadowsOutpost,
                shadowsBike ? "Board the hovercraft at the ground-level pickup" : "Reach Voss's western outpost", 7, 9);
        }

        void TickShadowsTravel()
        {
            if (!shadowsBike || !shadowsBike.IsDriving)
            {
                if (shadowsBike)
                {
                    shadowsTarget = shadowsBike.transform;
                    shadowsObjective = "Board the hovercraft";
                }
                TickShadowsCompanion();
                return;
            }
            shadowsTarget = shadowsOutpost;
            shadowsObjective = "Voss's western outpost";
            if (!shadowsWingBike) return;
            var rider = shadowsBike.transform;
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
                shadowsWingBike.rotation = Quaternion.RotateTowards(shadowsWingBike.rotation,
                    rider.rotation * Quaternion.Euler(0f, 180f, 0f), 105f * Time.deltaTime);
            }
            if (may) may.position = shadowsWingBike.position + Vector3.up * .48f;
        }

        void ArriveShadowsOutpost()
        {
            BuildShadowsOutpost();
            if (shadowsBike && shadowsBike.IsDriving) shadowsBike.Exit();
            if (shadowsTravelMarkers) shadowsTravelMarkers.SetActive(false);
            if (shadowsWingBike) shadowsWingBike.gameObject.SetActive(false);
            Vector3 foot = shadowsOutpost.position + Vector3.back * 6f;
            MovePlayer(foot, Quaternion.identity);
            PlaceShadowsCompanion(foot + Vector3.left * 2f, Vector3.forward);
            SetShadowsCheckpoint(foot, Quaternion.identity);
            SaveShadowsCheckpoint(ShadowsStage.Outpost);
            SetShadowsStage(ShadowsStage.Outpost, shadowsVoss, "Explore the sanctuary or report to Dr. Voss", shadowsUsedCheckpoint ? 10 : 9, 12);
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
            PlayerPrefs.SetInt(ShadowsEvidenceKey, 1);
            PlayerPrefs.Save();
            Announce("Optional evidence recovered · Pirate supply records");
        }

        void CompleteShadowsOfEarth()
        {
            ReleaseCamera();
            PlayerPrefs.DeleteKey(ShadowsCheckpointKey);
            PlayerPrefs.DeleteKey(ShadowsEvidenceKey);
            PlayerPrefs.SetInt(ShadowsCompleteKey, 1);
            PlayerPrefs.Save();
            SetShadowsStage(ShadowsStage.Complete, null, "Kai rescued · Pirate data recovered · Lunar lead unlocked");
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
            if (cinema)
            {
                if (Time.unscaledTime - shadowsStageStart > .9f)
                    ReadableGameText.DrawNotice("Enter / A · Skip", .15f);
                return;
            }
            if (shadowsStage == ShadowsStage.Complete)
            {
                ReadableGameText.DrawNotice("MISSION 02 COMPLETE · SHADOWS OF EARTH\n" + shadowsObjective, .44f);
                ReadableGameText.DrawNotice("E / X · Return to title", .58f);
                return;
            }
            DrawInvasionWaypoint();
            if (shadowsStage == ShadowsStage.Travel)
                ReadableGameText.DrawNotice(ShadowsDriving
                    ? "Follow the cyan beacons · M / Esc / Menu Map · Enter / View Skip drive"
                    : "Enter / View · Skip drive to the outpost", .39f);
            if (shadowsStage is ShadowsStage.Infiltration or ShadowsStage.Rescue)
            {
                string alert = shadowsAlert >= .99f ? "PIRATES ALERTED" :
                    shadowsAlert > .05f ? $"SUSPICION · {Mathf.CeilToInt(shadowsAlert * 100f)}%" : "UNDETECTED";
                ReadableGameText.DrawNotice(alert + " · Crouch and use cover", .29f);
                ReadableGameText.DrawNotice(shadowsHoldAlly ? "H / D-pad ↓ · Maxime follow" : "H / D-pad ↓ · Maxime hold", .34f);
            }
            if (Time.unscaledTime < announcementUntil && !string.IsNullOrEmpty(announcement))
                ReadableGameText.DrawNotice(announcement, .60f);
            if (NearShadows(shadowsTarget, shadowsStage == ShadowsStage.Hangar ? 7f : 4.5f) &&
                shadowsStage is ShadowsStage.Outpost or ShadowsStage.NewEden or ShadowsStage.Infiltration or
                    ShadowsStage.Rescue or ShadowsStage.Hangar or ShadowsStage.Debrief or ShadowsStage.EarthTransit)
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
