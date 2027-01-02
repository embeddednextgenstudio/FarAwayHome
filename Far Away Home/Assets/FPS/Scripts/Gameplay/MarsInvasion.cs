using System;
using System.Linq;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

namespace FarAwayHome.Gameplay
{
    internal sealed partial class MarsInvasion : MonoBehaviour
    {
        enum Phase { Waiting, OpeningFailed, Cutscene, Battle, Portals, Disarm, Brawl, HoverIntro, HoverPursuit, Runway, Launching, Ascent, Dogfight, Boarding, CarrierDeck, Victory, OrbitCruise, Landing, Debrief, Recovery, RecorderReveal, Patrol, RecorderAnalysis, Shadows }
        internal const string Prologue =
            "When a nuclear strike hit New York, millions lost their homes. Some left Earth for Mars, hoping to start over.\n\n" +
            "Generations terraformed the Meridian basin and built cities under a red sky. For a time, the colonies believed the war was behind them.\n\n" +
            "Then a fleet crossed the distance between the two worlds. Its first ships dropped through the sky over Glass Meridian.\n\n" +
            "The fighting would reach Earth, Mars, and the space between them.";
        static readonly Vector3 Opening = new(1030f, -5.83f, -65f);
        static readonly (string Name, Vector3 Point)[] Sites =
        {
            ("Earth · Canopy Landing", SidonSurface.Landing + new Vector3(0f, 0f, 51f)),
            ("Glass Meridian", new Vector3(1080, -5.96f, -108)),
            ("Helix City", new Vector3(89, -11.73f, -138)),
            ("Helix outskirts", new Vector3(-57, -12.27f, -218)),
            ("Redstone", new Vector3(192, -12.31f, -93))
        };
        internal static bool CapturesInput { get; private set; }
        internal static bool RemoteBattle => RemoteCampaign || streetDirector && streetDirector.isActiveAndEnabled &&
            (streetDirector.phase is Phase.Boarding or Phase.CarrierDeck ||
             streetDirector.phase == Phase.Dogfight && streetDirector.orbitalView);
        internal static bool RemoteCampaign => MoonMission.SplitSegments &&
            (MoonMission.AwayFromMars || OrbitalPrisonWalkthrough.AwayFromMars);
        public static bool CombatVisibility => CombatProfile != null;
        internal static bool CityAirCombat => streetDirector && streetDirector.isActiveAndEnabled &&
            streetDirector.phase == Phase.Dogfight && streetDirector.urbanSortie;
        internal static string CombatProfile => streetDirector && streetDirector.isActiveAndEnabled
            ? streetDirector.phase switch
            {
                Phase.Dogfight => streetDirector.orbitalView ? "OrbitalDogfight" : "AtmosphericDogfight",
                Phase.Battle => "StreetBattle",
                Phase.CarrierDeck => "CarrierDeck",
                _ => null
            } : null;
        internal static bool OnShadowsEarth => streetDirector && streetDirector.shadowsEarthActive;
        internal static bool ShadowsOutsideMeridian => streetDirector && streetDirector.ShadowsActive &&
            (streetDirector.phase == Phase.Shadows || streetDirector.phase == Phase.Dogfight) &&
            streetDirector.shadowsStage != ShadowsStage.Rooftop;
        internal static Camera EnvironmentCamera => streetDirector && streetDirector.isActiveAndEnabled &&
            streetDirector.cinema && streetDirector.cinema.enabled ? streetDirector.cinema : null;
        internal static bool SuppressSurfaceWeather => MoonMission.AwayFromMars || OrbitalPrisonWalkthrough.CampaignTransportActive || CarrierViewport.Active || (streetDirector && streetDirector.isActiveAndEnabled &&
            (streetDirector.orbitalView || streetDirector.freeInSpace || streetDirector.shadowsEarthActive || streetDirector.InsideShadowsVossBase() ||
             streetDirector.phase is Phase.Ascent or Phase.Boarding or Phase.CarrierDeck or Phase.Victory or Phase.OrbitCruise));
        internal static bool PreventsRest(Vector3 position) =>
            StreetBattleAt(position) || (streetDirector && streetDirector.phase == Phase.CarrierDeck &&
                streetDirector.reactorHealth && streetDirector.reactorHealth.Invincible);
        internal static bool PresentationOwnsInput => CapturesInput ||
            (streetDirector && streetDirector.mission && streetDirector.phase == Phase.Waiting);
        internal static MainHubFemaleSoldierCompanion MissionPartner(PlayerCharacterController actor) =>
            streetDirector && streetDirector.player == actor && streetDirector.phase is Phase.Battle or Phase.Portals &&
            !streetDirector.MayInPickup ? streetDirector.mayAI : null;

        sealed class Combatant
        {
            internal string ContactId;
            internal GameObject Body;
            internal Health Health;
            internal InvasionCombatMotion Motion;
            internal FAHEnemyCombatReactions Reactions;
            internal float NextShot;
            internal int BurstCount;
            internal float ReloadAt;
            internal float FireAt;
            internal Transform Target;
            internal Vector3 AimAt, RoamGoal, PathGoal;
            internal HumanHitRegion AimedRegion;
            internal float RoamUntil, NextPath;
            internal float NextCoverCheck, CoverUntil, LastHit, LastShot;
            internal float BlastAlertUntil;
            internal Vector3 Cover, Peek;
            internal Transform CoverTarget, BlastShooter;
            internal int RoamTurn;
            internal NavMeshPath Path;
            internal bool Friendly, Commander, Rooftop, Deploying;
            internal bool CanisterBlast;
            internal bool LowCover;
            internal CapsuleCollider Capsule;
            internal float StandingHeight;
            internal bool Crouched;
            internal bool Alive => Body && Health.CurrentHealth > 0f;
            internal Vector3 Aim => Body.transform.position + Vector3.up * (Crouched ? .72f : 1.28f);

            internal void SetCrouch(bool value)
            {
                if (Crouched == value || !Capsule || !Motion) return;
                Crouched = value;
                Capsule.height = value ? .94f : StandingHeight;
                Capsule.center = Vector3.up * (Capsule.height * .5f);
                Motion.SetCoverPose(value);
            }
        }

        Phase phase;
        PlayerCharacterController player;
        Health playerHealth;
        HomecomingMission mission;
        Action beginMission;
        FreeRoamSession.MissionChapter chapter;
        Transform may;
        MainHubFemaleSoldierCompanion mayAI;
        MainHubCompanionAnimatorDriver mayAnimator;
        NavMeshAgent mayAgent;
        InvasionCombatMotion mayCombatMotion;
        Vector3 mayCoverAnchor;
        float mayDodgeUntil, mayReloadAt, mayHidingUntil, maySeekCoverAt;
        Vector3 mayInvasionCover, mayCoverReturn;
        int mayShots;
        PenalColonyCast cast;
        GameObject commanderModel, soldierModel, civilianModel;
        GameObject group;

        AudioClip commanderShot, soldierShot, commanderDeath, soldierDeath;
        GameObject[] men;
        Combatant[] attackers;
        Camera cinema;
        Canvas[] screenCanvases;
        AudioListener playerListener;
        Material beamMaterial;
        readonly System.Collections.Generic.Dictionary<Material, Material> infantryArmor = new();
        InvasionGunfire groundGunfire;
        bool playerViewEnabled, listenerEnabled, mayAIEnabled, mayAgentEnabled;
        bool playerWasDown, attackersDeployed, mayTakesFire;
        Vector3 battleStart, raidCenter;
        float since, nextSupport, nextRaid, announcementUntil;
        int previousSite = -1;
        string announcement;
        GUIStyle caption;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { CapturesInput = false; storyCaptionUntil = 0f; ResetMissionView(); }

        internal static bool Install(FreeRoamSession session, HomecomingMission mission = null, Action beginMission = null,
            FreeRoamSession.MissionChapter chapter = FreeRoamSession.MissionChapter.FullMission)
        {
            var cast = Resources.Load<PenalColonyCast>("PenalColonyCast");
            if (!cast || !cast.Guard || !session.Player)
            {
                Debug.LogWarning("Mars invasion assets are unavailable.", session);
                return false;
            }
            var director = session.gameObject.AddComponent<MarsInvasion>();
            director.player = session.Player;
            director.playerHealth = session.Player.GetComponent<Health>();
            director.commanderModel = cast.Guard;
            director.soldierModel = cast.Guard;
            director.civilianModel = Resources.Load<GameObject>("WorldAdditions/invasion-civilian");
            director.cast = cast;
            if (chapter != FreeRoamSession.MissionChapter.ShadowsOfEarth) director.LoadEnemyAudio();
            director.groundGunfire = director.gameObject.AddComponent<InvasionGunfire>();
            director.groundGunfire.Mission = director;
            director.groundGunfire.Player = session.Player.GetComponent<PlayerWeaponsManager>();
            director.mission = mission;
            director.beginMission = beginMission;
            director.chapter = chapter;
            director.SetPhase(mission ? Phase.Waiting : Phase.Patrol);
            director.nextRaid = Time.time + 95f;
            RegisterStreetBattle(director);
            director.AttachMissionView();
            return true;
        }

        internal bool CurrentObjective(out Transform point, out string label)
        {
            point = null;
            label = null;
            if (phase == Phase.Shadows) return ShadowsObjective(out point, out label);
            if (phase == Phase.Battle)
            {
                if (heliStep != HeliStep.Off) return HeliObjective(out point, out label);
                if (rooftopStarted) return RooftopObjective(out point, out label);
                if (approachingMeridian)
                {
                    point = groundBeacon;
                    label = "Reach Glass Meridian with Maxime";
                    return true;
                }
                if (reinforcementsIncoming)
                {
                    point = groundBeacon;
                    label = "Take cover · Earth dropship inbound";
                    return true;
                }
                var enemy = ClosestAssaultTarget(player.transform.position);
                if (enemy == null)
                {
                    point = groundBeacon;
                    label = "Hold the avenue for the next drop";
                    return point && cityAssaultRoot && attackers.Any(a => a.Alive);
                }
                point = enemy.Body.transform;
                label = "Eliminate Earth forces · protect residents";
            }
            else if (phase == Phase.Portals) return PortalObjective(out point, out label);
            else if (phase == Phase.CarrierDeck) return CarrierObjective(out point, out label);
            else if (phase == Phase.Runway && leadJet)
            {
                point = landingBoardingMarker ? landingBoardingMarker : leadJet;
                label = "Board the interceptor with Maxime";
            }
            else if (phase == Phase.Debrief && may)
            {
                point = may;
                label = "Regroup with Maxime";
            }
            else return false;
            return true;
        }

        internal bool HasScoreDialogue => dialogue && dialogue.isPlaying;

        internal bool TryGetScoreCue(out MarsScore.Cue cue)
        {
            switch (phase)
            {
                case Phase.Waiting:
                case Phase.Cutscene:
                case Phase.Runway:
                    cue = MarsScore.Cue.Approach;
                    return true;
                case Phase.CarrierDeck:
                case Phase.Portals:
                case Phase.Battle:
                    cue = groundWave > 1 ? MarsScore.Cue.Reinforcements : MarsScore.Cue.Combat;
                    return true;
                case Phase.Boarding:
                    cue = boardingBeat == BoardingBeat.Regroup && commanderCrash
                        ? MarsScore.Cue.DogfightFinal : MarsScore.Cue.Transit;
                    return true;
                case Phase.Ascent:
                case Phase.Launching:
                    cue = MarsScore.Cue.Transit;
                    return true;
                case Phase.Dogfight:
                    if (fighterDestroyed) cue = MarsScore.Cue.Defeat;
                    else if (enemyHull < CommanderHull * .24f) cue = MarsScore.Cue.DogfightFinal;
                    else cue = enemyHull < CommanderHull * .52f ? MarsScore.Cue.DogfightPressure : MarsScore.Cue.Dogfight;
                    return true;
                case Phase.Victory:
                case Phase.Landing:
                    cue = MarsScore.Cue.Victory;
                    return true;
                case Phase.RecorderAnalysis:
                case Phase.RecorderReveal:
                    cue = MarsScore.Cue.Aftermath;
                    return true;
                case Phase.Debrief:
                    cue = MarsScore.Cue.Roadside;
                    return true;
                case Phase.Recovery:
                    cue = mission && mission.CurrentStage == HomecomingMission.Stage.ClearStation
                        ? MarsScore.Cue.Combat : MarsScore.Cue.Roadside;
                    return true;
                case Phase.Patrol when group:
                    cue = reinforcementsIncoming ? MarsScore.Cue.Approach :
                        groundWave > 1 ? MarsScore.Cue.Reinforcements : MarsScore.Cue.Combat;
                    return true;
                default:
                    cue = default;
                    return false;
            }
        }

        void SetPhase(Phase next)
        {
            if (phase != next)
            {
                if (phase == Phase.Battle) StopBattleEvents();
                if (next == Phase.Battle) ListenForBattleEvents();
            }
            CompanionCameraOverlay.SetFlightComms(may, next == Phase.Dogfight || next == Phase.OrbitCruise);
            phase = next;
            SetFlightBudget(next == Phase.Dogfight);
            UpdateFlightChaosForPhase(next);
            if (next is Phase.Launching or Phase.Ascent or Phase.Boarding or Phase.CarrierDeck || orbitalView)
                StopSurfaceCombatAudio();
            storyboardPhaseStarted = Time.unscaledTime;
            if (next is Phase.Recovery or Phase.Debrief) RetireStreetBattle();
            if (next is Phase.Launching or Phase.Debrief or Phase.Recovery) SetRaidBlackout(false);
            if (next == Phase.Launching) Speak("janet_launch", "Maxime", MayLaunch, true);

            if (next == Phase.Victory) Speak("janet_victory", "Maxime", MayVictory, true);
            since = next == Phase.Battle || next == Phase.Patrol ? Time.time : Time.unscaledTime;
        }

        readonly System.Collections.Generic.List<ParticleSystem> pausedCityEffects = new();
        Camera flightBudgetCamera;
        float priorFarClip, priorMaxStep;
        bool flightBudgetActive;

        void SetFlightBudget(bool active)
        {
            if (active == flightBudgetActive) return;
            flightBudgetActive = active;
            if (active)
            {
                // At 5 FPS a single render could trigger ten full physics updates.
                // Flight itself uses unscaled time and already caps its simulation step.
                priorMaxStep = Time.maximumDeltaTime;
                Time.maximumDeltaTime = Mathf.Min(priorMaxStep, Mathf.Max(Time.fixedDeltaTime, .06f));
                if (urbanSortie && cinema)
                {
                    flightBudgetCamera = cinema;
                    priorFarClip = cinema.farClipPlane;
                    cinema.farClipPlane = Mathf.Min(priorFarClip, 440f);
                }
                return;
            }
            Time.maximumDeltaTime = priorMaxStep;
            if (flightBudgetCamera) flightBudgetCamera.farClipPlane = priorFarClip;
            flightBudgetCamera = null;
        }
        bool citySuspended;
        void SetCityEffectsPaused(bool paused)
        {
            if (paused == citySuspended) return;
            citySuspended = paused;
            if (paused)
            {
                foreach (var fx in FindObjectsByType<ParticleSystem>())
                {
                    if (!fx.isPlaying || !fx.main.loop || fx.gameObject.scene != gameObject.scene ||
                        fx.transform.IsChildOf(transform) || fx.transform.IsChildOf(player.transform) ||
                        Mathf.Abs(fx.transform.position.y) > 400f) continue;
                    fx.Pause(false);
                    pausedCityEffects.Add(fx);
                }
                return;
            }
            foreach (var fx in pausedCityEffects)
                if (fx && fx.isPaused && fx.gameObject.activeInHierarchy) fx.Play(false);
            pausedCityEffects.Clear();
        }

        void Update()
        {
            if (!player) return;
            SetCityEffectsPaused(RemoteCampaign || RemoteBattle && !freeJet || CityAirCombat);
            if (OrbitalPrisonWalkthrough.CampaignTransportActive) return;
            if (chapter != FreeRoamSession.MissionChapter.FullMission &&
                (Keyboard.current?.f7Key.wasPressedThisFrame == true ||
                 !ShadowsActive && !FlightToolsActive && Gamepad.current?.startButton.wasPressedThisFrame == true))
            {
                if (ShadowsActive) FreeRoamSession.ReturnToMissionMenu();
                else FreeRoamSession.ReturnToChapterMenu();
                return;
            }
            if (freeJet) { TickFreeJet(); return; }
            if (TickMarsLaunchBoarding()) return;
            UpdateMissionView();
            float elapsed = Time.unscaledTime - since;
            bool skip = Keyboard.current?.enterKey.wasPressedThisFrame == true ||
                        Gamepad.current?.buttonSouth.wasPressedThisFrame == true;
            if (!PhotoMode.IsActive && !FieldTerminal.CapturesInput) flightChaos.Tick();
            switch (phase)
            {
                case Phase.Shadows:
                    TickShadowsOfEarth();
                    break;
                case Phase.Waiting:
                    if (chapter == FreeRoamSession.MissionChapter.FullMission || elapsed > .3f) StartOpeningOnce();
                    break;
                case Phase.Cutscene:
                    TickCityAssault();
                    StageCutscene(elapsed);
                    if ((elapsed > 3f && skip) || elapsed > OpeningStreetAt + 11f)
                    {
                        EnterOpeningBattle();
                    }
                    break;
                case Phase.Battle: TickBattle(); break;
                case Phase.Portals:
                    TickPortalCampaign();
                    if (phase == Phase.Portals && rooftopSecured && !rooftopVictorySpoken) TickRooftopComms();
                    break;
                case Phase.Runway: TickRunway(elapsed); break;
                case Phase.Launching: TickLaunch(elapsed); break;
                case Phase.Ascent: TickInvasionAscent(elapsed); break;
                case Phase.Dogfight: TickDogfight(); break;
                case Phase.Boarding: TickCarrierBoarding(); break;
                case Phase.CarrierDeck: TickCarrierDeck(); break;
                case Phase.Victory:
                    TickOrbitalVictory(elapsed);
                    if (elapsed >= 2.7f) SetPhase(Phase.OrbitCruise);
                    break;
                case Phase.OrbitCruise: TickDogfight(); break;
                case Phase.Landing: TickReturn(elapsed); break;
                case Phase.Debrief:
                    if (!debriefLinePlayed && NearMay())
                    {
                        debriefLinePlayed = true;
                        Speak("janet_debrief", "Maxime", MayDebrief, true);
                    }
                    bool interact = Keyboard.current?.eKey.wasPressedThisFrame == true ||
                        Gamepad.current?.buttonWest.wasPressedThisFrame == true;
                    if (!FieldTerminal.CapturesInput && interact && NearMay()) FinishOpening();
                    break;
                case Phase.RecorderAnalysis: TickRecorderAnalysis(); break;
                case Phase.Recovery: TickMeridianRecovery(); break;
                case Phase.RecorderReveal: TickRecorderReveal(elapsed, skip); break;
                case Phase.Patrol:
                    TickPatrol();
                    break;
            }
        }

        bool NearMay() => may && (may.position - player.transform.position).sqrMagnitude <= 20.25f;

        void StartOpeningOnce()
        {
            try
            {
                if (ShadowsActive) BeginShadowsOfEarth();
                else if (chapter == FreeRoamSession.MissionChapter.FullMission) BeginOpening();
                else BeginSelectedChapter();
            }
            catch (Exception error)
            {
                SetPhase(Phase.OpeningFailed);
                MissionOneLoading.Close();
                StopCityAssault();
                ReleaseCamera();
                EndMayCombatMotion();
                RestoreMayInMeridian();
                RetireStreetBattle();
                if (group)
                {
                    group.SetActive(false);
                    Destroy(group);
                    group = null;
                }
                Debug.LogException(error, this);
            }
        }

        void BeginOpening()
        {
            if (!PrepareOpeningActors())
            {
                MissionOneLoading.Close();
                FinishOpening();
                return;
            }

            BeginMayCombatMotion();
            PrepareRaid("Glass Meridian opening attack", Opening + Vector3.right * 17f);
            PrepareCityAssault();
            foreach (var enemy in attackers) enemy.Body.SetActive(false);
            men = new[]
            {
                MakeCivilian(Ground(Opening + new Vector3(13f, 0f, 2.7f))),
                MakeCivilian(Ground(Opening + new Vector3(10f, 0f, 3.2f)))
            };
            PrepareStreetCar();
            TakeCamera();
            PrepareLanding();
            BeginHighwayRide();
            SetPhase(Phase.Cutscene);
            ShowOrbit(0f);
            MissionOneLoading.Close();
        }

        bool PrepareOpeningActors()
        {
            may = mission ? mission.Companion : null;
            KeepSingleMaxime();
            if (!may || !player.PlayerCamera) return false;

            battleStart = Opening;
            var city = FindCity();
            if (city) city.SetActive(true);
            Physics.SyncTransforms();
            battleStart = Ground(Opening);
            MovePlayer(battleStart, Quaternion.Euler(0f, 90f, 0f));

            mayAI = may.GetComponent<MainHubFemaleSoldierCompanion>();
            mayAnimator = may.GetComponent<MainHubCompanionAnimatorDriver>();
            mayAgent = may.GetComponent<NavMeshAgent>();
            mayAIEnabled = mayAI && mayAI.enabled;
            mayAgentEnabled = mayAgent && mayAgent.enabled;
            if (mayAI) mayAI.enabled = false;
            if (mayAgent) mayAgent.enabled = false;
            may.SetPositionAndRotation(Ground(Opening + new Vector3(8f, 0f, -3f)), Quaternion.Euler(0, 90, 0));
            return true;
        }

        void EnterOpeningBattle()
        {
            EndHighwayRide();
            EndOrbitalShot();
            LandPods(true);
            SetRaidBlackout(true, true);
            DamageStreet();
            DeployAttackers();
            EquipMissionCarbine();
            if (cityAssaultRoot)
            {
                if (CityWeaponCatalog.Current)
                    EquipMissionWeapon(CityWeaponCatalog.Current.StreetRocketLauncher);
                if (player.TryGetComponent<Jetpack>(out var jetpack)) jetpack.TryUnlock();
            }
            ReleaseCamera();
            SetPhase(Phase.Battle);
            AlertOpeningResidents(raidCenter, raidCenter, 54f, 1.5f);
        }

        void BeginSelectedChapter()
        {
            if (chapter == FreeRoamSession.MissionChapter.StreetBattle)
            {
                BeginOpening();
                if (phase == Phase.Cutscene) EnterOpeningBattle();
                return;
            }

            if (!PrepareOpeningActors())
                throw new InvalidOperationException("The selected chapter requires Maximus, Maxime, and the player camera.");

            switch (chapter)
            {
                case FreeRoamSession.MissionChapter.Recovery:
                    EquipMissionCarbine();
                    FinishOpening();
                    MovePlayer(Ground(MeridianPost + Vector3.back * 3f), Quaternion.identity);
                    return;
                case FreeRoamSession.MissionChapter.Epilogue:
                    RestoreMayInMeridian();
                    SetPhase(Phase.Patrol);
                    StartHomeEpilogue();
                    return;
            }

            group = new GameObject("Mission 1 chapter");
            group.transform.SetParent(transform, false);
            raidCenter = battleStart;
            attackers = Array.Empty<Combatant>();
            EquipMissionCarbine();

            if (chapter == FreeRoamSession.MissionChapter.BreachGates)
            {
                BeginStreetBattle();
                SetRaidBlackout(true, true);
                BeginPortalCampaign();
                if (invasionBike)
                {
                    portalCheckpoint = SelectInvasionGround(invasionBike.transform.position - invasionBike.transform.forward * 3.5f);
                    MovePlayer(portalCheckpoint, invasionBike.transform.rotation);
                }
                return;
            }

            PreparePursuit();
            if (phase != Phase.Runway) return;
            MovePlayer(InterceptorBoardingPoint(pads[0]), Quaternion.Euler(0f, RunwayYaw, 0f));
            may.position = InterceptorBoardingPoint(pads[1]);
            if (chapter == FreeRoamSession.MissionChapter.Airstrip) return;

            TakeCamera();
            streetNear = cinema.nearClipPlane;
            BeginDogfight();
            if (chapter == FreeRoamSession.MissionChapter.Carrier)
            {
                EndFirstOrbitCloseup();
                enemyJet.gameObject.SetActive(false);
                BeginCarrierBoarding();
            }
        }

        void TakeCamera()
        {
            PhotoMode.CloseForCinematic();
            tacticalCamera?.Suspend();
            CapturesInput = true;
            var camera = player.PlayerCamera;
            playerViewEnabled = camera.enabled;
            playerListener = camera.GetComponent<AudioListener>();
            if (!playerListener) playerListener = player.GetComponentInChildren<AudioListener>();
            listenerEnabled = playerListener && playerListener.enabled;
            if (playerListener) playerListener.enabled = false;
            var shot = new GameObject("Glass Meridian cinematic camera");
            shot.transform.SetParent(transform, false);
            cinema = shot.AddComponent<Camera>();
            cinema.CopyFrom(camera);
            cinema.targetTexture = null;
            cinema.depth = camera.depth + 10f;
            if (!ShadowsActive) ApplyMarsSky();
            cinema.enabled = true;
            cinema.tag = "MainCamera";
            cinema.transform.SetPositionAndRotation(camera.transform.position, camera.transform.rotation);
            PhotoMode.BeginMounted(cinema,player);
            shot.AddComponent<AudioListener>();
            camera.enabled = false;
            screenCanvases = FindObjectsByType<Canvas>().Where(c => c.enabled && c.renderMode != RenderMode.WorldSpace).ToArray();
            foreach (var canvas in screenCanvases) canvas.enabled = false;
        }

        void ReleaseCamera()
        {
            if (cinema)
            {
                PhotoMode.EndMounted(cinema);
                cinema.enabled = false;
                var listener = cinema.GetComponent<AudioListener>();
                if (listener) listener.enabled = false;
                Destroy(cinema.gameObject);
                cinema = null;
                if (player && player.PlayerCamera) player.PlayerCamera.enabled = playerViewEnabled;
                if (playerListener) playerListener.enabled = listenerEnabled;
            }
            if (screenCanvases != null)
            {
                foreach (var canvas in screenCanvases) if (canvas) canvas.enabled = true;
                screenCanvases = null;
            }
            CapturesInput = false;
        }

        bool FrameFleeingResidents(float time, bool moveResidents)
        {
            if (!cinema || time < 4.15f || time >= 6.65f || men == null || men.Length == 0) return false;
            var subject = men[0];
            if (!subject || !subject.activeInHierarchy) return false;
            if (moveResidents)
                foreach (var civilian in men)
                {
                    if (!civilian || !civilian.activeInHierarchy) continue;
                    Vector3 stride = civilian.transform.position + Vector3.left * (2.2f * Time.deltaTime);
                    if (TryAssaultGround(stride, out var foot) &&
                        !Physics.Linecast(civilian.transform.position + Vector3.up,
                            foot + Vector3.up, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                        civilian.transform.SetPositionAndRotation(foot, Quaternion.LookRotation(Vector3.left));
                    civilian.GetComponent<PenalColonyActor>()?.SetLocomotion(2.2f);
                }
            Vector3 eye = subject.transform.position + Vector3.up * 1.55f;
            Vector3 forward = Vector3.left;
            Vector3 side = Vector3.Cross(Vector3.up, forward);
            if (time < 5.55f)
                FrameSquadArrival(eye + forward * .9f, eye - forward * 2.5f + side * .7f, 63f);
            else
                FrameSquadArrival(eye, eye + forward * 1.85f - side * 1.15f + Vector3.up * .15f, 49f);
            return true;
        }

        void StageCutscene(float time)
        {
            if (time < HighwayAt)
            {
                ShowOrbit(time);
                return;
            }
            EndOrbitalShot();
            if (time < OpeningStreetAt)
            {
                StageHighwayRide(time-HighwayAt);
                return;
            }
            EndHighwayRide();
            time -= OpeningStreetAt;
            if (approachingMeridian && cinema)
            {
                LandPods(false, time);
                DeployAttackers();
                if (time>=2.2f && FrameFleeingResidents(time, moveResidents: true)) return;
                float pan = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 9f, time));
                Vector3 eye = assaultOverlook + Vector3.up * Mathf.Lerp(4.5f, 1.65f, pan)
                    - assaultHeading * Vector3.forward * Mathf.Lerp(5f, 0f, pan);
                cinema.fieldOfView = Mathf.Lerp(65f, player.PlayerCamera.fieldOfView, pan);
                float crane = 1f-Mathf.SmoothStep(0f,1f,time/3f);
                eye += Vector3.up*crane*92f;
                cinema.transform.SetPositionAndRotation(eye, assaultHeading * Quaternion.Euler(22f*crane, 0f, 0f));
                return;
            }
            LandPods(false, time);
            if (time >= 2.35f)
            {
                SetRaidBlackout(true);
                RaiseResidentAlarm();
            }
            if (time >= 3.35f) DamageStreet();
            if (time >= 3.6f) DeployAttackers();
            if (time >= 3.6f && time < 7f)
            {
                foreach (var civilian in men)
                {
                    if (!civilian) continue;
                    civilian.transform.position += Vector3.left * (2.2f * Time.deltaTime);
                    civilian.GetComponent<PenalColonyActor>()?.SetLocomotion(2.2f);
                }
            }
            if (time >= 6f) Support(may, true);
            if (time >= 7f && !streetLinePlayed)
            {
                streetLinePlayed = true;
                Speak("earth_civil_war_reveal", "Maxime", MayStreet, true);
            }
            if (time >= 7f && !mayTakesFire)
            {
                mayTakesFire = true;
                attackers[0].Motion?.Fire();
                Beam(attackers[0].Aim, may.position + Vector3.up * 1.25f, false);
                mayCombatMotion?.Flinch();
                mayDodgeUntil = Time.time + .5f;
            }
            TickMayFootwork();
            if (!cinema) return;
            if (FrameFleeingResidents(time, moveResidents: false)) return;
            var focus = time < 4f ? raidCenter + new Vector3(4f, 2.4f, 0f) :
                time < 7f ? raidCenter + Vector3.up : may.position + Vector3.up * 1.25f;
            var offset = time < 4f ? new Vector3(-13, 4.5f, -3) :
                time < 7f ? new Vector3(-10, 2.25f, -3) : new Vector3(-3.5f, .35f, 1.5f);
            if (storyboardPresentation)
            {
                cinema.fieldOfView = time switch
                {
                    < 2.35f => 61f,
                    < 4.5f => 65f,
                    < 7f => 40f,
                    < 8.5f => 48f,
                    _ => Mathf.Lerp(48f, player.PlayerCamera.fieldOfView, Mathf.InverseLerp(8.5f, 11f, time))
                };
                if (time < 2.35f)
                {
                    float descend = Mathf.SmoothStep(0f, 1f, time / 2.35f);
                    offset = Vector3.Lerp(new Vector3(-18f, 19f, -10f), new Vector3(-10f, 6f, -4f), descend);
                }
                else if (time < 3.27f && touchdown != null)
                {
                    focus = touchdown[0] + Vector3.up * 1.8f;
                    offset = new Vector3(-8.5f, -.65f, -3.1f);
                }
            }
            if (time >= 3.27f && time < 4.5f && civilianCar)
            {
                focus = civilianCar.transform.position + Vector3.up * 1.1f;
                offset = new Vector3(-6f, 2.2f, -3f);
            }
            if (time >= 7.15f && time < 7.75f && allyVisorHead && allyVisorLight)
            {
                var face = allyVisorHead.position + Vector3.up * .025f;
                var closeup = face + may.forward * .83f - may.right * .27f;
                if (!Physics.Linecast(face + may.forward * .18f, closeup,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    cinema.transform.SetPositionAndRotation(closeup, Quaternion.LookRotation(face - closeup));
                    return;
                }
            }
            if (time >= 8.5f)
            {
                float stepOutside = Mathf.Clamp01((time - 8.5f) / 2.5f);
                var viewpoint = battleStart + new Vector3(Mathf.Lerp(-1.65f, .8f, stepOutside), 1.65f, 0f);
                cinema.transform.SetPositionAndRotation(viewpoint, Quaternion.LookRotation(focus - viewpoint));
                return;
            }
            if (time >= 4.5f && time < 7f)
            {
                float push = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(4.5f, 7f, time));
                focus = attackers[0].Aim + Vector3.up * .28f;
                offset = Vector3.Lerp(new Vector3(-8.5f, 1.55f, -3.3f), new Vector3(-6.7f, .55f, -2f), push);
            }
            else if (time >= 7f)
            {
                float track = Mathf.InverseLerp(7f, 8.5f, time);
                offset = Vector3.Lerp(offset, new Vector3(-3.1f, .24f, 1.08f), track);
            }
            Vector3 shot = focus + offset + ImpactShake();
            cinema.transform.SetPositionAndRotation(shot, Quaternion.LookRotation(focus - shot));
        }

        GameObject MakeCivilian(Vector3 point)
        {
            var model = civilianModel ? civilianModel : cast.Guard;
            if (!model) return null;
            var civilian = Instantiate(model, point, Quaternion.Euler(0f, -80f, 0f), group.transform);
            civilian.name = "Meridian civilian";
            var animator = civilian.GetComponentInChildren<Animator>();
            if (animator) civilian.AddComponent<PenalColonyActor>().Bind(animator, cast.CivilianIdle,
                cast.CivilianWalk, null, groundFeet: true);
            foreach (var collider in civilian.GetComponentsInChildren<Collider>()) collider.enabled = false;
            return civilian;
        }

        void EquipMissionCarbine()
        {
            var catalog = CityWeaponCatalog.Current;
            if (catalog) EquipMissionWeapon(catalog.MissionCarbine);
        }

        void EquipMissionWeapon(WeaponController asset)
        {
            if (!asset || !player.TryGetComponent<PlayerWeaponsManager>(out var weapons)) return;
            var instance = weapons.HasWeapon(asset);
            if (!instance && weapons.AddWeapon(asset)) instance = weapons.HasWeapon(asset);
            if (!instance) return;
            for (int slot = 0; slot < 9; slot++)
            {
                if (weapons.GetWeaponAtSlotIndex(slot) != instance) continue;
                weapons.SwitchToWeaponIndex(slot, true);
                break;
            }
        }

        void DeployAttackers()
        {
            if (attackersDeployed) return;
            attackersDeployed = true;
            int initialForce = cityAssaultRoot ? OpeningInfantry : attackers.Length;
            for (int i = 0; i < initialForce; i++) attackers[i].Body.SetActive(true);
            Speak("norman_eliminate", "Commander", "Eliminate all resistance forces.");
        }

        void PrepareRaid(string label, Vector3 center)
        {
            group = new GameObject(label);
            group.transform.SetParent(transform, false);
            raidCenter = Ground(center);
            ResetWaves();
            attackers = new Combatant[10];
            for (int i = 0; i < attackers.Length; i++)
            {
                float depth = (i % 2) * 3.5f;
                float spread = (i / 2 - 2) * 2.4f;
                Vector3 spot = i == 0 ? raidCenter : Ground(raidCenter + new Vector3(depth, 0f, spread));
                attackers[i] = SpawnEnemy(i == 0 ? "Earth field commander" : $"Earth infantry {i:00}",
                    i == 0 ? commanderModel : soldierModel, spot, i == 0 ? 120f : 75f, 1.78f, commander: i == 0, assaultSlot: i);
                attackers[i].NextShot += i * .12f;
                attackers[i].ContactId = $"E-{i+1:00}";
            }

            BeginStreetBattle();
        }

        Combatant SpawnEnemy(string label, GameObject prefab, Vector3 point, float hp, float height,
            bool friendly = false, bool commander = false, bool robot = false, int assaultSlot = -1)
        {
            var root = new GameObject(label);
            root.transform.SetParent(group.transform, false);
            root.transform.SetPositionAndRotation(point, Quaternion.Euler(0, friendly ? 90f : -90f, 0));
            var model = Instantiate(prefab, root.transform, false);
            foreach (var collider in model.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            if (robot)
            {
                var renderers=model.GetComponentsInChildren<Renderer>();
                if (renderers.Length>0)
                {
                    var bounds=renderers[0].bounds;
                    foreach(var part in renderers) bounds.Encapsulate(part.bounds);
                    float diameter=Mathf.Max(bounds.size.x,bounds.size.z);
                    if (diameter>.01f)
                    {
                        float scale=1.95f/diameter;
                        model.transform.localScale*=scale;
                        model.transform.position=point+Vector3.up*.92f+(point-bounds.center)*scale;
                    }
                }
                foreach (var body in model.GetComponentsInChildren<Rigidbody>(true))
                {
                    body.isKinematic = true;
                    body.useGravity = false;
                    body.detectCollisions = false;
                }
            }
            else PenalColonyCampaign.UseUrpArmor(model, infantryArmor);
            HeroCelLighting.Attach(model);
            var motion = InvasionCombatMotion.Attach(root, model.transform);
            var animator = model.GetComponentInChildren<Animator>(true);
            var presentation = root.AddComponent<FAHHumanCombatImpact>();
            presentation.Configure(animator, friendly, commander);
            var box = root.AddComponent<CapsuleCollider>();
            box.height = height;
            box.center = Vector3.up * (height * .5f);
            box.radius = height * .23f;
            var health = root.AddComponent<Health>();
            health.MaxHealth = hp;
            health.Restore(hp);
            root.AddComponent<Damageable>();
            if (phase == Phase.Patrol && !friendly && FindAnyObjectByType<ActorsManager>())
            {
                var marker = new GameObject("Companion aim target").transform;
                marker.SetParent(root.transform, false);
                marker.localPosition = Vector3.up * height * .58f;
                var actor = root.AddComponent<Actor>();
                var playerActor = player.GetComponent<Actor>();
                actor.Affiliation = playerActor && playerActor.Affiliation == 1 ? 2 : 1;
                actor.AimPoint = marker;
            }
            var reactions = root.AddComponent<FAHEnemyCombatReactions>();
            reactions.IsHostileToPlayer = !friendly;
            reactions.EnableFinisher = !robot;
            var soldier = new Combatant
            {
                Body = root, Health = health, NextShot = Time.time + 1f,
                Friendly = friendly, Commander = commander, Motion = motion, Reactions = reactions,
                Capsule = box, StandingHeight = height
            };
            health.OnDamaged += (amount, source) =>
            {
                soldier.LastHit = Time.time;
                soldier.NextCoverCheck = 0f;
                if (!friendly && player) player.CombatHit(health,amount,source);
                motion?.Flinch(amount / Mathf.Max(1f,hp),
                    source ? root.transform.InverseTransformDirection(root.transform.position - source.transform.position).normalized : Vector3.back);
            };
            health.OnDie += () =>
            {
                if (!friendly)
                {
                    bool eligible = phase == Phase.Battle && chapter == FreeRoamSession.MissionChapter.FullMission &&
                        !HomecomingMission.RewardsUnlocked && !MoonMission.CinematicActive && !PhotoMode.IsActive;
                    FreeRoamEconomy.Instance?.RewardDefeat(health, !robot, eligible ? assaultSlot : -1);
                }
                foreach (var shape in root.GetComponentsInChildren<Collider>()) shape.enabled = false;
                if (root.TryGetComponent<Actor>(out var targetActor)) targetActor.enabled = false;
                reactions.enabled = false;
                PlayEnemySound(commander ? commanderDeath : soldierDeath, root.transform.position + Vector3.up,
                    .7f, 1f, surfaceRange: phase == Phase.CarrierDeck ? 0f : 75f);
                if (robot)
                {
                    Vector3 point = root.transform.position + Vector3.up;
                    FAHProceduralCombatFX.EmitSparks(point, Vector3.up + Vector3.forward * .15f,
                        new Color(1f, .52f, .16f), 18, 8f);
                    root.SetActive(false);
                    return;
                }
                if (soldier.CanisterBlast)
                {
                    if (motion) motion.enabled = false;
                    presentation.BreakHostile(model, root.transform.forward);
                    Destroy(root, 5f);
                    return;
                }
                if (!friendly && phase == Phase.Battle)
                {
                    // Wave and rooftop cleanup can destroy the encounter group immediately.
                    root.transform.SetParent(null, true);
                    Destroy(root, 180f);
                    presentation.MakeCorpse(height);
                    motion.Fall();
                    motion.BeginRagdoll();
                    return;
                }
                if (!friendly && (!motion || !motion.HasRig || presentation.HasSevereImpact))
                {
                    if (motion) motion.enabled = false;
                    presentation.BreakHostile(model, root.transform.forward);
                    return;
                }
                motion?.Fall();
                if (motion && motion.HasRig && (!squadArrivalRoot || !root.transform.IsChildOf(squadArrivalRoot)) &&
                    (friendly || (player && (player.transform.position-root.transform.position).sqrMagnitude < 225f))) motion.BeginRagdoll();
            };
            return soldier;
        }

        void TickBattle()
        {
            TickBattleEvents();
            TickOpeningResidents();
            if (squadArrivalRoot)
            {
                try
                {
                    TickSquadArrival();
                }
                catch (System.Exception exception)
                {
                    Debug.LogException(exception, this);
                    if (squadArrivalRoot) FinishSquadArrival();
                }
                if (squadArrivalRoot) TickCityAssault();
                return;
            }
            if (player.IsDead) { playerWasDown = true; return; }
            if (playerWasDown)
            {
                playerWasDown = false;
                MovePlayer(approachingMeridian ? assaultOverlook : battleStart,
                    approachingMeridian ? assaultHeading : Quaternion.Euler(0f, 90f, 0f));
                if (approachingMeridian && may && TryAssaultGround(assaultOverlook + Vector3.forward * 3f, out var wing))
                    may.SetPositionAndRotation(wing, assaultHeading);
            }
            TickCityAssault();
            if (heliStep != HeliStep.Off)
            {
                if (TickHelicopter()) CompleteStreetBattle();
                return;
            }
            if (rooftopStarted)
            {
                if (TickRooftopAssault() && !BeginHelicopterAssault()) CompleteStreetBattle();
                return;
            }
            TickCityWaves();
            if (TryBeginSquadArrival()) return;
            TickMaximusRooftopVoice();
            RaiseResidentAlarm();
            if (approachingMeridian)
            {
                TickAssaultApproach();
                TickStreetBattle();
                TickAttackers(may);
                return;
            }
            if (!playMaximusRooftopVoiceTest || !cityAssaultRoot || rooftopTake >= RooftopTakes.Length)
            {
                TickCombatDialogue();
                TickEarthSquadBarks();
            }
            TickStreetBattle();
            if (TickReinforcements()) return;
            if (attackers.All(a => !a.Alive))
            {
                if (!BeginRooftopAssault()) CompleteStreetBattle();
                return;
            }
            if (!MayInPickup)
            {
                BeginMayCombatMotion();
                if (!may || !FollowAirbornePlayer()) TickMayFootwork();
                Support(may, true);
            }
            TickAttackers(may);
        }

        void CompleteStreetBattle()
        {
            mayAnimator?.SetShooting(false);
            StopCityAssault();
            BeginPortalCampaign();
        }

        bool MayInPickup => may && (may.GetComponentInParent<CombatPickupTruck>() || may.GetComponentInParent<FAHHoverbike>());

        internal MainHubFemaleSoldierCompanion PickupAlly => phase is Phase.Battle or Phase.Portals or Phase.Recovery ? mayAI : null;

        internal void BoardPickupAlly(MainHubFemaleSoldierCompanion ally)
        {
            if (ally == mayAI) EndMayCombatMotion();
        }

        internal bool PickupThreat(Vector3 center, out Transform target, out Vector3 aim, out int close,
            Predicate<Vector3> canAim = null)
        {
            target = null;
            aim = default;
            close = 0;
            if (phase is not (Phase.Battle or Phase.Portals or Phase.Recovery or Phase.Patrol) || attackers == null) return false;
            float nearest = 75f * 75f;
            foreach (var enemy in attackers)
            {
                if (!enemy.Alive || !enemy.Body.activeInHierarchy || enemy.Body.transform == escapeCommander) continue;
                float range = (enemy.Aim - center).sqrMagnitude;
                if (range < 17f * 17f) close++;
                if (range >= nearest || (canAim != null && !canAim(enemy.Aim))) continue;
                nearest = range;
                target = enemy.Body.transform;
                aim = enemy.Aim;
            }
            if (phase == Phase.Portals)
            {
                foreach (var gate in gates)
                {
                    if (gate.Closed) continue;
                    float range = (gate.Core.position - center).sqrMagnitude;
                    if (range > 31f * 31f || range >= nearest || (canAim != null && !canAim(gate.Core.position))) continue;
                    nearest = range;
                    target = gate.Core;
                    aim = gate.Core.position;
                }
            }
            return target;
        }

        internal bool ShootFromPickup(Transform target, Transform gunner, Vector3 muzzle)
        {
            if (!target || !gunner || attackers == null) return false;
            if (phase == Phase.Portals)
            {
                var gate = gates.Find(candidate => !candidate.Closed && candidate.Core == target);
                if (gate != null && (gate.Core.position - muzzle).sqrMagnitude < 33f * 33f &&
                    LineOfFire(muzzle, gate.Core.position, gunner, gate.Core))
                {
                    Beam(muzzle, gate.Core.position, true);
                    gate.Health.TakeDamage(18f, gunner.gameObject);
                    return true;
                }
            }
            foreach (var enemy in attackers)
            {
                if (!enemy.Alive || enemy.Body.transform != target || (enemy.Aim - muzzle).sqrMagnitude > 38f * 38f ||
                    !LineOfFire(muzzle, enemy.Aim, gunner, target)) continue;
                Beam(muzzle, enemy.Aim, true);
                float damage = phase == Phase.Battle ? Mathf.Min(16f, enemy.Health.CurrentHealth - enemy.Health.MaxHealth * .25f) : 16f;
                if (damage > 0f) enemy.Health.TakeDamage(damage, gunner.gameObject);
                return true;
            }
            return false;
        }

        void BeginMayCombatMotion()
        {
            if (!may || mayCombatMotion) return;
            mayCombatMotion = InvasionCombatMotion.Attach(may.gameObject);
            mayCoverAnchor = may.position;
            mayShots = 0;
            mayDodgeUntil = 0f;
            mayReloadAt = 0f;
            mayHidingUntil = 0f;
            maySeekCoverAt = Time.time + 3f;
        }

        void EndMayCombatMotion()
        {
            if (mayCombatMotion) mayCombatMotion.Release();
            mayCombatMotion = null;
            mayAnimator?.SetShooting(false);
        }

        void TickMayFootwork()
        {
            if (!mayCombatMotion || (may && may.TryGetComponent<CompanionBedSleep>(out var home) && home.VehicleSeated)) return;
            if (phase == Phase.Battle && mayAgent)
            {
                if (Time.time >= maySeekCoverAt)
                {
                    maySeekCoverAt = Time.time + 7f;
                    var threat = attackers.FirstOrDefault(a => a.Alive && a.Body.activeInHierarchy);
                    var filter = new NavMeshQueryFilter { agentTypeID = mayAgent.agentTypeID, areaMask = mayAgent.areaMask };
                    if (threat != null && CombatCover.TryFind(may, threat.Body.transform, mayAgent, false, out var cover) &&
                        !NavMesh.Raycast(may.position, cover, out _, filter))
                    {
                        mayCoverReturn = may.position;
                        mayInvasionCover = cover;
                        mayHidingUntil = Time.time + 2.8f;
                    }
                }
                if (mayHidingUntil > 0f)
                {
                    bool hiding = Time.time < mayHidingUntil;
                    Vector3 destination = hiding ? mayInvasionCover : mayCoverReturn;
                    if ((destination - may.position).sqrMagnitude > .12f)
                    {
                        Vector3 delta = destination - may.position;
                        float coverStep = Mathf.Min(delta.magnitude, Time.deltaTime * 3.7f);
                        if (!Physics.SphereCast(may.position + Vector3.up * .85f, .24f, delta.normalized,
                            out _, coverStep + .19f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                        {
                            Face(may, destination);
                            may.position += delta.normalized * coverStep;
                            mayCombatMotion.Step(InvasionCombatMotion.Pose.Run);
                        }
                    }
                    else if (!hiding) mayHidingUntil = 0f;
                    if (hiding || (mayHidingUntil > 0f && Time.time < mayHidingUntil + 2.4f)) return;
                    mayHidingUntil = 0f;
                }
            }
            if (mayReloadAt > 0f && Time.time >= mayReloadAt)
            {
                mayReloadAt = 0f;
                mayCombatMotion.Reload();
            }
            if (Time.time >= mayDodgeUntil) return;
            float direction = (mayShots / 4) % 2 == 0 ? 1f : -1f;
            Vector3 step = may.right * (direction * 2.1f * Time.deltaTime);
            if (step.sqrMagnitude <= 0f) return;
            Vector3 foot = Ground(may.position + step);
            if ((foot - mayCoverAnchor).sqrMagnitude > 4f || Mathf.Abs(foot.y - may.position.y) > .22f ||
                Physics.SphereCast(may.position + Vector3.up * .8f, .22f, step.normalized,
                    out _, step.magnitude + .32f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return;
            may.position = foot;
            mayCombatMotion.Step(direction > 0f ? InvasionCombatMotion.Pose.Right : InvasionCombatMotion.Pose.Left);
        }

        float nextTargetCall;
        void Support(Transform shooter, bool isMay)
        {
            if (!shooter || Time.time < nextSupport || (isMay && Time.time < mayHidingUntil)) return;
            nextSupport = Time.time + 1.05f;
            var target = rooftopStarted && phase == Phase.Battle
                ? ClosestAssaultTarget(shooter.position)
                : attackers.FirstOrDefault(a => a.Alive && a.Body.transform != escapeCommander);
            if (target == null) return;
            Face(shooter, target.Aim);
            if (isMay && Time.time < mayDodgeUntil) return;
            var muzzle = shooter.position + Vector3.up * 1.35f + shooter.forward * .42f;
            if (!LineOfFire(muzzle, target.Aim, shooter, target.Body.transform)) return;
            if (isMay)
            {
                if (phase==Phase.Battle && Time.time>=nextTargetCall && Time.unscaledTime>=subtitleUntil)
                {
                    var relative=player.transform.InverseTransformPoint(target.Aim);
                    string bearing=relative.z<0f ? "behind us" : Mathf.Abs(relative.x)<relative.z*.5f ?
                        "straight ahead" : relative.x<0f ? "on the left" : "on the right";
                    Speak(null,"Maxime","Contact "+bearing+"!",true,shooter);
                    nextTargetCall=Time.time+14f;
                }
                if (mayCombatMotion) mayCombatMotion.Fire();
                else mayAnimator?.SetShooting(true);
                if (++mayShots % 4 == 0)
                {
                    mayDodgeUntil = Time.time + .55f;
                    mayReloadAt = mayDodgeUntil;
                    nextSupport = mayReloadAt + .8f;
                }
            }
            Beam(muzzle, target.Aim, true);
            // The opening needs the player's help. May can soften up the attackers.
            if (!isMay || phase == Phase.Battle)
                target.Health.TakeDamage(Mathf.Min(isMay ? 3.5f : 9f, Mathf.Max(0, target.Health.CurrentHealth - (isMay ? target.Health.MaxHealth * .5f : 0f))), shooter.gameObject);
        }

        void TickAttackers(Transform support)
        {
            float now = Time.time;
            for (int i = 0; i < attackers.Length; i++)
            {
                var enemy = attackers[i];
                if (!enemy.Alive || !enemy.Body.activeInHierarchy || enemy.Body.transform == escapeCommander || enemy.Deploying) continue;
                if (enemy.ReloadAt > 0f && now >= enemy.ReloadAt)
                {
                    enemy.ReloadAt = 0f;
                    enemy.Motion?.Reload();
                    enemy.NextShot = Mathf.Max(enemy.NextShot, now + .85f);
                }
                if ((enemy.Reactions && enemy.Reactions.Interrupted) || PinprickCompression.IsCompressing(enemy.Body))
                { enemy.Target = null; continue; }
                if (enemy.Target)
                {
                    if (now < enemy.FireAt) continue;
                    var lockedTarget = enemy.Target;
                    enemy.Target = null;
                    if (!lockedTarget.gameObject.activeInHierarchy) continue;
                    var liveAim = StreetTargetPoint(lockedTarget, enemy.AimedRegion);
                    bool hit = (liveAim - enemy.AimAt).sqrMagnitude <= (enemy.Commander ? 2.4f : 1.3f);
                    var aim = hit ? liveAim : enemy.AimAt;
                    if (LineOfFire(enemy.Aim, aim, enemy.Body.transform, lockedTarget))
                    {
                        enemy.Motion?.Fire();
                        enemy.LastShot = now;
                        if (++enemy.BurstCount % 5 == 0)
                            enemy.ReloadAt = now + .22f;
                        Beam(enemy.Aim, aim, false, enemy.Commander);
                        if (lockedTarget == player.transform && hit && !player.IsDead)
                            playerHealth?.TakeDamage(enemy.Commander ? 48f : 21f, enemy.Body);
                        else if (hit) DamageStreetTarget(lockedTarget, enemy);
                    }
                    continue;
                }

                var target = SelectStreetTarget(enemy, i, support);
                if (!target)
                {
                    enemy.SetCrouch(false);
                    if (!enemy.Rooftop) PatrolAssaultRoute(enemy, i);
                    continue;
                }
                var region = ChooseStreetRegion(target);
                var aimAt = StreetTargetPoint(target, region);
                float distance = (aimAt - enemy.Aim).magnitude;
                if (distance > (enemy.Rooftop ? 78f : 60f))
                {
                    enemy.SetCrouch(false);
                    if (!enemy.Rooftop) PatrolAssaultRoute(enemy, i);
                    continue;
                }
                Face(enemy.Body.transform, aimAt);
                if (phase is Phase.Battle or Phase.Portals)
                {
                    if (MoveWithSquad(enemy, i, target, aimAt)) continue;
                }
                else if (!enemy.Rooftop) AdvanceEnemy(enemy, target.position, i);
                if (enemy.Crouched || now < enemy.NextShot || distance > (enemy.Rooftop ? 64f : 36f) ||
                    !LineOfFire(enemy.Aim, aimAt, enemy.Body.transform, target)) continue;

                bool execution = PrepareStreetExecution(enemy, target, distance, i);
                if (execution)
                {
                    region = HumanHitRegion.Head;
                    aimAt = StreetTargetPoint(target, region);
                }
                enemy.Motion?.Charge();
                enemy.Target = target;
                enemy.AimedRegion = region;
                var prediction = target == player.transform
                    ? Vector3.ClampMagnitude(player.CharacterVelocity * (enemy.Commander ? .36f : .20f), 3.5f) : Vector3.zero;
                enemy.AimAt = aimAt + Vector3.ProjectOnPlane(prediction, Vector3.up);
                enemy.FireAt = now + (execution ? 2.35f : enemy.Commander ? .72f : .38f);
                enemy.NextShot = enemy.FireAt + (enemy.Commander ? 1.63f : 1.27f + (i % 3) * .16f);
                if (enemy.CoverTarget) enemy.NextShot += .65f;
                var charge = new GameObject("Earth weapon charging");
                charge.transform.SetParent(enemy.Body.transform, true);
                charge.transform.position = enemy.Aim;
                var light = charge.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = new Color(1f, .23f, .045f);
                light.intensity = .75f;
                light.range = 2.4f;
                Destroy(charge, enemy.FireAt - now);
            }
        }

        void AdvanceEnemy(Combatant enemy, Vector3 target, int lane)
        {
            var body = enemy.Body.transform;
            target = AssaultRouteSteering(enemy, target);
            var heading = Vector3.ProjectOnPlane(target - body.position, Vector3.up).normalized;
            if (heading.sqrMagnitude < .1f) return;
            var lateral = Vector3.Cross(Vector3.up, heading) * (lane == 1 ? -.38f : lane == 2 ? .38f : 0f);
            float distance = Vector3.ProjectOnPlane(target - body.position, Vector3.up).magnitude;
            float engagement = enemy.Commander ? 15f : 10f;
            bool rushing = distance > engagement + 7f ;
            float radial = distance > engagement + 2f ? 1f : distance < engagement - 3f ? -.8f : 0f;
            var side = Vector3.Cross(Vector3.up, heading);
            float rhythm = Mathf.Sin(Time.time * 1.4f + lane * 2.1f);
            Vector3 movement = radial == 1f ? heading + lateral : heading * radial + side * rhythm;
            if (movement.sqrMagnitude < .10f) return;
            var step = movement.normalized * (rushing ? 3.6f : 2.35f) * Time.deltaTime;
            var foot = Ground(body.position + step);
            if (Mathf.Abs(foot.y - body.position.y) > .29f ||
                Physics.SphereCast(body.position + Vector3.up * .9f, .31f, step.normalized,
                    out _, step.magnitude + .48f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return;
            if ((foot - raidCenter).sqrMagnitude > StreetAssaultRadius * StreetAssaultRadius) return;
            body.position = foot;
            var local = body.InverseTransformDirection(step);
            enemy.Motion?.Step(rushing ? InvasionCombatMotion.Pose.Run :
                Mathf.Abs(local.x) > Mathf.Abs(local.z) ? (local.x < 0 ? InvasionCombatMotion.Pose.Left : InvasionCombatMotion.Pose.Right) :
                local.z < 0 ? InvasionCombatMotion.Pose.Back : InvasionCombatMotion.Pose.Walk);
        }
        void TickPatrol()
        {
            // A recovery group can outlive its encounter when returning to free roam.
            if (group && attackers == null)
            {
                RetireStreetBattle();
                SetRaidBlackout(false);
                Destroy(group);
                group = null;
                nextRaid = Time.time + 95f;
                return;
            }
            if (group)
            {
                bool leftArea = (player.transform.position - raidCenter).sqrMagnitude > (AssaultRadius + 70f) * (AssaultRadius + 70f);
                if (!leftArea) RaiseResidentAlarm();
                if (!leftArea && TickReinforcements()) return;
                bool waveCleared = attackers.All(a => !a.Alive);

                if (leftArea || waveCleared)
                {
                    SetRaidBlackout(false);
                    RetireStreetBattle();
                    if (!leftArea) Announce("Incursion repelled · " + SurvivorReport());
                    Destroy(group);
                    group = null;
                    nextRaid = Time.time + UnityEngine.Random.Range(95f, 175f);
                    return;
                }
                TickStreetBattle();
                TickAttackers(CompanionBedSleep.CommandOwner?.transform);
                return;
            }
            if (Time.time < nextRaid || !player.gameObject.activeInHierarchy || player.IsDead) return;
            int pick = -1;
            float nearest = 72 * 72;
            for (int i = 0; i < Sites.Length; i++)
            {
                var distance = (player.transform.position - Sites[i].Point).sqrMagnitude;
                if (i == previousSite || distance < 16 * 16 || distance >= nearest) continue;
                pick = i;
                nearest = distance;
            }
            if (pick < 0) { nextRaid = Time.time + 4f; return; }
            previousSite = pick;
            var site = Sites[pick];
            PrepareRaid(site.Name + " invasion encounter", site.Point);
            SetRaidBlackout(true);
            BeginDropship();
            Announce(site.Name + " · Earth incursion inbound");
        }

        void FinishOpening()
        {
            ReleaseCamera();
            BeginMeridianRecovery();
            beginMission?.Invoke();
            beginMission = null;
            if (cityRecoveryConfigured) return;
            SetPhase(Phase.Patrol);
            nextRaid = Time.time + 95f;
        }

        void MovePlayer(Vector3 position, Quaternion rotation)
        {
            var controller = player.GetComponent<CharacterController>();
            bool wasEnabled = controller && controller.enabled;
            if (controller) controller.enabled = false;
            player.transform.SetPositionAndRotation(position, rotation);
            player.CharacterVelocity = Vector3.zero;
            if (controller) controller.enabled = wasEnabled;
        }

        static Vector3 Ground(Vector3 point)
        {
            foreach (var hit in Physics.RaycastAll(point + Vector3.up * 1.5f, Vector3.down, 3f,
                         Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
            {
                if (hit.normal.y < .65f || hit.rigidbody || hit.collider.GetComponentInParent<Actor>() || hit.collider.GetComponentInParent<Damageable>()) continue;
                return hit.point + Vector3.up * .035f;
            }
            return point;
        }

        static bool LineOfFire(Vector3 from, Vector3 to, Transform shooter, Transform target)
        {
            var delta = to - from;
            foreach (var hit in Physics.RaycastAll(from, delta.normalized, delta.magnitude,
                         Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                if ((!shooter || !hit.transform.IsChildOf(shooter)) &&
                    (!target || !hit.transform.IsChildOf(target))) return false;
            return true;
        }

        static void Face(Transform body, Vector3 aim)
        {
            var direction = Vector3.ProjectOnPlane(aim - body.position, Vector3.up);
            if (direction.sqrMagnitude > .01f) body.rotation = Quaternion.LookRotation(direction);
        }

        void Beam(Vector3 from, Vector3 to, bool human, bool commander = false)
        {
            ReportStreetGunfire(from, to);
            if (!human) NpcReactionNotes.Report(NpcReactionNotes.Event.Gunfire, from, hostile: true);
            float surfaceRange = phase == Phase.CarrierDeck ? 0f : 75f;
            if (groundGunfire && groundGunfire.Report)
            {
                PlayEnemySound(FAHArmoryPresentation.CombatReport(!human), from, human ? .62f : .76f,
                    UnityEngine.Random.Range(.94f, 1.06f) * (commander ? .83f : 1f), surfaceRange: surfaceRange);
                Vector3 shot = to - from;
                if (shot.sqrMagnitude > .001f)
                {
                    groundGunfire.Flash(from, shot.normalized, commander ? 1.35f : 1f);
                    if (Physics.Raycast(from + shot.normalized * .12f, shot.normalized, out var hit, shot.magnitude + .25f,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && hit.distance > .9f)
                        groundGunfire.Impact(hit.point, hit.normal);
                }
            }
            else
            {
                var sound = mayAI ? mayAI.CompanionWeaponPrefab : null;
                if (human && sound && sound.ShootSfx) PlayEnemySound(sound.ShootSfx, from, .48f, 1f, surfaceRange: surfaceRange);
                if (!human) PlayEnemySound(commander ? commanderShot : soldierShot, from, .8f, commander ? .8f : 1f, surfaceRange: surfaceRange);
            }
            if (!beamMaterial)
            {
                var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                if (!shader) return;
                beamMaterial = new Material(shader);
            }
            var trail = new GameObject("Invasion fire");
            trail.transform.SetParent(group.transform, false);
            var line = trail.AddComponent<LineRenderer>();
            line.sharedMaterial = beamMaterial;
            line.startColor = line.endColor = new Color(1f, human ? .84f : .66f, .34f, .7f);
            line.startWidth = .021f;
            line.endWidth = .008f;
            line.positionCount = 2;
            line.SetPosition(0, from);
            line.SetPosition(1, to);
            Destroy(trail, .048f);
        }

        void Announce(string text)
        {
            announcement = text;
            announcementUntil = Time.unscaledTime + 6f;
        }

        void OnDestroy()
        {
            if (mechRigMesh) Destroy(mechRigMesh);
        }

        void OnEnable()
        {
            if (phase == Phase.Battle) ListenForBattleEvents();
        }

        void OnDisable()
        {
            EndHighwayRide();
            StopBattleEvents();
            RestoreRescueCast();
            EndHelicopter();
            SetFlightBudget(false);
            SetCityEffectsPaused(false);
            ClearFlightCinematics();
            if (freeJet) EndFreeJet();
            else ClearFreeOrbit();
            StopCityAssault();
            StopSurfaceCombatAudio();
            EndFirstOrbitCloseup();
            ResetMissionView();
            if (tacticalCamera) tacticalCamera.Suspend();
            UnregisterStreetBattle();
            ReleaseBrawl();
            ReleasePursuit();
            EndMayCombatMotion();
            StopStoryDialogue();
            if (orbitalView) EndOrbitalShot();
            foreach (var material in newYorkMaterials) if (material) Destroy(material);
            newYorkMaterials.Clear();
            ReleaseCamera();
            if (beamMaterial) Destroy(beamMaterial);
            foreach (var material in infantryArmor.Values) if (material) Destroy(material);
            if (flightBeam) Destroy(flightBeam);
            if (starMaterial) Destroy(starMaterial);
            if (podHull) Destroy(podHull);
            if (podHeat) Destroy(podHeat);
            ReleaseRaidVisors();
            ReleaseIncidentMaterials();
            ReleaseCityRecovery();
            ReleaseShadows();
            ReleasePortalCampaign();
            if (maxCarrierGun) Destroy(maxCarrierGun.gameObject);
            foreach (var material in carrierSurfaces) if (material) Destroy(material);
        }

        void OnGUI()
        {
            if (OrbitalPrisonWalkthrough.CampaignTransportActive) return;
            if (homeFade > 0f) { DrawHomeFade(); return; }
            if (chapter != FreeRoamSession.MissionChapter.FullMission && !ShadowsActive)
                GUI.Box(new Rect((Screen.width - 250f) * .5f, Screen.height - 30f, 250f, 25f),
                    ShadowsActive ? "F7 · Return to title" : "F7 / Menu · Return to chapters");
            if (freeJet) { DrawFreeJet(); return; }
            if (!PhotoMode.IsActive && !FieldTerminal.CapturesInput && !MoonMission.AtDebrief &&
                !MoonMission.CinematicActive && !MoonMission.CapturesInput && AtMarsLaunchPad())
                ReadableGameText.DrawNotice("SPACEPORT 2 · I / Y to launch", .83f);
            if (phase == Phase.Shadows) { DrawShadowsMission(); return; }
            if (squadArrivalRoot)
            {
                DrawVoiceCaption();
                ReadableGameText.DrawNotice("Enter / A · Skip cutscene", .16f);
                return;
            }
            if (storyboardPresentation && phase is not (Phase.Ascent or Phase.Landing or Phase.Boarding)) DrawStoryboardBeat();
            else if (phase == Phase.Launching) DrawPhaseCard("INTERCEPT", "Maxime is on your wing", 2.8f);
            else if (phase == Phase.Ascent) DrawPhaseCard("BREAK ORBIT", "Earth’s fleet is retreating", 2.6f);
            else if (phase == Phase.Victory) DrawPhaseCard("CARRIER DOWN", "The fleet is withdrawing", 2.7f);
            else if (phase == Phase.Landing) DrawPhaseCard("MARS APPROACH", "Returning to Glass Meridian", 3.2f);
            if (DrawDogfight())
            {
                DrawAtmosphereTransition();
                DrawVoiceCaption();
                return;
            }
            DrawRaidVisor();
            float w = Screen.width, h = Screen.height;
            if (cinema)
            {
                float bars = 1f;
                if (phase == Phase.Boarding)
                {
                    if (boardingBeat == BoardingBeat.Regroup) bars = Mathf.SmoothStep(0f, 1f, boardingTime / 1.2f);
                    if (boardingBeat == BoardingBeat.Disembark) bars = 1f - Mathf.SmoothStep(0f, 1f, boardingTime / DisembarkDuration);
                }
                GUI.DrawTexture(new Rect(0, 0, w, h * .088f * bars), Texture2D.blackTexture);
                GUI.DrawTexture(new Rect(0, h * (1f - .102f * bars), w, h * .102f * bars), Texture2D.blackTexture);
            }
            float cutsceneTime = Time.unscaledTime - since;
            string line = phase switch
            {
                Phase.OpeningFailed => "Invasion could not start. Return to the title screen and select Mission 01 again.",
                Phase.Cutscene when cutsceneTime >= OpeningStreetAt + 7f => null,
                Phase.Cutscene when cutsceneTime < HighwayAt => "MARS ORBIT  ·  EARTH ASSAULT FLEET",
                Phase.Cutscene when cutsceneTime < OpeningStreetAt => null,
                Phase.Cutscene when cutsceneTime < OpeningStreetAt + 3.5f => "MERIDIAN EMERGENCY BROADCAST\nIncoming objects. Take shelter immediately.",
                Phase.Cutscene => "MERIDIAN EMERGENCY BROADCAST\nMultiple landings confirmed. Stay off the streets.",
                Phase.Battle when reinforcementsIncoming => "EARTH DROPSHIP INBOUND · Take cover.",
                Phase.Battle when heliStep != HeliStep.Off => $"DOOR GUN   /   ROOF {heliSegment+1} OF {rooftopPositions.Count}\n{(turretOverheated ? "COOLING" : $"Heat {Mathf.RoundToInt(turretHeat*100)}%")}   ·   {attackers.Count(a=>a.Alive)} targets".Trim(),
                Phase.Battle when rooftopStarted => $"ROOFTOP ASSAULT · {attackers.Count(a => a.Alive)} paratroopers remaining\nJets down {cityJetsDown}",
                Phase.Battle when approachingMeridian => "GLASS MERIDIAN UNDER ATTACK\nReach the city with Maxime",
                Phase.Battle => $"EARTH ASSAULT FORCE · {attackers.Count(a => a.Alive)} ground troops remaining\n{SurvivorReport()} · Jets down {cityJetsDown}",
                Phase.Portals when invasionBike && invasionBike.IsDriving && GatesRemaining == 0 && attackers.All(enemy => !enemy.Alive) =>
                    "Pull over and dismount to continue to the airstrip.",
                Phase.Portals => $"INVASION · BREACH GATES {gates.Count - GatesRemaining}/{gates.Count}\nEarth troops remaining {attackers.Count(enemy => enemy.Alive)} · {SurvivorReport()}",
                Phase.Runway => NearLaunch() ? "E / X  ·  Board the interceptor. Maxime will fly on your wing." : "Earth strike jets are over Meridian · Reach the interceptors.",
                Phase.Launching => "INTERCEPTORS · Launching",
                Phase.CarrierDeck when reactorDestroyed => "REACTOR DESTROYED · Return to the flight deck",
                Phase.CarrierDeck when MechFightActive => $"REACTOR GUARD MECH · {Mathf.CeilToInt(carrierMechHealth.GetRatio() * 100f)}% hull",
                Phase.CarrierDeck when carrierReward && !reactorHealth.Invincible =>
                    "CINDERBREAKER · Pick up the scattergun beside the mech wreck",
                Phase.CarrierDeck => $"CARRIER BOARDING · Earth guards remaining {attackers.Count(enemy => enemy.Alive)}",
                Phase.Victory => "EARTH CARRIER DISABLED",
                Phase.RecorderReveal => "EARTH FLIGHT RECORDER · Mars relay authorization found",
                Phase.Landing => "GLASS MERIDIAN · Returning to the streets",
                Phase.Debrief => NearMay() ? "E / X  ·  Speak to Maxime" : "Attack repelled · Follow the waypoint back to Maxime.",
                _ => Time.unscaledTime < announcementUntil ? announcement : null
            };
            if (FieldTerminal.CapturesInput || PhotoMode.IsActive) return;
            if (phase == Phase.Cutscene && cutsceneTime >= HighwayAt && cutsceneTime < OpeningStreetAt)
                DrawHighwayComms(cutsceneTime-HighwayAt);
            DrawVoiceCaption();
            if (ViewControlActive) DrawInvasionWaypoint();
            if (phase == Phase.Battle) DrawStreetRocketStatus();
            if (line == null) return;
            if (phase is Phase.Battle or Phase.Portals or Phase.CarrierDeck)
            {
                DrawMissionStatus(line);
                return;
            }
            ReadableGameText.DrawNotice(line,.81f);
            DrawAtmosphereTransition();
        }
    }
}
