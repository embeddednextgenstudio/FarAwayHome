using System;
using System.Collections.Generic;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    public sealed partial class CityDanceHologram
    {
        internal const string GuideLabel = "District hologram";
        internal const float GuideRange = 6.5f;
        static readonly List<CityDanceHologram> Guides = new();
        internal bool IsPublicGuide => transform.parent &&
            (transform.parent.name == "Exterior visible effects" ||
             transform.parent.name.EndsWith("public hologram", StringComparison.OrdinalIgnoreCase));
        Transform viewer, face;
        Quaternion displayRotation;
        AnimationClip talkIdle;
        AudioSource voice;
        CompanionAudioLipSync lips;

        void InitializeGuide(Animator animator)
        {
            if (!IsPublicGuide) return;
            FarAwayHome.LivingWorld.FAHLivingWorldInteraction.Ensure();
            displayRotation = figure.transform.localRotation;
            if (animator && animator.avatar && animator.avatar.isValid && animator.isHuman)
                face = animator.GetBoneTransform(HumanBodyBones.Head);
            var locomotion = Resources.Load<CityLocomotionProfile>("CityLocomotion");
            talkIdle = Dances && Dances.RelaxedIdle ? Dances.RelaxedIdle : locomotion ? locomotion.Idle : null;
            voice = gameObject.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            voice.spatialBlend = 1f;
            voice.rolloffMode = AudioRolloffMode.Linear;
            voice.minDistance = 2.5f;
            voice.maxDistance = 15f;
            voice.dopplerLevel = 0f;
            lips = figure.AddComponent<CompanionAudioLipSync>();
            lips.VoiceSource = voice;
            if (!Guides.Contains(this)) Guides.Add(this);
        }

        internal static CityDanceHologram FindGuide(Camera view)
        {
            if (!view) return null;
            Vector3 eye = view.transform.position;
            Vector3 forward = view.transform.forward;
            CityDanceHologram best = null;
            float score = .87f;
            foreach (var guide in Guides)
            {
                if (!guide || !guide.isActiveAndEnabled || !guide.InGuideRange(eye)) continue;
                Vector3 mid = guide.face
                    ? Vector3.Lerp(guide.transform.position, guide.face.position, .55f)
                    : guide.transform.position + Vector3.up * Mathf.Max(1f, guide.Scale);
                if (guide.TryAim(eye, forward, mid, ref score) ||
                    (guide.face && guide.TryAim(eye, forward, guide.face.position, ref score)))
                    best = guide;
            }
            return best;
        }

        bool TryAim(Vector3 eye, Vector3 forward, Vector3 point, ref float best)
        {
            var direction = point - eye;
            float score = Vector3.Dot(forward, direction.normalized) - direction.magnitude * .007f;
            if (score <= best || Physics.Linecast(eye, point, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return false;
            best = score;
            return true;
        }

        internal bool InGuideRange(Vector3 position)
        {
            var delta = position - transform.position;
            return Mathf.Abs(delta.y) <= 3f && Vector3.ProjectOnPlane(delta, Vector3.up).sqrMagnitude <= GuideRange * GuideRange;
        }

        internal string BeginGuide(Transform player)
        {
            viewer = player;
            playback?.HoldClip(FAHClubDanceProfile.IsCompatible(talkIdle) ? talkIdle : null, Time.time);
            return SpeakGuide("greeting", "Hi. I'm the district guide. Ask me about the city, nearby places, or your mission.");
        }

        internal string GuideReply(int option)
        {
            var terminal = FieldTerminal.Instance;
            switch (option)
            {
                case 0:
                    return CityStreet.District(transform.position) == 1
                        ? SpeakGuide("meridian", "You're in Glass Meridian. The markets and lounges are at street level. I can mark a stop for you.")
                        : SpeakGuide("helix", "You're in Helix City. The lakeshore has swimming, racing, and live music. I can mark a stop for you.");
                case 1:
                    return terminal && terminal.RouteFromDistrictGuide(transform.position, out string place)
                        ? SpeakGuide("route", "I've marked a nearby destination on your map.") + " " + place
                        : SpeakGuide("no_route", "I couldn't find a nearby public stop to mark.");
                case 2:
                    return terminal && terminal.TrackFromDistrictGuide()
                        ? SpeakGuide("mission", "I've marked your current mission objective.")
                        : SpeakGuide("no_mission", "There's no active mission objective to mark.");
                default: return null;
            }
        }

        string SpeakGuide(string clipKey, string line)
        {
            if (!voice) return line;
            var clip = NpcVoice.Clip("DistrictGuide/" + clipKey);
            voice.Stop();
            if (lips) lips.StopVoice();
            if (clip)
            {
                voice.clip = clip;
                voice.Play();
                if (lips) lips.NotifyVoiceStarted(voice, clip);
            }
            return line;
        }

        void UpdateGuide()
        {
            if (!voice) return;
            Quaternion target = transform.rotation * displayRotation;
            if (viewer)
            {
                var toward = Vector3.ProjectOnPlane(viewer.position - figure.transform.position, Vector3.up);
                if (toward.sqrMagnitude > .01f) target = Quaternion.LookRotation(toward);
            }
            figure.transform.rotation = Quaternion.RotateTowards(figure.transform.rotation, target, 105f * Time.deltaTime);
        }

        internal void EndGuide()
        {
            if (!viewer) return;
            viewer = null;
            playback?.HoldClip(null, Time.time);
            if (voice) voice.Stop();
            if (lips) lips.StopVoice();
        }

        void StopGuide()
        {
            Guides.Remove(this);
            EndGuide();
        }
    }
}
