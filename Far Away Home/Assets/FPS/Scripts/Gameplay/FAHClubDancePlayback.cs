using System;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace FarAwayHome.Gameplay
{
    /// <summary>Two-input dance mixer owned by the existing nightclub animation keeper.</summary>
    internal sealed class FAHClubDancePlayback : IDisposable
    {
        readonly FAHClubDanceProfile profile;
        readonly System.Random random;
        readonly float[] availableAt;
        readonly bool applyFootIK;
        readonly AnimationClipPlayable[] inputs = new AnimationClipPlayable[2];
        PlayableGraph graph;
        AnimationMixerPlayable mixer;
        int playingSlot;
        int previousDance = -1;
        float nextChange;
        float fadeStarted;
        float fadeLength;
        bool fading;
        bool paused;
        AnimationClip heldClip;

        public AnimationClip Current { get; private set; }
        public int Changes { get; private set; }

        public FAHClubDancePlayback(Animator animator, FAHClubDanceProfile profile, int seed, float now, bool applyFootIK = true)
        {
            this.profile = profile;
            this.applyFootIK = applyFootIK;
            random = new System.Random(seed);
            availableAt = new float[profile.Dances.Length];
            graph = PlayableGraph.Create("Far Away Home club dance");
            graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            mixer = AnimationMixerPlayable.Create(graph, 2);
            var output = AnimationPlayableOutput.Create(graph, "Club dance", animator);
            output.SetSourcePlayable(mixer);
            StartDance(Pick(now), now, true);
            graph.Play();
        }

        public static bool CanPlay(FAHClubDanceProfile profile)
        {
            if (!profile || profile.Dances == null) return false;
            AnimationClip first = null;
            foreach (var entry in profile.Dances)
            {
                if (!FAHClubDanceProfile.IsCompatible(entry.Clip) || entry.Weight <= 0) continue;
                if (!first) first = entry.Clip;
                else if (entry.Clip != first) return true;
            }
            return false;
        }

        public void HoldClip(AnimationClip clip, float now)
        {
            if (heldClip == clip) return;
            heldClip = clip;
            if (!heldClip) nextChange = now;
        }

        public void Tick(float now)
        {
            if (fading)
            {
                float weight = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((now - fadeStarted) / fadeLength));
                mixer.SetInputWeight(playingSlot, weight);
                mixer.SetInputWeight(1 - playingSlot, 1f - weight);
                if (weight >= 1)
                {
                    Remove(1 - playingSlot);
                    fading = false;
                }
                return;
            }

            if (heldClip)
            {
                if (Current != heldClip) StartClip(heldClip, 1f, heldClip.length, now, false);
                else if (!heldClip.isLooping && inputs[playingSlot].GetTime() >= heldClip.length)
                    inputs[playingSlot].SetTime(0);
                return;
            }
            if (now < nextChange) return;
            if (!paused && FAHClubDanceProfile.IsCompatible(profile.RelaxedIdle) &&
                random.NextDouble() < profile.PauseChance)
            {
                StartClip(profile.RelaxedIdle, 1f, Range(profile.IdleSeconds), now, false);
                paused = true;
                return;
            }

            StartDance(Pick(now), now, false);
        }

        int Pick(float now)
        {
            int result = PickWeighted(now, true);
            return result >= 0 ? result : PickWeighted(now, false);
        }

        int PickWeighted(float now, bool honorCooldown)
        {
            float total = 0;
            int result = -1;
            for (int i = 0; i < profile.Dances.Length; i++)
            {
                var entry = profile.Dances[i];
                if (!FAHClubDanceProfile.IsCompatible(entry.Clip) || entry.Weight <= 0 ||
                    (previousDance >= 0 && entry.Clip == profile.Dances[previousDance].Clip) ||
                    (honorCooldown && availableAt[i] > now)) continue;
                total += entry.Weight;
                if (random.NextDouble() * total < entry.Weight) result = i;
            }
            return result;
        }

        void StartDance(int index, float now, bool first)
        {
            if (index < 0) { nextChange = now + 1f; return; }
            var clip = profile.Dances[index].Clip;
            float speed = Mathf.Clamp(Range(profile.Speed), .7f, 1.3f);
            float duration = Range(profile.DanceSeconds);
            if (first) duration *= Mathf.Lerp(.78f, 1.18f, (float)random.NextDouble());
            StartClip(clip, speed, duration, now, first);
            availableAt[index] = nextChange + Mathf.Max(0f, profile.RepeatCooldown);
            previousDance = index;
            paused = false;
        }

        void StartClip(AnimationClip clip, float speed, float duration, float now, bool first)
        {
            if (!first) playingSlot = 1 - playingSlot;
            var input = AnimationClipPlayable.Create(graph, clip);
            input.SetApplyFootIK(applyFootIK);
            input.SetSpeed(speed);
            if (first && clip.isLooping)
                input.SetTime(clip.length * random.NextDouble());
            inputs[playingSlot] = input;
            graph.Connect(input, 0, mixer, playingSlot);
            fadeLength = Mathf.Max(.05f, profile.FadeSeconds);
            if (!clip.isLooping) duration = Mathf.Min(duration, Mathf.Max(.2f, clip.length / speed - fadeLength));
            nextChange = now + Mathf.Max(fadeLength + .1f, duration);
            fadeStarted = now;
            fading = !first;
            mixer.SetInputWeight(playingSlot, first ? 1f : 0f);
            Current = clip;
            if (!first) Changes++;
        }

        float Range(Vector2 limits) =>
            Mathf.Lerp(Mathf.Min(limits.x, limits.y), Mathf.Max(limits.x, limits.y), (float)random.NextDouble());

        void Remove(int port)
        {
            if (!inputs[port].IsValid()) return;
            graph.Disconnect(mixer, port);
            graph.DestroyPlayable(inputs[port]);
            inputs[port] = default;
        }

        public void Dispose()
        {
            if (graph.IsValid()) graph.Destroy();
            Current = null;
        }
    }
}
