using UnityEngine;
using UnityEngine.InputSystem;

namespace FarAwayHome.Gameplay
{
    public sealed partial class CompanionBedSleep
    {
        enum HomeRoutine { Shower, Dance, Sit, Sleep, Kiss }

        const float GreetingRange = 1.55f;
        float m_NextRoutine = -1f;
        float m_KissOfferUntil = -1f;
        float m_RoutineEnds = -1f;
        float m_NextKissOffer;
        HomeRoutine? m_LastRoutine;
        bool m_RoutineShower;
        AudioSource m_HomeMusic;

        void UpdateHomeRoutine()
        {
            if (!m_AtHome || m_PlayerInput == null || !m_PlayerInput.CanProcessInput() || Time.timeScale <= 0f)
                return;
            if (!CanSpendTimeTogether())
            {
                if (m_RoutineEnds >= 0f) WakeUp(false);
                if (m_RoutineEnds >= 0f || m_KissOfferUntil >= 0f) InterruptHomeRoutine();
                return;
            }
            if (m_KissOfferUntil >= 0f)
            {
                UpdateKissOffer();
                return;
            }
            if (m_NextRoutine < 0f) ScheduleHomeRoutine();
            if (m_MenuOpen || m_ShowerEnd >= 0f || m_GestureStarted >= 0f || m_RomanceStarted >= 0f ||
                m_ImportedRomanceEnds >= 0f ||
                (m_Dialogue != null && m_Dialogue.IsOpen) || (m_Gum && m_Gum.IsChewing))
                return;
            if (m_RoutineEnds >= 0f && Time.time >= m_RoutineEnds)
            {
                m_RoutineEnds = -1f;
                WakeUp(false);
            }
            if (Time.time < m_NextRoutine || !IsInsideHome(transform.position)) return;
            ScheduleHomeRoutine();

            bool unlocked = HomeCompanionComputer.DevelopmentUnlocked;
            int roll = Random.Range(unlocked ? 0 : 1, 4);
            bool offersKiss = unlocked && Time.time >= m_NextKissOffer && PlayerDistanceSquared <= 25f &&
                              Random.value < Mathf.Lerp(.10f, .26f, Affection / 100f);
            var choice = offersKiss ? HomeRoutine.Kiss : (HomeRoutine)roll;
            if (choice == m_LastRoutine) choice = (HomeRoutine)(roll == 3 ? (unlocked ? 0 : 1) : roll + 1);
            m_LastRoutine = choice;
            switch (choice)
            {
                case HomeRoutine.Shower:
                    StartShowerCycle(35f);
                    m_RoutineShower = m_ShowerEnd >= 0f;
                    break;
                case HomeRoutine.Dance:
                    if (StartHomeDance()) m_RoutineEnds = Time.time + Random.Range(12f, 18f);
                    break;
                case HomeRoutine.Sit:
                    if (PlaySeatedPose("Home Seated Idle") || PlaySeatedPose("Home Seated Pose"))
                        m_RoutineEnds = Time.time + Random.Range(12f, 20f);
                    break;
                case HomeRoutine.Sleep:
                    if (PlayHomeActivity(SleepingStateName, HomeSleepAnchor))
                        m_RoutineEnds = Time.time + Random.Range(15f, 22f);
                    break;
                case HomeRoutine.Kiss:
                    StartKissOffer();
                    break;
            }
        }

        float PlayerDistanceSquared => (m_PlayerInput.transform.position - transform.position).sqrMagnitude;

        void ScheduleHomeRoutine() => m_NextRoutine = Time.time + Random.Range(24f, 40f);

        void InterruptHomeRoutine()
        {
            m_RoutineEnds = -1f;
            EndKissOffer();
            ScheduleHomeRoutine();
        }

        bool StartHomeDance()
        {
            if (!PlayHomeActivity("Home Dance", HomeActivityAnchor)) return false;
            if (!HomeDanceMusic || !MarsScore.MusicEnabled) return true;
            if (!m_HomeMusic)
            {
                var speaker = new GameObject("Home music");
                speaker.transform.SetParent(transform, false);
                speaker.transform.localPosition = Vector3.up * 1.3f;
                m_HomeMusic = speaker.AddComponent<AudioSource>();
                m_HomeMusic.playOnAwake = false;
                m_HomeMusic.loop = true;
                m_HomeMusic.spatialBlend = 1f;
                m_HomeMusic.dopplerLevel = 0f;
                m_HomeMusic.rolloffMode = AudioRolloffMode.Linear;
                m_HomeMusic.minDistance = 2f;
                m_HomeMusic.maxDistance = 11f;
                m_HomeMusic.volume = .36f;
            }
            m_HomeMusic.clip = HomeDanceMusic;
            if (!m_HomeMusic.isPlaying) m_HomeMusic.Play();
            return true;
        }

        void StopHomeMusic()
        {
            if (m_HomeMusic && m_HomeMusic.isPlaying) m_HomeMusic.Stop();
        }

        void StartKissOffer()
        {
            if (!HomeCompanionComputer.DevelopmentUnlocked) return;
            if (!m_Companion) return;
            if (m_Sleeping) WakeUp(false);
            if (m_Approaching) CancelApproach();
            m_Companion.enabled = true;
            m_Companion.ApproachingForGreeting = true;
            m_KissOfferUntil = Time.time + 9f;
            m_NextKissOffer = Time.time + 100f;
        }

        void UpdateKissOffer()
        {
            if (Time.time >= m_KissOfferUntil || PlayerDistanceSquared > 30.25f || m_MenuOpen ||
                (m_Dialogue != null && m_Dialogue.IsOpen))
            {
                EndKissOffer();
                return;
            }
            if (PlayerDistanceSquared > GreetingRange * GreetingRange || !m_Interact.WasPressedThisFrame()) return;
            EndKissOffer();
            if (PlayImportedRomance(1)) return;
            Vector3 offset = Vector3.ProjectOnPlane(m_PlayerInput.transform.position - transform.position, Vector3.up);
            if (offset.sqrMagnitude > .01f) transform.rotation = Quaternion.LookRotation(offset);
            if (PlayHomeActivity("Home Standing Pose", HomeActivityAnchor, inPlace: true))
                BeginGesture(2.1f, touchShoulder: false);
        }

        void EndKissOffer()
        {
            if (m_KissOfferUntil < 0f) return;
            m_KissOfferUntil = -1f;
            if (m_Companion) m_Companion.ApproachingForGreeting = false;
        }

        string HomeRoutinePrompt()
        {
            if (m_RoutineShower && m_ShowerEnd >= 0f) return "Q / D-pad Up · Companion activities";
            return m_KissOfferUntil >= 0f && PlayerDistanceSquared <= GreetingRange * GreetingRange
                ? CompanionName + " offers a kiss · E / X to accept"
                : null;
        }

        bool StopRoutineShowerForMenu()
        {
            if (!m_RoutineShower || !m_PlayerInput.CanProcessInput() || !m_OpenMenu.WasPressedThisFrame())
                return false;
            WakeUp(false);
            InterruptHomeRoutine();
            OpenPrimaryCommandMenu();
            return true;
        }
    }
}
