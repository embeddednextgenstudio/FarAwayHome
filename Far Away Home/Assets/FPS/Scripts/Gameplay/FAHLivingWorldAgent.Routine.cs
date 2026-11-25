using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace FarAwayHome.LivingWorld
{
    public sealed partial class FAHLivingWorldAgent
    {
        public enum Activity { Home, Work, Public, Social, Shop, Nightlife, Rest }
        public enum Personality { Friendly, Reserved, Curious, Adventurous, Cautious }
        public enum RoutineState { Idle, Travelling, AtDestination, Socializing, WaitingForRoute, Sheltering, Investigating, Dormant, Dialogue }
        public enum WorldEvent { Gunfire, Combat, Danger }

        [Serializable]
        public sealed class RoutineEntry
        {
            [Range(0,1439)] public int StartMinute;
            public Activity Activity;
            public FAHLivingWorldZone Location;
        }

        [Serializable]
        sealed class Contact
        {
            public string Id;
            public int Encounters;
        }

        [Serializable]
        sealed class Memory
        {
            public int PlayerMeetings;
            public List<Contact> Contacts = new List<Contact>();
            public Activity LastActivity;
            public string LastLocation;
            public int LastTopic;
        }

        public bool EnableRoutineV2;
        public string PersistentId;
        public string DisplayName;
        public string Profession;
        public Personality Traits;
        public FAHLivingWorldZone Home;
        public FAHLivingWorldZone Workplace;
        public FAHLivingWorldZone PreferredSocialLocation;
        public RoutineEntry[] Schedule;
        public bool CanTalkToPlayer = true;
        public bool ReactToDanger = true;
        public bool SecurityRole;
        [Min(20f)] public float DetailedSimulationRadius = 125f;
        public FAHLivingWorldPilotNavigation PilotNavigation;
        public string SitTrigger = "Sit";

        static readonly List<FAHLivingWorldAgent> residents = new List<FAHLivingWorldAgent>();
        static readonly RaycastHit[] visibilityHits = new RaycastHit[12];

        Memory memory;
        NavMeshPath route;
        FAHLivingWorldZone currentZone;
        FAHLivingWorldZone plannedZone;
        float nextRoutineTick;
        float nextSocialTime;
        float nextSocialSearch;
        float dangerUntil;
        Vector3 dangerOrigin;
        bool socialWithPlayer;
        bool bound;
        bool startedRoutine;
        bool memoryDirty;
        int socialCount;
        int routeFailures;
        float nextRouteRetry;
        float lastRouteProgressAt;
        Vector3 lastRouteProgress;
        float nextRecoveryWalk;
        string saveKey;

        public RoutineState State { get; private set; }
        public Activity CurrentActivity { get; private set; }
        public FAHLivingWorldZone CurrentZone => currentZone;
        public FAHLivingWorldZone PlannedZone => plannedZone;
        public int SocialInteractions => socialCount;
        public int PlayerMeetings => memory?.PlayerMeetings ?? 0;
        public bool CanInteract => CanTalkToPlayer && isActiveAndEnabled && !m_WithCouple &&
            Time.time >= dangerUntil && State != RoutineState.Dormant &&
            (!EnableRoutineV2 || startedRoutine);
        public string DisplayLabel => string.IsNullOrWhiteSpace(DisplayName) ? name : DisplayName;

        void StartRoutine()
        {
            startedRoutine = true;
            if (!residents.Contains(this)) residents.Add(this);
            route = new NavMeshPath();
            saveKey = "FAH.LivingWorld.V2." + PersistentId;
            if (!string.IsNullOrWhiteSpace(PersistentId))
            {
                string saved = PlayerPrefs.GetString(saveKey, string.Empty);
                if (saved.Length != 0)
                {
                    try { memory = JsonUtility.FromJson<Memory>(saved); }
                    catch (ArgumentException) { memory = null; }
                }
            }
            if (memory == null) memory = new Memory();
            if (memory.Contacts == null) memory.Contacts = new List<Contact>();
            if (animator) animator.applyRootMotion = false;
            nextRoutineTick = Time.time + (uint)StableHash(PersistentId) % 19 * .013f;
            BindToWalkableGround();
            FAHLivingWorldCouple.InstallHelixCouple(this);
        }

        void OnEnable()
        {
            if (!residents.Contains(this)) residents.Add(this);
        }

        void BindToWalkableGround()
        {
            if (!nav) return;
            if (PilotNavigation && PilotNavigation.HasAgentType && nav.agentTypeID != PilotNavigation.AgentType)
            {
                nav.enabled = false;
                nav.agentTypeID = PilotNavigation.AgentType;
            }
            if (nav.enabled && nav.isOnNavMesh)
            {
                bound = true;
            }
            else if (NavMesh.SamplePosition(transform.position, out var ground, PilotNavigation ? 3.5f : .6f, Filter()))
            {
                nav.enabled = false;
                transform.position = ground.position;
                nav.enabled = true;
                bound = nav.isOnNavMesh;
            }
            if (!bound)
            {
                if (nav.enabled) nav.enabled = false;
                return;
            }
            nav.speed = WalkSpeed;
            nav.stoppingDistance = Mathf.Clamp(ArrivalDistance, .25f, .85f);
        }

        NavMeshQueryFilter Filter() => new NavMeshQueryFilter { agentTypeID = nav.agentTypeID, areaMask = nav.areaMask };
        bool CanNavigate => bound && nav && nav.enabled && nav.isOnNavMesh;

        void TickRoutine()
        {
            if (!startedRoutine || (CanNavigate && nav.isOnOffMeshLink)) return;
            if (InputPause())
            {
                StopWalking();
                State = RoutineState.Dialogue;
                return;
            }
            if (partner && Time.time < socialUntil)
            {
                Vector3 direction = partner.transform.position - transform.position;
                direction.y = 0f;
                if (direction.sqrMagnitude > .01f)
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction), 160f * Time.deltaTime);
            }

            float now = Time.time;
            if (now < nextRoutineTick) return;
            bool distant = FAHLivingWorldInteraction.HasViewer &&
                (transform.position - FAHLivingWorldInteraction.ViewerPosition).sqrMagnitude >
                DetailedSimulationRadius * DetailedSimulationRadius;
            nextRoutineTick = now + (distant ? 2.4f : .23f + (uint)StableHash(PersistentId) % 9 * .01f);
            if (!animator && !distant) animator = GetComponentInChildren<Animator>(true);
            var entry = SelectEntry(Clock ? Clock.Hour : 12f);
            var wanted = ResolveLocation(entry);
            var activity = entry?.Activity ?? Activity.Public;
            if (activity == Activity.Nightlife && !EnableNightlife)
            {
                wanted = Home;
                activity = Activity.Home;
            }
            if (activity != CurrentActivity || plannedZone != wanted)
            {
                CurrentActivity = activity;
                plannedZone = wanted;
                currentZone = null;
                nextRouteRetry = 0;
                routeFailures = 0;
                EndConversation();
                StopWalking();
                RememberState();
            }

            if (distant)
            {
                if (CanNavigate && !nav.isOnOffMeshLink) nav.isStopped = true;
                SetWalking(false);
                State = RoutineState.Dormant;
                return;
            }
            if (now < dangerUntil)
            {
                ReactToCurrentDanger(now);
                return;
            }
            if (State == RoutineState.Sheltering || State == RoutineState.Investigating)
            {
                StopWalking();
                currentZone = null;
                nextRouteRetry = 0;
            }
            if (partner && now < socialUntil)
            {
                State = RoutineState.Socializing;
                return;
            }
            EndConversation();

            if (destination != null)
            {
                if (!CanNavigate)
                {
                    StopWalking();
                    RetryLater(now);
                    return;
                }
                if (nav.isStopped) SetWalking(true);
                if (nav.pathPending || nav.isOnOffMeshLink) return;
                if (nav.remainingDistance <= nav.stoppingDistance + .17f)
                {
                    currentZone = destination;
                    StopWalking();
                    State = RoutineState.AtDestination;
                    if (CurrentActivity == Activity.Nightlife)
                    {
                        nextSocialSearch = now + 2.3f;
                        TriggerIfPresent(DanceTrigger);
                    }
                    if (CurrentActivity == Activity.Rest && currentZone.Seat) TriggerIfPresent(SitTrigger);
                    RememberState();
                }
                else if (nav.pathStatus != NavMeshPathStatus.PathComplete || !MadeRouteProgress(now))
                {
                    StopWalking();
                    RetryLater(now);
                }
                return;
            }
            if (!plannedZone)
            {
                State = RoutineState.Idle;
                return;
            }
            if (currentZone == plannedZone)
            {
                State = RoutineState.AtDestination;
                if (EnableSocializing && currentZone.AllowSocializing && now >= nextSocialTime && now >= nextSocialSearch &&
                    CurrentActivity != Activity.Rest && CurrentActivity != Activity.Work)
                    SeekConversation(now);
                return;
            }
            if (now < nextRouteRetry) return;
            if (!CanNavigate) BindToWalkableGround();
            if (!TravelTo(plannedZone))
            {
                RetryLater(now);
                if (routeFailures >= 3 && now >= nextRecoveryWalk && CanNavigate) TakeRecoveryWalk(now);
            }
        }

        RoutineEntry SelectEntry(float hour)
        {
            if (Schedule == null) return null;
            int minute = Mathf.FloorToInt(Mathf.Repeat(hour,24f) * 60f);
            RoutineEntry selected = null, latest = null;
            foreach (var item in Schedule)
            {
                if (item == null) continue;
                if (latest == null || item.StartMinute > latest.StartMinute) latest = item;
                if (item.StartMinute <= minute && (selected == null || item.StartMinute > selected.StartMinute))
                    selected = item;
            }
            return selected ?? latest;
        }

        FAHLivingWorldZone ResolveLocation(RoutineEntry entry)
        {
            if (entry == null) return Home;
            if (entry.Location) return entry.Location;
            switch (entry.Activity)
            {
                case Activity.Home:
                case Activity.Rest: return Home;
                case Activity.Work: return Workplace;
                default: return PreferredSocialLocation;
            }
        }

        bool TravelTo(FAHLivingWorldZone zone)
        {
            if (!CanNavigate || !zone || !zone.isActiveAndEnabled) return false;
            int id = StableHash(PersistentId);
            var target = CurrentActivity == Activity.Rest && zone.Seat ? zone.Seat.position : zone.SamplePoint(id);
            return Follow(target, Mathf.Clamp(zone.Radius, .55f, 2f), zone) ||
                   Follow(zone.transform.position, Mathf.Clamp(zone.Radius, .55f, 2f), zone);
        }

        bool Follow(Vector3 target, float sampleRadius, FAHLivingWorldZone zone)
        {
            if (!NavMesh.SamplePosition(target, out var hit, sampleRadius, Filter()) ||
                Mathf.Abs(hit.position.y - target.y) > sampleRadius ||
                !nav.CalculatePath(hit.position, route) || route.status != NavMeshPathStatus.PathComplete ||
                !nav.SetPath(route)) return false;
            destination = zone;
            lastRouteProgress = transform.position;
            lastRouteProgressAt = Time.time;
            routeFailures = 0;
            SetWalking(true);
            State = RoutineState.Travelling;
            return true;
        }

        bool MadeRouteProgress(float now)
        {
            if ((transform.position - lastRouteProgress).sqrMagnitude > .20f)
            {
                lastRouteProgress = transform.position;
                lastRouteProgressAt = now;
            }
            return now - lastRouteProgressAt < 9f;
        }

        void TakeRecoveryWalk(float now)
        {
            nextRecoveryWalk = now + 34f;
            if (Zones == null) return;
            foreach (var nearby in Zones)
            {
                if (!nearby || nearby == plannedZone || nearby == currentZone ||
                    (nearby.transform.position - transform.position).sqrMagnitude > 625f) continue;
                if (TravelTo(nearby)) return;
            }
        }

        void RetryLater(float now)
        {
            routeFailures++;
            nextRouteRetry = now + Mathf.Min(22f, routeFailures * 2.5f);
            State = RoutineState.WaitingForRoute;
        }

        void SeekConversation(float now)
        {
            nextSocialSearch = now + (Traits == Personality.Reserved ? 2.4f : 1.1f);
            FAHLivingWorldAgent best = null;
            float bestScore = float.NegativeInfinity;
            foreach (var other in residents)
            {
                if (!other || other == this || !other.isActiveAndEnabled || !other.EnableSocializing ||
                    other.partner || other.socialWithPlayer || other.State != RoutineState.AtDestination ||
                    other.currentZone != currentZone || now < other.dangerUntil || now < other.nextSocialTime) continue;
                float proximity = (other.transform.position - transform.position).sqrMagnitude;
                if (proximity > SocialDistance * SocialDistance) continue;
                var record = FindContact(other.PersistentId);
                float score = (record == null ? 0f : Mathf.Min(4, record.Encounters) * .35f) - proximity;
                if (score <= bestScore) continue;
                best = other;
                bestScore = score;
            }
            if (best == null) return;
            partner = best;
            best.partner = this;
            socialUntil = now + (Traits == Personality.Friendly ? 5.5f : 3.8f);
            best.socialUntil = socialUntil;
            best.nextSocialTime = now + (best.Traits == Personality.Reserved ? 30f : 22f);
            nextSocialTime = now + (Traits == Personality.Reserved ? 30f : 22f);
            State = best.State = RoutineState.Socializing;
            StopWalking();
            best.StopWalking();
            socialCount++;
            best.socialCount++;
            RecordContact(best.PersistentId);
            best.RecordContact(PersistentId);
            TriggerIfPresent(SocialTrigger);
            best.TriggerIfPresent(best.SocialTrigger);
        }

        Contact FindContact(string id)
        {
            if (string.IsNullOrWhiteSpace(id) || memory == null) return null;
            return memory.Contacts.Find(x => x.Id == id);
        }

        void RecordContact(string id)
        {
            if (string.IsNullOrWhiteSpace(id) || memory == null) return;
            var contact = FindContact(id);
            if (contact == null)
            {
                if (memory.Contacts.Count >= 16) memory.Contacts.RemoveAt(0);
                contact = new Contact { Id = id };
                memory.Contacts.Add(contact);
            }
            contact.Encounters = Mathf.Min(999, contact.Encounters + 1);
            memoryDirty = true;
        }

        void EndConversation()
        {
            if (partner && partner.partner == this) partner.partner = null;
            partner = null;
        }

        bool InputPause() => socialWithPlayer && CanInteract;

        public bool BeginDialogue()
        {
            if (!CanInteract || socialWithPlayer) return false;
            EndConversation();
            socialWithPlayer = true;
            if (memory != null)
            {
                memory.PlayerMeetings = Mathf.Min(999, memory.PlayerMeetings + 1);
                memoryDirty = true;
            }
            return true;
        }

        AudioSource playerDialogueVoice;
        FarAwayHome.Gameplay.CompanionAudioLipSync playerDialogueLips;

        public void EndDialogue()
        {
            socialWithPlayer = false;
            if (playerDialogueVoice) playerDialogueVoice.Stop();
        }

        string SpeakPlayerReply(FarAwayHome.Gameplay.NpcVoice.Dialogue line)
        {
            var identity = GetComponent<FarAwayHome.Gameplay.Social.SocialIdentity>();
            var avatar = GetComponentInChildren<UMA.CharacterSystem.DynamicCharacterAvatar>();
            bool female = identity ? identity.Female : avatar && (avatar.activeRace.name?.IndexOf("female", StringComparison.OrdinalIgnoreCase) ?? -1) >= 0;
            var clip = line.Record(female);
            if (!clip) return line.Text;
            if (!playerDialogueVoice)
            {
                var emitter = new GameObject("Resident dialogue voice");
                emitter.transform.SetParent(transform, false);
                emitter.transform.localPosition = Vector3.up * 1.55f;
                playerDialogueVoice = emitter.AddComponent<AudioSource>();
                playerDialogueVoice.playOnAwake = false;
                playerDialogueVoice.spatialBlend = 1f;
                playerDialogueVoice.minDistance = 2f;
                playerDialogueVoice.maxDistance = 12f;
                playerDialogueVoice.dopplerLevel = 0f;
                playerDialogueLips = GetComponentInChildren<FarAwayHome.Gameplay.CompanionAudioLipSync>();
                if (!playerDialogueLips && animator)
                    playerDialogueLips = gameObject.AddComponent<FarAwayHome.Gameplay.CompanionAudioLipSync>();
            }
            playerDialogueVoice.clip = clip;
            playerDialogueVoice.Play();
            if (playerDialogueLips) playerDialogueLips.SetStoryVoice(playerDialogueVoice);
            return line.Text;
        }

        internal string VoiceGreeting() => SpeakPlayerReply(FarAwayHome.Gameplay.NpcVoice.Idle);

        public string Reply(int question)
        {
            if (memory != null)
            {
                memory.LastTopic = question;
                memoryDirty = true;
            }
            string place = currentZone ? currentZone.name : plannedZone ? plannedZone.name : "this district";
            if (question != 0 && playerDialogueVoice) playerDialogueVoice.Stop();
            if (question == 1)
                return $"{DisplayLabel}. I work as {Profession}. Right now I'm {Describe(CurrentActivity)} near {place}.";
            if (question == 2)
                return plannedZone ? $"I'm headed to {plannedZone.name} for part of my routine." : "I'm staying here for the moment.";
            int district = transform.position.x is > 800f and < 1370f ? 1 :
                transform.position.x is > -150f and < 180f ? 0 : -1;
            return SpeakPlayerReply(FarAwayHome.Gameplay.NpcVoice.Neighborhood(district,
                ((int)Traits + PlayerMeetings) % 2 != 0));
        }

        static string Describe(Activity activity)
        {
            switch (activity)
            {
                case Activity.Work: return "working";
                case Activity.Nightlife: return "out for the evening";
                case Activity.Rest: return "taking a break";
                case Activity.Shop: return "shopping";
                case Activity.Home: return "at home";
                default: return "spending time in the neighborhood";
            }
        }

        public static FAHLivingWorldAgent FindTalkTarget(Camera camera, float distance)
        {
            if (!camera) return null;
            var start = camera.transform.position;
            var forward = camera.transform.forward;
            FAHLivingWorldAgent selected = null;
            float best = float.PositiveInfinity;
            foreach (var npc in residents)
            {
                if (!npc || !npc.CanInteract) continue;
                Vector3 offset = npc.transform.position + Vector3.up * 1.25f - start;
                float length = offset.magnitude;
                if (length > distance || length < .15f || Vector3.Dot(offset / length, forward) < .91f || length >= best) continue;
                int count = Physics.RaycastNonAlloc(start, offset / length, visibilityHits, length, ~0, QueryTriggerInteraction.Ignore);
                bool blocked = false;
                for (int i = 0; i < count; i++)
                {
                    var hit = visibilityHits[i].transform;
                    if (hit.IsChildOf(npc.transform) || camera.transform.IsChildOf(hit)) continue;
                    blocked = true;
                    break;
                }
                if (blocked) continue;
                best = length;
                selected = npc;
            }
            return selected;
        }

        public static bool HasDoorVisitor(Vector3 position, float range)
        {
            foreach (var npc in residents)
                if (npc && npc.EnableRoutineV2 && npc.isActiveAndEnabled && npc.isWalking &&
                    (npc.transform.position - position).sqrMagnitude < range * range) return true;
            return false;
        }

        public static void PublishEvent(WorldEvent kind, Vector3 position, float radius)
        {
            float radiusSquared = radius * radius;
            foreach (var npc in residents)
            {
                if (!npc || !npc.ReactToDanger || !npc.isActiveAndEnabled ||
                    (npc.transform.position - position).sqrMagnitude > radiusSquared) continue;
                bool newThreat = Time.time >= npc.dangerUntil;
                npc.dangerOrigin = position;
                float duration = kind == WorldEvent.Gunfire ? 7f : 11f;
                npc.dangerUntil = Time.time + duration + (npc.Traits == Personality.Cautious ? 4f : 0f);
                if (!newThreat) continue;
                npc.EndConversation();
                npc.EndDialogue();
                npc.StopWalking();
                npc.nextRoutineTick = 0f;
                npc.nextRouteRetry = 0f;
            }
        }

        void ReactToCurrentDanger(float now)
        {
            var reaction = SecurityRole ? RoutineState.Investigating : RoutineState.Sheltering;
            if (State != reaction && now >= nextRouteRetry && CanNavigate)
            {
                if (SecurityRole) Follow(dangerOrigin, 2f, null);
                else if (Home && currentZone != Home) TravelTo(Home);
                State = reaction;
            }
            if (CanNavigate && nav.hasPath && !nav.pathPending && !nav.isOnOffMeshLink &&
                nav.remainingDistance <= nav.stoppingDistance + .2f)
            {
                if (!SecurityRole && destination == Home) currentZone = Home;
                StopWalking();
            }
            State = reaction;
        }

        void RememberState()
        {
            if (memory == null) return;
            memory.LastActivity = CurrentActivity;
            memory.LastLocation = currentZone ? currentZone.name : string.Empty;
            memoryDirty = true;
        }

        void SaveMemory()
        {
            if (!memoryDirty || memory == null || string.IsNullOrWhiteSpace(PersistentId)) return;
            PlayerPrefs.SetString(saveKey, JsonUtility.ToJson(memory));
            memoryDirty = false;
        }

        void OnApplicationPause(bool paused)
        {
            if (paused && startedRoutine) { SaveMemory(); PlayerPrefs.Save(); }
        }

        void OnApplicationQuit()
        {
            if (startedRoutine) { SaveMemory(); PlayerPrefs.Save(); }
        }

        void DisableRoutine()
        {
            residents.Remove(this);
            socialWithPlayer = false;
            SaveMemory();
        }

        static int StableHash(string value)
        {
            unchecked
            {
                int hash = 17;
                if (value != null) foreach (char c in value) hash = hash * 31 + c;
                return hash;
            }
        }
    }
}
