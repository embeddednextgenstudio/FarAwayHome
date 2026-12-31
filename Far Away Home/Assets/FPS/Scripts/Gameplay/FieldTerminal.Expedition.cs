using UnityEngine;
using UnityEngine.InputSystem;

namespace FarAwayHome.Gameplay
{
    public sealed partial class FieldTerminal
    {
        static readonly string[] Effects = {
            "Recoil   100% → 92%", "Sprint cost   100% → 92%", "Unavailable · No suit energy capacity",
            "Flight response   100% → 105%", "Standing gain   100% → 105%", "Stamina recovery   100% → 110%"
        };
        int buildHero, node;
        bool confirming;
        string purchaseNote;

        void OpenExpedition()
        {
            buildHero = FreeRoamSession.Hero;
            node = 0;
            ChooseNode(0);
            SetPage(Page.Expedition);
        }

        void ChooseNode(int index)
        {
            node = (index + Expedition.Ids.Length) % Expedition.Ids.Length;
            confirming = false;
            purchaseNote = null;
        }

        void ChangeBuild()
        {
            buildHero = 1 - buildHero;
            ChooseNode(node);
        }

        bool CanUnlock(FreeRoamSession session) => session && session.CanManageSaves &&
            session.Build.CanBuy(buildHero,node);

        void ConfirmNode()
        {
            var session = FreeRoamSession.ActiveSession;
            if (!CanUnlock(session)) return;
            if (!confirming) { confirming = true; return; }
            confirming = false;
            bool ok = session.Unlock(buildHero,node);
            purchaseNote = ok ? "Unlocked" : "Could not save. Point retained.";
            if (ok) InterfaceAudio.Play(InterfaceAudio.Cue.Confirm);
        }

        bool HandleExpedition(Keyboard k, Gamepad p)
        {
            if (k?.escapeKey.wasPressedThisFrame == true || p?.buttonEast.wasPressedThisFrame == true)
            {
                if (confirming) confirming = false;
                else SetPage(Page.Hub);
            }
            else if (k?.leftArrowKey.wasPressedThisFrame == true || k?.rightArrowKey.wasPressedThisFrame == true ||
                p?.dpad.left.wasPressedThisFrame == true || p?.dpad.right.wasPressedThisFrame == true) ChangeBuild();
            else if (k?.upArrowKey.wasPressedThisFrame == true || p?.dpad.up.wasPressedThisFrame == true) ChooseNode(node-1);
            else if (k?.downArrowKey.wasPressedThisFrame == true || p?.dpad.down.wasPressedThisFrame == true) ChooseNode(node+1);
            else if (k?.enterKey.wasPressedThisFrame == true || p?.buttonSouth.wasPressedThisFrame == true) ConfirmNode();
            return true;
        }

        void DrawExpedition()
        {
            var session = FreeRoamSession.ActiveSession;
            if (!session) { GUI.Label(new Rect(35,100,900,60),"Available in the main campaign",body); return; }
            var b = session.Build;
            string xp = b.Rank == Expedition.Cap ? "MAX RANK" : $"{b.Data.xp:N0} / {Expedition.Threshold(b.Rank+1):N0} XP";
            GUI.Label(new Rect(35,87,565,45),$"Rank {b.Rank:00}   ·   {xp}",body);
            if (GUI.Button(new Rect(610,86,345,46),buildHero==0 ? "‹   MAXIMUS   ›" : "‹   MAXIME   ›",hubButton)) ChangeBuild();
            float standing = b.Data.colonyHundredths / 100f;
            string title = standing >= 75 ? "Distinguished" : standing >= 50 ? "Trusted" : standing >= 25 ? "Recognized" : "Unfamiliar";
            GUI.Label(new Rect(35,139,920,44),$"Colony   {standing:0.##} / 100   ·   {title}          Points available   {b.Points(buildHero)}",body);
            for (int i=0;i<Expedition.Ids.Length;i++)
            {
                string state = i==2 ? "Unavailable" : b.Has(buildHero,i) ? "Owned" : !session.CanManageSaves ? "Read only" :
                    i==5 && b.Rank < 5 ? "Rank 5" : i==5 && !b.Has(buildHero,1) ? "Needs Trail Legs" :
                    !b.CanBuy(buildHero,i) ? "Locked" : "Available";
                if (GUI.Button(new Rect(35,189+i*47,920,42),$"{Expedition.Branches[i]}    /    {Expedition.Names[i]}     ·     {state}",
                    i==node ? hubSelected : hubButton)) ChooseNode(i);
            }
            GUI.Label(new Rect(35,478,590,44),Effects[node],body);
            GUI.Label(new Rect(35,525,905,46),purchaseNote ?? (node==5 ? "Tier 2    ·    Rank 5    ·    2 points    ·    Requires Trail Legs" : "Tier 1    ·    Rank 1    ·    1 point    ·    No prerequisite"),body);
            if (CanUnlock(session) && GUI.Button(new Rect(635,480,320,47),confirming ? (node==5 ? "Confirm  ·  2 points" : "Confirm  ·  1 point") : "Unlock",hubButton)) ConfirmNode();
            GUI.Label(new Rect(35,585,930,44),"↑ ↓ Select     ← → Hero     Enter / A Unlock     Esc / B Back",body);
        }
    }
}
