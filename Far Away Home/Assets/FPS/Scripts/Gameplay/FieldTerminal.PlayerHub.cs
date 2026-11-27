using System.Collections.Generic;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FarAwayHome.Gameplay
{
    public sealed partial class FieldTerminal
    {
        static readonly string[] HubItems={"Inventory", "Map and mission objectives", "Messages", "Trails",
            "Gadget wheel", "Companion wheel", "Control settings"};
        static readonly string[] ControlNames={"Use / interact","Destination confirmation","Equipped gadget",
            "Companion command","Player menu"};
        PlayerInputHandler unifiedInput;
        readonly List<PlayerInputHandler.ContextInteraction> hubChoices=new();
        int hubSelection;
        bool bindController;
        string bindingNotice;
        GUIStyle hubButton, hubSelected;

        internal GameplayControlContext? ControlContext => page switch
        {
            Page.Closed => null,
            Page.Inventory => GameplayControlContext.Inventory,
            Page.Phone or Page.Trails => GameplayControlContext.Social,
            Page.ContextChoices => GameplayControlContext.RadialMenu,
            _ => GameplayControlContext.PauseMenu
        };

        internal void ShowContextChoices(PlayerInputHandler owner,List<PlayerInputHandler.ContextInteraction> possibilities)
        {
            if(page!=Page.Closed || possibilities.Count<2) return;
            unifiedInput=owner;
            hubChoices.Clear();
            hubChoices.AddRange(possibilities);
            hubSelection=0;
            SetPage(Page.ContextChoices);
        }

        bool HandlePlayerHub()
        {
            if(!unifiedInput) unifiedInput=Player.GetComponent<PlayerInputHandler>();
            var pad=Gamepad.current;
            var key=Keyboard.current;
            if(unifiedInput && unifiedInput.Pressed(UnifiedControl.Hub) && pad?.leftShoulder.isPressed!=true)
            {
                hubSelection=0;
                SetPage(page==Page.Hub?Page.Closed:Page.Hub);
                return true;
            }
            if(page is not (Page.Hub or Page.ContextChoices or Page.ControlSettings)) return false;
            if(key?.escapeKey.wasPressedThisFrame==true || pad?.buttonEast.wasPressedThisFrame==true)
            {
                hubSelection=0;
                SetPage(page==Page.ControlSettings?Page.Hub:Page.Closed);
                return true;
            }
            if(page==Page.ControlSettings && (pad?.leftShoulder.wasPressedThisFrame==true ||
                pad?.rightShoulder.wasPressedThisFrame==true)) bindController=!bindController;
            if(page==Page.ControlSettings && unifiedInput)
            {
                if(pad?.dpad.left.wasPressedThisFrame==true) unifiedInput.HoldDuration-=.05f;
                if(pad?.dpad.right.wasPressedThisFrame==true) unifiedInput.HoldDuration+=.05f;
            }
            int count=page==Page.Hub ? HubItems.Length : page==Page.ContextChoices ? hubChoices.Count : ControlNames.Length;
            if(count==0) return true;
            int step=(key?.downArrowKey.wasPressedThisFrame==true||pad?.dpad.down.wasPressedThisFrame==true?1:0)-
                (key?.upArrowKey.wasPressedThisFrame==true||pad?.dpad.up.wasPressedThisFrame==true?1:0);
            hubSelection=(Mathf.Clamp(hubSelection,0,count-1)+step+count)%count;
            if(key?.enterKey.wasPressedThisFrame==true || pad?.buttonSouth.wasPressedThisFrame==true)
                ActivateHubItem(hubSelection);
            return true;
        }

        void ActivateHubItem(int index)
        {
            if(page==Page.ContextChoices)
            {
                var choice=hubChoices[index];
                SetPage(Page.Closed);
                hubChoices.Clear();
                if(unifiedInput) unifiedInput.SelectContextInteraction(choice);
                return;
            }
            if(page==Page.ControlSettings)
            {
                if(unifiedInput && unifiedInput.BeginBindingOverride((UnifiedControl)index,bindController,
                    changed=>bindingNotice=changed?"Binding saved.":"Binding kept. Choose a free button to change it."))
                    bindingNotice="Press the new button · Escape / B to cancel";
                return;
            }
            switch(index)
            {
                case 0: SetPage(Page.Inventory); break;
                case 1: SetPage(Page.Map); break;
                case 2: SetPage(Page.Phone); break;
                case 3: SetPage(Page.Trails); break;
                case 4:
                case 5:
                    SetPage(Page.Closed);
                    FindAnyObjectByType<SquadEquipment>()?.OpenUnifiedWheel(index==5);
                    break;
                case 6: hubSelection=0; bindController=unifiedInput && unifiedInput.UsesGamepad; SetPage(Page.ControlSettings); break;
            }
        }

        void DrawPlayerHub()
        {
            hubButton ??= new GUIStyle(button) { fontSize = 28, fontStyle = FontStyle.Bold };
            hubSelected ??= new GUIStyle(selected) { fontSize = 28 };
            if(page==Page.ControlSettings)
            {
                if(GUI.Button(new Rect(32,91,245,40),"Keyboard",bindController?button:selected)) bindController=false;
                if(GUI.Button(new Rect(286,91,245,40),"Xbox controller",bindController?selected:button)) bindController=true;
                for(int i=0;i<ControlNames.Length;i++)
                {
                    string binding=unifiedInput?unifiedInput.BindingName((UnifiedControl)i,bindController):"Unbound";
                    if(GUI.Button(new Rect(32,146+i*53,645,45),ControlNames[i]+"    "+binding,i==hubSelection?hubSelected:hubButton))
                        ActivateHubItem(i);
                }
                GUI.Label(new Rect(32,423,900,55),bindingNotice??"Select an action to remap.\nLB / RB switches device · D-pad left / right sets hold duration.",body);
                if(unifiedInput)
                {
                    GUI.Label(new Rect(32,482,648,26),"Hold duration "+unifiedInput.HoldDuration.ToString("0.00")+" s",body);
                    float duration=GUI.HorizontalSlider(new Rect(32,520,360,20),unifiedInput.HoldDuration,.18f,.90f);
                    if(Mathf.Abs(duration-unifiedInput.HoldDuration)>.005f) unifiedInput.HoldDuration=duration;
                    if(GUI.Button(new Rect(405,507,45,32),"−",button)) unifiedInput.HoldDuration-=.05f;
                    if(GUI.Button(new Rect(458,507,45,32),"+",button)) unifiedInput.HoldDuration+=.05f;
                }
                if(GUI.Button(new Rect(32,574,239,38),"Back to Player Menu",button)) SetPage(Page.Hub);
                return;
            }
            bool contextual=page==Page.ContextChoices;
            int count=contextual?hubChoices.Count:HubItems.Length;
            for(int i=0;i<count;i++)
            {
                string label=contextual?hubChoices[i].Label:HubItems[i];
                if(GUI.Button(new Rect(32,102+i*61,640,50),label,i==hubSelection?hubSelected:hubButton))
                { ActivateHubItem(i); break; }
            }
        }
    }
}
