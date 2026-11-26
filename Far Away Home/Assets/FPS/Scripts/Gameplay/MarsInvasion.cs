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
        enum Phase { Waiting, Cutscene, Battle, Disarm, Brawl, HoverIntro, HoverPursuit, Runway, Launching, Dogfight, Victory, OrbitCruise, Landing, Debrief, Recovery, RecorderReveal, Patrol }
        internal const string Prologue =
            "Humanity once called Earth home. But when powerful cyborg armies turned against mankind, humans were forced to abandon their planet and escape to Mars.\n\n" +
            "For years, Mars was humanity's last hope for survival. New cities were built, and life slowly began again.\n\n" +
            "But the cyborgs followed.\n\n" +
            "Now, enemy cyborgs and robotic soldiers appear without warning, attacking different cities and settlements across Mars. Humanity is once again fighting for survival.";
        static readonly Vector3 Opening = new(1030f, -5.83f, -65f);
        static readonly (string Name, Vector3 Point)[] Sites =
        {
            ("Glass Meridian", new Vector3(1080, -5.96f, -108)),
            ("Helix City", new Vector3(89, -11.73f, -138)),
            ("Aurora City", new Vector3(-57, -12.27f, -218)),
            ("Redstone", new Vector3(192, -12.31f, -93))
        };
        internal static bool CapturesInput { get; private set; }

        sealed class Combatant
        {
            internal GameObject Body;
            internal Health Health;
            internal InvasionCombatMotion Motion;
            internal FAHEnemyCombatReactions Reactions;
            internal float NextShot;
            internal int BurstCount;
            internal float ReloadAt;
            internal float FireAt;
            internal Transform Target;
            internal Vector3 AimAt;
            internal bool Heavy, Drone;
            internal bool Commander => Health.MaxHealth >= 300f && !Heavy;
            internal bool Alive => Body && Health.CurrentHealth > 0f;
            internal Vector3 Aim => Body.transform.position + Vector3.up * (Heavy ? 2.1f : Commander || Health.MaxHealth >= 260 ? 1.55f : Drone ? .48f : 1f);
        }

        Phase phase;
        PlayerCharacterController player;
        Health playerHealth;
        HomecomingMission mission;
        Action beginMission;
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
        GameObject commanderModel, soldierModel, civilianModel, heavyModel, droneModel;
        GameObject group, defender;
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
        bool civilianShots, playerWasDown, attackersDeployed, mayTakesFire;
        Vector3 battleStart, raidCenter;
        float since, nextSupport, nextRaid, announcementUntil;
        int previousSite = -1;
        string announcement;
        GUIStyle caption;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => CapturesInput = false;

        internal static bool Install(FreeRoamSession session, HomecomingMission mission = null, Action beginMission = null)
        {
            var commander = Resources.Load<GameObject>("WorldAdditions/invasion-minhdaow-cyborg");
            if (!commander) commander = Resources.Load<GameObject>("WorldAdditions/invasion-commander");
            var soldier = Resources.Load<GameObject>("WorldAdditions/invasion-soldier");
            var cast = Resources.Load<PenalColonyCast>("PenalColonyCast");
            if (!commander || !soldier || !cast || !session.Player)
            {
                Debug.LogWarning("Mars invasion assets are unavailable.", session);
                return false;
            }
            var director = session.gameObject.AddComponent<MarsInvasion>();
            director.player = session.Player;
            director.playerHealth = session.Player.GetComponent<Health>();
            director.commanderModel = commander;
            director.soldierModel = soldier;
            director.heavyModel = Resources.Load<GameObject>("WorldAdditions/invasion-neurokron");
            director.droneModel = Resources.Load<GameObject>("WorldAdditions/invasion-recon-drone");
            director.civilianModel = Resources.Load<GameObject>("WorldAdditions/invasion-civilian");
            director.cast = cast;
            director.LoadEnemyAudio();
            director.groundGunfire = director.gameObject.AddComponent<InvasionGunfire>();
            director.groundGunfire.Player = session.Player.GetComponent<PlayerWeaponsManager>();
            director.mission = mission;
            director.beginMission = beginMission;
            director.SetPhase(mission ? Phase.Waiting : Phase.Patrol);
            director.nextRaid = Time.time + 95f;
            return true;
        }

        internal bool CurrentObjective(out Transform point, out string label)
        {
            point = null;
            label = null;
            if (phase == Phase.Battle)
            {
                if (reinforcementsIncoming)
                {
                    point = groundBeacon;
                    label = "Take cover · Earth dropship inbound";
                    return true;
                }
                var enemy = attackers.FirstOrDefault(a => a.Alive);
                if (enemy == null) return false;
                point = enemy.Body.transform;
                label = enemy.Commander ? "Defeat the cyborg commander" : enemy.Heavy ? "Take down the Neurokron heavy" :
                    enemy.Drone ? "Shoot down the recon drone" : "Eliminate the remaining soldier bots";
            }
            else if (phase == Phase.HoverPursuit && pursuitCraft)
            {
                point = pursuitCraft.IsDriving ? pursuitMarker : pursuitCraft.transform;
                label = pursuitCraft.IsDriving ? "Pursue the commander's hovercraft" : "Mount the tandem hovercraft with Maxime";
            }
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
                case Phase.Disarm:
                case Phase.Brawl:
                case Phase.HoverIntro:
                case Phase.HoverPursuit:
                    cue = MarsScore.Cue.Combat;
                    return true;
                case Phase.Battle:
                    cue = groundWave > 1 ? MarsScore.Cue.Reinforcements : MarsScore.Cue.Combat;
                    return true;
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
            CompanionCameraOverlay.SetFlightComms(may, next == Phase.Dogfight || next == Phase.OrbitCruise);
            phase = next;
            if (next is Phase.Launching or Phase.Debrief or Phase.Recovery) SetRaidBlackout(false);
            if (next == Phase.Launching) Speak("janet_launch", "Maxime", MayLaunch, true);

            if (next == Phase.Victory) Speak("janet_victory", "Maxime", MayVictory, true);
            since = next == Phase.Battle || next == Phase.Patrol ? Time.time : Time.unscaledTime;
        }

        void Update()
        {
            if (!player) return;
            float elapsed = Time.unscaledTime - since;
            bool skip = Keyboard.current?.enterKey.wasPressedThisFrame == true ||
                        Gamepad.current?.buttonSouth.wasPressedThisFrame == true;
            switch (phase)
            {
                case Phase.Waiting:
                    if (elapsed > .3f) BeginOpening();
                    break;
                case Phase.Cutscene:
                    StageCutscene(elapsed);
                    if ((elapsed > 3f && skip) || elapsed > 16f)
                    {
                        EndOrbitalShot();
                        LandPods(true);
                        SetRaidBlackout(true, true);
                        DamageStreet();
                        DeployAttackers();
                        ShootCivilians();
                        ReleaseCamera();
                        SetPhase(Phase.Battle);
                    }
                    break;
                case Phase.Battle: TickBattle(); break;
                case Phase.Disarm: TickDisarm(elapsed); break;
                case Phase.Brawl: TickBrawl(); break;
                case Phase.HoverIntro: TickHoverIntro(elapsed); break;
                case Phase.HoverPursuit: TickHoverPursuit(); break;
                case Phase.Runway: TickRunway(elapsed); break;
                case Phase.Launching: TickLaunch(elapsed); break;
                case Phase.Dogfight: TickDogfight(); break;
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
                case Phase.Recovery: TickMeridianRecovery(); break;
                case Phase.RecorderReveal: TickRecorderReveal(elapsed, skip); break;
                case Phase.Patrol: TickPatrol(); break;
            }
        }

        bool NearMay() => may && (may.position - player.transform.position).sqrMagnitude <= 20.25f;

        void BeginOpening()
        {
            may = mission ? mission.Companion : null;
            if (!may || !player.PlayerCamera)
            {
                FinishOpening();
                return;
            }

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

            BeginMayCombatMotion();
            PrepareRaid("Glass Meridian opening attack", Opening + Vector3.right * 17f);
            foreach (var enemy in attackers) enemy.Body.SetActive(false);
            men = new[]
            {
                MakeCivilian(Ground(Opening + new Vector3(13f, 0f, 2.7f))),
                MakeCivilian(Ground(Opening + new Vector3(10f, 0f, 3.2f)))
            };
            PrepareStreetCar();
            TakeCamera();
            PrepareLanding();
            SetPhase(Phase.Cutscene);
        }

        void TakeCamera()
        {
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
            ApplyEditorMarsSky();
            cinema.enabled = true;
            cinema.tag = "MainCamera";
            cinema.transform.SetPositionAndRotation(camera.transform.position, camera.transform.rotation);
            shot.AddComponent<AudioListener>();
            camera.enabled = false;
            screenCanvases = FindObjectsByType<Canvas>().Where(c => c.enabled && c.renderMode != RenderMode.WorldSpace).ToArray();
            foreach (var canvas in screenCanvases) canvas.enabled = false;
        }

        void ReleaseCamera()
        {
            if (cinema)
            {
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

        void StageCutscene(float time)
        {
            if (time < 5f)
            {
                ShowOrbit(time);
                return;
            }
            EndOrbitalShot();
            time -= 5f;
            LandPods(false, time);
            if (time >= 2.35f) SetRaidBlackout(true);
            if (time >= 3.35f) DamageStreet();
            if (time >= 3.6f) DeployAttackers();
            if (time >= 3.6f && !civilianShots)
            {
                foreach (var civilian in men)
                {
                    if (!civilian) continue;
                    civilian.transform.position += Vector3.left * (2.2f * Time.deltaTime);
                    civilian.GetComponent<PenalColonyActor>()?.SetLocomotion(2.2f);
                }
            }
            if (time >= 4.25f) ShootCivilians();
            if (time >= 6f) Support(may, true);
            if (time >= 7f && !streetLinePlayed)
            {
                streetLinePlayed = true;
                Speak("janet_street", "Maxime", MayStreet, true);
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
            var focus = time < 4f ? raidCenter + new Vector3(4f, 2.4f, 0f) :
                time < 7f ? raidCenter + Vector3.up : may.position + Vector3.up * 1.25f;
            var offset = time < 4f ? new Vector3(-13, 4.5f, -3) :
                time < 7f ? new Vector3(-10, 2.25f, -3) : new Vector3(-3.5f, .35f, 1.5f);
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
            if (animator) civilian.AddComponent<PenalColonyActor>().Bind(animator, cast.CivilianIdle, cast.CivilianWalk, null);
            foreach (var collider in civilian.GetComponentsInChildren<Collider>()) collider.enabled = false;
            return civilian;
        }

        void DeployAttackers()
        {
            if (attackersDeployed) return;
            attackersDeployed = true;
            foreach (var enemy in attackers) enemy.Body.SetActive(true);
            Speak("norman_eliminate", "Commander", "Eliminate all resistance forces.");
        }

        void ShootCivilians()
        {
            if (civilianShots) return;
            civilianShots = true;
            for (int i = 0; i < men.Length; i++)
            {
                if (!men[i]) continue;
                Vector3 civilianAim = men[i].transform.position + Vector3.up;
                Face(attackers[i].Body.transform, civilianAim);
                attackers[i].Motion?.Fire();
                Beam(attackers[i].Aim, civilianAim, false);
                men[i].GetComponent<PenalColonyActor>()?.Hold();
                foreach (var animator in men[i].GetComponentsInChildren<Animator>()) animator.enabled = false;
                men[i].transform.Rotate(Vector3.forward, 90f, Space.World);
                men[i].transform.position += Vector3.up * .18f;
            }
        }

        void PrepareRaid(string label, Vector3 center)
        {
            group = new GameObject(label);
            group.transform.SetParent(transform, false);
            raidCenter = Ground(center);
            ResetWaves();
            attackers = new[]
            {
                SpawnEnemy("Earth cyborg commander", commanderModel, raidCenter, 420, 2.5f),
                SpawnEnemy("Earth soldier bot", soldierModel, Ground(raidCenter + new Vector3(-2, 0, -3)), 145, 1.65f),
                SpawnEnemy("Earth soldier bot", soldierModel, Ground(raidCenter + new Vector3(3, 0, 3)), 145, 1.65f)
            };
        }

        Combatant SpawnEnemy(string label, GameObject prefab, Vector3 point, float hp, float height,
            bool heavy = false, bool drone = false)
        {
            var root = new GameObject(label);
            root.transform.SetParent(group.transform, false);
            root.transform.SetPositionAndRotation(point + (drone ? Vector3.up * 1.8f : Vector3.zero), Quaternion.Euler(0, -90f, 0));
            var model = Instantiate(prefab, root.transform, false);
            foreach (var collider in model.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            if (!drone)
            {
                PenalColonyCampaign.UseUrpArmor(model, infantryArmor);
                HeroCelLighting.Attach(model);
            }
            var motion = InvasionCombatMotion.Attach(root, model.transform);
            var box = root.AddComponent<CapsuleCollider>();
            box.height = height;
            box.center = Vector3.up * (height * .5f);
            box.radius = drone ? .57f : heavy ? .88f : height * .24f;
            var health = root.AddComponent<Health>();
            health.MaxHealth = hp;
            health.Restore(hp);
            root.AddComponent<Damageable>();
            if (!drone) CitySecurityPatrol.AddHumanoidHitZones(model.GetComponentInChildren<Animator>(), root.layer);
            else
            {
                box.direction = 2;
                box.height = 1.65f;
                box.center = Vector3.up * .26f;
            }
            if (phase == Phase.Patrol && FindAnyObjectByType<ActorsManager>())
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
            // The mission commander survives the ground encounter to launch the pursuit.
            reactions.EnableFinisher = hp < 300 || heavy || phase != Phase.Battle;
            health.OnDamaged += (amount, source) =>
            {
                motion?.Flinch(amount / Mathf.Max(1f,hp),
                    source ? root.transform.InverseTransformDirection(root.transform.position - source.transform.position).normalized : Vector3.back);
                if (phase != Phase.Battle || hp < 300f || heavy || drone || health.GetRatio() > .30f || escapeCommander) return;
                health.CurrentHealth = Mathf.Max(1f, health.CurrentHealth);
                health.Invincible = true;
                escapeCommander = root.transform;
                root.name = "Disarmed Earth commander";
                DropCommanderWeapon(root.transform);
            };
            health.OnDie += () =>
            {
                foreach (var shape in root.GetComponentsInChildren<Collider>()) shape.enabled = false;
                if (hp >= 300 && !heavy && phase == Phase.Battle)
                {
                    escapeCommander = root.transform;
                    return;
                }
                PlayEnemySound(hp >= 260 ? commanderDeath : soldierDeath, root.transform.position + Vector3.up, .95f, 1f);
                motion?.Fall();
                WorldHackPanel.RegisterDevice(root,
                    $"earth-intel:{label}:{Mathf.RoundToInt(point.x)}:{Mathf.RoundToInt(point.z)}",
                    drone ? WorldHackTerminal.Device.Drone : WorldHackTerminal.Device.Cyborg);
                if (drone) StartCoroutine(DroneCrash(root.transform,Ground(root.transform.position) + Vector3.up * .24f));
                else if (motion && motion.HasRig) motion.BeginRagdoll();
            };
            return new Combatant { Body = root, Health = health, NextShot = Time.time + 1f, Heavy = heavy, Drone = drone, Motion = motion, Reactions = reactions };
        }

        System.Collections.IEnumerator DroneCrash(Transform drone, Vector3 ground)
        {
            Vector3 start = drone.position;
            Quaternion attitude = drone.rotation;
            float seconds = Mathf.Clamp(Mathf.Sqrt(2f * Vector3.Distance(start,ground)/9.81f),.25f,1.2f);
            for(float elapsed=0; drone && elapsed<seconds; elapsed+=Time.deltaTime)
            {
                float t=elapsed/seconds;
                drone.SetPositionAndRotation(Vector3.Lerp(start,ground,t*t),attitude * Quaternion.Euler(27*t,35*t,95*t));
                yield return null;
            }
            if (drone) drone.position=ground;
        }

        void TickBattle()
        {
            if (player.IsDead) { playerWasDown = true; return; }
            if (playerWasDown)
            {
                playerWasDown = false;
                MovePlayer(battleStart, Quaternion.Euler(0f, 90f, 0f));
            }
            TickCombatDialogue();
            if (TickReinforcements()) return;
            if (attackers.All(a => !a.Alive || a.Body.transform == escapeCommander))
            {
                mayAnimator?.SetShooting(false);
                if (!BeginReinforcements()) BeginDisarm();
                return;
            }
            if (!MayInPickup)
            {
                BeginMayCombatMotion();
                TickMayFootwork();
                Support(may, true);
            }
            TickAttackers(may);
        }

        bool MayInPickup => may && (may.GetComponentInParent<CombatPickupTruck>() || may.GetComponentInParent<FAHHoverbike>());

        internal MainHubFemaleSoldierCompanion PickupAlly => phase == Phase.Battle || phase == Phase.Recovery || phase == Phase.HoverPursuit ? mayAI : null;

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
            if (phase != Phase.Battle && phase != Phase.Recovery && phase != Phase.Patrol || attackers == null) return false;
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
            return target;
        }

        internal bool ShootFromPickup(Transform target, Transform gunner, Vector3 muzzle)
        {
            if (!target || !gunner || attackers == null) return false;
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
            if (!mayCombatMotion) return;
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

        void Support(Transform shooter, bool isMay)
        {
            if (!shooter || Time.time < nextSupport || (isMay && Time.time < mayHidingUntil)) return;
            nextSupport = Time.time + 1.05f;
            var target = attackers.FirstOrDefault(a => a.Alive && a.Body.transform != escapeCommander);
            if (target == null) return;
            Face(shooter, target.Aim);
            if (isMay && Time.time < mayDodgeUntil) return;
            var muzzle = shooter.position + Vector3.up * 1.35f + shooter.forward * .42f;
            if (!LineOfFire(muzzle, target.Aim, shooter, target.Body.transform)) return;
            if (isMay)
            {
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
                if (!enemy.Alive || enemy.Body.transform == escapeCommander) continue;
                if (enemy.ReloadAt > 0f && now >= enemy.ReloadAt)
                {
                    enemy.ReloadAt = 0f;
                    enemy.Motion?.Reload();
                    enemy.NextShot = Mathf.Max(enemy.NextShot, now + .85f);
                }
                if (enemy.Reactions && enemy.Reactions.Interrupted) { enemy.Target = null; continue; }
                if (enemy.Target)
                {
                    if (now < enemy.FireAt) continue;
                    var lockedTarget = enemy.Target;
                    enemy.Target = null;
                    if (!lockedTarget.gameObject.activeInHierarchy) continue;
                    var liveAim = lockedTarget.position + Vector3.up * 1.2f;
                    bool hit = (liveAim - enemy.AimAt).sqrMagnitude <= (enemy.Commander ? 2.4f : 1.3f);
                    var aim = hit ? liveAim : enemy.AimAt;
                    if (LineOfFire(enemy.Aim, aim, enemy.Body.transform, lockedTarget))
                    {
                        enemy.Motion?.Fire();
                        if (!enemy.Drone && ++enemy.BurstCount % 5 == 0)
                            enemy.ReloadAt = now + .22f;
                        Beam(enemy.Aim, aim, false, enemy.Commander || enemy.Heavy);
                        if (lockedTarget == player.transform && hit && !player.IsDead)
                            playerHealth?.TakeDamage(enemy.Heavy ? 70f : enemy.Commander ? 62f : enemy.Drone ? 21f : 32f, enemy.Body);
                    }
                    continue;
                }

                bool shootSupport = support && (!player.gameObject.activeInHierarchy || (i == 2 && Mathf.Repeat(now, 8f) < 2f));
                var target = shootSupport ? support : player.transform;
                if (!target.gameObject.activeInHierarchy) continue;
                var aimAt = target.position + Vector3.up * 1.2f;
                float distance = (aimAt - enemy.Aim).magnitude;
                if (distance > 60f) continue;
                Face(enemy.Body.transform, aimAt);
                if (enemy.Drone || enemy.Target == null)
                    AdvanceEnemy(enemy, target.position, i);
                if (now < enemy.NextShot || distance > 36f ||
                    !LineOfFire(enemy.Aim, aimAt, enemy.Body.transform, target)) continue;

                enemy.Motion?.Charge();
                enemy.Target = target;
                var prediction = target == player.transform
                    ? Vector3.ClampMagnitude(player.CharacterVelocity * (enemy.Commander ? .36f : .20f), 3.5f) : Vector3.zero;
                enemy.AimAt = aimAt + Vector3.ProjectOnPlane(prediction, Vector3.up);
                enemy.FireAt = now + (enemy.Heavy ? .95f : enemy.Commander ? .72f : .35f);
                enemy.NextShot = now + (enemy.Heavy ? 2.75f : enemy.Commander ? 2.35f : enemy.Drone ? 1.2f : 1.55f);
                var charge = new GameObject("Cyborg weapon charging");
                charge.transform.SetParent(enemy.Body.transform, true);
                charge.transform.position = enemy.Aim;
                var light = charge.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = new Color(1f, .23f, .045f);
                light.intensity = 2.2f;
                light.range = 4f;
                Destroy(charge, enemy.FireAt - now);
            }
        }

        void AdvanceEnemy(Combatant enemy, Vector3 target, int lane)
        {
            var body = enemy.Body.transform;
            var heading = Vector3.ProjectOnPlane(target - body.position, Vector3.up).normalized;
            if (heading.sqrMagnitude < .1f) return;
            var lateral = Vector3.Cross(Vector3.up, heading) * (lane == 1 ? -.38f : lane == 2 ? .38f : 0f);
            if (enemy.Drone)
            {
                ManeuverDrone(enemy, target, heading);
                return;
            }
            float distance = Vector3.ProjectOnPlane(target - body.position, Vector3.up).magnitude;
            float engagement = enemy.Heavy || enemy.Commander ? 15f : 10f;
            bool rushing = distance > engagement + 7f && !enemy.Heavy;
            float radial = distance > engagement + 2f ? 1f : distance < engagement - 3f ? -.8f : 0f;
            var side = Vector3.Cross(Vector3.up, heading);
            float rhythm = Mathf.Sin(Time.time * (enemy.Heavy ? .85f : 1.4f) + lane * 2.1f);
            Vector3 movement = radial == 1f ? heading + lateral : heading * radial + side * rhythm;
            if (movement.sqrMagnitude < .10f) return;
            var step = movement.normalized * (enemy.Heavy ? 1.28f : rushing ? 4f : 2.35f) * Time.deltaTime;
            var foot = Ground(body.position + step);
            if (Mathf.Abs(foot.y - body.position.y) > .29f ||
                Physics.SphereCast(body.position + Vector3.up * .9f, .31f, step.normalized,
                    out _, step.magnitude + .48f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return;
            if ((foot - raidCenter).sqrMagnitude > 42f * 42f) return;
            body.position = foot;
            var local = body.InverseTransformDirection(step);
            enemy.Motion?.Step(rushing ? InvasionCombatMotion.Pose.Run :
                Mathf.Abs(local.x) > Mathf.Abs(local.z) ? (local.x < 0 ? InvasionCombatMotion.Pose.Left : InvasionCombatMotion.Pose.Right) :
                local.z < 0 ? InvasionCombatMotion.Pose.Back : InvasionCombatMotion.Pose.Walk);
        }
        void ManeuverDrone(Combatant enemy, Vector3 target, Vector3 heading)
        {
            var body = enemy.Body.transform;
            float range = Vector3.ProjectOnPlane(target - body.position, Vector3.up).magnitude;
            var side = Vector3.Cross(Vector3.up, heading);
            var motion = heading * Mathf.Clamp((range - 12f) * .18f, -1f, 1f) + side * Mathf.Sin(Time.time * 1.5f) * 1.05f;
            var step = Vector3.ClampMagnitude(motion, 1.35f) * (4.8f * Time.deltaTime);
            var position = body.position + step;
            var floor = Ground(new Vector3(position.x, raidCenter.y, position.z));
            position.y = Mathf.MoveTowards(body.position.y, floor.y + 2f + Mathf.Sin(Time.time * 2.7f) * .36f, Time.deltaTime * 2.1f);
            var delta = position - body.position;
            if (delta.sqrMagnitude < .000001f || (position - raidCenter).sqrMagnitude > 43f * 43f ||
                Physics.SphereCast(body.position + Vector3.up * .48f, .38f, delta.normalized, out _,
                    delta.magnitude + .33f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return;
            body.position = position;
        }

        void TickPatrol()
        {
            if (group)
            {
                bool leftArea = (player.transform.position - raidCenter).sqrMagnitude > 130 * 130;
                if (!leftArea && TickReinforcements()) return;
                bool waveCleared = attackers.All(a => !a.Alive);
                if (!leftArea && waveCleared && BeginReinforcements()) return;
                if (leftArea || waveCleared)
                {
                    SetRaidBlackout(false);
                    if (!leftArea) Announce("Incursion repelled");
                    Destroy(group);
                    group = null;
                    nextRaid = Time.time + UnityEngine.Random.Range(95f, 175f);
                    return;
                }
                Support(defender ? defender.transform : null, false);
                TickAttackers(defender ? defender.transform : null);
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
            if (cast.Guard)
            {
                defender = Instantiate(cast.Guard, Ground(site.Point + Vector3.left * 8), Quaternion.identity, group.transform);
                defender.name = site.Name + " defender";
            }
            SetRaidBlackout(true);
            BeginDropship(true);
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
                if (!hit.transform.IsChildOf(shooter) && !hit.transform.IsChildOf(target)) return false;
            return true;
        }

        static void Face(Transform body, Vector3 aim)
        {
            var direction = Vector3.ProjectOnPlane(aim - body.position, Vector3.up);
            if (direction.sqrMagnitude > .01f) body.rotation = Quaternion.LookRotation(direction);
        }

        void Beam(Vector3 from, Vector3 to, bool human, bool commander = false)
        {
            if (groundGunfire && groundGunfire.Report)
            {
                PlayEnemySound(groundGunfire.Report, from, human ? .62f : .76f,
                    UnityEngine.Random.Range(.94f, 1.06f) * (commander ? .83f : 1f));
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
                if (human && sound && sound.ShootSfx) PlayEnemySound(sound.ShootSfx, from, .48f, 1f);
                if (!human) PlayEnemySound(commander ? commanderShot : soldierShot, from, .8f, commander ? .8f : 1f);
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

        void OnDisable()
        {
            ReleaseBrawl();
            ReleasePursuit();
            EndMayCombatMotion();
            StopStoryDialogue();
            if (orbitalView) EndOrbitalShot();
            if (cinema) ReleaseCamera();
            if (beamMaterial) Destroy(beamMaterial);
            foreach (var material in infantryArmor.Values) if (material) Destroy(material);
            if (flightBeam) Destroy(flightBeam);
            if (starMaterial) Destroy(starMaterial);
            if (podHull) Destroy(podHull);
            if (podHeat) Destroy(podHeat);
            ReleaseRaidVisors();
            ReleaseIncidentMaterials();
            ReleaseCityRecovery();
        }

        void OnGUI()
        {
            if (phase == Phase.Launching) DrawPhaseCard("INTERCEPT", "Maxime is on your wing", 2.8f);
            else if (phase == Phase.Victory) DrawPhaseCard("COMMANDER DOWN", "The city is clear", 2.7f);
            else if (phase == Phase.Landing) DrawPhaseCard("MARS APPROACH", "Returning to Glass Meridian", 3.2f);
            if (DrawBrawlAndPursuit() || DrawDogfight())
            {
                DrawAtmosphereTransition();
                DrawVoiceCaption();
                return;
            }
            DrawRaidVisor();
            float w = Screen.width, h = Screen.height;
            if (cinema)
            {
                GUI.DrawTexture(new Rect(0, 0, w, h * .088f), Texture2D.blackTexture);
                GUI.DrawTexture(new Rect(0, h * .898f, w, h * .102f), Texture2D.blackTexture);
            }
            string line = phase switch
            {
                Phase.Cutscene when Time.unscaledTime - since >= 12f => null,
                Phase.Cutscene when Time.unscaledTime - since < 5f => "MARS ORBIT  ·  UNIDENTIFIED EARTH VESSEL",
                Phase.Cutscene when Time.unscaledTime - since < 8.5f => "MERIDIAN EMERGENCY BROADCAST\nIncoming objects. Take shelter immediately.",
                Phase.Cutscene => "MERIDIAN EMERGENCY BROADCAST\nMultiple landings confirmed. Stay off the streets.",
                Phase.Battle when reinforcementsIncoming => "WAVE 2 INBOUND · Take cover. The dropship is overhead.",
                Phase.Battle => $"Wave {groundWave}/2 · Help Maxime repel the attack · {attackers.Count(a => a.Alive && a.Body.transform != escapeCommander)} remaining\nBreak line of sight when a cyborg charges a shot.",
                Phase.Runway => NearLaunch() ? "E / X  ·  Board the interceptor. Maxime will fly on your wing." : "The commander is escaping · Follow the waypoint to the interceptors.",
                Phase.Launching => "INTERCEPTORS · Launching",
                Phase.Victory => "EARTH COMMANDER DEFEATED",
                Phase.RecorderReveal => "Crash site secured. The flight recorder is still transmitting.",
                Phase.Landing => "GLASS MERIDIAN · Returning to the streets",
                Phase.Debrief => NearMay() ? "E / X  ·  Speak to Maxime" : "Attack repelled · Follow the waypoint back to Maxime.",
                _ => Time.unscaledTime < announcementUntil ? announcement : null
            };
            if (FieldTerminal.CapturesInput) return;
            DrawVoiceCaption();
            if (line == null) return;
            caption ??= new GUIStyle(GUI.skin.box) { wordWrap = true, alignment = TextAnchor.MiddleCenter };
            caption.fontSize = Mathf.RoundToInt(Mathf.Clamp(w * .017f, 14f, 24f));
            GUI.Box(new Rect(w * .16f, h * (phase == Phase.Battle ? .15f : .8f), w * .68f, 58f), line, caption);
            DrawAtmosphereTransition();
        }
    }
}
