using System.Collections.Generic;
using FarAwayHome.LivingWorld;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.AI;

namespace FarAwayHome.Gameplay
{
    /// <summary>
    /// Lightweight civilian ambient behavior; never touches the UMA recipe,
    /// player controller, mission system, or companion AI.
    /// Requires a baked NavMesh to walk. Without one, civilians remain idle.
    /// </summary>
    public sealed class MarsUmaCivilian : MonoBehaviour
    {
        public enum CivilianRole { Engineer, Scientist, Explorer, Settler, Technician }
        public CivilianRole Role = CivilianRole.Settler;
        public Vector3 Home;
        [Min(2f)] public float WanderRadius = 15f;
        public bool EnableWandering = true;
        public int RandomOffset = 1;
        [Range(.5f, 5f)] public float WalkSpeed = 1.6f;
        [Range(1f, 30f)] public float MinIdleSeconds = 4f;
        [Range(2f, 60f)] public float MaxIdleSeconds = 12f;

        internal bool StreetFallback;
        internal bool PassiveDialogue;
        internal bool DialogueFemale;
        internal bool? DialogueVoiceFemaleOverride;
        internal string DialogueName;
        internal string DialogueLabel => string.IsNullOrEmpty(DialogueName) ? "Resident" : DialogueName;
        internal int CityDistrict = -1;
        internal MarsDayNightWeather CityClock;
        internal FAHLivingWorldZone[] CityZones;

        enum Trip { None, Work, Break, Leisure, Home }
        static readonly List<MarsUmaCivilian> speakers = new();
        static readonly RaycastHit[] speechHits = new RaycastHit[12];
        Trip trip;
        bool inConversation;
        bool simulate = true;
        Vector3? walkingTo;
        NavMeshAgent agent;
        PedestrianLocomotion locomotion;

        internal void SimulateStreetLife(bool active)
        {
            if (simulate == active) return;
            simulate = active;
            if (agent && agent.enabled && agent.isOnNavMesh) agent.isStopped = !active;
        }
        Animator animator;
        PenalColonyActor neutralMotion;
        Animator neutralAnimator;
        Avatar neutralAvatar;
        Vector3 lastPosition;
        float nextDecision;
        float smoothedSpeed;
        float nextProgressCheck;
        Vector3 progressPosition;
        float stalledSeconds;
        float streetSpeed;
        float nextEdgeProbe;
        float streetBlockedSince = -1f;
        int cityRouteVariant;
        System.Random random;
        NavMeshPath wanderPath;
        RuntimeAnimatorController animatorController;
        bool hasSpeed;
        bool hasMotionSpeed;
        float nextGreetingCheck;
        float dangerUntil;
        static float nextAmbientGreeting;
        AudioSource ambientVoice;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetAmbientVoice()
        {
            nextAmbientGreeting = 0f;
            speakers.Clear();
        }

        void OnEnable() => speakers.Add(this);

        void OnDisable()
        {
            speakers.Remove(this);
            EndConversation();
        }

        internal bool CanTalk => isActiveAndEnabled && simulate && Time.time >= dangerUntil && !CivilianEvacuation.IsAlarmed(transform) &&
            !GetComponent<Social.SocialIdentity>() && !GetComponent<FAHLivingWorldAgent>();

        internal static MarsUmaCivilian FindTalkTarget(Camera view, float range)
        {
            if (!view || !view.GetComponentInParent<PlayerCharacterController>()) return null;
            MarsUmaCivilian best = null;
            float bestDistance = range;
            foreach (var civilian in speakers)
            {
                if (!civilian || !civilian.CanTalk) continue;
                Vector3 offset = civilian.transform.position + Vector3.up * 1.35f - view.transform.position;
                float distance = offset.magnitude;
                if (distance >= bestDistance || distance < .15f ||
                    Vector3.Dot(offset / distance, view.transform.forward) < .82f ||
                    !civilian.CanHear(view.transform, offset, distance)) continue;
                best = civilian;
                bestDistance = distance;
            }
            return best;
        }

        internal static void AlertNearby(Vector3 danger)
        {
            foreach (var civilian in speakers)
            {
                if (!civilian || !civilian.StreetFallback || Time.time < civilian.dangerUntil || CivilianEvacuation.IsAlarmed(civilian.transform)) continue;
                Vector3 away = Vector3.ProjectOnPlane(civilian.transform.position - danger, Vector3.up);
                if (away.sqrMagnitude > 26f * 26f) continue;
                civilian.EndConversation();
                civilian.AlertAndFlee(away.normalized);
            }
        }

        void AlertAndFlee(Vector3 away)
        {
            dangerUntil = Time.time + 9f;
            nextDecision = dangerUntil;
            trip = Trip.None;
            bool hasNav = agent && agent.isActiveAndEnabled && agent.isOnNavMesh;
            Vector3 start = transform.position;
            for (int i = 0; i < 5; i++)
            {
                Vector3 goal = start + Quaternion.Euler(0f, (i - 2) * 29f, 0f) * away * (11f - i);
                if (hasNav)
                {
                    if (!NavMesh.SamplePosition(goal, out var nav, 2.1f, agent.areaMask) ||
                        !agent.CalculatePath(nav.position, wanderPath) ||
                        wanderPath.status != NavMeshPathStatus.PathComplete || !agent.SetPath(wanderPath)) continue;
                    agent.speed = WalkSpeed * 1.8f;
                }
                else
                {
                    if (!CityStreet.OpenPoint(goal, out var foot)) continue;
                    walkingTo = foot;
                }
                return;
            }
        }

        bool CanHear(Transform view, Vector3 offset, float distance)
        {
            int count = Physics.RaycastNonAlloc(view.position, offset / distance, speechHits, distance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Transform hit = speechHits[i].transform;
                if (!hit.IsChildOf(transform) && !view.IsChildOf(hit)) return false;
            }
            return count < speechHits.Length;
        }

        internal bool BeginConversation()
        {
            if (!CanTalk || inConversation) return false;
            inConversation = true;
            if (agent && agent.isActiveAndEnabled && agent.isOnNavMesh) agent.isStopped = true;
            return true;
        }

        internal void EndConversation()
        {
            if (inConversation && agent && agent.isActiveAndEnabled && agent.isOnNavMesh)
                agent.isStopped = !simulate;
            inConversation = false;
            if (ambientVoice) ambientVoice.Stop();
        }

        internal string VoiceGreeting()
        {
            var line = NpcVoice.Idle;
            Speak(line);
            return line.Text;
        }

        internal string Reply(int topic)
        {
            var line = topic switch
            {
                0 => NpcVoice.Neighborhood(CityDistrict, (RandomOffset & 1) != 0),
                1 => NpcVoice.ForJob(Role),
                _ => trip switch
                {
                    Trip.Work => NpcVoice.Work,
                    Trip.Home => NpcVoice.Home,
                    Trip.Break or Trip.Leisure => NpcVoice.Break,
                    _ => NpcVoice.Idle
                }
            };
            Speak(line);
            return line.Text;
        }
        static readonly int Speed = Animator.StringToHash("Speed");
        static readonly int MotionSpeed = Animator.StringToHash("MotionSpeed");

        void Start()
        {
            CivilianMedicalResponse.Attach(gameObject);
            if (PassiveDialogue) return;
            random = new System.Random(RandomOffset);
            if (Home == Vector3.zero) Home = transform.position;
            agent = GetComponent<NavMeshAgent>();
            if (agent != null && (!EnableWandering || !agent.isOnNavMesh)) agent.enabled = false;
            if (EnableWandering && (agent == null || !agent.enabled))
            {
                var filter = new NavMeshQueryFilter
                {
                    agentTypeID = agent != null ? agent.agentTypeID : NavMesh.GetSettingsByIndex(0).agentTypeID,
                    areaMask = agent != null ? agent.areaMask : NavMesh.AllAreas
                };
                if (NavMesh.SamplePosition(transform.position, out var ground, 2.5f, filter) &&
                    Mathf.Abs(ground.position.y - transform.position.y) <= 1f)
                {
                    transform.position = ground.position + Vector3.up * (agent != null ? agent.baseOffset : 0f);
                    if (agent == null) agent = gameObject.AddComponent<NavMeshAgent>();
                    else agent.enabled = true;
                }
            }
            locomotion = GetComponent<PedestrianLocomotion>();
            if (!locomotion) locomotion = gameObject.AddComponent<PedestrianLocomotion>();
            locomotion.Bind(agent);
            lastPosition = transform.position;
            progressPosition=transform.position;
            nextDecision = Time.time + NextIdle();
            nextGreetingCheck = Time.time + 3f + (RandomOffset & 7);
            if (agent == null || !agent.enabled) return;
            wanderPath = new NavMeshPath();
            agent.speed = WalkSpeed;
            agent.angularSpeed = 180f;
            agent.avoidancePriority=25+Mathf.Abs(RandomOffset%50);
            agent.autoRepath=true;
            agent.acceleration = 5f;
            agent.stoppingDistance = .45f;
            agent.radius = .38f;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;
            agent.height = 1.8f;
            agent.autoBraking = true;
            if (!agent.isOnNavMesh) agent.enabled = false;
            else agent.isStopped = !simulate;
        }

        float nextRatScan;
        void NoticeVermin()
        {
            if(inConversation || Time.time<dangerUntil || Time.time<nextRatScan) return;
            nextRatScan=Time.time+.35f+.05f*(RandomOffset&7);
            foreach(var rat in DesertRat.Alive)
            {
                if(!rat || !rat.isActiveAndEnabled) continue;
                var away=transform.position-rat.transform.position;
                if(Mathf.Abs(away.y)>1 || away.sqrMagnitude>5+(RandomOffset&7)) continue;
                away.y=0;
                if(away.sqrMagnitude>2 && Vector3.Dot(transform.forward,away)>0) continue;
                if(Physics.Linecast(transform.position+Vector3.up*1.45f,rat.transform.position+Vector3.up*.24f,
                    out var hit,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)
                    && !hit.transform.IsChildOf(rat.transform) && !hit.transform.IsChildOf(transform)) continue;
                nextRatScan=Time.time+24+(RandomOffset&15);
                if((RandomOffset&3)==0 && away.sqrMagnitude>2)
                    transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(-away),35);
                else AlertAndFlee(Quaternion.Euler(0,(RandomOffset%5)*12-24,0)*away.normalized);
                return;
            }
        }

        void Update()
        {
            if (FarAwayHome.Gameplay.MarsInvasion.RemoteBattle) return;
            if(locomotion && locomotion.Traversing)return;
            if (PassiveDialogue) return;
            if (CivilianEvacuation.IsAlarmed(transform) && inConversation) EndConversation();
            if (CivilianEvacuation.Tick(transform, agent, out _)) return;
            if (!simulate) return;
            NoticeVermin();
            if (PrivateResidence.MoveOutside(transform, agent))
            {
                walkingTo = null;
                trip = Trip.None;
                nextDecision = Time.time + 1f;
                return;
            }
            if (inConversation)
            {
                var view = Camera.main;
                if (view)
                {
                    var direction = Vector3.ProjectOnPlane(DialogueCloseUp.ViewOrigin(view) - transform.position, Vector3.up);
                    if (direction.sqrMagnitude > .05f)
                        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction), 210f * Time.deltaTime);
                }
                return;
            }
            if (Time.time >= nextGreetingCheck) TryAmbientGreeting();
            if (!EnableWandering) return;
            if (!agent || !agent.enabled || !agent.isOnNavMesh)
            {
                if (StreetFallback) WalkStreet();
                return;
            }
            if (StreetFallback && Time.time >= nextEdgeProbe && agent.hasPath && !agent.pathPending && !agent.isStopped && agent.remainingDistance > agent.stoppingDistance + .5f)
            {
                nextEdgeProbe = Time.time + .45f;
                if (agent.velocity.sqrMagnitude < .36f ? locomotion.Assist() : locomotion.Anticipate(agent.steeringTarget)) return;
            }
            if(Time.time>=nextProgressCheck)
            {
                nextProgressCheck=Time.time+1f;
                bool moving=agent.hasPath && !agent.pathPending && !agent.isStopped && agent.remainingDistance>agent.stoppingDistance+.35f;
                stalledSeconds=moving && (transform.position-progressPosition).sqrMagnitude<.04f?stalledSeconds+1f:0f;
                progressPosition=transform.position;
                if(stalledSeconds>=1f && locomotion.Assist()){stalledSeconds=0;return;}
                if(stalledSeconds>=3f)
                {
                    agent.ResetPath();stalledSeconds=0;trip=Trip.None;cityRouteVariant++;nextDecision=Time.time+NextIdle()*.5f;
                }
            }
            if (Time.time < nextDecision) return;
            agent.speed = WalkSpeed*(.87f+(RandomOffset&7)*.035f);
            if (agent.pathPending) return;
            if (agent.hasPath && agent.remainingDistance > agent.stoppingDistance + .25f)
                return;
            nextDecision = Time.time + NextIdle();
            if (CityDistrict >= 0)
            {
                TryCityTrip(true);
                return;
            }
            if (random.NextDouble() < .35) return;
            for (int i = 0; i < 8; i++)
            {
                float angle = (float)random.NextDouble() * Mathf.PI * 2f;
                float distance = Mathf.Sqrt((float)random.NextDouble()) * WanderRadius;
                Vector3 destination = Home + new Vector3(
                    Mathf.Cos(angle) * distance, 0f, Mathf.Sin(angle) * distance);
                NavMeshHit hit;
                if (!NavMesh.SamplePosition(destination, out hit, 2.5f, agent.areaMask))
                    continue;
                if (!agent.CalculatePath(hit.position, wanderPath) ||
                    wanderPath.status != NavMeshPathStatus.PathComplete || PrivateResidence.Crosses(wanderPath)) continue;
                agent.SetPath(wanderPath);
                break;
            }
        }

        void WalkStreet()
        {
            if (walkingTo is Vector3 destination)
            {
                float distance=Vector3.ProjectOnPlane(destination-transform.position,Vector3.up).magnitude;
                float targetSpeed=WalkSpeed*(.87f+(RandomOffset&7)*.035f)*(Time.time<dangerUntil?1.8f:1f);
                streetSpeed=Mathf.MoveTowards(streetSpeed,targetSpeed*Mathf.Clamp(distance/.9f,.3f,1f),Time.deltaTime*2.5f);
                if (distance > .35f)
                {
                    if (locomotion.Walk(destination,streetSpeed*Time.deltaTime)) { streetBlockedSince=-1f; return; }
                    if (streetBlockedSince < 0f) streetBlockedSince=Time.time;
                    if (Time.time-streetBlockedSince < 1.5f) return;
                    cityRouteVariant++;
                }
                streetBlockedSince=-1f;
                streetSpeed=0;
                walkingTo = null;
                trip = Trip.None;
                nextDecision = Mathf.Max(dangerUntil, Time.time + NextIdle());
            }
            if (Time.time < nextDecision) return;
            nextDecision=Time.time+2f;
            if (CityDistrict >= 0)
            {
                TryCityTrip(false);
                return;
            }
            float a=(float)random.NextDouble()*Mathf.PI*2;
            float d=Mathf.Lerp(2f,WanderRadius,(float)random.NextDouble());
            if(CityStreet.OpenPoint(Home+new Vector3(Mathf.Cos(a)*d,0,Mathf.Sin(a)*d),out var next))
                walkingTo=next;
        }

        void TryCityTrip(bool onNavMesh)
        {
            float hour = CityClock ? CityClock.TimeOfDay : 12f;
            float shift = (RandomOffset & 3) * .5f;
            bool eveningOut = (RandomOffset & 4) != 0 && hour >= 18f + shift && hour < 23f + shift * .4f;
            bool atHomeHours = hour < 7f + shift || hour >= 18f + shift;
            bool breakHours = hour >= 11f + shift && hour < 13f + shift;
            Trip desired = eveningOut ? Trip.Leisure : atHomeHours ? Trip.Home : breakHours ? Trip.Break : Trip.Work;
            if (desired == Trip.Home && (transform.position - Home).sqrMagnitude < 3f)
            {
                trip = Trip.None;
                nextDecision = Time.time + 12f;
                return;
            }

            var desiredKind = desired switch
            {
                Trip.Leisure => FAHLivingWorldZone.ZoneKind.Nightlife,
                Trip.Break => FAHLivingWorldZone.ZoneKind.Social,
                _ => FAHLivingWorldZone.ZoneKind.Daytime
            };
            FAHLivingWorldZone zone = null;
            float best = 21f * 21f;
            if (desired != Trip.Home && CityZones != null)
                foreach (var candidate in CityZones)
                {
                    if (!candidate || !candidate.isActiveAndEnabled || candidate.Kind != desiredKind) continue;
                    float distance = (candidate.transform.position - Home).sqrMagnitude;
                    if (distance >= best || distance < 9f) continue;
                    zone = candidate;
                    best = distance;
                }

            if (zone && (zone.transform.position - transform.position).sqrMagnitude <= (zone.Radius + 1f) * (zone.Radius + 1f))
            {
                trip = Trip.None;
                nextDecision = Time.time + NextIdle();
                return;
            }
            float directionOffset = desired == Trip.Leisure ? 220f : desired == Trip.Break ? 120f : 0f;
            var heading = Quaternion.Euler(0f, RandomOffset % 360 + directionOffset + (cityRouteVariant % 7)*37f, 0f);
            for (int i = 0; i < 7; i++)
            {
                Vector3 destination = desired == Trip.Home ? Home :
                    zone && i == 0 ? zone.SamplePoint(RandomOffset + cityRouteVariant*17) :
                    Home + Quaternion.Euler(0f, 53f * i, 0f) * heading * Vector3.forward * (12f - i);
                bool returningFromStop = (destination - transform.position).sqrMagnitude < 2.25f;
                if (returningFromStop && desired != Trip.Home) continue;
                if (onNavMesh)
                {
                    if (!NavMesh.SamplePosition(destination, out var point, 2.2f, agent.areaMask) ||
                        Mathf.Abs(point.position.y - destination.y) > 1.6f ||
                        !agent.CalculatePath(point.position, wanderPath) ||
                        wanderPath.status != NavMeshPathStatus.PathComplete || !agent.SetPath(wanderPath)) continue;
                }
                else
                {
                    if (!CityStreet.OpenPoint(destination, out var point) ||
                        Physics.Linecast(transform.position + Vector3.up * .7f, point + Vector3.up * .7f,
                            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                    walkingTo = point;
                }
                trip = desired;
                return;
            }
            trip = Trip.None;
            nextDecision = Time.time + 3f;
        }

        void TryAmbientGreeting()
        {
            nextGreetingCheck = Time.time + 3.5f;
            if (!CanTalk || Time.time < nextAmbientGreeting || smoothedSpeed > 1.4f ||
                FieldTerminal.CapturesInput || Social.SocialWorld.CapturesInput ||
                CompanionDialogue.Current || MarsInvasion.CapturesInput || PhotoMode.IsActive) return;
            var view = Camera.main;
            if (!view || !view.GetComponentInParent<Unity.FPS.Gameplay.PlayerCharacterController>()) return;
            Vector3 direction = view.transform.position - transform.position;
            if (direction.sqrMagnitude < 12f * 12f && TryStreetExchange()) return;
            direction.y = 0f;
            if (direction.sqrMagnitude > 5f * 5f || Vector3.Dot(transform.forward, direction.normalized) < .45f) return;
            Vector3 offset = transform.position + Vector3.up * 1.5f - view.transform.position;
            if (!CanHear(view.transform, offset, Mathf.Max(.1f, offset.magnitude))) return;
            var line = NpcVoice.CheckIn(RandomOffset + ambientLine++);
            float length = Speak(line);
            if (length <= 0f) return;
            Social.SocialWorld.Instance?.Subtitle(line.Text, length + .4f);
            nextAmbientGreeting = Time.time + 18f;
            nextGreetingCheck = Time.time + 55f;
        }

        bool TryStreetExchange()
        {
            if (!StreetFallback || smoothedSpeed > .65f) return false;
            foreach (var other in speakers)
            {
                if (!other || other == this || !other.StreetFallback || !other.CanTalk ||
                    other.inConversation || other.smoothedSpeed > .65f) continue;
                Vector3 delta = other.transform.position - transform.position;
                if (delta.sqrMagnitude < .8f || delta.sqrMagnitude > 3.4f * 3.4f) continue;
                if (Physics.Linecast(transform.position + Vector3.up * 1.55f,
                    other.transform.position + Vector3.up * 1.55f, out var hit,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                    !hit.transform.IsChildOf(other.transform)) continue;
                float length = Speak(NpcVoice.CheckinA);
                if (length <= 0f) return false;
                nextAmbientGreeting = Time.time + 23f;
                nextGreetingCheck = other.nextGreetingCheck = Time.time + 40f;
                StartCoroutine(AnswerStreetConversation(other, length));
                return true;
            }
            return false;
        }

        System.Collections.IEnumerator AnswerStreetConversation(MarsUmaCivilian other, float delay)
        {
            yield return new WaitForSeconds(delay + .28f);
            if (!other || !other.CanTalk || inConversation || other.inConversation ||
                (other.transform.position - transform.position).sqrMagnitude > 4.1f * 4.1f) yield break;
            other.Speak((other.RandomOffset & 1) == 0 ? NpcVoice.CheckinB : NpcVoice.CheckinC);
        }

        int ambientLine;

        float Speak(NpcVoice.Dialogue line)
        {
            var avatar = GetComponentInChildren<UMA.CharacterSystem.DynamicCharacterAvatar>();
            string race = avatar ? avatar.activeRace.name : null;
            bool female = DialogueVoiceFemaleOverride ?? (string.IsNullOrEmpty(race) ? DialogueFemale :
                race.IndexOf("female", System.StringComparison.OrdinalIgnoreCase) >= 0);
            var clip = line.Record(female);
            if (!clip) return 0f;
            if (!ambientVoice)
            {
                var emitter = new GameObject("Civilian voice");
                emitter.transform.SetParent(transform, false);
                emitter.transform.localPosition = Vector3.up * 1.55f;
                ambientVoice = emitter.AddComponent<AudioSource>();
                ambientVoice.playOnAwake = false;
                ambientVoice.spatialBlend = 1f;
                ambientVoice.rolloffMode = AudioRolloffMode.Linear;
                ambientVoice.minDistance = 2f;
                ambientVoice.maxDistance = 10f;
                ambientVoice.dopplerLevel = 0f;
            }
            ambientVoice.pitch = .93f + (RandomOffset & 7) * .02f;
            ambientVoice.clip = clip;
            ambientVoice.volume = .55f;
            ambientVoice.Play();
            nextAmbientGreeting = Mathf.Max(nextAmbientGreeting, Time.time + clip.length + 2f);
            var lips = GetComponentInChildren<CompanionAudioLipSync>();
            if (!lips) lips = gameObject.AddComponent<CompanionAudioLipSync>();
            lips.SetStoryVoice(ambientVoice);
            return clip.length;
        }

        float NextIdle()
        {
            random ??= new System.Random(RandomOffset);
            float min = Mathf.Max(0f, MinIdleSeconds);
            float max = Mathf.Max(min, MaxIdleSeconds);
            return min + (float)random.NextDouble() * (max - min);
        }

        void LateUpdate()
        {
            if (FarAwayHome.Gameplay.MarsInvasion.RemoteBattle) return;
            if (PassiveDialogue) return;
            if (CivilianEvacuation.IsAlarmed(transform) && inConversation) EndConversation();
            if (CivilianEvacuation.IsAlarmed(transform)) return;
            if (!simulate) return;
            if (!animator) animator = GetComponentInChildren<Animator>();
            Vector3 delta = transform.position - lastPosition;
            lastPosition = transform.position;
            delta.y = 0f;
            float measured = Time.deltaTime > .0001f && delta.magnitude < 2f ?
                delta.magnitude / Time.deltaTime : 0f;
            smoothedSpeed = Mathf.Lerp(smoothedSpeed, measured,
                1f - Mathf.Exp(-Time.deltaTime * 9f));
            if (StreetFallback && animator && animator.isHuman && animator.avatar && animator.avatar.isValid)
            {
                if (neutralAnimator != animator || neutralAvatar != animator.avatar)
                {
                    if (animator.transform != transform && animator.avatar && animator.avatar.isValid)
                        ResortHumanMotion.FitStandingRig(animator, animator.transform);
                    var locomotion = Resources.Load<CityLocomotionProfile>("CityLocomotion");
                    if (locomotion && locomotion.Idle && locomotion.Walk)
                    {
                        if (neutralMotion)
                        {
                            neutralMotion.enabled = false;
                            Destroy(neutralMotion);
                        }
                        neutralMotion = gameObject.AddComponent<PenalColonyActor>();
                        neutralMotion.Bind(animator, locomotion.Idle, locomotion.Walk, null, groundFeet: true);
                        neutralMotion.IndependentFeet = true;
                    }
                    neutralAnimator = animator;
                    neutralAvatar = animator.avatar;
                }
                if (neutralMotion)
                {
                    neutralMotion.SetLocomotion(smoothedSpeed);
                    return;
                }
            }
            if (animator == null || animator.runtimeAnimatorController == null) return;
            if (animatorController != animator.runtimeAnimatorController)
            {
                animatorController = animator.runtimeAnimatorController;
                hasSpeed = hasMotionSpeed = false;
                foreach (var parameter in animator.parameters)
                {
                    if (parameter.type != AnimatorControllerParameterType.Float) continue;
                    hasSpeed |= parameter.nameHash == Speed;
                    hasMotionSpeed |= parameter.nameHash == MotionSpeed;
                }
            }
            if (hasSpeed) animator.SetFloat(Speed, smoothedSpeed);
            if (hasMotionSpeed) animator.SetFloat(MotionSpeed, smoothedSpeed > .12f ? 1f : 0f);
        }
    }
}
