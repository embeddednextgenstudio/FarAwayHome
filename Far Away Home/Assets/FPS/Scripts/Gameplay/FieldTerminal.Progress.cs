using UnityEngine;

namespace FarAwayHome.Gameplay
{
    public sealed partial class FieldTerminal
    {
        void DrawProgress()
        {
            var session = FindAnyObjectByType<FreeRoamSession>();
            bool current = session && session.OpeningInProgress;
            bool preview = session && session.IsCarrierPreview;
            GUI.Label(new Rect(35, 91, 850, 48),
                HomecomingMission.RewardsUnlocked ? "Mission 01 · Invasion · Complete" : "Mission 01 · Invasion", body);
            string shadows = preview ? "Replay carrier cutscene" : current ? "Resume current mission" :
                FreeRoamSession.HasShadowsCheckpoint ? "Resume Mission 02 · Shadows of Earth" :
                FreeRoamSession.MissionTwoComplete ? "Replay Mission 02 · Shadows of Earth" :
                FreeRoamSession.MissionTwoUnlocked ? "Start Mission 02 · Shadows of Earth" :
                "Mission 02 · Complete Invasion to unlock";

            string[] actions = PrisonPreviewMenu
                ? new[] { "Mission 02 · Orbital Prison preview", "Return to title and campaign menu", "Back to Player Menu" }
                : new[] { shadows, preview ? "Return to title from preview" : "Dev Preview · Carrier private-room cutscene", "Back to Player Menu" };
            for (int i = 0; i < actions.Length; i++)
                if (GUI.Button(new Rect(35, 151 + i * 75, 920, 60), actions[i], i == hubSelection ? hubSelected : hubButton))
                {
                    ActivateProgress(i);
                    break;
                }
            GUI.Label(new Rect(36, 592, 900, 39), "Arrows / D-pad · Select     Enter / A · Open     Esc / B · Back", body);
        }

        void ActivateProgress(int choice)
        {
            if (choice == 2) { SetPage(Page.Hub); return; }
            if (PrisonPreviewMenu)
            {
                SetPage(Page.Closed);
                if (choice == 1) UnityEngine.SceneManagement.SceneManager.LoadSceneAsync("IntroMenu");
                return;
            }
            var session = FindAnyObjectByType<FreeRoamSession>();
            if (!session) return;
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
                FreeRoamSession.LaunchMissionTwoFromProgress();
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
