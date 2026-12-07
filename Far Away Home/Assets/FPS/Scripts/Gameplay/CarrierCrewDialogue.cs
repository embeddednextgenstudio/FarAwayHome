using Unity.FPS.Gameplay;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    internal sealed class CarrierCrewDialogue : MonoBehaviour
    {
        static readonly string[] Keys = { "welcome", "damage", "repaired", "maxime", "code_bugs", "the_jet" };
        static readonly string[] Lines =
        {
            "Hi Captain, how are you doing? The crew is at your service!",
            "The jet has been damaged. I'll examine it and fix it up, Captain!",
            "Captain, we fixed the jet. If there's anything you want us to check, please let me know.",
            "Co-Captain Maxime, anything you need?",
            "Captain, your co-pilot is a beauty queen. If I were human, I would ask her out on a date. My apologies, Captain. I think my code has run into some bugs.",
            "Not gonna lie, she's a beauty queen. Damn, look at her. My apologies, Captain. I think I spoke too loud. I meant the jet."
        };
        static readonly int[] Speakers = { 0, 1, 1, 2, 2, 0 };
        static readonly string[] CallSigns = { "Starboard Tech", "Port Tech", "Aft Tech" };

        AudioSource[] emitters;
        AudioClip[] clips;
        PlayerCharacterController visitor;
        FreeOrbitAsteroids flight;
        float nextLineAt, repairAt, subtitleUntil;
        int line = -1;
        bool activeVisit, greeted, needsRepair, inspected, repaired, reported, addressedMaxime;
        bool toldCodeJoke, toldJetJoke;

        internal void Install(Transform[] crew)
        {
            emitters = new AudioSource[crew.Length];
            for (int i = 0; i < crew.Length; i++)
            {
                var radio = new GameObject("Crew voice");
                radio.transform.SetParent(crew[i], false);
                radio.transform.localPosition = Vector3.up * 1.55f;
                emitters[i] = CarrierSound.Emitter(radio, 34f);
                emitters[i].minDistance = 5f;
                emitters[i].volume = .88f;
            }

            clips = new AudioClip[Keys.Length];
            for (int i = 0; i < Keys.Length; i++)
                clips[i] = Resources.Load<AudioClip>("CarrierHangar/CrewVoice/" + Keys[i]);
        }

        internal void BeginVisit(FreeOrbitAsteroids shuttle, bool damage)
        {
            EndVisit();
            flight = shuttle;
            needsRepair = damage && shuttle;
            activeVisit = true;
            greeted = inspected = repaired = reported = addressedMaxime = false;
            toldCodeJoke = toldJetJoke = false;
            nextLineAt = Time.time + 1f;
            repairAt = Time.time + 18f;
        }

        internal void EndVisit()
        {
            if (flight) flight.EndCarrierShieldService(false);
            flight = null;
            activeVisit = false;
            line = -1;
            if (emitters != null)
                foreach (var source in emitters) if (source) source.Stop();
        }

        void Update()
        {
            if (!activeVisit) return;
            if (!visitor) visitor = FindAnyObjectByType<PlayerCharacterController>();
            if (needsRepair && !repaired && Time.time >= repairAt)
            {
                repaired = true;
                if (flight) flight.EndCarrierShieldService(true);
            }

            if (Time.time < nextLineAt || !VisitorInHangar()) return;
            if (!greeted) { greeted = true; Speak(0); }
            else if (needsRepair && !inspected) { inspected = true; Speak(1); }
            else if (repaired && !reported) { reported = true; Speak(2); }
            else if (!addressedMaxime && MaximeNearby()) { addressedMaxime = true; Speak(3); }
            else nextLineAt = Time.time + .6f;
        }

        bool VisitorInHangar()
        {
            if (!visitor || !visitor.isActiveAndEnabled || visitor.IsDead) return false;
            var at = transform.InverseTransformPoint(visitor.transform.position);
            return Mathf.Abs(at.x) < 30f && Mathf.Abs(at.z) < 47f && at.y > -.6f && at.y < 21f;
        }

        bool MaximeNearby()
        {
            if (!visitor) return false;
            foreach (var ally in FindObjectsByType<MainHubFemaleSoldierCompanion>())
                if (MaximeVoice.IsMaxime(ally) &&
                    (ally.transform.position - visitor.transform.position).sqrMagnitude <= 225f) return true;
            return false;
        }

        internal bool TryTalk()
        {
            if (!activeVisit || !VisitorInHangar()) return false;
            // Accept the interaction without interrupting an automatic crew report.
            if (line >= 0 && Time.unscaledTime < subtitleUntil) return true;
            if (!toldCodeJoke && MaximeNearby()) { toldCodeJoke = true; Speak(4); return true; }
            if (!toldJetJoke) { toldJetJoke = true; Speak(5); return true; }
            return false;
        }

        void Speak(int index)
        {
            line = index;
            int actor = Speakers[index];
            var clip = clips[index];
            if (clip && emitters.Length > 0)
                emitters[Mathf.Min(actor, emitters.Length - 1)].PlayOneShot(clip);
            float duration = clip ? clip.length : Mathf.Max(3.2f, Lines[index].Length * .055f);
            subtitleUntil = Time.unscaledTime + duration + .35f;
            nextLineAt = Time.time + duration + .65f;
        }

        void OnGUI()
        {
            if (line >= 0 && Time.unscaledTime < subtitleUntil && VisitorInHangar() && !PhotoMode.IsActive)
                ReadableGameText.DrawSubtitle(Lines[line], CallSigns[Speakers[line]], .76f);
        }

        void OnDisable() => EndVisit();
    }
}
