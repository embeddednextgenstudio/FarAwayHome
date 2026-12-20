using UnityEngine;

namespace FarAwayHome.Gameplay
{
    public sealed partial class FieldTerminal
    {
        int ProgressCount
        {
            get
            {
                var session = FindAnyObjectByType<FreeRoamSession>();
                return PrisonPreviewMenu || session && (session.PrisonMission || session.MoonMission || session.IsCarrierPreview) ? 3 : 4;
            }
        }

        void DrawProgress()
        {
            var session = FindAnyObjectByType<FreeRoamSession>();
            bool current = session && session.OpeningInProgress;
            bool preview = session && session.IsCarrierPreview;
            GUI.Label(new Rect(35, 91, 850, 48),
                HomecomingMission.RewardsUnlocked ? "Mission 01 · Invasion · Complete" : "Mission 01 · Invasion", body);
            var prison = session ? session.PrisonMission : null;
            string missionTwo = prison ? (prison.OnRescueCarrier ? "Continue aboard the carrier" : "Resume Mission 02 · Orbital Prison") :
                preview ? "Replay carrier cutscene" : current ? "Resume current mission" :
                FreeRoamSession.MissionTwoComplete ? "Replay Mission 02 · Orbital Prison" :
                FreeRoamSession.MissionTwoUnlocked ? "Start Mission 02 · Orbital Prison" :
                "Mission 02 · Complete Invasion to unlock";

            string moon = FreeRoamSession.MissionThreeComplete ? "Replay Mission 03 · Ghosts of the Moon" :
                FreeRoamSession.MissionThreeUnlocked ? "Mission 03 · Ghosts of the Moon" :
                "Mission 03 · Complete Mission 02 to unlock";
            string[] actions;
            if (PrisonPreviewMenu)
                actions = new[] { "Mission 02 · Orbital Prison preview", "Return to title and campaign menu", "Back to Player Menu" };
            else if (session && session.MoonMission)
                actions = new[] { "Resume Mission 03 · Ghosts of the Moon", "Return to title", "Back to Player Menu" };
            else if (prison || preview)
                actions = new[] { missionTwo, "Return to title", "Back to Player Menu" };
            else
                actions = new[] { missionTwo, moon, "Dev Preview · Carrier private-room cutscene", "Back to Player Menu" };
            for (int i = 0; i < actions.Length; i++)
                if (GUI.Button(new Rect(35, 151 + i * 75, 920, 60), actions[i], i == hubSelection ? hubSelected : hubButton))
                {
                    ActivateProgress(i);
                    break;
                }
            if (FreeRoamSession.MissionThreeComplete || session && session.MoonMission && session.MoonMission.SavedCheckpoint.ledgerReceived)
                GUI.Label(new Rect(35, 475, 920, 95),
                    "Lunar intelligence · Kron's purchase confirmed. Resource-transfer network identified. Alien assistance and Kron's location remain unverified.", body);
            GUI.Label(new Rect(36, 592, 900, 39), "Arrows / D-pad · Select     Enter / A · Open     Esc / B · Back", body);
        }

        void ActivateProgress(int choice)
        {
            if (choice == ProgressCount - 1) { SetPage(Page.Hub); return; }
            if (PrisonPreviewMenu)
            {
                SetPage(Page.Closed);
                if (choice == 1) UnityEngine.SceneManagement.SceneManager.LoadSceneAsync("IntroMenu");
                return;
            }
            var session = FindAnyObjectByType<FreeRoamSession>();
            if (!session) return;
            if (session.MoonMission)
            {
                if (choice == 0) SetPage(Page.Closed);
                if (choice == 1) { SetPage(Page.Closed); session.SaveNow(); FreeRoamSession.ReturnToMissionMenu(); }
                return;
            }
            if (choice == 1 && !session.PrisonMission && !session.IsCarrierPreview)
            {
                if (!FreeRoamSession.MissionThreeUnlocked) return;
                SetPage(Page.Closed);
                session.LaunchMissionThreeFromProgress();
                return;
            }
            if (session.PrisonMission)
            {
                SetPage(Page.Closed);
                if (choice == 1)
                {
                    session.SaveNow();
                    FreeRoamSession.ReturnToMissionMenu();
                }
                return;
            }
            if (choice == 0)
            {
                if (session.IsCarrierPreview)
                {
                    SetPage(Page.Closed);
                    session.ReplayCarrierCutscenePreview();
                    return;
                }
                if (session.OpeningInProgress) { SetPage(Page.Closed); return; }
                if (!FreeRoamSession.MissionTwoUnlocked) return;
                SetPage(Page.Closed);
                session.LaunchMissionTwoFromProgress();
            }
            else if (session.IsCarrierPreview)
            {
                SetPage(Page.Closed);
                FreeRoamSession.ReturnToChapterMenu();
            }
            else if (!session.OpeningInProgress)
            {
                SetPage(Page.Closed);
                FreeRoamSession.LaunchCarrierCutscenePreview();
            }
            else session.Notify("The preview is also available from the title screen’s Progress menu.");
        }
    }
}
