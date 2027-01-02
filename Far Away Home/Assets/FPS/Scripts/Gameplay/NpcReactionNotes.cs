using System.Collections.Generic;
using FarAwayHome.LivingWorld;
using FarAwayHome.Gameplay.Social;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    internal sealed class NpcReactionNotes : MonoBehaviour
    {
        internal enum Event { Gunfire, VehicleImpact, VehicleShot, VehicleWreck, CivilianDown, RepairComplete }
        readonly struct Note
        {
            internal readonly string Line, VoiceKey;
            internal readonly float Range, AlarmTime;
            internal readonly int Priority;

            internal Note(string voiceKey, string line, float range, float alarmTime, int priority)
            {
                VoiceKey = voiceKey;
                Line = line;
                Range = range;
                AlarmTime = alarmTime;
                Priority = priority;
            }
        }

        static NpcReactionNotes active;
        static readonly Dictionary<string, AudioClip> voices = new();
        static readonly HashSet<string> spokenReactions = new();
        static float nextCrowdVoice;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCrowdVoices()
        {
            spokenReactions.Clear();
            nextCrowdVoice = 0;
        }
        readonly float[] cooldowns = new float[6];
        readonly Vector3[] alarmPoint = new Vector3[1];
        Transform speaker;
        string line;
        int priority;
        float hideAt;

        internal static void Report(Event kind, Vector3 position, bool hostile = false)
        {
            if(kind==Event.VehicleWreck || kind==Event.VehicleImpact || kind==Event.VehicleShot)
                PoliceResponder.Report(position,false);
            if (!Application.isPlaying) return;
            var camera = Camera.main;
            if (!camera || (camera.transform.position - position).sqrMagnitude > 85f * 85f) return;
            if (!active)
            {
                var root = new GameObject("NPC reaction notes");
                active = root.AddComponent<NpcReactionNotes>();
            }
            active.React(kind, position, hostile, camera);
        }

        void React(Event kind, Vector3 position, bool hostile, Camera camera)
        {
            int index = (int)kind;
            if (Time.time < cooldowns[index]) return;
            cooldowns[index] = Time.time + (kind == Event.Gunfire ? 5f : 4f);
            var note = kind switch
            {
                Event.Gunfire => new Note(hostile ? "incoming" : "gunfire",
                    hostile ? "Incoming fire! Get inside!" : "Shots fired! Get down!", 24f, 9f, 1),
                Event.VehicleImpact => new Note("impact", "That was a hard hit. Is everyone okay?", 17f, 0f, 1),
                Event.VehicleShot => new Note(hostile ? "vehicle_pirates" : "vehicle_shot",
                    hostile ? "They're firing on the vehicles! Stay low!" : "They're shooting at the vehicle! Get back!", 27f, 12f, 2),
                Event.VehicleWreck => new Note("wreck", "That vehicle's on fire! Clear the road!", 30f, 16f, 3),
                Event.CivilianDown => new Note("civilian_down", "Someone's down! Get a medical unit!", 19f, 10f, 3),
                _ => new Note("repair", "The repair unit got it running again.", 15f, 0f, 1)
            };
            if (note.AlarmTime > 0f)
            {
                alarmPoint[0] = position;
                CivilianEvacuation.RaiseAlarm(alarmPoint, note.Range, note.AlarmTime);
            }
            if (Time.time < hideAt && priority >= note.Priority) return;

            Transform witness = null;
            CivilianMedicalResponse reaction = null;
            string label = null;
            float nearest = 24f * 24f;
            foreach (var civilian in FindObjectsByType<CivilianMedicalResponse>(FindObjectsSortMode.None))
            {
                if (!civilian.isActiveAndEnabled || civilian.Downed || MarsInvasion.ResidentTakingSide(civilian.transform)) continue;
                Transform actor = civilian.transform;
                if ((actor.position - position).sqrMagnitude > note.Range * note.Range) continue;
                Vector3 ear = actor.position + Vector3.up * 1.45f;
                float distance = (ear - camera.transform.position).sqrMagnitude;
                if (distance >= nearest || Physics.Linecast(camera.transform.position, ear,
                    out var obstruction, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                    !obstruction.transform.IsChildOf(actor)) continue;
                witness = actor;
                reaction = civilian;
                nearest = distance;
                label = civilian.TryGetComponent<SocialIdentity>(out var identity) ? identity.DisplayName :
                    civilian.TryGetComponent<FAHLivingWorldAgent>(out var resident) ? resident.DisplayLabel :
                    civilian.TryGetComponent<MarsUmaCivilian>(out var walker) ? walker.DialogueLabel : "Resident";
            }
            if (!witness) return;
            reaction.NoticeIncident(position);
            float spoken = PlayVoice(reaction, note.VoiceKey, .92f);
            if (spoken <= 0) return;
            speaker = witness;
            line = FAHQuality.Civilian(label) + "  ·  " + note.Line;
            priority = note.Priority;
            hideAt = Time.time + Mathf.Max(3.2f, spoken + .2f);
        }

        internal static float PlayVoice(CivilianMedicalResponse civilian, string key, float volume)
        {
            if (!civilian || !Application.isPlaying || Time.time < nextCrowdVoice ||
                spokenReactions.Contains(key) || key == "hurt" || key == "cry") return 0f;
            bool female;
            if (civilian.TryGetComponent<SocialIdentity>(out var identity)) female = identity.Female;
            else
            {
                var avatar = civilian.GetComponentInChildren<UMA.CharacterSystem.DynamicCharacterAvatar>();
                string race = avatar ? avatar.activeRace.name : null;
                bool hasWalker = civilian.TryGetComponent<MarsUmaCivilian>(out var walker);
                female = (hasWalker ? walker.DialogueVoiceFemaleOverride : null) ??
                    (string.IsNullOrEmpty(race) ? hasWalker && walker.DialogueFemale :
                        race.IndexOf("female", System.StringComparison.OrdinalIgnoreCase) >= 0);
            }
            string path = key + (female ? "_f" : "_m");
            if (!voices.TryGetValue(path, out var clip))
            {
                clip = Resources.Load<AudioClip>("NpcReactions/" + path);
                if (clip) voices.Add(path, clip);
            }
            float duration = civilian.PlayReactionClip(clip, volume, false);
            if (duration > 0)
            {
                spokenReactions.Add(key);
                nextCrowdVoice = Time.time + duration + 12f;
            }
            return duration;
        }

        void OnGUI()
        {
            if (!speaker || Time.time >= hideAt || PhotoMode.IsActive || DialogueCloseUp.IsActive) return;
            var camera = Camera.main;
            if (camera && (camera.transform.position - speaker.position).sqrMagnitude <= 25f * 25f)
                ReadableGameText.DrawNotice(line, .72f);
        }
    }
}
